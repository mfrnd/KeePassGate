using System;
using System.Drawing;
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

namespace KeePassGate.Tests
{
    /// <summary>
    /// The lines that the question of which store to keep lists for each store, `STORE.md` §649,
    /// and the dialog that asks it over KeePass's main window.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class StoreChooserTests
    {
        /// <summary>The width of the smallest screen the dialog has to fit, at 100%.</summary>
        private const int SmallestScreenWidth = 1024;

        /// <summary>The height of the smallest screen the dialog has to fit, at 100%.</summary>
        private const int SmallestScreenHeight = 768;

        /// <summary>
        /// The choice over thirty-two store keys standing and a store with a hundred clients among
        /// them, beside the state and the reason of the reading it comes from, and composed only
        /// where that reading is split. Made once for every scaling: a scaling changes nothing the
        /// choice is made of, and a dialog laid out over the choice changes nothing in it.
        /// </summary>
        private static readonly Lazy<(StoreState State, string Reason, StoreChoice Choice)> Crowded =
            new Lazy<(StoreState State, string Reason, StoreChoice Choice)>(() =>
            {
                var store = new MemoryStore();
                Own(store, 100);
                for (var other = 1; other < 32; other++)
                {
                    Foreign(store, StoreComposer.Key("from outside " + other.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                }

                using (var reading = store.Read())
                {
                    var choice = reading.State == StoreState.Split ? StoreChoice.From(reading, store.Line, null, NullGateLog.Instance) : null;
                    return (reading.State, reading.Reason, choice);
                }
            });

        [Test]
        public void Each_standing_store_is_listed_with_what_tells_the_database_s_own_from_one_from_outside()
        {
            // The database's own store, with its authority, a client and a name, beside a file
            // from outside: a retirement holding a key of its own and naming no authority, a rule
            // version and a summary entry restating both (`measured-kept-store` K6).
            var store = OwnAndForeign(out var own, out var foreign);
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                var choice = StoreChoice.From(reading, store.Line, null, NullGateLog.Instance);

                Assert.That(choice.Split, Is.True);
                Assert.That(choice.Listed, Is.EquivalentTo(new[] { own, foreign }));
                var mine = choice.Options.Single(option => option.Name == own);
                var theirs = choice.Options.Single(option => option.Name == foreign);

                Assert.That(mine.ShortName, Is.EqualTo(own.Substring(0, 8)));
                Assert.That(mine.Authority, Is.EqualTo(AuthorityShown.Of(StoreSeeds.Served(store) ?? mine.Fingerprint)));
                Assert.That(mine.Created, Is.Not.Null);
                Assert.That(mine.ClientCount, Is.EqualTo(1), "the client admitted under it");
                Assert.That(mine.Profiles, Is.EqualTo(new[] { "pf" }));
                Assert.That(mine.CanKeep, Is.True, mine.Problem);
                Assert.That(mine.State, Is.Empty);

                Assert.That(theirs.Authority, Is.EqualTo("none"));
                Assert.That(theirs.Created, Is.Null);
                Assert.That(theirs.ClientCount, Is.EqualTo(0));
                Assert.That(theirs.Profiles, Is.Empty);
                Assert.That(theirs.Rules, Is.EqualTo(1), "the node its rule names");
                Assert.That(theirs.Entries, Is.EqualTo(3), "the retirement, the version and the summary entry");
                Assert.That(theirs.CanKeep, Is.True, theirs.Problem);
            }
        }

        [Test]
        public void A_store_the_plugin_may_not_write_is_listed_with_why_and_cannot_be_kept()
        {
            // An authority under a second key with no summary entry: stopped under that key for
            // something other than a stop.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            store.Put(StoreRecords.Authority(StoreRecords.Two, 'b'));
            using (var reading = store.Read())
            {
                var choice = StoreChoice.From(reading, store.Line, null, NullGateLog.Instance);
                var stopped = choice.Options.Single(option => option.Name == StoreComposer.KeyName(StoreRecords.Two));

                Assert.That(stopped.CanKeep, Is.False);
                Assert.That(stopped.Kind, Is.EqualTo("stopped"), "the kind of the refusal, beside its reason");
                Assert.That(stopped.State, Is.EqualTo(stopped.Kind), "the state column is the kind");
                Assert.That(stopped.Problem, Does.Contain("no summary entry of the store is in force"));
                Assert.That(stopped.Authority, Is.EqualTo("unreadable"), "an authority record that does not read as an authority");

                using (var dialog = new StoreChooserForm(choice, null))
                {
                    dialog.Select(stopped.Name);
                    Assert.That(Find<Button>(dialog, GateTab.KeepStoreButtonName).Enabled, Is.False, "Keep off on a store that cannot be kept");
                    Assert.That(
                        Find<Label>(dialog, GateTab.StoreChooserDetailLabelName).Text,
                        Is.EqualTo("This store cannot be kept, since " + stopped.Problem + "."),
                        "the reason once, behind a single phrase");
                    dialog.Keep();
                    Assert.That(dialog.Chosen, Is.Null, "nothing kept");
                }
            }
        }

        [Test]
        public void No_choice_is_offered_over_a_single_key()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            using (var reading = store.Read())
            {
                Assert.That(StoreChoice.From(reading, store.Line, null, NullGateLog.Instance), Is.Null);
            }
        }

        [Test]
        public void The_dialog_explains_the_split_and_the_consequence_of_keeping_and_asks_for_an_answer_on_a_single_copy()
        {
            using (var dialog = new StoreChooserForm(Choice(out _, out _), "Invented Vault"))
            {
                Assert.That(Find<Label>(dialog, "KpgStoreChooserTitle").Text, Is.EqualTo("Invented Vault holds 2 stores."));
                Assert.That(
                    Find<Label>(dialog, "KpgStoreChooserExplanation").Text,
                    Is.EqualTo(StoreChooserForm.SplitExplanation + " " + StoreChooserForm.Consequence));
                Assert.That(Find<Label>(dialog, "KpgStoreChooserOneCopyLabel").Text, Is.EqualTo(StoreChooserForm.OneCopy));
                Assert.That(dialog.Text, Is.EqualTo(GateName.Full + ": choose a store"));
                Assert.That(StoreChooserForm.Title(Choice(out _, out _), null), Is.EqualTo("This database holds 2 stores."));
            }
        }

        [Test]
        public void The_heading_counts_the_stores_the_list_shows()
        {
            // Over a split store the list shows each store that stands. A key that a key standing
            // set aside is found and not listed, so the heading counts the stores listed and not
            // the keys found.
            var store = KeepActsTests.Chain();
            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                Assume.That(reading.Found, Has.Count.EqualTo(3));
                var choice = StoreChoice.From(reading, store.Line, null, NullGateLog.Instance);
                Assert.That(choice.Options, Has.Count.EqualTo(2), "the keys that stand");
                Assert.That(StoreChooserForm.Title(choice, null), Is.EqualTo("This database holds 2 stores."));
            }
        }

