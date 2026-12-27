using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// A table that leaves Enter and Escape to the dialog it is on, as every other control of a
    /// dialog does.
    /// </summary>
    /// <remarks>
    /// A `DataGridView` on .NET Framework 4.8 answers Enter on every row as its own input, a move
    /// down a row, and Escape on its empty line as its own input as well, the end of an edit no
    /// cell of this plugin ever starts, measured: left to the grid, Enter would never press OK,
    /// and Escape would leave the dialog open once the empty line is pressed. Escape handed to the
    /// dialog reaches its Cancel through the grid's own handling of a dialog key; Enter is answered
    /// as the dialog answers Enter, its accept button pressed.
    ///
    /// **Escape stays the grid's while a mouse button is held**, since it then ends the drag of a
    /// column's edge: as the dialog's Cancel, it would drop every change waiting there.
    /// </remarks>
    internal abstract class DialogGrid : DataGridView
    {
        protected override bool IsInputKey(Keys keyData)
        {
            return (!Dialogs(keyData) || Dragging(keyData)) && base.IsInputKey(keyData);
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (!Dialogs(keyData) || (keyData & Keys.KeyCode) != Keys.Enter)
            {
                return base.ProcessDialogKey(keyData);
            }

            // Outside any catch of this plugin's, as the dialog presses the button itself:
            // what the button does is the dialog's.
            var form = FindForm();
            var accept = form == null ? null : form.AcceptButton;
            if (accept != null)
            {
                accept.PerformClick();
            }

            return true;
        }

        /// <summary>Whether a key is Escape with a mouse button held.</summary>
        private static bool Dragging(Keys keyData)
        {
            return (keyData & Keys.KeyCode) == Keys.Escape && MouseButtons != MouseButtons.None;
        }

        /// <summary>Whether a key is Enter or Escape, held with neither Alt nor Control.</summary>
        private static bool Dialogs(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            return (keyData & (Keys.Alt | Keys.Control)) == Keys.None && (key == Keys.Enter || key == Keys.Escape);
        }
    }
}
