using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using KeePassGate.Authority;
using KeePassGate.Gate;
using KeePassGate.Spec;
using KeePassGate.Store;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// The store chooser, `STORE.md` §649, raised by a real synchronize in a real KeePass, and
    /// answered through its own buttons.
    /// </summary>
    /// <remarks>
    /// **Two copies of one file, each with a first authority of its own and a client of its own**,
    /// which is what two machines holding one database leave behind when each operator pressed
    /// Create before the copies met: each copy draws a store key of its own, so the merge leaves
    /// records under two keys standing, and nothing is served until one store is kept. Both are
    /// written before KeePass starts, as `LiveAuthorityChooserTests` writes its copies, and the
    /// other copy is merged in from the menu an operator uses, File, Synchronize, Synchronize with
    /// File.
    ///
    /// **The gate keys are read while each copy holds one store**, for the reason the authority
    /// chooser's fixture gives.
    ///
    /// **The choice is saved by the test, not by the choice**: the chooser marks the database
    /// changed and leaves saving to the operator, so the file is read once with the choice made
    /// and again after the save.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveStoreChooserTests
    {
        /// <summary>The second copy, beside the copy KeePass opens.</summary>
        private const string OtherCopy = "other-copy.kdbx";

        /// <summary>
        /// The profile each copy's client is admitted for. The status route asks for no grant.
        /// </summary>
        private const string Profile = "ops";

        /// <summary>
        /// The mark KeePass puts in the main window's title while the database holds changes nobody
        /// has saved.
        /// </summary>
        private const string UnsavedMark = "* - ";

        private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan DialogTimeout = TimeSpan.FromSeconds(60);

        private LiveSession _session;
        private string _ours;
        private string _ourKey;
        private string _theirKey;

        private LiveReply _beforeSynchronizing;
        private bool _chooserAppeared;
        private int _rows;
        private LiveReply _oursWhileChoosing;
        private LiveReply _theirsWhileChoosing;
        private string _described;
        private LiveReply _oursAfterKeeping;
        private LiveReply _theirsOnTheirOwnName;
        private LiveReply _theirsOnOurName;
        private string _titleAfterKeeping;
        private StoreState _fileAfterKeeping;
        private string _titleAfterSaving;
        private string _keptInTheFile;
        private bool _keepRecordRestated;
        private bool _exited;
        private string _pluginLog;
        private string _audit;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(false);
            var keePass = _session.KeePass;

            // Taken before either copy has an authority, so that each makes a store of its own.
            var other = keePass.CopyDatabase(OtherCopy);

            _ours = keePass.CreateAuthority(keePass.DatabasePath);
            keePass.CreateAuthority(other);
            _ourKey = keePass.ReadStore(keePass.DatabasePath, reading => reading.InForce.Key.Name);
            _theirKey = keePass.ReadStore(other, reading => reading.InForce.Key.Name);
            TestContext.Out.WriteLine("this copy's store key: " + _ourKey + ", the other copy's: " + _theirKey);

            var ourGate = GateKeyOf(keePass, keePass.DatabasePath);
            var theirGate = GateKeyOf(keePass, other);

            using (var ourClient = keePass.IssueClientCertificate(keePass.DatabasePath, "agent-this-copy"))
            using (var theirClient = keePass.IssueClientCertificate(other, "agent-other-copy"))
            {
                keePass.Admit(keePass.DatabasePath, ourClient, Profile);
                keePass.Admit(other, theirClient, Profile);

                var driver = KeePassDriver.Start(keePass);
                WaitForLog(keePass, driver, "serving a database with authority " + CertificateDigest.Shorten(_ours),
                    "The plugin never reported serving the copy KeePass was started with.");

                _beforeSynchronizing = Ask(keePass, ourGate, ourClient);

                driver.Synchronize(other);

                var chooser = driver.WaitForWindowById(GateTab.StoreChooserFormName, DialogTimeout);
                _chooserAppeared = chooser != null;
                Assert.That(chooser, Is.Not.Null,
                    "No store chooser appeared after the synchronize. Windows: " + NativeWindows.Titles(keePass.Process) +
                    Environment.NewLine + driver.Diagnostics + Environment.NewLine + keePass.ReadPluginLog());

                // Both while it is open and before anything is chosen: each store's authority
                // answers its own client, and neither is served.
                _oursWhileChoosing = Ask(keePass, ourGate, ourClient);
                _theirsWhileChoosing = Ask(keePass, theirGate, theirClient);

                _rows = new[] { _ourKey, _theirKey }.Count(key => Listed(driver, chooser, key));
                _described = driver.SelectStore(chooser, _ourKey.Substring(0, 8));
                Assert.That(driver.PressButton(chooser, GateTab.KeepStoreButtonText), Is.True, driver.Diagnostics);
                Assert.That(driver.WaitForWindowToClose(GateTab.StoreChooserFormName, DialogTimeout), Is.True,
                    "The store chooser was still open after Keep this store. " + driver.Diagnostics);

                WaitForLog(keePass, driver, "store " + CertificateDigest.Shorten(_ourKey) + " kept",
                    "The plugin never reported keeping the store that was chosen.");

                _oursAfterKeeping = Ask(keePass, ourGate, ourClient);
                _theirsOnTheirOwnName = Ask(keePass, theirGate, theirClient);
                _theirsOnOurName = Ask(keePass, ourGate, theirClient);

                _titleAfterKeeping = WaitForTitle(driver, true);
                _fileAfterKeeping = keePass.ReadStore(keePass.DatabasePath, reading => reading.State);

                driver.Save();
                _titleAfterSaving = WaitForTitle(driver, false);

                _exited = driver.ShutDown();
                TestContext.Out.WriteLine(driver.Diagnostics);
            }

            _keptInTheFile = keePass.ReadStore(keePass.DatabasePath, reading => reading.State == StoreState.Whole ? reading.InForce.Key.Name : reading.State.ToString());
            _keepRecordRestated = keePass.ReadStore(keePass.DatabasePath, reading =>
                reading.InForce != null
                && reading.InForce.Records.Any(record => record.Is(StoreKinds.Kept) && record.Form.Member(StoreKinds.Key) == _theirKey)
                && reading.InForce.Restated().Any(item => item.Kind == StoreKinds.Kept && item.Members.Any(member => member.Value == _theirKey)));

            _pluginLog = keePass.ReadPluginLog();
            _audit = File.Exists(keePass.AuditPath) ? File.ReadAllText(keePass.AuditPath) : string.Empty;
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
        public void The_copy_KeePass_opened_was_served_before_the_synchronize()
        {
            Assert.That(_beforeSynchronizing.Status, Is.EqualTo(200),
                FailureOrBody(_beforeSynchronizing));
        }

        [Test]
        public void The_synchronize_raised_the_store_chooser_over_the_main_window_with_a_row_for_each_store()
        {
            Assert.That(_chooserAppeared, Is.True);
            Assert.That(_rows, Is.EqualTo(2));
        }

        [Test]
        public void While_it_was_open_both_clients_were_told_the_store_is_split()
        {
            foreach (var reply in new[] { _oursWhileChoosing, _theirsWhileChoosing })
            {
                Assert.That(reply.Status, Is.EqualTo(503), FailureOrBody(reply));
                Assert.That(reply.Body, Does.Contain(StoreWords.Split));
            }
        }

        [Test]
        public void The_dialog_described_the_store_that_was_kept()
        {
            Assert.That(_described, Does.StartWith(_ourKey.Substring(0, 16)), "Keep this store keeps what the box below the list describes");
            Assert.That(_described, Does.Contain(_ours));
        }

        [Test]
        public void Keeping_this_copy_s_store_serves_it_at_once()
        {
            Assert.That(_oursAfterKeeping.Status, Is.EqualTo(200),
                FailureOrBody(_oursAfterKeeping));
        }

        [Test]
        public void The_other_copy_s_client_is_refused_at_the_handshake()
        {
            // On its own name nothing answers for an authority no store serves; on ours, the
            // store kept admits no client of the store set aside.
            Assert.That(_theirsOnTheirOwnName.Answered, Is.False,
                FailureOrBody(_theirsOnTheirOwnName));
            Assert.That(_theirsOnOurName.Status, Is.EqualTo(401), FailureOrBody(_theirsOnOurName));
        }

        [Test]
        public void The_choice_marked_the_database_changed_and_did_not_save_it()
        {
            Assert.That(_titleAfterKeeping, Does.Contain(UnsavedMark), "KeePass's title bar was '" + _titleAfterKeeping + "'");
            Assert.That(_fileAfterKeeping, Is.EqualTo(StoreState.Split), "the file on disk is split until the operator saves");
        }

        [Test]
        public void The_operator_s_save_writes_the_keep_record_and_the_summary_entry_restating_it()
        {
            Assert.That(_keptInTheFile, Is.EqualTo(_ourKey), "after the save KeePass's title bar was '" + _titleAfterSaving + "'");
            Assert.That(_keepRecordRestated, Is.True);
        }

        [Test]
        public void The_log_and_the_audit_have_their_lines()
        {
            Assert.That(_pluginLog, Does.Contain("store " + CertificateDigest.Shorten(_ourKey) + " kept, keys set aside: 1"));
            Assert.That(_audit, Does.Contain("\"" + KeePassGate.Audit.AuditEntry.Kept + "\""));
            Assert.That(_audit, Does.Contain("\"" + CertificateDigest.Shorten(_theirKey) + "\""), "the line names the key set aside");
        }

        [Test]
        public void KeePass_shut_down_by_itself_afterwards()
        {
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly: something was still holding it, or it ended with an error.");
            Assert.That(_pluginLog, Does.Contain("stopped listening"));
        }

        [Test]
        public void Nothing_was_reported_but_the_split_store_and_the_refused_certificate()
        {
            var unexpected = LiveSession.FailuresIn(_pluginLog)
                .Where(line => !line.Contains(StoreWords.Split))
                .Where(line => !line.Contains("refused a certificate that does not chain to"))
                .ToArray();

            Assert.That(unexpected, Is.Empty, string.Join(Environment.NewLine, unexpected));
        }

        /// <summary>Whether the store chooser lists the store under this key.</summary>
        private static bool Listed(KeePassDriver driver, System.Windows.Automation.AutomationElement chooser, string key)
        {
            try
            {
                var shown = driver.SelectStore(chooser, key.Substring(0, 8));
                return shown != null && shown.StartsWith(key.Substring(0, 16), StringComparison.Ordinal);
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        /// <summary>One copy's gate key, read while it holds one store.</summary>
        private static byte[] GateKeyOf(ThrowawayKeePass keePass, string path)
        {
            using (var reading = keePass.ReadAuthority(path))
            {
                return reading.Material.SniKey;
            }
        }

        /// <summary>The status route, on a name built from a gate key, with a certificate.</summary>
        private static LiveReply Ask(ThrowawayKeePass keePass, byte[] gateKey, X509Certificate2 certificate)
        {
            return LiveGateClient.Get(keePass.Port, SniName.For(gateKey), certificate, GateOperations.StatusPath);
        }

        private static string FailureOrBody(LiveReply reply)
        {
            return reply.Failure ?? reply.Body;
        }

        /// <summary>KeePass's title bar once it shows the mark expected, or as it last read.</summary>
        private static string WaitForTitle(KeePassDriver driver, bool unsaved)
        {
            var deadline = DateTime.UtcNow + DialogTimeout;
            var title = driver.MainWindowTitle;

            while (title.Contains(UnsavedMark) != unsaved && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(250);
                title = driver.MainWindowTitle;
            }

            return title;
        }

        private static void WaitForLog(ThrowawayKeePass keePass, KeePassDriver driver, string marker, string failure)
        {
            var deadline = DateTime.UtcNow + StartTimeout;
            while (DateTime.UtcNow < deadline)
            {
                if (keePass.ReadPluginLog().Contains(marker))
                {
                    return;
                }

                Thread.Sleep(250);
            }

            Assert.Fail(failure + " " + driver.Diagnostics + Environment.NewLine + "Log so far:" + Environment.NewLine + keePass.ReadPluginLog());
        }
    }
}
