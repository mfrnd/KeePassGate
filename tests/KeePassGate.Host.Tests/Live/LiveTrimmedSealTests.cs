using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Spec;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// A store whose ledger of replaced entries was lost over versions' lists it had trimmed,
    /// sealed again in a real KeePass, `STORE.md` §617 and §625: the seal's dialog counts the
    /// deletion records of versions nothing answers and the rules that refuse for them, and the
    /// seal writes each of those rules granting nothing, which the gate answers at an entry the
    /// rule reaches.
    /// </summary>
    /// <remarks>
    /// **What no other tier shows**: the seal's dialog, in a real KeePass's window, over a store
    /// the plugin wrote: the root's rule for the client's profile set three times, the store
    /// compacted, the rule set once more, so that its standing version names only the version it
    /// replaced, and the ledger deleted for good with a deletion record, each before KeePass opens
    /// the file, since a running KeePass overwrites what is written underneath it.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveTrimmedSealTests
    {
        private const string Profile = "ops";

        private static readonly TimeSpan DialogTimeout = TimeSpan.FromSeconds(60);

        private LiveSession _session;
        private LiveReply _beforeSealing;
        private string _headline;
        private bool _sealDialogAppeared;
        private List<string> _rows = new List<string>();
        private LiveReply _afterOk;
        private string _entry;
        private LiveReply _entryAfterOk;
        private bool _entryInFile;
        private bool _exited;
        private bool _fileHoldsAnEmptyRule;
        private string _pluginLog;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(true);
            var keePass = _session.KeePass;

            using (var admitted = keePass.IssueClientCertificate("agent-fictitious"))
            {
                keePass.Admit(admitted, Profile);
                keePass.Grant((Profile, "R"));
                keePass.Grant((Profile, "RL"));
                keePass.Grant((Profile, "R"));
                keePass.ChangeTheStore(database => Compact(DatabaseAuthority.Store(database)));
                keePass.Grant((Profile, "RL"));
                keePass.ChangeTheStore(database =>
                {
                    var ledger = database.RootGroup.GetEntries(true)
                        .Single(found => found.Strings.ReadSafe(StoreFormat.KindField) == StoreKinds.Replaced);
                    ledger.ParentGroup.Entries.Remove(ledger);
                    database.DeletedObjects.Add(new PwDeletedObject(ledger.Uuid, DateTime.UtcNow));

                    // An entry under the root, which the root's rule alone reaches.
                    var entry = new PwEntry(true, true);
                    entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
                    database.RootGroup.AddEntry(entry, true);
                    _entry = entry.Uuid.ToHexString();
                });

                var driver = KeePassDriver.Start(keePass);
                LivePairingTests.WaitUntilServing(keePass, driver);

                _beforeSealing = Ask(keePass, admitted);

                var dialog = driver.OpenDatabaseSettings();
                Assert.That(dialog, Is.Not.Null, "The database settings dialog never opened. " + driver.Diagnostics);
                Assert.That(driver.SelectGateTab(dialog), Is.Not.Null, driver.Diagnostics);
                Assert.That(driver.SelectPage(dialog, GateTab.AuthorityPageText), Is.Not.Null, driver.Diagnostics);
                _headline = driver.TextStartingWith(dialog, "The store of this database is ");

                Assert.That(LiveSealTests.Press(dialog, GateTab.SealButtonText), Is.True, driver.Diagnostics);
                var sealDialog = driver.WaitForWindowById(GateTab.SealFormName, DialogTimeout);
                _sealDialogAppeared = sealDialog != null;
                Assert.That(sealDialog, Is.Not.Null,
                    "No dialog appeared after Seal store again. Windows: " + NativeWindows.Titles(keePass.Process) +
                    Environment.NewLine + driver.Diagnostics + Environment.NewLine + keePass.ReadPluginLog());

                _rows = Rows(sealDialog);
                Assert.That(driver.PressButton(sealDialog, GateTab.SealConfirmButtonText), Is.True, driver.Diagnostics);
                Assert.That(driver.WaitForWindowToClose(GateTab.SealFormName, DialogTimeout), Is.True,
                    "The seal's dialog was still open after Seal again. " + driver.Diagnostics);
                Assert.That(driver.AcceptDialog(dialog), Is.True, driver.Diagnostics);

                _afterOk = WaitForServing(keePass, admitted);
                _entryAfterOk = LiveGateClient.Get(keePass.Port, keePass.NewGateName(), admitted, "/entries/" + _entry + "/access");
                driver.Save();
                _exited = driver.ShutDown();
                TestContext.Out.WriteLine(driver.Diagnostics);
            }

            _fileHoldsAnEmptyRule = keePass.FileHolds(StoreKinds.Version, StoreKinds.Doc, "row:");
            _entryInFile = keePass.ReadEntries().Any(entry => entry.Uuid.ToHexString() == _entry);
            _pluginLog = keePass.ReadPluginLog();
            TestContext.Out.WriteLine("Rows of the seal's dialog:");
            foreach (var row in _rows)
            {
                TestContext.Out.WriteLine(row);
            }

            TestContext.Out.WriteLine("Plugin log:");
            TestContext.Out.WriteLine(_pluginLog);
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
        public void Before_the_seal_the_client_is_answered_that_the_store_is_stopped()
        {
            Assert.That(_beforeSealing.Status, Is.EqualTo(503), _beforeSealing.Failure ?? _beforeSealing.Body);
            Assert.That(_beforeSealing.Body, Does.Contain("\"stopped\""));
            Assert.That(_headline, Is.EqualTo(AuthorityDescription.HeldBackHeadline(StoreWords.Stopped)));
        }

        [Test]
        public void The_seal_s_dialog_counts_the_deletion_records_of_versions_and_the_rule_that_grants_nothing()
        {
            Assert.That(_sealDialogAppeared, Is.True);
            var rows = string.Join(Environment.NewLine, _rows);
            Assert.That(_rows, Has.Some.StartsWith(SealRows.Ledger + " | " + SealRows.Lost + " | "), rows);
            Assert.That(
                _rows,
                Has.Some.Match("^" + Regex.Escape(SealRows.Ledger) + @" \| [0-9][0-9,.]* deletion records? of (a version|versions) \| "
                               + Regex.Escape(SealRows.GrantNothingLine(1)) + "$"),
                rows);
            Assert.That(_rows, Has.Some.StartsWith(SealRows.RuleOfAProfile + " | ").And.EndsWith(" | " + SealRows.EmptyRule), rows);
        }

        [Test]
        public void After_OK_the_client_is_served_and_the_file_holds_the_rule_granting_nothing()
        {
            Assert.That(_afterOk.Status, Is.EqualTo(200), _afterOk.Failure ?? _afterOk.Body);
            Assert.That(_fileHoldsAnEmptyRule, Is.True, "the file holds the version granting nothing");
        }

        [Test]
        public void After_OK_the_rule_grants_nothing_at_an_entry_it_reaches()
        {
            // The gate answers what a client may do at an entry with the same 404 as an entry that
            // is not there, so the file is asked whether the entry is.
            Assert.That(_entryInFile, Is.True, "the entry is in the file");
            Assert.That(_entryAfterOk, Is.Not.Null, "the gate was asked");
            Assert.That(_entryAfterOk.Status, Is.EqualTo(404), _entryAfterOk.Failure ?? _entryAfterOk.Body);
        }

        [Test]
        public void KeePass_shut_down_by_itself_afterwards()
        {
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly after the seal.");
        }

        [Test]
        public void Nothing_was_reported_but_the_stop()
        {
            var unexpected = LiveSession.FailuresIn(_pluginLog)
                .Where(line => !line.Contains("not serving a database whose store is stopped"))
                .ToArray();

            Assert.That(unexpected, Is.Empty, string.Join(Environment.NewLine, unexpected));
        }

        /// <summary>The compaction alone, composed over the store as it stands and written.</summary>
        private static void Compact(IGateStore store)
        {
            StoreAct compaction;
            using (var reading = store.Read())
            {
                string refused;
                compaction = CompactActs.Compact(reading, out refused);
                Assert.That(compaction, Is.Not.Null, refused);
            }

            try
            {
                var done = store.Write(new[] { compaction });
                Assert.That(done.Taken, Is.True, done.Reason);
            }
            finally
            {
                compaction.Forget();
            }
        }

        private static LiveReply Ask(ThrowawayKeePass keePass, X509Certificate2 certificate)
        {
            return LiveGateClient.Get(keePass.Port, keePass.NewGateName(), certificate, GateOperations.StatusPath);
        }

        /// <summary>The client's answer once the store serves again after OK, or the last answer at the deadline.</summary>
        private static LiveReply WaitForServing(ThrowawayKeePass keePass, X509Certificate2 certificate)
        {
            var deadline = DateTime.UtcNow + DialogTimeout;
            var reply = Ask(keePass, certificate);
            while (reply.Status != 200 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(250);
                reply = Ask(keePass, certificate);
            }

            return reply;
        }

        /// <summary>Each row of the seal's list, its cells joined by a bar.</summary>
        private static List<string> Rows(AutomationElement sealDialog)
        {
            var list = Uia.ById(sealDialog, GateTab.SealListName);
            if (list == null)
            {
                return new List<string> { "no list called " + GateTab.SealListName };
            }

            var items = list.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataItem));
            var rows = new List<string>();
            foreach (AutomationElement item in items)
            {
                var cells = item.FindAll(TreeScope.Children, Condition.TrueCondition);
                rows.Add(cells.Count == 0
                    ? Uia.Name(item)
                    : string.Join(" | ", cells.Cast<AutomationElement>().Select(Uia.Name)));
            }

            return rows;
        }
    }
}
