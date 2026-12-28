using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The profiles page: what it shows, the messages it gives, and what it asks the database to
    /// do.
    /// </summary>
    /// <remarks>
    /// Driven through the page's own methods rather than its buttons, for the reason every panel
    /// here is: `Button.PerformClick` does nothing on a form that was never shown, silently.
    ///
    /// **One thing on this page cannot be tested that way**, and it is what Enter does in the name
    /// box. The handler a key reaches is decided before the key reaches anything, by a form that
    /// exists and a message loop that is running, so the two tests about it use a real window and
    /// post the key onto the queue. Calling the handler passes whether or not the key would ever
    /// have arrived, which is how a box that never once saw Enter kept a green test for it.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    [Desktop]
    public sealed class ProfileListTests
    {
        [Test]
        public void The_text_for_a_database_naming_nothing_points_to_pairing()
        {
            using (var page = new ProfileList(new FakeProfiles(), null))
            {
                Assert.That(page.Shown, Is.Empty);
                Assert.That(ProfileList.NobodyText, Does.Contain("pair"),
                    "the other way a profile arrives, which is the one most people meet first");
            }
        }

        [Test]
        public void The_name_box_fills_its_row_and_the_Add_button_ends_it()
        {
            // A flow leaves every control at its own size, so the box kept the width a text box is
            // born with, less than half of what the row had for it, and the room after the button
            // went unused.
            using (var page = new ProfileList(new FakeProfiles(), null))
            using (var born = new TextBox())
            {
                page.Size = new System.Drawing.Size(PageWidth, PageHeight);
                page.CreateControl();
                page.PerformLayout();

                var row = ControlTree.FindByName<Control>(page, ProfileList.AddingRowName);
                var box = ControlTree.FindByName<TextBox>(page, ProfileList.NameBoxName);
                var add = ControlTree.FindByName<Button>(page, ProfileList.AddButtonName);
                var label = ControlTree.FindByName<Label>(page, ProfileList.NameLabelName);

                Assert.That(label.Height, Is.LessThan(2 * label.Font.Height),
                    "the label stays on a single line, which a table layout once took from it");
                Assert.That(box.Right + box.Margin.Right, Is.EqualTo(add.Left - add.Margin.Left),
                    "the box reaches the button");
                Assert.That(add.Right + add.Margin.Right, Is.EqualTo(row.ClientSize.Width - row.Padding.Right),
                    "and the button ends the row");
                Assert.That(box.Width, Is.GreaterThan(born.Width), "so the box is wider than it was born");

                page.Size = new System.Drawing.Size(PageWidth * 2, PageHeight);
                page.PerformLayout();

                Assert.That(add.Right + add.Margin.Right, Is.EqualTo(row.ClientSize.Width - row.Padding.Right),
                    "a wider page moves the button to its new end");
                Assert.That(box.Right + box.Margin.Right, Is.EqualTo(add.Left - add.Margin.Left),
                    "and the box follows it");
            }
        }

        /// <summary>The room KeePass's own first page on the settings dialog has at 100 percent.</summary>
        private const int PageWidth = 449;

        private const int PageHeight = 314;

        [Test]
        public void A_page_over_a_store_that_takes_no_write_offers_no_Add_and_no_X()
        {
            // `STORE.md` §636: no command on the store where nothing is written into it in the
            // session, as the clients page shows no X, rather than a press refused once made.
            var database = new FakeProfiles();
            database.Add("reader");

            using (var page = new ProfileList(database, null))
            {
                var row = ControlTree.FindByName<Control>(page, ProfileList.AddingRowName);
                var grid = ControlTree.FindByName<DataGridView>(page, ProfileList.ListName);
                Assume.That(page.Writable, Is.True);
                Assume.That(row.Visible, Is.True);

                page.Writable = false;

                Assert.That(row.Visible, Is.False, "no row that adds a name");
                Assert.That(grid.Columns[ProfileList.RemoveColumnName].Visible, Is.False, "and no X");
                Assert.That(page.Shown, Is.EqualTo(new[] { "reader" }), "the names are still shown");

                page.Writable = true;

                Assert.That(row.Visible, Is.True);
                Assert.That(grid.Columns[ProfileList.RemoveColumnName].Visible, Is.True);
            }
        }

        [Test]
        public void Enter_on_a_dialog_with_an_accept_button_adds_the_name_rather_than_pressing_it()
        {
            // The way anybody confirms a one-line form, and it was the way to lose one. A form with
            // an accept button treats Enter as that button wherever the focus is, so typing a name
            // and pressing Enter pressed OK: the dialog closed, every other buffered change on the
            // tab committed, and the name in the box went with the box.
            //
            // On a real window with the key on the queue, because nothing short of that measures
            // it. The page had a key handler for this and the handler had never run: a single line
            // text box tells WinForms that Enter is not a key for it, and a key a control does not
            // claim goes to the form rather than to the control.
            var database = new FakeProfiles();

            using (var dialog = new Dialog())
            {
                var page = dialog.Show(database);
                page.Typed = "ops";

                dialog.Press(Keys.Enter);

                Assert.That(dialog.Accepted, Is.EqualTo(0), "Enter pressed the dialog's own OK");
                Assert.That(page.Shown, Is.EqualTo(new[] { "ops" }), "and the name was never added");
                Assert.That(page.Typed, Is.Empty, "the box is cleared, so the next one is typed fresh");
                Assert.That(page.Result, Does.Contain("ops"));
            }
        }

        [Test]
        public void Escape_still_reaches_the_dialog_that_the_page_is_on()
        {
            // Only Enter is claimed, and only in this box. Escape means cancel on any dialog, and
            // a page that took it away would leave an operator typing into a box they could not
            // back out of. This is also why the box does not simply unhook the dialog's buttons
            // while the focus is in it, which is what the grant picker does for a dropdown that
            // needs both keys.
            var database = new FakeProfiles();

            using (var dialog = new Dialog())
            {
                var page = dialog.Show(database);
                page.Typed = "ops";

                dialog.Press(Keys.Escape);

                Assert.That(dialog.Canceled, Is.EqualTo(1), "Escape was swallowed by the name box");
                Assert.That(page.Shown, Is.Empty, "and Escape added the name");
            }
        }

        [Test]
        public void Enter_is_reported_as_dealt_with_so_the_box_neither_keeps_it_nor_beeps()
        {
            // The other half of claiming the key: having asked for it, the page has to report that
            // it is finished with it. `SuppressKeyPress` takes the character away from the box,
            // because a text box handed a Return it cannot show otherwise answers with a beep. The
            // test calls the decision directly, because it is a decision.
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                page.Typed = "ops";
                var typed = new KeyEventArgs(Keys.Enter);

                page.Typing(typed);

                Assert.That(page.Shown, Is.EqualTo(new[] { "ops" }));
                Assert.That(typed.SuppressKeyPress, Is.True);
                Assert.That(typed.Handled, Is.True);
            }
        }

        [Test]
        public void Every_other_key_is_left_to_the_box()
        {
            // Because the box is a text box and typing into it is what it is for.
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                page.Typed = "ops";
                var typed = new KeyEventArgs(Keys.O);

                page.Typing(typed);

                Assert.That(page.Shown, Is.Empty);
                Assert.That(typed.Handled, Is.False);
                Assert.That(typed.SuppressKeyPress, Is.False);
            }
        }

        [Test]
        public void A_profile_added_is_a_profile_shown()
        {
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                Assert.That(page.Add("ops"), Does.Contain("ops"));

                Assert.That(page.Shown, Is.EqualTo(new[] { "ops" }));
                Assert.That(page.Typed, Is.Empty, "the box is cleared, so the next one is typed fresh");
            }
        }

        [Test]
        public void Every_X_is_named_to_a_screen_reader_by_what_pressing_it_does()
        {
            // S422: the heading was left empty for the bin painted over it, so each X was read
            // out as its row and an X, and nothing told a listener that it removes a profile.
            using (var page = new ProfileList(new FakeProfiles(), null))
            {
                Assume.That(page.Add("ops"), Does.Contain("ops"));

                var grid = ControlTree.FindByName<DataGridView>(page, ProfileList.ListName);
                ButtonColumns.AssertNamedBy(page, grid, ProfileList.RemoveColumnName, ProfileList.RemoveHeading);
            }
        }

        [Test]
        public void A_name_the_database_refuses_is_reported_and_nothing_is_shown()
        {
            var database = new FakeProfiles { Refusal = "A group dialog is open." };

            using (var page = new ProfileList(database, null))
            {
                Assert.That(page.Add("ops"), Is.EqualTo("A group dialog is open."));
                Assert.That(page.Shown, Is.Empty);
            }
        }

        [Test]
        public void A_name_a_redraw_takes_off_the_page_is_reported_as_removed_in_another_copy()
        {
            // A removal of the name that the press did not see, as a merge brings it while the
            // dialog is open, takes the name added here out of what OK will write, and the line
            // has to stop showing it as available to grant, `STORE.md` §627.
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                Assume.That(page.Add("ops"), Does.Contain("available to grant"));

                database.Remove("ops");
                database.OvertakenNames.Add("ops");
                page.Describe();

                Assert.That(page.Result, Is.EqualTo(
                    "The profile ops was removed in another copy of this database while this dialog was open, so OK will not add it."));
            }
        }

        [Test]
        public void A_name_a_redraw_takes_off_the_page_for_another_reason_is_reported_as_impossible_to_add()
        {
            // The authority it was added under gone, or the store stopped or split under the
            // dialog: no removal made apart, and the line states only what holds.
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                Assume.That(page.Add("ops"), Does.Contain("available to grant"));

                database.Remove("ops");
                page.Describe();

                Assert.That(page.Result, Is.EqualTo(
                    "The profile ops cannot be added to the store as it stands now, so OK will not add it."));
            }
        }

        [Test]
        public void Adding_nothing_asks_for_a_name_rather_than_doing_nothing()
        {
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                Assert.That(page.Add("   "), Does.Contain("Type a name"));
                Assert.That(database.Added, Is.Empty, "an empty name never reaches the database");
            }
        }

        [Test]
        public void Removing_a_profile_shows_the_database_s_line_with_the_number_of_rules()
        {
            // The number of rules the profile was taken out of is the number that matters on this
            // page. A deletion that reached rules took something away from somebody, and the
            // operator has just done it in one click.
            var database = new FakeProfiles();
            database.Add("ops");
            database.LastRemoval = "The profile ops is gone, and was taken out of 3 rules.";

            using (var page = new ProfileList(database, null))
            {
                Assert.That(page.Remove(0), Does.Contain("3 rules"));
                Assert.That(page.Shown, Is.Empty);
            }
        }

        [Test]
        public void A_press_on_a_heading_leaves_every_row_on_the_profile_it_shows([Range(0, 2)] int heading)
        {
            // Mixed case and counts out of name order, so that a sort by any of the three columns
            // would move the rows.
            var database = new FakeProfiles();
            foreach (var name in new[] { "Zulu", "alpha", "bravo" })
            {
                database.Add(name);
            }

            database.RuleCounts["alpha"] = 7;
            database.RuleCounts["bravo"] = 2;
            database.ClientCounts["alpha"] = 7;
            database.ClientCounts["bravo"] = 2;

            using (var page = new ProfileList(database, null))
            {
                var asked = new List<string>();
                page.AssignmentsAsked += (sender, e) => asked.Add(e.Key);

                var grid = ControlTree.FindByName<DataGridView>(page, ProfileList.ListName);
                GridPresses.Heading(grid, heading);

                var last = grid.Rows.Count - 1;
                var shown = (string)grid.Rows[last].Cells[0].Value;
                GridPresses.CellTwice(grid, 2, last);
                GridPresses.Cell(grid, grid.Columns[ProfileList.RemoveColumnName].Index, last);

                Assert.That(asked, Is.EqualTo(new[] { shown }),
                    "the double-click requests the assignments of the profile on its row");
                Assert.That(database.Removed, Is.EqualTo(new[] { shown }), "the X removes the profile on its row");
            }
        }

        [Test]
        public void A_removal_leaves_the_list_where_it_was_scrolled_to()
        {
            var database = new FakeProfiles();
            foreach (var number in Enumerable.Range(10, 40))
            {
                database.Add("profile-" + number);
            }

            using (var page = new ProfileList(database, null))
            {
                var grid = ShownAt(page, 20, 18);
                page.Remove(20);

                Assert.That(grid.FirstDisplayedScrollingRowIndex, Is.EqualTo(18), "the rows moved under the pointer");
                Assert.That(grid.CurrentCell.RowIndex, Is.EqualTo(20));
                Assert.That(grid.CurrentRow.Cells[0].Value, Is.EqualTo("profile-31"), "the row after the row that went");

                database.Add("another");
                page.Describe();

                Assert.That(grid.CurrentRow.Cells[0].Value, Is.EqualTo("profile-31"), "a row added above moved the selection");
                Assert.That(grid.SelectedRows.Cast<DataGridViewRow>(), Is.EqualTo(new[] { grid.CurrentRow }));
                Assert.That(grid.FirstDisplayedScrollingRowIndex, Is.EqualTo(19), "and the rows in view");
            }
        }

        [Test]
        public void Tab_leaves_the_list_instead_of_going_through_its_cells()
        {
            using (var grid = new ListGrid("KpgTestList", "Test", "a test"))
            {
                Assert.That(grid.StandardTab, Is.True);
            }
        }

        [Test]
        public void Every_row_holds_a_line_of_the_font_the_dialog_scales_the_page_to()
        {
            var database = new FakeProfiles();
            database.Add("reader");

            using (var page = new ProfileList(database, null))
            using (var scaled = new System.Drawing.Font(page.Font.FontFamily, 20))
            {
                page.CreateControl();
                var grid = ControlTree.FindByName<DataGridView>(page, ProfileList.ListName);
                var born = grid.Rows[0].Height;

                page.Font = scaled;
                Assert.That(grid.Rows[0].Height, Is.GreaterThan(born));
                Assert.That(grid.Rows[0].Height, Is.EqualTo(
                    grid.Rows[0].GetPreferredHeight(0, DataGridViewAutoSizeRowMode.AllCells, true)), "the row cuts its text");

                database.Add("writer");
                page.Describe();
                Assert.That(grid.Rows[1].Height, Is.EqualTo(grid.Rows[0].Height), "a row added since is as tall");
            }
        }

        /// <summary>The page's list, laid out, with a row current and scrolled to another.</summary>
        private static DataGridView ShownAt(ProfileList page, int current, int first)
        {
            page.Size = new System.Drawing.Size(PageWidth, PageHeight);
            page.CreateControl();
            page.PerformLayout();

            var grid = ControlTree.FindByName<DataGridView>(page, ProfileList.ListName);
            grid.CurrentCell = grid.Rows[current].Cells[0];
            grid.FirstDisplayedScrollingRowIndex = first;
            return grid;
        }

        [Test]
        public void A_row_that_is_not_there_is_refused_rather_than_reaching_the_database()
        {
            var database = new FakeProfiles();

            using (var page = new ProfileList(database, null))
            {
                Assert.That(page.Remove(0), Does.Contain("no such profile"));
                Assert.That(page.Remove(-1), Does.Contain("no such profile"));
                Assert.That(database.Removed, Is.Empty);
            }
        }

        [Test]
        public void A_removal_the_database_refuses_leaves_the_profile_on_the_page()
        {
            var database = new FakeProfiles();
            database.Add("ops");
            database.Refusal = "A group dialog is open.";

            using (var page = new ProfileList(database, null))
            {
                Assert.That(page.Remove(0), Does.Contain("still there"));
                Assert.That(page.Shown, Is.EqualTo(new[] { "ops" }));
            }
        }

        [Test]
        public void A_row_counts_the_rules_that_name_its_profile_and_the_clients_that_hold_it()
        {
            // Two different costs of removing it, and they do not move together: a profile with
            // rules and no clients was written ahead of the client that will hold it, and one with
            // clients and no rules grants nothing to anybody holding it.
            var profiles = new FakeProfiles();
            profiles.Add("ops");
            profiles.RuleCounts["ops"] = 3;
            profiles.ClientCounts["ops"] = 2;

            using (var list = new ProfileList(profiles, null))
            {
                var grid = ControlTree.FindByName<DataGridView>(list, ProfileList.ListName);
                var row = grid.Rows[0];

                Assert.That(row.Cells[0].Value, Is.EqualTo("ops"));
                Assert.That(row.Cells[1].Value, Is.EqualTo(3));
                Assert.That(row.Cells[2].Value, Is.EqualTo(2));
            }
        }

        [Test]
        public void A_page_with_no_database_behind_it_is_empty_and_answers_an_Add_with_the_reason()
        {
            // Rather than absent, which is the same choice the tab makes about being there at all:
            // a page that explains itself beats one that is missing without explanation.
            using (var page = new ProfileList(new NoProfiles(), null))
            {
                Assert.That(page.Shown, Is.Empty);
                Assert.That(page.Add("ops"), Does.Contain("No database"));
            }
        }

        [Test]
        public void Adding_back_a_name_rules_still_name_asks_first_and_no_adds_nothing()
        {
            // Removing a profile left its rules where they were, so adding the name again is those
            // rules granting again. The page asks, and an operator who says no has changed nothing.
            var profiles = new FakeProfiles { Waiting = "Adding ops again puts the rule naming it back in force." };
            var prompt = new FakePrompt(false);

            using (var page = new ProfileList(profiles, prompt))
            {
                Assert.That(page.Add("ops"), Does.Contain("was not added"));

                Assert.That(prompt.Asked, Is.EqualTo(1));
                Assert.That(prompt.LastQuestion, Does.StartWith(profiles.Waiting).And.EndWith("Add it anyway?"));
                Assert.That(profiles.Added, Is.Empty);
                Assert.That(page.Shown, Is.Empty);
            }
        }

        [Test]
        public void And_yes_adds_it()
        {
            var profiles = new FakeProfiles { Waiting = "Adding ops again puts the rule naming it back in force." };

            using (var page = new ProfileList(profiles, new FakePrompt(true)))
            {
                Assert.That(page.Add("ops"), Does.Contain("available to grant"));
                Assert.That(page.Shown, Is.EqualTo(new[] { "ops" }));
            }
        }

        [Test]
        public void A_page_with_nobody_to_ask_brings_nothing_back()
        {
            // No answer is not a yes. A page built without a prompt refuses rather than putting
            // rules back in force without anybody's consent.
            var profiles = new FakeProfiles { Waiting = "Adding ops again puts the rule naming it back in force." };

            using (var page = new ProfileList(profiles, null))
            {
                Assert.That(page.Add("ops"), Does.Contain("was not added"));
                Assert.That(profiles.Added, Is.Empty);
            }
        }

        [Test]
        public void A_name_nothing_waits_for_is_added_without_a_question()
        {
            var prompt = new FakePrompt(false);

            using (var page = new ProfileList(new FakeProfiles(), prompt))
            {
                Assert.That(page.Add("ops"), Does.Contain("available to grant"));
                Assert.That(prompt.Asked, Is.Zero);
            }
        }

        [Test]
        public void A_name_is_its_own_tip_marked_left_to_right()
        {
            // A name too wide for its column fell back to the grid's own tip for a cut value, which
            // carries none of the marks every other tip has, so under a right to left KeePass a
            // dash at one end of a name was drawn at the other.
            var profiles = new FakeProfiles();
            var name = new string('n', 63) + "-";
            profiles.Add(name);

            using (var page = new ProfileList(profiles, null))
            {
                var grid = ControlTree.FindByName<DataGridView>(page, ProfileList.ListName);

                Assert.That(grid.Rows[0].Cells[0].ToolTipText, Is.EqualTo(Tooltips.Wrapped(name)));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void The_answer_to_a_gesture_stays_above_the_standing_line_whatever_the_list_began_with(bool beganEmpty)
        {
            // On a database naming no profile, the standing line was made visible before the page
            // had a window, and was moved ahead of the gesture's line when the window came: every
            // later answer then docked under it. A list that began with a name kept the order the
            // page was built in.
            var profiles = new FakeProfiles();
            if (!beganEmpty)
            {
                profiles.Add("ops");
            }

            using (var form = OffScreenForm.New())
            {
                var list = new ProfileList(profiles, null) { Dock = DockStyle.Fill };
                form.Controls.Add(list);
                form.Show();
                OffScreenForm.Pump();

                if (beganEmpty)
                {
                    list.Add("ops");
                }

                list.Remove(0);
                OffScreenForm.Pump();
                list.PerformLayout();

                var said = ControlTree.FindByName<Label>(list, ProfileList.ResultLabelName);
                var empty = ControlTree.FindByName<Label>(list, "KpgProfileEmptyLabel");
                Assume.That(said.Visible && empty.Visible, Is.True, "both lines are up once the last name is gone");

                Assert.That(said.Bottom, Is.LessThanOrEqualTo(empty.Top), "the answer docked under the standing line");
            }
        }

        /// <summary>
        /// A shown window holding the page, with the two buttons a dialog has and a count of what
        /// pressed them.
        /// </summary>
        /// <remarks>
        /// KeePass's database settings dialog, which is where this page is injected, sets both:
        /// `AcceptButton` is its OK and `CancelButton` its Cancel. It overrides none of the key
        /// handling and its `KeyPreview` is off, so a plain form with those two buttons sends a key
        /// the same way that dialog does, and does it without a KeePass to open.
        /// </remarks>
        private sealed class Dialog : IDisposable
        {
            private const int KeyDown = 0x0100;
            private const int KeyUp = 0x0101;

            private readonly Form _form = OffScreenForm.New();

            private TextBox _box;

            /// <summary>The number of times the dialog's own OK was pressed.</summary>
            public int Accepted { get; private set; }

            /// <summary>The number of times its Cancel was pressed.</summary>
            public int Canceled { get; private set; }

            /// <summary>Shows the page on it, with the focus where an operator would put it.</summary>
            public ProfileList Show(IProfiles profiles)
            {
                var page = new ProfileList(profiles, null);

                var ok = new Button { Name = "TheDialogsOwnOk", Dock = DockStyle.Bottom };
                ok.Click += delegate { Accepted++; };

                var cancel = new Button { Name = "TheDialogsOwnCancel", Dock = DockStyle.Bottom };
                cancel.Click += delegate { Canceled++; };

                _form.Controls.Add(page);
                _form.Controls.Add(ok);
                _form.Controls.Add(cancel);
                _form.AcceptButton = ok;
                _form.CancelButton = cancel;
                _form.Show();
                OffScreenForm.Pump();

                _box = ControlTree.FindByName<TextBox>(page, ProfileList.NameBoxName);
                _box.Focus();
                OffScreenForm.Pump();

                return page;
            }

            /// <summary>Puts a key on the queue for the name box, and lets the loop deliver it.</summary>
            /// <remarks>
            /// Posted rather than sent, because what is measured is the part of a key's journey
            /// that happens before any window sees it: the loop offers each key to the control it
            /// is addressed to and gives the ones no control claims to the form's own buttons. A
            /// sent message reaches the window procedure with all of that skipped, which is the
            /// half that was wrong.
            /// </remarks>
            public void Press(Keys key)
            {
                TestNativeMethods.PostMessage(_box.Handle, KeyDown, (IntPtr)(int)key, IntPtr.Zero);
                TestNativeMethods.PostMessage(_box.Handle, KeyUp, (IntPtr)(int)key, IntPtr.Zero);
                OffScreenForm.Pump();
            }

            public void Dispose()
            {
                _form.Dispose();
            }
        }

        /// <summary>The profiles of a database that is a list in a field.</summary>
        private sealed class FakeProfiles : IProfiles
        {
            private readonly List<string> _names = new List<string>();

            public List<string> Added { get; } = new List<string>();

            public List<string> Removed { get; } = new List<string>();

            /// <summary>The answer to every gesture, or null when they all work.</summary>
            public string Refusal { get; set; }

            public string LastRemoval { get; set; }

            public IReadOnlyList<string> Names()
            {
                return _names;
            }

            /// <summary>
            /// The number of nodes that name each profile, by name, for the tests that show a
            /// count.
            /// </summary>
            public Dictionary<string, int> RuleCounts { get; } = new Dictionary<string, int>();

            /// <summary>
            /// The number of clients that hold each profile, by name, for the same tests.
            /// </summary>
            public Dictionary<string, int> ClientCounts { get; } = new Dictionary<string, int>();

            public IReadOnlyDictionary<string, int> Rules()
            {
                return RuleCounts;
            }

            public IReadOnlyDictionary<string, int> Clients()
            {
                return ClientCounts;
            }

            public string Add(string name)
            {
                Added.Add(name);

                if (Refusal != null)
                {
                    return Refusal;
                }

                if (!_names.Contains(name))
                {
                    _names.Add(name);
                    _names.Sort(StringComparer.Ordinal);
                }

                return null;
            }

            /// <summary>
            /// The warning about what adding any name would bring back, or null when nothing would.
            /// </summary>
            public string Waiting { get; set; }

            public string Returning(string name)
            {
                return Waiting;
            }

            public string Remove(string name)
            {
                Removed.Add(name);

                if (Refusal != null)
                {
                    return Refusal;
                }

                _names.Remove(name);
                return null;
            }

            /// <summary>The names whose Add a removal made apart overtakes.</summary>
            public List<string> OvertakenNames { get; } = new List<string>();

            public bool Overtaken(string name)
            {
                return OvertakenNames.Contains(name);
            }
        }
    }
}
