using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;

namespace KeePassGate.Ui
{
    /// <summary>Which column groups the lines of the Assignments page.</summary>
    public enum AssignmentGrouping
    {
        /// <summary>A group for each client, its profiles under it.</summary>
        Client,

        /// <summary>A group for each profile, the clients holding it under it.</summary>
        Profile,
    }

    /// <summary>
    /// A request to bring the Assignments page forward at a group: a client by its client key, or
    /// a profile by its name.
    /// </summary>
    public sealed class AssignmentsAskedEventArgs : EventArgs
    {
        public AssignmentsAskedEventArgs(AssignmentGrouping grouping, string key)
        {
            Grouping = grouping;
            Key = key;
        }

        /// <summary>How the page is to be grouped.</summary>
        public AssignmentGrouping Grouping { get; private set; }

        /// <summary>The group to select: a client key, or a profile's name.</summary>
        public string Key { get; private set; }
    }

    /// <summary>One line of the Assignments page: a client, and a profile it holds.</summary>
    public sealed class AssignmentRow
    {
        public AssignmentRow(string clientKey, string client, string profile, bool removed, bool first, bool last)
        {
            ClientKey = clientKey;
            Client = client;
            Profile = profile;
            Removed = removed;
            First = first;
            Last = last;
        }

        /// <summary>The client's key, which is what a client group is kept by.</summary>
        public string ClientKey { get; private set; }

        /// <summary>
        /// What the page calls the client: its name, with the start of its client key where
        /// another client listed goes by the same name.
        /// </summary>
        public string Client { get; private set; }

        /// <summary>The profile, as the client's admission holds it.</summary>
        public string Profile { get; private set; }

        /// <summary>Whether the database no longer names the profile, so that it grants nothing.</summary>
        public bool Removed { get; private set; }

        /// <summary>Whether the line is the first of its group, the line that shows the group's key.</summary>
        public bool First { get; private set; }

        /// <summary>Whether the line is the last of its group, the line the group's rule is drawn under.</summary>
        public bool Last { get; private set; }

        /// <summary>The profile as the line shows it, marked where it is removed.</summary>
        public string ProfileText
        {
            get { return Removed ? Profile + ClientList.RemovedSuffix : Profile; }
        }
    }

    /// <summary>
    /// Every profile every admitted client holds, a line for each pair, grouped by client or by
    /// profile. Nothing on it changes anything.
    /// </summary>
    /// <remarks>
    /// **Read only**, because neither half of a pair is decided here: what a client holds is what
    /// the operator approved when it was admitted, at pairing or at a renewal, and the Clients
    /// page is where a client or a certificate is taken away; what a profile is, is the Profiles
    /// page's. This page reads the two together, which neither of those can show: the Clients page
    /// counts each certificate's profiles, and the Profiles page counts each profile's clients.
    ///
    /// **A group is kept by the client key, never by the name.** A name is the program's own
    /// choice and need not be unique, so two clients under one name are two groups, each named with
    /// the start of its client key, "agent (3f2a9c1e)", the way the Clients page tells them apart.
    ///
    /// **The group's key is on its first line only**, so that where one group ends is seen down
    /// the column, and a line is drawn under each group so that it is seen across it as well. What
    /// the empty cells leave out is kept for the pointer and for a screen reader: every line's
    /// tooltip and accessible name carry both halves of its pair.
    ///
    /// **Filled by the host from the same reading the Clients page is filled from**, through the
    /// buffer the KPG tab writes into, so it shows what the dialog's OK would apply: a client
    /// revoked or a certificate taken away on the Clients page, or a profile removed or added back
    /// on the Profiles page, is here as soon as this page comes forward.
    /// </remarks>
    public sealed class AssignmentList : UserControl
    {
        /// <summary>The control's name, which is what the tab and the tests find it by.</summary>
        public const string ControlName = "KpgAssignmentList";

        /// <summary>The grid's name.</summary>
        public const string ListName = "KpgAssignmentGrid";

        /// <summary>What a screen reader calls the grid.</summary>
        public const string ListLabel = "Profiles admitted clients hold";

        /// <summary>The line under the grid, by name.</summary>
        public const string NoteName = "KpgAssignmentNote";

        /// <summary>What the page states when no admitted client holds a profile.</summary>
        public const string EmptyText = "No admitted client holds a profile.";

