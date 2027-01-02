using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using KeePassGate.Vault;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Every text a client can have the database keep, sent through the real router: each is held
    /// to what KeePass would leave as it stands, on every operation that takes it.
    /// </summary>
    /// <remarks>
    /// **Held to the document**, so that a string added to an operation that creates or updates
    /// has to be put into one of the two lists here, and into this check with it, before the
    /// fixture passes again. `PlaceholdersTests` and `WrittenTextTests` cover the check's answer
    /// for a text on its own; this fixture covers whether the handlers ask it of every string.
    /// </remarks>
    [TestFixture]
    public sealed class EveryWrittenTextTests
    {
        /// <summary>A text refused wherever it is sent, for the character KeePass types as Delete.</summary>
        private const string Unfit = "an invented \u007F";

        /// <summary>A text refused wherever it is sent, for the variable KeePass would replace.</summary>
        private const string Placeholder = "an invented %INVENTED_TOKEN%";

        /// <summary>
        /// The kind of text a string is once it is stored, which decides what it may hold.
        /// </summary>
        public enum Kind
        {
            Line,
            Lines,

            /// <summary>The name of a field or an attachment, which is held to more than this.</summary>
            Name,
        }

        /// <summary>One string of one operation, and a request that carries a text in it alone.</summary>
        public sealed class Slot
        {
            private readonly string _name;

            public Slot(string member, Kind kind, string method, string path, Func<string, string> body)
            {
                _name = member;
                Kind = kind;
                Method = method;
                Path = path;
                Body = body;
            }

            public Kind Kind { get; private set; }

            public string Method { get; private set; }

            public string Path { get; private set; }

            public Func<string, string> Body { get; private set; }

            public override string ToString()
            {
                return _name;
            }
        }

        /// <summary>The picture a name of an icon is stored with.</summary>
        private static readonly string Picture = Convert.ToBase64String(Pictures.Png(System.Drawing.Color.Teal));

        /// <summary>The strings the database keeps as text, by their operation and member.</summary>
        private static readonly Slot[] Texts =
        {
            new Slot("createGroup Name", Kind.Line, "POST", "/groups/GROUP/groups", text => Bodies.Of(("Name", text))),
            new Slot("createGroup Notes", Kind.Lines, "POST", "/groups/GROUP/groups", text => Bodies.Of(("Name", "Invented"), ("Notes", text))),
            new Slot("updateGroup Name", Kind.Line, "PUT", "/groups/GROUP", text => Bodies.Of(("Name", text))),
            new Slot("updateGroup Notes", Kind.Lines, "PUT", "/groups/GROUP", text => Bodies.Of(("Notes", text))),
            new Slot("createEntry Title", Kind.Line, "POST", "/groups/GROUP/entries", text => Bodies.Of(("Title", text))),
            new Slot("createEntry UserName", Kind.Line, "POST", "/groups/GROUP/entries", text => Bodies.Of(("UserName", text))),
            new Slot("createEntry Password", Kind.Line, "POST", "/groups/GROUP/entries", text => Bodies.Of(("Password", text))),
            new Slot("createEntry URL", Kind.Line, "POST", "/groups/GROUP/entries", text => Bodies.Of(("URL", text))),
            new Slot("createEntry Notes", Kind.Lines, "POST", "/groups/GROUP/entries", text => Bodies.Of(("Notes", text))),
            new Slot("createEntry iconName", Kind.Line, "POST", "/groups/GROUP/entries",
                text => Bodies.Of(("iconName", text), ("iconPicture", Picture))),
            new Slot("updateEntry iconName", Kind.Line, "PUT", "/entries/ENTRY",
                text => Bodies.Of(("iconName", text), ("iconPicture", Picture))),
            new Slot("createEntry fields", Kind.Name, "POST", "/groups/GROUP/entries",
                text => Bodies.Of(("fields", Bodies.Map((text, new[] { ("value", "invented") }))))),
            new Slot("createEntry fields value", Kind.Lines, "POST", "/groups/GROUP/entries",
                text => Bodies.Of(("fields", Bodies.Map(("Port", new[] { ("value", text) }))))),
            new Slot("updateEntry Title", Kind.Line, "PUT", "/entries/ENTRY", text => Bodies.Of(("Title", text))),
            new Slot("updateEntry UserName", Kind.Line, "PUT", "/entries/ENTRY", text => Bodies.Of(("UserName", text))),
            new Slot("updateEntry Password", Kind.Line, "PUT", "/entries/ENTRY", text => Bodies.Of(("Password", text))),
            new Slot("updateEntry URL", Kind.Line, "PUT", "/entries/ENTRY", text => Bodies.Of(("URL", text))),
            new Slot("updateEntry Notes", Kind.Lines, "PUT", "/entries/ENTRY", text => Bodies.Of(("Notes", text))),
            new Slot("createField name", Kind.Name, "POST", "/entries/ENTRY/fields", text => Bodies.Of(("name", text), ("value", "invented"))),
            new Slot("createField value", Kind.Lines, "POST", "/entries/ENTRY/fields", text => Bodies.Of(("name", "Port"), ("value", text))),
            new Slot("updateField value", Kind.Lines, "PUT", "/entries/ENTRY/fields/Environment", text => Bodies.Of(("value", text))),
            new Slot("createAttachment name", Kind.Name, "POST", "/entries/ENTRY/attachments",
                text => Bodies.Of(("name", text), ("content", "aW52ZW50ZWQ="))),
        };

        /// <summary>
        /// The strings of the same operations that the database keeps as no text: words the handler
        /// reads, the bytes of an attachment and of an icon, and the key an identifier is derived
        /// from.
        /// </summary>
        private static readonly string[] Others =
        {
            "createEntry expires", "createEntry createKey", "createEntry fields protected", "updateEntry expires",
            "createField protected", "createAttachment content", "updateAttachment content",
            "createEntry icon", "createEntry iconPicture", "updateEntry icon", "updateEntry iconPicture",
        };

        private TestAuthority _authority;

        [OneTimeSetUp]
        public void MintTheAuthority()
        {
            _authority = TestAuthority.New();
        }

        [OneTimeTearDown]
        public void LetTheAuthorityGo()
        {
            _authority.Dispose();
        }

        private FakeVault _vault;
        private RecordingGateLog _log;
        private SpecRouter _router;
        private string _group;
        private string _entry;

        [SetUp]
        public void SetUp()
        {
            _vault = new FakeVault();
            _log = new RecordingGateLog();
            _group = _vault.Add(_vault.RootAlias, "Fictitious");
            _entry = _vault.AddEntry(_group, "an invented service");
            foreach (var field in new[] { "UserName", "Password", "URL", "Notes", "Environment" })
            {
                _vault.Plant(_entry, field, "invented");
            }

            _vault.Granting(_vault.RootAlias, Rules.Granting(("agent", "CRUSDLAP")));
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance));
        }

        [Test]
        public void Every_string_of_an_operation_that_writes_is_in_one_of_the_two_lists()
        {
            var declared = SpecDocument.Embedded().Operations
                .Where(operation => operation.Body != null && (operation.Verb == AclVerb.Create || operation.Verb == AclVerb.Update))
                .SelectMany(operation => operation.Body.Properties.SelectMany(member =>
                    member.Value.Type == "object"
                        ? new[] { member.Key }.Concat(member.Value.AdditionalProperties.Properties.Keys.Select(inner => member.Key + " " + inner))
                        : new[] { member.Key })
                    .Select(member => operation.OperationId + " " + member))
                .ToList();

            Assert.That(Texts.Select(slot => slot.ToString()).Concat(Others), Is.EquivalentTo(declared));
        }

        [TestCaseSource(nameof(Texts))]
        public void A_placeholder_is_refused_in_every_text(Slot slot)
        {
            Holds(slot, Placeholder, "placeholder");
        }

        [Test]
        public void A_placeholder_another_plugin_brings_is_refused_while_it_is_announced()
        {
            _vault.AnnouncedPlaceholders = new[] { "{INVENTED}" };
            Assert.That(Send(Texts[0], "an {invented}").Json, Is.EqualTo(Error("placeholder")));

            _vault.AnnouncedPlaceholders = Array.Empty<string>();
            Assert.That(Send(Texts[0], "an {invented}").Status, Is.EqualTo(VaultHandlers.Created));
        }

        [TestCase(Placeholder, "placeholder")]
        [TestCase(Unfit, "control character")]
        public void A_text_that_is_refused_is_a_warning_in_the_log_and_not_quoted_there(string text, string word)
        {
            // The audit has the request as `permitted`, so this line is all that shows a program
            // that keeps trying.
            Holds(Texts[0], text, word);

            Assert.That(_log.Entries, Has.Count.EqualTo(1));
            Assert.That(_log.Warnings.Single().Line, Does.EndWith("a change was refused: a text in it holds a " + word));
        }

        [TestCaseSource(nameof(Texts))]
        public void The_characters_of_a_text_are_held_to_what_it_is(Slot slot)
        {
            // The names of fields and attachments are `malformed` for what no route could name
            // again.
            var several = slot.Kind == Kind.Lines;
            var unnameable = slot.Kind == Kind.Name ? "malformed" : "control character";

            foreach (var text in new[] { "first\nsecond", "first\rsecond", "first\tsecond", "first\u202Esecond", "first\u2066second" })
            {
                Holds(slot, text, several ? null : unnameable);
            }

            foreach (var text in new[] { "first\u007Fsecond", "first\u0085second", "first\u009Bsecond" })
            {
                Holds(slot, text, unnameable);
            }

            foreach (var text in new[] { "first\u2028second", "first\u2029second" })
            {
                Holds(slot, text, several ? null : "control character");
            }

            Holds(slot, "first\uF0B7second", "control character");
        }

        [TestCase("Title")]
        [TestCase("UserName")]
        [TestCase("Password")]
        [TestCase("URL")]
        public void The_routes_about_one_field_hold_a_field_every_entry_has_to_its_one_line(string field)
        {
            // The same string `updateEntry` writes, by the name in the path or in the body rather
            // than by a member of its own, so what it is held to cannot depend on the route.
            foreach (var body in new[] { "first\nsecond", "first\tsecond", "first\u007Fsecond" })
            {
                var updated = Send("PUT", "/entries/" + _entry + "/fields/" + field, Bodies.Of(("value", body)));
                var made = Send("POST", "/entries/" + _entry + "/fields", Bodies.Of(("name", field), ("value", body)));
                var with = Send("POST", "/groups/" + _group + "/entries",
                                Bodies.Of(("fields", Bodies.Map((field, new[] { ("value", body) })))));

                foreach (var answer in new[] { updated, made, with })
                {
                    Assert.That(answer.Status, Is.EqualTo(400), answer.Json);
                    Assert.That(answer.Json, Is.EqualTo(Error("control character")));
                }
            }

            Assert.That(Send("PUT", "/entries/" + _entry + "/fields/" + field, Bodies.Of(("value", "one line"))).Status, Is.EqualTo(200));
            Assert.That(Send("PUT", "/entries/" + _entry + "/fields/Notes", Bodies.Of(("value", "first\nsecond"))).Status, Is.EqualTo(200),
                "and the notes are text over several lines on this route too");
        }

        [Test]
        public void A_caller_the_rules_do_not_let_write_is_told_nothing_about_its_text()
        {
            _vault.Granting(_vault.RootAlias, Rules.Granting(("agent", "RL")));

            foreach (var slot in Texts)
            {
                var ordinary = Send(slot, "ordinary");
                Assert.That(ordinary.Status, Is.EqualTo(404), slot + " " + ordinary.Json);

                foreach (var text in new[] { Unfit, Placeholder })
                {
                    Assert.That(Send(slot, text).Json, Is.EqualTo(ordinary.Json), slot.ToString());
                }
            }
        }

        [Test]
        public void A_value_the_entry_holds_already_is_refused_whether_or_not_the_caller_may_read_it()
        {
            // The answer is made of the text alone. An exception for a value that is there would
            // tell a client that may write a value and not read it whether its guess was right.
            _vault.Plant(_entry, "Environment", Unfit);

            foreach (var mask in new[] { "RU", "U" })
            {
                _vault.Granting(_vault.RootAlias, Rules.Granting(("agent", mask)));

                var same = Send("PUT", "/entries/" + _entry + "/fields/Environment", Bodies.Of(("value", Unfit)));
                var other = Send("PUT", "/entries/" + _entry + "/fields/Environment", Bodies.Of(("value", "another " + Unfit)));

                Assert.That(same.Status, Is.EqualTo(400), mask);
                Assert.That(same.Json, Is.EqualTo(other.Json), mask);
            }
        }

        [Test]
        public void An_update_that_leaves_such_a_value_out_is_served()
        {
            // The operator's own reference in a field, and a program changing the field beside it.
            const string Address = "https://{S:Environment}.service.invalid/";
            _vault.Plant(_entry, "URL", Address);

            var answer = Send("PUT", "/entries/" + _entry, Bodies.Of(("Password", "a new invented password")));

            Assert.That(answer.Status, Is.EqualTo(200), answer.Json);
            Assert.That(_vault.Field(_entry, "URL"), Is.EqualTo(Address));
        }

        /// <summary>
        /// Sends the text and holds the answer to this refusal, which changes nothing, or to being
        /// served for null.
        /// </summary>
        private void Holds(Slot slot, string text, string refusal)
        {
            // A name taken by the text before would be a conflict, which is not asked about here.
            SetUp();
            var before = Kept();

            var answer = Send(slot, text);

            if (refusal == null)
            {
                Assert.That(answer.Status, Is.EqualTo(slot.Method == "POST" ? VaultHandlers.Created : 200), answer.Json);
            }
            else
            {
                Assert.That(answer.Status, Is.EqualTo(400), answer.Json);
                Assert.That(answer.Json, Is.EqualTo(Error(refusal)), string.Concat(text.Select(Escaped)));
                Assert.That(Kept(), Is.EqualTo(before));
            }
        }

        /// <summary>A character as a failure can show it.</summary>
        private static string Escaped(char character)
        {
            return character >= ' ' && character <= '~'
                ? character.ToString()
                : "\\u" + ((int)character).ToString("X4", CultureInfo.InvariantCulture);
        }

        private static string Error(string word)
        {
            return HttpResponse.ErrorBody(word);
        }

        /// <summary>
        /// Everything a write could have changed: the group, how much it holds, and the entry's
        /// strings and attachments.
        /// </summary>
        private string Kept()
        {
            var group = _vault.Group(_group);
            var entry = _vault.Whole(_entry);
            var held = new[] { _vault.Subgroups(_group).Count, _vault.Entries(_group).Count, entry.Attachments.Count };

            return string.Join(
                "\n",
                new[] { group.Name, group.Notes, string.Join(" ", held) }
                    .Concat(entry.Fields.Select(field => field.Name + "=" + _vault.Field(_entry, field.Name))));
        }

        private Answer Send(Slot slot, string text)
        {
            return Send(slot.Method, slot.Path.Replace("GROUP", _group).Replace("ENTRY", _entry), slot.Body(text));
        }

        private Answer Send(string method, string path, string body)
        {
            var head = new HttpRequestHead(
                method,
                path,
                new Dictionary<string, string>(),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                Bodies.LengthOf(body));
            var context = new GateContext(head, body, Paired());
            new ServedDatabase(_vault, null, _log).PutOn(context);

            _router.Handle(context);

            return new Answer(context.Status, context.Document());
        }

        private ClientIdentity Paired()
        {
            using (var certificate = _authority.IssueClientToRead("agent-fictitious"))
            {
                return ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), new[] { "agent" });
            }
        }

        private sealed class Answer
        {
            public Answer(int status, string json)
            {
                Status = status;
                Json = json ?? string.Empty;
            }

            public int Status { get; private set; }

            public string Json { get; private set; }
        }
    }
}
