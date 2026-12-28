using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Store;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The Store page of the KPG tab, `STORE.md` §636 and §643: how much room the store of the
    /// database has, what it holds, and Compact store.
    /// </summary>
    /// <remarks>
    /// **A headline, a table and the button, as the Certificate Authority page is drawn**, and
    /// every explanation in a tooltip: the headline names how full the store is, the share at
    /// which it compacts itself and what a full store costs, or that its next write compacts it
    /// first where its names have reached that share, or the state where it is held back or a
    /// compaction gives it no room; the table counts the changes left and what the store holds; and the button's tooltip states what Compact store does. A
    /// line under the table appears only where the press is off, since a button that is off shows
    /// no tooltip, and under a stopped store whose seal the Certificate Authority page offers. A
    /// store that takes no write shows no table, as the Certificate Authority page does under the
    /// same state, and names a press only where the tab offers it.
    ///
    /// **The press is withheld wherever its write would not be taken or would not leave the store
    /// whole with room**, `CompactActs.Withheld`: a store that is not whole, a store with nothing
    /// to compact, a store whose compaction would leave no entry holding the store key, and a
    /// store the compaction would leave full, as a store with no item left. **A full store is
    /// frozen, `STORE.md` §643, and the press reaches it**: its ledger takes the names of the
    /// summary entry, which is what the store lacks room for where it lacks room for names, and
    /// which the next write of the plugin's own takes as well, so such a store is headed by how
    /// full it is and that its next write compacts it first, <see cref="CompactsHelp"/>.
    ///
    /// **Asked of the store the compaction is composed over at OK**, and not of the store as the
    /// acts held leave it, `IPendingChanges.ReadCompactionGround`: the table shows the store as OK
    /// would leave it, and the press is offered where OK would write a compaction for it.
    ///
    /// The panel draws what <see cref="Of"/> composes and nothing else, and it is the Certificate
    /// Authority page's owner that reads the store and fits the labels to the page's width.
    /// </remarks>
    public sealed class StorePanel : FlowLayoutPanel
    {
        /// <summary>The headline where the database holds no store key.</summary>
        public const string NoStoreHeadline = "This database has no store yet.";

        /// <summary>The headline where the store could not be read at all.</summary>
        public const string UnreadHeadline = "The store of this database could not be read.";

        /// <summary>
        /// The tooltip of a headline that names how full the store is,
        /// `AuthorityDescription.Fullness`.
        /// </summary>
        public const string WholeHelp = "Nothing of the store is missing or damaged, and its next write has room.";

        /// <summary>
        /// The tooltip of a headline that names how full the store is, where its next write
        /// compacts it first, `StoreRoom.CompactsFirst`. That includes a store full for want of
        /// names, or of items a compaction moves, whose next write has room only once compacted.
        /// </summary>
        public const string CompactsHelp =
            "Nothing of the store is missing or damaged. Its next write compacts it first, as Compact store does, and has room after that.";

        /// <summary>The headline of a store a compaction gives no room, `STORE.md` §643 and §656.</summary>
        public const string FullHeadline = "The store is full, and takes no write that needs room.";

        /// <summary>
        /// The tooltip of <see cref="FullHeadline"/>, which explains the cost, `STORE.md` §656. It
        /// names what needs room in the words of the table's rows: an item more, which a compaction
        /// keeps.
        /// </summary>
        public const string FullHelp =
            "Pairings, renewals and certificates a client gives up are refused until the store has room, and a certificate given up stays admitted. "
            + "Every other request is served. A press of this tab is refused where its write needs an item more.";

        /// <summary>The line under a stopped store whose seal the Certificate Authority page offers.</summary>
        public const string SealLine = "Seal store again, on the Certificate Authority page, lifts the stop.";

        /// <summary>The line where the press has nothing to do.</summary>
        public const string NothingLine = "Nothing to compact.";

        /// <summary>The line where the compaction's write would leave no entry holding the store key.</summary>
        public const string KeyLine = "Compacting would leave no entry holding the store key.";

        /// <summary>
        /// KeePass's own default of history items kept of each entry, which the store's
        /// measurements assumed, `STORE.md` §622: a database that keeps fewer is stated on the page.
        /// </summary>
        public const int HistoryDefault = 10;

        /// <summary>The line under the headline where the database keeps no history at all.</summary>
        public const string NoHistoryLine =
            "This database keeps no history, so a record whose content is edited by hand stops the store at once.";

        /// <summary>
        /// The first sentence of either history line's tooltip, which explains by which version a
        /// record edited by hand counts, `STORE.md` §622.
        /// </summary>
        public const string HistoryReason =
            "A record whose content was edited by hand counts by the version the plugin wrote, which KeePass keeps in the entry's history.";

        /// <summary>
        /// The last sentence of either history line's tooltip, which names the place where the
        /// limit is set.
        /// </summary>
        public const string HistoryWhere =
            "The limit is under Automatic entry history maintenance, on the Advanced tab of this dialog.";

        /// <summary>The name of each row of the table, in the order shown.</summary>
        public static readonly IReadOnlyList<string> RowNames = new[]
        {
            "Changes left",
            "Replaced entries",
            "Replaced versions",
            "Items",
            "Entries",
            PassedOverName,
            "Deletion records",
            "Store keys",
        };

        /// <summary>
        /// The tooltip of each row, which explains its count, in the order of
        /// <see cref="RowNames"/>. For the row of the entries passed over, this is the first line,
        /// under which the entries are named, <see cref="PassedOverHelp"/>.
        /// </summary>
        public static readonly IReadOnlyList<string> RowHelp = new[]
        {
            "About how many more changes fit before the store is full.",
            "Summary entries the next summary entry of the store names as replaced. Compact store moves their names into a record of their own.",
            "Versions of rules and of answers to renewals that versions in force name as replaced, where no earlier compaction moved their names. Compact store moves their names into a record of their own.",
            "Items the next summary entry of the store holds, of the most a summary entry has names for. Compact store moves the statements of certificates taken away into a record of their own and keeps every other item.",
            "Entries of the database that hold the store's strings.",
            PassedOverFirst,
            "Deletion records the database holds, which KeePass keeps for good.",
            "Store keys found in the database, and of them how many a keep or a start set aside. The entries of the stores set aside stay, passed over.",
        };

        /// <summary>
        /// The row counting the entries the reading passes over, `STORE.md` §621, §636 and §649,
        /// shown only where there are any.
        /// </summary>
        public const string PassedOverName = "Passed over";

        /// <summary>The first line of that row's tooltip, above the entries it names.</summary>
        public const string PassedOverFirst =
            "Entries that carry KeePassGate strings and are not the store's grant nothing and take nothing away.";

        /// <summary>
        /// The number of entries passed over that the row's tooltip names. The rest are counted on
        /// a line of their own, so that the tooltip stays a shape the eye can take in.
        /// </summary>
        public const int PassedOverNamed = 20;

        private readonly ToolTip _tips = Tooltips.New();
        private readonly Label _headline;
        private readonly Label _history;
        private readonly TableLayoutPanel _table;
        private readonly FlowLayoutPanel _facts;

        // Whether the page drawn last shows its table, which `Visible` does not answer while the
        // page is not on screen.
        private bool _tableShown;
        private readonly Label _line;
        private readonly Button _compact;
        private readonly Button _choose;
        private readonly Button _release;

        /// <summary>
        /// A page that runs <paramref name="compact"/> when Compact store is pressed,
        /// <paramref name="choose"/> when Choose store is, and <paramref name="release"/> when
        /// Former bins is.
        /// </summary>
        public StorePanel(Action compact, Action choose, Action release = null)
        {
            Name = "KpgStoreColumn";
            Dock = DockStyle.Fill;
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            AutoScroll = false;

            // Air above as well as below, as the Certificate Authority page's first line has.
            _headline = NewText(GateTab.StoreHeadlineName, new Padding(0, Spacing.Gap, 0, Spacing.Gap));

            // About the database rather than the store, so shown whatever the store's state, and
            // only where the database keeps little or no history: beside the table, in the room
            // the table leaves to its right, so that the page grows no taller for it, and under
            // the headline where there is no table, `FitBeside`.
            _history = NewText(GateTab.StoreHistoryName, new Padding(0, 0, 0, Spacing.Gap));
            _history.Visible = false;

            _table = new TableLayoutPanel
            {
                Name = GateTab.StoreTableName,
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows,
                Margin = new Padding(0, 0, 0, Spacing.Gap)
            };

            _table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _line = NewText(GateTab.StoreLineName, new Padding(0, 0, 0, Spacing.Gap));

            _compact = new Button
            {
                Name = GateTab.CompactButtonName,
                Text = GateTab.CompactButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };

            _compact.Click += (sender, e) => WindowHandlers.Run(
                "\"" + GateTab.CompactButtonText + "\" on the KPG tab could not be carried out", () =>
                {
                    if (compact != null)
                    {
                        compact();
                    }
                });
            Tooltips.Set(_tips, _compact, GateTab.CompactButtonHelp);

            // Beside Compact store, wherever more than one store key is found over a whole store,
            // `STORE.md` §649: the other store kept later.
            _choose = new Button
            {
                Name = GateTab.ChooseStoreButtonName,
                Text = GateTab.ChooseStoreButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(Spacing.Gap, 0, 0, 0),
                Visible = false
            };

            _choose.Click += (sender, e) => WindowHandlers.Run(
                "\"" + GateTab.ChooseStoreButtonText + "\" on the KPG tab could not be carried out", () =>
                {
                    if (choose != null)
                    {
                        choose();
                    }
                });
            Tooltips.Set(_tips, _choose, GateTab.ChooseStoreButtonHelp);

            // Beside the others, wherever the store holds a former recycle bin out of reach,
            // `STORE.md` §619: the bins listed, and a release held for OK.
            _release = new Button
            {
                Name = GateTab.ReleaseBinsButtonName,
                Text = GateTab.ReleaseBinsButtonText,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(Spacing.Gap, 0, 0, 0),
                Visible = false
            };

            _release.Click += (sender, e) => WindowHandlers.Run(
                "\"" + GateTab.ReleaseBinsButtonText + "\" on the KPG tab could not be carried out", () =>
                {
                    if (release != null)
                    {
                        release();
                    }
                });
            Tooltips.Set(_tips, _release, GateTab.ReleaseBinsButtonHelp);

            var buttons = new FlowLayoutPanel
            {
                Name = GateTab.StoreButtonRowName,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };
            buttons.Controls.Add(_compact);
            buttons.Controls.Add(_choose);
            buttons.Controls.Add(_release);

            _facts = new FlowLayoutPanel
            {
                Name = GateTab.StoreFactsName,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };
            _facts.Controls.Add(_table);
            _facts.Controls.Add(_history);

            Controls.Add(_headline);
            Controls.Add(_facts);
            Controls.Add(_line);
            Controls.Add(buttons);
        }

        /// <summary>
        /// The labels that wrap, which the tab fits to the page's width: the line about the
        /// history is fitted here instead, to the room the table leaves, <see cref="FitBeside"/>.
        /// </summary>
        internal IEnumerable<Label> Wrapping
        {
            get { return new[] { _headline, _line }; }
        }

        /// <summary>
        /// The tips of the panel's buttons, its headline and the facts beside them.
        /// </summary>
        /// <remarks>
        /// Internal so that a test can read the tip a control of the panel shows.
        /// </remarks>
        internal ToolTip Tips
        {
            get { return _tips; }
        }

        // The parameter keeps the name WinForms declares, which CA1725 holds this to.
        // cspell:ignore levent
        protected override void OnLayout(LayoutEventArgs levent)
        {
            WindowHandlers.Run("the Store page could not be laid out", () =>
            {
                FitBeside();
                base.OnLayout(levent);
            });
        }

        /// <summary>
        /// Holds the line about the history to the width the table leaves to its right, or to the
        /// page's width where no table is shown, so that it grows downwards and never sideways.
        /// </summary>
        private void FitBeside()
        {
            if (_history == null || _table == null)
            {
                return;
            }

            var beside = _tableShown ? _table.Width + _table.Margin.Horizontal : 0;
            var width = ClientSize.Width - Padding.Horizontal - beside - _history.Margin.Horizontal;

            // Only when it changes: assigning this asks for another layout pass.
            if (width > 0 && _history.MaximumSize.Width != width)
            {
                _history.MaximumSize = new Size(width, 0);
            }
        }

        /// <summary>Composes the page over this reading of the store, `STORE.md` §636.</summary>
        /// <param name="open">Whether a database is open on the dialog.</param>
        /// <param name="stored">The store as the page reads it, or null where it could not be read.</param>
        /// <param name="ground">
        /// The store a press of Compact store would be composed over at OK, or null where a press
        /// would write nothing at OK, `IPendingChanges.ReadCompactionGround`.
        /// </param>
        /// <param name="unwritable">
        /// The reason nothing is written into the store in this session, or null.
        /// </param>
        /// <param name="unsealable">
        /// The reason a stopped store cannot be sealed again, or null where it can, from the same
        /// question the Certificate Authority page asks, `SealActs.Unsealable`.
        /// </param>
        /// <param name="historyLimit">
        /// The most history items the database keeps of each entry, null for every item,
        /// `IGateDatabase.HistoryLimit`: stated under the headline below
        /// <see cref="HistoryDefault"/> wherever a database is open, whatever the store's state,
        /// since it is about the database and holds for whatever store it holds or comes to hold.
        /// </param>
        /// <param name="historySize">
        /// The most bytes of history the database keeps of each entry, null for no limit,
        /// `IGateDatabase.HistorySizeLimit`: stated where it holds fewer than
        /// <see cref="HistoryDefault"/> versions of the store's largest entry,
        /// <see cref="Largest"/>, and keeps fewer than the item limit does.
        /// </param>
        internal static StorePage Of(
            bool open,
            StoreReading stored,
            StoreReading ground,
            string unwritable,
            string unsealable,
            int? historyLimit = null,
            long? historySize = null)
        {
            var page = Compose(open, stored, ground, unwritable, unsealable);
            if (!open)
            {
                return page;
            }

            // The size limit read against the store only where there is one: the default 6 MB
            // shows nothing until an entry of the store has grown past a tenth of it.
            var largest = historySize == null ? 0 : Largest(stored);
            var bySize = historySize != null && largest > 0
                ? (int?)Math.Min(historySize.GetValueOrDefault() / largest, int.MaxValue)
                : null;
            var itemsShort = historyLimit != null && historyLimit < HistoryDefault;
            var sizeShort = bySize != null && bySize < HistoryDefault;

            // The dialog's OK would first of all trim every entry's history to the limits at once,
            // `STORE.md` §622. A record counting by an item those limits no longer keep would stop
            // the store at that press, and a carrier of the key would lose the key.
            int cut;
            bool keyLost;
            Cuts(stored, historyLimit, historySize, out cut, out keyLost);
            if (keyLost)
            {
                page.History = OkLosesKeyLine;
                page.HistoryHelp = OkLosesKeyHelp;
            }
            else if (cut > 0)
            {
                page.History = OkStopsLine;
                page.HistoryHelp = OkStopsHelp(cut);
            }
            else if (sizeShort && (!itemsShort || bySize < historyLimit))
            {
                page.History = SizeLine(bySize.Value);
                page.HistoryHelp = SizeHelp(bySize.Value, historySize.GetValueOrDefault(), largest);
            }
            else
            {
                page.History = HistoryLine(historyLimit);
                page.HistoryHelp = HistoryHelp(historyLimit);
            }

            return page;
        }

        /// <summary>The note where OK with the limits shown would cut a version a record of the store counts by.</summary>
        public const string OkStopsLine = "OK with these history limits stops the store.";

        /// <summary>The note where OK with the limits shown would cut the version that gives the store key.</summary>
        public const string OkLosesKeyLine = "OK with these history limits loses the store key.";

        /// <summary>The tooltip of <see cref="OkLosesKeyLine"/>, which explains the cost.</summary>
        public const string OkLosesKeyHelp =
            "KeePass's OK applies the history limits to every entry at once. The entry holding the store key counts by a version kept "
            + "in its history, which these limits take out: at OK the key is lost, nothing of the store is recognized, and Start store "
            + "again is the way out. Raising the limits before OK keeps it. The limits are under Automatic entry history maintenance, on "
            + "the Advanced tab of this dialog.";

        /// <summary>
        /// The tooltip of <see cref="OkStopsLine"/>, which explains the cost, worded for any number
        /// of records.
        /// </summary>
        internal static string OkStopsHelp(int records)
        {
            return "KeePass's OK applies the history limits to every entry at once. "
                   + (records == 1
                       ? "A record of the store counts by a version kept in its history, which these limits take out"
                       : Count(records) + " records of the store count by a version kept in their history, which these limits take out")
                   + ": the store stops at OK. Seal store again, where the Certificate Authority page offers it, lifts the stop. Raising "
                   + "the limits before OK keeps the store whole. The limits are under Automatic entry history maintenance, on the Advanced "
                   + "tab of this dialog.";
        }

        /// <summary>
        /// The records of the store counting by an item of their history that KeePass's history
        /// maintenance with these limits would take out, `STORE.md` §622: how many, and whether every
        /// record that gives the store key is among them.
        /// </summary>
        /// <remarks>
        /// **As `PwEntry.MaintainBackups` trims**: the oldest items go while more remain than the
        /// item limit, then while the items left weigh more than the size limit together, so an
        /// entry keeps its newest items, as many as both allow. A record counts by the item at its
        /// place among them, from 1 for the newest, and is cut where that place is past what is
        /// kept. Only records counting by their history are weighed, each item by
        /// `StoreCandidate.Size`.
        ///
        /// **By its place, where KeePass goes by the modification time**: the two part only where an
        /// entry was edited under a clock behind the clock of an earlier version. The line can then
        /// be missing, or show where OK stops nothing.
        /// </remarks>
        internal static void Cuts(StoreReading stored, int? items, long? size, out int records, out bool keyLost)
        {
            records = 0;
            keyLost = false;
            if (stored == null || stored.InForce == null || (items == null && size == null))
            {
                return;
            }

            var byHex = new Dictionary<string, StoreCandidate>(StringComparer.Ordinal);
            foreach (var candidate in stored.Candidates)
            {
                byHex[candidate.Hex] = candidate;
            }

            var carriers = 0;
            var carriersCut = 0;
            foreach (var record in stored.InForce.Records)
            {
                StoreCandidate candidate;
                var cut = record.ByHistory && byHex.TryGetValue(record.Hex, out candidate) && record.Index > Kept(candidate, items, size);
                if (record.Form.StoreKey != null)
                {
                    carriers++;
                    carriersCut += cut ? 1 : 0;
                }

                records += cut ? 1 : 0;
            }

            keyLost = carriers > 0 && carriersCut == carriers;
        }

        /// <summary>
        /// The number of history items an entry keeps under these limits, its newest.
        /// </summary>
        private static int Kept(StoreCandidate entry, int? items, long? size)
        {
            var held = entry.Versions.Count - 1;
            var kept = items == null ? held : Math.Min(held, Math.Max(0, items.Value));
            if (size == null)
            {
                return kept;
            }

            long weight = 0;
            for (var item = 1; item <= kept; item++)
            {
                weight += entry.Size(item);
                if (weight > size.Value)
                {
                    return item - 1;
                }
            }

            return kept;
        }

        /// <summary>
        /// The size of a version of the store's largest entry, as the history's size limit counts
        /// it, `StoreCandidate.Size`. Every entry the reading does not pass over is measured. The
        /// result is 0 where there is none or the store could not be read.
        /// </summary>
        /// <remarks>
        /// **A look at every entry of the store, at every drawing of the page**: KeePass's own
        /// measure, which counts the lengths of an entry's strings and of its history's and reads
        /// no value. `STORE.md` §636 has what it costs over a store at its ceiling.
        /// </remarks>
        internal static long Largest(StoreReading stored)
        {
            if (stored == null)
            {
                return 0;
            }

            var passed = new HashSet<string>(stored.PassedOver.Select(candidate => candidate.Hex), StringComparer.Ordinal);
            return stored.Candidates.Where(candidate => !passed.Contains(candidate.Hex)).Select(candidate => candidate.Size()).DefaultIfEmpty(0).Max();
        }

        /// <summary>
        /// The line stating a history size limit that holds fewer than <see cref="HistoryDefault"/>
        /// versions of the store's largest entry, `STORE.md` §622 and §636, naming the size limit
        /// and worded for any number of versions, apart for none.
        /// </summary>
        internal static string SizeLine(int versions)
        {
            return "This database's history size limit keeps " + (versions <= 0 ? "no version" : Count(versions) + (versions == 1 ? " version" : " versions"))
                   + " of the store's largest entry, so an edit by hand of that entry's content stops the store "
                   + (versions <= 0 ? "at once." : "sooner.");
        }

        /// <summary>
        /// The tooltip of <see cref="SizeLine"/>, which explains the cost: the limit and the size
        /// of a version of the largest entry, at which edit of that entry the version the plugin
        /// wrote leaves its history, and what is lost then.
        /// </summary>
        internal static string SizeHelp(int versions, long limit, long largest)
        {
            var lost = versions <= 0
                ? "more than the limit, so the first edit of that entry's content stops the store"
                : "with " + Count(versions) + (versions == 1 ? " version" : " versions") + " kept, the " + Ordinal(versions + 1)
                  + " edit of that entry takes the version the plugin wrote out and stops the store";
            return HistoryReason + " The history of an entry is held to " + Bytes(limit) + ", and a version of the store's largest entry takes "
                   + Bytes(largest) + ": " + lost + ". " + SealAndStart + HistoryWhere;
        }

        /// <summary>A size as the Advanced tab of Database Settings counts it, in MB of 1,048,576 bytes, or in KB below one.</summary>
        private static string Bytes(long bytes)
        {
            const long Kilobyte = 1024;
            const long Megabyte = 1024 * 1024;
            if (bytes >= Megabyte)
            {
                return (bytes / (double)Megabyte).ToString(bytes % Megabyte == 0 ? "N0" : "N1", CultureInfo.CurrentCulture) + " MB";
            }

            return bytes >= Kilobyte
                ? Math.Round(bytes / (double)Kilobyte).ToString("N0", CultureInfo.CurrentCulture) + " KB"
                : Count((int)bytes) + (bytes == 1 ? " byte" : " bytes");
        }

        /// <summary>
        /// The sentence before <see cref="HistoryWhere"/>, which explains what lifts a stop and
        /// what is left to do where the key is lost.
        /// </summary>
        private const string SealAndStart =
            "Seal store again, where the Certificate Authority page offers it, lifts the stop; where the entry holds the store key, the key "
            + "is lost, and Start store again is the way out. ";

        /// <summary>
        /// The line stating a database that keeps fewer history items than KeePass's own default,
        /// `STORE.md` §622 and §636, worded for any number of them and apart for none; empty for a
        /// limit of <see cref="HistoryDefault"/> or more, and for no limit.
        /// </summary>
        internal static string HistoryLine(int? limit)
        {
            if (limit == null || limit >= HistoryDefault)
            {
                return string.Empty;
            }

            return limit <= 0
                ? NoHistoryLine
                : "This database keeps " + Count(limit.Value) + (limit == 1 ? " history item" : " history items")
                  + " per entry, so a record whose content is edited by hand stops the store sooner.";
        }

        /// <summary>
        /// The tooltip of <see cref="HistoryLine"/>, which explains the cost: at which edit of an
        /// entry the version the plugin wrote leaves its history, `STORE.md` §622, and what is lost
        /// then, the store key among it, §632. Null where there is no line.
        /// </summary>
        internal static string HistoryHelp(int? limit)
        {
            if (limit == null || HistoryLine(limit).Length == 0)
            {
                return null;
            }

            var lost = limit <= 0
                ? "With no history kept, the first such edit stops the store"
                : "With " + Count(limit.Value) + (limit == 1 ? " item" : " items") + " kept, the " + Ordinal(limit.Value + 1)
                  + " edit of the entry takes that version out and stops the store; under KeePass's own default of "
                  + Count(HistoryDefault) + " that is the " + Ordinal(HistoryDefault + 1) + " edit";
            return HistoryReason + " " + lost + ". " + SealAndStart + HistoryWhere;
        }

        /// <summary>A number of an edit in words of order: 2nd, 3rd, 11th.</summary>
        private static string Ordinal(int number)
        {
            var end = number % 100 >= 11 && number % 100 <= 13 ? "th"
                : number % 10 == 1 ? "st"
                : number % 10 == 2 ? "nd"
                : number % 10 == 3 ? "rd"
                : "th";
            return Count(number) + end;
        }

        /// <summary>The page over this reading of the store, but for the line about the database's history.</summary>
        private static StorePage Compose(bool open, StoreReading stored, StoreReading ground, string unwritable, string unsealable)
        {
            if (!open)
            {
                return new StorePage(AuthorityDescription.NoDatabaseHeadline, null, string.Empty, false, false);
            }

            if (stored == null)
            {
                return new StorePage(UnreadHeadline, null, string.Empty, false, false);
            }

            // A store that holds the gate back: the word the Certificate Authority page uses, what
            // it means and costs in the tooltip, and what lifts it: under a stopped store the press
            // that page offers, and an update where a later release wrote into the store.
            var word = StoreWords.Of(stored.State);
            if (word != null)
            {
                var line = word == StoreWords.Stopped && unwritable == null && unsealable == null ? SealLine
                    : stored.Later ? AuthorityDescription.UpdateLine : string.Empty;
                return new StorePage(HeldBackHeadline(word), null, line, false, false, HeldBackHelp(word));
            }

            if (unwritable != null)
            {
                return new StorePage(AuthorityDescription.UnwritableHeadline, null, AuthorityDescription.ReasonLine(unwritable), false, false);
            }

            if (stored.State == StoreState.None || stored.InForce == null)
            {
                return new StorePage(NoStoreHeadline, null, string.Empty, false, false);
            }

            var inForce = stored.InForce;
            var room = stored.Room;
            var rows = new List<Fact>
            {
                new Fact(RowNames[0], Count(Changes(room))),
                new Fact(RowNames[1], Count(inForce.HeadsReplaced)),
                new Fact(RowNames[2], Count(inForce.VersionsReplaced())),
                new Fact(RowNames[3], Count(room.Items) + " of " + Count(StoreFormat.MaxItems)),
                new Fact(RowNames[4], Count(stored.Candidates.Count)),
            };

            // The entries passed over, where there are any, each named in the row's tooltip,
            // `STORE.md` §636: no copy is listed as taking anything away.
            var passedOver = stored.PassedOver;
            if (passedOver.Count > 0)
            {
                rows.Add(new Fact(PassedOverName, Count(passedOver.Count), PassedOverHelp(passedOver)));
            }

            rows.Add(new Fact(RowNames[6], Count(stored.Deletions.Count)));

            // The keys found, where more than one is: the stores set aside, which Choose store
            // keeps again, `STORE.md` §649.
            var choosing = stored.Judged && stored.Found.Count > 1;
            if (choosing)
            {
                rows.Add(new Fact(RowNames[7], Keys(stored.Found.Count, stored.Found.Count - stored.Standing.Count)));
            }

            // A line only where the press is off, since a button that is off shows no tooltip.
            var withheld = ground == null ? CompactActs.Nothing : CompactActs.Withheld(ground);
            var off = withheld == null ? string.Empty : OffLine(withheld);

            // The former recycle bins, where the store holds any out of reach, `STORE.md` §619.
            var releasing = BinActs.Releasable(stored).Count > 0;
            if (CompactActs.Frozen(stored))
            {
                return new StorePage(FullHeadline, rows, off, true, withheld == null, FullHelp) { CanChoose = choosing, CanRelease = releasing };
            }

            var help = !room.ItemsPast && room.CompactsFirst ? CompactsHelp : WholeHelp;
            return new StorePage(AuthorityDescription.Fullness(room), rows, off, true, withheld == null, help)
            {
                CanChoose = choosing,
                CanRelease = releasing,
            };
        }

        /// <summary>
        /// The tooltip of the row of the entries passed over: <see cref="PassedOverFirst"/>, then
        /// each entry on a line of its own, in the order of KeePass's tree, by the path of its
        /// group and its title, at most <see cref="PassedOverNamed"/> of them and the rest counted.
        /// </summary>
        internal static string PassedOverHelp(IReadOnlyList<StoreCandidate> passedOver)
        {
            var lines = new List<string> { PassedOverFirst };
            lines.AddRange(passedOver.Take(PassedOverNamed).Select(Named));
            var rest = passedOver.Count - PassedOverNamed;
            if (rest > 0)
            {
                lines.Add(Count(rest) + (rest == 1 ? " more entry." : " more entries."));
            }

            return string.Join("\n", lines);
        }

        /// <summary>
        /// An entry by the path of its group and its title, as KeePass's tree reaches it, each name
        /// on a single line and cut, `Clipped.Name`: the first characters of its identifier in the
        /// place of a title that is empty or blank once its control characters are spaces.
        /// </summary>
        /// <remarks>
        /// **Each group's name is cut on its own**, so that a long name above takes nothing from
        /// the names under it; the path is parted at <see cref="StoreCandidate.PathSeparator"/>,
        /// which a group's own name may hold, and such a name is then cut as two.
        /// </remarks>
        private static string Named(StoreCandidate entry)
        {
            var title = Clipped.Name(entry.Title());
            if (title.Length == 0)
            {
                title = entry.Hex.Substring(0, UntitledLength);
            }

            var place = entry.Place();
            if (place.Length == 0)
            {
                return title;
            }

            var names = place.Split(new[] { StoreCandidate.PathSeparator }, StringSplitOptions.None).Select(Clipped.Name);
            return string.Join(StoreCandidate.PathSeparator, names) + StoreCandidate.PathSeparator + title;
        }

        /// <summary>
        /// The number of characters of its identifier that name an entry with no title.
        /// </summary>
        private const int UntitledLength = 8;

        /// <summary>
        /// The text of the row of the store keys: how many are found, and how many are set aside.
        /// </summary>
        internal static string Keys(int found, int aside)
        {
            return Count(found) + " found, " + Count(aside) + " set aside";
        }

        /// <summary>
        /// The line where the press is withheld: <see cref="NothingLine"/> where there is nothing
        /// to do, <see cref="KeyLine"/> where the write would take the store key out of the file,
        /// and otherwise the reason, cut as the page cuts what it did not compose, as a sentence.
        /// </summary>
        internal static string OffLine(string withheld)
        {
            switch (withheld)
            {
                case CompactActs.Nothing:
                    return NothingLine;
                case StoreWrite.LeavesNoKey:
                    return KeyLine;
                default:
                    return AuthorityDescription.ReasonLine(withheld);
            }
        }

        /// <summary>The headline of a store that holds the gate back: the word the Certificate Authority page uses, `STORE.md` §656.</summary>
        internal static string HeldBackHeadline(string word)
        {
            return "The store is " + word + ".";
        }

        /// <summary>
        /// The headline's tooltip for a store that holds the gate back: its state, and what that
        /// costs.
        /// </summary>
        internal static string HeldBackHelp(string word)
        {
            switch (word)
            {
                case StoreWords.Split:
                    return "The store holds records under more than one store key. Nothing is served for this database.";
                case StoreWords.Outdated:
                    return "An earlier or a later plugin wrote the store, or the store holds a record this plugin does not know. "
                           + "Nothing is served for this database.";
                default:
                    return "The store is not whole. Nothing is served for this database.";
            }
        }

        /// <summary>
        /// The approximate number of changes that still fit this room: the smaller of the writes
        /// its `after` has room for and the items its summary entry has names for, `STORE.md` §643.
        /// </summary>
        internal static int Changes(StoreRoom room)
        {
            return room == null ? 0 : Math.Min(room.Writes, room.ItemsLeft);
        }

        /// <summary>Draws a page, replacing whatever was drawn.</summary>
        internal void Show(StorePage page)
        {
            SuspendLayout();
            try
            {
                _headline.Text = page.Headline;
                Tooltips.Set(_tips, _headline, page.HeadlineHelp);
                Draw(page.Rows);
                _table.Visible = page.Rows != null;
                _history.Text = page.History;
                _history.Visible = page.History.Length > 0;
                _tableShown = page.Rows != null;
                _history.Margin = new Padding(_tableShown ? _table.Margin.Bottom : 0, 0, 0, _history.Margin.Bottom);
                Tooltips.Set(_tips, _history, page.HistoryHelp);
                _line.Text = page.Line;
                _line.Visible = page.Line.Length > 0;
                _compact.Visible = page.ShowsButton;
                _compact.Enabled = page.CanCompact;
                _choose.Visible = page.CanChoose;
                _release.Visible = page.CanRelease;
            }
            finally
            {
                ResumeLayout();
            }
        }

        /// <summary>
        /// The longest page there can be, for measurement, as `AuthorityDescription.LongestDescriptions`
        /// is: the longest headline beside the rows at their widest and the longest line under
        /// them, each composed by what composes the page, which is more than a page ever shows at
        /// once.
        /// </summary>
        internal static StorePage Longest()
        {
            var most = StoreFormat.MaxItems;
            var headlines = new[]
            {
                AuthorityDescription.Fullness(new StoreRoom(1, 2, StoreFormat.MaxItems)),
                AuthorityDescription.Fullness(new StoreRoom(7941, 9999, 0)),
                AuthorityDescription.Fullness(new StoreRoom(StoreRoom.Line - 1, StoreRoom.Line, 0)),
                FullHeadline,
                AuthorityDescription.UnwritableHeadline,
                UnreadHeadline,
                NoStoreHeadline,
                HeldBackHeadline(StoreWords.Outdated),
            };
            var lines = new[]
            {
                SealLine,
                OffLine(CompactActs.Nothing),
                OffLine(StoreWrite.LeavesNoKey),
                OffLine(CompactActs.StillFull),
                OffLine("the compacted store would be stopped: " + Thrown),
                AuthorityDescription.ReasonLine(Thrown),
            };
            var rows = new List<Fact>
            {
                new Fact(RowNames[0], Count(most)),
                new Fact(RowNames[1], Count(31775)),
                new Fact(RowNames[2], Count(9999999)),
                new Fact(RowNames[3], Count(most) + " of " + Count(most)),
                new Fact(RowNames[4], Count(9999999)),
                new Fact(RowNames[5], Count(9999999)),
                new Fact(RowNames[6], Count(9999999)),
                new Fact(RowNames[7], Keys(StoreFormat.MaxKeys, StoreFormat.MaxKeys - 1)),
            };
            var history = Enumerable.Range(0, HistoryDefault).Select(limit => HistoryLine(limit))
                .Concat(Enumerable.Range(0, HistoryDefault).Select(SizeLine));
            return new StorePage(
                headlines.OrderByDescending(text => text.Length).First(),
                rows,
                lines.OrderByDescending(text => text.Length).First(),
                true,
                true)
            {
                CanChoose = true,
                CanRelease = true,
                History = history.OrderByDescending(text => text.Length).First(),
            };
        }

        /// <summary>
        /// Stands in for a reason the store composes where the longest page is composed: long
        /// enough to be cut, in words of ordinary length so that it wraps as a real reason does.
        /// </summary>
        private const string Thrown =
            "a summary entry was deleted that nothing in force replaces, and entries of the store have no version "
            + "that passes, and a record no summary entry restates is present beside them";

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tips.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Draw(IReadOnlyList<Fact> rows)
        {
            _table.SuspendLayout();
            try
            {
                var old = _table.Controls.Cast<Control>().ToList();
                _table.Controls.Clear();
                _table.RowStyles.Clear();
                _table.RowCount = 0;
                foreach (var control in old)
                {
                    _tips.SetToolTip(control, null);
                    control.Dispose();
                }

                if (rows == null)
                {
                    return;
                }

                _table.RowCount = rows.Count;
                for (var at = 0; at < rows.Count; at++)
                {
                    // The table's own gap, which was scaled with the page: these cells are made after.
                    var name = Cell(rows[at].ControlName(false), rows[at].Name, new Padding(0, 0, _table.Margin.Bottom, 0), AnchorStyles.Left);
                    var value = Cell(rows[at].ControlName(true), rows[at].Value, new Padding(0), AnchorStyles.Right);
                    var named = RowNames.ToList().IndexOf(rows[at].Name);
                    var help = rows[at].Help ?? (named < 0 ? null : RowHelp[named]);
                    if (help != null)
                    {
                        Tooltips.Set(_tips, name, help);
                        Tooltips.Set(_tips, value, help);
                    }

                    _table.Controls.Add(name, 0, at);
                    _table.Controls.Add(value, 1, at);
                }
            }
            finally
            {
                _table.ResumeLayout();
            }
        }

        private static Label Cell(string name, string text, Padding margin, AnchorStyles anchor)
        {
            return new TextLabel
            {
                Name = name,
                Text = text,
                AutoSize = true,
                Margin = margin,
                Anchor = anchor
            };
        }

        private static Label NewText(string name, Padding margin)
        {
            return new TextLabel
            {
                Name = name,
                Text = string.Empty,
                AutoSize = true,
                Margin = margin
            };
        }

        private static string Count(int count)
        {
            return count.ToString("N0", CultureInfo.CurrentCulture);
        }
    }

    /// <summary>
    /// The content of the Store page: its headline and the headline's tooltip, its table, its line
    /// and its button.
    /// </summary>
    internal sealed class StorePage
    {
        public StorePage(string headline, IReadOnlyList<Fact> rows, string line, bool showsButton, bool canCompact, string headlineHelp = null)
        {
            Headline = headline;
            HeadlineHelp = headlineHelp;
            Rows = rows;
            Line = line ?? string.Empty;
            ShowsButton = showsButton;
            CanCompact = canCompact;
        }

        /// <summary>The page's first line.</summary>
        public string Headline { get; private set; }

        /// <summary>
        /// The headline's tooltip, which explains the state it names, or null for none.
        /// </summary>
        public string HeadlineHelp { get; private set; }

        /// <summary>
        /// The line under the headline stating a database that keeps little or no history, or
        /// empty for none.
        /// </summary>
        public string History
        {
            get { return _history; }
            set { _history = value ?? string.Empty; }
        }

        private string _history = string.Empty;

        /// <summary>
        /// The tooltip of <see cref="History"/>, which explains the cost, or null for none.
        /// </summary>
        public string HistoryHelp { get; set; }

        /// <summary>The table's rows, or null where the page shows no table.</summary>
        public IReadOnlyList<Fact> Rows { get; private set; }

        /// <summary>The line under the table, or empty for none.</summary>
        public string Line { get; private set; }

        /// <summary>Whether the page shows Compact store.</summary>
        public bool ShowsButton { get; private set; }

        /// <summary>Whether Compact store is on.</summary>
        public bool CanCompact { get; private set; }

        /// <summary>Whether the page shows Choose store: more than one store key found over a whole store.</summary>
        public bool CanChoose { get; set; }

        /// <summary>Whether Former bins is offered: the store holds a former recycle bin out of reach, `STORE.md` §619.</summary>
        public bool CanRelease { get; set; }
    }
}
