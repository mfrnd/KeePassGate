using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Tests.Fakes;
using KeePassGate.Pairing;
using KeePassGate.Acl;
using KeePassGate.Store;
using KeePassGate.Ui;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The tab as an operator uses it: three buttons, one of which is destructive and two of which
    /// revoke everything.
    /// </summary>
    /// <remarks>
    /// Driven through the methods the buttons call rather than through the buttons. `PerformClick`
    /// does nothing on a control that cannot be selected, silently, and a button on a tab page that
    /// no window has ever drawn cannot be. A test that pressed one would pass while proving
    /// nothing, which is why what a button does is public on this panel. The end to end tier
    /// presses the real buttons on a real KeePass, which is where the wiring is worth checking.
    ///
    /// **Most of these build the panel over a database of its own**, which production never does:
    /// the factory always hands it a `PendingDatabase`, whose `MarkModified` does nothing and whose
    /// buffer holds a press only where its plan takes it. So a test here asserting that the
    /// database was marked modified pins the panel's own contract with `IGateDatabase`, and the
    /// shipped path, the buffer and its replay at OK, is pinned in
    /// `PendingChangesTests` and `GateWiringTests`, and here by the tests that build a
    /// `PendingDatabase` of their own.
    /// </remarks>
    [TestFixture]
    [Category(Batches.Second)]
    [Apartment(ApartmentState.STA)]
    public sealed class AuthorityPanelTests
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
        public void Every_control_on_its_pages_carries_a_name()
        {
            using (var panel = NewPanel(true))
            {
                Assert.That(Unnamed.On(panel), Is.Empty);
            }
        }

        [Test]
        public void The_tab_opens_stating_no_authority_yet_and_offers_only_Create()
        {
            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.AbsentHeadline));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.False);
            }
        }

        [TestCase("split")]
        [TestCase("outdated")]
        [TestCase("stopped")]
        public void Under_a_store_that_holds_the_gate_back_Start_store_again_takes_Create_s_place(string word)
        {
            // `STORE.md` §632: wherever a key is found and judged and Create has nothing to do.
            _database = HeldBack.Database(word);
            using (var panel = NewPanel(true))
            {
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.True);
                Assert.That(Button(panel, GateTab.StartAgainButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.StartAgainButtonName).Text, Is.EqualTo("Start store again"));
                Assert.That(Shown(panel, Button(panel, GateTab.CreateButtonName)), Is.False, "in Create's place");
            }
        }

        [Test]
        public void With_no_store_key_Create_is_offered_and_no_Start_store_again()
        {
            using (var panel = NewPanel(true))
            {
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.False, "Create starts a store where no key is found");
                Assert.That(Shown(panel, Button(panel, GateTab.CreateButtonName)), Is.True);
            }
        }

        [Test]
        public void Over_a_whole_store_Start_store_again_asks_first_and_No_writes_nothing()
        {
            StoreSeeds.Authority(_database.Store);
            var prompt = new FakePrompt(false);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, prompt, _log, new InvitationBook(_log), null))
            {
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.True, "offered on a whole store");
                Assert.That(Shown(panel, Button(panel, GateTab.CreateButtonName)), Is.False);

                panel.StartStoreAgain();

                Assert.That(prompt.Asked, Is.EqualTo(1));
                Assert.That(prompt.LastQuestion, Does.StartWith("Starting the store again makes a new store under a new key"));
                Assert.That(prompt.LastQuestion, Does.Contain("Every client has to be paired again."));
                Assert.That(prompt.LastQuestion, Does.EndWith("Start it again?"));
                Assert.That(prompt.LastQuestion, Does.Contain("Choose store on the Store page can keep an earlier store again, unless that store is stopped, outdated or full.").And.Not.Contain("for good"));
                Assert.That(prompt.LastQuestion, Does.Not.Contain("store keys stand"), "a single key stands");
                Assert.That(pending.Waiting, Is.False, "No holds nothing");
            }
        }

        [TestCase("stopped")]
        [TestCase("damaged")]
        public void A_question_over_a_store_that_admits_no_client_makes_no_claim_that_nothing_is_lost(string word)
        {
            // Neither admits a client whatever admissions it holds, and a count of none was put as
            // "No client has been admitted yet, so nothing else is lost."
            if (word == "stopped")
            {
                _database = HeldBack.Database(word);
            }
            else
            {
                StoreSeeds.Damaged(_database.Store);
            }

            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.StartStoreAgain();
                Assert.That(prompt.Asked, Is.EqualTo(1));
                Assert.That(prompt.LastQuestion, Does.Contain("Every client has to be paired again.").And.Not.Contain("nothing else"));
            }
        }

        [Test]
        public void The_press_holds_the_start_for_OK_and_the_pages_read_the_new_store_with_no_code_handed_out()
        {
            StoreSeeds.Authority(_database.Store);
            string earlier;
            using (var reading = _database.Store.Read())
            {
                earlier = reading.InForce.Key.Name;
            }

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                StoreSeeds.Name(pending.Store, "early");
                panel.StartStoreAgain();

                Assert.That(pending.Waiting, Is.True, "the start held");
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.PresentHeadline), "the page reads the new store");
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.True);
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.False, "no second start while a start waits");
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False, "no code while the start waits");
                using (var live = _database.Store.Read())
                {
                    Assert.That(live.InForce.Key.Name, Is.EqualTo(earlier), "nothing lands before OK");
                }
            }

            pending.Apply();
            using (var after = _database.Store.Read())
            {
                Assert.That(after.State, Is.EqualTo(StoreState.Whole), after.Reason);
                Assert.That(after.InForce.Key.Name, Is.Not.EqualTo(earlier), "OK writes the start");
                Assert.That(KeePassGate.Acl.ProfileNames.Of(after).Names, Is.Empty, "the name pressed under the earlier key is left out");
            }

            Assert.That(_log.Entries.Select(entry => entry.Message), Has.Some.Contains("the store was started again under the key"));
        }

        [TestCase("split")]
        [TestCase("outdated")]
        [TestCase("stopped")]
        public void Under_a_store_that_holds_the_gate_back_the_page_states_its_word_and_every_command_is_off(string word)
        {
            _database = HeldBack.Database(word);
            Assume.That(_database.Store.Read().State.ToString(), Is.EqualTo(word).IgnoreCase);

            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.HeldBackHeadline(word)));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Contain("Nothing is served for this database."));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void Over_a_stopped_store_Seal_store_again_takes_Recreate_s_place_and_its_press_holds_the_seal_for_OK()
        {
            // `STORE.md` §625: the press opens the seal's dialog, and Seal again there holds the
            // seal in the dialog's buffer; the pages read the store as the seal leaves it, the
            // invitation is off while it waits, and OK writes it.
            _database = HeldBack.Database(StoreWords.Stopped);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                Assert.That(Shown(panel, Button(panel, GateTab.SealButtonName)), Is.True);
                Assert.That(Shown(panel, Button(panel, GateTab.RecreateButtonName)), Is.False, "in Recreate's place");
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.EndWith(AuthorityDescription.SealLine));

                SealSummary shown = null;
                panel.AskToSeal = summary =>
                {
                    shown = summary;
                    return false;
                };
                panel.SealAgain();
                Assert.That(shown.Reason, Is.EqualTo("The store is stopped: it has no valid summary entry."));
                Assert.That(shown.Rows, Is.Empty, "a summary entry dropped with no record shows no loss");
                Assert.That(
                    shown.Kept,
                    Is.EqualTo("Kept: 1 authority."),
                    "the authorities the seal keeps, counted over the store its write leaves");
                Assert.That(pending.Waiting, Is.False, "Cancel on the dialog holds nothing");

                panel.AskToSeal = summary => true;
                panel.SealAgain();

                Assert.That(pending.Waiting, Is.True, "Seal again holds the seal");
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.PresentHeadline), "the page reads the sealed store");
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Shown(panel, Button(panel, GateTab.SealButtonName)), Is.False);
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False, "no code while the seal waits");
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.EqualTo(GateTab.PendingSealNotice), "the notice names the seal");
                Assert.That(_database.Store.Read().State, Is.EqualTo(StoreState.Stopped), "nothing lands before OK");
            }

            pending.Apply();
            Assert.That(_database.Store.Read().State, Is.EqualTo(StoreState.Whole), "OK writes the seal");
        }

        [Test]
        public void The_seal_s_dialog_names_a_lost_rule_s_node_in_the_recycle_bin_by_its_title()
        {
            // The rules of a node in the bin are in force for nobody, so no count walks it, and
            // the database still holds it: a rule the store lost there is named by its title.
            var binned = new string('b', 32);
            _database.Nodes = new TestRuledNodes().Binned(new TestRuledNode(binned, "Old banking"));
            StoreSeeds.Authority(_database.Store);
            TestRuledNodes.Rule(_database.Records, binned, "ops", "row:R");
            TestRuledNodes.Lost(_database.Records, binned, "ops");
            _database.Records.Drop(_database.Store.Read().InForce.Heads.Single().Hex);
            Assume.That(_database.Store.Read().State, Is.EqualTo(StoreState.Stopped));

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                IReadOnlyList<SealRow> rows = null;
                panel.AskToSeal = summary =>
                {
                    rows = summary.Rows;
                    return false;
                };
                panel.SealAgain();

                Assert.That(rows, Is.Not.Null, "the dialog opened");
                Assert.That(rows.Single(row => row.Entry == "Rule for \"ops\"").BelongsTo, Is.EqualTo("Old banking"));
            }
        }

        [Test]
        public void Under_a_held_seal_of_a_store_with_no_authority_the_notice_names_the_seal_and_no_deletion()
        {
            // A Delete, and then the summary entry gone: the retirement holds the key, and the
            // seal is held over a store with no authority.
            StoreSeeds.Authority(_database.Store);
            Assume.That(new AuthorityService(_database.Store, null).Delete().Succeeded, Is.True);
            _database.Records.Drop(_database.Store.Read().InForce.Heads.Single().Hex);
            Assume.That(_database.Store.Read().State, Is.EqualTo(StoreState.Stopped));

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.AskToSeal = summary => true;
                panel.SealAgain();

                Assert.That(pending.Waiting, Is.True);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.EqualTo(GateTab.PendingSealNoAuthorityNotice));
                Assert.That(GateTab.PendingSealNoAuthorityNotice, Does.Not.Contain("pair"), "nothing to pair with once OK lands it");
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.Not.EqualTo(GateTab.PendingDeleteNotice));
            }
        }

        [Test]
        public void Over_a_stopped_store_the_seal_would_leave_without_the_store_key_no_seal_is_offered()
        {
            // The retirement holding the key damaged, and the authority it retired the only other
            // entry holding it, which the seal's write deletes, `STORE.md` §625.
            var store = _database.Records;
            store.Put(StoreRecords.Authority(StoreRecords.One, 'a'));
            var retired = StoreComposer.Record(
                StoreRecords.One, "retired", "authority:" + StoreRecords.Hex('a'),
                StoreComposer.Content(("authority", StoreRecords.Hex('a')), ("storeKey", StoreComposer.HexOf(StoreRecords.One))));
            store.Put(retired.Identifier, StoreVersions.With(retired.Strings, StoreComposer.Data, "{\"edited\":\"\"}"));
            store.Put(StoreRecords.Head(StoreRecords.One, 1, string.Empty, StoreComposer.Item(("authority", StoreRecords.Hex('a')), ("kind", "retired"))));
            Assume.That(store.Read().State, Is.EqualTo(StoreState.Stopped));

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(Shown(panel, Button(panel, GateTab.SealButtonName)), Is.False);
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Contain(AuthorityDescription.UnsealableStart + "the write would leave no entry holding the store key"));

                // A press that reaches it all the same, as a merge between the redraw and the
                // press can make it: refused before the dialog opens, with nothing held.
                var asked = 0;
                panel.AskToSeal = summary =>
                {
                    asked++;
                    return true;
                };
                panel.SealAgain();

                Assert.That(asked, Is.Zero, "no dialog over a seal OK could not write");
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Does.Contain("cannot be sealed again, since the write would leave no entry holding the store key"));
                Assert.That(pending.Waiting, Is.False);
            }
        }

        [Test]
        public void The_page_states_why_and_disables_Create_Recreate_and_Delete_when_nothing_can_be_written()
        {
            // As where the dialogs that would take a write back are not watched: the log at load
            // names it, and the tab took presses that every OK then dropped.
            StoreSeeds.Authority(_database.Store);
            _database.Records.Unwritable = "the dialogs that would take a write back could not be watched";

            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.UnwritableHeadline));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Contain("could not be watched"));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void The_clients_page_offers_no_X_when_nothing_can_be_written()
        {
            // The clients page follows the first page: no command on the store where nothing is
            // written into it in the session, `STORE.md` §636.
            Admit("agent-fictitious", DateTimeOffset.UtcNow);
            _database.Records.Unwritable = "the dialogs that would take a write back could not be watched";

            using (var panel = NewPanel(true))
            {
                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assert.That(list.Rows.Single().Revocable, Is.False);

                _database.Records.Unwritable = null;
                panel.Describe();

                Assert.That(list.Rows.Single().Revocable, Is.True, "read again at each description");
            }
        }

        [Test]
        public void The_profiles_page_offers_no_Add_and_no_X_when_nothing_can_be_written()
        {
            // The profiles page follows the clients page, `STORE.md` §636.
            StoreSeeds.Authority(_database.Store);
            _database.Records.Unwritable = "the dialogs that would take a write back could not be watched";

            using (var panel = NewPanel(true))
            {
                var page = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                Assert.That(page.Writable, Is.False);

                _database.Records.Unwritable = null;
                panel.Describe();

                Assert.That(page.Writable, Is.True, "read again at each description");
            }
        }

        [Test]
        public void A_redraw_reads_the_store_once()
        {
            // The profiles the clients page marks its rows against come from the redraw's own
            // reading, on KeePass's thread at every button and every record landing.
            StoreSeeds.Authority(_database.Store);
            Admit("agent-fictitious", DateTimeOffset.UtcNow);

            using (var panel = NewPanel(true))
            {
                var reads = _database.Records.Reads;

                panel.Describe();

                Assert.That(_database.Records.Reads - reads, Is.EqualTo(1));
            }
        }

        [TestCase("split")]
        [TestCase("outdated")]
        public void Under_a_store_that_cannot_be_judged_the_profiles_page_offers_no_Add_and_no_X(string word)
        {
            // As the clients page, which lists nobody there and so offers no command: an Add
            // pressed there was refused for a database with no authority yet, which is false of
            // a database whose store stands under several keys.
            _database = HeldBack.Database(word);
            Assume.That(_database.Store.Read().State.ToString(), Is.EqualTo(word).IgnoreCase);

            using (var panel = NewPanel(true))
            {
                Assert.That(ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName).Writable, Is.False);
            }
        }

        [Test]
        public void With_no_store_key_the_profiles_page_offers_Add_and_states_what_is_missing()
        {
            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, null, new DatabaseProfiles(_database, _log)))
            {
                var page = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                Assert.That(page.Writable, Is.True);
                Assert.That(page.Add("ops"), Is.EqualTo(DatabaseProfiles.NoAuthorityRefusal));
            }
        }

        [Test]
        public void A_store_past_its_share_adds_the_line_of_how_full_it_is_and_leaves_the_commands_as_they_are()
        {
            _database = HeldBack.Database(HeldBack.Half);
            Assume.That(_database.Store.Read().Room.PastShare, Is.True);

            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.PresentHeadline));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Contain("The store is 50% full in items; compacting leaves it past 50%. A full store takes no write that needs room."));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void A_page_a_waiting_change_of_the_authority_emptied_names_OK()
        {
            StoreSeeds.Authority(_database.Store);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                var assignments = ControlTree.FindByName<AssignmentList>(panel, AssignmentList.ControlName);
                Assert.That(Label(clients, ClientList.ResultLabelName).Text, Is.EqualTo(ClientList.NobodyText));
                Assert.That(assignments.Stated, Is.EqualTo(AssignmentList.EmptyText));

                panel.RecreateAuthority();

                Assume.That(pending.Waiting, Is.True);
                Assert.That(Label(clients, ClientList.ResultLabelName).Text, Is.EqualTo(ClientList.EmptiedText));
                Assert.That(assignments.Stated, Is.EqualTo(AssignmentList.EmptiedText));
            }
        }

        [Test]
        public void Recreate_is_offered_where_its_write_alone_would_leave_the_store_full_since_that_write_compacts_first()
        {
            // Room for a single write more, past the line, and an authority that does not read:
            // Recreate is the answer to that authority, and its write compacts first, `STORE.md`
            // §643, which leaves the store with room. Start store again stays in Create's place.
            StoreRecords.NearlyFull(_database.Records, 1);

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                Assume.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.True);
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.True);
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain("is off"));
            }
        }

        [Test]
        public void Recreate_is_withheld_with_Start_store_again_named_where_a_compaction_leaves_no_item_more()
        {
            // An item left, which the Recreate's retirement takes: a compaction takes names and no
            // item, so the line names the start, and the Store page offers no compaction.
            StoreRecords.NearlyFullOfItems(_database.Records, 1);

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                Assume.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Contain(
                    "Recreate authority is off: the store would be left full, and no client pairs then. "
                    + "Start store again is the way out."));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain(GateTab.CompactButtonText));
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void Create_after_a_Delete_is_offered_where_the_store_is_past_its_line_since_their_write_compacts_first()
        {
            // Room for two writes more, past the line: the Delete and the Create after it are a
            // single write at OK, which compacts first, `STORE.md` §643, so the Create is offered.
            StoreRecords.NearlyFull(_database.Records, 2);

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                panel.DeleteAuthority();

                Assume.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.RetiredHeadline));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.True);
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain("is off"));
            }
        }

        [Test]
        public void Beside_several_authorities_a_Recreate_that_would_leave_the_store_full_names_no_start()
        {
            // The chooser takes the place a start has, so the page offers no start, and the line
            // names none where a compaction leaves no item more either.
            StoreRecords.NearlyFullOfItems(_database.Records, 2);
            _database.Records.Put(StoreRecords.Authority(StoreRecords.One, 'b'));

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                Assume.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.UndecidedHeadline));
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.False);
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.False);
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Contain(
                    "Recreate authority is off: the store would be left full, and no client pairs then. "
                    + "Nothing on this page makes room."));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain(GateTab.StartAgainButtonText));
            }
        }

        [Test]
        public void A_Delete_that_would_take_the_last_of_the_room_compacts_first_and_leaves_the_store_with_room()
        {
            // Room for a single write more, past the line: the Delete's write at OK compacts first,
            // `STORE.md` §643, so the store as OK would leave it names nothing replaced and has
            // room. It is whole, so there is no stop for a seal to lift.
            StoreRecords.NearlyFull(_database.Records, 1);

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                panel.DeleteAuthority();

                using (var reading = pending.Store.Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                    Assert.That(reading.Room.Named, Is.EqualTo(1), "the compaction the write makes first");
                }

                Assert.That(Shown(panel, Button(panel, GateTab.SealButtonName)), Is.False, "a whole store is not stopped");
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain(AuthorityDescription.FullStart));
            }
        }

        [Test]
        public void Over_a_store_full_for_want_of_names_every_press_is_offered_and_held_since_its_write_compacts_first()
        {
            // `STORE.md` §643: a frozen store is served, so the page is drawn as over a store with
            // room, and every write of the plugin's own over a store past its line compacts first:
            // Recreate is on, and Delete and a revocation are held, since the compaction gives
            // their write room.
            StoreRecords.NearlyFull(_database.Records, 0);
            var prompt = new FakePrompt(true);

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), prompt, _log))
            {
                Assume.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain("is off"));
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.True);
                Assert.That(Shown(panel, Button(panel, GateTab.SealButtonName)), Is.False);

                Assert.That(panel.Revoke(new string('c', 64)), Is.Null, "the revocation held");
                panel.DeleteAuthority();

                Assert.That(prompt.Asked, Is.EqualTo(1), "the question asked, as over a store with room");
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Does.Not.Contain("could not be deleted"));
            }
        }

        [Test]
        public void Over_a_store_full_for_want_of_an_item_the_page_names_Start_store_again()
        {
            // A compaction moves no item here, so it gives that store no room: beside a single
            // authority the page offers the start, and the line names it.
            StoreRecords.NearlyFullOfItems(_database.Records, 0);

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), new FakePrompt(true), _log))
            {
                Assume.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.EndWith(
                    "The store is full, and takes no write that needs room. Start store again is the way out."));
                Assert.That(Shown(panel, Button(panel, GateTab.StartAgainButtonName)), Is.True);
                Assert.That(Button(panel, GateTab.CompactButtonName).Enabled, Is.False);
                Assert.That(panel.Revoke(new string('c', 64)), Is.EqualTo(
                    "the store is full. Start store again, on the Certificate Authority page, is the way out."),
                    "the refusal names the press the page offers, with its page");
            }
        }

        [Test]
        public void Over_a_store_full_for_want_of_an_item_a_Delete_is_refused_before_its_question()
        {
            StoreRecords.NearlyFullOfItems(_database.Records, 0);
            var prompt = new FakePrompt(true);

            using (var panel = new AuthorityPanel(new PendingDatabase(_database, _log), prompt, _log))
            {
                panel.DeleteAuthority();

                Assert.That(prompt.Asked, Is.Zero);
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Does.StartWith("The authority could not be deleted: "));
            }
        }

        [Test]
        public void After_a_compaction_held_over_a_frozen_store_a_Delete_is_asked_and_held()
        {
            // `STORE.md` §643: the compaction held leaves room for the Delete, so the Delete is
            // judged over the store as OK would leave it, asked, and held after the compaction.
            StoreRecords.NearlyFull(_database.Records, 0);
            var prompt = new FakePrompt(true);
            var pending = new PendingDatabase(_database, _log);

            using (var panel = new AuthorityPanel(pending, prompt, _log))
            {
                Assume.That(new AuthorityService(pending.Store, _log).Compact().Succeeded, Is.True);
                panel.DeleteAuthority();

                Assert.That(prompt.Asked, Is.EqualTo(1));
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.RetiredHeadline));
            }
        }

        [Test]
        public void The_tab_has_a_page_for_each_of_its_four_subjects_and_the_assignments_after_the_clients()
        {
            // The four subjects are what this database can issue, the names a rule can grant to,
            // who holds what was issued, and the store that keeps the records of all three. They
            // are asked about on different occasions, so each has a page, and the pairs of clients
            // and profiles are read together on a fifth, after the clients.
            using (var panel = NewPanel(true))
            {
                var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);

                Assert.That(tabs, Is.Not.Null);
                Assert.That(tabs.TabPages.Count, Is.EqualTo(5));
                Assert.That(tabs.TabPages[0].Text, Is.EqualTo(GateTab.AuthorityPageText));
                Assert.That(tabs.TabPages[1].Text, Is.EqualTo(GateTab.ProfilesPageText));
                Assert.That(tabs.TabPages[2].Text, Is.EqualTo(GateTab.ClientsPageText));
                Assert.That(tabs.TabPages[3].Text, Is.EqualTo("Assignments"));
                Assert.That(tabs.TabPages[3].Name, Is.EqualTo(GateTab.AssignmentsPageName));
                Assert.That(tabs.TabPages[4].Text, Is.EqualTo("Store"));
                Assert.That(tabs.TabPages[4].Name, Is.EqualTo(GateTab.StorePageName));
            }
        }

        [Test]
        public void The_notice_names_OK_and_saving_the_database_on_one_line()
        {
            // The notice used to be the opposite sentence. The tab wrote at once, and a tab that
            // has already acted, inside a dialog offering OK and Cancel, is a tab lying about the
            // buttons around it.
            using (var panel = NewPanel(true))
            {
                var notice = Label(panel, GateTab.NoticeLabelName).Text;

                Assert.That(notice, Is.EqualTo(AuthorityPanel.ImmediateNotice));
                Assert.That(notice, Does.Contain("OK"),
                    "the notice states that OK commits the changes");
                Assert.That(notice, Does.Contain("save the database"),
                    "and that the file is not written until the database is saved");

                // One line, because the tab does not scroll and this sits under both pages, where
                // every line it takes is a line neither page has. `GateTabFitsTests` measures it.
                Assert.That(notice.Length, Is.LessThanOrEqualTo(60),
                    "the standing notice has to fit on one line of the tab");
            }
        }

        [Test]
        public void Creating_writes_an_authority_shown_by_the_headline_alone()
        {
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                using (var reading = new AuthorityService(_database.Store, null).Read())
                {
                    Assert.That(reading.Presence, Is.EqualTo(AuthorityPresence.Present));
                }

                // The table shows that it happened. A sentence repeating it was a line of height
                // spent naming something already on screen.
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.PresentHeadline));
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.Empty);
                Assert.That(Label(panel, GateTab.ResultLabelName).Visible, Is.False);
            }
        }

        [Test]
        public void Creating_tells_the_host_there_is_something_to_save()
        {
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                Assert.That(_database.MarkedModifiedCount, Is.EqualTo(1));

                // The standing notice tells the operator to press OK and then save, once, rather
                // than every answer repeating it.
                Assert.That(Label(panel, GateTab.NoticeLabelName).Text, Does.Contain("save the database"));
            }
        }

        [Test]
        public void Creating_swaps_the_buttons_over()
        {
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void Recreating_asks_first_and_does_nothing_when_the_answer_is_no()
        {
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();
                var digest = Digest();

                panel.RecreateAuthority();

                Assert.That(prompt.Asked, Is.EqualTo(1));
                Assert.That(Digest(), Is.EqualTo(digest), "A refused confirmation must change nothing.");
            }
        }

        [Test]
        public void Recreating_replaces_the_authority_when_the_answer_is_yes()
        {
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();
                var digest = Digest();

                panel.RecreateAuthority();

                // The fingerprint on the table is different, which is the cue, and what recreating
                // cost was in the question the operator answered before pressing anything.
                Assert.That(Digest(), Is.Not.EqualTo(digest));
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.Empty);
            }
        }

        [Test]
        public void The_question_before_recreating_states_what_it_costs()
        {
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();
                var store = new Admissions(_database);
                using (var first = IssueOwnClient("agent-one"))
                using (var second = IssueOwnClient("agent-two"))
                {
                    store.Write(AdmissionRecord.For(first, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                    store.Write(AdmissionRecord.For(second, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                }

                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Contain("revokes every client"));
                Assert.That(prompt.LastQuestion, Does.Contain("2 clients are admitted"));
            }
        }

        [Test]
        public void Recreating_between_undecided_authorities_costs_the_clients_of_each()
        {
            // Nothing is served while several authorities wait to be chosen between, but choosing
            // would keep the clients of the authority kept, and recreating keeps none.
            var candidates = Undecided();
            var prompt = new FakePrompt(false);
            var store = new Admissions(_database);
            foreach (var candidate in candidates)
            {
                var key = StoreSeeds.KeyOf(_database.Store, candidate);
                using (var client = new AuthorityIssuer().IssueClient(key, "agent-" + candidate.Substring(0, 4), new[] { "ops" }).Read())
                {
                    store.Write(AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "ops" }, candidate));
                }
            }

            using (var panel = NewPanel(prompt))
            {
                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Contain("2 clients are admitted"));
            }
        }

        [Test]
        public void Recreating_between_undecided_authorities_costs_no_renewal_that_would_not_count_were_its_issuer_kept()
        {
            // A renewal from a certificate nothing admits admits nobody whichever authority is
            // kept, `STORE.md` §648, so recreating takes nobody's admission away with it.
            var candidates = Undecided();
            var prompt = new FakePrompt(false);
            var store = new Admissions(_database);
            var key = StoreSeeds.KeyOf(_database.Store, candidates[0]);
            using (var client = new AuthorityIssuer().IssueClient(key, "agent-counted", new[] { "ops" }).Read())
            using (var renewed = new AuthorityIssuer().IssueClient(key, "agent-renewed", new[] { "ops" }).Read())
            {
                store.Write(AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "ops" }, candidates[0]));
                store.Write(AdmissionRecord.For(
                    renewed, DateTimeOffset.UtcNow, new[] { "ops" }, candidates[0], new string('e', 64), new string('e', 64)));
            }

            using (var panel = NewPanel(prompt))
            {
                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Contain("One client is admitted"));
            }
        }

        [Test]
        public void A_renewal_that_does_not_count_and_a_certificate_listed_twice_cost_nothing_to_recreate()
        {
            // Counted as the clients page judges its rows: neither admits anybody, `STORE.md` §615
            // and §648, so recreating takes nobody's admission away with them.
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();
                var store = new Admissions(_database);
                using (var counted = IssueOwnClient("agent-counted"))
                using (var renewed = IssueOwnClient("agent-renewed"))
                using (var twice = IssueOwnClient("agent-twice"))
                {
                    store.Write(AdmissionRecord.For(counted, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                    store.Write(AdmissionRecord.For(
                        renewed, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id, new string('e', 64), new string('e', 64)));
                    store.Write(AdmissionRecord.For(twice, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                    store.Write(AdmissionRecord.For(
                        twice, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id, new string('d', 64), null));
                }

                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Contain("One client is admitted"));
            }
        }

        [Test]
        public void A_record_the_gate_refuses_costs_nothing_to_recreate()
        {
            // Counted as the clients page judges its rows: a record of another authority, a record
            // not for a client to present and a record that will not read admit nobody, so
            // recreating takes nobody's admission away. All three were counted as clients that
            // would pair again.
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            using (var elsewhere = TestAuthority.New())
            using (var foreign = elsewhere.IssueClient("agent-elsewhere", "ops"))
            {
                panel.CreateAuthority();
                var store = new Admissions(_database);
                store.Write(AdmissionRecord.For(foreign, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                using (var host = new AuthorityIssuer().IssueHost(OwnAuthority()).Read())
                {
                    store.Write(AdmissionRecord.For(host, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                }

                StoreSeeds.Client(_database.Store, StoreRecords.Unread('a'));
                Assume.That(panel.AdmittedClients().Records, Has.Count.EqualTo(2));

                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Not.Contain("admitted"));
            }
        }

        [Test]
        public void A_client_that_renewed_is_one_client_in_what_recreating_costs()
        {
            // Two records with one client key until it gives the older certificate up, and it was
            // two clients that would have to pair again.
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();
                using (var older = IssueOwnClient("agent-renewing"))
                using (var renewed = IssueOwnClient("agent-renewing"))
                {
                    var paired = StoreSeeds.Admit(_database.Store, older, DateTimeOffset.UtcNow.AddDays(-1), "ops");
                    StoreSeeds.Admit(_database.Store, AdmissionRecord.For(
                        renewed, DateTimeOffset.UtcNow, new[] { "ops" }, paired.Issuer, paired.ClientKey, paired.AdmissionKey));
                }

                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Contain("One client is admitted"));
            }
        }

        [Test]
        public void Two_programs_under_one_name_are_two_clients_in_what_recreating_costs()
        {
            // Each would have to pair again, whatever name they chose.
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();
                var store = new Admissions(_database);
                using (var first = IssueOwnClient("agent"))
                using (var second = IssueOwnClient("agent"))
                {
                    store.Write(AdmissionRecord.For(first, DateTimeOffset.UtcNow.AddDays(-1), new[] { "ops" }, InventedIssuer.Id));
                    store.Write(AdmissionRecord.For(second, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                }

                panel.RecreateAuthority();

                Assert.That(prompt.LastQuestion, Does.Contain("2 clients are admitted"));
            }
        }

        [Test]
        public void Deleting_asks_first_and_then_empties_the_database()
        {
            var prompt = new FakePrompt(true);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();

                panel.DeleteAuthority();

                Assert.That(prompt.Asked, Is.EqualTo(1));
                Assert.That(_database.Store.Read().Answering, Is.Empty,
                    "nothing stands but the retirement that keeps it deleted");
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.RetiredHeadline),
                    "and the page shows the authority as retired rather than as never made");
            }
        }

        [Test]
        public void A_press_inside_a_save_of_the_plugin_s_own_asks_nothing_and_changes_nothing()
        {
            // KeePass pumps during a save, and a question opened inside it would hold the save,
            // the client's answer and every other write until the operator answered.
            StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "gone");
            StoreSeeds.Unname(_database.Store, "gone");
            var prompt = new FakePrompt(true);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, prompt, _log, new InvitationBook(_log), new DatabaseProfiles(pending, null)))
            {
                var saving = true;
                panel.Saving = () => saving;

                panel.DeleteAuthority();
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.EqualTo("A client's change is being saved. Press again once it is."));
                Assert.That(ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName).Add("ops"), Is.EqualTo(AuthorityPanel.SavingLine));
                Assert.That(prompt.Asked, Is.EqualTo(0));
                Assert.That(pending.Waiting, Is.False);

                saving = false;
                panel.DeleteAuthority();
                Assert.That(prompt.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void Deleting_does_nothing_when_the_answer_is_no()
        {
            var prompt = new FakePrompt(false);
            using (var panel = NewPanel(prompt))
            {
                panel.CreateAuthority();
                var digest = Digest();
                var writes = _database.Records.Writes;

                panel.DeleteAuthority();

                Assert.That(_database.Records.Writes, Is.EqualTo(writes), "refusing the question writes nothing");
                Assert.That(Digest(), Is.EqualTo(digest), "and leaves the authority standing");
            }
        }

        [Test]
        public void A_dialog_with_no_database_shows_that_and_offers_nothing()
        {
            using (var panel = new AuthorityPanel(null, new FakePrompt(true), _log))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.NoDatabaseHeadline));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void A_closed_database_is_treated_as_no_database()
        {
            _database.IsOpen = false;

            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.NoDatabaseHeadline));
            }
        }

        [Test]
        public void A_database_that_refuses_the_write_reports_it_and_stays_upright()
        {
            _database.Records.RefuseWrites = "the database refused it";

            using (var panel = NewPanel(true))
            {
                Assert.DoesNotThrow(() => panel.CreateAuthority());

                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Does.Contain("the database refused it"));
                Assert.That(_database.MarkedModifiedCount, Is.Zero);
            }
        }

        [Test]
        public void Damage_is_shown_and_only_the_two_buttons_that_can_help_are_offered()
        {
            StoreSeeds.Damaged(_database.Store);

            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False);
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.DeleteButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void The_panel_carries_the_names_ui_automation_looks_for()
        {
            using (var panel = NewPanel(true))
            {
                Assert.That(panel.Name, Is.EqualTo(GateTab.PanelControlName));
                Assert.That(Button(panel, GateTab.CreateButtonName).Text, Is.EqualTo(GateTab.CreateButtonText));
                Assert.That(Button(panel, GateTab.RecreateButtonName).Text, Is.EqualTo(GateTab.RecreateButtonText));
                Assert.That(Button(panel, GateTab.DeleteButtonName).Text, Is.EqualTo(GateTab.DeleteButtonText));
            }
        }

        [Test]
        public void A_database_closed_under_the_dialog_is_shown_as_not_open_and_offers_no_creation()
        {
            // KeePass locks or closes the database while this dialog is open, which
            // `PendingDatabase.Apply` names as a state it has to answer. Whether the database is
            // still there is asked of `IsOpen` rather than of its store, because no store here is
            // ever null: every one of them is built on demand and the tab's buffer wraps whatever
            // that answers with. Reading through one finds no keys, which reads exactly like a
            // database that has no authority yet, so a tab asking it that way would offer Create
            // for a database that was not there.
            var pending = new PendingDatabase(_database, _log);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                panel.CreateAuthority();
                pending.Apply();
                panel.Describe();

                Assume.That(Label(panel, GateTab.StatusLabelName).Text,
                    Is.EqualTo(AuthorityDescription.PresentHeadline));

                _database.IsOpen = false;
                panel.Describe();

                Assert.That(pending.Store, Is.Not.Null,
                    "the store is still present, so it does not show that the database is closed");
                Assert.That(Label(panel, GateTab.StatusLabelName).Text,
                    Is.EqualTo(AuthorityDescription.NoDatabaseHeadline));
                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False,
                    "and nothing offers to change a database that is not there");
            }
        }

        [Test]
        public void The_tab_shows_who_has_been_admitted_without_being_asked()
        {
            // The approval dialog tells the operator a client can be revoked later from this tab.
            // Until this list existed, that sentence was not true, and it is on the page rather
            // than behind a button because a list nobody presses for is a list nobody forgets to
            // check.
            using (var panel = NewPanel(true))
            {
                Admit("agent-fictitious", DateTimeOffset.UtcNow);
                panel.Describe();

                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);

                Assert.That(list, Is.Not.Null, "the clients page has no list on it");
                Assert.That(list.Clients.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_record_landing_while_this_tab_is_open_puts_the_client_on_the_list()
        {
            // Pairing is invited from this tab and writes its record from a connection thread, so
            // the moment the clients page is most likely to be wrong is the moment somebody is
            // watching it. The page used to read on a page coming forward and on a revocation and
            // at no other time, so an operator who paired while looking at the list watched the
            // pairing succeed, saw nothing change, and had to switch away and back.
            var notice = new AdmissionNotice();

            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, null, null, notice))
            {
                panel.CreateAuthority();
                panel.Describe();

                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assume.That(list.Clients.Count, Is.EqualTo(0), "nobody has paired yet");

                Admit("agent-fictitious", DateTimeOffset.UtcNow);

                Assert.That(list.Clients.Count, Is.EqualTo(0),
                    "a record in the database is not on the page until the notice is raised");

                notice.Raise();

                Assert.That(list.Clients.Count, Is.EqualTo(1),
                    "the page reads its own database again when it hears a record landed");
            }
        }

        [Test]
        public void A_tab_that_has_been_disposed_is_not_told_about_the_next_pairing()
        {
            // The notice outlives every tab: it is the plugin's and the tab belongs to a dialog.
            // A subscription left behind is a disposed control handed an event on the next
            // pairing, once for every settings dialog that was ever opened.
            var notice = new AdmissionNotice();

            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, null, null, notice))
            {
                panel.CreateAuthority();
                panel.Describe();
            }

            Admit("agent-fictitious", DateTimeOffset.UtcNow);

            Assert.DoesNotThrow(() => notice.Raise(),
                "a disposed tab let go of the notice when it went");
        }

        [Test]
        public void A_tab_that_failed_to_be_built_is_not_told_about_the_next_pairing()
        {
            // H086: the tab subscribed before it built anything, so a constructor that failed left
            // a panel nobody would dispose listening for the life of the plugin, and the next
            // pairing drew into controls that were never made, after its record was saved.
            var notice = new AdmissionNotice();

            Assert.Throws<InvalidOperationException>(
                () => new AuthorityPanel(new UnreadableDatabase(), new FakePrompt(true), _log, null, null, notice));

            Assert.DoesNotThrow(() => notice.Raise(),
                "a tab that was never built received the notice of a pairing");
        }

        [Test]
        public void The_profiles_page_is_counted_as_it_is_built_and_again_only_when_in_front()
        {
            // J036: the page walks every rule in the tree and every record, the slowest thing on
            // the tab on a large database, and it was counted twice as the dialog was built and
            // again for every button on the other pages.
            var profiles = new CountedProfiles();

            using (var panel = new AuthorityPanel(_database, new FakePrompt(true), _log, null, profiles))
            {
                Assert.That(profiles.Counted, Is.EqualTo(1), "once, by the page itself, as the tab was built");

                panel.CreateAuthority();
                panel.Describe();
                Assert.That(profiles.Counted, Is.EqualTo(1), "a button on the first page counts nothing on the second");

                panel.CreateControl();
                var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
                tabs.SelectedTab = ControlTree.FindByName<TabPage>(panel, GateTab.ProfilesPageName);
                Assert.That(profiles.Counted, Is.EqualTo(2), "bringing the page forward counts it again");

                panel.Describe();
                Assert.That(profiles.Counted, Is.EqualTo(3), "and so does a redraw while it is in front");
            }
        }

        /// <summary>Profiles that count how often the page asked for its counts, and name none.</summary>
        private sealed class CountedProfiles : IProfiles
        {
            public int Counted { get; private set; }

            public string LastRemoval
            {
                get { return null; }
            }

            public IReadOnlyList<string> Names()
            {
                return Array.Empty<string>();
            }

            public IReadOnlyDictionary<string, int> Rules()
            {
                Counted++;
                return new Dictionary<string, int>();
            }

            public IReadOnlyDictionary<string, int> Clients()
            {
                return new Dictionary<string, int>();
            }

            public string Add(string name)
            {
                return null;
            }

            public string Returning(string name)
            {
                return null;
            }

            public string Remove(string name)
            {
                return null;
            }

            public bool Overtaken(string name)
            {
                return false;
            }
        }

        [Test]
        public void A_tab_whose_first_read_fails_unexpectedly_is_let_go_of_as_it_fails()
        {
            // A failure the read does not name escapes the constructor, so nothing outside ever
            // holds the panel it was building, and the fonts, the tooltip and the timer it had
            // already made were left to the garbage collector. Dropping the notice is the first
            // thing disposing does, and the one part of it a test can see from outside.
            var notice = new CountingNotice();
            _database.Records.ThrowOnRead = new InvalidCastException("invented for the test");

            Assert.That(
                () => new AuthorityPanel(_database, new FakePrompt(true), _log, null, null, notice),
                Throws.InstanceOf<InvalidCastException>());

            Assert.That(notice.Added, Is.Zero, "a panel that failed was left listening");
            Assert.That(notice.Removed, Is.EqualTo(1), "the panel that failed was never disposed");
        }

        /// <summary>A notice that counts who listens to it and who stops.</summary>
        private sealed class CountingNotice : IAdmissionNotice
        {
            public int Added { get; private set; }

            public int Removed { get; private set; }

            public event EventHandler Landed
            {
                add { Added++; }
                remove { Removed++; }
            }
        }

        /// <summary>
        /// A database whose store cannot even be asked for, which stops a tab being built.
        /// </summary>
        private sealed class UnreadableDatabase : IGateDatabase
        {
            public bool IsOpen
            {
                get { return true; }
            }

            public string Name
            {
                get { return "Invented Vault"; }
            }

            public KeePassGate.Store.IGateStore Store
            {
                get { throw new InvalidOperationException("invented for the test"); }
            }

            public IRuledNodes Nodes
            {
                get { return null; }
            }

            public int? HistoryLimit
            {
                get { return 10; }
            }

            public long? HistorySizeLimit
            {
                get { return null; }
            }

            public HistoryLimits ShownHistory
            {
                get { return null; }
            }

            public void MarkModified()
            {
            }
        }

        [Test]
        public void A_tab_that_was_given_no_notice_still_works()
        {
            // Every other test here builds one that way, and so does anything embedding this
            // outside the plugin.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();
                Assert.DoesNotThrow(() => panel.Describe());
            }
        }

        [Test]
        public void A_tab_that_cannot_read_its_authority_lists_nobody()
        {
            // A damaged authority is exactly when the operator most wants to believe the tab. Still
            // showing the clients it listed a minute ago would be a lie about who can reach this
            // database, and the safe answer is nobody.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();
                Admit("agent-fictitious", DateTimeOffset.UtcNow);
                panel.Describe();

                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assume.That(list.Clients.Count, Is.EqualTo(1));

                _database.Records.ThrowOnRead = new DatabaseShut("the database refused it");
                panel.Describe();

                // The headline names the state, and the detail gives the reason. A store that
                // refuses a read is damage the operator is told about, not an authority that
                // silently lists nobody.
                Assert.That(Label(panel, GateTab.StatusLabelName).Text,
                    Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text,
                    Does.Contain("could not be read"));
                Assert.That(list.Clients, Is.Empty);
            }
        }

        [Test]
        public void Bringing_the_clients_page_forward_reads_the_database_again()
        {
            // The database changes while this dialog is open: pairing is invited from this page and
            // writes its record from somewhere else. A page showing only what was true when the tab
            // was built would report nobody as admitted, although a client was just approved.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                // A `TabControl` with no window handle never changes its selection, so it never
                // raises the event this is about. The same reason a button on a page nobody drew
                // cannot be pressed.
                panel.CreateControl();

                var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assume.That(list.Clients, Is.Empty);

                Admit("agent-fictitious", DateTimeOffset.UtcNow);

                // Authority is 0, Profiles 1, Clients 2.
                tabs.SelectedIndex = 2;

                Assert.That(list.Clients.Count, Is.EqualTo(1),
                    "the page came forward and did not look again");
                Assert.That(Fact(panel, "Admission records"), Is.EqualTo("1"));
            }
        }

        [Test]
        public void Revoking_from_the_list_leaves_the_tab_agreeing_with_the_database()
        {
            // The list and the record count on the other page are read from the same database, and
            // a revocation that updated only one of them would leave the tab arguing with itself.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();
                Admit("agent-fictitious", DateTimeOffset.UtcNow);
                panel.Describe();

                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);

                Assert.That(list.Revoke(0), Is.Null);
                Assert.That(list.Clients, Is.Empty);
                Assert.That(panel.AdmittedClients().Records, Is.Empty);
                Assert.That(Fact(panel, "Admission records"), Is.EqualTo("0"));
            }
        }

        [Test]
        public void A_database_that_has_admitted_nobody_lists_nobody()
        {
            using (var panel = NewPanel(true))
            {
                Assert.That(panel.AdmittedClients().Records, Is.Empty);
            }
        }

        [Test]
        public void Every_admitted_client_is_listed_newest_first()
        {
            // Newest first because the one somebody is looking for is usually the one they just
            // approved, and a list that grows downwards puts it furthest away.
            using (var panel = NewPanel(true))
            {
                Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-2));
                Admit("agent-invented", DateTimeOffset.UtcNow);

                var listed = panel.AdmittedClients().Records;

                Assert.That(listed.Count, Is.EqualTo(2));
                Assert.That(listed[0].Subject, Does.Contain("agent-invented"));
            }
        }

        [Test]
        public void Revoking_a_client_takes_its_record_out_and_asks_for_a_save()
        {
            using (var panel = NewPanel(true))
            {
                var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                var before = _database.MarkedModifiedCount;

                var refused = panel.Revoke(record.ClientKey);

                Assert.That(refused, Is.Null);
                Assert.That(panel.AdmittedClients().Records, Is.Empty);
                Assert.That(_database.MarkedModifiedCount, Is.GreaterThan(before),
                    "the revocation marks the database as modified, so the operator can save it");
            }
        }

        [Test]
        public void Revoking_one_client_leaves_the_others_admitted()
        {
            using (var panel = NewPanel(true))
            {
                var going = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                Admit("agent-invented", DateTimeOffset.UtcNow);

                Assume.That(panel.Revoke(going.ClientKey), Is.Null);

                var left = panel.AdmittedClients().Records;
                Assert.That(left.Count, Is.EqualTo(1));
                Assert.That(left[0].Subject, Does.Contain("agent-invented"),
                    "revoking one client must not be recreating the authority in disguise");
            }
        }

        [Test]
        public void A_revocation_pressed_on_the_tab_is_not_logged_before_OK_lands_it()
        {
            // The log recorded an admission record as removed when X was pressed, and a Cancel left
            // that line standing over a client still admitted. OK logs what it lands.
            var pending = new PendingDatabase(_database, null);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                var going = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                var before = _log.Entries.Count;

                Assume.That(panel.Revoke(going.ClientKey), Is.Null);

                Assert.That(_log.Entries.Skip(before).Select(entry => entry.Message), Is.Empty);

                pending.Discard();
                Assert.That(new Admissions(_database).All().Records, Has.Count.EqualTo(1),
                    "and the client is still admitted");
            }
        }

        [Test]
        public void Taking_a_certificate_away_waits_for_OK_and_leaves_the_client_s_other_certificate()
        {
            // `STORE.md` §648: a record of kind `withdrawn` for that certificate alone, held by the
            // dialog's buffer as a revocation is, so the page reads it gone at once and Cancel
            // takes it back. The certificate renewed from it is named by the record and keeps
            // admitting its client.
            var first = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            AdmissionRecord renewed;
            using (var certificate = SelfSigned("agent-fictitious"))
            {
                renewed = Admitted(AdmissionRecord.For(
                    certificate, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id, first.ClientKey, first.AdmissionKey));
            }

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assume.That(
                    list.Clients.Select(record => record.AdmissionKey), Is.EqualTo(new[] { renewed.AdmissionKey, first.AdmissionKey }));

                Assert.That(list.TakeAway(1), Is.Null);

                Assert.That(list.Clients.Select(record => record.AdmissionKey), Is.EqualTo(new[] { renewed.AdmissionKey }),
                    "the earlier certificate went alone");
                Assert.That(new Admissions(_database).Find(first.AdmissionKey), Is.Not.Null, "nothing lands before OK");
            }

            pending.Apply();

            Assert.That(new Admissions(_database).Find(first.AdmissionKey), Is.Null, "the certificate is taken away");
            Assert.That(new Admissions(_database).Find(renewed.AdmissionKey), Is.Not.Null, "and its renewal still admits its client");
            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Has.Member(first.AdmissionKey));
                Assert.That(reading.InForce.Taken(StoreKinds.Revoked), Is.Empty, "the client is not revoked");
            }
        }

        [Test]
        public void Taking_a_certificate_away_and_canceling_leaves_it_admitted()
        {
            var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.TakeAway(record.AdmissionKey), Is.Null);
                Assert.That(panel.AdmittedClients().Records, Is.Empty, "the page reads it gone at once");
            }

            pending.Discard();

            Assert.That(new Admissions(_database).Find(record.AdmissionKey), Is.Not.Null);
        }

        [Test]
        public void A_renewal_landing_between_the_press_and_OK_is_named_by_the_record_OK_writes()
        {
            // The buffer holds the certificate to take away, and the record is composed at OK: a
            // renewal from it the operator approved while the dialog stood keeps admitting.
            var first = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            AdmissionRecord renewed;
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.TakeAway(first.AdmissionKey), Is.Null);
                renewed = Renewal(first);
            }

            pending.Apply();

            Assert.That(new Admissions(_database).Find(renewed.AdmissionKey), Is.Not.Null);
            Assert.That(new Admissions(_database).Find(first.AdmissionKey), Is.Null);
        }

        [Test]
        public void A_record_that_will_not_read_taken_away_is_written_with_the_origin_an_admission_of_its_certificate_brings_before_OK()
        {
            // The record that does not read names no origin here, so the press composes none. An
            // admission of the same certificate renewed from another arrives before OK, and the
            // record OK writes holds that origin, so it is asked.
            var origin = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-2));
            using (var certificate = SelfSigned("agent-fictitious"))
            {
                var key = CertificateDigest.Of(certificate);
                var unread = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id)
                    .Members().ToDictionary(member => member.Key, member => member.Value);
                unread["der"] = "not base64";
                StoreSeeds.Client(_database.Store, unread);

                var pending = new PendingDatabase(_database, _log);
                using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
                {
                    Assert.That(panel.TakeAway(key), Is.Null);
                    Admitted(AdmissionRecord.For(
                        certificate, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id, origin.ClientKey, origin.AdmissionKey));
                }

                pending.Apply();

                using (var reading = _database.Store.Read())
                {
                    Assert.That(reading.InForce.StatementsOf(key).Select(statement => statement.From), Has.Member(origin.AdmissionKey));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_record_that_will_not_read_taken_away_holds_the_origin_its_own_record_names_and_admits_nobody(bool originTakenAway)
        {
            // The row of a record that does not read is cleared by taking its certificate away. The
            // statement holds the origin that record names and names nothing, so the renewal
            // onward from it stays refused, with its origin admitted and with its origin taken
            // away.
            var origin = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-3));
            using (var between = SelfSigned("agent-fictitious"))
            using (var onward = SelfSigned("agent-fictitious"))
            {
                var key = CertificateDigest.Of(between);
                var unread = AdmissionRecord.For(
                        between, DateTimeOffset.UtcNow.AddDays(-2), new[] { "ops" }, InventedIssuer.Id, origin.ClientKey, origin.AdmissionKey)
                    .Members().ToDictionary(member => member.Key, member => member.Value);
                unread["der"] = "not base64";
                StoreSeeds.Client(_database.Store, unread);
                var renewed = Admitted(AdmissionRecord.For(
                    onward, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id, origin.ClientKey, key));
                if (originTakenAway)
                {
                    StoreSeeds.TakeAway(_database.Store, origin.AdmissionKey);
                }

                Assume.That(new Admissions(_database).Find(renewed.AdmissionKey), Is.Null, "renewed from a certificate that admits nobody");

                var pending = new PendingDatabase(_database, _log);
                using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
                {
                    Assert.That(panel.TakeAway(key), Is.Null);
                }

                pending.Apply();

                using (var reading = _database.Store.Read())
                {
                    Assert.That(reading.InForce.StatementsOf(key).Select(statement => statement.From), Is.EqualTo(new[] { origin.AdmissionKey }));
                    Assert.That(reading.InForce.StatementsOf(key).Select(statement => statement.Names(renewed.AdmissionKey)), Is.All.False);
                }

                Assert.That(new Admissions(_database).Find(renewed.AdmissionKey), Is.Null, "taking a row away admits nobody");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Two_certificates_of_a_client_taken_away_on_one_dialog_in_either_order_leave_its_newest_admitted(bool betweenFirst)
        {
            // Each press sees the press before it, and so does the record each is written as at
            // OK: whichever went first, the newest certificate is named on its way back to the
            // pairing, and the page reads it admitted before OK as OK leaves it.
            var paired = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-2));
            var between = Renewal(paired);
            var newest = Renewal(between);

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                foreach (var taken in betweenFirst ? new[] { between, paired } : new[] { paired, between })
                {
                    Assert.That(panel.TakeAway(taken.AdmissionKey), Is.Null);
                }

                var listing = panel.AdmittedClients();
                Assert.That(listing.Records.Select(record => record.AdmissionKey), Is.EqualTo(new[] { newest.AdmissionKey }));
                Assert.That(listing.StandingOf(listing.Records.Single()), Is.EqualTo(AdmissionStanding.Admitted),
                    "no row reads not counted that OK leaves admitting");
            }

            pending.Apply();

            Assert.That(new Admissions(_database).Find(newest.AdmissionKey), Is.Not.Null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_certificate_taken_away_beside_a_revocation_and_a_command_on_the_authority_lands_with_them(bool recreate)
        {
            var taken = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            var revoked = Admit("agent-invented", DateTimeOffset.UtcNow);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.TakeAway(taken.AdmissionKey), Is.Null);
                Assert.That(panel.Revoke(revoked.ClientKey), Is.Null);
                if (recreate)
                {
                    panel.RecreateAuthority();
                }
                else
                {
                    panel.DeleteAuthority();
                }

                Assume.That(pending.AuthorityWaiting, Is.True);
            }

            Assert.That(pending.Apply(), Is.True);

            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Has.Member(taken.AdmissionKey));
                Assert.That(reading.InForce.Taken(StoreKinds.Revoked), Has.Member(revoked.ClientKey));
                Assert.That(reading.InForce.Admissions, Is.Empty, "and every admission of the authority retired went");
                Assert.That(StoreAuthorities.Served(reading) != null, Is.EqualTo(recreate));
            }
        }

        [Test]
        public void Taking_a_certificate_away_is_refused_with_its_reason_and_nothing_held()
        {
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.TakeAway("not a certificate"), Is.EqualTo("there is no certificate to take away"));
                Assert.That(panel.TakeAway(new string('a', 64)), Is.EqualTo("the store cannot take a certificate taken away"));

                StoreSeeds.Authority(_database.Store);
                _database.Records.Unwritable = "the dialogs that would take a write back could not be watched";
                Assert.That(panel.TakeAway(new string('a', 64)), Does.Contain("could not be watched"));

                _database.IsOpen = false;
                Assert.That(panel.TakeAway(new string('a', 64)), Is.EqualTo("the database is not open"));
            }

            Assert.That(pending.Waiting, Is.False, "nothing is held");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_certificate_taken_away_after_a_revocation_of_its_client_comes_to_nothing_and_before_it_lands_first(bool revokedFirst)
        {
            // The revocation ends every certificate of the client. A certificate pressed after it
            // has nothing left to end, and is refused with nothing held; pressed before it, its
            // statement is written, then the revocation.
            var taken = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            var renewed = Renewal(taken);
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                if (revokedFirst)
                {
                    Assert.That(panel.Revoke(taken.ClientKey), Is.Null);
                    Assert.That(panel.TakeAway(taken.AdmissionKey), Is.Not.Null, "the revocation ended it");
                    Assert.That(pending.ActWaiting(AdmissionActs.TakeAwayName), Is.False, "nothing held for it");
                }
                else
                {
                    Assert.That(panel.TakeAway(taken.AdmissionKey), Is.Null);
                    Assert.That(panel.Revoke(taken.ClientKey), Is.Null);
                }
            }

            Assert.That(pending.Apply(), Is.True);

            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.InForce.Taken(StoreKinds.Revoked), Has.Member(taken.ClientKey));
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn).Contains(taken.AdmissionKey), Is.EqualTo(!revokedFirst));
                if (!revokedFirst)
                {
                    var statement = reading.InForce.StatementsOf(taken.AdmissionKey).Single();
                    Assert.That(statement.Names(renewed.AdmissionKey), Is.True, "written as the store stood before the revocation");
                }
            }
        }

        [Test]
        public void A_press_on_a_certificate_taken_away_since_the_page_was_drawn_is_refused_with_nothing_held()
        {
            // Its client gave it up after the page was drawn: the press is composed over the store
            // as it stands, has nothing left to end, and is refused.
            var taken = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                StoreSeeds.TakeAway(_database.Store, taken.AdmissionKey);

                Assert.That(panel.TakeAway(taken.AdmissionKey), Is.EqualTo("the act no longer applies to the store as it stands"));
            }

            Assert.That(pending.ActWaiting(AdmissionActs.TakeAwayName), Is.False, "nothing is held");
        }

        [Test]
        public void An_OK_at_which_some_certificates_were_taken_away_by_then_writes_the_others()
        {
            var givenUp = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            var taken = Admit("agent-invented", DateTimeOffset.UtcNow.AddDays(-1));
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.TakeAway(givenUp.AdmissionKey), Is.Null);
                Assert.That(panel.TakeAway(taken.AdmissionKey), Is.Null);
            }

            StoreSeeds.TakeAway(_database.Store, givenUp.AdmissionKey);
            Assert.That(pending.Apply(), Is.True);

            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.InForce.StatementsOf(givenUp.AdmissionKey), Has.Count.EqualTo(1), "its client's statement alone");
                Assert.That(reading.InForce.StatementsOf(taken.AdmissionKey), Has.Count.EqualTo(1), "the OK's");
            }

            Assert.That(pending.Landed.SelectMany(act => act.Records).Select(record => record.Member(StoreKinds.Certificate)), Is.EqualTo(new[] { taken.AdmissionKey }));
        }

        [Test]
        public void The_page_reads_the_store_as_it_is_where_every_act_held_comes_to_nothing()
        {
            var taken = Admit("agent-fictitious", DateTimeOffset.UtcNow.AddDays(-1));
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.TakeAway(taken.AdmissionKey), Is.Null);
            }

            StoreSeeds.TakeAway(_database.Store, taken.AdmissionKey);

            using (var reading = pending.Store.Read())
            {
                Assert.That(reading.InForce.StatementsOf(taken.AdmissionKey), Has.Count.EqualTo(1), "its client's statement alone");
            }

            Assert.That(pending.Apply(), Is.False, "an OK with nothing left to write changes nothing");
        }

        /// <summary>A renewal from this admission, admitted in the live store now.</summary>
        private AdmissionRecord Renewal(AdmissionRecord from)
        {
            using (var certificate = SelfSigned("agent-fictitious"))
            {
                return Admitted(AdmissionRecord.For(
                    certificate, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id, from.ClientKey, from.AdmissionKey));
            }
        }

        [Test]
        public void A_record_that_will_not_read_is_listed_and_its_X_revokes_its_client_at_OK()
        {
            // K024: such a record admits nobody, the first page counted it and warned about it, and
            // nothing on the tab could take it away short of recreating the authority, which makes
            // every client pair again. It is listed by the certificate it names, and where it names
            // a client of its own, its X revokes that client: the write deletes it with every
            // other record of that client, `STORE.md` §627.
            new AuthorityService(_database.Store, null).Create();
            Admit("agent-fictitious", DateTimeOffset.UtcNow);
            StoreSeeds.Client(_database.Store, StoreRecords.Unread('d'));
            var damaged = new string('d', 64);

            var pending = new PendingDatabase(_database, _log);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);

                Assert.That(list.Unreadable.Select(row => row.Certificate), Is.EqualTo(new[] { damaged }), "listed, by its certificate");
                Assert.That(Label(panel, GateTab.DetailLabelName).Text,
                    Does.Contain("cannot be read and admits nobody. The Clients page lists it."));
                Assert.That(Fact(panel, "Admission records"), Is.EqualTo("2"));

                Assert.That(list.Revoke(list.Clients.Count), Is.Null);

                Assert.That(list.Unreadable, Is.Empty);
                panel.Describe();
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain("cannot be read"));
                Assert.That(Fact(panel, "Admission records"), Is.EqualTo("1"));
                Assert.That(new Admissions(_database).All().Unreadable, Has.Count.EqualTo(1), "nothing lands before OK");
            }

            pending.Apply();

            var left = new Admissions(_database).All();
            Assert.That(left.Unreadable, Is.Empty);
            Assert.That(left.Records.Count, Is.EqualTo(1), "and the client beside it is still admitted");
        }

        [Test]
        public void Revoking_a_client_already_revoked_is_not_a_failure()
        {
            // A revocation has no ground, so a client revoked again gets a further record of the
            // same subject rather than a refusal, `STORE.md` §615. The operator asked for the
            // client to be gone and it is gone, so this is not something to refuse.
            using (var panel = NewPanel(true))
            {
                var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                Assume.That(panel.Revoke(record.ClientKey), Is.Null);

                Assert.That(panel.Revoke(record.ClientKey), Is.Null);
            }
        }

        [Test]
        public void A_revocation_the_store_refuses_is_reported_and_marks_nothing()
        {
            using (var panel = NewPanel(true))
            {
                var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                _database.Records.RefuseWrites = "the database refused it";

                Assert.That(panel.Revoke(record.ClientKey), Does.Contain("the database refused it"));
                Assert.That(_database.MarkedModifiedCount, Is.Zero);
                Assert.That(new Admissions(_database).Find(record.AdmissionKey), Is.Not.Null, "the client is still admitted");
            }
        }

        [Test]
        public void A_revocation_in_a_database_whose_file_holds_no_store_is_reported_and_marks_nothing()
        {
            using (var panel = NewPanel(true))
            {
                Assume.That(_database.Store.Read().InForce, Is.Null);

                Assert.That(panel.Revoke(new string('a', 64)), Is.EqualTo("the store cannot take a revocation"));
                Assert.That(_database.MarkedModifiedCount, Is.Zero);
                Assert.That(_database.Records.Written, Is.Empty, "nothing was offered to the store");
            }
        }

        [Test]
        public void A_revocation_and_the_deletion_it_carries_wait_for_OK()
        {
            // The revocation is an act on the store, and it lands the way everything on the tab
            // does: at OK, and not at all on Cancel. So does the deletion of the admissions it
            // refuses, which is what keeps a dialog somebody only looked at from changing the
            // database.
            var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);

            foreach (var accepted in new[] { false, true })
            {
                // Through the store the tab's pages write to, which is what the panel's `Revoke`
                // does, so this holds whichever way the panel happens to be constructed.
                var pending = new PendingDatabase(_database, null);
                var held = new Admissions(pending);

                Assume.That(held.Remove(record.AdmissionKey), Is.True);
                Assume.That(held.All().Records, Is.Empty, "the page reads what it is holding");

                Assert.That(new Admissions(_database).Find(record.AdmissionKey), Is.Not.Null, "nothing lands before OK");

                if (accepted)
                {
                    pending.Apply();

                    Assert.That(new Admissions(_database).Find(record.AdmissionKey), Is.Null);
                    Assert.That(_database.Records.Read().InForce.Admissions, Is.Empty, "and its admission is deleted with it");
                }
                else
                {
                    pending.Discard();

                    Assert.That(new Admissions(_database).Find(record.AdmissionKey),
                        Is.Not.Null, "Cancel means Cancel");
                }
            }
        }

        [Test]
        public void Deleting_the_authority_deletes_its_admissions_at_OK_and_not_on_Cancel()
        {
            // Through the store the tab's pages write to, like the revocation above: the delete's
            // deletions of the admissions its authority issued land at OK with the rest of it.
            new AuthorityService(_database.Store, null).Create();
            var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);

            foreach (var accepted in new[] { false, true })
            {
                var pending = new PendingDatabase(_database, null);
                Assume.That(new AuthorityService(pending.Store, null).Delete().Succeeded, Is.True);

                Assert.That(new Admissions(pending).All().Records, Is.Empty, "the page reads what it is holding");
                Assert.That(new Admissions(_database).Find(record.AdmissionKey), Is.Not.Null, "nothing lands before OK");

                if (accepted)
                {
                    pending.Apply();

                    Assert.That(_database.Records.Read().InForce.Admissions, Is.Empty);
                }
                else
                {
                    pending.Discard();

                    Assert.That(new Admissions(_database).Find(record.AdmissionKey), Is.Not.Null, "Cancel means Cancel");
                }
            }
        }

        [Test]
        public void A_client_revoked_in_a_copy_merged_in_is_counted_apart_from_the_clients()
        {
            using (var panel = NewPanel(true))
            {
                var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                Admit("agent-invented", DateTimeOffset.UtcNow);
                RevokedInACopyMergedIn(record);

                var listing = panel.AdmittedClients();

                Assert.That(listing.Records.Single().Subject, Does.Contain("agent-invented"));
                Assert.That(listing.Waiting, Is.EqualTo(1));
                Assert.That(_database.Records.Read().InForce.Admissions.Count(admission => admission.InForce), Is.EqualTo(2),
                    "reading the page changes nothing in the database");
            }
        }

        [Test]
        public void An_admission_a_merge_brought_back_goes_with_the_next_revocation_and_waits_for_OK_like_it()
        {
            // Deleted only inside a write this plugin makes anyway, which on this tab is made at
            // OK and not at all on Cancel.
            var revoked = Admit("agent-fictitious", DateTimeOffset.UtcNow);
            var other = Admit("agent-invented", DateTimeOffset.UtcNow);
            RevokedInACopyMergedIn(revoked);

            foreach (var accepted in new[] { false, true })
            {
                var pending = new PendingDatabase(_database, null);
                var held = new Admissions(pending);

                Assume.That(held.Remove(other.AdmissionKey), Is.True);
                Assert.That(held.All().Waiting, Is.Zero, "the page reads what it is holding");
                Assert.That(new Admissions(_database).All().Waiting, Is.EqualTo(1), "nothing lands before OK");

                if (accepted)
                {
                    pending.Apply();
                    Assert.That(new Admissions(_database).All().Waiting, Is.Zero, "and the admission went with OK");
                }
                else
                {
                    pending.Discard();
                    Assert.That(new Admissions(_database).All().Waiting, Is.EqualTo(1), "Cancel means Cancel");
                }
            }
        }

        /// <summary>
        /// The client of an admission revoked in another copy, merged into this one by a program
        /// that carries no deletion record: the revocation arrives and the admission stays.
        /// </summary>
        private void RevokedInACopyMergedIn(AdmissionRecord record)
        {
            var copy = _database.Records.Copy();
            StoreSeeds.Revoke(copy, record.ClientKey);
            _database.Records.MergeWithoutDeletions(copy);
        }

        [Test]
        public void A_record_this_authority_did_not_issue_is_named_as_a_stranger()
        {
            // A merge or a partial restore carries records past the authority that made sense of
            // them. `ClientCredentials` pins the anchor first, so every one of those certificates
            // is refused; the clients page listed them as admitted clients all the same.
            using (var panel = NewPanel(true))
            {
                var stranger = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                panel.CreateAuthority();

                using (var reading = new AuthorityService(_database.Store, null).Read())
                using (var certificate = stranger.Certificate())
                {
                    Assume.That(reading.IsPresent, Is.True);

                    Assert.That(AnchorPin.Chains(certificate, reading.Material.Authority),
                        Is.False,
                        "the gate refuses this certificate, which is what the page has to agree with");

                    // And one this authority did issue, so that the page is not simply calling
                    // everything a stranger.
                    using (var issued = new AuthorityIssuer().IssueClient(
                        reading.Material.AuthorityKey, "agent-invented", new[] { "ops" }).Read())
                    {
                        new Admissions(_database).Write(
                            AdmissionRecord.For(issued, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id));
                    }
                }

                var reaches = panel.Reaches(panel.AdmittedClients());

                Assert.That(panel.AdmittedClients().Records, Has.Count.EqualTo(2));
                Assert.That(reaches.Values.Count(reach => reach == ClientReach.Stranger), Is.EqualTo(1));
                Assert.That(reaches[stranger.AdmissionKey], Is.EqualTo(ClientReach.Stranger));
            }
        }

        [Test]
        public void A_record_the_gate_refuses_before_its_dates_is_named_for_what_refuses_it()
        {
            // H055 and J064: `ClientCredentials` asks for client authentication and for a
            // certificate that has begun before it looks at the record, and the page asked only
            // where the certificate came from. A record carrying this authority's own host
            // certificate, which only a crafted or merged file holds, and one whose certificate
            // begins in ten days, which a wrong clock produces, were both listed as clients that
            // work until next year.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                AdmissionRecord host;
                AdmissionRecord early;
                AdmissionRecord ordinary;
                var now = DateTimeOffset.UtcNow;

                using (var reading = new AuthorityService(_database.Store, null).Read())
                {
                    Assume.That(reading.IsPresent, Is.True);
                    var authority = reading.Material.AuthorityKey;

                    host = AdmissionRecord.For(reading.Material.Host, now, new[] { "ops" }, InventedIssuer.Id);

                    using (var issued = new AuthorityIssuer(() => now.AddDays(10)).IssueClient(
                        authority, "agent-early", new[] { "ops" }).Read())
                    {
                        early = AdmissionRecord.For(issued, now, new[] { "ops" }, InventedIssuer.Id);
                    }

                    using (var issued = new AuthorityIssuer().IssueClient(authority, "agent-invented", new[] { "ops" }).Read())
                    {
                        ordinary = AdmissionRecord.For(issued, now, new[] { "ops" }, InventedIssuer.Id);
                    }
                }

                var store = new Admissions(_database);
                store.Write(host);
                store.Write(early);
                store.Write(ordinary);

                var reaches = panel.Reaches(panel.AdmittedClients());

                Assert.That(reaches[host.AdmissionKey], Is.EqualTo(ClientReach.NotForClients));
                Assert.That(reaches[early.AdmissionKey], Is.EqualTo(ClientReach.NotYetValid));
                Assert.That(reaches[ordinary.AdmissionKey], Is.EqualTo(ClientReach.Reaches),
                    "and one this authority issued to a client, inside its dates, reaches");

                panel.Describe();
                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                var shown = Enumerable.Range(0, list.Clients.Count)
                    .ToDictionary(at => list.Clients[at].AdmissionKey, at => UntilOf(list, at));

                Assert.That(shown[host.AdmissionKey], Is.EqualTo(ClientList.NotForClientsText));
                Assert.That(shown[early.AdmissionKey], Is.EqualTo(ClientList.NotYetValidText));
            }
        }

        [Test]
        public void A_record_from_another_authority_draws_no_expiry_warning_on_the_first_page()
        {
            // J065: one record, two answers on one tab. The clients page showed "not this
            // authority" beside it, and the first page warned that a client expires within 30 days,
            // which sends the operator to pair again a program that never reached the database.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                // Signed by nobody this database knows, and in the last third of its life, where
                // one of this database's own clients would be warned about.
                var stranger = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                panel.Describe();

                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assume.That(list.Clients.Single().AdmissionKey, Is.EqualTo(stranger.AdmissionKey));

                Assert.That(UntilOf(list, 0), Is.EqualTo(ClientList.StrangerText));
                Assert.That(Label(panel, GateTab.DetailLabelName).Text, Does.Not.Contain("expire"));
            }
        }

        /// <summary>The text of a row of the clients page in the Until column.</summary>
        private static string UntilOf(ClientList list, int row)
        {
            var grid = ControlTree.FindByName<DataGridView>(list, ClientList.ListName);
            return Convert.ToString(grid.Rows[row].Cells[3].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void Every_record_is_a_stranger_once_the_authority_is_gone()
        {
            // Nothing is served for a database with no authority, so no record in it reaches
            // anything. The first page states that in words and counts the records. Here the
            // clients page agrees, which is the whole point of asking the same question twice.
            using (var panel = NewPanel(true))
            {
                var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);

                Assume.That(panel.AdmittedClients().Records, Has.Count.EqualTo(1));

                Assert.That(panel.Reaches(panel.AdmittedClients())[record.AdmissionKey],
                    Is.EqualTo(ClientReach.Stranger));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_pairing_that_lands_while_a_recreate_or_delete_waits_goes_with_every_admission_at_OK(bool recreating)
        {
            // The tab holds the recreate or the delete; a pairing then lands on the live database,
            // an admission under the authority the gate still serves and the profile it approved
            // named in the same write; and OK's write retires that authority and deletes every
            // admission it issued as the store stands then, `STORE.md` §627.
            Assume.That(new AuthorityService(_database.Store, null).Create().Succeeded, Is.True);
            var before = IssuedAndAdmitted("agent-before");

            var pending = new PendingDatabase(_database, null);
            var held = new AuthorityService(pending.Store, null);
            Assume.That((recreating ? held.Recreate() : held.Delete()).Succeeded, Is.True);

            var landed = IssuedAndAdmitted("agent-landed");
            StoreSeeds.Name(_database.Store, "reader");

            pending.Apply();

            var admissions = new Admissions(_database);
            Assert.That(admissions.Find(before.AdmissionKey), Is.Null, "the admissions there were went with it");
            Assert.That(admissions.Find(landed.AdmissionKey), Is.Null,
                "and so did the admission that landed meanwhile, whose authority is retired");
            using (var reading = _database.Records.Read())
            {
                Assert.That(reading.InForce.Admissions, Is.Empty);
                Assert.That(ProfileNames.Of(reading).Names, Does.Contain("reader"), "while the name it brought stays");
            }
        }

        /// <summary>A client of the authority the database holds now, admitted in the live store.</summary>
        private AdmissionRecord IssuedAndAdmitted(string name)
        {
            using (var reading = new AuthorityService(_database.Store, null).Read())
            using (var issued = new AuthorityIssuer().IssueClient(reading.Material.AuthorityKey, name, new[] { "ops" }).Read())
            {
                var record = AdmissionRecord.For(issued, DateTimeOffset.UtcNow, new[] { "ops" }, InventedIssuer.Id);
                new Admissions(_database).Write(record);
                return record;
            }
        }

        [Test]
        public void A_record_that_cannot_be_checked_is_its_own_answer_and_no_other_record_s()
        {
            // A certificate this authority signed, whose extended key usage will not decode, passes
            // the pin, which reads no usage, and throws from the usage check. One try around the
            // whole list ended it there, so every older record had no answer, and the page shows a
            // record with no answer as a client admitted until its date: this authority's own host
            // certificate and a foreign authority's client among them.
            var service = new AuthorityService(_database.Store, null);
            Assume.That(service.Create().Succeeded, Is.True);

            var now = DateTimeOffset.UtcNow;
            AdmissionRecord host, foreign, healthy, crafted;
            using (var reading = service.Read())
            {
                var key = reading.Material.AuthorityKey;
                host = Admitted(AdmissionRecord.For(reading.Material.Host, now.AddDays(-3), new[] { "ops" }, InventedIssuer.Id));

                using (var elsewhere = new AuthorityIssuer().IssueClient(new AuthorityIssuer().CreateAuthority(), "agent-elsewhere", new[] { "ops" }).Read())
                {
                    foreign = Admitted(AdmissionRecord.For(elsewhere, now.AddDays(-2), new[] { "ops" }, InventedIssuer.Id));
                }

                using (var issued = new AuthorityIssuer().IssueClient(key, "agent-fictitious", new[] { "ops" }).Read())
                {
                    healthy = Admitted(AdmissionRecord.For(issued, now.AddDays(-1), new[] { "ops" }, InventedIssuer.Id));
                }

                crafted = AdmitReshaped(key, now, der => Reshaped.SignedAgain(der, key, tbs => Reshaped.WithExtensionValue(
                    tbs, Org.BouncyCastle.Asn1.X509.X509Extensions.ExtendedKeyUsage, new byte[] { 0x30, 0x05, 0x06, 0x01 })));
            }

            using (var certificate = crafted.Certificate())
            {
                Assume.That(() => KeePassGate.Pipeline.ClientCredentials.IsForClientAuthentication(certificate),
                    Throws.InstanceOf<System.Security.Cryptography.CryptographicException>());
            }

            using (var panel = NewPanel(true))
            {
                var reaches = panel.Reaches(panel.AdmittedClients());

                Assert.That(reaches[crafted.AdmissionKey], Is.EqualTo(ClientReach.Stranger), "the gate's answer for it");
                Assert.That(reaches[host.AdmissionKey], Is.EqualTo(ClientReach.NotForClients));
                Assert.That(reaches[foreign.AdmissionKey], Is.EqualTo(ClientReach.Stranger));
                Assert.That(reaches[healthy.AdmissionKey], Is.EqualTo(ClientReach.Reaches));

                panel.Reaches(panel.AdmittedClients());
                Assert.That(_log.Errors.Count(e => e.Message.Contains(CertificateDigest.Shorten(crafted.AdmissionKey))), Is.EqualTo(1),
                    "named once for the authority rather than at every redraw");
            }
        }

        [Test]
        public void A_record_naming_an_algorithm_no_authority_can_check_leaves_create_working()
        {
            // With no authority the tab is built whatever the records hold, since a page with no
            // anchor asks the pin nothing. Create then drew the page against the authority it had
            // just made, and the pin threw `InvalidCastException` for a record naming Ed25519 out
            // of the button's handler, which has no catch, into WinForms' own dialog: the page went
            // on reading as though there were no authority while the dialog held a new one, and
            // every page switch threw the same. A database holds a record only under a store key,
            // so its authority was made and deleted, and the record is of an authority it never
            // held, which no write deletes.
            Assume.That(new AuthorityService(_database.Store, null).Create().Succeeded, Is.True);
            Assume.That(new AuthorityService(_database.Store, null).Delete().Succeeded, Is.True);
            var key = new AuthorityIssuer().CreateAuthority();
            var crafted = AdmitReshaped(key, DateTimeOffset.UtcNow, der => NamingEd25519(der, key));

            using (var panel = NewPanel(true))
            {
                Assert.That(() => panel.CreateAuthority(), Throws.Nothing);

                Assert.That(Button(panel, GateTab.CreateButtonName).Enabled, Is.False, "the page shows what Create did");
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(() => panel.Describe(), Throws.Nothing,
                    "describing the page, which every page switch does");
                Assert.That(panel.Reaches(panel.AdmittedClients())[crafted.AdmissionKey], Is.EqualTo(ClientReach.Stranger));
            }
        }

        [Test]
        public void A_record_naming_an_algorithm_no_candidate_can_check_leaves_choose_working()
        {
            // The same record in a database holding two authorities, where Choose threw it out of
            // the pin, past the filter `AuthorityChoice` carries, before the chooser opened.
            var candidates = Undecided();
            var key = StoreSeeds.KeyOf(_database.Store, candidates[0]);
            var crafted = AdmitReshaped(key, DateTimeOffset.UtcNow, der => NamingEd25519(der, key));

            using (var panel = NewPanel(true))
            {
                AuthorityChoice asked = null;
                panel.AskToKeepAuthority = (choice, name) =>
                {
                    asked = choice;
                    return candidates[1];
                };

                Assert.That(() => panel.ChooseAuthority(), Throws.Nothing);

                Assert.That(asked, Is.Not.Null, "the operator was asked");
                Assert.That(asked.Options.SelectMany(o => o.Clients).Select(c => c.ClientKey), Does.Not.Contain(crafted.ClientKey),
                    "and the record counted against neither candidate");
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.PresentHeadline));
            }
        }

        [Test]
        public void A_record_naming_an_algorithm_its_authority_cannot_check_does_not_stop_the_tab_being_built()
        {
            // The panel draws itself as it is built, and the pin threw `InvalidCastException` out
            // of that for such a record, which the injector took for an attach that failed: the
            // database's settings dialog had no tab, and nothing was counted anywhere.
            var service = new AuthorityService(_database.Store, null);
            Assume.That(service.Create().Succeeded, Is.True);

            AdmissionRecord crafted;
            using (var reading = service.Read())
            {
                var key = reading.Material.AuthorityKey;
                crafted = AdmitReshaped(key, DateTimeOffset.UtcNow, der => NamingEd25519(der, key));
            }

            AuthorityPanel panel = null;
            Assert.That(() => panel = NewPanel(true), Throws.Nothing);
            using (panel)
            {
                Assert.That(panel.Reaches(panel.AdmittedClients())[crafted.AdmissionKey], Is.EqualTo(ClientReach.Stranger));
            }
        }

        /// <summary>The record, written to the live store.</summary>
        private AdmissionRecord Admitted(AdmissionRecord record)
        {
            new Admissions(_database).Write(record);
            return record;
        }

        /// <summary>
        /// A client of the authority given, admitted in the live store at the moment given, its
        /// certificate put into a shape that authority would never write.
        /// </summary>
        private AdmissionRecord AdmitReshaped(CertifiedKey authority, DateTimeOffset when, Func<byte[], byte[]> reshape)
        {
            var issued = new AuthorityIssuer().IssueClient(authority, "agent-crafted", new[] { "ops" }).CertificateDer;
            using (var certificate = new System.Security.Cryptography.X509Certificates.X509Certificate2(reshape(issued)))
            {
                return Admitted(AdmissionRecord.For(certificate, when, new[] { "ops" }, InventedIssuer.Id));
            }
        }

        /// <summary>The certificate naming Ed25519 in both places, which no elliptic curve key can check.</summary>
        private static byte[] NamingEd25519(byte[] der, CertifiedKey signer)
        {
            var named = new Org.BouncyCastle.Asn1.X509.AlgorithmIdentifier(new Org.BouncyCastle.Asn1.DerObjectIdentifier("1.3.101.112"));
            return Reshaped.Naming(der, named, named, signer);
        }

        [Test]
        public void A_refusal_carrying_somebody_elses_message_is_cut_to_what_the_band_can_hold()
        {
            // `AuthorityChange.Message` ends in whatever the store answered, and the band showed it
            // whole while the two sentences this page composes itself were cut. Nothing on the tab
            // scrolls, so an untrimmed one wraps, grows the page past the tab, and pushes the
            // three buttons out of reach with no way to scroll to them.
            _database.Records.RefuseWrites = Rambling();

            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                var said = Label(panel, GateTab.ResultLabelName).Text;

                Assert.That(said, Does.StartWith("The authority could not be created:"),
                    "the refusal is still reported, and still names the action that failed");
                Assert.That(said, Does.EndWith("..."), "and reads as cut rather than as unfinished");
                Assert.That(said.Length, Is.LessThanOrEqualTo(Clipped.Limit + 3),
                    "the bound `GateTabFitsTests` measures the band against");
            }
        }

        [Test]
        public void The_band_is_measured_against_a_line_as_long_as_it_can_hold()
        {
            // J031: the line the tab is measured against is only the longest there is while it is
            // long enough to be cut, and nothing asserted that. When it was shortened, every test
            // stayed green.
            var longest = AuthorityPanel.LongestResult();

            Assert.That(longest.Length, Is.EqualTo(Clipped.Limit + 3));
            Assert.That(longest, Does.EndWith("..."));
        }

        [Test]
        public void A_problem_carrying_somebody_elses_message_is_cut_the_same_way()
        {
            // The other half of the same gap. A reading that will not read reports the problem as
            // `The authority could not be read: ` and whatever threw, and the sentences under the
            // facts table showed that whole. There has to be an authority for the read to reach.
            StoreSeeds.Damaged(_database.Store);
            _database.Records.ThrowOnRead = new DatabaseShut(Rambling());

            using (var panel = NewPanel(true))
            {
                var detail = Label(panel, GateTab.DetailLabelName).Text;

                Assert.That(detail, Does.Contain("The authority could not be read:"));

                foreach (var line in detail.Split(new[] { Environment.NewLine }, StringSplitOptions.None))
                {
                    Assert.That(line.Length, Is.LessThanOrEqualTo(Clipped.Limit + 3), line);
                }
            }
        }

        /// <summary>
        /// A message longer than the tab can hold, in ordinary words.
        /// </summary>
        /// <remarks>
        /// Ordinary words rather than a run of one character, because what is at stake is how many
        /// lines the label wraps to and a string with nowhere to break does not wrap at all. An
        /// exception message is composed for a log by whoever threw it, and nothing here chooses
        /// its length, which is the whole of the problem.
        /// </remarks>
        private static string Rambling()
        {
            return string.Join(" ", Enumerable.Repeat(
                "The key set for this certificate is not available on this machine.", 6));
        }

        [Test]
        public void Revoking_with_no_database_returns_the_reason_rather_than_throwing()
        {
            using (var panel = new AuthorityPanel(null, new FakePrompt(true), _log))
            {
                Assert.That(panel.AdmittedClients().Records, Is.Empty);
                Assert.That(panel.Revoke(new string('a', 64)), Is.EqualTo("the database is not open"));
                Assert.That(panel.Revoke(null), Is.Not.Null);
            }
        }

        [Test]
        public void The_facts_follow_the_panel_to_a_larger_font()
        {
            // S417: the bold font of the values was made once, from the system's, so a dialog whose
            // font is not the system's drew the values smaller than the names beside them, and the
            // scaled fit test measured the table with them at a size nobody sees. The names had
            // been given the panel's font as it was, which stopped them following it as well.
            using (var panel = NewPanel(true))
            using (var larger = new System.Drawing.Font(panel.Font.FontFamily, 12f))
            {
                panel.CreateAuthority();
                panel.DrawLongestFacts();

                panel.Font = larger;
                AssertFactsIn(panel, larger, "the facts drawn before the change");

                panel.DrawLongestFacts();
                AssertFactsIn(panel, larger, "the facts drawn after it");
            }
        }

        private static void AssertFactsIn(Control panel, System.Drawing.Font font, string which)
        {
            var table = ControlTree.FindByName<TableLayoutPanel>(panel, GateTab.FactsTableName);
            Assert.That(table.RowCount, Is.GreaterThan(0), "there are no facts to ask");

            for (var row = 0; row < table.RowCount; row++)
            {
                var name = table.GetControlFromPosition(0, row);
                var value = table.GetControlFromPosition(1, row);

                Assert.That(name.Font.SizeInPoints, Is.EqualTo(font.SizeInPoints).Within(0.01f),
                    which + ": the name " + name.Text + " kept its size");
                Assert.That(value.Font.SizeInPoints, Is.EqualTo(font.SizeInPoints).Within(0.01f),
                    which + ": the value of " + name.Text + " kept its size");
                Assert.That(value.Font.Bold, Is.True, which + ": the value of " + name.Text + " is no longer bold");
            }
        }

        /// <summary>
        /// The value the facts table shows beside a name. The count lives there rather than in the
        /// sentences below it, so this is where a test asks about it.
        /// </summary>
        private static string Fact(Control panel, string name)
        {
            var table = ControlTree.FindByName<TableLayoutPanel>(panel, GateTab.FactsTableName);
            Assert.That(table, Is.Not.Null, "the tab has no facts table");

            for (var row = 0; row < table.RowCount; row++)
            {
                var label = table.GetControlFromPosition(0, row) as Label;
                if (label != null && label.Text == name)
                {
                    var value = table.GetControlFromPosition(1, row) as Label
                        ?? throw new InvalidOperationException("the row for " + name + " has no value");
                    return value.Text;
                }
            }

            Assert.Fail("no fact called " + name);
            return null;
        }

        private AdmissionRecord Admit(string name, DateTimeOffset when)
        {
            // An admission lives in the store, so a database holding none is given an authority.
            if (_database.Store.Read().InForce == null)
            {
                StoreSeeds.Authority(_database.Store);
            }

            using (var certificate = SelfSigned(name))
            {
                var record = AdmissionRecord.For(certificate, when, new[] { "ops" }, InventedIssuer.Id);
                new Admissions(_database).Write(record);
                return record;
            }
        }

        private static System.Security.Cryptography.X509Certificates.X509Certificate2 SelfSigned(string name)
        {
            return Minted.Named("CN=" + name)
                .Lasting(DateTimeOffset.UtcNow.AddDays(-25), DateTimeOffset.UtcNow.AddDays(5))
                .SelfSigned()
                .Read();
        }

        [Test]
        public void A_delete_waiting_for_OK_is_not_followed_by_reopening_the_dialog_to_pair()
        {
            // The notice written for a create told the operator to press OK and reopen the dialog
            // to pair, under a line stating that the database has no authority: after the delete
            // there is nothing to pair with.
            new AuthorityService(_database.Store, null).Create();
            var pending = new PendingDatabase(_database, null);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log)))
            {
                panel.DeleteAuthority();

                Assert.That(panel.AuthorityIsWaiting, Is.True);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.EqualTo(GateTab.PendingDeleteNotice));
                Assert.That(GateTab.PendingDeleteNotice, Does.Not.Contain("pair"));
            }
        }

        [Test]
        public void A_revocation_waiting_for_OK_leaves_inviting_as_it_was()
        {
            // The notice and the dead button are about an authority the gate cannot see yet. A
            // client revoked on the clients page leaves the authority a pairing is answered by as
            // it is, so inviting another client stays as it was while the revocation waits.
            var pending = new PendingDatabase(_database, null);

            using (var panel = new AuthorityPanel(
                pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.CreateAuthority();
                pending.Apply();
                var record = Admit("agent-fictitious", DateTimeOffset.UtcNow);
                panel.Describe();
                Assume.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True,
                    "so what the assertion below reads is the revocation and not the authority");

                Assume.That(panel.Revoke(record.ClientKey), Is.Null);
                panel.Describe();

                Assert.That(panel.AuthorityIsWaiting, Is.False);
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.Empty);
            }
        }

        [Test]
        public void The_clients_page_states_that_a_new_authority_waits_for_OK()
        {
            // This is the one place where holding changes back until OK costs something, and the
            // operator cannot see it: they pressed Create, the first page shows an authority, and a
            // client pairing against the gate is answered out of the database KeePass is holding,
            // which does not have it yet.
            var pending = new PendingDatabase(_database, null);

            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
            {
                Assert.That(panel.AuthorityIsWaiting, Is.False, "before anybody pressed anything");
                Assert.That(Label(panel, GateTab.InviteNoticeName).Visible, Is.False);

                panel.CreateAuthority();

                Assert.That(panel.AuthorityIsWaiting, Is.True);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text,
                    Is.EqualTo(GateTab.PendingAuthorityNotice));
                Assert.That(GateTab.PendingAuthorityNotice, Does.Contain("Press OK"));

                pending.Apply();
                panel.Describe();

                Assert.That(panel.AuthorityIsWaiting, Is.False, "once it is in the database");
            }
        }

        [Test]
        public void A_code_made_before_a_profile_edit_is_withdrawn_by_the_edit()
        {
            // The operator's ruling of 2026-11-08. The dead button stopped a new code, and a code
            // made before the edit stayed in the box, copyable and good, under a band telling the
            // operator to press OK and reopen the dialog to pair: a client could still pair against
            // a list OK is about to change. The edit takes it back, as Cancel does.
            var pending = new PendingDatabase(_database, null);

            using (var book = new InvitationBook(_log))
            using (var panel = new AuthorityPanel(
                pending, new FakePrompt(true), _log, new PendingInvitations(book),
                new DatabaseProfiles(pending, null)))
            {
                panel.CreateAuthority();
                pending.Apply();
                panel.Describe();
                var digest = Digest();

                panel.InviteClient();
                Assume.That(book.For(digest), Is.Not.Empty);
                Assume.That(TextBox(panel, GateTab.InvitationBoxName).Text, Is.Not.Empty);

                Assert.That(ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName).Add("ops"),
                    Does.Contain("available to grant"));

                Assert.That(panel.ProfilesAreWaiting, Is.True);
                Assert.That(book.For(digest), Is.Empty, "the code made on this dialog still pairs");
                Assert.That(TextBox(panel, GateTab.InvitationBoxName).Text, Is.Empty);
                Assert.That(Button(panel, GateTab.CopyButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void A_change_to_the_authority_withdraws_the_dialog_s_code_and_names_an_earlier_code_still_out()
        {
            // The gate resolves a code against the live database until OK, so the page follows the
            // codes of the authority served and not of the authority the dialog holds.
            var pending = new PendingDatabase(_database, null);

            using (var book = new InvitationBook(_log))
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new PendingInvitations(book), null))
            {
                panel.CreateAuthority();
                pending.Apply();
                panel.Describe();
                var digest = Digest();
                panel.InviteClient();
                Assume.That(book.For(digest), Is.Not.Empty);

                panel.RecreateAuthority();

                Assert.That(book.For(digest), Is.Empty, "the code made on this dialog still pairs");
                Assert.That(TextBox(panel, GateTab.InvitationBoxName).Text, Is.Empty);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.EqualTo(GateTab.PendingAuthorityNotice));

                book.Invite(digest);
                panel.Describe();

                Assert.That(Label(panel, GateTab.InvitationLabelName).Text, Does.StartWith("Expires in"));
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.EqualTo(GateTab.PendingCodeOutNotice));
            }
        }

        [Test]
        public void A_code_from_an_accepted_dialog_is_not_the_profile_edit_s_to_take_back()
        {
            // The edit takes back what Cancel would: the codes made on this dialog.
            var pending = new PendingDatabase(_database, null);

            using (var book = new InvitationBook(_log))
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new PendingInvitations(book), null))
            {
                panel.CreateAuthority();
                pending.Apply();
                var digest = Digest();
                var earlier = book.Invite(digest);

                Assume.That(new DatabaseProfiles(pending, null).Add("ops"), Is.Null);
                panel.Describe();

                Assert.That(book.For(digest).Select(invitation => invitation.Id), Is.EqualTo(new[] { earlier.Id }));
            }
        }

        [Test]
        public void A_code_still_out_under_a_profile_edit_is_named_by_the_band()
        {
            // The code from an accepted dialog stays good under the edit, so a band telling the
            // operator to press OK and reopen the dialog to pair stood over a code a program could
            // pair with right then.
            var pending = new PendingDatabase(_database, null);

            using (var book = new InvitationBook(_log))
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new PendingInvitations(book), null))
            {
                panel.CreateAuthority();
                pending.Apply();
                var earlier = book.Invite(Digest());

                Assume.That(new DatabaseProfiles(pending, null).Add("ops"), Is.Null);
                panel.Describe();

                Assume.That(panel.ProfilesAreWaiting, Is.True);
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text,
                    Is.EqualTo(GateTab.PendingCodeOutNotice));
                Assert.That(GateTab.PendingCodeOutNotice, Does.Contain("still pairs"));

                // Brought up to date as the countdown is, since a code runs out on the clock and
                // nothing redraws the tab for it.
                Assume.That(book.Withdraw(earlier.Id), Is.True);
                panel.Tick();

                Assert.That(Label(panel, GateTab.InviteNoticeName).Text,
                    Is.EqualTo(GateTab.PendingProfilesNotice));
            }
        }

        [Test]
        public void No_pairing_is_promised_after_OK_where_no_authority_is_left_to_pair_with()
        {
            var pending = new PendingDatabase(_database, null);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.CreateAuthority();
                Assume.That(new DatabaseProfiles(pending, null).Add("ops"), Is.Null);
                panel.DeleteAuthority();

                Assume.That(panel.ProfilesAreWaiting, Is.True);
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.Empty);
            }
        }

        [Test]
        public void Nobody_can_be_invited_while_a_profile_name_is_still_waiting()
        {
            // The tab holds its acts about names until OK, and a pairing writes its names live and
            // saves. Each act is composed again at OK, so what is left is the direction nothing can
            // decide: a client approved for a profile the operator is part way through removing is
            // admitted to a name that OK takes off the list, where it grants nothing.
            var pending = new PendingDatabase(_database, null);

            using (var panel = new AuthorityPanel(
                pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.CreateAuthority();
                pending.Apply();
                panel.Describe();

                Assume.That(panel.ProfilesAreWaiting, Is.False, "before anybody typed anything");
                Assume.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True,
                    "so what the assertion below reads is this edit and not the authority");

                Assume.That(new DatabaseProfiles(pending, null).Add("ops"), Is.Null);
                panel.Describe();

                Assert.That(panel.ProfilesAreWaiting, Is.True);
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False,
                    "so no new code is handed out against the list this dialog is about to write over");

                // The band under the button is the only place this reason can be given. A dead
                // button does not explain itself, and of the three reasons this was the one the
                // page did not give. The band is sized to its text and hidden when there is none,
                // so the text shows whether the band is visible.
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text,
                    Is.EqualTo(GateTab.PendingProfilesNotice));
                Assert.That(GateTab.PendingProfilesNotice, Does.Contain("Press OK"));

                pending.Apply();
                panel.Describe();

                Assert.That(panel.ProfilesAreWaiting, Is.False, "once it is in the database");
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Text, Is.Empty,
                    "the band takes up a line, so it is empty when there is nothing to report");
            }
        }

        [Test]
        public void Inviting_while_a_profile_name_is_waiting_refuses_the_way_the_button_does()
        {
            // The button is decided by `Describe`, so a profile typed on the second page after
            // the clients page was last drawn leaves a live button over a state that must not
            // hand out a code. The method behind the button has to refuse it too, exactly as it
            // already refuses a waiting authority, or the guard is only as good as the last
            // redraw.
            var pending = new PendingDatabase(_database, null);

            using (var panel = new AuthorityPanel(
                pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.CreateAuthority();
                pending.Apply();
                panel.Describe();

                Assume.That(new DatabaseProfiles(pending, null).Add("ops"), Is.Null);

                // Deliberately not redrawn, which is the state the button cannot cover.
                panel.InviteClient();

                Assert.That(Label(panel, GateTab.ResultLabelName).Text,
                    Is.EqualTo(InvitationText.ProfilesWaiting));
                Assert.That(TextBox(panel, GateTab.InvitationBoxName).Text, Is.Empty,
                    "no code was made, so there is nothing to copy and hand over");
            }
        }

        [Test]
        public void Nobody_can_be_invited_against_an_authority_the_gate_cannot_see_yet()
        {
            // A code handed out now either cannot be spent, or is spent against the authority this
            // dialog is about to replace: the client pairs, is issued a certificate, and OK
            // invalidates it. The notice tells the operator what to do; the dead button is what
            // stops somebody handing out a code anyway.
            var pending = new PendingDatabase(_database, null);

            using (var panel = new AuthorityPanel(
                pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.CreateAuthority();

                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);

                pending.Apply();
                panel.Describe();

                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.True);
            }
        }

        [Test]
        public void A_tab_on_a_database_that_holds_nothing_back_shows_no_waiting_notice()
        {
            // The panel is given whatever database it is given. One that writes as it goes has
            // nothing waiting, ever, and a notice about a dialog it is not on would be nonsense.
            using (var panel = NewPanel(true))
            {
                panel.CreateAuthority();

                Assert.That(panel.AuthorityIsWaiting, Is.False);
                Assert.That(Label(panel, GateTab.InviteNoticeName).Visible, Is.False);
            }
        }

        [Test]
        public void Both_tables_on_the_tab_have_something_to_be_read_aloud()
        {
            // A grid carries no text, so UI automation reports its `AccessibleName` as its name,
            // and no name at all when that is not set. `CONVENTIONS.md` names a grid as one of the
            // few controls that need an accessible name, and names the trap in the same paragraph:
            // the tests that drive a real KeePass point at a control by its `AutomationId`, which
            // comes from `Name`, so the phrase must be a phrase rather than the identifier and must
            // not displace it.
            using (var panel = NewPanel(true))
            {
                var clients = ControlTree.FindByName<DataGridView>(panel, ClientList.ListName);
                var profiles = ControlTree.FindByName<DataGridView>(panel, ProfileList.ListName);

                Assert.That(clients, Is.Not.Null, "the clients page has no grid on it");
                Assert.That(profiles, Is.Not.Null, "the profiles page has no grid on it");

                Assert.That(clients.AccessibleName, Is.EqualTo(ClientList.ListLabel));
                Assert.That(profiles.AccessibleName, Is.EqualTo(ProfileList.ListLabel));

                Assert.That(clients.AccessibleName, Is.Not.EqualTo(clients.Name),
                    "a table announced by its lookup name gives a listener no information");
                Assert.That(profiles.AccessibleName, Is.Not.EqualTo(profiles.Name),
                    "a table announced by its lookup name gives a listener no information");
            }
        }

        [Test]
        public void Several_authorities_offer_the_chooser_in_the_place_create_has()
        {
            Undecided();

            using (var panel = NewPanel(true))
            {
                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.UndecidedHeadline));
                Assert.That(Shown(panel, Button(panel, GateTab.ChooseButtonName)), Is.True);
                Assert.That(Shown(panel, Button(panel, GateTab.CreateButtonName)), Is.False,
                    "there is nothing to create, and four buttons do not fit the row");
                Assert.That(Button(panel, GateTab.RecreateButtonName).Enabled, Is.True);
                Assert.That(Button(panel, GateTab.InviteButtonName).Enabled, Is.False);
            }
        }

        [Test]
        public void One_authority_puts_create_back_where_the_chooser_was()
        {
            using (var panel = NewPanel(true))
            {
                Assert.That(Shown(panel, Button(panel, GateTab.ChooseButtonName)), Is.False);
                Assert.That(Shown(panel, Button(panel, GateTab.CreateButtonName)), Is.True);
            }
        }

        /// <summary>
        /// Whether a control on the authority page is one an operator would see, for the reason
        /// `InvitationPanelTests.OnScreen` gives: `Visible` answers for the whole chain above it,
        /// and a page no window has drawn answers no whatever it was told.
        /// </summary>
        private static bool Shown(AuthorityPanel panel, Control control)
        {
            panel.CreateControl();

            var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
            tabs.SelectedTab = ControlTree.FindByName<TabPage>(panel, GateTab.AuthorityPageName);
            panel.PerformLayout();

            return control.Visible;
        }

        [Test]
        public void The_chooser_on_the_tab_reads_the_audit_the_plugin_handed_it()
        {
            // It read the audit's variable again, which a relative path resolves against wherever
            // KeePass's working directory had moved to, while the audit itself resolved it once.
            var candidates = Undecided();
            var key = StoreSeeds.KeyOf(_database.Store, candidates[0]);
            string admission;
            using (var client = new AuthorityIssuer().IssueClient(key, "agent-audited", new[] { "ops" }).Read())
            {
                var record = AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "ops" }, candidates[0]);
                StoreSeeds.Client(_database.Store, record.Members());
                admission = record.AdmissionKey;
            }

            var audit = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N") + ".jsonl");
            Directory.CreateDirectory(Path.GetDirectoryName(audit));
            File.WriteAllText(audit, "{\"at\":\"2026-09-20T10:30:00Z\",\"admissionKey\":\"" + admission + "\"}\n");

            try
            {
                using (var panel = NewPanel(true))
                {
                    AuthorityChoice asked = null;
                    panel.AuditPath = () => audit;
                    panel.AskToKeepAuthority = (choice, name) =>
                    {
                        asked = choice;
                        return null;
                    };

                    panel.ChooseAuthority();

                    Assert.That(asked.LastSeenKnown, Is.True);
                    Assert.That(asked.Options.Single(o => o.Fingerprint == candidates[0]).Clients.Single().LastSeen,
                        Is.EqualTo(new DateTimeOffset(2026, 9, 20, 10, 30, 0, TimeSpan.Zero)));
                }
            }
            finally
            {
                File.Delete(audit);
            }
        }

        [Test]
        public void Choosing_from_the_tab_waits_for_the_dialog_s_OK_like_everything_else_on_it()
        {
            var candidates = Undecided();

            foreach (var accepted in new[] { false, true })
            {
                var pending = new PendingDatabase(_database, null);
                using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log))
                {
                    panel.AskToKeepAuthority = (choice, name) =>
                    {
                        Assert.That(choice.Options.Select(o => o.Fingerprint), Is.EquivalentTo(candidates));
                        return candidates[1];
                    };

                    panel.ChooseAuthority();

                    Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.PresentHeadline),
                        "the page reads what it is holding");
                    Assert.That(Digest(), Is.Null, "nothing lands before OK");

                    if (accepted)
                    {
                        pending.Apply();
                        Assert.That(Digest(), Is.EqualTo(candidates[1]));
                    }
                    else
                    {
                        pending.Discard();
                        Assert.That(Digest(), Is.Null, "Cancel means Cancel");
                    }
                }
            }
        }

        [Test]
        public void Choosing_nothing_changes_nothing()
        {
            Undecided();

            using (var panel = NewPanel(true))
            {
                panel.AskToKeepAuthority = (choice, name) => null;

                panel.ChooseAuthority();

                Assert.That(Label(panel, GateTab.StatusLabelName).Text, Is.EqualTo(AuthorityDescription.UndecidedHeadline));
                Assert.That(Label(panel, GateTab.ResultLabelName).Text, Is.Empty);
            }
        }

        /// <summary>
        /// Makes the database undecided, as copies that each recreated an authority leave it once
        /// they are merged: authorities side by side and none of them retired, two here. Answers
        /// with their digests.
        /// </summary>
        private string[] Undecided()
        {
            return StoreSeeds.Undecided(_database.Store);
        }

        private AuthorityPanel NewPanel(bool confirm)
        {
            return NewPanel(new FakePrompt(confirm));
        }

        /// <summary>
        /// The panel over the fake database itself, for the panel's own contract with it: see the
        /// fixture's remark for why that is not the path production takes.
        /// </summary>
        private AuthorityPanel NewPanel(IOperatorPrompt prompt)
        {
            return new AuthorityPanel(_database, prompt, _log);
        }

        /// <summary>A client of this authority admitted in the database, answering its admission key.</summary>
        private string AdmittedBy(string authority)
        {
            using (var client = new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(_database.Store, authority), "agent-fictitious", new[] { "reader" }).Read())
            {
                StoreSeeds.Client(_database.Store, AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "reader" }, authority).Members());
                return CertificateDigest.Of(client);
            }
        }

        /// <summary>The authority the panel created, as the key it issues with.</summary>
        private CertifiedKey OwnAuthority()
        {
            return StoreSeeds.KeyOf(_database.Store, Digest());
        }

        /// <summary>A client of the panel's own authority, for the caller to dispose.</summary>
        private X509Certificate2 IssueOwnClient(string name)
        {
            return new AuthorityIssuer().IssueClient(OwnAuthority(), name, new[] { "ops" }).Read();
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

        private static TextBox TextBox(Control panel, string name)
        {
            var box = ControlTree.FindByName<TextBox>(panel, name);
            Assert.That(box, Is.Not.Null, "no box called " + name);
            return box;
        }
    }
}
