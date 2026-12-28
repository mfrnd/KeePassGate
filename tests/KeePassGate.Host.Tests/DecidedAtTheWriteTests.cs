using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.UI;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Transport;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

// cspell:ignore CRUL CRSL
namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A write is allowed by what the database holds when the write lands, and by nothing older.
    /// </summary>
    /// <remarks>
    /// The router decides on the connection's thread, under a single short hold of KeePass's
    /// thread, and the write then waits for a turn of its own: behind another write's save, which
    /// is as long as the database is large, or behind a dialog the operator is about to accept.
    /// Whatever the operator does in between is done to a database the decision never saw. Every
    /// case here is the real router over the real vault, and every case but the count of holds
    /// has an operator's edit landing on KeePass's thread just before the queued write.
    /// </remarks>
    [TestFixture]
    public sealed class DecidedAtTheWriteTests
    {
        private const string Name = PwDefs.UserNameField;
        private const string Typed = "a secret typed in KeePass";

        private TemporaryDatabase _database;
        private PwGroup _group;
        private PwEntry _entry;
        private Lines _lines;
        private SpecRouter _router;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();

            _group = new PwGroup(true, true, "Fictitious", PwIcon.Folder);
            _database.RootGroup.AddGroup(_group, true);

            _entry = new PwEntry(true, true);
            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
            _entry.Strings.Set(Name, new ProtectedString(false, "kept in the open"));
            _group.AddEntry(_entry, true);

            _lines = new Lines();
            _router = GateOperations.Router("9.9.9", null, new AccessCheck(_lines));
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [TestCase("entry")]
        [TestCase("field")]
        public void A_value_made_protected_before_the_queued_write_is_not_overwritten(string route)
        {
            // A rule that may update and may not reach protected values. The handler finds the
            // string unprotected, and the operator's OK on the entry dialog marks it and types a
            // secret into it before the write's turn comes.
            DatabaseRules.Rule(_database.Database, _group, ("agent", "RUL"));
            var operatorFirst = new OperatorFirst(() =>
            {
                _entry.Strings.Set(Name, new ProtectedString(true, Typed));
                _entry.Touch(true, false);
            });

            var answer = route == "entry"
                ? Send(operatorFirst, "PUT", "/entries/" + Uuid(_entry), Bodies.Of((Name, "written by a client")))
                : Send(
                    operatorFirst,
                    "PUT",
                    "/entries/" + Uuid(_entry) + "/fields/" + Name,
                    Bodies.Of(("value", "written by a client")));

            Assert.That(operatorFirst.Ran, Is.True, answer.Status + " " + answer.Json);
            Assert.That(_entry.Strings.ReadSafe(Name), Is.EqualTo(Typed), answer.Status + " " + answer.Json);
            Assert.That(answer.Status, Is.EqualTo(404), answer.Json);

            // Each route's word for something not there, `openapi.yaml` §515: the field route's
            // refusal is the field's, since the caller reached the entry.
            Assert.That(answer.Json, Is.EqualTo(HttpResponse.ErrorBody(
                route == "entry" ? SpecRouter.UnreachableError : VaultHandlers.NoFieldError)));
        }

        [Test]
        public void A_rule_taken_away_before_the_queued_write_refuses_the_write()
        {
            DatabaseRules.Rule(_database.Database, _group, ("agent", "RUL"));
            var operatorFirst = new OperatorFirst(
                () => DatabaseRules.Rule(_database.Database, _group, ("agent", "RL")));

            var answer = Send(
                operatorFirst,
                "PUT",
                "/entries/" + Uuid(_entry) + "/fields/" + Name,
                Bodies.Of(("value", "written by a client")));

            Assert.That(operatorFirst.Ran, Is.True, answer.Status + " " + answer.Json);
            Assert.That(_entry.Strings.ReadSafe(Name), Is.EqualTo("kept in the open"), answer.Status + " " + answer.Json);
            Assert.That(answer.Status, Is.EqualTo(404), answer.Json);

            // The entry's word on the field route as well: the caller no longer reaches the entry.
            Assert.That(answer.Json, Is.EqualTo(HttpResponse.ErrorBody(SpecRouter.UnreachableError)));
        }

        [TestCase("PUT", "/fields/Absent.Field")]
        [TestCase("DELETE", "/fields/Absent.Field")]
        [TestCase("PUT", "/attachments/absent.txt")]
        [TestCase("DELETE", "/attachments/absent.txt")]
        public void A_rule_taken_away_before_the_queued_write_keeps_a_part_that_is_not_there_from_the_caller(
            string method, string part)
        {
            // The rules are asked again before the entry is asked for the part, so a caller they no
            // longer let reach the entry is answered as the entry is. Asked the other way round, a
            // name the entry does not hold would tell that caller the entry is there.
            DatabaseRules.Rule(_database.Database, _group, ("agent", "CRUSDLA"));
            var operatorFirst = new OperatorFirst(
                () => DatabaseRules.Rule(_database.Database, _group, ("agent", "RL")));

            var answer = Send(operatorFirst, method, "/entries/" + Uuid(_entry) + part, PartBody(method, part));

            Assert.That(operatorFirst.Ran, Is.True, answer.Status + " " + answer.Json);
            Assert.That(answer.Status, Is.EqualTo(404), answer.Json);
            Assert.That(answer.Json, Is.EqualTo(HttpResponse.ErrorBody(SpecRouter.UnreachableError)));
            Assert.That(_entry.Strings.Exists("Absent.Field"), Is.False, "nothing is written");
            Assert.That(_entry.Binaries.UCount, Is.Zero, "nothing is written");
        }

        [TestCase("PUT", "/fields/Absent.Field")]
        [TestCase("DELETE", "/fields/Absent.Field")]
        [TestCase("PUT", "/attachments/absent.txt")]
        [TestCase("DELETE", "/attachments/absent.txt")]
        public void A_client_revoked_before_the_queued_write_is_told_it_is_unpaired_whatever_part_it_names(
            string method, string part)
        {
            // The client is judged again before the entry is asked for the part, so a client the
            // operator revoked while its write waited is told it is unpaired, as its next request
            // is. Asked the other way round, a name the entry does not hold would tell that client
            // the entry is there. Served with the database's own records, which the turn reads
            // again, rather than with the fixed client the other cases send as.
            DatabaseRules.Rule(_database.Database, _group, ("agent", "CRUSDLA"));
            var store = DatabaseRules.Keyed(_database.Database);
            StoreSeeds.Name(store, "agent");

            X509Certificate2 certificate;
            using (var reading = DatabaseAuthority.Of(_database.Database, NullGateLog.Instance).Read())
            {
                certificate = new AuthorityIssuer()
                    .IssueClient(reading.Material.AuthorityKey, "agent-fictitious", new[] { "agent" })
                    .Read();
            }

            var databases = new List<PwDatabase> { _database.Database };
            using (certificate)
            using (var targets = new OpenDatabaseTargets(delegate { return databases; }, NullGateLog.Instance))
            using (var target = targets.Current().Single())
            {
                var admission = StoreSeeds.Admit(store, certificate, DateTimeOffset.UtcNow, "agent");
                var client = ClientCredentials.For(certificate, target, NullGateLog.Instance);
                Assume.That(client.IsPaired, Is.True, "admitted when the router decides");
                var operatorFirst = new OperatorFirst(() => StoreSeeds.Revoke(store, admission.ClientKey));

                var answer = Send(
                    operatorFirst, client, target, method, "/entries/" + Uuid(_entry) + part, PartBody(method, part));

                Assert.That(operatorFirst.Ran, Is.True, answer.Status + " " + answer.Json);
                Assert.That(answer.Status, Is.EqualTo(401), answer.Json);
                Assert.That(answer.Json, Is.EqualTo(HttpResponse.ErrorBody("unpaired")));
                Assert.That(_entry.Strings.Exists("Absent.Field"), Is.False, "nothing is written");
                Assert.That(_entry.Binaries.UCount, Is.Zero, "nothing is written");
            }
        }

        [TestCase("PUT", "CRUL")]
        [TestCase("DELETE", "CRSL")]
        [Apartment(ApartmentState.STA)]
        [NonParallelizable]
        public void A_value_made_protected_before_the_queued_write_is_refused_as_a_name_the_entry_does_not_hold(
            string method, string rule)
        {
            // A rule that may change the string and may not reach protected values: `CRUL` may not
            // set a protected value, and `CRSL` could create a field in the place of a protected
            // field it took away. The guard is asked before the condition and before a dialog open
            // on the entry, so its refusal is answered, byte for byte, as a name the entry does not
            // hold is under the same condition and the same dialog. Moved after the condition, it
            // would answer the tag made up here with `412`; moved after the dialog, with
            // `503 busy`.
            DatabaseRules.Rule(_database.Database, _group, ("agent", rule));
            var body = method == "PUT" ? Bodies.Of(("value", "written by a client")) : string.Empty;
            var entry = "/entries/" + Uuid(_entry) + "/fields/";
            Action mark = () =>
            {
                _entry.Strings.Set(Name, new ProtectedString(true, Typed));
                _entry.Touch(true, false);
            };

            foreach (var ifMatch in new[] { null, "*", "\"" + new string('0', 32) + "\"" })
            {
                foreach (var dialog in new[] { false, true })
                {
                    var asked = (ifMatch ?? "no condition") + (dialog ? ", under a dialog" : string.Empty);
                    var operatorFirst = new OperatorFirst(mark);

                    var refused = UnderEntryDialog(dialog, watch =>
                        Send(operatorFirst, watch, method, entry + Name, body, ifMatch));
                    var absent = UnderEntryDialog(dialog, watch =>
                        Send(new OperatorFirst(mark), watch, method, entry + "Absent.Field", body, ifMatch));

                    Assert.That(operatorFirst.Ran, Is.True, asked);
                    Assert.That(refused.Status, Is.EqualTo(404), asked + ": " + refused.Json);
                    Assert.That(refused.Json, Is.EqualTo(HttpResponse.ErrorBody(VaultHandlers.NoFieldError)), asked);
                    Assert.That(refused.Json, Is.EqualTo(absent.Json), asked);
                    Assert.That(refused.Status, Is.EqualTo(absent.Status), asked);
                    Assert.That(_entry.Strings.ReadSafe(Name), Is.EqualTo(Typed), asked);
                }
            }
        }

        [TestCase("PUT", "CRUL")]
        [TestCase("DELETE", "CRSL")]
        public void A_protected_string_of_the_store_leaves_the_lines_a_name_the_entry_does_not_hold_leaves(
            string method, string rule)
        {
            // A string whose name KeePass's culture reads as beginning `KPG.` is not there
            // whatever it carries, `STORE.md` §633, a soft hyphen in this one keeping the entry
            // from being hidden whole, so the flag such a string carries is never asked about.
            // Asked, it wrote a refusal of protected values that a custom name the entry does not
            // hold never writes, and the audit, and the pace its lines are written at, told a
            // hidden string from an absent name behind the same `no field`. `CRUL` may not set a
            // protected value and `CRSL` could put a value back in the place of a protected
            // string it took away, so each rule would be refused such a string if it were asked
            // about.
            DatabaseRules.Rule(_database.Database, _group, ("agent", rule));
            _entry.Strings.Set("KPG\u00AD.Hidden", new ProtectedString(true, "invented"));
            var body = method == "PUT" ? Bodies.Of(("value", "written by a client")) : string.Empty;
            var fields = "/entries/" + Uuid(_entry) + "/fields/";

            var hidden = Send(CurrentThread.Instance, method, fields + "KPG%C2%AD.Hidden", body);
            var hiddenLines = Described(_lines.Recorded);
            _lines.Recorded.Clear();
            var absent = Send(CurrentThread.Instance, method, fields + "KPG%C2%AD.Absent", body);
            var absentLines = Described(_lines.Recorded);

            Assert.That(hidden.Status, Is.EqualTo(404), hidden.Json);
            Assert.That(hidden.Json, Is.EqualTo(HttpResponse.ErrorBody(VaultHandlers.NoFieldError)));
            Assert.That(hidden.Json, Is.EqualTo(absent.Json));
            Assert.That(hiddenLines, Is.EqualTo(absentLines), "the same lines for both names");
            Assert.That(hiddenLines, Has.Count.EqualTo(1), "the router's line, and no refusal of protected values");
            Assert.That(_entry.Strings.ReadSafe("KPG\u00AD.Hidden"), Is.EqualTo("invented"), "nothing is written");
        }

        [TestCase("PUT")]
        [TestCase("DELETE")]
        public void An_attachment_taken_off_before_the_queued_write_is_an_attachment_the_entry_does_not_carry(string method)
        {
            // The real vault's own answer for a name the entry does not hold, whether the name was
            // there when the router decided or never was: the entry is still there and reached, so
            // the answer names the attachment, `openapi.yaml` §515, and nothing is written.
            DatabaseRules.Rule(_database.Database, _group, ("agent", "CRUSDLA"));
            var body = method == "PUT" ? Bodies.Of(("content", "aW52ZW50ZWQ=")) : string.Empty;

            foreach (var name in new[] { "notes.txt", "absent.txt" })
            {
                _entry.Binaries.Set("notes.txt", new ProtectedBinary(false, new byte[] { 1, 2, 3 }));
                var operatorFirst = new OperatorFirst(() => _entry.Binaries.Remove("notes.txt"));

                var answer = Send(operatorFirst, method, "/entries/" + Uuid(_entry) + "/attachments/" + name, body);

                Assert.That(operatorFirst.Ran, Is.True, name + " " + answer.Status + " " + answer.Json);
                Assert.That(answer.Status, Is.EqualTo(404), name + " " + answer.Json);
                Assert.That(answer.Json, Is.EqualTo(HttpResponse.ErrorBody(VaultHandlers.NoAttachmentError)), name);
                Assert.That(_entry.Binaries.UCount, Is.Zero, name + ": nothing is written");
            }
        }

        [TestCase("PUT", "/fields/" + Name, TestName = "A string written to an entry removed before the queued write")]
        [TestCase("DELETE", "/fields/" + Name, TestName = "A string stripped from an entry removed before the queued write")]
        [TestCase("PUT", "/attachments/notes.txt", TestName = "An attachment written to an entry removed before the queued write")]
        [TestCase("DELETE", "/attachments/notes.txt", TestName = "An attachment stripped from an entry removed before the queued write")]
        public void An_entry_removed_before_the_queued_write_keeps_its_own_word_on_the_routes_naming_a_part(
            string method, string part)
        {
            // The router finds the entry and the write, in its own turn, does not, since the
            // operator removed it in between: the part's word is for an entry the write reached,
            // so this is the entry's `404`, and nothing is written to the entry taken out.
            DatabaseRules.Rule(_database.Database, _group, ("agent", "CRUSDLA"));
            _entry.Binaries.Set("notes.txt", new ProtectedBinary(false, new byte[] { 1, 2, 3 }));
            var operatorFirst = new OperatorFirst(() => _group.Entries.Remove(_entry));

            var answer = Send(operatorFirst, method, "/entries/" + Uuid(_entry) + part, PartBody(method, part));

            Assert.That(operatorFirst.Ran, Is.True, answer.Status + " " + answer.Json);
            Assert.That(_group.Entries.UCount, Is.Zero, "the entry is out of the tree");
            Assert.That(answer.Status, Is.EqualTo(404), answer.Json);
            Assert.That(answer.Json, Is.EqualTo(HttpResponse.ErrorBody(SpecRouter.UnreachableError)));
            Assert.That(_entry.Strings.ReadSafe(Name), Is.EqualTo("kept in the open"));
            Assert.That(_entry.Binaries.Get("notes.txt").ReadData(), Is.EqualTo(new byte[] { 1, 2, 3 }));

            var line = _lines.Recorded.Single();
            Assert.That(line.Permitted, Is.False, "the line holds the refusal the client was given");
            Assert.That(line.Requested, Is.EqualTo(Uuid(_entry)), "with the identifier asked for");
        }

        [Test]
        public void An_entry_moved_before_the_queued_removal_is_asked_about_where_it_is()
        {
            // Removal is allowed in the group the entry was found in and nowhere else. The operator
            // drags the entry into a group whose rule lets the same client read it and no more.
            DatabaseRules.Rule(_database.Database, _group, ("agent", "RDL"));
            var kept = new PwGroup(true, true, "Kept", PwIcon.Folder);
            _database.RootGroup.AddGroup(kept, true);
            DatabaseRules.Seal(_database.Database, kept, ("agent", "RL"));
            var operatorFirst = new OperatorFirst(() =>
            {
                _group.Entries.Remove(_entry);
                kept.AddEntry(_entry, true, true);
            });

            var answer = Send(operatorFirst, "DELETE", "/entries/" + Uuid(_entry), string.Empty);

            Assert.That(operatorFirst.Ran, Is.True, answer.Status + " " + answer.Json);
            Assert.That(_entry.ParentGroup, Is.SameAs(kept), answer.Status + " " + answer.Json);
            Assert.That(answer.Status, Is.EqualTo(404), answer.Json);
        }

        [TestCase("PUT", "RUL", null, 200, "group")]
        [TestCase("PUT", "RL", null, 404, "group")]
        [TestCase("DELETE", "RDL", null, 200, "group")]
        [TestCase("DELETE", "RDL", "RL", 404, "entry")]
        public void A_change_asked_first_in_a_single_hold_is_answered_and_written_down_as_its_rules_decide(
            string method, string granted, string narrowed, int status, string decidedAt)
        {
            // The router finds the node and asks the rules before the change waits for its turn,
            // a removal of both its sides, and all of that is of a single hold of KeePass's
            // thread. The answer and the line the request leaves are the rules' answer at the
            // node, whichever hold the lookup and the walks are part of.
            DatabaseRules.Rule(_database.Database, _group, ("agent", granted));
            if (narrowed != null)
            {
                DatabaseRules.Rule(_database.Database, _entry, ("agent", narrowed));
            }

            var thread = new HoldsCounted();
            var answer = Send(
                thread,
                thread,
                method,
                "/entries/" + Uuid(_entry),
                method == "PUT" ? Bodies.Of((Name, "written by a client")) : string.Empty);

            Assert.That(answer.Status, Is.EqualTo(status), answer.Json);
            Assert.That(thread.Turned, Is.EqualTo(status == 200), "a change the first asking refuses has no turn");

            var line = _lines.Recorded.Single();
            Assert.That(
                line.OperationId,
                Is.EqualTo(method == "PUT" ? GateOperations.UpdateEntry : GateOperations.DeleteEntry));
            Assert.That(line.Node, Is.EqualTo(Uuid(_entry)));
            Assert.That(line.Permitted, Is.EqualTo(status == 200));
            Assert.That(
                line.Reason,
                Is.EqualTo(status == 200 ? "a rule here grants it" : "a rule here does not grant it"));
            Assert.That(
                line.DecidedAt,
                Is.EqualTo(decidedAt == "group" ? _group.Uuid.ToHexString() : Uuid(_entry)));

            Assert.That(thread.BeforeTheTurn, Is.EqualTo(1), "the lookup and every walk are of a single hold");
        }

        [TestCase("an entry, making the recycle bin")]
        [TestCase("an entry, into the recycle bin")]
        [TestCase("a group, making the recycle bin")]
        public void A_removal_into_the_recycle_bin_is_asked_first_in_a_single_hold(string removed)
        {
            // The real vault's removals: an entry's or a group's to the recycle bin, which the
            // first removal makes. Each asks both of its sides before its turn, and all of that
            // is of a single hold of KeePass's thread, as every change's first asking is.
            // The bin switched on once the store is made, so that the store's Create makes none,
            // `STORE.md` §619, and the first removal does.
            var database = _database.Database;
            database.RecycleBinEnabled = false;
            DatabaseRules.Rule(database, _database.RootGroup, ("agent", "RDL"));
            database.RecycleBinEnabled = true;

            PwGroup bin = null;
            if (removed == "an entry, into the recycle bin")
            {
                bin = new PwGroup(true, true, "Recycle Bin", PwIcon.TrashBin);
                _database.RootGroup.AddGroup(bin, true);
                database.RecycleBinUuid = bin.Uuid;
            }

            var empty = new PwGroup(true, true, "Empty", PwIcon.Folder);
            _database.RootGroup.AddGroup(empty, true);
            var isGroup = removed.StartsWith("a group", StringComparison.Ordinal);
            Assert.That(
                database.RecycleBinUuid.Equals(PwUuid.Zero), Is.EqualTo(bin == null), "the bin is there or not as named");

            var thread = new HoldsCounted();
            var target = isGroup ? "/groups/" + empty.Uuid.ToHexString() : "/entries/" + Uuid(_entry);
            var answer = Send(thread, thread, "DELETE", target, string.Empty);

            Assert.That(answer.Status, Is.EqualTo(200), answer.Json);
            Assert.That(thread.Turned, Is.True);

            var parent = isGroup ? empty.ParentGroup : _entry.ParentGroup;
            Assert.That(parent, Is.Not.Null);
            Assert.That(parent.Uuid, Is.EqualTo(database.RecycleBinUuid), "the removal went to the bin");
            if (bin != null)
            {
                Assert.That(parent, Is.SameAs(bin), "into the bin that was there");
            }

            var line = _lines.Recorded.Single();
            Assert.That(line.OperationId, Is.EqualTo(isGroup ? GateOperations.DeleteGroup : GateOperations.DeleteEntry));
            Assert.That(line.Permitted, Is.True);
            Assert.That(line.DecidedAt, Is.EqualTo(_database.RootGroup.Uuid.ToHexString()));

            Assert.That(thread.BeforeTheTurn, Is.EqualTo(1), "the lookup and both sides are of a single hold");
        }

        private GateContext Send(IUiThread thread, string method, string path, string body)
        {
            return Send(thread, CurrentThread.Instance, null, method, path, body, null);
        }

        private GateContext Send(
            IUiThread thread, GroupDialogs dialogs, string method, string path, string body, string ifMatch)
        {
            return Send(thread, CurrentThread.Instance, dialogs, method, path, body, ifMatch);
        }

        private GateContext Send(IUiThread thread, IReadHold hold, string method, string path, string body)
        {
            return Send(thread, hold, null, method, path, body, null);
        }

        private GateContext Send(
            IUiThread thread, ClientIdentity client, IGateTarget target, string method, string path, string body)
        {
            return Send(thread, CurrentThread.Instance, null, client, target, method, path, body, null);
        }

        /// <summary>
        /// One request through the real router to the real vault, its writes refused under the
        /// dialogs a watch sees where a watch is given, and conditioned on `If-Match` where a
        /// condition is given, as a client holding the profile `agent` whatever the database
        /// records.
        /// </summary>
        private GateContext Send(
            IUiThread thread,
            IReadHold hold,
            GroupDialogs dialogs,
            string method,
            string path,
            string body,
            string ifMatch)
        {
            using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
            {
                return Send(
                    thread,
                    hold,
                    dialogs,
                    ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), new[] { "agent" }),
                    null,
                    method,
                    path,
                    body,
                    ifMatch);
            }
        }

        /// <summary>
        /// The same request as this client, judged again from this target's records inside the
        /// turn where a target is given.
        /// </summary>
        private GateContext Send(
            IUiThread thread,
            IReadHold hold,
            GroupDialogs dialogs,
            ClientIdentity client,
            IGateTarget target,
            string method,
            string path,
            string body,
            string ifMatch)
        {
            var vault = new KdbxVault(
                _database.Database,
                new DatabaseWriter(thread, database => database.Save(null), null, dialogs, null),
                TestTags.Fixed,
                hold,
                null);

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (ifMatch != null)
            {
                headers["If-Match"] = ifMatch;
            }

            var context = new GateContext(
                new HttpRequestHead(
                    method,
                    path,
                    new Dictionary<string, string>(),
                    headers,
                    Bodies.LengthOf(body)),
                body,
                client);
            new ServedDatabase(vault, target).PutOn(context);

            _router.Handle(context);
            return context;
        }

        /// <summary>
        /// The lines a request left, each as what it decided and about what, leaving out when.
        /// </summary>
        private static List<string> Described(IEnumerable<AuditEntry> lines)
        {
            return lines
                .Select(line => string.Join(
                    " ", line.OperationId, line.Node, line.DecidedAt, line.Decision, line.Reason))
                .ToList();
        }

        /// <summary>
        /// The body a change to a part sends: a value or a content to write, and nothing to strip.
        /// </summary>
        private static string PartBody(string method, string part)
        {
            if (method != "PUT")
            {
                return string.Empty;
            }

            return part.StartsWith("/fields/", StringComparison.Ordinal)
                ? Bodies.Of(("value", "written by a client"))
                : Bodies.Of(("content", "aW52ZW50ZWQ="));
        }

        /// <summary>
        /// A request sent with KeePass's entry dialog open on the entry, or with no dialog and no
        /// watch at all.
        /// </summary>
        /// <remarks>
        /// The dialog is made and never shown, and announced to KeePass's window manager as
        /// `GroupDialogsTests` announces its dialogs, which is what the watch is told about a
        /// dialog KeePass opens. That the watch then holds the entry is asserted rather than
        /// assumed: a dialog it did not see would leave this answering as if no dialog were open.
        /// </remarks>
        private GateContext UnderEntryDialog(bool open, Func<GroupDialogs, GateContext> send)
        {
            if (!open)
            {
                return send(null);
            }

            using (var windows = new GlobalWindowManagerWindows())
            using (var watch = new GroupDialogs(windows, NullGateLog.Instance))
            using (var icons = new ImageList())
            using (var form = new PwEntryForm())
            {
                Assert.That(watch.Start(), Is.True, "the dialogs are watched");
                form.InitEx(_entry, PwEditMode.EditExistingEntry, _database.Database, icons, false, false);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(watch.Blocking(_entry), Is.Not.Null, "the dialog holds the entry");
                    return send(watch);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        private static string Uuid(PwEntry entry)
        {
            return entry.Uuid.ToHexString();
        }

        /// <summary>An operator's edit that KeePass's thread runs just before the queued write.</summary>
        private sealed class OperatorFirst : IUiThread
        {
            private readonly Action _edit;

            public OperatorFirst(Action edit)
            {
                _edit = edit;
            }

            public bool Ran { get; private set; }

            public string Stalled
            {
                get { return null; }
            }

            public bool Run(Action work, TimeSpan timeout)
            {
                if (!Ran)
                {
                    Ran = true;
                    _edit();
                }

                work();
                return true;
            }
        }

        /// <summary>
        /// KeePass's thread, held still for a connection's reads and running a change's turn,
        /// counting the holds taken before the first turn.
        /// </summary>
        /// <remarks>
        /// A hold inside a hold is the same hold, and a read in the turn is a read on KeePass's
        /// own thread, which holds nothing, as both are on the real thread.
        /// </remarks>
        private sealed class HoldsCounted : IUiThread, IReadHold
        {
            private long _given;
            private bool _inTurn;

            /// <summary>Whether a change's turn ran.</summary>
            public bool Turned { get; private set; }

            /// <summary>
            /// The number of holds taken before the first turn, or in all where no turn ran.
            /// </summary>
            public int BeforeTheTurn { get; private set; }

            public long Stamp { get; private set; }

            public string Stalled
            {
                get { return null; }
            }

            public bool Run(Action work, TimeSpan timeout)
            {
                Turned = true;
                _inTurn = true;
                try
                {
                    work();
                }
                finally
                {
                    _inTurn = false;
                }

                return true;
            }

            public T Hold<T>(Func<T> read)
            {
                if (_inTurn || Stamp != 0)
                {
                    return read();
                }

                if (!Turned)
                {
                    BeforeTheTurn++;
                }

                Stamp = ++_given;
                try
                {
                    return read();
                }
                finally
                {
                    Stamp = 0;
                }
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
    }
}
