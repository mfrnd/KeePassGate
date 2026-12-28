using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The statements of certificates taken away that a ledger of replaced entries carries,
    /// `STORE.md` §611 and §648: the ledger's strings `KPG.W.nnnn` composed and read, and what a
    /// store reads where a ledger carries a statement, held to what the measured code composed
    /// and read.
    /// </summary>
    /// <remarks>
    /// `tests/Shared/StoreCarryVectors.json` holds, under `records`, ledgers `probe/store.py`
    /// composed from the names and the statements written beside each, and under `meanings`
    /// small stores with what `probe/read.py` answered for each, `STORE.md` §648 on. Its
    /// `sequences` are played by `StoreWriteShapeTests`.
    /// </remarks>
    [TestFixture]
    public sealed class StoreCarriedTests
    {
        /// <summary>A carried statement's `from` where it holds none, typed for the tuples that carry it.</summary>
        private const string NoFrom = null;

        private static readonly Dictionary<string, StoreState> States = new Dictionary<string, StoreState>
        {
            { "ok", StoreState.Whole },
            { "incomplete", StoreState.Stopped },
        };

        private static IEnumerable<TestCaseData> Records()
        {
            return ((JObject)Vectors()["records"]).Properties().Select(record => new TestCaseData(record.Name).SetArgDisplayNames(record.Name));
        }

        private static IEnumerable<TestCaseData> Meanings()
        {
            return ((JObject)Vectors()["meanings"]).Properties().Select(meaning => new TestCaseData(meaning.Name).SetArgDisplayNames(meaning.Name));
        }

        [TestCaseSource(nameof(Records))]
        public void A_ledger_carrying_statements_is_composed_as_the_measured_code_composed_it(string name)
        {
            var vector = (JObject)Vectors()["records"][name];
            var key = StoreComposer.BytesOf((string)vector["key"]);
            var members = ((JObject)vector["members"]).Properties().ToDictionary(member => member.Name, member => (string)member.Value);
            var statements = ((JArray)vector["statements"]).Select(Carried).ToList();

            var record = StoreRecord.Compose(key, (string)vector["kind"], members, names: ((JArray)vector["names"]).Select(id => (string)id), statements: statements);

            Assert.That(record.Content, Is.EqualTo((string)vector["content"]), "the content");
            Assert.That(record.Check, Is.EqualTo((string)vector["check"]), "the check, over the strings of statements as well");
            Assert.That(record.Hex, Is.EqualTo((string)vector["id"]), "the identifier");
            Assert.That(
                record.Strings,
                Is.EquivalentTo(((JObject)vector["strings"]).Properties().ToDictionary(member => member.Name, member => (string)member.Value)),
                "every string of the entry");
            Assert.That(record.Carried, Is.EquivalentTo(statements), "the statements it carries");

            // Read back as the ledger it is: the names and every statement, text for text.
            var form = StoreVersions.Checked(record.Strings);
            Assert.That(form.Fails, Is.Null);
            Assert.That(form.Replaces.All.Select(identifier => identifier.ToString()), Is.EqualTo(((JArray)vector["names"]).Select(id => (string)id)));
            Assert.That(
                form.Carried.Select(Text),
                Is.EqualTo(statements.OrderBy(statement => statement.Id, StringComparer.Ordinal).Select(Text)),
                "every statement as it was composed");
            Assert.That(StoreVersions.Passes(key, record.Strings), Is.True);
        }

        [TestCaseSource(nameof(Meanings))]
        public void A_store_with_a_ledger_carrying_statements_reads_as_the_measured_reading_read_it(string name)
        {
            // Compared: the state; the statements by carrier, as `probe/read.py` counts them, each
            // once by what it holds, and of the ledgers in force by identifier; the ledgers; and
            // where the store is whole, which certificates are admitted.
            var store = (JObject)Vectors()["meanings"][name];
            using (var reading = RuleVectors.Reading(store))
            {
                Assert.That(reading.State, Is.EqualTo(States[(string)store["status"]]), reading.Reason);
                var inForce = reading.InForce;
                var chain = (JObject)store["chain"];
                var records = inForce.Records.Where(record => record.Is(StoreKinds.Withdrawn)).Select(record => Statement(record.Hex, record.Form.Members)).ToList();
                var items = inForce.Items.Where(item => item.Kind == StoreKinds.Withdrawn).Select(item => Statement(item.Member(StoreKinds.Id), item.Members)).Distinct().ToList();
                var carried = inForce.Ledger.Present.SelectMany(ledger => ledger.Form.Carried).Select(Text).Distinct().ToList();
                var carriedInForce = StoreLedgers.InForce(inForce).SelectMany(ledger => ledger.Form.Carried).Select(statement => statement.Id).Distinct().ToList();
                var told = inForce.WithdrawnByDeletion.Select(pair => pair.Key + " " + pair.Value + " " + string.Empty + " ").ToList();
                var statements = records.Concat(items).Concat(carried).Concat(told).Distinct().ToList();
                Assert.That(
                    new[] { records.Count, items.Count, carried.Count, carriedInForce.Count, told.Count, statements.Count },
                    Is.EqualTo(new[] { (int)chain["records"], (int)chain["items"], (int)chain["carried"], (int)chain["inforce"], (int)chain["told"], (int)chain["statements"] }),
                    "the statements by records, items, ledgers present, ledgers in force and deletion records, and in all");

                var ledger = (JObject)store["ledger"];
                Assert.That(
                    new[] { inForce.Ledger.Present.Count, StoreLedgers.InForce(inForce).Count, StoreLedgers.Named(inForce) },
                    Is.EqualTo(new[] { (int)ledger["present"], (int)ledger["inforce"], (int)ledger["names"] }),
                    "the ledgers present and in force, and the identifiers they name");

                if (reading.State != StoreState.Whole)
                {
                    return;
                }

                // Judged under the issuer the admissions name, since the authority of the store
                // holds an invented certificate, which no gate serves, `STORE.md` §614.
                var issuer = inForce.Admissions.Select(record => record.Form.Member(StoreKinds.Issuer)).First();
                var listing = StoreAdmissions.Listing(reading, issuer);
                Assert.That(
                    listing.Records.Where(record => listing.StandingOf(record) == AdmissionStanding.Admitted).Select(record => record.AdmissionKey).OrderBy(key => key, StringComparer.Ordinal),
                    Is.EqualTo(((JObject)store["adm"]).Properties().Select(admitted => admitted.Name).OrderBy(key => key, StringComparer.Ordinal)),
                    "the certificates admitted");
            }
        }

        [Test]
        public void A_record_a_ledger_carries_needs_no_item_and_its_statement_is_counted_once()
        {
            // `STORE.md` §624: the record is restated by the ledger carrying the same under its
            // identifier, so the store is whole with no item for it; the statement takes its
            // certificate away and is a single statement, `STORE.md` §648.
            var store = new ComposedStore(One);
            var record = store.Add(Withdrawn(One, Hex('c'), Hex('d')));
            store.Add(StoreComposer.Ledger(One, Array.Empty<string>(), new[] { (record.Hex, Hex('c'), Hex('d'), NoFrom) }));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(new[] { Hex('c') }));
                Assert.That(reading.InForce.StatementsOf(Hex('c')), Has.Count.EqualTo(1));
                Assert.That(reading.InForce.StatementsOf(Hex('c'))[0].Names(Hex('d')), Is.True);
            }
        }

        [Test]
        public void A_record_a_ledger_carries_otherwise_is_not_restated()
        {
            // The same identifier with another `renewed` restates nothing, `STORE.md` §648, "The
            // item that restates it": the store stops on the record nothing restates.
            var store = new ComposedStore(One);
            var record = store.Add(Withdrawn(One, Hex('c'), Hex('d')));
            store.Add(StoreComposer.Ledger(One, Array.Empty<string>(), new[] { (record.Hex, Hex('c'), string.Empty, NoFrom) }));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Stopped));
                Assert.That(reading.InForce.NotRestated().Select(found => found.Hex), Is.EqualTo(new[] { record.Hex }));
            }
        }

        [Test]
        public void A_record_back_beside_a_ledger_that_carries_it_otherwise_is_restated_by_the_next_write()
        {
            // The ledger was written while a deletion record alone told of the record, so its
            // statement names no renewal; a merge then brought the record back, with an earlier
            // summary entry restating it.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var record = Withdrawn(One, Hex('c'), Hex('d'));
            store.Put(record);
            store.Put(StoreComposer.Ledger(One, Array.Empty<string>(), new[] { (record.Hex, Hex('c'), string.Empty, NoFrom) }));
            store.Put(StoreRecords.Head(One, 1, string.Empty, StoreComposer.Item(("certificate", Hex('c')), ("id", record.Hex), ("kind", "withdrawn"), ("renewed", Hex('d')))));

            StoreSeeds.Name(store, "pf");

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.HeadsInForce.Single().Form.Items.Single(item => item.Kind == StoreKinds.Withdrawn).Member("renewed"), Is.EqualTo(Hex('d')));
            }
        }

        [Test]
        public void A_deletion_record_of_a_record_a_ledger_carries_adds_nothing()
        {
            // The record deleted by hand with a deletion record, the ledger carrying its
            // statement: the deletion record is answered, and no statement naming nothing stands
            // beside the statement the ledger carries, `STORE.md` §648.
            var store = new ComposedStore(One);
            var record = Withdrawn(One, Hex('c'), Hex('d'));
            store.Add(Client(One, Hex('c')));
            store.Delete(record);
            store.Add(StoreComposer.Ledger(One, Array.Empty<string>(), new[] { (record.Hex, Hex('c'), Hex('d'), NoFrom) }));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.WithdrawnByDeletion, Is.Empty, "answered by the ledger");
                Assert.That(reading.InForce.StatementsOf(Hex('c')), Has.Count.EqualTo(1));
                Assert.That(reading.InForce.StatementsOf(Hex('c'))[0].Names(Hex('d')), Is.True, "the ledger's statement, which names the renewal");
            }
        }

        [Test]
        public void A_ledger_out_of_force_still_carries_its_statements_and_the_room_counts_their_items()
        {
            // `STORE.md` §648: a statement a ledger present carries counts whether or not the
            // ledger is in force; §611 and §627: a write writes an item for a statement only no
            // ledger in force carries, so the room counts an item for it once its ledger is out
            // of force, and none while it is in force.
            var carried = new[] { (new string('1', 32), Hex('c'), string.Empty, NoFrom) };
            var inForce = new ComposedStore(One);
            inForce.Add(StoreComposer.Ledger(One, Array.Empty<string>(), carried));
            var outOfForce = new ComposedStore(One);
            outOfForce.Delete(outOfForce.Add(StoreComposer.Ledger(One, Array.Empty<string>(), carried)));
            var none = new ComposedStore(One);

            using (var held = inForce.Read())
            using (var deleted = outOfForce.Read())
            using (var empty = none.Read())
            {
                Assert.That(held.InForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(new[] { Hex('c') }));
                Assert.That(deleted.InForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(new[] { Hex('c') }), "out of force, still a statement");
                Assert.That(held.InForce.Room.Items, Is.EqualTo(empty.InForce.Room.Items), "no item for a statement a ledger in force carries");
                Assert.That(deleted.InForce.Room.Items, Is.EqualTo(empty.InForce.Room.Items + 1), "an item for a statement no ledger in force carries");
                Assert.That(held.InForce.Restated().Count(item => item.Kind == StoreKinds.Withdrawn), Is.Zero);
                Assert.That(deleted.InForce.Restated().Count(item => item.Kind == StoreKinds.Withdrawn), Is.EqualTo(1));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_write_writes_no_item_for_a_statement_a_ledger_in_force_carries_and_deletes_the_admission_it_takes_away(bool inForce)
        {
            // `STORE.md` §611 and §627: a write of the plugin's own restates a statement by no item
            // where a ledger in force carries it, and by its item where the ledger carrying it is
            // out of force; either way the admission of its certificate goes in the same write,
            // since what a ledger carries is a statement.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var admission = StoreComposer.Record(One, "client", "client:" + Hex('9'), StoreComposer.Content(("certificate", Hex('c')), ("client", Hex('9'))));
            store.Put(admission);
            var ledger = StoreComposer.Ledger(One, Array.Empty<string>(), new[] { (new string('1', 32), Hex('c'), string.Empty, NoFrom) });
            store.Put(ledger);
            if (!inForce)
            {
                // Out of force by a ledger naming it, which carries nothing.
                store.Put(StoreComposer.Ledger(One, new[] { ledger.Hex }, Array.Empty<(string, string, string, string)>()));
            }

            store.Put(StoreRecords.Head(One, 1, string.Empty));

            StoreSeeds.Name(store, "pf");

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var head = reading.InForce.HeadsInForce.Single();
                Assert.That(head.Form.Items.Count(item => item.Kind == StoreKinds.Withdrawn), Is.EqualTo(inForce ? 0 : 1));
                Assert.That(reading.InForce.Admissions.Select(record => record.Hex), Does.Not.Contain(admission.Hex), "the admission it takes away deleted");
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Is.EquivalentTo(new[] { Hex('c') }));
            }
        }

        [TestCase("a gap in the numbering")]
        [TestCase("a string longer than the plugin writes")]
        [TestCase("a name that is no identifier")]
        [TestCase("names not ascending across the record")]
        [TestCase("a statement of a single text")]
        [TestCase("a statement of four texts")]
        [TestCase("a text where an array goes")]
        [TestCase("an empty object")]
        [TestCase("not an object")]
        [TestCase("neither names nor statements")]
        public void A_ledger_whose_strings_of_statements_do_not_read_a_single_way_is_damage(string how)
        {
            // `STORE.md` §611 and §621: a ledger whose strings `KPG.W.nnnn` do not read a single
            // way is damage, as a ledger whose names do not read is, and stops the store.
            var first = new string('1', 32);
            var second = new string('2', 32);
            var strings = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                { StoreComposer.Kind, "replaced" },
                { StoreComposer.Data, StoreComposer.Content() },
                { "KPG.W.0001", "{\"" + first + "\":[\"" + Hex('c') + "\",\"\"]}" },
            };
            switch (how)
            {
                case "a gap in the numbering":
                    strings["KPG.W.0003"] = "{\"" + second + "\":[\"" + Hex('c') + "\",\"\"]}";
                    break;
                case "a string longer than the plugin writes":
                    strings["KPG.W.0001"] = "{\"" + first + "\":[\"" + Hex('c') + "\",\"" + new string('a', StoreFormat.MaxWritten) + "\"]}";
                    break;
                case "a name that is no identifier":
                    strings["KPG.W.0001"] = "{\"" + first.ToUpperInvariant().Replace('1', 'A') + "\":[\"" + Hex('c') + "\",\"\"]}";
                    break;
                case "names not ascending across the record":
                    strings["KPG.W.0001"] = "{\"" + second + "\":[\"" + Hex('c') + "\",\"\"]}";
                    strings["KPG.W.0002"] = "{\"" + first + "\":[\"" + Hex('c') + "\",\"\"]}";
                    break;
                case "a statement of a single text":
                    strings["KPG.W.0001"] = "{\"" + first + "\":[\"" + Hex('c') + "\"]}";
                    break;
                case "a statement of four texts":
                    strings["KPG.W.0001"] = "{\"" + first + "\":[\"" + Hex('c') + "\",\"\",\"" + Hex('d') + "\",\"" + Hex('e') + "\"]}";
                    break;
                case "a text where an array goes":
                    strings["KPG.W.0001"] = "{\"" + first + "\":\"" + Hex('c') + "\"}";
                    break;
                case "an empty object":
                    strings["KPG.W.0001"] = "{}";
                    break;
                case "not an object":
                    strings["KPG.W.0001"] = "[\"" + first + "\"]";
                    break;
                default:
                    strings.Remove("KPG.W.0001");
                    break;
            }

            strings[StoreComposer.Check] = StoreComposer.CheckOf(One, strings);
            var ledger = new StoreComposer.Composed(StoreComposer.IdentifierOf(One, "replaced", "store", 0, strings[StoreComposer.Check]), strings);
            var store = new ComposedStore(One);
            store.Add(ledger);

            Assert.That(StoreVersions.Checked(strings).Fails, Is.Not.Null, "it does not read");
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Stopped), "damage stops the store");
                Assert.That(reading.Damaged.Select(damaged => damaged.Hex), Is.EqualTo(new[] { ledger.Hex }));
            }
        }

        [Test]
        public void A_string_of_statements_is_under_the_check_of_whatever_record_holds_it()
        {
            // `STORE.md` §608: a string `KPG.W.nnnn` changed after the check was made fails the
            // check, as an item's string does.
            var ledger = StoreComposer.Ledger(One, Array.Empty<string>(), new[] { (new string('1', 32), Hex('c'), Hex('d'), NoFrom) });
            var changed = new SortedDictionary<string, string>(ledger.Strings, StringComparer.Ordinal);
            changed["KPG.W.0001"] = changed["KPG.W.0001"].Replace(Hex('d'), Hex('e'));

            Assert.That(StoreVersions.Passes(One, ledger.Strings), Is.True);
            Assert.That(StoreVersions.Passes(One, changed), Is.False);

            // A record that is no ledger holds none as the plugin writes it: added after the
            // check was made it fails the check, and with the check made over it the record passes.
            var added = new SortedDictionary<string, string>(
                StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c')))).Strings, StringComparer.Ordinal);
            Assert.That(StoreVersions.Passes(One, added), Is.True);
            added["KPG.W.0001"] = ledger.Strings["KPG.W.0001"];
            Assert.That(StoreVersions.Passes(One, added), Is.False);
            added[StoreComposer.Check] = StoreComposer.CheckOf(One, added);
            Assert.That(StoreVersions.Passes(One, added), Is.True);
        }

        private static StoreComposer.Composed Withdrawn(byte[] key, string certificate, string renewed)
        {
            return StoreComposer.Record(key, "withdrawn", "certificate:" + certificate, StoreComposer.Content(("certificate", certificate), ("renewed", renewed)));
        }

        /// <summary>A record of kind `client` naming this certificate, so that the file knows it, `STORE.md` §623 step 2.</summary>
        private static StoreComposer.Composed Client(byte[] key, string certificate)
        {
            return StoreComposer.Record(key, "client", "client:" + Hex('9'), StoreComposer.Content(("certificate", certificate), ("client", Hex('9'))));
        }

        private static StoreCarried Carried(JToken statement)
        {
            var parts = (JArray)statement;
            return new StoreCarried((string)parts[0], (string)parts[1], (string)parts[2], (string)parts[3]);
        }

        private static string Text(StoreCarried statement)
        {
            return statement.Id + " " + statement.Certificate + " " + statement.Renewed + " " + statement.From;
        }

        private static string Statement(string id, IReadOnlyDictionary<string, string> members)
        {
            string certificate;
            string renewed;
            string from;
            members.TryGetValue(StoreKinds.Certificate, out certificate);
            members.TryGetValue(StoreKinds.Renewed, out renewed);
            members.TryGetValue(StoreKinds.From, out from);
            return id + " " + certificate + " " + renewed + " " + from;
        }

        private static readonly Lazy<JObject> Loaded = new Lazy<JObject>(Load);

        private static JObject Vectors()
        {
            return Loaded.Value;
        }

        private static JObject Load()
        {
            for (var at = new DirectoryInfo(TestContext.CurrentContext.TestDirectory); at != null; at = at.Parent)
            {
                var path = Paths.Join(at.FullName, "tests", "Shared", "StoreCarryVectors.json");
                if (File.Exists(path))
                {
                    // Read as text: a member that looks like a date stays the text it is.
                    using (var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(File.ReadAllText(path))) { DateParseHandling = Newtonsoft.Json.DateParseHandling.None })
                    {
                        return JObject.Load(reader);
                    }
                }
            }

            throw new FileNotFoundException("tests/Shared/StoreCarryVectors.json is not above the test's directory");
        }
    }
}
