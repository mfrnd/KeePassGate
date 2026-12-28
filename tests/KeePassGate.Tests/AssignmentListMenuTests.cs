using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The Assignments page's menu, which is the keyboard's way to group the list, on a real
    /// window with a real message loop: what the keyboard opens it on, and that a choice made on
    /// it groups the list once it has closed.
    /// </summary>
    /// <remarks>
    /// Through the loop for the reason `ClientListMenuTests` gives, and the keyboard's request is
    /// sent as what it arrives as, `WM_CONTEXTMENU` with no position.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [Desktop]
    public sealed class AssignmentListMenuTests
    {
        // cspell:ignore CONTEXTMENU

        private const int ContextMenu = 0x007B;
        private const int KeyDown = 0x0100;
        private const int KeyUp = 0x0101;
        private const int RightDown = 0x0204;
        private const int RightUp = 0x0205;

        private readonly List<Exception> _loop = new List<Exception>();

        [SetUp]
        public void WatchTheMessageLoop()
        {
            _loop.Clear();
            Application.ThreadException += OnThreadException;
        }

        [TearDown]
        public void StopWatching()
        {
            Application.ThreadException -= OnThreadException;
        }

        [Test]
        public void The_keyboard_opens_the_menu_on_the_grouping_not_in_force_and_Enter_groups_by_it()
        {
            Using((list, grid) =>
            {
                AskFromTheKeyboard(grid);

                var menu = list.Menu;
                Assert.That(menu.Visible, Is.True, "Shift and F10 opened nothing");
                Assert.That(Shown(menu), Is.EqualTo(new[]
                {
                    AssignmentList.ByClientText, AssignmentList.ByProfileText, "-", AssignmentList.ReverseText
                }));
                Assert.That(Item(menu, AssignmentList.ByClientItemName).Checked, Is.True, "the grouping in force is checked");
                Assert.That(Item(menu, AssignmentList.ByProfileItemName).Selected, Is.True,
                    "switching is what the menu is opened for");

                Key(grid, Keys.Enter);

                Assert.That(menu.Visible, Is.False);
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Profile));
                Assert.That(list.Reversed, Is.False);
                Assert.That(_loop, Is.Empty, "a choice acted on inside the menu's own event");

                AskFromTheKeyboard(grid);
                Assert.That(Item(list.Menu, AssignmentList.ByClientItemName).Selected, Is.True);
                Key(grid, Keys.Escape);
            });
        }

        [Test]
        public void Reverse_order_on_the_menu_reverses_the_groups()
        {
            Using((list, grid) =>
            {
                var first = list.Rows[0].ClientKey;

                AskFromTheKeyboard(grid);
                Key(grid, Keys.Down);
                Key(grid, Keys.Enter);

                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client));
                Assert.That(list.Reversed, Is.True);
                Assert.That(list.Rows[list.Rows.Count - 1].ClientKey, Is.EqualTo(first));

                AskFromTheKeyboard(grid);
                Assert.That(Item(list.Menu, AssignmentList.ReverseItemName).Checked, Is.True);
                Key(grid, Keys.Escape);
                Assert.That(_loop, Is.Empty);
            });
        }

        [Test]
        public void Escape_puts_the_menu_away_and_groups_nothing()
        {
            Using((list, grid) =>
            {
                AskFromTheKeyboard(grid);

                Key(grid, Keys.Escape);

                Assert.That(list.Menu.Visible, Is.False);
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client));
                Assert.That(list.Reversed, Is.False);
            });
        }

        [Test]
        public void The_right_button_opens_the_menu_with_nothing_highlighted()
        {
            Using((list, grid) =>
            {
                RightClick(grid, new System.Drawing.Point(grid.ClientSize.Width / 2, grid.ClientSize.Height - 4));

                Assert.That(list.Menu.Visible, Is.True, "the menu is about the list, not a line");
                Assert.That(list.Menu.Items.Cast<ToolStripItem>().Any(item => item.Selected), Is.False,
                    "a menu opened by the pointer has no choice made for it");
            });
        }

        private void Using(Action<AssignmentList, DataGridView> test)
        {
            using (var form = OffScreenForm.New())
            using (var list = new AssignmentList())
            {
                form.Controls.Add(list);
                form.Show();

                var records = new[] { Record("agent-nightly", "reader", "ops"), Record("agent-backup", "reader") };
                list.Fill(
                    new AdmissionListing(records, true),
                    records.ToDictionary(record => record.AdmissionKey, record => ClientReach.Reaches),
                    null,
                    DateTimeOffset.UtcNow);
                Pump();

                var grid = ControlTree.FindByName<DataGridView>(list, AssignmentList.ListName);
                Assert.That(grid, Is.Not.Null);
                grid.Focus();
                Pump();

                try
                {
                    test(list, grid);
                }
                finally
                {
                    if (list.Menu.Visible)
                    {
                        Key(grid, Keys.Escape);
                    }
                }
            }
        }

        /// <summary>
        /// Asks for the menu as Shift and F10 and the menu key do, with a request that has no
        /// position.
        /// </summary>
        private static void AskFromTheKeyboard(DataGridView grid)
        {
            TestNativeMethods.SendMessage(grid.Handle, ContextMenu, grid.Handle, (IntPtr)(-1));
            Pump();
        }

        /// <summary>The right button pressed and released at a point on the grid, through the loop.</summary>
        private static void RightClick(DataGridView grid, System.Drawing.Point at)
        {
            var where = (IntPtr)((at.Y << 16) | (at.X & 0xFFFF));
            TestNativeMethods.PostMessage(grid.Handle, RightDown, (IntPtr)2, where);
            Pump();
            TestNativeMethods.PostMessage(grid.Handle, RightUp, IntPtr.Zero, where);
            Pump();
        }

        private static void Key(Control control, Keys key)
        {
            TestNativeMethods.PostMessage(control.Handle, KeyDown, (IntPtr)(int)key, IntPtr.Zero);
            TestNativeMethods.PostMessage(control.Handle, KeyUp, (IntPtr)(int)key, IntPtr.Zero);
            Pump();
        }

        /// <summary>The items the menu shows, in order, a separator as a dash.</summary>
        private static string[] Shown(ContextMenuStrip menu)
        {
            return menu.Items.Cast<ToolStripItem>()
                .Where(item => item.Available)
                .Select(item => item is ToolStripSeparator ? "-" : item.Text)
                .ToArray();
        }

        private static ToolStripMenuItem Item(ContextMenuStrip menu, string name)
        {
            var item = menu.Items[name] as ToolStripMenuItem;
            Assert.That(item, Is.Not.Null, "the menu has no " + name);
            return item;
        }

        private static void Pump()
        {
            OffScreenForm.Pump();
        }

        private void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            _loop.Add(e.Exception);
        }

        private static AdmissionRecord Record(string name, params string[] profiles)
        {
            using (var certificate = Minted.Named("CN=" + name)
                       .Lasting(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30))
                       .SelfSigned()
                       .Read())
            {
                return AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, profiles, InventedIssuer.Id);
            }
        }
    }
}
