using System;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The version every write of the plugin's own adds for the database's recycle bin, `STORE.md`
    /// §619, and the bin a start makes: written where no version in force holds the bin, under the
    /// write's own key, and refused with the write where it does not fit.
    /// </summary>
    [TestFixture]
    public sealed class StoreWriteBinTests
    {
        private static readonly byte[] Bin = StoreComposer.BytesOf(new string('b', 32));
        private static readonly byte[] Later = StoreComposer.BytesOf(new string('c', 32));
        private static readonly byte[] Made = StoreComposer.BytesOf(new string('d', 32));

        [Test]
        public void Create_records_the_bin_the_database_holds_and_makes_none()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.Of(Bin) };
            StoreSeeds.Authority(store);
            Assert.That(store.LastPlan.MadeBin, Is.Null);
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Bin) }));
                Assert.That(reading.InForce.VersionsOf(StoreBins.ObjectOf(KeePassGate.Hex.Of(Bin))).Single().Members[StoreKinds.Doc], Is.EqualTo(StoreBins.Held));
            }
        }

        [Test]
        public void Create_makes_the_bin_where_the_database_keeps_a_bin_and_has_none_and_records_it()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.Making(Made) };
            StoreSeeds.Authority(store);
            Assert.That(store.LastPlan.MadeBin, Is.EqualTo(Made));
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Made) }));
            }
        }

        [Test]
        public void A_database_that_keeps_no_bin_records_none_and_has_none_made()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.None() };
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "reader");
            Assert.That(store.LastPlan.MadeBin, Is.Null);
            using (var reading = store.Read())
            {
                Assert.That(StoreBins.Recorded(reading.InForce), Is.Empty);
            }
        }

        [Test]
        public void Each_write_records_a_bin_no_version_holds_and_a_bin_once_recorded_stays_held()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.None() };
            StoreSeeds.Authority(store);

            // The bin the database came to keep since, recorded by the next write of any kind.
            store.RecycleBin = StoreRecycleBin.Of(Bin);
            StoreSeeds.Name(store, "reader");
            Assert.That(Versions(store, Bin), Is.EqualTo(1));

            StoreSeeds.Name(store, "writer");
            Assert.That(store.LastPlan.Add.Select(record => record.Kind), Has.None.EqualTo(StoreKinds.Version), "a bin held is recorded once");

            // Another group named as the bin: recorded, and the former bin stays out of reach.
            store.RecycleBin = StoreRecycleBin.Of(Later);
            StoreSeeds.Name(store, "auditor");
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Bin), KeePassGate.Hex.Of(Later) }));
            }
        }

        [Test]
        public void A_bin_released_and_named_as_the_bin_again_is_recorded_again_replacing_the_release()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.Of(Bin) };
            StoreSeeds.Authority(store);
            store.RecycleBin = StoreRecycleBin.Of(Later);
            Release(store, Bin);
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Later) }));
            }

            store.RecycleBin = StoreRecycleBin.Of(Bin);
            StoreSeeds.Name(store, "reader");
            using (var reading = store.Read())
            {
                var standing = reading.InForce.VersionsOf(StoreBins.ObjectOf(KeePassGate.Hex.Of(Bin)));
                Assert.That(standing.Select(version => version.Members[StoreKinds.Doc]), Is.EqualTo(new[] { StoreBins.Held }), "the release is replaced");
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Bin), KeePassGate.Hex.Of(Later) }));
            }
        }

        [Test]
        public void A_compaction_keeps_each_bin_held_and_each_release_as_it_stood()
        {
            // Three bins: one recorded once, one released, and one released and recorded again,
            // whose versions name the versions they replaced, which the ledger then names.
            var again = StoreComposer.BytesOf(new string('7', 32));
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.Of(Bin) };
            StoreSeeds.Authority(store);
            store.RecycleBin = StoreRecycleBin.Of(again);
            StoreSeeds.Name(store, "reader");
            store.RecycleBin = StoreRecycleBin.Of(Later);
            Release(store, Bin);
            Release(store, again);
            store.RecycleBin = StoreRecycleBin.Of(again);
            StoreSeeds.Name(store, "writer");

            var compacted = new AuthorityService(store, NullGateLog.Instance).Compact();
            Assert.That(compacted.Succeeded, Is.True, compacted.Message);
            string release;
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(again), KeePassGate.Hex.Of(Later) }));
                var standing = reading.InForce.VersionsOf(StoreBins.ObjectOf(KeePassGate.Hex.Of(Bin))).Single();
                Assert.That(standing.Members[StoreKinds.Doc], Is.EqualTo(StoreBins.Released), "the release stands");
                release = standing.Id;
            }

            // The group named as the bin again: its version names the release, and not the version
            // before, which the ledger names.
            store.RecycleBin = StoreRecycleBin.Of(Bin);
            StoreSeeds.Name(store, "auditor");
            using (var reading = store.Read())
            {
                var standing = reading.InForce.VersionsOf(StoreBins.ObjectOf(KeePassGate.Hex.Of(Bin))).Single();
                Assert.That(standing.Members[StoreKinds.Doc], Is.EqualTo(StoreBins.Held));
                Assert.That(standing.After, Is.EqualTo(release));
            }
        }

        [Test]
        public void Start_store_again_makes_the_bin_where_the_database_has_none_and_records_it_under_the_new_key()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.Of(Bin) };
            StoreSeeds.Authority(store);
            store.RecycleBin = StoreRecycleBin.Making(Made);
            var started = new AuthorityService(store, NullGateLog.Instance).StartAgain();
            Assert.That(started.Succeeded, Is.True, started.Message);
            Assert.That(store.LastPlan.MadeBin, Is.EqualTo(Made));
            using (var reading = store.Read())
            {
                // The bin recorded under the key set aside is passed over with it, `STORE.md` §619.
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Made) }));
            }
        }

        [Test]
        public void A_store_with_no_room_for_the_version_of_the_bin_refuses_the_write()
        {
            // `STORE.md` §619 and §643: a write that fits without the version is refused as every
            // write that does not fit is, never made without it.
            var store = new MemoryStore();
            NearlyFullOfItems(store, 1);
            var client = new string('e', 64);
            StoreSeeds.Refuse(store, client, RenewalRefusal.Forever());
            store.RecycleBin = StoreRecycleBin.Of(Bin);
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
                var standing = StoredRenewals.Of(reading.InForce, client);
                var lift = RenewalActs.Lift(reading, client, standing.Standing, standing.Lost);
                try
                {
                    var write = StoreWrite.Plan(reading, new[] { lift }, "0.3.0");
                    Assert.That(write.NoRoom, Is.True, write.Refused);
                }
                finally
                {
                    lift.Forget();
                }
            }
        }

        [Test]
        public void A_store_of_a_format_below_the_plugin_s_takes_no_write_and_is_started_again()
        {
            var store = new MemoryStore { RecycleBin = StoreRecycleBin.Making(Made) };
            store.Put(StoreRecords.Authority(One, 'a'));
            store.Put(StoreComposer.Record(
                One, "head", "store", StoreComposer.Content(("after", string.Empty), ("height", "1")), 1, new[] { FormatItem(StoreFormat.Number - 1) }));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Outdated), reading.Reason);
            }

            var named = store.Write(new[] { ProfileAdded() });
            Assert.That(named.Taken, Is.False);
            Assert.That(named.Reason, Does.Contain("outdated"));

            var started = new AuthorityService(store, NullGateLog.Instance).StartAgain();
            Assert.That(started.Succeeded, Is.True, started.Message);
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Format, Is.EqualTo(StoreFormat.Number));
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { KeePassGate.Hex.Of(Made) }));
            }
        }

        /// <summary>A profile name added under the key <see cref="StoreRecords.One"/>.</summary>
        private static StoreAct ProfileAdded()
        {
            return new StoreAct("a profile added", One, StoreFormat.KeyName(One), new[]
            {
                StoreRecord.Compose(One, StoreKinds.Profile, new System.Collections.Generic.Dictionary<string, string>
                {
                    { StoreKinds.NameMember, "reader" },
                    { StoreKinds.After, string.Empty },
                }),
            }, null);
        }

        /// <summary>A release of the group, as a version `released` naming what stands of its object.</summary>
        private static void Release(MemoryStore store, byte[] group)
        {
            StoreAct act;
            using (var reading = store.Read())
            {
                var key = (byte[])reading.InForce.Key.Bytes.Clone();
                var objectText = StoreBins.ObjectOf(KeePassGate.Hex.Of(group));
                var record = StoreBins.Compose(
                    key, reading.InForce, KeePassGate.Hex.Of(group), StoreBins.Released, reading.InForce.VersionsOf(objectText).Select(version => version.Id), null);
                act = new StoreAct("a release", key, reading.InForce.Key.Name, new[] { record }, null);
                Array.Clear(key, 0, key.Length);
            }

            try
            {
                Assert.That(store.Write(new[] { act }).Taken, Is.True);
            }
            finally
            {
                act.Forget();
            }
        }

        private static int Versions(MemoryStore store, byte[] group)
        {
            using (var reading = store.Read())
            {
                return reading.InForce.VersionsOf(StoreBins.ObjectOf(KeePassGate.Hex.Of(group))).Count;
            }
        }
    }
}
