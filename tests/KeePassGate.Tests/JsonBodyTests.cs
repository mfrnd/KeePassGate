using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Store;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The request body reader, which is strict because it can afford to be.
    /// </summary>
    /// <remarks>
    /// Most of this fixture is refusals, and that is the point. The bodies it reads arrive from an
    /// unauthenticated caller, so anything it accepts is something the rest of the plugin has to
    /// cope with, and everything it refuses is a shape nobody downstream ever sees.
    /// </remarks>
    [TestFixture]
    public sealed class JsonBodyTests
    {
        [Test]
        public void A_string_of_statements_the_plugin_writes_at_its_longest_reads_under_its_own_ceiling_and_no_other()
        {
            // `STORE.md` §611: a ledger's string `KPG.W.nnnn` holds as many statements as the
            // longest string the plugin writes takes, far more members than a body or a content
            // may hold, and is read through this reader with a ceiling of its own.
            var members = new List<string>();
            var length = 1;
            for (var at = 0; ; at++)
            {
                var member = "\"" + at.ToString("x32", CultureInfo.InvariantCulture) + "\":[\"" + new string('c', 64) + "\",\"" + new string('d', 64) + "\"]";
                if (length + member.Length + 1 > StoreFormat.MaxWritten)
                {
                    break;
                }

                members.Add(member);
                length += member.Length + 1;
            }

            var text = "{" + string.Join(",", members) + "}";
            Assume.That(text.Length, Is.LessThanOrEqualTo(StoreFormat.MaxWritten).And.GreaterThan(StoreFormat.MaxWritten - 200));

            var read = JsonBody.Read(text, StoreFormat.MaxCarried);

            Assert.That(read, Is.Not.Null);
            Assert.That(read.Count, Is.EqualTo(members.Count));
            Assert.That(members.Count, Is.GreaterThan(1000), "about a thousand statements a string");
            Assert.That(read.Names, Is.EqualTo(Enumerable.Range(0, members.Count).Select(at => at.ToString("x32", CultureInfo.InvariantCulture))), "the names in the order the text holds them");
            Assert.That(JsonBody.Read(text), Is.Null, "past the ceiling of a body");
            Assert.That(JsonBody.Read(text, members.Count - 1), Is.Null, "past the ceiling given");
        }

        [Test]
        public void The_names_are_given_in_the_order_the_text_holds_them()
        {
            var read = JsonBody.Read("{\"b\":\"1\",\"a\":[\"2\"],\"c\":\"3\"}");

            Assert.That(read.Names, Is.EqualTo(new[] { "b", "a", "c" }));
        }

        [Test]
        public void A_flat_object_of_strings_reads()
        {
            var body = JsonBody.Read("{\"name\":\"agent-fictitious\",\"proof\":\"AAAA\"}");

            Assert.That(body, Is.Not.Null);
            Assert.That(body.Text("name"), Is.EqualTo("agent-fictitious"));
            Assert.That(body.Text("proof"), Is.EqualTo("AAAA"));
            Assert.That(body.Count, Is.EqualTo(2));
        }

        [Test]
        public void An_array_of_strings_reads()
        {
            var body = JsonBody.Read("{\"profiles\":[\"ops\",\"readonly\"]}");

            Assert.That(body.Array("profiles"), Is.EqualTo(new[] { "ops", "readonly" }));
        }

        [Test]
        public void An_empty_object_reads_and_holds_nothing()
        {
            var body = JsonBody.Read("{}");

            Assert.That(body, Is.Not.Null);
            Assert.That(body.Count, Is.Zero);
            Assert.That(body.Text("anything"), Is.Null);
        }

        [Test]
        public void An_empty_array_reads()
        {
            Assert.That(JsonBody.Read("{\"profiles\":[]}").Array("profiles"), Is.Empty);
        }

        [Test]
        public void Whitespace_between_everything_reads()
        {
            var body = JsonBody.Read("  {\n \"a\" : \"1\" ,\r\n \"b\" : [ \"2\" ] \t}  ");

            Assert.That(body, Is.Not.Null);
            Assert.That(body.Text("a"), Is.EqualTo("1"));
            Assert.That(body.Array("b"), Is.EqualTo(new[] { "2" }));
        }

        [Test]
        public void A_string_is_not_an_array_and_an_array_is_not_a_string()
        {
            var body = JsonBody.Read("{\"one\":\"x\",\"many\":[\"y\"]}");

            Assert.That(body.Array("one"), Is.Null, "a string must not read as a one element array");
            Assert.That(body.Text("many"), Is.Null);
            Assert.That(body.Has("one"), Is.True);
            Assert.That(body.Has("many"), Is.True);
            Assert.That(body.Has("neither"), Is.False);
        }

        [Test]
        public void Escapes_read_the_way_JSON_says()
        {
            // `\b` and `\f` are the two JSON escapes missing from this list, and they are missing
            // because the policy refuses them rather than because the grammar does. See
            // `A_character_the_database_could_not_hold_is_refused` below.
            var body = JsonBody.Read("{\"a\":\"q\\\"q\\\\q\\/q\\nq\\rq\\tq\\u0041\"}");

            Assert.That(body.Text("a"), Is.EqualTo("q\"q\\q/q\nq\rq\tqA"));
        }

        // The control characters, other than the three a `.kdbx` can carry.
        [TestCase("{\"a\":\"one\\u0000two\"}")]
        [TestCase("{\"a\":\"one\\btwo\"}")]
        [TestCase("{\"a\":\"one\\ftwo\"}")]
        [TestCase("{\"a\":\"one\\u000Btwo\"}")]
        [TestCase("{\"a\":\"one\\u001Ftwo\"}")]

        // The two code points that are never characters.
        [TestCase("{\"a\":\"one\\uFFFEtwo\"}")]
        [TestCase("{\"a\":\"one\\uFFFFtwo\"}")]

        // And a name, because a field is addressed by one and stored under one.
        [TestCase("{\"one\\u0007two\":\"a\"}")]
        public void A_character_the_database_could_not_hold_is_refused(string text)
        {
            // A `.kdbx` is XML, and KeePass writes a string into one through
            // `StrUtil.SafeXmlString`, which silently removes everything XML 1.0 cannot represent.
            // Accepting these meant answering that a value had been stored and storing a shorter
            // one, which on a password is the difference between a client believing it rotated a
            // credential and its not having done so.
            Assert.That(JsonBody.Read(text), Is.Null);
        }

        [Test]
        public void A_surrogate_with_no_pair_is_refused_where_one_can_still_arrive()
        {
            // Not from the wire, and that is worth writing down rather than discovering twice. A
            // body arrives as UTF-8 decoded strictly, and UTF-8 cannot carry an unpaired surrogate
            // at all; written as an escape it never reaches this policy either, because Json.NET
            // substitutes U+FFFD for one while it is reading, measured against the version this
            // builds against. What can carry one is the reader's other caller: an access control
            // document, a profile list or an authority read back out of a `.kdbx` this plugin did
            // not write. Refusing there is the fail-closed direction, which is where the check
            // earns its place.
            // Both ends of both halves of the surrogate range.
            foreach (var half in new[] { '\uD800', '\uDBFF', '\uDC00', '\uDFFF' })
            {
                Assert.That(JsonBody.Read("{\"a\":\"one" + half + "two\"}"), Is.Null,
                    "half of a character is not a character");
            }

            Assert.That(JsonBody.Read("{\"one\uD800two\":\"a\"}"), Is.Null, "in a name as well");
            Assert.That(JsonBody.Read("{\"a\":\"one\uD800\"}"), Is.Null, "and at the end of one");
        }

        [Test]
        public void A_surrogate_pair_is_one_character_and_survives()
        {
            // The refusal above is about halves. A pair is a code point the database stores like
            // any other, including the ones whose low half looks like `U+FFFE`.
            Assert.That(JsonBody.Read("{\"a\":\"one\\uD83D\\uDE00two\"}").Text("a"),
                Is.EqualTo("one😀two"));
            Assert.That(JsonBody.Read("{\"a\":\"\\uD83F\\uDFFE\"}"), Is.Not.Null,
                "U+1FFFE is a character, whatever the two halves look like on their own");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("\"a string\"")]
        [TestCase("{")]
        [TestCase("}")]
        [TestCase("{\"a\"}")]
        [TestCase("{\"a\":}")]
        [TestCase("{:\"a\"}")]
        [TestCase("{,}")]
        [TestCase("{\"a\":\"b\"} trailing")]
        [TestCase("{\"a\":\"b\"}{\"c\":\"d\"}")]
        [TestCase("{\"a\":\"b\"")]
        [TestCase("{\"a\":\"b}")]
        public void Anything_that_is_not_one_flat_object_is_refused(string text)
        {
            Assert.That(JsonBody.Read(text), Is.Null);
        }

        [TestCase("{\"a\":1}")]
        [TestCase("{\"a\":true}")]
        [TestCase("{\"a\":false}")]
        [TestCase("{\"a\":null}")]
        [TestCase("{\"a\":{\"b\":\"c\"}}")]
        [TestCase("{\"a\":[[\"b\"]]}")]
        [TestCase("{\"a\":[1]}")]
        [TestCase("{\"a\":[{\"b\":\"c\"}]}")]
        public void Every_value_that_is_not_a_string_or_an_array_of_strings_is_refused(string text)
        {
            // Nesting and numbers are refused rather than ignored, because a body this cannot read
            // is a body nothing downstream has to have an opinion about.
            Assert.That(JsonBody.Read(text), Is.Null);
        }

        [Test]
        public void A_name_that_appears_twice_is_refused()
        {
            // Which one wins is the sort of question that turns into a parser difference somewhere,
            // so there is no answer to give: it is not a body.
            Assert.That(JsonBody.Read("{\"a\":\"1\",\"a\":\"2\"}"), Is.Null);
            Assert.That(JsonBody.Read("{\"a\":\"1\",\"a\":[\"2\"]}"), Is.Null);
        }

        [Test]
        public void A_trailing_comma_is_read_as_the_object_it_obviously_is()
        {
            // Json.NET accepts it, and refusing it would mean scanning for one character that
            // changes nothing about what the object says. Pinned so that the leniency is a decision
            // rather than something nobody noticed.
            var body = JsonBody.Read("{\"a\":\"b\",}");

            Assert.That(body, Is.Not.Null);
            Assert.That(body.Text("a"), Is.EqualTo("b"));
        }

        [Test]
        public void A_value_that_looks_like_a_date_stays_the_text_that_was_sent()
        {
            // Json.NET turns anything date shaped into a `DateTime` unless it is told not to, and a
            // value would then come back reformatted rather than as it was sent. This is what would
            // notice if `DateParseHandling.None` were ever dropped.
            Assert.That(
                JsonBody.Read("{\"a\":\"2026-03-04T05:06:07Z\"}").Text("a"),
                Is.EqualTo("2026-03-04T05:06:07Z"));
        }

        [Test]
        public void A_comment_inside_the_object_reaches_nothing_and_is_discarded()
        {
            // The same leniency in another shape. A comment holds no member and reaches nothing,
            // so a body with one says exactly what the same body without one says.
            var inside = JsonBody.Read("{\"a\":\"b\" /* invented */}");

            Assert.That(inside, Is.Not.Null);
            Assert.That(inside.Text("a"), Is.EqualTo("b"));
            Assert.That(inside.Count, Is.EqualTo(1), "and it is not a member");
        }

        [Test]
        public void A_comment_after_the_object_is_refused_with_everything_else_that_follows_one()
        {
            // Measured, and worth pinning because the leniency above does not extend here: the
            // reader reports a comment after the closing brace as a token like any other, and what
            // refuses it is the same check that refuses a second document. Nothing distinguishes
            // them without reading past the object, which is the thing that check exists to
            // prevent.
            Assert.That(JsonBody.Read("{\"a\":\"b\"} /* invented */"), Is.Null);
        }

        [TestCase("{\"a\":\"b\"}\0")]
        [TestCase("{\"a\":\"b\"}\0x")]
        [TestCase("{\"a\":\"b\"}\0{\"c\":\"d\"}")]
        public void A_NUL_after_the_object_is_refused_with_whatever_follows_it(string text)
        {
            // Measured: Json.NET's reader reports a NUL after the object as the end of its input,
            // so one on its own passed the check that refuses anything after the closing brace.
            // What follows a NUL was refused already, and is pinned beside it. The body reader
            // decodes strictly and lets a NUL through, so these are bytes a caller can send.
            Assert.That(JsonBody.Read(text), Is.Null);
        }

        [TestCase("{'a':'b'}", "b")]
        [TestCase("{a:\"b\"}", "b")]
        [TestCase("{\"a\":\"b\\'c\"}", "b'c")]
        public void Json_NET_s_other_leniencies_are_read_as_the_object_they_obviously_are(string text, string value)
        {
            // Single quotes, a name with none, and an escaped apostrophe: Json.NET's grammar, like
            // the trailing comma and the comment above, and pinned for the same reason. None of
            // them carries a member or changes what the object says.
            var body = JsonBody.Read(text);

            Assert.That(body, Is.Not.Null, text);
            Assert.That(body.Text("a"), Is.EqualTo(value));
            Assert.That(body.Count, Is.EqualTo(1));
        }

        [TestCase("{\"a\":\"b\"\u00A0}")]
        [TestCase("\u2028{\"a\":\"b\"}")]
        [TestCase("{\"a\":\"b\"} \u3000")]
        [TestCase("{\u0085\"a\"\u2003:\"b\"}")]
        public void Whitespace_JSON_does_not_count_between_the_tokens_is_skipped(string text)
        {
            // Json.NET skips every character .NET counts as whitespace there, not only JSON's four,
            // and none of them carries a member, so the leniency is read as the object it obviously
            // is and pinned for the reason the others are.
            var body = JsonBody.Read(text);

            Assert.That(body, Is.Not.Null, text);
            Assert.That(body.Text("a"), Is.EqualTo("b"));
            Assert.That(body.Count, Is.EqualTo(1));
        }

        [TestCase("{\"a\":\"b\"\uFEFF}")]
        [TestCase("\uFEFF{\"a\":\"b\"}")]
        public void A_byte_order_mark_between_the_tokens_is_refused(string text)
        {
            // Not whitespace to .NET, so Json.NET refuses it there rather than skipping it.
            Assert.That(JsonBody.Read(text), Is.Null);
        }

        [Test]
        public void A_tab_or_a_carriage_return_written_raw_in_a_value_is_a_value()
        {
            // The same grammar as a raw line feed, below, and the two other controls XML keeps.
            Assert.That(JsonBody.Read("{\"a\":\"one\ttwo\"}").Text("a"), Is.EqualTo("one\ttwo"));
            Assert.That(JsonBody.Read("{\"a\":\"one\rtwo\"}").Text("a"), Is.EqualTo("one\rtwo"));
        }

        [Test]
        public void Something_nested_is_refused()
        {
            // Two different refusals, and the difference is worth knowing. One level of nesting is
            // parsed and then refused by the value check, because a member's value here is a
            // string or an array of strings. Only the second level is refused by the reader's own
            // depth limit, which is what keeps a deep body from ever becoming a tree.
            Assert.That(JsonBody.Read("{\"a\":{\"b\":\"c\"}}"), Is.Null);
            Assert.That(JsonBody.Read("{\"a\":[[\"b\"]]}"), Is.Null);
        }

        /// <summary>The name the map tests below allow a map under, and the only name.</summary>
        private static readonly string[] Fields = { "fields" };

        [Test]
        public void A_map_reads_under_a_name_it_is_allowed_and_keeps_its_members_in_order()
        {
            var body = JsonBody.Read(
                "{\"Title\":\"db\",\"fields\":{\"api key\":{\"value\":\"secret\",\"protected\":\"true\"},\"region\":{\"value\":\"eu\"}}}",
                Fields);

            Assert.That(body, Is.Not.Null);
            Assert.That(body.Names, Is.EqualTo(new[] { "Title", "fields" }));
            Assert.That(body.Text("Title"), Is.EqualTo("db"));
            Assert.That(body.Has("fields"), Is.True);
            Assert.That(body.Text("fields"), Is.Null, "a map is neither a string");
            Assert.That(body.Array("fields"), Is.Null, "nor a list");

            var map = body.Map("fields");
            Assert.That(map.Select(member => member.Key), Is.EqualTo(new[] { "api key", "region" }));
            Assert.That(map[0].Value.Names, Is.EqualTo(new[] { "value", "protected" }));
            Assert.That(map[0].Value.Text("value"), Is.EqualTo("secret"));
            Assert.That(map[0].Value.Text("protected"), Is.EqualTo("true"));
            Assert.That(map[1].Value.Text("value"), Is.EqualTo("eu"));
            Assert.That(map[1].Value.Has("protected"), Is.False);
            Assert.That(body.Map("Title"), Is.Null, "a string is not a map");
            Assert.That(body.Map(null), Is.Null);
        }

        [Test]
        public void An_empty_map_reads_and_holds_nothing()
        {
            Assert.That(JsonBody.Read("{\"fields\":{}}", Fields).Map("fields"), Is.Empty);
        }

        [TestCase("{\"fields\":{\"a\":{\"value\":\"x\"}}}", TestName = "A map is refused by the reader that allows none")]
        [TestCase("{\"other\":{\"a\":{\"value\":\"x\"}}}", TestName = "A map is refused under a name it is not allowed")]
        public void A_map_is_refused_wherever_it_is_not_allowed(string text)
        {
            // The flat readers are what every string of the store and every rule kept there is read
            // with, so an object anywhere in those texts is refused as it always was.
            Assert.That(JsonBody.Read(text), Is.Null);
            Assert.That(JsonBody.Read(text, JsonBody.MaxMembers), Is.Null);
            Assert.That(JsonBody.Read(text, System.Array.Empty<string>()), Is.Null, "no name allowed is the flat reader");
            Assert.That(JsonBody.Read(text, (IReadOnlyCollection<string>)null), Is.Null);

            if (text.StartsWith("{\"other\"", System.StringComparison.Ordinal))
            {
                Assert.That(JsonBody.Read(text, Fields), Is.Null);
            }
        }

        [TestCase("{\"fields\":{\"a\":\"x\"}}", TestName = "A map whose member is a string is refused")]
        [TestCase("{\"fields\":{\"a\":[\"x\"]}}", TestName = "A map whose member is a list is refused")]
        [TestCase("{\"fields\":{\"a\":null}}", TestName = "A map whose member is null is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":1}}}", TestName = "A number inside a map's member is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":true}}}", TestName = "A boolean inside a map's member is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":null}}}", TestName = "A null inside a map's member is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":[\"x\"]}}}", TestName = "A list inside a map's member is refused before it is built")]
        [TestCase("{\"fields\":{\"a\":{\"value\":{\"b\":\"c\"}}}}", TestName = "An object inside a map's member is refused before it is built")]
        [TestCase("{\"fields\":{\"a\":{\"value\":\"x\",\"value\":\"y\"}}}", TestName = "A name twice in a map's member is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":\"x\"},\"a\":{\"value\":\"y\"}}}", TestName = "A name twice in a map is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":\" \"}}}", TestName = "Whitespace alone inside a map's member is refused")]
        [TestCase("{\"fields\":{\" \":{\"value\":\"x\"}}}", TestName = "A map's member named with whitespace alone is refused")]
        [TestCase("{\"fields\":{\"a\":{\"val\\u0007ue\":\"x\"}}}", TestName = "A control character in a name inside a map's member is refused")]
        [TestCase("{\"fields\":{\"a\\u0007\":{\"value\":\"x\"}}}", TestName = "A control character in a map's member's name is refused")]
        [TestCase("{\"fields\":{\"a\":{\"value\":\"one\\btwo\"}}}", TestName = "A character the database could not hold inside a map's member is refused")]
        [TestCase("{\"fields\":[{\"a\":{\"value\":\"x\"}}]}", TestName = "A list of maps is refused")]
        public void Inside_a_map_only_objects_of_strings_are_read(string text)
        {
            // Each refused under the name a map is allowed, so what refuses it is the shape and
            // not the name. One object of strings a member, held to everything a string at the
            // top is held to, and nothing deeper.
            Assert.That(JsonBody.Read(text, Fields), Is.Null);
        }

        [Test]
        public void There_is_a_ceiling_on_how_many_members_a_map_may_hold_and_a_member_may_have()
        {
            string Map(int members, int strings)
            {
                var inner = string.Join(",", Enumerable.Range(0, strings).Select(at => "\"s" + at + "\":\"v\""));
                return "{\"fields\":{" +
                       string.Join(",", Enumerable.Range(0, members).Select(at => "\"m" + at + "\":{" + inner + "}")) +
                       "}}";
            }

            Assert.That(JsonBody.Read(Map(JsonBody.MaxMapMembers, 1), Fields), Is.Not.Null);
            Assert.That(JsonBody.Read(Map(JsonBody.MaxMapMembers + 1, 1), Fields), Is.Null, "a map's own bound");
            Assert.That(JsonBody.Read(Map(1, JsonBody.MaxMembers), Fields), Is.Not.Null);
            Assert.That(JsonBody.Read(Map(1, JsonBody.MaxMembers + 1), Fields), Is.Null, "a member no more than a body");
        }

        [Test]
        public void A_text_read_with_a_map_allowed_is_held_to_everything_else_a_body_is()
        {
            // The map allowed changes what one name may hold and nothing else about the text.
            Assert.That(JsonBody.Read("{\"fields\":{}}{\"a\":\"b\"}", Fields), Is.Null, "a second document");
            Assert.That(JsonBody.Read("{\"fields\":{},\"fields\":{}}", Fields), Is.Null, "a name twice");
            Assert.That(JsonBody.Read("{\"a\":{\"b\":\"c\"},\"fields\":{}}", Fields), Is.Null, "an object elsewhere");
            Assert.That(JsonBody.Read("{\"a\":[[\"b\"]],\"fields\":{}}", Fields), Is.Null, "a list of lists");
            Assert.That(JsonBody.Read("{\"a\":[\"b\"],\"fields\":{}}", Fields).Array("a"), Is.EqualTo(new[] { "b" }));
            Assert.That(JsonBody.Read("{\"fields\":{}}\0", Fields), Is.Null, "a NUL after the object");
        }

        [Test]
        public void A_line_break_in_a_value_is_a_value_however_it_was_written()
        {
            // An entry's notes are a field like any other and people write paragraphs in them, so a
            // line break has to survive. It reads the same whether it arrived escaped or raw, which
            // is Json.NET's grammar rather than a decision made here, and it is harmless because
            // what keeps a line break out of a log is escaping on the way out.
            Assert.That(JsonBody.Read("{\"a\":\"one\\ntwo\"}").Text("a"), Is.EqualTo("one\ntwo"));
            Assert.That(JsonBody.Read("{\"a\":\"one\ntwo\"}").Text("a"), Is.EqualTo("one\ntwo"));
        }

        [TestCase("{\"a\":\" \"}")]
        [TestCase("{\"a\":\"   \"}")]
        [TestCase("{\"a\":\"\\n\\t \\r\"}")]
        [TestCase("{\" \":\"a\"}")]
        [TestCase("{\"a\":[\"b\",\" \"]}")]
        public void A_string_of_whitespace_alone_is_refused(string text)
        {
            // KeePass drops an element's text when it is only whitespace, so a value like this
            // came back empty from the file and a name like this came back as no name at all.
            // Measured against KeePass 2.61.1.
            Assert.That(JsonBody.Read(text), Is.Null, text);
        }

        [Test]
        public void Whitespace_beside_anything_else_is_kept_and_an_empty_string_is_still_one()
        {
            Assert.That(JsonBody.Read("{\"a\":\" b \"}").Text("a"), Is.EqualTo(" b "));
            Assert.That(JsonBody.Read("{\"a\":\"\"}").Text("a"), Is.Empty);
            Assert.That(JsonBody.Read("{\"a\":\"\\u00A0\"}").Text("a"), Is.EqualTo("\u00A0"),
                "a space XML does not count as whitespace survives the file");
        }

        [TestCase("{\"a\":\"\\x\"}")]
        [TestCase("{\"a\":\"\\\"}")]
        [TestCase("{\"a\":\"\\u00\"}")]
        [TestCase("{\"a\":\"\\u12g4\"}")]
        public void A_broken_escape_is_refused(string text)
        {
            Assert.That(JsonBody.Read(text), Is.Null);
        }

        [Test]
        public void There_is_a_ceiling_on_how_many_members_a_body_may_have()
        {
            Assert.That(JsonBody.Read(Object(JsonBody.MaxMembers)), Is.Not.Null);
            Assert.That(JsonBody.Read(Object(JsonBody.MaxMembers + 1)), Is.Null);
        }

        [Test]
        public void There_is_a_ceiling_on_how_long_an_array_may_be()
        {
            Assert.That(JsonBody.Read(Array(JsonBody.MaxItems)), Is.Not.Null);
            Assert.That(JsonBody.Read(Array(JsonBody.MaxItems + 1)), Is.Null);
        }

        [Test]
        public void There_is_a_ceiling_on_how_long_a_string_may_be()
        {
            Assert.That(
                JsonBody.Read("{\"a\":\"" + new string('x', JsonBody.MaxStringLength + 10) + "\"}"), Is.Null);
        }

        [Test]
        public void Reading_a_name_out_of_nothing_is_not_an_error()
        {
            var body = JsonBody.Read("{}");

            Assert.That(body.Text(null), Is.Null);
            Assert.That(body.Array(null), Is.Null);
            Assert.That(body.Has(null), Is.False);
        }

        private static string Object(int members)
        {
            var text = new System.Text.StringBuilder("{");
            for (var i = 0; i < members; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }

                text.Append("\"k").Append(i).Append("\":\"v\"");
            }

            return text.Append('}').ToString();
        }

        private static string Array(int items)
        {
            var text = new System.Text.StringBuilder("{\"a\":[");
            for (var i = 0; i < items; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }

                text.Append("\"v\"");
            }

            return text.Append("]}").ToString();
        }
    }
}
