using System;
using System.Reflection;
using System.Windows.Forms;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Presses on a table that was never shown, raised as its window raises them for the mouse.
    /// </summary>
    internal static class GridPresses
    {
        /// <summary>A click on the heading of a column.</summary>
        public static void Heading(DataGridView grid, int column)
        {
            Raise(grid, "OnColumnHeaderMouseClick", new DataGridViewCellMouseEventArgs(
                column, -1, 0, 0, new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0)));
        }

        /// <summary>A click on a cell.</summary>
        public static void Cell(DataGridView grid, int column, int row)
        {
            Raise(grid, "OnCellClick", new DataGridViewCellEventArgs(column, row));
        }

        /// <summary>A double-click on a cell.</summary>
        public static void CellTwice(DataGridView grid, int column, int row)
        {
            Raise(grid, "OnCellDoubleClick", new DataGridViewCellEventArgs(column, row));
        }

        private static void Raise(DataGridView grid, string method, EventArgs pressed)
        {
            typeof(DataGridView)
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(grid, new object[] { pressed });
        }
    }
}
