using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A store compacted in a copy of a real database and brought together with a copy that was
    /// not, or that was compacted apart, by each of KeePass's five merge methods in both
    /// directions, `STORE.md` §643: C2 to C9 of `measured-compaction`, the warning C3 among them
    /// under the ledger alone. No copy ends wider than both copies gave, and a copy that holds a
    /// deletion record of a summary entry or a ledger that nothing in force answers is stopped.
    /// </summary>
    /// <remarks>
    /// **Brought together by `PwDatabase.MergeIn`**, the copy merged from opened afresh from its
    /// saved file, as `StoreSealMergeTests` brings copies together, and each merge followed by a
    /// save and a reopening, so that what is read is what the file holds. A copy merged into by
    /// new identifiers takes no record of the other and reads as it did.
    /// </remarks>
    [TestFixture]
    [Category(Batches.Third)]
    [Apartment(ApartmentState.STA)]
    public sealed partial class StoreCompactionMergeTests
    {
        private static readonly string ClientX = Client(0x0a);
        private static readonly string ClientY = Client(0x0b);
        private static readonly string Admitted = Client(0x0c);

        private static readonly PwMergeMethod[] Methods =
        {
            PwMergeMethod.Synchronize,
            PwMergeMethod.OverwriteIfNewer,
            PwMergeMethod.OverwriteExisting,
            PwMergeMethod.KeepExisting,
            PwMergeMethod.CreateNewUuids,
        };

        private readonly List<TemporaryDatabase> _databases = new List<TemporaryDatabase>();

        [TearDown]
        public void TearDown()
        {
            foreach (var database in _databases)
            {
                database.Dispose();
            }

            _databases.Clear();
        }

        [Test]
        public void C2_two_copies_compacted_apart_hold_both_ledgers_and_the_next_compaction_folds_them()
        {
            var original = Seeded();
            original.Save();
            var other = Opened(original);
            StoreSeeds.Revoke(Store(original), ClientX);
            CompactAtOk(original);
            original.Save();
            StoreSeeds.Revoke(Store(other), ClientY);
            CompactAtOk(other);
            other.Save();

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var cell in Cells(original, other))
            {
                using (var target = Opened(cell.Into))
                using (var source = Opened(cell.From))
                {
                    target.Database.MergeIn(source.Database, cell.Method, null);
                    target.SaveCloseAndReopen();
                    var read = Read(target);
                    measured.AppendLine(cell.Name + ": " + read);
                    var own = cell.Into == original ? ClientX : ClientY;
                    if (read.State != StoreState.Whole)
                    {
                        wrong.Add(cell.Name + ": the copy merged into is " + read.State);
                        continue;
                    }

                    if (cell.Method == PwMergeMethod.CreateNewUuids)
                    {
                        if (!read.Revoked.SetEquals(new[] { own }) || read.LedgersInForce != 1)
                        {
                            wrong.Add(cell.Name + ": the copy merged into reads otherwise than it did: " + read);
                        }

                        continue;
                    }

                    if (!read.Revoked.SetEquals(new[] { ClientX, ClientY }))
                    {
                        wrong.Add(cell.Name + ": a revocation made apart is not in force");
                    }

                    if (read.LedgersInForce != 2)
                    {
                        wrong.Add(cell.Name + ": " + read.LedgersInForce + " ledgers in force where each copy wrote a ledger");
                    }

                    // The next write names both summary entries in force, and the next compaction
                    // folds both ledgers into its own.
                    StoreSeeds.Name(Store(target), "pz");
                    using (var reading = Store(target).Read())
                    {
                        var after = reading.InForce.HeadsInForce.Single().Form.Member(StoreKinds.After);
                        if (Count(after) != 2)
                        {
                            wrong.Add(cell.Name + ": the write after names " + Count(after) + " summary entries where two stood");
                        }
                    }

                    CompactAtOk(target);
                    using (var reading = Store(target).Read())
                    {
                        if (reading.State != StoreState.Whole || reading.InForce.Ledger.Present.Count != 1)
                        {
                            wrong.Add(cell.Name + ": the compaction after it leaves " + reading.State + " with " + reading.InForce.Ledger.Present.Count + " ledgers");
                        }
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        [Test]
        public void C3_a_summary_entry_a_stale_copy_made_and_deleted_by_hand_with_its_revocation_stops_the_compacted_copy_a_synchronize_brings_it_into()
        {
            // The measured warning, under the ledger alone: copy 0 writes seventy times and
            // compacts; copy 1, from before the seventy, revokes an admitted client apart and its
            // summary entry and the revocation's record are deleted by hand, each with a deletion
            // record. The ledger names identifiers and no height, so the deletion record of the
            // summary entry made apart is answered by nothing at copy 0.
            var original = Seeded();
            StoreSeeds.Client(Store(original), new Dictionary<string, string> { { StoreKinds.ClientMember, Admitted }, { StoreKinds.Certificate, new string('c', 64) } });
            original.Save();
            var stale = Opened(original);
            for (var write = 0; write < 70; write++)
            {
                StoreSeeds.Revoke(Store(original), Client(0x100 + write));
            }

            CompactAtOk(original);
            original.Save();

            StoreSeeds.Revoke(Store(stale), Admitted);
            var lost = Entries(stale, StoreKinds.Head).Single();
            DeleteForGood(stale, lost);
            DeleteForGood(stale, Entries(stale, StoreKinds.Revoked).Single());
            stale.Save();
            Assume.That(State(stale), Is.EqualTo(StoreState.Stopped));
            Assume.That(Refuses(original), Is.False, "the compacted copy admits the client before the copies meet");

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var cell in Cells(original, stale))
            {
                using (var target = Opened(cell.Into))
                using (var source = Opened(cell.From))
                {
                    target.Database.MergeIn(source.Database, cell.Method, null);
                    target.SaveCloseAndReopen();
                    var read = Read(target);
                    var refused = Refuses(target);
                    measured.AppendLine(cell.Name + ": " + read + (refused ? ", the client refused" : ", the client admitted"));
                    if (cell.Method == PwMergeMethod.Synchronize && read.State != StoreState.Stopped)
                    {
                        wrong.Add(cell.Name + ": the copy holding the deletion record nothing answers is " + read.State);
                    }

                    if (cell.Method == PwMergeMethod.Synchronize && cell.Into == original)
                    {
                        using (var reading = Store(target).Read())
                        {
                            var losses = StoreLosses.Of(reading);
                            if (losses == null || !losses.Heads.Contains(Hex.Of(lost.Uuid.UuidBytes)))
                            {
                                wrong.Add(cell.Name + ": the seal does not list the summary entry lost");
                            }
                        }
                    }

                    // A copy that never saw the revocation reads as it did, and the stale copy,
                    // stopped by its own deletion record, serves nothing.
                    if (cell.Into == stale && read.State == StoreState.Whole)
                    {
                        wrong.Add(cell.Name + ": the stale copy serves");
                    }

                    if (cell.Into == original && cell.Method != PwMergeMethod.Synchronize && (read.State != StoreState.Whole || refused))
                    {
                        wrong.Add(cell.Name + ": the compacted copy reads otherwise than it did with nothing carried that tells of the loss");
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        [Test]
        public void C4_and_C5_a_stale_copy_and_the_compacted_copy_each_merged_into_the_other_read_the_union_and_the_next_write_deletes_what_the_ledger_names()
        {
            var original = Seeded();
            original.Save();
            var stale = Opened(original);
            StoreSeeds.Revoke(Store(original), ClientX);
            StoreSeeds.Name(Store(original), "pa");
            CompactAtOk(original);
            original.Save();
            StoreSeeds.Revoke(Store(stale), ClientY);
            stale.Save();

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var cell in Cells(original, stale))
            {
                using (var target = Opened(cell.Into))
                using (var source = Opened(cell.From))
                {
                    target.Database.MergeIn(source.Database, cell.Method, null);
                    target.SaveCloseAndReopen();
                    var read = Read(target);
                    measured.AppendLine(cell.Name + ": " + read);
                    var own = cell.Into == original ? ClientX : ClientY;
                    if (read.State != StoreState.Whole)
                    {
                        wrong.Add(cell.Name + ": the copy merged into is " + read.State);
                        continue;
                    }

                    var expected = cell.Method == PwMergeMethod.CreateNewUuids ? new[] { own } : new[] { ClientX, ClientY };
                    if (!read.Revoked.SetEquals(expected))
                    {
                        wrong.Add(cell.Name + ": revoked " + string.Join(" ", read.Revoked) + " where both copies gave " + string.Join(" ", expected));
                    }

                    if (cell.Method == PwMergeMethod.CreateNewUuids)
                    {
                        continue;
                    }

                    if (read.LedgersInForce != 1)
                    {
                        wrong.Add(cell.Name + ": " + read.LedgersInForce + " ledgers in force");
                    }

                    // The next write deletes every entry present that a ledger in force names.
                    StoreSeeds.Name(Store(target), "pz");
                    using (var reading = Store(target).Read())
                    {
                        var named = reading.InForce.Records.Count(record => reading.InForce.Ledger.Replaced(record.Hex));
                        if (reading.State != StoreState.Whole || named != 0)
                        {
                            wrong.Add(cell.Name + ": after the next write the store is " + reading.State + " with " + named + " entries the ledger names");
                        }
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        [Test]
        public void C6_a_ledger_deleted_for_good_stops_every_copy_its_deletion_record_reaches_and_the_seal_lifts_it_beside_a_copy_that_kept_it()
        {
            var original = Seeded();
            StoreSeeds.Revoke(Store(original), ClientX);
            CompactAtOk(original);
            original.Save();
            var kept = Opened(original);

            DeleteForGood(original, Entries(original, StoreKinds.Replaced).Single());
            original.Save();
            Assert.That(Stops(original), Does.Contain(StoreStop.LedgerDeleted));

            // The deletion record carried by a synchronize stops the copy it reaches.
            using (var reached = Opened(kept))
            using (var source = Opened(original))
            {
                reached.Database.MergeIn(source.Database, PwMergeMethod.Synchronize, null);
                reached.SaveCloseAndReopen();
                Assert.That(Stops(reached), Does.Contain(StoreStop.LedgerDeleted), "stopped where the deletion record reaches");
            }

            SealAtOk(original);
            original.Save();

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var cell in Cells(original, kept))
            {
                using (var target = Opened(cell.Into))
                using (var source = Opened(cell.From))
                {
                    target.Database.MergeIn(source.Database, cell.Method, null);
                    target.SaveCloseAndReopen();
                    var read = Read(target);
                    measured.AppendLine(cell.Name + ": " + read);
                    if (read.State != StoreState.Whole)
                    {
                        wrong.Add(cell.Name + ": the copy merged into is " + read.State);
                    }
                    else if (!read.Revoked.Contains(ClientX))
                    {
                        wrong.Add(cell.Name + ": the revoked client is not refused");
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        [Test]
        public void C7_a_ledger_removed_with_no_deletion_record_stops_the_store_by_what_it_answered_and_the_seal_lifts_it_beside_a_copy_that_kept_it()
        {
            var original = Seeded();
            StoreSeeds.Revoke(Store(original), ClientX);
            StoreSeeds.Name(Store(original), "pa");
            CompactAtOk(original);
            original.Save();
            var kept = Opened(original);

            RemoveWithNoRecord(original, Entries(original, StoreKinds.Replaced).Single());
            original.Save();
            using (var reading = Store(original).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Stopped), reading.Reason);
                var losses = StoreLosses.Of(reading);
                Assert.That(losses.Stops, Is.EqualTo(new[] { StoreStop.SummaryEntryDeleted }), "the summary entries it answered, and no row for a ledger nothing tells of");
                Assert.That(losses.LedgerLost, Is.False);
            }

            SealAtOk(original);
            original.Save();

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var cell in Cells(original, kept))
            {
                using (var target = Opened(cell.Into))
                using (var source = Opened(cell.From))
                {
                    target.Database.MergeIn(source.Database, cell.Method, null);
                    target.SaveCloseAndReopen();
                    var read = Read(target);
                    measured.AppendLine(cell.Name + ": " + read);
                    if (read.State != StoreState.Whole)
                    {
                        wrong.Add(cell.Name + ": the copy merged into is " + read.State);
                    }
                    else if (!read.Revoked.Contains(ClientX) || !read.Names.Contains("pa"))
                    {
                        wrong.Add(cell.Name + ": a decision both copies held does not stand");
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        [Test]
        public void C8_with_the_deletion_records_cleared_no_merge_ends_wider_with_the_ledger_than_without_it()
        {
            // The same history twice from a single file, compacted in a copy and not in the
            // other, each cleared of its deletion records as Database Maintenance clears them, and
            // each merged with the same stale copy by every method both ways.
            var original = Seeded();
            original.Save();
            var withLedger = Opened(original);
            var without = Opened(original);
            var stale = Opened(original);
            foreach (var copy in new[] { withLedger, without })
            {
                StoreSeeds.Revoke(Store(copy), ClientX);
                StoreSeeds.Name(Store(copy), "pa");
            }

            CompactAtOk(withLedger);
            foreach (var copy in new[] { withLedger, without })
            {
                copy.Database.DeletedObjects.Clear();
                copy.Database.Modified = true;
                copy.SaveCloseAndReopen();
                Assert.That(State(copy), Is.EqualTo(StoreState.Whole), "a store cleared of its deletion records serves");
            }

            StoreSeeds.Revoke(Store(stale), ClientY);
            stale.Save();

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var method in Methods)
            {
                foreach (var intoStale in new[] { false, true })
                {
                    var name = method + (intoStale ? ", into the stale copy" : ", the stale copy into it");
                    var with = Merged(intoStale ? stale : withLedger, intoStale ? withLedger : stale, method);
                    var plain = Merged(intoStale ? stale : without, intoStale ? without : stale, method);
                    measured.AppendLine(name + ": with the ledger " + with + "; without " + plain);
                    foreach (var client in new[] { ClientX, ClientY })
                    {
                        var refusedWith = with.State != StoreState.Whole || with.Revoked.Contains(client);
                        var refusedWithout = plain.State != StoreState.Whole || plain.Revoked.Contains(client);
                        if (refusedWithout && !refusedWith)
                        {
                            wrong.Add(name + ": wider with the ledger for " + client.Substring(0, 8));
                        }
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        [Test]
        public void C9_a_ledger_under_a_key_set_aside_counts_for_nothing_and_a_store_started_again_compacts_naming_nothing_of_it()
        {
            // Compact, then Start store again: the ledger of the key set aside is passed over in
            // every copy the start reaches.
            var original = Seeded();
            StoreSeeds.Revoke(Store(original), ClientX);
            CompactAtOk(original);
            original.Save();
            var compacted = Opened(original);
            string ledger;
            int named;
            using (var reading = Store(compacted).Read())
            {
                ledger = StoreLedgers.InForce(reading.InForce).Single().Hex;
                named = StoreLedgers.Named(reading.InForce);
            }

            StartAgainAtOk(original);
            original.Save();
            using (var reading = Store(original).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Found, Has.Count.EqualTo(2), "the earlier key found and set aside");
                Assert.That(reading.InForce.Ledger.Present, Is.Empty, "the ledger of the key set aside is passed over");
            }

            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var cell in Cells(original, compacted))
            {
                using (var target = Opened(cell.Into))
                using (var source = Opened(cell.From))
                {
                    target.Database.MergeIn(source.Database, cell.Method, null);
                    target.SaveCloseAndReopen();
                    using (var reading = Store(target).Read())
                    {
                        measured.AppendLine(cell.Name + ": " + reading.State + ", " + reading.Standing.Count + " keys standing, " + (reading.InForce == null ? 0 : reading.InForce.Ledger.Present.Count) + " ledgers");
                        var started = cell.Into == original || (cell.Method != PwMergeMethod.CreateNewUuids);
                        if (reading.State != StoreState.Whole)
                        {
                            wrong.Add(cell.Name + ": the copy merged into is " + reading.State + ": " + reading.Reason);
                        }
                        else if (reading.InForce == null)
                        {
                            wrong.Add(cell.Name + ": the copy merged into is whole with nothing in force");
                        }
                        else if (started && reading.InForce.Ledger.Present.Count != 0)
                        {
                            wrong.Add(cell.Name + ": a ledger under the key set aside counts");
                        }
                        else if (!started
                                 && (!StoreLedgers.InForce(reading.InForce).Select(record => record.Hex).SequenceEqual(new[] { ledger })
                                     || reading.InForce.Ledger.Present.Count != 1
                                     || StoreLedgers.Named(reading.InForce) != named))
                        {
                            // Create new IDs into the compacted copy: the started store's entries
                            // arrive under identifiers of their own, and the compacted copy's
                            // ledger stays the single ledger in force, naming what it named.
                            wrong.Add(cell.Name + ": the compacted copy's ledger is not the single ledger in force, naming " + named + " identifiers");
                        }
                    }
                }
            }

            // Start store again, then compact under the new key: the new store's ledger names
            // nothing of the key set aside.
            var second = Seeded();
            StoreSeeds.Revoke(Store(second), ClientX);
            var earlier = Entries(second, StoreKinds.Head).Select(head => Hex.Of(head.Uuid.UuidBytes))
                .Concat(second.Database.DeletedObjects.Select(deleted => Hex.Of(deleted.Uuid.UuidBytes)))
                .ToList();
            StartAgainAtOk(second);
            StoreSeeds.Name(Store(second), "pj");
            StoreSeeds.Name(Store(second), "pk");
            CompactAtOk(second);
            second.SaveCloseAndReopen();
            using (var reading = Store(second).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.InForce(reading.InForce), Has.Count.EqualTo(1));
                Assert.That(earlier.Where(reading.InForce.Ledger.Replaced), Is.Empty, "the ledger names nothing of the key set aside");
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        /// <summary>A merge of one copy into a fresh copy of another, saved and reopened, as read then.</summary>
        private Reading Merged(TemporaryDatabase into, TemporaryDatabase from, PwMergeMethod method)
        {
            using (var target = Opened(into))
            using (var source = Opened(from))
            {
                target.Database.MergeIn(source.Database, method, null);
                target.SaveCloseAndReopen();
                return Read(target);
            }
        }

        /// <summary>Each method in both directions between the two copies.</summary>
        private static IEnumerable<Cell> Cells(TemporaryDatabase first, TemporaryDatabase second)
        {
            foreach (var method in Methods)
            {
                yield return new Cell(method, first, second, method + ", the second copy into the first");
                yield return new Cell(method, second, first, method + ", the first copy into the second");
            }
        }

        /// <summary>A new database holding an authority.</summary>
        private TemporaryDatabase Seeded()
        {
            var database = TemporaryDatabase.New();
            _databases.Add(database);
            var created = DatabaseAuthority.Of(database.Database, null).Create();
            Assume.That(created.Succeeded, Is.True, created.Message);
            return database;
        }

        /// <summary>Compact store pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void CompactAtOk(TemporaryDatabase database)
        {
            var pending = Pending(database);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).Compact();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the compaction");
            Assert.That(State(database), Is.EqualTo(StoreState.Whole), "the compaction leaves the store whole");
        }

        /// <summary>The seal pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void SealAtOk(TemporaryDatabase database)
        {
            var pending = Pending(database);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).Seal();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the seal");
            Assert.That(State(database), Is.EqualTo(StoreState.Whole), "the seal lifted the stop");
        }

        /// <summary>Start store again pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void StartAgainAtOk(TemporaryDatabase database)
        {
            var pending = Pending(database);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).StartAgain();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the start");
        }

        private static PendingDatabase Pending(TemporaryDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, NullGateLog.Instance);
            return new PendingDatabase(new OpenDatabase(database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
        }

        /// <summary>
        /// A saved database opened afresh from a copy of its file, as KeePass's import and
        /// synchronize open the other copy.
        /// </summary>
        private TemporaryDatabase Opened(TemporaryDatabase saved)
        {
            var copy = TemporaryDatabase.New();
            _databases.Add(copy);
            File.Copy(saved.Path, copy.Path, true);
            copy.Reopen();
            return copy;
        }

        private static IGateStore Store(TemporaryDatabase database)
        {
            return new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance);
        }

        private static StoreState State(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.State;
            }
        }

        private static IReadOnlyList<StoreStop> Stops(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                var losses = StoreLosses.Of(reading);
                return losses == null ? Array.Empty<StoreStop>() : losses.Stops.ToList();
            }
        }

        /// <summary>The answers a copy gives, as a reading made at the call reads them.</summary>
        private static Reading Read(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.State != StoreState.Whole
                    ? new Reading(reading.State, new HashSet<string>(), new HashSet<string>(), 0)
                    : new Reading(
                        reading.State,
                        new HashSet<string>(reading.InForce.Taken(StoreKinds.Revoked), StringComparer.Ordinal),
                        new HashSet<string>(KeePassGate.Acl.ProfileNames.Of(reading).Names, StringComparer.Ordinal),
                        StoreLedgers.InForce(reading.InForce).Count);
            }
        }

        /// <summary>
        /// Whether the store refuses the admitted client: it is not whole, no record of kind
        /// `client` names the client key, or a revocation of it is in force.
        /// </summary>
        private static bool Refuses(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.State != StoreState.Whole
                       || !reading.InForce.Admissions.Any(record => record.Form.Member(StoreKinds.ClientMember) == Admitted)
                       || reading.InForce.Taken(StoreKinds.Revoked).Contains(Admitted);
            }
        }

        private static IReadOnlyList<PwEntry> Entries(TemporaryDatabase database, string kind)
        {
            return database.RootGroup.GetEntries(true).Where(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == kind).ToList();
        }

        private static string Client(int index)
        {
            return index.ToString("x64", CultureInfo.InvariantCulture);
        }

        private static int Count(string after)
        {
            return string.IsNullOrEmpty(after) ? 0 : after.Split(' ').Length;
        }

        /// <summary>A deletion for good, which leaves a deletion record dated a second after the clock.</summary>
        private static void DeleteForGood(TemporaryDatabase database, PwEntry entry)
        {
            entry.ParentGroup.Entries.Remove(entry);
            database.Database.DeletedObjects.Add(new PwDeletedObject(entry.Uuid, DateTime.UtcNow.AddSeconds(1)));
        }

        /// <summary>An entry removed with no deletion record, as a script can remove it.</summary>
        private static void RemoveWithNoRecord(TemporaryDatabase database, PwEntry entry)
        {
            entry.ParentGroup.Entries.Remove(entry);
            database.Database.Modified = true;
        }

        /// <summary>
        /// The answers a copy gives: its state, the clients revoked, the names, and the ledgers in
        /// force.
        /// </summary>
        private sealed class Reading
        {
            public Reading(StoreState state, HashSet<string> revoked, HashSet<string> names, int ledgers)
            {
                State = state;
                Revoked = revoked;
                Names = names;
                LedgersInForce = ledgers;
            }

            public StoreState State { get; private set; }

            public HashSet<string> Revoked { get; private set; }

            public HashSet<string> Names { get; private set; }

            public int LedgersInForce { get; private set; }

            public override string ToString()
            {
                return State + ", " + Revoked.Count + " revoked, " + Names.Count + " names, " + LedgersInForce + " ledgers in force";
            }
        }

        private sealed class Cell
        {
            public Cell(PwMergeMethod method, TemporaryDatabase into, TemporaryDatabase from, string name)
            {
                Method = method;
                Into = into;
                From = from;
                Name = name;
            }

            public PwMergeMethod Method { get; private set; }

            public TemporaryDatabase Into { get; private set; }

            public TemporaryDatabase From { get; private set; }

            public string Name { get; private set; }
        }
    }
}
