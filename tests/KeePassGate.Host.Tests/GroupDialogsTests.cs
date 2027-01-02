using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.UI;
using KeePassLib;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The gate that keeps a write away from a group KeePass is holding a copy of, measured against
    /// the real dialog and the real window notifications.
    /// </summary>
    /// <remarks>
    /// The dialog puts its copy of the group's name and notes back on OK. The dialog is created and
    /// initialized but never shown, because what is being asked is what the watcher can see from
    /// the notification, and a window on somebody's desktop is not needed to answer it.
    ///
    /// Note what is deliberately not counted: how many windows are open. The plugin's own approval
    /// dialog is a window, and it is certain to be open at exactly the moment this check runs.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class GroupDialogsTests
    {
        private TemporaryDatabase _database;
        private GlobalWindowManagerWindows _windows;
        private GroupDialogs _dialogs;
        private ImageList _icons;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _windows = new GlobalWindowManagerWindows();
            _dialogs = new GroupDialogs(_windows, NullGateLog.Instance);

            // The entry dialog refuses a null one, and what is in it is never looked at here.
            _icons = new ImageList();

            Assert.That(_dialogs.Start(), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            _dialogs.Dispose();
            _icons.Dispose();
            _windows.Dispose();
            _database.Dispose();
        }

        [Test]
        public void A_watch_that_never_started_refuses_rather_than_answering_that_nothing_is_open()
        {
            // A watch that never started has noted nothing, which its tables cannot tell from an
            // empty desktop: the one guard this design rests on is the last place where silence
            // may be read as permission. So it tells that it is not watching, and `Blocking`
            // folds that into a sentence rather than leaving it to be inferred.
            using (var never = new GroupDialogs(_windows, NullGateLog.Instance))
            {
                Assert.That(never.Watching, Is.False,
                    "an empty desktop has nothing to note either, which is the whole problem");
                Assert.That(never.Blocking(_database.Database.RootGroup), Is.Not.Null,
                    "a watch that never started gives a refusal instead of silence");
            }

            Assert.That(_dialogs.Blocking(_database.Database.RootGroup), Is.Null,
                "and the fixture's own, which did start, refuses nothing with nothing open");
        }

        [Test]
        public void Everything_a_write_needs_is_in_the_KeePass_it_runs_in()
        {
            // The same names the contract tests pin, asked the way `Start` asks them: of the KeePass
            // that is loaded rather than of the constants.
            Assert.That(GroupDialogs.Needed, Has.Count.EqualTo(11));
            Assert.That(GroupDialogs.Unrecognized(typeof(GroupForm).Assembly, GroupDialogs.Needed, null), Is.Empty);
        }

        [TestCase("KeePass.Forms.GroupEditForm")]
        [TestCase("m_dtLockAt")]
        public void A_dialog_or_a_deadline_this_KeePass_does_not_have_leaves_every_question_refusing(string missing)
        {
            // A KeePass that renamed one of these would open it under a name nothing compares
            // against: never recorded, so every question answered that nothing was open while the
            // watch reported that it was running. That is allowing the very write this class
            // exists to refuse, so a name that is not there is a watch that never starts.
            var renamed = new[] { KeePassContract.GroupFormTypeName, missing };

            using (var windows = new GlobalWindowManagerWindows())
            using (var watch = new GroupDialogs(windows, null, NullGateLog.Instance, renamed))
            {
                Assert.That(watch.Start(), Is.False);
                Assert.That(watch.Blocking(_database.RootGroup), Is.Not.Null);
                Assert.That(watch.Blocking(EntryUnderRoot()), Is.Not.Null);
                Assert.That(watch.BlockingSaves(_database.Database), Is.Not.Null);
                Assert.That(watch.Working(), Is.Not.Null);
            }
        }

        [Test]
        public void A_watch_started_on_a_source_already_disposed_reports_that_it_is_not_watching()
        {
            // The source refuses a subscription once it is disposed, so that a watch started on it
            // reports that it failed rather than claiming to watch while nothing can reach it:
            // every dialog would then read as closed, and every write under one would go ahead.
            var windows = new GlobalWindowManagerWindows();
            windows.Dispose();

            using (var watch = new GroupDialogs(windows, NullGateLog.Instance))
            {
                Assert.That(watch.Start(), Is.False);
                Assert.That(watch.Blocking(_database.RootGroup), Is.Not.Null);
                Assert.That(watch.Blocking(EntryUnderRoot()), Is.Not.Null);
                Assert.That(watch.BlockingSaves(_database.Database), Is.Not.Null);
                Assert.That(watch.BlockingRecycleBin(_database.Database), Is.Not.Null);
                Assert.That(watch.Working(), Is.Not.Null);
            }
        }

        [Test]
        public void A_dialog_whose_opening_could_not_be_noted_holds_every_write_back_until_it_closes()
        {
            // Left out of every table, it reads as nothing open: a dialog nobody noted lets a write
            // land under it, and its close puts back over that write the copy it took. The
            // stand-in is a group dialog by name, made here because no form of
            // KeePass's own fails to be noted, and it lacks the field that names its group, so
            // noting it writes to the log, and the log fails as a defect would.
            var incidents = new GateIncidents(NullGateLog.Instance);

            using (var windows = new GlobalWindowManagerWindows())
            using (var watch = new GroupDialogs(windows, incidents, new ThrowingWarnings()))
            using (var form = StandInFor(KeePassContract.GroupFormTypeName))
            {
                Assert.That(watch.Start(), Is.True);

                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(incidents.Count, Is.EqualTo(1), "noting the dialog did not fail");
                    Assert.That(watch.Blocking(_database.RootGroup), Is.Not.Null);
                    Assert.That(watch.Blocking(EntryUnderRoot()), Is.Not.Null);
                    Assert.That(watch.BlockingSaves(_database.Database), Is.Not.Null);
                    Assert.That(watch.BlockingRemoval(_database.RootGroup), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }

                Assert.That(watch.Blocking(_database.RootGroup), Is.Null, "and nothing once it closed");
                Assert.That(watch.BlockingSaves(_database.Database), Is.Null);
            }
        }

        /// <summary>A form whose type has the full name given and nothing of the dialog behind it.</summary>
        private static Form StandInFor(string typeName)
        {
            var assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(
                new AssemblyName("KeePassGate.Tests.StandIns"), AssemblyBuilderAccess.Run);
            var type = assembly.DefineDynamicModule("StandIns")
                .DefineType(typeName, TypeAttributes.Public | TypeAttributes.Sealed, typeof(Form));
            type.DefineDefaultConstructor(MethodAttributes.Public);
            return (Form)Activator.CreateInstance(type.CreateType());
        }

        /// <summary>A log whose warnings fail, as a defect reached through it would.</summary>
        private sealed class ThrowingWarnings : IGateLog
        {
            public void Info(string message)
            {
            }

            public void Warn(string message)
            {
                throw new NullReferenceException("a defect in the log");
            }

            public void Error(string message, Exception error)
            {
            }

            public void Unexpected(string message, Exception error)
            {
            }
        }

        [Test]
        public void Nothing_is_blocked_while_no_group_dialog_is_open()
        {
            Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null);
            Assert.That(Refusals(), Is.Empty, "no check of the watch refuses");
        }

        [Test]
        public void A_group_dialog_on_the_root_group_blocks_writing_to_it()
        {
            using (var form = GroupDialogFor(_database.RootGroup))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Not.Null);
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Does.Contain("group dialog is open"));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void Closing_it_unblocks_the_group_again()
        {
            using (var form = GroupDialogFor(_database.RootGroup))
            {
                var registered = true;

                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assume.That(_dialogs.Blocking(_database.RootGroup), Is.Not.Null);

                    // The gesture under test, and the only place this is not simply cleanup.
                    GlobalWindowManager.RemoveWindow(form);
                    registered = false;

                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null);
                    Assert.That(Refusals(), Is.Empty, "and nothing else is refused once it has closed");
                }
                finally
                {
                    // In a `finally` like every other test here. `GlobalWindowManager` is static
                    // and outlives the fixture, so an assertion that fails before the removal above
                    // would leave a disposed form in it for the rest of the process, and every
                    // later test that enumerates it would walk one.
                    if (registered)
                    {
                        GlobalWindowManager.RemoveWindow(form);
                    }
                }
            }
        }

        [Test]
        public void A_group_dialog_on_some_other_group_blocks_nothing_here()
        {
            var other = new PwGroup(true, true, "Somewhere else", PwIcon.Folder);
            _database.RootGroup.AddGroup(other, true);

            using (var form = GroupDialogFor(other))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null,
                        "only the group being written to matters");
                    Assert.That(_dialogs.Blocking(other), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void Any_other_window_blocks_nothing()
        {
            // The plugin's own approval dialog is one of these, and it is open at exactly the
            // moment a pairing write happens. Counting windows would deadlock every pairing.
            using (var form = new Form())
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null);
                    Assert.That(Refusals(), Is.Empty, "no check of the watch refuses");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void A_group_dialog_that_has_not_been_told_its_group_blocks_everything()
        {
            // Fail closed. A dialog whose group cannot be read might be editing this one.
            using (var form = new GroupForm())
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void An_entry_dialog_on_an_entry_blocks_writing_to_it()
        {
            // The entry half of what the group tests above pin. It had no test at all, which is
            // how the bulk case below went unnoticed.
            var entry = EntryUnderRoot();

            using (var form = EntryDialogFor(entry))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(entry), Is.Not.Null);
                    Assert.That(_dialogs.Blocking(entry), Does.Contain("entry dialog is open"));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void An_entry_dialog_whose_selection_cannot_be_read_blocks_every_entry_and_group()
        {
            // A KeePass that renamed the merged selection's field. Read as holding nothing, that
            // took every Edit Entries dialog for one entry's, and the synthetic entry behind it is
            // none of the real ones, so nothing was refused while it was open. It might as well be
            // an Add Entry, which fills a group on OK, so it is taken for that too.
            var first = EntryUnderRoot();
            var second = EntryUnderRoot();

            using (var form = EntryDialogWithoutASelectionField(first))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(first), Is.Not.Null);
                    Assert.That(_dialogs.Blocking(second), Is.Not.Null,
                        "every entry of its database, since the entry the dialog edits is unknown");
                    Assert.That(_dialogs.BlockingRemoval(_database.RootGroup), Is.Not.Null,
                        "and every group it might be filling");
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Not.Null,
                        "and every save of its database, since it might be Edit Entries");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        /// <summary>
        /// A form KeePass's entry dialog in name and in its node fields, with no merged selection.
        /// </summary>
        /// <remarks>
        /// Emitted rather than declared, because a class of that full name in this assembly would
        /// shadow KeePass's own `PwEntryForm` for every other test in it.
        /// </remarks>
        private Form EntryDialogWithoutASelectionField(PwEntry entry)
        {
            var module = AppDomain.CurrentDomain
                .DefineDynamicAssembly(
                    new AssemblyName("EntryFormWithoutASelection"), System.Reflection.Emit.AssemblyBuilderAccess.Run)
                .DefineDynamicModule("EntryFormWithoutASelection");
            var type = module.DefineType(
                KeePassContract.EntryFormTypeName, TypeAttributes.Public | TypeAttributes.Class, typeof(Form));
            type.DefineField(KeePassContract.EntryFormEntryField, typeof(PwEntry), FieldAttributes.Private);
            type.DefineField(KeePassContract.NodeFormDatabaseField, typeof(PwDatabase), FieldAttributes.Private);
            type.DefineDefaultConstructor(MethodAttributes.Public);

            var built = type.CreateType();
            var dialog = (Form)Activator.CreateInstance(built);
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            built.GetField(KeePassContract.EntryFormEntryField, flags).SetValue(dialog, entry);
            built.GetField(KeePassContract.NodeFormDatabaseField, flags).SetValue(dialog, _database.Database);
            return dialog;
        }

        [Test]
        public void A_bulk_entry_dialog_blocks_every_entry_it_might_be_editing()
        {
            // KeePass's `Edit Entries` over a selection. The entry the dialog holds is a synthetic
            // one it merged, so it is reference-equal to neither of these, and matching on it
            // answered "nothing is open" for both. OK meanwhile applies the merged copy to the
            // whole selection and deletes any key the copy no longer carries. A write landing
            // underneath was therefore destroyed across every selected entry at once.
            var first = EntryUnderRoot();
            var second = EntryUnderRoot();

            using (var form = BulkEntryDialogFor(first, second))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(first), Is.Not.Null,
                        "the first selected entry is one this dialog will write over");
                    Assert.That(_dialogs.Blocking(second), Is.Not.Null,
                        "and so is the second");
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Does.Contain("Edit Entries"));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void A_watch_that_never_started_refuses_removals_too()
        {
            // The same answer `Blocking` gives, for the same reason: an empty table means nothing
            // was noticed rather than that nothing is open.
            using (var never = new GroupDialogs(_windows, NullGateLog.Instance))
            {
                Assert.That(never.BlockingRemoval(_database.RootGroup), Is.Not.Null);
            }
        }

        [Test]
        public void An_add_entry_dialog_keeps_the_group_it_will_fill_in_the_tree()
        {
            // KeePass's Add Entry names the group as the new entry's parent and puts the entry into
            // it on OK and not before. Until then the group is empty and no group dialog is open on
            // it, so asking about the node a dialog holds found nothing, and a removal underneath
            // sent what the operator typed into the recycle bin, or with no bin out of the file.
            var group = new PwGroup(true, true, "Empty", PwIcon.Folder);
            _database.RootGroup.AddGroup(group, true);
            var other = new PwGroup(true, true, "Other", PwIcon.Folder);
            _database.RootGroup.AddGroup(other, true);

            var typed = new PwEntry(true, true);
            typeof(PwEntry).GetProperty("ParentGroup").SetValue(typed, group, null);

            using (var form = new PwEntryForm())
            {
                form.InitEx(typed, PwEditMode.AddNewEntry, _database.Database, _icons, false, true);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assume.That(group.Entries.UCount, Is.Zero, "the entry is not in the group yet");

                    Assert.That(_dialogs.BlockingRemoval(group), Is.Not.Null,
                        "the group this dialog fills on OK must stay where it is");
                    Assert.That(_dialogs.Blocking(group), Is.Null,
                        "and nothing else about it is refused, since the dialog holds none of it");
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null);
                    Assert.That(_dialogs.BlockingRemoval(other), Is.Null, "nor anything about another group");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.BlockingRemoval(group), Is.Null, "and closing it lets the group go again");
        }

        [Test]
        public void A_tan_wizard_whose_group_cannot_be_read_refuses_every_save()
        {
            // The database refused is found by the tree that holds the group the wizard fills,
            // so a wizard with no group to read could be adding to any of them.
            using (var form = new TanWizardForm())
            using (var other = TemporaryDatabase.New())
            {
                form.InitEx(_database.Database, null);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Not.Null);
                    Assert.That(_dialogs.BlockingSaves(other.Database), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void The_tan_wizard_keeps_its_database_from_being_saved()
        {
            // Tools then TAN Wizard is handed the selected group and adds one entry per TAN to it
            // from inside its OK, which can be handled part way through a save.
            var group = new PwGroup(true, true, "Bank", PwIcon.Folder);
            _database.RootGroup.AddGroup(group, true);

            using (var form = new TanWizardForm())
            {
                form.InitEx(_database.Database, group);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(group), Is.Null,
                        "the wizard holds nothing of the group it fills");
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Not.Null,
                        "its database is not saved, since the OK adds entries inside whatever save is running");
                    Assert.That(_dialogs.Blocking(EntryUnderRoot()), Is.Null,
                        "nor a write to an entry, since the wizard holds none");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null, "and closing it lets the database be saved");
        }

        [Test]
        public void XML_Replace_keeps_its_database_from_being_saved_while_it_is_open()
        {
            // Its OK merges into the live tree while the click is handled, inside whatever save is
            // pumping messages then. Opened on no database, it could be replacing in any.
            using (var other = TemporaryDatabase.New())
            {
                foreach (var on in new[] { _database.Database, null })
                {
                    using (var form = new XmlReplaceForm())
                    {
                        form.InitEx(on);
                        GlobalWindowManager.AddWindow(form);

                        try
                        {
                            Assert.That(_dialogs.BlockingSaves(_database.Database), Does.Contain("XML Replace"));
                            Assert.That(_dialogs.BlockingSaves(other.Database), on == null ? Is.Not.Null : Is.Null);
                        }
                        finally
                        {
                            GlobalWindowManager.RemoveWindow(form);
                        }
                    }

                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null, "and closing it lets the database be saved");
                }
            }
        }

        [Test]
        public void OTP_generator_settings_refuse_a_write_to_any_entry_of_their_database()
        {
            // KeePass hands the dialog a copy of all of an entry's strings and assigns the copy to
            // the entry on OK. The dialog holds the database and nothing of which entry.
            var entry = EntryUnderRoot();

            using (var other = TemporaryDatabase.New())
            using (var form = new OtpGeneratorForm())
            {
                var elsewhere = new PwEntry(true, true);
                other.RootGroup.AddEntry(elsewhere, true);
                form.InitEx(entry.Strings.CloneDeep(), _database.Database);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(entry), Does.Contain("OTP Generator Settings"));
                    Assert.That(_dialogs.Blocking(elsewhere), Is.Null, "the entry of another database is free");
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null, "and nothing else is refused");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.Blocking(entry), Is.Null, "and closing it lets the entry be written again");
        }

        [Test]
        public void The_attachment_editor_refuses_an_entry_holding_an_attachment_of_its_name()
        {
            // The editor holds the attachment's name and bytes and nothing of the entry, which the
            // main window keeps and writes the edited bytes back onto when it closes. So the name
            // is what is asked, of every entry, and an entry without such an attachment is left
            // alone.
            var holding = new PwEntry(true, true);
            holding.Binaries.Set("note.txt", new KeePassLib.Security.ProtectedBinary(false, new byte[] { 1 }));
            _database.RootGroup.AddEntry(holding, true);
            var other = new PwEntry(true, true);
            _database.RootGroup.AddEntry(other, true);

            using (var form = new DataEditorForm())
            {
                form.InitEx("note.txt", new byte[] { 1 });
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(holding), Is.Not.Null,
                        "closing the editor writes the attachment back onto the entry it came from");
                    Assert.That(_dialogs.Blocking(other), Is.Null, "and an entry without such an attachment is not its business");
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null, "nor a write to a group, since the editor holds none");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.Blocking(holding), Is.Null, "and closing it lets the entry be written again");
        }

        [Test]
        public void An_add_group_dialog_keeps_its_database_from_being_saved_and_an_edit_group_dialog_does_not()
        {
            // KeePass's Add Group puts the new group into the tree before the dialog opens and takes
            // it back out on Cancel, with no deleted object and no bin, and with whatever was created
            // in it. Edit Group puts back only the settings of its own group.
            var group = new PwGroup(true, true, "Fictitious", PwIcon.Folder);
            _database.RootGroup.AddGroup(group, true);

            using (var other = TemporaryDatabase.New())
            {
                foreach (var adding in new[] { true, false })
                {
                    using (var form = new GroupForm())
                    {
                        form.InitEx(group, adding, null, _database.Database);
                        GlobalWindowManager.AddWindow(form);

                        try
                        {
                            Assert.That(_dialogs.BlockingSaves(_database.Database), adding ? Does.Contain("Add Group") : Is.Null);
                            Assert.That(_dialogs.BlockingSaves(other.Database), Is.Null, "another database is saved as before");
                            Assert.That(_dialogs.Blocking(group), Is.Not.Null, "the group itself is held under either");
                        }
                        finally
                        {
                            GlobalWindowManager.RemoveWindow(form);
                        }
                    }

                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null, "and closing it lets the database be saved");
                }
            }
        }

        [Test]
        public void The_window_that_collects_entropy_keeps_every_database_from_being_saved()
        {
            // Generate Password adds its entry before it opens this window, and the window shows
            // neither the database nor the command that opened it.
            using (var other = TemporaryDatabase.New())
            using (var form = new EntropyForm())
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Does.Contain("entropy"));
                    Assert.That(_dialogs.BlockingSaves(other.Database), Is.Not.Null);
                    Assert.That(_dialogs.Blocking(EntryUnderRoot()), Is.Null, "the window holds no entry");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }

                Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null, "and closing it lets them be saved");
            }
        }

        [Test]
        public void An_edit_entries_dialog_whose_database_cannot_be_read_refuses_every_save()
        {
            using (var other = TemporaryDatabase.New())
            using (var form = BulkEntryDialogFor(EntryUnderRoot(), EntryUnderRoot()))
            {
                typeof(PwEntryForm)
                    .GetField(KeePassContract.NodeFormDatabaseField, BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(form, null);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Does.Contain("Edit Entries"));
                    Assert.That(_dialogs.BlockingSaves(other.Database), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void A_bulk_entry_dialog_blocks_nothing_in_another_database()
        {
            // The selection behind `Edit Entries` is always one database's, and the gate serves
            // every database that is open. Refusing every entry everywhere turned one operator's
            // bulk edit into a `503 busy` for clients of databases nobody was looking at.
            var first = EntryUnderRoot();
            var second = EntryUnderRoot();

            using (var elsewhere = TemporaryDatabase.New())
            {
                var unrelated = new PwEntry(true, true);
                elsewhere.RootGroup.AddEntry(unrelated, true);

                using (var form = BulkEntryDialogFor(first, second))
                {
                    GlobalWindowManager.AddWindow(form);

                    try
                    {
                        Assume.That(_dialogs.Blocking(first), Is.Not.Null);

                        Assert.That(_dialogs.Blocking(unrelated), Is.Null,
                            "an entry of another database is none this dialog can write over");
                        Assert.That(_dialogs.BlockingSaves(elsewhere.Database), Is.Null);
                    }
                    finally
                    {
                        GlobalWindowManager.RemoveWindow(form);
                    }
                }
            }
        }

        [Test]
        public void Asking_about_nothing_blocks_nothing()
        {
            Assert.That(_dialogs.Blocking((KeePassLib.PwGroup)null), Is.Null);
            Assert.That(_dialogs.Blocking((KeePassLib.PwEntry)null), Is.Null);
        }

        [Test]
        public void The_maintenance_dialog_is_not_watched_and_refuses_nothing()
        {
            // `STORE.md` §626: it puts no entry of the plugin's back, and a press of its buttons
            // inside a save of the plugin's own leaves the write landed and the store whole
            // (`MaintenancePressInsideASaveTests`). The real dialog, registered the way its own
            // `OnFormLoad` registers it.
            using (var form = new DatabaseOperationsForm())
            {
                form.InitEx(_database.Database);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.BlockingRemoval(_database.RootGroup), Is.Null);
                    Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null);
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null);
                    Assert.That(_dialogs.Blocking(EntryUnderRoot()), Is.Null);
                    Assert.That(_dialogs.BlockingRecycleBin(_database.Database), Is.Null);
                    Assert.That(_dialogs.Working(), Is.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void KeePass_s_progress_window_is_reported_as_work_until_it_closes()
        {
            // The one sign XML Replace gives of merging into the live database, which it does
            // with this window as its status logger. The real window, registered the way its own
            // `OnFormLoad` registers it, because the guard recognizes it by name.
            Assert.That(_dialogs.Working(), Is.Null, "nothing is running yet");
            var ended = 0;
            _dialogs.WorkEnded = () => ended++;

            using (var form = new StatusProgressForm())
            {
                form.InitEx("XML Replace", true, false, null);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Working(), Does.Contain("progress window"));
                    Assert.That(ended, Is.EqualTo(0));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.Working(), Is.Null, "and closing it lets writes through again");
            Assert.That(ended, Is.EqualTo(1), "reported once, so that a page drawn from the database is drawn again");

            using (var never = new GroupDialogs(_windows, NullGateLog.Instance))
            {
                Assert.That(never.Working(), Is.Not.Null,
                    "a watch that is not running cannot rule out work in progress, so it refuses");
            }
        }

        [Test]
        public void Stopping_the_watch_refuses_rather_than_answering_from_what_was_open()
        {
            using (var form = GroupDialogFor(_database.RootGroup))
            {
                GlobalWindowManager.AddWindow(form);
                Assume.That(_dialogs.Blocking(_database.RootGroup), Does.Contain("group dialog is open"));

                _dialogs.Dispose();

                try
                {
                    Assert.That(_dialogs.Watching, Is.False,
                        "the watch reports that it has stopped");

                    // **And it refuses rather than allowing.** Forgetting is not the same as
                    // knowing nothing is open: the dialog above is still on screen, and the watch
                    // that would have noticed it has stopped. Answering null here would let a
                    // record be written into a group whose dialog is about to put its own copy back
                    // over it, which is the one failure this class exists to prevent.
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Does.Contain("not being watched"),
                        "a watch that has stopped must refuse, not allow, and not from the dialog it noted");

                    // Both halves, because only the group half had this and the entry half read an
                    // empty table as "nothing is open" and allowed the write.
                    Assert.That(_dialogs.Blocking(EntryUnderRoot()), Is.Not.Null,
                        "and it must refuse entries on the same reasoning");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        /// <summary>
        /// The refusals of the watch for this fixture's database, out of every question the plugin
        /// asks it, with an entry of its own to ask about.
        /// </summary>
        private IReadOnlyList<string> Refusals()
        {
            var entry = EntryUnderRoot();
            return new[]
            {
                _dialogs.Blocking(_database.RootGroup),
                _dialogs.Blocking(entry),
                _dialogs.BlockingRemoval(_database.RootGroup),
                _dialogs.BlockingSaves(_database.Database),
                _dialogs.BlockingRecycleBin(_database.Database),
                _dialogs.Working(),
            }.Where(refusal => refusal != null).ToList();
        }

        private PwEntry EntryUnderRoot()
        {
            var entry = new PwEntry(true, true);
            _database.RootGroup.AddEntry(entry, true);
            return entry;
        }

        private PwEntryForm EntryDialogFor(PwEntry entry)
        {
            var form = new PwEntryForm();
            form.InitEx(entry, PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
            return form;
        }

        /// <summary>
        /// KeePass's `Edit Entries` over a selection of this fixture's database, never shown.
        /// </summary>
        /// <remarks>
        /// Built by reflection because the constructor is internal to KeePass. That is the point
        /// rather than an obstacle: this is a shape only KeePass can make, so only KeePass can show
        /// whether the guard still recognizes it.
        /// </remarks>
        private PwEntryForm BulkEntryDialogFor(params PwEntry[] selection)
        {
            var merged = new object[] { selection, _database.Database, null };
            var context = typeof(PwEntryForm).Assembly
                .GetType("KeePass.Util.MultipleValues.MultipleValuesEntryContext")
                .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)[0]
                .Invoke(merged);

            var form = new PwEntryForm();
            form.InitEx((PwEntry)merged[2], PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
            typeof(PwEntryForm)
                .GetProperty("MultipleValuesEntryContext")
                .SetValue(form, context, null);
            return form;
        }

        [Test]
        public void The_watch_can_be_started_twice_without_watching_twice()
        {
            Assert.That(_dialogs.Start(), Is.True);

            using (var form = GroupDialogFor(_database.RootGroup))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(_database.RootGroup), Does.Contain("group dialog is open"),
                        "the dialog is noted by a watch started twice");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.Blocking(_database.RootGroup), Is.Null, "and let go of once it closes");
        }

        [Test]
        public void An_open_entry_dialog_holds_its_entry_and_no_other_until_it_closes()
        {
            // An entry dialog puts its copy of the entry's strings back on OK exactly as a group
            // dialog puts its group's custom data, so it is one of the dialogs this watches, and
            // blocks a write to the entry it holds.
            var entry = new PwEntry(true, true);
            _database.RootGroup.AddEntry(entry, true);

            using (var form = new PwEntryForm())
            {
                form.InitEx(entry, PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(EntryUnderRoot()), Is.Null,
                        "an entry dialog holds the entry it was opened on and no other");
                    Assert.That(_dialogs.Blocking(entry), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.Blocking(entry), Is.Null, "and lets the entry go when it closes");
        }

        [Test]
        public void A_bulk_entry_dialog_holds_its_entries_until_it_closes()
        {
            // Kept in a table of its own, so that it refuses only its own database's entries, and
            // still a dialog whose OK puts its merged copy back, over every entry it was opened on.
            var first = EntryUnderRoot();

            using (var form = BulkEntryDialogFor(first, EntryUnderRoot()))
            {
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assert.That(_dialogs.Blocking(first), Is.Not.Null,
                        "an Edit Entries dialog puts its merged copy back on OK");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_dialogs.Blocking(first), Is.Null, "and lets its entries go when it closes");
            Assert.That(_dialogs.BlockingSaves(_database.Database), Is.Null);
        }

        [Test]
        public void Stopping_the_watch_refuses_an_entry_rather_than_answering_from_its_dialog()
        {
            // **Blocking must not answer null**: a watch that has stopped cannot tell a table it
            // never filled from one that is empty, and the dialog below is still on screen.
            // Answering null inverts the group half's own rule, which calls answering null there
            // "the one failure this class exists to prevent".
            var entry = new PwEntry(true, true);
            _database.RootGroup.AddEntry(entry, true);

            using (var form = new PwEntryForm())
            {
                form.InitEx(entry, PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    Assume.That(_dialogs.Blocking(entry), Does.Contain("entry dialog is open"));

                    _dialogs.Dispose();

                    Assert.That(_dialogs.Watching, Is.False,
                        "the watch reports that it has stopped");
                    Assert.That(_dialogs.Blocking(entry), Does.Contain("not being watched"),
                        "a watch that has stopped must refuse, not allow, and not from the dialog it noted");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        /// <summary>
        /// A real group dialog, told which group it is editing, and never shown. `InitEx` is what
        /// sets the field the watcher reads, so this is the state the watcher meets in KeePass.
        /// </summary>
        private GroupForm GroupDialogFor(PwGroup group)
        {
            var form = new GroupForm();
            form.InitEx(group, false, null, _database.Database);
            return form;
        }
    }
}
