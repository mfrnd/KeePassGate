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
    /// The sequences of the statements of certificates taken away that a ledger carries, D1 to D6
    /// and D8 to D15 with the variants of D3 and D3s, played through the product's acts and held
    /// to what the measured model wrote and read after each step, the record of kind `withdrawn`
    /// staying where it is, `STORE.md` §611, §643 and §648. D7 is measured in the model alone.
    /// </summary>
    /// <remarks>
    /// **The model's certificates are the product's by name**: `c0` the certificate the start
    /// admits, `c1` and on the clients that pair, and each other name a renewal's, issued as the
    /// step's renewal makes it, so the family's `clients`, the certificate of each name, is what
    /// the model's admissions, statements and answers are read by.
    ///
    /// **Every act is the product's**: a renewal's admission, a certificate given up by its client
    /// and taken away by the operator, `AdmissionActs`, the compaction pressed alone or held on
    /// the settings dialog and written at its OK, `CompactActs` and `PendingRecords`, the seal,
    /// and the merges as KeePass's methods make them. **The clock is the gate's alone**: no step
    /// of the store reads it, and every step the model played at a moved clock the product plays
    /// alike, which `played` holds.
    ///
    /// **Held after each step**: the state; the records present and the deletion records by
    /// kind; the ledgers, and the statements by carrier as `probe/read.py` counts them; each
    /// summary entry's height, names and items by kind; and the certificates admitted with their
    /// names, and what every node gives every profile.
    /// </remarks>
    public sealed partial class StoreWriteShapeTests
    {
        /// <summary>The kinds held by count, present and as deletion records.</summary>
        private static readonly string[] CarryKinds = { "authority", "client", "head", "profile", "replaced", "revoked", "version", "withdrawn" };

        private static readonly Lazy<JObject> CarryVectors = new Lazy<JObject>(() =>
        {
            using (var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(File.ReadAllText(Paths.Join(SharedDirectory(), "StoreCarryVectors.json"))))
            {
                DateParseHandling = Newtonsoft.Json.DateParseHandling.None,
            })
            {
                return JObject.Load(reader);
            }
        });

        /// <summary>The sequences of `tests/Shared/StoreCarryVectors.json`, by name.</summary>
        private static IEnumerable<TestCaseData> CarrySequences()
        {
            return ((JObject)CarryVectors.Value["sequences"]).Properties()
                .Select(sequence => new TestCaseData(sequence.Name).SetArgDisplayNames(sequence.Name.Substring(0, sequence.Name.IndexOf(':'))));
        }

        [Test]
        public void Every_sequence_of_the_statements_carried_is_played_once()
        {
            var played = CarrySequences().Select(data => (string)data.Arguments[0]).ToList();

            Assert.That(played, Is.Unique);
            Assert.That(played, Is.EquivalentTo(((JObject)CarryVectors.Value["sequences"]).Properties().Select(sequence => sequence.Name)));
            Assert.That(
                played.Select(name => name.Substring(0, name.IndexOf(':'))),
                Is.SupersetOf(new[]
                {
                    "D1", "D2", "D3", "D3g", "D3n", "D3ng", "D3t", "D4", "D5", "D6", "D8", "D9", "D10", "D11", "D12", "D13", "D14",
                }));
        }

        [TestCaseSource(nameof(CarrySequences))]
        public void A_sequence_of_the_statements_carried_writes_and_reads_what_the_model_did(string name)
        {
            var sequence = (JObject)CarryVectors.Value["sequences"][name];
            var label = name.Substring(0, name.IndexOf(':'));
            using (var clients = new Clients())
            {
                // The line of the sequence of the compaction at the plugin's own write; the
                // plugin's own line for every other, which none of them reaches.
                var first = new MemoryStore { Line = (int?)sequence["autoLine"] ?? StoreRoom.Line };
                StoreSeeds.Authority(first);
                Started(first, clients);
                StartedNamed(first, "pf");
                StartedRules(first, sequence);
                first.Tree.AddRange(new[] { (string)sequence["tree"]["root"] }
                    .Concat(((JObject)sequence["tree"]["groups"]).Properties().Select(group => group.Name))
                    .Select(StoreComposer.BytesOf));
                var copies = new[] { first, first.Copy() };

                // The model's certificates by their keys, each taken for the product's of the
                // same name as the product issues it.
                var names = ((JObject)sequence["clients"]).Properties().ToDictionary(client => (string)client.Value, client => client.Name, StringComparer.Ordinal);
                var buffers = new PendingRecords[2];
                AssertCarried(sequence["start"], sequence, first, clients, names, label + ", the start");

                foreach (var step in (JArray)sequence["steps"])
                {
                    var command = (string)step["command"];
                    var copy = (int)step["copy"];
                    var store = copies[copy];
                    var where = label + ", step " + ((JArray)sequence["steps"]).IndexOf(step) + ", " + command;

                    if (step["namedBefore"] != null)
                    {
                        using (var reading = store.Read())
                        {
                            var named = step["namedBefore"].Type == JTokenType.Null ? (int?)null : (int)step["namedBefore"];
                            Assert.That(reading.IsWhole && reading.InForce != null ? reading.InForce.Room.Named : (int?)null, Is.EqualTo(named), where + ": the summary entries a write would name, before the step");
                        }
                    }

                    var compactedBefore = store.CompactedFirst;
                    var played = PlayedCarrying(store, copies, buffers, step, clients, names, where);
                    Assert.That(played, Is.EqualTo((bool)step["played"]), where + ": played where the model's copy played it");
                    if (step["compactedFirst"] != null)
                    {
                        Assert.That(store.CompactedFirst > compactedBefore, Is.EqualTo((bool)step["compactedFirst"]), where + ": the write compacted first where the model's did");
                    }

                    AssertCarried(step, sequence, store, clients, names, where);
                }
            }
        }

        /// <summary>A step of a sequence of the statements carried, played in this copy; whether it was played.</summary>
        private static bool PlayedCarrying(
            MemoryStore store, MemoryStore[] copies, PendingRecords[] buffers, JToken step, Clients clients, Dictionary<string, string> names, string where)
        {
            var act = (JArray)step["act"];
            var command = (string)step["command"];
            var copy = (int)step["copy"];
            switch (command)
            {
                case "Synchronize":
                    store.Synchronize(copies[(int)act[3]]);
                    return true;
                case "Overwrite if newer":
                    store.OverwriteIfNewer(copies[(int)act[3]]);
                    return true;
                case "Merge by KeePassXC":
                    store.MergeWithoutDeletions(copies[(int)act[3]]);
                    return true;
                case "Clear deletion records":
                    store.ClearDeletions();
                    return true;
                case "Set the clock":
                    // The gate's clock, which nothing of the store reads.
                    return true;
                case "Show compaction":
                    buffers[copy] = new PendingRecords(() => store);
                    var compacting = Service(buffers[copy]).Compact();
                    Assert.That(compacting.Succeeded, Is.True, where + ": " + compacting.Message);
                    return true;
                case "Compact store":
                    return buffers[copy] == null ? Compacted(store, where) : Ok(store, ref buffers[copy], 1, where);
                case "Compact store with Take away":
                    // The compaction pressed, then the certificate taken away on the clients page of
                    // the same dialog, both written at its OK in a single write.
                    buffers[copy] = new PendingRecords(() => store);
                    var pressed = Service(buffers[copy]).Compact();
                    Assert.That(pressed.Succeeded, Is.True, where + ": " + pressed.Message);
                    Assert.That(TakenAway(buffers[copy], clients, CertificateOf(buffers[copy], (JArray)act[2], clients), false), Is.True, where + ": taken away over the compacted store");
                    return Ok(store, ref buffers[copy], 2, where);
                case "Seal again":
                    return Sealed(store, where);
                case "Delete by hand":
                    var hex = CarryTarget(store, Touched(step), clients, names, where);
                    store.Drop(hex);
                    if ((int)act[3] == 1)
                    {
                        store.Delete(StoreComposer.BytesOf(hex));
                    }

                    return true;
                case "Pair":
                    var served = StoreSeeds.Served(store);
                    if (served == null)
                    {
                        return false;
                    }

                    Paired(store, clients.Paired(served), where);
                    return true;
                case "Revoke":
                    StoreSeeds.Revoke(store, clients.Admission((string)act[2]).ClientKey);
                    return true;
                case "Add name":
                    StoreSeeds.Name(store, (string)act[2]);
                    return true;
                case "Renew":
                    return Renewed(store, step, clients, names, where);
                case "Give up":
                    return TakenAway(store, clients, CertificateOf(store, act, clients), true);
                case "Take away":
                    return TakenAway(store, clients, CertificateOf(store, act, clients), false);
                default:
                    throw new ArgumentOutOfRangeException(nameof(step), command, "a command this test does not play");
            }
        }

        /// <summary>
        /// The certificate a give-up or a take-away names, by its name: the name itself, or of a
        /// client's certificates the oldest or the newest admitted, as the model picks it, by the
        /// length of the name and then its text.
        /// </summary>
        /// <returns>The name, or null where the client has no certificate admitted.</returns>
        private static string CertificateOf(IGateStore store, JArray act, Clients clients)
        {
            var named = (string)act[2];
            if (act.Count <= 3 || (string)act[3] == null || ((string)act[3] != "old" && (string)act[3] != "new"))
            {
                return named;
            }

            var held = AdmittedOf(store, named, clients);
            if (held.Count == 0)
            {
                return null;
            }

            return (string)act[3] == "old" ? held[0] : held[held.Count - 1];
        }

        /// <summary>The names of a client's certificates the store admits, oldest first, as the model orders them.</summary>
        private static List<string> AdmittedOf(IGateStore store, string client, Clients clients)
        {
            using (var reading = store.Read())
            {
                return clients.Names
                    .Where(name => name.Split('.')[0] == client && StoreAdmissions.Admitted(reading, clients.Admission(name).AdmissionKey) != null)
                    .OrderBy(name => name.Length)
                    .ThenBy(name => name, StringComparer.Ordinal)
                    .ToList();
            }
        }

        /// <summary>
        /// A certificate given up by its client, which the gate takes only from a certificate it
        /// admits, or taken away by the operator; neither where a statement took it away already
        /// or no admission in force names it under a client not revoked; whether it was.
        /// </summary>
        private static bool TakenAway(IGateStore store, Clients clients, string name, bool givenUp)
        {
            if (name == null)
            {
                return false;
            }

            var key = clients.Admission(name).AdmissionKey;
            using (var reading = store.Read())
            {
                var inForce = reading.InForce;
                if (inForce == null
                    || (givenUp && StoreAdmissions.Admitted(reading, key) == null)
                    || inForce.Taken(StoreKinds.Withdrawn).Contains(key)
                    || !inForce.Admissions.Any(record => record.InForce
                                                         && record.Form.Member(StoreKinds.Certificate) == key
                                                         && !inForce.Taken(StoreKinds.Revoked).Contains(record.Form.Member(StoreKinds.ClientMember))))
                {
                    return false;
                }
            }

            StoreSeeds.TakeAway(store, key);
            return true;
        }

        /// <summary>
        /// A renewal as the model makes it: from the certificate the step names, or the newest of
        /// the client's certificates admitted, where it is admitted, to a certificate of the name
        /// the step names or the model's answer gives it; whether it was made.
        /// </summary>
        private static bool Renewed(MemoryStore store, JToken step, Clients clients, Dictionary<string, string> names, string where)
        {
            var act = (JArray)step["act"];
            var client = (string)act[2];
            var admitted = AdmittedOf(store, client, clients);
            var from = act.Count > 3 ? (string)act[3] : admitted.LastOrDefault();
            if (from == "old")
            {
                from = admitted.FirstOrDefault();
            }

            if (from == null || !admitted.Contains(from))
            {
                return false;
            }

            var renewed = act.Count > 4
                ? (string)act[4]
                : ((JObject)step["answer"]["valid"]).Properties().Select(certificate => names[certificate.Name]).Single(name => !clients.Names.Contains(name));
            // Its admission alone, as the model's renewal writes it, and as a pairing is written here.
            Paired(store, clients.RenewedAs(from, renewed, StoreSeeds.Served(store)), where);
            return true;
        }

        /// <summary>
        /// The product's entry for an entry of the model's that a step deletes by hand: the single
        /// ledger, the record that took the same certificate away, or what the seal's sequences
        /// touch.
        /// </summary>
        private static string CarryTarget(MemoryStore store, JObject touched, Clients clients, Dictionary<string, string> names, string where)
        {
            if ((string)touched["kind"] != StoreKinds.Withdrawn)
            {
                return Target(store, touched, clients, names, where);
            }

            using (var reading = store.Read())
            {
                var certificate = clients.Admission(names[((string)touched["subject"]).Substring("certificate:".Length)]).AdmissionKey;
                return reading.InForce.Records.Single(record => record.Is(StoreKinds.Withdrawn) && record.Form.Member(StoreKinds.Certificate) == certificate).Hex;
            }
        }

        /// <summary>A step of a sequence of the statements carried, held to the model's file and answer after it.</summary>
        private static void AssertCarried(JToken step, JObject sequence, MemoryStore store, Clients clients, Dictionary<string, string> names, string where)
        {
            using (var reading = store.Read())
            {
                var answer = step["answer"];
                Assert.That(reading.State, Is.EqualTo((string)answer["status"] == "ok" ? StoreState.Whole : StoreState.Stopped), where + ": " + reading.Reason);
                var inForce = reading.InForce;

                Assert.That(
                    CarryKinds.ToDictionary(kind => kind, kind => inForce.Records.Count(record => record.Is(kind))),
                    Is.EquivalentTo(CarryKinds.ToDictionary(kind => kind, kind => ((JArray)step["present"]).Count(item => (string)item["kind"] == kind))),
                    where + ": the records present by kind");
                var tags = StoreKinds.All.ToDictionary(kind => inForce.Key.TagOf(kind), kind => kind.Name);
                Assert.That(
                    CarryKinds.ToDictionary(kind => kind, kind => reading.Deletions.Count(deleted => tags.TryGetValue(StoreFormat.TagNumber(deleted), out var named) && named == kind)),
                    Is.EquivalentTo(CarryKinds.ToDictionary(kind => kind, kind => ((JArray)step["deletions"]).Count(item => (string)item["kind"] == kind))),
                    where + ": the deletion records by kind");

                var ledger = (JObject)step["ledgerRead"];
                Assert.That(
                    new[] { inForce.Ledger.Present.Count, StoreLedgers.InForce(inForce).Count, StoreLedgers.Named(inForce), inForce.HeadsInForce.Select(head => Count(head.Form.Member("after"))).DefaultIfEmpty(0).Max() },
                    Is.EqualTo(new[] { (int)ledger["present"], (int)ledger["inforce"], (int)ledger["names"], (int)ledger["after"] }),
                    where + ": the ledgers present and in force, their names, and the longest after in force");

                // The statements by carrier, each once by what it holds, as `probe/read.py` counts them.
                var chain = (JObject)step["chainRead"];
                var records = inForce.Records.Where(record => record.Is(StoreKinds.Withdrawn)).Select(record => Stated(record.Hex, record.Form.Members)).Distinct().ToList();
                var items = inForce.Items.Where(item => item.Kind == StoreKinds.Withdrawn).Select(item => Stated(item.Member(StoreKinds.Id), item.Members)).Distinct().ToList();
                var carried = inForce.Ledger.Present.SelectMany(present => present.Form.Carried)
                    .Select(statement => statement.Id + " " + statement.Certificate + " " + statement.Renewed + " " + statement.From).Distinct().ToList();
                var carriedInForce = StoreLedgers.InForce(inForce).SelectMany(present => present.Form.Carried).Select(statement => statement.Id).Distinct().ToList();
                var told = inForce.WithdrawnByDeletion.Select(pair => pair.Key + " " + pair.Value + "  ").ToList();
                Assert.That(
                    new[] { records.Count, items.Count, carried.Count, carriedInForce.Count, told.Count, records.Concat(items).Concat(carried).Concat(told).Distinct().Count() },
                    Is.EqualTo(new[] { (int)chain["records"], (int)chain["items"], (int)chain["carried"], (int)chain["inforce"], (int)chain["told"], (int)chain["statements"] }),
                    where + ": the statements by records, items, ledgers present, ledgers in force and deletion records, and in all");

                // Each summary entry's height and names, and its items by kind but the item format.
                var heads = inForce.Heads.OrderBy(head => head.Form.Number).ThenBy(head => Count(head.Form.Member("after"))).ToList();
                var modelHeads = ((JArray)step["heads"]).OrderBy(head => (int)head["height"]).ThenBy(head => (int)head["after"]).ToList();
                Assert.That(
                    heads.Select(head => head.Form.Number + " " + Count(head.Form.Member("after"))),
                    Is.EqualTo(modelHeads.Select(head => (int)head["height"] + " " + (int)head["after"])),
                    where + ": each summary entry's height and names");
                for (var at = 0; at < heads.Count; at++)
                {
                    Assert.That(
                        heads[at].Form.Items.Where(item => item.Kind != StoreKinds.Format).GroupBy(item => item.Kind).ToDictionary(group => group.Key, group => group.Count()),
                        Is.EquivalentTo(((JArray)modelHeads[at]["items"]).GroupBy(item => (string)item["kind"]).ToDictionary(group => group.Key, group => group.Count())),
                        where + ": the items of the summary entry of height " + heads[at].Form.Number + " by kind");
                }

                // The certificates admitted, each by its name, with the names on the list it holds.
                var list = KeePassGate.Acl.ProfileNames.Of(reading).Names;
                Assert.That(list, Is.EqualTo(((JArray)answer["names"]).Select(profile => (string)profile)), where + ": the names on the list");
                var admitted = clients.Names
                    .Select(name => (Name: name, Admitted: StoreAdmissions.Admitted(reading, clients.Admission(name).AdmissionKey)))
                    .Where(pair => pair.Admitted != null)
                    .ToDictionary(pair => pair.Name, pair => string.Join(" ", pair.Admitted.Profiles.Where(list.Contains).OrderBy(profile => profile, StringComparer.Ordinal)));
                Assert.That(
                    admitted,
                    Is.EquivalentTo(((JObject)answer["adm"]).Properties().ToDictionary(
                        certificate => names[certificate.Name],
                        certificate => string.Join(" ", ((JArray)certificate.Value).Select(profile => (string)profile).OrderBy(profile => profile, StringComparer.Ordinal)))),
                    where + ": the certificates admitted, with their names");

                if (reading.State != StoreState.Whole)
                {
                    var losses = StoreLosses.Of(reading);
                    // The model's listing of a stop holds no record of kind `withdrawn` that nothing
                    // restates, which stops its reading all the same, `probe/read.py`: the product's
                    // names that condition beside the model's where those records alone meet it.
                    var expected = ((JArray)step["losses"]["reasons"]).Select(reason => Stops[(string)reason]).ToList();
                    if (losses.NotRestated.Count > 0 && losses.NotRestated.All(hex => inForce.Records.Any(record => record.Hex == hex && record.Is(StoreKinds.Withdrawn))))
                    {
                        expected = expected.Concat(new[] { StoreStop.NotRestated }).OrderBy(stop => losses.Stops.ToList().IndexOf(stop)).ToList();
                    }

                    Assert.That(losses.Stops, Is.EqualTo(expected), where + ": every condition that holds");
                    return;
                }

                var nodes = Tree((JObject)sequence["tree"], KeePassGate.Acl.StoredRules.Of(reading));
                foreach (var node in (JObject)answer["rules"]["gives"])
                {
                    foreach (var profile in (JObject)node.Value)
                    {
                        Assert.That(LettersOf(KeePassGate.Acl.AclResolver.Arrives(nodes[node.Key], profile.Key)), Is.EqualTo((string)profile.Value), where + ": what " + node.Key.Substring(0, 2) + " gives " + profile.Key);
                    }
                }
            }
        }

        /// <summary>A statement of what a record or an item holds, as one text, a member absent written as nothing.</summary>
        private static string Stated(string id, IReadOnlyDictionary<string, string> members)
        {
            members.TryGetValue(StoreKinds.Certificate, out var certificate);
            members.TryGetValue(StoreKinds.Renewed, out var renewed);
            members.TryGetValue(StoreKinds.From, out var from);
            return id + " " + certificate + " " + renewed + " " + from;
        }
    }
}
