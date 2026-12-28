using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The state the reading gives a store as a whole, `STORE.md` §621 to §624 and §649 to §651, as
    /// the measured reading gave it; the history rule, `STORE.md` §622; and the order of §656, in
    /// which a store in two states answers the earlier.
    /// </summary>
    [TestFixture]
    public sealed class StoreReadingStatesTests
    {
        private static IEnumerable<TestCaseData> Measured()
        {
            var vectors = JObject.Parse(File.ReadAllText(VectorsPath()));
            foreach (var reading in (JObject)vectors["readings"])
            {
                yield return new TestCaseData(reading.Key).SetArgDisplayNames(reading.Key);
            }
        }

        [TestCaseSource(nameof(Measured))]
        public void A_store_reads_as_the_measured_reading_read_it(string name)
        {
            // `tests/Shared/StoreReadingVectors.json` holds what `probe/read.py` answered, with its
            // history rule on, for stores `probe/store.py` composed, each answer as the state it is.
            var vectors = JObject.Parse(File.ReadAllText(VectorsPath()));
            var store = (JObject)vectors["readings"][name];
            var versions = new StoreVersions();

            var candidates = new List<StoreCandidate>();
            foreach (var entry in (JObject)store["entries"])
            {
                var current = Strings((JObject)entry.Value["strings"]);
                var history = ((JArray)entry.Value["history"]).Select(item => Strings((JObject)item)).Reverse();
                candidates.Add(versions.Candidate(StoreComposer.BytesOf(entry.Key), new[] { current }.Concat(history).ToArray()));
            }

            var deletions = ((JArray)store["deletions"]).Select(identifier => StoreComposer.BytesOf((string)identifier)).ToList();
            var reading = StoreReading.Of(candidates, deletions, null, new StoreKept());

            var expected = (StoreState)Enum.Parse(typeof(StoreState), (string)store["state"]);

            Assert.That(reading.State, Is.EqualTo(expected), reading.Reason);
            Assert.That(reading.Damage, Is.EqualTo((int)store["damage"]), "damage");
            Assert.That(reading.Passed, Is.EqualTo((int)store["passed"]), "passed over");
            Assert.That(reading.ByHistory, Is.EqualTo((int)store["byHistory"]), "counted by their history");
        }

        [Test]
        public void A_store_with_an_authority_a_summary_entry_and_nothing_else_is_whole()
        {
            Assert.That(new ComposedStore(One).Read().State, Is.EqualTo(StoreState.Whole));
        }

        [Test]
        public void A_database_with_no_store_key_has_no_store_whatever_else_it_holds()
        {
            var store = new ComposedStore(One);
            store.Drop(store.Authority);

            Assert.That(store.Read().State, Is.EqualTo(StoreState.None));
        }

        // The history rule, `STORE.md` §622.

        [Test]
        public void A_record_counts_by_the_newest_version_of_its_history_that_passes()
        {
            var store = new ComposedStore(One);
            var revoked = store.Revoked('c');
            store.Edit(revoked, "{\"client\":\"edited\"}", "{\"client\":\"edited again\"}");

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(reading.ByHistory, Is.EqualTo(1));
        }

        [Test]
        public void A_record_with_no_version_that_passes_is_damage_and_stops_the_store()
        {
            var store = new ComposedStore(One);
            var revoked = store.Revoked('c');
            store.Replace(revoked, "{\"client\":\"edited\"}");

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Stopped));
            Assert.That(reading.Damage, Is.EqualTo(1));
        }

        [Test]
        public void A_record_that_passes_its_check_and_does_not_read_as_its_kind_is_damage_and_stops_the_store()
        {
            // `STORE.md` §658 and §607: written under the store key, and a member its kind reads
            // is missing or out of form, or the version is beyond a ceiling of the reader.
            var node = "rule:" + new string('1', 32);
            var members = Enumerable.Range(0, KeePassGate.Transport.JsonBody.MaxMembers - 1).Select(index => ("m" + index, "x")).ToArray();
            var records = new Dictionary<string, StoreComposer.Composed>
            {
                { "a revocation of no client", StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("about", "x"))) },
                { "a version naming no identifier", Version(One, node, "not an identifier") },
                {
                    "a content of 33 members",
                    StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(members.Concat(new[] { ("client", Hex('c')), ("over", "x") }).ToArray()))
                },
            };
            foreach (var pair in records)
            {
                var store = new ComposedStore(One);
                store.Add(pair.Value);

                var reading = store.Read();

                Assert.That(reading.State, Is.EqualTo(StoreState.Stopped), pair.Key);
                Assert.That(reading.Damaged.Single().Hex, Is.EqualTo(pair.Value.Hex), pair.Key);
            }
        }

        [Test]
        public void Every_entry_that_is_damage_is_held_with_the_kind_its_tag_names()
        {
            // `STORE.md` §621 and §625: what the seal deletes, each by its identifier and kind.
            var store = new ComposedStore(One);
            var revoked = store.Revoked('c');
            store.Replace(revoked, "{\"client\":\"edited\"}");
            var version = store.Add(Version(One, "rule:" + new string('1', 32), string.Empty));
            store.Replace(version, "{\"edited\":\"\"}");
            var head = store.Head;
            store.Replace(head, "{\"edited\":\"\"}");

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Stopped));
            Assert.That(
                reading.Damaged.Select(damaged => damaged.Hex + " " + damaged.Kind),
                Is.EquivalentTo(new[] { revoked.Hex + " revoked", version.Hex + " version", head.Hex + " head" }));
            Assert.That(reading.Damage, Is.EqualTo(3));
            Assert.That(reading.Damaged.Select(damaged => damaged.Title()), Is.All.Empty, "an entry here holds no title");
        }

        [Test]
        public void An_identifier_that_differs_from_the_content_s_in_any_single_byte_is_no_record()
        {
            for (var at = 0; at < 16; at++)
            {
                var store = new ComposedStore(One);
                var revoked = store.Revoked('c');
                store.Move(revoked, at);

                // Passed over where the tag meets no kind, damage where it does: never a
                // record either way.
                var reading = store.Read();
                Assert.That(reading.Damage + reading.Passed, Is.EqualTo(1), "byte " + at);
            }
        }
        // The order of §656: each pair answers the earlier word.

        [Test]
        public void A_store_in_two_states_answers_the_earlier()
        {
            var splitAndOutdated = new ComposedStore(One, StoreFormat.Number + 1);
            splitAndOutdated.Add(StoreRecords.Authority(Two, 'b'));
            Assert.That(splitAndOutdated.Read().State, Is.EqualTo(StoreState.Split));

            var splitAndStopped = new ComposedStore(One);
            splitAndStopped.Add(StoreRecords.Authority(Two, 'b'));
            splitAndStopped.Drop(splitAndStopped.Head);
            Assert.That(splitAndStopped.Read().State, Is.EqualTo(StoreState.Split));

            var outdatedAndStopped = new ComposedStore(One, StoreFormat.Number + 1);
            outdatedAndStopped.Decision("revoked");
            Assert.That(outdatedAndStopped.Read().State, Is.EqualTo(StoreState.Outdated));

            var noneAndStopped = new ComposedStore(One);
            noneAndStopped.Drop(noneAndStopped.Authority);
            noneAndStopped.Revoked('c');
            Assert.That(noneAndStopped.Read().State, Is.EqualTo(StoreState.None));
        }

        [Test]
        public void A_ledger_whose_names_do_not_read_a_single_way_is_damage_and_stops_the_store()
        {
            // `STORE.md` §611: identifiers ascending by ordinal across the whole record, separated
            // by single spaces, in strings numbered from `KPG.S.0001` with no gap.
            var malformed = new[]
            {
                new[] { new string('2', 32) + " " + new string('1', 32) },
                new[] { new string('1', 32) + " " + new string('1', 32) },
                new[] { new string('2', 32), new string('1', 32) },
                new[] { new string('1', 32) + "  " + new string('2', 32) },
                new[] { (new string('a', 32) + " " + new string('b', 32)).ToUpperInvariant() },
                new[] { string.Empty },
                new[] { Names(StringHolds + 1) },
            };
            foreach (var strings in malformed)
            {
                var store = new ComposedStore(One);
                var ledger = store.Add(StoreComposer.Record(One, "replaced", "store", StoreComposer.Content(), 0, strings));

                var reading = store.Read();

                Assert.That(reading.State, Is.EqualTo(StoreState.Stopped), string.Join(" | ", strings.Select(names => names.Substring(0, Math.Min(names.Length, 70)))));
                Assert.That(reading.Damaged.Single().Hex, Is.EqualTo(ledger.Hex));
                Assert.That(reading.Damaged.Single().Kind, Is.EqualTo("replaced"));
            }

            var gap = new ComposedStore(One);
            var strings2 = new SortedDictionary<string, string>(System.StringComparer.Ordinal)
            {
                { StoreComposer.Kind, "replaced" },
                { StoreComposer.Data, StoreComposer.Content() },
                { "KPG.S.0002", new string('1', 32) },
            };
            strings2[StoreComposer.Check] = StoreComposer.CheckOf(One, strings2);
            gap.Add(new StoreComposer.Composed(StoreComposer.IdentifierOf(One, "replaced", "store", 0, strings2[StoreComposer.Check]), strings2));
            Assert.That(gap.Read().State, Is.EqualTo(StoreState.Stopped), "a string numbered from 0002");

            var whole = new ComposedStore(One);
            whole.Add(StoreComposer.Record(One, "replaced", "store", StoreComposer.Content(), 0, new[] { new string('1', 32), new string('2', 32) }));
            Assert.That(whole.Read().State, Is.EqualTo(StoreState.Whole), "two strings, ascending across both");

            var full = new ComposedStore(One);
            full.Add(StoreComposer.Record(One, "replaced", "store", StoreComposer.Content(), 0, new[] { Names(StringHolds) }));
            Assert.That(full.Read().State, Is.EqualTo(StoreState.Whole), "a string as full as the plugin writes it");
        }

        /// <summary>The number of identifiers a string of a ledger holds at most, `STORE.md` §611.</summary>
        private const int StringHolds = 7943;

        private static string Names(int count)
        {
            return string.Join(" ", Enumerable.Range(1, count).Select(index => index.ToString("x32", CultureInfo.InvariantCulture)));
        }

        [Test]
        public void A_deletion_record_of_a_ledger_that_no_ledger_in_force_names_stops_the_store_and_one_a_ledger_names_does_not()
        {
            var store = new ComposedStore(One);
            var lost = StoreComposer.IdentifierOf(One, "replaced", "store", 0, new string('6', 64));
            store.Deleted.Add(lost);

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Stopped));
            Assert.That(reading.Reason, Is.EqualTo("the ledger of replaced entries was deleted: " + StoreComposer.HexOf(lost).Substring(0, 8)));

            store.Add(StoreComposer.Record(One, "replaced", "store", StoreComposer.Content(), 0, new[] { StoreComposer.HexOf(lost) }));
            Assert.That(store.Read().State, Is.EqualTo(StoreState.Whole), "the ledger that folded it names it");

            var other = new ComposedStore(One);
            other.Deleted.Add(StoreComposer.IdentifierOf(One, "replaced", "profile:reader", 0, new string('6', 64)));
            Assert.That(other.Read().State, Is.EqualTo(StoreState.Whole), "a deletion record under the tag of another subject counts for no ledger");
        }

        [Test]
        public void A_list_that_names_itself_reads()
        {
            var store = new ComposedStore(One);
            var head = store.Head;
            store.Drop(head);
            var self = StoreComposer.Record(
                One, "head", "store", StoreComposer.Content(("after", new string('e', 32)), ("height", "1")), 1, new[] { FormatItem(1) });
            store.Add(self);

            Assert.DoesNotThrow(() => store.Read());
        }

        private static string VectorsPath()
        {
            for (var at = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); at != null; at = at.Parent)
            {
                var path = Paths.Join(at.FullName, "tests", "Shared", "StoreReadingVectors.json");
                if (File.Exists(path))
                {
                    return path;
                }
            }

            throw new FileNotFoundException("tests/Shared/StoreReadingVectors.json is not above the test's directory");
        }

        private static IReadOnlyDictionary<string, string> Strings(JObject strings)
        {
            return strings.Properties().ToDictionary(property => property.Name, property => (string)property.Value);
        }
    }
}