        /// <summary>The heading of the clients' column.</summary>
        public const string ClientHeader = "Client";

        /// <summary>The heading of the profiles' column.</summary>
        public const string ProfileHeader = "Profile";

        /// <summary>The menu, by name.</summary>
        public const string MenuName = "KpgAssignmentMenu";

        /// <summary>What a screen reader calls the menu.</summary>
        public const string MenuLabel = "How the profiles admitted clients hold are grouped";

        public const string ByClientItemName = "KpgAssignmentsByClient";

        public const string ByProfileItemName = "KpgAssignmentsByProfile";

        public const string ReverseItemName = "KpgAssignmentsReverse";

        public const string ByClientText = "Group by &client";

        public const string ByProfileText = "Group by &profile";

        public const string ReverseText = "&Reverse order";

        /// <summary>What each heading shows under the pointer: the two ways to group from it.</summary>
        public static readonly string HeaderTip = Tooltips.Wrapped(
            "Click a heading to group by its column, and again to reverse the order. Shift+F10 or the "
            + "menu key on the list does the same from the keyboard.");

        private const int ClientColumn = 0;
        private const int ProfileColumn = 1;

        private readonly DataGridView _grid;
        private readonly Label _note;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _byClientItem;
        private readonly ToolStripMenuItem _byProfileItem;
        private readonly ToolStripMenuItem _reverseItem;

        // Every pair the last fill counted, in no order: the lines are made from it at every
        // grouping, so a change of grouping reads nothing again.
        private readonly List<Pair> _pairs = new List<Pair>();

        private readonly List<AssignmentRow> _rows = new List<AssignmentRow>();

        private AssignmentGrouping _grouping = AssignmentGrouping.Client;
        private bool _reversed;
        private bool _filling;

        // Whether the last thing filled in was the whole truth, as on the Clients page.
        private bool _readable = true;

        private ToolStripItem _chosen;

        public AssignmentList()
        {
            Name = ControlName;
            Dock = DockStyle.Fill;

            // The first thing on the page carries the gap under the strip, as on every page.
            Padding = new Padding(0, Spacing.Gap, 0, 0);

            _grid = BuildGrid();

            // **The keyboard's way to group is a menu on the list**, opened as the Clients page's
            // row menu is, with Shift and F10 or the menu key, and with the right button. A
            // heading of a `DataGridView` takes no focus, so a click on it is the pointer's
            // alone, and a button beside the list would take a line of a page that has none to
            // give. A menu takes no room at all, and holding nothing but its items it owns Enter
            // and Escape while it is open, so the dialog's OK and Cancel never see them.
            _menu = new ContextMenuStrip
            {
                Name = MenuName,
                AccessibleName = MenuLabel,
                ShowImageMargin = false,
                ShowCheckMargin = true
            };

            _byClientItem = new ToolStripMenuItem(ByClientText) { Name = ByClientItemName };
            _byProfileItem = new ToolStripMenuItem(ByProfileText) { Name = ByProfileItemName };
            _reverseItem = new ToolStripMenuItem(ReverseText) { Name = ReverseItemName };
            _menu.Items.Add(_byClientItem);
            _menu.Items.Add(_byProfileItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_reverseItem);

            // **A choice is acted on a message after the menu has closed**, as on the Clients
            // page's menu, for the reason given there: what each choice does refills the grid
            // underneath a menu that is still on screen. The menu is never disposed there, nor
            // closed by code; it goes with this list.
            _menu.ItemClicked += (sender, e) =>
                WindowHandlers.Run("the Assignments menu could not note the choice", () => _chosen = e.ClickedItem);
            _menu.Closed += (sender, e) =>
                WindowHandlers.Run("the Assignments menu could not be closed", OnMenuClosed);
            ((MenuGrid)_grid).MenuAsked = ShowMenu;

            // Under the grid rather than over it, as on the Clients page: an empty grid still has
            // its headings, which state what would be listed here.
            _note = new TextLabel
            {
                Name = NoteName,
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(0, Spacing.Gap, 0, 0),
                ForeColor = SystemColors.GrayText,
                Visible = false
            };

            // The filling control first, since docking is applied from the end of the collection
            // backwards. `OnLayout` keeps that order.
            Controls.Add(_grid);
            Controls.Add(_note);

            Glyphs();
            Tell();
        }

