using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The act that keeps the store under a single key among several found, `STORE.md` §649: what
    /// it writes, what it names and when it is refused.
    /// </summary>
    [TestFixture]
    public sealed class KeepActsTests
    {
        private const string Plugin = "0.3.0";

        /// <summary>The nonce the measured model wrote the keep's records with.</summary>
        private const string MeasuredNonce = "eba7c0232998358112636d02b480314b";

        [TestCase(
            "keys: two keys and no keep record, split",
            "kept, the keep record the choice of a store writes under the key kept, over two first stores, naming the other key and in after the stop under it")]
        [TestCase(
            "keys: the earlier store sealed again, then the new key back, both standing",
            "kept, the keep record the choice of a store writes under the key kept, over a store sealed again whose new key came back, naming the new key and in after the stop, the start's keep record, the seal's and the stop under the new key")]
        public void A_keep_writes_the_records_the_measured_model_wrote(string store, string vector)
        {
            // `tests/Shared/StoreRecordVectors.json` holds the stop the keep of the key one writes
            // under the key it sets aside, and the keep record it writes under one, over the stores
            // of `tests/Shared/StoreMeaningVectors.json` of these names: composed again with the
            // measured nonce, the same bytes.
            var stopVector = (JObject)RuleVectors.Records["records"]["kept, the stop the choice of a store writes under each key it sets aside, naming the key kept and nothing in after"];
            var keptVector = (JObject)RuleVectors.Records["records"][vector];
            var one = StoreComposer.KeyName(StoreComposer.BytesOf((string)RuleVectors.Meanings["key"]));
            using (var reading = RuleVectors.Afresh((JObject)RuleVectors.Meanings["meanings"][store]))
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                string refused;
                var act = KeepActs.Keep(reading, one, out refused);
                Assert.That(act, Is.Not.Null, refused);
                Assert.That(act.Keeps, Is.True);
                Assert.That(act.KeyName, Is.EqualTo(one));
                Assert.That(act.Records.Select(record => record.Kind), Is.EqualTo(new[] { StoreKinds.Kept, StoreKinds.Kept }), "a stop, then a keep record");

                var stop = act.Records[0];
                Assert.That(Again(stop, StoreComposer.BytesOf((string)stopVector["key"])).Content, Is.EqualTo((string)stopVector["content"]), "the stop's content");
                Assert.That(Again(stop, StoreComposer.BytesOf((string)stopVector["key"])).Hex, Is.EqualTo((string)stopVector["id"]), "the stop's identifier");

                var kept = act.Records[1];
                Assert.That(
                    kept.Member(StoreKinds.After),
                    Is.EqualTo(string.Join(" ", reading.KeptRead.Concat(new[] { stop.Hex }).OrderBy(id => id, StringComparer.Ordinal))),
                    "every keep record read and the stop of the same write");
                var members = kept.Members.ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
                members[StoreKinds.After] = string.Join(" ", reading.KeptRead.Concat(new[] { (string)stopVector["id"] }).OrderBy(id => id, StringComparer.Ordinal));
                members[StoreKinds.Nonce] = MeasuredNonce;
                var again = StoreRecord.Compose(StoreComposer.BytesOf((string)keptVector["key"]), StoreKinds.Kept, members);
                Assert.That(again.Content, Is.EqualTo((string)keptVector["content"]), "the keep record's content");
                Assert.That(again.Hex, Is.EqualTo((string)keptVector["id"]), "the keep record's identifier");
                act.Forget();
            }
        }

        [Test]
        public void A_keep_names_every_other_key_found_and_leaves_the_key_kept_alone_standing()
        {
            // A chain: Two names Three, so One and Two stand and Three is set aside. A keep of One
            // that named the standing keys alone would set Two aside and let Three stand again
            // (`measured-kept-store` K13); the keep names both.
            var store = Chain();
            using (var reading = store.Read())
            {
                Assert.That(reading.Standing, Has.Count.EqualTo(2), reading.Reason);
                string refused;
                var act = KeepActs.Keep(reading, StoreComposer.KeyName(One), out refused);
                Assert.That(act, Is.Not.Null, refused);
                Assert.That(
                    act.Records.Where(record => record.Member(StoreKinds.Key) != StoreComposer.KeyName(One)).Select(record => record.Member(StoreKinds.Key)),
                    Is.EquivalentTo(new[] { StoreComposer.KeyName(Two), StoreComposer.KeyName(Three) }),
                    "a keep record naming each other key found, standing or set aside");
                Assert.That(KeepActs.Unkept(reading, act, StoreRoom.Line, null), Is.Null);
                var done = store.Write(new[] { act });
                Assert.That(done.Taken, Is.True, done.Reason);
                Assert.That(done.Kept.SetAside, Is.EquivalentTo(new[] { StoreComposer.KeyName(Two), StoreComposer.KeyName(Three) }));
            }

            using (var after = store.Read())
            {
                Assert.That(after.State, Is.EqualTo(StoreState.Whole), after.Reason);
                Assert.That(after.Standing, Is.EqualTo(new[] { StoreComposer.KeyName(One) }), "exactly the key kept stands");
                Assert.That(StoreAuthorities.Served(after), Is.EqualTo(Hex('a')));
            }
        }

        [Test]
        public void A_keep_names_in_after_a_keep_record_known_by_its_deletion_record_alone()
        {
            // A keep record under Two naming One, deleted with a deletion record: read by that
            // record alone, which sets One aside, and named by a later keep of One in `after`, so
            // that it counts for nothing.
            var store = new MemoryStore();
            Put(store, new ComposedStore(One));
            store.Put(StoreRecords.Authority(Two, 'b'));
            var gone = StoreComposer.Record(Two, "kept", "key:" + StoreComposer.KeyName(One), StoreComposer.Content(("after", string.Empty), ("key", StoreComposer.KeyName(One))));
            store.Delete(gone.Identifier);
            using (var reading = store.Read())
            {
                Assert.That(reading.KeptRead, Does.Contain(gone.Hex), "read by its deletion record");
                string refused;
                var act = KeepActs.Keep(reading, StoreComposer.KeyName(One), out refused);
                Assert.That(act.Records[act.Records.Count - 1].Member(StoreKinds.After).Split(' '), Does.Contain(gone.Hex));
                act.Forget();
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_store_stopped_by_a_decision_no_summary_entry_restates_is_not_kept(bool besideAStop)
        {
            // `STORE.md` §649: only a stop a start or a keep wrote is lifted by a keep. Restated
            // by no summary entry, a stop and a revocation stop the store alike, and the record
            // alone tells them apart.
            var store = new MemoryStore();
            var under = new ComposedStore(One);
            under.Add(StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c')))));
            Put(store, under);
            store.Put(StoreRecords.Authority(Two, 'b'));
            if (besideAStop)
            {
                // A stop under each key naming the other, so that both keys stand.
                foreach (var pair in new[] { (One, Two), (Two, One) })
                {
                    var other = StoreComposer.KeyName(pair.Item2);
                    store.Put(StoreComposer.Record(pair.Item1, "kept", "key:" + other, StoreComposer.Content(("after", string.Empty), ("key", other))));
                }
            }

            using (var reading = store.Read())
            {
                var refusal = KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), StoreRoom.Line, null);
                Assert.That(refusal, Is.Not.Null);
                Assert.That(refusal.Kind, Is.EqualTo(KeepRefusal.Stopped));
            }
        }

        [Test]
        public void A_store_stopped_for_damage_outdated_or_with_no_room_under_its_key_is_not_kept()
        {
            // Stopped: a summary entry deleted that nothing in force replaces under One.
            var stopped = new MemoryStore();
            var damaged = new ComposedStore(One);
            damaged.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 7, new string('a', 64)));
            Put(stopped, damaged);
            stopped.Put(StoreRecords.Authority(Two, 'b'));
            using (var reading = stopped.Read())
            {
                var refusal = KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), StoreRoom.Line, null);
                Assert.That(refusal.Kind, Is.EqualTo(KeepRefusal.Stopped));
                Assert.That(refusal.Reason, Does.StartWith("the store is stopped: "));
            }

            // Outdated: a version record of a later format under One.
            var outdated = new MemoryStore();
            Put(outdated, new ComposedStore(One, StoreFormat.Number + 1));
            outdated.Put(StoreRecords.Authority(Two, 'b'));
            using (var reading = outdated.Read())
            {
                var refusal = KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), StoreRoom.Line, null);
                Assert.That(refusal.Kind, Is.EqualTo(KeepRefusal.Outdated));
                Assert.That(refusal.Reason, Does.StartWith("the store is outdated: "));
            }

            // Full: no item left under One for the keep record, which a compaction gives no room.
            var full = new MemoryStore();
            NearlyFullOfItems(full, 0);
            full.Put(StoreRecords.Authority(Two, 'b'));
            using (var reading = full.Read())
            {
                var refusal = KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), StoreRoom.Line, null);
                Assert.That(refusal.Kind, Is.EqualTo(KeepRefusal.Full));
                Assert.That(refusal.Reason, Does.Not.StartWith(KeepRefusal.Full), "the kind is beside the reason, never in front of it");
            }

            // A key found nowhere, and the key that stands alone.
            var whole = new MemoryStore();
            Put(whole, new ComposedStore(One));
            using (var reading = whole.Read())
            {
                var alone = KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), StoreRoom.Line, null);
                Assert.That(alone.Kind, Is.EqualTo(KeepRefusal.Refused));
                Assert.That(alone.Reason, Does.Contain("nothing to set aside"));
                Assert.That(KeepActs.Unkeepable(reading, StoreComposer.KeyName(Two), StoreRoom.Line, null).Reason, Does.Contain("found nowhere"));

                // A single wording for what a keep is refused before it is composed and at its
                // write alike.
                string refused;
                Assert.That(KeepActs.Keep(reading, StoreComposer.KeyName(One), out refused), Is.Null);
                Assert.That(refused, Is.EqualTo(StoreWrite.KeepRefused(reading, StoreComposer.KeyName(One))));
            }
        }

        [Test]
        public void A_keep_whose_write_would_leave_no_entry_holding_the_key_kept_is_refused_as_that()
        {
            // Under Two the only entry holding the key is an authority that a retirement holding
            // no key retires: the keep's write deletes that authority, and no entry would hold the
            // key kept. Refused for that, `StoreWrite.LeavesNoKey`, before anything is written.
            var store = new MemoryStore();
            Put(store, new ComposedStore(One));
            var two = new ComposedStore(Two);
            two.Add(StoreComposer.Record(Two, "retired", "authority:" + Hex('a'), StoreComposer.Content(("authority", Hex('a')))));
            two.Restate(StoreComposer.Item(("authority", Hex('a')), ("kind", "retired")));
            Put(store, two);
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                var refusal = KeepActs.Unkeepable(reading, StoreComposer.KeyName(Two), store.Line, null);
                Assert.That(refusal, Is.Not.Null, "not kept");
                Assert.That(refusal.Kind, Is.EqualTo(KeepRefusal.Refused));
                Assert.That(refusal.Reason, Is.EqualTo(StoreWrite.LeavesNoKey));
            }

            Assert.That(store.Written, Is.Empty, "nothing written");
        }

        [Test]
        public void A_keep_is_planned_over_the_reading_as_if_its_key_were_kept_that_the_caller_holds()
        {
            // The choice of a store reads each store as if its key were kept, and plans that key's
            // keep over the same reading, so a row reads the store under its key once. The answer
            // is the answer of a reading made for the plan alone; a reading under another key is
            // refused, since the plan would be made over the wrong store.
            var store = Chain();
            using (var reading = store.Read())
            using (var one = reading.AsIf(StoreComposer.KeyName(One)))
            using (var two = reading.AsIf(StoreComposer.KeyName(Two)))
            {
                Assert.That(KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), store.Line, one), Is.Null);
                string refused;
                var act = KeepActs.Keep(reading, StoreComposer.KeyName(One), out refused);
                var shared = StoreWrite.Plan(reading, new[] { act }, Plugin, one);
                var own = StoreWrite.Plan(reading, new[] { act }, Plugin);
                Assert.That(shared.Refused, Is.Null, shared.Refused);
                Assert.That(shared.Add.Select(record => record.Kind), Is.EqualTo(own.Add.Select(record => record.Kind)), "the same records");
                Assert.That(shared.Delete, Is.EqualTo(own.Delete), "the same entries deleted");
                Assert.That(shared.Left.Standing, Is.EqualTo(new[] { StoreComposer.KeyName(One) }),
                    "the authority left standing by the write");
                Assert.That(() => StoreWrite.Plan(reading, new[] { act }, Plugin, two), Throws.ArgumentException);
                act.Forget();
            }
        }

        [Test]
        public void No_plan_counts_the_clients_set_aside_and_the_store_that_takes_the_write_counts_them_once()
        {
            // A keep is planned for every row of the choice of a store, and again at the press and
            // at the write; each count reads every store set aside as if its key were kept. The
            // count is the audit line's alone, made once the write is taken.
            var store = Chain();
            var counted = 0;
            using (var reading = store.Read())
            {
                string refused;
                var composed = KeepActs.Keep(reading, StoreComposer.KeyName(One), out refused);
                var key = composed.Key();
                var act = new StoreAct(
                    KeepActs.Name, key, composed.KeyName, composed.Records, null, admitted: read => ++counted * 10, keeps: true);
                Array.Clear(key, 0, key.Length);
                composed.Forget();

                Assert.That(CompactActs.Planned(reading, new[] { act }, Plugin, store.Line).Kept.Clients, Is.Zero, "a plan names no count");
                Assert.That(KeepActs.Unkept(reading, act, store.Line, null), Is.Null);
                Assert.That(counted, Is.Zero, "and counts nothing");

                var done = store.Write(new[] { act });
                Assert.That(done.Taken, Is.True, done.Reason);
                Assert.That(counted, Is.EqualTo(1), "counted once, by the store that took the write");
                Assert.That(done.Kept.Clients, Is.EqualTo(10), "the count the audit's line names");
            }
        }

        [Test]
        public void A_keep_that_would_take_the_last_item_is_refused_as_full()
        {
            // `measured-kept-store` K10: the keep records take the last place of the summary
            // entry's items, and the store kept would have no room for its next write. Refused, the
            // row naming the store full, and nothing written: Start store again is the way out.
            var store = new MemoryStore();
            NearlyFullOfItems(store, 1);
            store.Put(StoreRecords.Authority(Two, 'b'));
            using (var reading = store.Read())
            {
                Assert.That(KeepActs.Unkeepable(reading, StoreComposer.KeyName(One), store.Line, null).Kind, Is.EqualTo(KeepRefusal.Full));
                string refused;
                var act = KeepActs.Keep(reading, StoreComposer.KeyName(One), out refused);
                var write = StoreWrite.Plan(reading, new[] { act }, "0.3.0");
                Assert.That(write.Refused, Is.Not.Null, "the write itself refuses it");
                Assert.That(write.NoRoom, Is.True, "for want of room");
                Assert.That(store.Write(new[] { act }).Taken, Is.False);
                act.Forget();
            }

            Assert.That(store.Written, Is.Empty, "nothing written");
        }

        [Test]
        public void A_key_a_keep_set_aside_is_kept_later_its_stop_restated_and_a_stop_under_the_other()
        {
            // `measured-kept-store` 15.2: under the key set aside the store is stopped by the stop
            // alone, which the later keep restates; the later keep writes a stop under the key it
            // sets aside in its turn, and its keep record names the earlier keep record.
            var store = (JObject)RuleVectors.Meanings["meanings"][
                "kept: two first stores, the store under one kept by a keep record naming two and the stop under two in after"];
            var memory = new MemoryStore();
            foreach (var candidate in RuleVectors.Candidates(store))
            {
                memory.Put(candidate.Identifier, candidate.Versions.Select(Strings).ToArray());
            }

            foreach (var deleted in RuleVectors.Deletions(store))
            {
                memory.Delete(deleted);
            }

            string two;
            string earlier;
            using (var reading = memory.Read())
            {
                two = reading.Found.Single(key => !reading.Standing.Contains(key.Name)).Name;
                earlier = reading.InForce.Records.Single(record => record.Is(StoreKinds.Kept)).Hex;
                Assert.That(KeepActs.Unkeepable(reading, two, memory.Line, null), Is.Null);
                string refused;
                var act = KeepActs.Keep(reading, two, out refused);
                Assert.That(act.Records[act.Records.Count - 1].Member(StoreKinds.After).Split(' '), Does.Contain(earlier), "the earlier keep record named");
                Assert.That(memory.Write(new[] { act }).Taken, Is.True);
            }

            using (var after = memory.Read())
            {
                Assert.That(after.State, Is.EqualTo(StoreState.Whole), after.Reason);
                Assert.That(after.Standing, Is.EqualTo(new[] { two }), "the store set aside stands");
                Assert.That(after.InForce.NotRestated(), Is.Empty, "the stop under it restated");
                using (var one = after.AsIf(after.Found.Single(key => key.Name != two).Name))
                {
                    Assert.That(SplitKept(one), Is.True, "a stop under the key set aside in its turn, and nothing else");
                }
            }
        }

        /// <summary>
        /// A chain of three keys: the store under One, Two's authority and summary entry with a keep
        /// record naming Three, and Three's authority.
        /// </summary>
        internal static MemoryStore Chain()
        {
            var store = new MemoryStore();
            Put(store, new ComposedStore(One));
            var two = new ComposedStore(Two);
            var link = two.Kept(Two, Three);
            two.Restate(KeptItem(link, Three));
            Put(store, two);
            store.Put(StoreRecords.Authority(Three, 'c'));
            return store;
        }

        private static void Put(MemoryStore store, ComposedStore composed)
        {
            using (var reading = composed.Read())
            {
                foreach (var candidate in reading.Candidates)
                {
                    store.Put(candidate.Identifier, candidate.Versions.Select(Strings).ToArray());
                }

                foreach (var deleted in reading.Deletions)
                {
                    store.Delete(deleted);
                }
            }
        }

        private static IReadOnlyDictionary<string, string> Strings(StoreVersion version)
        {
            return version.Names
                .Select((name, at) => new KeyValuePair<string, string>(name, version.Strings.Read(version.Values[at])))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        }

        private static bool SplitKept(StoreReading alone)
        {
            return alone.State == StoreState.Stopped && StoreWrite.StoppedByKeepsAlone(alone);
        }

        /// <summary>A record composed again under a key with the measured nonce.</summary>
        private static StoreRecord Again(StoreRecord record, byte[] key)
        {
            var members = record.Members.ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
            members[StoreKinds.Nonce] = MeasuredNonce;
            return StoreRecord.Compose(key, record.Kind, members);
        }
    }
}
