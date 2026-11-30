using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The dialog the Store page's Compact store opens, `STORE.md` §643: the room the store has
    /// and the room a compaction leaves, how many names of summary entries and of versions and how
    /// many statements of certificates taken away it moves, and what it rests on; and the press
    /// that holds the compaction for the settings dialog's OK.
    /// </summary>
    /// <remarks>
    /// **A dialog of its own**, sized like the seal's, so that nothing it states takes the tab's
    /// room. **The two sentences on what a compaction rests on are on the dialog and never in a
    /// tooltip**: what a copy that has not taken the file in reads, and that a copy which lost a
    /// summary entry stays stopped, are what confirming relies on. No consequence of the
    /// compaction makes a security answer silently not hold, so no sentence of that kind is on it.
    ///
    /// **What it shows is asked before it opens**, the compaction planned and applied in memory,
    /// so that no dialog is shown over a compaction OK could not write.
    /// </remarks>
    public sealed class CompactForm : Form
    {
        /// <summary>The dialog's title.</summary>
        public const string Title = "Compact the store";

        /// <summary>What the compaction rests on, visible under what it moves.</summary>
        public const string Consequence =
            "Nothing a client reaches changes. A copy of this database that has not taken this file in reads as "
            + "before, and a copy that lost a summary entry stays stopped.";

        /// <summary>What the line counting what moves begins with, the counts following it.</summary>
        public const string MovedStart = "Moved into a record of their own: ";

        private readonly int _wrap;

        internal CompactForm(int before, int after, int moved, int versions, int statements)
            : this(before, after, moved, versions, statements, null)
        {
        }

        /// <summary>The same, built at a font other than the system's, as a scaled display builds it.</summary>
        /// <param name="before">About how many changes the store has room for at the press.</param>
        /// <param name="after">About how many it has room for once compacted.</param>
        /// <param name="moved">How many summary entries replaced the compaction moves the names of into its ledger.</param>
        /// <param name="versions">How many replaced versions it moves the names of into its ledger.</param>
        /// <param name="statements">How many statements of certificates taken away it moves out of the summary entry into its ledger.</param>
        /// <param name="font">The font to build at, or null for the system's.</param>
        internal CompactForm(int before, int after, int moved, int versions, int statements, Font font)
        {
            if (font != null)
            {
                Font = font;
            }

            Name = GateTab.CompactFormName;
            Text = Title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            using (var prototype = font == null ? SystemFonts.DefaultFont : new Font(font, font.Style))
            {
                _wrap = TextRenderer.MeasureText(new string('M', 56), prototype).Width;
            }

            Padding = new Padding(LogicalToDeviceUnits(Spacing.Window));

            var layout = new FlowLayoutPanel
            {
                Name = "KpgCompactLayout",
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };

            layout.Controls.Add(Line("KpgCompactRoom", RoomLine(before, after), LogicalToDeviceUnits(Spacing.Gap)));
            layout.Controls.Add(Line("KpgCompactMoved", MovedLine(moved, versions, statements), LogicalToDeviceUnits(Spacing.Gap)));
            layout.Controls.Add(Line("KpgCompactConsequence", Consequence, 0));

            var footer = new TableLayoutPanel
            {
                Name = "KpgCompactFooter",
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
                MinimumSize = new Size(_wrap, 0),
                Margin = new Padding(0, LogicalToDeviceUnits(Spacing.Gap), 0, 0)
            };

            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var buttons = new FlowLayoutPanel
            {
                Name = "KpgCompactButtonRow",
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
                Anchor = AnchorStyles.Right
            };

            var compact = new Button
            {
                Name = GateTab.CompactConfirmButtonName,
                Text = GateTab.CompactConfirmButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, LogicalToDeviceUnits(Spacing.Gap), 0)
            };

            var cancel = new Button
            {
                Name = GateTab.CompactCancelButtonName,
                Text = GateTab.CompactCancelButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            compact.Click += delegate { WindowHandlers.Run("Compact on the compaction's dialog could not be carried out", Compact); };
            cancel.Click += delegate { WindowHandlers.Run("Cancel on the compaction's dialog could not be carried out", Cancel); };

            buttons.Controls.Add(compact);
            buttons.Controls.Add(cancel);
            footer.Controls.Add(buttons, 1, 0);
            layout.Controls.Add(footer);
            Controls.Add(layout);

            // Compact is the default, and Escape cancels.
            AcceptButton = compact;
            CancelButton = cancel;
        }

        /// <summary>Whether the operator pressed Compact.</summary>
        public bool Compacted { get; private set; }

        /// <summary>
        /// The first line: about how many changes the store has room for, and about how many once
        /// compacted, worded for any number.
        /// </summary>
        public static string RoomLine(int before, int after)
        {
            return "The store has room for about " + Count(before) + " more changes. Compacted, it has room for about "
                   + Count(after) + ".";
        }

        /// <summary>
        /// The second line: what the compaction moves into its ledger, the names of the summary
        /// entries replaced, the names of the versions replaced and the statements of certificates
        /// taken away, each with its count, worded for any number, a count of none left out
        /// beside the others; the names of summary entries where all are none, as where the
        /// compaction only folds ledgers.
        /// </summary>
        public static string MovedLine(int moved, int versions, int statements)
        {
            var parts = new[]
                {
                    moved == 0 ? null : "the names of replaced summary entries, " + Count(moved),
                    versions == 0 ? null : "the names of replaced versions, " + Count(versions),
                    statements == 0 ? null : "the statements of certificates taken away, " + Count(statements),
                }
                .Where(part => part != null)
                .ToList();
            if (parts.Count == 0)
            {
                parts.Add("the names of replaced summary entries, " + Count(0));
            }

            var last = parts.Count - 1;
            return MovedStart + (last == 0 ? parts[0] : string.Join(", ", parts.Take(last)) + ", and " + parts[last]) + ".";
        }

        /// <summary>Holds the compaction, exactly as the button does.</summary>
        public void Compact()
        {
            Compacted = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Holds nothing, exactly as the button and Escape do.</summary>
        public void Cancel()
        {
            Compacted = false;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>Kept out of screen captures when KeePass keeps its own windows out.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            WindowHandlers.Run("the compaction's dialog could not be kept out of screen captures", () =>
            {
                base.OnHandleCreated(e);
                CaptureGuard.Apply(this);
            });
        }

        private Label Line(string name, string text, int below)
        {
            return new TextLabel
            {
                Name = name,
                Text = text,
                AutoSize = true,
                MaximumSize = new Size(_wrap, 0),
                Margin = new Padding(0, 0, 0, below)
            };
        }

        private static string Count(int count)
        {
            return count.ToString("N0", CultureInfo.CurrentCulture);
        }
    }
}