        /// <summary>The lines the page is showing, in order: what the tests read the page by.</summary>
        public IReadOnlyList<AssignmentRow> Rows
        {
            get { return _rows; }
        }

        /// <summary>Which column groups the lines.</summary>
        public AssignmentGrouping Grouping
        {
            get { return _grouping; }
        }

        /// <summary>Whether the groups are in reverse order.</summary>
        public bool Reversed
        {
            get { return _reversed; }
        }

        /// <summary>The line under the grid, or null where there is none.</summary>
        public string Stated
        {
            get { return _note.Text.Length > 0 ? _note.Text : null; }
        }

        /// <summary>The menu that groups the lines, for the tests that open it.</summary>
        internal ContextMenuStrip Menu
        {
            get { return _menu; }
        }

        /// <summary>
        /// Shows the pairs of a listing, replacing whatever is there, in the grouping and order
        /// already chosen, with the lines that were selected still selected.
        /// </summary>
        /// <remarks>
        /// **The clients the Clients page counts, and no other row it lists.** A client is listed
        /// here by an admission the listing admits under the authority served whose certificate
        /// gets in now: issued by that authority, for a client to present, begun and not ended,
        /// which is what every count of clients on the tab counts, the Profiles page's among them,
        /// so a double-click on a profile's count lists that many clients here. The Clients page
        /// also lists rows that count as no client, and none of them is here, because each admits
        /// nobody and so holds no profile that grants anything to anybody: an admission of an
        /// authority no longer served, whose record outlived it inert, a record that does not
        /// read and so names no profile, a certificate more than one admission names, a renewal
        /// that does not count, and a certificate the gate refuses on its own, not this
        /// authority's, not for client use, not yet valid or expired. A client that renewed holds
        /// the profiles of every certificate of its that gets in, under its one client key.
        /// </remarks>
        /// <param name="listing">The admissions, or null for none.</param>
        /// <param name="reaches">
        /// How far each admission's certificate gets with the gate before its admission is looked
        /// at, by admission key, as the Clients page is given it. A certificate with no answer is
        /// counted as no client, which is the side a count of clients errs on.
        /// </param>
        /// <param name="named">
        /// The profiles the database names, or null where that is not known, which marks nothing
        /// removed.
        /// </param>
        /// <param name="now">The moment the certificates' ends are judged at.</param>
        public void Fill(
            AdmissionListing listing, IDictionary<string, ClientReach> reaches, ICollection<string> named, DateTimeOffset now)
        {
            _readable = listing == null || listing.Complete;
            _pairs.Clear();

            if (listing != null)
            {
                var counted = listing.Records
                    .Where(record => record != null
                                     && record.ClientKey != null
                                     && listing.StandingOf(record) == AdmissionStanding.Admitted
                                     && Reaches(record, reaches)
                                     && !record.HasExpired(now))
                    .ToList();

                // Named as the Clients page names the client on its own row: by its certificate
                // admitted last, whether or not that certificate counts.
                var latest = listing.Records
                    .Where(record => record != null && record.ClientKey != null)
                    .GroupBy(record => record.ClientKey, StringComparer.Ordinal)
                    .ToDictionary(
                        client => client.Key,
                        client => client.OrderByDescending(record => record.Admitted).First(),
                        StringComparer.Ordinal);

                var held = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
                foreach (var record in counted)
                {
                    SortedSet<string> profiles;
                    if (!held.TryGetValue(record.ClientKey, out profiles))
                    {
                        profiles = new SortedSet<string>(StringComparer.Ordinal);
                        held[record.ClientKey] = profiles;
                    }

                    profiles.UnionWith(record.Profiles ?? Array.Empty<string>());
                }

                var listed = held.Where(client => client.Value.Count > 0).Select(client => client.Key).ToList();
                var names = listed.ToDictionary(key => key, key => ClientList.Describe(latest[key]), StringComparer.Ordinal);
                var shared = new HashSet<string>(
                    names.Values.GroupBy(name => name, StringComparer.Ordinal)
                        .Where(alike => alike.Count() > 1)
                        .Select(alike => alike.Key),
                    StringComparer.Ordinal);
                var shortened = ClientList.ShortKeys(listed);

                foreach (var key in listed)
                {
                    var name = shared.Contains(names[key]) ? names[key] + " (" + shortened[key] + ")" : names[key];
                    foreach (var profile in held[key])
                    {
                        _pairs.Add(new Pair(key, name, profile, named != null && !named.Contains(profile)));
                    }
                }
            }

            Redraw();
        }

