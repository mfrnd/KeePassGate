using System;
using System.Drawing;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// A grid that hands a request for a menu, from the pointer or the keyboard, to the page it is
    /// on.
    /// </summary>
    /// <remarks>
    /// `WM_CONTEXTMENU` is what all three send: the right button released over the grid, Shift
    /// and F10, and the menu key, the keyboard's with no position. Taken here rather than by
    /// giving the grid a `ContextMenuStrip`, which opens wherever the pointer is, or in the
    /// middle of the grid for the keyboard, rather than at the row the menu is about, and acts
    /// on no row at all.
    ///
    /// One class for the clients page and the Assignments page, because both open a menu of their
    /// own by the same three gestures, and two copies of a window procedure are two places for the
    /// same message to be read differently.
    /// </remarks>
    internal sealed class MenuGrid : DataGridView
    {
        // cspell:ignore CONTEXTMENU
        private const int ContextMenuMessage = 0x007B;

        private readonly string _what;

        /// <summary>A grid whose defects in handling a message are recorded as <paramref name="what"/>.</summary>
        /// <param name="what">
        /// What a defect in handling a message is recorded as, naming the grid it happened in.
        /// </param>
        public MenuGrid(string what)
        {
            _what = what;
        }

        /// <summary>
        /// What opens the menu: given the point on the screen the pointer asked at, or null when the
        /// keyboard asked.
        /// </summary>
        public Action<Point?> MenuAsked { get; set; }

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
    }
}
