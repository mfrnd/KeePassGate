using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The dialog the Store page's Former bins opens, `STORE.md` §619 and §636: every group that
    /// was the database's recycle bin and is out of every program's reach, each with a box to
    /// tick, and the press that holds a release of each ticked for the settings dialog's OK.
    /// </summary>
    /// <remarks>
    /// **A dialog of its own**, sized like the compaction's, so that a list of any length takes
    /// none of the tab's room. **Each group by its name and the first characters of its
    /// identifier**, since every bin KeePass makes has the same name; a group the tree no longer
    /// holds, deleted for good and recorded all the same, is listed as such, since a merge may
    /// bring it back.
    /// </remarks>
    public sealed class ReleaseBinsForm : Form
    {
        /// <summary>The dialog's title.</summary>
        public const string Title = "Former recycle bins";

        /// <summary>States above the list what a release does.</summary>
        public const string Consequence =
            "Each group stays out of every program's reach with what it holds. A group released is served again, "
            + "under the rules, once the settings dialog's OK writes it.";

        /// <summary>
        /// Shown in place of a group's name where the tree no longer holds the group.
        /// </summary>
        public const string Gone = "Not in this database";

        /// <summary>A group in the tree whose name is empty or blank.</summary>
        public const string Nameless = "Group without a name";

        /// <summary>
        /// The number of characters of its identifier that follow a group's name.
        /// </summary>
        public const int IdentifierShown = 8;

        private readonly int _wrap;
        private readonly IReadOnlyList<ReleaseBinRow> _rows;
        private readonly CheckedListBox _list;
        private readonly Button _release;

        internal ReleaseBinsForm(IReadOnlyList<ReleaseBinRow> rows)
            : this(rows, null)
        {
        }

        /// <summary>The same, built at a font other than the system's, as a scaled display builds it.</summary>
        /// <param name="rows">The former bins offered, in the order listed.</param>
        /// <param name="font">The font to build at, or null for the system's.</param>
        internal ReleaseBinsForm(IReadOnlyList<ReleaseBinRow> rows, Font font)
        {
            if (font != null)
            {
                Font = font;
            }

            _rows = (rows ?? Array.Empty<ReleaseBinRow>()).ToList();
            Name = GateTab.ReleaseBinsFormName;
            Text = Title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            int line;
            using (var prototype = font == null ? SystemFonts.DefaultFont : new Font(font, font.Style))
            {
                _wrap = TextRenderer.MeasureText(new string('M', 56), prototype).Width;
                line = TextRenderer.MeasureText("M", prototype).Height;
            }

            Padding = new Padding(LogicalToDeviceUnits(Spacing.Window));

            var layout = new FlowLayoutPanel
            {
                Name = "KpgReleaseBinsLayout",
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };

            layout.Controls.Add(new TextLabel
            {
                Name = "KpgReleaseBinsConsequence",
                Text = Consequence,
                AutoSize = true,
                MaximumSize = new Size(_wrap, 0),
                Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(Spacing.Gap))
            });

            // Room for eight rows, and a scroll bar past them, since a list is the one thing on
            // this dialog whose length nothing bounds.
            _list = new CheckedListBox
            {
                Name = GateTab.ReleaseBinsListName,
                CheckOnClick = true,
                IntegralHeight = true,
                Size = new Size(_wrap, (line + LogicalToDeviceUnits(Spacing.Tight)) * 8 + SystemInformation.Border3DSize.Height * 2),
                Margin = new Padding(0),
                AccessibleName = Title
            };

            foreach (var row in _rows)
            {
                _list.Items.Add(Named(row));
            }

            _list.ItemCheck += (sender, e) => WindowHandlers.Run(
                "a former recycle bin could not be ticked", () => _release.Enabled = Ticked(e.Index, e.NewValue).Count > 0);
            layout.Controls.Add(_list);

            var buttons = new FlowLayoutPanel
            {
                Name = "KpgReleaseBinsButtonRow",
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0, LogicalToDeviceUnits(Spacing.Gap), 0, 0),
                Anchor = AnchorStyles.Right
            };

            _release = new Button
            {
                Name = GateTab.ReleaseBinsConfirmButtonName,
                Text = GateTab.ReleaseBinsConfirmButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, LogicalToDeviceUnits(Spacing.Gap), 0),
                Enabled = false
            };

            var cancel = new Button
            {
                Name = GateTab.ReleaseBinsCancelButtonName,
                Text = GateTab.ReleaseBinsCancelButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            _release.Click += delegate { WindowHandlers.Run("Release on the dialog of former recycle bins could not be carried out", Release); };
            cancel.Click += delegate { WindowHandlers.Run("Cancel on the dialog of former recycle bins could not be carried out", Cancel); };

            buttons.Controls.Add(_release);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            // Enter reaches Release only once Release has the focus, and Escape cancels.
            CancelButton = cancel;
        }

        /// <summary>The groups the operator chose to release, by identifier; none until Release is pressed.</summary>
        public IReadOnlyList<string> Chosen { get; private set; } = Array.Empty<string>();

        /// <summary>
        /// A group as the list names it: its name, <see cref="Nameless"/> or <see cref="Gone"/>,
        /// and the first characters of its identifier.
        /// </summary>
        public static string Named(ReleaseBinRow row)
        {
            if (row == null)
            {
                throw new ArgumentNullException(nameof(row));
            }

            var name = row.Name == null ? Gone : Clipped.Name(row.Name);
            return (name.Length == 0 ? Nameless : name) + " (" + row.Group.Substring(0, IdentifierShown) + ")";
        }

        /// <summary>Ticks the row at this place, as a click on it does.</summary>
        public void Tick(int index)
        {
            _list.SetItemChecked(index, true);
        }

        /// <summary>Holds a release of each row ticked, exactly as the button does.</summary>
        public void Release()
        {
            Chosen = Ticked(-1, CheckState.Unchecked);
            if (Chosen.Count == 0)
            {
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Holds nothing, exactly as the button and Escape do.</summary>
        public void Cancel()
        {
            Chosen = Array.Empty<string>();
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>Kept out of screen captures when KeePass keeps its own windows out.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            WindowHandlers.Run("the dialog of former recycle bins could not be kept out of screen captures", () =>
            {
                base.OnHandleCreated(e);
                CaptureGuard.Apply(this);
            });
        }

        /// <summary>
        /// The groups ticked, the row at <paramref name="changing"/> taken as <paramref name="state"/>,
        /// since a box being ticked is not ticked yet while its event is raised; -1 for none.
        /// </summary>
        private IReadOnlyList<string> Ticked(int changing, CheckState state)
        {
            return Enumerable.Range(0, _rows.Count)
                .Where(index => index == changing ? state == CheckState.Checked : _list.GetItemChecked(index))
                .Select(index => _rows[index].Group)
                .ToList();
        }
    }

    /// <summary>A former recycle bin as the dialog lists it.</summary>
    public sealed class ReleaseBinRow
    {
        /// <summary>A group by its identifier, and its name, or null where the tree no longer holds it.</summary>
        public ReleaseBinRow(string group, string name)
        {
            if (group == null || group.Length < ReleaseBinsForm.IdentifierShown)
            {
                throw new ArgumentException("A former bin is a group by its identifier.", nameof(group));
            }

            Group = group;
            Name = name;
        }

        /// <summary>The group's identifier, 32 lowercase hexadecimal characters.</summary>
        public string Group { get; private set; }

        /// <summary>The group's name, or null where the tree no longer holds the group.</summary>
        public string Name { get; private set; }
    }
}
