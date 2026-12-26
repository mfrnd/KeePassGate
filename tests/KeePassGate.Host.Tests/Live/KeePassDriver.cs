using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows.Automation;
using KeePassGate;
using KeePassGate.Testing;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// Drives a running KeePass the way a person would: menus by keyboard, everything read back
    /// through the accessibility tree.
    /// </summary>
    /// <remarks>
    /// The order of operations here is measured rather than chosen, and `FINDINGS.md`, under "Loading a plugin, and testing one",
    /// records why. Reading the accessibility tree while a menu is open dismisses the menu, and
    /// choosing from a menu through the tree blocks every other automation call until the dialog it
    /// opened is closed. So keys are discovered first, the menu is then driven from synthesized
    /// keystrokes with nothing watching, and results are read once nothing is modal.
    ///
    /// Discovery is what makes a menu appear to open twice, and it is remembered per item so that
    /// it happens once a session rather than once a call. `KeysFor` has the whole of it.
    /// </remarks>
    internal sealed class KeePassDriver
    {
        private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// What Windows' own file dialog calls its file name box. The platform's identifier, not
        /// KeePass's and not ours, and the same since the dialog was redesigned for Vista.
        /// </summary>
        private const string FileNameBox = "1148";

        /// <summary>
        /// What KeePass names its main form, which WinForms reports to UI automation as the
        /// window's identifier. KeePass's own name, set by its designer.
        /// </summary>
        /// <remarks>
        /// **By identifier rather than by title**, because a title is a sentence for the operator
        /// and more than one window of this process carries the product's name in it: the box
        /// the plugin raises when the gate cannot take its port is titled `KeePassGate (KPG)` and
        /// sits on top of the main window, and the authority chooser's title names the product
        /// as well. Taken for the main window, either one was sent every menu key that followed,
        /// and the fixture failed later on a menu or a dialog rather than on what the box said.
        /// </remarks>
        private const string MainFormName = "MainForm";

        private readonly Process _process;
        private readonly AutomationElement _mainWindow;
        private readonly StringBuilder _diagnostics = new StringBuilder();

        // Access keys belong to the KeePass build rather than to the moment, so they are learned
        // once. See `KeysFor`, which is where the cost of learning them is explained.
        private readonly Dictionary<string, Keyboard.Stroke[]> _menuKeys =
            new Dictionary<string, Keyboard.Stroke[]>(StringComparer.Ordinal);

        // What `ExpandMenu` opened, outermost first, for `CollapseMenu` to close.
        private readonly List<AutomationElement> _expanded = new List<AutomationElement>();

        private KeePassDriver(Process process, AutomationElement mainWindow)
        {
            _process = process;
            _mainWindow = mainWindow;
        }

        public string Diagnostics
        {
            get { return _diagnostics.ToString(); }
        }

        /// <summary>
        /// What KeePass's main window says in its title bar, which is where it marks a database
        /// holding changes nobody has saved.
        /// </summary>
        public string MainWindowTitle
        {
            get { return Uia.Name(_mainWindow); }
        }

        /// <summary>KeePass's main window, which the moving picture shows behind its dialogs.</summary>
        public AutomationElement MainWindow
        {
            get { return _mainWindow; }
        }

        /// <summary>Starts KeePass and waits for the main window. Fails the test if it never comes.</summary>
        public static KeePassDriver Start(ThrowawayKeePass keePass)
        {
            var process = keePass.Start();

            var mainWindow = Uia.WaitForOrNull(() => WindowById(process, MainFormName), StartTimeout);

            if (mainWindow == null)
            {
                Assert.Fail(process.HasExited
                    ? "KeePass exited during start up with code " + process.ExitCode +
                      ". A KeePass that hands its command line to another instance does exactly this."
                    : "No KeePass main window after " + StartTimeout.TotalSeconds + "s. Windows were: " +
                      NativeWindows.Titles(process));
            }

            return new KeePassDriver(process, mainWindow);
        }

        /// <summary>Opens File, Database Settings and returns the dialog.</summary>
        public AutomationElement OpenDatabaseSettings()
        {
            return OpenFromMenu("File", "Database Settings", "Database Settings");
        }

        /// <summary>
        /// File, Synchronize, Synchronize with File, and another copy of the database named in the
        /// dialog that opens, which is how an operator merges two copies of one database.
        /// </summary>
        /// <remarks>
        /// **The dialog is the platform's rather than KeePass's**, so its file name box is found by
        /// the identifier Windows gives it, and the path is put there through the box's value
        /// pattern: an edit control reads its own window text, so what is written there is what
        /// the dialog opens. Enter is then its Open, pressed as a keystroke for the reason every
        /// menu here is chosen by one.
        ///
        /// **Answers once the dialog has gone**, which is when KeePass has the file and is merging
        /// it. The merge and the save it ends with run on KeePass's own thread, so whatever that
        /// save raises arrives after this returns, and a caller waits for it.
        /// </remarks>
        public void Synchronize(string path)
        {
            // What KeePass titles the dialog, which is the name of the command.
            const string title = "Synchronize";

            var dialog = OpenWith(title, KeysFor("File", "Synchronize", "Synchronize with File"));

            var box = Uia.WaitForOrNull(
                () => Uia.ById(dialog, ControlType.Edit, FileNameBox),
                TimeSpan.FromSeconds(10));
            if (box == null)
            {
                throw new TimeoutException(
                    "The Synchronize dialog shows no file name box. Boxes: " + Uia.Describe(dialog, ControlType.Edit));
            }

            object pattern;
            if (!box.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
            {
                throw new InvalidOperationException("The Synchronize dialog's file name box takes no text.");
            }

            ((ValuePattern)pattern).SetValue(path);

            Keyboard.Front(dialog);
            Keyboard.SendEnter();

            var closed = Uia.WaitForOrNull(
                () => NativeWindows.Find(_process, shown => shown.IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0) == null
                    ? path
                    : null,
                TimeSpan.FromSeconds(15));
            if (closed == null)
            {
                throw new TimeoutException(
                    "The Synchronize dialog was still open after Enter. Windows: " + NativeWindows.Titles(_process));
            }

            _diagnostics.AppendLine("synchronized with " + System.IO.Path.GetFileName(path));
        }

        /// <summary>Tools, and the plugin's own item, which opens the status window.</summary>
        /// <remarks>
        /// KeePass places a plugin's item under Tools itself, from `GetMenuItem`, so this is a
        /// menu like any other and is driven the same way: keys discovered once, then sent with
        /// nothing watching.
        /// </remarks>
        public AutomationElement OpenStatusWindow()
        {
            return OpenFromMenu("Tools", GateTab.MenuItemText, GateStatusForm.Caption);
        }

        /// <summary>Group, Edit Group, on whichever group the tree has selected.</summary>
        public AutomationElement OpenGroupDialog()
        {
            return OpenFromMenu("Group", "Edit Group", "Edit Group");
        }

        /// <summary>Entry, Edit Entry, after selecting the first entry the list is showing.</summary>
        /// <remarks>
        /// The selection is made through the accessibility tree rather than by keystroke, because
        /// which control has the focus after a database opens is KeePass's business and reaching
        /// the list by tabbing would depend on it. The menu item is disabled while nothing is
        /// selected, so this would otherwise open a menu and choose nothing.
        /// </remarks>
        public AutomationElement OpenEntryDialog()
        {
            SelectFirstEntry();
            return OpenChosenEntryDialog();
        }

        /// <summary>Entry, Edit Entry, on whichever entry the list has chosen already.</summary>
        /// <remarks>
        /// For a caller that chose one itself, with the pointer: <see cref="OpenEntryDialog"/>
        /// chooses the first again, which is another entry wherever the chosen one is not first.
        /// </remarks>
        public AutomationElement OpenChosenEntryDialog()
        {
            return OpenFromMenu("Entry", "Edit", "Edit Entry");
        }

        /// <summary>
        /// Add Entry, by KeePass's own shortcut Ctrl+I, into whichever group the tree has selected.
        /// </summary>
        /// <remarks>
        /// **By the shortcut rather than the Entry menu**, because the item of that menu was not
        /// found through the tree in a run where the menu's Edit item was. The shortcut is what an
        /// operator presses, and the dialog is waited for by its title as a menu's dialog is.
        /// </remarks>
        public AutomationElement OpenAddEntryDialog()
        {
            const string title = "Add Entry";
            Keyboard.Front(_mainWindow);
            Keyboard.SendControl('i');
            var dialog = Uia.WaitForOrNull(
                () => Window(_process, shown => shown.IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0),
                TimeSpan.FromSeconds(15));
            if (dialog == null)
            {
                throw new TimeoutException("The " + title + " dialog never opened. Windows: " + NativeWindows.Titles(_process));
            }

            _diagnostics.AppendLine("opened " + title + " with Ctrl+I");
            return dialog;
        }

        /// <summary>
        /// Selects the group of this name in the tree, as a click on it does, and answers once the
        /// tree reports it selected.
        /// </summary>
        /// <remarks>
        /// Through the tree's selection pattern, which KeePass handles as a click on the group: the
        /// entry list shows that group's entries, and Edit Group and Add Entry act on it.
        /// </remarks>
        public void SelectGroup(string name)
        {
            var item = Uia.WaitFor(
                "the group " + name + " in the tree",
                () => Uia.Descendant(_mainWindow, ControlType.TreeItem, shown => shown == name));

            object pattern;
            if (item.TryGetCurrentPattern(ScrollItemPattern.Pattern, out pattern))
            {
                ((ScrollItemPattern)pattern).ScrollIntoView();
            }

            var selection = (SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern);
            selection.Select();
            Uia.WaitFor(
                "the group " + name + " selected",
                () => selection.Current.IsSelected ? name : null,
                TimeSpan.FromSeconds(10));
            _diagnostics.AppendLine("selected the group " + name);
        }

        /// <summary>
        /// Selects the entry of this title in the entry list, which shows the group the tree has
        /// selected, and answers once the list reports it selected.
        /// </summary>
        public void SelectEntry(string title)
        {
            var list = Uia.WaitFor("the entry list", () => Uia.ById(_mainWindow, "m_lvEntries"));
            var row = Uia.WaitFor(
                "the entry " + title + " in the list",
                () => Uia.Descendant(list, ControlType.DataItem, shown => shown == title)
                      ?? Uia.Descendant(list, ControlType.ListItem, shown => shown == title));

            var selection = (SelectionItemPattern)row.GetCurrentPattern(SelectionItemPattern.Pattern);
            selection.Select();
            Uia.WaitFor(
                "the entry " + title + " selected",
                () => selection.Current.IsSelected ? title : null,
                TimeSpan.FromSeconds(10));
            _diagnostics.AppendLine("selected the entry " + title);
        }

        /// <summary>Tools, Database Tools, Database Maintenance, on the database KeePass shows.</summary>
        public AutomationElement OpenDatabaseMaintenance()
        {
            return OpenWith("Database Maintenance", KeysFor("Tools", "Database Tools", "Database Maintenance"));
        }

        /// <summary>Tools, TAN Wizard, on whichever group the tree has selected.</summary>
        public AutomationElement OpenTanWizard()
        {
            return OpenFromMenu("Tools", "TAN Wizard", "TAN Wizard");
        }

        /// <summary>
        /// Writes TANs into the wizard and answers what presses its OK.
        /// </summary>
        /// <remarks>
        /// Fetched now, for a press that has to be made while KeePass's own thread is busy: the
        /// tree is answered by that thread, and the press itself is a message that waits for it.
        /// </remarks>
        public InvokePattern PrepareTans(AutomationElement wizard, string tans)
        {
            // Looked for by identifier alone and typed into, since a box of several lines is
            // reported as whatever the provider takes it for and offers no value to set.
            var box = Uia.WaitFor("the TAN box", () => Uia.ById(wizard, "m_tbTANs"));
            Keyboard.Front(wizard);
            box.SetFocus();
            foreach (var letter in tans)
            {
                Keyboard.Send(new Keyboard.Stroke(false, letter));
            }

            var ok = Uia.WaitFor("the TAN wizard's OK", () => Uia.ById(wizard, "m_btnOK"));
            return (InvokePattern)ok.GetCurrentPattern(InvokePattern.Pattern);
        }

        /// <summary>
        /// Entry, Attachments, and the first attachment of the first entry the list is showing,
        /// which KeePass opens in its own editor when the file is text.
        /// </summary>
        /// <remarks>
        /// KeePass builds the Attachments menu from the selected entry, so its items carry no
        /// access key: the menu is opened by its own, and Enter takes the item it opens on, which
        /// is the first. The editor's title is the attachment's name.
        /// </remarks>
        public AutomationElement OpenAttachmentEditor(string name)
        {
            SelectFirstEntry();
            return OpenWith(name, KeysFor("Entry", "Attachments"), Keyboard.SendEnter);
        }

        /// <summary>
        /// Types a letter into KeePass's attachment editor, saves it there and closes it, and
        /// answers whether the window went.
        /// </summary>
        /// <remarks>
        /// The text box is given the focus through the tree first, since a letter typed anywhere
        /// else changes nothing and an editor closed unchanged writes nothing back. Saved before
        /// closing, so that closing asks nothing; Escape is the editor's own way out.
        /// </remarks>
        public bool ChangeInAttachmentEditor(AutomationElement editor, string name, char letter)
        {
            var text = Uia.Descendant(editor, ControlType.Document, _ => true)
                       ?? Uia.Descendant(editor, ControlType.Edit, _ => true);
            if (text == null)
            {
                throw new InvalidOperationException(
                    "The attachment editor shows no text: " + Uia.Inventory(editor));
            }

            Keyboard.Front(editor);
            text.SetFocus();
            Keyboard.Send(new Keyboard.Stroke(false, letter));
            Keyboard.SendControl('s');
            Keyboard.SendEscape();

            var gone = Uia.WaitForOrNull(
                () => Window(_process, title => title.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) == null
                    ? name
                    : null,
                TimeSpan.FromSeconds(15)) != null;
            _diagnostics.AppendLine("the attachment editor " + (gone ? "closed" : "stayed open"));
            return gone;
        }

        /// <summary>Selects the first row of the entry list, and says which entry that was.</summary>
        /// <remarks>
        /// The row is looked for by more than one control type because how a list reports itself is
        /// the provider's business rather than KeePass's: the same list is a `DataItem` under one
        /// and a `ListItem` under another, and a driver that knew only one would be reporting that
        /// the database is empty.
        /// </remarks>
        public string SelectFirstEntry()
        {
            var row = Uia.WaitForOrNull(() => FirstEntryRow(), TimeSpan.FromSeconds(20));
            if (row == null)
            {
                throw new TimeoutException(
                    "No entry is listed, so there is nothing to open." + Environment.NewLine +
                    "  lists: " + Uia.Describe(_mainWindow, ControlType.List) + Environment.NewLine +
                    "  tables: " + Uia.Describe(_mainWindow, ControlType.Table) + Environment.NewLine +
                    "  data items: " + Uia.Describe(_mainWindow, ControlType.DataItem) + Environment.NewLine +
                    "  list items: " + Uia.Describe(_mainWindow, ControlType.ListItem));
            }

            object pattern;
            if (row.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern))
            {
                ((SelectionItemPattern)pattern).Select();
                System.Threading.Thread.Sleep(400);
            }

            var chosen = Uia.Name(row);
            _diagnostics.AppendLine("selected the entry " + chosen);
            return chosen;
        }

        private AutomationElement FirstEntryRow()
        {
            var types = new[] { ControlType.DataItem, ControlType.ListItem };
            foreach (var type in types)
            {
                var found = Uia.Descendant(_mainWindow, type, name => !string.IsNullOrEmpty(name));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private AutomationElement OpenFromMenu(string menuName, string itemPrefix, string windowTitlePart)
        {
            return OpenWith(windowTitlePart, KeysFor(menuName, itemPrefix));
        }

        /// <summary>
        /// Sends the keys that reach a menu item, one after the other, and waits for the window the
        /// item opens.
        /// </summary>
        /// <param name="then">
        /// What chooses the item once the keys have reached it, or null when the last key does.
        /// </param>
        private AutomationElement OpenWith(string windowTitlePart, Keyboard.Stroke[] keys, Action then = null)
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                Keyboard.Front(_mainWindow);
                _diagnostics.AppendLine("attempt " + attempt + ": KeePass in front");

                foreach (var key in keys)
                {
                    Keyboard.Send(key);
                }

                if (then != null)
                {
                    then();
                }

                var dialog = Uia.WaitForOrNull(
                    () => Window(_process, title =>
                        title.IndexOf(windowTitlePart, StringComparison.OrdinalIgnoreCase) >= 0),
                    TimeSpan.FromSeconds(15));

                if (dialog != null)
                {
                    return dialog;
                }

                _diagnostics.AppendLine("  no dialog. Windows: " + NativeWindows.Titles(_process));
                Keyboard.SendEscape();
            }

            throw new TimeoutException(
                "The " + windowTitlePart + " dialog never opened." + Environment.NewLine + _diagnostics);
        }

        /// <summary>
        /// The access keys that reach a menu item, one for each menu on the way down to it,
        /// discovered once per item and remembered.
        /// </summary>
        /// <remarks>
        /// **This is why a menu appears to open twice**, and it opens twice for a reason rather than
        /// by accident. A menu item's access key is only in the accessibility tree while its menu is
        /// open, so the menu has to be opened to be read; and reading the tree while a menu is open
        /// is what dismisses it, which `FINDINGS.md` records under "Driving KeePass through the
        /// desktop". So the menu is opened through the tree to learn the key, closed, and then
        /// opened again by keystroke with nothing watching, which is the only order that both
        /// discovers and works.
        ///
        /// **An item inside a submenu is read a level at a time**, File then Synchronize then the
        /// item, because the items of a submenu are only in the tree while it is open too. Each
        /// menu on the way down is opened through the tree before the level below it is looked
        /// for, and all of them are closed again, innermost first, before anything is sent.
        ///
        /// What was wasteful was doing it on every call, since the keys belong to the KeePass build
        /// rather than to the moment. Remembered here, an item costs its double open once per
        /// session and every later call opens the menu exactly once, which is also what somebody
        /// watching the desktop expects to see.
        /// </remarks>
        private Keyboard.Stroke[] KeysFor(params string[] path)
        {
            var remembered = string.Join("\0", path);

            Keyboard.Stroke[] keys;
            if (_menuKeys.TryGetValue(remembered, out keys))
            {
                return keys;
            }

            var menuName = path[0];
            var menu = Uia.WaitFor(
                "the " + menuName + " menu",
                () => Uia.Descendant(MenuRoot(), ControlType.MenuItem, name => Strip(name) == menuName));

            var found = new Keyboard.Stroke?[path.Length];
            found[0] = Keyboard.ParseAccessKey(AccessKeyOf(menu));
            Assert.That(found[0], Is.Not.Null, "The " + menuName + " menu reports no access key.");

            var opened = new List<AutomationElement>();
            var current = menu;
            for (var level = 1; level < path.Length; level++)
            {
                Uia.Expand(current);
                opened.Add(current);

                var itemPrefix = path[level];
                current = Uia.WaitFor(
                    "the " + itemPrefix + " menu item",
                    () => MenuItemStartingWith(itemPrefix));
                found[level] = Keyboard.ParseAccessKey(AccessKeyOf(current));
            }

            for (var level = opened.Count - 1; level >= 0; level--)
            {
                Uia.Collapse(opened[level]);
            }

            keys = new Keyboard.Stroke[path.Length];
            keys[0] = found[0].Value;
            for (var level = 1; level < path.Length; level++)
            {
                Assert.That(found[level], Is.Not.Null, "The " + path[level] + " item reports no access key.");
                keys[level] = found[level].Value;
            }

            _diagnostics.AppendLine("keys for " + string.Join(" / ", path) + ": " + string.Join(" then ", keys));
            _menuKeys[remembered] = keys;
            return keys;
        }

        /// <summary>
        /// Opens a menu of the main window a level at a time, as far as the last item named, and
        /// answers with where on the screen each name on the way is: the menu's own on the bar
        /// first, then each item.
        /// </summary>
        /// <remarks>
        /// **For a picture of the menu open, through the tree rather than by keystroke**, because
        /// the picture needs the items' rectangles and a menu opened by keystroke is dismissed by
        /// the first read of the tree, see <see cref="KeysFor"/>. Opened through the tree it can be
        /// read, which is how that method learns the keys. <see cref="CollapseMenu"/> puts it away
        /// again, and choosing the item is then the keystrokes' business, as everywhere else here.
        /// </remarks>
        public System.Drawing.Rectangle[] ExpandMenu(params string[] path)
        {
            var places = new System.Drawing.Rectangle[path.Length];
            var current = Uia.WaitFor(
                "the " + path[0] + " menu",
                () => Uia.Descendant(MenuRoot(), ControlType.MenuItem, name => Strip(name) == path[0]));
            places[0] = Bounds(current);

            for (var level = 1; level < path.Length; level++)
            {
                Uia.Expand(current);
                _expanded.Add(current);

                var itemPrefix = path[level];
                current = Uia.WaitFor(
                    "the " + itemPrefix + " menu item",
                    () => MenuItemStartingWith(itemPrefix));
                places[level] = Bounds(current);
            }

            return places;
        }

        /// <summary>Closes whatever <see cref="ExpandMenu"/> opened, innermost first.</summary>
        public void CollapseMenu()
        {
            for (var level = _expanded.Count - 1; level >= 0; level--)
            {
                Uia.Collapse(_expanded[level]);
            }

            _expanded.Clear();
            System.Threading.Thread.Sleep(300);
        }

        /// <summary>Where on the screen an element is, in whole pixels.</summary>
        public static System.Drawing.Rectangle Bounds(AutomationElement element)
        {
            var bounds = element.Current.BoundingRectangle;
            return new System.Drawing.Rectangle(
                (int)Math.Floor(bounds.X),
                (int)Math.Floor(bounds.Y),
                (int)Math.Ceiling(bounds.Width),
                (int)Math.Ceiling(bounds.Height));
        }

        /// <summary>Brings the KPG tab to the front, which is what puts its contents in the tree.</summary>
        public AutomationElement SelectGateTab(AutomationElement dialog)
        {
            return SelectTab(dialog, GateTab.Text);
        }

        /// <summary>
        /// Brings one of the KPG tab's own pages to the front, which is what an operator does
        /// before touching anything on it. A control on a page behind another is not there as far
        /// as UI automation is concerned.
        /// </summary>
        public AutomationElement SelectPage(AutomationElement dialog, string text)
        {
            return SelectTab(dialog, text);
        }

        private static AutomationElement SelectTab(AutomationElement dialog, string text)
        {
            var tab = Uia.WaitForOrNull(
                () => Uia.Descendant(dialog, ControlType.TabItem, name => name == text),
                TimeSpan.FromSeconds(10));

            if (tab == null)
            {
                return null;
            }

            object pattern;
            if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern))
            {
                ((SelectionItemPattern)pattern).Select();
                System.Threading.Thread.Sleep(500);
            }

            return tab;
        }

        public string TextStartingWith(AutomationElement dialog, string prefix)
        {
            var element = Uia.WaitForOrNull(
                () => Uia.Descendant(dialog, ControlType.Text, name => name.StartsWith(prefix, StringComparison.Ordinal)),
                TimeSpan.FromSeconds(5));

            return element == null ? null : Uia.Name(element);
        }

        /// <summary>
        /// What the tab shows beside a name, for the facts it lays out as a table.
        /// </summary>
        /// <remarks>
        /// Found by matching the value rather than by walking from the name, because the
        /// accessibility tree gives no relation between two labels that happen to share a row. The
        /// shape is what identifies it, which is enough here: nothing else on this tab looks like a
        /// fingerprint or like a date.
        /// </remarks>
        public string TextMatching(AutomationElement dialog, string pattern)
        {
            var expression = new System.Text.RegularExpressions.Regex(pattern);

            var element = Uia.WaitForOrNull(
                () => Uia.Descendant(dialog, ControlType.Text, name => expression.IsMatch(name)),
                TimeSpan.FromSeconds(5));

            return element == null ? null : Uia.Name(element);
        }

        /// <summary>
        /// The contents of a text box, found by the name the plugin gives it. A label reports its
        /// text as its name and a box does not, so this reads the value pattern instead.
        /// </summary>
        public string ValueOf(AutomationElement dialog, string controlName)
        {
            // By identifier rather than by name. A box reports its `AccessibleName` as its name, and
            // that is a phrase for somebody listening rather than a handle for a test; the
            // identifier is `Control.Name`, which is ours and does not change when the wording does.
            var box = Uia.WaitForOrNull(
                () => Uia.ById(dialog, ControlType.Edit, controlName),
                TimeSpan.FromSeconds(10));

            if (box == null)
            {
                _diagnostics.AppendLine("no box with the identifier '" + controlName + "'. Boxes: " +
                                        Uia.Describe(dialog, ControlType.Edit));
                return null;
            }

            object pattern;
            return box.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)
                ? ((ValuePattern)pattern).Current.Value
                : null;
        }

        /// <summary>
        /// A window of this KeePass whose title says what it is, or null if none appears in time.
        /// The pairing dialog arrives on its own while a connection thread waits for it.
        /// </summary>
        public AutomationElement WaitForWindow(string titlePart, TimeSpan timeout)
        {
            return Uia.WaitForOrNull(
                () => Window(_process, title => title.IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) >= 0),
                timeout);
        }

        /// <summary>
        /// A window of this KeePass by the identifier its form carries, or null if none appears in
        /// time. The authority chooser arrives on its own, posted after whatever raised it.
        /// </summary>
        /// <remarks>
        /// By identifier rather than by title, because a title is a sentence for the operator: the
        /// chooser's names the product, and so does the main window's.
        /// </remarks>
        public AutomationElement WaitForWindowById(string automationId, TimeSpan timeout)
        {
            return Uia.WaitForOrNull(() => WindowById(_process, automationId), timeout);
        }

        /// <summary>Whether the window with this identifier has gone within the time given.</summary>
        public bool WaitForWindowToClose(string automationId, TimeSpan timeout)
        {
            return Uia.WaitForOrNull(
                () => WindowById(_process, automationId) == null ? automationId : null,
                timeout) != null;
        }

        /// <summary>
        /// Selects an authority in the chooser by the short fingerprint its row shows, as a click on
        /// the row does, and answers with the full fingerprint the dialog then describes.
        /// </summary>
        /// <remarks>
        /// **The list is found by its identifier alone**, because what it reports itself as is the
        /// provider's business: a `ListView` in details view is a `DataGrid`, with `Selection`,
        /// `Grid` and `Table` patterns, and looked for as a `List` it was not found at all. That was
        /// measured on this dialog, shown off screen and read by a .NET Framework client, after the
        /// first live run stopped here.
        ///
        /// The row is looked for as more than one control type for the same reason: under that
        /// provider a row is a `DataItem` named by its first column, and under another it is a
        /// `ListItem`. What comes back is read off the box below the list rather than trusted from
        /// the selection, because that box is what an operator reads before pressing Keep, and Keep
        /// keeps what it describes.
        /// </remarks>
        public string SelectAuthority(AutomationElement chooser, string shortFingerprint)
        {
            var list = Uia.WaitForOrNull(
                () => Uia.ById(chooser, GateTab.ChooserAuthorityListName),
                TimeSpan.FromSeconds(10));
            if (list == null)
            {
                throw new TimeoutException(
                    "The chooser shows no list of authorities. What it shows: " + Uia.Inventory(chooser));
            }

            AutomationElement row = null;
            foreach (var type in new[] { ControlType.DataItem, ControlType.ListItem })
            {
                row = Uia.Descendant(list, type, name => name == shortFingerprint);
                if (row != null)
                {
                    break;
                }
            }

            if (row == null)
            {
                throw new InvalidOperationException(
                    "The chooser lists no authority " + shortFingerprint + ". What the list holds: " +
                    Uia.Inventory(list));
            }

            object pattern;
            if (row.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern))
            {
                ((SelectionItemPattern)pattern).Select();
                System.Threading.Thread.Sleep(400);
            }

            _diagnostics.AppendLine("selected the authority " + shortFingerprint);
            return ValueOf(chooser, GateTab.ChooserFingerprintBoxName);
        }

        /// <summary>
        /// Selects a store in the store chooser by the first characters of its key's name, its
        /// row's first column, and answers with what the box below the list then shows, the whole
        /// name of the key and of the authority it serves, as <see cref="SelectAuthority"/> does.
        /// </summary>
        public string SelectStore(AutomationElement chooser, string shortName)
        {
            var list = Uia.WaitForOrNull(
                () => Uia.ById(chooser, GateTab.StoreChooserListName),
                TimeSpan.FromSeconds(10));
            if (list == null)
            {
                throw new TimeoutException(
                    "The store chooser shows no list of stores. What it shows: " + Uia.Inventory(chooser));
            }

            AutomationElement row = null;
            foreach (var type in new[] { ControlType.DataItem, ControlType.ListItem })
            {
                row = Uia.Descendant(list, type, name => name == shortName);
                if (row != null)
                {
                    break;
                }
            }

            if (row == null)
            {
                throw new InvalidOperationException(
                    "The store chooser lists no store " + shortName + ". What the list holds: " + Uia.Inventory(list));
            }

            object pattern;
            if (row.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern))
            {
                ((SelectionItemPattern)pattern).Select();
                System.Threading.Thread.Sleep(400);
            }

            _diagnostics.AppendLine("selected the store " + shortName);
            return TextOf(chooser, GateTab.StoreChooserKeyBoxName);
        }

        /// <summary>
        /// The text of a box found by its identifier, whatever control type UI automation reports
        /// for it: a multiline box can report no value pattern, and then its text pattern is read.
        /// </summary>
        private string TextOf(AutomationElement dialog, string controlName)
        {
            var box = Uia.WaitForOrNull(() => Uia.ById(dialog, controlName), TimeSpan.FromSeconds(10));
            if (box == null)
            {
                _diagnostics.AppendLine("no box with the identifier '" + controlName + "'. What it shows: " +
                                        Uia.Inventory(dialog));
                return null;
            }

            object pattern;
            if (box.TryGetCurrentPattern(ValuePattern.Pattern, out pattern))
            {
                return ((ValuePattern)pattern).Current.Value;
            }

            if (box.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
            {
                return ((TextPattern)pattern).DocumentRange.GetText(-1);
            }

            _diagnostics.AppendLine("the box '" + controlName + "' offers neither a value nor a text pattern, as " +
                                    box.Current.ControlType.ProgrammaticName);
            return null;
        }

        /// <summary>
        /// Presses a button by its control name, or by its caption where the button is not the
        /// plugin's own. Safe through the accessibility tree because these buttons open no modal
        /// dialog of their own. Waited for until it is enabled, since Approve on an approval dialog
        /// takes no press for its first second and has another caption for as long.
        /// </summary>
        public bool PressButton(AutomationElement dialog, string wanted)
        {
            var button = Uia.WaitForOrNull(
                () =>
                {
                    var found = Uia.ById(dialog, ControlType.Button, wanted)
                                ?? Uia.Descendant(dialog, ControlType.Button, name => Strip(name) == wanted);
                    return found != null && found.Current.IsEnabled ? found : null;
                },
                TimeSpan.FromSeconds(10));

            if (button == null)
            {
                _diagnostics.AppendLine("no enabled button called '" + wanted + "'. Buttons: " +
                                        Uia.Describe(dialog, ControlType.Button));
                return false;
            }

            object pattern;
            if (!button.TryGetCurrentPattern(InvokePattern.Pattern, out pattern))
            {
                return false;
            }

            ((InvokePattern)pattern).Invoke();
            System.Threading.Thread.Sleep(1000);
            return true;
        }

        /// <summary>
        /// Opens the renewal dialog's Refuse menu as an operator with a mouse does, by a press on
        /// the button's arrow, and answers with the menu once it is on screen, or null when none
        /// comes.
        /// </summary>
        /// <remarks>
        /// With the pointer rather than through the accessibility tree, because the arrow is not a
        /// control of its own: it is part of the button, and what a press on it does is a decision
        /// the button makes about where the press landed.
        ///
        /// **The dialog is brought to the front first**, by every caller alike. A press on a window
        /// that is not active activates it on the way in, and a menu that opens during that change
        /// of focus is closed by it as the focus arrives: the documentation's run pressed the arrow
        /// of a dialog standing in front of its backdrop but not active, and no menu was there to
        /// photograph.
        /// </remarks>
        public AutomationElement OpenRefuseMenu(AutomationElement dialog)
        {
            var refuse = Uia.ById(dialog, ControlType.Button, GateTab.RefuseButtonName);
            if (refuse == null)
            {
                _diagnostics.AppendLine("no Refuse button. What the dialog shows: " + Uia.Inventory(dialog));
                return null;
            }

            Keyboard.Front(dialog);
            var button = refuse.Current.BoundingRectangle;
            Mouse.Click((int)button.Right - ArrowInset, (int)(button.Top + (button.Height / 2)));

            var menu = WaitForWindowById(GateTab.RefuseMenuName, TimeSpan.FromSeconds(10));
            if (menu == null)
            {
                _diagnostics.AppendLine("a press on the arrow of Refuse opened no menu");
                _diagnostics.AppendLine("pressed at " + ((int)button.Right - ArrowInset) + "," +
                                        (int)(button.Top + (button.Height / 2)) + " on a button at " + button);
                foreach (var window in NativeWindows.VisibleUntitledToo(_process))
                {
                    try
                    {
                        var element = AutomationElement.FromHandle(window.Handle);
                        _diagnostics.AppendLine("  window '" + Uia.Identifier(element) + "' " +
                                                element.Current.ClassName + " " +
                                                element.Current.ControlType.ProgrammaticName + " '" +
                                                element.Current.Name + "' at " + element.Current.BoundingRectangle);
                    }
                    catch (ElementNotAvailableException)
                    {
                        // Closed between being listed and being described. The listing only
                        // explains the missing menu, and a window that has gone explains nothing.
                    }
                }
            }

            return menu;
        }

        /// <summary>
        /// Opens the menu of the first row on the clients page naming this client, and answers
        /// with the menu once it is on screen, or null when none comes.
        /// </summary>
        /// <remarks>
        /// **By the keyboard, the row is pressed first and Shift and F10 then asks for the menu**,
        /// because the keys go to whatever has the focus, and a page just brought forward leaves it
        /// on the tab strip. **By the pointer, the right button on the row's name**, which selects
        /// the row as it opens the menu. Either way the dialog comes to the front first, for the
        /// reason <see cref="OpenRefuseMenu"/> gives.
        /// </remarks>
        public AutomationElement OpenClientMenu(AutomationElement dialog, string client, bool fromTheKeyboard)
        {
            var cell = ClientCell(dialog, client);
            if (cell == null)
            {
                _diagnostics.AppendLine("no row names " + client + ". What the dialog shows: " + Uia.Inventory(dialog));
                return null;
            }

            Keyboard.Front(dialog);
            if (fromTheKeyboard)
            {
                Mouse.Click(cell);
                Keyboard.SendShiftF10();
            }
            else
            {
                Mouse.RightClick(cell);
            }

            var menu = WaitForWindowById(ClientList.MenuName, TimeSpan.FromSeconds(10));
            if (menu == null)
            {
                _diagnostics.AppendLine((fromTheKeyboard ? "Shift and F10" : "the right button") +
                                        " on the row of " + client + " opened no menu");
            }

            return menu;
        }

        /// <summary>
        /// Presses the X on the first row of the clients page naming this client, with the
        /// pointer, and answers whether there was an X to press.
        /// </summary>
        /// <remarks>
        /// Found among the cells of the row naming the client, by the name the list gives every
        /// cell of the X's column, its heading followed by the row, and held to a cell that holds
        /// an X: a button, or a cell whose value is the X. A row without an X has a text cell of
        /// the same name there, which is no X to press.
        /// </remarks>
        public bool PressClientMark(AutomationElement dialog, string client)
        {
            var cell = ClientCell(dialog, client);
            if (cell == null)
            {
                _diagnostics.AppendLine("no row names " + client + ". What the dialog shows: " + Uia.Inventory(dialog));
                return false;
            }

            var row = TreeWalker.RawViewWalker.GetParent(cell);
            AutomationElement mark = null;
            foreach (AutomationElement element in row.FindAll(TreeScope.Children, Condition.TrueCondition))
            {
                object pattern;
                var value = element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern) ? ((ValuePattern)pattern).Current.Value : null;
                if (element.Current.Name.StartsWith(ClientList.RevokeHeading + " ", StringComparison.Ordinal)
                    && (element.Current.ControlType == ControlType.Button || value == ClientList.RevokeMark))
                {
                    mark = element;
                }
            }

            if (mark == null)
            {
                _diagnostics.AppendLine("the row of " + client + " has no X. What the row holds: " + Uia.Inventory(row));
                return false;
            }

            Keyboard.Front(dialog);
            Mouse.Click(mark);
            return true;
        }

        /// <summary>
        /// The first cell on the clients page whose value is this text, which is the first row of
        /// a client listed by that name, or null when there is none.
        /// </summary>
        public static AutomationElement ClientCell(AutomationElement dialog, string text)
        {
            var grid = Uia.ById(dialog, ClientList.ListName);
            if (grid == null)
            {
                return null;
            }

            foreach (AutomationElement element in grid.FindAll(TreeScope.Descendants, Condition.TrueCondition))
            {
                object pattern;
                if (element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)
                    && string.Equals(((ValuePattern)pattern).Current.Value, text, StringComparison.Ordinal))
                {
                    return element;
                }
            }

            return null;
        }

        /// <summary>
        /// How far in from the Refuse button's right edge a press lands to reach its arrow.
        /// </summary>
        /// <remarks>
        /// Inside the arrow's part, which is as wide as a line of the dialog's text is tall and
        /// more at any scaling, and clear of the frame the theme draws around the button. In
        /// physical pixels, which is what the button's bounding rectangle is in and what
        /// `Mouse.Click` presses at; a press made in the host's logical pixels landed elsewhere at
        /// any scaling but a hundred percent.
        /// </remarks>
        private const int ArrowInset = 6;

        /// <summary>
        /// Escape rather than OK. KeePass writes back a snapshot of custom data on the group
        /// dialog's OK, and while the settings dialog carries no such snapshot, a test that closes
        /// dialogs with Cancel can never be the reason something was lost.
        /// </summary>
        /// <remarks>
        /// Waits for the dialog to go before answering, rather than for a time. On a loaded machine
        /// a dialog took longer than a fixed wait to close, and what came next met it still open: a
        /// keystroke meant for the main window reached nothing, and a close of KeePass was never
        /// delivered, since KeePass's main window takes no close while a dialog over it is modal.
        /// </remarks>
        public void CloseDialog(AutomationElement dialog)
        {
            var window = HandleOf(dialog);
            Keyboard.Front(dialog);
            Keyboard.SendEscape();
            WaitUntilGone(window);
            System.Threading.Thread.Sleep(500);
        }

        /// <summary>
        /// Closes a dialog with its OK, which is what commits anything the tab was holding.
        /// </summary>
        /// <remarks>
        /// The difference between this and <see cref="CloseDialog"/> is the whole of what the
        /// KPG tab now means by a change: Escape is Cancel, and Cancel throws it away. Waits for the
        /// dialog to go, as that does and for its reason.
        /// </remarks>
        public bool AcceptDialog(AutomationElement dialog)
        {
            var window = HandleOf(dialog);
            Keyboard.BringToFront(dialog);

            var pressed = PressButton(dialog, "OK");
            if (pressed)
            {
                WaitUntilGone(window);
            }

            System.Threading.Thread.Sleep(900);
            return pressed;
        }

        /// <summary>Saves the database with the shortcut KeePass gives it.</summary>
        public void Save()
        {
            Keyboard.Front(_mainWindow);
            Keyboard.SendControl('s');
            System.Threading.Thread.Sleep(1500);
        }

        /// <summary>Locks the workspace with the shortcut KeePass gives it, as an operator does.</summary>
        public void LockWorkspace()
        {
            Keyboard.Front(_mainWindow);
            Keyboard.SendControl('l');
            System.Threading.Thread.Sleep(1000);
        }

        /// <summary>
        /// Closes KeePass and waits for it to go. True when it exited by itself and cleanly, with
        /// the exit code zero KeePass ends with when nothing went wrong.
        /// </summary>
        /// <remarks>
        /// **The close is asked for again until it is delivered.** `CloseMainWindow` posts nothing,
        /// and answers false, while the main window is disabled, which it is for as long as a modal
        /// dialog is open over it; a dialog that was still closing when this was called left a
        /// KeePass that was never asked to exit, and that then failed to exit in time.
        ///
        /// **And the exit code is read.** A KeePass ended by something thrown on a thread of its
        /// own, a shutting down plugin's among them, exits within the time as well, and only its
        /// code tells the two apart. Which of them it was goes into <see cref="Diagnostics"/>, and
        /// into <see cref="ShutDownReport"/> with when the close was delivered and, for a KeePass
        /// still running, what it shows, so that a fixture can put it in its failure.
        /// </remarks>
        public bool ShutDown()
        {
            var asked = Stopwatch.StartNew();
            var deadline = DateTime.UtcNow + ShutdownTimeout;
            var attempts = 0;
            var delivered = false;
            while (!_process.HasExited && DateTime.UtcNow < deadline)
            {
                attempts++;
                if (_process.CloseMainWindow())
                {
                    delivered = true;
                    break;
                }

                System.Threading.Thread.Sleep(250);
            }

            var close = delivered
                ? "the close was delivered " + Seconds(asked.Elapsed) + " after it was asked for, at attempt " +
                  attempts
                : _process.HasExited
                    ? "it exited before the close was delivered, after " + attempts + " attempts"
                    : "the close was never delivered, in " + attempts + " attempts";
            var left = deadline - DateTime.UtcNow;
            if (!_process.WaitForExit(left > TimeSpan.Zero ? (int)left.TotalMilliseconds : 0))
            {
                ShutDownReport = "KeePass had not exited " + ShutdownTimeout.TotalSeconds +
                                 " s after it was asked to close; " + close + "; " + Showing();
                _diagnostics.AppendLine(ShutDownReport);
                return false;
            }

            var exited = "KeePass exited within " + Seconds(asked.Elapsed) + " of being asked to close";
            if (_process.ExitCode != 0)
            {
                ShutDownReport = exited + ", with code " + _process.ExitCode + "; " + close;
                _diagnostics.AppendLine(ShutDownReport);
                return false;
            }

            ShutDownReport = exited + "; " + close;
            return true;
        }

        /// <summary>
        /// What the last <see cref="ShutDown"/> came to: when the close was delivered, when KeePass
        /// exited and with what code, or what a KeePass that had not exited was showing.
        /// </summary>
        public string ShutDownReport { get; private set; } = "KeePass was never asked to close";

        /// <summary>A span in seconds, to a tenth.</summary>
        private static string Seconds(TimeSpan span)
        {
            return span.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
        }

        /// <summary>
        /// Whether KeePass answers, and the windows it shows, for a KeePass still running.
        /// </summary>
        private string Showing()
        {
            try
            {
                return "it is " + (_process.Responding ? "answering" : "not answering") + " and showing " +
                       NativeWindows.Titles(_process);
            }
            catch (Exception error) when (
                error is InvalidOperationException || error is System.ComponentModel.Win32Exception)
            {
                // Gone as it was looked at, which answers both.
                return "it exited as it was being looked at";
            }
        }

        /// <summary>How long a dialog is given to close once it has been told to.</summary>
        private static readonly TimeSpan DialogCloseTimeout = TimeSpan.FromSeconds(15);

        /// <summary>The window behind an element, or none for an element that has gone.</summary>
        private static IntPtr HandleOf(AutomationElement window)
        {
            try
            {
                return new IntPtr(window.Current.NativeWindowHandle);
            }
            catch (ElementNotAvailableException)
            {
                return IntPtr.Zero;
            }
        }

        /// <summary>
        /// Waits for a window to leave the screen, closed or hidden, for as long as a dialog is
        /// given to close, and answers whether it did.
        /// </summary>
        private static bool WaitUntilGone(IntPtr window)
        {
            var deadline = DateTime.UtcNow + DialogCloseTimeout;
            while (window != IntPtr.Zero && TestNativeMethods.IsWindowVisible(window))
            {
                if (DateTime.UtcNow >= deadline)
                {
                    return false;
                }

                System.Threading.Thread.Sleep(100);
            }

            return true;
        }

        public int ExitCode
        {
            get { return _process.HasExited ? _process.ExitCode : int.MinValue; }
        }

        private static AutomationElement Window(Process process, Func<string, bool> titleMatches)
        {
            var window = NativeWindows.Find(process, titleMatches);
            if (window == null)
            {
                return null;
            }

            try
            {
                return AutomationElement.FromHandle(window.Handle);
            }
            catch (ElementNotAvailableException)
            {
                return null;
            }
        }

        private static AutomationElement WindowById(Process process, string automationId)
        {
            foreach (var window in NativeWindows.VisibleUntitledToo(process))
            {
                AutomationElement element;
                try
                {
                    element = AutomationElement.FromHandle(window.Handle);
                }
                catch (ElementNotAvailableException)
                {
                    continue;
                }

                if (string.Equals(Uia.Identifier(element), automationId, StringComparison.Ordinal))
                {
                    return element;
                }
            }

            return null;
        }

        /// <summary>
        /// Where the main window's menus are looked for: its menu bar, or the whole window when no
        /// menu bar is a child of it.
        /// </summary>
        /// <remarks>
        /// Not the whole window when it can be helped, because the window holds the entry list, and
        /// a search walks every element of it: with twenty thousand entries listed, finding a menu
        /// took minutes.
        /// </remarks>
        private AutomationElement MenuRoot()
        {
            return _mainWindow.FindFirst(
                       TreeScope.Children,
                       new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuBar))
                   ?? _mainWindow;
        }

        private AutomationElement MenuItemStartingWith(string prefix)
        {
            var underMainWindow = Uia.Descendant(MenuRoot(), ControlType.MenuItem,
                name => Strip(name).StartsWith(prefix, StringComparison.Ordinal));
            if (underMainWindow != null)
            {
                return underMainWindow;
            }

            var main = new IntPtr(_mainWindow.Current.NativeWindowHandle);
            foreach (var window in NativeWindows.Visible(_process))
            {
                if (window.Handle == main)
                {
                    // Its menus were searched above, and the rest of it is the entry list.
                    continue;
                }

                AutomationElement element;
                try
                {
                    element = AutomationElement.FromHandle(window.Handle);
                }
                catch (ElementNotAvailableException)
                {
                    continue;
                }

                var item = Uia.Descendant(element, ControlType.MenuItem,
                    name => Strip(name).StartsWith(prefix, StringComparison.Ordinal));
                if (item != null)
                {
                    return item;
                }
            }

            return null;
        }

        private static string AccessKeyOf(AutomationElement element)
        {
            try
            {
                return element.Current.AccessKey;
            }
            catch (ElementNotAvailableException)
            {
                return null;
            }
        }

        private static string Strip(string menuText)
        {
            return (menuText ?? string.Empty).Replace("&", string.Empty).Trim();
        }
    }
}
