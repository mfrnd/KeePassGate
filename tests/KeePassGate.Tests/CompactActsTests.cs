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
    [Category(Batches.Second)]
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
                Assert.That(CompactActs.Names(reading.InForce), Is.EquivalentTo(named),
                    "every summary entry present and every deleted summary entry");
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
        public void A_compaction_names_every_version_a_version_names_and_a_version_written_after_it_names_only_what_it_replaces()
        {
            // `STORE.md` §617 and §643, the versions' lists trimmed: a row set three times names
            // its two earlier versions in `after`. The compaction's ledger names them, and nothing
            // is left to compact; the row set again names only the version it replaces, which a
            // ledger does not name yet, so a compaction has something to do again.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            var node = new string('b', 32);
            var row = "rule:" + node + "/pf";
            StoreSeeds.Rule(store, node, ("pf", "R"));
            StoreSeeds.Rule(store, node, ("pf", "RU"));
            StoreSeeds.Rule(store, node, ("pf", "RUD"));
            IReadOnlyList<string> earlier;
            string standing;
            using (var reading = store.Read())
            {
                var version = reading.InForce.VersionsOf(row).Single();
                standing = version.Id;
                earlier = version.After.Split(' ');
                Assert.That(earlier, Has.Count.EqualTo(2), "the two versions the third replaced");
            }

            Write(store);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(earlier.All(reading.InForce.Ledger.Replaced), Is.True, "the ledger names what the version names in after");
                Assert.That(reading.InForce.VersionsOf(row).Select(version => version.Id), Is.EqualTo(new[] { standing }), "nothing is rewritten at a compaction");
                string refused;
                Assert.That(CompactActs.Compact(reading, out refused), Is.Null);
                Assert.That(refused, Is.EqualTo(CompactActs.Nothing), "nothing left to compact");
            }

            StoreSeeds.Rule(store, node, ("pf", "R"));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.VersionsOf(row).Single().After, Is.EqualTo(standing), "the version it replaces, and nothing the ledger names");
                Assert.That(CompactActs.Withheld(reading), Is.Null, "a version names what no ledger names, which a compaction moves");
            }
        }

        [Test]
        public void A_compaction_leaves_a_version_that_a_version_of_another_object_names_standing()
        {
            // `STORE.md` §617: a version replaces only versions of its own object, and a ledger
            // names what a version replaces. A rule of another node a ledger names is gone, and
            // the group above it grants there again.
            // A version of another node this copy does not hold is told by its place, and left out
            // as well: a merge can bring it.
            var row = "rule:" + new string('c', 32) + "/pf";
            var ownRow = "rule:" + new string('b', 32) + "/pf";
            var nowhere = StoreComposer.RuleVersion(One, ownRow, "row:RU").Hex;
            var elsewhere = StoreComposer.RuleVersion(One, "rule:" + new string('d', 32) + "/pf", "off:R").Hex;
            var store = new ComposedStore(One);
            var other = store.Add(StoreComposer.RuleVersion(One, row, "off:R"));
            var after = new[] { nowhere, other.Hex, elsewhere }.OrderBy(id => id, StringComparer.Ordinal).ToArray();
            var naming = store.Add(StoreComposer.RuleVersion(One, ownRow, "row:R", after));
            store.RestateAll(new[]
            {
                StoreComposer.RuleVersionItem(other, row, "off:R"),
                StoreComposer.RuleVersionItem(naming, ownRow, "row:R", after),
            });
            var reading = store.Read();
            string refused;
            var act = CompactActs.Compact(reading, out refused);
            Assert.That(act, Is.Not.Null, refused);

            var compacted = Applied(reading, StoreWrite.Plan(reading, new[] { act }, "0.3.0"));

            Assert.That(compacted.State, Is.EqualTo(StoreState.Whole), compacted.Reason);
            Assert.That(compacted.InForce.Ledger.Replaced(nowhere), Is.True, "a version of its own row that nothing carries is taken into the ledger");
            Assert.That(compacted.InForce.Ledger.Replaced(other.Hex), Is.False);
            Assert.That(compacted.InForce.Ledger.Replaced(elsewhere), Is.False);
            Assert.That(compacted.InForce.VersionsOf(row).Select(version => version.Id), Is.EqualTo(new[] { other.Hex }), "the other node's rule stands");
            Assert.That(CompactActs.Compact(compacted, out refused), Is.Null, "and is no reason to compact again");
        }

        [Test]
        public void An_answer_to_a_renewal_written_after_a_compaction_names_only_what_it_replaces()
        {
            // `STORE.md` §618 and §617: a refusal, a lift and a refusal again of a client's renewals
            // name what each replaces; after the compaction the next answer names only the answer
            // it replaces.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            var client = new string('c', 64);
            var answer = RenewalText.ObjectOf(client);
            StoreSeeds.Refuse(store, client, RenewalRefusal.Forever());
            StoreSeeds.Lift(store, client);
            StoreSeeds.Refuse(store, client, RenewalRefusal.Forever());
            string standing;
            using (var reading = store.Read())
            {
                var version = reading.InForce.VersionsOf(answer).Single();
                standing = version.Id;
                Assert.That(version.After.Split(' '), Has.Length.EqualTo(2), "the lift and the refusal before it");
            }

            Write(store);
            StoreSeeds.Lift(store, client);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.VersionsOf(answer).Single().After, Is.EqualTo(standing), "the refusal it lifts, and nothing the ledger names");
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
            Assert.That(done.LeftOut, Is.EqualTo(new[] { CompactActs.Name + ": the store is started again, which sets aside the store it was pressed for" }));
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
            // `STORE.md` §643: a compaction moves no item here, so it gives no room to a store
            // with no item left, and the press is withheld with why.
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

        [Test]
        public void A_write_of_the_plugin_s_own_at_the_line_compacts_first_in_the_same_write()
        {
            // `STORE.md` §643: the compaction composed over the write's own reading and written
            // first, a single write with a single summary entry naming nothing.
            var store = new MemoryStore { Line = 2 };
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            IReadOnlyCollection<string> named;
            using (var reading = store.Read())
            {
                Assume.That(reading.InForce.Room.Named, Is.EqualTo(2));
                named = CompactActs.Names(reading.InForce).ToList();
            }

            var writes = store.Writes;
            StoreSeeds.Name(store, "pg");

            Assert.That(store.Writes, Is.EqualTo(writes + 1), "a single write");
            Assert.That(store.CompactedFirst, Is.EqualTo(1));
            Assert.That(store.LastPlan.Compacted.Automatic, Is.True);
            Assert.That(store.LastPlan.Taken.Select(act => act.Name), Is.EqualTo(new[] { CompactActs.Name, ProfileActs.AddName }), "the compaction first");
            Assert.That(store.LastPlan.Add.Count(record => record.Kind == StoreKinds.Head), Is.EqualTo(1), "a single summary entry");
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Heads.Single().Form.Member("after"), Is.Empty, "the summary entry names nothing");
                Assert.That(reading.InForce.Ledger.Names().Select(identifier => identifier.ToString()), Is.EquivalentTo(named));
                Assert.That(reading.InForce.Room.Named, Is.EqualTo(1));
                Assert.That(KeePassGate.Acl.ProfileNames.Of(reading).Names, Is.EqualTo(new[] { "pf", "pg" }), "the act written");
            }

            // The next write is below the line again, and compacts nothing.
            StoreSeeds.Name(store, "ph");
            Assert.That(store.CompactedFirst, Is.EqualTo(1));
            Assert.That(store.LastPlan.Compacted, Is.Null);
        }

        [Test]
        public void A_write_below_the_line_and_a_write_that_does_not_apply_compact_nothing()
        {
            var store = new MemoryStore { Line = 4 };
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            StoreSeeds.Name(store, "pg");
            Assert.That(store.CompactedFirst, Is.Zero, "the line not reached");

            using (var reading = store.Read())
            {
                Assume.That(reading.InForce.Room.Named, Is.EqualTo(3), "below the line of 4");

                // An act whose ground went is left out, and a write of nothing writes no compaction.
                var named = ProfileActs.Add(reading, "ph");
                var key = named.Key();
                var gone = new StoreAct(named.Name, key, named.Against, named.Records, ground => "its ground went");
                Array.Clear(key, 0, key.Length);
                var write = CompactActs.Planned(reading, new[] { gone }, "0.3.0", 3);
                Assert.That(write.Refused, Is.EqualTo(named.Name + ": its ground went"));
                Assert.That(write.Compacted, Is.Null);
                named.Forget();
                gone.Forget();
            }
        }

        [Test]
        public void A_write_with_nothing_left_to_write_compacts_nothing_at_the_line()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreAct act;
            using (var reading = store.Read())
            {
                act = ProfileActs.Add(reading, "pf");
            }

            Assert.That(store.Write(new[] { act }).Taken, Is.True);
            using (var reading = store.Read())
            {
                var write = CompactActs.Planned(reading, new[] { act }, "0.3.0", 1);
                Assert.That(write.Refused, Is.Null);
                Assert.That(write.Empty, Is.True, "the store holds the act's record");
                Assert.That(write.Compacted, Is.Null);
            }

            act.Forget();
        }

        [Test]
        public void A_compaction_pressed_beside_acts_is_the_compaction_of_their_write()
        {
            var store = new MemoryStore { Line = 2 };
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            Assume.That(store.CompactedFirst, Is.EqualTo(0));
            StoreAct compaction;
            StoreAct name;
            using (var reading = store.Read())
            {
                Assume.That(reading.InForce.Room.Named, Is.GreaterThanOrEqualTo(2));
                string refused;
                compaction = CompactActs.Compact(reading, out refused);
                name = ProfileActs.Add(reading, "pg");
            }

            var done = store.Write(new[] { compaction, name });
            Assert.That(done.Taken, Is.True, done.Reason);
            Assert.That(done.Acts, Is.EqualTo(new[] { compaction, name }), "no second compaction");
            Assert.That(done.Compacted.Automatic, Is.False);
            Assert.That(store.CompactedFirst, Is.Zero);
        }

        [Test]
        public void A_store_full_for_want_of_names_is_compacted_by_a_write_of_the_plugin_s_own_and_the_write_taken()
        {
            // `STORE.md` §643 and §656: a frozen store is whole and past every line, and its
            // compaction gives the write room.
            var store = new MemoryStore();
            StoreRecords.NearlyFull(store, 0);
            StoreAct revocation;
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
                Assume.That(StoreWrite.Plan(reading, new[] { AdmissionActs.Revoke(reading, Hex('c')) }, "0.3.0").NoRoom, Is.True, "the write alone has no room");
                revocation = AdmissionActs.Revoke(reading, Hex('c'));
            }

            var done = store.Write(new[] { revocation });

            Assert.That(done.Taken, Is.True, done.Reason);
            Assert.That(done.Compacted.Automatic, Is.True);
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Taken(StoreKinds.Revoked), Does.Contain(Hex('c')));
            }
        }

        [Test]
        public void A_compaction_writes_an_item_for_each_statement_its_ledger_cannot_carry_beside_another()
        {
            // Two copies compacted apart, the first knowing the statement by its deletion record
            // alone and the second holding its record: the two ledgers carry differing statements
            // under a single identifier, and the compaction folds both.
            var record = Withdrawn(Hex('c'), Hex('d'), null);
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            store.Put(StoreComposer.Ledger(One, Array.Empty<string>(), new (string, string, string, string)[] { (record.Hex, Hex('c'), string.Empty, null) }));
            store.Put(StoreComposer.Ledger(One, Array.Empty<string>(), new (string, string, string, string)[] { (record.Hex, Hex('c'), Hex('d'), null) }));
            store.Delete(record.Identifier);
            store.Put(Head(One, 1, string.Empty));

            Write(store);

            store.ClearDeletions();
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.Ledger.Present.Single().Form.Carried, Is.Empty);
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(new[] { Hex('c') }), "taken away with no deletion record left");
                Assert.That(
                    reading.InForce.StatementsOf(Hex('c')).Select(statement => statement.Names(Hex('d'))),
                    Is.EquivalentTo(new[] { true, false }),
                    "both statements, the one that names the renewal among them");
            }
        }

        [Test]
        public void A_store_full_for_want_of_an_item_refuses_a_write_of_the_plugin_s_own_as_before_and_compacts_nothing()
        {
            var store = new MemoryStore { Line = 1 };
            StoreRecords.NearlyFullOfItems(store, 1);
            StoreSeeds.Revoke(store, new string('c', 64));
            Assume.That(store.CompactedFirst, Is.Zero, "the revocation's write had nothing to compact");
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
            }

            var writes = store.Writes;
            StoreAct revocation;
            using (var reading = store.Read())
            {
                revocation = AdmissionActs.Revoke(reading, new string('e', 64));
            }

            var done = store.Write(new[] { revocation });
            Assert.That(done.Taken, Is.False);
            Assert.That(store.Writes, Is.EqualTo(writes), "nothing written");
        }

        [Test]
        public void A_compaction_carries_every_statement_in_force_and_the_summary_entry_after_it_holds_no_item_for_them()
        {
            // `STORE.md` §611 and §643: the statement of a record present, of an item alone and of
            // a deletion record nothing answers for, each carried once by the ledger, which a
            // summary entry after it restates by no item; the record stays where it is.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            store.Put(StoreComposer.Record(One, "client", "client:" + Hex('9'), StoreComposer.Content(("certificate", Hex('e')), ("client", Hex('9')))));
            var record = Withdrawn(Hex('c'), Hex('d'), null);
            store.Put(record);
            var alone = Withdrawn(Hex('d'), string.Empty, Hex('c'));
            var told = Withdrawn(Hex('e'), Hex('f'), null);
            store.Delete(told.Identifier);
            store.Put(Head(One, 1, string.Empty, ItemOf(record), ItemOf(alone)));

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.Movable, Is.EqualTo(3), "a statement of a record, of an item alone and of a deletion record");
            }

            Write(store);

            using (var reading = store.Read())
            {
                var inForce = reading.InForce;
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(
                    inForce.Ledger.Present.Single().Form.Carried.Select(statement => statement.Id + " " + statement.Certificate + " " + statement.Renewed + " " + statement.From),
                    Is.EquivalentTo(new[]
                    {
                        record.Hex + " " + Hex('c') + " " + Hex('d') + " ",
                        alone.Hex + " " + Hex('d') + "  " + Hex('c'),
                        told.Hex + " " + Hex('e') + "  ",
                    }),
                    "every statement in force, each as its carrier held it, a deletion record's naming nothing");
                Assert.That(inForce.Heads.Single().Form.Items.Where(item => item.Kind == StoreKinds.Withdrawn), Is.Empty, "no item for what the ledger carries");
                Assert.That(inForce.Records.Where(found => found.Is(StoreKinds.Withdrawn)).Select(found => found.Hex), Is.EqualTo(new[] { record.Hex }), "the record stays");
                Assert.That(inForce.Ledger.Replaced(record.Hex), Is.False, "and is named by no ledger");
                Assert.That(inForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(new[] { Hex('c'), Hex('d'), Hex('e') }));
                Assert.That(inForce.Room.Movable, Is.Zero);

                string refused;
                Assert.That(CompactActs.Compact(reading, out refused), Is.Null, "nothing left to compact");
                Assert.That(refused, Is.EqualTo(CompactActs.Nothing));
            }

            // A statement written after the compaction is a record with its item, and a compaction
            // has something to do again: carrying it.
            StoreSeeds.TakeAway(store, Hex('b'));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Heads.Single(head => head.InForce && !reading.InForce.Ledger.Replaced(head.Hex)).Form.Items.Count(item => item.Kind == StoreKinds.Withdrawn), Is.EqualTo(1), "the item of the statement no ledger carries");
                Assert.That(reading.InForce.Room.Movable, Is.EqualTo(1));
                string refused;
                var act = CompactActs.Compact(reading, out refused);
                Assert.That(act, Is.Not.Null, refused);
                Assert.That(act.Records.Single().Carried.Select(statement => statement.Id), Is.EquivalentTo(new[] { record.Hex, alone.Hex, told.Hex }.Concat(reading.InForce.Records.Where(found => found.Is(StoreKinds.Withdrawn) && found.Form.Member(StoreKinds.Certificate) == Hex('b')).Select(found => found.Hex))), "the new ledger carries everything the folded ledger did, and the statement after it");
                act.Forget();
            }
        }

        [Test]
        public void A_store_whose_items_reach_the_share_with_statements_among_them_is_compacted_by_a_write_of_the_plugin_s_own()
        {
            // `STORE.md` §643: the items have reached the share at which the store compacts itself,
            // and a compaction moves statements out of them, so the next write compacts first.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var half = (StoreFormat.MaxItems * StoreRoom.CompactsAt / 100) + 1;
            store.Put(Head(One, 1, string.Empty, Enumerable.Range(0, half)
                .Select(index => StoreComposer.Item(
                    ("certificate", index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)),
                    ("id", index.ToString("x32", System.Globalization.CultureInfo.InvariantCulture)),
                    ("kind", "withdrawn"),
                    ("renewed", string.Empty)))
                .ToArray()));
            using (var reading = store.Read())
            {
                Assume.That(reading.InForce.Room.Named, Is.LessThan(StoreRoom.Line), "the names far below their line");
                Assert.That(reading.InForce.Room.ItemsDue, Is.True);
                Assert.That(reading.InForce.Room.CompactsFirst, Is.True);
            }

            StoreSeeds.Name(store, "pf");

            Assert.That(store.CompactedFirst, Is.EqualTo(1));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.Items, Is.LessThan(10), "the statements moved into the ledger");
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Has.Count.EqualTo(half));
                Assert.That(reading.InForce.Room.ItemsDue, Is.False);
            }
        }

        [Test]
        public void A_store_whose_items_a_compaction_keeps_reach_the_share_compacts_at_no_certificate_given_up()
        {
            // `STORE.md` §643: the retirements a compaction keeps have reached the share, so a
            // compaction would leave the items past it. Each certificate given up adds a statement
            // a compaction moves, and no write compacts first, which would write the whole ledger
            // again at every statement.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            store.Put(Head(One, 1, string.Empty, Retirements(StoreFormat.MaxItems * StoreRoom.CompactsAt / 100)));

            foreach (var certificate in new[] { 'b', 'c', 'd' })
            {
                StoreSeeds.TakeAway(store, Hex(certificate));
                using (var reading = store.Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                    Assert.That(reading.InForce.Room.ItemsFull, Is.GreaterThanOrEqualTo(StoreRoom.CompactsAt));
                    Assert.That(reading.InForce.Room.Movable, Is.GreaterThan(0), "the statements a compaction would move");
                    Assert.That(reading.InForce.Room.ItemsDue, Is.False, "after the certificate " + certificate + " given up");
                    Assert.That(reading.InForce.Room.CompactsFirst, Is.False);
                }
            }

            Assert.That(store.CompactedFirst, Is.Zero);
        }

        [Test]
        public void A_store_full_of_items_a_compaction_keeps_beside_a_statement_compacts_at_a_certificate_given_up_and_takes_it()
        {
            // `STORE.md` §643 and §656: past the share the items kept call for no compaction, but
            // a store with no item left beside a statement a compaction moves is given room by
            // the next write of the plugin's own, which compacts first and is taken.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            store.Put(Head(One, 1, Hex('9').Substring(0, 32), Statements(1).Concat(Retirements(StoreFormat.MaxItems - 2)).ToArray()));
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
                Assume.That(CompactActs.Frozen(reading), Is.False, "a compaction gives it room");
                Assert.That(reading.InForce.Room.ItemsDue, Is.True);
            }

            StoreSeeds.TakeAway(store, Hex('b'));

            Assert.That(store.CompactedFirst, Is.EqualTo(1));
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Does.Contain(Hex('b')));
            }
        }

        [Test]
        public void A_store_whose_items_a_compaction_keeps_are_below_the_share_compacts_at_a_certificate_given_up_and_not_at_the_next()
        {
            // `STORE.md` §643: the retirements below the share and the statements bringing the items
            // past it. The certificate given up compacts first, which brings the items back under
            // the share, and the next certificate given up compacts nothing.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var kept = (StoreFormat.MaxItems * StoreRoom.CompactsAt / 100) - 1000;
            store.Put(Head(One, 1, string.Empty, Retirements(kept).Concat(Statements(1100)).ToArray()));
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.Room.ItemsFull, Is.GreaterThanOrEqualTo(StoreRoom.CompactsAt));
                Assert.That(reading.InForce.Room.ItemsDue, Is.True);
            }

            StoreSeeds.TakeAway(store, Hex('b'));

            Assert.That(store.CompactedFirst, Is.EqualTo(1));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.ItemsFull, Is.LessThan(StoreRoom.CompactsAt), "the items back under the share");
                Assert.That(reading.InForce.Room.ItemsDue, Is.False);
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Has.Count.EqualTo(1101));
            }

            StoreSeeds.TakeAway(store, Hex('c'));

            Assert.That(store.CompactedFirst, Is.EqualTo(1), "the next certificate given up compacts nothing");
        }

        [Test]
        public void A_store_whose_items_a_compaction_keeps_are_past_the_share_gathers_statements_to_the_ceiling_and_compacts_at_the_write_there()
        {
            // `STORE.md` §643 and §656: the retirements past the share and below the ceiling, so a
            // certificate given up compacts nothing while an item is left, and the statements
            // gather as items. The write that fills the last item name is taken alone; the store
            // then has no item left, a client's write into it is not answered frozen, and the next
            // write of the plugin's own compacts first, moving every statement gathered, and is
            // taken.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var kept = (StoreFormat.MaxItems * StoreRoom.CompactsAt / 100) + 1000;
            var gathering = new[] { 'b', 'c', 'd' };
            var statements = StoreFormat.MaxItems - 1 - kept - gathering.Length;
            store.Put(Head(One, 1, string.Empty, Retirements(kept).Concat(Statements(statements)).ToArray()));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.Items, Is.EqualTo(StoreFormat.MaxItems - gathering.Length), "the item format, the retirements and the statements");
                Assert.That(reading.InForce.Room.Items - reading.InForce.Room.Movable, Is.EqualTo(kept + 1), "the items a compaction keeps, past the share");
            }

            foreach (var certificate in gathering)
            {
                StoreSeeds.TakeAway(store, Hex(certificate));
                Assert.That(store.CompactedFirst, Is.Zero, "after the certificate " + certificate + " given up");
            }

            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.Room.Items, Is.EqualTo(StoreFormat.MaxItems), "the statements gathered as items to the ceiling");
                Assert.That(reading.InForce.Room.ItemsLeft, Is.Zero);
                Assert.That(CompactActs.Frozen(reading), Is.False, "a compaction gives it room");
                Assert.That(reading.InForce.Room.ItemsDue, Is.True);
            }

            StoreSeeds.TakeAway(store, Hex('e'));

            Assert.That(store.CompactedFirst, Is.EqualTo(1), "the write at the ceiling compacts first");
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.Items, Is.EqualTo(kept + 2), "every statement gathered moved into the ledger, the write's own an item");
                Assert.That(reading.InForce.Room.Movable, Is.EqualTo(1));
                Assert.That(reading.InForce.Room.ItemsDue, Is.False);
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Has.Count.EqualTo(statements + gathering.Length + 1));
                Assert.That(CompactActs.Frozen(reading), Is.False);
            }
        }

        [TestCase("names", null)]
        [TestCase("items", CompactActs.StillFull)]
        [TestCase("names and items", CompactActs.StillFull)]
        [TestCase("names and the key", StoreWrite.LeavesNoKey)]
        [TestCase("items and nothing to compact", CompactActs.Nothing)]
        [TestCase("items of statements", null)]
        [TestCase("items, a single of them a statement", null)]
        public void Whether_a_client_s_write_is_answered_frozen_is_judged_as_the_compaction_composed_would_judge_it(string wanting, string expected)
        {
            // `STORE.md` §643 and §656: judged from what the reading counts and the key guard,
            // with nothing composed, and the same answer as the compaction composed, planned and
            // applied over a frozen store of each kind, `CompactActs.Withheld`.
            var store = new MemoryStore();
            var many = string.Join(" ", Enumerable.Range(0, 7941).Select(index => index.ToString("x32", System.Globalization.CultureInfo.InvariantCulture)));
            var retired = Enumerable.Range(0, StoreFormat.MaxItems - 1)
                .Select(index => StoreComposer.Item(("authority", index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)), ("kind", "retired")))
                .ToArray();
            var statements = Enumerable.Range(0, StoreFormat.MaxItems - 1)
                .Select(index => StoreComposer.Item(
                    ("certificate", index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)),
                    ("id", index.ToString("x32", System.Globalization.CultureInfo.InvariantCulture)),
                    ("kind", "withdrawn"),
                    ("renewed", string.Empty)))
                .ToArray();
            store.Put(StoreRecords.Authority(One, 'a'));
            switch (wanting)
            {
                case "names":
                    store.Put(Head(One, 1, many));
                    break;
                case "items":
                    store.Put(Head(One, 1, Hex('9').Substring(0, 32), retired));
                    break;
                case "names and items":
                    store.Put(Head(One, 1, many, retired));
                    break;
                case "names and the key":
                    // The retirement of the only authority, holding no store key, as a retirement
                    // put by hand: the authority goes with the compaction's write.
                    store.Put(StoreComposer.Record(One, "retired", "authority:" + Hex('a'), StoreComposer.Content(("authority", Hex('a')))));
                    store.Put(Head(One, 1, many, StoreComposer.Item(("authority", Hex('a')), ("kind", "retired"))));
                    break;
                case "items of statements":
                    // Every item a statement a compaction moves into its ledger, `STORE.md` §611.
                    store.Put(Head(One, 1, Hex('9').Substring(0, 32), statements));
                    break;
                case "items, a single of them a statement":
                    // The retirements kept and the single statement moved, which leaves the room
                    // of a single item.
                    store.Put(Head(One, 1, Hex('9').Substring(0, 32), statements.Take(1).Concat(retired.Skip(1)).ToArray()));
                    break;
                default:
                    store.Put(Head(One, 1, string.Empty, retired));
                    break;
            }

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
                Assume.That(CompactActs.Withheld(reading), Is.EqualTo(expected), "the compaction composed");

                Assert.That(CompactActs.LeftWithoutRoom(reading), Is.EqualTo(expected));
                Assert.That(CompactActs.Frozen(reading), Is.EqualTo(expected != null));
            }
        }

        [Test]
        public void A_Create_over_a_store_whose_compaction_alone_would_leave_no_key_is_written_with_the_compaction()
        {
            // `measured-auto-compaction` 7: in histories where the compaction alone would leave no
            // entry holding the store key and Create's own authority holds it, the model writes the
            // Create alone. The plan holds the key over the whole write, so the product writes both;
            // the store it leaves answers as the Create alone leaves it.
            // Beside the retirement, an admission, a revocation, a name and a rule, so that the two
            // stores are held to what each answers of every kind a client reaches.
            var store = new ComposedStore(One);
            store.Add(StoreComposer.Record(One, "retired", "authority:" + Hex('a'), StoreComposer.Content(("authority", Hex('a')))));
            store.Add(StoreComposer.Record(One, "client", "client:" + Hex('c'), StoreComposer.Content(("certificate", Hex('e')), ("client", Hex('c')))));
            store.Add(StoreComposer.Record(One, "revoked", "client:" + Hex('d'), StoreComposer.Content(("client", Hex('d')))));
            store.Add(StoreComposer.Record(One, "profile", "profile:pf", StoreComposer.Content(("after", string.Empty), ("name", "pf"))));
            var rule = StoreComposer.RowObject(new string('1', 32), "pf");
            var version = store.Add(StoreComposer.RuleVersion(One, rule, "row:R"));
            store.RestateAll(new[]
            {
                StoreComposer.Item(("authority", Hex('a')), ("kind", "retired")),
                StoreComposer.Item(("client", Hex('d')), ("kind", "revoked")),
                StoreComposer.RuleVersionItem(version, rule, "row:R"),
            });
            var reading = store.Read();
            Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assume.That(CompactActs.Withheld(reading), Is.EqualTo(StoreWrite.LeavesNoKey), "the compaction alone would leave no entry holding the key");

            var key = (byte[])reading.InForce.Key.Bytes.Clone();
            var id = Hex('b');
            var create = new StoreAct("Create", key, reading.InForce.Key.Name, new[]
            {
                StoreRecord.Compose(key, StoreKinds.Authority, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { StoreKinds.Id, id },
                    { StoreKinds.StoreKey, KeePassGate.Hex.Of(key) },
                }),
            }, null);
            Array.Clear(key, 0, key.Length);

            var alone = StoreWrite.Plan(reading, new[] { create }, "0.3.0");
            var both = CompactActs.Planned(reading, new[] { create }, "0.3.0", reading.InForce.Room.Named);

            Assert.That(alone.Refused, Is.Null, alone.Refused);
            Assert.That(both.Refused, Is.Null, both.Refused);
            Assert.That(both.Compacted, Is.Not.Null, "the compaction written");
            Assert.That(both.Compacted.Automatic, Is.True);
            Assert.That(both.Taken.Select(act => act.Name), Is.EqualTo(new[] { CompactActs.Name, "Create" }));
            using (var afterAlone = Applied(reading, alone))
            using (var afterBoth = Applied(reading, both))
            {
                Assert.That(afterBoth.State, Is.EqualTo(afterAlone.State), afterBoth.Reason);
                Assert.That(StoreAuthorities.Served(afterBoth), Is.EqualTo(id).And.EqualTo(StoreAuthorities.Served(afterAlone)), "the same authority served");
                Assert.That(afterBoth.InForce.Room.Named, Is.EqualTo(1), "and the store compacted");

                Assert.That(Admitted(afterBoth), Is.EqualTo(new[] { Hex('c') }).And.EqualTo(Admitted(afterAlone)), "the same admissions");
                Assert.That(afterBoth.InForce.Taken(StoreKinds.Revoked), Is.EquivalentTo(new[] { Hex('d') }).And.EquivalentTo(afterAlone.InForce.Taken(StoreKinds.Revoked)), "the same revocations");
                Assert.That(ProfileNames.Of(afterBoth).Names, Is.EqualTo(new[] { "pf" }).And.EqualTo(ProfileNames.Of(afterAlone).Names), "the same names");
                Assert.That(Docs(afterBoth, rule), Is.EqualTo(new[] { "row:R" }).And.EqualTo(Docs(afterAlone, rule)), "the same rule");
            }

            create.Forget();
        }

        /// <summary>The client keys of the admissions in force, in order.</summary>
        private static IReadOnlyList<string> Admitted(StoreReading reading)
        {
            return reading.InForce.Admissions
                .Select(admission => admission.Form.Member(StoreKinds.ClientMember))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The grants of every standing version of this rule's object.</summary>
        private static IReadOnlyList<string> Docs(StoreReading reading, string rule)
        {
            return reading.InForce.VersionsOf(rule).Select(standing => standing.Members[StoreKinds.Doc]).ToList();
        }

        private static StoreReading Applied(StoreReading reading, StoreWrite write)
        {
            var applied = write.Applied(reading.Candidates, reading.Deletions);
            return StoreReading.Afresh(applied.Key, applied.Value);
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

        /// <summary>A record of kind `withdrawn` under <see cref="One"/>, holding `from` where a `from` is given.</summary>
        private static StoreComposer.Composed Withdrawn(string certificate, string renewed, string from)
        {
            var members = new List<(string Name, string Value)> { ("certificate", certificate), ("renewed", renewed) };
            if (from != null)
            {
                members.Add(("from", from));
            }

            return StoreComposer.Record(One, "withdrawn", "certificate:" + certificate, StoreComposer.Content(members.ToArray()));
        }

        /// <summary>Items of retirements of authorities no store holds, which a compaction keeps.</summary>
        private static string[] Retirements(int count)
        {
            return Enumerable.Range(0, count)
                .Select(index => StoreComposer.Item(("authority", index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)), ("kind", "retired")))
                .ToArray();
        }

        /// <summary>
        /// Items of statements of certificates taken away with no record, each under an identifier
        /// of its own and from the retirements' authorities apart, which a compaction moves.
        /// </summary>
        private static string[] Statements(int count)
        {
            return Enumerable.Range(0, count)
                .Select(index => StoreComposer.Item(
                    ("certificate", (index + 0x100000).ToString("x64", System.Globalization.CultureInfo.InvariantCulture)),
                    ("id", (index + 0x100000).ToString("x32", System.Globalization.CultureInfo.InvariantCulture)),
                    ("kind", "withdrawn"),
                    ("renewed", string.Empty)))
                .ToArray();
        }

        /// <summary>The item that restates a record of kind `withdrawn`, with its identifier.</summary>
        private static string ItemOf(StoreComposer.Composed record)
        {
            var content = Newtonsoft.Json.Linq.JObject.Parse(record.Strings[StoreComposer.Data]);
            var members = new List<(string Name, string Value)>
            {
                ("certificate", (string)content["certificate"]),
                ("id", record.Hex),
                ("kind", "withdrawn"),
                ("renewed", (string)content["renewed"]),
            };
            if (content["from"] != null)
            {
                members.Add(("from", (string)content["from"]));
            }

            return StoreComposer.Item(members.ToArray());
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
