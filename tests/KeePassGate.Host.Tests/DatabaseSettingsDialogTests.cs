using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The tab against the real dialog and a real database, rather than against a stand-in shaped
    /// like them. This is what catches a KeePass whose settings dialog builds its tabs
    /// differently, and a plugin that cannot find the database it is meant to be editing.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class DatabaseSettingsDialogTests
    {
        private TemporaryDatabase _database;
        private Form _form;
        private TabPageInjector _injector;
        private InvitationBook _book;
        private IReadOnlyList<string> _originalCaptions;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _form = KeePassDialogs.NewDatabaseSettingsForm();
            KeePassDialogs.InitializeFor(_form, _database.Database);
            _book = new InvitationBook(NullGateLog.Instance);

            // The writer the plugin hands the tab, which a write into the plugin's store at OK
            // goes through.
            var writer = new DatabaseWriter(CurrentThread.Instance, database => { }, null, null, NullGateLog.Instance);
            _injector = new TabPageInjector(
                new AuthorityPanelFactory(
                    new DialogDatabases(NullGateLog.Instance, null, writer),
                    new AlwaysConfirms(),
                    NullGateLog.Instance,
                    _book,
                    null,
                    null,
                    new AdmissionAudit(NullGateAudit.Instance),
                    new SessionRefusals(),
                    new ApprovalBook()),
                NullGateLog.Instance);

            _originalCaptions = Captions();
        }

        [TearDown]
        public void TearDown()
        {
            _injector.DetachAll();
            _form.Dispose();
            _book.Dispose();
            _database.Dispose();
        }

        [Test]
        public void KeePass_brings_its_own_tabs_and_we_add_exactly_one_after_them()
        {
            Assume.That(_originalCaptions, Is.Not.Empty);

            Assert.That(_injector.Attach(_form), Is.True);

            Assert.That(Captions(), Is.EqualTo(_originalCaptions.Concat(new[] { GateTab.Text }).ToList()));
        }

        [Test]
        public void The_tab_lands_on_the_tab_control_KeePass_names_m_tabMain()
        {
            _injector.Attach(_form);

            var tabs = ControlTree.FindByName<TabControl>(_form, KeePassContract.DatabaseSettingsTabControlName);
            Assert.That(tabs.TabPages.Cast<TabPage>().Any(p => p.Name == GateTab.PageControlName), Is.True);
        }

        [Test]
        public void The_tab_finds_the_database_the_dialog_is_editing()
        {
            _injector.Attach(_form);

            Assert.That(Text(GateTab.StatusLabelName), Is.EqualTo(AuthorityDescription.AbsentHeadline),
                "A tab that cannot reach the database says so, and this one must not have to.");
        }

        [Test]
        public void Creating_from_the_tab_writes_into_the_real_database_when_the_dialog_is_accepted()
        {
            _injector.Attach(_form);

            Panel().CreateAuthority();

            Assert.That(HoldsAnAuthority(), Is.False,
                "the authority reached the database before anybody pressed OK");
            Assert.That(Text(GateTab.StatusLabelName), Is.EqualTo(AuthorityDescription.PresentHeadline),
                "and the page has to show what OK would produce");

            KeePassDialogs.Accept(_form);

            Assert.That(HoldsAnAuthority(), Is.True);
        }

        [Test]
        public void A_store_created_at_the_dialog_s_OK_makes_the_bin_and_KeePass_s_own_OK_leaves_it()
        {
            // `STORE.md` §619: the Create that starts a store makes the bin where the database
            // keeps one and has none. KeePass's own OK writes the recycle bin choice the page
            // loaded, which names no group here, in its button's handler, and the tab applies as
            // `FormClosed` is raised after it, so nothing of the dialog comes back over the bin.
            _database.Database.RecycleBinEnabled = true;
            _database.Database.RecycleBinUuid = PwUuid.Zero;
            KeePassDialogs.LoadRecycleBinPage(_form);
            _injector.Attach(_form);

            Panel().CreateAuthority();
            KeePassDialogs.PressOk(_form);
            Assume.That(_database.Database.RecycleBinUuid.Equals(PwUuid.Zero), Is.True, "KeePass's OK wrote its choice of no bin");
            KeePassDialogs.Accept(_form);

            var bin = KdbxVault.Bin(_database.Database, _database.RootGroup);
            Assert.That(bin, Is.Not.Null, "the Create made the bin, and nothing took it back");
            Assert.That(bin.ParentGroup, Is.SameAs(_database.RootGroup));
            using (var reading = DatabaseAuthority.Store(_database.Database).Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Does.Contain(KeePassGate.Hex.Of(bin.Uuid.UuidBytes)), "and recorded it");
            }
        }

        [Test]
        public void Canceling_the_dialog_leaves_the_database_as_it_was()
        {
            // What the whole waiting arrangement is for. This dialog keeps no copy of anything this
            // plugin writes, so before it, Cancel undid nothing the tab had done.
            _injector.Attach(_form);

            // Cleared rather than assumed, for the reason the test below says: a fresh database
            // does not reliably start unmodified once KeePass's own statics have been loaded.
            _database.Database.Modified = false;

            Panel().CreateAuthority();
            KeePassDialogs.Cancel(_form);

            Assert.That(HoldsAnAuthority(), Is.False);
            Assert.That(_database.Database.Modified, Is.False,
                "and KeePass is not asked to save a change that was canceled");
        }

        [Test]
        public void Creating_from_the_tab_marks_the_database_as_needing_a_save()
        {
            _injector.Attach(_form);

            // Established rather than assumed. A fresh database does not reliably start unmodified
            // once other fixtures have loaded KeePass's own statics, and an assumption there turns
            // this into a test that quietly does not run whenever the whole tier does.
            _database.Database.Modified = false;

            Panel().CreateAuthority();

            Assert.That(_database.Database.Modified, Is.False, "nothing has landed yet");

            KeePassDialogs.Accept(_form);

            Assert.That(_database.Database.Modified, Is.True,
                "Without this KeePass has no reason to write the authority to disk.");
        }

        [Test]
        public void A_dialog_nobody_changed_anything_on_is_not_marked_at_all()
        {
            // Opening a settings dialog, looking at the tab and pressing OK leaves the tab's part of
            // the database with nothing to save. The dialog is closed here as KeePass's own OK
            // would close it, without the handler in KeePass's main window that marks the database
            // changed after every accepted settings dialog: what this pins is that the tab adds
            // no mark of its own.
            _injector.Attach(_form);
            _database.Database.Modified = false;

            KeePassDialogs.Accept(_form);

            Assert.That(_database.Database.Modified, Is.False);
        }

        [Test]
        public void Canceling_the_dialog_takes_back_the_invitation_made_on_it()
        {
            // An invitation is not the database's, so the buffer that makes Cancel mean Cancel for
            // everything else on the tab never held it, and a code copied before Cancel used to
            // stay good for its whole lifetime.
            DatabaseAuthority.Of(_database.Database, NullGateLog.Instance).Create();
            _injector.Attach(_form);

            Panel().InviteClient();
            Assert.That(_book.Outstanding(), Has.Count.EqualTo(1),
                "the code is good while the dialog is open, so a program can pair before OK");

            KeePassDialogs.Cancel(_form);

            Assert.That(_book.Outstanding(), Is.Empty);
        }

        [Test]
        public void Accepting_the_dialog_keeps_the_invitation_made_on_it()
        {
            DatabaseAuthority.Of(_database.Database, NullGateLog.Instance).Create();
            _injector.Attach(_form);

            Panel().InviteClient();
            KeePassDialogs.Accept(_form);

            Assert.That(_book.Outstanding(), Has.Count.EqualTo(1));
        }

        [Test]
        public void The_tab_shows_what_is_already_in_the_database()
        {
            DatabaseAuthority.Of(_database.Database, NullGateLog.Instance).Create();

            _injector.Attach(_form);

            Assert.That(Text(GateTab.StatusLabelName), Is.EqualTo(AuthorityDescription.PresentHeadline));
            Assert.That(Button(GateTab.CreateButtonName).Enabled, Is.False);
            Assert.That(Button(GateTab.DeleteButtonName).Enabled, Is.True);
        }

        [Test]
        public void Deleting_from_the_tab_empties_the_real_database()
        {
            DatabaseAuthority.Of(_database.Database, NullGateLog.Instance).Create();
            _injector.Attach(_form);

            Panel().DeleteAuthority();

            Assert.That(Text(GateTab.StatusLabelName), Is.EqualTo(AuthorityDescription.RetiredHeadline));
            Assert.That(HoldsAnAuthority(), Is.True,
                "gone from the database before anybody pressed OK");

            KeePassDialogs.Accept(_form);

            Assert.That(HoldsAnAuthority(), Is.False);
        }

        [Test]
        public void A_dialog_with_no_database_behind_it_says_so_rather_than_guessing()
        {
            using (var bare = KeePassDialogs.NewDatabaseSettingsForm())
            {
                _injector.Attach(bare);

                var status = ControlTree.FindByName<Label>(bare, GateTab.StatusLabelName);
                Assert.That(status.Text, Is.EqualTo(AuthorityDescription.NoDatabaseHeadline));

                _injector.Detach(bare);
            }
        }

        [Test]
        public void Attaching_does_not_disturb_which_tab_KeePass_had_selected()
        {
            var tabs = ControlTree.FindByName<TabControl>(_form, KeePassContract.DatabaseSettingsTabControlName);
            var selected = tabs.SelectedTab;

            _injector.Attach(_form);

            Assert.That(tabs.SelectedTab, Is.SameAs(selected));
        }

        [Test]
        public void Detaching_leaves_the_dialog_exactly_as_KeePass_built_it()
        {
            _injector.Attach(_form);

            _injector.Detach(_form);

            Assert.That(Captions(), Is.EqualTo(_originalCaptions));
            Assert.That(ControlTree.FindByName<TabPage>(_form, GateTab.PageControlName), Is.Null);
        }

        [Test]
        public void The_dialog_is_only_ever_decorated_once()
        {
            _injector.Attach(_form);
            _injector.Attach(_form);

            Assert.That(Captions().Count(c => c == GateTab.Text), Is.EqualTo(1));
        }

        /// <summary>Whether any authority stands in the real database's store.</summary>
        [Test]
        public void A_history_limit_typed_on_the_Advanced_tab_is_stated_when_the_KPG_tab_comes_forward_and_left_as_typed()
        {
            // `STORE.md` §636: the tab is put on the dialog as it loads, before KeePass fills the
            // Advanced tab; the operator then types a limit there and comes back. The page states
            // the limit typed, before OK, and reads it without committing the edit.
            _injector.Attach(_form);
            KeePassDialogs.LoadAdvancedPage(_form);
            KeePassDialogs.LoadRecycleBinPage(_form);
            var strip = ControlTree.FindByName<TabControl>(_form, KeePassContract.DatabaseSettingsTabControlName);
            Assume.That(strip.Handle, Is.Not.EqualTo(System.IntPtr.Zero));
            var ours = strip.TabPages.Cast<TabPage>().Single(page => page.Name == GateTab.PageControlName);
            var advanced = strip.TabPages.Cast<TabPage>().Single(page => page.Contains((Control)KeePassDialogs.Field(_form, KeePassContract.DatabaseSettingsFormHistoryItemsNumberField)));
            strip.SelectedTab = ours;
            StorePageInFront();
            Assume.That(History().Text, Is.Empty, "the database keeps KeePass's own 10");

            strip.SelectedTab = advanced;
            var number = (NumericUpDown)KeePassDialogs.Field(_form, KeePassContract.DatabaseSettingsFormHistoryItemsNumberField);
            Assume.That(((CheckBox)KeePassDialogs.Field(_form, KeePassContract.DatabaseSettingsFormHistoryItemsCheckField)).Checked, Is.True);
            Typing(number, "3");
            strip.SelectedTab = ours;

            Assert.That(History().Text, Is.EqualTo(StorePanel.HistoryLine(3)));
            Assert.That(Typed(number), Is.True, "the edit is still pending: nothing asked the box its value");
            Assert.That(number.Text, Is.EqualTo("3"), "and still reads as typed");
            Assert.That(_database.Database.HistoryMaxItems, Is.EqualTo(10), "nothing written before OK");
        }

        [Test]
        public void A_limit_typed_that_OK_would_cut_a_record_counting_by_its_history_with_is_stated_and_OK_stops_the_store()
        {
            // `STORE.md` §622 and §636: a revocation edited by hand, then twice more, counts by the
            // third item of its history; 2 typed on the Advanced tab is stated as stopping the
            // store, and the dialog's own OK then does.
            var created = DatabaseAuthority.Of(_database.Database, null).Create();
            Assume.That(created.Succeeded, Is.True, created.Message);
            StoreSeeds.Revoke(DatabaseAuthority.Store(_database.Database), new string('c', 64));
            var revoked = _database.Database.RootGroup.GetEntries(true)
                .Single(entry => entry.Strings.ReadSafe(StoreFormat.KindField) == StoreKinds.Revoked);
            for (var edit = 0; edit < 3; edit++)
            {
                revoked.CreateBackup(_database.Database);
                revoked.Strings.Set(StoreFormat.DataField, new KeePassLib.Security.ProtectedString(true, "{\"edited\":\"" + edit + "\"}"));
            }

            Assume.That(State(), Is.EqualTo(StoreState.Whole));
            _injector.Attach(_form);
            KeePassDialogs.LoadAdvancedPage(_form);
            KeePassDialogs.LoadRecycleBinPage(_form);
            var strip = ControlTree.FindByName<TabControl>(_form, KeePassContract.DatabaseSettingsTabControlName);
            Assume.That(strip.Handle, Is.Not.EqualTo(System.IntPtr.Zero));
            var ours = strip.TabPages.Cast<TabPage>().Single(page => page.Name == GateTab.PageControlName);
            var number = (NumericUpDown)KeePassDialogs.Field(_form, KeePassContract.DatabaseSettingsFormHistoryItemsNumberField);
            strip.SelectedTab = ours;
            StorePageInFront();

            strip.SelectedTab = strip.TabPages.Cast<TabPage>().Single(page => page.Contains(number));
            Typing(number, "3");
            strip.SelectedTab = ours;
            Assert.That(History().Text, Is.EqualTo(StorePanel.HistoryLine(3)), "the third item kept");

            strip.SelectedTab = strip.TabPages.Cast<TabPage>().Single(page => page.Contains(number));
            Typing(number, "2");
            strip.SelectedTab = ours;
            Assert.That(History().Text, Is.EqualTo(StorePanel.OkStopsLine));

            KeePassDialogs.PressOk(_form);
            Assert.That(State(), Is.EqualTo(StoreState.Stopped), "and the dialog's own OK stops it");
        }

        private StoreState State()
        {
            using (var reading = new KdbxStore(_database.Database, GateVersion.Current, null).Read())
            {
                return reading.State;
            }
        }

        [Test]
        public void Before_the_dialog_s_tabs_are_switched_the_page_reads_the_database_s_own_limit()
        {
            // The Advanced tab is filled after the tab is put on the dialog, so until then its
            // controls hold what the designer put there.
            _database.Database.HistoryMaxItems = 4;
            _injector.Attach(_form);
            StorePageInFront();

            Assert.That(History().Text, Is.EqualTo(StorePanel.HistoryLine(4)));
        }

        /// <summary>
        /// Text typed into a number box, into the text box inside it, which sets the box's own flag that
        /// an edit is pending, and only asking its `Value` clears it.
        /// </summary>
        private static void Typing(NumericUpDown box, string text)
        {
            OpenDatabaseTests.Edit(box).Text = text;
        }

        private static bool Typed(NumericUpDown box)
        {
            return (bool)UserEdit.GetValue(box, null);
        }

        private static readonly System.Reflection.PropertyInfo UserEdit =
            typeof(UpDownBase).GetProperty("UserEdit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        private void StorePageInFront()
        {
            var inner = ControlTree.FindByName<TabControl>(_form, GateTab.SubTabsName);
            Assume.That(inner.Handle, Is.Not.EqualTo(System.IntPtr.Zero));
            inner.SelectedTab = ControlTree.FindByName<TabPage>(_form, GateTab.StorePageName);
            Panel().Describe();
        }

        private Control History()
        {
            var line = ControlTree.FindByName<Control>(_form, GateTab.StoreHistoryName);
            Assert.That(line, Is.Not.Null, "no note about the history");
            return line;
        }

        private bool HoldsAnAuthority()
        {
            using (var reading = new KdbxStore(_database.Database, GateVersion.Current, null).Read())
            {
                return reading.Answering.Count > 0;
            }
        }

        private AuthorityPanel Panel()
        {
            var panel = ControlTree.FindByName<AuthorityPanel>(_form, GateTab.PanelControlName);
            Assert.That(panel, Is.Not.Null, "the tab holds no panel");
            return panel;
        }

        private string Text(string controlName)
        {
            var label = ControlTree.FindByName<Label>(_form, controlName);
            Assert.That(label, Is.Not.Null, "no label called " + controlName);
            return label.Text;
        }

        private Button Button(string controlName)
        {
            var button = ControlTree.FindByName<Button>(_form, controlName);
            Assert.That(button, Is.Not.Null, "no button called " + controlName);
            return button;
        }

        private IReadOnlyList<string> Captions()
        {
            var tabs = ControlTree.FindByName<TabControl>(_form, KeePassContract.DatabaseSettingsTabControlName);
            return tabs == null
                ? new List<string>()
                : tabs.TabPages.Cast<TabPage>().Select(p => p.Text).ToList();
        }

        private sealed class AlwaysConfirms : IOperatorPrompt
        {
            public bool Confirm(string title, string question)
            {
                return true;
            }

            public void Tell(string title, string news)
            {
            }
        }
    }
}
