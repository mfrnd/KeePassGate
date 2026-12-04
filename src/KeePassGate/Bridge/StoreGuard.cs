using System;
using System.Collections.Generic;
using System.Linq;
using KeePass.Forms;
using KeePass.Util;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Ui;
using KeePassLib;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The guard over KeePass's window, `STORE.md` §635: KeePass's own ways of changing a node of
    /// the plugin's store, stopped while the guard is on.
    /// </summary>
    /// <remarks>
    /// **A convenience against accidents, which protects nothing.** The history rule and the summary
    /// entries are the protection; this keeps an operator from changing the store by a slip of the
    /// hand, and every other program, and the routes §635 lists, still reach it.
    ///
    /// **A node of the store is what the API hides**, <see cref="StoreNodes"/>: the plugin's group by
    /// its identifier with everything inside it, and an entry wherever it sits by what a reading of
    /// the store tells of it. So the window and the API agree on what is the store's, and a reading
    /// is made only where an entry outside the plugin's group is asked about, once for each event,
    /// and let go at its end.
    ///
    /// **Off, it touches nothing and subscribes to nothing**: <see cref="Switch"/> is told the
    /// setting as the plugin starts and again when the window under Tools switches it, and takes
    /// back every subscription it made.
    ///
    /// **The entry dialog's save is canceled** for an entry of the store, through
    /// `PwEntryForm.EntrySaving`, the dialog's public event before a save, subscribed when KeePass
    /// announces the dialog: OK, Enter and Yes at KeePass's question whether to save the changes all
    /// reach that save, and each left the entry as it was in the measurement
    /// (`measured-hide-and-lock` 3.2, `measured-window-guard` 2). The operator is told why in
    /// KeePass's own message box, over the dialog, which stays open.
    /// </remarks>
    public sealed class StoreGuard : IDisposable
    {
        /// <summary>What the message box tells of an entry of the store.</summary>
        public const string EntryRefused = "The entry belongs to the KeePassGate store and is not changed here.";

        /// <summary>What the message box tells of several entries, an entry of the store among them.</summary>
        public const string SeveralRefused =
            "The selection holds an entry of the KeePassGate store, so no entry of the selection is changed here.";

        /// <summary>What the message box tells of Add Entry into a group of the store.</summary>
        public const string AddRefused =
            "The group belongs to the KeePassGate store, so no entry is added to the group here.";

        /// <summary>What the message box tells where the dialog could not be judged, a defect.</summary>
        public const string NotJudged =
            "The entry could not be checked against the KeePassGate store, so the entry is not changed here.";

        /// <summary>The last line of every message box of the guard: where the guard is switched.</summary>
        public const string SwitchedWhere = "The guard is switched under Tools, " + GateName.Full + ".";

        private readonly IGuardedWindow _window;
        private readonly IWindowEventSource _windows;
        private readonly Action<string> _tell;
        private readonly GateIncidents _incidents;
        private readonly IGateLog _log;

        /// <summary>The entry dialogs whose save the guard is subscribed to.</summary>
        private readonly HashSet<PwEntryForm> _dialogs = new HashSet<PwEntryForm>();

        private bool _on;
        private bool _unreadTold;

        /// <summary>A guard over this window, off until <see cref="Switch"/> turns it on.</summary>
        /// <param name="window">KeePass's main window, or a stand-in for it.</param>
        /// <param name="windows">KeePass's announcements of its dialogs.</param>
        /// <param name="tell">
        /// Shows the operator a message box, KeePass's own `MessageService` in the plugin, over
        /// whatever dialog is in front.
        /// </param>
        public StoreGuard(IGuardedWindow window, IWindowEventSource windows, Action<string> tell, GateIncidents incidents, IGateLog log)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }

            if (windows == null)
            {
                throw new ArgumentNullException(nameof(windows));
            }

            if (tell == null)
            {
                throw new ArgumentNullException(nameof(tell));
            }

            _window = window;
            _windows = windows;
            _tell = tell;
            _incidents = incidents;
            _log = log ?? NullGateLog.Instance;
        }

        /// <summary>Whether the guard is on.</summary>
        public bool On
        {
            get { return _on; }
        }

        /// <summary>
        /// Turns the guard on or off, at once: on, it subscribes to what it guards; off, it takes
        /// every subscription back.
        /// </summary>
        public void Switch(bool on)
        {
            if (on == _on)
            {
                return;
            }

            _on = on;
            if (on)
            {
                _windows.WindowAdded += OnWindowAdded;
                _windows.WindowRemoved += OnWindowRemoved;
                return;
            }

            _windows.WindowAdded -= OnWindowAdded;
            _windows.WindowRemoved -= OnWindowRemoved;
            foreach (var dialog in _dialogs)
            {
                dialog.EntrySaving -= OnEntrySaving;
            }

            _dialogs.Clear();
        }

        public void Dispose()
        {
            Switch(false);
        }

        /// <summary>
        /// Why the entry dialog may not save, or null where it may: what the message box tells.
        /// </summary>
        /// <remarks>
        /// **The dialog's own public members**: the entry it edits, the entries when it edits
        /// several, and what it is doing. Add Entry is judged by the group its entry goes into, the
        /// entry's parent, which KeePass sets before the dialog is shown and which the entry is
        /// added to on OK. A history version opened for reading saves nothing, and is left alone.
        /// </remarks>
        internal string Refusal(PwEntryForm dialog)
        {
            var mode = dialog.EditModeEx;
            if (mode == PwEditMode.ViewReadOnlyEntry)
            {
                return null;
            }

            var entry = dialog.EntryRef;
            if (mode == PwEditMode.AddNewEntry)
            {
                return entry != null && StoreNodes.Holds(entry.ParentGroup) ? AddRefused : null;
            }

            using (var judge = Judge())
            {
                var context = dialog.MultipleValuesEntryContext;
                if (context != null)
                {
                    return (context.Entries ?? Array.Empty<PwEntry>()).Any(judge.Holds) ? SeveralRefused : null;
                }

                return judge.Holds(entry) ? EntryRefused : null;
            }
        }

        /// <summary>A judge of the nodes of the database in front, for a single event.</summary>
        private StoreJudge Judge()
        {
            return new StoreJudge(_window.Database, _log, Unread);
        }

        /// <summary>A store that could not be read, named in the log once for the guard's life.</summary>
        private void Unread(Exception error)
        {
            if (_unreadTold)
            {
                return;
            }

            _unreadTold = true;
            _log.Warn("the guard over KeePass's window could not read the store, so it judges by the plugin's group alone: " + error.Message);
        }

        private void OnWindowAdded(object sender, GateWindowEventArgs e)
        {
            try
            {
                var dialog = e == null ? null : e.Form as PwEntryForm;
                if (dialog != null && _on && _dialogs.Add(dialog))
                {
                    dialog.EntrySaving += OnEntrySaving;
                }
            }
            // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events, a kind of catch-all DESIGN.md §141 lists
            catch (Exception error)
            {
                // A kind of catch-all `DESIGN.md` §141 lists: raised on KeePass's thread from inside
                // the dialog that is loading, with nothing around it.
                Record("the guard could not follow an entry dialog", error);
            }
        }

        private void OnWindowRemoved(object sender, GateWindowEventArgs e)
        {
            try
            {
                var dialog = e == null ? null : e.Form as PwEntryForm;
                if (dialog != null && _dialogs.Remove(dialog))
                {
                    dialog.EntrySaving -= OnEntrySaving;
                }
            }
            // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events, a kind of catch-all DESIGN.md §141 lists
            catch (Exception error)
            {
                Record("the guard could not let go of an entry dialog", error);
            }
        }

        /// <summary>
        /// Cancels the entry dialog's save where the dialog is about the store, and tells why.
        /// </summary>
        /// <remarks>
        /// **A defect cancels the save as well**, told in the message box and recorded: the guard
        /// fails the closed way, and the operator still leaves by Cancel or switches the guard off.
        /// </remarks>
        private void OnEntrySaving(object sender, CancellableOperationEventArgs e)
        {
            if (e == null)
            {
                return;
            }

            try
            {
                var dialog = sender as PwEntryForm;
                var refusal = dialog == null ? null : Refusal(dialog);
                if (refusal == null)
                {
                    return;
                }

                e.Cancel = true;
                _tell(refusal + Environment.NewLine + Environment.NewLine + SwitchedWhere);
            }
            // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events, a kind of catch-all DESIGN.md §141 lists
            catch (Exception error)
            {
                // A kind of catch-all `DESIGN.md` §141 lists: raised on KeePass's thread from
                // inside the dialog's save, which an escape would end part way.
                e.Cancel = true;
                Record("the guard could not judge an entry dialog's save", error);
                Tell(NotJudged + Environment.NewLine + Environment.NewLine + SwitchedWhere);
            }
        }

        /// <summary>Tells the operator, where telling can fail too.</summary>
        private void Tell(string text)
        {
            try
            {
                _tell(text);
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                _log.Warn("the operator could not be told of a save the guard canceled: " + error.Message);
            }
        }

        private void Record(string what, Exception error)
        {
            if (_incidents != null)
            {
                _incidents.Record(what, error);
            }
            else
            {
                _log.Error(what, error);
            }
        }

        /// <summary>
        /// Tells the nodes of the store in one database, for one event: by the plugin's group, and
        /// by a reading of the store made the first time an entry outside that group is asked
        /// about, let go at the end of the event.
        /// </summary>
        private sealed class StoreJudge : IDisposable
        {
            private readonly PwDatabase _database;
            private readonly IGateLog _log;
            private readonly Action<Exception> _unread;
            private StoreReading _reading;
            private StoreNodes _nodes;
            private bool _read;

            public StoreJudge(PwDatabase database, IGateLog log, Action<Exception> unread)
            {
                _database = database;
                _log = log;
                _unread = unread;
            }

            /// <summary>Whether this entry is a node of the store, as the API's guard tells it.</summary>
            public bool Holds(PwEntry entry)
            {
                if (entry == null)
                {
                    return false;
                }

                if (StoreNodes.Holds(entry.ParentGroup))
                {
                    return true;
                }

                var nodes = Nodes();
                return nodes != null && nodes.Holds(entry);
            }

            private StoreNodes Nodes()
            {
                if (_read)
                {
                    return _nodes;
                }

                _read = true;
                if (_database == null || !_database.IsOpen)
                {
                    return null;
                }

                try
                {
                    _reading = new KdbxStore(_database, GateVersion.Current, _log).Read();
                    _nodes = StoreNodes.Of(_reading);
                }
                catch (Exception error) when (error is DatabaseShut || Expected.OfCustomData(error))
                {
                    _unread(error);
                }

                return _nodes;
            }

            public void Dispose()
            {
                if (_reading != null)
                {
                    _reading.Dispose();
                    _reading = null;
                }
            }
        }
    }

    /// <summary>
    /// What the guard reads of KeePass's main window.
    /// </summary>
    /// <remarks>
    /// An interface for the reason `IWindowEventSource` is an interface: the guard's decisions are tested
    /// against a stand-in, and the adapter over KeePass's own window is the thinnest thing there is.
    /// </remarks>
    public interface IGuardedWindow
    {
        /// <summary>The database KeePass shows, or null where none is open.</summary>
        PwDatabase Database { get; }
    }

    /// <summary>KeePass's main window, as the guard reads it.</summary>
    public sealed class MainWindowGuarded : IGuardedWindow
    {
        private readonly MainForm _main;

        public MainWindowGuarded(MainForm main)
        {
            if (main == null)
            {
                throw new ArgumentNullException(nameof(main));
            }

            _main = main;
        }

        public PwDatabase Database
        {
            get
            {
                var database = _main.ActiveDatabase;
                return database != null && database.IsOpen ? database : null;
            }
        }
    }
}
