using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using KeePassGate.Ui;
using NUnit.Framework;
using Run = KeePassGate.Host.Tests.Live.ReferenceClient.Run;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// The reference client against the real plugin: PyKeePassGate pairs with a throwaway KeePass
    /// through an invitation from the real tab, then reads and writes through the gate until
    /// KeePass is locked under it.
    /// </summary>
    /// <remarks>
    /// **The one place in the gated tiers where the two halves meet.** Every other tier runs
    /// PyKeePassGate against a stand-in, a vector or the document, and the pairing test beside this
    /// one pairs with the C# client in `tests/Shared`; the screenshot run's moving picture pairs the
    /// same command line with the plugin as well, but only when the pictures are retaken. So three
    /// things are held here and nowhere else the gate runs: the identity the plugin
    /// writes with Bouncy Castle's PKCS#12 and the client reads with `cryptography`, the TLS 1.3
    /// handshake between Bouncy Castle's server and Python's `ssl`, and the plugin's framing under
    /// the client's reader. And four of the client's answers are held against the plugin's own:
    /// the admission key it works out from its certificate is the key the gate names it by, the
    /// client key it stores is the key its admission record carries in the file, a protected
    /// value reaches it through the field route only because the rule grants `P`, and the two
    /// refusals a client waits out, a dialog open on the entry and a lock, arrive under the
    /// names a program catches them by. And a write made with `--if-match` carries the tag a read
    /// printed to the plugin as the plugin handed it out, quotes and all, goes ahead under the
    /// current one and is refused with `PreconditionFailed` under one the entry has changed since.
    ///
    /// **The real package, run the way the gate runs it**: its command line through `uv run
    /// --frozen` in the repository, so what is exercised is what the lockfile pins and not a copy.
    /// Asked once before KeePass starts, which settles the environment where a slow first sync
    /// cannot eat into the time the approval dialog is waited for. Without `uv` the fixture is
    /// ignored, as a missing KeePass is. One field is read on its own route with `field` and a
    /// password changed with `update --password` from standard input, so what the command line
    /// prints of a protected value and how it reads a new one meet the plugin too.
    ///
    /// **The grant is written before KeePass starts**, for the reason `LiveApiTests` gives, and
    /// names the profile the client asks for, which the approval then names in the database. It
    /// grants `protected` with `create`, `read`, `update` and `list`, so the password the client
    /// stores is one it may read back and change, and `attachments` beside them, so that the tag
    /// the plugin hands the client covers everything an entry holds. The invitation
    /// is read off the screen and handed over on standard input, the way the command line reads
    /// one it was not given.
    ///
    /// **The lock comes last**, because nothing after it answers anything but `503 locked`, and a
    /// test unlocking KeePass again would be typing the master password into it.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Category(Batches.Third)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveReferenceClientTests
    {
        private const string Name = "agent-python";
        private const string Profile = "ops";
        private const string Title = "an invented service";
        private const string User = "agent-invented";
        private const string Stored = "not-a-real-password-live";
        private const string Rotated = "a-rotated-invented-password";
        private const string TurnedAway = "a-password-a-dialog-turns-away";
        private const string Conditioned = "agent-invented-under-a-tag";
        private const string Overtaken = "agent-invented-under-a-stale-tag";

        /// <summary>
        /// The mask the grant comes to at the entry and at the root, as the KPG tab writes it.
        /// </summary>
        private const string Mask = "CRU..LAP";

        /// <summary>
        /// The line the plugin logs, at a level worth a look, for the stale write this test sends.
        /// </summary>
        private const string PreconditionLine = "a change was refused, its precondition failing";

        /// <summary>
        /// The line the plugin logs when the lock reaches it, as `LiveLockTests` reads it.
        /// </summary>
        private const string LockedLine = "locked, answering with the responder";

        /// <summary>
        /// The line the plugin logs, at a level worth a look, for the write this test turns away.
        /// </summary>
        private const string BusyLine =
            "a change was refused as busy: an entry dialog is open on the entry this would be written to";

        private static readonly TimeSpan DialogTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan SettleTimeout = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(20);

        private LiveSession _session;
        private string _identity;

        private string _token;
        private string _approvalText;
        private Run _paired;
        private Run _status;
        private Run _storedIdentity;
        private Run _gateWhoami;
        private Run _added;
        private Run _listed;
        private Run _shown;
        private Run _readProtected;
        private Run _rotated;
        private Run _readRotated;
        private Run _entryAccess;
        private Run _rootAccess;
        private Run _tagRead;
        private Run _conditioned;
        private Run _stale;
        private Run _afterConditions;
        private Run _renewed;
        private Run _renewedIdentity;
        private Run _renewedWhoami;
        private Run _renewedStatus;
        private Run _busy;
        private Run _afterBusy;
        private string _notLocked;
        private Run _locked;
        private bool _exited;
        private string _pluginLog;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            // First, and on its own: it is the one step that can take minutes, and a failure in it
            // is about the environment rather than about the gate.
            var settled = Client("--help", SettleTimeout);
            Assert.That(settled.ExitCode, Is.Zero, "the client would not run: " + settled);

            _session = LiveSession.Begin(true);
            var keePass = _session.KeePass;
            _identity = Paths.Join(Path.GetDirectoryName(keePass.DatabasePath), "client");

            keePass.Grant((Profile, "CRULAP"));

            var driver = KeePassDriver.Start(keePass);
            LivePairingTests.WaitUntilServing(keePass, driver);

            InviteFromTheTab(driver);
            Assert.That(_token, Is.Not.Null.And.Not.Empty, "nothing was on the tab to give the client");

            _paired = PairAndApprove(driver, keePass.Port);

            if (_paired.ExitCode == 0)
            {
                _status = Client("status" + DirectoryOption(), CommandTimeout);
                _storedIdentity = Client("identity" + DirectoryOption(), CommandTimeout);
                _gateWhoami = Client("whoami" + DirectoryOption(), CommandTimeout);

                _added = Client(
                    "add --title \"" + Title + "\" --username \"" + User + "\" --password" + DirectoryOption(),
                    CommandTimeout, Stored);
                _listed = Client("entries" + DirectoryOption(), CommandTimeout);
                _shown = Client("show " + Created() + DirectoryOption(), CommandTimeout);

                _readProtected = Client("field " + Created() + " Password" + DirectoryOption(), CommandTimeout);
                _rotated = Client("update " + Created() + " --password" + DirectoryOption(), CommandTimeout, Rotated);
                _readRotated = Client(
                    "field " + Created() + " Password" + DirectoryOption(), CommandTimeout);

                _entryAccess = Client(
                    "access --entry " + Created() + DirectoryOption(), CommandTimeout);
                _rootAccess = Client("access --group root" + DirectoryOption(), CommandTimeout);

                // The lost update, through the command line: a write under the tag a read printed
                // goes ahead, and a second under the same tag, which that write has made stale,
                // is refused and writes nothing.
                _tagRead = Client(
                    "show " + Created() + " -o json" + DirectoryOption(), CommandTimeout);
                var read = TagIn(_tagRead);
                _conditioned = Client(
                    "update " + Created() + " --username \"" + Conditioned + "\" --if-match " + Argument(read) +
                    DirectoryOption(),
                    CommandTimeout);
                _stale = Client(
                    "update " + Created() + " --username \"" + Overtaken + "\" --if-match " + Argument(read) +
                    DirectoryOption(),
                    CommandTimeout);
                _afterConditions = Client("show " + Created() + DirectoryOption(), CommandTimeout);

                // The client's own renewal, through the real dialog, which ends in the client
                // giving up the certificate it renewed from: the two routes the Python client had
                // only ever met in its stand-in. Everything after this runs on the new identity.
                _renewed = RenewAndApprove(driver);
                _renewedIdentity = Client("identity" + DirectoryOption(), CommandTimeout);
                _renewedWhoami = Client("whoami" + DirectoryOption(), CommandTimeout);
                _renewedStatus = Client("status" + DirectoryOption(), CommandTimeout);

                // The entry the client made is the only one there is, so it is the one the list
                // shows first. While its dialog is open a write to it is one that dialog's OK
                // would take back, so the gate turns it away, and Escape then leaves the entry
                // as it was.
                var dialog = driver.OpenEntryDialog();
                _busy = Client("update " + Created() + " --password" + DirectoryOption(), CommandTimeout, TurnedAway);
                driver.CloseDialog(dialog);
                _afterBusy = Client(
                    "field " + Created() + " Password" + DirectoryOption(), CommandTimeout);

                driver.LockWorkspace();
                if (!Logged(keePass, LockedLine, LockTimeout))
                {
                    _notLocked = "KeePass was showing " + NativeWindows.Titles(keePass.Process) +
                                 Environment.NewLine + driver.Diagnostics;
                }

                _locked = Client("status" + DirectoryOption(), CommandTimeout);
            }

            _exited = driver.ShutDown();
            _pluginLog = keePass.ReadPluginLog();

            TestContext.Out.WriteLine("Plugin log:");
            TestContext.Out.WriteLine(_pluginLog);
            TestContext.Out.WriteLine(driver.Diagnostics);
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            if (_session != null)
            {
                _session.Dispose();
            }
        }

        [Test]
        public void The_client_pairs_through_an_invitation_from_the_tab()
        {
            Assert.That(_approvalText, Does.Contain(Name), "the approval dialog does not name the client");
            Assert.That(_paired.ExitCode, Is.Zero, _paired.ToString());
            Assert.That(_paired.Output, Does.Contain("paired as CN=" + Name));
            Assert.That(_paired.Output, Does.Contain("profiles approved: " + Profile));
        }

        [Test]
        public void The_identity_the_plugin_exported_is_one_the_client_can_read()
        {
            // The PKCS#12 half, which no other tier holds: written by Bouncy Castle's writer and
            // read by `cryptography`, then converted to the PEM `ssl` loads.
            Assert.That(File.Exists(Paths.Join(_identity, "identity.pem")), Is.True, _paired.ToString());
            Assert.That(File.Exists(Paths.Join(_identity, "client.json")), Is.True, _paired.ToString());
        }

        [Test]
        public void The_status_route_answers_the_paired_client()
        {
            Assert.That(_status, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_status.ExitCode, Is.Zero, _status.ToString());
            Assert.That(_status.Output, Does.Contain("serving database"));
        }

        [Test]
        public void The_gate_names_the_client_by_the_key_the_client_works_out_for_itself()
        {
            // The client takes SHA-256 over the certificate it stored, and the gate over the one
            // the record is keyed by. Three printings of one key, or the operator's audit names a
            // client the person running it cannot find.
            Assert.That(_gateWhoami, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_storedIdentity.ExitCode, Is.Zero, _storedIdentity.ToString());
            Assert.That(_gateWhoami.ExitCode, Is.Zero, _gateWhoami.ToString());

            var paired = KeyIn(_paired);
            Assert.That(paired, Does.Match("^[0-9a-f]{64}$"), _paired.ToString());
            Assert.That(KeyIn(_storedIdentity), Is.EqualTo(paired), _storedIdentity.ToString());
            Assert.That(KeyIn(_gateWhoami), Is.EqualTo(paired), _gateWhoami.ToString());

            // And the client key the client stored is the key the pairing's answer handed over: the
            // key the gate names it by, and never the certificate's own.
            var client = ClientKeyIn(_storedIdentity);
            Assert.That(client, Does.Match("^[0-9a-f]{64}$"), _storedIdentity.ToString());
            Assert.That(client, Is.Not.EqualTo(paired), _storedIdentity.ToString());
            Assert.That(ClientKeyIn(_gateWhoami), Is.EqualTo(client), _gateWhoami.ToString());
        }

        [Test]
        public void The_client_renews_through_the_dialog_and_gives_up_the_certificate_it_renewed_from()
        {
            // `renew` and `revoke_certificate` against the real plugin: the new identity is stored,
            // it is admitted, and the old one was given up, which the client only reports as done
            // once the gate has confirmed it.
            Assert.That(_renewed, Is.Not.Null, "the client never paired, so nothing was renewed");
            Assert.That(_renewed.ExitCode, Is.Zero, _renewed.ToString());
            Assert.That(_renewed.Output, Does.Contain("renewed CN=" + Name));

            Assert.That(_renewedIdentity.ExitCode, Is.Zero, _renewedIdentity.ToString());
            Assert.That(KeyIn(_renewedIdentity), Is.Not.Null.And.Not.EqualTo(KeyIn(_storedIdentity)),
                "a new certificate is a new key");
            Assert.That(KeyIn(_renewed), Is.EqualTo(KeyIn(_renewedIdentity)), "and it is the one stored");

            // The same client under a new certificate: the client key the client stored is the key
            // the renewal's answer handed over, which the gate copied into the new record from the
            // record that asked, so the key it was paired under.
            Assert.That(_renewedWhoami.ExitCode, Is.Zero, _renewedWhoami.ToString());
            var client = ClientKeyIn(_storedIdentity);
            Assert.That(ClientKeyIn(_renewedIdentity), Is.EqualTo(client), _renewedIdentity.ToString());
            Assert.That(ClientKeyIn(_renewedWhoami), Is.EqualTo(client), _renewedWhoami.ToString());
            Assert.That(KeyIn(_renewedWhoami), Is.EqualTo(KeyIn(_renewed)), _renewedWhoami.ToString());
            Assert.That(_renewedStatus.ExitCode, Is.Zero, "the new identity is admitted: " + _renewedStatus);
            Assert.That(_renewed.Errors, Does.Not.Contain("still admitted"), "the old one was given up");
        }

        [Test]
        public void The_client_key_the_client_stored_is_the_key_its_admission_record_carries()
        {
            // Read out of the file once KeePass has gone, since the record is what names the
            // client. The record the pairing wrote went when the client gave its certificate up, so
            // the record left is the renewed record, which carries the key copied from it: the key
            // stored at pairing and again at the renewal.
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly");
            Assert.That(_renewedIdentity, Is.Not.Null, "the client never paired, so nothing was renewed");
            Assert.That(_renewedIdentity.ExitCode, Is.Zero, _renewedIdentity.ToString());

            var renewed = KeyIn(_renewedIdentity);
            var record = _session.KeePass.ReadAdmissions()
                .SingleOrDefault(admitted => admitted.AdmissionKey == renewed);
            Assert.That(record, Is.Not.Null, "the renewed certificate is admitted in the file");
            Assert.That(ClientKeyIn(_storedIdentity), Is.EqualTo(record.ClientKey), _storedIdentity.ToString());
            Assert.That(ClientKeyIn(_renewedIdentity), Is.EqualTo(record.ClientKey), _renewedIdentity.ToString());
        }

        [Test]
        public void The_gate_names_the_profiles_that_count_for_the_client()
        {
            Assert.That(_gateWhoami, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_gateWhoami.Output, Does.Contain("subject:          CN=" + Name));
            Assert.That(_gateWhoami.Output, Does.Contain("profiles:         " + Profile));
            Assert.That(_gateWhoami.Output, Does.Contain("removed profiles: none"));
        }

        [Test]
        public void An_entry_the_client_creates_is_listed()
        {
            Assert.That(_added, Is.Not.Null, "the client never paired, so the command did not run");
            Assert.That(_added.ExitCode, Is.Zero, _added.ToString());
            Assert.That(Created(), Does.Match("^[0-9A-F]{32}$"), _added.ToString());

            Assert.That(_listed.ExitCode, Is.Zero, _listed.ToString());
            Assert.That(_listed.Output, Does.Contain(Created() + "  " + Title));
        }

        [Test]
        public void The_entry_reads_back_through_the_gate()
        {
            Assert.That(_shown, Is.Not.Null, "the client never paired, so the command did not run");
            Assert.That(_shown.ExitCode, Is.Zero, _shown.ToString());
            Assert.That(_shown.Output, Does.Contain("uuid:  " + Created()));
            Assert.That(_shown.Output, Does.Contain("Title: " + Title));
            Assert.That(_shown.Output, Does.Contain("UserName: " + User));
            Assert.That(_shown.Output, Does.Contain("Password: " + Stored + " (protected)"),
                "the rule grants protected, so the value arrives rather than being withheld");
        }

        [Test]
        public void A_protected_value_reads_through_the_field_route()
        {
            Assert.That(_readProtected, Is.Not.Null, "the client never paired, so the command did not run");
            Assert.That(_readProtected.ExitCode, Is.Zero, _readProtected.ToString());
            Assert.That(_readProtected.Output.Trim(), Is.EqualTo(Stored));
        }

        [Test]
        public void A_password_the_client_changes_reads_back_as_the_new_one()
        {
            Assert.That(_rotated, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_rotated.ExitCode, Is.Zero, _rotated.ToString());
            Assert.That(_readRotated.ExitCode, Is.Zero, _readRotated.ToString());
            Assert.That(_readRotated.Output.Trim(), Is.EqualTo(Rotated));
        }

        [Test]
        public void The_gate_reports_the_client_s_access_at_the_entry_and_at_the_root()
        {
            // The rule is on the root and nothing below it overrides it, so the entry inherits it
            // whole: one line for the one profile the client holds, and the line after it for the
            // node's own box, which neither node ticks.
            Assert.That(_entryAccess, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_entryAccess.ExitCode, Is.Zero, _entryAccess.ToString());
            Assert.That(Lines(_entryAccess), Is.EqualTo(new[] { Mask + "  " + Profile, "not sealed" }));

            Assert.That(_rootAccess.ExitCode, Is.Zero, _rootAccess.ToString());
            Assert.That(Lines(_rootAccess), Is.EqualTo(new[] { Mask + "  " + Profile, "not sealed" }));
        }

        /// <summary>
        /// Every line a command printed, whichever line ending it was written with.
        /// </summary>
        private static string[] Lines(Run run)
        {
            return run.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }

        [Test]
        public void A_write_under_the_tag_it_read_goes_ahead_and_one_under_a_stale_tag_changes_nothing()
        {
            Assert.That(_tagRead, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_tagRead.ExitCode, Is.Zero, _tagRead.ToString());
            Assert.That(TagIn(_tagRead), Does.Match("^\"[0-9a-f]{32}\"$"), "the tag, quotes and all");

            Assert.That(_conditioned.ExitCode, Is.Zero, _conditioned.ToString());

            Assert.That(_stale.ExitCode, Is.EqualTo(1), _stale.ToString());
            Assert.That(_stale.Errors, Does.Contain("PreconditionFailed: "), _stale.ToString());
            Assert.That(_stale.Errors, Does.Contain("412"), _stale.ToString());

            Assert.That(_afterConditions.ExitCode, Is.Zero, _afterConditions.ToString());
            Assert.That(_afterConditions.Output, Does.Contain("UserName: " + Conditioned),
                "the write under the current tag landed, and the stale one wrote nothing over it");
        }

        [Test]
        public void A_write_under_an_open_entry_dialog_is_refused_as_busy_and_changes_nothing()
        {
            Assert.That(_busy, Is.Not.Null, "the client never paired, so the command did not run");
            Assert.That(_busy.ExitCode, Is.EqualTo(1), _busy.ToString());
            Assert.That(_busy.Errors, Does.Contain("GateBusy: "), _busy.ToString());

            Assert.That(_afterBusy.ExitCode, Is.Zero, _afterBusy.ToString());
            Assert.That(_afterBusy.Output.Trim(), Is.EqualTo(Rotated), "the refused write wrote nothing");
        }

        [Test]
        public void A_locked_KeePass_is_met_as_a_locked_database()
        {
            Assert.That(_locked, Is.Not.Null,
                "the client never paired, so the command did not run");
            Assert.That(_notLocked, Is.Null, "The plugin never reported the lock. " + _notLocked);
            Assert.That(_locked.ExitCode, Is.EqualTo(1), _locked.ToString());
            Assert.That(_locked.Errors, Does.Contain("DatabaseLocked: "), _locked.ToString());
        }

        [Test]
        public void KeePass_shut_down_by_itself_afterwards()
        {
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly: something was still holding it, or it ended with an error.");
        }

        [Test]
        public void The_only_thing_reported_was_the_write_this_test_turned_away()
        {
            // Once, for that write: filtering the phrase alone would also pass a session in which
            // every write was refused as busy, which is the failure the writes above exist to see.
            // The stale write's refusal is logged as well, once, for the same reason.
            var failures = LiveSession.FailuresIn(_pluginLog);
            var busy = failures.Where(line => line.Contains(BusyLine)).ToArray();
            var stale = failures.Where(line => line.Contains(PreconditionLine)).ToArray();
            var unexpected = failures.Except(busy).Except(stale).ToArray();

            Assert.That(busy, Has.Length.EqualTo(1), _pluginLog);
            Assert.That(stale, Has.Length.EqualTo(1), _pluginLog);
            Assert.That(unexpected, Is.Empty, string.Join(Environment.NewLine, unexpected));
        }

        /// <summary>The identity to use, as every command after pairing names it.</summary>
        private string DirectoryOption()
        {
            return " --directory \"" + _identity + "\"";
        }

        /// <summary>The identifier `add` printed, which is the whole of what it prints.</summary>
        private string Created()
        {
            return _added == null ? string.Empty : _added.Output.Trim();
        }

        /// <summary>The admission key a command printed, on the line that names it.</summary>
        private static string KeyIn(Run run)
        {
            return Printed(run, "admission key:");
        }

        /// <summary>The client key a command printed, on the line that names it.</summary>
        private static string ClientKeyIn(Run run)
        {
            return Printed(run, "client key:");
        }

        /// <summary>The `etag` a command printed under `-o json`, or null when it printed none.</summary>
        private static string TagIn(Run run)
        {
            if (run == null || run.ExitCode != 0)
            {
                return null;
            }

            var tag = Newtonsoft.Json.Linq.JObject.Parse(run.Output)["etag"];
            return tag == null ? null : (string)tag;
        }

        /// <summary>
        /// A tag as one argument, quotes and all: each quote inside escaped, and the whole in quotes.
        /// </summary>
        /// <remarks>
        /// That is not the whole of the rules a Windows program reads its command line with, which
        /// also give a backslash before a quote a meaning of its own. A tag is hex digits between
        /// quotes and holds no backslash, so here it is all they ask.
        /// </remarks>
        private static string Argument(string tag)
        {
            return "\"" + (tag ?? string.Empty).Replace("\"", "\\\"") + "\"";
        }

        /// <summary>
        /// The text a command printed after a label at the start of a line, or null.
        /// </summary>
        private static string Printed(Run run, string label)
        {
            var line = run.Output
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(each => each.StartsWith(label, StringComparison.Ordinal));

            return line == null ? null : line.Substring(label.Length).Trim();
        }

        /// <summary>Phase 0, on the real tab: the operator invites somebody and reads out the token.</summary>
        private void InviteFromTheTab(KeePassDriver driver)
        {
            var dialog = driver.OpenDatabaseSettings();
            Assert.That(driver.SelectGateTab(dialog), Is.Not.Null, "The KPG tab is missing, so nobody can be invited.");
            Assert.That(driver.SelectPage(dialog, GateTab.ClientsPageText), Is.Not.Null,
                "The clients page is missing, so nobody can be invited.");

            Assert.That(driver.PressButton(dialog, GateTab.InviteButtonText), Is.True, driver.Diagnostics);
            _token = driver.ValueOf(dialog, GateTab.InvitationBoxName);

            // With OK, which keeps the code: closing the dialog any other way takes it back.
            Assert.That(driver.AcceptDialog(dialog), Is.True, driver.Diagnostics);
        }

        /// <summary>
        /// Phase 4, for real. The command line waits for the operator's answer, so it runs as its
        /// own process while this thread waits for the dialog and presses Approve.
        /// </summary>
        private Run PairAndApprove(KeePassDriver driver, int port)
        {
            var arguments = "pair --port " + port + " --name " + Name + " --profile-name " + Profile + DirectoryOption();

            using (var pairing = ReferenceClient.Start("pykeepassgate " + arguments))
            {
                var output = pairing.StandardOutput.ReadToEndAsync();
                var errors = pairing.StandardError.ReadToEndAsync();

                pairing.StandardInput.WriteLine(_token);
                pairing.StandardInput.Close();

                try
                {
                    var approval = driver.WaitForWindow("asking to pair", DialogTimeout);
                    if (approval == null)
                    {
                        var gone = ReferenceClient.Finish(pairing, output, errors, TimeSpan.FromSeconds(5));
                        Assert.Fail("The approval dialog never appeared. The client reported: " + gone + " " +
                                    driver.Diagnostics);
                    }

                    _approvalText = Uia.Describe(approval, ControlType.Text);
                    Assert.That(driver.PressButton(approval, GateTab.ApproveButtonName), Is.True, driver.Diagnostics);

                    return ReferenceClient.Finish(pairing, output, errors, CommandTimeout);
                }
                finally
                {
                    ReferenceClient.End(pairing);
                }
            }
        }

        /// <summary>
        /// The client's renewal, for real: the command line waits for the operator's answer, so it
        /// runs as its own process while this thread waits for the dialog and presses Approve.
        /// </summary>
        private Run RenewAndApprove(KeePassDriver driver)
        {
            using (var renewing = ReferenceClient.Start("pykeepassgate renew" + DirectoryOption()))
            {
                var output = renewing.StandardOutput.ReadToEndAsync();
                var errors = renewing.StandardError.ReadToEndAsync();
                renewing.StandardInput.Close();

                try
                {
                    var approval = driver.WaitForWindow("asking to renew", DialogTimeout);
                    if (approval == null)
                    {
                        var gone = ReferenceClient.Finish(renewing, output, errors, TimeSpan.FromSeconds(5));
                        Assert.Fail("The renewal dialog never appeared. The client reported: " + gone + " " +
                                    driver.Diagnostics);
                    }

                    Assert.That(driver.PressButton(approval, GateTab.ApproveButtonName), Is.True, driver.Diagnostics);

                    return ReferenceClient.Finish(renewing, output, errors, CommandTimeout);
                }
                finally
                {
                    ReferenceClient.End(renewing);
                }
            }
        }

        /// <summary>One command of the command line, from start to exit.</summary>
        private static Run Client(string arguments, TimeSpan timeout, string input = null)
        {
            return ReferenceClient.Execute("pykeepassgate " + arguments, timeout, input);
        }

        private static bool Logged(ThrowawayKeePass keePass, string marker, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                if (keePass.ReadPluginLog().Contains(marker))
                {
                    return true;
                }

                Thread.Sleep(250);
            }

            return false;
        }
    }
}
