using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The guard over KeePass's main window, `STORE.md` §635: the commands, the keys and the drop
    /// that would change a node of the store, over a window laid out under KeePass's own names.
    /// </summary>
    /// <remarks>
    /// **A stand-in laid out under KeePass's names**, since KeePass's main window needs a running
    /// KeePass: what the guard finds and what it does to it. That the names are KeePass's is
    /// `KeePassContractTests`', and that KeePass sets every command again before the guard runs,
    /// and the guard's state is what the operator meets, is the measurement's and the end to end
    /// tier's, `LiveStoreGuardTests`.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class StoreGuardWindowTests
    {
        private TemporaryDatabase _database;
        private PwGroup _plugin;
        private PwGroup _passwords;
        private PwEntry _record;
        private PwEntry _account;
        private StandIn _window;
        private Lines _log;
        private StoreGuard _guard;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            StoreSeeds.Authority(new KdbxStore(_database.Database, GateVersion.Current, null));
            _plugin = _database.RootGroup.Groups.Single(StoreNodes.Holds);
            _record = _plugin.Entries.First();
            _passwords = new PwGroup(true, true, "Passwords", PwIcon.Folder);
            _database.RootGroup.AddGroup(_passwords, true);
            _account = new PwEntry(true, true);
            _account.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented account"));
            _passwords.AddEntry(_account, true);
            _window = new StandIn(_database.Database);
            _log = new Lines();
            _guard = new StoreGuard(_window, new NoWindows(), text => { }, null, _log);
        }

        [TearDown]
        public void TearDown()
        {
            _guard.Dispose();
            _window.Dispose();
            _database.Dispose();
        }

        [Test]
        public void An_entry_of_the_store_selected_disables_what_changes_the_selection_and_leaves_the_rest()
        {
            _guard.Switch(true);
            _window.Select(_passwords, _record);

            _window.Update();

            Assert.That(Disabled(), Is.EquivalentTo(GuardedCommands.OfEntries));
            Assert.That(_window.Item("m_menuEntryEdit").Enabled, Is.True, "the entry dialog is the guard's to judge at its save");
        }

        [Test]
        public void A_user_s_entry_selected_beside_an_entry_of_the_store_is_held_with_it()
        {
            // `measured-window-guard` 4, recorded in `STORE.md` §635.
            _guard.Switch(true);
            _window.Select(_passwords, _account, _record);

            _window.Update();

            Assert.That(Disabled(), Is.EquivalentTo(GuardedCommands.OfEntries));
        }

        [Test]
        public void The_plugin_s_group_selected_disables_what_changes_it_or_puts_anything_into_it()
        {
            _guard.Switch(true);
            _window.Select(_plugin);

            _window.Update();

            Assert.That(Disabled(), Is.EquivalentTo(GuardedCommands.OfGroup));
            Assert.That(_window.Item("m_menuGroupEdit").Enabled, Is.True, "the group dialog is not guarded, decision 22");
        }

        [Test]
        public void A_user_s_entry_in_a_user_s_group_disables_nothing()
        {
            _guard.Switch(true);
            _window.Select(_passwords, _account);

            _window.Update();
            _window.Open(GuardedCommands.GroupMenu);

            Assert.That(Disabled(), Is.Empty);
        }

        [Test]
        public void Empty_Recycle_Bin_is_disabled_at_the_opening_of_a_menu_offering_it_while_the_bin_holds_an_entry_of_the_store()
        {
            var bin = new PwGroup(true, true, "Recycle Bin", PwIcon.TrashBin);
            _database.RootGroup.AddGroup(bin, true);
            _database.Database.RecycleBinEnabled = true;
            _database.Database.RecycleBinUuid = bin.Uuid;
            _plugin.Entries.Remove(_record);
            bin.AddEntry(_record, true);
            _guard.Switch(true);
            _window.Select(_passwords, _account);

            _window.Update();
            Assert.That(Disabled(), Is.Empty, "the bin is scanned only where Empty Recycle Bin can be reached");

            _window.Open(GuardedCommands.GroupMenu);
            Assert.That(Disabled(), Is.EquivalentTo(GuardedCommands.OfBin));

            _window.Reset();
            _window.OpenTreeContext();
            Assert.That(Disabled(), Is.EquivalentTo(GuardedCommands.OfBin));

            bin.Entries.Remove(_record);
            _passwords.AddEntry(_record, true);
            _window.Reset();
            _window.Open(GuardedCommands.GroupMenu);
            Assert.That(Disabled(), Is.Empty, "a bin of a user's entries is emptied as KeePass lets it");
        }

        [Test]
        public void The_keys_that_bypass_the_menus_are_swallowed_while_what_they_act_on_holds_a_node_of_the_store()
        {
            _guard.Switch(true);

            _window.Select(_passwords, _record);
            Assert.That(Key(_window.List, Keys.Delete), Is.True, "Delete on an entry of the store");
            Assert.That(Key(_window.Tree, Keys.Delete), Is.False, "Delete on the tree acts on a user's group");
            Assert.That(Key(_window.List, Keys.Insert), Is.False, "Add Entry opens the dialog whose save is canceled");
            Assert.That(Key(_window.List, Keys.F2), Is.False);

            _window.Select(_passwords, _account);
            Assert.That(Key(_window.List, Keys.Delete), Is.False, "Delete on a user's entry");

            _window.Select(_plugin);
            Assert.That(Key(_window.Tree, Keys.Delete), Is.True, "Delete on the plugin's group");
            Assert.That(Key(_window.Tree, Keys.Insert), Is.True, "Add Group into the plugin's group");
            Assert.That(Key(_window.List, Keys.A), Is.False);
        }

        [Test]
        public void A_drop_is_refused_where_the_selection_holds_a_node_of_the_store()
        {
            _guard.Switch(true);

            _window.Select(_passwords, _record);
            Assert.That(Drop(), Is.EqualTo(DragDropEffects.None));

            _window.Select(_passwords, _account);
            Assert.That(Drop(), Is.EqualTo(DragDropEffects.Move), "a user's entry dropped on no group of the store");
        }

        [Test]
        public void Switched_on_and_off_the_guard_has_KeePass_set_its_commands_again_and_off_touches_nothing()
        {
            _guard.Switch(true);
            Assert.That(_window.Refreshed, Is.EqualTo(1), "switched on, the guard takes effect at once");

            _guard.Switch(false);
            Assert.That(_window.Refreshed, Is.EqualTo(2), "switched off, KeePass enables what the guard disabled");
            Assert.That(_window.Followers, Is.Zero);

            _window.Select(_plugin);
            _window.Update();
            _window.Open(GuardedCommands.GroupMenu);
            _window.OpenTreeContext();
            Assert.That(Disabled(), Is.Empty);
            Assert.That(Drop(), Is.EqualTo(DragDropEffects.Move));
        }

        [Test]
        public void A_name_KeePass_lacks_is_logged_once_by_name_and_the_rest_still_guards()
        {
            _window.Remove("m_menuGroupDelete");
            _guard.Switch(true);
            _window.Select(_plugin);

            _window.Update();
            _window.Update();

            Assert.That(_log.Warnings.Where(line => line.Contains("m_menuGroupDelete")).ToList(), Has.Count.EqualTo(1));
            Assert.That(Disabled(), Is.EquivalentTo(GuardedCommands.OfGroup.Where(name => name != "m_menuGroupDelete")));
        }

        [Test]
        public void The_Alt_moves_and_the_paste_shortcuts_are_judged_with_the_modifiers_held()
        {
            // `Control.ModifierKeys` reads the thread's key state, which the test holds.
            _guard.Switch(true);

            _window.Select(_passwords, _record);
            Assert.That(Held(Keys.Alt, () => Key(_window.List, Keys.Down)), Is.True, "Alt+Down on an entry of the store");
            Assert.That(Held(Keys.Alt, () => Key(_window.List, Keys.Home)), Is.True, "Alt+Home");
            Assert.That(Key(_window.List, Keys.Down), Is.False, "Down alone moves the selection, not the entry");
            Assert.That(Held(Keys.Control | Keys.Shift, () => Key(_window.List, Keys.V)), Is.False, "a paste into a user's group");

            _window.Select(_plugin);
            Assert.That(Held(Keys.Control | Keys.Shift, () => Key(_window.List, Keys.V)), Is.True, "Ctrl+Shift+V into the plugin's group");
            Assert.That(Held(Keys.Control, () => Key(_window.Tree, Keys.V)), Is.True, "Ctrl+V on the tree");
            Assert.That(Held(Keys.Shift, () => Key(_window.List, Keys.Insert)), Is.True, "Shift+Insert");
            Assert.That(Held(Keys.Control | Keys.Shift, () => Key(_window.List, Keys.Insert)), Is.False, "only Shift+Insert pastes");
            Assert.That(Held(Keys.Alt, () => Key(_window.Tree, Keys.Up)), Is.True, "Alt+Up on the plugin's group");
            Assert.That(Held(Keys.Shift, () => Key(_window.Tree, Keys.Delete)), Is.True, "Shift+Delete on the plugin's group");
        }

        /// <summary>Runs <paramref name="work"/> with these modifiers held in the thread's key state.</summary>
        private static bool Held(Keys modifiers, Func<bool> work)
        {
            var before = new byte[256];
            Assert.That(TestNativeMethods.GetKeyboardState(before), Is.True);
            var held = (byte[])before.Clone();
            held[0x10] = (modifiers & Keys.Shift) != 0 ? (byte)0x80 : (byte)0;
            held[0x11] = (modifiers & Keys.Control) != 0 ? (byte)0x80 : (byte)0;
            held[0x12] = (modifiers & Keys.Alt) != 0 ? (byte)0x80 : (byte)0;
            Assert.That(TestNativeMethods.SetKeyboardState(held), Is.True);
            try
            {
                Assert.That(Control.ModifierKeys, Is.EqualTo(modifiers), "the modifiers were not held");
                return work();
            }
            finally
            {
                TestNativeMethods.SetKeyboardState(before);
            }
        }

        private IEnumerable<string> Disabled()
        {
            return _window.Items.Where(item => !item.Enabled).Select(item => item.Name);
        }

        /// <summary>Whether the guard swallows this key on this control, as KeePass's message loop asks it.</summary>
        private bool Key(Control control, Keys key)
        {
            var filter = (IMessageFilter)typeof(StoreGuard).GetField("_keys", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_guard);
            var message = Message.Create(control.Handle, 0x0100, (IntPtr)(int)key, IntPtr.Zero);
            return filter.PreFilterMessage(ref message);
        }

        /// <summary>A drag of entries over the tree, away from any group, as WinForms raises it after KeePass's own handler.</summary>
        private DragDropEffects Drop()
        {
            return Drop(new DataObject("an invented title"), new System.Drawing.Point(-1000, -1000));
        }

        /// <summary>A drag over the tree carrying this, at this point of the screen.</summary>
        private DragDropEffects Drop(IDataObject data, System.Drawing.Point at)
        {
            var over = new DragEventArgs(data, 0, at.X, at.Y, DragDropEffects.Move, DragDropEffects.Move);
            Raise(_window.Tree, "OnDragOver", over);
            return over.Effect;
        }

        [Test]
        public void An_entry_dragged_over_the_plugin_s_group_on_its_way_is_refused_there_and_let_onto_an_ordinary_group()
        {
            // KeePass's own `DragOver`, which runs first, selects the group under the pointer, so
            // the selected group is where the drag is and tells nothing of what it carries.
            var shop = new PwGroup(true, true, "Shop", PwIcon.Folder);
            _database.RootGroup.AddGroup(shop, true);
            var onPlugin = _window.Node(_plugin);
            var onShop = _window.Node(shop);
            _guard.Switch(true);

            _window.Select(_plugin, _account);
            Assert.That(Drop(new DataObject("an invented title"), onPlugin), Is.EqualTo(DragDropEffects.None), "onto the plugin's group");

            _window.Select(shop, _account);
            Assert.That(Drop(new DataObject("an invented title"), onShop), Is.EqualTo(DragDropEffects.Move),
                "an ordinary entry onto an ordinary group, after passing over the plugin's group");
        }

        [Test]
        public void The_plugin_s_group_dragged_onto_an_ordinary_group_is_refused_by_what_the_drag_carries()
        {
            // `MainForm.OnGroupsItemDrag` hands the group to `DoDragDrop`, and KeePass's own
            // `DragOver` has the ordinary group under the pointer selected by then.
            var shop = new PwGroup(true, true, "Shop", PwIcon.Folder);
            _database.RootGroup.AddGroup(shop, true);
            var onShop = _window.Node(shop);
            _guard.Switch(true);

            _window.Select(shop);
            Assert.That(Drop(new DataObject(_plugin), onShop), Is.EqualTo(DragDropEffects.None));
            Assert.That(Drop(new DataObject(_passwords), onShop), Is.EqualTo(DragDropEffects.Move), "an ordinary group");
        }

        private static void Raise(object target, string method, EventArgs e)
        {
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { e.GetType() }, null)
                .Invoke(target, new object[] { e });
        }

        /// <summary>KeePass's main window as the guard finds it, under KeePass's own names.</summary>
        private sealed class StandIn : IGuardedWindow, IDisposable
        {
            private readonly Form _form = new Form();
            private readonly MenuStrip _menu = new MenuStrip { Name = "m_menuMain" };
            private readonly ToolStrip _toolBar = new ToolStrip { Name = GuardedCommands.ToolBar };
            private readonly List<ToolStripItem> _items = new List<ToolStripItem>();
            private EventHandler _updated;

            public StandIn(PwDatabase database)
            {
                Database = database;
                Tree = new TreeView { Name = GuardedCommands.Tree, ContextMenuStrip = new ContextMenuStrip { Name = "m_ctxGroupList" } };
                List = new ListView { Name = GuardedCommands.List, ContextMenuStrip = new ContextMenuStrip { Name = "m_ctxPwList" } };

                var entry = Menu(GuardedCommands.EntryMenu);
                var group = Menu(GuardedCommands.GroupMenu);
                var entryData = Under(entry, GuardedCommands.EntryData);
                var groupData = Under(group, GuardedCommands.GroupData);
                _menu.Items.AddRange(new ToolStripItem[] { entry, group });

                Under(entry, "m_menuEntryEdit");
                Under(group, "m_menuGroupEdit");
                foreach (var name in GuardedCommands.OfEntries.Concat(GuardedCommands.OfGroup).Concat(GuardedCommands.OfBin))
                {
                    if (name == "m_tbAddEntry")
                    {
                        var add = new ToolStripSplitButton { Name = name };
                        _toolBar.Items.Add(add);
                        _items.Add(add);
                    }
                    else if (name.StartsWith("m_ctxEntry", StringComparison.Ordinal))
                    {
                        Item(List.ContextMenuStrip.Items, name);
                    }
                    else if (name.StartsWith("m_ctxGroup", StringComparison.Ordinal))
                    {
                        Item(Tree.ContextMenuStrip.Items, name);
                    }
                    else if (name == "m_menuEntryClipPaste")
                    {
                        Under(entryData, name);
                    }
                    else if (name == "m_menuGroupClipPaste")
                    {
                        Under(groupData, name);
                    }
                    else
                    {
                        Under(name.StartsWith("m_menuEntry", StringComparison.Ordinal) ? entry : group, name);
                    }
                }

                _form.Controls.Add(Tree);
                _form.Controls.Add(List);
                _form.Controls.Add(_toolBar);
                _form.Controls.Add(_menu);
                _form.MainMenuStrip = _menu;
                _form.CreateControl();
                var handles = new[] { Tree.Handle, List.Handle };
                Assert.That(handles, Has.None.EqualTo(IntPtr.Zero));
            }

            public TreeView Tree { get; private set; }

            public ListView List { get; private set; }

            public IEnumerable<ToolStripItem> Items
            {
                get { return _items; }
            }

            public int Refreshed { get; private set; }

            public int Followers
            {
                get { return _updated == null ? 0 : _updated.GetInvocationList().Length; }
            }

            public PwDatabase Database { get; private set; }

            public Form Form
            {
                get { return _form; }
            }

            public PwEntry[] Entries { get; private set; } = Array.Empty<PwEntry>();

            public PwGroup Group { get; private set; }

            public event EventHandler Updated
            {
                add { _updated += value; }
                remove { _updated -= value; }
            }

            public void Refresh()
            {
                Refreshed++;
            }

            /// <summary>A node of the tree for this group, and the middle of it on the screen.</summary>
            public System.Drawing.Point Node(PwGroup group)
            {
                var node = new TreeNode(group.Name) { Tag = group };
                Tree.Nodes.Add(node);
                var bounds = node.Bounds;
                Assert.That(bounds.Height, Is.GreaterThan(0), "the tree laid out no node");
                return Tree.PointToScreen(new System.Drawing.Point(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2)));
            }

            public ToolStripItem Item(string name)
            {
                return _items.Single(item => item.Name == name);
            }

            public void Select(PwGroup group, params PwEntry[] entries)
            {
                Group = group;
                Entries = entries;
                Reset();
            }

            /// <summary>Every item enabled, as KeePass enables them before the guard runs.</summary>
            public void Reset()
            {
                foreach (var item in _items)
                {
                    item.Enabled = true;
                }
            }

            /// <summary>KeePass's update of its commands, every item enabled and then the event.</summary>
            public void Update()
            {
                Reset();
                if (_updated != null)
                {
                    _updated(this, EventArgs.Empty);
                }
            }

            public void Open(string menu)
            {
                var item = (ToolStripDropDownItem)_menu.Items.Find(menu, true).Single();
                item.GetType().GetMethod("OnDropDownShow", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(item, new object[] { EventArgs.Empty });
            }

            public void OpenTreeContext()
            {
                typeof(ToolStripDropDown).GetMethod("OnOpening", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(Tree.ContextMenuStrip, new object[] { new System.ComponentModel.CancelEventArgs() });
            }

            public void Remove(string name)
            {
                var item = Item(name);
                item.Owner.Items.Remove(item);
                _items.Remove(item);
            }

            public void Dispose()
            {
                _form.Dispose();
            }

            private ToolStripMenuItem Menu(string name)
            {
                return new ToolStripMenuItem(name) { Name = name };
            }

            private ToolStripMenuItem Under(ToolStripMenuItem parent, string name)
            {
                var item = new ToolStripMenuItem(name) { Name = name };
                parent.DropDownItems.Add(item);
                if (!GuardedCommands.Menus.Contains(name))
                {
                    _items.Add(item);
                }

                return item;
            }

            private void Item(ToolStripItemCollection items, string name)
            {
                var item = new ToolStripMenuItem(name) { Name = name };
                items.Add(item);
                _items.Add(item);
            }
        }

        private sealed class NoWindows : IWindowEventSource
        {
            public event EventHandler<GateWindowEventArgs> WindowAdded
            {
                add { }
                remove { }
            }

            public event EventHandler<GateWindowEventArgs> WindowRemoved
            {
                add { }
                remove { }
            }
        }

        private sealed class Lines : IGateLog
        {
            public List<string> Warnings { get; } = new List<string>();

            public void Info(string message)
            {
            }

            public void Warn(string message)
            {
                Warnings.Add(message);
            }

            public void Error(string message, Exception error)
            {
                Warnings.Add(message);
            }

            public void Unexpected(string message, Exception error)
            {
                Warnings.Add(message);
            }
        }
    }
}