        [Test]
        public void Every_control_on_it_carries_a_name()
        {
            using (var form = new StoreChooserForm(Choice(out _, out _), "Invented Vault"))
            {
                Assert.That(Unnamed.On(form), Is.Empty);
            }
        }

        [Test]
        public void No_store_is_selected_as_the_dialog_opens_and_Keep_waits_for_a_choice()
        {
            // Both stores can be kept, and one of them is from outside: selected for the operator,
            // it would be a single press away from being served.
            var choice = Choice(out var own, out _);
            Assume.That(choice.Options.All(option => option.CanKeep), Is.True);
            using (var dialog = new StoreChooserForm(choice, null))
            {
                var keep = Find<Button>(dialog, GateTab.KeepStoreButtonName);

                Assert.That(dialog.Selected(), Is.Null);
                Assert.That(Find<ListView>(dialog, GateTab.StoreChooserListName).Items.Cast<ListViewItem>().Any(row => row.Selected), Is.False);
                Assert.That(Find<TextBox>(dialog, GateTab.StoreChooserKeyBoxName).Text, Is.Empty);
                Assert.That(Find<ListView>(dialog, GateTab.StoreChooserClientListName).Items, Is.Empty);
                Assert.That(keep.Enabled, Is.False);
                dialog.Keep();
                Assert.That(dialog.Chosen, Is.Null, "nothing kept");

                dialog.Select(own);
                Assert.That(keep.Enabled, Is.True, "a store that can be kept is selected");
            }
        }

        [Test]
        public void Keeping_keeps_the_selected_store_and_canceling_keeps_nothing()
        {
            var choice = Choice(out var own, out var foreign);
            using (var dialog = new StoreChooserForm(choice, null))
            {
                dialog.Select(foreign);
                Assert.That(Find<TextBox>(dialog, GateTab.StoreChooserKeyBoxName).Lines[0], Is.EqualTo(foreign.Substring(0, 16)), "the name of the key, shortened as the audit shortens it");
                dialog.Keep();
                Assert.That(dialog.Chosen, Is.EqualTo(foreign));
            }

            using (var dialog = new StoreChooserForm(choice, null))
            {
                dialog.Select(own);
                Assert.That(Find<TextBox>(dialog, GateTab.StoreChooserKeyBoxName).Text, Does.Contain(choice.Options.Single(option => option.Name == own).Fingerprint), "and the whole fingerprint");
                dialog.Cancel();
                Assert.That(dialog.Chosen, Is.Null);
            }
        }