        /// <summary>
        /// What a click on a heading does: groups by that heading's column, or, where that column
        /// groups already, reverses the order of the groups.
        /// </summary>
        /// <remarks>
        /// Public, like the commands of the other pages, because a click on a heading of a form
        /// nobody showed reaches nothing: what the tests reach is the decision.
        /// </remarks>
        public void GroupBy(AssignmentGrouping grouping)
        {
            if (grouping == _grouping)
            {
                _reversed = !_reversed;
            }
            else
            {
                _grouping = grouping;
                _reversed = false;
            }

            Redraw();
        }

        /// <summary>
        /// Groups by a column, the groups in their own order, and selects a group, brought into
        /// view: what a double-click on a count on the Clients or the Profiles page opens. Where the
        /// list already groups by that column, the order stays as the operator left it. A group
        /// the list does not hold selects nothing.
        /// </summary>
        /// <param name="grouping">The column to group by.</param>
        /// <param name="key">The group: a client key, or a profile's name.</param>
        public void SelectGroup(AssignmentGrouping grouping, string key)
        {
            if (grouping != _grouping)
            {
                _grouping = grouping;
                _reversed = false;
            }

            Redraw();

            var lines = new List<int>();
            for (var at = 0; at < _rows.Count; at++)
            {
                if (string.Equals(GroupKey(_rows[at]), key, StringComparison.Ordinal))
                {
                    lines.Add(at);
                }
            }

            Select(lines, -1, true);
        }

        /// <summary>The lines selected, by their place in the list, in order.</summary>
        public IReadOnlyList<int> SelectedLines
        {
            get
            {
                return _grid.SelectedRows.Cast<DataGridViewRow>()
                    .Select(row => row.Index)
                    .OrderBy(index => index)
                    .ToList();
            }
        }

