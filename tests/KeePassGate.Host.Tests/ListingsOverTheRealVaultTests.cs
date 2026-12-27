using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Transport;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The groups and the entries as a client is answered with them, through the router and over
    /// the real vault: every member the routing document requires, in the order it promises.
    /// </summary>
    [TestFixture]
    public sealed class ListingsOverTheRealVaultTests
    {
        private static readonly DateTime Created = new DateTime(2026, 8, 15, 9, 14, 22, DateTimeKind.Utc);
        private static readonly DateTime Modified = new DateTime(2026, 9, 2, 17, 3, 5, DateTimeKind.Utc);

        private TemporaryDatabase _database;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            DatabaseRules.Rule(_database.Database, _database.RootGroup, ("agent", ".R...L.P"));
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void The_sweeps_answer_the_tree_depth_first()
        {
            var a = Group(_database.RootGroup, "A");
            var b = Group(_database.RootGroup, "B");
            var inside = Group(a, "A1");
            Entry(b, "b");
            Entry(inside, "a1");
            Entry(a, "a");

            Assert.That(
                Ask("/groups")["groups"].Select(group => (string)group["name"]).Skip(1),
                Is.EqualTo(new[] { "A", "A1", "B" }));
            Assert.That(
                Ask("/entries")["entries"].Select(entry => (string)entry["title"]),
                Is.EqualTo(new[] { "a", "a1", "b" }));
        }

        [Test]
        public void A_group_is_answered_with_where_it_is_and_its_times()
        {
            var parent = Group(_database.RootGroup, "Parent");
            var group = Group(parent, "Fictitious");

            var read = Ask("/groups/" + group.Uuid.ToHexString());
            var listed = Ask("/groups/" + parent.Uuid.ToHexString() + "/groups")["groups"].Single();

            foreach (var answer in new[] { read, listed })
            {
                Assert.That((string)answer["uuid"], Is.EqualTo(group.Uuid.ToHexString()));
                Assert.That((string)answer["name"], Is.EqualTo("Fictitious"));
                Assert.That((string)answer["parent"], Is.EqualTo(parent.Uuid.ToHexString()));
                AssertTimes(answer);
            }
        }

        [Test]
        public void An_entry_is_answered_with_where_it_is_and_its_times()
        {
            var group = Group(_database.RootGroup, "Fictitious");
            var entry = Entry(group, "an invented service");
            entry.Strings.Set("PIN", new ProtectedString(true, "not-a-real-secret"));

            var read = Ask("/entries/" + entry.Uuid.ToHexString());
            var listed = Ask("/groups/" + group.Uuid.ToHexString() + "/entries")["entries"].Single();

            foreach (var answer in new[] { read, listed })
            {
                Assert.That((string)answer["uuid"], Is.EqualTo(entry.Uuid.ToHexString()));
                Assert.That((string)answer["group"], Is.EqualTo(group.Uuid.ToHexString()));
                AssertTimes(answer);
            }

            Assert.That(read["protected"].Select(name => (string)name), Does.Contain("PIN"));
        }

        private static void AssertTimes(JToken answer)
        {
            Assert.That((string)answer["created"], Is.EqualTo("2026-08-15T09:14:22Z"));
            Assert.That((string)answer["modified"], Is.EqualTo("2026-09-02T17:03:05Z"));
        }

        private static PwGroup Group(PwGroup parent, string name)
        {
            var group = new PwGroup(true, true, name, PwIcon.Folder) { CreationTime = Created, LastModificationTime = Modified };
            parent.AddGroup(group, true);
            return group;
        }

        private static PwEntry Entry(PwGroup parent, string title)
        {
            var entry = new PwEntry(true, true) { CreationTime = Created, LastModificationTime = Modified };
            entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, title));
            parent.AddEntry(entry, true);
            return entry;
        }

        private JObject Ask(string path)
        {
            var vault = new KdbxVault(
                _database.Database,
                new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, null),
                TestTags.Fixed,
                null);

            using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
            {
                var context = new GateContext(
                    new HttpRequestHead(
                        "GET",
                        path,
                        new Dictionary<string, string>(),
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                        0),
                    string.Empty,
                    ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), new[] { "agent" }));
                new ServedDatabase(vault).PutOn(context);

                GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance)).Handle(context);

                Assert.That(context.Status, Is.EqualTo(200), context.Document());
                var settings = new Newtonsoft.Json.JsonSerializerSettings { DateParseHandling = Newtonsoft.Json.DateParseHandling.None };
                return Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(context.Document(), settings);
            }
        }
    }
}
