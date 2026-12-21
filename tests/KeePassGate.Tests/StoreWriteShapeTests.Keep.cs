using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The sequences of a store kept among several, K1 to K15 and those beside them, played through
    /// the product's acts and held to what the measured model wrote and read after each step,
    /// `STORE.md` §649.
    /// </summary>
    /// <remarks>
    /// **Every act is the product's**, as in the sequences of a store started again: a keep is
    /// `AuthorityService.KeepStore` over the store as it stands, a keep beside an act is the keep
    /// pressed on the KPG tab's buffer and the act pressed after it, written in a single write,
    /// and the other commands are those of the sequences of a store started again. **A file from
    /// outside** is composed under the model's key of its own, as the model's is: a retirement
    /// holding that key and naming no authority of the database, a version at the node N and a
    /// summary entry restating both; or an authority of its own with a retirement naming the
    /// database's authority; or, from somebody who holds the database's key, an authority of its
    /// own with a keep record naming the database's key, each with a summary entry.
    ///
    /// **The two controls are the model's hand-made keeps**: the keep naming nothing in `after`
    /// (K3e) is written as the model wrote it and leaves the store split; the keep naming the
    /// standing keys alone (K13) is refused by the product's write, which holds every keep to every
    /// key found, so the failing form is never written and the sequence ends there.
    /// </remarks>
    public sealed partial class StoreWriteShapeTests
    {
        private static IEnumerable<TestCaseData> KeepSequences()
        {
            return ((JObject)Vectors("Keeps")["sequences"]).Properties()
                .Select(sequence => new TestCaseData(sequence.Name).SetArgDisplayNames(sequence.Name.Substring(0, sequence.Name.IndexOf(':'))));
        }

        [TestCaseSource(nameof(KeepSequences))]
        public void Each_store_a_keep_reads_answers_alike_read_from_the_whole_store_s_forms_and_afresh(string name)
        {
            // The sequence played and held to what the model wrote and read after each step. At
            // the start and after every step, over the store as each copy holds it: each key found
            // read as if it were kept, the keep of each planned over that reading, the store it
            // leaves and the clients of the stores it sets aside, each from the readings the
            // product makes and from readings made afresh for it alone. Those readings change
            // nothing the next step reads, since every reading of a `MemoryStore` is made afresh
            // and each is let go, so the steps play as the model played them.
            PlayedKeeps(name);
        }

        /// <summary>
        /// A sequence of the keep vectors played and held to the model, with
        /// <see cref="ReadsAsAfresh"/> asked at the start and after every step about the copy it
        /// changed.
        /// </summary>
        private static void PlayedKeeps(string name)
        {
            var sequence = (JObject)VectorsAsText("Keeps")["sequences"][name];
            var steps = (JArray)sequence["steps"];
            var moment = DateTimeOffset.Parse((string)steps[0]["clock"], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
            var shortName = name.Substring(0, name.IndexOf(':'));
            using (var clients = new Clients())
            {
                var first = new MemoryStore();
                StoreSeeds.Authority(first);
                Started(first, clients);
                StartedNamed(first, "pf");
                StartedRules(first, sequence);
                first.Tree.AddRange(new[] { (string)sequence["tree"]["root"] }
                    .Concat(((JObject)sequence["tree"]["groups"]).Properties().Select(group => group.Name))
                    .Select(StoreComposer.BytesOf));
                var copies = new[] { first }.Concat(Enumerable.Range(1, steps.Max(step => (int)step["copy"])).Select(copy => first.Copy())).ToArray();
                var start = (JObject)sequence["start"]["answer"]["rules"]["gives"];
                var gives = copies.Select(copy => start).ToArray();
                var labels = ((JObject)sequence["clients"]).Properties().ToDictionary(client => (string)client.Value, client => client.Name, StringComparer.Ordinal);
                var authorities = new Dictionary<string, string>(StringComparer.Ordinal);
                Authorities(sequence["start"], first, authorities);

                var modelKeys = ModelKeys(sequence);
                var byModelName = modelKeys.ToDictionary(key => StoreComposer.KeyName(key.Value), key => key.Key, StringComparer.Ordinal);
                var keys = new Dictionary<string, string>(StringComparer.Ordinal);
                var edited = new HashSet<string>(StringComparer.Ordinal);
                Keys(sequence["start"], first, keys);
                AssertStarted(sequence["start"], sequence, first, clients, labels, authorities, modelKeys, byModelName, keys, shortName + ", the start");
                ReadsAsAfresh(first, shortName + ", the start");

                foreach (var step in steps)
                {
                    var command = (string)step["command"];
                    var copy = (int)step["copy"];
                    var store = copies[copy];
                    var where = shortName + ", step " + steps.IndexOf(step) + ", " + command;

                    bool played;
                    switch (command)
                    {
                        case "Keep store":
                        case "Keep store and act":
                            if (Controlled(step))
                            {
                                if (!KeptByHand(store, step, keys, where))
                                {
                                    // The failing form of O1, refused: the sequence ends where the
                                    // model's copy wrote what the product never writes.
                                    return;
                                }

                                played = true;
                                break;
                            }

                            played = KeptOver(store, sequence, step, clients, keys, gives[copy], moment, where);
                            break;
                        case "Merge a file from outside":
                            FromOutside(store, sequence, step, keys, authorities);
                            played = true;
                            break;
                        case "Overwrite if newer":
                            store.OverwriteIfNewer(copies[(int)step["act"][3]]);
                            played = true;
                            break;
                        case "Save":
                            // The model's save marks nothing the store reads.
                            played = false;
                            break;
                        case "Delete by hand" when (string)step["act"][2][0] == "kept":
                            // A keep record under whichever key it is, a stop under a key set aside
                            // among them, by the key it names.
                            var deleted = KeepRecordNaming(store, keys[byModelName[((string)Touched(step)["subject"]).Substring("key:".Length)]], where);
                            store.Drop(deleted);
                            if ((int)step["act"][3] == 1)
                            {
                                store.Delete(StoreComposer.BytesOf(deleted));
                            }

                            played = true;
                            break;
                        default:
                            played = PlayedStarting(store, copies, sequence, step, clients, labels, authorities, byModelName, keys, edited, gives[copy], moment, where);
                            break;
                    }

                    Assert.That(played, Is.EqualTo((bool)step["played"]), where + ": played where the model's copy played it");
                    if (command == "Pair" && played)
                    {
                        foreach (var paired in ((JArray)step["present"]).Where(item => (string)item["kind"] == "client")
                                     .Select(item => ((string)item["subject"]).Substring("client:".Length))
                                     .Where(key => !labels.ContainsKey(key)))
                        {
                            labels[paired] = clients.Last;
                        }
                    }

                    if (command == "Renew" && played)
                    {
                        foreach (var renewed in ((JObject)step["answer"]["adm"]).Properties().Select(client => client.Name).Where(key => !labels.ContainsKey(key)))
                        {
                            labels[renewed] = (string)step["act"][2] + ".1";
                        }
                    }

                    Authorities(step, store, authorities);
                    Keys(step, store, keys);
                    AssertStarted(step, sequence, store, clients, labels, authorities, modelKeys, byModelName, keys, where);
                    ReadsAsAfresh(store, where);
                    gives[copy] = (JObject)step["answer"]["rules"]["gives"];
                }
            }
        }

        /// <summary>The identifier of the keep record naming this key, under whichever key found it is.</summary>
        private static string KeepRecordNaming(MemoryStore store, string named, string where)
        {
            using (var reading = store.Read())
            {
                var found = new List<string>();
                foreach (var key in reading.Found)
                {
                    using (var alone = reading.AsIf(key.Name))
                    {
                        found.AddRange(alone.InForce.Records.Where(record => record.Is(StoreKinds.Kept) && record.Form.Member(StoreKinds.Key) == named).Select(record => record.Hex));
                    }
                }

                Assert.That(found, Has.Count.EqualTo(1), where + ": the keep record naming the key");
                return found[0];
            }
        }

        /// <summary>Whether a keep of a step is among the model's hand-made controls.</summary>
        private static bool Controlled(JToken step)
        {
            var act = (JArray)step["act"];
            return act.Count > 3 && act[3].Type == JTokenType.String;
        }

        /// <summary>
        /// The product's key a step's keep names: by the model's label, or, for a key the model
        /// names by its place, the key that stands alone once the model's copy kept it; where the
        /// model's copy kept nothing, any key found, which the product refuses as well.
        /// </summary>
        private static string KeptKey(MemoryStore store, JToken step, Dictionary<string, string> keys)
        {
            var label = (string)step["act"][2];
            var standing = ((JArray)step["keysRead"]["standing"]).Select(named => (string)named).ToList();
            if (label.StartsWith("#", StringComparison.Ordinal))
            {
                label = (bool)step["played"] && standing.Count == 1 ? standing[0] : null;
            }

            string kept;
            if (label != null && keys.TryGetValue(label, out kept))
            {
                return kept;
            }

            using (var reading = store.Read())
            {
                return reading.Found.Select(found => found.Name).FirstOrDefault() ?? new string('0', 64);
            }
        }

        /// <summary>
        /// A keep of a step played through the product, alone or with the act beside it in a single
        /// write; whether it was written.
        /// </summary>
        private static bool KeptOver(
            MemoryStore store, JObject sequence, JToken step, Clients clients, Dictionary<string, string> keys, JObject gives, DateTimeOffset now, string where)
        {
            var kept = KeptKey(store, step, keys);
            List<string> found;
            bool split;
            using (var reading = store.Read())
            {
                found = reading.Judged ? reading.Found.Select(key => key.Name).ToList() : new List<string>();
                split = reading.State == StoreState.Split;
            }

            var act = (JArray)step["act"];
            if ((string)step["command"] == "Keep store")
            {
                return Service(store).KeepStore(kept, found, split).Succeeded;
            }

            // The keep pressed on the KPG tab's buffer and the act pressed after it, over the store
            // as the keep leaves it, written in a single write.
            var buffer = new PendingRecords(() => store);
            var pressed = Service(buffer).KeepStore(kept, found, split);
            if (!pressed.Succeeded)
            {
                buffer.Discard();
                return false;
            }

            var inner = (JArray)act[3];
            var command = KeptBeside[(string)inner[0]];
            var innerStep = (JObject)step.DeepClone();
            innerStep["command"] = command;
            innerStep["act"] = inner;
            Assert.That(PlayedOver(buffer, sequence, innerStep, inner, command, clients, gives, now, where), Is.True, where + ": the act over the store kept");
            try
            {
                var composed = buffer.Composed().Where(made => made != null).ToList();
                Assert.That(composed[0].Keeps, Is.True, where + ": the keep first");
                var done = store.Write(composed);
                Assert.That(done.Taken, Is.True, where + ": " + done.Reason);
                Assert.That(done.Acts, Has.Count.EqualTo(2), where + ": the keep and the act, in a single write");
                Assert.That(done.Kept.Key, Is.EqualTo(kept), where + ": the key kept");
                return true;
            }
            finally
            {
                buffer.Discard();
            }
        }

        /// <summary>The model's act beside a keep, by the command the sequences play it as.</summary>
        private static readonly Dictionary<string, string> KeptBeside = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "revoke", "Revoke" },
            { "padd", "Add name" },
            { "rule", "Set rows" },
            { "pair", "Pair" },
        };

        /// <summary>
        /// A hand-made keep of the model's: naming nothing in `after`, written as the model
        /// wrote it, true; naming the standing keys alone, refused by the product's write, false.
        /// </summary>
        private static bool KeptByHand(MemoryStore store, JToken step, Dictionary<string, string> keys, string where)
        {
            var kept = KeptKey(store, step, keys);
            var form = (string)step["act"][3];
            using (var reading = store.Read())
            {
                var named = form == "standing"
                    ? reading.Standing.Where(name => name != kept).ToList()
                    : reading.Found.Select(found => found.Name).Where(name => name != kept).ToList();
                var key = reading.Found.Single(found => found.Name == kept).Bytes;
                var stops = reading.Found.Where(found => named.Contains(found.Name))
                    .Select(found => StoreRecord.Compose(found.Bytes, StoreKinds.Kept, new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        { StoreKinds.Key, kept },
                        { StoreKinds.After, string.Empty },
                    }))
                    .ToList();
                var after = form == "standing"
                    ? string.Join(" ", reading.KeptRead.Concat(stops.Select(stop => stop.Hex)).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal))
                    : string.Empty;
                var records = new List<StoreRecord>(stops);
                records.AddRange(named.Select(other => StoreRecord.Compose(key, StoreKinds.Kept, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { StoreKinds.Key, other },
                    { StoreKinds.After, after },
                })));
                var handMade = new StoreAct(KeepActs.Name, key, kept, records, null, keeps: true);
                try
                {
                    if (form == "standing")
                    {
                        var refused = StoreWrite.Plan(reading, new[] { handMade }, "0.3.0");
                        Assert.That(refused.Refused, Does.Contain("a store key is found that the keep sets nothing aside for"), where + ": the failing form of O1 refused");
                        return false;
                    }

                    var done = store.Write(new[] { handMade });
                    Assert.That(done.Taken, Is.True, where + ": " + done.Reason);
                    return true;
                }
                finally
                {
                    handMade.Forget();
                }
            }
        }

        /// <summary>
        /// A file from outside merged in, under the model's key of its own, as the model's is: plain,
        /// with an authority of its own, or from somebody who holds the database's key.
        /// </summary>
        private static void FromOutside(MemoryStore store, JObject sequence, JToken step, Dictionary<string, string> keys, Dictionary<string, string> authorities)
        {
            var label = ((JObject)sequence["keys"]).Properties().Select(key => key.Name).Single(key => key.StartsWith("F", StringComparison.Ordinal));
            var key = StoreComposer.BytesOf((string)sequence["keys"][label]);
            keys[label] = StoreComposer.KeyName(key);
            var number = label.Substring(1);
            var items = new List<string>();
            switch ((string)step["act"][2])
            {
                case "plain":
                    var retiredId = new string('9', 64);
                    authorities["z9"] = retiredId;
                    store.Put(StoreComposer.Record(key, "retired", "authority:" + retiredId, StoreComposer.Content(("authority", retiredId), ("storeKey", StoreComposer.HexOf(key)))));
                    items.Add(StoreComposer.Item(("authority", retiredId), ("kind", "retired")));
                    var node = (string)sequence["nodes"]["N"];
                    var version = StoreComposer.RuleVersion(key, StoreComposer.RowObject(node, "pf"), "row:RU");
                    store.Put(version);
                    items.Add(StoreComposer.Item(("after", string.Empty), ("doc", "row:RU"), ("id", version.Hex), ("kind", "version"), ("object", StoreComposer.RowObject(node, "pf"))));
                    break;
                case "auth":
                    store.Put(StoreRecords.Authority(key, 'f'));
                    authorities["f" + number] = StoreRecords.Hex('f');
                    store.Put(StoreComposer.Record(key, "retired", "authority:" + authorities["a0"], StoreComposer.Content(("authority", authorities["a0"]))));
                    items.Add(StoreComposer.Item(("authority", authorities["a0"]), ("kind", "retired")));
                    break;
                case "holder":
                    store.Put(StoreRecords.Authority(key, 'f'));
                    authorities["f" + number] = StoreRecords.Hex('f');
                    var kept = StoreComposer.Record(key, "kept", "key:" + keys["K"], StoreComposer.Content(("after", string.Empty), ("key", keys["K"])));
                    store.Put(kept);
                    items.Add(StoreComposer.Item(("after", string.Empty), ("id", kept.Hex), ("key", keys["K"]), ("kind", "kept")));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(step), (string)step["act"][2], "a file from outside this test does not compose");
            }

            store.Put(StoreRecords.Head(key, 1, string.Empty, items.ToArray()));
        }

        /// <summary>
        /// Holds what the product reads of each store a keep would keep to what readings made
        /// afresh for it alone read: the store read as if each key found were kept, the keep of
        /// that key planned over it, why it could not be kept, the store its write leaves and the
        /// clients of the stores it sets aside; and the whole store's keys left whole once each of
        /// those readings is let go.
        /// </summary>
        private static void ReadsAsAfresh(MemoryStore store, string where)
        {
            using (var reading = store.Read())
            {
                if (!reading.Judged || reading.Found.Count == 0)
                {
                    return;
                }

                var keys = reading.Found.Select(found => Hex.Of(found.Bytes)).ToList();
                var nodes = store.Tree.Count == 0 ? null : store.Tree.ToList();
                foreach (var name in reading.Found.Select(found => found.Name).ToList())
                {
                    var about = where + ", the store under " + name.Substring(0, 8);
                    using (var shared = reading.AsIf(name))
                    {
                        var forms = new StoreKept();
                        try
                        {
                            var afresh = StoreReading.Of(reading.Candidates, reading.Deletions, null, forms, nodes == null ? null : (Func<IEnumerable<byte[]>>)(() => nodes), name);
                            Assert.That(Described(shared), Is.EqualTo(Described(afresh)), about + " read as if its key were kept");
                            Assert.That(ClientReaches.Admitted(shared, DateTimeOffset.UtcNow), Is.EqualTo(ClientReaches.Admitted(afresh, DateTimeOffset.UtcNow)), about + ", its clients");
                            var described = Described(shared);
                            var held = KeysOf(shared);
                            KeptAlike(store, reading, name, shared, afresh, nodes, about);

                            // Every reading the keep's plan made from this reading is let go by
                            // then: this reading's keys are whole, and it answers as before.
                            Assert.That(KeysOf(shared), Is.EqualTo(held), about + ": its keys, whole once every reading made from it is let go");
                            Assert.That(Described(shared), Is.EqualTo(described), about + ", read again once every reading made from it is let go");
                        }
                        finally
                        {
                            forms.Clear();
                        }
                    }
                }

                Assert.That(reading.Found.Select(found => Hex.Of(found.Bytes)), Is.EqualTo(keys), where + ": the keys found, whole once every reading made from the store is let go");
            }
        }

        /// <summary>
        /// The keep of a key planned over the store read as if it were kept, once over the
        /// product's reading and once over a reading made afresh: why it could not be kept, the
        /// plan, the store its write leaves, read afresh as well, and the clients set aside.
        /// </summary>
        private static void KeptAlike(
            MemoryStore store, StoreReading reading, string name, StoreReading shared, StoreReading afresh, IReadOnlyList<byte[]> nodes, string about)
        {
            string refused;
            var act = KeepActs.Keep(reading, name, out refused);
            if (act == null)
            {
                return;
            }

            try
            {
                // The plan over the product's reading first, alone, and its keys held whole once
                // the reading of what the keep leaves, made from it, is let go: before anything
                // else is read of it.
                var held = KeysOf(shared);
                var unkept = Refusal(KeepActs.Unkept(reading, act, store.Line, shared));
                Assert.That(KeysOf(shared), Is.EqualTo(held), about + ": its keys, whole once the reading of what the keep leaves is let go");
                Assert.That(unkept, Is.EqualTo(Refusal(KeepActs.Unkept(reading, act, store.Line, afresh))), about + ", why it could not be kept");

                var write = CompactActs.Planned(reading, new[] { act }, store.Plugin, store.Line, shared);
                var again = CompactActs.Planned(reading, new[] { act }, store.Plugin, store.Line, afresh);
                Assert.That(Planned(write), Is.EqualTo(Planned(again)), about + ", the keep planned");
                if (write.Refused != null || write.Empty)
                {
                    return;
                }

                var applied = write.Applied(reading.Candidates, reading.Deletions);
                using (var left = StoreReading.Afresh(applied.Key, applied.Value))
                {
                    Assert.That(
                        string.Join(" ", write.Left.Standing) + "|" + write.Left.State + "|" + write.Left.Reason,
                        Is.EqualTo(string.Join(" ", left.Standing) + "|" + left.State + "|" + left.Reason),
                        about + ", the store the keep leaves");
                }

                var setAside = 0;
                foreach (var other in reading.Found.Select(found => found.Name).Where(found => found != name))
                {
                    var forms = new StoreKept();
                    try
                    {
                        setAside += ClientReaches.Admitted(
                            StoreReading.Of(reading.Candidates, reading.Deletions, null, forms, nodes == null ? null : (Func<IEnumerable<byte[]>>)(() => nodes), other),
                            DateTimeOffset.UtcNow);
                    }
                    finally
                    {
                        forms.Clear();
                    }
                }

                write.CountKept(reading);
                Assert.That(write.Kept.Clients, Is.EqualTo(setAside), about + ", the clients of the stores the keep sets aside");
            }
            finally
            {
                act.Forget();
            }
        }

        /// <summary>
        /// The bytes of every key a reading holds: each key found, and the key in force and the
        /// key each record in force holds, where something is in force.
        /// </summary>
        private static List<string> KeysOf(StoreReading reading)
        {
            var keys = reading.Found.Select(found => Hex.Of(found.Bytes)).ToList();
            if (reading.InForce != null)
            {
                keys.Add(Hex.Of(reading.InForce.Key.Bytes));
                keys.AddRange(reading.InForce.Records.Where(record => record.Form.StoreKey != null).Select(record => Hex.Of(record.Form.StoreKey.Bytes)));
            }

            return keys;
        }

        private static string Refusal(KeepRefusal refusal)
        {
            return refusal == null ? "keepable" : refusal.Kind + ": " + refusal.Reason;
        }

        /// <summary>
        /// What a plan comes to: refused and why, or what it adds, each record by what it holds
        /// but the random member every content holds, what it deletes and what it sets back.
        /// </summary>
        private static string Planned(StoreWrite write)
        {
            return string.Join(
                "\n",
                "refused " + write.Refused + " no room " + write.NoRoom + " empty " + write.Empty,
                "add " + string.Join(" ", write.Add.Select(record => record.Kind
                    + "{" + string.Join(",", record.Members.Where(member => member.Key != StoreKinds.Nonce).OrderBy(member => member.Key, StringComparer.Ordinal).Select(member => member.Key + "=" + member.Value)) + "}"
                    + "[" + string.Join(",", record.Strings.Where(pair => pair.Key.StartsWith(StoreFormat.ItemPrefix, StringComparison.Ordinal)).OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value)) + "]")),
                "delete " + string.Join(" ", write.Delete),
                "deletions " + string.Join(" ", write.Deletions),
                "set back " + string.Join(" ", write.SetBack.Select(pair => pair.Key + ":" + pair.Value)),
                "left out " + string.Join(" ", write.LeftOut),
                "left " + (write.Left == null ? "none" : string.Join(" ", write.Left.Standing) + " " + write.Left.State + " " + write.Left.Reason));
        }

        /// <summary>
        /// Everything a reading answers that a keep, the choice of a store or the clients set aside
        /// read of it, as text.
        /// </summary>
        private static string Described(StoreReading reading)
        {
            var lines = new List<string>
            {
                "state " + reading.State + " " + reading.Reason + " judged " + reading.Judged,
                "found " + string.Join(" ", reading.Found.Select(found => found.Name)),
                "standing " + string.Join(" ", reading.Standing),
                "kept read " + string.Join(" ", reading.KeptRead),
                "damaged " + string.Join(" ", reading.Damaged.Select(damaged => damaged.Hex + ":" + damaged.Kind)),
                "passed " + reading.Passed + " by history " + reading.ByHistory,
                "passed over " + string.Join(" ", reading.PassedOver.Select(candidate => candidate.Hex)),
                "answering " + string.Join(" ", reading.Answering.Select(record => record.Hex)),
            };

            var inForce = reading.InForce;
            if (inForce != null)
            {
                lines.Add("key " + inForce.Key.Name + " format " + inForce.Format + " plugin " + inForce.Plugin);
                lines.Add("records " + string.Join(" ", inForce.Records.Select(record => record.Hex + ":" + record.Index + ":" + record.Form.Kind + ":" + record.InForce)));
                lines.Add("after " + string.Join(" ", inForce.After.OrderBy(id => id, StringComparer.Ordinal)));
                lines.Add("heads " + string.Join(" ", inForce.HeadsInForce.Select(record => record.Hex)) + " lost " + string.Join(" ", inForce.LostHeads) + " ledgers lost " + string.Join(" ", inForce.LostLedgers));
                lines.Add("not restated " + string.Join(" ", inForce.NotRestated().Select(record => record.Hex)));
                lines.Add("restated " + string.Join(" ", inForce.Restated().Select(item => item.Kind + "{" + string.Join(",", item.Members.OrderBy(member => member.Key, StringComparer.Ordinal).Select(member => member.Key + "=" + member.Value)) + "}")));
                lines.Add("objects " + string.Join(" ", inForce.Objects.OrderBy(text => text, StringComparer.Ordinal).Select(text => text + "=" + string.Join(",", inForce.VersionsOf(text).Select(version => version.Id)))));
                var room = inForce.Room;
                lines.Add("room " + room.Items + " " + room.Named + " " + room.Height + " " + room.HasRoom + " " + room.ItemsLeft + " " + room.Reason);
            }

            return string.Join("\n", lines);
        }
    }
}
