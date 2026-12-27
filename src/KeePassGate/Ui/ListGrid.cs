using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Diagnostics;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The list a page of the KPG tab shows: read only, a row at a time, its columns made here.
    /// </summary>
    /// <remarks>
    /// One class for the Clients, the Assignments and the Profiles page, so that a list behaves
    /// the same on each of them.
    ///
    /// **No column sorts at a press on its heading**, which a text column does unless told
    /// otherwise. A page acts on a row by its place in the list as the page filled it, so a grid
    /// that put its rows in another order would leave every X, every menu and every count on
    /// another row than the one it stands on.
    ///
    /// **Enter and Escape are the dialog's OK and Cancel** wherever the keyboard stands on the
    /// list, as on the access table of a group or an entry, `DialogGrid`.
    ///
    /// **Space on a cell is a double-click on it**, as Space on an X presses the X, so that what a
    /// page answers a double-click with is reached from the keyboard as well.
    ///
    /// **A page may open a menu of its own on it.** `WM_CONTEXTMENU` is what all three gestures
    /// send: the right button released over the grid, Shift and F10, and the menu key, the
    /// keyboard's with no position. Taken here rather than by giving the grid a
    /// `ContextMenuStrip`, which opens wherever the pointer is, or in the middle of the grid for
    /// the keyboard, rather than at the row the menu is about, and acts on no row at all.
    /// </remarks>
    internal sealed class ListGrid : DialogGrid
    {
        // cspell:ignore CONTEXTMENU
        private const int ContextMenuMessage = 0x007B;

        private readonly string _what;

        /// <summary>An empty list with no column.</summary>
        /// <param name="name">The control's name.</param>
        /// <param name="label">The list's name for a screen reader, since the list has no caption.</param>
        /// <param name="what">
        /// The words a defect in handling a message is recorded with, naming the list it happened in.
        /// </param>
        public ListGrid(string name, string label, string what)
        {
            _what = what;

            Name = name;
            AccessibleName = label;
            Dock = DockStyle.Fill;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToResizeRows = false;
            AllowUserToOrderColumns = false;
            ReadOnly = true;

            // Tab goes on to the next control, not through every cell; the arrows reach each cell.
            StandardTab = true;
            RowHeadersVisible = false;
            MultiSelect = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            BorderStyle = BorderStyle.FixedSingle;
            BackgroundColor = SystemColors.Window;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            // **Nothing wraps.** A wrapped name, date or fingerprint is one value that reads as
            // two. A value wider than its column ends in an ellipsis, read whole in the row's
            // tooltip.
            DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        }

        /// <summary>
        /// The action that opens the menu: given the point on the screen the pointer asked at, or
        /// null when the keyboard asked. Null on a list with no menu.
        /// </summary>
        public Action<Point?> MenuAsked { get; set; }

        /// <summary>A column of text that shares the width the fitted columns leave.</summary>
        public static DataGridViewTextBoxColumn Filling(string header)
        {
            return TextColumn(header, DataGridViewAutoSizeColumnMode.Fill);
        }

        /// <summary>A column of text as wide as what it holds or its heading.</summary>
        public static DataGridViewTextBoxColumn Fitted(string header)
        {
            return TextColumn(header, DataGridViewAutoSizeColumnMode.AllCells);
        }

        /// <summary>The column of buttons that take something away, under a bin.</summary>
        /// <param name="heading">
        /// The name a screen reader gives every button in the column. Never drawn, bin or no bin,
        /// since the column is as wide as a button and not as the words.
        /// </param>
        public static DataGridViewButtonColumn Removing(string name, string heading, string mark, string tip)
        {
            var column = new DataGridViewButtonColumn
            {
                Name = name,
                HeaderText = heading,
                Text = mark,
                UseColumnTextForButtonValue = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCellsExceptHeader,
                MinimumWidth = GateIcon.Room,
                ToolTipText = tip
            };

            // One line, so that words nobody sees do not make the heading row taller.
            column.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            return column;
        }

        /// <summary>
        /// Takes every row off and has the page put its rows on again, with the current row, the
        /// selected rows and the rows in view as they were.
        /// </summary>
        /// <remarks>
        /// **A row is known again by its `Tag`**, which the page sets to what the row is about, so
        /// that a row above it that comes or goes moves neither the selection nor what stands
        /// under the pointer. The row now in its place is taken if the row itself went.
        /// </remarks>
        /// <param name="fill">Adds the rows.</param>
        public void Refill(Action fill)
        {
            var current = CurrentCell;
            var row = current == null ? null : Rows[current.RowIndex];
            var at = current == null ? -1 : current.RowIndex;
            var column = current == null ? 0 : current.ColumnIndex;
            var top = FirstDisplayedScrollingRowIndex;
            var first = top < 0 ? null : Rows[top].Tag;
            var selected = new HashSet<object>(SelectedRows.Cast<DataGridViewRow>().Select(chosen => chosen.Tag));

            Rows.Clear();
            Rows.Add();
            RowTemplate.Height = LineHeight();
            Rows.Clear();
            fill();

            if (Rows.Count == 0 || current == null)
            {
                return;
            }

            try
            {
                var now = PlaceOf(row.Tag, at);
                CurrentCell = Rows[now].Cells[Columns[column].Visible ? column : 0];
                ClearSelection();
                foreach (DataGridViewRow kept in Rows)
                {
                    kept.Selected = selected.Contains(kept.Tag);
                }

                if (selected.Count > 0 && SelectedRows.Count == 0)
                {
                    Rows[now].Selected = true;
                }

                if (top >= 0)
                {
                    FirstDisplayedScrollingRowIndex = PlaceOf(first, top);
                }
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                // A list that will not go back to its place holds the right rows all the same.
            }
        }

        /// <summary>
        /// The height of a row: a line of text, or a button where a column holds buttons.
        /// </summary>
        /// <remarks>
        /// **Every row is as tall as every other**, since nothing in the list wraps, so the height
        /// is measured on a single row and not on each: a grid that sizes its rows itself measures
        /// every row it is given and lays the list out again for each of them.
        /// </remarks>
        private int LineHeight()
        {
            return Rows[0].GetPreferredHeight(0, DataGridViewAutoSizeRowMode.AllCells, true);
        }

        /// <summary>Gives the rows the height the new font needs, as when a dialog scales its page.</summary>
        protected override void OnFontChanged(EventArgs e)
        {
            WindowHandlers.Run(_what, () =>
            {
                base.OnFontChanged(e);
                if (Rows.Count == 0)
                {
                    return;
                }

                var height = LineHeight();
                foreach (DataGridViewRow row in Rows)
                {
                    row.Height = height;
                }
            });
        }

        /// <summary>The place of the row about this, or of the row now where it was.</summary>
        private int PlaceOf(object about, int was)
        {
            foreach (DataGridViewRow row in Rows)
            {
                if (Equals(row.Tag, about))
                {
                    return row.Index;
                }
            }

            return Math.Min(was, Rows.Count - 1);
        }

        /// <summary>
        /// Draws a bin over the heading of a column of buttons.
        /// </summary>
        /// <remarks>
        /// The heading only. The buttons under it keep their mark: what a button does is named by
        /// the column it is in, to the eye by the bin and to a screen reader by the heading's
        /// words, and a picture in every row is a picture repeated once per row.
        /// </remarks>
        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            WindowHandlers.Run(_what, () =>
            {
                base.OnCellPainting(e);
                if (e.RowIndex >= 0 || e.ColumnIndex < 0 || !(Columns[e.ColumnIndex] is DataGridViewButtonColumn))
                {
                    return;
                }

                e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
                e.Handled = true;

                var bin = GateIcon.Bin;
                if (bin != null)
                {
                    e.Graphics.DrawImageUnscaled(
                        bin,
                        e.CellBounds.Left + ((e.CellBounds.Width - bin.Width) / 2),
                        e.CellBounds.Top + ((e.CellBounds.Height - bin.Height) / 2));
                }
            });
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            WindowHandlers.Run(_what, () =>
            {
                if (e.KeyData == Keys.Space && CurrentCell != null && !(CurrentCell is DataGridViewButtonCell))
                {
                    e.Handled = true;
                    OnCellDoubleClick(new DataGridViewCellEventArgs(CurrentCell.ColumnIndex, CurrentCell.RowIndex));
                    return;
                }

                base.OnKeyDown(e);
            });
        }

        protected override void WndProc(ref Message m)
        {
            var copy = m;
            WindowHandlers.Run(_what, () =>
            {
                if (copy.Msg == ContextMenuMessage && MenuAsked != null)
                {
                    // Minus one in both halves when the keyboard asked, and a point on the
                    // screen, each half signed, when the pointer did.
                    var position = unchecked((int)copy.LParam.ToInt64());
                    if (position == -1)
                    {
                        MenuAsked(null);
                    }
                    else
                    {
                        MenuAsked(new Point((short)(position & 0xFFFF), (short)((position >> 16) & 0xFFFF)));
                    }

                    return;
                }

                base.WndProc(ref copy);
            });
            m = copy;
        }

        private static DataGridViewTextBoxColumn TextColumn(string header, DataGridViewAutoSizeColumnMode width)
        {
            var column = new DataGridViewTextBoxColumn
            {
                CellTemplate = new SpokenCell(),
                HeaderText = header,
                AutoSizeMode = width,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true
            };

            // One line, as the button column's heading is. Sized to what it holds, a column with no
            // rows under it holds only its heading, and a heading free to wrap is given the width
            // that folds it.
            column.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            return column;
        }
    }
}
