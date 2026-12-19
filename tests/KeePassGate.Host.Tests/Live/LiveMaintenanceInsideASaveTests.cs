using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Spec;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// A press of each Database Maintenance button before, inside and right after the save a
    /// write of the plugin's own ends in, with the window open on the database, in a real KeePass:
    /// what the client is told, what the file the write's save left holds, what the gate answers,
    /// and what the operator's next save writes, `STORE.md` §626.
    /// </summary>
    /// <remarks>
    /// **Each press is the real pointer on the real button**, its place read before the write so
    /// that nothing waits on KeePass's thread while it saves. Inside the save is a moment into the
    /// key derivation, made to take seconds, once the save's transaction file is seen; right after
    /// is the moment that file is gone. `MaintenancePressInsideASaveTests` reads where KeePass pumps
    /// and runs the same presses at every such point in process; this is where KeePass is seen
    /// handling them there.
    ///
    /// **What a press changes is told apart from what was there by age and by name**: every entry
    /// carries history items aged past each history press's number of days and an item younger
    /// than all of them, so each press takes away a band of its own; each Plugin Data press deletes a key
    /// of its own; each deletion record press clears whatever the writes before it left, the write's
    /// own among them.
    ///
    /// **Every write lands under the window**, and is read back from the file its save left and
    /// from the file the operator's next save left. The table of cells is printed with the result.
    /// </remarks>
    public abstract class LiveMaintenanceInsideASaveTests
    {
        private const string Profile = "reader";

        /// <summary>How long deriving the key takes, which most of every save and every open of the file spends.</summary>
        private static readonly TimeSpan KeyDerivation = TimeSpan.FromSeconds(3);

        /// <summary>How far into the save the press inside it is made: into the key derivation.</summary>
        private static readonly TimeSpan IntoTheSave = TimeSpan.FromMilliseconds(300);

        /// <summary>How long a save is given to begin once the write is asked for, and then to end.</summary>
        private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(60);

        /// <summary>How long a dialog of the plugin's or KeePass's is given to come up.</summary>
        private static readonly TimeSpan DialogTimeout = TimeSpan.FromSeconds(30);

        private const int PollMilliseconds = 5;

        /// <summary>The number of days the database's maintenance starts at, the first history press's.</summary>
        private const int FirstDays = 85;

        private const string TransactionPrefix = "KeePass_TxF_";

        private const string TransactionSuffix = ".tmp";

        /// <summary>The age of each band of history items, in days, and the number each history press is given.</summary>
        private static readonly IReadOnlyDictionary<Moment, (int Age, int Days)> HistoryBands = new Dictionary<Moment, (int Age, int Days)>
        {
            { Moment.Before, (100, 85) },
            { Moment.Inside, (70, 55) },
            { Moment.After, (40, 25) },
        };

        private readonly Write _write;

        private LiveSession _session;
        private ThrowawayKeePass _keePass;
        private KeePassDriver _driver;
        private byte[] _gateKey;
        private X509Certificate2 _reader;
        private readonly List<X509Certificate2> _clients = new List<X509Certificate2>();
        private readonly List<Cell> _cells = new List<Cell>();
        private int _days = FirstDays;
        private bool _exited;
        private Seen _atTheEnd;
        private string _pluginLog;

        protected LiveMaintenanceInsideASaveTests(Write write)
        {
            _write = write;
        }

        public enum Write
        {
            Pairing,
            Renewal,
            GiveUp,
            StandingAnswer,
        }

        public enum Press
        {
            History,
            DeletedObjects,
            PluginData,
        }

        public enum Moment
        {
            Before,
            Inside,
            After,
        }

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(true);
            _keePass = _session.KeePass;
            _keePass.FillWithInventedContent();
            _keePass.NameProfiles(Profile);
            _keePass.KeepTemporaryFilesInside();

            _reader = _keePass.IssueClientCertificate("agent-reader");
            _keePass.Admit(_reader, Profile);
            if (_write != Write.Pairing)
            {
                for (var number = 0; number < 9; number++)
                {
                    var client = _keePass.IssueClientCertificate(Subject(number));
                    _keePass.Admit(client, Profile);
                    _clients.Add(client);
                }
            }

            _keePass.ChangeTheStore(SeedWhatThePressesDelete);
            using (var reading = _keePass.ReadAuthority())
            {
                _gateKey = (byte[])reading.Material.SniKey.Clone();
            }

            _keePass.DeriveTheKeyFor(KeyDerivation);
            try
            {
                _driver = KeePassDriver.Start(_keePass);
                LivePairingTests.WaitUntilServing(_keePass, _driver);

                var number = 0;
                foreach (var press in new[] { Press.History, Press.DeletedObjects, Press.PluginData })
                {
                    foreach (var moment in new[] { Moment.Before, Moment.Inside, Moment.After })
                    {
                        _cells.Add(Run(press, moment, number++));
                    }
                }

                _exited = _driver.ShutDown();
            }
            finally
            {
                LiveRules.PointerAway();
                if (_driver != null)
                {
                    TestContext.Progress.WriteLine(_driver.Diagnostics);
                }
            }

            _atTheEnd = LiveRules.FromTheFile(_keePass.DatabasePath, database => Read(database, null));
            _pluginLog = _keePass.ReadPluginLog();

            // As progress, which reaches the run's output from a set up, and again by the first
            // test, which reaches the result file.
            TestContext.Progress.WriteLine(Table());
            TestContext.Progress.WriteLine("Plugin log:");
            TestContext.Progress.WriteLine(_pluginLog);
        }

        private string Table()
        {
            var table = new StringBuilder();
            foreach (var cell in _cells)
            {
                table.AppendLine(cell.ToString());
            }

            table.AppendLine("the file after KeePass exited: " + _atTheEnd);
            return table.ToString();
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            _reader?.Dispose();
            foreach (var client in _clients)
            {
                client.Dispose();
            }

            _session?.Dispose();
        }

        [Test]
        public void Every_write_lands_and_is_answered_as_landed()
        {
            TestContext.Out.WriteLine(Table());
            foreach (var cell in _cells)
            {
                Assert.That(cell.Reply, Does.StartWith(Landed(_write)), cell.Name + ": the client's answer");
                Assert.That(cell.AfterTheWrite.Effect, Is.True, cell.Name + ": the file the write's save left lacks the write: " + cell);
                Assert.That(cell.AfterTheSave.Effect, Is.True, cell.Name + ": the operator's save lost the write: " + cell);
            }
        }

        [Test]
        public void The_store_is_whole_in_every_file_and_the_gate_serves_throughout()
        {
            foreach (var cell in _cells)
            {
                Assert.That(cell.AfterTheWrite.State, Is.EqualTo(StoreState.Whole), cell.Name + ": the file the write's save left");
                Assert.That(cell.AfterTheSave.State, Is.EqualTo(StoreState.Whole), cell.Name + ": the file the operator's save left");
                Assert.That(cell.AfterTheWrite.PluginKeys + cell.AfterTheSave.PluginKeys, Is.Zero,
                    cell.Name + ": the database's custom data holds a key of the plugin's, which the window's copy would put back");
                Assert.That(cell.Reader, Is.EqualTo("200"), cell.Name + ": the reader's status once the write was answered");
            }

            Assert.That(_atTheEnd.State, Is.EqualTo(StoreState.Whole), "the file after KeePass exited");
        }

        [Test]
        public void A_delete_pressed_inside_the_save_is_handled_inside_it()
        {
            // The file the save left lacks what the press took away, which the save could only
            // have written that way had the press been handled before it wrote the tree.
            foreach (var cell in _cells.Where(cell => cell.Moment == Moment.Inside && cell.Press != Press.PluginData))
            {
                Assert.That(cell.SaveSeen, Is.Not.Null, cell.Name + ": the save was never seen under way");
                Assert.That(cell.Pressed < cell.SaveOver, Is.True, cell.Name + ": pressed after the save: " + cell);
                Assert.That(cell.AfterTheWrite.Took(cell.Press, cell.Moment), Is.True, cell.Name + ": the save's file holds what the press took away: " + cell);
            }
        }

        [Test]
        public void A_close_pressed_inside_the_save_closes_the_window_once_the_save_has_ended()
        {
            // The press is handled inside the save and only sets the window's answer: the window's
            // own loop, which the save runs inside, closes it once the save has returned, so the
            // copy of the custom data is put back after the file is written.
            foreach (var cell in _cells.Where(cell => cell.Moment == Moment.Inside && cell.Press == Press.PluginData))
            {
                Assert.That(cell.SaveSeen, Is.Not.Null, cell.Name + ": the save was never seen under way");
                Assert.That(cell.Pressed < cell.SaveOver, Is.True, cell.Name + ": pressed after the save: " + cell);
                Assert.That(cell.ClosedInsideTheSave, Is.False, cell.Name + ": the window closed inside the save: " + cell);
                Assert.That(cell.AfterTheWrite.Took(cell.Press, cell.Moment), Is.False, cell.Name + ": the save's file lacks the key: " + cell);
            }
        }

        [Test]
        public void What_a_press_takes_away_is_in_memory_and_reaches_the_file_by_a_save_or_by_the_mark()
        {
            foreach (var cell in _cells)
            {
                Assert.That(cell.AfterTheSave.Took(cell.Press, cell.Moment), Is.True, cell.Name + ": the operator's save wrote back what the press took away: " + cell);
                if (!cell.AfterTheWrite.Took(cell.Press, cell.Moment))
                {
                    // Taken away from memory after the write's save had written it: the database
                    // may not stand unmarked while memory holds less than the file.
                    Assert.That(LiveRules.Marked(cell.TitleOnceClosed), Is.True,
                        cell.Name + ": the file holds what memory lost and nothing marks it: " + cell);
                }
            }
        }

        [Test]
        public void No_window_but_the_plugin_s_own_and_KeePass_s_maintenance_came_up()
        {
            foreach (var cell in _cells)
            {
                Assert.That(cell.Others, Is.Empty, cell.Name + ": windows KeePass raised meanwhile");
            }
        }

        [Test]
        public void KeePass_shut_down_by_itself_and_the_plugin_logged_nothing_unexpected()
        {
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly");
            // Each certificate given up, which the gate is asked with once more to see it refused,
            // and each renewal refused forever, which is the answer the session gives.
            var failures = LiveSession.FailuresIn(_pluginLog)
                .Where(line => _write != Write.GiveUp || !line.Contains("refused a certificate with no admission record"))
                .Where(line => _write != Write.StandingAnswer || !line.Contains(" was refused forever"))
                .ToArray();
            Assert.That(failures, Is.Empty, string.Join(Environment.NewLine, failures));
        }

        /// <summary>A cell: the write made with the window open, the press at its moment, and what was read.</summary>
        private Cell Run(Press press, Moment moment, int number)
        {
            var cell = new Cell { Name = _write + ", " + press + ", " + moment, Press = press, Moment = moment };
            var write = Prepare(number);

            var window = _driver.OpenDatabaseMaintenance();
            var handle = LiveRules.HandleOf(window);
            var place = Ready(window, press, moment);

            if (moment == Moment.Before)
            {
                Mouse.Click(place.X, place.Y);
                cell.Pressed = DateTime.UtcNow;
                Thread.Sleep(1000);
            }

            write.Start();
            write.Answer(_driver);

            cell.SaveSeen = When(() => Saving() || write.Done, SaveTimeout);
            if (Saving())
            {
                if (moment == Moment.Inside)
                {
                    Thread.Sleep(IntoTheSave);
                    Mouse.Click(place.X, place.Y);
                    cell.Pressed = DateTime.UtcNow;
                }

                // A window that stood as the save began and was gone before it ended closed inside
                // it; a window closed before the save began did not.
                var standing = TestNativeMethods.IsWindowVisible(handle);
                var deadline = DateTime.UtcNow + SaveTimeout;
                while (Saving() && DateTime.UtcNow < deadline)
                {
                    cell.ClosedInsideTheSave |= standing && !TestNativeMethods.IsWindowVisible(handle);
                    Thread.Sleep(PollMilliseconds);
                }

                cell.SaveOver = DateTime.UtcNow;
                if (moment == Moment.After)
                {
                    Mouse.Click(place.X, place.Y);
                    cell.Pressed = DateTime.UtcNow;
                }
            }
            else
            {
                cell.SaveSeen = null;
                if (moment != Moment.Before)
                {
                    // No save to press inside or after: the write was answered without a save.
                    Mouse.Click(place.X, place.Y);
                    cell.Pressed = DateTime.UtcNow;
                }
            }

            LiveRules.PointerAway();
            cell.Reply = write.Reply();
            Thread.Sleep(1000);

            cell.Others = Others(handle);
            cell.TitleAfterTheWrite = LiveRules.Title(_driver);
            cell.AfterTheWrite = LiveRules.FromTheFile(_keePass.DatabasePath, database => Read(database, write));
            cell.Reader = Status(_reader);
            cell.Asked = write.Afterwards();

            if (TestNativeMethods.IsWindowVisible(handle))
            {
                Invoke(window, "m_btnClose");
                LiveRules.Gone(handle, DialogTimeout);
            }

            Thread.Sleep(1000);
            cell.TitleOnceClosed = LiveRules.Title(_driver);
            SaveAsTheOperator();
            cell.AfterTheSave = LiveRules.FromTheFile(_keePass.DatabasePath, database => Read(database, write));
            return cell;
        }

        /// <summary>
        /// The window made ready for the press, and where on the screen the press goes: the number
        /// of days a history press is given, or the key a Plugin Data press deletes from the
        /// window's copy, with the close as the press.
        /// </summary>
        private System.Drawing.Point Ready(AutomationElement window, Press press, Moment moment)
        {
            string button;
            switch (press)
            {
                case Press.History:
                    Days(window, HistoryBands[moment].Days);
                    button = "m_btnHistoryEntriesDelete";
                    break;
                case Press.DeletedObjects:
                    button = "m_btnRemoveDelObjInfo";
                    break;
                default:
                    var tab = Uia.WaitFor("the Plugin Data page", () => Uia.Descendant(window, ControlType.TabItem, name => name == "Plugin Data"));
                    ((SelectionItemPattern)tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
                    var key = OtherKey(moment);
                    var row = Uia.WaitFor("the row of " + key, () => Uia.Descendant(window, ControlType.ListItem, name => name == key)
                                                                   ?? Uia.Descendant(window, ControlType.DataItem, name => name == key));
                    ((SelectionItemPattern)row.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
                    Thread.Sleep(300);
                    Invoke(window, "m_btnCDDel");
                    button = "m_btnClose";
                    break;
            }

            var element = Uia.WaitFor("the button " + button, () => Uia.ById(window, ControlType.Button, button));
            var box = element.Current.BoundingRectangle;
            Keyboard.Front(window);
            return new System.Drawing.Point((int)(box.Left + (box.Width / 2)), (int)(box.Top + (box.Height / 2)));
        }

        /// <summary>The number of days the history press is given, typed into the window's box.</summary>
        /// <remarks>
        /// By its spinner's arrows, a day at a time, from the number the window showed: the box
        /// publishes no value to set and no identifier, only its two arrows. The window shows the
        /// database's own number as it opens and writes the box back as it closes, so the number
        /// carries from a history press to the next, starting from the number the session seeds.
        /// </remarks>
        private void Days(AutomationElement window, int days)
        {
            var group = Uia.ById(window, "m_grpHistoryDelete") ?? window;
            var arrow = days < _days ? "SmallDecrement" : "SmallIncrement";
            var button = Uia.WaitFor("the arrow " + arrow + " of the number of days", () => Uia.ById(group, ControlType.Button, arrow));
            var invoke = (InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern);
            for (var step = Math.Abs(_days - days); step > 0; step--)
            {
                invoke.Invoke();
            }

            _days = days;
        }

        private static void Invoke(AutomationElement window, string id)
        {
            var button = Uia.WaitFor("the button " + id, () => Uia.ById(window, ControlType.Button, id));
            ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            Thread.Sleep(500);
        }

        /// <summary>
        /// Ctrl+S, waited for by the save's transaction file coming and going, since a database
        /// with nothing marked shows no change of title to wait for.
        /// </summary>
        private void SaveAsTheOperator()
        {
            LiveRules.PressSave(_driver);
            if (When(Saving, TimeSpan.FromSeconds(10)) != null)
            {
                When(() => !Saving(), SaveTimeout);
            }

            LiveRules.WaitForTitle(_driver, false, LiveRules.SaveTimeout);
            Thread.Sleep(500);
        }

        /// <summary>The visible windows of KeePass's other than its main window and the maintenance window.</summary>
        private IReadOnlyList<string> Others(IntPtr maintenance)
        {
            var main = new IntPtr(_driver.MainWindow.Current.NativeWindowHandle);
            return NativeWindows.Visible(_keePass.Process)
                .Where(window => window.Handle != main && window.Handle != maintenance)
                .Select(window => window.Title)
                .ToList();
        }

        private string Status(X509Certificate2 certificate)
        {
            var reply = LiveGateClient.Get(_keePass.Port, SniName.For(_gateKey), certificate, GateOperations.StatusPath);
            return reply.Answered ? reply.Status.ToString(CultureInfo.InvariantCulture) : "no answer: " + reply.Failure;
        }

        private bool Saving()
        {
            return File.Exists(_keePass.DatabasePath + TransactionSuffix) ||
                   Directory.EnumerateFiles(_keePass.TemporaryDirectory, TransactionPrefix + "*" + TransactionSuffix).Any();
        }

        private static DateTime? When(Func<bool> condition, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline)
                {
                    return null;
                }

                Thread.Sleep(PollMilliseconds);
            }

            return DateTime.UtcNow;
        }

        private static string Subject(int number)
        {
            return "agent-maintained-" + number.ToString(CultureInfo.InvariantCulture);
        }

        private static string OtherKey(Moment moment)
        {
            return "Invented.OtherPlugin." + moment;
        }

        private static string Landed(Write write)
        {
            return write == Write.StandingAnswer ? "403" : "200";
        }

        /// <summary>
        /// Three history items on every entry there is, aged past each history press's number of
        /// days, and an item younger than all of them; and the other plugin's keys.
        /// </summary>
        private static void SeedWhatThePressesDelete(PwDatabase database)
        {
            database.MaintenanceHistoryDays = FirstDays;
            var now = DateTime.UtcNow;
            foreach (var entry in database.RootGroup.GetEntries(true))
            {
                foreach (var age in new[] { 100, 70, 40, 1 })
                {
                    var item = entry.CloneDeep();
                    item.History = new KeePassLib.Collections.PwObjectList<PwEntry>();
                    item.LastModificationTime = now.AddDays(-age);
                    entry.History.Add(item);
                }
            }

            foreach (var moment in HistoryBands.Keys)
            {
                database.CustomData.Set(OtherKey(moment), "invented");
            }

            database.CustomData.Set("Invented.OtherPlugin.Kept", "invented");
        }

        private Seen Read(PwDatabase database, Prepared write)
        {
            StoreState state;
            using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
            {
                state = reading.State;
            }

            var now = DateTime.UtcNow;
            var history = database.RootGroup.GetEntries(true).SelectMany(entry => entry.History).ToList();
            return new Seen
            {
                State = state,
                Asked = write != null,
                Effect = write != null && state == StoreState.Whole && write.Landed(database),
                PluginKeys = database.CustomData.Count(pair => pair.Key.StartsWith("KPG", StringComparison.Ordinal)),
                Bands = HistoryBands.Keys.ToDictionary(moment => moment, moment => history.Count(item => (now - item.LastModificationTime).TotalDays > HistoryBands[moment].Days + 5 && (now - item.LastModificationTime).TotalDays < HistoryBands[moment].Age + 5)),
                Young = history.Count(item => (now - item.LastModificationTime).TotalDays < 5),
                Deleted = (int)database.DeletedObjects.UCount,
                Keys = HistoryBands.Keys.Where(moment => database.CustomData.Get(OtherKey(moment)) != null).ToList(),
            };
        }

        /// <summary>The write of this session's kind for a cell, made ready before the window opens.</summary>
        private Prepared Prepare(int number)
        {
            switch (_write)
            {
                case Write.Pairing:
                    return new Pairing(this, number);
                case Write.Renewal:
                    return new Renewing(this, _clients[number], false);
                case Write.StandingAnswer:
                    return new Renewing(this, _clients[number], true);
                default:
                    return new GivingUp(this, _clients[number]);
            }
        }

        /// <summary>A write, started on a thread of its own, answered by the operator where it asks.</summary>
        private abstract class Prepared
        {
            private Thread _thread;
            private string _reply;
            private Exception _failed;

            protected Prepared(LiveMaintenanceInsideASaveTests fixture)
            {
                Fixture = fixture;
            }

            public bool Done
            {
                get { return _thread != null && !_thread.IsAlive; }
            }

            protected LiveMaintenanceInsideASaveTests Fixture { get; }

            public void Start()
            {
                _thread = new Thread(() => _failed = Thrown.By(() => _reply = Send())) { IsBackground = true };
                _thread.Start();
            }

            /// <summary>The operator's part, once the write is asked for: nothing, or the dialog.</summary>
            public virtual void Answer(KeePassDriver driver)
            {
            }

            public string Reply()
            {
                if (!_thread.Join(LiveGateClient.OnTheOperator + TimeSpan.FromSeconds(10)))
                {
                    return "no reply in time";
                }

                return _failed != null ? "failed: " + _failed.Message : _reply;
            }

            /// <summary>What the gate answers about the write once it is answered, from the client's side.</summary>
            public abstract string Afterwards();

            public abstract bool Landed(PwDatabase database);

            protected abstract string Send();

            /// <summary>
            /// Waits for a dialog of the plugin's, or for the request to be answered first, as a
            /// refused request is, before any dialog.
            /// </summary>
            protected AutomationElement Dialog(KeePassDriver driver, string title)
            {
                var deadline = DateTime.UtcNow + DialogTimeout;
                while (!Done && DateTime.UtcNow < deadline)
                {
                    if (NativeWindows.Find(Fixture._keePass.Process, shown => shown.Contains(title)) != null)
                    {
                        return driver.WaitForWindow(title, TimeSpan.FromSeconds(5));
                    }

                    Thread.Sleep(100);
                }

                return null;
            }
        }

        private sealed class GivingUp : Prepared
        {
            private readonly X509Certificate2 _certificate;
            private readonly string _key;

            public GivingUp(LiveMaintenanceInsideASaveTests fixture, X509Certificate2 certificate)
                : base(fixture)
            {
                _certificate = certificate;
                _key = CertificateDigest.Of(certificate);
            }

            public override string Afterwards()
            {
                return "the certificate given up: " + Fixture.Status(_certificate);
            }

            public override bool Landed(PwDatabase database)
            {
                var admissions = new StoredAdmissions(database);
                return admissions.Find(_key) == null && admissions.Holds(StoreKinds.Withdrawn, StoreKinds.Certificate, _key);
            }

            protected override string Send()
            {
                var reply = LiveGateClient.Send(
                    Fixture._keePass.Port, SniName.For(Fixture._gateKey), _certificate, "DELETE",
                    GateOperations.PathOf(GateOperations.RevokeCertificate), null, LiveGateClient.OnTheOperator);
                return reply.Answered ? reply.Status.ToString(CultureInfo.InvariantCulture) + " " + reply.Body : "no answer: " + reply.Failure;
            }
        }

        private sealed class Renewing : Prepared
        {
            private readonly X509Certificate2 _certificate;
            private readonly string _clientKey;
            private readonly string _subject;
            private readonly bool _refuseForever;

            public Renewing(LiveMaintenanceInsideASaveTests fixture, X509Certificate2 certificate, bool refuseForever)
                : base(fixture)
            {
                _certificate = certificate;
                _clientKey = CertificateDigest.ClientKeyOf(certificate);
                _subject = certificate.Subject;
                _refuseForever = refuseForever;
            }

            public override void Answer(KeePassDriver driver)
            {
                var dialog = Dialog(driver, "asking to renew");
                if (dialog == null)
                {
                    return;
                }

                if (!_refuseForever)
                {
                    driver.PressButton(dialog, GateTab.ApproveButtonText);
                    return;
                }

                var menu = driver.OpenRefuseMenu(dialog);
                var choice = menu == null ? null : Uia.Descendant(menu, ControlType.MenuItem, name => name == GateTab.RefuseForeverText);
                if (choice != null)
                {
                    Mouse.Click(choice);
                }
            }

            public override string Afterwards()
            {
                return "the client: " + Fixture.Status(_certificate);
            }

            public override bool Landed(PwDatabase database)
            {
                var admissions = new StoredAdmissions(database);
                if (_refuseForever)
                {
                    var standing = admissions.Answer(_clientKey);
                    return standing != null && standing.IsForever;
                }

                return admissions.All().Records.Count(record => record.Subject == _subject) >= 2;
            }

            protected override string Send()
            {
                var reply = LiveGateClient.Send(
                    Fixture._keePass.Port, SniName.For(Fixture._gateKey), _certificate, "POST", RenewalHandler.Path, "{}",
                    LiveGateClient.OnTheOperator);
                return reply.Answered ? reply.Status.ToString(CultureInfo.InvariantCulture) + " " + Short(reply.Body) : "no answer: " + reply.Failure;
            }
        }

        private sealed class Pairing : Prepared
        {
            private readonly string _name;
            private readonly PairingClient _client;
            private PairingReply _reply;

            public Pairing(LiveMaintenanceInsideASaveTests fixture, int number)
                : base(fixture)
            {
                _name = Subject(number);
                var driver = fixture._driver;
                var settings = driver.OpenDatabaseSettings();
                driver.SelectGateTab(settings);
                driver.SelectPage(settings, GateTab.ClientsPageText);
                Assert.That(driver.PressButton(settings, GateTab.InviteButtonText), Is.True, driver.Diagnostics);
                var token = driver.ValueOf(settings, GateTab.InvitationBoxName);
                Assert.That(driver.AcceptDialog(settings), Is.True, driver.Diagnostics);
                fixture.SaveAsTheOperator();

                _client = new PairingClient(fixture._keePass.Port, token) { Timeout = (int)LiveGateClient.OnTheOperator.TotalMilliseconds };
                Assert.That(_client.Hello().ServerProved, Is.True, "the hello did not prove the server");
            }

            public override void Answer(KeePassDriver driver)
            {
                var dialog = Dialog(driver, "asking to pair");
                if (dialog != null)
                {
                    driver.PressButton(dialog, GateTab.ApproveButtonText);
                }
            }

            public override string Afterwards()
            {
                if (_reply == null || _reply.Status != 200 || _client.Identity == null)
                {
                    return "not paired";
                }

                var reply = LiveGateClient.Get(Fixture._keePass.Port, SniName.For(_client.GateKey), _client.Identity, GateOperations.StatusPath);
                return "the paired client: " + (reply.Answered ? reply.Status.ToString(CultureInfo.InvariantCulture) : "no answer: " + reply.Failure);
            }

            public override bool Landed(PwDatabase database)
            {
                return new StoredAdmissions(database).All().Records.Any(record => record.Subject == "CN=" + _name);
            }

            protected override string Send()
            {
                _reply = _client.Request(_name, Profile);
                return _reply.Answered ? _reply.Status.ToString(CultureInfo.InvariantCulture) + " " + Short(_reply.Body) : "no answer: " + _reply.Failure;
            }
        }

        private static string Short(string body)
        {
            return body == null ? string.Empty : body.Length > 80 ? body.Substring(0, 80) + "..." : body;
        }

        /// <summary>What a file holds that a press or the write changes.</summary>
        private sealed class Seen
        {
            public StoreState State { get; set; }

            /// <summary>Whether a write was looked for.</summary>
            public bool Asked { get; set; }

            public bool Effect { get; set; }

            /// <summary>The keys of the database's custom data under the plugin's own prefix, which the store leaves alone.</summary>
            public int PluginKeys { get; set; }

            /// <summary>The history items of each band still there.</summary>
            public IReadOnlyDictionary<Moment, int> Bands { get; set; }

            /// <summary>The history items younger than every press's number of days.</summary>
            public int Young { get; set; }

            public int Deleted { get; set; }

            /// <summary>The other plugin's keys still there, by the cell that deletes each.</summary>
            public IReadOnlyList<Moment> Keys { get; set; }

            /// <summary>
            /// Whether what the press of this kind and moment takes away is gone: its band of
            /// history items, its key, or every deletion record, where no write came after the
            /// press: a write of the plugin's own writes the deletion records of the store's
            /// own entries back, `STORE.md` §627 step 3.
            /// </summary>
            public bool Took(Press press, Moment moment)
            {
                switch (press)
                {
                    case Press.History:
                        return Bands[moment] == 0;
                    case Press.DeletedObjects:
                        return moment == Moment.Before || Deleted == 0;
                    default:
                        return !Keys.Contains(moment);
                }
            }

            public override string ToString()
            {
                return State + (!Asked ? string.Empty : Effect ? " with the write" : " without the write") +
                       ", " + PluginKeys + " keys of the plugin's in the custom data, history " + string.Join("/", Bands.OrderBy(pair => pair.Key).Select(pair => pair.Value.ToString(CultureInfo.InvariantCulture))) +
                       " young " + Young + ", " + Deleted + " deletion records, keys " + string.Join("/", Keys);
            }
        }

        /// <summary>A cell of the table, and everything read of it.</summary>
        private sealed class Cell
        {
            public string Name { get; set; }

            public Press Press { get; set; }

            public Moment Moment { get; set; }

            public DateTime? SaveSeen { get; set; }

            public DateTime? Pressed { get; set; }

            public DateTime? SaveOver { get; set; }

            public bool ClosedInsideTheSave { get; set; }

            public string Reply { get; set; }

            public IReadOnlyList<string> Others { get; set; }

            public string TitleAfterTheWrite { get; set; }

            public Seen AfterTheWrite { get; set; }

            public string Reader { get; set; }

            public string Asked { get; set; }

            public string TitleOnceClosed { get; set; }

            public Seen AfterTheSave { get; set; }

            public override string ToString()
            {
                var builder = new StringBuilder();
                builder.Append(Name).Append(": told ").Append(Reply)
                    .Append("; save seen ").Append(LiveRules.Moment(SaveSeen))
                    .Append(", pressed ").Append(LiveRules.Moment(Pressed))
                    .Append(", save over ").Append(LiveRules.Moment(SaveOver))
                    .Append(ClosedInsideTheSave ? ", the window closed inside the save" : string.Empty)
                    .Append("; title after the write '").Append(TitleAfterTheWrite).Append('\'')
                    .Append("; the write's file: ").Append(AfterTheWrite)
                    .Append("; reader ").Append(Reader).Append(", ").Append(Asked)
                    .Append("; title once the window closed '").Append(TitleOnceClosed).Append('\'')
                    .Append("; after the operator's save: ").Append(AfterTheSave)
                    .Append(Others.Count > 0 ? "; other windows: " + string.Join(", ", Others) : string.Empty);
                return builder.ToString();
            }
        }
    }

    /// <summary>A pairing approved with Database Maintenance open.</summary>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveMaintenanceInsideAPairingTests : LiveMaintenanceInsideASaveTests
    {
        public LiveMaintenanceInsideAPairingTests()
            : base(Write.Pairing)
        {
        }
    }

    /// <summary>A renewal approved with Database Maintenance open.</summary>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveMaintenanceInsideARenewalTests : LiveMaintenanceInsideASaveTests
    {
        public LiveMaintenanceInsideARenewalTests()
            : base(Write.Renewal)
        {
        }
    }

    /// <summary>A certificate given up with Database Maintenance open.</summary>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveMaintenanceInsideAGiveUpTests : LiveMaintenanceInsideASaveTests
    {
        public LiveMaintenanceInsideAGiveUpTests()
            : base(Write.GiveUp)
        {
        }
    }

    /// <summary>A renewal refused forever with Database Maintenance open.</summary>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveMaintenanceInsideAStandingAnswerTests : LiveMaintenanceInsideASaveTests
    {
        public LiveMaintenanceInsideAStandingAnswerTests()
            : base(Write.StandingAnswer)
        {
        }
    }
}
