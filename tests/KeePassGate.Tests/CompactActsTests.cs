using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The compaction of the store, `STORE.md` §643: the ledger of replaced entries it writes, what
    /// its write deletes and names, and where it is refused.
    /// </summary>
    [TestFixture]
    public sealed class CompactActsTests
    {
        [Test]
        public void A_compaction_names_what_the_next_summary_entry_would_name_and_its_summary_entry_names_nothing()
        {
            // Three writes: each summary entry deleted with a deletion record and named by the
            // next, as every write of the plugin's own leaves them.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            StoreSeeds.Name(store, "pg");
            IReadOnlyCollection<string> named;
            using (var reading = store.Read())
            {
                named = reading.InForce.After.ToList();
                Assume.That(named, Has.Count.GreaterThan(1));
                Assert.That(CompactActs.Names(reading.InForce), Is.EquivalentTo(named), "every summary entry present and told of");
            }

            var deletionsBefore = store.Deletions.Count;
            Write(store);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var inForce = reading.InForce;
                Assert.That(inForce.Heads, Has.Count.EqualTo(1));
                Assert.That(inForce.Heads[0].Form.Member("after"), Is.Empty, "the compaction's summary entry names nothing");
                Assert.That(StoreLedgers.InForce(inForce), Has.Count.EqualTo(1));
                Assert.That(inForce.Ledger.Names().Select(identifier => identifier.ToString()), Is.EquivalentTo(named));
                Assert.That(inForce.After, Is.EquivalentTo(new[] { inForce.Heads[0].Hex }), "the next summary entry names the compaction's alone");
                Assert.That(store.Deletions.Count, Is.EqualTo(deletionsBefore + 1), "the summary entry it replaced, and no deletion record for a name the ledger holds");
                Assert.That(KeePassGate.Acl.ProfileNames.Of(reading).Names, Is.EqualTo(new[] { "pf", "pg" }), "nothing a client reaches changes");
            }
        }

        [Test]
        public void A_version_only_a_replaced_summary_entry_restates_stands_after_the_compaction()
        {
            // `STORE.md` §611: the summary entry of the compaction restates what the store held
            // before the ledger. The version's record is deleted for good with a deletion record,
            // so only the summary entry the compaction replaces still restates it; composed over
            // the store with the ledger in it, that summary entry would be out of force, the
            // version lost and the rule refusing.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            var node = new string('b', 32);
            StoreSeeds.Rule(store, node, ("pf", "R"));
            using (var reading = store.Read())
            {
                var version = reading.InForce.Records.Single(record => record.Is(StoreKinds.Version) && record.Form.Member(StoreKinds.ObjectMember).StartsWith("rule:" + node, StringComparison.Ordinal));
                store.Drop(version.Hex);
                store.Delete(StoreComposer.BytesOf(version.Hex));
            }

            string before;
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                before = Standing(reading, node);
                Assume.That(before, Is.EqualTo("row:R"), "the version stands by its item alone");
            }

            Write(store);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(Standing(reading, node), Is.EqualTo(before), "the rule as before the compaction");
                Assert.That(reading.InForce.LostOf("rule:" + node + "/pf"), Is.Empty, "nothing lost");
            }
        }

        [Test]
        public void Nothing_is_left_to_compact_right_after_a_compaction_and_a_later_one_folds_the_ledger_before_it()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            Write(store);

            using (var reading = store.Read())
            {
                string refused;
                Assert.That(CompactActs.Compact(reading, out refused), Is.Null);
                Assert.That(refused, Is.EqualTo(CompactActs.Nothing));
                Assert.That(CompactActs.Withheld(reading), Is.EqualTo(CompactActs.Nothing), "the press is withheld");
            }

            string first;
            using (var reading = store.Read())
            {
                first = StoreLedgers.InForce(reading.InForce).Single().Hex;
            }

            StoreSeeds.Name(store, "pg");
            Write(store);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Ledger.Present, Has.Count.EqualTo(1), "the first ledger deleted");
                Assert.That(reading.InForce.Ledger.Replaced(first), Is.True, "and named by the second");
                Assert.That(reading.Deleted.Contains(Id(first)), Is.True, "with a deletion record the second answers");
            }
        }

        [Test]
        public void A_compaction_is_refused_on_a_store_that_is_not_whole_and_after_another_act()
        {
            var stopped = new ComposedStore(One);
            stopped.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 7, new string('a', 64)));
            string refused;
            Assert.That(CompactActs.Compact(stopped.Read(), out refused), Is.Null);
            Assert.That(refused, Does.StartWith("the store is stopped"));

            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            StoreAct compaction;
            StoreAct name;
            using (var reading = store.Read())
            {
                compaction = CompactActs.Compact(reading, out refused);
                name = ProfileActs.Add(reading, "pg");
            }

            var done = store.Write(new[] { name, compaction });
            Assert.That(done.LeftOut.Single(), Is.EqualTo(CompactActs.Name + ": a compaction is written first, before every other act"));
        }

        [Test]
        public void A_compaction_in_a_write_that_starts_a_whole_store_again_is_left_out_naming_the_start()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            string refused;
            StoreAct compaction;
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                compaction = CompactActs.Compact(reading, out refused);
            }

            // The start held on the tab's buffer, as Start store again holds it, and written here
            // behind the compaction in a single write.
            var buffer = new PendingRecords(() => store);
            var pressed = new AuthorityService(buffer, NullGateLog.Instance).StartAgain();
            Assume.That(pressed.Succeeded, Is.True, pressed.Message);
            var start = buffer.Acts.Single();

            var done = store.Write(new[] { compaction, start });

            Assert.That(done.Taken, Is.True, done.Reason);
            Assert.That(done.LeftOut, Is.EqualTo(new[] { CompactActs.Name + ": the store is started again, which sets aside the store it would compact" }));
        }

        [Test]
        public void A_compaction_whose_write_would_leave_no_entry_holding_the_store_key_is_refused_and_withheld()
        {
            // The only authority holding the key is retired by a record its summary entry
            // restates, so a write deletes it: every write is refused there, the compaction too.
            var store = new ComposedStore(One);
            store.Add(StoreComposer.Record(One, "retired", "authority:" + Hex('a'), StoreComposer.Content(("authority", Hex('a')))));
            store.Restate(StoreComposer.Item(("authority", Hex('a')), ("kind", "retired")));
            var reading = store.Read();
            Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);

            Assert.That(CompactActs.Withheld(reading), Is.EqualTo("the write would leave no entry holding the store key"));
        }

        [Test]
        public void A_compaction_held_on_the_tab_is_composed_again_at_OK_and_names_a_summary_entry_that_landed_under_it()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            var buffer = new PendingRecords(() => store);
            var pressed = new AuthorityService(buffer, NullGateLog.Instance).Compact();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);

            // A pairing's write under the dialog adds a summary entry the press never saw.
            StoreSeeds.Name(store, "pg");
            string landed;
            using (var reading = store.Read())
            {
                landed = reading.InForce.HeadsInForce.Single().Hex;
            }

            var done = store.Write(buffer.Composed().Where(act => act != null).ToList());
            Assert.That(done.Taken, Is.True, done.Reason);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Ledger.Replaced(landed), Is.True, "the ledger written at OK names it");
                Assert.That(reading.InForce.HeadsInForce.Single().Form.Member("after"), Is.Empty);
            }
        }

        [Test]
        public void A_store_at_the_ceiling_of_after_is_compacted_into_a_ledger_of_a_single_string()
        {
            // `STORE.md` §643, C11 of the measured code: a summary entry naming 7,939 summary
            // entries beside itself, the most that leaves room for a write after it.
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 2, string.Join(" ", Enumerable.Range(1, 7939).Select(index => index.ToString("x32", System.Globalization.CultureInfo.InvariantCulture)))));
            var reading = store.Read();
            Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assume.That(reading.InForce.Room.Named, Is.EqualTo(7940));

            string refused;
            var act = CompactActs.Compact(reading, out refused);
            Assert.That(act, Is.Not.Null, refused);
            var ledger = act.Records.Single();
            Assert.That(ledger.Strings.Keys.Where(name => name.StartsWith("KPG.S.", StringComparison.Ordinal)), Is.EqualTo(new[] { "KPG.S.0001" }));
            Assert.That(ledger.Strings["KPG.S.0001"].Length, Is.EqualTo((7940 * 33) - 1).And.LessThanOrEqualTo(StoreFormat.MaxWritten));
            using (var compacted = CompactActs.Compacted(reading, act, out refused))
            {
                Assert.That(compacted, Is.Not.Null, refused);
                Assert.That(compacted.InForce.Room.Named, Is.EqualTo(1), "the next summary entry names the compaction's alone");
                Assert.That(compacted.InForce.Room.HasRoom, Is.True);
            }
        }

        [Test]
        public void A_store_frozen_for_want_of_room_in_after_is_compacted_into_a_store_with_room()
        {
            // `STORE.md` §643: a frozen store is whole, and its compaction takes every name its
            // summary entry would name.
            var store = new MemoryStore();
            StoreRecords.NearlyFull(store, 0);
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);

                string refused;
                var act = CompactActs.Compact(reading, out refused);
                Assert.That(act, Is.Not.Null, refused);
                using (var compacted = CompactActs.Compacted(reading, act, out refused))
                {
                    Assert.That(compacted, Is.Not.Null, refused);
                    Assert.That(compacted.State, Is.EqualTo(StoreState.Whole), compacted.Reason);
                    Assert.That(compacted.InForce.Room.HasRoom, Is.True);
                }

                act.Forget();
            }
        }

        [Test]
        public void A_store_frozen_for_want_of_an_item_is_not_compacted_since_it_would_still_be_full()
        {
            // `STORE.md` §643: a compaction keeps every item, so it gives no room to a store with
            // no item left, and the press is withheld with why.
            var store = new MemoryStore();
            StoreRecords.NearlyFullOfItems(store, 1);
            StoreSeeds.Revoke(store, new string('c', 64));
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
                Assume.That(reading.InForce.Room.ItemsLeft, Is.EqualTo(0));

                Assert.That(CompactActs.Withheld(reading), Is.EqualTo(CompactActs.StillFull));
            }
        }

        private static void Write(MemoryStore store)
        {
            StoreAct act;
            using (var reading = store.Read())
            {
                string refused;
                act = CompactActs.Compact(reading, out refused);
                Assert.That(act, Is.Not.Null, refused);
            }

            var done = store.Write(new[] { act });
            Assert.That(done.Taken, Is.True, done.Reason);
        }

        /// <summary>The text of the version of `pf`'s row that stands at a node.</summary>
        private static string Standing(StoreReading reading, string node)
        {
            return reading.InForce.VersionsOf("rule:" + node + "/pf").Single().Members[StoreKinds.Doc];
        }

        private static StoreId Id(string hex)
        {
            StoreId identifier;
            Assert.That(StoreId.TryParse(hex, out identifier), Is.True);
            return identifier;
        }
    }
}
