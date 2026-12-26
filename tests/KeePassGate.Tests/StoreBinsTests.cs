using System.Collections.Generic;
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
    /// What a store makes of its versions of recycle bins, `STORE.md` §619: which groups it holds
    /// out of the API's reach, by a version standing, by a version lost, and by none once released.
    /// </summary>
    [TestFixture]
    public sealed class StoreBinsTests
    {
        private static readonly string Group = new string('b', 32);
        private static readonly string Other = new string('c', 32);

        [Test]
        public void A_store_with_no_version_of_a_bin_holds_no_group_out_of_reach()
        {
            using (var reading = new ComposedStore(One).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.BinsOutOfReach, Is.Empty);
                Assert.That(StoreBins.Recorded(reading.InForce), Is.Empty);
            }
        }

        [Test]
        public void A_standing_version_holding_a_bin_holds_its_group_out_of_reach()
        {
            var store = new ComposedStore(One);
            var held = store.Add(BinVersion(Group, StoreBins.Held));
            store.Restate(BinItem(held, Group, StoreBins.Held));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { Group }));
                var recorded = StoreBins.Recorded(reading.InForce).Single();
                Assert.That(recorded.Group, Is.EqualTo(Group));
                Assert.That(recorded.OutOfReach, Is.True);
                Assert.That(recorded.Standing, Is.EqualTo(new[] { held.Hex }));
            }
        }

        [Test]
        public void A_version_restated_by_the_summary_entry_alone_still_holds_its_group()
        {
            // `STORE.md` §619: kept for good. A record deleted with a deletion record stands by
            // the item that restates it.
            var store = new ComposedStore(One);
            var held = store.Add(BinVersion(Group, StoreBins.Held));
            store.Restate(BinItem(held, Group, StoreBins.Held));
            store.Drop(held);
            store.Delete(held);
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { Group }));
            }
        }

        [Test]
        public void A_lost_version_holds_its_group_out_of_reach()
        {
            // A version deleted with a deletion record that nothing in force restates or names is
            // lost, and a lost version is read as the narrower, `STORE.md` §619: placed by the
            // group of the tree whose object its subject is.
            var store = new ComposedStore(One);
            var held = BinVersion(Group, StoreBins.Held);
            store.Deleted.Add(held.Identifier);
            store.Tree.Add(StoreComposer.BytesOf(Group));
            store.Tree.Add(StoreComposer.BytesOf(Other));
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.LostOf(StoreBins.ObjectOf(Group)), Is.EqualTo(new[] { held.Hex }));
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { Group }));
            }
        }

        [Test]
        public void A_release_that_names_the_version_holding_the_group_serves_it_again()
        {
            var store = new ComposedStore(One);
            var held = BinVersion(Group, StoreBins.Held);
            var released = store.Add(BinVersion(Group, StoreBins.Released, held.Hex));
            store.Deleted.Add(held.Identifier);
            store.Restate(BinItem(released, Group, StoreBins.Released, held.Hex));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.BinsOutOfReach, Is.Empty);
                Assert.That(StoreBins.Recorded(reading.InForce).Single().OutOfReach, Is.False);
            }
        }

        [Test]
        public void A_release_and_a_version_holding_the_group_that_neither_named_meet_as_out_of_reach()
        {
            var store = new ComposedStore(One);
            var held = store.Add(BinVersion(Group, StoreBins.Held));
            var released = store.Add(BinVersion(Group, StoreBins.Released));
            store.RestateAll(new[] { BinItem(held, Group, StoreBins.Held), BinItem(released, Group, StoreBins.Released) });
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.VersionsOf(StoreBins.ObjectOf(Group)), Has.Count.EqualTo(2));
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { Group }));
            }
        }

        [Test]
        public void A_release_beside_a_lost_version_it_does_not_name_leaves_the_group_out_of_reach()
        {
            // The release made apart places the deletion record by its own object, with no tree
            // asked.
            var store = new ComposedStore(One);
            var held = BinVersion(Group, StoreBins.Held);
            store.Deleted.Add(held.Identifier);
            var released = store.Add(BinVersion(Group, StoreBins.Released));
            store.Restate(BinItem(released, Group, StoreBins.Released));
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.LostOf(StoreBins.ObjectOf(Group)), Is.EqualTo(new[] { held.Hex }));
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { Group }));
            }
        }

        [Test]
        public void A_release_names_the_lost_versions_it_was_shown()
        {
            var store = new ComposedStore(One);
            var held = BinVersion(Group, StoreBins.Held);
            store.Deleted.Add(held.Identifier);
            store.Tree.Add(StoreComposer.BytesOf(Group));
            using (var reading = store.Read())
            {
                var bin = StoreBins.Recorded(reading.InForce).Single();
                var act = BinActs.Release(reading, bin.Group, bin.Standing, bin.Lost);
                Assert.That(act, Is.Not.Null, "a bin only a lost version holds can be released");
                Assert.That(act.Records.Single().Member(StoreKinds.Lost), Is.EqualTo(held.Hex));
                act.Forget();
            }
        }

        [Test]
        public void A_text_out_of_form_holds_its_group_out_of_reach()
        {
            var store = new ComposedStore(One);
            var other = store.Add(BinVersion(Group, "Released"));
            store.Restate(BinItem(other, Group, "Released"));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { Group }));
            }
        }

        [Test]
        public void An_object_naming_no_group_is_the_object_of_nothing()
        {
            // An object of the type `bin` is of a kind the plugin knows, so the store is read; an
            // object that holds no identifier names no group.
            var objectText = "bin:" + Group.ToUpperInvariant();
            var store = new ComposedStore(One);
            var version = store.Add(StoreComposer.RuleVersion(One, objectText, StoreBins.Held));
            store.Restate(StoreComposer.RuleVersionItem(version, objectText, StoreBins.Held));
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreBins.GroupOf(objectText), Is.Null);
                Assert.That(reading.InForce.BinsOutOfReach, Is.Empty);
            }
        }

        private static IEnumerable<TestCaseData> MeasuredStores()
        {
            foreach (var meaning in ((JObject)RuleVectors.Meanings["meanings"]).Properties().Where(meaning => meaning.Value["bins"] != null))
            {
                yield return new TestCaseData(meaning.Name).SetArgDisplayNames(meaning.Name);
            }
        }

        [TestCaseSource(nameof(MeasuredStores))]
        public void What_the_store_holds_of_each_bin_is_what_the_measured_reading_found(string name)
        {
            // `tests/Shared/StoreMeaningVectors.json` holds, for each store about bins, what
            // `probe/read.py` answered of each group a version is of: hidden where the group is
            // out of reach, released where it is served again, and lost where a version of it is
            // lost, which holds it out of reach as well.
            var store = (JObject)RuleVectors.Meanings["meanings"][name];
            using (var reading = RuleVectors.Reading(store))
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var measured = ((JObject)store["bins"]).Properties().ToDictionary(bin => bin.Name, bin => (string)bin.Value);
                var recorded = StoreBins.Recorded(reading.InForce)
                    .ToDictionary(bin => bin.Group, bin => bin.Lost.Count > 0 ? "lost" : bin.OutOfReach ? "hidden" : "released");
                Assert.That(recorded, Is.EquivalentTo(measured), "what the store holds of each bin");
                Assert.That(
                    reading.InForce.BinsOutOfReach,
                    Is.EquivalentTo(measured.Where(bin => bin.Value != "released").Select(bin => bin.Key)),
                    "the groups out of reach");
            }
        }

        private static IEnumerable<TestCaseData> MeasuredTexts()
        {
            foreach (var text in (JObject)RuleVectors.Records["binTexts"])
            {
                yield return new TestCaseData(text.Key).SetArgDisplayNames("\"" + text.Key + "\"");
            }
        }

        [TestCaseSource(nameof(MeasuredTexts))]
        public void A_text_holds_its_group_unless_the_measured_reading_reads_it_as_a_release(string text)
        {
            // `tests/Shared/StoreRecordVectors.json` holds texts of a bin's version, each with
            // whether `probe/read.py` reads it as a release: every other text holds the group,
            // since a text out of form is held to be the narrower.
            Assert.That(StoreBins.Holds(text), Is.EqualTo(!(bool)RuleVectors.Records["binTexts"][text]));
        }

        private static StoreComposer.Composed BinVersion(string group, string doc, params string[] after)
        {
            return StoreComposer.RuleVersion(One, StoreBins.ObjectOf(group), doc, after);
        }

        private static string BinItem(StoreComposer.Composed version, string group, string doc, params string[] after)
        {
            return StoreComposer.RuleVersionItem(version, StoreBins.ObjectOf(group), doc, after);
        }
    }
}
