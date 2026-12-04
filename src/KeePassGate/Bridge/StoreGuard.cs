using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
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
    /// **Off, it touches nothing and subscribes to nothing**: <see cref="Switch(bool)"/> is told the
    /// setting as the plugin starts and again when the window under Tools switches it, and takes
    /// back every subscription it made.
    ///
    /// **The entry dialog's save is canceled** for an entry of the store, through
    /// `PwEntryForm.EntrySaving`, the dialog's public event before a save, subscribed when KeePass
    /// announces the dialog: OK, Enter and Yes at KeePass's question whether to save the changes all
    /// reach that save, and each left the entry as it was in the measurement
    /// (`measured-hide-and-lock` 3.2, `measured-window-guard` 2). The operator is told why in
    /// KeePass's own message box, over the dialog, which stays open.
    ///
    /// **The commands that change a node are disabled** while a node of the store is selected,
    /// <see cref="GuardedCommands"/>, after KeePass sets them at every update of its window and
    /// every opening of a menu; **the keys that bypass them are swallowed**; **a drop is refused**,
    /// judged by the selection and by the group under the pointer; and **Empty Recycle Bin is
    /// disabled** while the bin holds an entry of the store. None of them is raised before KeePass
    /// acts, so each stands in KeePass's way rather than undoing anything.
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

        // The window's controls and menus, found by name the first time the guard is switched on.
        private bool _controlsFound;
        private TreeView _tree;
        private ListView _list;
        private readonly List<ToolStripDropDownItem> _menus = new List<ToolStripDropDownItem>();
        private readonly List<ContextMenuStrip> _contexts = new List<ContextMenuStrip>();

        // The commands, found by name once, at the first event with a database open: the context
        // menus' items are copies KeePass makes of the main menu's. A name KeePass lacks is logged
        // once and left out.
        private Dictionary<string, ToolStripItem> _commands;

        private readonly KeyFilter _keys;

        /// <summary>A guard over this window, off until <see cref="Switch(bool)"/> turns it on.</summary>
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
            _keys = new KeyFilter(this);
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
            Switch(on, true);
        }

        private void Switch(bool on, bool refresh)
        {
            if (on == _on)
            {
                return;
            }

            _on = on;
            FindControls();
            if (on)
            {
                _windows.WindowAdded += OnWindowAdded;
                _windows.WindowRemoved += OnWindowRemoved;
                _window.Updated += OnUpdated;
                foreach (var menu in _menus)
                {
                    menu.DropDownOpening += OnMenuOpening;
                }

                foreach (var context in _contexts)
                {
                    context.Opening += OnContextOpening;
                }

                if (_tree != null)
                {
                    _tree.DragOver += OnDragOver;
                }

                Application.AddMessageFilter(_keys);
            }
            else
            {
                _windows.WindowAdded -= OnWindowAdded;
                _windows.WindowRemoved -= OnWindowRemoved;
                foreach (var dialog in _dialogs)
                {
                    dialog.EntrySaving -= OnEntrySaving;
                }

                _dialogs.Clear();
                _window.Updated -= OnUpdated;
                foreach (var menu in _menus)
                {
                    menu.DropDownOpening -= OnMenuOpening;
                }

                foreach (var context in _contexts)
                {
                    context.Opening -= OnContextOpening;
                }

                if (_tree != null)
                {
                    _tree.DragOver -= OnDragOver;
                }

                Application.RemoveMessageFilter(_keys);
            }

            // KeePass sets every command again by its own rules, and the guard, on, after it: so
            // a switch takes effect at once in both directions.
            if (refresh && _window.Database != null)
            {
                _window.Refresh();
            }
        }

        /// <summary>The window's controls and menus, found by name once.</summary>
        private void FindControls()
        {
            if (_controlsFound)
            {
                return;
            }

            _controlsFound = true;
            var form = _window.Form;
            _tree = Found<TreeView>(form, GuardedCommands.Tree);
            _list = Found<ListView>(form, GuardedCommands.List);

            var strip = form == null ? null : form.MainMenuStrip;
            foreach (var name in GuardedCommands.Menus)
            {
                var menu = strip == null ? null : strip.Items.Find(name, true).OfType<ToolStripDropDownItem>().FirstOrDefault();
                if (menu == null)
                {
                    Missing(name);
                    continue;
                }

                _menus.Add(menu);
            }

            foreach (var holder in new Control[] { _tree, _list })
            {
                if (holder != null && holder.ContextMenuStrip != null)
                {
                    _contexts.Add(holder.ContextMenuStrip);
                }
                else if (holder != null)
                {
                    Missing("the context menu of " + holder.Name);
                }
            }
        }

        private T Found<T>(Form form, string name)
            where T : Control
        {
            var found = form == null ? null : form.Controls.Find(name, true).OfType<T>().FirstOrDefault();
            if (found == null)
            {
                Missing(name);
            }

            return found;
        }

        /// <summary>A name this KeePass lacks, logged once: the rest of the guard still guards.</summary>
        private void Missing(string name)
        {
            _log.Warn("the guard over KeePass's window finds no " + name + " in this KeePass, so what it guards is not guarded");
        }

        /// <summary>The commands, found by name the first time they are needed with a database open.</summary>
        private Dictionary<string, ToolStripItem> Commands()
        {
            if (_commands != null)
            {
                return _commands;
            }

            _commands = new Dictionary<string, ToolStripItem>(StringComparer.Ordinal);
            var form = _window.Form;
            var strips = new List<ToolStrip>();
            if (form != null && form.MainMenuStrip != null)
            {
                strips.Add(form.MainMenuStrip);
            }

            strips.AddRange(_contexts);
            var toolBar = form == null ? null : form.Controls.Find(GuardedCommands.ToolBar, true).OfType<ToolStrip>().FirstOrDefault();
            if (toolBar != null)
            {
                strips.Add(toolBar);
            }
            else
            {
                Missing(GuardedCommands.ToolBar);
            }

            foreach (var name in GuardedCommands.OfEntries.Concat(GuardedCommands.OfGroup).Concat(GuardedCommands.OfBin))
            {
                var item = strips.Select(strip => strip.Items.Find(name, true).FirstOrDefault()).FirstOrDefault(found => found != null);
                if (item == null)
                {
                    Missing(name);
                }

                _commands[name] = item;
            }

            return _commands;
        }

        /// <summary>
        /// Disables, after KeePass has set them, the commands that would change a node of the
        /// store: those of the selected entries where any of them is, those of the selected group
        /// where it is, and Empty Recycle Bin where the bin holds an entry of the store and the
        /// event is the opening of a menu that offers it.
        /// </summary>
        /// <remarks>
        /// **Disabled and never enabled**: KeePass enables every command again at each update and
        /// each opening, by its own rules, and the guard runs after it. A disabled command's
        /// shortcut does nothing, where a command only hidden still fires from it
        /// (`measured-hide-and-lock` 4.2). **The bin is scanned only where Empty Recycle Bin can be
        /// reached**, at the opening of the Group menu and of the tree's context menu, since the
        /// command has no shortcut and no tool bar button, and the scan costs a look at every entry
        /// in the bin (`measured-window-guard` 8).
        /// </remarks>
        private void Apply(bool bin)
        {
            var database = _window.Database;
            if (database == null)
            {
                return;
            }

            var commands = Commands();
            using (var judge = Judge())
            {
                if (_window.Entries.Any(judge.Holds))
                {
                    Disable(commands, GuardedCommands.OfEntries);
                }

                if (StoreNodes.Holds(_window.Group))
                {
                    Disable(commands, GuardedCommands.OfGroup);
                }

                if (bin && BinHolds(database, judge))
                {
                    Disable(commands, GuardedCommands.OfBin);
                }
            }
        }

        private static void Disable(Dictionary<string, ToolStripItem> commands, IEnumerable<string> names)
        {
            foreach (var name in names)
            {
                ToolStripItem item;
                if (commands.TryGetValue(name, out item) && item != null && item.Enabled)
                {
                    item.Enabled = false;
                }
            }
        }

        /// <summary>Whether the recycle bin holds a node of the store, anywhere inside it.</summary>
        private static bool BinHolds(PwDatabase database, StoreJudge judge)
        {
            if (!database.RecycleBinEnabled)
            {
                return false;
            }

            var bin = database.RootGroup.FindGroup(database.RecycleBinUuid, true);
            if (bin == null)
            {
                return false;
            }

            return StoreNodes.Holds(bin)
                   || bin.GetGroups(true).Any(StoreNodes.Holds)
                   || bin.GetEntries(true).Any(judge.Holds);
        }

        /// <summary>
        /// Whether the selection a key acts on holds a node of the store: the entries for a key on
        /// the list that acts on them, the group for every other.
        /// </summary>
        private bool Holds(KeyReach reach)
        {
            if (reach == KeyReach.Group)
            {
                return StoreNodes.Holds(_window.Group);
            }

            if (_window.Database == null)
            {
                return false;
            }

            using (var judge = Judge())
            {
                return _window.Entries.Any(judge.Holds);
            }
        }

        private void OnUpdated(object sender, EventArgs e)
        {
            Guarded("the guard could not follow KeePass's update of its commands", () => Apply(false));
        }

        private void OnMenuOpening(object sender, EventArgs e)
        {
            var menu = sender as ToolStripItem;
            var bin = menu != null && string.Equals(menu.Name, GuardedCommands.GroupMenu, StringComparison.Ordinal);
            Guarded("the guard could not follow the opening of a menu", () => Apply(bin));
        }

        private void OnContextOpening(object sender, CancelEventArgs e)
        {
            var bin = _tree != null && ReferenceEquals(sender, _tree.ContextMenuStrip);
            Guarded("the guard could not follow the opening of a context menu", () => Apply(bin));
        }

        /// <summary>
        /// Refuses a drop that would move a node of the store or put something into the plugin's
        /// group, judged at every `DragOver` as KeePass judges its own drop.
        /// </summary>
        /// <remarks>
        /// **What is dragged**: a group drag carries the group, `MainForm.OnGroupsItemDrag` handing
        /// it to `DoDragDrop`; an entry drag carries text and names no entry
        /// (`measured-hide-and-lock` 4.2), and KeePass's drop moves the entries selected at the
        /// drop, `MoveOrCopySelectedEntries`, so those are what is judged. **Where it lands**: the
        /// group under the pointer. **Never the selected group**: KeePass's own `DragOver`, which
        /// runs first, selects the group under the pointer at each call, so the selected group is
        /// where the drag is, not what it carries (read off KeePass 2.62's IL).
        /// </remarks>
        private void OnDragOver(object sender, DragEventArgs e)
        {
            if (e == null || e.Effect == DragDropEffects.None)
            {
                return;
            }

            Guarded("the guard could not judge a drop", () =>
            {
                var dragged = e.Data == null ? null : e.Data.GetData(typeof(PwGroup)) as PwGroup;
                var node = _tree.GetNodeAt(_tree.PointToClient(new Point(e.X, e.Y)));
                var target = node == null ? null : node.Tag as PwGroup;
                var holds = dragged != null ? StoreNodes.Holds(dragged) : Holds(KeyReach.Entries);
                if (holds || StoreNodes.Holds(target))
                {
                    e.Effect = DragDropEffects.None;
                }
            });
        }

        /// <summary>Runs a handler of KeePass's own window events, recording what it throws.</summary>
        private void Guarded(string what, Action work)
        {
            try
            {
                work();
            }
            // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events, a kind of catch-all DESIGN.md §141 lists
            catch (Exception error)
            {
                // A kind of catch-all `DESIGN.md` §141 lists: raised on KeePass's thread from its
                // own update, a menu's opening or a drag, with nothing around it.
                Record(what, error);
            }
        }

        /// <summary>What a key on the tree or the list acts on.</summary>
        private enum KeyReach
        {
            None,
            Entries,
            Group,
        }

        /// <summary>
        /// The keys of the tree and the list that act without a menu, swallowed while what they act
        /// on holds a node of the store: KeePass's own key handlers call the commands directly, so a
        /// disabled command does not stop them (`measured-hide-and-lock` 4.1).
        /// </summary>
        /// <remarks>
        /// Delete with any modifier, which moves to the recycle bin or deletes for good; Alt with
        /// Up, Down, Home or End, which move; the paste shortcuts, Ctrl+V with any modifier and
        /// Shift+Insert, which put copies into the selected group; and Insert on the tree, which
        /// adds a group to the selected group. Enter, F2 and Insert on the list open the entry
        /// dialog, whose save is the guard's to cancel. Select all then Delete is Delete on what
        /// is then selected.
        /// </remarks>
        private sealed class KeyFilter : IMessageFilter
        {
            private const int KeyDown = 0x0100;
            private const int SystemKeyDown = 0x0104;

            private readonly StoreGuard _guard;

            public KeyFilter(StoreGuard guard)
            {
                _guard = guard;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != KeyDown && m.Msg != SystemKeyDown)
                {
                    return false;
                }

                var tree = _guard._tree;
                var list = _guard._list;
                var onTree = tree != null && tree.IsHandleCreated && m.HWnd == tree.Handle;
                var onList = list != null && list.IsHandleCreated && m.HWnd == list.Handle;
                if (!onTree && !onList)
                {
                    return false;
                }

                var reach = Reach((Keys)(int)(long)m.WParam & Keys.KeyCode, Control.ModifierKeys, onTree);
                if (reach == KeyReach.None)
                {
                    return false;
                }

                var swallowed = true;
                try
                {
                    swallowed = _guard.Holds(reach);
                }
                // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events, a kind of catch-all DESIGN.md §141 lists
                catch (Exception error)
                {
                    // A kind of catch-all `DESIGN.md` §141 lists: run by WinForms' message loop on
                    // KeePass's thread before the key reaches KeePass. A defect swallows the key,
                    // the closed way.
                    _guard.Record("the guard could not judge a key", error);
                }

                return swallowed;
            }

            private static KeyReach Reach(Keys key, Keys modifiers, bool tree)
            {
                var acting = tree ? KeyReach.Group : KeyReach.Entries;
                if (key == Keys.Delete)
                {
                    return acting;
                }

                if ((modifiers & Keys.Alt) != 0 && (key == Keys.Up || key == Keys.Down || key == Keys.Home || key == Keys.End))
                {
                    return acting;
                }

                if (((modifiers & Keys.Control) != 0 && key == Keys.V) || (modifiers == Keys.Shift && key == Keys.Insert))
                {
                    return KeyReach.Group;
                }

                return tree && key == Keys.Insert && modifiers == Keys.None ? KeyReach.Group : KeyReach.None;
            }
        }

        /// <summary>
        /// Takes back every subscription, as the plugin is unloaded, without asking KeePass to set
        /// its commands again: the window is closing.
        /// </summary>
        public void Dispose()
        {
            Switch(false, false);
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

        /// <summary>The window, whose controls and menus the guard finds by their names.</summary>
        Form Form { get; }

        /// <summary>The entries selected in the entry list, never null.</summary>
        PwEntry[] Entries { get; }

        /// <summary>The group selected in the tree, or null.</summary>
        PwGroup Group { get; }

        /// <summary>Raised once KeePass has set the state of every command again.</summary>
        event EventHandler Updated;

        /// <summary>Has KeePass set the state of every command again, from its own rules.</summary>
        void Refresh();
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

        public Form Form
        {
            get { return _main; }
        }

        public PwEntry[] Entries
        {
            get { return _main.GetSelectedEntries() ?? Array.Empty<PwEntry>(); }
        }

        public PwGroup Group
        {
            get { return _main.GetSelectedGroup(); }
        }

        /// <summary>`MainForm.UIStateUpdated`, raised at the end of KeePass's own update of its commands.</summary>
        public event EventHandler Updated
        {
            add { _main.UIStateUpdated += value; }
            remove { _main.UIStateUpdated -= value; }
        }

        /// <summary>
        /// KeePass's own redraw of its title, menus and tool bar, with neither list rebuilt and
        /// nothing marked as changed, which ends in its update of every command.
        /// </summary>
        public void Refresh()
        {
            _main.UpdateUI(false, null, false, null, false, null, false);
        }
    }
}
