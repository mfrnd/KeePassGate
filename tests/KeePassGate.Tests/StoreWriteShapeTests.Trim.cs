using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The sequences of the versions' lists trimmed by the ledger, L1 to L4 with L2's variants and
    /// L2, L2s, L2e and L2d once more with every object the seal left granting nothing set again,
    /// played through the product's acts and held to what the measured model wrote and read after
    /// each step, the seal over a lost ledger writing the refusals, `STORE.md` §617, §625 and §643.
    /// </summary>
    /// <remarks>
    /// **Played as the sequences of Seal again are**, by the same acts and held to the same file
    /// and answer after each step, with the two names whose tags meet under the model's key taken
    /// for two that meet under the store's, as the sequences of the lost versions are. **Held
    /// besides**: the most identifiers a version in force names in `after`, which a version written
    /// after a compaction keeps short; and, where the store is stopped, the seal's row for a ledger
    /// lost, which takes no deletion record of a version as the plugin's own and counts the objects
    /// refusing.
    /// </remarks>
    public sealed partial class StoreWriteShapeTests
    {
        private static readonly Lazy<JObject> TrimVectors = new Lazy<JObject>(() =>
        {
            using (var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(File.ReadAllText(Paths.Join(SharedDirectory(), "StoreTrimVectors.json"))))
            {
                DateParseHandling = Newtonsoft.Json.DateParseHandling.None,
            })
            {
                return JObject.Load(reader);
            }
        });

        /// <summary>The sequences of `tests/Shared/StoreTrimVectors.json`, by name.</summary>
        private static IEnumerable<TestCaseData> TrimSequences()
        {
            return ((JObject)TrimVectors.Value["sequences"]).Properties()
                .Select(sequence => new TestCaseData(sequence.Name).SetArgDisplayNames(sequence.Name.Substring(0, sequence.Name.IndexOf(':'))));
        }

        [Test]
        public void Every_sequence_of_the_trimmed_lists_is_played_once()
        {
            var played = TrimSequences().Select(data => (string)data.Arguments[0]).ToList();

            Assert.That(played, Is.Unique);
            Assert.That(played, Is.EquivalentTo(((JObject)TrimVectors.Value["sequences"]).Properties().Select(sequence => sequence.Name)));
            Assert.That(played.Select(name => name.Substring(0, name.IndexOf(':'))), Is.SupersetOf(new[] { "L1", "L2", "L2+", "L2d", "L2d+", "L2e", "L2e+", "L2s", "L2s+", "L3", "L4", "L4h", "L4l" }));
        }

        [TestCaseSource(nameof(TrimSequences))]
        public void A_sequence_of_the_trimmed_lists_writes_and_reads_what_the_model_did(string name)
        {
            var label = name.Substring(0, name.IndexOf(':'));
            var held = (JObject)TrimVectors.Value["sequences"][name];
            var moment = DateTimeOffset.Parse((string)held["clock"][0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
            using (var clients = new Clients())
            {
                // The two names whose tags meet under the model's key, taken for two that meet
                // under this store's key, before anything is written under it.
                var first = StoreFor(held);
                var sequence = Renamed(held, first);
                Started(first, clients);
                StartedNamed(first, "pf");
                StartedRules(first, sequence);
                first.Tree.AddRange(new[] { (string)sequence["tree"]["root"] }
                    .Concat(((JObject)sequence["tree"]["groups"]).Properties().Select(group => group.Name))
                    .Select(StoreComposer.BytesOf));
                var copies = new[] { first, first.Copy() };
                var gives = new[] { (JObject)sequence["start"]["answer"]["rules"]["gives"], (JObject)sequence["start"]["answer"]["rules"]["gives"] };
                var labels = ((JObject)sequence["clients"]).Properties().ToDictionary(client => (string)client.Value, client => client.Name, StringComparer.Ordinal);
                var authorities = new Dictionary<string, string>(StringComparer.Ordinal);
                Authorities(sequence["start"], first, authorities);
                var ledgers = new Dictionary<string, string>(StringComparer.Ordinal);
                var buffers = new PendingRecords[2];
                var edited = new[] { new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal) };
                AssertSealed(sequence["start"], sequence, first, clients, labels, authorities, ledgers, label + ", the start");
                AssertTrimmed(sequence["start"], first, label + ", the start");

                foreach (var step in (JArray)sequence["steps"])
                {
                    var command = (string)step["command"];
                    var copy = (int)step["copy"];
                    var store = copies[copy];
                    var where = label + ", step " + ((JArray)sequence["steps"]).IndexOf(step) + ", " + command;

                    bool played;
                    switch (command)
                    {
                        case "Remove row":
                            PlayedRules(store, sequence, step, gives[copy], where);
                            played = (bool)step["played"];
                            break;
                        case "Edit by hand":
                            edited[copy].Add(Edited(store, step, clients, labels, where));
                            played = true;
                            break;
                        default:
                            played = PlayedSealing(store, copies, buffers, edited, sequence, step, clients, labels, gives[copy], moment, where);
                            break;
                    }

                    Assert.That(played, Is.EqualTo((bool)step["played"]), where + ": played where the model's copy played it");
                    Authorities(step, store, authorities);
                    AssertSealed(step, sequence, store, clients, labels, authorities, ledgers, where);
                    AssertTrimmed(step, store, where);
                    gives[copy] = (JObject)step["answer"]["rules"]["gives"];
                }
            }
        }

        /// <summary>
        /// Holds a step of the trimmed lists to the model, beside everything every sequence of Seal
        /// again holds: the most identifiers a version in force names in `after`, and the seal's
        /// row for a ledger lost.
        /// </summary>
        private static void AssertTrimmed(JToken step, MemoryStore store, string where)
        {
            using (var reading = store.Read())
            {
                var inForce = reading.InForce;
                Assert.That(
                    inForce.Versions.Values.Where(version => version.InForce && !inForce.OutByLedger(version.Id)).Select(version => Count(version.After)).DefaultIfEmpty(0).Max(),
                    Is.EqualTo((int)step["ledgerRead"]["versionAfter"]),
                    where + ": the most identifiers a version in force names in after");

                var losses = StoreLosses.Of(reading);
                if (losses == null)
                {
                    return;
                }

                var expected = (JObject)step["losses"]["ledger"];
                Assert.That(
                    TakenBySeal(reading, losses),
                    Is.EqualTo((int)expected["versionsTakenAsOwn"]),
                    where + ": the deletion records of versions the seal's ledger names, taking them as the plugin's own");
                Assert.That(
                    losses.LedgerLost ? losses.Lost.Count : 0,
                    Is.EqualTo((int)expected["objectsRefusing"]),
                    where + ": the objects refusing while the ledger is lost");
            }
        }

        /// <summary>
        /// The number of deletion records of versions, among those the losses list, that the seal
        /// composed over this reading names in its ledger of replaced entries. The ledger would
        /// take each as the plugin's own, `STORE.md` §625. There are none when no seal is composed.
        /// </summary>
        private static int TakenBySeal(StoreReading reading, StoreLosses losses)
        {
            string refused;
            var seal = SealActs.Seal(reading, out refused);
            if (seal == null)
            {
                return 0;
            }

            try
            {
                var named = new HashSet<string>(
                    seal.Records.Where(record => record.Kind == StoreKinds.Replaced).SelectMany(record => record.Strings.Values).SelectMany(text => text.Split(' ')),
                    StringComparer.Ordinal);
                return losses.Lost.SelectMany(loss => loss.Lost).Distinct(StringComparer.Ordinal).Count(named.Contains);
            }
            finally
            {
                seal.Forget();
            }
        }
    }
}
