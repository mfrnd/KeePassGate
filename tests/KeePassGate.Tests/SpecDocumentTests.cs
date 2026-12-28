using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The document this build ships, held to what the router assumes about it.
    /// </summary>
    /// <remarks>
    /// A routing table that is also a file people edit needs a test that reads it, or the first
    /// thing anybody learns about a mistake is that the plugin will not load.
    /// </remarks>
    [TestFixture]
    public sealed class EmbeddedDocumentTests
    {
        [Test]
        public void A_write_takes_the_base64_of_the_largest_attachment_and_a_read_declares_no_length()
        {
            // The longest base64 the document accepts on a write is the base64 of the largest
            // attachment a write takes, `VaultHandlers.MaxAttachmentBytes`, and the handlers
            // refuse by that constant what the document's length lets through. A read is held to
            // no size: the schema a read answers with declares no length for its content, since
            // a length there has a generated client refuse an attachment the gate serves, and
            // neither the read nor its `head` declares a refusal for size.
            var longest = 4 * ((VaultHandlers.MaxAttachmentBytes + 2) / 3);

            var writes = SpecDocument.Embedded().Operations
                .Where(o => o.Body != null && o.Body.Properties.ContainsKey("content"))
                .ToList();

            Assert.That(
                writes.Select(write => write.OperationId),
                Is.EquivalentTo(new[] { "createAttachment", "updateAttachment" }),
                "the attachment writes are what this is about");

            foreach (var write in writes)
            {
                Assert.That(
                    write.Body.Properties["content"].MaxLength,
                    Is.EqualTo(longest),
                    write.OperationId + " accepts a length other than the base64 of the largest a write takes");
            }

            var document = Written();

            var operations = document.Paths.Values
                .SelectMany(path => path.Operations.Values)
                .ToDictionary(operation => operation.OperationId, StringComparer.Ordinal);

            var answered = operations["readAttachment"].Responses["200"].Content["application/json"].Schema;
            Assert.That(
                answered.Reference.Id,
                Is.EqualTo("Attachment"),
                "the schema a read of an attachment answers with");

            var content = document.Components.Schemas["Attachment"].Properties["content"];
            Assert.That(content.Type, Is.EqualTo("string"));
            Assert.That(content.MaxLength, Is.Null, "a read of an attachment declares a longest content");
            Assert.That(answered.Properties["content"].MaxLength, Is.Null);
            Assert.That(document.Components.Schemas["Attachment"].Properties["size"].Maximum, Is.Null,
                "a read of an attachment declares a largest size");

            foreach (var read in new[] { "readAttachment", "headAttachment" })
            {
                Assert.That(operations[read].Responses.Keys, Has.None.EqualTo("413"),
                    read + " declares a refusal for an attachment's size");
            }

            Assert.That(document.Components.Responses.Keys, Has.None.EqualTo("TooLarge"));
        }

        [Test]
        public void The_attachment_writes_name_the_ceiling_their_bytes_are_held_to()
        {
            // The same number in words for whoever writes a body, beside the length that spells it
            // in base64, and nothing else relates the words to the constant.
            var writes = SpecDocument.Embedded().Operations
                .Where(o => o.Body != null && o.Body.Properties.ContainsKey("content"))
                .ToList();

            Assert.That(writes, Is.Not.Empty, "the attachment writes are what this is about");

            foreach (var write in writes)
            {
                Assert.That(write.Body.Properties["content"].Description, Does.Contain(
                    VaultHandlers.MaxAttachmentBytes.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    write.OperationId + " names a ceiling other than the largest attachment a write takes");
            }
        }

        [Test]
        public void The_largest_attachment_write_fits_the_body_the_transport_reads()
        {
            // This is what the ceiling on a write is for. The transport refuses a body over its cap
            // by `Content-Length` before the document is consulted. A length the document accepts
            // and the transport does not is therefore a write the document declares and nothing
            // takes, and nothing but this test relates the two. The body is counted at its worst:
            // base64 is ASCII, and any other string may be every character escaped as six bytes of
            // `\uXXXX`.
            const int EscapedCharacter = 6;
            const int Punctuation = 6;

            var writes = SpecDocument.Embedded().Operations
                .Where(o => o.Body != null && o.Body.Properties.ContainsKey("content"))
                .ToList();

            Assert.That(writes, Is.Not.Empty, "the attachment writes are what this is about");

            foreach (var write in writes)
            {
                var largest = 2;
                foreach (var property in write.Body.Properties)
                {
                    var perCharacter = property.Key == "content" ? 1 : EscapedCharacter;
                    largest += property.Key.Length + Punctuation + property.Value.MaxLength.Value * perCharacter;
                }

                Assert.That(largest, Is.LessThanOrEqualTo(new GateOptions().MaxBodyBytes),
                    write.OperationId + " declares a body the transport refuses before reading it");
            }
        }

        [Test]
        public void The_waits_before_busy_are_the_ones_the_writer_keeps()
        {
            // The document gives a client the two numbers to set its own timeout against, and a
            // number the writer no longer waits for is a client giving up on a write that may
            // still land. Read off the text, with its line breaks taken out.
            string text;
            using (var stream = Stream())
            using (var reader = new System.IO.StreamReader(stream))
            {
                text = System.Text.RegularExpressions.Regex.Replace(reader.ReadToEnd(), @"\s+", " ");
            }

            Assert.That(text, Does.Contain(
                "up to " + KeePassGate.Bridge.DatabaseWriter.LockTimeout.TotalSeconds + " seconds for the one ahead of it"));
            Assert.That(text, Does.Contain(
                "up to " + KeePassGate.Bridge.DatabaseWriter.WriteTimeout.TotalSeconds + " more for KeePass's own thread"));
        }

        [Test]
        public void Every_shared_response_declares_a_body()
        {
            // A client generated from the document reads a response without content as one with
            // no body. Every answer given under these carries one, and `Internal` was the one that
            // declared none, so the words telling `not saved` from `internal error` were nowhere.
            var document = Written();

            Assert.That(document.Components.Responses, Is.Not.Empty);
            foreach (var response in document.Components.Responses)
            {
                Assert.That(response.Value.Content, Is.Not.Empty, response.Key + " declares no body");
            }
        }

        private static System.IO.Stream Stream()
        {
            return typeof(SpecDocument).Assembly.GetManifestResourceStream("KeePassGate.Spec.openapi.yaml");
        }

        /// <summary>The embedded document as the OpenAPI reader hands it back.</summary>
        private static Microsoft.OpenApi.Models.OpenApiDocument Written()
        {
            using (var stream = Stream())
            {
                Microsoft.OpenApi.Readers.OpenApiDiagnostic diagnostic;
                return new Microsoft.OpenApi.Readers.OpenApiStreamReader().Read(stream, out diagnostic);
            }
        }

        [TestCase(@"(?m)^( +)\$ref:.*\n\1[^\s-]", TestName = "a key after a reference")]
        [TestCase(@"(?m)^( +)- \$ref:.*\n\1  \S", TestName = "a key after a reference in a list")]
        [TestCase(@"(?m)^( +)[^\s#-].*\n\1\$ref:", TestName = "a key ahead of a reference")]
        [TestCase(@"(?m)^ *(enum|anyOf|oneOf|allOf): *\[ *\]", TestName = "an empty list of values or schemas")]
        public void The_document_writes_nothing_its_reader_drops(string pattern)
        {
            // Dropped before the check of what the plugin enforces, which would refuse to load the
            // same key written where the reader keeps it.
            using (var reader = new System.IO.StreamReader(Stream()))
            {
                Assert.That(reader.ReadToEnd(), Does.Not.Match(pattern));
            }
        }

        [Test]
        public void Every_path_parameter_is_declared_once_and_captured_by_its_path()
        {
            foreach (var path in Written().Paths)
            {
                var captured = System.Text.RegularExpressions.Regex.Matches(path.Key, @"\{(\w+)\}")
                    .Cast<System.Text.RegularExpressions.Match>()
                    .Select(match => match.Groups[1].Value)
                    .ToList();

                foreach (var operation in path.Value.Operations.Values)
                {
                    var declared = path.Value.Parameters.Concat(operation.Parameters)
                        .Where(parameter => parameter.In == Microsoft.OpenApi.Models.ParameterLocation.Path)
                        .Select(parameter => parameter.Name);
                    Assert.That(declared, Is.EquivalentTo(captured), operation.OperationId);
                }
            }
        }

        [Test]
        public void The_build_carries_a_routing_table()
        {
            var document = SpecDocument.Embedded();

            Assert.That(document.Title, Is.EqualTo("KeePassGate"));
            Assert.That(document.Operations, Is.Not.Empty);
        }

        [Test]
        public void The_document_carries_the_version_the_plugin_is_built_as()
        {
            // One version for the plugin, the client and this document, written once in
            // `Directory.Build.props`. A YAML file reads nothing, so the file holds a placeholder
            // and the build writes the version in as it embeds it, beside the version it stamps on
            // the plugin: this holds the two to each other, so a document embedded without its
            // version, or with another, fails before anything ships.
            var document = Written();

            Assert.That(document.Info.Version, Is.EqualTo(GateVersion.Current));
        }

        [Test]
        public void The_document_names_the_port_the_gate_listens_on_by_default()
        {
            Assert.That(
                Written().Servers.Single().Variables["port"].Default,
                Is.EqualTo(GateOptions.DefaultPort.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        [Test]
        public void The_table_is_the_size_the_design_argues_from()
        {
            // `DESIGN.md` §128 answers "spec-first routing is slower than a switch statement" by
            // pointing to the small size of the table, so the answer is only as good as the number
            // in it. The number was written when the API was pairing and a status route, stayed at
            // "fewer than a dozen" ever after, and was wrong by a factor of three by the time the
            // routes landed. A count nothing reads cannot notice that.
            //
            // A route added here fails this test on purpose: the sentence in §128 is the thing
            // that has to be brought along, and there is nowhere else that number is kept.
            var declared = SpecDocument.Embedded().Operations;

            Assert.That(declared.Count, Is.EqualTo(44),
                "§128 counts forty-four operations");
            Assert.That(declared.Select(o => o.Path.Text).Distinct().Count(), Is.EqualTo(18),
                "§128 counts eighteen paths");
            Assert.That(declared.Count(o => o.Method == "HEAD"), Is.EqualTo(14),
                "§128 counts fourteen of them as the HEAD that answers for a GET");
        }

        [Test]
        public void Only_the_two_pairing_routes_are_reachable_without_a_certificate()
        {
            var open = SpecDocument.Embedded().Operations
                .Where(o => !o.NeedsIdentity)
                .Select(o => o.OperationId)
                .OrderBy(name => name, StringComparer.Ordinal);

            // Named as the document names them, because that is what this is asserting about.
            Assert.That(open, Is.EqualTo(new[] { "pairHello", "pairRequest" }));
        }

        [Test]
        public void Every_get_it_declares_has_a_head_beside_it()
        {
            // RFC 9110 section 9.1 expects a server to answer HEAD, and section 9.3.2 defines the
            // answer as its GET's without the content. The HEAD is declared rather than derived so
            // that this document is the whole account of what the API answers.
            var declared = SpecDocument.Embedded().Operations;

            var gets = declared.Where(o => o.Method == "GET").Select(o => o.Path.Text);
            var heads = declared.Where(o => o.Method == "HEAD").Select(o => o.Path.Text);

            Assert.That(heads, Is.EquivalentTo(gets));
        }

        [Test]
        public void Nothing_this_serves_is_ungoverned_by_accident()
        {
            // `none` is a decision and it is written down. This asserts that the only operations
            // making it are the ones that were argued for: the status route and the caller's
            // identity, which read nothing a rule is about, a client's revocation of itself, which
            // touches no group or entry a rule is about, and pairing and renewal, which a person
            // authorizes in the moment. The heads are here as well, and for the same reason their
            // gets are: a head declares what its own get declares, which the document is refused
            // for getting wrong.
            var ungoverned = SpecDocument.Embedded().Operations
                .Where(o => o.Verb == AclVerb.None)
                .Select(o => o.OperationId)
                .OrderBy(name => name, StringComparer.Ordinal);

            Assert.That(ungoverned, Is.EqualTo(new[]
            {
                "getIdentity", "getStatus", "headIdentity", "headStatus", "pairHello", "pairRequest",
                "renewCertificate", "revokeCertificate",
            }));
        }

        [Test]
        public void The_operations_asking_about_every_verb_are_the_four_access_routes()
        {
            // `any` is the one verb that answers with what a caller holds rather than with what a
            // node holds, so nothing else may pick it up by being declared near one.
            var asking = SpecDocument.Embedded().Operations
                .Where(o => o.Verb == AclVerb.Any)
                .Select(o => o.OperationId)
                .OrderBy(name => name, StringComparer.Ordinal);

            Assert.That(asking, Is.EqualTo(new[]
            {
                "getEntryAccess", "getGroupAccess", "headEntryAccess", "headGroupAccess",
            }));
        }

        [Test]
        public void The_operations_reaching_an_attachment_are_the_ones_about_attachments()
        {
            // The switch is not a verb, so an operation reaching that far declares it separately.
            // This asserts that nothing else quietly does: a route added to the entry or the group
            // side cannot pick up the attachment scope by being near one. The two heads are here
            // because their gets are: the switch is carried over with the verb.
            var reaching = SpecDocument.Embedded().Operations
                .Where(o => o.Reach == AclReach.Attachments)
                .Select(o => o.OperationId)
                .OrderBy(name => name, StringComparer.Ordinal);

            Assert.That(reaching, Is.EqualTo(new[]
            {
                "createAttachment", "headAttachment", "headAttachments",
                "listAttachments", "readAttachment", "stripAttachment", "updateAttachment",
            }));
        }

        [Test]
        public void The_operations_taking_a_condition_are_the_ones_whose_target_has_a_tag()
        {
            // One group, one entry, and an entry's fields and attachments: every operation on those
            // six paths, reads and heads among them, and nothing else. A listing of groups or
            // entries answers about a collection, which has no tag to match, and neither does a
            // create sent to one.
            var conditional = SpecDocument.Embedded().Operations
                .Where(o => o.TakesIfMatch)
                .Select(o => o.OperationId)
                .OrderBy(name => name, StringComparer.Ordinal);

            Assert.That(conditional, Is.EqualTo(new[]
            {
                "createAttachment", "createField", "deleteEntry", "deleteGroup",
                "headAttachment", "headAttachments", "headEntry", "headField", "headFields", "headGroup",
                "listAttachments", "listFields", "readAttachment", "readEntry", "readField", "readGroup",
                "stripAttachment", "stripField", "updateAttachment", "updateEntry", "updateField", "updateGroup",
            }));
        }

        [Test]
        public void Only_the_create_of_an_entry_takes_a_map_and_only_under_its_fields()
        {
            // The reader takes a map under the names an operation's schema declares a map under,
            // so this is the whole of where a request body may nest.
            var mapped = SpecDocument.Embedded().Operations.Where(o => o.Maps.Count > 0).ToList();

            Assert.That(mapped.Select(o => o.OperationId), Is.EqualTo(new[] { "createEntry" }));
            Assert.That(mapped.Single().Maps, Is.EqualTo(new[] { VaultHandlers.FieldsMember }));
        }

        [Test]
        public void A_new_entry_s_members_beside_its_fields_and_its_create_key_are_held_as_an_update_s_are()
        {
            // `NewEntry` repeats `EntryFields` because the checker implements no `allOf`, so the
            // repetition is what has to be held to agreeing. The create key names the creation
            // rather than anything the entry holds, so an update has nothing to match it with.
            var operations = SpecDocument.Embedded().Operations.ToDictionary(o => o.OperationId, StringComparer.Ordinal);
            var created = operations["createEntry"].Body;
            var updated = operations["updateEntry"].Body;

            Assert.That(
                created.Properties.Keys.Where(
                    name => name != VaultHandlers.FieldsMember && name != VaultHandlers.CreateKeyMember),
                Is.EquivalentTo(updated.Properties.Keys));

            foreach (var name in updated.Properties.Keys)
            {
                Assert.That(BodyCheck.Agree(created.Properties[name], updated.Properties[name]), Is.True, name);
            }

            Assert.That(created.Required, Is.EquivalentTo(updated.Required));
            Assert.That(created.AdditionalPropertiesAllowed, Is.EqualTo(updated.AdditionalPropertiesAllowed));
        }

        [Test]
        public void A_field_made_with_its_entry_is_held_to_what_createField_holds_a_field_to()
        {
            // The members of a map's member are what `createField` takes beside the name, and the
            // name, which no schema here can hold, is held by the handler to the `name` it takes.
            var operations = SpecDocument.Embedded().Operations.ToDictionary(o => o.OperationId, StringComparer.Ordinal);
            var map = operations["createEntry"].Body.Properties[VaultHandlers.FieldsMember];
            var field = operations["createField"].Body;
            var beside = field.Properties.Keys.Where(name => name != "name").ToList();

            Assert.That(map.AdditionalProperties.Properties.Keys, Is.EquivalentTo(beside));

            foreach (var name in beside)
            {
                Assert.That(
                    BodyCheck.Agree(map.AdditionalProperties.Properties[name], field.Properties[name]),
                    Is.True,
                    name);
            }

            Assert.That(map.AdditionalProperties.Required, Is.EquivalentTo(field.Required.Where(name => name != "name")));
            Assert.That(BodyCheck.Agree(VaultHandlers.FieldName, field.Properties["name"]), Is.True,
                "the handler holds a name to what createField's body holds its name to");
            Assert.That(map.MaxProperties, Is.EqualTo(JsonBody.MaxMapMembers));
        }
    }

    /// <summary>Reading a document, and refusing the ones that would route badly.</summary>
    [TestFixture]
    public sealed class SpecDocumentTests
    {
        private const string Head = "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{";

        [Test]
        public void An_operation_carries_its_name_its_method_and_its_path()
        {
            var document = SpecDocument.Parse(Document(
                "\"/a/{id}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"parameters\":[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}],\"responses\":{\"200\":{\"description\":\"o\"}}},\"head\":{\"operationId\":\"headReadA\",\"x-kpg-verb\":\"read\",\"parameters\":[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}],\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            // Two operations on this path now, since every get declares a head.
            var operation = document.Operations.Single(o => o.Method == "GET");

            Assert.That(operation.OperationId, Is.EqualTo("readA"));
            Assert.That(operation.Method, Is.EqualTo("GET"));
            Assert.That(operation.Path.Text, Is.EqualTo("/a/{id}"));
            Assert.That(operation.Path.Parameters, Is.EqualTo(new[] { "id" }));
        }

        [Test]
        public void An_operation_that_declares_no_security_needs_a_certificate()
        {
            // Default deny, in the document as well as in the router: an operation that declares
            // nothing needs a certificate, so a route added later is guarded by not having been
            // thought about.
            var document = SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}},\"head\":{\"operationId\":\"headReadA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            Assert.That(document.Operations.Single(o => o.Method == "GET").NeedsIdentity, Is.True);
        }

        [Test]
        public void An_operation_declares_what_it_does_to_the_database()
        {
            var document = SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            Assert.That(document.Operations.Single(o => o.Method == "GET").Verb,
                Is.EqualTo(AclVerb.Read));
        }

        [Test]
        public void An_operation_declares_separately_whether_it_reaches_attachments()
        {
            var fields = SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            var inside = SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"x-kpg-attachments\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"x-kpg-attachments\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            Assert.That(fields.Operations.Single(o => o.Method == "GET").Reach,
                Is.EqualTo(AclReach.Fields),
                "an operation that declares no attachments reaches no further than the fields");
            Assert.That(inside.Operations.Single(o => o.Method == "GET").Reach,
                Is.EqualTo(AclReach.Attachments));
        }

        [TestCase("\"true\"", TestName = "as the string true")]
        [TestCase("1", TestName = "as a number")]
        [TestCase("null", TestName = "as null")]
        public void An_attachment_switch_that_is_not_a_boolean_stops_the_document_being_read(string written)
        {
            // Such a switch used to read as false, which is the direction that costs something. An
            // operation that reaches an attachment without declaring it is answered for by the
            // entry alone, so a rule holding read and not `A` reaches an attachment it was written
            // to be kept out of. `x-kpg-attachments: "true"` in a hand-edited document is exactly
            // that, and it looks right on the page.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"x-kpg-attachments\":" + written + ",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"x-kpg-attachments\":" + written + ",\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("x-kpg-attachments"));
            Assert.That(raised.Message, Does.Contain("readA"));
        }

        [TestCase("x-kpg-attachment", TestName = "the attachment switch spelled singular")]
        [TestCase("x-kpg-Attachments", TestName = "the attachment switch in another case")]
        [TestCase("x-KPG-attachments", TestName = "the namespace in another case")]
        [TestCase("x-kpg-verbs", TestName = "a key that is none of the three")]
        public void An_extension_of_ours_this_does_not_read_stops_the_document_being_read(string key)
        {
            // The other half of the switch that will not read. The three keys are read by name,
            // so a key that is none of them was read as absent, and absent is the permissive
            // answer for the attachment switch: `x-kpg-attachment: true` loaded as an operation
            // reaching only the fields, served to a rule holding `read` and not `A`.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"" + key + "\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"" + key + "\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain(key));
            Assert.That(raised.Message, Does.Contain("readA"));
        }

        [Test]
        public void An_extension_outside_the_namespace_is_left_to_whoever_gives_it_a_meaning()
        {
            // Only this document's own keys are refused: an extension another tool reads has no
            // bearing on what the router does.
            Assert.DoesNotThrow(() => SpecDocument.Parse(Document(
                "\"/a\":{\"x-other\":true," +
                "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"x-other\":\"o\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));
        }

        [Test]
        public void The_protected_switch_cannot_be_declared_as_a_verb_either()
        {
            // The other scope, which had no test and is the one the model calls the mistake
            // worth naming. It is refused for the same reason and without the same advice:
            // `attachments` has an extension to point at and `protected` has none, because a
            // protected value is asked about by the handler writing the answer.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"protected\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("extends the reach of a rule"));
            Assert.That(raised.Message, Does.Not.Contain("x-kpg-attachments"),
                "there is no extension to send anybody to for this one");
        }

        [TestCase("{\"type\":\"string\",\"maxLength\":64}", TestName = "a longer segment allowed")]
        [TestCase("{\"type\":\"string\",\"minLength\":1,\"maxLength\":4}", TestName = "a lower bound beside it")]
        [TestCase("{\"type\":\"string\"}", TestName = "any segment allowed")]
        public void A_head_holding_a_segment_to_another_length_than_its_own_get_stops_it_too(string theirs)
        {
            // The lengths decide whether a path exists before a method is looked at, so a head
            // allowing a segment its get refuses was a route there for HEAD alone: a GET for that
            // segment found the head and was answered `405` naming it.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a/{id}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\",\"parameters\":" +
                "[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\",\"maxLength\":4}}]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\",\"parameters\":" +
                "[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":" + theirs + "}]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("hold id to different schemas"));
        }

        [TestCase("", TestName = "an empty document")]
        [TestCase("openapi: [3]", TestName = "one the reader answers with no document at all")]
        [TestCase("{", TestName = "one that will not parse")]
        public void A_document_the_reader_reports_rather_than_throws_on_is_refused(string text)
        {
            // Reported as diagnostics rather than thrown, and for the second the reader hands back
            // no document at all, which `FINDINGS.md` records under the document as the routing
            // table.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(text));

            Assert.That(raised.Message, Does.Contain("does not parse"));
        }

        [Test]
        public void A_keyword_the_reader_does_not_know_stops_the_document_being_read()
        {
            // Handed back whole, with the keyword left out of the schema and named as an error.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"parameters\":[{\"name\":\"limit\",\"in\":\"query\"," +
                "\"schema\":{\"type\":\"string\",\"maxLenght\":5}}]," + // cspell:ignore Lenght
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("does not parse").And.Contain("maxLenght")); // cspell:ignore Lenght
        }

        [Test]
        public void An_operation_carries_the_query_parameters_it_declares()
        {
            // Read off the document rather than assumed empty, which is what lets the router
            // refuse a name nobody declared without refusing every query for all time. Declared
            // on the path item as well as on the operation, because OpenAPI allows either and
            // every operation under a path item inherits its parameters.
            var document = SpecDocument.Parse(Document(
                "\"/a\":{\"parameters\":[{\"name\":\"since\",\"in\":\"query\"," +
                "\"schema\":{\"type\":\"string\"}}]," +
                "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"parameters\":[{\"name\":\"limit\",\"in\":\"query\"," +
                "\"schema\":{\"type\":\"string\"}}]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"parameters\":[{\"name\":\"limit\",\"in\":\"query\"," +
                "\"schema\":{\"type\":\"string\"}}]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            Assert.That(
                document.Operations.Single(o => o.Method == "GET").Query,
                Is.EquivalentTo(new[] { "since", "limit" }));
            Assert.That(
                document.Operations.Single(o => o.Method == "HEAD").Query,
                Is.EquivalentTo(new[] { "since", "limit" }),
                "the path item's own parameter inherited, and the operation's own declared");
        }

        [TestCase("{\"type\":\"string\",\"pattern\":\"^[a-f0-9]+$\"}", "pattern")]
        [TestCase("{\"type\":\"string\",\"enum\":[\"root\"]}", "enum")]
        [TestCase("{\"type\":\"integer\"}", "integer")]
        public void A_path_parameter_schema_nothing_would_keep_is_refused(string schema, string named)
        {
            // This is refused for the same reason as a body schema nothing enforces. A path
            // parameter may be a string and declare its length, and the router holds a segment to
            // that. Anything else the document declared about a parameter used to load clean and
            // was kept by nobody.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a/{id}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\",\"parameters\":" +
                "[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":" + schema + "}]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\",\"parameters\":" +
                "[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":" + schema + "}]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("path parameter id"));
            Assert.That(raised.Message, Does.Contain(named));
        }

        [TestCase("{\"type\":\"string\",\"maxLength\":3}", "maxLength")]
        [TestCase("{\"type\":\"integer\"}", "integer")]
        public void A_query_parameter_schema_nothing_would_keep_is_refused(string schema, string named)
        {
            // The router asks only whether a query name is declared, so a bound on its value was a
            // bound the document stated and nothing held a request to.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a\":{\"parameters\":[{\"name\":\"limit\",\"in\":\"query\",\"schema\":" + schema + "}]," +
                "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("query parameter limit"));
            Assert.That(raised.Message, Does.Contain(named));
        }

        [TestCase("\"required\":true", "required")]
        [TestCase("\"explode\":false", "spelled Form, and")]
        [TestCase("\"style\":\"deepObject\"", "spelled DeepObject")]
        [TestCase("\"style\":\"spaceDelimited\"", "spelled SpaceDelimited")]
        [TestCase("\"allowReserved\":true", "reserved")]
        [TestCase("\"allowEmptyValue\":true", "empty")]
        public void A_query_parameter_declared_as_the_router_does_not_read_it_is_refused(string declared, string named)
        {
            // A parameter's own fields promise as much as its schema does, and only the schema was
            // read: a query parameter declared required loaded, and the router served a request
            // without it, as it serves a request spelled any other way.
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                Queried("{\"name\":\"limit\",\"in\":\"query\"," + declared + ",\"schema\":{\"type\":\"string\"}}"))));

            Assert.That(raised.Message, Does.Contain("query parameter limit"));
            Assert.That(raised.Message, Does.Contain(named));
        }

        [Test]
        public void A_query_parameter_declaring_what_OpenAPI_would_have_anyway_loads()
        {
            // The refusal is for a spelling other than the router's, not for the router's own
            // spelling written down.
            Assert.DoesNotThrow(() => SpecDocument.Parse(Document(Queried(
                "{\"name\":\"limit\",\"in\":\"query\",\"required\":false,\"style\":\"form\",\"explode\":true," +
                "\"allowReserved\":false,\"allowEmptyValue\":false,\"schema\":{\"type\":\"string\"}}"))));
        }

        [TestCase("\"style\":\"matrix\"", "spelled Matrix")]
        [TestCase("\"style\":\"label\"", "spelled Label")]
        [TestCase("\"explode\":true", "spelled Simple, exploded")]
        public void A_path_parameter_spelled_as_the_router_does_not_read_it_is_refused(string declared, string named)
        {
            // The router takes the segment as it arrives, so a document that declares `;id=` or a
            // leading dot in it describes a value nothing reads that way.
            var parameter = "[{\"name\":\"id\",\"in\":\"path\",\"required\":true," + declared +
                            ",\"schema\":{\"type\":\"string\"}}]";

            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a/{id}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\",\"parameters\":" + parameter +
                ",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\",\"parameters\":" + parameter +
                ",\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(raised.Message, Does.Contain("path parameter id"));
            Assert.That(raised.Message, Does.Contain(named));
        }

        [Test]
        public void A_cookie_parameter_stops_the_document_being_read()
        {
            // Nothing reads a cookie, so a cookie declared required, or with a pattern, was a
            // promise the document made and nothing kept. Declared on the path item and on the
            // operation alike, since every operation under a path item inherits its parameters.
            const string Cookie =
                "{\"name\":\"session\",\"in\":\"cookie\",\"required\":true,\"schema\":{\"type\":\"string\",\"pattern\":\"^x$\"}}";

            var onThePath = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(Queried(Cookie))));
            var onTheOperation = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\",\"parameters\":[" + Cookie + "]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\",\"parameters\":[" + Cookie + "]," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));

            Assert.That(onThePath.Message, Does.Contain("cookie parameter session"));
            Assert.That(onTheOperation.Message, Does.Contain("cookie parameter session"));
        }

        /// <summary>A get and its head under a path item declaring this parameter.</summary>
        private static string Queried(string parameter)
        {
            return "\"/a\":{\"parameters\":[" + parameter + "]," +
                   "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\"," +
                   "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                   "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\"," +
                   "\"responses\":{\"200\":{\"description\":\"o\"}}}}";
        }

        [Test]
        public void A_read_is_not_asked_to_declare_a_save_that_could_fail()
        {
            // The other side of it, because a rule that asked every operation would be a rule
            // about nothing. A read leaves the database as it found it, so there is no save to
            // report on.
            Assert.DoesNotThrow(() => SpecDocument.Parse(Document(
                "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}")));
        }

        [Test]
        public void The_operations_it_hands_back_cannot_be_emptied_by_a_reader()
        {
            // Read on every connection. `IReadOnlyList` only promises a caller will not write.
            var operations = SpecDocument.Embedded().Operations;
            var writable = operations as System.Collections.Generic.ICollection<SpecOperation>;

            Assert.That(writable, Is.Not.Null, "it is still castable; what matters is what that buys");
            Assert.Throws<NotSupportedException>(() => writable.Clear());
        }

        [Test]
        public void The_query_names_it_hands_back_cannot_be_added_to_either()
        {
            // The router refuses a query for any name outside these, and they too are read on every
            // connection. When they were handed out as a set, a name added to it by anything
            // holding the document was a name every later request could send.
            var operation = SpecDocument.Embedded().Operations[0];
            var writable = operation.Query as System.Collections.Generic.ICollection<string>;

            Assert.That(operation.Query, Is.Not.InstanceOf<System.Collections.Generic.ISet<string>>());
            Assert.That(writable, Is.Not.Null, "it is still castable; what matters is what that buys");
            Assert.Throws<NotSupportedException>(() => writable.Add("limit"));
            Assert.That(operation.DeclaresQuery("limit"), Is.False);
        }

        [Test]
        public void An_operation_declaring_If_Match_takes_a_condition()
        {
            var document = SpecDocument.Parse(Document(Conditional("\"412\":{\"description\":\"o\"},")));

            Assert.That(document.Operations.All(o => o.TakesIfMatch), Is.True);
        }

        [TestCase("\"required\":true,\"schema\":{\"type\":\"string\"}", "required")]
        [TestCase("\"style\":\"form\",\"schema\":{\"type\":\"string\"}", "spelled Form")]
        [TestCase("\"explode\":true,\"schema\":{\"type\":\"string\"}", "spelled Simple, exploded")]
        [TestCase("\"schema\":{\"type\":\"integer\"}", "schema")]
        [TestCase("\"schema\":{\"type\":\"string\",\"maxLength\":10}", "schema")]
        public void If_Match_declared_as_something_the_router_does_not_do_stops_the_document_being_read(
            string declared, string named)
        {
            // Required would promise that a request without one is refused, while the router
            // serves it unconditionally; a spelling would promise a grammar nobody reads, and a
            // schema a check nothing makes.
            var parameter = "\"parameters\":[{\"name\":\"If-Match\",\"in\":\"header\"," + declared + "}],";

            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(Document(
                TakingIfMatch(parameter, "\"412\":{\"description\":\"o\"},"))));

            Assert.That(raised.Message, Does.Contain(SpecDocument.IfMatchHeader).And.Contain(named));
        }

        [TestCaseSource(nameof(Refusals))]
        public void A_document_this_cannot_route_is_refused_with_its_reason(string document, string[] named)
        {
            var raised = Assert.Throws<InvalidOperationException>(() => SpecDocument.Parse(document));

            foreach (var part in named)
            {
                Assert.That(raised.Message, Does.Contain(part));
            }
        }

        /// <summary>
        /// Every document refused for what a single fragment of it declares, each case named for
        /// what it refuses and holding the words its refusal has to carry.
        /// </summary>
        private static IEnumerable<TestCaseData> Refusals()
        {
            // The one refusal that makes authorization something a route cannot be added without.
            // A missing verb read as `none` would be a route nothing governs, arrived at by
            // forgetting rather than by deciding.
            yield return Refusal(
                "An_operation_that_declares_no_verb_stops_the_document_being_read",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "x-kpg-verb", "readA");

            // Including a spelling of one that exists, because a document is a file people edit.
            yield return Refusal(
                "A_verb_nobody_recognizes_stops_it_too",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"Read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "recognizes");

            // Nothing reads an extension there, well spelled or not, so the switch an author put on
            // the path for every operation under it would have been read as absent on each of them.
            yield return Refusal(
                "An_extension_of_ours_on_a_path_stops_the_document_being_read_too",
                Document(
                    "\"/a\":{\"x-kpg-attachments\":true," +
                    "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "x-kpg-attachments", "/a");

            // The same helper reads both, and this one fails closed when it is misread: a route
            // meant to be public becomes one nobody can reach. Refused all the same, because a
            // document nobody can read the same way twice is not a routing table.
            yield return Refusal(
                "An_unauthenticated_switch_that_is_not_a_boolean_stops_it_too",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"none\"," +
                    "\"x-kpg-unauthenticated\":\"yes\"," +
                    "\"requestBody\":{\"required\":true,\"content\":{\"application/json\":{" +
                    "\"schema\":{\"type\":\"object\",\"additionalProperties\":false," +
                    "\"properties\":{\"a\":{\"type\":\"string\"}}}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"}}}}"),
                "x-kpg-unauthenticated");

            // The switch declares how far a rule reaches, not what an operation does, and nobody
            // could work out the verb for an operation that named it.
            yield return Refusal(
                "The_attachment_switch_cannot_be_declared_as_a_verb",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"attachments\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "x-kpg-attachments");

            yield return Refusal(
                "An_operation_that_touches_no_data_cannot_reach_into_an_entry",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\"," +
                    "\"x-kpg-attachments\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "touches no data");

            // A grant is resolved from an admission record, and a caller with no certificate has
            // none, so the document would declare a route open that nobody it opens to could use.
            yield return Refusal(
                "An_operation_needing_no_certificate_cannot_be_governed_by_a_grant",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"listA\",\"x-kpg-verb\":\"list\"," +
                    "\"x-kpg-unauthenticated\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"list\"," +
                    "\"x-kpg-unauthenticated\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "x-kpg-unauthenticated", "can be granted");

            // `any` is answered from the profiles an admission record carries, so the document
            // would be opening a route to callers it could only ever answer `404`.
            yield return Refusal(
                "Asking_about_every_verb_needs_a_certificate_as_much_as_any_verb_does",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"getA\",\"x-kpg-verb\":\"any\"," +
                    "\"x-kpg-unauthenticated\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"any\"," +
                    "\"x-kpg-unauthenticated\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "x-kpg-unauthenticated", "any");

            // The answer carries both switches for every profile, so declaring one beside it would
            // be a second answer to a question the first one settles, and one nothing reads.
            yield return Refusal(
                "Asking_about_every_verb_answers_for_the_attachment_switch_already",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"getA\",\"x-kpg-verb\":\"any\"," +
                    "\"x-kpg-attachments\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"any\"," +
                    "\"x-kpg-attachments\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "x-kpg-attachments", "both switches");

            yield return Refusal(
                "An_operation_with_no_name_cannot_be_bound_to_and_is_refused",
                Document(
                    "\"/a\":{\"get\":{\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "operationId");

            // One of them would be unreachable, and which one would depend on the order the
            // document happened to be written in.
            yield return Refusal(
                "Two_operations_with_one_name_are_refused",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"same\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}},\"head\":{\"operationId\":\"headSame\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}}," +
                    "\"/b\":{\"get\":{\"operationId\":\"same\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}},\"head\":{\"operationId\":\"headSame\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "twice");

            // Not left to whoever remembers. A get with no head is a route this server
            // answers 405 on for a method RFC 9110 section 9.1 expects of it.
            yield return Refusal(
                "A_get_with_no_head_stops_the_plugin_loading",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "no head");

            // The two share a handler, so they cannot disagree about whether something is
            // there. They are two declarations even so, and authorization reads what each one
            // declares. A head carrying a different verb would answer that question to a
            // caller its own get would have refused.
            yield return Refusal(
                "A_head_governed_differently_from_its_own_get_stops_it_too",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "governed differently");

            // The worst of the family, because it does not merely answer differently: the
            // pair shares one handler, so a head nobody has to be admitted for is the get's
            // own handler run for a stranger. It makes the path public as well, since a path
            // is public if any operation on it is. Governed by nothing, because a head needing
            // no certificate and governed by a grant is refused before the pair is looked at.
            yield return Refusal(
                "A_head_needing_no_certificate_beside_a_get_that_does_stops_it_as_well",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"none\",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"none\",\"x-kpg-unauthenticated\":true,\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "needing a certificate");

            // Not a way in, because a body a caller cannot send is a body the check refuses.
            // A head that answers nothing to anybody is still worth failing to load over.
            yield return Refusal(
                "A_head_carrying_a_body_its_own_get_does_not_stops_it_too",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\",\"requestBody\":{\"required\":true,\"content\":{\"application/json\":{\"schema\":{\"type\":\"object\",\"additionalProperties\":false,\"properties\":{\"a\":{\"type\":\"string\"}}}}}},\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"}}}}"),
                "carrying a body");

            // Both carrying a body was all that was asked, so a pair could hold the one body to
            // two schemas and be two requests after all.
            const string Taken =
                "\"requestBody\":{\"required\":true,\"content\":{\"application/json\":{\"schema\":" +
                "{\"type\":\"object\",\"additionalProperties\":false,\"properties\":{\"a\":{\"type\":\"string\",\"maxLength\":";

            yield return Refusal(
                "A_head_taking_another_body_than_its_own_get_stops_it_as_well",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," + Taken + "4}}}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," + Taken + "64}}}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"}}}}"),
                "disagree about the body");

            // The same argument one switch along. A head that did not reach the attachment
            // its get reaches would be answered for by the entry alone, so a caller holding
            // read and not `A` would learn whether the attachment is there.
            yield return Refusal(
                "A_head_scoped_differently_from_its_own_get_stops_it_as_well",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"x-kpg-attachments\":true," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "scoped differently");

            // The difference between a subset and a gap. A schema nobody implemented would be a
            // body nobody checks, so the plugin does not load rather than serving one.
            yield return Refusal(
                "A_body_this_cannot_check_stops_the_document_being_read_at_all",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"update\",\"requestBody\":{\"required\":true," +
                    "\"content\":{\"application/json\":{\"schema\":{\"type\":\"object\"," +
                    "\"additionalProperties\":false,\"properties\":{\"n\":{\"type\":\"integer\"}}}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "cannot check", "integer");

            yield return Refusal(
                "A_body_that_is_not_json_is_refused",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"update\",\"requestBody\":{\"required\":true," +
                    "\"content\":{\"text/plain\":{\"schema\":{\"type\":\"string\"}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "application/json");

            // The router answers 415 to every type but `application/json`, whatever an operation
            // declares, so the document was offering a body the router turned away, and that
            // body's schema never reached the check either.
            yield return Refusal(
                "A_body_offered_under_a_second_media_type_is_refused_as_well",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"none\",\"requestBody\":{\"required\":true," +
                    "\"content\":{\"application/json\":{\"schema\":{\"type\":\"object\",\"additionalProperties\":false," +
                    "\"properties\":{\"a\":{\"type\":\"string\"}}}}," +
                    "\"text/plain\":{\"schema\":{\"type\":\"string\"}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"},\"415\":{\"description\":\"m\"}}}}"),
                "text/plain", "writeA");

            yield return Refusal(
                "A_document_with_no_operations_is_not_a_routing_table",
                "{\"openapi\":\"3.0.3\",\"info\":{\"title\":\"t\",\"version\":\"1\"},\"paths\":{}}",
                "no operations");

            yield return Refusal(
                "Something_that_is_not_a_document_is_refused_rather_than_read_as_an_empty_one",
                "not a document");

            // Swagger 2.0 reads without complaint and means something else by half of this, and
            // the reader up-converts enough of it that the difference is invisible from here.
            yield return Refusal(
                "A_document_that_is_not_openapi_three_is_refused",
                "{\"swagger\":\"2.0\",\"info\":{\"title\":\"t\",\"version\":\"1\"}," +
                "\"paths\":{\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                "\"head\":{\"operationId\":\"headReadA\",\"x-kpg-verb\":\"read\"," +
                "\"responses\":{\"200\":{\"description\":\"o\"}}}}}}",
                "not OpenAPI 3");

            // The same argument the duplicate operationId refusal makes: one of them would be
            // unreachable, and which one would depend on the order the document is in.
            yield return Refusal(
                "Two_paths_that_could_match_one_request_are_refused",
                Document(
                    "\"/a/{id}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"parameters\":[{\"name\":\"id\",\"in\":\"path\",\"required\":true,\"schema\":{\"type\":\"string\"}}]," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}," +
                    "\"/a/search\":{\"get\":{\"operationId\":\"searchA\",\"x-kpg-verb\":\"list\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "unreachable");

            // A HEAD is its GET with the content left off, so the two take one query. A name the
            // get declares and the head does not is a target the router serves at the one and
            // refuses as undeclared at the other. The head would then report that nothing is there,
            // where the get answers with the entries.
            yield return Refusal(
                "A_head_taking_other_query_parameters_than_its_own_get_stops_it_too",
                Document(
                    "\"/a\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                    "\"parameters\":[{\"name\":\"limit\",\"in\":\"query\"," +
                    "\"schema\":{\"type\":\"string\"}}]," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "disagree about the query parameters");

            // A client is generated from the document, so a segment the document does not declare
            // as a value makes a route it does not describe.
            yield return Refusal(
                "A_captured_name_the_operation_never_declares_is_refused",
                Document(
                    "\"/a/{id}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "declares no path parameter");

            // This wire has no optional bodies. Silence would leave the schema's own `required`
            // enforcing nothing, which is the only default here that would point at allow.
            yield return Refusal(
                "A_body_that_is_declared_and_not_required_is_refused",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"create\"," +
                    "\"requestBody\":{\"content\":{\"application/json\":{" +
                    "\"schema\":{\"type\":\"object\",\"additionalProperties\":false," +
                    "\"properties\":{\"a\":{\"type\":\"string\"}}}}}}," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "does not require it");

            // Every operation that changes the database answers `500 not saved` for a change that
            // was made and did not reach the disk, and none of them declared it. A client generated
            // from a document that leaves it out meets the one outcome it must not retry as an
            // unknown status.
            yield return Refusal(
                "An_operation_that_changes_the_database_and_declares_no_500_is_refused",
                Document(
                    "\"/a/{id}\":{\"delete\":{\"operationId\":\"stripA\",\"x-kpg-verb\":\"strip\"," +
                    "\"parameters\":[{\"name\":\"id\",\"in\":\"path\",\"required\":true," +
                    "\"schema\":{\"type\":\"string\"}}]," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "500", "stripA");

            // The router answers 415 from the one media type this API declares, so a document in
            // which an operation takes a body and does not declare that answer has stopped being
            // the whole account of what the API answers. It went undeclared everywhere until this
            // ran, which is how the status came to have no reason phrase either.
            yield return Refusal(
                "A_body_declared_without_the_refusal_a_wrong_media_type_gets_is_refused",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"create\"," +
                    "\"requestBody\":{\"required\":true,\"content\":{\"application/json\":{" +
                    "\"schema\":{\"type\":\"object\",\"additionalProperties\":false," +
                    "\"properties\":{\"a\":{\"type\":\"string\"}}}}}}," +
                    "\"responses\":{\"201\":{\"description\":\"o\"}}}}"),
                "415", "writeA");

            // The fail-open half of the startup assertion: an unsupported schema stops the plugin
            // loading, and no schema at all used to disable checking silently.
            yield return Refusal(
                "A_method_that_carries_a_body_and_declares_none_is_refused",
                Document(
                    "\"/a\":{\"post\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"create\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "declares no requestBody");

            yield return Refusal(
                "A_PUT_that_declares_no_body_is_refused",
                Document(
                    "\"/a\":{\"put\":{\"operationId\":\"writeA\",\"x-kpg-verb\":\"update\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "declares no requestBody");

            // One exception type carrying one account of what is wrong with the document.
            yield return Refusal(
                "A_path_template_that_will_not_parse_is_refused_like_everything_else",
                Document(
                    "\"/a/{}\":{\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," +
                    "\"responses\":{\"200\":{\"description\":\"o\"}}}}"));

            // A client generated from the document would have no way to know what its own
            // condition does when it does not hold.
            yield return Refusal(
                "If_Match_without_the_answer_to_it_stops_the_document_being_read",
                Document(Conditional(string.Empty)),
                "412");

            // `If-Match` is the one header a request is read for, so any other declared is a
            // parameter the document promises and nothing checks.
            yield return Refusal(
                "A_header_parameter_nothing_reads_stops_the_document_being_read",
                Document(
                    "\"/a\":{\"parameters\":[{\"name\":\"X-Invented\",\"in\":\"header\",\"schema\":{\"type\":\"string\"}}]," +
                    "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                "X-Invented");

            yield return Refusal(
                "A_head_that_ignores_the_condition_its_get_honors_stops_it_too",
                Document(
                    "\"/a\":{" +
                    "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," + IfMatch +
                    "\"responses\":{\"200\":{\"description\":\"o\"},\"412\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}}"),
                SpecDocument.IfMatchHeader);

            // The same disagreement in the other direction: the get would serve what the head
            // reports as changed.
            yield return Refusal(
                "A_head_that_honors_a_condition_its_get_ignores_stops_it_as_well",
                Document(
                    "\"/a\":{" +
                    "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\",\"responses\":{\"200\":{\"description\":\"o\"}}}," +
                    "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," + IfMatch +
                    "\"responses\":{\"200\":{\"description\":\"o\"},\"412\":{\"description\":\"o\"}}}}"),
                SpecDocument.IfMatchHeader);
        }

        private static TestCaseData Refusal(string name, string document, params string[] named)
        {
            return new TestCaseData(document, named).SetName(name);
        }

        private const string IfMatch =
            "\"parameters\":[{\"name\":\"If-Match\",\"in\":\"header\",\"schema\":{\"type\":\"string\"}}],";

        /// <summary>A get and its head, both declaring `If-Match` and answering with these.</summary>
        private static string Conditional(string precondition)
        {
            return TakingIfMatch(IfMatch, precondition);
        }

        private static string TakingIfMatch(string parameter, string precondition)
        {
            return "\"/a\":{" +
                   "\"get\":{\"operationId\":\"readA\",\"x-kpg-verb\":\"read\"," + parameter +
                   "\"responses\":{" + precondition + "\"200\":{\"description\":\"o\"}}}," +
                   "\"head\":{\"operationId\":\"headA\",\"x-kpg-verb\":\"read\"," + parameter +
                   "\"responses\":{" + precondition + "\"200\":{\"description\":\"o\"}}}}";
        }

        private static string Document(string paths)
        {
            return Head + paths + "}}";
        }
    }
}
