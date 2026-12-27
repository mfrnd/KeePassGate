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

namespace KeePassGate.Tests
{
    /// <summary>
    /// A former recycle bin released on the Store page, `STORE.md` §619 and §636: the bins
    /// offered, the version a release writes and what it names, the page's press held for the
    /// settings dialog's OK and dropped at its Cancel, and the dialog that lists the bins.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class BinReleaseTests
    {
        private const int SmallestScreenWidth = 1024;

        /// <summary>A screen 768 pixels tall less a taskbar of 48, at 100%.</summary>
        private const int SmallestWorkingHeight = 720;

        private static readonly byte[] Former = StoreComposer.BytesOf(new string('b', 32));
        private static readonly byte[] Current = StoreComposer.BytesOf(new string('c', 32));
        private static readonly string FormerId = new string('b', 32);
        private static readonly string CurrentId = new string('c', 32);

        private FakeGateDatabase _database;
        private RecordingGateLog _log;

        [SetUp]
        public void SetUp()
        {
            _database = new FakeGateDatabase();
            _log = new RecordingGateLog();
        }

        [Test]
        public void Every_group_held_out_of_reach_is_offered_but_the_current_bin_and_the_bin_a_start_makes()
        {
            WithAFormerBin();
            using (var reading = _database.Store.Read())
            {
                Assert.That(BinActs.Releasable(reading).Select(bin => bin.Group), Is.EqualTo(new[] { FormerId }));
            }

            // The bin a start makes is recorded under the new key while the database has none.
            var making = new MemoryStore { RecycleBin = StoreRecycleBin.Making(Former) };
            StoreSeeds.Authority(making);
            making.RecycleBin = StoreRecycleBin.Making(Former);
            using (var reading = making.Read())
            {
                Assume.That(reading.InForce.BinsOutOfReach, Does.Contain(FormerId));
                Assert.That(BinActs.Releasable(reading), Is.Empty);
            }
        }

        [Test]
        public void A_release_names_the_versions_it_was_shown_and_serves_the_group_again()
        {
            WithAFormerBin();
            using (var reading = _database.Store.Read())
            {
                var bin = BinActs.Releasable(reading).Single();
                var act = BinActs.Release(reading, bin.Group, bin.Standing, bin.Lost);
                try
                {
                    Assert.That(BinActs.Released(act), Is.EqualTo(FormerId));
                    var version = act.Records.Single();
                    Assert.That(version.Member(StoreKinds.Doc), Is.EqualTo(StoreBins.Released));
                    Assert.That(version.Member(StoreKinds.ObjectMember), Is.EqualTo(StoreBins.ObjectOf(FormerId)));
                    Assert.That(version.Member(StoreKinds.After).Split(' '), Is.EquivalentTo(bin.Standing));
                    Assert.That(_database.Store.Write(new[] { act }).Taken, Is.True);
                }
                finally
                {
                    act.Forget();
                }
            }

            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Is.EquivalentTo(new[] { CurrentId }), "the former bin served again");
                Assert.That(BinActs.Releasable(reading), Is.Empty);
            }
        }

        [Test]
        public void A_release_over_a_reading_whose_bin_the_group_is_comes_to_nothing()
        {
            WithAFormerBin();
            IReadOnlyList<string> shown;
            using (var reading = _database.Store.Read())
            {
                shown = BinActs.Releasable(reading).Single().Standing;
            }

            _database.Records.RecycleBin = StoreRecycleBin.Of(Former);
            using (var reading = _database.Store.Read())
            {
                Assert.That(BinActs.IsTheBin(reading, FormerId), Is.True);
                Assert.That(BinActs.Release(reading, FormerId, shown, Array.Empty<string>()), Is.Null, "the current bin");
            }

            _database.Records.RecycleBin = StoreRecycleBin.Making(Former);
            using (var reading = _database.Store.Read())
            {
                Assert.That(BinActs.IsTheBin(reading, FormerId), Is.True);
                Assert.That(BinActs.Release(reading, FormerId, shown, Array.Empty<string>()), Is.Null, "the bin a start makes");
            }
        }

        [Test]
        public void A_release_whose_versions_were_all_replaced_since_comes_to_nothing()
        {
            WithAFormerBin();
            IReadOnlyList<string> shown;
            using (var reading = _database.Store.Read())
            {
                shown = BinActs.Releasable(reading).Single().Standing;
            }

            Release(FormerId);
            using (var reading = _database.Store.Read())
            {
                Assert.That(BinActs.Release(reading, FormerId, shown, Array.Empty<string>()), Is.Null);
            }
        }

        [Test]
        public void A_record_made_apart_from_a_release_stands_beside_it_and_holds_the_group()
        {
            // A version a merge brought while the dialog stood, which the press was not shown.
            WithAFormerBin();
            IReadOnlyList<string> shown;
            using (var reading = _database.Store.Read())
            {
                shown = BinActs.Releasable(reading).Single().Standing;
            }

            StoreAct apart;
            using (var reading = _database.Store.Read())
            {
                var key = (byte[])reading.InForce.Key.Bytes.Clone();
                var version = StoreBins.Compose(key, reading.InForce, FormerId, StoreBins.Held, Array.Empty<string>(), null);
                apart = new StoreAct("a version made apart", key, reading.InForce.Key.Name, new[] { version }, null);
                Array.Clear(key, 0, key.Length);
            }

            try
            {
                Assume.That(_database.Store.Write(new[] { apart }).Taken, Is.True);
            }
            finally
            {
                apart.Forget();
            }

            StoreAct release;
            using (var reading = _database.Store.Read())
            {
                release = BinActs.Release(reading, FormerId, shown, Array.Empty<string>());
            }

            try
            {
                Assert.That(_database.Store.Write(new[] { release }).Taken, Is.True);
            }
            finally
            {
                release.Forget();
            }

            Assert.That(Held(_database.Records), Does.Contain(FormerId), "the version the press was not shown still holds it");
        }

        [Test]
        public void The_page_offers_Former_bins_only_where_the_store_holds_a_former_bin()
        {
            _database.Records.RecycleBin = StoreRecycleBin.Of(Current);
            StoreSeeds.Authority(_database.Store);
            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                Front(panel);
                Assert.That(Button(panel, GateTab.ReleaseBinsButtonName).Visible, Is.False, "the current bin is not offered");
            }

            _database.Records.RecycleBin = StoreRecycleBin.Of(Former);
            StoreSeeds.Name(_database.Store, "reader");
            _database.Records.RecycleBin = StoreRecycleBin.Of(Current);
            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                Front(panel);
                Assert.That(Button(panel, GateTab.ReleaseBinsButtonName).Visible, Is.True);
                Assert.That(Button(panel, GateTab.ReleaseBinsButtonName).Text, Is.EqualTo("Former bins"));
            }
        }

        [Test]
        public void A_former_bin_held_by_a_lost_version_alone_stays_offered_while_another_press_waits()
        {
            // The lost version names no group; the tree does, by the group whose object it is.
            StoreSeeds.Authority(_database.Store);
            StoreRecord version;
            using (var reading = _database.Store.Read())
            {
                var key = (byte[])reading.InForce.Key.Bytes.Clone();
                version = StoreBins.Compose(key, reading.InForce, FormerId, StoreBins.Held, Array.Empty<string>(), null);
                Array.Clear(key, 0, key.Length);
            }

            _database.Records.Delete(version.Identifier);
            _database.Records.Tree.Add(Former);
            var records = new PendingRecords(() => _database.Store);
            using (var reading = records.Read())
            {
                Assume.That(BinActs.Releasable(reading).Select(bin => bin.Group), Is.EqualTo(new[] { FormerId }));
            }

            StoreSeeds.Name(records, "ops");
            using (var reading = records.Read())
            {
                Assert.That(BinActs.Releasable(reading).Select(bin => bin.Group), Is.EqualTo(new[] { FormerId }));
            }

            records.Discard();
        }

        [Test]
        public void Several_bins_are_released_together_or_not_at_all()
        {
            WithAFormerBin();
            _database.Records.RecycleBin = StoreRecycleBin.Of(StoreComposer.BytesOf(new string('d', 32)));
            StoreSeeds.Name(_database.Store, "another");
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                panel.AskWhichBinsToRelease = rows =>
                {
                    Assert.That(rows.Select(row => row.Group), Is.EquivalentTo(new[] { FormerId, CurrentId }));

                    // One of the two becomes the bin again while the list stands.
                    _database.Records.RecycleBin = StoreRecycleBin.Of(Current);
                    return rows.Select(row => row.Group).ToList();
                };
                panel.ReleaseBins();
                Assert.That(
                    Text(panel, GateTab.ResultLabelName),
                    Is.EqualTo("No recycle bin was released: a group chosen is no longer a former recycle bin."));
                Assert.That(pending.Waiting, Is.False, "neither is held");

                _database.Records.RecycleBin = StoreRecycleBin.Of(StoreComposer.BytesOf(new string('d', 32)));
                panel.AskWhichBinsToRelease = rows => rows.Select(row => row.Group).ToList();
                panel.ReleaseBins();
                using (var reading = pending.Store.Read())
                {
                    Assert.That(BinActs.Releasable(reading), Is.Empty, "both");
                }
            }

            pending.Discard();
        }

        [Test]
        public void The_bin_a_waiting_Create_makes_is_offered_as_no_former_bin()
        {
            // The database has no bin, so each reading draws the identifier of the bin to make anew.
            var drawn = 0;
            var records = new PendingRecords(() =>
            {
                _database.Records.RecycleBin = StoreRecycleBin.Making(StoreComposer.BytesOf((++drawn).ToString("x32", System.Globalization.CultureInfo.InvariantCulture)));
                return _database.Store;
            });
            StoreSeeds.Authority(records);
            using (var reading = records.Read())
            {
                Assume.That(reading.InForce.BinsOutOfReach, Has.Count.EqualTo(1), "the bin the write makes, recorded");
                Assert.That(BinActs.Releasable(reading), Is.Empty);
            }

            records.Discard();
        }

        [Test]
        public void The_press_lists_the_bins_holds_each_release_for_OK_and_Cancel_drops_it()
        {
            WithAFormerBin();
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Front(panel);
                IReadOnlyList<ReleaseBinRow> listed = null;
                panel.AskWhichBinsToRelease = rows =>
                {
                    listed = rows;
                    return rows.Select(row => row.Group).ToList();
                };

                panel.ReleaseBins();

                Assert.That(listed.Select(row => row.Group), Is.EqualTo(new[] { FormerId }));
                Assert.That(listed.Single().Name, Is.Null, "a group no node of the tree is");
                Assert.That(pending.ActWaiting(BinActs.ReleaseName), Is.True, "held for OK");
                Assert.That(Held(_database.Records), Does.Contain(FormerId), "and nothing written before it");
                Assert.That(Button(panel, GateTab.ReleaseBinsButtonName).Visible, Is.False, "the page reads the store as OK leaves it");
                Assert.That(Text(panel, GateTab.ResultLabelName), Is.Empty, "no echo");

                pending.Discard();
                panel.Describe();
                Assert.That(Button(panel, GateTab.ReleaseBinsButtonName).Visible, Is.True, "Cancel drops it");
                Assert.That(Held(_database.Records), Does.Contain(FormerId));
            }

            var accepted = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(accepted, new FakePrompt(true), _log))
            {
                panel.AskWhichBinsToRelease = rows => rows.Select(row => row.Group).ToList();
                panel.ReleaseBins();
                Assert.That(accepted.Apply(), Is.True);
            }

            Assert.That(Held(_database.Records), Is.EquivalentTo(new[] { CurrentId }), "written at OK");
        }

        [Test]
        [TestCase(false)]
        [TestCase(true)]
        public void A_release_of_the_group_the_database_names_as_its_bin_by_OK_is_not_written_and_the_log_gives_the_reason(bool afterAName)
        {
            // The Recycle Bin tab of the same dialog names the former bin as the bin, which
            // KeePass's OK writes before the tab's buffer is written; with a name held before the
            // release, the release is composed over the store the name leaves.
            WithAFormerBin();
            var pending = new PendingDatabase(_database, _log);
            if (afterAName)
            {
                StoreSeeds.Name(pending.Store, "writer");
            }

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                panel.AskWhichBinsToRelease = rows => rows.Select(row => row.Group).ToList();
                panel.ReleaseBins();
                Assume.That(pending.ActWaiting(BinActs.ReleaseName), Is.True);
            }

            _database.Records.RecycleBin = StoreRecycleBin.Of(Former);
            pending.Apply();

            Assert.That(Held(_database.Records), Is.EquivalentTo(new[] { FormerId, CurrentId }), "nothing released");
            Assert.That(
                pending.Landed.Select(act => act.Name),
                Is.EqualTo(afterAName ? new[] { KeePassGate.Acl.ProfileActs.AddName } : Array.Empty<string>()));
            var reasons = _log.Warnings.Where(entry => entry.Message.Contains(BinActs.ReleaseName)).Select(entry => entry.Message).ToList();
            Assert.That(reasons, Has.Count.EqualTo(1));
            Assert.That(reasons.Single(), Does.EndWith("not written at OK, since that group is the database's recycle bin now"));
        }

        [Test]
        public void Nothing_chosen_holds_nothing()
        {
            WithAFormerBin();
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                panel.AskWhichBinsToRelease = rows => Array.Empty<string>();
                panel.ReleaseBins();
                Assert.That(pending.ActWaiting(BinActs.ReleaseName), Is.False);
            }
        }

        [Test]
        public void Every_control_on_it_carries_a_name()
        {
            using (var form = new ReleaseBinsForm(new[] { new ReleaseBinRow(FormerId, "Recycle Bin") }))
            {
                Assert.That(Unnamed.On(form), Is.Empty);
            }
        }

        [Test]
        public void The_dialog_names_each_bin_by_its_name_and_identifier_and_releases_what_is_ticked()
        {
            var rows = new[]
            {
                new ReleaseBinRow(FormerId, "Recycle Bin"),
                new ReleaseBinRow(CurrentId, null),
            };

            Assert.That(ReleaseBinsForm.Named(rows[0]), Is.EqualTo("Recycle Bin (bbbbbbbb)"));
            Assert.That(ReleaseBinsForm.Named(rows[1]), Is.EqualTo("Not in this database (cccccccc)"));
            Assert.That(ReleaseBinsForm.Named(new ReleaseBinRow(FormerId, " ")), Is.EqualTo("Group without a name (bbbbbbbb)"));

            using (var form = new ReleaseBinsForm(rows))
            {
                Assert.That(form.Text, Is.EqualTo("Former recycle bins"));
                Assert.That(form.Name, Is.EqualTo(GateTab.ReleaseBinsFormName));
                var list = ControlTree.FindByName<CheckedListBox>(form, GateTab.ReleaseBinsListName);
                Assert.That(list.Items.Cast<string>(), Is.EqualTo(rows.Select(ReleaseBinsForm.Named)));
                var release = ControlTree.FindByName<Button>(form, GateTab.ReleaseBinsConfirmButtonName);
                Assert.That(release.Enabled, Is.False, "nothing ticked");
                Assert.That(form.AcceptButton, Is.Null, "Enter in the list releases nothing");
                Assert.That(form.CancelButton, Is.SameAs(ControlTree.FindByName<Button>(form, GateTab.ReleaseBinsCancelButtonName)));

                form.Tick(1);
                Assert.That(release.Enabled, Is.True);
                form.Release();
                Assert.That(form.Chosen, Is.EqualTo(new[] { CurrentId }));
            }

            using (var form = new ReleaseBinsForm(rows))
            {
                form.Tick(0);
                form.Cancel();
                Assert.That(form.Chosen, Is.Empty);
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void The_dialog_with_its_longest_names_fits_at_any_scaling(float scaling)
        {
            var rows = Enumerable.Range(0, 12)
                .Select(at => new ReleaseBinRow(at.ToString("x32", System.Globalization.CultureInfo.InvariantCulture), new string('W', 200)))
                .ToList();
            using (var larger = new Font(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * scaling, Control.DefaultFont.Style))
            using (var form = new ReleaseBinsForm(rows, larger))
            {
                form.CreateControl();
                form.PerformLayout();

                var room = form.PreferredSize - (form.Size - form.ClientSize);
                Assert.That(form.PreferredSize.Width, Is.LessThanOrEqualTo(SmallestScreenWidth * scaling), "wider than the smallest screen at " + scaling);
                Assert.That(form.PreferredSize.Height, Is.LessThanOrEqualTo(SmallestWorkingHeight * scaling), "taller than the smallest screen's working area at " + scaling);
                foreach (var name in new[] { GateTab.ReleaseBinsConfirmButtonName, GateTab.ReleaseBinsCancelButtonName, GateTab.ReleaseBinsListName, "KpgReleaseBinsConsequence" })
                {
                    var control = ControlTree.FindByName<Control>(form, name);
                    var inside = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.That(inside.Right, Is.LessThanOrEqualTo(room.Width), name + " is off the side at " + scaling);
                    Assert.That(inside.Bottom, Is.LessThanOrEqualTo(room.Height), name + " is off the bottom at " + scaling);
                }

                var list = ControlTree.FindByName<CheckedListBox>(form, GateTab.ReleaseBinsListName);
                Assert.That(list.ClientSize.Height / list.ItemHeight, Is.GreaterThanOrEqualTo(8), "rows in view at " + scaling);

                var consequence = ControlTree.FindByName<Label>(form, "KpgReleaseBinsConsequence");
                Assert.That(consequence.Height, Is.GreaterThan(consequence.Font.Height), "the sentences wrap rather than widen the dialog");
                Assert.That(form.AutoScroll, Is.False);
            }
        }

        /// <summary>
        /// A store whose Create recorded <see cref="Former"/> as the bin, and whose next write
        /// recorded <see cref="Current"/>, the bin the database names from then on.
        /// </summary>
        private void WithAFormerBin()
        {
            _database.Records.RecycleBin = StoreRecycleBin.Of(Former);
            StoreSeeds.Authority(_database.Store);
            _database.Records.RecycleBin = StoreRecycleBin.Of(Current);
            StoreSeeds.Name(_database.Store, "reader");
        }

        /// <summary>A release of the group, written at once over the store.</summary>
        private void Release(string group)
        {
            StoreAct act;
            using (var reading = _database.Store.Read())
            {
                var bin = StoreBins.Recorded(reading.InForce).Single(found => found.Group == group);
                act = BinActs.Release(reading, group, bin.Standing, bin.Lost);
            }

            try
            {
                Assert.That(_database.Store.Write(new[] { act }).Taken, Is.True);
            }
            finally
            {
                act.Forget();
            }
        }

        private static ISet<string> Held(MemoryStore store)
        {
            using (var reading = store.Read())
            {
                return reading.InForce.BinsOutOfReach;
            }
        }

        private static void Front(AuthorityPanel panel)
        {
            panel.CreateControl();
            var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
            tabs.SelectedTab = ControlTree.FindByName<TabPage>(panel, GateTab.StorePageName);
            panel.PerformLayout();
        }

        private static Button Button(Control panel, string name)
        {
            var button = ControlTree.FindByName<Button>(panel, name);
            Assert.That(button, Is.Not.Null, "no button called " + name);
            return button;
        }

        private static string Text(Control panel, string name)
        {
            var label = ControlTree.FindByName<Label>(panel, name);
            Assert.That(label, Is.Not.Null, "no label called " + name);
            return label.Text;
        }
    }
}
