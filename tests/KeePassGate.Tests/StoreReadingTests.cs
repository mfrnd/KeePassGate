using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Store;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The store's reading, `STORE.md` §620 to §624, over candidates the shared composer makes.
    /// </summary>
    /// <remarks>
    /// Each test is a sentence of the document's reading, and the composer is held to the measured
    /// code by `StoreFormatTests`, so a store composed here is a store the measured code wrote.
    /// </remarks>
    [TestFixture]
    public sealed partial class StoreReadingTests
    {
        private static readonly byte[] One = StoreComposer.Key("one");
        private static readonly byte[] Two = StoreComposer.Key("two");

        private StoreVersions _versions;

        [SetUp]
        public void SetUp()
        {
            _versions = new StoreVersions();
        }

        [Test]
        public void An_authority_s_key_is_found_and_the_guard_asks_nothing_of_an_identifier()
        {
            var authority = Authority(One, 'a');
            var reading = Read(_versions.Candidate(authority));

            Assert.That(reading.Found(One, Two), Is.EqualTo(1));
            Assert.That(reading.Holds(authority.Identifier), Is.True);

            // An entry that carries no string of the store is the operator's, `STORE.md` §633,
            // whatever its identifier begins with.
            foreach (var kind in StoreKinds.All)
            {
                var tagged = StoreComposer.Tag(One, kind.Name).Concat(new byte[13]).ToArray();
                Assert.That(reading.Holds(tagged), Is.False, kind.Name);
            }

            Assert.That(reading.Holds(new byte[16]), Is.False);
            Assert.That(reading.Holds(null), Is.False);
            Assert.That(reading.Holds(new byte[3]), Is.False);
        }

        [Test]
        public void A_retirement_that_holds_a_key_gives_it_too()
        {
            var retired = StoreComposer.Record(
                Two, "retired", "authority:" + Hex('b'),
                StoreComposer.Content(("authority", Hex('b')), ("storeKey", StoreComposer.HexOf(Two))));

            Assert.That(Read(_versions.Candidate(retired)).Found(One, Two), Is.EqualTo(1));
        }

        [Test]
        public void Keys_are_compared_by_their_value()
        {
            var retired = StoreComposer.Record(
                One, "retired", "authority:" + Hex('b'),
                StoreComposer.Content(("authority", Hex('b')), ("storeKey", StoreComposer.HexOf(One))));

            Assert.That(Read(_versions.Candidate(Authority(One, 'a')), _versions.Candidate(retired)).Found(One, Two), Is.EqualTo(1));
            Assert.That(Read(_versions.Candidate(Authority(One, 'a')), _versions.Candidate(Authority(Two, 'c'))).Found(One, Two), Is.EqualTo(2));
        }

        [Test]
        public void A_copy_of_the_authority_gives_no_key_and_is_still_held()
        {
            var authority = Authority(One, 'a');
            var copy = Identifier(0x77);

            var alone = Read(_versions.Candidate(copy, authority.Strings));
            Assert.That(alone.Found(One, Two), Is.EqualTo(0), "a copy is no source of the store key, STORE.md §621");
            Assert.That(alone.Holds(copy), Is.True, "with no key found");

            var beside = Read(_versions.Candidate(authority), _versions.Candidate(copy, authority.Strings));
            Assert.That(beside.Holds(copy), Is.True, "a copy is absent all the same, STORE.md §633");
        }

        [Test]
        public void An_authority_whose_key_is_upper_case_gives_none()
        {
            // `STORE.md` §658: a store key is 64 lowercase hexadecimal characters.
            var authority = StoreComposer.Record(
                One, "authority", "authority:" + Hex('a'),
                StoreComposer.Content(("id", Hex('a')), ("storeKey", StoreComposer.HexOf(One).ToUpperInvariant())));

            Assert.That(Read(_versions.Candidate(authority)).Found(One, Two), Is.EqualTo(0));
        }

        [Test]
        public void An_authority_edited_with_its_written_version_in_the_history_still_gives_its_key()
        {
            var authority = Authority(One, 'a');
            var edited = StoreVersions.With(authority.Strings, StoreComposer.Data, "{\"id\":\"edited\"}");

            Assert.That(Read(_versions.Candidate(authority.Identifier, edited, authority.Strings)).Found(One, Two), Is.EqualTo(1));
        }

        [Test]
        public void A_record_of_a_kind_nobody_knows_is_held()
        {
            var unknown = StoreComposer.Record(One, "future", "about:x", StoreComposer.Content(("about", "x")));
            var reading = Read(_versions.Candidate(Authority(One, 'a')), _versions.Candidate(unknown));

            Assert.That(reading.Holds(unknown.Identifier), Is.True);
        }

        [Test]
        public void An_entry_that_is_no_record_is_held_for_a_string_of_the_store_in_any_version()
        {
            // `STORE.md` §633: no key, no check and no kind is asked, so an entry of the
            // operator's own with such a field is held, and one whose history alone carries it.
            var note = new Dictionary<string, string> { { "KPG.Note", "x" } };
            var current = _versions.Candidate(Identifier(0x55), note);
            var before = _versions.Candidate(Identifier(0x56), new Dictionary<string, string>(), note);

            foreach (var reading in new[] { Read(current, before), Read(_versions.Candidate(Authority(One, 'a')), current, before) })
            {
                Assert.That(reading.Holds(Identifier(0x55)), Is.True);
                Assert.That(reading.Holds(Identifier(0x56)), Is.True, "in its history alone");
                Assert.That(reading.Holds(Identifier(0x57)), Is.False);
            }
        }

        [Test]
        public void A_record_composed_without_the_measured_member_v_reads_as_one_with_it()
        {
            // `STORE.md` §607: the measured code wrote `v` and read it nowhere, and a reader
            // passes over a member it does not know, in a kind it knows.
            var without = Authority(One, 'a');
            var with = StoreComposer.Record(
                One, "authority", "authority:" + Hex('a'),
                StoreComposer.Content(("id", Hex('a')), ("storeKey", StoreComposer.HexOf(One)), ("v", "2")));

            Assert.That(Read(_versions.Candidate(without)).Found(One, Two), Is.EqualTo(1));
            Assert.That(Read(_versions.Candidate(with)).Found(One, Two), Is.EqualTo(1));
        }

        [Test]
        public void A_version_at_each_ceiling_reads_and_beyond_it_fails_whole()
        {
            // `STORE.md` §607: a string of up to 1,048,576 characters, and up to 32 members.
            var longest = new string('x', StoreFormat.MaxStringLength - "{\"about\":\"\",\"nonce\":\"00112233445566778899aabbccddeeff\"}".Length);
            var at = StoreComposer.Record(One, "future", "x", StoreComposer.Content(("about", longest), ("nonce", Nonce)));
            var beyond = StoreComposer.Record(One, "future", "x", StoreComposer.Content(("about", longest + "x"), ("nonce", Nonce)));

            Assert.That(at.Strings[StoreComposer.Data].Length, Is.EqualTo(StoreFormat.MaxStringLength));
            Assert.That(Checks(One, at.Strings), Is.True);
            Assert.That(Checks(One, beyond.Strings), Is.False);

            var members = Enumerable.Range(0, KeePassGate.Transport.JsonBody.MaxMembers - 1).Select(index => ("m" + index, "x")).ToArray();
            var full = StoreComposer.Record(One, "future", "x", StoreComposer.Content(members));
            var over = StoreComposer.Record(
                One, "future", "x", StoreComposer.Content(members.Concat(new[] { ("over", "x") }).ToArray()));

            Assert.That(Checks(One, full.Strings), Is.True);
            Assert.That(Checks(One, over.Strings), Is.False);
        }

        [TestCase("KPG.Kind")]
        [TestCase("KPG.Data")]
        [TestCase("KPG.Mac")]
        [TestCase("KPG.S.0001")]
        [TestCase("KPG.W.0001")]
        public void A_string_beyond_the_ceiling_is_never_read(string field)
        {
            // Its length is asked first, so a giant string of a stranger's entry costs a hold
            // nothing but that question.
            var giant = new Dictionary<string, string>
            {
                { "KPG.Kind", "revoked" },
                { "KPG.Data", "{}" },
                { "KPG.Mac", "00" },
            };
            giant[field] = new string('x', StoreFormat.MaxStringLength + 1);

            Read(_versions.Candidate(Authority(One, 'a')), _versions.Candidate(Identifier(0x44), giant));

            var authorityReads = new StoreVersions();
            Read(authorityReads.Candidate(Authority(One, 'a')));
            Assert.That(_versions.Reads, Is.EqualTo(authorityReads.Reads), "nothing of the giant version was read");
        }

        [Test]
        public void A_rule_s_version_holding_a_map_fails_its_check_though_a_request_body_may_hold_a_map()
        {
            // `JsonBody` reads a map where a request body's schema declares a map and nowhere else,
            // and a string of the store is read with none, so a rule kept there is one flat object
            // of strings as it always was. The same content with a string in the map's place
            // passes, since a reader passes over a member it does not know, so what fails is the
            // map and nothing else.
            var flat = StoreComposer.Content(("after", string.Empty), ("doc", "row:R"), ("fields", "x"), ("object", Rule("pf")));
            var mapped = flat.Replace("\"fields\":\"x\"", "\"fields\":{\"a\":{\"value\":\"x\"}}");
            Assume.That(mapped, Is.Not.EqualTo(flat));

            Assert.That(Checks(One, StoreComposer.Version(One, Rule("pf"), flat).Strings), Is.True);
            Assert.That(Checks(One, StoreComposer.Version(One, Rule("pf"), mapped).Strings), Is.False);
        }

        [Test]
        public void A_line_feed_in_a_part_and_an_item_named_otherwise_each_fail_the_version()
        {
            var head = Head(One, 1, Format());
            Assert.That(Checks(One, head.Strings), Is.True);

            var badName = StoreVersions.With(head.Strings, "KPG.S.01", Format());
            badName = StoreVersions.With(badName, "KPG.Mac", StoreComposer.CheckOf(One, badName));
            Assert.That(Checks(One, badName), Is.False, "STORE.md §608: an item is named with exactly four digits");

            var lineFeed = StoreVersions.With(head.Strings, "KPG.S.0002", "{\"kind\":\"revoked\",\n\"client\":\"x\"}");
            lineFeed = StoreVersions.With(lineFeed, "KPG.Mac", StoreComposer.CheckOf(One, lineFeed));
            Assert.That(Checks(One, lineFeed), Is.False);

            var twice = StoreVersions.With(head.Strings, "KPG.Data", "{\"after\":\"\",\"height\":\"1\",\"height\":\"1\"}");
            twice = StoreVersions.With(twice, "KPG.Mac", StoreComposer.CheckOf(One, twice));
            Assert.That(Checks(One, twice), Is.False, "a member named twice");
        }

        [Test]
        public void Nothing_a_file_can_hold_makes_the_reading_throw()
        {
            var authority = Authority(One, 'a');
            var malformed = new List<IReadOnlyDictionary<string, string>>
            {
                new Dictionary<string, string>(),
                new Dictionary<string, string> { { "KPG.Kind", "head" } },
                new Dictionary<string, string> { { "KPG.Kind", string.Empty }, { "KPG.Data", string.Empty }, { "KPG.Mac", string.Empty } },
                new Dictionary<string, string> { { "KPG.Kind", "head" }, { "KPG.Data", "[]" }, { "KPG.Mac", "x" } },
                new Dictionary<string, string> { { "KPG.Kind", "head" }, { "KPG.Data", "{\"after\":7}" }, { "KPG.Mac", new string('f', 64) } },
                new Dictionary<string, string> { { "KPG.Kind", "head" }, { "KPG.Data", "{\"after\":\"x y\",\"height\":\"0\"}" }, { "KPG.Mac", new string('0', 64) } },
                new Dictionary<string, string> { { "KPG.Kind", "head" }, { "KPG.Data", "{\"after\":\"\",\"height\":\"65536\"}" }, { "KPG.Mac", new string('0', 63) } },
                new Dictionary<string, string> { { "KPG.Kind", "authority" }, { "KPG.Data", "{\"id\":\"\",\"storeKey\":\"zz\"}" }, { "KPG.Mac", "\u0000" } },
                new Dictionary<string, string> { { "KPG.Kind", "version" }, { "KPG.Data", "{\"object\":\"\",\"after\":\" \",\"doc\":\"\"}" }, { "KPG.Mac", "0" } },
                new Dictionary<string, string> { { "KPG.Kind", "head" }, { "KPG.Data", "{}" }, { "KPG.Mac", "0" }, { "KPG.S.0001", "{\"kind\":{}}" } },
                new Dictionary<string, string> { { "KPG.Kind", "head" }, { "KPG.Data", "{}" }, { "KPG.Mac", "0" }, { "KPG.S.0001", "not json" } },
                new Dictionary<string, string> { { "KPG.Kind", "kept" }, { "KPG.Data", "{\"key\":\"\",\"after\":\"\"}" }, { "KPG.Mac", "0" }, { "KPG.Other", "x" } },
                new Dictionary<string, string> { { "KPG.Kind", "\uD800" }, { "KPG.Data", "{\"\uD800\":\"\"}" }, { "KPG.Mac", "0" } },
            };

            foreach (var version in malformed)
            {
                var copy = version.ToDictionary(pair => pair.Key, pair => pair.Value);
                foreach (var key in new[] { One, Two })
                {
                    if (copy.ContainsKey("KPG.Kind") && copy.ContainsKey("KPG.Data") && !copy.ContainsKey("KPG.S.0001"))
                    {
                        copy["KPG.Mac"] = StoreComposer.CheckOf(key, copy);
                    }

                    Assert.DoesNotThrow(
                        () => Read(_versions.Candidate(authority), _versions.Candidate(Identifier(0x33), copy)),
                        string.Join(" ", version.Select(pair => pair.Key + "=" + pair.Value)));
                }
            }
        }

        [Test]
        public void A_version_kept_from_the_reading_before_is_not_read_again()
        {
            var authority = Authority(One, 'a');
            var candidate = _versions.Candidate(authority);
            var kept = new StoreKept();

            var first = new StoreKept();
            StoreReading.Of(new[] { candidate }, NoDeletions, kept, first);
            var reads = _versions.Reads;
            var lengths = _versions.Lengths;

            var second = new StoreKept();
            var reading = StoreReading.Of(new[] { candidate }, NoDeletions, first, second);

            Assert.That(reading.Found(One, Two), Is.EqualTo(1), "the kept form still gives its key");
            Assert.That(_versions.Reads, Is.EqualTo(reads), "nothing was read again");
            Assert.That(_versions.Lengths, Is.EqualTo(lengths), "no length was read again");
        }

        [Test]
        public void Another_object_under_the_same_name_is_read_again_whatever_its_text()
        {
            var authority = Authority(One, 'a');
            var kept = new StoreKept();
            StoreReading.Of(new[] { _versions.Candidate(authority) }, NoDeletions, null, kept);
            var reads = _versions.Reads;

            // The same text, in another object: what KeePass leaves where a value was set again.
            var again = authority.Strings.ToDictionary(pair => pair.Key, pair => new string(pair.Value.ToCharArray()));
            StoreReading.Of(new[] { _versions.Candidate(authority.Identifier, again) }, NoDeletions, kept, new StoreKept());

            Assert.That(_versions.Reads, Is.GreaterThan(reads));
        }

        [Test]
        public void A_kept_form_answers_for_no_other_entry()
        {
            var authority = Authority(One, 'a');
            var kept = new StoreKept();
            StoreReading.Of(new[] { _versions.Candidate(authority) }, NoDeletions, null, kept);

            // The very objects, under another identifier: a copy, which gives no key.
            var reading = StoreReading.Of(
                new[] { _versions.Candidate(Identifier(0x66), authority.Strings) }, NoDeletions, kept, new StoreKept());

            Assert.That(reading.Found(One, Two), Is.EqualTo(0));
        }

        [Test]
        public void A_kept_form_asked_about_a_key_found_since_is_read_again_and_answers()
        {
            // A version checked when the file held one key, and kept, then a second key arrives
            // by a merge: the kept form was never asked about it, so it is read again rather than
            // answered without its text, once, and by no reading after that. The authority's own
            // form is among those read again, and the key it gave goes with the form it replaces.
            var authorityTwo = Authority(Two, 'c');
            var candidate = _versions.Candidate(StoreComposer.Record(
                Two, "revoked", "client:" + Hex('d'), StoreComposer.Content(("client", Hex('d')))));

            var kept = new StoreKept();
            var one = _versions.Candidate(Authority(One, 'a'));
            StoreReading.Of(new[] { one, candidate }, NoDeletions, null, kept);

            var both = new[] { one, candidate, _versions.Candidate(authorityTwo) };
            var next = new StoreKept();
            var reads = _versions.Reads;
            var reading = StoreReading.Of(both, NoDeletions, kept, next);
            kept.Leave(next);
            Assert.That(_versions.Reads, Is.GreaterThan(reads), "read again for the key found since");
            Assert.That(
                reading.Found.Select(key => StoreComposer.HexOf(key.Bytes)),
                Is.EqualTo(new[] { StoreComposer.HexOf(One), StoreComposer.HexOf(Two) }),
                "each key whole once the forms kept before are let go");
            Assert.That(next.Find(candidate.Hex, candidate.Versions[0]).Passes(reading.Found[1], candidate.Identifier), Is.True);

            reads = _versions.Reads;
            Assert.That(StoreReading.Of(both, NoDeletions, next, new StoreKept()).Found(One, Two), Is.EqualTo(2));
            Assert.That(_versions.Reads, Is.EqualTo(reads),
                "checked against both keys already, so a later hold reads nothing");
        }

        [Test]
        public void A_record_of_kind_client_reads_with_its_client_alone_and_keeps_what_an_admission_reads_as_texts()
        {
            // `STORE.md` §658: what an admission's meaning reads is held where present and as a
            // text, so a member out of the form §615 gives it stops nothing.
            var bare = StoreComposer.Record(One, "client", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c'))));
            var form = StoreVersions.Checked(bare.Strings);
            Assert.That(form.ReadsAsKind, Is.True);
            Assert.That(form.Members.Keys, Is.EquivalentTo(new[] { "client" }));

            var held = new Dictionary<string, string>
            {
                { "admitted", "not a moment" },
                { "certificate", Hex('D') },
                { "client", Hex('c') },
                { "der", "not base64" },
                { "from", "short" },
                { "issuer", string.Empty },
                { "profiles", "reader,writer" },
                { "subject", "CN=agent-fictitious" },
            };
            var odd = StoreComposer.Record(
                One, "client", "client:" + Hex('c'),
                StoreComposer.Content(held.Select(member => (member.Key, member.Value)).Concat(new[] { ("unknown", "passed over") }).ToArray()));
            var oddForm = StoreVersions.Checked(odd.Strings);

            Assert.That(oddForm.ReadsAsKind, Is.True);
            Assert.That(oddForm.Members, Is.EquivalentTo(held), "every member an admission reads, as its text, and nothing else");

            var store = new ComposedStore(One);
            store.Add(odd);
            var reading = store.Read();
            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(reading.InForce.Records.Single(record => record.Hex == odd.Hex).Is("client"), Is.True);
        }

        [Test]
        public void A_version_reads_its_lost_where_present_and_a_lost_out_of_form_fails_it_as_an_after_out_of_form_does()
        {
            // `STORE.md` §617: `lost` is a list of identifiers as `after` is, absent where it names
            // nothing, and read in its form with the rest of the version.
            var rule = "rule:" + Node + "/pf";
            var named = new string('7', 32) + " " + new string('8', 32);
            var settling = StoreComposer.Version(One, rule, StoreComposer.Content(("after", string.Empty), ("doc", "row:R"), ("lost", named), ("object", rule)));
            var form = StoreVersions.Checked(settling.Strings);
            Assert.That(form.ReadsAsKind, Is.True);
            Assert.That(form.Members["lost"], Is.EqualTo(named), "read with the version");

            var plain = StoreVersions.Checked(Row("pf").Strings);
            Assert.That(plain.ReadsAsKind, Is.True);
            Assert.That(plain.Members.ContainsKey("lost"), Is.False, "absent where it names nothing");

            foreach (var member in new[] { "after", "lost" })
            {
                var content = StoreComposer.Content(
                    ("after", member == "after" ? "not identifiers" : string.Empty), ("doc", "row:R"), ("lost", member == "lost" ? "not identifiers" : named), ("object", rule));
                Assert.That(StoreVersions.Checked(StoreComposer.Version(One, rule, content).Strings).ReadsAsKind, Is.False, member + " out of form");
            }
        }

        [Test]
        public void A_row_s_version_is_a_record_only_under_the_identifier_that_holds_its_profile_s_tag()
        {
            // `STORE.md` §609: a version of a profile's rule is placed by the subject hash of
            // `rule:` and the node and the tag of the profile's name. The same strings under the
            // tag of another name, or under the subject hash of the whole object and 0, are a
            // copy, `STORE.md` §621: passed over, and no record.
            var row = Row("agent-455");
            var store = new ComposedStore(One);
            store.Add(row);
            store.Restate(ItemOf(row));
            var reading = store.Read();
            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(reading.InForce.Records.Single(record => record.Hex == row.Hex).Is("version"), Is.True);

            var check = row.Strings[StoreComposer.Check];
            var elsewhere = new Dictionary<string, byte[]>
            {
                { "under the tag of another name", StoreComposer.IdentifierOf(One, "version", "rule:" + Node, StoreComposer.ProfileTag(One, "writer"), check) },
                { "under the whole object and 0", StoreComposer.IdentifierOf(One, "version", Rule("agent-455"), 0, check) },
            };
            foreach (var pair in elsewhere)
            {
                var copied = new ComposedStore(One);
                copied.Add(new StoreComposer.Composed(pair.Value, row.Strings));
                var read = copied.Read();
                Assert.That(read.Damage, Is.Zero, pair.Key);
                Assert.That(read.PassedOver.Single().Hex, Is.EqualTo(StoreComposer.HexOf(pair.Value)), pair.Key);
                Assert.That(read.InForce.Records.Any(record => record.Is("version")), Is.False, pair.Key);
            }
        }

        [Test]
        public void A_rule_s_object_with_no_slash_is_placed_by_the_whole_object_and_a_tag_of_0_is_a_tag()
        {
            // `STORE.md` §609: an object `rule:` with no `/` has the subject and the number of any
            // other version, and stops nothing. A name whose tag is 0, found by a search run once
            // over `agent-` and a counter under the key `one`, is placed under the subject of its
            // node with 0, and not under the whole object.
            var bare = StoreComposer.Version(One, "rule:" + Node, RowContent("rule:" + Node));
            Assert.That(bare.Identifier, Is.EqualTo(StoreComposer.IdentifierOf(One, "version", "rule:" + Node, 0, bare.Strings[StoreComposer.Check])));
            Assert.That(StoreComposer.ProfileTag(One, "agent-144433"), Is.EqualTo(0), "the name the search found");
            var zero = Row("agent-144433");

            var store = new ComposedStore(One);
            store.Add(bare);
            store.Add(zero);
            store.RestateAll(new[] { ItemOf(bare), ItemOf(zero) });
            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(
                reading.InForce.Records.Where(record => record.Is("version")).Select(record => record.Hex),
                Is.EquivalentTo(new[] { bare.Hex, zero.Hex }));

            var whole = new ComposedStore(One);
            whole.Add(new StoreComposer.Composed(
                StoreComposer.IdentifierOf(One, "version", Rule("agent-144433"), 0, zero.Strings[StoreComposer.Check]), zero.Strings));
            Assert.That(
                whole.Read().InForce.Records.Any(record => record.Is("version")), Is.False,
                "a row whose tag is 0 is not placed by its whole object");
        }

        private static IEnumerable<TestCaseData> Placements()
        {
            yield return new TestCaseData("rule:" + Node + "/a/b", "rule:" + Node, "a/b").SetArgDisplayNames("a name holding a slash");
            yield return new TestCaseData("rule:" + Node + "/", "rule:" + Node, string.Empty).SetArgDisplayNames("an empty name");
            yield return new TestCaseData("rule:/p", "rule:", "p").SetArgDisplayNames("no node");
            yield return new TestCaseData("rule:" + Node, "rule:" + Node, null).SetArgDisplayNames("a rule's object with no slash");
            yield return new TestCaseData("rule:", "rule:", null).SetArgDisplayNames("the type alone");
            yield return new TestCaseData("switch:" + Node + "/x", "switch:" + Node + "/x", null).SetArgDisplayNames("a switch's object holding a slash");
            yield return new TestCaseData("renew:a/b", "renew:a/b", null).SetArgDisplayNames("an answer's object holding a slash");
        }

        [TestCaseSource(nameof(Placements))]
        public void A_version_is_placed_by_its_object_split_at_the_first_slash_of_a_rule_and_nowhere_else(
            string objectName, string subject, string tagged)
        {
            // `STORE.md` §609 and §658: an object of the type `rule` is split at its first `/`, the
            // subject before it and the tag of the text after it in bytes 9 and 10, and holds
            // neither part to a form; every other object is its own subject, with 0. Each other
            // way of placing the same strings is no place of the version.
            var strings = StoreComposer.Record(One, "version", subject, RowContent(objectName)).Strings;
            var check = strings[StoreComposer.Check];
            var number = tagged == null ? 0 : StoreComposer.ProfileTag(One, tagged);
            Assert.That(tagged == null || number != 0, Is.True, "a tag that is not 0, so that 0 places nothing");

            Assert.That(
                StoreVersions.PassesAt(One, StoreComposer.IdentifierOf(One, "version", subject, number, check), strings), Is.True,
                "under its subject and its number");

            var elsewhere = new List<(string Subject, int Number, string Why)>
            {
                (objectName, 0, "the whole object and 0"),
                (subject, number == 0 ? StoreComposer.ProfileTag(One, "agent-455") : 0, "its subject and another number"),
            };
            var first = objectName.IndexOf('/');
            var last = objectName.LastIndexOf('/');
            if (first >= 0)
            {
                elsewhere.Add((objectName.Substring(0, first), StoreComposer.ProfileTag(One, objectName.Substring(first + 1)), "split at the first slash"));
                elsewhere.Add((objectName.Substring(0, last), StoreComposer.ProfileTag(One, objectName.Substring(last + 1)), "split at the last slash"));
            }

            foreach (var place in elsewhere.Where(place => place.Subject != subject || place.Number != number))
            {
                Assert.That(
                    StoreVersions.PassesAt(One, StoreComposer.IdentifierOf(One, "version", place.Subject, place.Number, check), strings), Is.False,
                    place.Why);
            }

            var store = new ComposedStore(One);
            var placed = store.Add(new StoreComposer.Composed(StoreComposer.IdentifierOf(One, "version", subject, number, check), strings));
            store.Restate(ItemOf(placed));
            var reading = store.Read();
            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), "an object out of the form of a rule stops nothing: " + reading.Reason);
        }

        [Test]
        public void The_rows_of_two_names_whose_tags_meet_under_a_key_are_two_records_told_apart_by_their_checks()
        {
            // Found by a search run once over `agent-` and a counter: under the key `one` both
            // names' tags are `d7d6`. Two tags meet by chance, and the check is what tells the two
            // records apart, `STORE.md` §609.
            Assert.That(StoreComposer.ProfileTag(One, "agent-455"), Is.EqualTo(StoreComposer.ProfileTag(One, "agent-604")), "the names the search found");
            var first = Row("agent-455");
            var second = Row("agent-604");
            Assert.That(first.Hex.Substring(0, 20), Is.EqualTo(second.Hex.Substring(0, 20)), "the same tag, subject and number");
            var store = new ComposedStore(One);
            store.Add(first);
            store.Add(second);
            store.RestateAll(new[] { ItemOf(first), ItemOf(second) });

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            var versions = reading.InForce.Records.Where(record => record.Is("version")).ToList();
            Assert.That(versions.Select(record => record.Hex), Is.EquivalentTo(new[] { first.Hex, second.Hex }));
            Assert.That(
                versions.Select(record => record.Form.Member("object")),
                Is.EquivalentTo(new[] { Rule("agent-455"), Rule("agent-604") }));
        }

        [Test]
        public void An_object_out_of_the_form_of_a_rule_or_a_switch_stops_nothing_and_is_handed_on_as_its_text()
        {
            // `STORE.md` §617 and §658: the core compares an object's text and does not look into
            // it, so the versions of an object no rule is read from, standing, lost beside their
            // own deletion record, or told of by a deletion record at a node the file names, read
            // as any version does, and the store stays whole.
            var outOfForm = new[]
            {
                "rule:" + Node.ToUpperInvariant() + "/pf",
                "rule:" + Node + "/",
                "rule:" + Node,
                "rule:short/pf",
                "switch:" + Node + "/pf",
                "switch:",
            };
            var store = new ComposedStore(One);
            var standing = outOfForm.Select(objectName => store.Add(StoreComposer.RuleVersion(One, objectName, "not a rule"))).ToList();
            var lost = store.Add(StoreComposer.RuleVersion(One, "rule:short/pg", "row:R"));
            store.Delete(lost);
            store.RestateAll(standing.Select((version, at) => StoreComposer.RuleVersionItem(version, outOfForm[at], "not a rule")));
            var told = StoreComposer.IdentifierOf(One, "version", "rule:short", StoreComposer.ProfileTag(One, "pf"), new string('5', 64));
            store.Deleted.Add(told);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var found = reading.InForce;
                Assert.That(found.Objects, Is.EquivalentTo(outOfForm.Concat(new[] { "rule:short/pg" })));
                for (var at = 0; at < outOfForm.Length; at++)
                {
                    Assert.That(found.VersionsOf(outOfForm[at]).Select(version => version.Id), Is.EqualTo(new[] { standing[at].Hex }), outOfForm[at]);
                }

                Assert.That(found.LostOf("rule:short/pg"), Is.EqualTo(new[] { lost.Hex }), "lost beside its own deletion record");
                Assert.That(found.LostOf("rule:short/pf"), Is.EqualTo(new[] { KeePassGate.Hex.Of(told) }), "lost at a node the file names");
            }
        }

        [Test]
        public void Keeping_lets_go_of_the_forms_of_versions_no_entry_holds_and_clearing_of_all()
        {
            var authority = Authority(One, 'a');
            var first = new StoreKept();
            StoreReading.Of(new[] { _versions.Candidate(authority) }, NoDeletions, null, first);
            var form = first.Find(authority.Hex, _versions.Version(authority.Strings));
            Assert.That(form, Is.Not.Null);
            var key = form.StoreKey.Bytes;

            var second = new StoreKept();
            StoreReading.Of(Array.Empty<StoreCandidate>(), NoDeletions, first, second);
            first.Leave(second);

            Assert.That(key, Is.All.EqualTo(0), "the key of a form nothing keeps is overwritten");
            Assert.That(second.Find(authority.Hex, _versions.Version(authority.Strings)), Is.Null);

            var third = new StoreKept();
            StoreReading.Of(new[] { _versions.Candidate(authority) }, NoDeletions, null, third);
            var kept = third.Find(authority.Hex, _versions.Version(authority.Strings)).StoreKey.Bytes;
            third.Clear();
            Assert.That(kept, Is.All.EqualTo(0), "clearing overwrites every key held");
        }

        [Test]
        [NonParallelizable]
        public void A_hold_after_many_renewals_costs_a_small_multiple_of_a_hold_after_none()
        {
            // `STORE.md` §620 and §643: a write above renews the versions below, and each renewal
            // leaves a deletion record, which KeePass keeps for good, and a name in the `after` of
            // the version written anew. A hold passes over every deletion record, so what it costs
            // grows with them however little each costs; this holds what each costs to a fraction
            // of the hold before any renewal. Each a gate's hold, with the forms kept from the hold
            // before it, the median of a series, both series in the same run and no other test
            // running beside them; the store whole, and nothing of it lost. Measured in Release at
            // about five times, the deletion records in the order writes above leave them, so the
            // bound is three times what a hold takes and a fraction of what each renewal cost as
            // text and sets of text, about forty times. Compared by the processor's cycles and not
            // by the clock, since another program that starts between the two series slows the
            // second alone.
            var none = Holds(Renewed(0));
            var many = Holds(Renewed(RenewalsHeld));

            TestContext.Out.WriteLine(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "figure: a hold beside {0} versions, after no renewal {1:F2} ms, after {2} renewals {3:F2} ms, {4:F3} microseconds a renewal, {5:F1} times the cycles",
                RenewedVersions,
                none.Milliseconds,
                RenewalsHeld,
                many.Milliseconds,
                (many.Milliseconds - none.Milliseconds) * 1000 / RenewalsHeld,
                many.Cycles / none.Cycles));
            Assert.That(many.Cycles, Is.LessThan(none.Cycles * HoldsApart), "a hold after the renewals against a hold after none");
        }

        private const string Nonce = "00112233445566778899aabbccddeeff";

        /// <summary>The versions that stand in the store of a hold after many renewals.</summary>
        private const int RenewedVersions = 2000;

        /// <summary>The renewals made before the hold held to a hold after none.</summary>
        private const int RenewalsHeld = 100000;

        /// <summary>The holds of each series after a first, whose median is taken.</summary>
        private const int HeldRuns = 11;

        /// <summary>
        /// The most a hold after the renewals may take, as a multiple of the cycles of a hold after
        /// no renewal.
        /// </summary>
        private const double HoldsApart = 15;

        /// <summary>The node the rows are about.</summary>
        private const string Node = "0123456789abcdef0123456789abcdef";

        private static readonly IReadOnlyList<byte[]> NoDeletions = Array.Empty<byte[]>();

        private StoreReading Read(params StoreCandidate[] candidates)
        {
            return StoreReading.Of(candidates, NoDeletions, null, new StoreKept());
        }

        private static bool Checks(byte[] key, IReadOnlyDictionary<string, string> strings)
        {
            return StoreVersions.Passes(key, strings);
        }

        private static StoreComposer.Composed Authority(byte[] key, char id)
        {
            return StoreComposer.Record(
                key, "authority", "authority:" + Hex(id),
                StoreComposer.Content(("id", Hex(id)), ("storeKey", StoreComposer.HexOf(key))));
        }

        private static StoreComposer.Composed Head(byte[] key, int height, params string[] items)
        {
            return StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Empty), ("height", height.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                height,
                items);
        }

        /// <summary>The object of this profile's rule at <see cref="Node"/>.</summary>
        private static string Rule(string profile)
        {
            return "rule:" + Node + "/" + profile;
        }

        /// <summary>A content of a version of this object granting read, naming nothing as replaced.</summary>
        private static string RowContent(string objectName)
        {
            return StoreComposer.Content(("after", string.Empty), ("doc", "row:R"), ("object", objectName));
        }

        /// <summary>A version of this profile's rule at <see cref="Node"/>, as the composer places it.</summary>
        private static StoreComposer.Composed Row(string profile)
        {
            return StoreComposer.Version(One, Rule(profile), RowContent(Rule(profile)));
        }

        /// <summary>The item `version` that restates this version.</summary>
        private static string ItemOf(StoreComposer.Composed version)
        {
            var content = Newtonsoft.Json.Linq.JObject.Parse(version.Strings[StoreComposer.Data]);
            return StoreComposer.Item(
                ("after", (string)content["after"]), ("doc", (string)content["doc"]), ("id", version.Hex), ("kind", "version"),
                ("object", (string)content["object"]));
        }

        private static string Format()
        {
            return StoreRecords.FormatItem(StoreFormat.Number);
        }

        private static string Hex(char digit)
        {
            return new string(digit, 64);
        }

        private static byte[] Identifier(byte fill)
        {
            return Enumerable.Repeat(fill, 16).ToArray();
        }

        /// <summary>
        /// A store as writes above leave it after this many renewals: an authority, versions of a
        /// row at as many nodes, each naming its share of the renewals as identifiers at its own
        /// place, each with a deletion record, and a summary entry restating them all.
        /// </summary>
        private static (IReadOnlyList<StoreCandidate> Candidates, IReadOnlyList<byte[]> Deletions) Renewed(int renewals)
        {
            var versions = new StoreVersions();
            var candidates = new List<StoreCandidate> { versions.Candidate(Authority(One, 'a')) };
            var replaced = new List<byte[][]>(RenewedVersions);
            var items = new List<string> { Format() };
            var tag = StoreComposer.ProfileTag(One, "pf");
            for (var at = 0; at < RenewedVersions; at++)
            {
                var node = at.ToString("x32", System.Globalization.CultureInfo.InvariantCulture);
                var objectName = StoreComposer.RowObject(node, "pf");
                var place = StoreComposer.IdentifierOf(One, "version", "rule:" + node, tag, new string('0', 64));
                var share = (renewals / RenewedVersions) + (at < renewals % RenewedVersions ? 1 : 0);
                var identifiers = new byte[share][];
                for (var index = 0; index < share; index++)
                {
                    identifiers[index] = (byte[])place.Clone();
                    identifiers[index][12] = (byte)(index >> 24);
                    identifiers[index][13] = (byte)(index >> 16);
                    identifiers[index][14] = (byte)(index >> 8);
                    identifiers[index][15] = (byte)index;
                }

                replaced.Add(identifiers);
                var named = identifiers.Select(StoreComposer.HexOf).ToArray();
                var version = StoreComposer.RuleVersion(One, objectName, "off:R", named);
                candidates.Add(versions.Candidate(version));
                items.Add(StoreComposer.RuleVersionItem(version, objectName, "off:R", named));
            }

            // The deletion records in the order the writes above leave them: each renews every
            // version below once, so a version of each object in turn.
            var deletions = new List<byte[]>(renewals);
            for (var round = 0; round < replaced.Max(identifiers => identifiers.Length); round++)
            {
                deletions.AddRange(replaced.Where(identifiers => round < identifiers.Length).Select(identifiers => identifiers[round]));
            }

            candidates.Add(versions.Candidate(Head(One, 1, items.ToArray())));
            return (candidates, deletions);
        }

        /// <summary>
        /// The median time in milliseconds and the median cycles of a series of a gate's holds of
        /// this store, each reading with the forms the hold before it kept, after a first that
        /// keeps them.
        /// </summary>
        private static (double Milliseconds, double Cycles) Holds((IReadOnlyList<StoreCandidate> Candidates, IReadOnlyList<byte[]> Deletions) store)
        {
            var kept = new StoreKept();
            var times = new List<double>();
            var cycles = new List<double>();
            try
            {
                for (var run = 0; run <= HeldRuns; run++)
                {
                    var next = new StoreKept();
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var (held, used) = ThreadWork.Counted(() => StoreReading.Of(store.Candidates, store.Deletions, kept, next));
                    var spent = clock.Elapsed.TotalMilliseconds;
                    using (var reading = held)
                    {
                        kept.Leave(next);
                        kept = next;
                        Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                        var found = reading.InForce;
                        Assert.That(found.Objects, Has.Count.EqualTo(RenewedVersions), "a row at every node");
                        Assert.That(found.Objects.Where(objectText => found.LostOf(objectText).Count > 0), Is.Empty, "nothing lost");
                        if (run > 0)
                        {
                            times.Add(spent);
                            cycles.Add(used);
                        }
                    }
                }
            }
            finally
            {
                kept.Clear();
            }

            times.Sort();
            cycles.Sort();
            return (times[times.Count / 2], cycles[cycles.Count / 2]);
        }
    }
}
