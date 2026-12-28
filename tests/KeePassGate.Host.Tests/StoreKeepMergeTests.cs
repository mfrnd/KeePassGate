using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using KeePassGate.Acl;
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
    /// A store kept among several in a copy of a real database and brought together with another
    /// copy by each of KeePass's five merge methods in both directions, `STORE.md` §649, as K1, K2,
    /// K8 and K12 of `measured-kept-store` have it: the keep settles every copy it reaches, the
    /// other store's clients and names counting for nothing there, whichever key was kept; a stale
    /// copy's start sets the kept store aside; and a keep among three keys sets both others aside.
    /// </summary>
    /// <remarks>
    /// **Brought together by `PwDatabase.MergeIn`**, the copy merged from opened afresh from its
    /// saved file, and each merge followed by a save and a reopening, as `StoreStartAgainMergeTests`
    /// brings copies together. A merge by new identifiers takes no record of the other copy, so the
    /// copy merged into reads as it did, held in every such cell.
    ///
    /// **Left to the other tiers**: K3, K4, K5 and K6 over real databases are
    /// `KeepStoreInRealDatabaseTests`; K7, a keep written by somebody holding the database's key,
    /// is a keep this plugin writes in any copy, which K2 here is; and K13's failing form is never
    /// written by the product, whose write refuses it, `StoreWriteShapeTests`.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class StoreKeepMergeTests
    {
        private static readonly PwMergeMethod[] Methods =
        {
            PwMergeMethod.Synchronize,
            PwMergeMethod.OverwriteIfNewer,
            PwMergeMethod.OverwriteExisting,
            PwMergeMethod.KeepExisting,
            PwMergeMethod.CreateNewUuids,
        };

        private readonly List<TemporaryDatabase> _databases = new List<TemporaryDatabase>();
        private readonly List<X509Certificate2> _clients = new List<X509Certificate2>();

        [TearDown]
        public void TearDown()
        {
            foreach (var client in _clients)
            {
                client.Reset();
            }

            _clients.Clear();
            foreach (var database in _databases)
            {
                database.Dispose();
            }

            _databases.Clear();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void K1_and_K2_a_keep_settles_every_copy_it_reaches_and_the_store_set_aside_counts_for_nothing_there(bool keepOwn)
        {
            // Two first authorities made apart and synchronized both ways; copy 0 keeps its own
            // key (K1) or the other copy's (K2), then adds a name and pairs a client.
            var first = MadeApart(out var second);
            var firstClient = Paired(first, "agent-first");
            var secondClient = Paired(second, "agent-second");
            var keys = new[] { KeyOf(first), KeyOf(second) };
            var authorities = new[] { Served(first), Served(second) };
            Synchronized(first, second);

            var kept = keepOwn ? 0 : 1;
            Kept(first, keys[kept]);
            StoreSeeds.Name(Store(first), "added");
            var paired = Paired(first, "agent-later");
            first.Save();

            AssertCells(first, second, (cell, target) =>
            {
                using (var reading = Store(target).Read())
                {
                    if (reading.State != StoreState.Whole || !reading.Standing.SequenceEqual(new[] { keys[kept] }))
                    {
                        return "the store kept does not stand alone: " + reading.State + ", " + reading.Reason;
                    }

                    if (StoreAuthorities.Served(reading) != authorities[kept])
                    {
                        return "the store kept is not served";
                    }

                    var admitted = new[] { firstClient, secondClient }[kept];
                    var refused = new[] { firstClient, secondClient }[1 - kept];
                    return StoreAdmissions.Admitted(reading, CertificateDigest.Of(refused)) != null ? "the store set aside admits its client"
                        : StoreAdmissions.Admitted(reading, CertificateDigest.Of(admitted)) == null ? "the store kept lost its client"
                        : StoreAdmissions.Admitted(reading, CertificateDigest.Of(paired)) == null ? "the pairing after the keep is lost"
                        : !ProfileNames.Of(reading).Names.Contains("added") ? "the name added after the keep is lost"
                        : null;
                }
            });
        }

        [Test]
        public void K8_a_stale_copy_s_start_sets_the_kept_store_aside_in_every_copy()
        {
            // Copy 0 keeps its own store over the other; copy 1, stale and still split, starts the
            // store again. The start's records are named by nothing, so its key alone stands.
            var first = MadeApart(out var second);
            var keys = new[] { KeyOf(first), KeyOf(second) };
            Synchronized(first, second);
            Kept(first, keys[0]);
            first.Save();
            StartAtOk(second);
            second.Save();
            var started = KeyOf(second);
            Assume.That(keys, Does.Not.Contain(started));

            AssertCells(first, second, (cell, target) =>
            {
                using (var reading = Store(target).Read())
                {
                    return reading.State == StoreState.Whole && reading.Standing.SequenceEqual(new[] { started }) && StoreAuthorities.Served(reading) != null
                        ? null
                        : "the store started again does not stand alone: " + reading.State + ", " + reading.Reason;
                }
            });
        }

        [Test]
        public void K12_a_keep_among_three_keys_sets_both_others_aside_in_every_copy()
        {
            var copies = MadeApart(3);
            var first = copies[0];
            var second = copies[1];
            var third = copies[2];
            var keys = copies.Select(KeyOf).ToArray();
            third.Save();
            Synchronized(first, second);
            Merge(first, third, PwMergeMethod.Synchronize);
            first.Save();
            Merge(second, first, PwMergeMethod.Synchronize);
            second.Save();
            using (var reading = Store(first).Read())
            {
                Assume.That(reading.Standing, Has.Count.EqualTo(3), reading.Reason);
            }

            Kept(first, keys[2]);
            first.Save();
            using (var reading = Store(first).Read())
            {
                Assert.That(reading.Standing, Is.EqualTo(new[] { keys[2] }));
            }

            AssertCells(first, second, (cell, target) =>
            {
                using (var reading = Store(target).Read())
                {
                    return reading.State == StoreState.Whole && reading.Standing.SequenceEqual(new[] { keys[2] })
                        ? null
                        : "the store kept among three does not stand alone: " + reading.State + ", " + reading.Reason;
                }
            });
        }

        /// <summary>
        /// Each method in both directions, the copy merged into read after a save and a reopening:
        /// held to what is wrong with it by the caller, and by new identifiers to the copy as it read
        /// before the merge.
        /// </summary>
        private void AssertCells(TemporaryDatabase left, TemporaryDatabase right, Func<string, TemporaryDatabase, string> wrongWith)
        {
            var wrong = new List<string>();
            var measured = new StringBuilder();
            foreach (var method in Methods)
            {
                foreach (var (into, from, name) in new[] { (left, right, method + ", the second copy into the first"), (right, left, method + ", the first copy into the second") })
                {
                    var target = Opened(into, false);
                    var source = Opened(from, false);
                    var before = ReadAs(target);
                    target.Database.MergeIn(source.Database, method, null);
                    target.SaveCloseAndReopen();
                    using (var reading = Store(target).Read())
                    {
                        measured.AppendLine(name + ": " + reading.State + ", " + reading.Standing.Count + " standing of " + reading.Found.Count + " found");
                    }

                    var after = ReadAs(target);
                    var why = method == PwMergeMethod.CreateNewUuids
                        ? (after == before ? null : "the copy merged into by new identifiers reads otherwise: " + after + " where it read " + before)
                        : wrongWith(name, target);
                    if (why != null)
                    {
                        wrong.Add(name + ": " + why);
                    }
                }
            }

            TestContext.WriteLine(measured.ToString());
            Assert.That(wrong, Is.Empty, measured.ToString());
        }

        /// <summary>
        /// The reading of a copy: its state, the keys that stand, and the records in force.
        /// </summary>
        private static string ReadAs(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.State + "; " + string.Join(" ", reading.Standing.OrderBy(key => key, StringComparer.Ordinal)) + "; "
                       + (reading.InForce == null ? string.Empty : string.Join(" ", reading.InForce.Records.Select(record => record.Hex).OrderBy(hex => hex, StringComparer.Ordinal)));
            }
        }

        /// <summary>
        /// Two copies of one saved file, each given a first authority of its own by Create, with
        /// the name pf: the first, and the second in <paramref name="second"/>.
        /// </summary>
        private TemporaryDatabase MadeApart(out TemporaryDatabase second)
        {
            var copies = MadeApart(2);
            second = copies[1];
            return copies[0];
        }

        /// <summary>This many copies of one saved file, each given a first authority of its own by Create.</summary>
        private TemporaryDatabase[] MadeApart(int count)
        {
            var origin = New();
            origin.Save();
            var copies = Enumerable.Range(0, count).Select(index => Opened(origin, false)).ToArray();
            foreach (var copy in copies)
            {
                Created(copy);
            }

            Assume.That(copies.Select(KeyOf).Distinct().Count(), Is.EqualTo(count), "each copy made a key of its own");
            return copies;
        }

        private static void Created(TemporaryDatabase database)
        {
            var created = DatabaseAuthority.Of(database.Database, NullGateLog.Instance).Create();
            Assume.That(created.Succeeded, Is.True, created.Message);
            StoreSeeds.Name(Store(database), "pf");
        }

        /// <summary>Each copy merged into the other by Synchronize, and both saved: both split.</summary>
        private void Synchronized(TemporaryDatabase first, TemporaryDatabase second)
        {
            first.Save();
            second.Save();
            Merge(first, second, PwMergeMethod.Synchronize);
            first.Save();
            Merge(second, first, PwMergeMethod.Synchronize);
            second.Save();
            foreach (var copy in new[] { first, second })
            {
                using (var reading = Store(copy).Read())
                {
                    Assume.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                }
            }
        }

        /// <summary>Another copy brought in by KeePass's merge, opened afresh from its saved file.</summary>
        private void Merge(TemporaryDatabase into, TemporaryDatabase from, PwMergeMethod method)
        {
            var source = Opened(from, false);
            into.Database.MergeIn(source.Database, method, null);
        }

        /// <summary>The store under the key named kept by the product's act, over the store as it stands.</summary>
        private static void Kept(TemporaryDatabase database, string keyName)
        {
            List<string> found;
            bool split;
            using (var reading = Store(database).Read())
            {
                found = reading.Found.Select(key => key.Name).ToList();
                split = reading.State == StoreState.Split;
            }

            var kept = new AuthorityService(Store(database), NullGateLog.Instance).KeepStore(keyName, found, split);
            Assert.That(kept.Succeeded, Is.True, kept.Message);
        }

        /// <summary>Start store again pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void StartAtOk(TemporaryDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).StartAgain();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the start");
        }

        /// <summary>A client issued by the authority the database serves and admitted with the name pf; its certificate.</summary>
        private X509Certificate2 Paired(TemporaryDatabase database, string name)
        {
            var store = Store(database);
            var served = StoreSeeds.Served(store);
            var client = new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(store, served), name, new[] { "pf" }).Read();
            _clients.Add(client);
            StoreSeeds.Client(store, AdmissionRecord.For(client, DateTimeOffset.UtcNow.AddDays(-1), new[] { "pf" }, served, CertificateDigest.ClientKeyOf(client), null).Members());
            return client;
        }

        private TemporaryDatabase New()
        {
            var database = TemporaryDatabase.New();
            _databases.Add(database);
            return database;
        }

        /// <summary>
        /// A database opened afresh from a copy of the file of this one, saved first where asked,
        /// as KeePass's import and synchronize open the other copy.
        /// </summary>
        private TemporaryDatabase Opened(TemporaryDatabase saved, bool save)
        {
            if (save)
            {
                saved.Save();
            }

            var copy = New();
            File.Copy(saved.Path, copy.Path, true);
            copy.Reopen();
            return copy;
        }

        private static IGateStore Store(TemporaryDatabase database)
        {
            return new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance);
        }

        private static string KeyOf(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.InForce.Key.Name;
            }
        }

        private static string Served(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return StoreAuthorities.Served(reading);
            }
        }
    }
}
