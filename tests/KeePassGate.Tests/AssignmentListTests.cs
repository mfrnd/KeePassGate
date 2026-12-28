using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The Assignments page: who is listed, how the lines are grouped and ordered, and what each
    /// line tells the pointer and a screen reader.
    /// </summary>
    /// <remarks>
    /// Through the list's own methods, and through a click on a heading for the wiring. The menu,
    /// which is the keyboard's way to group, is driven through a real message loop in
    /// `AssignmentListMenuTests`.
    /// </remarks>
    [TestFixture]
    public sealed class AssignmentListTests
    {
        [Test]
        public void Lines_are_grouped_by_client_and_the_client_is_named_on_its_group_s_first_line_alone()
        {
            var nightly = Record("agent-nightly", "reader", "ops");
            var backup = Record("agent-backup", "reader");

            using (var list = Filled(null, nightly, backup))
            {
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client), "by client until a heading is clicked");
                Assert.That(Shown(list), Is.EqualTo(new[]
                {
                    new[] { "agent-backup", "reader" },
                    new[] { "agent-nightly", "ops" },
                    new[] { string.Empty, "reader" },
                }));
                Assert.That(list.Rows.Select(row => row.First), Is.EqualTo(new[] { true, true, false }));
                Assert.That(list.Rows.Select(row => row.Last), Is.EqualTo(new[] { true, false, true }),
                    "the rule under each group's last line, the list's last line among them");
                Assert.That(Glyphs(list), Is.EqualTo(new[] { SortOrder.Ascending, SortOrder.None }));
            }
        }

        [Test]
        public void A_click_on_a_heading_groups_by_the_column_of_that_heading()
        {
            using (var list = Filled(null, Record("agent-nightly", "reader", "ops")))
            {
                GridPresses.Heading(Grid(list), 1);
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Profile));

                GridPresses.Heading(Grid(list), 0);
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client));
            }
        }

        [Test]
        public void A_click_on_the_profile_heading_groups_by_profile_and_a_second_reverses_the_groups_alone()
        {
            var nightly = Record("agent-nightly", "reader", "ops");
            var backup = Record("agent-backup", "reader");

            using (var list = Filled(null, nightly, backup))
            {
                list.GroupBy(AssignmentGrouping.Profile);

                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Profile));
                Assert.That(list.Reversed, Is.False);
                Assert.That(Shown(list), Is.EqualTo(new[]
                {
                    new[] { "agent-nightly", "ops" },
                    new[] { "agent-backup", "reader" },
                    new[] { "agent-nightly", string.Empty },
                }), "each profile on its group's first line, its clients by name under it");
                Assert.That(Glyphs(list), Is.EqualTo(new[] { SortOrder.None, SortOrder.Ascending }));

                list.GroupBy(AssignmentGrouping.Profile);

                Assert.That(list.Reversed, Is.True);
                Assert.That(Shown(list), Is.EqualTo(new[]
                {
                    new[] { "agent-backup", "reader" },
                    new[] { "agent-nightly", string.Empty },
                    new[] { "agent-nightly", "ops" },
                }), "the groups turn round and each still reads down by the other column");
                Assert.That(Glyphs(list), Is.EqualTo(new[] { SortOrder.None, SortOrder.Descending }));

                list.GroupBy(AssignmentGrouping.Client);

                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client));
                Assert.That(list.Reversed, Is.False, "another column groups from the start");
                Assert.That(Shown(list)[0], Is.EqualTo(new[] { "agent-backup", "reader" }));
            }
        }

        [Test]
        public void Two_clients_under_one_name_are_two_groups_told_apart_by_the_start_of_their_keys()
        {
            var first = Record("agent", "ops");
            var second = Record("agent", "ops");
            var short1 = first.ClientKey.Substring(0, 8);
            var short2 = second.ClientKey.Substring(0, 8);

            using (var list = Filled(null, first, second, Record("agent-other", "ops")))
            {
                var expected = new[] { "agent (" + short1 + ")", "agent (" + short2 + ")" }
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .Concat(new[] { "agent-other" });

                Assert.That(Shown(list).Select(line => line[0]), Is.EqualTo(expected));
                Assert.That(list.Rows.Select(row => row.First), Is.EqualTo(new[] { true, true, true }),
                    "a group for each client key, never a group for the name");

                list.GroupBy(AssignmentGrouping.Profile);

                Assert.That(Shown(list).Select(line => line[1]), Is.EqualTo(new[] { "ops", string.Empty, string.Empty }));
                Assert.That(Shown(list).Select(line => line[0]), Is.EqualTo(expected));
            }
        }

        [Test]
        public void A_profile_the_database_no_longer_names_is_dimmed_and_marked_removed()
        {
            var record = Record("agent-fictitious", "reader", "ops");

            using (var list = Filled(new[] { "reader" }, record))
            {
                var grid = Grid(list);

                Assert.That(Shown(list), Is.EqualTo(new[]
                {
                    new[] { "agent-fictitious", "ops" + ClientList.RemovedSuffix },
                    new[] { string.Empty, "reader" },
                }));
                Assert.That(grid.Rows[0].Cells[1].Style.ForeColor, Is.EqualTo(SystemColors.GrayText));
                Assert.That(grid.Rows[0].Cells[1].InheritedStyle.SelectionForeColor,
                    Is.EqualTo(grid.DefaultCellStyle.SelectionForeColor), "a selected line keeps the grid's colors");
                Assert.That(grid.Rows[1].Cells[1].Style.ForeColor, Is.EqualTo(Color.Empty));
                Assert.That(list.Rows[0].Removed, Is.True);
            }

            using (var list = Filled(null, record))
            {
                Assert.That(list.Rows.Any(row => row.Removed), Is.False,
                    "without the database's list, no profile is marked as removed");
            }
        }

        [Test]
        public void Every_line_tells_the_pointer_and_a_screen_reader_both_halves_of_its_pair()
        {
            var record = Record("agent-nightly", "reader", "ops");

            using (var list = Filled(new[] { "reader" }, record))
            {
                var grid = Grid(list);

                // The second line's client cell is empty, and its tooltip still names the client.
                var tip = Plain(grid.Rows[1].Cells[0].ToolTipText).Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                Assert.That(tip, Is.EqualTo(new[] { "agent-nightly", "Profile reader", "Client key " + record.ClientKey }));
                Assert.That(grid.Rows[1].Cells[1].ToolTipText, Is.EqualTo(grid.Rows[1].Cells[0].ToolTipText));
                Assert.That(Plain(grid.Rows[0].Cells[1].ToolTipText), Does.Contain("Profile ops" + ClientList.RemovedSuffix));

                Assert.That(grid.Rows[1].AccessibilityObject.Name, Is.EqualTo("agent-nightly, reader"));

                // The focus is on a cell, so each cell names both halves too, and the empty cell is
                // an empty value.
                Assert.That(grid.Rows[1].Cells.Cast<DataGridViewCell>().Select(cell => cell.AccessibilityObject.Name),
                    Is.All.EqualTo("agent-nightly, reader"));
                Assert.That(grid.Rows[1].Cells[0].AccessibilityObject.Value, Is.Empty);
                Assert.That(grid.AccessibilityObject.Description, Is.EqualTo("Grouped by client"));

                list.GroupBy(AssignmentGrouping.Client);
                Assert.That(grid.AccessibilityObject.Description, Is.EqualTo("Grouped by client, in reverse order"));

                list.GroupBy(AssignmentGrouping.Profile);
                Assert.That(grid.AccessibilityObject.Description, Is.EqualTo("Grouped by profile"));

                Assert.That(Shown(list)[1], Is.EqualTo(new[] { "agent-nightly", "reader" }));
                Assert.That(grid.Rows[0].AccessibilityObject.Name, Is.EqualTo("ops" + ClientList.RemovedSuffix + ", agent-nightly"),
                    "the group's key first, whichever column groups");
            }
        }

        [Test]
        public void Only_the_clients_the_Clients_page_counts_are_listed()
        {
            // Each admits nobody, so none holds a profile that grants anything: an admission of an
            // authority not served, a certificate listed twice, a renewal that does not count, a
            // certificate the gate refuses before its dates or on them, and a record that does not
            // read.
            var counted = Record("agent-counted", "ops");
            var notServed = Record("agent-elsewhere", "ops");
            var twice = Record("agent-twice", "ops");
            var uncounted = Record("agent-uncounted", "ops");
            var stranger = Record("agent-stranger", "ops");
            var notForClients = Record("agent-host", "ops");
            var early = Record("agent-early", "ops");
            var unanswered = Record("agent-unanswered", "ops");
            AdmissionRecord expired;
            using (var certificate = Minted.Named("CN=agent-expired")
                       .Lasting(DateTimeOffset.UtcNow.AddDays(-30), DateTimeOffset.UtcNow.AddDays(-1))
                       .SelfSigned()
                       .Read())
            {
                expired = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow.AddDays(-20), new[] { "ops" }, InventedIssuer.Id);
            }

            var records = new[] { counted, notServed, twice, uncounted, stranger, notForClients, early, unanswered, expired };
            var listing = new AdmissionListing(
                records,
                new Dictionary<AdmissionRecord, AdmissionStanding>
                {
                    { notServed, AdmissionStanding.NotServed },
                    { twice, AdmissionStanding.Twice },
                    { uncounted, AdmissionStanding.Uncounted },
                },
                new[] { new UnreadAdmission(new string('e', 32), new string('c', 64), null) },
                0,
                true);
            var reaches = Reaching(counted, notServed, twice, uncounted, expired);
            reaches[stranger.AdmissionKey] = ClientReach.Stranger;
            reaches[notForClients.AdmissionKey] = ClientReach.NotForClients;
            reaches[early.AdmissionKey] = ClientReach.NotYetValid;

            using (var list = new AssignmentList())
            {
                list.Fill(listing, reaches, null, DateTimeOffset.UtcNow);

                Assert.That(list.Rows.Select(row => row.Client), Is.EqualTo(new[] { "agent-counted" }));
            }
        }

        [Test]
        public void A_renewed_client_holds_every_profile_of_its_certificates_that_count_under_one_name()
        {
            var older = Record("agent-renewing", "reader");
            AdmissionRecord renewed;
            using (var certificate = Certificate("agent-renewing"))
            {
                renewed = AdmissionRecord.For(
                    certificate, older.Admitted.AddMinutes(1), new[] { "ops", "reader" }, InventedIssuer.Id, older.ClientKey, older.AdmissionKey);
            }

            using (var list = Filled(null, renewed, older, Record("agent-idle")))
            {
                Assert.That(Shown(list), Is.EqualTo(new[]
                {
                    new[] { "agent-renewing", "ops" },
                    new[] { string.Empty, "reader" },
                }), "a profile held twice is one line, and a client that holds no profile has none");
                Assert.That(list.Rows.Select(row => row.ClientKey).Distinct(), Is.EqualTo(new[] { older.ClientKey }));
            }
        }

        [Test]
        public void An_empty_and_an_unread_listing_each_have_their_own_line_and_a_filled_listing_none()
        {
            using (var list = new AssignmentList())
            {
                list.Fill(new AdmissionListing(Array.Empty<AdmissionRecord>(), true), null, null, DateTimeOffset.UtcNow);
                Assert.That(list.Stated, Is.EqualTo(AssignmentList.EmptyText));

                list.Fill(new AdmissionListing(Array.Empty<AdmissionRecord>(), false), null, null, DateTimeOffset.UtcNow);
                Assert.That(list.Stated, Is.EqualTo(ClientList.UnreadableText), "not read is not nobody");

                var record = Record("agent-fictitious", "ops");
                list.Fill(new AdmissionListing(new[] { record }, true), Reaching(record), null, DateTimeOffset.UtcNow);
                Assert.That(list.Stated, Is.Null);
            }
        }

        [Test]
        public void A_group_asked_for_is_selected_whole_in_the_grouping_asked_for()
        {
            var nightly = Record("agent-nightly", "reader", "ops");
            var backup = Record("agent-backup", "reader");

            using (var list = Filled(null, nightly, backup))
            {
                list.SelectGroup(AssignmentGrouping.Profile, "reader");

                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Profile));
                Assert.That(list.SelectedLines, Is.EqualTo(new[] { 1, 2 }));
                Assert.That(list.SelectedLines.Select(at => list.Rows[at].Profile), Is.All.EqualTo("reader"));

                list.SelectGroup(AssignmentGrouping.Client, nightly.ClientKey);

                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client));
                Assert.That(list.SelectedLines, Is.EqualTo(new[] { 1, 2 }));
                Assert.That(list.SelectedLines.Select(at => list.Rows[at].ClientKey), Is.All.EqualTo(nightly.ClientKey));

                list.SelectGroup(AssignmentGrouping.Client, new string('0', 64));

                Assert.That(list.SelectedLines, Is.Empty, "a client with no line here selects nothing");
                Assert.That(list.Stated, Is.EqualTo(AssignmentList.ClientMissingText));

                list.SelectGroup(AssignmentGrouping.Profile, "nobody");
                Assert.That(list.Stated, Is.EqualTo(AssignmentList.ProfileMissingText));

                list.SelectGroup(AssignmentGrouping.Profile, "reader");
                Assert.That(list.Stated, Is.Null, "the line goes with the next group");
            }
        }

        [Test]
        public void A_group_asked_for_keeps_an_order_reversed_by_the_operator_and_the_selection_follows_a_regroup()
        {
            var nightly = Record("agent-nightly", "reader", "ops");
            var backup = Record("agent-backup", "reader");

            using (var list = Filled(null, nightly, backup))
            {
                list.GroupBy(AssignmentGrouping.Client);
                Assume.That(list.Reversed, Is.True);

                list.SelectGroup(AssignmentGrouping.Client, backup.ClientKey);

                Assert.That(list.Reversed, Is.True, "the order stays as the operator left it");
                Assert.That(list.SelectedLines, Is.EqualTo(new[] { 2 }));

                list.GroupBy(AssignmentGrouping.Profile);

                Assert.That(list.SelectedLines.Select(at => list.Rows[at].Client), Is.EqualTo(new[] { "agent-backup" }),
                    "the pair selected is still the pair selected");

                list.Fill(
                    new AdmissionListing(new[] { nightly, backup }, true), Reaching(nightly, backup), null, DateTimeOffset.UtcNow);

                Assert.That(list.SelectedLines.Select(at => list.Rows[at].Client), Is.EqualTo(new[] { "agent-backup" }),
                    "and a refill from the database keeps it");
            }
        }

        [Test]
        public void Each_heading_s_tooltip_explains_grouping_and_the_grid_is_named_for_a_screen_reader()
        {
            using (var list = new AssignmentList())
            {
                var grid = Grid(list);

                Assert.That(grid.AccessibleName, Is.EqualTo(AssignmentList.ListLabel));
                Assert.That(grid.ReadOnly, Is.True);
                Assert.That(grid.Columns.Cast<DataGridViewColumn>().Select(column => column.HeaderText),
                    Is.EqualTo(new[] { AssignmentList.ClientHeader, AssignmentList.ProfileHeader }));
                Assert.That(grid.Columns.Cast<DataGridViewColumn>().Select(column => column.ToolTipText),
                    Is.All.EqualTo(AssignmentList.HeaderTip));
                Assert.That(grid.Columns.Cast<DataGridViewColumn>().Select(column => column.SortMode),
                    Is.All.EqualTo(DataGridViewColumnSortMode.Programmatic),
                    "the grid sorting a column itself would sort a group's empty cells apart from it");
            }
        }

        /// <summary>A list filled with these admissions, every certificate reaching.</summary>
        private static AssignmentList Filled(ICollection<string> named, params AdmissionRecord[] records)
        {
            var list = new AssignmentList();
            list.Fill(new AdmissionListing(records, true), Reaching(records), named, DateTimeOffset.UtcNow);
            return list;
        }

        /// <summary>The gate's answer before the dates, that each of these certificates gets that far.</summary>
        private static Dictionary<string, ClientReach> Reaching(params AdmissionRecord[] records)
        {
            return records.ToDictionary(record => record.AdmissionKey, record => ClientReach.Reaches, StringComparer.Ordinal);
        }

        /// <summary>The text each line shows, its two cells in order.</summary>
        private static string[][] Shown(AssignmentList list)
        {
            return Grid(list).Rows.Cast<DataGridViewRow>()
                .Select(row => row.Cells.Cast<DataGridViewCell>()
                    .Select(cell => Convert.ToString(cell.Value, CultureInfo.InvariantCulture))
                    .ToArray())
                .ToArray();
        }

        private static SortOrder[] Glyphs(AssignmentList list)
        {
            return Grid(list).Columns.Cast<DataGridViewColumn>().Select(column => column.HeaderCell.SortGlyphDirection).ToArray();
        }

        private static DataGridView Grid(AssignmentList list)
        {
            var grid = ControlTree.FindByName<DataGridView>(list, AssignmentList.ListName);
            Assert.That(grid, Is.Not.Null, "the list has no grid on it");
            return grid;
        }

        private static string Plain(string tip)
        {
            return tip.Replace(Tooltips.LeftToRightMark.ToString(), string.Empty);
        }

        private static readonly DateTimeOffset Made = new DateTimeOffset(2026, 8, 15, 9, 0, 0, TimeSpan.Zero);

        private static int _made;

        private static AdmissionRecord Record(string name, params string[] profiles)
        {
            using (var certificate = Certificate(name))
            {
                _made++;
                return AdmissionRecord.For(certificate, Made.AddMinutes(-_made), profiles, InventedIssuer.Id);
            }
        }

        private static X509Certificate2 Certificate(string name)
        {
            return Minted.Named("CN=" + name)
                .Lasting(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(30))
                .SelfSigned()
                .Read();
        }
    }
}
