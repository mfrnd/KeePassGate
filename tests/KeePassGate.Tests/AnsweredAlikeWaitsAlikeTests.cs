using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Two cases the gate answers alike are paced alike, where only the refusal writes a line
    /// beyond the request's decision.
    /// </summary>
    /// <remarks>
    /// A change of a string the entry does not hold and a change of a protected string its caller
    /// may not set or take away are both answered `404 no field`, so that a caller cannot
    /// tell which of an entry's custom names are secrets. Only the refusal writes a second line,
    /// and every line waits for its turn once a client has spent its burst, `DecisionPace`, so
    /// the protected name was answered a turn later than the absent name and the difference the
    /// answer denies was there in the time it took. The operator's ruling of 2026-12-19 charges
    /// the absent name the refusal's turn, with nothing written for it, and a later ruling of the
    /// same day hands every line to the audit's own writer, so the refusal's line is not appended
    /// before its answer either. The ruling of 2026-12-20 holds a connection's line while the
    /// writer's queue is full, and the absent name's charge is held there as long.
    ///
    /// Driven by a clock and a wait of the test's own, as `DecisionPaceTests` is, with each
    /// client's burst spent before its request, so every turn a request takes is a wait counted
    /// here. Everything is invented: the group, the entry, the field names, the profiles.
    /// </remarks>
    [TestFixture]
    public sealed class AnsweredAlikeWaitsAlikeTests
    {
        /// <summary>
        /// The authority each client here is issued by, made once for the fixture: a client
        /// needs a certificate of its own, not an authority of its own.
        /// </summary>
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

        /// <summary>The reason the resolver gives when a rule holds the verb and not `P`.</summary>
        private const string NoProtectedReach = "a rule here does not reach protected values";

        /// <summary>A protected string the entry holds.</summary>
        private const string Secret = "PIN";

        /// <summary>A string the entry holds in the open.</summary>
        private const string Open = "Account";

        /// <summary>A name the entry holds nothing under.</summary>
        private const string Missing = "RecoveryCode";

        /// <summary>A name of the plugin's store, which no route reaches on any entry.</summary>
        private const string Store = "KPG.Invented";

        /// <summary>
        /// Another name of the store's, planted on the entry as a protected string.
        /// </summary>
        private const string StoreHeld = "KPG.Planted";

        /// <summary>A third name of the store's, planted on the entry in the open.</summary>
        private const string StoreOpen = "KPG.Unmarked";

        /// <summary>
        /// How long a test waits for the audit's writer, or for a request held behind it: a
        /// minute, since below normal priority on a host whose cores other programs keep busy, a
        /// single call that touches the file can wait longer than ten seconds, `FINDINGS.md`
        /// section 26, and a wait that ends as it should costs a passing test nothing.
        /// </summary>
        private static readonly TimeSpan WriterWait = TimeSpan.FromMinutes(1);

        private TimeSpan _now;
        private List<TimeSpan> _waits;
        private DecisionPace _pace;
        private RecordingAudit _audit;
        private SpecRouter _router;
        private FakeVault _vault;
        private string _group;
        private string _entry;

        [SetUp]
        public void SetUp()
        {
            _now = TimeSpan.FromMinutes(1);
            _waits = new List<TimeSpan>();
            _pace = new DecisionPace(() => _now, owed =>
            {
                _waits.Add(owed);
                _now += owed;
            });
            _audit = new RecordingAudit();
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(_audit, null, _pace));

            _vault = new FakeVault();
            _group = _vault.Add(_vault.RootAlias, "Fictitious");
            _entry = _vault.AddEntry(_group, "an invented service");
            _vault.CreateField(_entry, Secret, "not-a-real-secret", true, VaultAskings.Free);
            _vault.CreateField(_entry, Open, "an invented account", false, VaultAskings.Free);
        }

        [TestCase("PUT", "updateField", "CRUL", TestName = "An update of a name the entry lacks waits as long as a protected value refused")]
        [TestCase("DELETE", "stripField", "CRUSL", TestName = "A strip of a name the entry lacks waits as long as a protected value refused")]
        public void A_name_the_entry_lacks_waits_as_long_as_a_protected_value_refused(
            string method, string operation, string mask)
        {
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            var refused = Send(method, Secret, "agent");
            var missing = Send(method, Missing, "agent");

            Assert.That(refused.Status, Is.EqualTo(404), refused.Document);
            Assert.That(missing.Status, Is.EqualTo(404), missing.Document);
            Assert.That(missing.Document, Is.EqualTo(refused.Document), "the two are answered alike");
            Assert.That(refused.Turns, Is.EqualTo(2), "the decision's turn and the refusal's");
            Assert.That(missing.Turns, Is.EqualTo(refused.Turns), "and the absent name pays as many");
            Assert.That(missing.Waited, Is.EqualTo(refused.Waited), "so neither waits less");

            Assert.That(refused.Lines, Has.Count.EqualTo(2), "the route was granted and the value was not");
            Assert.That(refused.Lines[0].Permitted, Is.True);
            Assert.That(refused.Lines[1].Permitted, Is.False);
            Assert.That(refused.Lines[1].OperationId, Is.EqualTo(operation));
            Assert.That(refused.Lines[1].Reason, Is.EqualTo(NoProtectedReach));

            Assert.That(missing.Lines, Has.Count.EqualTo(1), "nothing was refused, so nothing more is written");
            Assert.That(missing.Lines[0].Permitted, Is.True);
            Assert.That(missing.Lines[0].OperationId, Is.EqualTo(operation));
        }

        [TestCase("RSL", "CRL", TestName = "A strip of a name the entry lacks waits as long as a strip kept from the profile that could put a value back")]
        [TestCase("CRSL", "CRLP", TestName = "A strip of a name the entry lacks waits as long as a strip kept from a profile beside a profile reaching protected values")]
        [TestCase("CRSL", "CRL", TestName = "A strip of a name the entry lacks waits as long as a strip kept from two profiles that could both put a value back")]
        public void A_name_the_entry_lacks_waits_as_long_as_a_strip_the_guard_keeps_from_a_profile(
            string tidier, string maker)
        {
            // The guard asks each profile on its own and writes a single refusal, for the first
            // profile that could put a value back, so the absent name is charged for that
            // profile and for no other, however many others could put a value back too.
            _vault.Granting(_group, Rules.Granting(("tidier", tidier), ("maker", maker)));

            var refused = Send("DELETE", Secret, "tidier", "maker");
            var missing = Send("DELETE", Missing, "tidier", "maker");

            Assert.That(refused.Status, Is.EqualTo(404), refused.Document);
            Assert.That(missing.Document, Is.EqualTo(refused.Document), "the two are answered alike");
            Assert.That(refused.Lines, Has.Count.EqualTo(2), "the strip was granted and the guard refused it");
            Assert.That(refused.Lines[1].Reason, Is.EqualTo(NoProtectedReach));
            Assert.That(missing.Lines, Has.Count.EqualTo(1), "nothing was refused");
            Assert.That(refused.Turns, Is.EqualTo(2), "the decision's turn and the single refusal's");
            Assert.That(missing.Turns, Is.EqualTo(refused.Turns), "and the absent name pays as many turns");
            Assert.That(missing.Waited, Is.EqualTo(refused.Waited));
        }

        [TestCase("PUT", "CRULP", TestName = "An update a rule reaching protected values may make charges an absent name nothing more")]
        [TestCase("DELETE", "CRUSLP", TestName = "A strip a rule reaching protected values may make charges an absent name nothing more")]
        [TestCase("DELETE", "RUSL", TestName = "A strip with nowhere to put a value back charges an absent name nothing more")]
        [TestCase("PUT", "RULP", TestName = "An update a rule reaching protected values without create may make charges an absent name nothing more")]
        public void A_name_the_entry_lacks_is_charged_only_where_a_protected_value_would_be_refused(
            string method, string mask)
        {
            // Where the protected value goes through, its answer is not the absent name's, and
            // nothing is hidden by waiting: the absent name takes the decision's turn alone.
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            var allowed = Send(method, Secret, "agent");
            var missing = Send(method, Missing, "agent");

            Assert.That(allowed.Status, Is.EqualTo(200), allowed.Document);
            Assert.That(allowed.Turns, Is.EqualTo(1), "the decision's turn");
            Assert.That(missing.Status, Is.EqualTo(404), missing.Document);
            Assert.That(missing.Turns, Is.EqualTo(1), "the decision's turn and nothing more");
            Assert.That(missing.Lines, Has.Count.EqualTo(1));
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a string the entry holds in the open is charged nothing more")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a string the entry holds in the open is charged nothing more")]
        public void A_name_the_entry_holds_in_the_open_is_charged_nothing_more(string method, string mask)
        {
            // Only the string the entry lacks is answered as the refusal is.
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            var open = Send(method, Open, "agent");

            Assert.That(open.Status, Is.EqualTo(200), open.Document);
            Assert.That(open.Turns, Is.EqualTo(1), "the decision's turn");
            Assert.That(open.Lines, Has.Count.EqualTo(1));
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a protected string of the store's waits as long as a name of the store's the entry lacks")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a protected string of the store's waits as long as a name of the store's the entry lacks")]
        public void A_name_of_the_store_s_waits_as_long_whatever_stands_under_it(string method, string mask)
        {
            // No entry holds a string of the store's for a route, so a protected string planted
            // under such a name and a name with nothing under it are both answered as a string
            // the entry lacks, and the two are paced as a name the entry lacks is.
            _vault.Plant(_entry, StoreHeld, "not-a-real-secret");
            _vault.Protect(_entry, StoreHeld);
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            var held = Send(method, StoreHeld, "agent");
            var missing = Send(method, Store, "agent");

            Assert.That(held.Status, Is.EqualTo(404), held.Document);
            Assert.That(missing.Document, Is.EqualTo(held.Document), "the two are answered alike");
            Assert.That(held.Turns, Is.EqualTo(2), "the decision's turn and the charge's");
            Assert.That(missing.Turns, Is.EqualTo(held.Turns), "and the name of the store's pays as many");
            Assert.That(missing.Waited, Is.EqualTo(held.Waited));
            Assert.That(_vault.Field(_entry, StoreHeld), Is.EqualTo("not-a-real-secret"));
        }

        [TestCase("PUT", "CRUL", TestName = "An update of an open string of the store's is paced as a name the entry lacks")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of an open string of the store's is paced as a name the entry lacks")]
        public void An_open_string_of_the_store_s_is_paced_as_a_name_the_entry_lacks(
            string method, string mask)
        {
            // Nothing protected stands under the name, and what the change meets is the store's
            // name, held by no entry for a route, so it is charged as a name the entry lacks is,
            // and the string under it is left as it was.
            _vault.Plant(_entry, StoreOpen, "an invented value");
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            var open = Send(method, StoreOpen, "agent");

            Assert.That(open.Status, Is.EqualTo(404), open.Document);
            Assert.That(open.Turns, Is.EqualTo(2), "the decision's turn and the charge's");
            Assert.That(open.Lines, Has.Count.EqualTo(1), "nothing was refused, so nothing more is written");
            Assert.That(_vault.Field(_entry, StoreOpen), Is.EqualTo("an invented value"));
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a password the entry lacks where the database protects it is paced as one refusal")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a password the entry lacks where the database protects it is paced as one refusal")]
        public void A_protected_name_the_entry_lacks_is_paced_as_one_refusal(
            string method, string mask)
        {
            // Protected by its name and absent at once: the refusal is written and pays its turn,
            // and the absence beside it pays nothing more.
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            var refused = Send(method, "Password", "agent");

            Assert.That(refused.Status, Is.EqualTo(404), refused.Document);
            Assert.That(refused.Lines, Has.Count.EqualTo(2), "the route was granted and the value was not");
            Assert.That(refused.Turns, Is.EqualTo(2), "a turn for each line written and none besides");
            Assert.That(_vault.Field(_entry, "Password"), Is.Null);
        }

        [TestCase("createEntry", true, TestName = "A new entry refused its protected value is charged nothing more")]
        [TestCase("createEntry", false, TestName = "A new entry with nothing protected in it is charged nothing more")]
        [TestCase("createField", true, TestName = "A new field refused as a protected value is charged nothing more")]
        [TestCase("createField", false, TestName = "A new field the entry lacks is charged nothing more")]
        [TestCase("updateEntry", true, TestName = "An entry update refused its protected value is charged nothing more")]
        [TestCase("updateEntry", false, TestName = "An entry update with nothing protected in it is charged nothing more")]
        public void A_write_naming_no_string_in_its_path_is_charged_nothing(string operation, bool secret)
        {
            // Only the two routes naming a string in their path answer a string the entry lacks
            // as a refused protected value. Every other write asking the switch is paced by the
            // lines it writes and by nothing besides.
            _vault.Granting(_group, Rules.Granting(("agent", "CRUL")));

            var served = Writing(operation, secret);

            var done = operation == "updateEntry" ? 200 : 201;
            Assert.That(served.Status, Is.EqualTo(secret ? 404 : done), served.Document);
            Assert.That(served.Lines, Has.Count.EqualTo(secret ? 2 : 1));
            Assert.That(served.Turns, Is.EqualTo(served.Lines.Count), "a turn for each line written and none besides");
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a protected value refused and of a name the entry lacks are both answered while the audit's file is held")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a protected value refused and of a name the entry lacks are both answered while the audit's file is held")]
        public void Both_are_answered_while_the_audit_s_file_is_held(string method, string mask)
        {
            // The refusal's own line was appended before its answer went out, a wait on the disk
            // the absent name did not take. Every line now goes to the audit's own writer, so
            // here the writer is held inside a write all the while both requests are answered,
            // and their lines reach the file only once it is let go, in the order they were
            // handed over.
            var directory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Paths.Join(directory, "audit.jsonl");
            var log = new HeldLog();
            var audit = new JsonLinesAudit(path, log);
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(audit, null, _pace));
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            try
            {
                Served refused;
                Served missing;

                try
                {
                    // The file is let go before the writer is, so the writer finds it free.
                    using (new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                    {
                        audit.Record(new AuditEntry(
                            DateTimeOffset.UtcNow, "d1e2f3", "9f86d081", "c0ffee11", "listEntries", "7b1c", "3a9f", true, "why"));
                        Assume.That(log.Reporting.Wait(WriterWait), Is.True, "the writer is held inside its first write");

                        refused = Send(method, Secret, "agent");
                        missing = Send(method, Missing, "agent");
                    }
                }
                finally
                {
                    log.Release.Set();
                }

                Assert.That(refused.Status, Is.EqualTo(404), refused.Document);
                Assert.That(missing.Document, Is.EqualTo(refused.Document), "both answered alike, with the writer held");
                Assert.That(missing.Waited, Is.EqualTo(refused.Waited), "and paced alike");

                audit.Close();
                Assert.That(audit.Drain(WriterWait), Is.True, "the writer wrote what it was handed");

                var lines = File.ReadAllLines(path);
                Assert.That(lines.Length, Is.EqualTo(3), string.Join(Environment.NewLine, lines));
                Assert.That(lines[0], Does.Contain("\"decision\":\"permitted\""), "the protected value's route");
                Assert.That(lines[1], Does.Contain("\"decision\":\"refused\""), "then the protected value refused");
                Assert.That(lines[2], Does.Contain("\"decision\":\"permitted\""), "then the absent name's route");
                Assert.That(audit.Lost, Is.EqualTo(1), "the first line, which the held file refused");
            }
            finally
            {
                audit.Close();
                audit.Drain(WriterWait);
                Directory.Delete(directory, true);
            }
        }

        [TestCase("PUT", "CRUL", TestName = "An update of a protected value refused and of a name the entry lacks both wait while the audit's queue is full")]
        [TestCase("DELETE", "CRUSL", TestName = "A strip of a protected value refused and of a name the entry lacks both wait while the audit's queue is full")]
        public void Both_wait_while_the_audit_s_queue_is_full(string method, string mask)
        {
            // Past the queue's bound, a line recorded on a connection waits for room, and the
            // absent name, charged the refusal's turn with nothing written, waits for room the
            // same way, so a full queue holds the two alike. Each request is answered through an
            // audit of its own, with the writer held inside a write and the queue a line short of
            // the bound behind it: the route's decision takes the last place, and the refusal's
            // line and the absent name's charge both wait until the writer is let go.
            var directory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            _vault.Granting(_group, Rules.Granting(("agent", mask)));

            try
            {
                using (var refusing = new FullAudit(Paths.Join(directory, "refused.jsonl")))
                using (var lacking = new FullAudit(Paths.Join(directory, "missing.jsonl")))
                {
                    var refused = Change(method, Secret);
                    var missing = Change(method, Missing);
                    var refusal = refusing.Answering(refused);
                    var absence = lacking.Answering(missing);
                    bool refusalWaited;
                    bool absenceWaited;

                    try
                    {
                        refusal.Start();
                        refusalWaited = !refusal.Join(TimeSpan.FromMilliseconds(300));
                        absence.Start();
                        absenceWaited = !absence.Join(TimeSpan.FromMilliseconds(300));
                    }
                    finally
                    {
                        refusing.Release();
                        lacking.Release();
                    }

                    Assert.That(refusalWaited, Is.True, "the refused value stayed unanswered while the queue was full");
                    Assert.That(absenceWaited, Is.True, "and so did the absent name");
                    Assert.That(refusal.Join(WriterWait), Is.True, "the refused value was answered once room came");
                    Assert.That(absence.Join(WriterWait), Is.True, "and so was the absent name");

                    Assert.That(refused.Status, Is.EqualTo(404), refused.Document());
                    Assert.That(missing.Status, Is.EqualTo(404), missing.Document());
                    Assert.That(missing.Document(), Is.EqualTo(refused.Document()), "the two are answered alike");

                    var refusedLines = refusing.Written();
                    var missingLines = lacking.Written();
                    var behind = FullAudit.Behind;
                    var route = "\"operation\":\"" + (method == "PUT" ? "updateField" : "stripField") + "\"";

                    Assert.That(refusedLines.Length, Is.EqualTo(behind + 2), "the lines queued, the route's and the refusal's");
                    Assert.That(refusedLines[behind], Does.Contain(route).And.Contain("\"decision\":\"permitted\""),
                        "the route's decision took the last place");
                    Assert.That(refusedLines[behind + 1], Does.Contain(route).And.Contain("\"decision\":\"refused\""),
                        "and the refusal waited for room");
                    Assert.That(missingLines.Length, Is.EqualTo(behind + 1), "the lines queued and the route's, with nothing for the charge");
                    Assert.That(missingLines[behind], Does.Contain(route).And.Contain("\"decision\":\"permitted\""),
                        "the route's decision took the last place");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void Nothing_is_charged_for_an_audit_that_keeps_nothing()
        {
            // The turn is the turn a line would take, and with no file a line takes none.
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(new JsonLinesAudit(null, null), null, _pace));
            _vault.Granting(_group, Rules.Granting(("agent", "CRUL")));

            var refused = Send("PUT", Secret, "agent");
            var missing = Send("PUT", Missing, "agent");

            Assert.That(refused.Status, Is.EqualTo(404));
            Assert.That(missing.Status, Is.EqualTo(404));
            Assert.That(_waits, Is.Empty);
        }

        /// <summary>
        /// A request to change a string on the entry, from a client of its own whose burst is
        /// spent before it is sent.
        /// </summary>
        private Served Send(string method, string name, params string[] profiles)
        {
            var body = method == "PUT" ? Bodies.Of(("value", "chosen-by-the-caller")) : string.Empty;
            return Request(method, "/entries/" + _entry + "/fields/" + name, body, profiles);
        }

        /// <summary>
        /// A write that names no string in its path, with or without a protected value in it,
        /// from a client holding `agent`.
        /// </summary>
        private Served Writing(string operation, bool secret)
        {
            const string Chosen = "chosen-by-the-caller";
            var field = secret ? "Password" : "Hint";

            switch (operation)
            {
                case "createEntry":
                    var fields = secret ? Bodies.Of(("Title", "x"), ("Password", Chosen)) : Bodies.Of(("Title", "x"));
                    return Request("POST", "/groups/" + _group + "/entries", fields, new[] { "agent" });
                case "createField":
                    return Request("POST", "/entries/" + _entry + "/fields", Bodies.Of(("name", field), ("value", Chosen)), new[] { "agent" });
                case "updateEntry":
                    var changed = secret ? Bodies.Of(("Password", Chosen)) : Bodies.Of(("Notes", Chosen));
                    return Request("PUT", "/entries/" + _entry, changed, new[] { "agent" });
                default:
                    throw new ArgumentOutOfRangeException(nameof(operation), operation, "no request is written for it");
            }
        }

        /// <summary>
        /// A request to change a string on the entry, from a client of its own with its burst
        /// unspent, to be answered on a thread of its own.
        /// </summary>
        private GateContext Change(string method, string name)
        {
            var body = method == "PUT" ? Bodies.Of(("value", "chosen-by-the-caller")) : string.Empty;
            var context = new GateContext(
                new HttpRequestHead(
                    method,
                    "/entries/" + _entry + "/fields/" + name,
                    new Dictionary<string, string>(),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    Bodies.LengthOf(body)),
                body,
                Paired(new[] { "agent" }));
            new ServedDatabase(_vault).PutOn(context);
            return context;
        }

        /// <summary>A request from a client of its own, with its burst spent first.</summary>
        private Served Request(string method, string path, string body, string[] profiles)
        {
            var context = new GateContext(
                new HttpRequestHead(
                    method,
                    path,
                    new Dictionary<string, string>(),
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                    Bodies.LengthOf(body)),
                body,
                Paired(profiles));
            new ServedDatabase(_vault).PutOn(context);

            for (var i = 0; i < DecisionPace.Burst; i++)
            {
                _pace.Take(context.Client.ClientKey);
            }

            var waits = _waits.Count;
            var started = _now;
            var written = _audit.Entries.Count;

            _router.Handle(context);

            return new Served(
                context.Status,
                context.Document(),
                _waits.Count - waits,
                _now - started,
                _audit.Entries.Skip(written).ToList());
        }

        private ClientIdentity Paired(string[] profiles)
        {
            using (var certificate = _authority.IssueClientToRead("agent-fictitious"))
            {
                return ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), profiles);
            }
        }

        /// <summary>
        /// An audit whose writer is held inside its first write, which a held file refuses, with
        /// its queue a line short of the bound behind it, and a router answering through it.
        /// </summary>
        private sealed class FullAudit : IDisposable
        {
            private readonly string _path;
            private readonly HeldLog _log = new HeldLog();
            private readonly FileStream _file;
            private readonly JsonLinesAudit _audit;
            private readonly SpecRouter _router;

            public FullAudit(string path)
            {
                _path = path;
                _audit = new JsonLinesAudit(path, _log);

                // A pace of its own on the real clock, which no request here waits on, since
                // each comes from a client of its own whose burst is unspent.
                _router = GateOperations.Router("9.9.9", null, new AccessCheck(_audit, null, new DecisionPace()));
                _file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);

                _audit.Record(Queued());
                if (!_log.Reporting.Wait(WriterWait))
                {
                    Dispose();
                    Assert.Inconclusive("the writer was not held inside its first write");
                }

                for (var i = 0; i < Behind; i++)
                {
                    _audit.Record(Queued());
                }
            }

            /// <summary>
            /// How many lines wait behind the line being written, which counts against the bound
            /// until it is written, so that the queue is a line short of it.
            /// </summary>
            public const int Behind = JsonLinesAudit.QueueBound - 2;

            /// <summary>
            /// A thread, not yet started and ending with the test run however the test ends, that
            /// answers this request through this audit.
            /// </summary>
            public System.Threading.Thread Answering(GateContext context)
            {
                return new System.Threading.Thread(() => _router.Handle(context)) { IsBackground = true };
            }

            /// <summary>Lets the file go, and then the writer, which finds it free.</summary>
            public void Release()
            {
                _file.Dispose();
                _log.Release.Set();
            }

            /// <summary>The file's lines, once the writer has written them and ended.</summary>
            public string[] Written()
            {
                _audit.Close();
                Assert.That(_audit.Drain(WriterWait), Is.True, "the writer wrote what it was handed");
                return File.ReadAllLines(_path);
            }

            public void Dispose()
            {
                Release();
                _audit.Close();
                _audit.Drain(WriterWait);
            }

            private static AuditEntry Queued()
            {
                return new AuditEntry(
                    DateTimeOffset.UtcNow, "d1e2f3", "9f86d081", "c0ffee11", "listEntries", "7b1c", "3a9f", true, "why");
            }
        }

        /// <summary>What a request was answered, how long its turns took, what it wrote.</summary>
        private sealed class Served
        {
            public Served(int status, string document, int turns, TimeSpan waited, IReadOnlyList<AuditEntry> lines)
            {
                Status = status;
                Document = document;
                Turns = turns;
                Waited = waited;
                Lines = lines;
            }

            public int Status { get; private set; }

            public string Document { get; private set; }

            public int Turns { get; private set; }

            public TimeSpan Waited { get; private set; }

            public IReadOnlyList<AuditEntry> Lines { get; private set; }
        }
    }
}
