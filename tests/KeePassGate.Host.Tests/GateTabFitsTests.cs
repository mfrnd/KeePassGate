using System;
using System.Globalization;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Testing;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The KPG tab has to fit the space KeePass gives it, without scroll bars.
    /// </summary>
    /// <remarks>
    /// A rule rather than a preference, and it is measured against the real dialog because only
    /// KeePass knows how big its own tab pages are. **Nothing in KPG scrolls horizontally at all**,
    /// and vertical scrolling is a failure of the content rather than a feature of the panel: if
    /// what is on the tab does not fit, the words are too long, not the tab too small.
    ///
    /// This is the sort of thing that is obvious on somebody's screen and invisible in every other
    /// test, which is exactly why it is worth pinning.
    /// </remarks>
    [TestFixture]
    [Category(Batches.Second)]
    [Apartment(ApartmentState.STA)]
    public sealed class GateTabFitsTests
    {
        /// <summary>
        /// The least a list of clients may be given and still be a list. Four rows and a header,
        /// roughly: less than that and the operator is scrolling to see who is admitted.
        /// </summary>
        private const int MinimumListHeight = 90;

        /// <summary>
        /// The least the list of profiles keeps under the longest line the page can hold at once
        /// with the longest notice under the pages: its header and two names.
        /// </summary>
        private const int MinimumProfileListHeight = 70;

        /// <summary>
        /// The least that has to be left for the pages themselves beside the notice under them,
        /// which is what stops a long line about what just happened eating the page above it.
        /// </summary>
        private const int MinimumPageHeight = 200;

        private TemporaryDatabase _database;
        private TemporaryDatabase _bare;
        private TemporaryDatabase _several;
        private TemporaryDatabase _damaged;
        private TemporaryDatabase _stopped;
        private Form _dialog;
        private TabPage _page;
        private ImageList _icons;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _dialog = KeePassDialogs.NewDatabaseSettingsForm();
            KeePassDialogs.InitializeFor(_dialog, _database.Database);

            var tabs = ControlTree.FindByName<TabControl>(_dialog, KeePassContract.DatabaseSettingsTabControlName);
            Assert.That(tabs, Is.Not.Null, "KeePass no longer names its tab control what the injector looks for.");
            Assert.That(tabs.TabPages.Count, Is.GreaterThan(0));

            TestContext.Out.WriteLine("page without icons: " + tabs.TabPages[0].DisplayRectangle.Size);

            // With the icon on, because that is what ships. A tab strip showing pictures can be
            // taller than one showing only words, and every pixel it takes is a pixel this page
            // does not have. Both sizes are printed rather than asserted: this dialog is never
            // shown here, so the strip is not always re-measured, and what the two lines are for is
            // a KeePass where they stop agreeing.
            _icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(16, 16) };
            _icons.Images.Add(new Bitmap(16, 16));
            tabs.ImageList = _icons;

            _page = tabs.TabPages[0];
            TestContext.Out.WriteLine("page with icons:    " + _page.DisplayRectangle.Size);
        }

        [TearDown]
        public void TearDown()
        {
            _dialog.Dispose();

            if (_icons != null)
            {
                _icons.Dispose();
                _icons = null;
            }

            _database.Dispose();

            if (_bare != null)
            {
                _bare.Dispose();
                _bare = null;
            }

            if (_several != null)
            {
                _several.Dispose();
                _several = null;
            }

            if (_damaged != null)
            {
                _damaged.Dispose();
                _damaged = null;
            }

            if (_stopped != null)
            {
                _stopped.Dispose();
                _stopped = null;
            }
        }

        [Test]
        [TestCase(1.00f, TestName = "Everything_on_the_tab_fits_without_a_scroll_bar")]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void Everything_still_fits_when_the_display_is_scaled(float scaling)
        {
            // **The room scales too, and that is the whole answer.** KeePass's dialogs are
            // `AutoScaleMode.Font` against `AutoScaleDimensions` of 6 by 13, so a larger system
            // font makes a larger dialog: measured on 2.61.1, the tab page goes from 449 by 314 at
            // font height 13 to 599 by 410 at 16 and 674 by 482 at 19. The room grows faster than
            // the text does, which is why a page that fits at one scaling fits at all of them.
            //
            // This test guards against the case where that stops being true: a control of ours
            // sized in pixels rather than in text, which then stays the same while everything
            // around it grows. `PairingApprovalForm` was exactly that.
            //
            // **At 1.00, the room KeePass's own dialog gives the page**, in the panel's own font,
            // with nothing scaled: the tab as an unscaled display shows it.
            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);

                TestContext.Out.WriteLine(
                    "at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) +
                    " the tab page is " + area);

                if (scaled != null)
                {
                    Assert.That(area.Width, Is.GreaterThan(_page.DisplayRectangle.Width),
                        "KeePass stopped scaling its dialog, so nothing below is measuring what it claims");
                }

                // The scale `TabPageInjector` applies to a page as it attaches it: as much as
                // KeePass scaled the dialog. The tab is measured with it, because no scaled display
                // shows a tab without it.
                var scale = scaled == null ? new SizeF(1F, 1F) : Spacing.ScaleOf(scaled.Dialog);

                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    {
                        if (scaled != null)
                        {
                            panel.Scale(scale);
                            panel.Font = scaled.Font;
                        }

                        LayOut(panel, area);
                        var font = scaled == null ? panel.Font : scaled.Font;

                        Assert.That(panel.Padding.Left, Is.EqualTo((int)Math.Round(Spacing.Gap * scale.Width)),
                            state.Description + " kept an unscaled inset at " +
                            scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling");

                        // The invitation box has a font of its own, and the row holding it is
                        // measured below: at the size the panel was built at, it was measured
                        // smaller than any operator sees it (K087).
                        var box = ControlTree.FindByName<TextBox>(panel, GateTab.InvitationBoxName);
                        Assert.That(box.Font.SizeInPoints, Is.EqualTo(font.SizeInPoints).Within(0.01f),
                            state.Description + ": the invitation box kept the unscaled font at " +
                            scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling");

                        // And so do the facts' values, bold in a font of their own, which kept
                        // the system's size and were measured smaller than their names (S417).
                        var facts = ControlTree.FindByName<TableLayoutPanel>(panel, GateTab.FactsTableName);
                        foreach (Control fact in facts.Controls)
                        {
                            Assert.That(fact.Font.SizeInPoints, Is.EqualTo(font.SizeInPoints).Within(0.01f),
                                state.Description + ": the fact " + fact.Name + " kept the unscaled font at " +
                                scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling");
                        }

                        AssertEveryColumnFits(panel, state.Description + " at " +
                            scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling");
                    }
                }

                // And what the page builds after it was scaled: the facts are drawn again on every
                // reading, which a scaling of the controls already there never reaches.
                using (var panel = NewPanel(true, false))
                {
                    if (scaled != null)
                    {
                        panel.Scale(scale);
                    }

                    panel.DrawLongestFacts();

                    var facts = ControlTree.FindByName<TableLayoutPanel>(panel, GateTab.FactsTableName);
                    var name = facts.GetControlFromPosition(0, 0);

                    Assert.That(name.Margin.Right, Is.EqualTo((int)Math.Round(Spacing.Gap * scale.Width)),
                        "a fact drawn after the page was scaled kept the unscaled gap");
                }

                // And the profile name box, which fills what its row leaves between the label and
                // the Add button. It once kept the width a text box is born with at every scaling
                // while the label and the button beside it grew, so at 200 percent it showed half
                // as many characters of a name as at 100; filling the row, it is never narrower
                // than that born width grown with the dialog.
                using (var panel = NewPanel(false, false))
                using (var born = new TextBox())
                {
                    if (scaled != null)
                    {
                        panel.Scale(scale);
                        panel.Font = scaled.Font;
                    }

                    LayOut(panel, area);
                    Show(ControlTree.FindByName<Control>(panel, ProfileList.ControlName));

                    var row = ControlTree.FindByName<Control>(panel, ProfileList.AddingRowName);
                    var box = ControlTree.FindByName<TextBox>(panel, ProfileList.NameBoxName);
                    var add = ControlTree.FindByName<Button>(panel, ProfileList.AddButtonName);
                    var label = ControlTree.FindByName<Label>(panel, ProfileList.NameLabelName);
                    var at = " at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                    Assert.That(label.Height, Is.LessThan(2 * label.Font.Height),
                        "the label beside the profile name box wrapped" + at);

                    Assert.That(box.Right + box.Margin.Right, Is.EqualTo(add.Left - add.Margin.Left),
                        "the profile name box stops short of the Add button" + at);
                    Assert.That(add.Right + add.Margin.Right, Is.EqualTo(row.ClientSize.Width - row.Padding.Right),
                        "the Add button does not end where its row ends" + at);
                    Assert.That(box.Width, Is.GreaterThanOrEqualTo((int)(born.Width * scale.Width)),
                        "the profile name box is narrower than a text box is born, grown with the dialog" + at);
                }
            }
        }

        /// <summary>
        /// Prints the room every page needs beside the room it is given, at four text sizes, with
        /// the room held at the size one scaling gives it.
        /// </summary>
        /// <remarks>
        /// **An instrument rather than a gate**, and the difference from the test above is the
        /// point of it: this one grows the text and keeps the room, which is not what a scaled
        /// display does. It answers a narrower question, what headroom the page has against the
        /// room it has today, and the answer is about a tenth in the worst case, where every label
        /// carries the longest text it can hold at once.
        ///
        /// Run it with `dotnet test --filter Headroom_at_one_room_size` and read the output.
        /// </remarks>
        [Test]
        [Explicit("a measurement to read, not a gate to pass")]
        public void Headroom_at_one_room_size()
        {
            foreach (var scaling in new[] { 1.00f, 1.10f, 1.25f, 1.50f })
            {
                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    using (var font = Scaled(panel.Font, scaling))
                    {
                        panel.Font = font;
                        LayOut(panel, _page.DisplayRectangle.Size);

                        foreach (var column in Columns(panel))
                        {
                            Show(column);
                            var room = Room(column);
                            var needed = Needed(column);
                            TestContext.Out.WriteLine(
                                scaling.ToString("0.00", CultureInfo.InvariantCulture) +
                                "  " + state.Description + ", " + Place(column) +
                                ": needs " + needed + " of " + room +
                                (needed.Height > room.Height || needed.Width > room.Width ? "   OVER" : ""));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// KeePass's own settings dialog, built at a larger font, which is what a scaled display
        /// hands it.
        /// </summary>
        private ScaledSettingsDialog ScaledDialog(float scaling)
        {
            var dialog = KeePassDialogs.NewDatabaseSettingsForm();
            KeePassDialogs.InitializeFor(dialog, _database.Database);

            var font = Scaled(dialog.Font, scaling);
            dialog.Font = font;
            dialog.CreateControl();
            dialog.PerformLayout();

            return new ScaledSettingsDialog(dialog, font);
        }

        /// <summary>
        /// The room the tab strip leaves on a dialog, with this plugin's tab and its icon at the
        /// size a display scaled this far hands it over.
        /// </summary>
        private static Size PageOf(Form dialog)
        {
            return TabRoom.Of(dialog, KeePassContract.DatabaseSettingsTabControlName);
        }

        /// <summary>The same font, larger, which is what a scaled display amounts to here.</summary>
        private static Font Scaled(Font font, float scaling)
        {
            return new Font(font.FontFamily, font.Size * scaling, font.Style);
        }

        /// <summary>A dialog built at one scaling, and the font it was built at.</summary>
        private sealed class ScaledSettingsDialog : IDisposable
        {
            private readonly Font _font;

            public ScaledSettingsDialog(Form dialog, Font font)
            {
                Dialog = dialog;
                _font = font;
            }

            public Form Dialog { get; }

            public Font Font
            {
                get { return _font; }
            }

            public void Dispose()
            {
                Dialog.Dispose();
                _font.Dispose();
            }
        }

        [Test]
        public void The_clients_page_keeps_room_for_the_list_under_the_invitation()
        {
            // The invitation widgets are a band at the top of that page and the list takes what is
            // left, so a band that grows takes the list with it. A page showing how to invite
            // somebody and not who has been invited would be a list behind a button, without the
            // button.
            foreach (var state in States())
            {
                using (var panel = state.Panel)
                {
                    LayOut(panel, _page.DisplayRectangle.Size);

                    var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                    Assert.That(list, Is.Not.Null, "the clients page has no list on it");

                    // Its own page in front, because a page behind another is never laid out and
                    // what is on it then has whatever size it was built with.
                    Show(list);

                    TestContext.Out.WriteLine(state.Description + ": the list has " + list.Height);
                    Assert.That(list.Height, Is.GreaterThanOrEqualTo(MinimumListHeight),
                        state.Description + " leaves the list " + list.Height +
                        " pixels, which is not a list.");
                }
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void The_line_counting_revoked_clients_a_merge_brought_back_fits_under_the_list(float scaling)
        {
            // A band this page has only after a merge, under the list and above the line a gesture
            // answers on. Both are shown at once with the longest text each can hold, a count four
            // digits wide and the longest answer to a gesture, see `LongestGesture`, and the list
            // still has to be a list. At every scaling, because the room grows with the display and
            // a band of ours that did not would be the one thing measured against the wrong room.
            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);
                var where = " at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    {
                        // Scaled as `TabPageInjector` scales the page it attaches, which is the
                        // page a scaled display shows.
                        if (scaled != null)
                        {
                            panel.Scale(Spacing.ScaleOf(scaled.Dialog));
                            panel.Font = scaled.Font;
                        }

                        LayOut(panel, area);

                        var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                        Assert.That(clients, Is.Not.Null);

                        // The page in front first, because bringing it forward reads the database
                        // again and fills the list with what is really there.
                        Show(clients);
                        clients.Fill(new AdmissionListing(Array.Empty<AdmissionRecord>(), null, null, 9999, true), null, null);
                        Show(clients, ClientList.ResultLabelName, LongestGesture());
                        clients.PerformLayout();

                        var line = ControlTree.FindByName<Label>(clients, ClientList.ReappearedLabelName);
                        Assert.That(line, Is.Not.Null);
                        Assert.That(clients.Reappeared, Is.EqualTo(ClientList.ReappearedText(9999)));

                        var grid = ControlTree.FindFirst<DataGridView>(clients);
                        var needed = line.GetPreferredSize(new Size(line.Width, 0));

                        TestContext.Out.WriteLine(state.Description + where + ": the line is " + line.Size +
                                                  " needing " + needed.Height + ", the list has " + grid.Height);

                        Assert.That(line.Right, Is.LessThanOrEqualTo(clients.ClientSize.Width),
                            state.Description + where + ": the line runs off the side of the page.");
                        Assert.That(line.Height, Is.GreaterThanOrEqualTo(needed.Height),
                            state.Description + where + ": the line is cut short.");
                        Assert.That(grid.Height, Is.GreaterThanOrEqualTo(MinimumListHeight),
                            state.Description + where + " leaves the list " + grid.Height +
                            " pixels, which is not a list.");
                    }
                }
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void The_notice_over_the_invite_button_leaves_the_list_its_room(float scaling)
        {
            // The band over the invite button gives the reason a code handed out now could not be
            // redeemed, and the client list under it takes whatever the band leaves. Bringing the
            // page forward reads the database again and hides a notice this database has no reason
            // for, and every measurement of the page brings it forward first, so no fit test had a
            // notice on screen. Each one is put back afterwards, on the most crowded page it can
            // really be on: beside the longest line it can share the band with, over the two lines
            // a merge adds under the list, and above the longest answer the footer holds.
            //
            // Both reasons are a change waiting for OK, and either can sit beside a code still
            // counting down, handed out before the change was made.
            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);
                var where = " at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                foreach (var notice in GateTab.InviteNotices)
                {
                    using (var panel = NewPanel(true, true))
                    {
                        // Scaled as `TabPageInjector` scales the page it attaches, which is the
                        // page a scaled display shows.
                        if (scaled != null)
                        {
                            panel.Scale(Spacing.ScaleOf(scaled.Dialog));
                            panel.Font = scaled.Font;
                        }

                        LayOut(panel, area);

                        var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                        Assert.That(clients, Is.Not.Null);
                        Show(clients);

                        Set(panel, GateTab.InvitationLabelName, LongestInvitationLine(panel));
                        Show(panel, GateTab.InviteNoticeName, notice);
                        Set(panel, GateTab.ResultLabelName, AuthorityPanel.LongestResult());
                        clients.Fill(new AdmissionListing(Array.Empty<AdmissionRecord>(), null, null, 9999, true), null, null);
                        Show(clients, ClientList.ResultLabelName, LongestGesture());

                        panel.PerformLayout();
                        Page(clients).PerformLayout();
                        clients.PerformLayout();

                        var shown = ControlTree.FindByName<Label>(panel, GateTab.InviteNoticeName);
                        var grid = ControlTree.FindFirst<DataGridView>(clients);

                        TestContext.Out.WriteLine("\"" + notice + "\"" + where + ": the notice is " +
                                                  shown.Size + ", the list has " + grid.Height);

                        Assert.That(shown.Visible, Is.True, "the notice is not on screen, so nothing here measures it");
                        Assert.That(clients.Reappeared, Is.Not.Null, "and neither is the line a merge adds");
                        Assert.That(grid.Height, Is.GreaterThanOrEqualTo(MinimumListHeight),
                            "\"" + notice + "\"" + where + " leaves the list " + grid.Height +
                            " pixels, which is not a list.");
                    }
                }
            }
        }

        [Test]
        public void The_profiles_page_keeps_room_for_the_list_under_the_line_that_adds_one()
        {
            // The same shape as the clients page and the same hazard: the row that adds a profile
            // is a band at the top and the list takes what is left. This page is measured on its
            // own because nothing else measures it: the whole-tab test walks the top-down stacks,
            // and this page has none, so a list squeezed to nothing here would show up on somebody's
            // screen rather than in a test.
            foreach (var state in States())
            {
                using (var panel = state.Panel)
                {
                    LayOut(panel, _page.DisplayRectangle.Size);

                    var list = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                    Assert.That(list, Is.Not.Null, "the profiles page has no list on it");

                    // With each of the longest things the page's line holds under it, which is a
                    // band this page does not otherwise have: what a removal answers, with the
                    // longest name a profile can have and counts four digits wide, because the
                    // sentence names both; the refusal of a name where no store key stands; a name
                    // removed in another copy under the dialog, and a name the store as it stands
                    // cannot take; and a write the store refuses, as long as a reason is let be.
                    var name = new string('p', 64);
                    var sentences = new[]
                    {
                        DatabaseProfiles.RemovalMessage(name, 9999, 9999),
                        DatabaseProfiles.NoAuthorityRefusal,
                        ProfileList.RemovedMeanwhile(name),
                        ProfileList.CannotBeAdded(name),
                        "That could not be written: " + Clipped.Message(new string('w', 4096)),
                    };

                    var said = ControlTree.FindByName<Label>(list, ProfileList.ResultLabelName);
                    Assert.That(said, Is.Not.Null);
                    var grid = ControlTree.FindByName<DataGridView>(list, ProfileList.ListName);
                    foreach (var sentence in sentences)
                    {
                        said.Text = sentence;
                        said.Visible = true;

                        // Its own page in front, for the reason the clients page needs it: a page
                        // behind another is never laid out.
                        Show(list);
                        list.PerformLayout();

                        TestContext.Out.WriteLine(state.Description + ": the profile list has " + grid.Height
                                                  + " under " + sentence.Length + " characters");
                        Assert.That(grid.Height, Is.GreaterThanOrEqualTo(MinimumProfileListHeight),
                            state.Description + " leaves the profile list " + grid.Height +
                            " pixels under \"" + sentence + "\", which is not a list.");
                    }
                }
            }
        }

        [Test]
        public void The_profiles_page_holds_a_hundred_names_scrolling_down_and_never_across()
        {
            // The list of profile names keeps no ceiling, `STORE.md` §616: a hundred names are
            // drawn whole, down the page in the room it has, with every column inside its width.
            using (var database = TemporaryDatabase.New())
            {
                var store = new KdbxStore(database.Database, GateVersion.Current, null);
                StoreSeeds.Authority(store);
                for (var index = 0; index < 100; index++)
                {
                    StoreSeeds.Name(store, "profile-" + index.ToString("D3", System.Globalization.CultureInfo.InvariantCulture));
                }

                var opened = Opened(database);
                using (var panel = new AuthorityPanel(opened, null, NullGateLog.Instance, null, new DatabaseProfiles(opened, null)))
                {
                    LayOut(panel, _page.DisplayRectangle.Size);
                    var list = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                    Show(list);
                    list.Describe();
                    list.PerformLayout();
                    var grid = ControlTree.FindByName<DataGridView>(list, ProfileList.ListName);

                    TestContext.Out.WriteLine("the profile list has " + grid.Height + ", showing "
                                              + grid.DisplayedRowCount(false) + " rows of " + grid.Rows.Count);
                    Assert.That(grid.Rows.Count, Is.EqualTo(100), "every name is on the page");
                    Assert.That(grid.DisplayedRowCount(false), Is.LessThan(100), "the list scrolls down through them");
                    Assert.That(grid.Height, Is.GreaterThanOrEqualTo(MinimumListHeight));
                    Assert.That(
                        grid.DisplayedColumnCount(false),
                        Is.EqualTo(grid.Columns.GetColumnCount(DataGridViewElementStates.Visible)),
                        "and never across");
                    Assert.That(grid.HorizontalScrollingOffset, Is.Zero);
                }
            }
        }

        [Test]
        public void The_columns_of_the_client_list_fit_the_width_it_is_given()
        {
            // Columns that overflow would go unnoticed until somebody looked at the tab: the test
            // below cannot see a grid's scroll bars, and a column with a width written into it
            // fits the page it was written for and no other.
            foreach (var state in States())
            {
                using (var panel = state.Panel)
                {
                    LayOut(panel, _page.DisplayRectangle.Size);

                    var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                    Assert.That(clients, Is.Not.Null);

                    // A page behind another is never laid out, so its controls keep the size the
                    // designer gave them and would be measured against nothing.
                    Show(clients);

                    var list = ControlTree.FindFirst<DataGridView>(clients);
                    Assert.That(list, Is.Not.Null);

                    var columns = 0;
                    foreach (DataGridViewColumn column in list.Columns)
                    {
                        columns += column.Width;
                    }

                    // The grid's own width, because the columns are shared out across the grid, and
                    // the grid itself reserves the width a scroll bar needs once there are rows to
                    // scroll. This catches a column going back to a hard-coded width.
                    var room = list.ClientSize.Width;
                    TestContext.Out.WriteLine(state.Description + ": columns " + columns + " of " + room);

                    Assert.That(columns, Is.LessThanOrEqualTo(room),
                        state.Description + ": the client list's columns are " + columns +
                        " wide in " + room + ", so it scrolls sideways.");
                }
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(2.00f)]
        [TestCase(1.50f)]
        public void Clients_with_standing_answers_fit_the_page_as_every_other_client_does(float scaling)
        {
            // M001: the operator chose a red name, a tooltip and the row's menu over a column and a
            // button, because neither fitted. So four clients, each with one of the answers, have
            // to leave every column whole and the list a list. Among the answers are the longest
            // texts of an answer lost and of an answer that does not read. This has to stay true in
            // every state of the tab and at every scaling, with the two lines a merge adds under
            // the list and without them.
            //
            // **And a fifth whose name and first profile are as long as a name may be**, which no
            // column on the page holds. In its row, the count has to stay whole, and the tooltip
            // has to hold in full whatever the columns cut, every profile included: the tooltip
            // once named neither the profiles nor the client.
            var longestClient = "a-client-named-at-the-greatest-length-" + new string('x', 26);
            var longestProfile = "a-profile-named-at-the-greatest-length-" + new string('x', 25);
            Assert.That(AuthorityIssuer.IsUsableSubjectName(longestClient), Is.True);
            Assert.That(longestClient.Length, Is.EqualTo(AuthorityIssuer.MaxSubjectLength));
            Assert.That(AuthorityIssuer.IsUsableProfileName(longestProfile), Is.True);
            Assert.That(AuthorityIssuer.IsUsableProfileName(longestProfile + "x"), Is.False);

            var day = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Local);
            var clients = new[]
            {
                Tuple.Create("nightly-sync", new[] { "ops" }, new ClientAnswer(RenewalRefusal.ThisSession(), false, false)),
                Tuple.Create("agent-fictitious", new[] { "reader" }, new ClientAnswer(RenewalRefusal.Until(new DateTimeOffset(day)), false, false)),
                Tuple.Create("ci-runner", new[] { "reader", "ops" }, new ClientAnswer(RenewalRefusal.Forever(), true, false)),
                Tuple.Create("backup-agent", new[] { "reader" }, new ClientAnswer(RenewalRefusal.Forever(), false, false)),
                Tuple.Create(longestClient, new[] { longestProfile, "ops" }, new ClientAnswer(RenewalRefusal.Forever(), false, true))
            };

            var records = new List<AdmissionRecord>();
            var standing = new Dictionary<string, ClientAnswer>(StringComparer.Ordinal);
            var admitted = new DateTimeOffset(2026, 10, 11, 18, 42, 7, TimeSpan.Zero);
            foreach (var client in clients)
            {
                using (var certificate = ClientCertificate(client.Item1, admitted))
                {
                    var record = AdmissionRecord.For(certificate, admitted, client.Item2, StoredAdmissions.AnyIssuer);
                    records.Add(record);
                    standing[record.ClientKey] = client.Item3;
                }

                admitted = admitted.AddMinutes(-3);
            }

            // And the longest client renewed, so its rows are a group: the certificate admitted
            // last on the client's own row, and the earlier certificate indented under it.
            using (var renewed = ClientCertificate(longestClient, admitted))
            {
                var first = records[records.Count - 1];
                var renewal = AdmissionRecord.For(
                    renewed, first.Admitted.AddMinutes(1), first.Profiles, StoredAdmissions.AnyIssuer, first.ClientKey, first.AdmissionKey);
                records.Add(renewal);
            }

            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);
                var where = " at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                // **Each panel measured under both listings in turn**, rather than built again for
                // the second: the list is filled with the listing it is measured under, which is
                // the whole of what the page shows of it.
                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    {
                        if (scaled != null)
                        {
                            panel.Scale(Spacing.ScaleOf(scaled.Dialog));
                            panel.Font = scaled.Font;
                        }

                        foreach (var crowded in new[] { false, true })
                        {
                            LayOut(panel, area);

                            var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                            Assert.That(list, Is.Not.Null);
                            Show(list);

                            list.Fill(
                                crowded
                                    ? new AdmissionListing(records, null, new[] { new UnreadAdmission(new string('f', 64), null, null) }, 9999, false)
                                    : new AdmissionListing(records, true),
                                null,
                                null,
                                standing);
                            list.PerformLayout();

                            var grid = ControlTree.FindFirst<DataGridView>(list);
                            var what = (crowded ? "with the merge's lines, " : string.Empty) + state.Description + where;

                            var columns = 0;
                            foreach (DataGridViewColumn column in grid.Columns)
                            {
                                columns += column.Width;
                            }

                            var cut = new List<string>();
                            var dated = false;
                            foreach (DataGridViewRow row in grid.Rows)
                            {
                                var record = row.Index < list.Clients.Count ? list.Clients[row.Index] : null;
                                var longest = record != null && ClientList.Describe(record) == longestClient;
                                var tip = row.Cells[0].ToolTipText ?? string.Empty;

                                foreach (DataGridViewCell cell in row.Cells)
                                {
                                    var value = Convert.ToString(cell.FormattedValue, CultureInfo.InvariantCulture);
                                    var whole = longest && value
                                        .Split(new[] { Environment.NewLine }, StringSplitOptions.None)
                                        .All(held => tip.Contains(held));

                                    if (cell.PreferredSize.Width > grid.Columns[cell.ColumnIndex].Width && !whole)
                                    {
                                        cut.Add(value + " needs " + cell.PreferredSize.Width + " in "
                                                + grid.Columns[cell.ColumnIndex].Width);
                                    }
                                }

                                if (record != null && record.Profiles.Any(profile => !tip.Contains("Profile " + profile)))
                                {
                                    cut.Add(ClientList.Describe(record) + "'s tooltip does not name every profile it holds");
                                }

                                // The row's menu, on every row that holds an admission and so on
                                // the row whose menu holds the longest lines, an answer naming its
                                // date among them: each command the row offers is available, Allow
                                // renewal on the client's own row alone, and
                                // the menu comes up no wider than the page it is opened over. A
                                // menu is a window of its own and takes no room on the page, so the
                                // page's width is no room it needs: it is the bound a line that
                                // grew without end would cross.
                                var listed = list.Rows[row.Index];
                                if (listed.Record != null && list.Prepare(row.Index))
                                {
                                    var offered = new[]
                                    {
                                        Tuple.Create(ClientList.RevokeItemName, listed.Revocable),
                                        Tuple.Create(ClientList.TakeAwayItemName, true),
                                        Tuple.Create(ClientList.AllowRenewalItemName, listed.Own),
                                    };
                                    foreach (var command in offered.Where(command => list.Menu.Items[command.Item1].Available != command.Item2))
                                    {
                                        cut.Add("the menu of row " + row.Index + (command.Item2 ? " offers no " : " offers ") + command.Item1);
                                    }

                                    var menu = list.Menu.GetPreferredSize(Size.Empty).Width;
                                    if (menu > area.Width)
                                    {
                                        cut.Add("the menu of row " + row.Index + " needs " + menu + " in " + area.Width);
                                    }

                                    var answer = list.Menu.Items[ClientList.AnswerItemName];
                                    dated |= answer.Available && answer.Text.Contains(day.Year.ToString(CultureInfo.InvariantCulture));
                                }
                            }

                            if (!dated)
                            {
                                cut.Add("no menu measured holds an answer naming its date");
                            }

                            TestContext.Out.WriteLine(what + ": columns " + columns + " of " + grid.ClientSize.Width
                                                      + ", list " + grid.Height);

                            Assert.That(list.StandingAt(3), Is.Not.Null, what + ": the answers were not shown");
                            Assert.That(columns, Is.LessThanOrEqualTo(grid.ClientSize.Width),
                                what + ": the columns are " + columns + " wide in " + grid.ClientSize.Width);
                            Assert.That(cut, Is.Empty, what + ": " + string.Join("; ", cut));
                            Assert.That(grid.Height, Is.GreaterThanOrEqualTo(MinimumListHeight),
                                what + " leaves the list " + grid.Height + " pixels, which is not a list.");
                        }
                    }
                }
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void The_assignments_page_scrolls_down_and_never_across_with_every_cut_text_whole_in_its_tooltip(float scaling)
        {
            // The longest text a cell can hold, in both columns at once: two clients under the
            // longest name a client may have, so each is named with the start of its client key,
            // and the longest name a profile may have, removed, so it carries its mark. Enough
            // clients besides that the list has more lines than room, in both groupings, with the
            // line under the list and without it, in every state of the tab, at every scaling.
            var longestClient = "a-client-named-at-the-greatest-length-" + new string('x', 26);
            var longestProfile = "a-profile-named-at-the-greatest-length-" + new string('x', 25);
            Assert.That(longestClient.Length, Is.EqualTo(AuthorityIssuer.MaxSubjectLength));
            Assert.That(AuthorityIssuer.IsUsableProfileName(longestProfile + "x"), Is.False);

            var admitted = new DateTimeOffset(2026, 10, 11, 18, 42, 7, TimeSpan.Zero);
            var records = new List<AdmissionRecord>();
            var names = new[] { longestClient, longestClient }
                .Concat(Enumerable.Range(0, 12).Select(at => "agent-" + at.ToString("D2", CultureInfo.InvariantCulture)));
            foreach (var name in names)
            {
                using (var certificate = ClientCertificate(name, admitted))
                {
                    records.Add(AdmissionRecord.For(
                        certificate, admitted, new[] { longestProfile, "ops", "reader" }, StoredAdmissions.AnyIssuer));
                }

                admitted = admitted.AddMinutes(-3);
            }

            var reaches = records.ToDictionary(record => record.AdmissionKey, record => ClientReach.Reaches);
            var named = new[] { "ops", "reader" };
            var now = admitted.AddDays(1);

            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);
                var where = " at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                // **Each panel measured with the line and without it in turn**, rather than built
                // again for the second: the list is filled with what it is measured under, in both
                // groupings, which is the whole of what the page shows of it.
                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    {
                        if (scaled != null)
                        {
                            panel.Scale(Spacing.ScaleOf(scaled.Dialog));
                            panel.Font = scaled.Font;
                        }

                        foreach (var unreadable in new[] { false, true })
                        {
                            LayOut(panel, area);

                            var list = ControlTree.FindByName<AssignmentList>(panel, AssignmentList.ControlName);
                            Assert.That(list, Is.Not.Null, "the tab has no Assignments page");
                            Show(list);

                            foreach (var grouping in new[] { AssignmentGrouping.Client, AssignmentGrouping.Profile })
                            {
                                list.Fill(new AdmissionListing(records, !unreadable), reaches, named, now);

                                // A group with no line, so that the line telling so is on the page.
                                list.SelectGroup(grouping, string.Empty);
                                var missing = grouping == AssignmentGrouping.Client
                                    ? AssignmentList.ClientMissingText
                                    : AssignmentList.ProfileMissingText;
                                list.PerformLayout();

                                var grid = ControlTree.FindByName<DataGridView>(list, AssignmentList.ListName);
                                var what = (unreadable ? "under the line that the list could not be read, " : string.Empty)
                                           + grouping + ", " + state.Description + where;

                                var columns = grid.Columns.Cast<DataGridViewColumn>().Sum(column => column.Width);
                                var cut = new List<string>();
                                foreach (DataGridViewRow row in grid.Rows)
                                {
                                    foreach (DataGridViewCell cell in row.Cells)
                                    {
                                        var value = Convert.ToString(cell.FormattedValue, CultureInfo.InvariantCulture);
                                        if (cell.PreferredSize.Width > grid.Columns[cell.ColumnIndex].Width
                                            && !(cell.ToolTipText ?? string.Empty).Contains(value))
                                        {
                                            cut.Add(value + " needs " + cell.PreferredSize.Width + " in "
                                                    + grid.Columns[cell.ColumnIndex].Width + " and its tooltip does not hold it");
                                        }
                                    }
                                }

                                TestContext.Out.WriteLine(what + ": columns " + columns + " of " + grid.ClientSize.Width
                                                          + ", list " + grid.Height + ", showing "
                                                          + grid.DisplayedRowCount(false) + " lines of " + grid.Rows.Count);

                                Assert.That(list.Rows.Count(row => row.Client.StartsWith(longestClient + " (", StringComparison.Ordinal)),
                                    Is.EqualTo(6), what + ": the two clients under one name are not distinguished");
                                Assert.That(list.Rows.Any(row => row.Removed && row.Profile == longestProfile), Is.True);
                                Assert.That(columns, Is.LessThanOrEqualTo(grid.ClientSize.Width),
                                    what + ": the columns are " + columns + " wide in " + grid.ClientSize.Width);
                                Assert.That(grid.DisplayedRowCount(false), Is.LessThan(grid.Rows.Count),
                                    what + ": the list scrolls down through its lines");
                                Assert.That(grid.HorizontalScrollingOffset, Is.Zero);
                                Assert.That(cut, Is.Empty, what + ": " + string.Join("; ", cut));
                                Assert.That(grid.Height, Is.GreaterThanOrEqualTo(MinimumListHeight),
                                    what + " leaves the list " + grid.Height + " pixels, which is not a list.");
                                Assert.That(list.Stated, Is.EqualTo(unreadable ? ClientList.UnreadableText : missing));
                            }
                        }
                    }
                }
            }
        }

        /// <summary>A client certificate whose dates do not move, for a row that reads the same every run.</summary>
        private static X509Certificate2 ClientCertificate(string name, DateTimeOffset issued)
        {
            return Minted.Named("CN=" + name).Lasting(issued, issued.AddYears(1)).SelfSigned().Read();
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void The_invitation_box_shows_the_whole_of_a_code(float scaling)
        {
            // The row shares the page between a button, a box and an icon, and the box is the part
            // that grows. A box that ends up a few characters wide still passes every other test
            // here, because a narrow control fits: what it stops being is readable, and reading a
            // code out of it is the whole reason it is on screen. A box wide enough to read out of
            // still cut the last character off at 100 percent, which is what the row left it
            // beside "Renew invite", and nothing here noticed. So the edit control itself is asked,
            // with a code in it, where it puts the last character, against the room it draws text
            // in, which no box narrower than a whole code passes.
            //
            // A page that has never been in front is sized differently by a real dialog than by a
            // panel a test built and laid out, so the way a box once came out too narrow is only
            // visible on the desktop, which is what `DocumentationScreenshots` walks into every
            // time it runs.
            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);
                var where = " at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    {
                        // Scaled as `TabPageInjector` scales the page it attaches, which is the
                        // page a scaled display shows.
                        if (scaled != null)
                        {
                            panel.Scale(Spacing.ScaleOf(scaled.Dialog));
                            panel.Font = scaled.Font;
                        }

                        LayOut(panel, area);
                        AssertShowsWholeCode(panel, state.Description + where);
                    }
                }
            }
        }

        [Test]
        public void The_invitation_box_takes_what_its_row_leaves_and_never_less_than_a_whole_code()
        {
            // Two rules of the box's width that no page the dialog gives puts to the test. In
            // Consolas a whole code is wider than half of every such page, so a box given half its
            // row comes out a whole code wide there and passes, and a box that may be narrower than
            // a whole code is never asked to be. So the page is made wider and narrower than the
            // dialog's: wider, the button and the icon take no more of it and the box takes all the
            // page gained; narrower than a whole code, the box keeps the whole code and the row
            // runs past the page, where the fit tests see it, rather than the box cutting it off.
            var area = _page.DisplayRectangle.Size;
            using (var panel = NewPanel(true, true))
            {
                var box = ControlTree.FindByName<TextBox>(panel, GateTab.InvitationBoxName);
                Assert.That(box, Is.Not.Null);

                var wide = BoxWidthAt(panel, box, new Size(area.Width + 200, area.Height));
                var wider = BoxWidthAt(panel, box, new Size(area.Width + 400, area.Height));
                TestContext.Out.WriteLine("the box is " + wide + " on a page 200 wider and " + wider + " on a page 400 wider");
                Assert.That(wider - wide, Is.EqualTo(200),
                    "the invitation box took " + (wider - wide) + " of the 200 a wider page gained");

                LayOut(panel, new Size(area.Width / 2, area.Height));
                AssertShowsWholeCode(panel, "on a page half as wide as the dialog's");
            }
        }

        /// <summary>The width of the invitation box on the panel laid out in this area.</summary>
        private static int BoxWidthAt(Control panel, TextBox box, Size area)
        {
            LayOut(panel, area);
            Show(box);
            panel.PerformLayout();
            return box.Width;
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void Everything_fits_in_the_code_font_a_Windows_without_Consolas_shows(float scaling)
        {
            // S190: the code falls back to the generic monospaced family where Consolas is not
            // installed, and every machine this runs on has Consolas, so the fallback was measured
            // by a remark alone, whose own numbers put a whole code in Courier New past the page.
            using (var scaled = scaling > 1.00f ? ScaledDialog(scaling) : null)
            {
                var area = scaled == null ? _page.DisplayRectangle.Size : PageOf(scaled.Dialog);
                var where = " in the fallback at " + scaling.ToString("0.00", CultureInfo.InvariantCulture) + " scaling";

                foreach (var state in States())
                {
                    using (var panel = state.Panel)
                    {
                        if (scaled != null)
                        {
                            panel.Scale(Spacing.ScaleOf(scaled.Dialog));
                            panel.Font = scaled.Font;
                        }

                        panel.CodeFamily = NoSuchFamily;
                        LayOut(panel, area);

                        using (var generic = FontFamily.GenericMonospace)
                        {
                            Assert.That(ControlTree.FindByName<TextBox>(panel, GateTab.InvitationBoxName).Font.Name,
                                Is.EqualTo(generic.Name), "the code is not in the font the fallback gives it");
                        }

                        AssertEveryColumnFits(panel, state.Description + where);
                        AssertShowsWholeCode(panel, state.Description + where);
                    }
                }
            }
        }

        /// <summary>A family no machine has, which gives the invitation box the fallback.</summary>
        private const string NoSuchFamily = "KeePassGate No Such Family";

        /// <summary>
        /// Asks the edit control, with a code in it, where it puts the last character, against the
        /// room it draws text in.
        /// </summary>
        private static void AssertShowsWholeCode(Control panel, string where)
        {
            var box = ControlTree.FindByName<TextBox>(panel, GateTab.InvitationBoxName);
            Assert.That(box, Is.Not.Null);
            Show(box);

            // Any code will do in a monospaced font, since every code is as wide as every other,
            // and a letter this wide makes a wide code whatever the font.
            box.Text = new string('W', PairingToken.TextLength);
            box.Select(0, 0);
            box.ScrollToCaret();

            var room = new TestNativeMethods.Rect();
            TestNativeMethods.SendMessage(box.Handle, GetRect, IntPtr.Zero, ref room);

            var first = PositionOf(box, 0);
            var last = PositionOf(box, box.TextLength - 1) + (PositionOf(box, 1) - first);

            TestContext.Out.WriteLine(where + ": the code runs from " + first + " to " + last +
                                      " in a box drawing text from " + room.Left + " to " + room.Right);

            Assert.That(first, Is.GreaterThanOrEqualTo(room.Left),
                where + ": the box has scrolled the start of the code away.");
            Assert.That(last, Is.LessThanOrEqualTo(room.Right),
                where + ": the invitation box cuts the code off at " + room.Right +
                ", where its last character ends at " + last + ".");
        }

        /// <summary>Every stack on a laid out panel, each in the room its page gives it.</summary>
        private static void AssertEveryColumnFits(Control panel, string where)
        {
            foreach (var column in Columns(panel))
            {
                // The page this stack sits on, brought to the front first. A page behind another
                // page has invisible children, and measuring that page would report that
                // everything on it fits because there is nothing on it.
                Show(column);

                var room = Room(column);
                var needed = Needed(column);
                var which = where + ", " + Place(column);

                TestContext.Out.WriteLine(which + ": needs " + needed + " of " + room);

                Assert.That(needed.Width, Is.LessThanOrEqualTo(room.Width),
                    which + ", is " + needed.Width + " wide in " + room.Width + ".");
                Assert.That(needed.Height, Is.LessThanOrEqualTo(room.Height),
                    which + ", is " + needed.Height + " tall in " + room.Height +
                    ". Shorten what is on the tab rather than scrolling it.");
            }
        }

        /// <summary>
        /// The position at which an edit control draws one of its characters, from its left edge.
        /// </summary>
        private static int PositionOf(TextBox box, int index)
        {
            return (short)(TestNativeMethods.SendMessage(box.Handle, PositionFromCharacter, new IntPtr(index), IntPtr.Zero).ToInt64() & 0xFFFF);
        }

        /// <summary>The message asking an edit control for the rectangle it draws its text in.</summary>
        private const int GetRect = 0x00B2;

        /// <summary>The message asking it where it draws one character.</summary>
        private const int PositionFromCharacter = 0x00D6;

        /// <summary>
        /// Every state the tab has, because the tallest one is what has to fit. An authority makes
        /// it longer, and an invitation longer still.
        /// </summary>
        private PanelState[] States()
        {
            var states = new List<PanelState>
            {
                new PanelState("A tab with no authority", NewPanel(false, false)),
                new PanelState("A tab with an authority", NewPanel(true, false)),
                new PanelState("A tab with an invitation outstanding", NewPanel(true, true))
            };

            // One under each headline, because which of them is tallest is not something to
            // assume: each with the longest detail that headline comes with.
            foreach (var longest in AuthorityDescription.LongestDescriptions())
            {
                states.Add(new PanelState(
                    "A tab showing the longest of everything under \"" + longest.Headline + "\"",
                    Worst(longest)));
            }

            states.Add(new PanelState("A tab holding several authorities", Undecided()));
            states.Add(new PanelState("A tab holding an authority that cannot be used", Damaged()));
            states.Add(new PanelState("A tab over a stopped store, Seal store again on its row", Stopped()));

            return states.ToArray();
        }

        /// <summary>
        /// A database whose one authority will not read, on a database of its own for the reason
        /// <see cref="Undecided"/> gives.
        /// </summary>
        /// <remarks>
        /// The panel draws this page itself rather than being given its text. The states above set
        /// their longest text by hand, which measures words; this is the page a damaged reading
        /// really draws, with the buttons it really offers, which no state measured before.
        /// </remarks>
        private AuthorityPanel Damaged()
        {
            _damaged?.Dispose();
            _damaged = TemporaryDatabase.New();
            StoreSeeds.Damaged(new KdbxStore(_damaged.Database, GateVersion.Current, null));

            var panel = new AuthorityPanel(Opened(_damaged), null, NullGateLog.Instance);
            Assert.That(ControlTree.FindByName<Label>(panel, GateTab.StatusLabelName).Text,
                Is.EqualTo(AuthorityDescription.DamagedHeadline), "the state is not the one it is named for");

            Set(panel, GateTab.ResultLabelName, AuthorityPanel.LongestResult());
            return panel;
        }

        /// <summary>
        /// A database whose store is stopped with the summary entry deleted for good, which the
        /// seal lifts, on a database of its own for the reason <see cref="Undecided"/> gives.
        /// </summary>
        /// <remarks>
        /// **Drawn by the panel**, as <see cref="Damaged"/> is: the row of buttons a stopped store
        /// really offers, Seal store again in the place of Recreate, which no state measured before,
        /// under the longest detail a stopped store the seal lifts comes with.
        /// </remarks>
        private AuthorityPanel Stopped()
        {
            _stopped?.Dispose();
            _stopped = TemporaryDatabase.New();
            StoreSeeds.Authority(new KdbxStore(_stopped.Database, GateVersion.Current, null));
            var head = _stopped.RootGroup.GetEntries(true).Single(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == "head");
            head.ParentGroup.Entries.Remove(head);
            _stopped.Database.DeletedObjects.Add(new KeePassLib.PwDeletedObject(head.Uuid, DateTime.UtcNow));

            var panel = new AuthorityPanel(Opened(_stopped), null, NullGateLog.Instance);
            Assert.That(ControlTree.FindByName<Button>(panel, GateTab.SealButtonName).Enabled, Is.True, "the state is not the state it is named for");

            var longest = AuthorityDescription.LongestDescriptions().Single(description => description.CanSeal);
            Set(panel, GateTab.DetailLabelName, longest.DetailText);
            Set(panel, GateTab.ResultLabelName, AuthorityPanel.LongestResult());
            return panel;
        }

        /// <summary>
        /// The database as KeePass hands it to the tab, with a writer, so that the page offers
        /// what it offers there: a database without a writer is a database nothing is written
        /// into, and its page states that in place of the state measured.
        /// </summary>
        private static OpenDatabase Opened(TemporaryDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, NullGateLog.Instance);
            return new OpenDatabase(database.Database, delegate { }, writer, NullGateLog.Instance);
        }

        /// <summary>
        /// A database holding two authorities nobody has chosen between, on a database of its own
        /// so that the other states go on reading theirs: a page brought forward reads again.
        /// </summary>
        private AuthorityPanel Undecided()
        {
            // The last one first, since the measurement that is only ever run by hand asks for
            // every state once per text size, and its panels are gone by then.
            _several?.Dispose();
            _several = TemporaryDatabase.New();
            StoreSeeds.Undecided(
                new KdbxStore(_several.Database, GateVersion.Current, null));

            var panel = new AuthorityPanel(Opened(_several), null, NullGateLog.Instance);
            Set(panel, GateTab.ResultLabelName, AuthorityPanel.LongestResult());
            return panel;
        }

        /// <summary>
        /// The tab with the longest text every one of its labels can ever hold, all at once, under
        /// one headline and the longest detail it comes with. Fitting today is not enough: an
        /// authority about to expire, a fleet of expired clients and a long answer from the last
        /// button press can all be on screen together, and that state has to fit.
        /// </summary>
        /// <remarks>
        /// The facts are drawn whatever the headline, which is more than a damaged page ever
        /// shows, so this measures more than can happen rather than less.
        /// </remarks>
        private AuthorityPanel Worst(AuthorityDescription longest)
        {
            var panel = NewPanel(true, true);

            Set(panel, GateTab.StatusLabelName, longest.Headline);
            Set(panel, GateTab.DetailLabelName, longest.DetailText);
            panel.DrawLongestFacts();
            Set(panel, GateTab.ResultLabelName, AuthorityPanel.LongestResult());

            // Written again whenever a page is brought forward, which every measurement of the
            // clients page does first: the panel reads the database again then and puts back the
            // countdown of the code it really holds, under whatever digits happened to name it.
            // Handlers run in the order they were added, so this runs after the panel's own.
            var line = LongestInvitationLine(panel);
            Set(panel, GateTab.InvitationLabelName, line);
            ControlTree.FindFirst<TabControl>(panel).SelectedIndexChanged +=
                delegate { Set(panel, GateTab.InvitationLabelName, line); };

            // Shown, because it can be: an operator who created an authority and went straight to
            // the clients page is looking at this and at everything above it at the same time.
            // Whichever of its sentences is longer, since the band holds one at a time and the
            // question here is how much room the longest one needs.
            //
            // **Put back whenever a page comes forward, as the line is**, because that reads the
            // database again and hides it: nothing in this one is waiting or has run out. Left
            // hidden, no measurement of the clients page had it on, and at three lines it left the
            // client list 72 of its 90 pixels under the two lines a merge adds. Each notice beside
            // what it can really share the page with is measured by
            // `The_notice_over_the_invite_button_leaves_the_list_its_room`.
            var notice = WidestInviteNotice(panel);
            Show(panel, GateTab.InviteNoticeName, notice);
            ControlTree.FindFirst<TabControl>(panel).SelectedIndexChanged +=
                delegate { Show(panel, GateTab.InviteNoticeName, notice); };

            // The Store page at its longest, put back whenever a page comes forward for the same
            // reason: its headline, its rows at their widest, the note about the history, its line
            // and its buttons.
            var store = ControlTree.FindFirst<StorePanel>(panel);
            store.Show(StorePanel.Longest());
            ControlTree.FindFirst<TabControl>(panel).SelectedIndexChanged +=
                delegate { store.Show(StorePanel.Longest()); };

            return panel;
        }

        /// <summary>
        /// The widest sentence the band over the invite button can hold, in the band's own font.
        /// </summary>
        /// <remarks>
        /// Measured, as the invitation line is: in a proportional font more characters is not more
        /// pixels, and the band was handed the longest by count.
        /// </remarks>
        private static string WidestInviteNotice(Control panel)
        {
            var font = ControlTree.FindByName<Label>(panel, GateTab.InviteNoticeName).Font;
            return GateTab.InviteNotices.OrderByDescending(notice => WidthOf(notice, font)).First();
        }

        /// <summary>
        /// The longest sentence the invitation line can hold, which is the countdown under a code
        /// that has just been made.
        /// </summary>
        /// <remarks>
        /// **Composed by `InvitationText.For` rather than typed here**, so that a longer wording, a
        /// lifetime with more digits or a longer identifier is what this measures on the day it
        /// arrives. The code runs out a whole `DefaultLifetime` from now, which is the most minutes
        /// the line ever counts, and its identifier is as long as the book makes one and spelled in
        /// whichever hex digit is widest in the line's own font. The two fixed sentences the line
        /// holds instead, when there is nothing to count down, are measured against it, and the
        /// widest of them all is what the line is given.
        ///
        /// **Those two and no others.** Every sentence `InvitationText` has used to be measured
        /// here, and most of them answer a button in the band under the pages, which
        /// `AuthorityPanel.LongestResult` measures: the longest of them made this line two lines it
        /// is never, and took from the client list room the list does have.
        /// </remarks>
        private static string LongestInvitationLine(Control panel)
        {
            var font = ControlTree.FindByName<Label>(panel, GateTab.InvitationLabelName).Font;

            int length;
            using (var book = new InvitationBook(NullGateLog.Instance))
            {
                length = book.Invite("measured").Id.Length;
            }

            var digit = '0';
            foreach (var candidate in "0123456789abcdef".Where(
                candidate => WidthOf(new string(candidate, length), font)
                             > WidthOf(new string(digit, length), font)))
            {
                digit = candidate;
            }

            var now = DateTimeOffset.UtcNow;
            string counting;
            string ranOut;
            using (var invitation = new Invitation(
                new string(digit, length), "measured", PairingToken.New(), PairingClock.For(() => now), InvitationBook.DefaultLifetime))
            {
                counting = InvitationText.For(new[] { invitation }, now);
                ranOut = InvitationText.For(new[] { invitation }, invitation.Expires.AddSeconds(1));
            }

            // The ordering is stable, so the countdown is kept where a fixed sentence is as wide.
            return new[] { counting, ranOut, InvitationText.NoAuthority }
                .OrderByDescending(said => WidthOf(said, font))
                .First();
        }

        private static int WidthOf(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font).Width;
        }

        /// <summary>
        /// The longest line the clients page puts under its list: a refusal carrying somebody
        /// else's message, cut where the page cuts it.
        /// </summary>
        /// <remarks>
        /// A gesture that went through puts nothing there, so a refusal is the longest thing the
        /// line holds, and its reason can be an exception's message of any length. The fit tests
        /// measured the line with the sentence for a listing that could not be read, which is one
        /// line where this is two, and the list was never measured under two.
        /// </remarks>
        private static string LongestGesture()
        {
            var said = Clipped.Message(
                "The answer to renewing that client still stands: " + AuthorityPanel.LongestResult());
            Assert.That(said.Length, Is.GreaterThan(ClientList.UnreadableText.Length));
            return said;
        }

        /// <summary>
        /// Gives this text to a label that hides itself when it has none, and shows the label.
        /// </summary>
        private static void Show(Control panel, string name, string text)
        {
            Set(panel, name, text);
            ControlTree.FindByName<Label>(panel, name).Visible = true;
        }

        private static void Set(Control panel, string name, string text)
        {
            var label = ControlTree.FindByName<Label>(panel, name);
            Assert.That(label, Is.Not.Null, "no label called " + name);
            label.Text = text;
        }

        private AuthorityPanel NewPanel(bool withAuthority, bool withInvitation)
        {
            var book = new InvitationBook(NullGateLog.Instance);

            if (withAuthority)
            {
                var service = DatabaseAuthority.Of(_database.Database, NullGateLog.Instance);
                using (var reading = service.Read())
                {
                    if (!reading.IsPresent)
                    {
                        // Only once per database. Creating over an existing authority is refused,
                        // which is the point of that refusal and would leave this test inconclusive
                        // rather than failing.
                        var created = service.Create();
                        Assert.That(created.Succeeded, Is.True, created.Message);
                    }
                }
            }

            var database = withAuthority ? _database : Bare();
            var panel = new AuthorityPanel(Opened(database), null, NullGateLog.Instance, book);

            if (withInvitation)
            {
                panel.InviteClient();
            }

            return panel;
        }

        /// <summary>
        /// A database no authority is ever made in. A panel with an authority makes the
        /// authority in <see cref="_database"/>, and a page brought forward reads again, so a
        /// panel meant to have no authority over that database read the authority the next
        /// panel made, from its first page switch on, and measured a tab with an authority under
        /// the name of a tab with none.
        /// </summary>
        private TemporaryDatabase Bare()
        {
            // The last database first, for the reason `Undecided` gives.
            _bare?.Dispose();
            _bare = TemporaryDatabase.New();
            return _bare;
        }

        /// <summary>
        /// Sizes the panel the way the dialog would and lets it settle.
        /// </summary>
        /// <remarks>
        /// The handle is created rather than left alone, because a `TabControl` without one never
        /// sizes its pages: they stay the 200 by 100 the designer gives them, and everything
        /// measured on one would be measured against a page no operator will ever see.
        /// </remarks>
        private static void LayOut(Control panel, Size area)
        {
            panel.Size = area;
            panel.CreateControl();
            panel.PerformLayout();
        }

        /// <summary>
        /// Every stack of content on the tab: one for each page, the invitation band above the
        /// client list, and the notice below the pages.
        /// </summary>
        /// <remarks>
        /// Measured one stack at a time rather than as a whole, because the pages take turns. Each
        /// page has to fit in the room it is given, and the sum of the pages does not have to fit,
        /// which is the whole reason there are several.
        /// </remarks>
        private static FlowLayoutPanel[] Columns(Control panel)
        {
            var found = new List<FlowLayoutPanel>();

            // The stacks, not the rows inside them. A row is as wide as its buttons and is
            // measured by the stack that holds it.
            foreach (var column in ControlTree.Descendants(panel).OfType<FlowLayoutPanel>()
                         .Where(column => column.FlowDirection == FlowDirection.TopDown))
            {
                found.Add(column);
            }

            Assert.That(found.Count, Is.GreaterThanOrEqualTo(3),
                "the panel is not laid out the way this test measures it");

            return found.ToArray();
        }

        /// <summary>
        /// Brings the page this stack sits on to the front, so that what is on it has a size.
        /// </summary>
        private static void Show(Control control)
        {
            var page = Page(control);
            if (page == null)
            {
                return;
            }

            var tabs = page.Parent as TabControl
                ?? throw new InvalidOperationException("the page this stack sits on is in no tab control");

            tabs.SelectedTab = page;
            page.PerformLayout();
        }

        /// <summary>The page a control is on, however deep inside it sits, or null.</summary>
        private static TabPage Page(Control control)
        {
            for (var at = control; at != null; at = at.Parent)
            {
                var page = at.Parent as TabPage;
                if (page != null)
                {
                    return page;
                }
            }

            return null;
        }

        /// <summary>The room this stack is given by whatever holds it.</summary>
        private static Size Room(Control column)
        {
            var parent = column.Parent;
            Assert.That(parent, Is.Not.Null);

            return new Size(
                parent.ClientSize.Width - parent.Padding.Horizontal,
                parent.ClientSize.Height - parent.Padding.Vertical);
        }

        /// <summary>
        /// The room the contents actually want. Measured from the laid out controls rather than
        /// from a preferred size, because a stack that fills its page would report back whatever it
        /// was given.
        /// </summary>
        private static Size Needed(FlowLayoutPanel column)
        {
            var width = 0;
            var height = 0;

            foreach (Control child in column.Controls)
            {
                if (!child.Visible)
                {
                    continue;
                }

                width = Math.Max(width, child.Width + child.Margin.Horizontal);
                height += child.Height + child.Margin.Vertical;
            }

            // A stack docked to an edge shares its room with whatever fills the rest, so what it
            // needs includes the room that has to be left over.
            if (column.Dock == DockStyle.Top || column.Dock == DockStyle.Bottom)
            {
                height += RoomForTheRest(column);
            }

            return new Size(width + column.Padding.Horizontal, height + column.Padding.Vertical);
        }

        /// <summary>
        /// The room a docked band has to leave for whatever fills the rest of the space it is in.
        /// </summary>
        /// <remarks>
        /// Two bands and two answers. The notice is docked to the bottom of the tab and shares it
        /// with the pages, so it has to leave room for a page. The invitation band is docked to the
        /// top of the clients page and shares it with the list, so it has to leave room for a list.
        ///
        /// **Told apart by the edge rather than by looking for the list**, because looking found it
        /// either way: `FindByName` walks everything under what it is given, and the notice's
        /// parent is the panel, which holds the clients page and therefore the list. Both bands
        /// answered `MinimumListHeight`, so the notice was measured against ninety pixels where two
        /// hundred was meant and `MinimumPageHeight` was named by nothing.
        /// </remarks>
        private static int RoomForTheRest(FlowLayoutPanel column)
        {
            return column.Dock == DockStyle.Bottom ? MinimumPageHeight : MinimumListHeight;
        }

        private static string Place(Control column)
        {
            var page = Page(column);
            if (page != null)
            {
                return "the " + page.Text + " page";
            }

            return column.Dock == DockStyle.Bottom ? "below the pages" : "above the pages";
        }

        private sealed class PanelState
        {
            public PanelState(string description, AuthorityPanel panel)
            {
                Description = description;
                Panel = panel;
            }

            public string Description { get; private set; }

            public AuthorityPanel Panel { get; private set; }
        }
    }
}
