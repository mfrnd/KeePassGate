using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    /// The compaction of the store in a real database, `STORE.md` §643: Compact store pressed on
    /// the tab's buffer and written by its OK through the real writer over a store of many writes,
    /// the ledger of replaced entries and the summary entry that names nothing kept by a save; the
    /// seal's own ledger; and a ledger deleted for good, which the seal's row takes as the plugin's
    /// own.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class CompactInRealDatabaseTests
    {
        private TemporaryDatabase _database;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            var created = DatabaseAuthority.Of(_database.Database, null).Create();
            Assume.That(created.Succeeded, Is.True, created.Message);
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_compaction_at_OK_over_a_store_of_a_hundred_writes_names_every_summary_entry_replaced_and_is_kept_by_a_save()
        {
            // A hundred writes of the plugin's own, each replacing the summary entry before it
            // with a deletion record and naming every summary entry before it in `after`. **A
            // hundred, because no count the compaction reads is near it**: the store compacts by
            // itself at `StoreRoom.Line` names and a ledger's string holds thousands of them,
            // `StoreRecord.Lists`, so more writes show nothing more, and since each names every
            // summary entry before it, their cost grows faster than their count. How a store's
            // size costs is `StoreReadingCostTests`'s to measure.
            var revoked = Enumerable.Range(0, 100).Select(Client).ToList();
            foreach (var client in revoked)
            {
                StoreSeeds.Revoke(Seeds(), client);
            }

            int named;
            var deletions = (int)_database.Database.DeletedObjects.UCount;
            using (var reading = Seeds().Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                named = CompactActs.Names(reading.InForce).Count;
                Assert.That(named, Is.GreaterThan(revoked.Count), "every summary entry ever written is named");
                Assert.That(reading.InForce.Room.Named, Is.EqualTo(named));
            }

            var pending = CompactAtOk();

            Assert.That(pending.Compacted.Named, Is.EqualTo(named), "the count the audit's line carries");
            Assert.That((int)_database.Database.DeletedObjects.UCount, Is.EqualTo(deletions + 1), "a deletion record for the summary entry it replaced, and none for a name the ledger holds");
            _database.SaveCloseAndReopen();
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var inForce = reading.InForce;
                Assert.That(StoreLedgers.InForce(inForce), Has.Count.EqualTo(1), "the ledger kept by the save");
                Assert.That(StoreLedgers.Named(inForce), Is.EqualTo(named));
                Assert.That(inForce.HeadsInForce.Single().Form.Member(StoreKinds.After), Is.Empty, "its summary entry names nothing");
                Assert.That(inForce.Room.Named, Is.EqualTo(1), "the next write names the compaction's summary entry alone");
                Assert.That(inForce.Room.PastShare, Is.False);
                Assert.That(inForce.Taken(StoreKinds.Revoked), Is.EquivalentTo(revoked), "nothing a client reaches changes");
                Assert.That(Entries("head"), Has.Count.EqualTo(1));
                Assert.That(Entries("replaced"), Has.Count.EqualTo(1), "the ledger is an entry of the plugin's group");
            }

            // A write after it names the compaction's summary entry alone and nothing before it.
            StoreSeeds.Name(Seeds(), "ops");
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(Count(reading.InForce.HeadsInForce.Single().Form.Member(StoreKinds.After)), Is.EqualTo(1));
            }
        }

        [Test]
        public void A_seal_writes_a_ledger_naming_every_summary_entry_before_it_and_a_summary_entry_naming_nothing()
        {
            // `STORE.md` §625: the summary entry in force deleted for good after three writes stops
            // the store, and the seal's ledger takes every summary entry before it and the summary
            // entry lost.
            StoreSeeds.Revoke(Seeds(), Client(1));
            StoreSeeds.Name(Seeds(), "ops");
            var lost = Entries("head").Single();
            DeleteForGood(lost);
            Assume.That(State(), Is.EqualTo(StoreState.Stopped));

            SealAtOk();

            _database.SaveCloseAndReopen();
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var inForce = reading.InForce;
                Assert.That(StoreLedgers.InForce(inForce), Has.Count.EqualTo(1), "the seal's ledger");
                Assert.That(inForce.Ledger.Replaced(Hex.Of(lost.Uuid.UuidBytes)), Is.True, "naming the summary entry lost");
                Assert.That(inForce.HeadsInForce.Single().Form.Member(StoreKinds.After), Is.Empty, "the seal's summary entry names nothing");
                Assert.That(inForce.Taken(StoreKinds.Revoked), Has.Member(Client(1)));
                Assert.That(KeePassGate.Acl.ProfileNames.Of(reading).Names, Does.Contain("ops"));
            }
        }

        [Test]
        public void A_ledger_deleted_for_good_stops_the_store_and_the_seal_at_OK_takes_its_deletion_records_as_the_plugin_s_own()
        {
            // `STORE.md` §625 and §643: the ledger's deletion record is told of by no ledger in
            // force, and every deletion record of a summary entry it answered is answered by
            // nothing. The seal's row names the ledger lost and counts what it takes as its own.
            StoreSeeds.Revoke(Seeds(), Client(1));
            StoreSeeds.Name(Seeds(), "ops");
            CompactAtOk();
            var ledger = Entries("replaced").Single();
            DeleteForGood(ledger);
            using (var reading = Seeds().Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Stopped), reading.Reason);
                var losses = StoreLosses.Of(reading);
                Assert.That(losses.Stops, Does.Contain(StoreStop.LedgerDeleted), reading.Reason);
                Assert.That(losses.LedgerLost, Is.True, "the seal's row for the ledger");
                Assert.That(losses.LedgerDeletions, Is.EqualTo(new[] { Hex.Of(ledger.Uuid.UuidBytes) }));
                Assert.That(losses.TakenAsOwn, Is.GreaterThan(0), "the deletion records the ledger answered");
            }

            SealAtOk();

            _database.SaveCloseAndReopen();
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.InForce(reading.InForce), Has.Count.EqualTo(1), "the seal's ledger");
                Assert.That(reading.InForce.Ledger.Replaced(Hex.Of(ledger.Uuid.UuidBytes)), Is.True, "naming the ledger lost, so its deletion record is answered");
                Assert.That(reading.InForce.LostLedgers, Is.Empty);
                Assert.That(reading.InForce.Taken(StoreKinds.Revoked), Has.Member(Client(1)), "what the summary entries restated stands");
                Assert.That(KeePassGate.Acl.ProfileNames.Of(reading).Names, Does.Contain("ops"));
            }
        }

        [Test]
        public void A_compaction_at_OK_moves_the_statements_of_certificates_taken_away_into_its_ledger_and_a_seal_carries_them_again()
        {
            // `STORE.md` §611, §625 and §643: certificates taken away, each a record with its item,
            // compacted at OK through the real writer and kept by a save: the ledger carries every
            // statement, the summary entry holds no item for them, and the records stay. The ledger
            // deleted for good stops the store, and the seal's ledger carries them again.
            var taken = Enumerable.Range(0, 20).Select(Client).ToList();
            foreach (var certificate in taken)
            {
                StoreSeeds.TakeAway(Seeds(), certificate);
            }

            int items;
            using (var reading = Seeds().Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                items = reading.InForce.Room.Items;
                Assert.That(reading.InForce.Room.Movable, Is.EqualTo(taken.Count));
            }

            var pending = CompactAtOk();

            Assert.That(pending.Compacted.Carried, Is.EqualTo(taken.Count), "the count the audit's line carries");
            Assert.That(pending.Compacted.Moved, Is.EqualTo(taken.Count));
            _database.SaveCloseAndReopen();
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var inForce = reading.InForce;
                Assert.That(StoreLedgers.InForce(inForce).Single().Form.Carried, Has.Count.EqualTo(taken.Count), "every statement carried");
                Assert.That(inForce.HeadsInForce.Single().Form.Items.Count(item => item.Kind == StoreKinds.Withdrawn), Is.Zero, "no item for them");
                Assert.That(inForce.Room.Items, Is.EqualTo(items - taken.Count), "the items down by as many");
                Assert.That(Entries("withdrawn"), Has.Count.EqualTo(taken.Count), "every record stays");
                Assert.That(inForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(taken), "nothing a client reaches changes");
            }

            DeleteForGood(Entries("replaced").Single());
            Assume.That(State(), Is.EqualTo(StoreState.Stopped));

            SealAtOk();

            _database.SaveCloseAndReopen();
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.InForce(reading.InForce).Single().Form.Carried, Has.Count.EqualTo(taken.Count), "the seal's ledger carries every record present again");
                Assert.That(reading.InForce.HeadsInForce.Single().Form.Items.Count(item => item.Kind == StoreKinds.Withdrawn), Is.Zero);
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(taken));
            }
        }

        [Test]
        public void A_compaction_written_and_never_saved_is_gone_once_reopened()
        {
            // The settings dialog's OK marks the database; the operator's save keeps the ledger.
            StoreSeeds.Name(Seeds(), "ops");
            _database.Save();
            CompactAtOk();
            Assert.That(Entries("replaced"), Has.Count.EqualTo(1));

            _database.CloseAndReopenWithoutSaving();

            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Ledger.Present, Is.Empty);
            }
        }

        [Test]
        public void A_name_added_at_OK_over_a_store_past_its_line_compacts_it_first_and_the_writer_writes_the_compaction_down()
        {
            // `STORE.md` §643: the tab's write at OK through the real writer, over a store whose
            // summary entry names more than the line, compacts first in the same write; the tab
            // holds no compaction and writes none down, and the writer writes the line of a
            // compaction made first, `automatic`, once the write stands.
            Live.LiveCompactTests.PastHalf(_database.Database, Live.LiveCompactTests.Seeded);
            string served;
            using (var reading = Seeds().Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.InForce.Room.Named, Is.GreaterThanOrEqualTo(StoreRoom.Line));
                served = StoreAuthorities.Served(reading);
            }

            var log = new RecordingLog();
            var lines = new System.Collections.Generic.List<string>();
            var writer = new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, log)
            {
                CompactionAudit = (databaseId, compacted) => lines.Add(databaseId + " " + compacted.Automatic),
            };
            var pending = new PendingDatabase(new OpenDatabase(_database.Database, delegate { }, writer, log), log);
            var added = new KeePassGate.Ui.DatabaseProfiles(pending, log).Add("ops");
            Assert.That(added, Is.Null, added);

            Assert.That(pending.Apply(), Is.True, "OK wrote the name");

            Assert.That(pending.Compacted, Is.Null, "the tab held no compaction");
            Assert.That(lines, Is.EqualTo(new[] { served + " True" }), "the writer's line of the compaction made first");
            Assert.That(log.Infos, Has.Some.StartsWith(CompactActs.Name + ", made first by a write of the plugin's own, since the store reached 50% of its room"));
            _database.SaveCloseAndReopen();
            using (var reading = Seeds().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.InForce(reading.InForce), Has.Count.EqualTo(1), "the ledger kept by the save");
                Assert.That(reading.InForce.Room.Named, Is.EqualTo(1), "the write's summary entry names nothing");
                Assert.That(KeePassGate.Acl.ProfileNames.Of(reading).Names, Does.Contain("ops"), "and the name written beside it");
            }
        }

        /// <summary>Compact store pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private PendingDatabase CompactAtOk()
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(_database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).Compact();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the compaction");
            Assert.That(pending.Compacted, Is.Not.Null);
            Assert.That(State(), Is.EqualTo(StoreState.Whole));
            return pending;
        }

        /// <summary>The seal pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private void SealAtOk()
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(_database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).Seal();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the seal");
            Assert.That(State(), Is.EqualTo(StoreState.Whole), "the seal lifted the stop");
        }

        /// <summary>A log that keeps its lines, the information apart.</summary>
        private sealed class RecordingLog : KeePassGate.Diagnostics.IGateLog
        {
            public System.Collections.Generic.List<string> Infos { get; } = new System.Collections.Generic.List<string>();

            public void Info(string message)
            {
                Infos.Add(message);
            }

            public void Warn(string message)
            {
            }

            public void Error(string message, Exception error)
            {
            }

            public void Unexpected(string message, Exception error)
            {
            }
        }

        private static string Client(int index)
        {
            return index.ToString("x64", CultureInfo.InvariantCulture);
        }

        private static int Count(string after)
        {
            return string.IsNullOrEmpty(after) ? 0 : after.Split(' ').Length;
        }

        private IGateStore Seeds()
        {
            return DatabaseAuthority.Store(_database.Database);
        }

        private StoreState State()
        {
            using (var reading = Seeds().Read())
            {
                return reading.State;
            }
        }

        private IReadOnlyList<PwEntry> Entries(string kind)
        {
            return _database.RootGroup.GetEntries(true).Where(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == kind).ToList();
        }

        /// <summary>A deletion for good, with a deletion record dated a second after the clock.</summary>
        private void DeleteForGood(PwEntry entry)
        {
            entry.ParentGroup.Entries.Remove(entry);
            _database.Database.DeletedObjects.Add(new PwDeletedObject(entry.Uuid, DateTime.UtcNow.AddSeconds(1)));
        }
    }
}
