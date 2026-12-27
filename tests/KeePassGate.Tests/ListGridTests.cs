using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The keys and the presses a list of the KPG tab answers, on a form that is shown and whose
    /// messages run.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class ListGridTests
    {
        private const int KeyDown = 0x0100;
        private const int KeyUp = 0x0101;
        private const int LeftDown = 0x0201;
        private const int LeftButton = 0x01;

        [TestCase(Keys.Enter, 1, 0)]
        [TestCase(Keys.Escape, 0, 1)]
        public void Enter_and_Escape_on_a_list_are_the_dialog_s_OK_and_Cancel(Keys key, int accepts, int cancels)
        {
            using (var form = OffScreenForm.New())
            using (var grid = Filled("first", "second"))
            using (var accept = new Button { Text = "OK" })
            using (var cancel = new Button { Text = "Cancel" })
            {
                var accepted = 0;
                var canceled = 0;
                accept.Click += (sender, e) => accepted++;
                cancel.Click += (sender, e) => canceled++;
                form.Controls.Add(grid);
                form.Controls.Add(accept);
                form.Controls.Add(cancel);
                form.AcceptButton = accept;
                form.CancelButton = cancel;
                form.Show();
                OffScreenForm.Pump();
                grid.CurrentCell = grid.Rows[0].Cells[0];

                Press(grid, key);

                Assert.That(new[] { accepted, canceled }, Is.EqualTo(new[] { accepts, cancels }));
                Assert.That(grid.CurrentCell.RowIndex, Is.Zero, "the key moved down a row");
            }
        }

        [Test]
        public void Escape_while_a_column_s_edge_is_dragged_ends_the_drag_and_leaves_the_dialog_open()
        {
            var keys = new byte[256];
            Assume.That(TestNativeMethods.GetKeyboardState(keys), Is.True);

            using (var form = OffScreenForm.New())
            using (var grid = Filled("first", "second"))
            using (var cancel = new Button { Text = "Cancel" })
            {
                var canceled = 0;
                cancel.Click += (sender, e) => canceled++;
                grid.Columns.Insert(0, ListGrid.Filling("Before"));
                form.Controls.Add(grid);
                form.Controls.Add(cancel);
                form.CancelButton = cancel;
                form.Show();
                OffScreenForm.Pump();

                var edge = grid.GetCellDisplayRectangle(0, -1, false);
                var at = new Point(edge.Right - 2, edge.Top + (edge.Height / 2));
                var held = (byte[])keys.Clone();
                held[LeftButton] = 0x80;
                try
                {
                    Assume.That(TestNativeMethods.SetKeyboardState(held), Is.True);
                    TestNativeMethods.SendMessage(grid.Handle, LeftDown, (IntPtr)1, (IntPtr)((at.Y << 16) | at.X));
                    Assert.That(grid.Capture, Is.True, "no drag began, so nothing below is measured");

                    Press(grid, Keys.Escape);
                    Assert.That(canceled, Is.Zero, "Escape pressed Cancel under the drag");
                    Assert.That(grid.Capture, Is.False, "the drag goes on");
                }
                finally
                {
                    TestNativeMethods.SetKeyboardState(keys);
                    grid.Capture = false;
                }

                Press(grid, Keys.Escape);
                Assert.That(canceled, Is.EqualTo(1), "Escape is the dialog's again");
            }
        }

        [Test]
        public void Space_on_a_cell_is_a_double_click_on_it_and_on_an_X_a_press()
        {
            using (var form = OffScreenForm.New())
            using (var grid = Filled("first", "second"))
            {
                var heard = new List<string>();
                grid.CellClick += (sender, e) => heard.Add("press " + e.ColumnIndex + " " + e.RowIndex);
                grid.CellDoubleClick += (sender, e) => heard.Add("double " + e.ColumnIndex + " " + e.RowIndex);
                form.Controls.Add(grid);
                form.Show();
                OffScreenForm.Pump();

                grid.CurrentCell = grid.Rows[1].Cells[0];
                Press(grid, Keys.Space);
                Assert.That(heard, Is.EqualTo(new[] { "double 0 1" }));

                heard.Clear();
                grid.CurrentCell = grid.Rows[1].Cells[1];
                Press(grid, Keys.Space);
                Assert.That(heard, Is.EqualTo(new[] { "press 1 1" }));
            }
        }

        private static ListGrid Filled(params string[] rows)
        {
            var grid = new ListGrid("KpgInvented", "Invented", "a message to an invented list could not be handled");
            grid.Columns.Add(ListGrid.Filling("Name"));
            grid.Columns.Add(ListGrid.Removing("KpgInventedRemove", "Remove", "X", string.Empty));
            Refill(grid, rows);
            return grid;
        }

        private static void Refill(ListGrid grid, params string[] rows)
        {
            grid.Refill(() =>
            {
                foreach (var row in rows)
                {
                    grid.Rows[grid.Rows.Add(row)].Tag = row;
                }
            });
        }

        private static void Press(Control control, Keys key)
        {
            TestNativeMethods.PostMessage(control.Handle, KeyDown, (IntPtr)(int)key, IntPtr.Zero);
            TestNativeMethods.PostMessage(control.Handle, KeyUp, (IntPtr)(int)key, IntPtr.Zero);
            OffScreenForm.Pump();
        }
    }
}
