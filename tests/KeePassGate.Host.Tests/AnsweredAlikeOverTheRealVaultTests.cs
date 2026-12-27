using System;
using System.Collections.Generic;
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
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A change of a string an entry does not hold is paced as a change of a protected string
    /// refused, over the real vault.
    /// </summary>
    /// <remarks>
    /// The two are answered alike, and only the refusal writes a line beyond the request's
    /// decision, so the absent string is charged the turn that line takes. Which of the two a
    /// change met is the vault's to find, from the entry KeePass holds, and this is what holds
    /// the real vault to finding it, beside the fake the unit tier drives the router with.
    ///
    /// Driven by a clock and a wait of the test's own, with each client's burst spent before
    /// its request, so every turn a request takes is a wait counted here.
    /// </remarks>
    [TestFixture]
    public sealed class AnsweredAlikeOverTheRealVaultTests
    {
        private const string Secret = "PIN";
        private const string Missing = "RecoveryCode";

        private TemporaryDatabase _database;
        private PwGroup _group;
        private PwEntry _entry;
        private TimeSpan _now;
        private int _turns;
        private DecisionPace _pace;
        private Lines _audit;
        private SpecRouter _router;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();

            _group = new PwGroup(true, true, "Fictitious", PwIcon.Folder);
            _database.RootGroup.AddGroup(_group, true);

            _entry = new PwEntry(true, true);
            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
            _entry.Strings.Set(Secret, new ProtectedString(true, "not-a-real-secret"));
            _group.AddEntry(_entry, true);

            _now = TimeSpan.FromMinutes(1);
            _turns = 0;
            _pace = new DecisionPace(() => _now, owed =>
            {
                _turns++;
                _now += owed;
            });
            _audit = new Lines();
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(_audit, null, _pace));
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a name KeePass holds nothing under waits as long as a protected value refused")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a name KeePass holds nothing under waits as long as a protected value refused")]
        public void A_name_the_entry_lacks_waits_as_long_as_a_protected_value_refused(string method, string mask)
        {
            DatabaseRules.Rule(_database.Database, _group, ("agent", mask));

            var refused = Send(method, Secret);
            var missing = Send(method, Missing);

            Assert.That(refused.Context.Status, Is.EqualTo(404), refused.Context.Document());
            Assert.That(missing.Context.Status, Is.EqualTo(404), missing.Context.Document());
            Assert.That(missing.Context.Document(), Is.EqualTo(refused.Context.Document()), "the two are answered alike");
            Assert.That(_entry.Strings.ReadSafe(Secret), Is.EqualTo("not-a-real-secret"));

            Assert.That(refused.Lines, Is.EqualTo(2), "the route was granted and the value was not");
            Assert.That(missing.Lines, Is.EqualTo(1), "nothing was refused, so nothing more is written");
            Assert.That(refused.Turns, Is.EqualTo(2), "the decision's turn and the refusal's");
            Assert.That(missing.Turns, Is.EqualTo(refused.Turns), "and the absent name pays as many");
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a protected string of the store's on an ordinary entry waits as long as a name of the store's it lacks")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a protected string of the store's on an ordinary entry waits as long as a name of the store's it lacks")]
        public void A_name_of_the_store_s_waits_as_long_whatever_stands_under_it(string method, string mask)
        {
            // KeePass holds the string, whose name its culture alone reads as the store's, the
            // soft hyphen passed over, so the entry is not hidden whole. No route reaches such a
            // string on any entry, so it and a name with nothing under it are both answered as a
            // string the entry lacks, and the two are paced as a name the entry lacks is.
            _entry.Strings.Set("KPG\u00AD.Planted", new ProtectedString(true, "not-a-real-secret"));
            DatabaseRules.Rule(_database.Database, _group, ("agent", mask));

            var held = Send(method, "KPG%C2%AD.Planted");
            var missing = Send(method, "KPG%C2%AD.Invented");

            Assert.That(held.Context.Status, Is.EqualTo(404), held.Context.Document());
            Assert.That(missing.Context.Document(), Is.EqualTo(held.Context.Document()), "the two are answered alike");
            Assert.That(held.Turns, Is.EqualTo(2), "the decision's turn and the charge's");
            Assert.That(missing.Turns, Is.EqualTo(held.Turns), "and the name of the store's pays as many");
            Assert.That(_entry.Strings.ReadSafe("KPG\u00AD.Planted"), Is.EqualTo("not-a-real-secret"));
        }

        [TestCase("PUT", "CRUL", "Password", false, TestName = "An update of a password the entry lacks where the database protects it is paced as one refusal")]
        [TestCase("DELETE", "CRUSL", "Password", false, TestName = "A strip of a password the entry lacks where the database protects it is paced as one refusal")]
        [TestCase("PUT", "CRUL", "Pass%C2%ADword", true, TestName = "An update of the password under a spelling the entry lacks is paced as one refusal")]
        [TestCase("DELETE", "CRUSL", "Pass%C2%ADword", true, TestName = "A strip of the password under a spelling the entry lacks is paced as one refusal")]
        public void A_protected_name_the_entry_lacks_is_paced_as_one_refusal(
            string method, string mask, string path, bool held)
        {
            // Protected and absent at once: by the database's protection of the name where the
            // entry holds no password, or by the password a soft hyphen spells for KeePass where
            // the entry holds none under that spelling. The refusal is written and pays its turn,
            // and the absence beside it pays nothing more.
            if (held)
            {
                _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "not-a-real-password"));
                Assume.That(_entry.Strings.Exists("Pass\u00ADword"), Is.True,
                    "the database itself cannot tell the two spellings apart, which is what this is about");
            }

            DatabaseRules.Rule(_database.Database, _group, ("agent", mask));

            var refused = Send(method, path);

            Assert.That(refused.Context.Status, Is.EqualTo(404), refused.Context.Document());
            Assert.That(refused.Lines, Is.EqualTo(2), "the route was granted and the value was not");
            Assert.That(refused.Turns, Is.EqualTo(2), "a turn for each line written and none besides");
        }

        /// <summary>
        /// A request to change a string on the entry, from a client of its own whose burst is
        /// spent before it is sent, with the turns it took and the lines it wrote.
        /// </summary>
        private (GateContext Context, int Turns, int Lines) Send(string method, string name)
        {
            var vault = new KdbxVault(
                _database.Database,
                new DatabaseWriter(new Immediate(), database => database.Save(null), null, null, null),
                TestTags.Fixed,
                null);
            var body = method == "PUT" ? Bodies.Of(("value", "chosen-by-the-caller")) : string.Empty;

            using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
            {
                var context = new GateContext(
                    new HttpRequestHead(
                        method,
                        "/entries/" + _entry.Uuid.ToHexString() + "/fields/" + name,
                        new Dictionary<string, string>(),
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                        Bodies.LengthOf(body)),
                    body,
                    ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), new[] { "agent" }));
                new ServedDatabase(vault).PutOn(context);

                for (var i = 0; i < DecisionPace.Burst; i++)
                {
                    _pace.Take(context.Client.ClientKey);
                }

                var turned = _turns;
                var written = _audit.Recorded.Count;
                _router.Handle(context);

                return (context, _turns - turned, _audit.Recorded.Count - written);
            }
        }

        /// <summary>The lines the audit was handed, in order.</summary>
        private sealed class Lines : IGateAudit
        {
            public List<AuditEntry> Recorded { get; } = new List<AuditEntry>();

            public bool Keeps
            {
                get { return true; }
            }

            public void Record(AuditEntry entry)
            {
                Recorded.Add(entry);
            }

            public void WaitForRoom()
            {
            }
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
