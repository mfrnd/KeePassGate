using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The Store page of the KPG tab, `STORE.md` §636 and §643: every string it shows, state by
    /// state, and every tooltip; Compact store on and off; the press holding the compaction for OK
    /// and Cancel dropping it; and the room the dialog is told of.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class StorePanelTests
    {
        private FakeGateDatabase _database;
        private RecordingGateLog _log;

        [SetUp]
        public void SetUp()
        {
            _database = new FakeGateDatabase();
            _log = new RecordingGateLog();
        }

        [Test]
        public void A_whole_store_with_something_to_compact_is_headed_whole_over_its_facts_and_the_press_on()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            StoreSeeds.Name(_database.Store, "pg");
            int changes;
            int replaced;
            int items;
            int entries;
            int deletions;
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.Room.PastShare, Is.False);
                changes = System.Math.Min(reading.Room.Writes, reading.Room.ItemsLeft);
                replaced = reading.InForce.After.Count - 1;
                items = reading.Room.Items;
                entries = reading.Candidates.Count;
                deletions = reading.Deletions.Count;
                Assume.That(reading.InForce.HeadsInForce, Has.Count.EqualTo(1));
                Assume.That(replaced, Is.GreaterThan(0));
            }

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is 0% full. It compacts itself at 50%; a full store takes no write that needs room."));
                Assert.That(Rows(panel), Is.EqualTo(new[]
                {
                    "Changes left | " + N(changes),
                    "Replaced entries | " + N(replaced),
                    "Replaced versions | 0",
                    "Items | " + N(items) + " of " + N(StoreFormat.MaxItems),
                    "Entries | " + N(entries),
                    "Deletion records | " + N(deletions),
                }));
                Assert.That(Line(panel).Visible, Is.False, "no line under a press that is on");
                Assert.That(Line(panel).Text, Is.Empty);

                var compact = Button(panel, GateTab.CompactButtonName);
                Assert.That(compact.Text, Is.EqualTo("Compact store"));
                Assert.That(compact.Visible, Is.True);
                Assert.That(compact.Enabled, Is.True);
                Assert.That(ControlTree.FindByName<Control>(panel, GateTab.StoreTableName).Visible, Is.True);

                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(
                    "Nothing of the store is missing or damaged, and its next write has room.")));
                Assert.That(Tip(panel, compact), Is.EqualTo(Tooltips.Wrapped(
                    "Moves the names of replaced summary entries and of replaced versions into a record of their own, which "
                    + "takes in any earlier such record, and gives the store its room back under the key it has. Nothing a client "
                    + "reaches changes.")));
            }
        }

        [Test]
        public void The_table_s_gaps_are_the_page_s_scaled_ones()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            using (var panel = NewPanel())
            {
                panel.Scale(new SizeF(2F, 2F));
                Front(panel);

                Assert.That(ControlTree.FindByName<Label>(panel, "KpgFactItemsLabel").Margin.Right, Is.EqualTo(Spacing.Gap * 2));
            }
        }

        [Test]
        public void A_row_drawn_again_leaves_no_tooltip_behind_for_the_label_it_replaced()
        {
            StoreSeeds.Authority(_database.Store);
            using (var panel = NewPanel())
            {
                Front(panel);
                var store = ControlTree.FindByName<StorePanel>(panel, "KpgStoreColumn");
                var replaced = ControlTree.FindByName<Label>(panel, "KpgFactItemsLabel");
                Assert.That(store.Tips.GetToolTip(replaced), Is.Not.Empty);

                store.Show(StorePanel.Longest());

                Assert.That(replaced.IsDisposed, Is.True);
                Assert.That(store.Tips.GetToolTip(replaced), Is.Empty);
            }
        }

        [Test]
        public void Each_row_of_the_table_states_what_it_counts_in_its_tooltip_on_its_name_and_its_value()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            var expected = new[]
            {
                new[] { "KpgFactChangesLeft", "About how many more changes fit before the store is full." },
                new[]
                {
                    "KpgFactReplacedEntries",
                    "Summary entries the next summary entry of the store names as replaced. Compact store moves their names "
                    + "into a record of their own.",
                },
                new[]
                {
                    "KpgFactReplacedVersions",
                    "Versions of rules and of answers to renewals that versions in force name as replaced, where no earlier "
                    + "compaction moved their names. Compact store moves their names into a record of their own.",
                },
                new[]
                {
                    "KpgFactItems",
                    "Items the next summary entry of the store holds, of the most a summary entry has names for. Compact store "
                    + "moves the statements of certificates taken away into a record of their own and keeps every other item.",
                },
                new[] { "KpgFactEntries", "Entries of the database that hold the store's strings." },
                new[] { "KpgFactDeletionRecords", "Deletion records the database holds, which KeePass keeps for good." },
            };

            using (var panel = NewPanel())
            {
                foreach (var row in expected)
                {
                    foreach (var end in new[] { "Label", "Value" })
                    {
                        var cell = ControlTree.FindByName<Label>(panel, row[0] + end);
                        Assert.That(cell, Is.Not.Null, "no cell called " + row[0] + end);
                        Assert.That(Tip(panel, cell), Is.EqualTo(Tooltips.Wrapped(row[1])), row[0] + end);
                        Assert.That(cell.AccessibilityObject.Help, Is.EqualTo(row[1]), "read by a screen reader");
                    }
                }
            }
        }

        [Test]
        public void Entries_passed_over_are_counted_under_the_entries_and_named_in_the_row_s_tooltip_in_the_order_walked()
        {
            // `STORE.md` §621 and §636: entries with strings of the store that are not the
            // store's, here a stranger's brought in by an import, each named by the path of its
            // group and its title, and by the start of its identifier where it holds no title.
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            _database.Records.Put(Identifier(0xee), "Old login", "Mail / Old", Stranger());
            _database.Records.Put(Identifier(0xed), "At the root", string.Empty, Stranger());
            _database.Records.Put(Identifier(0xec), null, "Recycle Bin", Stranger());
            int entries;
            int deletions;
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                entries = reading.Candidates.Count;
                deletions = reading.Deletions.Count;
            }

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Rows(panel).Skip(4), Is.EqualTo(new[]
                {
                    "Entries | " + N(entries),
                    "Passed over | 3",
                    "Deletion records | " + N(deletions),
                }));

                var expected = Tooltips.Wrapped(
                    "Entries that carry KeePassGate strings and are not the store's grant nothing and take nothing away.\n"
                    + "Mail / Old / Old login\n"
                    + "At the root\n"
                    + "Recycle Bin / ecececec");
                foreach (var end in new[] { "Label", "Value" })
                {
                    Assert.That(Tip(panel, ControlTree.FindByName<Label>(panel, "KpgFactPassedOver" + end)), Is.EqualTo(expected), end);
                }
            }
        }

        [Test]
        public void A_database_that_keeps_fewer_history_items_than_KeePass_s_default_is_stated_under_the_headline_with_what_that_costs()
        {
            StoreSeeds.Authority(_database.Store);
            _database.HistoryLimit = 3;

            using (var panel = NewPanel())
            {
                Front(panel);
                var line = History(panel);
                Assert.That(line.Visible, Is.True);
                Assert.That(line.Text, Is.EqualTo("This database keeps 3 history items per entry, so a record whose content is edited by hand stops the store sooner."));
                Assert.That(Tip(panel, line), Is.EqualTo(Tooltips.Wrapped(
                    "A record whose content was edited by hand counts by the version the plugin wrote, which KeePass keeps in the entry's history. "
                    + "With 3 items kept, the 4th edit of the entry takes that version out and stops the store; under KeePass's own default of 10 "
                    + "that is the 11th edit. Seal store again, where the Certificate Authority page offers it, lifts the stop; where the entry "
                    + "holds the store key, the key is lost, and Start store again is the way out. The limit is under Automatic entry history "
                    + "maintenance, on the Advanced tab of this dialog.")));
                var table = ControlTree.FindByName<Control>(panel, GateTab.StoreTableName);
                Assert.That(line.Parent, Is.SameAs(table.Parent), "in the row of the table");
                Assert.That(line.Parent.Controls.GetChildIndex(line), Is.EqualTo(line.Parent.Controls.GetChildIndex(table) + 1), "to its right");
                Assert.That(line.Left, Is.GreaterThanOrEqualTo(table.Right), "beside it, not under it");
            }

            Assert.That(StorePanel.HistoryLine(1), Is.EqualTo("This database keeps 1 history item per entry, so a record whose content is edited by hand stops the store sooner."));
            Assert.That(StorePanel.HistoryHelp(1), Does.Contain("With 1 item kept, the 2nd edit of the entry"));
            Assert.That(StorePanel.HistoryHelp(2), Does.Contain("the 3rd edit"));
            Assert.That(StorePanel.HistoryHelp(9), Does.Contain("With 9 items kept, the 10th edit"));
        }

        [TestCase(10)]
        [TestCase(50)]
        [TestCase(null)]
        public void A_database_that_keeps_KeePass_s_default_or_more_or_every_item_states_nothing(int? limit)
        {
            StoreSeeds.Authority(_database.Store);
            _database.HistoryLimit = limit;

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(History(panel).Visible, Is.False);
                Assert.That(History(panel).Text, Is.Empty);
                Assert.That(Tip(panel, History(panel)), Is.Null.Or.Empty);
            }
        }

        [Test]
        public void A_database_that_keeps_no_history_has_a_wording_of_its_own()
        {
            StoreSeeds.Authority(_database.Store);
            _database.HistoryLimit = 0;

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(History(panel).Text, Is.EqualTo("This database keeps no history, so a record whose content is edited by hand stops the store at once."));
                Assert.That(Tip(panel, History(panel)), Is.EqualTo(Tooltips.Wrapped(
                    "A record whose content was edited by hand counts by the version the plugin wrote, which KeePass keeps in the entry's history. "
                    + "With no history kept, the first such edit stops the store. Seal store again, where the Certificate Authority page offers "
                    + "it, lifts the stop; where the entry holds the store key, the key is lost, and Start store again is the way out. The limit "
                    + "is under Automatic entry history maintenance, on the Advanced tab of this dialog.")));
            }
        }

        [Test]
        public void The_history_is_stated_over_a_store_held_back_a_database_with_no_store_yet_and_a_store_that_takes_no_write()
        {
            // About the database, and so wherever a database is open, whatever its store.
            _database = HeldBack.Database(StoreWords.Stopped);
            _database.HistoryLimit = 0;
            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(History(panel).Visible, Is.True, "held back");
            }

            _database = new FakeGateDatabase { HistoryLimit = 2 };
            using (var panel = NewPanel())
            {
                Front(panel);
                Assume.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo(StorePanel.NoStoreHeadline));
                Assert.That(History(panel).Visible, Is.True, "no store yet");
            }

            _database = new FakeGateDatabase { HistoryLimit = 2 };
            StoreSeeds.Authority(_database.Store);
            _database.Records.Unwritable = "the dialogs that would take a write back could not be watched";
            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(History(panel).Visible, Is.True, "nothing written in this session");
            }

            Assert.That(StorePanel.Of(false, null, null, null, null, 0).History, Is.Empty, "no database open");
        }

        [Test]
        public void A_limit_changed_in_Database_Settings_shows_the_next_time_the_page_is_drawn()
        {
            StoreSeeds.Authority(_database.Store);
            using (var panel = NewPanel())
            {
                Front(panel);
                Assume.That(History(panel).Visible, Is.False);

                _database.HistoryLimit = 4;
                panel.Describe();
                Assert.That(History(panel).Visible, Is.True);
                Assert.That(History(panel).Text, Does.StartWith("This database keeps 4 history items"));

                _database.HistoryLimit = null;
                panel.Describe();
                Assert.That(History(panel).Visible, Is.False);
            }
        }

        [Test]
        public void A_size_limit_that_keeps_fewer_than_ten_versions_of_the_store_s_largest_entry_is_stated_by_name()
        {
            // `STORE.md` §622: KeePass's default 6 MB over a summary entry of 4,002 items, as
            // measured, keeps 6 versions of it.
            _database.Records.Put(StoreRecords.Authority(One, 'a'), 7446);
            _database.Records.Put(Head(One, 1, string.Empty), 994714);

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(History(panel).Visible, Is.True);
                Assert.That(History(panel).Text, Is.EqualTo(
                    "This database's history size limit keeps 6 versions of the store's largest entry, so an edit by hand of that entry's "
                    + "content stops the store sooner."));
                Assert.That(Tip(panel, History(panel)), Is.EqualTo(Tooltips.Wrapped(
                    "A record whose content was edited by hand counts by the version the plugin wrote, which KeePass keeps in the entry's history. "
                    + "The history of an entry is held to 6 MB, and a version of the store's largest entry takes 971 KB: with 6 versions kept, the "
                    + "7th edit of that entry takes the version the plugin wrote out and stops the store. Seal store again, where the Certificate "
                    + "Authority page offers it, lifts the stop; where the entry holds the store key, the key is lost, and Start store again is "
                    + "the way out. The limit is under Automatic entry history maintenance, on the Advanced tab of this dialog.")));
            }
        }

        [TestCase(629145L, false)]
        [TestCase(629146L, true)]
        public void The_default_size_limit_is_stated_only_once_the_store_s_largest_entry_passes_a_tenth_of_it(long largest, bool stated)
        {
            _database.Records.Put(StoreRecords.Authority(One, 'a'), 7446);
            _database.Records.Put(Head(One, 1, string.Empty), largest);

            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var page = StorePanel.Of(true, reading, reading, null, null, 10, 6291456);
                Assert.That(page.History, stated ? Is.EqualTo(StorePanel.SizeLine(9)) : Is.Empty);
            }
        }

        [Test]
        public void The_limit_that_keeps_fewer_versions_is_the_one_named_and_the_item_limit_on_a_tie()
        {
            _database.Records.Put(StoreRecords.Authority(One, 'a'), 7446);
            _database.Records.Put(Head(One, 1, string.Empty), 994714);

            using (var reading = _database.Store.Read())
            {
                // 6 versions by size.
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 3, 6291456).History, Is.EqualTo(StorePanel.HistoryLine(3)));
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 8, 6291456).History, Is.EqualTo(StorePanel.SizeLine(6)));
                Assert.That(StorePanel.Of(true, reading, reading, null, null, null, 6291456).History, Is.EqualTo(StorePanel.SizeLine(6)));
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 6, 6291456).History, Is.EqualTo(StorePanel.HistoryLine(6)));
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 10, null).History, Is.Empty, "no size limit");
            }
        }

        [Test]
        public void A_size_limit_below_the_store_s_largest_entry_keeps_no_version_of_it()
        {
            _database.Records.Put(StoreRecords.Authority(One, 'a'), 7446);
            _database.Records.Put(Head(One, 1, string.Empty), 2236034);

            using (var reading = _database.Store.Read())
            {
                var page = StorePanel.Of(true, reading, reading, null, null, 10, 1048576);
                Assert.That(page.History, Is.EqualTo(
                    "This database's history size limit keeps no version of the store's largest entry, so an edit by hand of that entry's "
                    + "content stops the store at once."));
                Assert.That(page.HistoryHelp, Does.Contain(
                    "The history of an entry is held to 1 MB, and a version of the store's largest entry takes " + 2.1.ToString("N1", CultureInfo.CurrentCulture) + " MB: more than the limit, so "
                    + "the first edit of that entry's content stops the store."));
            }
        }

        [Test]
        public void An_entry_passed_over_and_a_database_with_no_store_yet_weigh_nothing_against_the_size_limit()
        {
            // A stranger's entry grants nothing and takes nothing away, so its history is none of
            // the store's; with no store, no entry is the store's.
            _database.Records.Put(new StoreComposer.Composed(Identifier(0xee), new System.Collections.Generic.SortedDictionary<string, string>(Stranger().ToDictionary(pair => pair.Key, pair => pair.Value))), 5000000);
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.None));
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 10, 1048576).History, Is.Empty);
            }

            _database.Records.Put(StoreRecords.Authority(One, 'a'), 7446);
            _database.Records.Put(Head(One, 1, string.Empty), 1656);
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.PassedOver, Has.Count.EqualTo(1));
                Assert.That(StorePanel.Largest(reading), Is.EqualTo(7446));
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 10, 1048576).History, Is.Empty);
            }
        }

        [Test]
        public void Once_the_dialog_s_tabs_are_switched_the_note_follows_the_limits_the_dialog_shows()
        {
            // `STORE.md` §636: KeePass puts the tab on the dialog before it fills its Advanced
            // tab, so the page reads the database's own setting until the dialog's tabs have been
            // switched, and from then on what the dialog shows, drawn again as its tab comes back.
            StoreSeeds.Authority(_database.Store);
            _database.ShownHistory = new HistoryLimits(3, null);

            using (var dialog = new Form())
            using (var strip = new TabControl())
            {
                var advanced = new TabPage("Advanced");
                var ours = new TabPage("KPG");
                strip.TabPages.Add(advanced);
                strip.TabPages.Add(ours);
                dialog.Controls.Add(strip);
                var panel = NewPanel();
                ours.Controls.Add(panel);
                strip.SelectedTab = ours;
                dialog.CreateControl();
                Assume.That(strip.Handle, Is.Not.EqualTo(System.IntPtr.Zero));
                Front(panel);

                Assert.That(History(panel).Text, Is.Empty, "the database's own 10, before any switch");

                strip.SelectedTab = advanced;
                strip.SelectedTab = ours;
                Assert.That(History(panel).Text, Is.EqualTo(StorePanel.HistoryLine(3)), "drawn again as the tab came back");

                _database.ShownHistory = new HistoryLimits(null, null);
                panel.Describe();
                Assert.That(History(panel).Text, Is.Empty, "a limit switched off on the dialog");

                _database.ShownHistory = null;
                _database.HistoryLimit = 2;
                panel.Describe();
                Assert.That(History(panel).Text, Is.EqualTo(StorePanel.HistoryLine(2)), "the database's own where the dialog's controls are not found");
            }
        }

        [Test]
        public void The_note_states_that_OK_stops_the_store_when_OK_would_cut_a_version_a_record_counts_by()
        {
            // `STORE.md` §622 and §636: a revocation whose content was edited counts by the third
            // item of its history; OK trims every entry at once, so a limit below 3 items, or a size
            // that holds fewer than 3 of them, takes it out at that press.
            var revoked = StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c'))));
            ComposeCountingByHistory(StoreRecords.Authority(One, 'a'), revoked, 1000);

            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.ByHistory, Is.EqualTo(1));

                var stops = StorePanel.Of(true, reading, reading, null, null, 2, null);
                Assert.That(stops.History, Is.EqualTo("OK with these history limits stops the store."));
                Assert.That(stops.HistoryHelp, Is.EqualTo(
                    "KeePass's OK applies the history limits to every entry at once. A record of the store counts by a version kept in its "
                    + "history, which these limits take out: the store stops at OK. Seal store again, where the Certificate Authority page "
                    + "offers it, lifts the stop. Raising the limits before OK keeps the store whole. The limits are under Automatic entry "
                    + "history maintenance, on the Advanced tab of this dialog."));

                Assert.That(StorePanel.Of(true, reading, reading, null, null, 3, null).History, Is.EqualTo(StorePanel.HistoryLine(3)), "the third item kept");
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 10, 2999).History, Is.EqualTo(StorePanel.OkStopsLine), "two items of 1,000 bytes fit, not three");
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 10, 3000).History, Is.Not.EqualTo(StorePanel.OkStopsLine), "three fit");
                Assert.That(StorePanel.Of(true, reading, reading, null, null, 0, null).History, Is.EqualTo(StorePanel.OkStopsLine), "no history kept");
            }
        }

        [Test]
        public void The_note_states_that_OK_loses_the_key_when_OK_would_cut_the_version_that_gives_the_store_key()
        {
            var revoked = StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c'))));
            ComposeCountingByHistory(revoked, StoreRecords.Authority(One, 'a'), 1000);

            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var page = StorePanel.Of(true, reading, reading, null, null, 1, null);
                Assert.That(page.History, Is.EqualTo("OK with these history limits loses the store key."));
                Assert.That(page.HistoryHelp, Is.EqualTo(StorePanel.OkLosesKeyHelp));
                Assert.That(StorePanel.OkLosesKeyHelp, Is.EqualTo(
                    "KeePass's OK applies the history limits to every entry at once. The entry holding the store key counts by a version kept "
                    + "in its history, which these limits take out: at OK the key is lost, nothing of the store is recognized, and Start store "
                    + "again is the way out. Raising the limits before OK keeps it. The limits are under Automatic entry history maintenance, on "
                    + "the Advanced tab of this dialog."));
            }
        }

        /// <summary>
        /// A store under <c>One</c> holding <paramref name="plain"/> as written and
        /// <paramref name="edited"/> with its content edited by hand and two edits after, so that it
        /// counts by the third item of its history, every version weighing <paramref name="size"/>.
        /// </summary>
        private void ComposeCountingByHistory(StoreComposer.Composed plain, StoreComposer.Composed edited, long size)
        {
            var changed = StoreVersions.With(edited.Strings, StoreComposer.Data, "{\"edited\":\"by hand\"}");
            _database.Records.Put(plain);
            _database.Records.Put(edited.Identifier, size, changed, changed, changed, edited.Strings);
            var restated = plain.Strings[StoreComposer.Kind] == "revoked" || edited.Strings[StoreComposer.Kind] == "revoked"
                ? new[] { StoreComposer.Item(("client", Hex('c')), ("kind", "revoked")) }
                : System.Array.Empty<string>();
            _database.Records.Put(Head(One, 1, string.Empty, restated));
        }

        [Test]
        public void A_size_limit_changed_in_Database_Settings_shows_the_next_time_the_page_is_drawn()
        {
            _database.Records.Put(StoreRecords.Authority(One, 'a'), 7446);
            _database.Records.Put(Head(One, 1, string.Empty), 249920);
            using (var panel = NewPanel())
            {
                Front(panel);
                Assume.That(History(panel).Visible, Is.False);

                _database.HistorySizeLimit = 1048576;
                panel.Describe();
                Assert.That(History(panel).Text, Is.EqualTo(StorePanel.SizeLine(4)), "1 MB over 249,920 bytes, as measured");

                _database.HistorySizeLimit = null;
                panel.Describe();
                Assert.That(History(panel).Visible, Is.False);
            }
        }

        [Test]
        public void An_entry_passed_over_is_named_on_a_single_line_and_cut_whatever_its_title_and_groups_hold()
        {
            // A title is whatever the program that wrote the entry put there: a line break, a tab
            // or any other control character is a space, a blank title is no title, and a long
            // title or group name is cut, each on its own.
            var versions = new StoreVersions();
            var longName = new string('n', 60);
            var entries = new[]
            {
                versions.Named(Identifier(0xe1), "First line\r\nsecond\tline", "Mail", Stranger()),
                versions.Named(Identifier(0xe2), " \r\n\t", "Mail", Stranger()),
                versions.Named(Identifier(0xe3), "Bell\u0007here", string.Empty, Stranger()),
                versions.Named(Identifier(0xe4), longName, longName + " / Inner\nname", Stranger()),
            };

            var lines = StorePanel.PassedOverHelp(entries).Split('\n');

            var cut = new string('n', Clipped.NameLimit) + "...";
            Assert.That(lines.Skip(1), Is.EqualTo(new[]
            {
                "Mail / First line  second line",
                "Mail / e2e2e2e2",
                "Bell here",
                cut + " / Inner name / " + cut,
            }));

            // A cut that would part a surrogate pair is made before the pair.
            var astral = char.ConvertFromUtf32(0x1F600);
            var before = new string('a', Clipped.NameLimit - 1);
            Assert.That(Clipped.Name(before + astral + "tail"), Is.EqualTo(before + "..."));
        }

        [Test]
        public void The_tooltip_names_twenty_entries_passed_over_and_counts_the_rest()
        {
            var versions = new StoreVersions();
            var many = Enumerable.Range(0, 23)
                .Select(at => versions.Named(Identifier((byte)at), "Entry " + at.ToString(CultureInfo.InvariantCulture), "Imported", Stranger()))
                .ToList();

            var lines = StorePanel.PassedOverHelp(many).Split('\n');
            Assert.That(lines.First(), Is.EqualTo(StorePanel.PassedOverFirst));
            Assert.That(lines.Skip(1).Take(20), Is.EqualTo(Enumerable.Range(0, 20).Select(at => "Imported / Entry " + at.ToString(CultureInfo.InvariantCulture))));
            Assert.That(lines.Skip(21), Is.EqualTo(new[] { "3 more entries." }));

            Assert.That(StorePanel.PassedOverHelp(many.Take(21).ToList()).Split('\n').Last(), Is.EqualTo("1 more entry."));
            Assert.That(StorePanel.PassedOverHelp(many.Take(20).ToList()).Split('\n'), Has.Length.EqualTo(21), "every entry named, and nothing counted");
        }

        [Test]
        public void A_store_past_its_share_is_headed_by_how_full_it_is_and_that_its_next_write_compacts_it_first_and_counts_the_changes_left()
        {
            // Over half of the longest string the plugin writes in `after`.
            _database.Records.Put(StoreRecords.Authority(One, 'a'));
            _database.Records.Put(Head(One, 1, string.Join(" ", Enumerable.Range(0, 4000).Select(index => index.ToString("x32", CultureInfo.InvariantCulture)))));
            int changes;
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.Room.PastShare, Is.True);
                changes = System.Math.Min(reading.Room.Writes, reading.Room.ItemsLeft);
            }

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is 50% full; its next write compacts it first."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(
                    "Nothing of the store is missing or damaged. Its next write compacts it first, as Compact store does, and has room after that.")));
                Assert.That(Rows(panel)[0], Is.EqualTo("Changes left | " + N(changes)));
                Assert.That(Rows(panel)[1], Is.EqualTo("Replaced entries | " + N(4000)));
                Assert.That(Line(panel).Visible, Is.False);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void A_store_full_for_want_of_names_is_headed_by_how_full_it_is_and_offers_Compact_store()
        {
            // `STORE.md` §643: a frozen store is whole, so the page shows its table, and the
            // compaction's ledger takes the names its summary entry has no room for, which the next
            // write of the plugin's own makes first, so the store is not headed full.
            StoreRecords.NearlyFull(_database.Records, 0);
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
            }

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is 100% full; its next write compacts it first."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(StorePanel.CompactsHelp)),
                    "no next write has room before it is compacted");
                Assert.That(Rows(panel)[0], Is.EqualTo("Changes left | 0"));
                Assert.That(Line(panel).Visible, Is.False);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.True, "the way out");
            }
        }

        [Test]
        public void A_store_past_its_share_in_items_is_headed_by_how_full_its_items_are_which_compaction_keeps()
        {
            // `STORE.md` §643: no write compacts a store whose names are below the line, and a
            // compaction would keep its items, so the headline names neither the share nor a
            // compaction made first.
            StoreRecords.NearlyFullOfItems(_database.Records, 3700);
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.Room.CompactsFirst, Is.False);
            }

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is 62% full in items; compacting leaves it past 50%. A full store takes no write that needs room."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(
                    "Nothing of the store is missing or damaged, and its next write has room.")));
            }
        }

        [Test]
        public void A_store_full_for_want_of_an_item_is_headed_full_and_withholds_Compact_store_with_why()
        {
            // A compaction moves no item here, so it gives no room to a store with no item left.
            StoreRecords.NearlyFullOfItems(_database.Records, 1);
            StoreSeeds.Revoke(_database.Store, new string('c', 64));
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
            }

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is full, and takes no write that needs room."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(
                    "Pairings, renewals and certificates a client gives up are refused until the store has room, and a certificate given up stays admitted. "
                    + "Every other request is served. A press of this tab is refused where its write needs an item more.")));
                Assert.That(Line(panel).Text, Is.EqualTo("The items compacting keeps would still fill the store."));
                Assert.That(Line(panel).Visible, Is.True);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void With_nothing_to_compact_the_press_is_off_and_a_line_states_it()
        {
            // A store written once: its summary entry names itself alone.
            StoreSeeds.Authority(_database.Store);

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Rows(panel)[1], Is.EqualTo("Replaced entries | 0"));
                Assert.That(Line(panel).Text, Is.EqualTo("Nothing to compact."));
                Assert.That(Line(panel).Visible, Is.True);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void A_compaction_that_would_leave_no_entry_holding_the_store_key_is_off_and_a_short_line_states_why()
        {
            // The only authority holding the key retired by a record its summary entry restates.
            var store = new ComposedStore(One);
            store.Add(StoreComposer.Record(One, "retired", "authority:" + Hex('a'), StoreComposer.Content(("authority", Hex('a')))));
            store.Restate(StoreComposer.Item(("authority", Hex('a')), ("kind", "retired")));

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var page = StorePanel.Of(true, reading, reading, null, null);

                Assert.That(page.Line, Is.EqualTo("Compacting would leave no entry holding the store key."));
                Assert.That(page.ShowsButton, Is.True);
                Assert.That(page.CanCompact, Is.False);
            }
        }

        [Test]
        public void Any_other_reason_the_press_is_off_is_its_line_as_a_sentence()
        {
            Assert.That(StorePanel.OffLine("the compacted store would be stopped: a summary entry is missing"),
                Is.EqualTo("The compacted store would be stopped: a summary entry is missing."));
            Assert.That(StorePanel.OffLine(CompactActs.Nothing), Is.EqualTo("Nothing to compact."));
        }

        [Test]
        public void A_stopped_store_is_headed_with_its_word_and_names_the_seal_where_that_page_offers_it()
        {
            _database = HeldBack.Database(StoreWords.Stopped);

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is stopped."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(
                    "The store is not whole. Nothing is served for this database.")));
                Assert.That(Line(panel).Text, Is.EqualTo("Seal store again, on the Certificate Authority page, lifts the stop."));
                Assert.That(Button(panel, GateTab.SealButtonName).Enabled, Is.True, "the press named is offered");
                Assert.That(ControlTree.FindByName<Control>(panel, GateTab.StoreTableName).Visible, Is.False, "no table");
                Assert.That(Button(panel, GateTab.CompactButtonName).Visible, Is.False, "no button");
            }

            using (var reading = _database.Store.Read())
            {
                var unsealable = StorePanel.Of(true, reading, reading, null, "the write would leave no entry holding the store key");
                Assert.That(unsealable.Headline, Is.EqualTo("The store is stopped."));
                Assert.That(unsealable.Line, Is.Empty, "no seal named where the page offers none");
            }
        }

        [TestCase(StoreWords.Split, "The store holds records under more than one store key. Nothing is served for this database.")]
        [TestCase(StoreWords.Outdated, "An earlier or a later plugin wrote the store, or the store holds a record this plugin does not know. Nothing is served for this database.")]
        public void A_store_held_back_by_another_word_is_headed_with_its_word_and_offers_no_command(string word, string help)
        {
            _database = HeldBack.Database(word);

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is " + word + "."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.EqualTo(Tooltips.Wrapped(help)));
                Assert.That(Line(panel).Text, Is.EqualTo(word == StoreWords.Outdated ? "Updating the plugin lifts this." : string.Empty));
                Assert.That(ControlTree.FindByName<Control>(panel, GateTab.StoreTableName).Visible, Is.False);
                Assert.That(Button(panel, GateTab.CompactButtonName).Visible, Is.False);
            }
        }

        [Test]
        public void A_store_nothing_is_written_into_in_this_session_states_it_and_why_and_offers_no_command()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            _database.Records.Unwritable = "the dialogs that would take a write back could not be watched";

            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("Nothing is written into the store of this database in this session."));
                Assert.That(Tip(panel, ControlTree.FindByName<Control>(panel, GateTab.StoreHeadlineName)), Is.Empty);
                Assert.That(Line(panel).Text, Is.EqualTo("The dialogs that would take a write back could not be watched."));
                Assert.That(Button(panel, GateTab.CompactButtonName).Visible, Is.False);
            }
        }

        [Test]
        public void A_database_with_no_store_key_states_it_has_no_store_yet()
        {
            using (var panel = NewPanel())
            {
                Front(panel);
                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("This database has no store yet."));
                Assert.That(Line(panel).Visible, Is.False);
                Assert.That(Button(panel, GateTab.CompactButtonName).Visible, Is.False);
                Assert.That(ControlTree.FindByName<Control>(panel, GateTab.StoreTableName).Visible, Is.False);
            }

            Assert.That(StorePanel.Of(false, null, null, null, null).Headline, Is.EqualTo("No database is open on this dialog."));
            Assert.That(StorePanel.Of(true, null, null, null, null).Headline, Is.EqualTo("The store of this database could not be read."));
        }

        [Test]
        public void The_press_asks_with_the_room_before_and_after_holds_the_compaction_and_the_page_reads_the_store_it_leaves()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            StoreSeeds.Name(_database.Store, "pg");
            int before;
            int moved;
            using (var reading = _database.Store.Read())
            {
                before = System.Math.Min(reading.Room.Writes, reading.Room.ItemsLeft);
                Assume.That(reading.InForce.HeadsInForce, Has.Count.EqualTo(1));
                moved = reading.InForce.After.Count - 1;
            }

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                int[] asked = null;
                panel.AskToCompact = (shownBefore, shownAfter, shownMoved, shownVersions, shownStatements) =>
                {
                    asked = new[] { shownBefore, shownAfter, shownMoved };
                    return true;
                };

                panel.CompactStore();

                Assert.That(asked, Is.Not.Null, "the question was put to the operator");
                Assert.That(asked[0], Is.EqualTo(before));
                Assert.That(asked[1], Is.GreaterThan(before), "a compacted store has more room");
                Assert.That(asked[2], Is.EqualTo(moved));
                Assert.That(pending.ActWaiting(CompactActs.Name), Is.True, "held for OK");
                Assert.That(_database.Records.Read().InForce.Ledger.Present, Is.Empty, "and nothing written before it");

                Assert.That(Text(panel, GateTab.StoreHeadlineName), Is.EqualTo("The store is 0% full. It compacts itself at 50%; a full store takes no write that needs room."));
                Assert.That(Rows(panel)[0], Is.EqualTo("Changes left | " + N(asked[1])), "the room OK leaves");
                Assert.That(Rows(panel)[1], Is.EqualTo("Replaced entries | 0"));
                Assert.That(Line(panel).Text, Is.EqualTo("Nothing to compact."));
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);
                Assert.That(Text(panel, GateTab.ResultLabelName), Is.Empty, "no echo");

                pending.Discard();
                panel.Describe();
                Assert.That(Rows(panel)[0], Is.EqualTo("Changes left | " + N(before)), "Cancel drops it");
                Assert.That(Line(panel).Text, Is.Empty);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void With_an_act_held_over_a_store_with_nothing_to_compact_the_press_is_off()
        {
            // A store written once, and a name added on the dialog: OK writes the compaction
            // before the name, over the store as it stands, and that store has nothing to compact.
            StoreSeeds.Authority(_database.Store);
            var pending = new PendingDatabase(_database, _log);
            StoreSeeds.Name(pending.Store, "pf");
            Assume.That(pending.ProfilesWaiting, Is.True);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Front(panel);
                panel.Describe();
                Assert.That(Rows(panel)[1], Is.EqualTo("Replaced entries | 1"), "the table shows the store as OK would leave it");
                Assert.That(Line(panel).Text, Is.EqualTo("Nothing to compact."));
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);

                var asked = false;
                panel.AskToCompact = (before, after, moved, versions, statements) => asked = true;
                panel.CompactStore();
                Assert.That(asked, Is.False, "no dialog over a compaction OK would leave out");
                Assert.That(pending.ActWaiting(CompactActs.Name), Is.False);
            }
        }

        [Test]
        public void With_an_act_held_after_a_compaction_landed_at_the_last_OK_the_press_is_off()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            StoreSeeds.Name(_database.Store, "pg");
            var compacting = new PendingDatabase(_database, _log);
            Assume.That(new AuthorityService(compacting.Store, _log).Compact().Succeeded, Is.True);
            Assume.That(compacting.Apply(), Is.True);

            var pending = new PendingDatabase(_database, _log);
            StoreSeeds.Name(pending.Store, "ph");
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Front(panel);
                panel.Describe();
                Assert.That(Line(panel).Text, Is.EqualTo("Nothing to compact."));
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void With_an_act_held_the_dialog_counts_the_summary_entries_the_write_at_OK_replaces()
        {
            // Three writes: two summary entries replaced and the summary entry in force. A name
            // added on the dialog would add a fourth, which OK never writes beside the compaction.
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            StoreSeeds.Name(_database.Store, "pg");
            int replaced;
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.InForce.HeadsInForce, Has.Count.EqualTo(1));
                replaced = reading.InForce.After.Count - 1;
                Assume.That(replaced, Is.EqualTo(2));
            }

            var pending = new PendingDatabase(_database, _log);
            StoreSeeds.Name(pending.Store, "ph");
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Front(panel);
                panel.Describe();
                Assert.That(Line(panel).Visible, Is.False);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.True);

                var shown = -1;
                panel.AskToCompact = (before, after, moved, versions, statements) =>
                {
                    shown = moved;
                    return true;
                };
                panel.CompactStore();
                Assert.That(shown, Is.EqualTo(replaced), "the dialog counts the write at OK");
            }

            Assert.That(pending.Apply(), Is.True);
            Assert.That(pending.Compacted.Replaced, Is.EqualTo(replaced), "and the write at OK names as many");
            Assert.That(
                _log.Entries.Select(entry => entry.Message),
                Has.Some.StartsWith(CompactActs.Name + ": the names of " + replaced.ToString(CultureInfo.InvariantCulture) + " summary entries replaced moved into the ledger of replaced entries"));
        }

        [Test]
        public void A_rule_set_after_a_compaction_is_counted_as_a_version_whose_name_the_press_moves()
        {
            // `STORE.md` §617 and §643: a row set three times and compacted, then set again, names
            // in `after` the version it replaces, which no ledger names yet. The table counts that
            // name, and the press asks with it, which is all the compaction would move of versions.
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            var node = new string('b', 32);
            StoreSeeds.Rule(_database.Store, node, ("pf", "R"));
            StoreSeeds.Rule(_database.Store, node, ("pf", "RU"));
            StoreSeeds.Rule(_database.Store, node, ("pf", "RUD"));
            var compacting = new PendingDatabase(_database, _log);
            Assume.That(new AuthorityService(compacting.Store, _log).Compact().Succeeded, Is.True);
            Assume.That(compacting.Apply(), Is.True);
            StoreSeeds.Rule(_database.Store, node, ("pf", "R"));

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Front(panel);
                panel.Describe();
                Assert.That(Rows(panel)[2], Is.EqualTo("Replaced versions | 1"));
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.True);

                var shown = -1;
                panel.AskToCompact = (before, after, moved, versions, statements) =>
                {
                    shown = versions;
                    return true;
                };
                panel.CompactStore();
                Assert.That(shown, Is.EqualTo(1), "the dialog counts the version's name the compaction moves");
            }
        }

        [Test]
        public void A_press_answered_with_Cancel_holds_nothing()
        {
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "pf");
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                panel.AskToCompact = (before, after, moved, versions, statements) => false;

                panel.CompactStore();

                Assert.That(pending.Waiting, Is.False);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void The_longest_page_names_the_longest_of_each_line()
        {
            var longest = StorePanel.Longest();

            Assert.That(longest.Rows.Select(row => row.Name), Is.EqualTo(new[] { "Changes left", "Replaced entries", "Replaced versions", "Items", "Entries", "Passed over", "Deletion records", "Store keys" }));
            Assert.That(longest.ShowsButton, Is.True);
            foreach (var headline in new[]
            {
                "The store is 49% full. It compacts itself at 50%; a full store takes no write that needs room.",
                "The store is 100% full; its next write compacts it first.",
                "The store is 100% full in items; compacting leaves it past 50%. A full store takes no write that needs room.",
                "The store is full, and takes no write that needs room.",
                "The store is outdated.",
                "Nothing is written into the store of this database in this session.",
                "The store of this database could not be read.",
            })
            {
                Assert.That(longest.Headline.Length, Is.GreaterThanOrEqualTo(headline.Length), headline);
            }

            foreach (var line in new[]
            {
                "Nothing to compact.",
                "Compacting would leave no entry holding the store key.",
                "The items compacting keeps would still fill the store.",
                "Seal store again, on the Certificate Authority page, lifts the stop.",
            })
            {
                Assert.That(longest.Line.Length, Is.GreaterThanOrEqualTo(line.Length), line);
            }

            Assert.That(longest.Line.Length, Is.GreaterThanOrEqualTo(Clipped.Limit), "a reason as long as the page cuts one");

            foreach (var limit in new[] { 0, 1, 9 })
            {
                Assert.That(longest.History.Length, Is.GreaterThanOrEqualTo(StorePanel.HistoryLine(limit).Length), limit.ToString(CultureInfo.InvariantCulture));
                Assert.That(longest.History.Length, Is.GreaterThanOrEqualTo(StorePanel.SizeLine(limit).Length), "size " + limit.ToString(CultureInfo.InvariantCulture));
            }
        }

        private AuthorityPanel NewPanel()
        {
            return new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log);
        }

        private static byte[] Identifier(byte fill)
        {
            return Enumerable.Repeat(fill, 16).ToArray();
        }

        /// <summary>Strings of the store's that no key reads, as a stranger's entry carries them.</summary>
        private static System.Collections.Generic.IReadOnlyDictionary<string, string> Stranger()
        {
            return new System.Collections.Generic.Dictionary<string, string> { { "KPG.Kind", "note" }, { "KPG.Data", "{}" } };
        }

        /// <summary>The Store page brought to the front of a panel with a window, as an operator opens it.</summary>
        private static void Front(AuthorityPanel panel)
        {
            panel.CreateControl();
            var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
            tabs.SelectedTab = ControlTree.FindByName<TabPage>(panel, GateTab.StorePageName);
            panel.PerformLayout();
        }

        private static string N(int count)
        {
            return count.ToString("N0", CultureInfo.CurrentCulture);
        }

        private static string[] Rows(Control panel)
        {
            var table = ControlTree.FindByName<TableLayoutPanel>(panel, GateTab.StoreTableName);
            return Enumerable.Range(0, table.RowCount)
                .Select(row => table.GetControlFromPosition(0, row).Text + " | " + table.GetControlFromPosition(1, row).Text)
                .ToArray();
        }

        private static Control History(Control panel)
        {
            var line = ControlTree.FindByName<Control>(panel, GateTab.StoreHistoryName);
            Assert.That(line, Is.Not.Null, "no line about the history");
            return line;
        }

        private static Control Line(Control panel)
        {
            var line = ControlTree.FindByName<Control>(panel, GateTab.StoreLineName);
            Assert.That(line, Is.Not.Null, "no line under the table");
            return line;
        }

        private static string Tip(Control panel, Control control)
        {
            var store = ControlTree.FindByName<StorePanel>(panel, "KpgStoreColumn");
            return store.Tips.GetToolTip(control);
        }

        private static string Text(Control panel, string name)
        {
            var control = ControlTree.FindByName<Control>(panel, name);
            Assert.That(control, Is.Not.Null, "no control called " + name);
            return control.Text;
        }

        private static Button Button(Control panel, string name)
        {
            var button = ControlTree.FindByName<Button>(panel, name);
            Assert.That(button, Is.Not.Null, "no button called " + name);
            return button;
        }
    }
}
