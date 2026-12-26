using System;
using System.Drawing;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The dialog the authority page's Seal store again opens, `STORE.md` §625: the reason the
    /// store stopped, the entries lost with the result sealing has for each, and a count of what
    /// the seal keeps; and the press that holds the seal for the settings dialog's OK.
    /// </summary>
    /// <remarks>
    /// **A dialog of its own**, since a list of losses does not fit the tab's room beside its
    /// sentences and its buttons. Its texts are <see cref="SealSummary"/>'s, and its list is built
    /// as the choosers' are, <see cref="ChooserParts"/>.
    ///
    /// **The two sentences about losses with no deletion record are on the dialog and never in a
    /// tooltip**: confirming over such a loss is the consequence that can make a security answer
    /// silently not hold, `STORE.md` §639 row 5.
    /// </remarks>
    public sealed class SealForm : Form
    {
        /// <summary>The dialog's title.</summary>
        public const string Title = "Seal the store again";

        /// <summary>The limit of the list, under it.</summary>
        public const string Limit = "Entries deleted without a deletion record are missing from this list.";

        /// <summary>The consequence of the press, under <see cref="Limit"/>.</summary>
        public const string Consequence =
            "Sealing accepts the current state, in this copy and in every copy synchronized with it.";

        private const int FewestRows = 3;
        private const int MostRows = 12;

        private static readonly string[] Columns = { "Entry", "Belongs to", "After sealing" };
        private static readonly int[] Shares = { 1, 1, 1 };

        private readonly ListView _list;

        internal SealForm(SealSummary summary)
            : this(summary, null)
        {
        }

        /// <summary>The same, built at a font other than the system's, as a scaled display builds it.</summary>
        internal SealForm(SealSummary summary, Font font)
        {
            if (font != null)
            {
                Font = font;
            }

            Name = GateTab.SealFormName;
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
                Name = "KpgSealLayout",
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };

            layout.Controls.Add(ChooserParts.Line("KpgSealReason", summary.Reason, null, gap, wrap));
            if (summary.Rows.Count == 0)
            {
                layout.Controls.Add(ChooserParts.Line("KpgSealOver", summary.Over, null, gap, wrap));
            }
            else
            {
                layout.Controls.Add(ChooserParts.Line("KpgSealOver", summary.Over, null, LogicalToDeviceUnits(Spacing.Tight), wrap));
                _list = ChooserParts.NewList(GateTab.SealListName, GateTab.SealListLabel, wrap);
                _list.ShowItemToolTips = true;
                _list.Margin = new Padding(0, 0, 0, gap);
                ChooserParts.AddColumns(_list, Columns, Shares, wrap);
                foreach (var row in summary.Rows)
                {
                    _list.Items.Add(new ListViewItem(new[] { row.Entry, row.BelongsTo, row.After }) { ToolTipText = row.Tip });
                }

                _list.Height = ChooserParts.ListHeight(_list, _list.Items.Count, FewestRows, MostRows);
                layout.Controls.Add(_list);
            }

            layout.Controls.Add(ChooserParts.Line("KpgSealLimit", Limit, null, gap, wrap));
            layout.Controls.Add(ChooserParts.Line("KpgSealConsequence", Consequence, null, gap, wrap));
            layout.Controls.Add(ChooserParts.Line(GateTab.SealKeptLabelName, summary.Kept, null, gap, wrap));

            // Held to the right edge of the widest line above.
            var buttons = new FlowLayoutPanel
            {
                Name = "KpgSealButtonRow",
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
                Anchor = AnchorStyles.Right
            };

            var seal = new Button
            {
                Name = GateTab.SealConfirmButtonName,
                Text = GateTab.SealConfirmButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, gap, 0)
            };

            var cancel = new Button
            {
                Name = GateTab.SealCancelButtonName,
                Text = GateTab.SealCancelButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            seal.Click += delegate { WindowHandlers.Run("Seal again on the seal's dialog could not be carried out", Seal); };
            cancel.Click += delegate { WindowHandlers.Run("Cancel on the seal's dialog could not be carried out", Cancel); };

            buttons.Controls.Add(seal);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            // Seal again is the default, and Escape cancels.
            AcceptButton = seal;
            CancelButton = cancel;
        }

        /// <summary>Whether the operator pressed Seal again.</summary>
        public bool Sealed { get; private set; }

        /// <summary>Holds the seal, exactly as the button does.</summary>
        public void Seal()
        {
            Sealed = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Holds nothing, exactly as the button and Escape do.</summary>
        public void Cancel()
        {
            Sealed = false;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>
        /// Sizes the list from what it reports once it has a window, before the dialog is centered
        /// and shown, as the authority chooser does and for its reason.
        /// </summary>
        protected override void OnLoad(EventArgs e)
        {
            WindowHandlers.Run("the seal's dialog could not be fitted to its list", () =>
            {
                int header;
                int row;
                if (_list != null && ChooserParts.RowMetrics(new[] { _list }, out header, out row))
                {
                    ChooserParts.Fit(_list, header, row, ChooserParts.RowsFor(_list.Items.Count, FewestRows, MostRows));
                }

                base.OnLoad(e);
            });
        }

        /// <summary>Kept out of screen captures when KeePass keeps its own windows out.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            WindowHandlers.Run("the seal's dialog could not be kept out of screen captures", () =>
            {
                base.OnHandleCreated(e);
                CaptureGuard.Apply(this);
            });
        }
    }
}
