using System.Linq;
using System.Threading;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Ui;
using KeePassGate.Testing;
using KeePassLib;
using System.Windows.Forms;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The adapter the tab writes through, and the part of it that is easy to leave out.
    /// </summary>
    /// <remarks>
    /// Marking a database is two things, and only one of them is obvious. The flag records that
    /// there is something to save; telling KeePass is what makes its window show it. Without the
    /// second, the title bar goes on claiming everything is on disk, and an operator who believes
    /// it closes KeePass having lost the change they just made.
    ///
    /// These tests ask about the second, because it is invisible from anywhere else: nothing fails,
    /// nothing is logged, and the only symptom is a window that quietly disagrees with the database
    /// behind it.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class OpenDatabaseTests
    {
        private TemporaryDatabase _database;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void Marking_a_database_records_it_and_tells_the_host()
        {
            var told = 0;
            var open = new OpenDatabase(_database.Database, () => told++);
            _database.Database.Modified = false;

            open.MarkModified();

            Assert.That(_database.Database.Modified, Is.True, "the database has to know");
            Assert.That(told, Is.EqualTo(1), "and so does the window showing it");
        }

        [Test]
        public void A_database_opened_from_a_URL_is_named_by_its_file_whatever_the_URL_holds()
        {
            // `|` is a character no Windows path may hold, and a URL can.
            _database.Database.Name = string.Empty;
            _database.Database.IOConnectionInfo.Path = "https://dav.invalid/folder/invented|copy.kdbx";

            Assert.That(new OpenDatabase(_database.Database).Name, Is.EqualTo("invented|copy.kdbx"));
        }

        [TestCase("https://dav.invalid/folder/invented.kdbx?token=not/a-real-token#part/two", "invented.kdbx")]
        [TestCase("https://name:not-a-real-password@dav.invalid?token=x", "dav.invalid")]
        [TestCase("https://name:not-a-real-password@dav.invalid/", "dav.invalid")]
        [TestCase("https://dav.invalid/me@home.kdbx", "me@home.kdbx")]
        [TestCase(@"C:\invented\a #1?.kdbx", "a #1?.kdbx")]
        public void A_database_is_named_by_no_part_of_a_URL_that_can_hold_a_secret(string path, string name)
        {
            _database.Database.Name = string.Empty;
            _database.Database.IOConnectionInfo.Path = path;
            Assert.That(new OpenDatabase(_database.Database).Name, Is.EqualTo(name));
        }

        [TestCase(10, 10, 10)]
        [TestCase(3, 3, 3)]
        [TestCase(1, 1, 1)]
        [TestCase(0, 0, 0)]
        [TestCase(-1, null, 12)]
        [TestCase(-2, null, 12)]
        [TestCase(int.MinValue, null, 12)]
        public void The_history_limit_is_read_as_KeePass_applies_it(int setting, int? read, int keptOfTwelve)
        {
            // `STORE.md` §622 and §636: KeePass keeps that many items at each backup, none at 0,
            // and every item at any value below 0, which the Store page reads as no limit.
            _database.Database.HistoryMaxItems = setting;
            var entry = new KeePassLib.PwEntry(true, true);
            _database.RootGroup.AddEntry(entry, true);
            for (var edit = 0; edit < 12; edit++)
            {
                entry.CreateBackup(_database.Database);
                entry.Strings.Set(KeePassLib.PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, "edit " + edit));
            }

            Assert.That((int)entry.History.UCount, Is.EqualTo(keptOfTwelve),
                "the history items KeePass keeps");
            Assert.That(new OpenDatabase(_database.Database).HistoryLimit, Is.EqualTo(read), "the limit the page reads");
        }

        [TestCase(-1L, null, 12)]
        [TestCase(-2L, null, 12)]
        [TestCase(long.MinValue, null, 12)]
        [TestCase(0L, 0L, 0)]
        [TestCase(1000000000L, 1000000000L, 12)]
        public void The_history_size_limit_is_read_as_KeePass_applies_it(long setting, long? read, int keptOfTwelve)
        {
            // `STORE.md` §622 and §636: with every item allowed by count, KeePass keeps the items
            // that fit the size, none at 0, and any size at a value below 0.
            _database.Database.HistoryMaxItems = -1;
            _database.Database.HistoryMaxSize = setting;

            Assert.That(Backups(12), Is.EqualTo(keptOfTwelve), "the history items KeePass keeps");
            Assert.That(new OpenDatabase(_database.Database).HistorySizeLimit, Is.EqualTo(read), "the limit the page reads");
        }

        [Test]
        public void The_history_size_limit_keeps_as_many_items_as_their_sizes_together_fit()
        {
            _database.Database.HistoryMaxItems = -1;
            _database.Database.HistoryMaxSize = -1;
            var probe = new KeePassLib.PwEntry(true, true);
            probe.Strings.Set(KeePassLib.PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, "edit 00"));
            var item = (long)probe.GetSize();

            _database.Database.HistoryMaxSize = 3 * item;
            Assert.That(Backups(12), Is.EqualTo(3));
        }

        /// <summary>The text box inside a number box, which typing writes into.</summary>
        internal static System.Windows.Forms.TextBox Edit(System.Windows.Forms.NumericUpDown box)
        {
            return box.Controls.OfType<System.Windows.Forms.TextBox>().Single();
        }

        /// <summary>
        /// The number of items of its history an entry keeps after this many backups, each of a
        /// title as long as the last.
        /// </summary>
        private int Backups(int count)
        {
            var entry = new KeePassLib.PwEntry(true, true);
            entry.Strings.Set(KeePassLib.PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, "edit 00"));
            _database.RootGroup.AddEntry(entry, true);
            for (var edit = 0; edit < count; edit++)
            {
                entry.CreateBackup(_database.Database);
                entry.Strings.Set(KeePassLib.PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, "edit " + edit.ToString("00", System.Globalization.CultureInfo.InvariantCulture)));
            }

            return (int)entry.History.UCount;
        }

        [Test]
        public void The_limits_a_dialog_shows_are_read_off_its_text_as_its_OK_would_write_them()
        {
            // `STORE.md` §636: switched off reads as no limit, a number as the box reads it, held
            // to its bounds, the size in MB, and a text that does not read as the database's own.
            _database.Database.HistoryMaxItems = 10;
            _database.Database.HistoryMaxSize = 6 * 1024 * 1024;
            using (var form = KeePassDialogs.NewDatabaseSettingsForm())
            {
                KeePassDialogs.InitializeFor(form, _database.Database);
                KeePassDialogs.LoadAdvancedPage(form);
                var open = new OpenDatabase(_database.Database, null, null, null, form);
                var items = (System.Windows.Forms.NumericUpDown)KeePassDialogs.Field(form, KeePassContract.DatabaseSettingsFormHistoryItemsNumberField);
                var size = (System.Windows.Forms.NumericUpDown)KeePassDialogs.Field(form, KeePassContract.DatabaseSettingsFormHistorySizeNumberField);

                Assert.That(open.ShownHistory.Items, Is.EqualTo(10));
                Assert.That(open.ShownHistory.Size, Is.EqualTo(6L * 1024 * 1024));

                Edit(items).Text = "3";
                Edit(size).Text = "2";
                Assert.That(open.ShownHistory.Items, Is.EqualTo(3));
                Assert.That(open.ShownHistory.Size, Is.EqualTo(2L * 1024 * 1024));

                Edit(items).Text = "three";
                Assert.That(open.ShownHistory.Items, Is.EqualTo(10), "a text that does not read: the database's own");

                ((System.Windows.Forms.CheckBox)KeePassDialogs.Field(form, KeePassContract.DatabaseSettingsFormHistoryItemsCheckField)).Checked = false;
                ((System.Windows.Forms.CheckBox)KeePassDialogs.Field(form, KeePassContract.DatabaseSettingsFormHistorySizeCheckField)).Checked = false;
                Assert.That(open.ShownHistory.Items, Is.Null);
                Assert.That(open.ShownHistory.Size, Is.Null);
            }

            using (var other = new System.Windows.Forms.Form())
            {
                Assert.That(new OpenDatabase(_database.Database, null, null, null, other).ShownHistory, Is.Null, "a dialog without the controls");
            }

            Assert.That(new OpenDatabase(_database.Database).ShownHistory, Is.Null, "no dialog");
        }

        [Test]
        public void A_size_limit_switched_off_in_Database_Settings_is_written_as_no_limit_and_one_set_is_written_in_MB()
        {
            foreach (var setting in new[] { new { On = false, Value = 7m, Read = default(long?) }, new { On = true, Value = 0m, Read = (long?)0 }, new { On = true, Value = 2m, Read = (long?)(2 * 1024 * 1024) } })
            {
                _database.Database.HistoryMaxSize = 6 * 1024 * 1024;
                using (var form = KeePassDialogs.NewDatabaseSettingsForm())
                {
                    KeePassDialogs.InitializeFor(form, _database.Database);
                    KeePassDialogs.LoadAdvancedPage(form);
                    KeePassDialogs.LoadRecycleBinPage(form);
                    ((System.Windows.Forms.CheckBox)KeePassDialogs.Field(form, "m_cbHistoryMaxSize")).Checked = setting.On;
                    ((System.Windows.Forms.NumericUpDown)KeePassDialogs.Field(form, "m_numHistoryMaxSize")).Value = setting.Value;

                    KeePassDialogs.PressOk(form);
                }

                Assert.That(new OpenDatabase(_database.Database).HistorySizeLimit, Is.EqualTo(setting.Read), setting.On + " " + setting.Value);
            }
        }

        [Test]
        public void A_limit_switched_off_in_Database_Settings_is_written_as_no_limit_and_a_limit_of_0_as_none()
        {
            // The Advanced tab's box and number, `m_cbHistoryMaxItems` and `m_numHistoryMaxItems`,
            // through the dialog's own OK: switched off writes -1, and the number goes down to 0.
            foreach (var setting in new[] { new { On = false, Value = 7m, Read = default(int?) }, new { On = true, Value = 0m, Read = (int?)0 }, new { On = true, Value = 3m, Read = (int?)3 } })
            {
                _database.Database.HistoryMaxItems = 10;
                using (var form = KeePassDialogs.NewDatabaseSettingsForm())
                {
                    KeePassDialogs.InitializeFor(form, _database.Database);
                    KeePassDialogs.LoadAdvancedPage(form);
                    KeePassDialogs.LoadRecycleBinPage(form);
                    var box = (System.Windows.Forms.CheckBox)KeePassDialogs.Field(form, "m_cbHistoryMaxItems");
                    var number = (System.Windows.Forms.NumericUpDown)KeePassDialogs.Field(form, "m_numHistoryMaxItems");
                    Assert.That(number.Minimum, Is.EqualTo(0m));
                    box.Checked = setting.On;
                    number.Value = setting.Value;

                    KeePassDialogs.PressOk(form);
                }

                Assert.That(new OpenDatabase(_database.Database).HistoryLimit, Is.EqualTo(setting.Read), setting.On + " " + setting.Value);
                Assert.That(_database.Database.HistoryMaxItems, Is.EqualTo(setting.Read ?? -1));
            }
        }

        [Test]
        public void A_database_with_nobody_listening_still_records_the_change()
        {
            // Everything above this interface is testable without a window to repaint, so the
            // notification is optional. The flag must not be.
            var open = new OpenDatabase(_database.Database);
            _database.Database.Modified = false;

            open.MarkModified();

            Assert.That(_database.Database.Modified, Is.True);
        }

        [Test]
        public void A_change_from_the_tab_is_in_the_database_and_not_yet_in_the_file()
        {
            // Asked of a real button and a real file, one layer below the tab: a panel on the live
            // database changes it as soon as it is asked, and the file is written when the database
            // is saved. On top of that, the tab's notice promises that nothing reaches even this
            // far until OK. If this ever stops being true in either direction, that sentence is a
            // lie in a place an operator relies on it.
            _database.Save();
            Assume.That(_database.Database.Modified, Is.False);

            PendingDatabase pending;
            using (var panel = NewPanel(out pending))
            {
                panel.CreateAuthority();

                Assert.That(Authority(), Is.False,
                    "nothing reaches the database before the dialog is accepted");
            }

            pending.Apply();

            Assert.That(_database.Database.Modified, Is.True, "the change is real now");
            Assert.That(Authority(), Is.True, "and it is in the database KeePass is holding");

            _database.CloseAndReopenWithoutSaving();

            Assert.That(Authority(), Is.False, "but nothing reached the file, because nobody saved");
        }

        [Test]
        public void Canceling_the_dialog_leaves_the_database_as_it_was()
        {
            // The other half of the notice on the tab, and the half nothing asserted. `Discard` is
            // what `AuthorityPanelFactory` calls for any result that is not OK.
            _database.Save();
            Assume.That(_database.Database.Modified, Is.False);

            PendingDatabase pending;
            using (var panel = NewPanel(out pending))
            {
                panel.CreateAuthority();
            }

            pending.Discard();

            Assert.That(Authority(), Is.False, "nothing was written");
            Assert.That(_database.Database.Modified, Is.False, "and nothing is waiting to be saved");
        }

        [Test]
        public void The_same_change_is_in_the_file_once_it_is_saved()
        {
            PendingDatabase pending;
            using (var panel = NewPanel(out pending))
            {
                panel.CreateAuthority();
            }

            pending.Apply();
            _database.SaveCloseAndReopen();

            Assert.That(Authority(), Is.True);
            Assert.That(_database.Database.Modified, Is.False,
                "a saved database has nothing left to save");
        }

        [Test]
        public void The_bin_a_waiting_Create_would_make_is_not_offered_as_a_former_bin()
        {
            // A reading draws the identifier of the bin it would make afresh each time, so the bin
            // the press recorded is not the bin a later drawing of the page would make.
            Assume.That(_database.Database.RecycleBinEnabled, Is.True);
            _database.Database.RecycleBinUuid = PwUuid.Zero;

            PendingDatabase pending;
            using (var panel = NewPanel(out pending))
            {
                panel.CreateAuthority();
                Assume.That(pending.AuthorityWaiting, Is.True);

                for (var drawing = 0; drawing < 2; drawing++)
                {
                    using (var reading = pending.Store.Read())
                    {
                        Assume.That(reading.InForce.BinsOutOfReach, Is.Not.Empty, "the press records the bin it makes");
                        Assert.That(BinActs.Releasable(reading), Is.Empty);
                    }

                    panel.Describe();
                }

                // `Visible` answers for every parent as well, so the page has to be in front.
                panel.CreateControl();
                var page = ControlTree.FindByName<TabPage>(panel, GateTab.StorePageName);
                ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName).SelectedTab = page;
                panel.PerformLayout();
                Assume.That(page.Visible, Is.True);
                Assert.That(ControlTree.FindByName<Control>(panel, GateTab.ReleaseBinsButtonName).Visible, Is.False);
            }
        }

        [Test]
        public void The_tab_holds_no_act_and_the_store_names_the_reason_when_the_dialogs_are_not_watched()
        {
            // The plugin's load logs a watch that did not start, and every write of the store is
            // refused from then on: the tab took the press all the same, and OK dropped it.
            using (var windows = new GlobalWindowManagerWindows())
            using (var never = new GroupDialogs(windows, NullGateLog.Instance))
            {
                var writer = new DatabaseWriter(CurrentThread.Instance, database => { }, null, never, NullGateLog.Instance);
                var pending = new PendingDatabase(
                    new OpenDatabase(_database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);

                Assert.That(pending.Store.Unwritable, Is.EqualTo(GroupDialogs.NotWatched));

                using (var panel = new AuthorityPanel(pending, new NeverAsked(), NullGateLog.Instance))
                {
                    panel.CreateAuthority();
                }

                Assert.That(pending.AuthorityWaiting, Is.False);
                Assert.That(pending.Apply(), Is.False);
                Assert.That(Authority(), Is.False);
            }
        }

        /// <summary>
        /// The panel as the plugin actually builds it, wrapped in the decorator that holds its
        /// writes back until the dialog is accepted.
        /// </summary>
        /// <remarks>
        /// Wrapped here because `AuthorityPanelFactory` always wraps, and a fixture that skipped it
        /// tested a panel this plugin never constructs: the whole hold-until-OK reversal could have
        /// been deleted and every test here would still have passed. `pending` stands for the
        /// dialog's answer, `Apply` for OK and `Discard` for Cancel.
        /// </remarks>
        private AuthorityPanel NewPanel(out PendingDatabase pending)
        {
            // With the writer the plugin hands it, which a write into the plugin's store at OK
            // goes through.
            var writer = new DatabaseWriter(CurrentThread.Instance, database => { }, null, null, NullGateLog.Instance);
            pending = new PendingDatabase(
                new OpenDatabase(_database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);

            return new AuthorityPanel(pending, new NeverAsked(), NullGateLog.Instance);
        }

        private bool Authority()
        {
            using (var reading = DatabaseAuthority.Of(_database.Database, null).Read())
            {
                return reading.IsPresent;
            }
        }
    }
}
