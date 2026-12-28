using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The seal's dialog, `STORE.md` §625: every string it shows, from what the stopped store
    /// lost; its buttons and Escape; and the room it takes at every scaling, nothing scrolling
    /// sideways.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class SealFormTests
    {
        private const int SmallestScreenWidth = 1024;

        /// <summary>
        /// The height of the working area of the smallest screen the dialog has to fit, at 100%: a
        /// screen 768 pixels tall less a taskbar of 48.
        /// </summary>
        private const int SmallestWorkingHeight = 720;

        private static readonly string Node = new string('1', 32);

        [Test]
        public void A_ledger_lost_by_its_deletion_record_is_a_row_above_the_summary_entries_it_answered()
        {
            // `STORE.md` §625: the ledger named the summary entries before the compaction's, and is
            // deleted for good with a deletion record; deleted with none, there is no row for it.
            var store = new ComposedStore(One);
            var first = store.Head;
            store.Drop(first);
            store.Delete(first);
            var second = store.Add(Head(One, 2, string.Empty));
            store.Drop(second);
            store.Delete(second);
            store.Add(Head(One, 3, string.Empty));
            var ledger = StoreComposer.Record(One, "replaced", "store", StoreComposer.Content(), 0, new[] { first.Hex, second.Hex });

            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                Assert.That(Shown(Rows(losses)), Is.EqualTo(new[] { "2 summary entries | The store | Replaced by a new one" }), "no row for a ledger without a deletion record");
                Assert.That(SealSummary.ReasonOf(losses), Is.EqualTo("The store is stopped: 2 summary entries were deleted."));
            }

            store.Deleted.Add(ledger.Identifier);
            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                Assert.That(SealSummary.ReasonOf(losses), Is.EqualTo("The store is stopped: its list of replaced entries was deleted."));
                var rows = Rows(losses);
                Assert.That(Shown(rows), Is.EqualTo(new[]
                {
                    "List of replaced entries | The store | Replaced by a new one",
                    "2 summary entries | The store | Replaced by a new one",
                }));
                Assert.That(Plain(rows[0].Tip), Does.StartWith("Every deleted summary entry is taken as replaced by the plugin").And.Contain(ledger.Hex));
                Assert.That(rows[1].Tip, Does.Contain(first.Hex).And.Contain(second.Hex));
            }
        }

        [Test]
        public void A_ledger_lost_over_trimmed_versions_leaves_each_of_their_rules_a_row_that_grants_nothing()
        {
            // `STORE.md` §625: the ledger named the row's replaced versions, each deleted with a
            // deletion record, and is deleted for good with its own.
            var store = new ComposedStore(One);
            var row = StoreComposer.RowObject(Node, "ops");
            var trimmed = StoreComposer.RuleVersion(One, row, "row:R");
            var standing = StoreComposer.RuleVersion(One, row, "row:RU");
            store.Deleted.Add(trimmed.Identifier);
            store.Add(standing);
            store.Restate(StoreComposer.RuleVersionItem(standing, row, "row:RU"));
            var ledger = store.Add(StoreComposer.Record(One, "replaced", "store", StoreComposer.Content(), 0, new[] { trimmed.Hex }));
            store.Drop(ledger);
            store.Delete(ledger);

            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                Assert.That(SealSummary.ReasonOf(losses), Is.EqualTo("The store is stopped: its list of replaced entries was deleted."));
                Assert.That(losses.DeletedAlone, Is.True);
                Assert.That(Shown(Rows(losses)), Is.EqualTo(new[]
                {
                    "List of replaced entries | The store | Replaced by a new one",
                    "Rule for \"ops\" | Banking | Grants nothing until set again",
                }));
            }
        }

        [Test]
        public void A_rule_lost_by_a_version_that_differs_from_its_item_is_no_deleted_entry()
        {
            var store = new ComposedStore(One);
            var row = StoreComposer.RowObject(Node, "ops");
            var differing = StoreComposer.RuleVersion(One, row, "row:RU");
            store.Add(differing);
            store.Restate(StoreComposer.RuleVersionItem(differing, row, "row:RUD"));
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 9, new string('5', 64)));

            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                Assume.That(losses.Lost.Select(loss => loss.Object), Is.EqualTo(new[] { row }));
                Assert.That(losses.DeletedAlone, Is.False);
            }
        }

        [Test]
        public void Each_kind_of_loss_is_a_row_of_its_entry_its_owner_and_its_state_after_sealing()
        {
            var store = Stopped(out var revokedApart, out var damaged);
            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                var rows = SealSummary.RowsOf(
                    losses,
                    node => node == Node ? "Banking" : null,
                    client => client == Hex('e') ? "agent-7" : null);

                Assert.That(Shown(rows), Is.EquivalentTo(new[]
                {
                    "Summary entry | The store | Replaced by a new one",
                    "Rule for \"ops\" | Banking | Grants nothing until set again",
                    "Switch for unnamed profiles | Banking | Refuses them until set again",
                    "Answer to renewals | agent-7 (eeeeeeee) | Refused until allowed again",
                    "Revocation | agent-7 (" + revokedApart.Substring(0, 8) + ") | Stays revoked",
                    "Damaged entry | " + damaged.Substring(0, 8) + " | Deleted",
                }));
                Assert.That(rows.Single(row => row.Entry == SealSummary.Damaged).Tip, Does.Contain(damaged));

                using (var form = new SealForm(new SealSummary(SealSummary.ReasonOf(losses), SealSummary.OverAffected, rows, "Kept: 1 authority.")))
                {
                    Assert.That(form.Text, Is.EqualTo("Seal the store again"));
                    Assert.That(Text(form, "KpgSealReason"), Is.EqualTo("The store is stopped: its summary entry was deleted."));
                    Assert.That(Text(form, "KpgSealOver"), Is.EqualTo("Affected entries:"));
                    Assert.That(Text(form, "KpgSealLimit"), Is.EqualTo("Entries deleted without a deletion record are missing from this list."));
                    Assert.That(Text(form, "KpgSealConsequence"), Is.EqualTo(
                        "Sealing accepts the current state, in this copy and in every copy synchronized with it."));
                    Assert.That(Text(form, GateTab.SealKeptLabelName), Is.EqualTo("Kept: 1 authority."));
                    var list = ControlTree.FindByName<ListView>(form, GateTab.SealListName);
                    Assert.That(
                        list.Items.Cast<ListViewItem>().Select(item => item.Text + " | " + item.SubItems[1].Text + " | " + item.SubItems[2].Text),
                        Is.EqualTo(Shown(rows)));
                    Assert.That(list.Items.Cast<ListViewItem>().Select(item => item.ToolTipText), Is.EqualTo(rows.Select(row => row.Tip)));
                    Assert.That(list.Columns.Cast<ColumnHeader>().Select(column => column.Text), Is.EqualTo(new[] { "Entry", "Belongs to", "After sealing" }));
                }
            }
        }

        [Test]
        public void A_node_and_a_client_the_database_does_not_hold_are_named_as_such()
        {
            using (var reading = Stopped(out _, out _).Read())
            {
                var rows = SealSummary.RowsOf(StoreLosses.Of(reading), node => null, client => null);

                Assert.That(rows.Single(row => row.Entry == "Rule for \"ops\"").BelongsTo, Is.EqualTo("Not in this database"));
                Assert.That(rows.Single(row => row.Entry == SealSummary.Answer).BelongsTo, Is.EqualTo("Client eeeeeeee"));
            }
        }

        [Test]
        public void A_row_s_tooltip_holds_a_long_name_whole_under_the_result()
        {
            var title = "A group with a title longer than the column that shows it, " + new string('x', 60);
            using (var reading = Stopped(out _, out _).Read())
            {
                var row = SealSummary.RowsOf(StoreLosses.Of(reading), node => title, client => null).Single(listed => listed.Entry == "Rule for \"ops\"");

                Assert.That(Plain(row.Tip).Split(new[] { Environment.NewLine }, StringSplitOptions.None).Take(2), Is.EqualTo(new[]
                {
                    "The rule can be set again on the KPG tab of the group or the entry.",
                    "Rule for \"ops\", " + title,
                }));
            }
        }

        [Test]
        public void A_lost_version_of_a_recycle_bin_is_a_row_of_its_group_that_stays_out_of_reach()
        {
            // `STORE.md` §619 and §625: the group named by its title, as a rule's row names its
            // node, or as a node the database does not hold; never as a rule, since the seal
            // writes nothing for it.
            var group = new string('b', 32);
            var store = new ComposedStore(One);
            store.Tree.Add(StoreComposer.BytesOf(group));
            store.Deleted.Add(StoreComposer.RuleVersion(One, StoreBins.ObjectOf(group), StoreBins.Held).Identifier);
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 9, new string('5', 64)));

            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                Assume.That(losses, Is.Not.Null, "the store is stopped");
                var named = SealSummary.RowsOf(losses, node => node == group ? "Recycle Bin (2)" : null, client => null);
                var row = named.Single(listed => listed.Entry == SealSummary.RecycleBin);

                Assert.That(Shown(new[] { row }), Is.EqualTo(new[] { "Recycle bin | Recycle Bin (2) | Stays hidden from clients" }));
                Assert.That(Plain(row.Tip), Does.StartWith("Clients cannot see this group until it is released on the Store page."));
            }
        }

        [Test]
        public void A_recycle_bin_a_damaged_version_leaves_refusing_reads_as_a_lost_version_of_the_bin_does()
        {
            // The bin's version is damage and no summary entry restates it: the deletion record the
            // seal writes for it holds the group out of reach, and only a release settles that.
            var group = new string('b', 32);
            var store = new ComposedStore(One);
            store.Tree.Add(StoreComposer.BytesOf(group));
            var version = store.Add(StoreComposer.RuleVersion(One, StoreBins.ObjectOf(group), StoreBins.Held));
            store.Replace(version, "{\"edited\":\"\"}");
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 9, new string('5', 64)));

            using (var reading = store.Read())
            {
                var losses = StoreLosses.Of(reading);
                Assume.That(losses.RefusesAfter, Is.EqualTo(new[] { StoreBins.ObjectOf(group) }));

                Assert.That(
                    Shown(SealSummary.RowsOf(losses, node => "Recycle Bin (2)", client => null)),
                    Has.Member("Recycle bin | Recycle Bin (2) | Stays hidden from clients"));
            }
        }

        [Test]
        public void A_store_set_aside_is_a_row_naming_the_key_that_is_gone()
        {
            // The stop a start or a store kept wrote under the store key, naming a key found nowhere.
            var store = new ComposedStore(One);
            var stop = store.Kept(One, Two);
            using (var reading = store.Read())
            {
                var summary = SealSummary.Of(StoreLosses.Of(reading), reading, node => null, client => null);

                Assert.That(summary.Reason, Is.EqualTo("The store is stopped: it was replaced by a store that is no longer in this database."));
                Assert.That(summary.Over, Is.EqualTo("Affected entries:"));
                Assert.That(Shown(summary.Rows), Is.EqualTo(new[]
                {
                    "Record of a replaced store | Store key " + StoreComposer.KeyName(Two).Substring(0, 8) + " | This store is served again",
                }));
                Assert.That(summary.Rows.Single().Tip, Does.Contain(stop.Hex));
            }
        }

        [Test]
        public void A_row_s_tooltip_carries_every_deletion_record_that_tells_of_its_object()
        {
            var store = Stopped(out _, out _);
            store.Delete(StoreComposer.IdentifierOf(One, "version", "rule:" + Node, StoreComposer.ProfileTag(One, "ops"), new string('8', 64)));
            var losses = StoreLosses.Of(store.Read());
            var lost = losses.Lost.Single(loss => loss.Object == StoreComposer.RowObject(Node, "ops")).Lost;
            Assume.That(lost, Has.Count.EqualTo(2), "two deletion records for the row");

            var row = SealSummary.RowsOf(losses, node => "Banking", client => null).Single(listed => listed.Entry == "Rule for \"ops\"");

            foreach (var identifier in lost)
            {
                Assert.That(row.Tip, Does.Contain(identifier));
            }
        }

        [Test]
        public void A_revocation_s_and_a_retirement_s_tooltips_carry_the_whole_key_and_every_deletion_record_that_tells_of_them()
        {
            var store = Stopped(out var revoked, out _);
            var retirement = StoreComposer.IdentifierOf(One, "retired", "authority:" + Hex('a'), 0, new string('5', 64));
            store.Delete(retirement);
            var losses = StoreLosses.Of(store.Read());

            var rows = SealSummary.RowsOf(losses, node => null, client => null);

            var revocation = rows.Single(row => row.Entry == SealSummary.Revocation);
            Assert.That(revocation.Tip, Does.Contain(revoked));
            Assert.That(revocation.Tip, Does.Contain(StoreComposer.HexOf(StoreComposer.IdentifierOf(One, "revoked", "client:" + Hex('e'), 0, new string('7', 64)))));
            var retired = rows.Single(row => row.Entry == SealSummary.Retirement);
            Assert.That(retired.Tip, Does.Contain(Hex('a')));
            Assert.That(retired.Tip, Does.Contain(StoreComposer.HexOf(retirement)));
        }

        [Test]
        public void A_decision_whose_subject_the_database_names_nowhere_is_a_row_of_its_kind_with_every_deletion_record_in_its_tooltip()
        {
            // `STORE.md` §611 and §625: a revocation told by two deletion records, a retirement,
            // a removal and a certificate taken away, each of a subject no record or item names,
            // which the seal restates with no subject; and a revocation an item with no subject
            // already carries, which no deletion record alone tells of.
            var store = new ComposedStore(One);
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 9, new string('5', 64)));
            var revocation = StoreComposer.IdentifierOf(One, "revoked", "client:" + Hex('c'), 0, new string('5', 64));
            var again = StoreComposer.IdentifierOf(One, "revoked", "client:" + Hex('c'), 0, new string('6', 64));
            var retirement = StoreComposer.IdentifierOf(One, "retired", "authority:" + Hex('9'), 0, new string('5', 64));
            var removal = StoreComposer.IdentifierOf(One, "removed", "profile:reader", 0, new string('5', 64));
            var carried = StoreComposer.IdentifierOf(One, "revoked", "client:" + Hex('d'), 0, new string('5', 64));
            var withdrawal = StoreComposer.IdentifierOf(One, "withdrawn", "certificate:" + Hex('b'), 0, new string('5', 64));
            foreach (var deleted in new[] { revocation, again, retirement, removal, withdrawal, carried })
            {
                store.Deleted.Add(deleted);
            }

            store.Restate(StoreComposer.Item(("hash", StoreComposer.HexOf(carried).Substring(0, 16)), ("kind", "revoked")));
            using (var reading = store.Read())
            {
                var rows = SealSummary.RowsOf(StoreLosses.Of(reading), node => null, client => null);

                Assert.That(
                    Shown(rows),
                    Is.EqualTo(new[]
                    {
                        "Summary entry | The store | Replaced by a new one",
                        "Revocation | Not in this database | Stays revoked",
                        "Removal of a profile | Not in this database | Stays removed",
                        "Certificate taken away | Not in this database | Stays taken away",
                        "Retirement of an authority | Not in this database | Stays retired",
                    }));
                var revoked = rows.Single(row => row.Entry == SealSummary.Revocation);
                Assert.That(revoked.Tip, Does.Contain(StoreComposer.HexOf(revocation)).And.Contain(StoreComposer.HexOf(again)));
                Assert.That(revoked.Tip, Does.Not.Contain(StoreComposer.HexOf(carried)), "the revocation an item carries is no row");
                Assert.That(rows.Single(row => row.Entry == SealSummary.Retirement).Tip, Does.Contain(StoreComposer.HexOf(retirement)));
                Assert.That(rows.Single(row => row.Entry == SealSummary.Removal).Tip, Does.Contain(StoreComposer.HexOf(removal)));
                Assert.That(rows.Single(row => row.Entry == SealSummary.Withdrawn).Tip, Does.StartWith("The certificate is refused, as before.").And.Contain(StoreComposer.HexOf(withdrawal)));
            }
        }

        [Test]
        public void Every_control_on_it_carries_a_name()
        {
            var rows = new[] { new SealRow(SealSummary.SummaryEntry, "The store", "Replaced by a new one", "The seal writes a new summary entry.", Array.Empty<string>()) };
            using (var form = new SealForm(new SealSummary("The store is stopped.", SealSummary.OverAffected, rows, "Kept: 1 authority.")))
            {
                Assert.That(Unnamed.On(form), Is.Empty);
            }
        }

        [Test]
        public void With_nothing_to_list_a_line_takes_the_list_s_place()
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            using (var reading = store.Read())
            using (var form = new SealForm(SealSummary.Of(StoreLosses.Of(reading), reading, node => null, client => null)))
            {
                Assert.That(Text(form, "KpgSealReason"), Is.EqualTo("The store is stopped: it has no valid summary entry."));
                Assert.That(Text(form, "KpgSealOver"), Is.EqualTo("Deleted entries: none found."));
                Assert.That(ControlTree.FindByName<ListView>(form, GateTab.SealListName), Is.Null, "no list");
            }
        }

        [Test]
        public void Seal_again_is_the_default_and_Escape_cancels()
        {
            using (var form = new SealForm(new SealSummary("The store is stopped.", SealSummary.NoneFound, Array.Empty<SealRow>(), "Kept: nothing.")))
            {
                Assert.That(((Button)form.AcceptButton).Name, Is.EqualTo(GateTab.SealConfirmButtonName));
                Assert.That(((Button)form.AcceptButton).Text, Is.EqualTo("Seal again"));
                Assert.That(((Button)form.CancelButton).Name, Is.EqualTo(GateTab.SealCancelButtonName), "Escape presses Cancel");
                form.Cancel();
                Assert.That(form.Sealed, Is.False);
            }

            using (var form = new SealForm(new SealSummary("The store is stopped.", SealSummary.NoneFound, Array.Empty<SealRow>(), "Kept: nothing.")))
            {
                form.Seal();
                Assert.That(form.Sealed, Is.True);
            }
        }

        [Test]
        public void The_line_of_what_the_seal_keeps_leaves_out_a_count_of_none()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            using (var reading = store.Read())
            {
                Assert.That(SealSummary.KeptOf(reading), Is.EqualTo("Kept: 1 authority."));
            }

            using (var reading = Stopped(out _, out _).Read())
            {
                Assert.That(SealSummary.KeptOf(reading), Is.EqualTo("Kept: 1 authority, 1 group or entry with rules, 1 refusal of renewals."));
            }

            var none = new ComposedStore(One);
            none.Drop(none.Authority);
            none.Add(StoreComposer.Record(One, "retired", "authority:" + Hex('a'), StoreComposer.Content(("authority", Hex('a')), ("storeKey", StoreComposer.HexOf(One)))));
            Assert.That(SealSummary.KeptOf(none.Read()), Is.EqualTo("Kept: nothing."));
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void A_hundred_rows_of_the_longest_texts_fit_at_any_scaling_and_nothing_scrolls_sideways(float scaling)
        {
            var rows = Enumerable.Range(0, 100)
                .Select(at => new SealRow(
                    "Rule for \"" + new string('w', 64) + "\"",
                    new string('W', 64),
                    SealSummary.GrantsNothing,
                    "The rule can be set again on the KPG tab of the group or the entry.",
                    new[] { new string('5', 32) }))
                .ToList();
            const string reason = "The store is stopped: it was replaced by a store that is no longer in this database.";
            const string kept = "Kept: 9,999 authorities, 9,999 clients, 9,999 profiles, 9,999 groups or entries with rules, 9,999 refusals of renewals.";
            using (var larger = new Font(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * scaling, Control.DefaultFont.Style))
            using (var form = new SealForm(new SealSummary(reason, SealSummary.OverAffected, rows, kept), larger))
            {
                form.CreateControl();
                form.PerformLayout();

                var room = form.PreferredSize - (form.Size - form.ClientSize);
                Assert.That(form.PreferredSize.Width, Is.LessThanOrEqualTo(SmallestScreenWidth * scaling), "wider than the smallest screen at " + scaling);
                Assert.That(form.PreferredSize.Height, Is.LessThanOrEqualTo(SmallestWorkingHeight * scaling), "taller than the smallest screen's working area at " + scaling);
                var list = ControlTree.FindByName<ListView>(form, GateTab.SealListName);
                Assert.That(
                    list.Columns.Cast<ColumnHeader>().Sum(column => column.Width),
                    Is.LessThanOrEqualTo(list.Width - SystemInformation.VerticalScrollBarWidth),
                    "the columns share the list's width less a scroll bar's");
                foreach (var text in new[]
                {
                    SealSummary.Ledger, SealSummary.Switch, SealSummary.SetAside, SealSummary.Retirement,
                    SealSummary.NotHeld, SealSummary.GrantsNothing, SealSummary.RefusesUnnamed, SealSummary.ServedAgain,
                })
                {
                    Assert.That(TextRenderer.MeasureText(text, larger).Width, Is.LessThan(list.Columns[0].Width), text + " is cut at " + scaling);
                }

                foreach (var name in new[] { GateTab.SealConfirmButtonName, GateTab.SealCancelButtonName, GateTab.SealListName, GateTab.SealKeptLabelName, "KpgSealConsequence" })
                {
                    var control = ControlTree.FindByName<Control>(form, name);
                    var inside = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.That(inside.Right, Is.LessThanOrEqualTo(room.Width), name + " is off the side at " + scaling);
                    Assert.That(inside.Bottom, Is.LessThanOrEqualTo(room.Height), name + " is off the bottom at " + scaling);
                }

                Assert.That(form.AutoScroll, Is.False);
            }
        }

        /// <summary>
        /// A store stopped by a summary entry deleted that nothing replaces, beside a lost row, a
        /// lost switch, a lost answer, a revocation known by its deletion record alone and an
        /// entry that is damage.
        /// </summary>
        private static MemoryStore Stopped(out string revokedApart, out string damaged)
        {
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var standing = StoreComposer.RuleVersion(One, StoreComposer.RowObject(Node, "ops"), "row:R");
            store.Put(standing);
            store.Put(StoreComposer.Record(One, "client", "client:" + Hex('e'), StoreComposer.Content(("certificate", Hex('f')), ("client", Hex('e')))));
            store.Put(Head(One, 1, string.Empty, StoreComposer.RuleVersionItem(standing, StoreComposer.RowObject(Node, "ops"), "row:R")));
            store.Delete(StoreComposer.IdentifierOf(One, "head", "store", 9, new string('5', 64)));
            store.Delete(StoreComposer.IdentifierOf(One, "version", "rule:" + Node, StoreComposer.ProfileTag(One, "ops"), new string('6', 64)));
            store.Delete(StoreComposer.IdentifierOf(One, "version", StoreComposer.SwitchObject(Node), 0, new string('6', 64)));
            store.Delete(StoreComposer.IdentifierOf(One, "version", RenewalText.ObjectOf(Hex('e')), 0, new string('6', 64)));
            var revocation = StoreComposer.IdentifierOf(One, "revoked", "client:" + Hex('e'), 0, new string('7', 64));
            store.Delete(revocation);
            revokedApart = Hex('e');
            var edited = StoreComposer.Record(One, "retired", "authority:" + Hex('9'), StoreComposer.Content(("authority", Hex('9'))));
            store.Put(edited.Identifier, StoreVersions.With(edited.Strings, StoreComposer.Data, "{\"edited\":\"\"}"));
            damaged = edited.Hex;
            return store;
        }

        private static IReadOnlyList<SealRow> Rows(StoreLosses losses)
        {
            return SealSummary.RowsOf(losses, node => node == Node ? "Banking" : null, client => null);
        }

        private static IEnumerable<string> Shown(IEnumerable<SealRow> rows)
        {
            return rows.Select(row => row.Entry + " | " + row.BelongsTo + " | " + row.After);
        }

        private static string Plain(string tip)
        {
            return tip.Replace(Tooltips.LeftToRightMark.ToString(), string.Empty);
        }

        private static string Text(Form form, string name)
        {
            return ControlTree.FindByName<Control>(form, name).Text;
        }
    }
}
