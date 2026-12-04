using System;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using KeePassGate.Bridge;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// The guard over KeePass's window, `STORE.md` §635, in a real KeePass: each route driven with
    /// the guard on and with the guard switched off, and the file read back.
    /// </summary>
    /// <remarks>
    /// **Two sessions, alike but for the switch**: the guard on, as every start without an answer
    /// has it, and the guard switched off in KeePass's configuration. In each, on an entry of the
    /// plugin's group: Edit Entry then Enter, Delete on the list, Ctrl+D; Ctrl+I with the plugin's
    /// group selected; and Delete on the tree for the recycle bin holding a copy of an entry of the
    /// store, which the guard leaves to KeePass (§635). With the guard on, the session ends by
    /// switching it off on the window under Tools and pressing Ctrl+D again, which then reaches
    /// KeePass at once.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveStoreGuardTests
    {
        private Session _on;
        private Session _off;

        [OneTimeSetUp]
        public void RunBothSessions()
        {
            _on = Run(true);
            _off = Run(false);
        }

        [Test]
        public void On_the_entry_dialog_s_save_is_refused_with_the_message_and_the_dialog_stays_open()
        {
            Assert.That(_on.DialogMessage, Does.StartWith(StoreGuard.EntryRefused), _on.Diagnostics);
            Assert.That(_on.DialogMessage, Does.Contain(StoreGuard.SwitchedWhere));
            Assert.That(_on.DialogStayed, Is.True, "the dialog closed under the message");
        }

        [Test]
        public void Off_the_entry_dialog_closes_at_Enter_and_tells_nothing()
        {
            Assert.That(_off.DialogMessage, Is.Null, _off.Diagnostics);
            Assert.That(_off.DialogStayed, Is.False);
        }

        [Test]
        public void On_Delete_Ctrl_D_and_Ctrl_I_do_nothing_to_the_store_and_off_each_reaches_KeePass()
        {
            Assert.That(_on.DeleteAsked, Is.False, _on.Diagnostics);
            Assert.That(_on.DuplicateAsked, Is.False);
            Assert.That(_on.AddOpened, Is.False);

            Assert.That(_off.DeleteAsked, Is.True, _off.Diagnostics);
            Assert.That(_off.DuplicateAsked, Is.True);
            Assert.That(_off.AddOpened, Is.True);
        }

        [Test]
        public void The_file_holds_the_store_entry_where_it_was_with_the_guard_on_and_moved_and_copied_with_it_off()
        {
            Assert.That(_on.RecordInPluginGroup, Is.True, _on.Diagnostics);
            Assert.That(_on.Copies, Is.Zero);

            Assert.That(_off.RecordInPluginGroup, Is.False, "Delete moved the entry to the recycle bin");
            Assert.That(_off.Copies, Is.EqualTo(1), "Ctrl+D duplicated the entry");
        }

        [Test]
        public void Delete_of_the_recycle_bin_holding_an_entry_of_the_store_goes_through_either_way()
        {
            // `STORE.md` §635 lists it among what the guard cannot cover.
            Assert.That(_on.BinCopyGone, Is.True, _on.Diagnostics);
            Assert.That(_off.BinCopyGone, Is.True, _off.Diagnostics);
        }

        [Test]
        public void Switched_off_on_the_window_under_Tools_the_guard_lets_Ctrl_D_through_at_once()
        {
            Assert.That(_on.SwitchedOffThere, Is.True, _on.Diagnostics);
            Assert.That(_on.DuplicateAskedAfterSwitch, Is.True);
        }

        [Test]
        public void Neither_session_recorded_an_incident()
        {
            Assert.That(_on.Log, Does.Not.Contain("UNEXPECTED"), _on.Log);
            Assert.That(_off.Log, Does.Not.Contain("UNEXPECTED"), _off.Log);
            Assert.That(_on.Log, Does.Not.Contain("in this KeePass, so what it guards is not guarded"), "a name the guard reaches is missing from this KeePass");
            Assert.That(_on.Exited && _off.Exited, Is.True, "KeePass did not exit cleanly");
        }

        private static Session Run(bool guarded)
        {
            var result = new Session();
            using (var session = LiveSession.Begin(true))
            {
                var keePass = session.KeePass;
                keePass.FillWithInventedContent();
                string copy = null;
                string record = null;
                keePass.ChangeTheStore(database =>
                {
                    // A copy of an entry of the store in the recycle bin, which the reading tells
                    // by its content, and which is lost to nothing when the bin goes.
                    var plugin = database.RootGroup.Groups.Single(StoreNodes.Holds);
                    var bin = new PwGroup(true, true, "Recycle Bin", PwIcon.TrashBin);
                    database.RootGroup.AddGroup(bin, true);
                    database.RecycleBinEnabled = true;
                    database.RecycleBinUuid = bin.Uuid;
                    var duplicate = plugin.Entries.First().Duplicate();
                    bin.AddEntry(duplicate, true);
                    copy = duplicate.Uuid.ToHexString();
                });

                if (!guarded)
                {
                    keePass.SwitchTheGuardOff();
                }

                var driver = KeePassDriver.Start(keePass);
                var wait = TimeSpan.FromSeconds(4);

                driver.SelectGroup(PluginGroup);
                var title = driver.SelectFirstEntry();
                record = keePass.ReadEntries().First(entry => entry.Strings.ReadSafe(PwDefs.TitleField) == title).Uuid.ToHexString();

                // Edit Entry, then Enter, which is the dialog's OK.
                var dialog = driver.OpenChosenEntryDialog();
                Keyboard.BringToFront(dialog);
                Keyboard.SendEnter();
                var box = driver.WaitForMessageBox(wait);
                if (box != null)
                {
                    result.DialogMessage = driver.TextStartingWith(box, "The ");
                    Keyboard.BringToFront(box);
                    Keyboard.SendEnter();
                }

                result.DialogStayed = driver.WaitForWindow("Edit Entry", TimeSpan.FromSeconds(2)) != null;
                if (result.DialogStayed)
                {
                    driver.CloseDialog(dialog);
                }

                // Ctrl+D on the entry, then Delete on it, the list holding the keyboard.
                driver.SelectEntry(title);
                driver.FocusOn(GuardedCommands.List);
                Keyboard.SendControl('d');
                var duplication = driver.WaitForWindow("Duplication Options", wait);
                result.DuplicateAsked = duplication != null;
                if (duplication != null)
                {
                    Keyboard.BringToFront(duplication);
                    Keyboard.SendEnter();
                    Thread.Sleep(1000);
                }

                driver.SelectEntry(title);
                driver.FocusOn(GuardedCommands.List);
                Keyboard.SendDelete();
                var question = driver.WaitForMessageBox(wait);
                result.DeleteAsked = question != null;
                if (question != null)
                {
                    Keyboard.BringToFront(question);
                    Keyboard.SendEnter();
                    Thread.Sleep(1000);
                }

                // Ctrl+I with the plugin's group selected, Add Entry.
                driver.SelectGroup(PluginGroup);
                driver.FocusOn(GuardedCommands.Tree);
                Keyboard.SendControl('i');
                var adding = driver.WaitForWindow("Add Entry", wait);
                result.AddOpened = adding != null;
                if (adding != null)
                {
                    driver.CloseDialog(adding);
                }

                // Delete on the tree for the recycle bin, which deletes for good what is in it.
                driver.SelectGroup("Recycle Bin");
                driver.FocusOn(GuardedCommands.Tree);
                Keyboard.SendDelete();
                var forGood = driver.WaitForMessageBox(TimeSpan.FromSeconds(10));
                if (forGood != null)
                {
                    driver.PressButton(forGood, "Delete");
                    Thread.Sleep(1000);
                }

                if (guarded)
                {
                    // Off on the window under Tools, then Ctrl+D again on an entry of the store.
                    var status = driver.OpenStatusWindow();
                    var guardBox = Uia.WaitForOrNull(() => Uia.ById(status, ControlType.CheckBox, GateStatusForm.GuardBoxName), TimeSpan.FromSeconds(5));
                    if (guardBox != null)
                    {
                        ((TogglePattern)guardBox.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
                        result.SwitchedOffThere = driver.AcceptDialog(status);
                    }

                    driver.SelectGroup(PluginGroup);
                    driver.SelectEntry(title);
                    driver.FocusOn(GuardedCommands.List);
                    Keyboard.SendControl('d');
                    var again = driver.WaitForWindow("Duplication Options", wait);
                    result.DuplicateAskedAfterSwitch = again != null;
                    if (again != null)
                    {
                        driver.CloseDialog(again);
                    }
                }

                driver.Save();
                result.Exited = driver.ShutDown();
                result.Diagnostics = driver.Diagnostics;
                result.Log = keePass.ReadPluginLog();
                TestContext.Out.WriteLine((guarded ? "Guard on" : "Guard off") + Environment.NewLine + result.Diagnostics + Environment.NewLine + result.Log);

                var entries = keePass.ReadEntries();
                var kept = entries.FirstOrDefault(entry => entry.Uuid.ToHexString() == record);
                result.RecordInPluginGroup = kept != null && StoreNodes.Holds(kept.ParentGroup) && kept.ParentGroup.Name == PluginGroup;
                result.Copies = entries.Count(entry => entry.Strings.ReadSafe(PwDefs.TitleField) == title + " - Copy");
                result.BinCopyGone = entries.All(entry => entry.Uuid.ToHexString() != copy);
            }

            return result;
        }

        /// <summary>The name of the plugin's group, as the tree shows it.</summary>
        private const string PluginGroup = KeePassGate.Store.StoreFormat.GroupName;

        private sealed class Session
        {
            public string DialogMessage { get; set; }

            public bool DialogStayed { get; set; }

            public bool DuplicateAsked { get; set; }

            public bool DeleteAsked { get; set; }

            public bool AddOpened { get; set; }

            public bool SwitchedOffThere { get; set; }

            public bool DuplicateAskedAfterSwitch { get; set; }

            public bool RecordInPluginGroup { get; set; }

            public int Copies { get; set; }

            public bool BinCopyGone { get; set; }

            public bool Exited { get; set; }

            public string Diagnostics { get; set; }

            public string Log { get; set; }
        }
    }
}
