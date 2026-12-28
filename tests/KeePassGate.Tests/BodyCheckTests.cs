using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Transport;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>The bodies the check accepts, and the bodies it refuses.</summary>
    [TestFixture]
    public sealed class BodyCheckTests
    {
        /// <summary>
        /// The authority each client here is issued by, made once for the fixture: a client
        /// needs a certificate of its own, not an authority of its own.
        /// </summary>
        private Fakes.TestAuthority _authority;

        [OneTimeSetUp]
        public void MintTheAuthority()
        {
            _authority = Fakes.TestAuthority.New();
        }

        [OneTimeTearDown]
        public void LetTheAuthorityGo()
        {
            _authority.Dispose();
        }

        [Test]
        public void A_body_that_is_what_the_document_declared_passes()
        {
            var schema = Schema();
            var body = JsonBody.Read("{\"name\":\"agent-invented\",\"profiles\":[\"reader\"]}");

            Assert.That(Validate(schema, body), Is.Null);
        }

        [Test]
        public void A_missing_required_member_is_refused()
        {
            Assert.That(Validate(Schema(), JsonBody.Read("{\"profiles\":[]}")), Is.Not.Null);
        }

        [Test]
        public void A_member_the_document_does_not_declare_is_refused()
        {
            // `additionalProperties: false`, which the document is made to declare. Without it a
            // member nobody declared is a member nobody looked at.
            Assert.That(
                Validate(Schema(), JsonBody.Read("{\"name\":\"a\",\"profiles\":[],\"extra\":\"x\"}")),
                Is.Not.Null);
        }

        [Test]
        public void A_string_where_an_array_was_declared_is_refused_and_the_other_way_round()
        {
            Assert.That(Validate(Schema(), JsonBody.Read("{\"name\":\"a\",\"profiles\":\"reader\"}")), Is.Not.Null);
            Assert.That(Validate(Schema(), JsonBody.Read("{\"name\":[\"a\"],\"profiles\":[]}")), Is.Not.Null);
        }

        [Test]
        public void Lengths_are_enforced_at_both_ends()
        {
            Assert.That(Validate(Schema(), JsonBody.Read("{\"name\":\"\",\"profiles\":[]}")), Is.Not.Null);
            Assert.That(
                Validate(Schema(), JsonBody.Read(Bodies.Of(("name", new string('x', 65)), ("profiles", Array.Empty<string>())))),
                Is.Not.Null);
        }

        [Test]
        public void A_length_is_counted_in_characters_as_the_document_counts_it()
        {
            // JSON Schema counts characters, and one outside the Basic Multilingual Plane is two
            // UTF-16 units. Counting those refused 33 of them under a `maxLength` of 64.
            var grinning = "😀";
            var most = string.Concat(Enumerable.Repeat(grinning, 64));

            Assert.That(
                Validate(Schema(), JsonBody.Read(Bodies.Of(("name", most), ("profiles", Array.Empty<string>())))),
                Is.Null);
            Assert.That(
                Validate(Schema(), JsonBody.Read(Bodies.Of(("name", most + grinning), ("profiles", Array.Empty<string>())))),
                Is.Not.Null,
                "and one more is still one too many");
        }

        [Test]
        public void An_array_longer_than_declared_is_refused()
        {
            var many = Enumerable.Repeat("p", 4);

            Assert.That(
                Validate(Schema(), JsonBody.Read(Bodies.Of(("name", "a"), ("profiles", many)))),
                Is.Not.Null);
        }

        [Test]
        public void A_string_is_held_to_its_pattern()
        {
            var schema = Lifetime();

            Assert.That(BodyCheck.Validate(schema, JsonBody.Read("{\"lifetime\":\"P30D\"}")), Is.Null);
            Assert.That(BodyCheck.Validate(schema, JsonBody.Read("{\"lifetime\":\"P365D\"}")), Is.Null);

            foreach (var refused in new[] { "P0D", "P366D", "P030D", "p30d", "P30", "30", " P30D", "P30D " })
            {
                Assert.That(
                    BodyCheck.Validate(schema, JsonBody.Read(Bodies.Of(("lifetime", refused)))),
                    Is.EqualTo(BodyCheck.Refusal),
                    refused);
            }
        }

        [TestCase("pairRequest")]
        [TestCase("renewCertificate")]
        public void The_document_and_the_handler_read_a_lifetime_alike(string operationId)
        {
            // The document's pattern is checked by the router and `Lifetime.Read` by the handler
            // behind it, two spellings of one rule. Held to each other here over the shipped
            // document, so a pattern widened or narrowed there fails rather than stating a rule
            // the gate does not keep.
            var operation = SpecDocument.Embedded().Operations.Single(each => each.OperationId == operationId);
            var schema = new OpenApiSchema
            {
                Type = "object",
                AdditionalPropertiesAllowed = false,
                Properties = { { "lifetime", operation.Body.Properties["lifetime"] } }
            };

            var written = Enumerable.Range(0, 1001).Select(days => "P" + days + "D")
                                    .Concat(new[] { "P030D", "P01D", "p30d", "P30", "30", "PD", "P-1D" })
                                    .Concat(new[] { "P+1D", "P1.5D" })
                                    .Concat(new[] { " P30D", "P30D ", "P30D\n", "P\u0663D", "P1000D" });

            foreach (var each in written)
            {
                var body = JsonBody.Read(Bodies.Of(("lifetime", each)));
                var routerTakes = BodyCheck.Validate(schema, body) == null;
                var handlerTakes = Authority.Lifetime.Read(each).HasValue;

                Assert.That(routerTakes, Is.EqualTo(handlerTakes), operationId + ": " + each);
            }
        }

        [Test]
        public void A_pattern_ending_in_a_dollar_ends_where_the_value_does()
        {
            // JSON Schema's patterns are ECMA-262's, whose `$` is the end of the value. .NET's also
            // matches before a final line feed, so the pattern a lifetime is held to accepted one
            // with a line break after it until every `$` was written as `\z`.
            var schema = Lifetime();

            Assert.That(
                BodyCheck.Validate(schema, JsonBody.Read("{\"lifetime\":\"P30D\\n\"}")),
                Is.EqualTo(BodyCheck.Refusal));

            Assert.That(BodyCheck.Ecma("^a[$]b$"), Is.EqualTo("^a[$]b\\z"), "a dollar inside a class is a dollar");
            Assert.That(BodyCheck.Ecma("^a\\$$"), Is.EqualTo("^a\\$\\z"), "and so is an escaped one");
        }

        [TestCase("^a.b$")]
        [TestCase("^\\s$")]
        [TestCase("^\\S$")]
        [TestCase("^\\a$")]
        [TestCase("^\\e$")]
        [TestCase("\\Aa")]
        [TestCase("a\\Z")]
        [TestCase("a\\z")]
        [TestCase("\\Ga")]
        [TestCase("^\\p{L}$")]
        [TestCase("^(?'n'a)\\k'n'$")]
        [TestCase("^(?>a)$")]
        [TestCase("^(?i)a$")]
        [TestCase("^(?#note)a$")]
        [TestCase("^[a-z-[a-c]]$")]
        [TestCase("^[^]$")]
        [TestCase("^[]$")]
        [TestCase("^\\x4$")]
        public void A_pattern_the_two_readers_disagree_about_stops_the_document(string pattern)
        {
            // ECMA-262 is what the document means and .NET is what checks it, so a construct the
            // two read differently, or that only .NET reads, is refused as the document is read
            // rather than meaning one thing there and another here.
            var foreign = Body(new OpenApiSchema { Type = "string", Pattern = pattern });

            Assert.That(BodyCheck.Supports(foreign), Does.Contain("pattern"), pattern);
        }

        [TestCase("^P([1-9]|[1-9][0-9]|[12][0-9][0-9]|3[0-5][0-9]|36[0-5])D$")]
        [TestCase("^[C.][R.][U.][S.][D.][L.][A.][P.]$")]
        [TestCase("^(?:a|b)+(?=c)(?!d)\\d\\w\\b[^\\]x-]{1,3}\\.\\x41\\u00e9\\-$")]
        public void A_pattern_inside_the_subset_is_accepted(string pattern)
        {
            Assert.That(BodyCheck.Portable(pattern), Is.Null);
            Assert.That(BodyCheck.Supports(Body(new OpenApiSchema { Type = "string", Pattern = pattern })), Is.Null);
        }

        [Test]
        public void A_value_the_pattern_cannot_decide_in_time_is_refused_in_time()
        {
            // The pattern is somebody's code and the value a stranger's, so a value is given a
            // tenth of a second to be decided. Nested quantifiers over a value that almost matches
            // take far longer than that to fail without the bound.
            var schema = new OpenApiSchema
            {
                Type = "object",
                AdditionalPropertiesAllowed = false,
                Properties = { { "name", new OpenApiSchema { Type = "string", Pattern = "^(a+)+$" } } }
            };
            Assume.That(BodyCheck.Supports(schema), Is.Null);

            var slow = new string('a', 27) + "!";
            var spent = System.Diagnostics.Stopwatch.StartNew();
            var answer = BodyCheck.Validate(schema, JsonBody.Read(Bodies.Of(("name", slow))));
            spent.Stop();

            Assert.That(answer, Is.EqualTo(BodyCheck.Refusal));
            Assert.That(spent.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)), "refused at the bound, not when the search gave up");
        }

        [Test]
        public void A_pattern_that_does_not_compile_stops_the_document()
        {
            // Compiled as the document is read, so a pattern nothing can match against is a plugin
            // that does not load rather than a route that refuses every body.
            var unfinished = Body(new OpenApiSchema { Type = "string", Pattern = "^[a-" });

            Assert.That(BodyCheck.Supports(unfinished), Does.Contain("pattern"));
        }

        /// <summary>
        /// A body of one string held to a pattern: a lifetime in whole days from one to 365,
        /// written as ISO 8601 writes a duration.
        /// </summary>
        private static OpenApiSchema Lifetime()
        {
            return new OpenApiSchema
            {
                Type = "object",
                AdditionalPropertiesAllowed = false,
                Properties =
                {
                    {
                        "lifetime",
                        new OpenApiSchema
                        {
                            Type = "string",
                            Pattern = "^P([1-9]|[1-9][0-9]|[12][0-9][0-9]|3[0-5][0-9]|36[0-5])D$"
                        }
                    }
                },
            };
        }

        [Test]
        public void A_body_that_is_not_an_object_at_all_is_refused()
        {
            Assert.That(Validate(Schema(), null), Is.Not.Null);
        }

        [Test]
        public void A_keyword_nothing_enforces_is_refused_wherever_it_sits()
        {
            // Four keywords that a list of refusals once left out. `readOnly` is the one that costs
            // something: on a request body it means that the member must not be sent, and letting
            // it through accepted a member the document forbids. `default` and `nullable` promise a
            // caller something no handler here delivers, and `writeOnly` is named because a
            // document using it expects the distinction enforced somewhere.
            foreach (var member in new[] { Nullable(), ReadOnly(), WriteOnly(), Defaulted() })
            {
                var schema = new OpenApiSchema
                {
                    Type = "object",
                    AdditionalPropertiesAllowed = false,
                    Properties = { { "a", member.Value } },
                };

                Assert.That(BodyCheck.Supports(schema), Does.Contain(member.Key), member.Key);
            }
        }

        [Test]
        public void The_same_keyword_on_the_body_itself_is_refused_too()
        {
            // `Unimplemented` is asked about the object as well as about each member, so a
            // keyword written one level up is not a way past it.
            var schema = new OpenApiSchema
            {
                Type = "object",
                AdditionalPropertiesAllowed = false,
                ReadOnly = true,
                Properties = { { "a", new OpenApiSchema { Type = "string" } } },
            };

            Assert.That(BodyCheck.Supports(schema), Is.EqualTo("readOnly"));
        }

        [TestCaseSource(nameof(Keywords))]
        public void A_keyword_is_allowed_only_on_the_type_it_bounds(string keyword)
        {
            // An allow list per type, so a keyword on a type it does not apply to is refused as
            // well: `maxLength` on an array reads as a bound on it and bounds nothing.
            var text = new OpenApiSchema { Type = "string" };
            Writes[keyword](text);

            var list = new OpenApiSchema { Type = "array", Items = new OpenApiSchema { Type = "string" }, MaxItems = 1 };
            if (keyword != "Items")
            {
                Writes[keyword](list);
            }

            var onText = BodyCheck.Supports(Body(text));
            var onList = BodyCheck.Supports(Body(list));

            if (keyword == "MinLength" || keyword == "MaxLength" || keyword == "Pattern")
            {
                Assert.That(onText, Is.Null, "a string takes bounds on its length and a pattern");
                Assert.That(onList, Is.Not.Null, "an array does not");
            }
            else if (keyword == "Items" || keyword == "MaxItems")
            {
                Assert.That(onText, Is.Not.Null, "a string holds no items");
                Assert.That(onList, Is.Null,
                    "an array takes the schema of its items and a bound on their number");
            }
            else
            {
                Assert.That(onText, Is.Not.Null, "nothing enforces " + keyword);
                Assert.That(onList, Is.Not.Null, "nothing enforces " + keyword);
            }

            // And on the items of an array, which have an allow list of their own: each item is
            // held to its lengths and to nothing else, so anything else there would load and never
            // be checked.
            var item = new OpenApiSchema { Type = "string" };
            if (keyword != "Items")
            {
                Writes[keyword](item);
            }

            var onItems = BodyCheck.Supports(Body(new OpenApiSchema { Type = "array", Items = item, MaxItems = 1 }));
            if (keyword == "MinLength" || keyword == "MaxLength" || keyword == "Items")
            {
                Assert.That(onItems, Is.Null, "an item takes bounds on its length");
            }
            else
            {
                Assert.That(onItems, Is.Not.Null, "nothing enforces " + keyword + " on an item");
            }
        }

        [TestCaseSource(nameof(Keywords))]
        public void A_parameter_keeps_only_the_keywords_the_router_holds_it_to(string keyword)
        {
            // The other half of a request, with allow lists of its own. The router holds a path
            // segment to its lengths and nothing else, and asks of a query name only whether it is
            // declared, so anything more on either would load and never be checked.
            var path = new OpenApiSchema { Type = "string" };
            Writes[keyword](path);
            var query = new OpenApiSchema { Type = "string" };
            Writes[keyword](query);

            if (keyword == "MinLength" || keyword == "MaxLength")
            {
                Assert.That(BodyCheck.SupportsParameter(path), Is.Null, "a path segment is held to its lengths");
            }
            else
            {
                Assert.That(BodyCheck.SupportsParameter(path), Is.Not.Null, "nothing enforces " + keyword + " on a path");
            }

            Assert.That(BodyCheck.SupportsQuery(query), Is.Not.Null, "nothing enforces " + keyword + " on a query");
        }

        [Test]
        public void An_array_declares_a_bound_no_higher_than_the_reader_takes()
        {
            // The reader refuses a list longer than its own cap before the schema is asked, so an
            // array allowing more, or declaring no bound at all, loaded and offered lists the
            // reader answered `malformed` past the cap.
            OpenApiSchema List(int? most) =>
                new OpenApiSchema { Type = "array", Items = new OpenApiSchema { Type = "string" }, MaxItems = most };

            Assert.That(BodyCheck.Supports(Body(List(JsonBody.MaxItems))), Is.Null);
            Assert.That(BodyCheck.Supports(Body(List(JsonBody.MaxItems + 1))), Does.Contain("maxItems"));
            Assert.That(BodyCheck.Supports(Body(List(null))), Does.Contain("maxItems"));
        }

        [Test]
        public void A_body_declares_no_more_members_than_the_reader_takes()
        {
            // The same cap for the object itself: a body sending every member of a schema declaring
            // more than the reader takes was refused before the schema was asked about it.
            OpenApiSchema Members(int count)
            {
                var schema = new OpenApiSchema { Type = "object", AdditionalPropertiesAllowed = false };
                for (var at = 0; at < count; at++)
                {
                    schema.Properties["m" + at] = new OpenApiSchema { Type = "string" };
                }

                return schema;
            }

            Assert.That(BodyCheck.Supports(Members(JsonBody.MaxMembers)), Is.Null);
            Assert.That(BodyCheck.Supports(Members(JsonBody.MaxMembers + 1)), Does.Contain("properties"));
        }

        [Test]
        public void Every_keyword_the_reader_models_is_either_one_of_those_or_an_annotation()
        {
            // The allow list is only as complete as the reader's own schema object. A reader that
            // learns a keyword fails here, before a document using it loads with nothing enforcing
            // it: give it a writer above, and the test above shows whether `BodyCheck` refuses it.
            var annotations = new[]
            {
                "Type", "Title", "Description", "Example", "Deprecated", "ExternalDocs", "Xml",
                "Extensions", "Reference", "UnresolvedReference", "Annotations",
            };

            var modeled = typeof(OpenApiSchema)
                .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Select(p => p.Name);

            Assert.That(modeled, Is.EquivalentTo(annotations.Concat(Writes.Keys)));
        }

        private static IEnumerable<string> Keywords()
        {
            return Writes.Keys;
        }

        /// <summary>
        /// Every property of the reader's schema object that bears on a value, and how to write it.
        /// </summary>
        private static readonly Dictionary<string, Action<OpenApiSchema>> Writes =
            new Dictionary<string, Action<OpenApiSchema>>(StringComparer.Ordinal)
            {
                { "Pattern", s => s.Pattern = "^[a-f0-9]+$" },
                { "Format", s => s.Format = "uuid" },
                { "Enum", s => s.Enum.Add(new OpenApiString("root")) },
                { "Default", s => s.Default = new OpenApiString("root") },
                { "Nullable", s => s.Nullable = true },
                { "ReadOnly", s => s.ReadOnly = true },
                { "WriteOnly", s => s.WriteOnly = true },
                { "MinLength", s => s.MinLength = 1 },
                { "MaxLength", s => s.MaxLength = 1 },
                { "Items", s => s.Items = new OpenApiSchema { Type = "string" } },
                { "MinItems", s => s.MinItems = 1 },
                { "MaxItems", s => s.MaxItems = 1 },
                { "UniqueItems", s => s.UniqueItems = true },
                { "Properties", s => s.Properties["a"] = new OpenApiSchema { Type = "string" } },
                { "Required", s => s.Required.Add("a") },
                { "AdditionalPropertiesAllowed", s => s.AdditionalPropertiesAllowed = false },
                { "AdditionalProperties", s => s.AdditionalProperties = new OpenApiSchema { Type = "string" } },
                { "MinProperties", s => s.MinProperties = 1 },
                { "MaxProperties", s => s.MaxProperties = 1 },
                { "AllOf", s => s.AllOf.Add(new OpenApiSchema { Type = "string" }) },
                { "AnyOf", s => s.AnyOf.Add(new OpenApiSchema { Type = "string" }) },
                { "OneOf", s => s.OneOf.Add(new OpenApiSchema { Type = "string" }) },
                { "Not", s => s.Not = new OpenApiSchema { Type = "string" } },
                { "Discriminator", s => s.Discriminator = new OpenApiDiscriminator { PropertyName = "a" } },
                { "MultipleOf", s => s.MultipleOf = 2 },
                { "Minimum", s => s.Minimum = 1 },
                { "ExclusiveMinimum", s => s.ExclusiveMinimum = true },
                { "Maximum", s => s.Maximum = 1 },
                { "ExclusiveMaximum", s => s.ExclusiveMaximum = true },
            };

        /// <summary>A body whose one member is the schema being asked about.</summary>
        private static OpenApiSchema Body(OpenApiSchema member)
        {
            return new OpenApiSchema
            {
                Type = "object",
                AdditionalPropertiesAllowed = false,
                Properties = { { "a", member } },
            };
        }

        private static KeyValuePair<string, OpenApiSchema> Nullable()
        {
            return new KeyValuePair<string, OpenApiSchema>(
                "nullable", new OpenApiSchema { Type = "string", Nullable = true });
        }

        private static KeyValuePair<string, OpenApiSchema> ReadOnly()
        {
            return new KeyValuePair<string, OpenApiSchema>(
                "readOnly", new OpenApiSchema { Type = "string", ReadOnly = true });
        }

        private static KeyValuePair<string, OpenApiSchema> WriteOnly()
        {
            return new KeyValuePair<string, OpenApiSchema>(
                "writeOnly", new OpenApiSchema { Type = "string", WriteOnly = true });
        }

        private static KeyValuePair<string, OpenApiSchema> Defaulted()
        {
            return new KeyValuePair<string, OpenApiSchema>(
                "default",
                new OpenApiSchema { Type = "string", Default = new OpenApiString("whatever") });
        }

        [Test]
        public void A_map_the_document_declares_is_read_and_each_member_held_to_the_schema_of_a_member()
        {
            // Through the router, which reads the body with a map allowed under the names the
            // schema declares a map, and holds each member to the schema the map gives its members.
            var schema = Mapped();

            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{\"one\":{\"value\":\"x\",\"protected\":\"true\"},\"two\":{\"value\":\"\"}}}"), Is.Null);
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{}}"), Is.Null, "an empty map");
            Assert.That(ValidateText(schema, "{\"name\":\"a\"}"), Is.Null, "a map that is not required");

            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{\"one\":{\"protected\":\"true\"}}}"), Is.EqualTo(BodyCheck.Refusal), "a member missing what a member requires");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{\"one\":{\"value\":\"x\",\"other\":\"y\"}}}"), Is.EqualTo(BodyCheck.Refusal), "a member holding a name the schema does not declare");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{\"one\":{\"value\":\"" + new string('x', 9) + "\"}}}"), Is.EqualTo(BodyCheck.Refusal), "a string longer than declared");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{\"one\":{\"value\":\"x\",\"protected\":\"yes\"}}}"), Is.EqualTo(BodyCheck.Refusal), "a string shorter than declared");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":{\"1\":{\"value\":\"x\"},\"2\":{\"value\":\"x\"},\"3\":{\"value\":\"x\"}}}"), Is.EqualTo(BodyCheck.Refusal), "more members than maxProperties");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":\"x\"}"), Is.EqualTo(BodyCheck.Refusal), "a string where a map is declared");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"fields\":[\"x\"]}"), Is.EqualTo(BodyCheck.Refusal), "a list where a map is declared");
            Assert.That(ValidateText(schema, "{\"name\":{\"one\":{\"value\":\"x\"}},\"fields\":{}}"), Is.EqualTo(BodyCheck.Refusal), "a map where a string is declared");
            Assert.That(ValidateText(schema, "{\"name\":\"a\",\"other\":{\"one\":{\"value\":\"x\"}}}"), Is.EqualTo(BodyCheck.Refusal), "a map under a name nothing declares");
        }

        [Test]
        public void An_object_in_a_body_whose_schema_declares_no_map_is_refused()
        {
            // An object where the schema declares no map is refused, under a name the schema
            // declares and under none. The reader and the schema would each refuse it, so this pins
            // the refusal and not which of the two makes it.
            Assert.That(ValidateText(Schema(), "{\"name\":{\"one\":{\"value\":\"x\"}},\"profiles\":[]}"), Is.EqualTo(BodyCheck.Refusal));
            Assert.That(ValidateText(Schema(), "{\"name\":\"a\",\"profiles\":[],\"fields\":{}}"), Is.EqualTo(BodyCheck.Refusal));
        }

        [Test]
        public void A_map_declares_the_schema_of_its_members_and_how_many_it_holds()
        {
            OpenApiSchema Map(int? most, OpenApiSchema member) =>
                new OpenApiSchema { Type = "object", MaxProperties = most, AdditionalProperties = member };

            Assert.That(BodyCheck.Supports(Body(Map(2, Member()))), Is.Null);
            Assert.That(BodyCheck.Supports(Body(Map(JsonBody.MaxMapMembers, Member()))), Is.Null);
            Assert.That(BodyCheck.Supports(Body(Map(JsonBody.MaxMapMembers + 1, Member()))), Does.Contain("maxProperties"), "no more than the reader takes");
            Assert.That(BodyCheck.Supports(Body(Map(null, Member()))), Does.Contain("maxProperties"), "a bound of its own");
            Assert.That(BodyCheck.Supports(Body(Map(2, null))),
                Does.Contain("additionalProperties"), "the schema of its members");

            var closed = Map(2, Member());
            closed.AdditionalPropertiesAllowed = false;
            Assert.That(BodyCheck.Supports(Body(closed)), Is.Not.Null, "a map is open to the caller's names");

            var fixedNames = Map(2, Member());
            fixedNames.Properties["a"] = new OpenApiSchema { Type = "string" };
            Assert.That(BodyCheck.Supports(Body(fixedNames)), Does.EndWith(": properties"), "and fixes none of them");

            Assert.That(BodyCheck.Supports(Body(Map(2, new OpenApiSchema { Type = "string" }))), Does.Contain("an object of strings"));
            Assert.That(BodyCheck.Supports(Body(Map(2, new OpenApiSchema { Type = "array", Items = new OpenApiSchema { Type = "string" }, MaxItems = 1 }))), Does.Contain("an object of strings"));

            var open = Member();
            open.AdditionalPropertiesAllowed = true;
            Assert.That(BodyCheck.Supports(Body(Map(2, open))), Does.Contain("additionalProperties: false"), "a member's names are fixed");

            var schemaForTheRest = Member();
            schemaForTheRest.AdditionalProperties = new OpenApiSchema { Type = "string" };
            Assert.That(BodyCheck.Supports(Body(Map(2, schemaForTheRest))), Does.Contain("additionalProperties: false"), "and nothing beyond them is described for nothing to check");

            Assert.That(BodyCheck.Supports(Body(Map(2, new OpenApiSchema { Type = "object", AdditionalPropertiesAllowed = false }))), Does.Contain("properties"));

            var list = Member();
            list.Properties["list"] = new OpenApiSchema { Type = "array", Items = new OpenApiSchema { Type = "string" }, MaxItems = 1 };
            Assert.That(BodyCheck.Supports(Body(Map(2, list))), Does.Contain("holds strings"), "a member holds no list");

            var inner = Member();
            inner.Properties["map"] = Map(2, Member());
            Assert.That(BodyCheck.Supports(Body(Map(2, inner))), Does.Contain("holds strings"), "and no map");

            var unknown = Member();
            unknown.Required.Add("absent");
            Assert.That(BodyCheck.Supports(Body(Map(2, unknown))), Does.Contain("absent"));

            var wide = Member();
            for (var at = wide.Properties.Count; at <= JsonBody.MaxMembers; at++)
            {
                wide.Properties["m" + at] = new OpenApiSchema { Type = "string" };
            }

            Assert.That(BodyCheck.Supports(Body(Map(2, wide))), Does.Contain("properties"), "no more members than the reader takes");

            var pattern = Member();
            pattern.Properties["value"].Pattern = "^a.b$";
            Assert.That(BodyCheck.Supports(Body(Map(2, pattern))), Does.Contain("`.`"), "a member's pattern is held to the subset a pattern is");
        }

        [TestCaseSource(nameof(Keywords))]
        public void A_keyword_is_allowed_in_a_map_only_where_the_map_implements_it(string keyword)
        {
            // The allow lists of the map, of its member and of the member's strings, each asked as
            // the test above asks the string's and the array's: a keyword written where nothing
            // holds a body to it stops the document.
            var map = new OpenApiSchema { Type = "object", MaxProperties = 2, AdditionalProperties = Member() };
            Writes[keyword](map);
            var onMap = BodyCheck.Supports(Body(map));

            if (keyword == "MaxProperties")
            {
                Assert.That(onMap, Is.Null, "a map bounds how many members it holds");
            }
            else
            {
                // `AdditionalProperties` is written as a string, which no member of a map is.
                Assert.That(onMap, Is.Not.Null, "nothing enforces " + keyword + " on a map");
            }

            var member = Member();
            Writes[keyword](member);
            var onMember = BodyCheck.Supports(Body(new OpenApiSchema { Type = "object", MaxProperties = 2, AdditionalProperties = member }));

            if (keyword == "Properties" || keyword == "Required" || keyword == "AdditionalPropertiesAllowed")
            {
                Assert.That(onMember, Is.Null, "a member names its members, which of them it requires and that it has no others");
            }
            else
            {
                Assert.That(onMember, Is.Not.Null, "nothing enforces " + keyword + " on a map's member");
            }

            var text = new OpenApiSchema { Type = "string" };
            Writes[keyword](text);
            var holding = Member();
            holding.Properties["a"] = text;
            var onText = BodyCheck.Supports(Body(new OpenApiSchema { Type = "object", MaxProperties = 2, AdditionalProperties = holding }));

            if (keyword == "MinLength" || keyword == "MaxLength" || keyword == "Pattern")
            {
                Assert.That(onText, Is.Null, "a string in a map's member is held to its lengths and its pattern");
            }
            else
            {
                Assert.That(onText, Is.Not.Null, "nothing enforces " + keyword + " on a string in a map's member");
            }
        }

        [Test]
        public void Two_schemas_agree_on_a_map_only_where_they_hold_a_body_to_the_same()
        {
            OpenApiSchema Map(int most, int longest)
            {
                var member = Member();
                member.Properties["value"].MaxLength = longest;
                return Body(new OpenApiSchema { Type = "object", MaxProperties = most, AdditionalProperties = member });
            }

            Assert.That(BodyCheck.Agree(Map(2, 8), Map(2, 8)), Is.True);
            Assert.That(BodyCheck.Agree(Map(2, 8), Map(3, 8)), Is.False,
                "maps with different bounds on the number of members");
            Assert.That(BodyCheck.Agree(Map(2, 8), Map(2, 9)), Is.False,
                "maps whose members have different bounds on the length of a value");
        }

        [TestCase("type")]
        [TestCase("pattern")]
        [TestCase("maxItems")]
        [TestCase("additionalProperties")]
        [TestCase("items")]
        [TestCase("required")]
        [TestCase("a property more")]
        public void Two_schemas_that_differ_in_a_keyword_do_not_agree(string keyword)
        {
            OpenApiSchema Schema(bool changed)
            {
                var text = new OpenApiSchema { Type = "string", Pattern = "^a$" };
                var list = new OpenApiSchema { Type = "array", MaxItems = 3, Items = new OpenApiSchema { Type = "string" } };
                var body = new OpenApiSchema
                {
                    Type = "object",
                    AdditionalPropertiesAllowed = false,
                    Properties = { { "text", text }, { "list", list } }
                };

                switch (changed ? keyword : string.Empty)
                {
                    case "type":
                        text.Type = "integer";
                        break;
                    case "pattern":
                        text.Pattern = "^b$";
                        break;
                    case "maxItems":
                        list.MaxItems = 4;
                        break;
                    case "additionalProperties":
                        body.AdditionalPropertiesAllowed = true;
                        break;
                    case "items":
                        list.Items.MaxLength = 4;
                        break;
                    case "required":
                        body.Required.Add("text");
                        break;
                    case "a property more":
                        body.Properties.Add("more", new OpenApiSchema { Type = "string" });
                        break;
                }

                return body;
            }

            Assert.That(BodyCheck.Agree(Schema(false), Schema(false)), Is.True);
            Assert.That(BodyCheck.Agree(Schema(false), Schema(true)), Is.False);
        }

        /// <summary>A map's member: a value it requires, and a string beside it.</summary>
        private static OpenApiSchema Member()
        {
            var member = new OpenApiSchema
            {
                Type = "object",
                AdditionalPropertiesAllowed = false,
                Properties =
                {
                    { "a", new OpenApiSchema { Type = "string" } },
                    { "value", new OpenApiSchema { Type = "string", MaxLength = 8 } },
                },
            };
            member.Required.Add("value");
            return member;
        }

        /// <summary>A body holding a string and a map.</summary>
        private static string Mapped()
        {
            return "{\"type\":\"object\",\"required\":[\"name\"],\"additionalProperties\":false," +
                   "\"properties\":{\"name\":{\"type\":\"string\",\"minLength\":1,\"maxLength\":64}," +
                   "\"fields\":{\"type\":\"object\",\"maxProperties\":2,\"additionalProperties\":" +
                   "{\"type\":\"object\",\"required\":[\"value\"],\"additionalProperties\":false," +
                   "\"properties\":{\"value\":{\"type\":\"string\",\"maxLength\":8}," +
                   "\"protected\":{\"type\":\"string\",\"minLength\":4,\"maxLength\":5}}}}}}";
        }

        [Test]
        public void Every_refusal_is_the_same_word()
        {
            // A client matches on it, and a message that named the member would echo a caller's
            // own bytes back at it.
            Assert.That(Validate(Schema(), JsonBody.Read("{\"profiles\":[]}")), Is.EqualTo("malformed"));
            Assert.That(Validate(Schema(), null), Is.EqualTo("malformed"));
        }

        /// <summary>
        /// A route that touches no data, because this is about bodies. An operation with a verb
        /// would have to be authorized before its body was read, which is the right order and a
        /// different test's subject.
        /// </summary>
        private string Validate(string schema, JsonBody body)
        {
            return ValidateText(schema, body == null ? "not an object" : Rewrite(body));
        }

        /// <summary>The same, for a body written out as the bytes a connection delivers.</summary>
        private string ValidateText(string schema, string text)
        {
            var document = SpecDocument.Parse(
                "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{" +
                "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"none\"," +
                "\"requestBody\":{\"required\":true," +
                "\"content\":{\"application/json\":{\"schema\":" + schema + "}}}," +
                "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"}}}}}}");

            // A schema here that declares a map declares it where `Mapped` puts it.
            var router = new SpecRouter(
                document,
                new Dictionary<string, OperationHandler> { { "writeA", answering => answering.Respond(200, "{}") } },
                null,
                null,
                null,
                new Dictionary<string, IReadOnlyCollection<string>> { { "writeA", new[] { "fields" } } });

            var context = Context(text);
            router.Handle(context);

            return context.Status == 200 ? null : JsonBody.Read(context.Json).Text("error");
        }

        private static string Schema()
        {
            return "{\"type\":\"object\",\"required\":[\"name\",\"profiles\"],\"additionalProperties\":false," +
                   "\"properties\":{\"name\":{\"type\":\"string\",\"minLength\":1,\"maxLength\":64}," +
                   "\"profiles\":{\"type\":\"array\",\"maxItems\":3,\"items\":{\"type\":\"string\"}}}}";
        }

        private GateContext Context(string text)
        {
            var head = new HttpRequestHead(
                "POST",
                "/a",
                new Dictionary<string, string>(),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                Bodies.LengthOf(text));

            return new GateContext(head, text, Paired());
        }

        /// <summary>
        /// Back to the bytes, so the router reads a body the way a connection delivers one rather
        /// than being handed an object a test built.
        /// </summary>
        private static string Rewrite(JsonBody body)
        {
            // Escaped on the way back, since what the reader hands over is decoded text, and a
            // quote or a backslash in it pasted back between quotes is another body.
            var members = new List<(string, object)>();
            foreach (var name in body.Names)
            {
                members.Add((name, (object)body.Text(name) ?? body.Array(name)));
            }

            return Bodies.Of(members.ToArray());
        }

        private ClientIdentity Paired()
        {
            using (var client = _authority.IssueClientToRead("agent-fictitious"))
            {
                return ClientIdentity.Paired("db", client, CertificateDigest.ClientKeyOf(client), Array.Empty<string>());
            }
        }
    }
}
