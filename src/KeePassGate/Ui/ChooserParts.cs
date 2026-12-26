using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The pieces the plugin's own dialogs with a list are built of, so that none holds a copy of
    /// another: a line of text held to the
    /// dialog's width, a list in details view, its columns in shares of that width, and its
    /// height, estimated and then measured.
    /// </summary>
    internal static class ChooserParts
    {
        /// <summary>A line of text held to this width, set off from what follows by this much.</summary>
        public static Label Line(string name, string text, Font font, int below, int wrap)
        {
            var label = new TextLabel
            {
                Name = name,
                Text = text,
                AutoSize = true,
                MaximumSize = new Size(wrap, 0),
                Margin = new Padding(0, 0, 0, below)
            };

            if (font != null)
            {
                label.Font = font;
            }

            return label;
        }

        /// <summary>
        /// The two buttons that end a dialog, at the right edge of the widest line above, in a
        /// column that flows downward.
        /// </summary>
        public static FlowLayoutPanel ButtonRow(string name, Button accept, Button cancel, int gap)
        {
            var row = new FlowLayoutPanel
            {
                Name = name,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
                Anchor = AnchorStyles.Right
            };

            foreach (var button in new[] { accept, cancel })
            {
                button.AutoSize = true;
                button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                button.Margin = new Padding(0, 0, button == cancel ? 0 : gap, 0);
                row.Controls.Add(button);
            }

            return row;
        }

        /// <summary>
        /// A list in details view, a row selected at a time, as wide as the dialog's text, whose
        /// rows' tooltips stay as long as every other tooltip of the plugin's.
        /// </summary>
        public static ListView NewList(string name, string accessibleName, int wrap)
        {
            var list = new ListView
            {
                Name = name,

                // A list has no text of its own to be announced by, so this is the phrase.
                AccessibleName = accessibleName,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                Width = wrap
            };
            Tooltips.OfRows(list);
            return list;
        }

        /// <summary>
        /// Columns in shares of the list's width, less the room a scroll bar takes, so that a list
        /// that grows a vertical scroll bar never grows a horizontal scroll bar beside it.
        /// </summary>
        public static void AddColumns(ListView list, string[] headings, int[] shares, int wrap)
        {
            var total = 0;
            foreach (var share in shares)
            {
                total += share;
            }

            var room = wrap - SystemInformation.VerticalScrollBarWidth - (SystemInformation.BorderSize.Width * 4);
            for (var i = 0; i < headings.Length; i++)
            {
                list.Columns.Add(headings[i], room * shares[i] / total);
            }
        }

        /// <summary>
        /// A client's row: its name, its profiles, when it was admitted and its last request, with
        /// the name and each profile whole in the tooltip.
        /// </summary>
        public static ListViewItem ClientRow(ChoiceClient client, bool lastSeenKnown)
        {
            var row = new ListViewItem(client.Name)
            {
                ToolTipText = Tooltips.OnARow(client.Name, client.Profiles.Select(profile => "Profile " + profile))
            };
            row.SubItems.Add(string.Join(", ", client.Profiles));
            row.SubItems.Add(Moments.OnScreen(client.Admitted));
            row.SubItems.Add(AuthorityChooserForm.LastRequest(client, lastSeenKnown));
            return row;
        }

        /// <summary>
        /// How tall a list is for this many rows, header and border included, estimated for a list
        /// that has no window handle yet.
        /// </summary>
        /// <remarks>
        /// An estimate only, and not the size a dialog is shown at: <see cref="Fit"/> replaces it
        /// with what the lists report once they have windows. It is what a dialog that is laid out
        /// and never shown is measured at, which is how most of its tests see it.
        /// </remarks>
        public static int ListHeight(ListView list, int rows, int fewest, int most)
        {
            var row = list.Font.Height + 5;
            return (row * (RowsFor(rows, fewest, most) + 1)) + (SystemInformation.BorderSize.Height * 4) + Spacing.Tight;
        }

        /// <summary>How many rows a list is sized for: all of them, between the fewest and the most.</summary>
        public static int RowsFor(int rows, int fewest, int most)
        {
            return Math.Max(fewest, Math.Min(most, rows));
        }

        /// <summary>
        /// How tall the header of the lists is and how tall a row, read off whichever list has a
        /// row to read. The lists of a chooser are drawn in a single font and a single view, so
        /// what any list reports is true of the others; with no row in any there is nothing to
        /// measure, and the estimate stands.
        /// </summary>
        /// <remarks>
        /// **Measured, because the estimate is wrong exactly where it matters.** A list in details
        /// view draws its header through the theme, and under the visual styles KeePass turns on, a
        /// themed header is taller than a row. Sized as though the header were one more row, a list
        /// of two rows came out a few pixels short and grew a scroll bar with both rows in plain
        /// sight.
        /// </remarks>
        public static bool RowMetrics(IEnumerable<ListView> lists, out int header, out int row)
        {
            foreach (var list in lists)
            {
                if (!list.IsHandleCreated || list.Items.Count == 0)
                {
                    continue;
                }

                // In client coordinates, and with nothing scrolled yet, so the first row starts
                // exactly where the header ends.
                var first = list.GetItemRect(0);
                header = first.Top;
                row = first.Height;
                return header > 0 && row > 0;
            }

            header = 0;
            row = 0;
            return false;
        }

        /// <summary>
        /// Makes a list exactly as tall as its frame, its header and this many rows, so that rows it
        /// can show never need a scroll bar and the rows beyond them get a scroll bar.
        /// </summary>
        public static void Fit(ListView list, int header, int row, int shown)
        {
            var frame = list.Height - list.ClientSize.Height;
            list.Height = frame + header + (row * shown);
        }

        /// <summary>A moment as every moment on screen is printed, or nothing for none.</summary>
        public static string Stamp(DateTime? moment)
        {
            return moment.HasValue ? Moments.OnScreen(moment.Value) : string.Empty;
        }
    }
}
