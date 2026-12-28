using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Pairing;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The invite button, which is the only way an invitation is ever created.
    /// </summary>
    /// <remarks>
    /// One thing here is different from every other button on this tab, and the wording has to
    /// carry it: inviting changes nothing in the database. There is nothing for a save to keep,
    /// because a token that was never in custom data cannot be brought back by a dialog writing a
    /// stale copy of it. The dialog's answer still decides whether the code stays good: Cancel, the
    /// close box and Escape take back a code made on the dialog that nobody has used yet, which
    /// `PendingInvitationsTests` pins, while a code spent with the dialog open stays spent.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class InvitationPanelTests
    {
        private FakeGateDatabase _database;
        private RecordingGateLog _log;
        private InvitationBook _book;

        [SetUp]
        public void SetUp()
        {
            _database = new FakeGateDatabase();
            _log = new RecordingGateLog();
            _book = new InvitationBook(TimeSpan.FromMinutes(10), null, _log);
        }

        [TearDown]
        public void TearDown()
        {
            _book.Dispose();
        }

        [Test]
        public void There_is_nothing_to_invite_anybody_to_without_an_authority()
        {
            using (var panel = NewPanel())
            {
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Is.EqualTo(InvitationText.NoAuthority));
            }
        }

        [Test]
        public void The_button_comes_alive_once_the_database_has_one()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();

                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True);
                NothingIsOut(panel);
            }
        }

        [Test]
        public void Inviting_shows_a_token_the_operator_can_copy()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                panel.InviteClient();

                var box = Box(panel, GateTab.InvitationBoxName);

                Assert.That(box.ReadOnly, Is.True, "it is to be copied, not edited");
                Assert.That(PairingToken.Decode(box.Text), Is.Not.Null,
                    "the text on screen is not a token");
                Assert.That(((CodeBox)box).Placeholder, Is.Empty, "and nothing in gray claims there is none");
            }
        }

        [Test]
        public void With_no_code_out_the_box_shows_it_rather_than_a_line_over_it()
        {
            // The operator's ruling of 2026-11-09: the line stated what the empty box beside it
            // already showed, and spent a line of a short page on it.
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();

                NothingIsOut(panel);
                Assert.That(OnScreen(panel, Label(panel, GateTab.InvitationLabelName)), Is.False,
                    "the line over the box is gone while it has nothing to count down");
            }
        }

        [Test]
        public void A_code_already_out_as_the_page_is_made_is_counted_down_over_the_box()
        {
            // The line is hidden until there is something to count down, and a dialog opened while
            // a code is out shows it before the page has a window, which is when WinForms can move
            // a control in `Controls` to wherever its early window lands: `ClientList.OnLayout`
            // has the case where it did.
            using (var first = NewPanel())
            {
                first.CreateAuthority();
                first.InviteClient();
            }

            using (var panel = NewPanel())
            {
                var line = Label(panel, GateTab.InvitationLabelName);
                var box = (CodeBox)Box(panel, GateTab.InvitationBoxName);

                Assert.That(OnScreen(panel, line), Is.True, "the code is out, so its countdown is on screen");
                Assert.That(line.Text, Does.StartWith("Expires in "));
                Assert.That(line.Parent.Controls.GetChildIndex(line), Is.Zero, "and first in its band");
                Assert.That(line.Bottom, Is.LessThanOrEqualTo(box.Parent.Top), "over the box, not under it");

                // The code is shown only on the dialog that made it, so the box is empty here too,
                // and gray text in it would deny the code the line is counting down.
                Assert.That(box.Text, Is.Empty);
                Assert.That(box.Placeholder, Is.Empty);
                Assert.That(box.AccessibleDescription, Is.Null);
            }
        }

        [Test]
        public void The_invitation_is_for_this_database_and_nothing_else()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                panel.InviteClient();

                Assert.That(_book.For(Digest()).Count, Is.EqualTo(1));
                Assert.That(_book.Outstanding().Count, Is.EqualTo(1), "and nothing for any other database");
            }
        }

        [Test]
        public void Inviting_writes_nothing_to_the_database()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                var before = _database.MarkedModifiedCount;
                var writes = _database.Records.Writes;

                panel.InviteClient();

                Assert.That(_database.MarkedModifiedCount, Is.EqualTo(before),
                    "an invitation is not a change to the file");
                Assert.That(_database.Records.Writes, Is.EqualTo(writes), "nor to the plugin's store");
            }
        }

        [Test]
        public void A_new_code_and_a_renewed_code_both_show_their_expiry()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                panel.InviteClient();

                Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Does.StartWith("Expires in "));

                // A second press replaces the first code rather than adding one, so the line reads
                // the same, and one code is still outstanding.
                panel.InviteClient();

                Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Does.StartWith("Expires in "),
                    "renewing replaces the code rather than adding one, so the line reads the same");
            }
        }

        [Test]
        public void Renewing_replaces_the_code_rather_than_adding_one()
        {
            // The button offers to renew, and the tab has to mean it: pressing it again leaves one
            // code outstanding, and the one on screen is the new one.
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();

                panel.InviteClient();
                var first = Box(panel, GateTab.InvitationBoxName).Text;

                panel.InviteClient();
                var second = Box(panel, GateTab.InvitationBoxName).Text;

                Assert.That(second, Is.Not.EqualTo(first));
                Assert.That(_book.Outstanding().Count, Is.EqualTo(1));
                Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Does.StartWith("Expires in "));
            }
        }

        [Test]
        public void The_button_offers_to_renew_a_code_only_while_there_is_one()
        {
            // The button read "Renew invite" in every state, so the first press was offered as
            // renewing a code that did not exist, as the line above it stated.
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();

                NothingIsOut(panel);
                Assert.That(Button(panel, GateTab.InviteButtonName).Text, Is.EqualTo(GateTab.InviteButtonText));

                panel.InviteClient();

                Assert.That(Button(panel, GateTab.InviteButtonName).Text, Is.EqualTo(GateTab.RenewInviteButtonText));

                _book.Burn(_book.Outstanding()[0].Id);
                panel.Describe();

                Assert.That(Button(panel, GateTab.InviteButtonName).Text, Is.EqualTo(GateTab.InviteButtonText),
                    "a code that has been spent is nothing to renew");
            }
        }

        [Test]
        public void Deleting_the_authority_leaves_nothing_to_invite_to()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                panel.InviteClient();

                panel.DeleteAuthority();

                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Is.EqualTo(InvitationText.NoAuthority));

                // **And the code goes with it.** The box used to keep showing a code, with the copy
                // button still enabled beside it, because it was cleared only for the one sentence
                // that reports nothing outstanding, and a deleted authority has a different
                // sentence. The code left on screen was exactly the string somebody would copy and
                // hand over, for an authority that no longer exists: every attempt to use it
                // resolves to nothing and is dropped without an answer.
                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Empty,
                    "a code for an authority that is gone must not stay on screen");
                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False,
                    "and must not be copyable");
            }
        }

        [Test]
        public void A_damaged_authority_cannot_be_invited_to_either()
        {
            // The same question as the one above, and it used to be answered by asking whether the
            // authority could be recreated. Recreating is exactly what damage wants, so the button
            // was alive over an authority the page was already describing as unusable.
            StoreSeeds.Damaged(_database.Store);

            using (var panel = NewPanel())
            {
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.InvitationLabelName).Text,
                    Is.EqualTo(InvitationText.NoAuthority));
            }
        }

        [Test]
        public void An_authority_that_has_not_been_applied_yet_cannot_be_invited_to()
        {
            // The tab reads its own unapplied writes, so an authority created a moment ago on this
            // very page describes itself here perfectly. The gate does not read through the pending
            // decorator: it reads the live database, and would find nothing under that digest. A
            // code minted now would look right, count down, and resolve nowhere.
            var pending = new PendingDatabase(_database, _log);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, _book))
            {
                panel.CreateAuthority();

                panel.InviteClient();

                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Empty);
                Assert.That(Label(panel, GateTab.ResultLabelName).Text,
                    Is.EqualTo(InvitationText.AuthorityWaiting));
                Assert.That(_book.Outstanding(), Is.Empty,
                    "nothing may be minted against an authority the gate cannot see");
            }
        }

        [Test]
        public void Once_the_authority_is_applied_the_invitation_names_what_the_gate_will_find()
        {
            var pending = new PendingDatabase(_database, _log);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, _book))
            {
                panel.CreateAuthority();
                pending.Apply();

                panel.InviteClient();

                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Not.Empty);
                Assert.That(_book.Outstanding(), Has.Count.EqualTo(1));
                Assert.That(_book.Outstanding()[0].DatabaseId, Is.EqualTo(Digest()),
                    "the digest an invitation carries has to be the one in the live database");
            }
        }

        [Test]
        public void There_is_nothing_to_copy_until_something_has_been_invited()
        {
            using (var panel = NewPanel())
            {
                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False);

                panel.CreateAuthority();

                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False,
                    "an authority is not an invitation");

                panel.InviteClient();

                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void Copying_puts_exactly_what_is_on_screen_on_the_clipboard()
        {
            using (var panel = NewPanel())
            {
                var clipboard = new FakeClipboard();
                panel.Clipboard = clipboard;

                panel.CreateAuthority();
                panel.InviteClient();
                panel.CopyInvitation();

                Assert.That(clipboard.Last, Is.EqualTo(Box(panel, GateTab.InvitationBoxName).Text));
                Assert.That(PairingToken.Decode(clipboard.Last), Is.Not.Null,
                    "the copied text is not a token");
            }
        }

        [Test]
        public void Copying_a_code_reports_that_it_is_on_the_clipboard()
        {
            using (var panel = NewPanel())
            {
                panel.Clipboard = new FakeClipboard();

                panel.CreateAuthority();
                panel.InviteClient();
                panel.CopyInvitation();

                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.EqualTo(InvitationText.Copied));
            }
        }

        [Test]
        public void A_code_that_runs_out_with_the_page_open_leaves_it_on_the_clock()
        {
            // H089: the line, the box and the copy button were worked out when the page was drawn
            // and at no other time, so at minute eleven the page still showed the code as good for
            // ten, with the code in the box: the gate had swept it and dropped every connection
            // presenting it. The panel's timer calls this when the line next has to change.
            var clock = DateTimeOffset.UtcNow;

            using (var book = new InvitationBook(TimeSpan.FromMinutes(10), () => clock, _log))
            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, book))
            {
                panel.CreateAuthority();
                panel.InviteClient();
                Assume.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Not.Empty);

                clock = clock.AddMinutes(11);
                panel.Tick();

                NothingIsOut(panel);
                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Empty, "the code that no longer works is gone");
                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False, "and there is nothing to copy");
                Assert.That(Button(panel, GateTab.InviteButtonName).Text, Is.EqualTo(GateTab.InviteButtonText),
                    "and nothing to renew");
            }
        }

        [Test]
        public void No_code_is_made_while_the_gate_is_not_listening()
        {
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                panel.Listening = () => false;
                panel.InviteClient();

                Assert.That(_book.Outstanding(), Is.Empty);
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.EqualTo(
                    "The gate is not listening, so no code was made. The KeePassGate (KPG) window under Tools gives the reason."));

                panel.Listening = () => true;
                panel.InviteClient();
                Assert.That(_book.Outstanding(), Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void The_page_s_own_timer_takes_a_code_that_ran_out_off_the_page()
        {
            // The single test on the real clock and the real timer, `TESTING.md`: with the timer
            // never started, every test that calls `Tick` itself still passes.
            using (var book = new InvitationBook(TimeSpan.FromSeconds(1), null, _log))
            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, book))
            {
                panel.CreateAuthority();
                panel.InviteClient();
                Assume.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Not.Empty);

                var waited = System.Diagnostics.Stopwatch.StartNew();
                while (Box(panel, GateTab.InvitationBoxName).Text.Length > 0 && waited.Elapsed < TimeSpan.FromSeconds(30))
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(20);
                }

                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Empty);
                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void Copying_a_code_that_ran_out_copies_nothing_and_reports_the_code_gone()
        {
            // The other half of H089: a press of the copy button between two ticks, which copied
            // whatever was in the box.
            var clock = DateTimeOffset.UtcNow;

            using (var book = new InvitationBook(TimeSpan.FromMinutes(10), () => clock, _log))
            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, book))
            {
                var clipboard = new FakeClipboard();
                panel.Clipboard = clipboard;

                panel.CreateAuthority();
                panel.InviteClient();

                clock = clock.AddMinutes(11);
                panel.CopyInvitation();

                Assert.That(clipboard.Copied, Is.Empty, "a code the gate drops was handed to the clipboard");
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.EqualTo(InvitationText.NotCopied));
                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Empty);
            }
        }

        [Test]
        public void Copying_nothing_touches_nothing()
        {
            using (var panel = NewPanel())
            {
                var clipboard = new FakeClipboard();
                panel.Clipboard = clipboard;

                panel.CopyInvitation();

                Assert.That(clipboard.Copied, Is.Empty, "an empty box is not something to copy");
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.Empty);
            }
        }

        [Test]
        public void A_clipboard_another_program_holds_is_reported_and_the_token_stays_on_screen()
        {
            using (var panel = NewPanel())
            {
                // The exception the clipboard throws when another program has it open, after the
                // retries inside `SetDataObject` have all failed.
                panel.Clipboard = new FakeClipboard
                {
                    Fails = () => new ExternalException("the clipboard is open in another program")
                };

                panel.CreateAuthority();
                panel.InviteClient();
                panel.CopyInvitation();

                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.EqualTo(InvitationText.ClipboardBusy));
                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Not.Empty,
                    "the operator still has to be able to copy it by hand");
                Assert.That(_log.Warnings, Is.Not.Empty);
            }
        }

        [Test]
        public void A_copied_code_asks_to_stay_out_of_clipboard_history_and_the_cloud()
        {
            // Windows keeps the last entries of clipboard history until somebody clears them by
            // hand, and the cloud clipboard sends them to a person's other machines, so a code
            // copied out of that box outlived its own ten minutes in two places nobody looks at.
            // KeePass marks everything it copies with these four names; this marks one thing with
            // them.
            //
            // The names are written out here rather than read off the code under test, because
            // they are Windows's names: a test that took them from the same constants would agree
            // with a typo. Read off the data object rather than off the clipboard, because a test
            // that took the developer's clipboard away every time it ran is a test nobody runs.
            var copied = SystemClipboard.Excluded("kpg1-invented-code");

            Assert.That(copied.GetText(), Is.EqualTo("kpg1-invented-code"));

            foreach (var format in new[]
            {
                "ExcludeClipboardContentFromMonitorProcessing",
                "Clipboard Viewer Ignore",
                "CanIncludeInClipboardHistory",
                "CanUploadToCloudClipboard"
            })
            {
                Assert.That(copied.GetDataPresent(format, false), Is.True,
                    "the copy is not marked " + format);
            }

            // Two of them are read by Windows as a four byte value, and only zero keeps the copy
            // out. A managed data object hands Windows raw bytes only for a stream and serializes
            // anything else, so what is under each has to be a stream of four zero bytes.
            foreach (var format in new[] { "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
            {
                var value = copied.GetData(format, false) as System.IO.MemoryStream;

                Assert.That(value, Is.Not.Null, format + " is not handed to Windows as raw bytes");
                Assert.That(value?.ToArray(), Is.EqualTo(new byte[4]), format + " does not read as no");
            }
        }

        [Test]
        public void The_tooltip_of_the_box_explains_the_code()
        {
            using (var panel = NewPanel())
            {
                Assert.That(panel.Tips.GetToolTip(Box(panel, GateTab.InvitationBoxName)),
                    Is.EqualTo(Tooltips.Wrapped(GateTab.InvitationBoxHelp)));
            }
        }

        [Test]
        public void The_copy_button_has_a_name_for_a_screen_reader_in_place_of_a_caption()
        {
            using (var panel = NewPanel())
            {
                var copy = Button(panel, GateTab.CopyButtonName);

                Assert.That(copy.Text, Is.Empty, "it carries an icon, not a caption");
                Assert.That(copy.AccessibleName, Is.EqualTo(GateTab.CopyButtonLabel));
            }
        }

        [Test]
        public void A_tab_assembled_without_pairing_has_the_button_and_cannot_press_it()
        {
            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log))
            {
                panel.CreateAuthority();

                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void A_code_that_is_no_longer_outstanding_stops_being_shown()
        {
            // The code has been spent or has run out, and either way the page kept on screen the
            // one string that no longer works, beside a line reporting that there is no code. It
            // was exactly the string somebody would copy and hand over.
            using (var panel = NewPanel())
            {
                panel.CreateAuthority();
                panel.InviteClient();

                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Not.Empty);

                _book.Burn(_book.Outstanding()[0].Id);
                panel.Describe();

                NothingIsOut(panel);
                Assert.That(Box(panel, GateTab.InvitationBoxName).Text, Is.Empty);
            }
        }

        [Test]
        public void Over_a_store_full_for_want_of_names_the_button_is_on_since_a_pairing_compacts_first()
        {
            // `STORE.md` §643 and §656: a pairing's write over a store full for want of the names
            // of its summary entry compacts first and is taken, so the gate answers it.
            StoreSeeds.Authority(_database.Store);
            ToTheCeiling(_database);

            using (var panel = NewPanel())
            {
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.Empty);

                panel.InviteClient();

                Assert.That(_book.Outstanding(), Has.Count.EqualTo(1), "a code handed out");
            }
        }

        [Test]
        public void Over_a_store_full_for_want_of_an_item_the_button_is_off_and_the_notice_states_why()
        {
            // `STORE.md` §643 and §656: the gate answers a pairing `frozen` over a full store that
            // a compaction gives no room, so a code handed out there could only be refused.
            StoreSeeds.Authority(_database.Store);
            ToTheCeilingOfItems(_database);

            using (var panel = NewPanel())
            {
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.EqualTo(GateTab.FullStoreNotice));

                panel.InviteClient();

                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.EqualTo(InvitationText.StoreFull));
                Assert.That(_book.Outstanding(), Is.Empty, "no code the gate would answer frozen");
            }
        }

        /// <summary>
        /// The store's summary entry replaced by a summary entry naming as many as its content
        /// holds and restating every item in force, so that the next write names a summary entry
        /// more than fits: a store with no room for its next write, frozen, `STORE.md` §643.
        /// </summary>
        private static void ToTheCeiling(FakeGateDatabase database)
        {
            Restated(database, 0);
        }

        /// <summary>
        /// The store's summary entry replaced by a summary entry restating every item in force and
        /// as many retirements of authorities no store holds as leave no item for a further item: a
        /// store frozen for want of an item, which a compaction gives no room, `STORE.md` §643.
        /// </summary>
        private static void ToTheCeilingOfItems(FakeGateDatabase database)
        {
            Restated(database, StoreFormat.MaxItems);
        }

        /// <summary>
        /// The store's summary entry replaced by a summary entry restating every item in force,
        /// naming as many as its content holds where no further item is asked for, and otherwise
        /// naming what it names and holding retirements up to this many items.
        /// </summary>
        private static void Restated(FakeGateDatabase database, int held)
        {
            using (var reading = database.Store.Read())
            {
                var key = (byte[])reading.InForce.Key.Bytes.Clone();
                var named = reading.InForce.After.ToList();
                if (held == 0)
                {
                    named.AddRange(Enumerable.Range(0, StoreFormat.MaxWritten / 33 - named.Count + 1)
                        .Select(index => index.ToString("x32", CultureInfo.InvariantCulture)));
                }

                var after = string.Join(" ", named.OrderBy(id => id, StringComparer.Ordinal));
                var height = reading.InForce.Room.Height;
                var items = reading.InForce.Restated()
                    .Select(item => StoreComposer.Item(new[] { ("kind", item.Kind) }
                        .Concat(item.Members.Select(member => (member.Key, member.Value)))
                        .OrderBy(member => member.Item1, StringComparer.Ordinal)
                        .ToArray()))
                    .ToList();
                items.AddRange(Enumerable.Range(0, Math.Max(0, held - items.Count))
                    .Select(index => StoreComposer.Item(("authority", index.ToString("x64", CultureInfo.InvariantCulture)), ("kind", "retired"))));
                foreach (var head in reading.InForce.HeadsInForce)
                {
                    database.Records.Drop(head.Hex);
                }

                database.Records.Put(StoreComposer.Record(
                    key, "head", "store", StoreComposer.Content(("after", after), ("height", height.ToString(CultureInfo.InvariantCulture))), height, items));
                Array.Clear(key, 0, key.Length);
            }

            using (var reading = database.Store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
            }
        }

        [Test]
        public void The_invitation_box_follows_the_font_the_panel_is_given()
        {
            // K087: the box's monospaced font was built once, at the size the panel had in its
            // constructor, and a font set on a control is not inherited, so the box stayed small
            // while the panel was given a larger one: which a dialog with a font of its own does
            // as the page is attached, and which the scaled fit test does to every panel.
            using (var panel = NewPanel())
            using (var larger = new System.Drawing.Font(
                panel.Font.FontFamily, panel.Font.Size * 1.5f, panel.Font.Style))
            {
                panel.Font = larger;

                var box = Box(panel, GateTab.InvitationBoxName);

                Assert.That(box.Font.SizeInPoints, Is.EqualTo(larger.SizeInPoints).Within(0.01f));
                Assert.That(
                    TextRenderer.MeasureText(new string('i', PairingToken.TextLength), box.Font).Width,
                    Is.EqualTo(TextRenderer.MeasureText(new string('W', PairingToken.TextLength), box.Font).Width),
                    "and it is still monospaced, which is why it has a font of its own");
            }
        }

        /// <summary>
        /// The panel over the fake database itself rather than the `PendingDatabase` the factory
        /// always gives it, for the reason `AuthorityPanelTests` gives: what such a test asserts
        /// about marking the database is the panel's own contract with it.
        /// </summary>
        private AuthorityPanel NewPanel()
        {
            return new AuthorityPanel(_database, new FakePrompt(true), _log, _book);
        }

        /// <summary>
        /// The clients page with no code out: the empty box shows it in gray, the line over the box
        /// has nothing to state, and the copy button has nothing to take.
        /// </summary>
        /// <remarks>
        /// The placeholder is held to being nothing the box holds, which is what keeps it out of
        /// the clipboard: the copy button copies the text, and is dead while there is none.
        /// </remarks>
        private static void NothingIsOut(AuthorityPanel panel)
        {
            var box = (CodeBox)Box(panel, GateTab.InvitationBoxName);

            Assert.That(box.Text, Is.Empty, "the placeholder is never the box's text");
            Assert.That(box.Placeholder, Is.EqualTo(InvitationText.None));
            Assert.That(box.AccessibleDescription, Is.EqualTo(InvitationText.None), "and a screen reader is given it");
            Assert.That(box.AccessibilityObject.Help, Is.EqualTo(InvitationText.None), "as the help text UI automation reads too");
            Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Is.Empty);
            Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False, "and there is nothing to copy");
        }

        /// <summary>
        /// Whether a control is one an operator would see, rather than one that has merely been
        /// told to show itself.
        /// </summary>
        /// <remarks>
        /// `Control.Visible` answers for the whole chain above it, and the chain here is a page of
        /// a `TabControl` that no window has ever drawn: every page is behind every other one, so
        /// a label on any of them answers no whatever it was told. The page is brought to the
        /// front over a real handle for the reason `GateTabFitsTests` gives, which is that a
        /// `TabControl` without one never brings a page forward at all.
        /// </remarks>
        private static bool OnScreen(AuthorityPanel panel, Control control)
        {
            panel.CreateControl();

            var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
            Assert.That(tabs, Is.Not.Null, "the tab has no pages to bring forward");

            var page = ControlTree.FindByName<TabPage>(panel, GateTab.ClientsPageName);
            Assert.That(page, Is.Not.Null, "the clients page is not where this expects it");

            tabs.SelectedTab = page;
            panel.PerformLayout();

            return control.Visible;
        }

        private string Digest()
        {
            using (var reading = new AuthorityService(_database.Store, null).Read())
            {
                return reading.IsPresent ? reading.Material.AuthorityDigest : null;
            }
        }

        private static Label Label(Control panel, string name)
        {
            var label = ControlTree.FindByName<Label>(panel, name);
            Assert.That(label, Is.Not.Null, "no label called " + name);
            return label;
        }

        private static Button Button(Control panel, string name)
        {
            var button = ControlTree.FindByName<Button>(panel, name);
            Assert.That(button, Is.Not.Null, "no button called " + name);
            return button;
        }

        private static TextBox Box(Control panel, string name)
        {
            var box = ControlTree.FindByName<TextBox>(panel, name);
            Assert.That(box, Is.Not.Null, "no box called " + name);
            return box;
        }
    }

    /// <summary>The wording, on its own, where it can be read.</summary>
    [TestFixture]
    public sealed class InvitationTextTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 8, 15, 9, 0, 0, TimeSpan.Zero);

        [Test]
        public void Nothing_outstanding_leaves_the_line_to_the_box()
        {
            Assert.That(InvitationText.For(Array.Empty<Invitation>(), Now), Is.Empty);
            Assert.That(InvitationText.For(null, Now), Is.Empty);
        }

        [Test]
        public void The_three_things_about_a_code_that_surprise_people_are_the_box_s_tooltip()
        {
            // All three used to be a line of their own under the code, and then a second line of
            // the countdown. They read the same on every visit, so they are where somebody looking
            // at the code finds them, and the countdown keeps what changes.
            Assert.That(GateTab.InvitationBoxHelp, Does.Contain("memory only"),
                "a code does not travel with the file and does not survive KeePass closing");
            Assert.That(GateTab.InvitationBoxHelp, Does.Contain("first client to use it spends it"),
                "the first client to use one is the only client that can");
            Assert.That(GateTab.InvitationBoxHelp, Does.Contain(GateTab.RenewInviteButtonText + " replaces it"),
                "renewing replaces the code rather than adding one");
        }

        [Test]
        public void An_outstanding_code_shows_the_minutes_left_and_its_name()
        {
            using (var invitation = At(Now.AddMinutes(7)))
            {
                Assert.That(
                    InvitationText.For(new[] { invitation }, Now),
                    Is.EqualTo("Expires in 7 min; the approval dialog shows abcdef01"));
            }
        }

        [Test]
        public void A_single_minute_reads_as_one()
        {
            using (var invitation = At(Now.AddSeconds(30)))
            {
                Assert.That(InvitationText.For(new[] { invitation }, Now), Does.StartWith("Expires in 1 min;"));
            }
        }

        [Test]
        public void The_countdown_and_the_name_are_both_the_soonest_invitation_s()
        {
            // The book holds one code per database, and this reads whatever list it is handed, so
            // the soonest is taken rather than the first. The identifier comes off that same one,
            // because a countdown about one invitation and a name about another would be worse
            // than either on its own.
            using (var soon = At(Now.AddMinutes(2), "sooner01"))
            using (var later = At(Now.AddMinutes(9), "later001"))
            {
                Assert.That(
                    InvitationText.For(new[] { later, soon }, Now),
                    Is.EqualTo("Expires in 2 min; the approval dialog shows sooner01"));
            }
        }

        [Test]
        public void A_code_a_second_past_its_expiry_reads_as_just_run_out()
        {
            using (var invitation = At(Now.AddSeconds(-1)))
            {
                Assert.That(InvitationText.For(new[] { invitation }, Now), Does.Contain("just run out"));
            }
        }

        private static Invitation At(DateTimeOffset expires, string id = "abcdef01")
        {
            return new Invitation(id, "database", PairingToken.New(), PairingClock.For(() => Now), expires - Now);
        }
    }
}
