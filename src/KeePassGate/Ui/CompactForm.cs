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
    /// **The numbers it shows are worked out before it opens**, by planning the compaction and
    /// applying it in memory, so that no dialog is shown over a compaction OK could not write.
    /// </remarks>
    public sealed class CompactForm : Form
    {
        /// <summary>The dialog's title.</summary>
        public const string Title = "Compact the store";

        /// <summary>
        /// The two sentences on what the compaction rests on, shown under the line that counts what
        /// it moves.
        /// </summary>
        public const string Consequence =
            "Nothing a client reaches changes. A copy of this database that has not taken this file in reads as "
            + "before, and a copy that lost a summary entry stays stopped.";

        /// <summary>
        /// The words the line counting what moves starts with, before its counts.
        /// </summary>
        public const string MovedStart = "Moved into a record of their own: ";

        internal CompactForm(int before, int after, int moved, int versions, int statements)
            : this(before, after, moved, versions, statements, null)
        {
        }

        /// <summary>The same, built at a font other than the system's, as a scaled display builds it.</summary>
        /// <param name="before">
        /// The approximate number of changes the store has room for at the press.
        /// </param>
        /// <param name="after">
        /// The approximate number of changes it has room for once compacted.
        /// </param>
        /// <param name="moved">
        /// The number of replaced summary entries whose names the compaction moves into its ledger.
        /// </param>
        /// <param name="versions">
        /// The number of replaced versions whose names it moves into its ledger.
        /// </param>
        /// <param name="statements">
        /// The number of statements of certificates taken away that it moves out of the summary
        /// entry into its ledger.
        /// </param>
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

            Padding = new Padding(LogicalToDeviceUnits(Spacing.Window));

            var wrap = TextRenderer.MeasureText(new string('M', 56), Font).Width;
            var gap = LogicalToDeviceUnits(Spacing.Gap);
            var layout = new FlowLayoutPanel
            {
                Name = "KpgCompactLayout",
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };

            layout.Controls.Add(ChooserParts.Line("KpgCompactRoom", RoomLine(before, after), null, gap, wrap));
            layout.Controls.Add(ChooserParts.Line("KpgCompactMoved", MovedLine(moved, versions, statements), null, gap, wrap));
            layout.Controls.Add(ChooserParts.Line("KpgCompactConsequence", Consequence, null, gap, wrap));

            var compact = new Button { Name = GateTab.CompactConfirmButtonName, Text = GateTab.CompactConfirmButtonText };
            var cancel = new Button { Name = GateTab.CompactCancelButtonName, Text = GateTab.CompactCancelButtonText };
            compact.Click += delegate { WindowHandlers.Run("Compact on the compaction's dialog could not be carried out", Compact); };
            cancel.Click += delegate { WindowHandlers.Run("Cancel on the compaction's dialog could not be carried out", Cancel); };

            layout.Controls.Add(ChooserParts.ButtonRow("KpgCompactButtonRow", compact, cancel, gap));
            Controls.Add(layout);

            // Compact is the default, and Escape cancels.
            AcceptButton = compact;
            CancelButton = cancel;
        }

        /// <summary>Whether the operator pressed Compact.</summary>
        public bool Compacted { get; private set; }

        /// <summary>The words the first line starts with, before its first count.</summary>
        public const string RoomStart = "Changes left in the store: about ";

        /// <summary>
        /// The first line: about how many changes the store has room for, and about how many once
        /// compacted, worded for any number.
        /// </summary>
        public static string RoomLine(int before, int after)
        {
            return RoomStart + Count(before) + ". After compacting: about " + Count(after) + ".";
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

        private static string Count(int count)
        {
            return count.ToString("N0", CultureInfo.CurrentCulture);
        }
    }
}
