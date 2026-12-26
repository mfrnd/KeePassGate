using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Store;
using KeePassGate.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Which key stands, `STORE.md` §649: a second key, and the keep records, their items and the
    /// deletion records that set a key aside.
    /// </summary>
    [TestFixture]
    public sealed class StoreReadingKeysTests
    {
        [Test]
        public void Records_under_a_second_key_split_the_store_whether_found_in_an_authority_or_a_retirement()
        {
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            Assert.That(store.Read().State, Is.EqualTo(StoreState.Split));

            store = new ComposedStore(One);
            store.Add(StoreComposer.Record(
                Two, "retired", "authority:" + Hex('b'),
                StoreComposer.Content(("authority", Hex('b')), ("storeKey", StoreComposer.HexOf(Two)))));
            Assert.That(store.Read().State, Is.EqualTo(StoreState.Split));
        }

        [Test]
        public void A_retirement_told_by_a_deletion_record_is_answered_after_the_keys_were_overwritten()
        {
            // The gate asks a reading handed out whether the authority it served last is retired,
            // `STORE.md` §656, and a hold that lapsed may have overwritten the keys by then.
            var versions = new StoreVersions();
            var served = StoreRecords.Authority(One, 'b');
            var other = StoreRecords.Authority(One, 'c');
            var retirement = StoreComposer.Record(One, "retired", "authority:" + Hex('b'), StoreComposer.Content(("authority", Hex('b'))));
            var kept = new StoreKept();
            var reading = StoreReading.Of(
                new[] { versions.Candidate(StoreRecords.Authority(One, 'a')) }, new[] { retirement.Identifier }, null, kept);

            kept.Clear();

            Assert.That(reading.Retires(Hex('b'), served.Hex), Is.True, "told by the deletion record of its retirement");
            Assert.That(reading.Retires(Hex('c'), other.Hex), Is.False);
        }

        [Test]
        public void A_key_found_beside_a_deletion_record_naming_its_carrier_is_still_found()
        {
            var store = new ComposedStore(One);
            var second = store.Add(StoreRecords.Authority(Two, 'b'));
            store.Delete(second);

            Assert.That(store.Read().State, Is.EqualTo(StoreState.Split));
        }

        [Test]
        public void A_keep_record_its_item_and_its_deletion_record_each_set_a_key_aside()
        {
            var byRecord = new ComposedStore(One);
            byRecord.Add(StoreRecords.Authority(Two, 'b'));
            var kept = byRecord.Kept(One, Two);
            byRecord.Restate(KeptItem(kept, Two));
            Assert.That(byRecord.Read().State, Is.EqualTo(StoreState.Whole), "a keep record");

            var byItem = new ComposedStore(One);
            byItem.Add(StoreRecords.Authority(Two, 'b'));
            byItem.Restate(StoreComposer.Item(("after", string.Empty), ("id", new string('7', 32)), ("key", StoreComposer.KeyName(Two)), ("kind", "kept")));
            Assert.That(byItem.Read().State, Is.EqualTo(StoreState.Whole), "its item in a summary entry");

            var byDeletion = new ComposedStore(One);
            byDeletion.Add(StoreRecords.Authority(Two, 'b'));
            var gone = byDeletion.Kept(One, Two);
            byDeletion.Drop(gone);
            byDeletion.Delete(gone);
            Assert.That(byDeletion.Read().State, Is.EqualTo(StoreState.Whole), "a deletion record that tells of it");
        }

        [Test]
        public void A_keep_record_another_names_in_after_sets_nothing_aside()
        {
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            var earlier = store.Kept(One, Two);
            store.Restate(KeptItem(earlier, Two));
            store.Add(StoreComposer.Record(
                Two, "kept", "key:" + StoreComposer.KeyName(Three),
                StoreComposer.Content(("after", earlier.Hex), ("key", StoreComposer.KeyName(Three)))));

            Assert.That(store.Read().State, Is.EqualTo(StoreState.Split));
        }

        [Test]
        public void Keys_whose_keep_records_name_each_other_all_stand()
        {
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            store.Kept(One, Two);
            store.Kept(Two, One);

            Assert.That(store.Read().State, Is.EqualTo(StoreState.Split));
        }

        [Test]
        public void A_keep_record_under_a_key_set_aside_sets_nothing_aside_and_a_circle_s_tail_is()
        {
            // One sets Two aside; Two's record naming Three counts for nothing, so Three stands
            // beside One.
            var chain = new ComposedStore(One);
            chain.Add(StoreRecords.Authority(Two, 'b'));
            chain.Add(StoreRecords.Authority(Three, 'c'));
            chain.Kept(One, Two);
            chain.Kept(Two, Three);
            Assert.That(chain.Read().State, Is.EqualTo(StoreState.Split));

            // One and Two in a circle, and One sets Three aside: the circle stands, the tail
            // does not, and the store is still split between the two.
            var tail = new ComposedStore(One);
            tail.Add(StoreRecords.Authority(Two, 'b'));
            tail.Add(StoreRecords.Authority(Three, 'c'));
            tail.Kept(One, Two);
            tail.Kept(Two, One);
            tail.Kept(One, Three);
            using (var reading = tail.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split));
                Assert.That(reading.Standing, Is.EquivalentTo(new[] { StoreComposer.KeyName(One), StoreComposer.KeyName(Two) }));
            }
        }

        private static IEnumerable<TestCaseData> Keyed()
        {
            foreach (var meaning in ((JObject)RuleVectors.Meanings["meanings"]).Properties()
                         .Where(meaning => meaning.Name.StartsWith("keys:", StringComparison.Ordinal) || meaning.Name.StartsWith("kept:", StringComparison.Ordinal)))
            {
                yield return new TestCaseData(meaning.Name).SetArgDisplayNames(meaning.Name);
            }
        }

        [TestCaseSource(nameof(Keyed))]
        public void The_keys_of_a_store_are_what_the_measured_reading_found(string name)
        {
            // `tests/Shared/StoreMeaningVectors.json` holds, for each store of the family, what
            // `probe/read.py` found with its reading of the keys on: its state, the authority
            // served, the keys found, those that stand and those set aside, every keep record read
            // under any key found, and, for a store a start stopped, the stop it lists apart. The
            // keys are named one, two and three, the first the file's key, the second the key of
            // the records whose names begin with `kept` and the third the key of the third store
            // of the family `kept:`, the stores a choice of a store among several leaves.
            var store = (JObject)((JObject)RuleVectors.Meanings["meanings"])[name];
            var labels = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { StoreComposer.KeyName(StoreComposer.BytesOf((string)RuleVectors.Meanings["key"])), "one" },
                { StoreComposer.KeyName(StoreComposer.BytesOf((string)RuleVectors.Records["records"]["format, the version record a start writes under the new key"]["key"])), "two" },
            };
            var keys = (JObject)store["keys"];

            using (var reading = RuleVectors.Reading(store))
            {
                var states = new Dictionary<string, StoreState>(StringComparer.Ordinal)
                {
                    { "ok", StoreState.Whole },
                    { "incomplete", StoreState.Stopped },
                    { "split", StoreState.Split },
                };
                Assert.That(reading.State, Is.EqualTo(states[(string)store["status"]]), reading.Reason);
                Assert.That(StoreAuthorities.Served(reading), Is.EqualTo((string)store["served"]), "the authority served");
                Func<string, string> label = key => labels.TryGetValue(key, out var named) ? named : "three";
                Assert.That(reading.Found.Select(key => label(key.Name)).OrderBy(named => named, StringComparer.Ordinal), Is.EqualTo(Strings(keys["found"])), "the keys found");
                Assert.That(reading.Standing.Select(label).OrderBy(named => named, StringComparer.Ordinal), Is.EqualTo(Strings(keys["standing"])), "the keys that stand");
                Assert.That(
                    reading.Found.Select(key => key.Name).Except(reading.Standing).Select(label).OrderBy(named => named, StringComparer.Ordinal),
                    Is.EqualTo(Strings(keys["aside"])),
                    "the keys set aside");
                Assert.That(reading.KeptRead, Is.EqualTo(Strings(keys["kept_read"])), "every keep record read");

                var losses = StoreLosses.Of(reading);
                var expected = (JArray)store["losses"]["setAsideBy"];
                Assert.That(
                    losses == null ? Enumerable.Empty<string>() : losses.SetAside.Select(stop => stop.Key + " " + stop.Value),
                    Is.EqualTo(expected.Select(stop => (string)stop["id"] + " " + (string)stop["key"])),
                    "the stops a start wrote, listed apart");
                if (losses != null)
                {
                    Assert.That(losses.NotRestated, Is.EqualTo(Strings(store["losses"]["notRestated"])), "the records no summary entry restates");
                    Assert.That(losses.Stops, Is.EqualTo(new[] { StoreStop.NotRestated }), "the stop's condition");
                }
            }
        }

        [TestCaseSource(nameof(Keyed))]
        public void A_store_read_as_if_a_key_found_were_kept_is_judged_under_that_key_alone(string name)
        {
            // `STORE.md` §649: under each key found, the store as it would read once that key is
            // kept, before the keep's own write: that key alone stands, the keys found and every
            // keep record read are the whole file's, so that a write planned over it names them,
            // and no reading under a single key is split. Under the key that stands alone, the
            // reading itself; under a key that stands among several, an authority it answers under
            // is an authority the split store answers under.
            var store = (JObject)((JObject)RuleVectors.Meanings["meanings"])[name];
            using (var reading = RuleVectors.Afresh(store))
            {
                Assert.That(reading.Found, Is.Not.Empty, "a store of the family holds a key");
                foreach (var found in reading.Found)
                {
                    using (var asIf = reading.AsIf(found.Name))
                    {
                        var where = found.Name.Substring(0, 8) + ": " + asIf.Reason;
                        Assert.That(asIf.Standing, Is.EqualTo(new[] { found.Name }), where + ": the key alone stands");
                        Assert.That(asIf.Found.Select(key => key.Name), Is.EqualTo(reading.Found.Select(key => key.Name)), where + ": the keys found");
                        Assert.That(asIf.KeptRead, Is.EqualTo(reading.KeptRead), where + ": every keep record read");
                        Assert.That(asIf.State, Is.Not.EqualTo(StoreState.Split), where + ": judged under the key alone");
                        if (asIf.State != StoreState.Outdated)
                        {
                            Assert.That(asIf.InForce, Is.Not.Null, where + ": what is in force under the key");
                        }

                        if (reading.Standing.Count == 1 && reading.Standing[0] == found.Name && reading.InForce != null)
                        {
                            Assert.That(asIf.State, Is.EqualTo(reading.State), where + ": the key that stands alone reads as the store does");
                            Assert.That(StoreAuthorities.Served(asIf), Is.EqualTo(StoreAuthorities.Served(reading)), where + ": the authority served");
                            Assert.That(Ids(asIf.Answering), Is.EqualTo(Ids(reading.Answering)), where + ": the authorities answering");
                            Assert.That(asIf.InForce.Records.Select(record => record.Hex), Is.EqualTo(reading.InForce.Records.Select(record => record.Hex)), where + ": the records in force");
                        }
                        else if (reading.Standing.Contains(found.Name))
                        {
                            Assert.That(Ids(asIf.Answering), Is.SubsetOf(Ids(reading.Answering)), where + ": the authorities it answers under");
                        }
                    }
                }
            }
        }

        [Test]
        public void A_key_a_keep_set_aside_reads_stopped_by_the_stop_alone_under_it()
        {
            // The store of two first authorities kept at one: under two, the stop the keep wrote
            // there is a keep record no summary entry restates and the only condition, so the
            // store under two is kept again by a keep that restates it (`measured-kept-store`
            // 15.2), and a stop naming a key that is found is no stop a start wrote.
            var store = (JObject)((JObject)RuleVectors.Meanings["meanings"])[
                "kept: two first stores, the store under one kept by a keep record naming two and the stop under two in after"];
            using (var reading = RuleVectors.Afresh(store))
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var aside = reading.Found.Single(key => !reading.Standing.Contains(key.Name));
                using (var asIf = reading.AsIf(aside.Name))
                {
                    Assert.That(asIf.State, Is.EqualTo(StoreState.Stopped), asIf.Reason);
                    var losses = StoreLosses.Of(asIf);
                    Assert.That(losses.Stops, Is.EqualTo(new[] { StoreStop.NotRestated }), "a record no summary entry restates, and nothing else");
                    Assert.That(
                        asIf.InForce.NotRestated().Select(record => record.Form.Row.Name + " " + record.Form.Member(StoreKinds.Key)),
                        Is.EqualTo(new[] { StoreKinds.Kept + " " + reading.Standing.Single() }),
                        "the stop, naming the key kept");
                    Assert.That(losses.SetAside, Is.Empty, "no stop a start wrote: the key it names is found");
                }
            }
        }

        [Test]
        public void Two_first_stores_read_as_if_each_were_kept()
        {
            // Under One its own store, whole and served; under Two an authority with no summary
            // entry, which stops the store under it.
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            using (var reading = Afresh(store))
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split));
                using (var one = reading.AsIf(StoreComposer.KeyName(One)))
                {
                    Assert.That(one.State, Is.EqualTo(StoreState.Whole), one.Reason);
                    Assert.That(StoreAuthorities.Served(one), Is.EqualTo(Hex('a')));
                    Assert.That(one.Standing, Is.EqualTo(new[] { StoreComposer.KeyName(One) }));
                }

                using (var two = reading.AsIf(StoreComposer.KeyName(Two)))
                {
                    Assert.That(two.State, Is.EqualTo(StoreState.Stopped), two.Reason);
                    Assert.That(two.Reason, Is.EqualTo("no summary entry of the store is in force"));
                    Assert.That(Ids(two.Answering), Is.EqualTo(new[] { Hex('b') }));
                }
            }
        }

        [Test]
        public void A_reading_made_from_another_answers_nothing_once_that_reading_is_let_go()
        {
            // A reading as if a key were kept takes the checked forms of the reading it is made
            // from, and a reading of a store a write leaves those of the reading it is made from,
            // whose keys that reading overwrites as it is let go: past that, each refuses to hand
            // out a key, a record or a form holding a key, rather than hand out overwritten bytes.
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            // Let go inside as well as at the end, which a reading takes twice.
            using (var reading = Afresh(store))
            {
                Refused(reading);
            }
        }

        private static void Refused(StoreReading reading)
        {
            using (var one = reading.AsIf(StoreComposer.KeyName(One)))
            using (var applied = one.AsApplied(one.Candidates, one.Deletions))
            {
                Assert.That(one.Found, Has.Count.EqualTo(2), "answered while the reading it is made from stands");
                Assert.That(applied.Found, Has.Count.EqualTo(2), "answered while the reading it is made from stands");

                reading.Dispose();
                Assert.Throws<InvalidOperationException>(() => one.Found.Count.ToString(CultureInfo.InvariantCulture), "the keys found");
                Assert.Throws<InvalidOperationException>(() => { _ = one.InForce; }, "what is in force");
                Assert.Throws<InvalidOperationException>(() => one.Answering.Count.ToString(CultureInfo.InvariantCulture), "the authorities answering");
                Assert.Throws<InvalidOperationException>(() => one.Retires(Hex('a'), string.Empty), "the retirements");
                Assert.Throws<InvalidOperationException>(() => applied.Found.Count.ToString(CultureInfo.InvariantCulture), "made from a reading made from it");
            }
        }

        [Test]
        public void A_reading_made_from_a_reading_as_if_kept_answers_nothing_once_that_is_let_go()
        {
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            using (var reading = Afresh(store))
            using (var one = reading.AsIf(StoreComposer.KeyName(One)))
            using (var applied = one.AsApplied(one.Candidates, one.Deletions))
            {
                Assert.That(applied.Found, Has.Count.EqualTo(2), "answered while the reading it is made from stands");

                one.Dispose();
                Assert.Throws<InvalidOperationException>(() => applied.Found.Count.ToString(CultureInfo.InvariantCulture), "made from a reading let go");
            }
        }

        [Test]
        public void A_key_found_nowhere_reads_as_nothing_and_neither_does_a_store_past_the_ceiling()
        {
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            using (var reading = Afresh(store))
            {
                Assert.That(reading.AsIf(StoreComposer.KeyName(Three)), Is.Null, "a key found nowhere");
                Assert.That(reading.AsIf(null), Is.Null, "no key named");
            }

            var beyond = new ComposedStore(One);
            for (var key = 0; key < StoreFormat.MaxKeys; key++)
            {
                beyond.Add(StoreRecords.Authority(StoreComposer.Key("beyond " + key.ToString(CultureInfo.InvariantCulture)), 'b'));
            }

            using (var reading = Afresh(beyond))
            {
                Assert.That(reading.Judged, Is.False, "past the ceiling on keys");
                Assert.That(reading.AsIf(StoreComposer.KeyName(One)), Is.Null, "nothing judged, so no key is read alone");
            }
        }

        [Test]
        public void A_reading_under_a_single_key_walks_the_tree_the_reading_was_read_beside()
        {
            // A deletion record of a rule's version that no node the objects of the file name
            // explains is told of at the nodes of the tree, `STORE.md` §620: a reading under a
            // single key walks the tree the reading it came from was read beside, and a reading
            // with no tree walks none.
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            var node = new string('5', 32);
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "version", "rule:" + node, StoreComposer.ProfileTag(One, "reader"), new string('5', 64)));
            var walks = 0;
            var tree = new List<byte[]> { StoreComposer.BytesOf(node) };
            using (var read = store.Read())
            using (var reading = StoreReading.AfreshInTree(read.Candidates, read.Deletions, null, () => { walks++; return tree; }))
            {
                using (reading.AsIf(StoreComposer.KeyName(One)))
                {
                    Assert.That(walks, Is.EqualTo(1), "walked by the reading under the key, which tells of the deletion record");
                }

                using (var withoutTree = StoreReading.Afresh(read.Candidates, read.Deletions))
                using (var alone = withoutTree.AsIf(StoreComposer.KeyName(One)))
                {
                    Assert.That(alone.State, Is.EqualTo(StoreState.Whole), alone.Reason);
                    Assert.That(walks, Is.EqualTo(1), "no tree walked where the reading had none");
                }
            }
        }

        private static StoreReading Afresh(ComposedStore store)
        {
            using (var read = store.Read())
            {
                return StoreReading.Afresh(read.Candidates, read.Deletions);
            }
        }

        private static IEnumerable<string> Ids(IEnumerable<FoundRecord> authorities)
        {
            return authorities.Select(record => record.Form.Member(StoreKinds.Id)).OrderBy(id => id, StringComparer.Ordinal);
        }

        [Test]
        public void A_stop_is_a_condition_of_its_own_also_where_no_summary_entry_is_present()
        {
            // The measured listing names the condition of a record no summary entry restates for a
            // stop a start wrote, also beside a store with no summary entry present, where any other
            // such record is the summary entry's loss alone.
            var store = new ComposedStore(One);
            var stop = store.Kept(One, Two);
            store.Drop(store.Head);

            var losses = StoreLosses.Of(store.Read());

            Assert.That(losses.Stops, Is.EqualTo(new[] { StoreStop.NoSummaryEntry, StoreStop.NotRestated }));
            Assert.That(losses.SetAside.Select(pair => pair.Key + " " + pair.Value), Is.EqualTo(new[] { stop.Hex + " " + StoreComposer.KeyName(Two) }));
        }

        [Test]
        public void A_keep_record_naming_a_key_found_is_no_stop_and_one_a_summary_entry_restates_is_none_either()
        {
            // Under a store stopped for another reason: a keep record naming a key that is found is
            // no stop, restated or not, and a keep record naming a key found nowhere that its
            // summary entry restates is none either.
            var store = new ComposedStore(One);
            store.Add(StoreRecords.Authority(Two, 'b'));
            store.Kept(One, Two);
            var restated = store.Kept(One, Three);
            store.RestateAll(new[] { KeptItem(restated, Three) });
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 7, new string('a', 64)));

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Stopped), reading.Reason);
            Assert.That(StoreLosses.Of(reading).SetAside, Is.Empty);
        }

        [Test]
        public void A_keep_record_naming_its_own_key_leaves_that_key_standing()
        {
            var store = new ComposedStore(One);
            var self = store.Kept(One, One);
            store.Restate(KeptItem(self, One));

            Assert.That(store.Read().State, Is.EqualTo(StoreState.Whole));
        }

        private static IEnumerable<string> Strings(JToken list)
        {
            return ((JArray)list).Select(value => (string)value);
        }
    }
}
