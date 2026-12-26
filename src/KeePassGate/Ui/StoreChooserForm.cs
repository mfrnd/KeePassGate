using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Authority;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The dialog that asks which of several stores a database keeps, `STORE.md` §649.
    /// </summary>
    /// <remarks>
    /// Raised over KeePass's main window where records of the plugin's store stand under more than
    /// one store key, which serves nothing until somebody decides, as the authority chooser is
    /// raised where several authorities stand, and laid out as that dialog is, of the same parts,
    /// `ChooserParts`.
    ///
    /// - **A single list of stores and the details of the store selected.** Each store is named by the
    ///   first characters of its key's name, with what lets it be recognized: its authority, when
    ///   that was made, how many clients it admits, how many profile names and rules it holds,
    ///   how many entries count under it, and whether it can be kept. A store from outside holds
    ///   an authority or none, no client, no name and a few entries.
    /// - **Keeping takes a press**, as on the authority chooser: Enter reaches nothing, Escape
    ///   cancels, and Keep is an `ApproveButton`.
    /// - **Only a store the plugin may write can be kept.** A store it may not write is listed,
    ///   its row's state column naming the kind of refusal, and its tooltip and the line under the
    ///   list naming why.
    /// - **Copies that keep different stores are asked again**, which differs from the authority
    ///   chooser on purpose: there, two answers made apart retire every authority for good; here
    ///   they meet as a circle that a later answer settles.
    /// </remarks>
    public sealed class StoreChooserForm : Form
    {
        /// <summary>What happened, where the store is split.</summary>
        public const string SplitExplanation =
            "Records of the plugin's store stand under more than one store key, as a synchronize with a copy " +
            "that made a store of its own leaves them, or as the key of a store started again meets a key the " +
            "start set aside, brought back by a merge. Nothing is served until a store is kept.";

        /// <summary>What happened, where the store is whole and keys were set aside.</summary>
        public const string AsideExplanation =
            "Records of stores set aside stay in this database. Keeping a store set aside sets the store that " +
            "stands aside in its turn.";

        /// <summary>What keeping does, shown once and in full.</summary>
        public const string Consequence =
            "Keeping a store sets every other store key aside, in this copy and in every copy that takes the " +
            "file in: the clients those stores admitted stop working and pair again, and the rules, profile " +
            "names and revocations of those stores count for nothing. The entries stay in the database, passed over.";

        /// <summary>What answering on more than one copy does, shown before any of them is answered.</summary>
        public const string OneCopy =
            "Answer this on one copy of the database, and synchronize before answering on another: copies that " +
            "keep different stores are asked again once the copies meet, and nothing is served until then.";

        private const int FewestStoreRows = 2;
        private const int MostStoreRows = 5;
        private const int FewestClientRows = 3;
        private const int MostClientRows = 8;

        private static readonly string[] StoreColumns = { "Store", "Authority", "Created (UTC)", "Clients", "Profiles", "Rules", "Entries", "State" };
        private static readonly int[] StoreShares = { 3, 3, 4, 2, 2, 2, 2, 3 };
        private static readonly string[] ClientColumns = { "Client", "Profiles", "Admitted (UTC)", "Last request (UTC)" };
        private static readonly int[] ClientShares = { 3, 3, 4, 4 };

        private readonly StoreChoice _choice;
        private readonly Font _titleFont;
        private readonly Font _keyFont;
        private readonly int _wrap;
        private readonly ListView _stores;
        private readonly TextBox _key;
        private readonly Label _detail;
        private readonly ListView _clients;
        private readonly Button _keep;

        private string _chosen;
        private StoreOption _selected;

        public StoreChooserForm(StoreChoice choice, string databaseName)
            : this(choice, databaseName, null)
        {
        }

        /// <summary>
        /// The same, built at a font other than the system's, which is how a test stands in for a
        /// display that was scaled before the dialog was made, as the authority chooser's is.
        /// </summary>
        internal StoreChooserForm(StoreChoice choice, string databaseName, Font font)
        {
            if (choice == null)
            {
                throw new ArgumentNullException(nameof(choice));
            }

            if (font != null)
            {
                Font = font;
            }

            _choice = choice;

            Name = GateTab.StoreChooserFormName;
            Text = GateName.Full + ": choose a store";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            using (var prototype = font == null ? SystemFonts.DefaultFont : new Font(font, font.Style))
            {
                _titleFont = new Font(prototype, FontStyle.Bold);
                _wrap = TextRenderer.MeasureText(new string('M', 64), prototype).Width;
            }

            // Monospaced, because a key's name and a fingerprint are sixty-four characters
            // somebody compares against another screen.
            _keyFont = new Font(FontFamily.GenericMonospace, Font.Size, FontStyle.Regular);

            Padding = new Padding(LogicalToDeviceUnits(Spacing.Window));

            var layout = new FlowLayoutPanel
            {
                Name = "KpgStoreChooserLayout",
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill
            };

            var gap = LogicalToDeviceUnits(Spacing.Gap);
            var tight = LogicalToDeviceUnits(Spacing.Tight);
            layout.Controls.Add(ChooserParts.Line("KpgStoreChooserTitle", Title(choice, databaseName), _titleFont, gap, _wrap));
            layout.Controls.Add(ChooserParts.Line(
                "KpgStoreChooserExplanation", (choice.Split ? SplitExplanation : AsideExplanation) + " " + Consequence, null, gap, _wrap));
            layout.Controls.Add(ChooserParts.Line("KpgStoreChooserOneCopyLabel", OneCopy, null, gap, _wrap));

            layout.Controls.Add(ChooserParts.Line("KpgStoreChooserListLabel", GateTab.StoreChooserListLabel + ":", null, tight, _wrap));
            _stores = ChooserParts.NewList(GateTab.StoreChooserListName, GateTab.StoreChooserListLabel, _wrap);
            ChooserParts.AddColumns(_stores, StoreColumns, StoreShares, _wrap);
            _stores.ShowItemToolTips = true;
            foreach (var option in choice.Options)
            {
                var row = new ListViewItem(option.ShortName) { Tag = option, ToolTipText = Tooltips.Laid(RowTip(option)) };
                row.SubItems.Add(option.Authority);
                row.SubItems.Add(ChooserParts.Stamp(option.Created));
                row.SubItems.Add(option.ClientCount.ToString(CultureInfo.InvariantCulture));
                row.SubItems.Add(option.Profiles.Count.ToString(CultureInfo.InvariantCulture));
                row.SubItems.Add(option.Rules.ToString(CultureInfo.InvariantCulture));
                row.SubItems.Add(option.Entries.ToString(CultureInfo.InvariantCulture));
                row.SubItems.Add(option.State);
                _stores.Items.Add(row);
            }

            _stores.Height = ChooserParts.ListHeight(_stores, choice.Options.Count, FewestStoreRows, MostStoreRows);
            _stores.Margin = new Padding(0, 0, 0, gap);
            _stores.SelectedIndexChanged += delegate
            {
                WindowHandlers.Run("the store chooser could not show the store chosen", OnSelectionChanged);
            };
            layout.Controls.Add(_stores);

            layout.Controls.Add(ChooserParts.Line("KpgStoreChooserKeyBoxLabel", GateTab.StoreChooserKeyBoxLabel + ":", null, tight, _wrap));
            _key = new TextBox
            {
                Name = GateTab.StoreChooserKeyBoxName,
                AccessibleName = GateTab.StoreChooserKeyBoxLabel,
                ReadOnly = true,
                Multiline = true,
                Font = _keyFont,
                Width = _wrap,
                Height = (_keyFont.Height * 2) + (SystemInformation.BorderSize.Height * 4) + tight,
                Margin = new Padding(0, 0, 0, gap)
            };
            layout.Controls.Add(_key);

            _detail = ChooserParts.Line(GateTab.StoreChooserDetailLabelName, string.Empty, null, gap, _wrap);
            layout.Controls.Add(_detail);

            layout.Controls.Add(ChooserParts.Line("KpgStoreChooserClientListLabel", GateTab.StoreChooserClientListLabel + ":", null, tight, _wrap));
            _clients = ChooserParts.NewList(GateTab.StoreChooserClientListName, GateTab.StoreChooserClientListLabel, _wrap);
            ChooserParts.AddColumns(_clients, ClientColumns, ClientShares, _wrap);
            _clients.Height = ChooserParts.ListHeight(_clients, MostClients(choice), FewestClientRows, MostClientRows);
            _clients.Margin = new Padding(0);
            _clients.ShowItemToolTips = true;
            layout.Controls.Add(_clients);

            var footer = new TableLayoutPanel
            {
                Name = "KpgStoreChooserFooter",
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
                MinimumSize = new Size(_wrap, 0),
                Margin = new Padding(0, gap, 0, 0)
            };

            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var buttons = new FlowLayoutPanel
            {
                Name = "KpgStoreChooserButtonRow",
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = new Padding(0),
                Anchor = AnchorStyles.Right
            };

            var cancel = new Button
            {
                Name = GateTab.StoreChooserCancelButtonName,
                Text = GateTab.ChooserCancelButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, gap, 0)
            };

            _keep = new ApproveButton(GateTab.KeepStoreButtonName, GateTab.KeepStoreButtonText)
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            cancel.Click += delegate { WindowHandlers.Run("Cancel on the store chooser could not be carried out", Cancel); };
            _keep.Click += delegate { WindowHandlers.Run("Keep on the store chooser could not be carried out", Keep); };

            buttons.Controls.Add(cancel);
            buttons.Controls.Add(_keep);
            footer.Controls.Add(buttons, 1, 0);
            layout.Controls.Add(footer);

            Controls.Add(layout);

            // Escape cancels and Enter reaches nothing: keeping is a press, never a dismissal.
            CancelButton = cancel;

            var first = choice.Options.FirstOrDefault(option => option.CanKeep) ?? (choice.Options.Count > 0 ? choice.Options[0] : null);
            if (first != null)
            {
                Select(first.Name);
            }
            else
            {
                ShowSelected();
            }
        }

        /// <summary>The name of the store key the operator kept, or null when they kept none.</summary>
        public string Chosen
        {
            get { return _chosen; }
        }

        /// <summary>
        /// The heading, which names the database when it has a name, and counts the stores the
        /// list shows: over a split store each store that stands, and otherwise every store found.
        /// </summary>
        public static string Title(StoreChoice choice, string databaseName)
        {
            var what = string.IsNullOrEmpty(databaseName) ? "This database" : databaseName;
            var listed = choice == null ? 0 : choice.Options.Count;
            return what + " holds " + listed.ToString(CultureInfo.InvariantCulture) + " stores.";
        }

        /// <summary>
        /// The line under the list for a store that cannot be kept: why, once, as a sentence.
        /// </summary>
        public static string Detail(StoreOption option)
        {
            return "This store cannot be kept, since " + option.Problem + ".";
        }

        /// <summary>
        /// The text of a row's tooltip: the key's name as the log and the audit shorten it, the
        /// profiles, and why the store cannot be kept.
        /// </summary>
        public static string RowTip(StoreOption option)
        {
            var lines = new List<string> { "Store key " + CertificateDigest.Shorten(option.Name) };
            lines.AddRange(option.Profiles.Select(profile => "Profile " + profile));
            if (!option.CanKeep)
            {
                lines.Add(option.Problem);
            }

            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// Selects the store under this key, as clicking its row does. Public because a click
        /// needs a window on the screen and a test of what the dialog shows does not.
        /// </summary>
        public void Select(string keyName)
        {
            _selected = null;
            foreach (ListViewItem row in _stores.Items)
            {
                var option = (StoreOption)row.Tag;
                row.Selected = option.Name == keyName;
                if (row.Selected)
                {
                    _selected = option;
                }
            }

            ShowSelected();
        }

        /// <summary>The store whose details are shown, or null when none is selected.</summary>
        public StoreOption Selected()
        {
            return _selected;
        }

        /// <summary>Keeps the selected store, exactly as the button does, when it can be kept.</summary>
        public void Keep()
        {
            if (_selected == null || !_selected.CanKeep)
            {
                return;
            }

            _chosen = _selected.Name;
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>Keeps nothing, exactly as the button does.</summary>
        public void Cancel()
        {
            _chosen = null;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>Enter reaches nothing, wherever the focus is, as on the authority chooser.</summary>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            return WindowHandlers.Run("a key on the store chooser could not be handled", () =>
            {
                if ((keyData & (Keys.Alt | Keys.Control)) == Keys.None && (keyData & Keys.KeyCode) == Keys.Enter)
                {
                    return true;
                }

                return base.ProcessDialogKey(keyData);
            }, true);
        }

        /// <summary>
        /// Sizes both lists from what they report once they have window handles, before the dialog
        /// is centered and shown, as the authority chooser's are.
        /// </summary>
        protected override void OnLoad(EventArgs e)
        {
            WindowHandlers.Run("the store chooser could not be fitted to its lists", () =>
            {
                int header;
                int row;
                if (ChooserParts.RowMetrics(new[] { _stores, _clients }, out header, out row))
                {
                    ChooserParts.Fit(_stores, header, row, ChooserParts.RowsFor(_choice.Options.Count, FewestStoreRows, MostStoreRows));
                    ChooserParts.Fit(_clients, header, row, ChooserParts.RowsFor(MostClients(_choice), FewestClientRows, MostClientRows));
                }

                base.OnLoad(e);
            });
        }

        /// <summary>Kept out of screen captures when KeePass keeps its own windows out.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            WindowHandlers.Run("the store chooser could not be kept out of screen captures", () =>
            {
                base.OnHandleCreated(e);
                CaptureGuard.Apply(this);
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null)
                {
                    _titleFont.Dispose();
                }

                if (_keyFont != null)
                {
                    _keyFont.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private void OnSelectionChanged()
        {
            if (_stores.SelectedItems.Count == 0)
            {
                // A click between rows clears the list's selection. What was selected stays, so
                // Keep never keeps something other than what the details below describe.
                return;
            }

            _selected = (StoreOption)_stores.SelectedItems[0].Tag;
            ShowSelected();
        }

        private void ShowSelected()
        {
            var option = _selected;
            _key.Text = option == null ? string.Empty : CertificateDigest.Shorten(option.Name) + Environment.NewLine + (option.Fingerprint ?? string.Empty);
            _keep.Enabled = option != null && option.CanKeep;

            // Why this store cannot be kept, and nothing otherwise. The line is there either way,
            // so that selecting a row does not make the dialog jump.
            if (option != null && !option.CanKeep)
            {
                _detail.Text = Detail(option);
                _detail.ForeColor = Color.Firebrick;
            }
            else
            {
                _detail.Text = string.Empty;
                _detail.ForeColor = ForeColor;
            }

            _clients.BeginUpdate();
            try
            {
                _clients.Items.Clear();
                if (option == null)
                {
                    return;
                }

                foreach (var client in option.Clients)
                {
                    var whole = new List<string> { client.Name };
                    whole.AddRange(client.Profiles.Select(profile => "Profile " + profile));
                    var row = new ListViewItem(client.Name)
                    {
                        ToolTipText = Tooltips.Laid(string.Join(Environment.NewLine, whole))
                    };
                    row.SubItems.Add(string.Join(", ", client.Profiles));
                    row.SubItems.Add(Moments.OnScreen(client.Admitted));
                    row.SubItems.Add(AuthorityChooserForm.LastRequest(client, _choice.LastSeenKnown));
                    _clients.Items.Add(row);
                }
            }
            finally
            {
                _clients.EndUpdate();
            }
        }

        private static int MostClients(StoreChoice choice)
        {
            return choice.Options.Select(option => option.Clients.Count).DefaultIfEmpty(0).Max();
        }
    }
}