        [Test]
        public void A_row_holds_the_shortened_name_of_its_key_in_its_tooltip_and_every_heading_names_UTC_for_a_moment()
        {
            var choice = Choice(out var own, out _);
            using (var dialog = new StoreChooserForm(choice, null))
            {
                var list = Find<ListView>(dialog, GateTab.StoreChooserListName);
                var row = list.Items.Cast<ListViewItem>().Single(item => ((StoreOption)item.Tag).Name == own);
                Assert.That(row.ToolTipText, Does.Contain("Store key " + own.Substring(0, 16)).And.Not.Contain(own));
                var kept = (StoreOption)row.Tag;
                Assert.That(row.ToolTipText, Does.Contain("Authority " + kept.Fingerprint).And.Contain("Created (UTC) " + ChooserParts.Stamp(kept.Created)));
                Assert.That(row.ToolTipText, Does.Contain("Profile pf"));
                Assert.That(list.Columns.Cast<ColumnHeader>().Select(column => column.Text), Is.EqualTo(new[] { "Store", "Authority", "Created (UTC)", "Clients", "Profiles", "Rules", "Entries", "State" }));
            }
        }

        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void Every_cell_and_heading_fits_its_column(float scaling)
        {
            // The authority and the moment it was made are what tells a store from outside from the
            // database's own. A list draws a cell with six pixels free on either side.
            using (var larger = new Font(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * scaling, Control.DefaultFont.Style))
            using (var dialog = new StoreChooserForm(Choice(out _, out _), null, larger))
            {
                var list = Find<ListView>(dialog, GateTab.StoreChooserListName);
                var crowded = new[] { "dddddddd", new string('d', 16), "2026-12-26 08:00", "100", "100", "1000", "10000", "set aside" };
                foreach (ColumnHeader column in list.Columns)
                {
                    foreach (var text in list.Items.Cast<ListViewItem>().Select(item => item.SubItems[column.Index].Text)
                                 .Concat(new[] { column.Text, crowded[column.Index] }))
                    {
                        Assert.That(
                            column.Width,
                            Is.GreaterThanOrEqualTo(TextRenderer.MeasureText(text, list.Font).Width + 12),
                            "\"" + text + "\" is cut under " + column.Text);
                    }
                }
            }
        }

        /// <summary>The time the window of the list's own tooltips shows a tooltip, asked of Windows.</summary>
        private static int Stay(ListView list)
        {
            var tips = TestNativeMethods.SendMessage(list.Handle, 0x104E, IntPtr.Zero, IntPtr.Zero);
            return TestNativeMethods.SendMessage(tips, 0x0415, new IntPtr(2), IntPtr.Zero).ToInt32();
        }

        [Test]
        public void The_tooltip_of_a_row_stays_long_enough_to_be_read()
        {
            using (var list = ChooserParts.NewList("KpgInvented", "Invented", 200))
            {
                list.CreateControl();
                Assert.That(Stay(list), Is.EqualTo(Tooltips.Stays), "Windows takes it away after five seconds otherwise");
            }
        }

        [Test]
        public void A_row_of_a_store_with_many_profiles_names_why_it_cannot_be_kept_within_what_the_list_holds()
        {
            var profiles = Enumerable.Range(0, 100).Select(at => "profile-" + (100 + at)).ToList();
            var tip = StoreChooserForm.RowTip(
                new StoreOption(new string('a', 64), false, StoreOption.StandsAlone) { Profiles = profiles });

            Assert.That(tip.Length, Is.LessThanOrEqualTo(Tooltips.RowLimit));
            Assert.That(tip, Does.Contain("stands already").And.Contain("Profile profile-100"));
        }

