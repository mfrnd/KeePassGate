using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Authority;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The row on an approval dialog that shows how long the certificate will last, and lets the
    /// operator change it before approving.
    /// </summary>
    /// <remarks>
    /// **The client proposes and the operator picks**, `CA.md` §207. The choices are the five
    /// presets `Lifetime` names, and the lifetime the client asked for when that is not one of
    /// them, as a choice of its own in its place by length. The lifetime asked for is marked, so
    /// the operator can see that the preselected choice came from the client rather than from the
    /// dialog; a client that asked for nothing has a year preselected, which is what every client
    /// was given before it could ask.
    ///
    /// **A list rather than a box to type into**, for the reason nothing on the grant editor is
    /// typed into: a number typed by hand is a lifetime nobody meant, and the ones worth giving
    /// are few. It drops down rather than standing open, because the dialog's room goes to the
    /// profiles and the answer here is one line.
    ///
    /// **Enter and Escape stay the dialog's.** A closed list does not take either key, so both
    /// still reach the refusal they reach everywhere else on the dialog; an open one takes them to
    /// pick or to close, as every list does, and the dialog is untouched until it is closed. **And
    /// nothing else typed on it closed changes it**: `SteadyChoice` takes no letter, digit or
    /// arrow until it is opened, so a stray key cannot lengthen what Approve issues.
    ///
    /// A control rather than something that builds one, so that the dialog's own control tree
    /// owns it and disposes it with everything else.
    /// </remarks>
    internal sealed class LifetimeChoice : TableLayoutPanel
    {
        /// <summary>The mark on the lifetime the client asked for.</summary>
        public const string AskedSuffix = " (asked)";

        /// <summary>The caption of the row, in front of the choice.</summary>
        public const string Caption = "The certificate lasts";

        /// <summary>The name UI automation reads for the row.</summary>
        internal const string Read = "Lifetime";

        private readonly IReadOnlyList<TimeSpan> _offered;
        private readonly ComboBox _box;

        /// <summary>The row, offering the presets and what the client asked for among them.</summary>
        /// <param name="asked">
        /// The lifetime the client asked for, or null when it asked for none.
        /// </param>
        /// <param name="font">The dialog's own, which every width here is measured in.</param>
        /// <param name="picked">
        /// The lifetime to open on where it differs from what the client asked for: what the
        /// operator picked on a dialog shown before for the same request. Null opens on the
        /// lifetime asked for.
        /// </param>
        public LifetimeChoice(TimeSpan? asked, Font font, TimeSpan? picked = null)
        {
            _offered = Offered(asked);

            Name = "KpgApprovalLifetimeRow";

            // A name of its own, since a part with none is read by the name of the part before it.
            AccessibleName = Read;
            Font = font;

            // Two columns, each anchored left and so centered on the row's height, which levels the
            // caption with the text inside the list rather than with its top edge.
            ColumnCount = 2;
            RowCount = 1;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            Margin = new Padding(0, LogicalToDeviceUnits(Spacing.Gap), 0, 0);

            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Controls.Add(
                new TextLabel
                {
                    Name = "KpgApprovalLifetimeCaption",
                    Text = Caption,
                    AutoSize = true,
                    Margin = new Padding(0, 0, LogicalToDeviceUnits(Spacing.Gap), 0),
                    Anchor = AnchorStyles.Left
                },
                0,
                0);

            _box = new SteadyChoice
            {
                Name = GateTab.ApprovalLifetimeName,
                AccessibleName = GateTab.ApprovalLifetimeLabel,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0),
                Anchor = AnchorStyles.Left
            };

            foreach (var lifetime in _offered)
            {
                _box.Items.Add(Listed(lifetime, asked));
            }

            _box.SelectedIndex = Preselected(_offered, picked ?? asked);

            // As wide as the longest choice and the arrow beside it, measured in the font the list
            // is drawn in, so no choice is cut at any display scaling.
            _box.Width = _box.Items.Cast<string>()
                             .Select(text => TextRenderer.MeasureText(text, font).Width)
                             .Max()
                         + SystemInformation.VerticalScrollBarWidth + LogicalToDeviceUnits(Spacing.Gap);

            Controls.Add(_box, 1, 0);
        }

        /// <summary>
        /// The lifetime chosen now, which approving gives the certificate. A year when nothing is
        /// chosen, as when nothing was asked for.
        /// </summary>
        public TimeSpan Chosen
        {
            get
            {
                var at = _box.SelectedIndex;
                return at < 0 ? Lifetime.Unasked : _offered[at];
            }
        }

        /// <summary>
        /// The lifetimes offered, shortest first: the presets, and what the client asked for when
        /// that is not one of them.
        /// </summary>
        public static IReadOnlyList<TimeSpan> Offered(TimeSpan? asked)
        {
            var offered = Lifetime.PresetDays.Select(days => TimeSpan.FromDays(days)).ToList();

            if (asked.HasValue && Lifetime.IsAllowed(asked.Value) && IndexOf(offered, asked.Value) < 0)
            {
                offered.Add(asked.Value);
                offered.Sort();
            }

            return offered;
        }

        /// <summary>
        /// The text of a choice: "30 days", and "30 days (asked)" for the lifetime asked for.
        /// </summary>
        public static string Listed(TimeSpan lifetime, TimeSpan? asked)
        {
            return Lifetime.Shown(lifetime) + (asked.HasValue && asked.Value == lifetime ? AskedSuffix : string.Empty);
        }

        /// <summary>The choice the dialog opens on: the lifetime given, or a year.</summary>
        public static int Preselected(IReadOnlyList<TimeSpan> offered, TimeSpan? asked)
        {
            var at = asked.HasValue ? IndexOf(offered, asked.Value) : -1;
            return at >= 0 ? at : IndexOf(offered, Lifetime.Unasked);
        }

        private static int IndexOf(IReadOnlyList<TimeSpan> offered, TimeSpan lifetime)
        {
            for (var at = 0; at < offered.Count; at++)
            {
                if (offered[at] == lifetime)
                {
                    return at;
                }
            }

            return -1;
        }
    }
}
