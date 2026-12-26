using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using KeePass.Util.Spr;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Transport;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    // A piece of a placeholder of KeePass's own.
    // cspell:ignore NEWPASS

    /// <summary>
    /// What a client may have the database keep as text, sent through the real router to the real
    /// vault: KeePass leaves alone what is stored.
    /// </summary>
    /// <remarks>
    /// Each writing route is held to the check in the unit tier, `EveryWrittenTextTests`, and the
    /// check to KeePass in `PlaceholdersAgainstKeePassTests`. This is the two together.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class WrittenTextInRealDatabaseTests
    {
        /// <summary>
        /// A key KeePass cannot tell from `Password`: a soft hyphen weighs nothing in the
        /// comparison its dictionaries look a name up by.
        /// </summary>
        private const string PasswordAlias = "Pass\u00ADword";

        private TemporaryDatabase _database;
        private PwGroup _group;
        private PwEntry _entry;
        private SpecRouter _router;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _group = new PwGroup(true, true, "Fictitious", PwIcon.Folder);
            _database.RootGroup.AddGroup(_group, true);
            _entry = new PwEntry(true, true);
            foreach (var field in PwDefs.GetStandardFields())
            {
                _entry.Strings.Set(field, new ProtectedString(field == PwDefs.PasswordField, "invented"));
            }

            _group.AddEntry(_entry, true);
            DatabaseRules.Rule(_database.Database, _group, ("agent", "CRUSDLAP"));
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance));
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_text_that_is_stored_outlives_the_file_and_KeePass_makes_nothing_else_of_it()
        {
            // Pieces of placeholders, and a certificate over several lines, by each route that
            // writes a text. `PlaceholdersAgainstKeePassTests` has every way KeePass evaluates a
            // text.
            const string Line = "p{NEWPASS}w{USERNAME %d 50% ]TITLE}{";
            const string Lines = "-----BEGIN CERTIFICATE-----\n\t{\"S\": \"x\"}\n-----END CERTIFICATE-----\n";

            Served(201, "POST", "/groups/" + Uuid(_group) + "/groups", Bodies.Of(("Name", Line), ("Notes", Lines)));
            Served(200, "PUT", "/groups/" + Uuid(_group), Bodies.Of(("Name", Line), ("Notes", Lines)));
            Served(201, "POST", "/groups/" + Uuid(_group) + "/entries", Bodies.Of(
                ("Title", Line), ("UserName", Line), ("Password", Line), ("URL", Line), ("Notes", Lines),
                ("fields", Bodies.Map(("Key", new[] { ("value", Lines), ("protected", "true") })))));
            Served(200, "PUT", "/entries/" + Uuid(_entry), Bodies.Of(
                ("Title", Line), ("UserName", Line), ("Password", Line), ("URL", Line), ("Notes", Lines)));
            Served(201, "POST", "/entries/" + Uuid(_entry) + "/fields", Bodies.Of(("name", "Key"), ("value", "first")));
            Served(200, "PUT", "/entries/" + Uuid(_entry) + "/fields/Key", Bodies.Of(("value", Lines)));
            Served(201, "POST", "/entries/" + Uuid(_entry) + "/attachments", Bodies.Of(("name", Line), ("content", "aW52ZW50ZWQ=")));

            _database.SaveCloseAndReopen();
            var group = _database.RootGroup.Groups.Single(child => child.Name == Line);
            Assert.That(group.Entries.UCount, Is.EqualTo(2));
            Assert.That(new[] { group.Name, group.Groups.Single().Name }, Is.All.EqualTo(Line));
            Assert.That(new[] { group.Notes, group.Groups.Single().Notes }, Is.All.EqualTo(Lines));

            foreach (var entry in group.Entries)
            {
                foreach (var field in entry.Strings)
                {
                    var stored = field.Value.ReadString();
                    Assert.That(stored, Is.EqualTo(field.Key == PwDefs.NotesField || field.Key == "Key" ? Lines : Line), field.Key);
                    Assert.That(
                        SprEngine.Compile(stored, new SprContext(entry, _database.Database, SprCompileFlags.All)),
                        Is.EqualTo(stored),
                        field.Key);
                }

                Assert.That(entry.Strings.ReadSafe(PwDefs.PasswordField), Is.EqualTo(Line), "and nothing made a new password");
            }
        }

        [Test]
        public void A_key_KeePass_reads_the_password_out_of_is_held_to_the_password_s_one_line()
        {
            // A file another program wrote can key the password this way. Written over several
            // lines under that key, it would be typed as the password, line breaks as Enter.
            _entry.Strings.Remove(PwDefs.PasswordField);
            _entry.Strings.Set(PasswordAlias, new ProtectedString(true, "invented"));
            Assert.That(_entry.Strings.ReadSafe(PwDefs.PasswordField), Is.EqualTo("invented"), "KeePass reads the password out of it");

            var path = "/entries/" + Uuid(_entry) + "/fields/" + Uri.EscapeDataString(PasswordAlias);
            var refused = Send("PUT", path, Bodies.Of(("value", "first\nsecond")));

            Assert.That(refused.Status, Is.EqualTo(400));
            Assert.That(refused.Json, Is.EqualTo(HttpResponse.ErrorBody(WrittenText.ControlCharacterError)));
            Served(200, "PUT", path, Bodies.Of(("value", "one line")));
            Assert.That(_entry.Strings.ReadSafe(PwDefs.PasswordField), Is.EqualTo("one line"));
        }

        private void Served(int status, string method, string path, string body)
        {
            var answer = Send(method, path, body);
            Assert.That(answer.Status, Is.EqualTo(status), method + " " + path + " " + answer.Json);
        }

        private GateContext Send(string method, string path, string body)
        {
            var vault = new KdbxVault(
                _database.Database,
                new DatabaseWriter(new Immediate(), database => database.Save(null), null, null, null),
                TestTags.Fixed,
                null);

            using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
            {
                var context = new GateContext(
                    new HttpRequestHead(
                        method,
                        path,
                        new Dictionary<string, string>(),
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                        Bodies.LengthOf(body)),
                    body,
                    ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), new[] { "agent" }));
                new ServedDatabase(vault).PutOn(context);

                _router.Handle(context);
                return context;
            }
        }

        private static string Uuid(PwGroup group)
        {
            return group.Uuid.ToHexString();
        }

        private static string Uuid(PwEntry entry)
        {
            return entry.Uuid.ToHexString();
        }

        /// <summary>KeePass's thread with nothing ahead of the write.</summary>
        private sealed class Immediate : IUiThread
        {
            public string Stalled
            {
                get { return null; }
            }

            public bool Run(Action work, TimeSpan timeout)
            {
                work();
                return true;
            }
        }
    }
}
