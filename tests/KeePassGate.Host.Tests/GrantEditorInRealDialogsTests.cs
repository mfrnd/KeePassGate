using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePassGate.Testing;
using KeePassGate;
using KeePassGate.Acl;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The grant editor against KeePass's real group and entry dialogs and the plugin's store in a
    /// real database: what the tab reads, why the tab takes no press, and what an OK writes.
    /// </summary>
    /// <remarks>
    /// `GrantSheetTests` and `GrantPanelTests` settle what the editor decides. This settles what
    /// only KeePass and a real database can answer: **a rule changed on the tab is written into
    /// the plugin's store as the dialog closes with OK**, marking the database, and nothing of the
    /// node itself changes for it.
    ///
    /// KeePass's dialogs are constructed and read, never shown: the group dialog, shown outside a
    /// running KeePass, throws inside the message pump. For the tests of the close itself, the tab
    /// from KeePass's dialog is put on a plain modal form, whose own loop raises the close as
    /// KeePass's dialog raises it.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class GrantEditorInRealDialogsTests
    {
        private TemporaryDatabase _database;
        private ImageList _icons;
        private WarningLog _log;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _log = new WarningLog();

            // The entry dialog refuses a null one, and what is in it is never looked at here.
            _icons = new ImageList();
        }

        [TearDown]
        public void TearDown()
        {
            _icons.Dispose();
            _database.Dispose();
        }

        [Test]
        public void A_group_dialog_is_read_as_the_group_it_is_about()
        {
            var group = GroupUnderRoot("Fictitious");

            using (var dialog = new GroupForm())
            {
                dialog.InitEx(group, false, null, _database.Database);

                var node = NodeDialog.Of(dialog, null);

                Assert.That(node.Group, Is.SameAs(group));
                Assert.That(node.Entry, Is.Null);
                Assert.That(node.Node, Is.EqualTo(Hex.Of(group.Uuid.UuidBytes)));
                Assert.That(node.Parent, Is.SameAs(_database.RootGroup));
                Assert.That(node.ReadOnlyReason, Is.Null);
                Assert.That(node.Scope, Is.EqualTo(GrantTab.GroupScope));
            }
        }

        [Test]
        public void The_root_group_s_dialog_is_headed_by_a_line_of_its_own()
        {
            // Nothing is inherited at the root group, so the line about inherited rules is no
            // line for the root.
            using (var dialog = GroupDialog(_database.RootGroup))
            {
                Assert.That(NodeDialog.Of(dialog, null).Scope, Is.EqualTo(GrantTab.RootScope));
            }
        }

        [Test]
        public void Several_entries_edited_together_take_no_press_and_show_no_entry_s_rules()
        {
            // KeePass merges the selection into a synthetic entry and writes the result back over
            // all of them, so that entry is no entry the store holds rules for.
            var group = GroupUnderRoot("Fictitious");
            var merged = new object[] { new[] { EntryIn(group), EntryIn(group) }, _database.Database, null };
            var context = typeof(PwEntryForm).Assembly
                .GetType("KeePass.Util.MultipleValues.MultipleValuesEntryContext")
                .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)[0]
                .Invoke(merged);

            using (var dialog = new PwEntryForm())
            {
                dialog.InitEx((PwEntry)merged[2], PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                typeof(PwEntryForm).GetProperty("MultipleValuesEntryContext").SetValue(dialog, context, null);

                var tab = Tabs().TabFor(dialog);

                Assert.That(tab.Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.SeveralEntries));
                Assert.That(tab.Sheet.Rows, Is.Empty);
                Assert.That(tab.Rules, Is.Null, "nothing is written from such a tab");
            }
        }

        [Test]
        public void A_dialog_that_names_no_database_takes_no_press_and_is_logged_once()
        {
            var group = GroupUnderRoot("Fictitious");

            using (var dialog = new GroupForm())
            using (var window = new Control())
            {
                dialog.InitEx(group, false, null, _database.Database);
                typeof(GroupForm).GetField(KeePassContract.NodeFormDatabaseField, BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(dialog, null);

                using (new GrantPanelFactory(Tabs(), _log, null, new Telling(), window, null).CreatePanel(dialog))
                {
                    Assert.That(_log.Warnings, Has.Count.EqualTo(1), string.Join(" | ", _log.Warnings));
                }

                Assert.That(Tabs().TabFor(dialog).Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.NoDatabase));
            }
        }

        [TestCase(KeePassContract.EntryFormMultipleField)]
        [TestCase(KeePassContract.EntryFormEditModeField)]
        public void An_entry_dialog_that_does_not_tell_what_it_edits_takes_no_press(string missing)
        {
            // A KeePass that renamed the field of the merged selection or of the mode. Read as a
            // field holding nothing, the dialog would be about a single entry as it stands.
            var entry = EntryIn(GroupUnderRoot("Fictitious"));
            var fields = new (string Name, Type Type, object Value)[]
            {
                (KeePassContract.EntryFormEntryField, typeof(PwEntry), entry),
                (KeePassContract.NodeFormDatabaseField, typeof(PwDatabase), _database.Database),
                (KeePassContract.EntryFormMultipleField, typeof(object), null),
                (KeePassContract.EntryFormEditModeField, typeof(PwEditMode), PwEditMode.EditExistingEntry)
            };

            using (var dialog = Emitted(KeePassContract.EntryFormTypeName, fields))
            {
                Assume.That(NodeDialog.Of(dialog, null).ReadOnlyReason, Is.Null);
            }

            using (var dialog = Emitted(KeePassContract.EntryFormTypeName, fields.Where(field => field.Name != missing).ToArray()))
            {
                Assert.That(Tabs().TabFor(dialog).Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.EntryUntold));
            }
        }

        [Test]
        public void A_dialog_that_names_no_node_or_keeps_its_database_as_another_type_takes_no_press()
        {
            (string, Type, object) group = (KeePassContract.GroupFormGroupField, typeof(PwGroup), null);
            (string, Type, object) entry = (KeePassContract.EntryFormEntryField, typeof(PwEntry), null);
            (string, Type, object) merged = (KeePassContract.EntryFormMultipleField, typeof(object), null);
            (string, Type, object) mode = (KeePassContract.EntryFormEditModeField, typeof(PwEditMode), PwEditMode.EditExistingEntry);
            (string, Type, object) database = (KeePassContract.NodeFormDatabaseField, typeof(PwDatabase), _database.Database);
            (string, Type, object) other = (KeePassContract.NodeFormDatabaseField, typeof(object), _database.Database);

            using (var noGroup = Emitted(KeePassContract.GroupFormTypeName, group, database))
            using (var noEntry = Emitted(KeePassContract.EntryFormTypeName, entry, merged, mode, database))
            using (var noDatabase = Emitted(KeePassContract.GroupFormTypeName, group, other))
            {
                Assert.That(NodeDialog.Of(noGroup, null).ReadOnlyReason, Is.EqualTo(GrantTab.NoGroup));
                Assert.That(NodeDialog.Of(noGroup, null).Scope, Is.EqualTo(GrantTab.GroupScope));
                Assert.That(NodeDialog.Of(noEntry, null).ReadOnlyReason, Is.EqualTo(GrantTab.NoEntry));
                Assert.That(NodeDialog.Of(noDatabase, null).ReadOnlyReason, Is.EqualTo(GrantTab.NoDatabase));
            }
        }

        /// <summary>
        /// A form with the name of a KeePass dialog and these fields, emitted because a class of
        /// that name in this assembly would shadow KeePass's own for every other test.
        /// </summary>
        private static Form Emitted(string typeName, params (string Name, Type Type, object Value)[] fields)
        {
            var type = AppDomain.CurrentDomain
                .DefineDynamicAssembly(new AssemblyName("EmittedDialog"), System.Reflection.Emit.AssemblyBuilderAccess.Run)
                .DefineDynamicModule("EmittedDialog")
                .DefineType(typeName, TypeAttributes.Public | TypeAttributes.Class, typeof(Form));
            foreach (var field in fields)
            {
                type.DefineField(field.Name, field.Type, FieldAttributes.Private);
            }

            type.DefineDefaultConstructor(MethodAttributes.Public);
            var built = type.CreateType();
            var dialog = (Form)Activator.CreateInstance(built);
            foreach (var field in fields)
            {
                built.GetField(field.Name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(dialog, field.Value);
            }

            return dialog;
        }

        [Test]
        public void A_dialog_about_no_node_states_its_reason_once()
        {
            using (var dialog = new Form())
            using (var window = new Control())
            using (var panel = new GrantPanelFactory(Tabs(), null, null, new Telling(), window, null).CreatePanel(dialog))
            {
                var scope = ControlTree.FindByName<Label>(panel, GrantTab.ScopeLabelName);
                var warning = ControlTree.FindByName<Label>(panel, GrantTab.WarningLabelName);

                Assert.That(warning.Text, Is.EqualTo(GrantTab.NoNode));
                Assert.That(warning.Visible, Is.True);
                Assert.That(scope.Visible, Is.False, "the line at the top stands over no tab that takes no change");
            }
        }

        [Test]
        public void A_database_with_no_authority_yet_takes_no_press()
        {
            using (var dialog = GroupDialog(_database.RootGroup))
            {
                var tab = Tabs().TabFor(dialog);

                Assert.That(tab.Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.NoAuthorityYet));
                Assert.That(tab.Rules, Is.Null);
            }
        }

        [Test]
        public void A_session_whose_dialogs_are_not_watched_takes_no_press()
        {
            Seed();
            using (var dialog = GroupDialog(_database.RootGroup))
            {
                var tab = new NodeDialogs(_log, null).TabFor(dialog);

                Assert.That(tab.Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.NotWatched));
                Assert.That(tab.Rules, Is.Null);
            }
        }

        [Test]
        public void A_group_of_the_plugin_s_store_takes_no_press()
        {
            Seed();
            var store = _database.RootGroup.Groups.Single(group => StoreNodes.Holds(group));

            using (var dialog = GroupDialog(store))
            {
                Assert.That(Tabs().TabFor(dialog).Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.StoreNode));
            }
        }

        [Test]
        public void A_history_revision_takes_no_press_and_shows_the_rules_of_the_entry_as_the_rules_stand_now()
        {
            Seed();
            var entry = EntryIn(GroupUnderRoot("Fictitious"));
            StoreSeeds.Rule(Store(), NodeOf(entry), ("reader", "R"));
            entry.CreateBackup(_database.Database);
            StoreSeeds.Rule(Store(), NodeOf(entry), ("reader", "RL"));
            var revision = entry.History.GetAt(0);

            using (var dialog = new PwEntryForm())
            {
                dialog.InitEx(revision, PwEditMode.ViewReadOnlyEntry, _database.Database, _icons, false, false);

                var tab = Tabs().TabFor(dialog);

                Assert.That(tab.Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.EarlierVersion));
                Assert.That(tab.Rules, Is.Null);
                Assert.That(tab.Sheet.Rows.Single().Mask, Is.EqualTo(".R...L.."), "the rule of the entry as it stands now");
            }
        }

        [Test]
        public void An_earlier_version_read_from_the_file_shows_every_row_the_entry_shows_as_the_rules_stand_now()
        {
            // KeePass reads a revision from the file with no group above it, and its History view
            // opens the entry dialog over the revision as read only: a tab reading what arrives at
            // the revision's own group would show no rule from above, no limit and no rule of a
            // name gone. The tab finds the entry as the entry stands by the revision's identifier.
            Seed();
            foreach (var name in new[] { "reader", "deploy", "ops" })
            {
                StoreSeeds.Name(Store(), name);
            }

            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(group), ("reader", "RL"), ("deploy", "CRUL"), ("retired", "R"));
            StoreSeeds.Rule(Store(), NodeOf(entry), ("ops", "CR"));
            StoreSeeds.TakeOff(Store(), NodeOf(entry), "deploy", "R");
            entry.CreateBackup(_database.Database);
            _database.SaveCloseAndReopen();

            var current = _database.RootGroup.FindEntry(entry.Uuid, true);
            Assert.That(current, Is.Not.Null);
            var revision = current.History.GetAt(0);
            Assert.That(revision.ParentGroup, Is.Null, "a revision read from the file knows no group");

            using (var shown = EntryDialog(current, PwEditMode.EditExistingEntry))
            using (var dialog = EntryDialog(revision, PwEditMode.ViewReadOnlyEntry))
            {
                var now = Tabs().TabFor(shown).Sheet.Rows.Select(row => row.ToString()).ToList();
                var tab = Tabs().TabFor(dialog);

                Assert.That(tab.Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.EarlierVersion));
                Assert.That(tab.Rules, Is.Null, "nothing is written from such a tab");
                Assert.That(now.Count, Is.EqualTo(5), string.Join(" | ", now));
                Assert.That(tab.Sheet.Rows.Select(row => row.ToString()), Is.EqualTo(now), "every row of the entry as the rules stand now");
                Assert.That(tab.Sheet.Rows.Select(row => row.Kind), Is.SupersetOf(new[] { GrantRowKind.Own, GrantRowKind.Inherited, GrantRowKind.Limit }));
                Assert.That(tab.Sheet.Rows.SelectMany(row => row.States), Does.Contain(GrantState.NoProfile));
            }
        }

        [Test]
        public void The_tab_shows_the_node_s_rules_and_what_arrives_from_the_group_above()
        {
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(group), ("reader", "RL"));
            StoreSeeds.Rule(Store(), NodeOf(entry), ("ops", "CR"));

            using (var dialog = EntryDialog(entry, PwEditMode.EditExistingEntry))
            {
                var tab = Tabs().TabFor(dialog);

                Assert.That(tab.Sheet.CanEdit, Is.True);
                Assert.That(tab.Sheet.Rows.Select(row => row.Profile + " " + row.Mask + " " + row.Kind), Is.EqualTo(new[]
                {
                    "ops CR...... Own",
                    "reader .R...L.. Inherited",
                }));
            }
        }

        [Test]
        public void The_Add_Entry_dialog_shows_what_arrives_at_the_group_the_entry_is_added_to()
        {
            Seed();
            var group = GroupUnderRoot("Fictitious");
            StoreSeeds.Rule(Store(), NodeOf(group), ("reader", "RL"));

            // Add Entry gives its entry the group and puts the entry into the group at OK, read off
            // KeePass 2.62's IL: `MainForm.AddEntryEx` sets `PwEntry.ParentGroup` before `InitEx`
            // and calls `PwGroup.AddEntry` after the dialog. Set here as that method sets it,
            // because `AddEntryEx` needs KeePass's main window, which this process has none of,
            // and the setter is internal to KeePass.
            var entry = new PwEntry(true, true);
            typeof(PwEntry).GetProperty("ParentGroup").SetValue(entry, group, null);
            Assume.That(group.Entries.UCount, Is.Zero);

            using (var dialog = EntryDialog(entry, PwEditMode.AddNewEntry))
            {
                var tab = Tabs().TabFor(dialog);

                Assert.That(tab.Sheet.Rows.Single().Kind, Is.EqualTo(GrantRowKind.Inherited));
                Assert.That(tab.Sheet.Rows.Single().Mask, Is.EqualTo(".R...L.."));

                tab.Sheet.Set("reader", ".R......");
                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                Assert.That(Read().At(NodeOf(entry)).Row("reader").Grants.Select(VerbMask.LetterOf), Is.EquivalentTo(new[] { 'R' }),
                    "the rule of the entry being added, under the entry's identifier");
            }
        }

        [Test]
        public void OK_writes_the_rule_into_the_store_and_marks_the_database_with_the_entry_unchanged()
        {
            Seed();
            var entry = EntryIn(GroupUnderRoot("Fictitious"));
            var modified = entry.LastModificationTime;
            var history = entry.History.UCount;
            var records = StoreEntries();
            _database.Database.Modified = false;

            using (var dialog = EntryDialog(entry, PwEditMode.EditExistingEntry))
            {
                var tab = Tabs().TabFor(dialog);
                Assert.That(tab.Sheet.Set("reader", ".R...L.."), Is.Null);
                Assert.That(StoreEntries(), Is.EqualTo(records), "a press writes nothing");

                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
            }

            Assert.That(_database.Database.Modified, Is.True, "the store's write marks the database");
            Assert.That(StoreEntries(), Is.GreaterThan(records), "a version and a summary entry");
            Assert.That(entry.LastModificationTime, Is.EqualTo(modified), "a rule is no part of its node");
            Assert.That(entry.History.UCount, Is.EqualTo(history));
            Assert.That(entry.CustomData.Count, Is.Zero, "nothing in the node's custom data");

            var row = Read().At(NodeOf(entry)).Row("reader");
            Assert.That(row.Answers, Is.True, "the gate reads the rule at its next hold");
            Assert.That(VerbMask.Of(row.Grants), Is.EqualTo(".R...L.."));
        }

        [Test]
        [Desktop]
        public void OK_on_the_dialog_writes_once_the_dialog_has_closed_and_Cancel_writes_nothing()
        {
            Seed();
            var group = GroupUnderRoot("Fictitious");

            foreach (var result in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                var records = StoreEntries();
                var prompt = new Telling();
                using (var groupDialog = GroupDialog(group))
                {
                    var tab = Tabs().TabFor(groupDialog);
                    Closed(tab, prompt, result, panel => panel.SetGrant("reader", ".R......"));
                }

                Assert.That(prompt.Told, Is.Zero, result.ToString());
                if (result == DialogResult.OK)
                {
                    Assert.That(StoreEntries(), Is.GreaterThan(records));
                    Assert.That(VerbMask.Of(Read().At(NodeOf(group)).Row("reader").Grants), Is.EqualTo(".R......"));
                }
                else
                {
                    Assert.That(StoreEntries(), Is.EqualTo(records), "Cancel and Escape write nothing");
                }
            }
        }

        [Test]
        public void OK_on_Add_Group_writes_the_new_group_s_rule_though_the_open_dialog_held_saves_back()
        {
            // KeePass takes the dialog off its list of windows in its own handler of the close,
            // subscribed before the plugin's, so the plugin's write no longer meets the dialog.
            Seed();
            var group = GroupUnderRoot("Fictitious");

            using (var windows = new GlobalWindowManagerWindows())
            using (var dialogs = new GroupDialogs(windows, _log))
            using (var window = new Form())
            using (var dialog = new GroupForm())
            {
                Assert.That(dialogs.Start(), Is.True);
                dialog.InitEx(group, true, null, _database.Database);
                KeePass.UI.GlobalWindowManager.AddWindow(dialog);
                Assert.That(dialogs.BlockingSaves(_database.Database), Is.Not.Null);

                var prompt = new Telling();
                var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, dialogs, _log);
                var factory = new GrantPanelFactory(new NodeDialogs(_log, writer), null, null, prompt, window, null);
                using (var panel = (GrantPanel)factory.CreatePanel(dialog))
                {
                    panel.SetGrant("reader", ".R......");
                    dialog.DialogResult = DialogResult.OK;
                    typeof(Form).GetMethod("OnFormClosed", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(dialog, new object[] { new FormClosedEventArgs(CloseReason.None) });
                }

                Assert.That(prompt.Told, Is.Zero);
            }

            Assert.That(VerbMask.Of(Read().At(NodeOf(group)).Row("reader").Grants), Is.EqualTo(".R......"));
        }

        [Test]
        [Desktop]
        public void A_refused_OK_adds_nothing_and_is_told_once_the_dialog_has_closed()
        {
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var records = StoreEntries();
            var prompt = new Telling();
            const string Busy = "KeePass is saving a database";

            using (var groupDialog = GroupDialog(group))
            {
                var tab = new NodeDialogs(_log, Writer(() => Busy)).TabFor(groupDialog);
                Closed(tab, prompt, DialogResult.OK, panel => panel.SetGrant("reader", ".R......"));
            }

            Assert.That(StoreEntries(), Is.EqualTo(records), "a write refused adds nothing");
            Assert.That(prompt.Told, Is.EqualTo(1));
            Assert.That(prompt.News, Is.EqualTo(GrantTab.NotKept + Busy));
            Assert.That(_log.Warnings, Has.Some.Contains(NodeOf(group).Substring(0, 8)), "the log names the node");
        }

        [Test]
        [Desktop]
        public void An_OK_over_a_full_store_is_told_that_the_store_is_full_and_what_makes_room()
        {
            // `STORE.md` §643: a rule where none stood is an item more, which a store with no item
            // left has no room for. The message names the store full and what makes room, as the
            // KPG tab's refusals do, and the log keeps the store's own reason.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            new StoredAdmissions(_database.Database).FillTo(KeePassGate.Store.StoreFormat.MaxItems);
            _database.Database.Modified = false;
            var records = StoreEntries();
            var prompt = new Telling();

            using (var groupDialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(groupDialog);
                Assume.That(tab.Sheet.CanEdit, Is.True, tab.Sheet.ReadOnlyReason);
                Closed(tab, prompt, DialogResult.OK, panel => panel.SetGrant("reader", ".R......"));
            }

            Assert.That(StoreEntries(), Is.EqualTo(records), "nothing was written");
            Assert.That(prompt.Told, Is.EqualTo(1));
            Assert.That(prompt.News, Is.EqualTo(
                GrantTab.NotKept + "the store is full. Start store again, on the Certificate Authority page, is the way out."));
            Assert.That(_log.Warnings, Has.Some.Contains("items"), "the log keeps the store's reason");
        }

        [Test]
        [Desktop]
        public void The_message_after_a_refused_OK_waits_for_a_save_of_KeePass_s_own_to_end()
        {
            // KeePass saves right after an entry's dialog where it saves after every edit, and
            // pumps as it saves: the message is not shown inside that save, and is shown at the
            // first Idle once KeePass is no longer busy, asked as the writer asks it.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var prompt = new Telling();
            var saving = false;
            const string Refused = "the TAN wizard dialog is open on this database";

            using (var groupDialog = GroupDialog(group))
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -2000, Top = -2000 })
            using (var dialog = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -2000, Top = -2000 })
            {
                window.Show();
                var tab = new NodeDialogs(_log, Writer(() => Refused)).TabFor(groupDialog);
                Assume.That(tab.Sheet.CanEdit, Is.True, tab.Sheet.ReadOnlyReason);
                var factory = new GrantPanelFactory(new TheTab(tab), null, null, prompt, window, null)
                {
                    Busy = () => saving ? "KeePass is in the middle of an operation of its own, such as saving" : null,
                };

                var panel = (GrantPanel)factory.CreatePanel(dialog);
                dialog.Controls.Add(panel);
                dialog.Shown += (sender, e) => dialog.BeginInvoke(new Action(() =>
                {
                    panel.SetGrant("reader", ".R......");
                    saving = true;
                    dialog.DialogResult = DialogResult.OK;
                }));

                dialog.ShowDialog();
                for (var i = 0; i < 8; i++)
                {
                    Application.DoEvents();
                }

                Assert.That(prompt.Told, Is.Zero, "the message stood inside the save");

                saving = false;
                Application.RaiseIdle(EventArgs.Empty);

                Assert.That(prompt.Told, Is.EqualTo(1), "the message was not shown once the save had ended");
                Assert.That(prompt.News, Is.EqualTo(GrantTab.NotKept + Refused));
            }
        }

        [Test]
        public void An_OK_of_which_nothing_was_kept_tells_each_reason_in_its_own_sentence()
        {
            // The sentences `docs/access-control.md` gives the operator, each for the reason the
            // write left a press, under the heading for an OK that kept nothing.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            Crowded(group, "reader");

            using (var groupDialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(groupDialog);
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);
                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.EqualTo(NoneKept(GrantTab.NoRoom)));

                Assert.That(
                    tab.Rules.Write(Pressed(new RowChange(RowChangeKind.Set, "not a profile", AclGrant.Of(new[] { AclVerb.Read }), null, NodeRule.None, null))),
                    Is.EqualTo(NoneKept(GrantTab.ChangeOutOfForm)));

                // The switch turned to refuse reached the store while the dialog stood.
                var refusing = new RuleChanges(null, new SwitchChange(true, NodeRule.None, null, null));
                Assert.That(tab.Rules.Write(refusing), Is.Null);
                Assert.That(
                    tab.Rules.Write(Pressed(new RowChange(RowChangeKind.Settle, "ops", AclGrant.Of(new[] { AclVerb.Read }), null, NodeRule.None, null))),
                    Is.EqualTo(NoneKept(GrantTab.StoreChanged)));

                foreach (var entry in _database.RootGroup.GetEntries(true).Where(entry => entry.Strings.ReadSafe(StoreComposer.Kind).Length > 0).ToList())
                {
                    entry.ParentGroup.Entries.Remove(entry);
                }

                Assert.That(
                    tab.Rules.Write(Pressed(new RowChange(RowChangeKind.Set, "ops", AclGrant.Of(new[] { AclVerb.Read }), null, NodeRule.None, null))),
                    Is.EqualTo(NoneKept(GrantTab.StoreUnreadable)));
            }
        }

        private static string NoneKept(string reason)
        {
            return GrantTab.NoneKept + Environment.NewLine + reason;
        }

        private static RuleChanges Pressed(RowChange change)
        {
            return new RuleChanges(new[] { change }, null);
        }

        [Test]
        public void A_rule_whose_new_version_does_not_fit_is_told_as_not_kept_and_the_rest_is_written()
        {
            Seed();
            var group = GroupUnderRoot("Fictitious");
            Crowded(group, "reader");

            using (var groupDialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(groupDialog);
                Assert.That(tab.Sheet.CanEdit, Is.True, tab.Sheet.ReadOnlyReason);
                Assert.That(tab.Sheet.Rows.Count(row => row.Profile == "reader" && row.Kind == GrantRowKind.Lost), Is.EqualTo(Crowd));
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);
                Assert.That(tab.Sheet.Set("ops", ".R......"), Is.Null);

                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.EqualTo(
                    GrantTab.NotAllKept + Environment.NewLine + GrantTab.NoRoom + Environment.NewLine + GrantTab.ShownAsKept));
            }

            var rules = Read().At(NodeOf(group));
            Assert.That(rules.Row("reader").Lost, Has.Count.EqualTo(Crowd), "the rule left stands as it was");
            Assert.That(VerbMask.Of(rules.Row("ops").Grants), Is.EqualTo(".R......"), "the rest of the OK is written");
            Assert.That(_log.Warnings, Has.Some.Contains("reader"), "the log names the rule");
            Assert.That(_log.Warnings, Has.Some.Contains(NodeOf(group).Substring(0, 8)), "and the node");
        }

        /// <summary>
        /// The number of lost versions a crowded rule holds: more than a single version can name in
        /// a string.
        /// </summary>
        private const int Crowd = (StoreFormat.MaxWritten / 32) + 1;

        /// <summary>
        /// A rule of the profile at the group in a single version, and beside the version
        /// <see cref="Crowd"/> versions lost: deletion records of identifiers a version of the
        /// row's object could have, which nothing names. No version naming every version shown fits
        /// a string.
        /// </summary>
        private void Crowded(PwGroup group, string profile)
        {
            StoreSeeds.Rule(Store(), NodeOf(group), (profile, "R"));
            using (var reading = new KdbxStore(_database.Database, GateVersion.Current, null).Read())
            {
                var key = (byte[])reading.InForce.Key.Bytes.Clone();
                try
                {
                    var objectName = StoreComposer.RowObject(NodeOf(group), profile);
                    var place = StoreComposer.Version(key, objectName, StoreComposer.Content(("doc", "row:R"))).Hex.Substring(0, 20);
                    for (var at = 0; at < Crowd; at++)
                    {
                        var lost = StoreComposer.BytesOf(place + at.ToString("x12", System.Globalization.CultureInfo.InvariantCulture));
                        _database.Database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(lost), DateTime.UtcNow));
                    }
                }
                finally
                {
                    Array.Clear(key, 0, key.Length);
                }
            }
        }

        [Test]
        [Desktop]
        public void A_renewal_below_that_does_not_fit_is_named_in_the_log_by_its_node_and_told_in_no_message()
        {
            // `STORE.md` §643: the version below is left as it was, the rest of the OK is written,
            // and since no press of the operator's was left out, nothing is told after the close.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));
            CrowdedBelow(entry, "reader");
            var prompt = new Telling();

            using (var groupDialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(groupDialog);
                Assume.That(tab.Sheet.CanEdit, Is.True, tab.Sheet.ReadOnlyReason);
                Closed(tab, prompt, DialogResult.OK, panel => panel.SetGrant("reader", ".RU....."));
            }

            Assert.That(prompt.Told, Is.Zero, "a version left as it was raises no message");
            Assert.That(VerbMask.Of(Read().At(NodeOf(group)).Row("reader").Grants), Is.EqualTo(".RU....."), "the rest of the OK is written");
            Assert.That(VerbMask.Of(Read().At(NodeOf(entry)).Row("reader").Versions.Single().Letters), Is.EqualTo(".R......"), "left as it was");
            Assert.That(
                _log.Warnings,
                Has.Some.Matches<string>(warning => warning.Contains(NodeOf(entry).Substring(0, 8)) && warning.Contains("was left as it was")),
                "the log names the node below: " + string.Join(" | ", _log.Warnings));
        }

        /// <summary>
        /// A rule of the profile taken off at the entry, seeing read arrive, in a single version
        /// naming as many identifiers a version of its object could have as the version and its
        /// item fit a string with: a renewal naming the version as well fits no string.
        /// </summary>
        private void CrowdedBelow(PwEntry entry, string profile)
        {
            var store = Store();
            byte[] key;
            using (var reading = store.Read())
            {
                key = (byte[])reading.InForce.Key.Bytes.Clone();
            }

            try
            {
                var objectName = StoreComposer.RowObject(NodeOf(entry), profile);
                var place = StoreComposer.Version(key, objectName, StoreComposer.Content(("doc", "off:R"))).Hex.Substring(0, 20);
                var names = new System.Collections.Generic.List<string>();
                string Named(int at) => place + at.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
                for (var at = 0; at < (StoreFormat.MaxWritten / 33) - 20; at++)
                {
                    names.Add(Named(at));
                }

                string Item(System.Collections.Generic.IEnumerable<string> after)
                {
                    var listed = after.ToArray();
                    return StoreComposer.RuleVersionItem(StoreComposer.RuleVersion(key, objectName, "off:R", listed), objectName, "off:R", listed);
                }

                while (Item(names.Concat(new[] { Named(names.Count) })).Length <= StoreFormat.MaxWritten)
                {
                    names.Add(Named(names.Count));
                }

                var version = StoreRecord.Compose(key, StoreKinds.Version, new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { StoreKinds.After, string.Join(" ", names) },
                    { StoreKinds.Doc, "off:R" },
                    { StoreKinds.ObjectMember, objectName },
                });
                var written = store.Write(new[] { new StoreAct("a rule crowded", key, StoreFormat.KeyName(key), new[] { version }, null) });
                Assume.That(written.Taken, Is.True, written.Reason);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        [Test]
        public void OK_at_a_group_carries_a_widening_into_the_versions_below_that_follow_it()
        {
            // `STORE.md` §617: N took the rule off seeing read arrive, and follows its group; the
            // OK at the group writes N anew with what arrives now, and deletes the version it
            // replaces with a single deletion record, in the same write.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var below = new PwGroup(true, true, "Fictitious below", PwIcon.Folder);
            group.AddGroup(below, true);
            var entry = EntryIn(below);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));
            StoreSeeds.TakeOff(Store(), NodeOf(below), "reader", "R");
            StoreSeeds.TakeOff(Store(), NodeOf(entry), "reader", "R");
            var replaced = Read().At(NodeOf(entry)).Row("reader").Versions.Single().Id;
            var deletions = _database.Database.DeletedObjects.UCount;

            using (var dialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(dialog);
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);
                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
            }

            foreach (var node in new[] { NodeOf(below), NodeOf(entry) })
            {
                var version = Read().At(node).Row("reader").Versions.Single();
                Assert.That(version.Kind, Is.EqualTo(RowVersionKind.TakenOff), node);
                Assert.That(VerbMask.Of(version.Letters), Is.EqualTo(".RU....."), node);
            }

            Assert.That(_database.RootGroup.FindEntry(new PwUuid(StoreComposer.BytesOf(replaced)), true), Is.Null, "the version renewed is deleted");
            Assert.That(
                _database.Database.DeletedObjects.Count(deleted => Hex.Of(deleted.Uuid.UuidBytes) == replaced), Is.EqualTo(1),
                "with a single deletion record");
            Assert.That(_database.Database.DeletedObjects.UCount - deletions, Is.EqualTo(3), "the two versions renewed and the summary entry");
        }

        [Test]
        public void A_version_below_made_apart_and_merged_in_under_the_open_dialog_is_left_and_goes_on_cutting()
        {
            // `STORE.md` §617: the version reaches the database by a merge while the group's dialog
            // stands, so the tab never held it, and the OK leaves it as it is.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));
            using (var copy = TemporaryDatabase.New())
            {
                copy.Database.RootGroup.Uuid = _database.RootGroup.Uuid;
                copy.Database.MergeIn(_database.Database, PwMergeMethod.Synchronize, null);
                StoreSeeds.TakeOff(DatabaseAuthority.Store(copy.Database), NodeOf(entry), "reader", "R");

                using (var dialog = GroupDialog(group))
                {
                    var tab = Tabs().TabFor(dialog);
                    Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);

                    _database.Database.MergeIn(copy.Database, PwMergeMethod.Synchronize, null);
                    Assume.That(Read().At(NodeOf(entry)).Row("reader").Versions, Has.Count.EqualTo(1), "the version made apart landed");

                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                }
            }

            var version = Read().At(NodeOf(entry)).Row("reader").Versions.Single();
            Assert.That(VerbMask.Of(version.Letters), Is.EqualTo(".R......"), "not renewed");
            Assert.That(VerbMask.Of(Read().At(NodeOf(group)).Row("reader").Grants), Is.EqualTo(".RU....."), "and the rest of the OK written");
            Assert.That(
                _log.Warnings,
                Has.Some.Matches<string>(warning => warning.Contains(NodeOf(entry).Substring(0, 8)) && warning.Contains("not carried")),
                "the log names the node below the change did not reach, and why: " + string.Join(" | ", _log.Warnings));
        }

        [Test]
        public void A_reading_made_again_before_a_press_lets_the_OK_carry_a_version_below_that_landed_before_it()
        {
            // `STORE.md` §617: the entry's rule is taken off while the group's dialog stands, and
            // the tab reads the store again as a record that lands makes it; the press made after
            // that reading keeps the entry's version, so the OK carries the widening there.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));

            using (var dialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(dialog);
                StoreSeeds.TakeOff(Store(), NodeOf(entry), "reader", "R");
                var again = tab.Again();
                tab.Sheet.Rebase(again.Rule, again.Above, again.Names, again.ReadOnlyReason);
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);
                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
            }

            Assert.That(Letters(entry), Is.EqualTo(".RU....."), "the version the reading made again held is renewed");
        }

        [Test]
        public void OK_at_a_group_carries_a_narrowing_into_a_version_below_that_follows_and_leaves_a_limit()
        {
            // `STORE.md` §617: an entry took its rule off seeing what the group gave and another
            // turned its switch off seeing the same, while a third recorded less, a limit; the
            // group narrowed carries the first two and leaves the third.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var follower = EntryIn(group);
            var switched = EntryIn(group);
            var limit = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "RUL"));
            StoreSeeds.TakeOff(Store(), NodeOf(follower), "reader", "RUL");
            StoreSeeds.Seal(Store(), NodeOf(switched));
            StoreSeeds.Unseal(Store(), NodeOf(switched), ("reader", "RUL"));
            StoreSeeds.TakeOff(Store(), NodeOf(limit), "reader", "R");

            using (var dialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(dialog);
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);
                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
            }

            Assert.That(Letters(follower), Is.EqualTo(".RU....."), "the version that followed records the narrower rule");
            Assert.That(
                VerbMask.Of(Read().At(NodeOf(switched)).Switch.Versions.Single().LettersFor("reader")),
                Is.EqualTo(".RU....."),
                "and so does the switch that followed");
            Assert.That(Letters(limit), Is.EqualTo(".R......"), "the limit is left");
        }

        [Test]
        public void The_box_ticked_and_cleared_on_a_group_s_tab_carries_the_version_below_that_followed_and_leaves_a_limit()
        {
            // `STORE.md` §617: the box ticked renews the entry that followed to nothing and leaves
            // the limit; cleared again, it renews the entry that recorded nothing arriving, and
            // leaves the limit, whose letters nothing tells apart from a limit while nothing
            // arrived.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var follower = EntryIn(group);
            var limit = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "RL"));
            StoreSeeds.TakeOff(Store(), NodeOf(follower), "reader", "RL");
            StoreSeeds.TakeOff(Store(), NodeOf(limit), "reader", "R");

            foreach (var (box, followed) in new[] { (GrantBox.Ticked, "........"), (GrantBox.Cleared, ".R...L..") })
            {
                using (var dialog = GroupDialog(group))
                {
                    var tab = Tabs().TabFor(dialog);
                    Assert.That(tab.Sheet.PressBox(), Is.True);
                    Assume.That(tab.Sheet.Box, Is.EqualTo(box));
                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                }

                Assert.That(Letters(follower), Is.EqualTo(followed), "the box " + box + ": the version that followed");
                Assert.That(Letters(limit), Is.EqualTo(".R......"), "the box " + box + ": the limit is left");
            }
        }

        [Test]
        public void A_node_in_the_recycle_bin_follows_a_narrowing_and_a_widening_above_it_by_the_bin_s_path()
        {
            // `STORE.md` §617: the entry took its rule off seeing read and write arrive, and was
            // deleted to the recycle bin. A change at the root reaches it there by the bin's own
            // path, a narrowing as a widening.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "RU"));
            StoreSeeds.TakeOff(Store(), NodeOf(entry), "reader", "RU");
            Discard(_database.Database, entry);

            foreach (var (mask, recorded) in new[] { (".R......", ".R......"), (".R...L..", ".R...L..") })
            {
                using (var dialog = GroupDialog(_database.RootGroup))
                {
                    var tab = Tabs().TabFor(dialog);
                    Assert.That(tab.Sheet.Set("reader", mask), Is.Null);
                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                }

                Assert.That(Letters(entry), Is.EqualTo(recorded), "the root set to " + mask);
            }
        }

        [Test]
        public void A_narrowing_above_reaches_a_node_in_the_recycle_bin_and_a_merge_then_gives_no_more_than_either_copy()
        {
            // `STORE.md` §617 and §639: both copies grant read at the root and hold an empty rule
            // at the entry, in a group with no rule. The first takes the entry's rule off, deletes
            // the entry to the recycle bin, narrows the root to nothing and restores the entry; the
            // second, apart, gives the group read. The narrowing reached the entry in the bin, so
            // once the copies meet, the entry gives nothing, which both copies gave.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var entry = EntryIn(group);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));
            StoreSeeds.Rule(Store(), NodeOf(entry), ("reader", string.Empty));
            using (var copy = TemporaryDatabase.New())
            {
                copy.Database.RootGroup.Uuid = _database.RootGroup.Uuid;
                copy.Database.MergeIn(_database.Database, PwMergeMethod.Synchronize, null);
                var copied = copy.Database.RootGroup.FindGroup(group.Uuid, true);
                Assume.That(copied, Is.Not.Null);

                using (var dialog = EntryDialog(entry, PwEditMode.EditExistingEntry))
                {
                    var tab = Tabs().TabFor(dialog);
                    Assert.That(tab.Sheet.Remove("reader"), Is.True);
                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                }

                var bin = Discard(_database.Database, entry);
                using (var dialog = GroupDialog(_database.RootGroup))
                {
                    var tab = Tabs().TabFor(dialog);
                    Assert.That(tab.Sheet.Set("reader", "........"), Is.Null);
                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                }

                bin.Entries.Remove(entry);
                group.AddEntry(entry, true, true);
                Assert.That(Gives(_database.Database, entry.Uuid), Is.EqualTo("........"), "the first copy gives nothing at the entry");

                using (var dialog = GroupDialog(copied, copy.Database))
                {
                    var tab = Tabs().TabFor(dialog);
                    Assert.That(tab.Sheet.Set("reader", ".R......"), Is.Null);
                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                }

                Assert.That(Gives(copy.Database, entry.Uuid), Is.EqualTo("........"), "the second copy gives nothing at the entry");

                using (var other = TemporaryDatabase.New())
                {
                    other.Database.RootGroup.Uuid = copy.Database.RootGroup.Uuid;
                    other.Database.MergeIn(copy.Database, PwMergeMethod.Synchronize, null);
                    other.Database.MergeIn(_database.Database, PwMergeMethod.Synchronize, null);
                    _database.Database.MergeIn(copy.Database, PwMergeMethod.Synchronize, null);

                    Assert.That(Gives(_database.Database, entry.Uuid), Is.EqualTo("........"), "the first copy, the second merged in");
                    Assert.That(Gives(other.Database, entry.Uuid), Is.EqualTo("........"), "the second copy, the first merged in");
                }
            }
        }

        /// <summary>
        /// The entry deleted to the recycle bin as KeePass deletes it: the bin made under the root
        /// where the database names none, and the entry moved into it.
        /// </summary>
        private static PwGroup Discard(PwDatabase database, PwEntry entry)
        {
            var bin = database.RootGroup.FindGroup(database.RecycleBinUuid, true);
            if (bin == null)
            {
                bin = new PwGroup(true, true, "Recycle Bin", PwIcon.TrashBin) { EnableAutoType = false, EnableSearching = false };
                database.RootGroup.AddGroup(bin, true);
                database.RecycleBinUuid = bin.Uuid;
                database.RecycleBinChanged = DateTime.UtcNow;
            }

            entry.ParentGroup.Entries.Remove(entry);
            bin.AddEntry(entry, true, true);
            return bin;
        }

        /// <summary>The letters the single standing version of the rule of the profile `reader` at the entry records.</summary>
        private string Letters(PwEntry entry)
        {
            return VerbMask.Of(Read().At(NodeOf(entry)).Row("reader").Versions.Single().Letters);
        }

        /// <summary>
        /// The verbs the entry of this identifier gives the profile `reader` in this database, as
        /// the gate's next hold reads the rules.
        /// </summary>
        private static string Gives(PwDatabase database, PwUuid entry)
        {
            using (var reading = new KdbxStore(database, GateVersion.Current, null).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var rules = StoredRules.Of(reading);
                var found = database.RootGroup.FindEntry(entry, true);
                return VerbMask.Of(AclResolver.Arrives(KdbxNodes.Of(found, CurrentThread.Instance, () => rules), "reader"));
            }
        }

        [Test]
        public void A_node_moved_by_KeePass_out_from_under_the_group_before_the_OK_is_not_carried_along()
        {
            Seed();
            var group = GroupUnderRoot("Fictitious");
            var below = new PwGroup(true, true, "Fictitious below", PwIcon.Folder);
            group.AddGroup(below, true);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));
            StoreSeeds.TakeOff(Store(), NodeOf(below), "reader", "R");

            using (var dialog = GroupDialog(group))
            {
                var tab = Tabs().TabFor(dialog);
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);

                // Moved as KeePass's drag and drop in the tree moves a group.
                group.Groups.Remove(below);
                _database.RootGroup.AddGroup(below, true, true);

                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
            }

            var version = Read().At(NodeOf(below)).Row("reader").Versions.Single();
            Assert.That(VerbMask.Of(version.Letters), Is.EqualTo(".R......"), "no longer below the group, and not renewed");
        }

        [TestCase(false, TestName = "An entry with a field of the store's name is the store's to the tree, the gate, the write above and the tab")]
        [TestCase(true, TestName = "An entry whose history alone holds a field of the store's name is the store's to the tree, the gate, the write above and the tab")]
        public void An_entry_that_carries_a_string_of_the_store_is_the_store_s_to_all_four(bool before)
        {
            // `STORE.md` §633: an entry carrying a string whose name begins `KPG.`, now or in its
            // history, is the store's wherever it sits, an entry of the operator's in a group of
            // the operator's among them. All four agree on it: the tree holds no such node, the
            // gate finds none, the write above renews nothing there, and its tab takes no press.
            // An entry beside it whose identifier merely begins with a kind's tag follows the group.
            Seed();
            var group = GroupUnderRoot("Fictitious");
            byte[] key;
            using (var reading = new KdbxStore(_database.Database, GateVersion.Current, null).Read())
            {
                key = (byte[])reading.InForce.Key.Bytes.Clone();
            }

            // Its rule first, since no rule is written at an entry that carries such a string.
            var carrying = EntryIn(group);
            StoreSeeds.TakeOff(Store(), NodeOf(carrying), "reader", "R");
            carrying.Strings.Set("KPG.Note", new ProtectedString(false, "an invented note"));
            if (before)
            {
                carrying.CreateBackup(null);
                carrying.Strings.Remove("KPG.Note");
            }

            var plain = new PwEntry(true, true);
            var identifier = plain.Uuid.UuidBytes;
            Buffer.BlockCopy(StoreFormat.Tag(key, StoreKinds.Client), 0, identifier, 0, StoreFormat.TagLength);
            plain.Uuid = new PwUuid(identifier);
            group.AddEntry(plain, true);
            StoreSeeds.Rule(Store(), NodeOf(_database.RootGroup), ("reader", "R"));
            StoreSeeds.TakeOff(Store(), NodeOf(plain), "reader", "R");

            using (var reading = new KdbxStore(_database.Database, GateVersion.Current, null).Read())
            {
                var below = new DatabaseNodes(_database.Database).Tree(reading, StoredRules.Of(reading), _database.RootGroup).Below(NodeOf(_database.RootGroup)).ToList();
                Assert.That(below, Has.Member(NodeOf(plain)));
                Assert.That(below, Has.No.Member(NodeOf(carrying)), "the tree holds no such node");
            }

            var vault = new KdbxVault(_database.Database, null, TestTags.Fixed, null);
            Assert.That(vault.Entry(carrying.Uuid.ToHexString()), Is.Null, "the gate finds no such entry");
            Assert.That(AclResolver.Permits(vault.Entry(plain.Uuid.ToHexString()).Node, new[] { "reader" }, AclVerb.Read), Is.True);

            using (var dialog = GroupDialog(_database.RootGroup))
            {
                var tab = Tabs().TabFor(dialog);
                Assert.That(tab.Sheet.Set("reader", ".RU....."), Is.Null);
                Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
            }

            Assert.That(VerbMask.Of(Read().At(NodeOf(plain)).Row("reader").Versions.Single().Letters), Is.EqualTo(".RU....."));
            Assert.That(VerbMask.Of(Read().At(NodeOf(carrying)).Row("reader").Versions.Single().Letters), Is.EqualTo(".R......"), "the write above renews nothing there");

            using (var dialog = EntryDialog(carrying, PwEditMode.EditExistingEntry))
            {
                Assert.That(Tabs().TabFor(dialog).Sheet.ReadOnlyReason, Is.EqualTo(GrantTab.StoreNode), "its tab takes no press");
            }
        }

        /// <summary>
        /// The tab a KeePass dialog gives, on a plain modal form closed with this result once the
        /// press has been made on the tab, and the message loop run until what was posted ran.
        /// </summary>
        private static void Closed(NodeTab tab, Telling prompt, DialogResult result, Action<GrantPanel> press)
        {
            using (var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -2000, Top = -2000 })
            using (var dialog = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -2000, Top = -2000 })
            {
                window.Show();
                var factory = new GrantPanelFactory(new TheTab(tab), null, null, prompt, window, null);
                var panel = (GrantPanel)factory.CreatePanel(dialog);
                dialog.Controls.Add(panel);
                dialog.Shown += (sender, e) => dialog.BeginInvoke(new Action(() =>
                {
                    press(panel);
                    dialog.DialogResult = result;
                }));

                dialog.ShowDialog();
                for (var i = 0; i < 8; i++)
                {
                    Application.DoEvents();
                }
            }
        }

        private NodeDialogs Tabs()
        {
            return new NodeDialogs(_log, Writer(() => null));
        }

        /// <summary>A writer over this thread, saving nothing, answering busy as told.</summary>
        private DatabaseWriter Writer(Func<string> busy)
        {
            return new DatabaseWriter(CurrentThread.Instance, saved => { }, busy, null, null, null, _log);
        }

        /// <summary>An authority in the database's store, which every write of a rule needs.</summary>
        private void Seed()
        {
            StoreSeeds.Authority(Store());
            _database.Database.Modified = false;
        }

        private IGateStore Store()
        {
            return DatabaseAuthority.Store(_database.Database);
        }

        /// <summary>The rules of a reading made now, as the gate's next hold reads them.</summary>
        private StoredRules Read()
        {
            using (var reading = new KdbxStore(_database.Database, GateVersion.Current, null).Read())
            {
                return StoredRules.Of(reading);
            }
        }

        /// <summary>The number of entries the plugin's store holds.</summary>
        private int StoreEntries()
        {
            return _database.RootGroup.Groups.Where(group => StoreNodes.Holds(group)).Sum(group => (int)group.Entries.UCount);
        }

        private static string NodeOf(PwGroup group)
        {
            return Hex.Of(group.Uuid.UuidBytes);
        }

        private static string NodeOf(PwEntry entry)
        {
            return Hex.Of(entry.Uuid.UuidBytes);
        }

        private Form GroupDialog(PwGroup group)
        {
            return GroupDialog(group, _database.Database);
        }

        private static Form GroupDialog(PwGroup group, PwDatabase database)
        {
            var dialog = new GroupForm();
            dialog.InitEx(group, false, null, database);
            return dialog;
        }

        private Form EntryDialog(PwEntry entry, PwEditMode mode)
        {
            var dialog = new PwEntryForm();
            dialog.InitEx(entry, mode, _database.Database, _icons, false, false);
            return dialog;
        }

        private PwGroup GroupUnderRoot(string name)
        {
            var group = new PwGroup(true, true, name, PwIcon.Folder);
            _database.RootGroup.AddGroup(group, true);
            return group;
        }

        private static PwEntry EntryIn(PwGroup group)
        {
            var entry = new PwEntry(true, true);
            group.AddEntry(entry, true);
            return entry;
        }

        /// <summary>A source handing every dialog the tab a KeePass dialog gave.</summary>
        private sealed class TheTab : INodeDialogSource
        {
            private readonly NodeTab _tab;

            public TheTab(NodeTab tab)
            {
                _tab = tab;
            }

            public NodeTab TabFor(Form dialog)
            {
                return _tab;
            }
        }

        /// <summary>A log keeping its warnings, and nothing else.</summary>
        private sealed class WarningLog : IGateLog
        {
            public System.Collections.Generic.List<string> Warnings { get; } = new System.Collections.Generic.List<string>();

            public void Info(string message)
            {
            }

            public void Warn(string message)
            {
                Warnings.Add(message);
            }

            public void Error(string message, Exception error)
            {
            }

            public void Unexpected(string message, Exception error)
            {
            }
        }

        /// <summary>An operator told things, counted.</summary>
        private sealed class Telling : IOperatorPrompt
        {
            public int Told { get; private set; }

            public string News { get; private set; }

            public bool Confirm(string title, string question)
            {
                return false;
            }

            public void Tell(string title, string news)
            {
                Told++;
                News = news;
            }
        }
    }
}
