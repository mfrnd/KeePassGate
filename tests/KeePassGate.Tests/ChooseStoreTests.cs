using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Choose store on the Store page, `STORE.md` §649: the other store kept later, over a whole
    /// store with keys set aside, held for the settings dialog's OK as every press on the tab is.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class ChooseStoreTests
    {
        private FakeGateDatabase _database;
        private RecordingGateLog _log;
        private string _own;
        private string _foreign;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingGateLog();
            _database = new FakeGateDatabase();
            StoreChooserTests.OwnAndForeign(_database.Records, out _own, out _foreign);
            using (var reading = _database.Store.Read())
            {
                Assume.That(new AuthorityService(_database.Store, NullGateLog.Instance).KeepStore(_own, reading.Found.Select(key => key.Name).ToList(), true).Succeeded, Is.True);
            }
        }

        [Test]
        public void The_Store_page_counts_the_keys_and_offers_Choose_store_over_a_store_with_keys_set_aside()
        {
            using (var reading = _database.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                var page = StorePanel.Of(true, reading, reading, null, null);
                Assert.That(page.CanChoose, Is.True);
                Assert.That(page.Rows[page.Rows.Count - 1].Name, Is.EqualTo("Store keys"));
                Assert.That(page.Rows[page.Rows.Count - 1].Value, Is.EqualTo(StorePanel.Keys(2, 1)));
                Assert.That(StorePanel.Keys(2, 1), Is.EqualTo("2 found, 1 set aside"));
            }

            var single = new MemoryStore();
            StoreSeeds.Authority(single);
            using (var reading = single.Read())
            {
                var page = StorePanel.Of(true, reading, reading, null, null);
                Assert.That(page.CanChoose, Is.False, "a single key found");
                Assert.That(page.Rows.Select(row => row.Name), Has.None.EqualTo("Store keys"));
            }
        }

        [Test]
        public void Choose_store_holds_the_keep_for_OK_the_pages_reading_the_store_kept_and_Cancel_drops_it()
        {
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                StoreChoice listed = null;
                panel.AskToKeepStore = (choice, name) =>
                {
                    listed = choice;
                    return _foreign;
                };

                panel.ChooseStore();

                Assert.That(listed.Split, Is.False, "over a whole store");
                Assert.That(listed.Options.Select(option => option.Name), Is.EquivalentTo(new[] { _own, _foreign }), "every key found");
                Assert.That(listed.Options.Single(option => option.Name == _own).State, Is.EqualTo("kept"), "the store that stands, not kept again");
                Assert.That(listed.Options.Single(option => option.Name == _foreign).State, Is.EqualTo("set aside"));
                Assert.That(pending.Waiting, Is.True, "the keep held");
                Assert.That(((IPendingChanges)pending).KeepWaiting, Is.True);
                using (var buffered = pending.Store.Read())
                {
                    Assert.That(buffered.Standing, Is.EqualTo(new[] { _foreign }), "the pages read the store kept");
                }

                using (var live = _database.Store.Read())
                {
                    Assert.That(live.Standing, Is.EqualTo(new[] { _own }), "nothing lands before OK");
                }

                var invite = ControlTree.FindByName<Button>(panel, GateTab.InviteButtonName);
                Assert.That(invite.Enabled, Is.False, "no code while the keep waits");
            }

            pending.Discard();
            using (var live = _database.Store.Read())
            {
                Assert.That(live.Standing, Is.EqualTo(new[] { _own }), "Cancel drops the keep");
            }

            var accepted = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(accepted, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.AskToKeepStore = (choice, name) => _foreign;
                panel.ChooseStore();
            }

            accepted.Apply();
            Assert.That(accepted.Kept, Is.Not.Null,
                "the store kept, which the audit's line at OK is written from");
            Assert.That(accepted.Kept.Key, Is.EqualTo(_foreign));
            using (var live = _database.Store.Read())
            {
                Assert.That(live.Standing, Is.EqualTo(new[] { _foreign }), "OK writes the keep");
            }
        }

        [Test]
        public void A_store_set_aside_is_listed_with_the_clients_keeping_it_would_admit()
        {
            using (var reading = _database.Store.Read())
            {
                Assume.That(new AuthorityService(_database.Store, NullGateLog.Instance).KeepStore(_foreign, reading.Found.Select(key => key.Name).ToList(), false).Succeeded, Is.True);
            }

            using (var reading = _database.Store.Read())
            {
                var set = StoreChoice.From(reading, _database.Store.Line, null, _log).Options.Single(option => option.Name == _own);
                Assert.That(set.State, Is.EqualTo("set aside"));
                Assert.That(set.CanKeep, Is.True);
                Assert.That(set.Clients, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void A_store_is_not_kept_while_a_press_made_over_the_store_that_stands_waits()
        {
            // The revocation or the name pressed over the store that stands would be written into
            // the store kept, and be missing from its own once that store is kept again.
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                StoreSeeds.Name(pending.Store, "early");
                panel.AskToKeepStore = (choice, name) =>
                {
                    Assert.Fail("the operator was asked for the store to keep");
                    return null;
                };
                panel.ChooseStore();
                Assert.That(
                    Result(panel),
                    Is.EqualTo("The store could not be kept: other changes made on this dialog wait for its OK or Cancel"));
            }

            pending.Apply();
            using (var live = _database.Store.Read())
            {
                Assert.That(live.Standing, Is.EqualTo(new[] { _own }));
                Assert.That(ProfileNames.Of(live).Holds("early"), Is.True, "written into the store it was pressed over");
            }
        }

        [Test]
        public void A_store_kept_is_not_kept_otherwise_before_its_Cancel()
        {
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.AskToKeepStore = (choice, name) => _foreign;
                panel.ChooseStore();
                panel.AskToKeepStore = (choice, name) =>
                {
                    Assert.Fail("the operator was asked again for the store to keep");
                    return null;
                };
                panel.ChooseStore();
                Assert.That(
                    Result(panel),
                    Is.EqualTo("The store could not be kept: a store kept waits for this dialog's OK. Cancel takes the keep back"));
            }

            pending.Discard();
        }

        [Test]
        public void A_start_is_refused_while_a_keep_waits_and_a_keep_while_a_start_waits()
        {
            var pending = new PendingDatabase(_database, _log);
            var prompt = new FakePrompt(true);
            using (var panel = new AuthorityPanel(pending, prompt, _log, new InvitationBook(_log), null))
            {
                panel.AskToKeepStore = (choice, name) => _foreign;
                panel.ChooseStore();
                panel.StartStoreAgain();
                using (var buffered = pending.Store.Read())
                {
                    Assert.That(buffered.Standing, Is.EqualTo(new[] { _foreign }), "no start beside the keep");
                }

                Assert.That(((IPendingChanges)pending).StartWaiting, Is.False);
                Assert.That(
                    Result(panel),
                    Does.EndWith(": a store kept waits for this dialog's OK. Cancel takes the keep back"),
                    "the start refused, and why");
            }

            pending.Discard();

            var started = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(started, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.StartStoreAgain();
                Assume.That(((IPendingChanges)started).StartWaiting, Is.True);
                var asked = 0;
                panel.AskToKeepStore = (choice, name) =>
                {
                    asked++;
                    return _foreign;
                };
                panel.ChooseStore();
                Assert.That(asked, Is.Zero, "the operator is not asked for a store to keep");
                Assert.That(((IPendingChanges)started).KeepWaiting, Is.False, "no keep beside the start");
                Assert.That(
                    Result(panel),
                    Is.EqualTo("The store could not be kept: a store started again waits for this dialog's OK. Cancel takes the start back"),
                    "the keep refused, and why");
            }

            started.Discard();
        }

        [Test]
        public void A_seal_is_refused_while_a_keep_waits_and_a_keep_while_a_seal_waits()
        {
            // A seal is written first over a stopped store and a keep first over several keys
            // found, and neither behind the other: held together, OK would leave the seal or the
            // keep out. Each waits for the other's Cancel, as a start and a keep do.
            var keeping = new PendingRecords(() => _database.Store);
            using (var reading = keeping.Read())
            {
                string refused;
                var keep = KeepActs.Keep(reading, _foreign, out refused);
                Assume.That(keeping.Write(new[] { keep }).Taken, Is.True);
                var seal = new StoreAct(SealActs.Name, StoreRecords.Two, _foreign, new[] { StoreRecord.Compose(StoreRecords.Two, StoreKinds.Removed, new System.Collections.Generic.Dictionary<string, string> { { StoreKinds.NameMember, "pf" } }) }, null, seals: true);
                var withheld = keeping.Write(new[] { seal });
                Assert.That(withheld.Taken, Is.False);
                Assert.That(withheld.Reason, Is.EqualTo("a store kept waits for this dialog's OK. Cancel takes the keep back"));
                seal.Forget();
            }

            keeping.Discard();

            // The store under the key kept stopped: a summary entry deleted that nothing in force
            // replaces. The seal is held, and the keep of the key set aside is refused beside it.
            using (var reading = _database.Store.Read())
            {
                var own = reading.Found.Single(found => found.Name == _own).Bytes;
                _database.Records.Delete(StoreComposer.IdentifierOf(own, "head", "store", 7, new string('a', 64)));
            }

            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.AskToSeal = summary => true;
                panel.SealAgain();
                Assume.That(((IPendingChanges)pending).SealWaiting, Is.True, Result(panel));

                panel.AskToKeepStore = (choice, name) => _foreign;
                panel.ChooseStore();
                Assert.That(((IPendingChanges)pending).KeepWaiting, Is.False, "no keep beside the seal");
                Assert.That(
                    Result(panel),
                    Is.EqualTo("The store could not be kept: a seal waits for this dialog's OK. Cancel takes the seal back"));
            }

            pending.Discard();
        }

        [Test]
        public void A_seal_is_refused_before_its_dialog_while_a_press_made_before_the_store_stopped_waits()
        {
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                StoreSeeds.Name(pending.Store, "early");
                using (var reading = _database.Store.Read())
                {
                    var own = reading.Found.Single(found => found.Name == _own).Bytes;
                    _database.Records.Delete(StoreComposer.IdentifierOf(own, "head", "store", 7, new string('a', 64)));
                }

                panel.AskToSeal = summary =>
                {
                    Assert.Fail("the operator was asked about the seal");
                    return false;
                };
                panel.SealAgain();
                Assert.That(
                    Result(panel),
                    Is.EqualTo("The store could not be sealed again: other changes made on this dialog wait for its OK or Cancel"));
            }

            pending.Discard();
        }

        [Test]
        public void A_keep_that_no_longer_applies_at_OK_is_left_out_and_named_and_the_acts_after_it_are_written()
        {
            // Another copy's answer arrives under the dialog and keeps the same store: at OK the
            // keep has nothing left to set aside, and is left out and named; the name pressed after
            // it, composed over the store kept, is composed again over the store as it stands and
            // written.
            var pending = new PendingDatabase(_database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.AskToKeepStore = (choice, name) => _foreign;
                panel.ChooseStore();
                Assume.That(((IPendingChanges)pending).KeepWaiting, Is.True);
                StoreSeeds.Name(pending.Store, "late");
            }

            using (var reading = _database.Store.Read())
            {
                Assume.That(
                    new AuthorityService(_database.Store, NullGateLog.Instance).KeepStore(_foreign, reading.Found.Select(key => key.Name).ToList(), false).Succeeded,
                    Is.True);
            }

            Assert.That(pending.Apply(), Is.True, "the name is written");
            Assert.That(pending.Kept, Is.Null, "no keep landed");
            Assert.That(
                _log.Warnings.Select(entry => entry.Message),
                Has.Some.Matches<string>(line => line.Contains(KeepActs.Name) && line.Contains("not written at OK, since the store key to keep is the only key that stands")));
            using (var live = _database.Store.Read())
            {
                Assert.That(live.Standing, Is.EqualTo(new[] { _foreign }));
                Assert.That(ProfileNames.Of(live).Names, Does.Contain("late"), "the act after the keep, written over the store as it stands");
            }
        }

        [Test]
        public void A_keep_is_left_out_at_OK_where_another_copy_kept_a_store_under_the_dialog()
        {
            // The other copy was taken before this copy's answer and keeps the same store as it.
            // Its keep record is unknown to the keep pressed here, which would leave both stores
            // standing over a store that was whole.
            var database = new FakeGateDatabase();
            StoreChooserTests.OwnAndForeign(database.Records, out _own, out _foreign);
            var other = database.Records.Copy();
            Keep(database.Records, _own);
            Keep(other, _own);

            var pending = new PendingDatabase(database, _log);
            using (var panel = new AuthorityPanel(pending, new FakePrompt(true), _log, new InvitationBook(_log), null))
            {
                panel.AskToKeepStore = (choice, name) => _foreign;
                panel.ChooseStore();
                Assert.That(((IPendingChanges)pending).KeepWaiting, Is.True);
            }

            database.Records.Synchronize(other);
            pending.Apply();

            Assert.That(pending.Kept, Is.Null, "no keep landed");
            Assert.That(
                _log.Warnings.Select(entry => entry.Message),
                Has.Some.Matches<string>(line => line.Contains(KeepActs.Name) && line.Contains("a store was kept or started again elsewhere since")));
            using (var live = database.Store.Read())
            {
                Assert.That(live.State, Is.EqualTo(StoreState.Whole), live.Reason);
                Assert.That(live.Standing, Is.EqualTo(new[] { _own }));
            }
        }

        private static void Keep(MemoryStore store, string name)
        {
            using (var reading = store.Read())
            {
                Assert.That(new AuthorityService(store, NullGateLog.Instance).KeepStore(name, reading.Found.Select(key => key.Name).ToList(), true).Succeeded, Is.True);
            }
        }

        /// <summary>The line under the pages, where a press refused is named.</summary>
        private static string Result(Control panel)
        {
            return ControlTree.FindByName<Label>(panel, GateTab.ResultLabelName).Text;
        }
    }
}