        [Test]
        public void Escape_cancels_and_Enter_reaches_nothing()
        {
            using (var dialog = new StoreChooserForm(Choice(out _, out _), null))
            {
                Assert.That(dialog.AcceptButton, Is.Null);
                Assert.That(((Button)dialog.CancelButton).Name, Is.EqualTo(GateTab.StoreChooserCancelButtonName));
                Assert.That(Find<Button>(dialog, GateTab.KeepStoreButtonName), Is.InstanceOf<ApproveButton>(), "no letter presses Keep");
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void Everything_can_be_seen_and_pressed_at_any_scaling(float scaling)
        {
            AssertFits(Choice(out _, out _), scaling);
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void Thirty_two_stores_and_a_hundred_clients_fit_the_smallest_screen_at_any_scaling(float scaling)
        {
            // Thirty-two store keys standing, the split the question's cost is measured over, and a
            // store with a hundred clients among them: each list scrolls rather than growing past
            // the screen.
            var crowded = Crowded.Value;
            Assume.That(crowded.State, Is.EqualTo(StoreState.Split), crowded.Reason);
            var choice = crowded.Choice;

            Assume.That(choice.Options, Has.Count.EqualTo(32));
            Assume.That(choice.Options.Max(option => option.ClientCount), Is.EqualTo(100));
            AssertFits(choice, scaling);
        }

        /// <summary>
        /// The dialog over this choice, built at a font this much larger than the system's: no
        /// wider than the smallest screen, no taller, and every list and button inside it.
        /// </summary>
        private static void AssertFits(StoreChoice choice, float scaling)
        {
            using (var larger = new Font(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * scaling, Control.DefaultFont.Style))
            using (var dialog = new StoreChooserForm(choice, "Invented Vault", larger))
            {
                dialog.Select(choice.Options.OrderByDescending(option => option.ClientCount).First().Name);
                dialog.CreateControl();
                dialog.PerformLayout();

                var room = dialog.PreferredSize - (dialog.Size - dialog.ClientSize);
                Assert.That(dialog.PreferredSize.Width, Is.LessThanOrEqualTo(SmallestScreenWidth * scaling), "the dialog is wider than the smallest screen at " + scaling);
                Assert.That(dialog.PreferredSize.Height, Is.LessThanOrEqualTo(SmallestScreenHeight * scaling), "the dialog is taller than the smallest screen at " + scaling);
                foreach (var name in new[]
                         {
                             GateTab.KeepStoreButtonName, GateTab.StoreChooserCancelButtonName,
                             GateTab.StoreChooserListName, GateTab.StoreChooserClientListName, GateTab.StoreChooserKeyBoxName,
                         })
                {
                    var control = Find<Control>(dialog, name);
                    var inside = dialog.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.That(inside.Bottom, Is.LessThanOrEqualTo(room.Height), name + " is off the bottom at " + scaling);
                    Assert.That(inside.Right, Is.LessThanOrEqualTo(room.Width), name + " is off the side at " + scaling);
                }

                Assert.That(dialog.AutoScroll, Is.False, "the dialog itself never scrolls");
            }
        }

        private static StoreChoice Choice(out string own, out string foreign)
        {
            var store = OwnAndForeign(out own, out foreign);
            using (var reading = store.Read())
            {
                return StoreChoice.From(reading, store.Line, null, NullGateLog.Instance);
            }
        }

        /// <summary>
        /// The database's own store, with an authority, the name pf and a client, split by a file
        /// from outside under a key of its own: the names of both keys.
        /// </summary>
        internal static MemoryStore OwnAndForeign(out string own, out string foreign)
        {
            return OwnAndForeign(new MemoryStore(), out own, out foreign);
        }

        /// <summary>The same, put into this store.</summary>
        internal static MemoryStore OwnAndForeign(MemoryStore store, out string own, out string foreign)
        {
            own = Own(store, 1);
            foreign = StoreComposer.KeyName(StoreRecords.Two);
            Foreign(store, StoreRecords.Two);
            return store;
        }

        private static T Find<T>(Control dialog, string name)
            where T : Control
        {
            var found = ControlTree.FindByName<T>(dialog, name);
            Assert.That(found, Is.Not.Null, name);
            return found;
        }

        /// <summary>
        /// The database's own store put into this store, with an authority, the name pf and this
        /// many clients admitted under the name: the name of its key.
        /// </summary>
        internal static string Own(MemoryStore store, int clients)
        {
            var served = StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "pf");
            var authority = StoreSeeds.KeyOf(store, served);
            for (var index = 0; index < clients; index++)
            {
                var name = index == 0 ? "agent-fictitious" : "agent-" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
                using (var client = new AuthorityIssuer().IssueClient(authority, name, new[] { "pf" }).Read())
                {
                    var record = AdmissionRecord.For(client, DateTimeOffset.UtcNow.AddDays(-1), new[] { "pf" }, served, CertificateDigest.ClientKeyOf(client), null);
                    StoreSeeds.Client(store, record.Members());
                }
            }

            using (var reading = store.Read())
            {
                return reading.Standing.Single();
            }
        }

        /// <summary>
        /// A file from outside merged in under this key: a retirement holding the key and naming
        /// no authority, a rule version and a summary entry restating both.
        /// </summary>
        internal static void Foreign(MemoryStore store, byte[] key)
        {
            var retired = new string('9', 64);
            store.Put(StoreComposer.Record(key, "retired", "authority:" + retired, StoreComposer.Content(("authority", retired), ("storeKey", StoreComposer.HexOf(key)))));
            var node = new string('b', 32);
            var version = StoreComposer.RuleVersion(key, StoreComposer.RowObject(node, "pf"), "row:RU");
            store.Put(version);
            store.Put(StoreRecords.Head(
                key,
                1,
                string.Empty,
                StoreComposer.Item(("authority", retired), ("kind", "retired")),
                StoreComposer.Item(("after", string.Empty), ("doc", "row:RU"), ("id", version.Hex), ("kind", "version"), ("object", StoreComposer.RowObject(node, "pf")))));
        }
    }
}
