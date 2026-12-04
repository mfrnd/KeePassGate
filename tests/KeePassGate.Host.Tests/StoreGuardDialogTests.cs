using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.Util;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The guard over KeePass's window at the real entry dialog, `STORE.md` §635: the save of an
    /// entry of the store canceled, with the reason told, and every other save left alone.
    /// </summary>
    /// <remarks>
    /// **The dialog is KeePass's and the save is raised as KeePass raises it**, through the event's
    /// own delegate, since `SaveEntry` reads the controls of a dialog that was shown. That KeePass
    /// raises the event at OK, at Enter and at Yes to its question whether to save is the
    /// measurement's (`measured-hide-and-lock` 3.2, `measured-window-guard` 2), and the end to end
    /// tier presses OK in a real KeePass, `LiveStoreGuardTests`.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class StoreGuardDialogTests
    {
        private TemporaryDatabase _database;
        private PwGroup _plugin;
        private PwGroup _passwords;
        private Windows _windows;
        private List<string> _told;
        private StoreGuard _guard;
        private ImageList _icons;
        private Window _window;
        private Warnings _log;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            StoreSeeds.Authority(new KdbxStore(_database.Database, GateVersion.Current, null));
            _plugin = _database.RootGroup.Groups.Single(StoreNodes.Holds);
            _passwords = new PwGroup(true, true, "Passwords", PwIcon.Folder);
            _database.RootGroup.AddGroup(_passwords, true);
            _windows = new Windows();
            _told = new List<string>();
            _icons = new ImageList();
            _window = new Window(_database.Database);
            _log = new Warnings();
            _guard = new StoreGuard(_window, _windows, _told.Add, null, _log);
            _guard.Switch(true);
        }

        [TearDown]
        public void TearDown()
        {
            _guard.Dispose();
            _icons.Dispose();
            _database.Dispose();
        }

        [Test]
        public void The_save_of_an_entry_of_the_store_is_canceled_and_the_operator_told_why_and_where_the_guard_is_switched()
        {
            using (var dialog = Dialog(_plugin.Entries.First(), PwEditMode.EditExistingEntry))
            {
                Assert.That(Saves(dialog), Is.False);
                Assert.That(_told, Is.EqualTo(new[]
                {
                    StoreGuard.EntryRefused + Environment.NewLine + Environment.NewLine + StoreGuard.SwitchedWhere,
                }));
                Assert.That(StoreGuard.SwitchedWhere, Is.EqualTo("The guard is switched under Tools, KeePassGate (KPG)."));
            }
        }

        [Test]
        public void An_entry_of_the_store_outside_the_plugin_s_group_is_held_as_the_API_holds_it()
        {
            // By what the reading tells of it, `StoreNodes`, wherever it sits.
            var moved = _plugin.Entries.First();
            _plugin.Entries.Remove(moved);
            _passwords.AddEntry(moved, true);

            using (var dialog = Dialog(moved, PwEditMode.EditExistingEntry))
            {
                Assert.That(Saves(dialog), Is.False);
                Assert.That(_told.Single(), Does.StartWith(StoreGuard.EntryRefused));
            }
        }

        [Test]
        public void A_user_s_entry_saves_and_nothing_is_told()
        {
            var entry = Entry(_passwords, "an invented account");

            using (var dialog = Dialog(entry, PwEditMode.EditExistingEntry))
            {
                Assert.That(Saves(dialog), Is.True);
                Assert.That(_told, Is.Empty);
            }
        }

        [Test]
        public void Several_entries_holding_an_entry_of_the_store_are_saved_none_and_several_of_a_user_s_are_saved()
        {
            // `measured-window-guard` 2: a user's entry edited beside an entry of the store is not
            // saved either, since the dialog saves the selection as a whole.
            var mixed = new[] { Entry(_passwords, "an invented bank"), _plugin.Entries.First() };
            var users = new[] { Entry(_passwords, "an invented shop"), Entry(_passwords, "an invented mail") };

            using (var dialog = Several(mixed))
            {
                Assert.That(Saves(dialog), Is.False);
                Assert.That(_told.Single(), Does.StartWith(StoreGuard.SeveralRefused));
            }

            using (var dialog = Several(users))
            {
                Assert.That(Saves(dialog), Is.True);
                Assert.That(_told, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void Add_Entry_into_the_plugin_s_group_is_refused_and_into_another_group_goes_ahead()
        {
            // KeePass sets the new entry's parent before the dialog is shown and adds the entry
            // to that group on OK.
            using (var dialog = Adding(_plugin))
            {
                Assert.That(Saves(dialog), Is.False);
                Assert.That(_told.Single(), Does.StartWith(StoreGuard.AddRefused));
            }

            using (var dialog = Adding(_passwords))
            {
                Assert.That(Saves(dialog), Is.True);
                Assert.That(_told, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void A_version_opened_for_reading_is_left_alone()
        {
            using (var dialog = Dialog(_plugin.Entries.First(), PwEditMode.ViewReadOnlyEntry))
            {
                Assert.That(Saves(dialog), Is.True);
                Assert.That(_told, Is.Empty);
            }
        }

        [Test]
        public void Switched_off_the_guard_lets_go_of_every_dialog_and_follows_none()
        {
            using (var open = Dialog(_plugin.Entries.First(), PwEditMode.EditExistingEntry))
            {
                _guard.Switch(false);

                Assert.That(Handlers(open), Is.Zero, "a dialog open as the guard was switched off is still followed");
                Assert.That(Saves(open), Is.True);
                Assert.That(_windows.Followers, Is.Zero, "the guard switched off still follows KeePass's dialogs");

                using (var later = Dialog(_plugin.Entries.First(), PwEditMode.EditExistingEntry))
                {
                    Assert.That(Handlers(later), Is.Zero);
                    Assert.That(Saves(later), Is.True);
                }

                Assert.That(_told, Is.Empty);
            }
        }

        [Test]
        public void A_dialog_KeePass_closed_is_let_go()
        {
            var dialog = Dialog(_plugin.Entries.First(), PwEditMode.EditExistingEntry);
            _windows.Remove(dialog);

            Assert.That(Handlers(dialog), Is.Zero);
            dialog.Dispose();
        }

        private PwEntryForm Dialog(PwEntry entry, PwEditMode mode)
        {
            var dialog = new PwEntryForm();
            dialog.InitEx(entry, mode, _database.Database, _icons, false, false);
            _windows.Add(dialog);
            return dialog;
        }

        private PwEntryForm Adding(PwGroup group)
        {
            // Set as KeePass sets it, from inside KeePassLib, where the setter is.
            var entry = new PwEntry(true, true);
            typeof(PwEntry).GetProperty("ParentGroup").SetValue(entry, group, null);
            return Dialog(entry, PwEditMode.AddNewEntry);
        }

        private PwEntryForm Several(PwEntry[] entries)
        {
            // As KeePass builds the dialog for several entries: a context over the entries and
            // the entry it merges them into.
            var merged = new object[] { entries, _database.Database, null };
            var context = typeof(PwEntryForm).Assembly
                .GetType("KeePass.Util.MultipleValues.MultipleValuesEntryContext")
                .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)[0]
                .Invoke(merged);

            var dialog = new PwEntryForm();
            dialog.InitEx((PwEntry)merged[2], PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
            typeof(PwEntryForm).GetProperty("MultipleValuesEntryContext").SetValue(dialog, context, null);
            _windows.Add(dialog);
            return dialog;
        }

        private static PwEntry Entry(PwGroup group, string title)
        {
            var entry = new PwEntry(true, true);
            entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, title));
            group.AddEntry(entry, true);
            return entry;
        }

        /// <summary>The save raised as KeePass's `SaveEntry` raises it, answering whether it goes ahead.</summary>
        private static bool Saves(PwEntryForm dialog)
        {
            var raised = new CancellableOperationEventArgs();
            var handler = Delegate(dialog);
            if (handler != null)
            {
                handler(dialog, raised);
            }

            return !raised.Cancel;
        }

        private static int Handlers(PwEntryForm dialog)
        {
            var handler = Delegate(dialog);
            return handler == null ? 0 : handler.GetInvocationList().Length;
        }

        private static EventHandler<CancellableOperationEventArgs> Delegate(PwEntryForm dialog)
        {
            var field = typeof(PwEntryForm).GetField("EntrySaving", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, "the event is no longer kept in a field of its name");
            return (EventHandler<CancellableOperationEventArgs>)field.GetValue(dialog);
        }

        [Test]
        public void A_defect_judging_the_save_cancels_it_tells_why_and_is_recorded()
        {
            using (var dialog = Dialog(Entry(_passwords, "an invented account"), PwEditMode.EditExistingEntry))
            {
                _window.Throws = true;

                Assert.That(Saves(dialog), Is.False, "the closed way");
                Assert.That(_told, Is.EqualTo(new[]
                {
                    StoreGuard.NotJudged + Environment.NewLine + Environment.NewLine + StoreGuard.SwitchedWhere,
                }));
                Assert.That(_log.Lines, Has.Some.Contains("could not judge an entry dialog's save"));
            }
        }

        [Test]
        public void A_store_that_cannot_be_read_is_judged_by_the_plugin_s_group_alone_and_named_once()
        {
            // An open database with no tree, which a reading refuses as shut.
            var shut = new PwDatabase();
            typeof(PwDatabase).GetField("m_bDatabaseOpened", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(shut, true);
            Assume.That(shut.IsOpen, Is.True);
            Assume.That(shut.RootGroup, Is.Null);
            _window.Shown = shut;

            using (var record = Dialog(_plugin.Entries.First(), PwEditMode.EditExistingEntry))
            using (var account = Dialog(Entry(_passwords, "an invented account"), PwEditMode.EditExistingEntry))
            {
                Assert.That(Saves(record), Is.False, "by the plugin's group");
                Assert.That(Saves(account), Is.True);
                Assert.That(Saves(account), Is.True);
            }

            Assert.That(_log.Lines.Where(line => line.Contains("could not read the store")).ToList(), Has.Count.EqualTo(1));
        }

        private sealed class Warnings : KeePassGate.Diagnostics.IGateLog
        {
            public List<string> Lines { get; } = new List<string>();

            public void Info(string message)
            {
            }

            public void Warn(string message)
            {
                Lines.Add(message);
            }

            public void Error(string message, Exception error)
            {
                Lines.Add(message);
            }

            public void Unexpected(string message, Exception error)
            {
                Lines.Add(message);
            }
        }

        private sealed class Window : IGuardedWindow
        {
            private PwDatabase _database;

            public Window(PwDatabase database)
            {
                _database = database;
            }

            /// <summary>Whether reading the database throws, a defect of the window's.</summary>
            public bool Throws { get; set; }

            public PwDatabase Shown
            {
                set { _database = value; }
            }

            public PwDatabase Database
            {
                get
                {
                    if (Throws)
                    {
                        throw new InvalidOperationException("a defect");
                    }

                    return _database;
                }
            }

            public Form Form
            {
                get { return null; }
            }

            public PwEntry[] Entries
            {
                get { return Array.Empty<PwEntry>(); }
            }

            public PwGroup Group
            {
                get { return null; }
            }

            public event EventHandler Updated
            {
                add { }
                remove { }
            }

            public void Refresh()
            {
            }
        }

        /// <summary>KeePass's announcements of its dialogs, raised by the test.</summary>
        private sealed class Windows : IWindowEventSource
        {
            private EventHandler<GateWindowEventArgs> _added;
            private EventHandler<GateWindowEventArgs> _removed;

            public event EventHandler<GateWindowEventArgs> WindowAdded
            {
                add { _added += value; }
                remove { _added -= value; }
            }

            public event EventHandler<GateWindowEventArgs> WindowRemoved
            {
                add { _removed += value; }
                remove { _removed -= value; }
            }

            public int Followers
            {
                get { return (_added == null ? 0 : _added.GetInvocationList().Length) + (_removed == null ? 0 : _removed.GetInvocationList().Length); }
            }

            public void Add(Form form)
            {
                if (_added != null)
                {
                    _added(this, new GateWindowEventArgs(form));
                }
            }

            public void Remove(Form form)
            {
                if (_removed != null)
                {
                    _removed(this, new GateWindowEventArgs(form));
                }
            }
        }
    }
}