        /// <summary>
        /// Puts the list, then the line under it, back in the order docking reads, for the reason
        /// `ClientList.OnLayout` gives.
        /// </summary>
        protected override void OnLayout(LayoutEventArgs e)
        {
            WindowHandlers.Run("the Assignments page could not be laid out", () =>
            {
                var order = new Control[] { _grid, _note };
                for (var at = 0; at < order.Length; at++)
                {
                    var child = order[at];
                    if (child != null && child.Parent == this && Controls.GetChildIndex(child) != at)
                    {
                        Controls.SetChildIndex(child, at);
                    }
                }

                base.OnLayout(e);
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // Not in `Controls`, so nothing else would: a menu is a window of its own.
                _menu.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>Whether the gate's answer about a certificate before its dates is that it gets that far.</summary>
        private static bool Reaches(AdmissionRecord record, IDictionary<string, ClientReach> reaches)
        {
            ClientReach reach;
            return reaches != null && reaches.TryGetValue(record.AdmissionKey, out reach) && reach == ClientReach.Reaches;
        }

        /// <summary>The key of the group a line is in, in the grouping in force.</summary>
        private string GroupKey(AssignmentRow row)
        {
            return _grouping == AssignmentGrouping.Client ? row.ClientKey : row.Profile;
        }

        /// <summary>
        /// The lines in the grouping and order in force, the selection kept by pair across the
        /// refill.
        /// </summary>
        /// <remarks>
        /// **The groups are ordered by the key they show, and the lines within a group by the other
        /// column, always from the start**: reversing turns the groups round and leaves each group
        /// reading downward as it did, since what the operator reverses is the column the groups are
        /// kept by. Ordinal, as the Profiles page orders its names, so an order never depends on
        /// the culture of the computer showing it. Two clients sharing a name are ordered by their
        /// client keys, which is the order their key starts show.
        /// </remarks>
        private void Redraw()
        {
            var kept = new HashSet<Tuple<string, string>>(
                SelectedLines.Where(at => at < _rows.Count).Select(at => PairOf(_rows[at])));
            var current = _grid.CurrentCell == null || _grid.CurrentCell.RowIndex >= _rows.Count
                ? null
                : PairOf(_rows[_grid.CurrentCell.RowIndex]);

            // Each pair under its client, or under its profile, the lines of a group ordered by
            // the other column: a client's profiles by name, and a profile's clients by the name
            // they are shown with and then by client key.
            var byClient = _grouping == AssignmentGrouping.Client;
            var groups = _pairs
                .GroupBy(pair => byClient ? pair.ClientKey : pair.Profile, StringComparer.Ordinal)
                .Select(group => byClient
                    ? group.OrderBy(pair => pair.Profile, StringComparer.Ordinal).ToList()
                    : group.OrderBy(pair => pair.Client, StringComparer.Ordinal)
                           .ThenBy(pair => pair.ClientKey, StringComparer.Ordinal).ToList())
                .OrderBy(group => byClient ? group[0].Client : group[0].Profile, StringComparer.Ordinal)
                .ThenBy(group => byClient ? group[0].ClientKey : string.Empty, StringComparer.Ordinal)
                .ToList();
            if (_reversed)
            {
                groups.Reverse();
            }

            _rows.Clear();
            foreach (var group in groups)
            {
                for (var at = 0; at < group.Count; at++)
                {
                    var pair = group[at];
                    _rows.Add(new AssignmentRow(
                        pair.ClientKey, pair.Client, pair.Profile, pair.Removed, at == 0, at == group.Count - 1));
                }
            }

            _filling = true;
            try
            {
                _grid.Rows.Clear();
                foreach (var row in _rows)
                {
                    var at = _grid.Rows.Add(Cells(row));
                    Mark(_grid.Rows[at], row);
                }

                // The lines that were selected, by pair, wherever the refill put them. A list
                // where nothing was is left as the grid leaves a list it is given.
                if (kept.Count > 0 || current != null)
                {
                    var selected = new List<int>();
                    var currentAt = -1;
                    for (var at = 0; at < _rows.Count; at++)
                    {
                        var pair = PairOf(_rows[at]);
                        if (kept.Contains(pair))
                        {
                            selected.Add(at);
                        }

                        if (current != null && pair.Equals(current))
                        {
                            currentAt = at;
                        }
                    }

                    Select(selected, currentAt, false);
                }
            }
            finally
            {
                _filling = false;
            }

            Glyphs();
            Tell();
        }

        /// <summary>
        /// Selects these lines, <paramref name="current"/> or else the first of them the current
        /// line, or no line where there are none.
        /// </summary>
        /// <param name="lines">The lines, in order.</param>
        /// <param name="current">The line to make current, or -1 for the first of them.</param>
        /// <param name="reveal">
        /// Whether to bring the lines into view from the first of them, as a group asked for is,
        /// where they are not all in view already.
        /// </param>
        private void Select(IList<int> lines, int current, bool reveal)
        {
            try
            {
                if (lines.Count == 0)
                {
                    _grid.CurrentCell = null;
                    _grid.ClearSelection();
                    return;
                }

                // The current cell first, which a grid selects on its own and scrolls to.
                _grid.CurrentCell = _grid.Rows[current >= 0 ? current : lines[0]].Cells[ClientColumn];
                _grid.ClearSelection();
                foreach (var at in lines)
                {
                    _grid.Rows[at].Selected = true;
                }

                // The group from its first line, where any of it is out of view: a group running
                // off the bottom of the list is a group whose end is a guess.
                if (reveal && _grid.IsHandleCreated)
                {
                    var top = _grid.FirstDisplayedScrollingRowIndex;
                    var shown = _grid.DisplayedRowCount(false);
                    if (top < 0 || lines[0] < top || lines[lines.Count - 1] >= top + shown)
                    {
                        _grid.FirstDisplayedScrollingRowIndex = lines[0];
                    }
                }
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                // A grid that will not scroll still holds the selection, and a selection out of view
                // is less than was asked and nothing worse.
            }
        }

        /// <summary>What a line shows: the group's key on its first line alone.</summary>
        private object[] Cells(AssignmentRow row)
        {
            if (_grouping == AssignmentGrouping.Client)
            {
                return new object[] { row.First ? row.Client : string.Empty, row.ProfileText };
            }

            return new object[] { row.Client, row.First ? row.ProfileText : string.Empty };
        }

        /// <summary>
        /// A line's tooltip and accessible name, both halves of its pair whichever cell is empty,
        /// and a removed profile dimmed where it is shown.
        /// </summary>
        /// <remarks>
        /// The tooltip is laid out a fact to a line, the client key whole on a line of its own, as
        /// on the Clients page, since sixty-four characters have no space to fold at.
        /// </remarks>
        private void Mark(DataGridViewRow row, AssignmentRow line)
        {
            var tip = Tooltips.Laid(string.Join(Environment.NewLine, new[]
            {
                line.Client,
                "Profile " + line.ProfileText,
                "Client key " + line.ClientKey
            }));

            foreach (DataGridViewCell cell in row.Cells)
            {
                cell.ToolTipText = tip;
            }

            var spoken = row as SpokenRow;
            if (spoken != null)
            {
                spoken.Spoken = _grouping == AssignmentGrouping.Client
                    ? line.Client + ", " + line.ProfileText
                    : line.ProfileText + ", " + line.Client;
            }

            if (line.Removed)
            {
                // Gray on the selection's blue is barely there, so a selected line dims to a light
                // shade of its own background instead, as the Clients page dimmed it.
                var profile = row.Cells[ProfileColumn].Style;
                profile.ForeColor = SystemColors.GrayText;
                profile.SelectionForeColor = ControlPaint.Light(_grid.DefaultCellStyle.SelectionBackColor);
            }
        }

        /// <summary>The pair a line is of, which is what the selection is kept by.</summary>
        private static Tuple<string, string> PairOf(AssignmentRow row)
        {
            return Tuple.Create(row.ClientKey, row.Profile);
        }

        /// <summary>The heading of the column that groups carries the order's arrow, and the other none.</summary>
        private void Glyphs()
        {
            var order = _reversed ? SortOrder.Descending : SortOrder.Ascending;
            _grid.Columns[ClientColumn].HeaderCell.SortGlyphDirection =
                _grouping == AssignmentGrouping.Client ? order : SortOrder.None;
            _grid.Columns[ProfileColumn].HeaderCell.SortGlyphDirection =
                _grouping == AssignmentGrouping.Profile ? order : SortOrder.None;
        }

        /// <summary>The one line under the grid, where there is something to state.</summary>
        private void Tell()
        {
            var text = !_readable ? ClientList.UnreadableText : _rows.Count == 0 ? EmptyText : string.Empty;
            _note.Text = text;
            _note.Visible = text.Length > 0;
        }

        private DataGridView BuildGrid()
        {
            var grid = new MenuGrid("a message to the Assignments list could not be handled")
            {
                Name = ListName,
                RowTemplate = new SpokenRow(),
                AccessibleName = ListLabel,
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                ReadOnly = true,
                RowHeadersVisible = false,

                // A group is several lines, and the group a double-click opens the page at is
                // selected whole.
                MultiSelect = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackgroundColor = SystemColors.Window,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,

                // **No line between the lines of a group**, so that the line drawn under each group
                // is the only line across the list and a group reads as a block. The line between
                // the two columns stays.
                CellBorderStyle = DataGridViewCellBorderStyle.SingleVertical,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
            };

            // Nothing wraps: a name or a profile is one value, and a value cut by its column ends in an
            // ellipsis, with the line's tooltip holding it whole.
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

            // Both halves of a pair are as long as somebody made them, so the two share the width.
            grid.Columns.Add(Column(ClientHeader));
            grid.Columns.Add(Column(ProfileHeader));

            grid.ColumnHeaderMouseClick += (sender, e) =>
                WindowHandlers.Run("a click on a heading of the Assignments list could not be carried out", () =>
                {
                    if (e.Button == MouseButtons.Left && !_filling)
                    {
                        GroupBy(e.ColumnIndex == ClientColumn ? AssignmentGrouping.Client : AssignmentGrouping.Profile);
                    }
                });
            grid.RowPostPaint += (sender, e) =>
                WindowHandlers.Run("a line of the Assignments list could not be drawn", () => DrawGroupLine(e));

            return grid;
        }

        private static DataGridViewTextBoxColumn Column(string header)
        {
            var column = new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,

                // Programmatic, so that the heading carries the arrow of the order in force and a
                // click on it is this list's to answer: the grid sorting a column on its own would
                // sort the empty cells of a group's later lines apart from their group.
                SortMode = DataGridViewColumnSortMode.Programmatic,
                ReadOnly = true,
                ToolTipText = HeaderTip
            };
            column.HeaderCell.Style.WrapMode = DataGridViewTriState.False;
            return column;
        }

        /// <summary>
        /// Draws the line under each group, across the bottom of every group's last line, in the
        /// grid's own color.
        /// </summary>
        /// <remarks>
        /// **Under the last line rather than over the first**, so that the list's last group is
        /// closed like the others: the grids on the other pages draw a line under every row, the
        /// last one included, and a line drawn only between groups left the line between the two
        /// columns ending in the air under the last of them.
        /// </remarks>
        private void DrawGroupLine(DataGridViewRowPostPaintEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count || !_rows[e.RowIndex].Last)
            {
                return;
            }

            using (var pen = new Pen(_grid.GridColor))
            {
                var bottom = e.RowBounds.Bottom - 1;
                e.Graphics.DrawLine(pen, e.RowBounds.Left, bottom, e.RowBounds.Right - 1, bottom);
            }
        }

        /// <summary>
        /// Opens the menu: at the pointer where it asked, else under the current line, or under
        /// the headings where there is none.
        /// </summary>
        private void ShowMenu(Point? screen)
        {
            if (_filling || _menu.Visible)
            {
                return;
            }

            try
            {
                Point at;
                if (screen.HasValue)
                {
                    at = _grid.PointToClient(screen.Value);
                }
                else
                {
                    var row = _grid.CurrentCell == null ? -1 : _grid.CurrentCell.RowIndex;
                    var cell = row < 0 ? Rectangle.Empty : _grid.GetCellDisplayRectangle(ClientColumn, row, false);
                    at = cell.IsEmpty ? new Point(0, _grid.ColumnHeadersHeight) : new Point(cell.Left, cell.Bottom);
                }

                _byClientItem.Checked = _grouping == AssignmentGrouping.Client;
                _byProfileItem.Checked = _grouping == AssignmentGrouping.Profile;
                _reverseItem.Checked = _reversed;

                _chosen = null;
                _menu.Show(_grid, at);

                // From the keyboard, the grouping not in force is highlighted, so that Enter
                // switches to it: switching is what the menu is opened for.
                if (!screen.HasValue)
                {
                    (_grouping == AssignmentGrouping.Client ? _byProfileItem : _byClientItem).Select();
                }
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                // A menu that would not open changes nothing, and the headings still group.
            }
        }

        /// <summary>
        /// Acts on what was chosen, a message after the menu closed: a grouping not in force groups
        /// by it, the grouping in force leaves the list as it is, and Reverse order reverses it.
        /// </summary>
        private void OnMenuClosed()
        {
            var chosen = _chosen;
            _chosen = null;

            AssignmentGrouping? grouping = chosen == _byClientItem
                ? AssignmentGrouping.Client
                : chosen == _byProfileItem ? AssignmentGrouping.Profile : (AssignmentGrouping?)null;
            if (chosen != _reverseItem && (grouping == null || grouping == _grouping))
            {
                return;
            }

            Action work = () => WindowHandlers.Run("a choice from the Assignments menu could not be carried out", () =>
            {
                try
                {
                    GroupBy(grouping ?? _grouping);
                }
                catch (Exception error) when (Expected.OfUserInterface(error))
                {
                    // Nothing was written, and the list is as it was or regrouped.
                }
            });

            if (!IsHandleCreated || IsDisposed)
            {
                work();
                return;
            }

            try
            {
                BeginInvoke(work);
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                // The list stays as it was.
            }
        }

        /// <summary>A client and a profile it holds, before the lines are made of them.</summary>
        private sealed class Pair
        {
            public Pair(string clientKey, string client, string profile, bool removed)
            {
                ClientKey = clientKey;
                Client = client;
                Profile = profile;
                Removed = removed;
            }

            public string ClientKey { get; }

            public string Client { get; }

            public string Profile { get; }

            public bool Removed { get; }
        }

        /// <summary>
        /// A line that tells UI automation both halves of its pair as its name, the group's key
        /// first, whichever cell is empty.
        /// </summary>
        private sealed class SpokenRow : DataGridViewRow
        {
            public string Spoken { get; set; }

            public override object Clone()
            {
                var clone = (SpokenRow)base.Clone();
                clone.Spoken = Spoken;
                return clone;
            }

            protected override AccessibleObject CreateAccessibilityInstance()
            {
                return new Named(this);
            }

            private sealed class Named : DataGridViewRowAccessibleObject
            {
                private readonly SpokenRow _row;

                public Named(SpokenRow row)
                    : base(row)
                {
                    _row = row;
                }

                public override string Name
                {
                    get { return _row.Spoken ?? base.Name; }
                }
            }
        }
    }
}
