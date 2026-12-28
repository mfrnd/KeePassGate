using System;
using System.Collections.Generic;
using System.Globalization;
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
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// A store past half its room compacted in a real KeePass, through the KPG tab's Store page and
    /// the compaction's own dialog, `STORE.md` §636 and §643.
    /// </summary>
    /// <remarks>
    /// **Shown by no other tier**: the half line on the Certificate Authority page, the Store page
    /// on the real settings dialog, the press of Compact store and its dialog raised over it and
    /// answered through its own button, the compaction held until the settings dialog's OK and
    /// written there on KeePass's thread, the operator's save keeping it, and a client served
    /// throughout. The store is seeded past half its room before KeePass opens the file, its
    /// summary entry naming thousands of summary entries replaced, each with a deletion record,
    /// since a running KeePass overwrites what is written underneath it.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveCompactTests
    {
        private const string Profile = "ops";

        /// <summary>The summary entries the seeded summary entry names beside those the store wrote.</summary>
        internal const int Seeded = 4000;

        /// <summary>
        /// The text KeePass puts between the file's name and its own in the main window's title
        /// while the database holds changes nobody has saved.
        /// </summary>
        private const string UnsavedMark = "* - ";

        private static readonly TimeSpan DialogTimeout = TimeSpan.FromSeconds(60);

        private LiveSession _session;
        private LiveReply _before;
        private LiveReply _givenUpBefore;
        private LiveReply _renewedBefore;
        private LiveReply _givenUpAfter;
        private LiveReply _renewedAfter;
        private string _givenUpKey;
        private int _carriedInTheFile;
        private int _withdrawnInTheFile;
        private string _halfLine;
        private string _storeHeadline;
        private int? _changesLeft;
        private bool _compactOffered;
        private bool _compactDialogAppeared;
        private string _room;
        private string _moved;
        private string _consequence;
        private LiveReply _whileTheSettingsDialogStood;
        private string _storeHeadlineAfterThePress;
        private int? _changesLeftAfterThePress;
        private string _storeLineAfterThePress;
        private LiveReply _afterOk;
        private string _titleAfterOk;
        private string _titleAfterSaving;
        private bool _exited;
        private int _ledgersInTheFile;
        private string _afterInTheFile;
        private int _namedInTheFile;
        private string _pluginLog;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(true);
            var keePass = _session.KeePass;

            using (var admitted = keePass.IssueClientCertificate("agent-fictitious"))
            using (var givenUp = keePass.IssueClientCertificate("agent-renewing"))
            using (var renewed = keePass.IssueClientCertificate("agent-renewing"))
            {
                _givenUpKey = CertificateDigest.Shorten(CertificateDigest.Of(givenUp));
                keePass.Admit(admitted, Profile);
                keePass.Admit(givenUp, Profile);
                keePass.ChangeTheStore(database => RenewedAndGivenUp(database, givenUp, renewed));
                keePass.ChangeTheStore(database => PastHalf(database, Seeded));

                var driver = KeePassDriver.Start(keePass);
                LivePairingTests.WaitUntilServing(keePass, driver);

                _before = Ask(keePass, admitted);
                _givenUpBefore = Ask(keePass, givenUp);
                _renewedBefore = Ask(keePass, renewed);

                var dialog = driver.OpenDatabaseSettings();
                Assert.That(dialog, Is.Not.Null, "The database settings dialog never opened. " + driver.Diagnostics);
                Assert.That(driver.SelectGateTab(dialog), Is.Not.Null, driver.Diagnostics);
                Assert.That(driver.SelectPage(dialog, GateTab.AuthorityPageText), Is.Not.Null, driver.Diagnostics);
                _halfLine = driver.TextStartingWith(dialog, AuthorityDescription.Fullness(new StoreRoom(Seeded + 1, 2, 1)));

                Assert.That(driver.SelectPage(dialog, GateTab.StorePageText), Is.Not.Null, driver.Diagnostics);
                _storeHeadline = driver.TextStartingWith(dialog, AuthorityDescription.Fullness(new StoreRoom(Seeded + 1, 2, 1)));
                _changesLeft = ChangesLeft(dialog);
                _compactOffered = CompactOffered(dialog);

                // On a thread of its own: the press raises a modal dialog, and the button's
                // invocation answers only once that dialog has gone.
                Assert.That(LiveSealTests.Press(dialog, GateTab.CompactButtonText), Is.True, driver.Diagnostics);
                var compactDialog = driver.WaitForWindowById(GateTab.CompactFormName, DialogTimeout);
                _compactDialogAppeared = compactDialog != null;
                Assert.That(compactDialog, Is.Not.Null,
                    "No dialog appeared after Compact store. Windows: " + NativeWindows.Titles(keePass.Process) +
                    Environment.NewLine + driver.Diagnostics + Environment.NewLine + keePass.ReadPluginLog());

                _room = driver.TextStartingWith(compactDialog, CompactForm.RoomStart);
                _moved = driver.TextStartingWith(compactDialog, CompactForm.MovedStart);
                _consequence = driver.TextMatching(compactDialog, Regex.Escape(CompactForm.Consequence));
                Assert.That(driver.PressButton(compactDialog, GateTab.CompactConfirmButtonText), Is.True, driver.Diagnostics);
                Assert.That(driver.WaitForWindowToClose(GateTab.CompactFormName, DialogTimeout), Is.True,
                    "The compaction's dialog was still open after Compact. " + driver.Diagnostics);

                _whileTheSettingsDialogStood = Ask(keePass, admitted);
                _storeHeadlineAfterThePress = driver.TextStartingWith(dialog, AuthorityDescription.Fullness(new StoreRoom(1, 2, 1)));
                _changesLeftAfterThePress = ChangesLeft(dialog);
                _storeLineAfterThePress = driver.TextMatching(dialog, Regex.Escape(StorePanel.NothingLine));

                Assert.That(driver.AcceptDialog(dialog), Is.True, driver.Diagnostics);
                WaitForLog(keePass, driver, "summary entries replaced moved into the ledger of replaced entries",
                    "The plugin never reported the compaction written.");

                _afterOk = Ask(keePass, admitted);
                _givenUpAfter = Ask(keePass, givenUp);
                _renewedAfter = Ask(keePass, renewed);
                _titleAfterOk = WaitForTitle(driver, true);

                driver.Save();
                _titleAfterSaving = WaitForTitle(driver, false);

                _exited = driver.ShutDown();
                TestContext.Out.WriteLine(driver.Diagnostics);
            }

            // Read from the file KeePass saved, once it has exited.
            keePass.ChangeTheStore(database =>
            {
                using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
                {
                    _ledgersInTheFile = reading.InForce == null ? 0 : StoreLedgers.InForce(reading.InForce).Count;
                    _namedInTheFile = reading.InForce == null ? 0 : StoreLedgers.Named(reading.InForce);
                    _afterInTheFile = reading.InForce == null ? null : reading.InForce.HeadsInForce.Single().Form.Member(StoreKinds.After);
                    _carriedInTheFile = reading.InForce == null ? 0 : StoreLedgers.InForce(reading.InForce).Sum(ledger => ledger.Form.Carried.Count);
                    _withdrawnInTheFile = reading.InForce == null ? 0 : reading.InForce.Records.Count(record => record.Is(StoreKinds.Withdrawn));
                }
            });

            _pluginLog = keePass.ReadPluginLog();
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
        public void A_client_is_served_before_while_and_after_the_compaction()
        {
            Assert.That(_before.Status, Is.EqualTo(200), FailureOrBody(_before));
            Assert.That(_whileTheSettingsDialogStood.Status, Is.EqualTo(200),
                FailureOrBody(_whileTheSettingsDialogStood));
            Assert.That(_afterOk.Status, Is.EqualTo(200), FailureOrBody(_afterOk));
        }

        [Test]
        public void The_Certificate_Authority_page_and_the_Store_page_state_the_store_half_full()
        {
            Assert.That(_halfLine, Is.Not.Null, "the Certificate Authority page's line of how full the store is");
            Assert.That(_storeHeadline, Is.Not.Null, "the Store page's headline");
            Assert.That(_changesLeft, Is.GreaterThan(0), "the changes left, in the table");
            Assert.That(_compactOffered, Is.True, "Compact store on");
        }

        [Test]
        public void The_press_raised_the_compaction_s_dialog_with_the_room_the_names_and_what_it_rests_on()
        {
            Assert.That(_compactDialogAppeared, Is.True);
            Assert.That(_room, Does.Contain(". After compacting: about "));
            Assert.That(_moved, Is.Not.Null, "the line counting what moves");
            Assert.That(CountAfter(_moved, "summary entries, "), Is.GreaterThan(Seeded), "every summary entry the seeded summary entry names, and those the store wrote");
            Assert.That(CountAfter(_moved, "taken away, "), Is.EqualTo(1), "the statement of the certificate given up");
            Assert.That(_consequence, Is.Not.Null, "the sentences on what the compaction rests on, visible");
        }

        [Test]
        public void A_certificate_given_up_before_the_compaction_stays_refused_and_its_renewal_served_after_it()
        {
            // `STORE.md` §611 and §643: the compaction moves the statement of the certificate given
            // up into its ledger and changes nothing a client reaches; the record stays.
            Assert.That(_renewedBefore.Status, Is.EqualTo(200), FailureOrBody(_renewedBefore));
            Assert.That(_renewedAfter.Status, Is.EqualTo(200), FailureOrBody(_renewedAfter));
            Assert.That(_givenUpBefore.Status, Is.Not.EqualTo(200), FailureOrBody(_givenUpBefore));
            Assert.That(_givenUpAfter.Status, Is.Not.EqualTo(200), FailureOrBody(_givenUpAfter));
            Assert.That(_carriedInTheFile, Is.EqualTo(1), "the ledger in the file carries the statement");
            Assert.That(_withdrawnInTheFile, Is.EqualTo(1), "and the record stays");
        }

        [Test]
        public void The_page_reads_the_compacted_store_from_the_press_on()
        {
            Assert.That(_storeHeadlineAfterThePress, Is.Not.Null, "the store OK leaves, emptied of names");
            Assert.That(_changesLeftAfterThePress, Is.GreaterThan(_changesLeft), "the room OK leaves");
            Assert.That(_storeLineAfterThePress, Is.Not.Null, "nothing left to compact");
        }

        /// <summary>
        /// The changes left as the Store page's table counts them, read off the row's value by the
        /// name the page gives it, or null where the row is not found.
        /// </summary>
        internal static int? ChangesLeft(AutomationElement dialog)
        {
            var id = new Fact(StorePanel.RowNames[0], null).ControlName(true);
            var value = Uia.WaitForOrNull(() => Uia.ById(dialog, id), TimeSpan.FromSeconds(5));
            var digits = value == null ? string.Empty : new string(Uia.Name(value).Where(char.IsDigit).ToArray());
            return digits.Length == 0 ? (int?)null : int.Parse(digits, CultureInfo.InvariantCulture);
        }

        /// <summary>Whether the Store page's Compact store is on, as UI automation reports it.</summary>
        internal static bool CompactOffered(AutomationElement dialog)
        {
            var button = Uia.WaitForOrNull(() => Uia.ById(dialog, GateTab.CompactButtonName), TimeSpan.FromSeconds(5));
            return button != null && button.Current.IsEnabled;
        }

        [Test]
        public void The_compaction_marked_the_database_changed_and_the_operator_s_save_kept_it()
        {
            Assert.That(_titleAfterOk, Does.Contain(UnsavedMark), "KeePass's title bar was '" + _titleAfterOk + "'");
            Assert.That(_titleAfterSaving, Does.Not.Contain(UnsavedMark), "KeePass's title bar was '" + _titleAfterSaving + "'");
            Assert.That(_ledgersInTheFile, Is.EqualTo(1), "the file holds the ledger");
            Assert.That(_namedInTheFile, Is.GreaterThan(Seeded), "naming every summary entry replaced");
            Assert.That(_afterInTheFile, Is.Empty, "and the small summary entry, naming nothing");
        }

        [Test]
        public void The_log_names_the_compaction()
        {
            Assert.That(_pluginLog, Does.Contain(CompactActsName + ": "));
            Assert.That(_pluginLog, Does.Contain("summary entries replaced moved into the ledger of replaced entries, which names "));
            Assert.That(_pluginLog, Does.Contain(" identifiers; ledgers folded none"));
        }

        [Test]
        public void KeePass_shut_down_by_itself_afterwards()
        {
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly after the compaction.");
        }

        [Test]
        public void Nothing_was_reported_but_the_store_past_half()
        {
            // The store seeded past its line is told of by how full it is, `StoreReadings.HalfLine`,
            // and the certificate given up is refused each time it is presented, as it is meant to be.
            var unexpected = LiveSession.FailuresIn(_pluginLog)
                .Where(line => !(line.Contains("serving a database whose store is ") && line.Contains("% full")))
                .Where(line => !line.Contains("refused a certificate with no admission in force: " + _givenUpKey))
                .ToArray();

            Assert.That(unexpected, Is.Empty, string.Join(Environment.NewLine, unexpected));
        }

        /// <summary>
        /// The store's summary entry written again naming this many more summary entries replaced,
        /// each with a deletion record, its items as they were: a store past half its room, as many
        /// writes of the plugin's own leave it, `STORE.md` §643. The pictures of the Store page
        /// seed it this way as well.
        /// </summary>
        internal static void PastHalf(PwDatabase database, int named)
        {
            var store = new KdbxStore(database, GateVersion.Current, null);
            byte[] key;
            string head;
            int height;
            List<string> after;
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                key = (byte[])reading.InForce.Key.Bytes.Clone();
                var found = reading.InForce.HeadsInForce.Single();
                head = found.Hex;
                height = found.Form.Number;
                after = reading.InForce.After.ToList();
            }

            var entry = database.RootGroup.GetEntries(true).Single(candidate => Hex.Of(candidate.Uuid.UuidBytes) == head);
            var items = entry.Strings
                .Where(pair => pair.Key.StartsWith(StoreFormat.ItemPrefix, StringComparison.Ordinal))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Value.ReadString())
                .ToList();
            for (var index = 0; index < named; index++)
            {
                var replaced = StoreComposer.IdentifierOf(key, "head", "store", 1 + (index % Math.Max(1, height)), index.ToString("x12", CultureInfo.InvariantCulture));
                database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(replaced), DateTime.UtcNow));
                after.Add(StoreComposer.HexOf(replaced));
            }

            after.Sort(StringComparer.Ordinal);
            var written = StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Join(" ", after.Distinct(StringComparer.Ordinal))), ("height", (height + 1).ToString(CultureInfo.InvariantCulture))),
                height + 1,
                items);
            var group = entry.ParentGroup;
            group.Entries.Remove(entry);
            database.DeletedObjects.Add(new PwDeletedObject(entry.Uuid, DateTime.UtcNow));
            group.AddEntry(StoreEntries.Of(written), true);
            Array.Clear(key, 0, key.Length);

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Room.PastShare, Is.True, "the store is past the share at which it compacts itself");
            }
        }

        /// <summary>
        /// A renewal of a client's certificate to another of the same client, admitted from it,
        /// and the first certificate given up, each written by the product's own act into the
        /// file's store before KeePass starts, `STORE.md` §648.
        /// </summary>
        private static void RenewedAndGivenUp(PwDatabase database, X509Certificate2 givenUp, X509Certificate2 renewed)
        {
            var store = new KdbxStore(database, GateVersion.Current, null);
            AdmissionRecord origin;
            using (var reading = store.Read())
            {
                origin = StoreAdmissions.Admitted(reading, CertificateDigest.Of(givenUp));
                Assert.That(origin, Is.Not.Null, "the certificate to give up is admitted");
            }

            StoreSeeds.Admit(store, AdmissionRecord.For(renewed, DateTimeOffset.UtcNow, origin.Profiles, origin.Issuer, origin.ClientKey, origin.AdmissionKey));
            StoreSeeds.TakeAway(store, origin.AdmissionKey);
        }

        /// <summary>The number following this text in a line, its separators of thousands passed over.</summary>
        private static int CountAfter(string line, string text)
        {
            var at = line.IndexOf(text, StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "'" + text + "' in '" + line + "'");
            var digits = new string(line.Substring(at + text.Length).TakeWhile(character => char.IsDigit(character) || character == ',' || character == '.' || character == '\u00a0').Where(char.IsDigit).ToArray());
            return int.Parse(digits, CultureInfo.InvariantCulture);
        }

        /// <summary>The name the log gives the act, `CompactActs.Name`.</summary>
        private const string CompactActsName = "Compact store";

        private static LiveReply Ask(ThrowawayKeePass keePass, X509Certificate2 certificate)
        {
            return LiveGateClient.Get(keePass.Port, keePass.NewGateName(), certificate, GateOperations.StatusPath);
        }

        private static string FailureOrBody(LiveReply reply)
        {
            return reply.Failure ?? reply.Body;
        }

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
            var deadline = DateTime.UtcNow + DialogTimeout;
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
