using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.UI;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pipeline;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A store kept among several in real databases, `STORE.md` §649: copies of one file that each
    /// made a first authority apart, a file from outside merged in, two copies that kept different
    /// stores apart and a new key brought back over a seal, each brought together by KeePass's own
    /// merge, asked about over the main window through the real chooser's seams and answered
    /// through the real writer, or kept later on the tab's buffer and written by its OK.
    /// </summary>
    /// <remarks>
    /// The dialog itself is answered by the test rather than put on a screen, as in
    /// `AuthorityChooserInRealDatabaseTests`: what is under test here is what the answer writes,
    /// what the database serves after it and whom it admits, and what refuses it.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class KeepStoreInRealDatabaseTests
    {
        private readonly List<TemporaryDatabase> _databases = new List<TemporaryDatabase>();
        private readonly List<X509Certificate2> _clients = new List<X509Certificate2>();
        private GlobalWindowManagerWindows _windows;
        private GroupDialogs _dialogs;
        private Form _owner;
        private TellingPrompt _prompt;
        private int _saves;

        [SetUp]
        public void SetUp()
        {
            _windows = new GlobalWindowManagerWindows();
            _dialogs = new GroupDialogs(_windows, NullGateLog.Instance);
            _dialogs.Start();
            _owner = new Form();
            _ = _owner.Handle;
            _prompt = new TellingPrompt();
            _saves = 0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var client in _clients)
            {
                client.Reset();
            }

            _clients.Clear();
            foreach (var database in _databases)
            {
                database.Dispose();
            }

            _databases.Clear();
            _owner.Dispose();
            _dialogs.Dispose();
            _windows.Dispose();
        }

        [Test]
        public void Copies_made_apart_are_kept_at_the_main_window_written_marked_not_saved_and_served_at_once()
        {
            // `measured-kept-store` K1: two first authorities made apart, synchronized. The answer
            // is written through the writer, the database marked and not saved, the store kept
            // served from the next hold with its own client, the other store's client refused at
            // the admission, and nothing of the other store deleted.
            var ours = MadeApart(out var theirs);
            var ourClient = Paired(ours, "agent-ours");
            var theirClient = Paired(theirs, "agent-theirs");
            var ourKey = KeyOf(ours);
            var theirKey = KeyOf(theirs);
            var ourAuthority = Served(ours);
            theirs.Save();
            Merge(ours, theirs, PwMergeMethod.Synchronize);

            using (var reading = Store(ours).Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
            }

            // Every entry of either store but the summary entry under the key kept, which the
            // keep's write replaces as every write does, `STORE.md` §627.
            string replaced;
            using (var reading = Store(ours).Read())
            using (var alone = reading.AsIf(ourKey))
            {
                replaced = alone.InForce.HeadsInForce.Single().Hex;
            }

            var entries = StoreEntryIds(ours).Where(id => !id.Equals(replaced, StringComparison.OrdinalIgnoreCase)).ToList();
            var deletions = ours.Database.DeletedObjects.Select(deleted => deleted.Uuid.ToHexString()).ToList();
            ours.Database.Modified = false;
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out var writer))
            {
                // A target for each authority that answers the split store's word, `STORE.md`
                // §656, each serving nothing.
                foreach (var held in targets.Current())
                {
                    using (held)
                    {
                        Assert.That(held.Unavailable, Is.Not.Null, "a split store serves nothing");
                        Assert.That(held.Admission(CertificateDigest.Of(ourClient)), Is.Null);
                    }
                }

                var asked = 0;
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    asked++;
                    Assert.That(choice.Split, Is.True);
                    Assert.That(choice.Options.Select(option => option.Name), Is.EquivalentTo(new[] { ourKey, theirKey }));
                    Assert.That(choice.Options.Select(option => option.ClientCount), Is.EqualTo(new[] { 1, 1 }), "each store's own client");
                    return ourKey;
                };

                chooser.AskAll();

                Assert.That(asked, Is.EqualTo(1));
                Assert.That(_prompt.Told, Is.Null);
                Assert.That(_saves, Is.Zero, "the operator saves, as for any other change");
                Assert.That(ours.Database.Modified, Is.True, "and KeePass knows there is something to save");
                Assert.That(StoreEntryIds(ours), Is.SupersetOf(entries), "nothing of either store deleted but the summary entry replaced");
                Assert.That(
                    ours.Database.DeletedObjects.Select(deleted => deleted.Uuid.ToHexString()).Except(deletions).Select(id => id.ToLowerInvariant()),
                    Is.EqualTo(new[] { replaced.ToLowerInvariant() }),
                    "and no deletion record but the replaced summary entry's");
                using (var served = targets.Current().Single())
                {
                    Assert.That(served.Unavailable, Is.Null);
                    Assert.That(served.DatabaseId, Is.EqualTo(ourAuthority), "the store kept is served from the next hold");
                    Assert.That(served.Admission(CertificateDigest.Of(ourClient)), Is.Not.Null, "with its own client");
                    Assert.That(served.Admission(CertificateDigest.Of(theirClient)), Is.Null, "and the other store's client refused");
                }
            }

            ours.SaveCloseAndReopen();
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { ourKey }));
                Assert.That(reading.Found.Select(key => key.Name), Is.EquivalentTo(new[] { ourKey, theirKey }), "the other key found, and set aside");
            }
        }

        [Test]
        public void The_store_set_aside_is_kept_later_at_the_tab_s_OK_and_the_later_answer_replaces_the_first()
        {
            // `measured-kept-store` K4: Choose store on the Store page over a whole store with a key
            // set aside, held on the tab's buffer and written by the dialog's OK through the real
            // writer.
            var ours = MadeApart(out var theirs);
            var ourClient = Paired(ours, "agent-ours");
            var theirClient = Paired(theirs, "agent-theirs");
            var ourKey = KeyOf(ours);
            var theirKey = KeyOf(theirs);
            var theirAuthority = Served(theirs);
            theirs.Save();
            Merge(ours, theirs, PwMergeMethod.Synchronize);
            KeptAtTheMainWindow(ours, ourKey);
            ours.Save();

            var writer = new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, _dialogs, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(ours.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            List<string> listed;
            using (var reading = pending.Store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                listed = reading.Found.Select(key => key.Name).ToList();
            }

            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).KeepStore(theirKey, listed, false);
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            using (var live = Store(ours).Read())
            {
                Assert.That(live.Standing, Is.EqualTo(new[] { ourKey }), "nothing written before OK");
            }

            Assert.That(pending.Apply(), Is.True, "OK wrote the keep");
            Assert.That(pending.Kept, Is.Not.Null);
            Assert.That(pending.Kept.Key, Is.EqualTo(theirKey));
            Assert.That(pending.Kept.SetAside, Is.EqualTo(new[] { ourKey }));

            ours.SaveCloseAndReopen();
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { theirKey }), "the later answer stands");
                Assert.That(StoreAuthorities.Served(reading), Is.EqualTo(theirAuthority));
            }

            using (var targets = Targets(ours))
            using (var served = targets.Current().Single())
            {
                Assert.That(served.Admission(CertificateDigest.Of(theirClient)), Is.Not.Null);
                Assert.That(served.Admission(CertificateDigest.Of(ourClient)), Is.Null);
            }
        }

        [TestCase(PwMergeMethod.Synchronize, false)]
        [TestCase(PwMergeMethod.OverwriteIfNewer, false)]
        [TestCase(PwMergeMethod.OverwriteExisting, false)]
        [TestCase(PwMergeMethod.KeepExisting, false)]
        [TestCase(PwMergeMethod.Synchronize, true)]
        [TestCase(PwMergeMethod.OverwriteIfNewer, true)]
        [TestCase(PwMergeMethod.OverwriteExisting, true)]
        [TestCase(PwMergeMethod.KeepExisting, true)]
        public void A_file_from_outside_is_told_from_the_database_s_own_store_and_set_aside_by_keeping_that(PwMergeMethod method, bool withAnAuthority)
        {
            // `measured-kept-store` K6 and K6a, by Synchronize and by each import method that keeps
            // identifiers: a store under a key of its own, holding a retirement naming no authority
            // of the database and a rule version for a node with no rule of its own, or an authority
            // of its own and a retirement naming the database's authority. Split before; after the
            // database's own store is kept, the database's store as before and served, the node's
            // rule unchanged, and the foreign retirement retiring nothing.
            var ours = Seeded();
            var ourClient = Paired(ours, "agent-ours");
            var ourKey = KeyOf(ours);
            var ourAuthority = Served(ours);
            HashSet<string> before;
            using (var reading = Store(ours).Read())
            {
                before = new HashSet<string>(reading.InForce.Records.Where(record => !record.Is(StoreKinds.Head)).Select(record => record.Hex), StringComparer.Ordinal);
            }

            ours.Save();
            var outside = FromOutside(ours, withAnAuthority ? ourAuthority : null, out var foreignKey);
            Merge(ours, outside, method);

            StoreChoice listed = null;
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split), method + ": " + reading.Reason);
                Assert.That(reading.Standing, Is.EquivalentTo(new[] { ourKey, foreignKey }));
            }

            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    listed = choice;
                    return ourKey;
                };

                chooser.AskAll();
                Assert.That(_prompt.Told, Is.Null);

                var theirs = listed.Options.Single(option => option.Name == foreignKey);
                var mine = listed.Options.Single(option => option.Name == ourKey);
                Assert.That(theirs.ClientCount, Is.Zero, "a file from outside admits no client");
                Assert.That(theirs.Profiles, Is.Empty, "and holds no name");
                Assert.That(theirs.Authority, withAnAuthority ? Is.Not.EqualTo("none") : Is.EqualTo("none"));
                Assert.That(mine.ClientCount, Is.EqualTo(1));
                Assert.That(mine.Authority, Is.EqualTo(AuthorityShown.Of(ourAuthority)));

                using (var served = targets.Current().Single())
                {
                    Assert.That(served.DatabaseId, Is.EqualTo(ourAuthority), "the foreign retirement retires nothing");
                    Assert.That(served.Admission(CertificateDigest.Of(ourClient)), Is.Not.Null);
                }
            }

            ours.SaveCloseAndReopen();
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { ourKey }));
                Assert.That(reading.InForce.Records.Select(record => record.Hex), Is.SupersetOf(before), "the database's store as before, but for its summary entry");
                Assert.That(StoredRules.Of(reading).Named("pf"), Does.Not.Contain(OutsideNode), "the node's rule unchanged");
            }
        }

        [Test]
        public void Copies_that_kept_different_stores_meet_split_are_asked_again_and_settle_every_copy_the_answer_reaches()
        {
            // `measured-kept-store` K3 over two real databases: each copy keeps a different store,
            // and the copies are synchronized. Both keys stand again, a circle; the answer names
            // both earlier keep records and settles the copy; merged into the other copy, it settles
            // that copy as well.
            var ours = MadeApart(out var theirs);
            var ourKey = KeyOf(ours);
            var theirKey = KeyOf(theirs);
            ours.Save();
            theirs.Save();
            Merge(ours, theirs, PwMergeMethod.Synchronize);
            Merge(theirs, ours, PwMergeMethod.Synchronize);
            KeptAtTheMainWindow(ours, ourKey);
            KeptAtTheMainWindow(theirs, theirKey);
            ours.Save();
            theirs.Save();

            Merge(ours, theirs, PwMergeMethod.Synchronize);
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split), "two answers made apart: " + reading.Reason);
                Assert.That(reading.Standing, Is.EquivalentTo(new[] { ourKey, theirKey }));
                Assert.That(reading.KeptRead, Has.Count.GreaterThanOrEqualTo(4), "both answers read, each a stop and a keep record");
            }

            KeptAtTheMainWindow(ours, theirKey);
            ours.Save();
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { theirKey }));
            }

            Merge(theirs, ours, PwMergeMethod.Synchronize);
            using (var reading = Store(theirs).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), "the answer settles the copy it reaches: " + reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { theirKey }));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_new_key_brought_back_over_a_seal_is_settled_by_keeping_either_key(bool keepTheEarlier)
        {
            // `measured-kept-store` K5: a store started again, synchronized into a second copy, the
            // new authority's entry deleted for good and the store sealed again over the earlier
            // key; that copy merged into the second by a method that carries no deletion record
            // splits the second, a circle, the new key meeting the seal's keep record. Keeping either key settles it, the kept store served.
            var started = Seeded();
            var earlier = KeyOf(started);
            var earlierAuthority = Served(started);
            StartAtOk(started);
            started.Save();
            var synchronized = Opened(started);
            var newKey = KeyOf(started);
            var newAuthority = Served(started);
            HashSet<string> counted;
            using (var reading = Store(started).Read())
            {
                counted = new HashSet<string>(reading.InForce.Records.Select(record => record.Hex), StringComparer.Ordinal);
            }

            var made = started.RootGroup.GetEntries(true)
                .Single(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == StoreKinds.Authority && counted.Contains(Hex.Of(entry.Uuid.UuidBytes)));
            made.ParentGroup.Entries.Remove(made);
            started.Database.DeletedObjects.Add(new PwDeletedObject(made.Uuid, DateTime.UtcNow.AddSeconds(1)));
            SealAtOk(started);
            started.Save();
            Merge(synchronized, started, PwMergeMethod.OverwriteExisting);
            using (var reading = Store(synchronized).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split), "the circle: " + reading.Reason);
                Assert.That(reading.Standing, Is.EquivalentTo(new[] { earlier, newKey }));
            }

            KeptAtTheMainWindow(synchronized, keepTheEarlier ? earlier : newKey);
            synchronized.SaveCloseAndReopen();
            using (var reading = Store(synchronized).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { keepTheEarlier ? earlier : newKey }));
                Assert.That(StoreAuthorities.Served(reading), Is.EqualTo(keepTheEarlier ? earlierAuthority : newAuthority), "the kept store served");
            }
        }

        [Test]
        public void A_target_taken_while_the_store_was_split_is_answered_busy_once_a_store_is_kept()
        {
            // `STORE.md` §656: a connection that took the target of its authority while the store
            // was split, and asks once the operator has kept a store, is answered `busy` and asks
            // again, as a target taken while several authorities stood is once an authority is
            // kept; a new connection is served the store kept.
            var ours = Split(out var ourKey, out _);
            string ourAuthority;
            using (var reading = Store(ours).Read())
            using (var alone = reading.AsIf(ourKey))
            {
                ourAuthority = StoreAuthorities.Served(alone);
            }

            using (var targets = Targets(ours))
            {
                var candidates = targets.Current();
                try
                {
                    var own = candidates.Single(candidate => candidate.DatabaseId == ourAuthority);
                    Assume.That(own.Unavailable, Is.EqualTo(StoreWords.Split));

                    KeptAtTheMainWindow(ours, ourKey);

                    Assert.That(ClientCredentials.For(null, own, NullGateLog.Instance).UnavailableError, Is.EqualTo(HeldBackTarget.Busy));
                    using (var served = targets.Current().Single())
                    {
                        Assert.That(served.Unavailable, Is.Null);
                        Assert.That(served.DatabaseId, Is.EqualTo(ourAuthority), "a new connection is served the store kept");
                    }
                }
                finally
                {
                    // codeql[cs/missed-using-statement] one of a list the `finally` disposes, which no `using` holds
                    foreach (var candidate in candidates)
                    {
                        candidate.Dispose();
                    }
                }
            }
        }

        [Test]
        public void A_lock_closes_the_question_and_an_answer_given_as_it_lands_is_not_written()
        {
            var ours = Split(out var ourKey, out _);
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    ((IApprovalScreen)chooser).Locked();
                    return ourKey;
                };

                chooser.AskAll();
                Assert.That(_prompt.Told, Is.Null);
                using (var reading = Store(ours).Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Split), "nothing was kept");
                }

                // KeePass left this database open, its save question canceled, so the question has
                // to come back without an unlock.
                var again = 0;
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    again++;
                    return null;
                };
                chooser.AskAll();
                Assert.That(again, Is.EqualTo(1), "asked again at the next round");
            }
        }

        [Test]
        public void A_merge_under_the_question_bringing_a_third_key_overtakes_the_answer_and_the_question_is_put_again()
        {
            // The chooser is not registered with KeePass's window manager, so a periodic trigger
            // synchronizes under it: the answer was about two keys, and three are found.
            var ours = Split(out var ourKey, out _);
            var third = Seeded();
            third.RootGroup.Uuid = ours.RootGroup.Uuid;
            third.Save();
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                var asked = new List<int>();
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    asked.Add(choice.Options.Count);
                    if (asked.Count == 1)
                    {
                        Merge(ours, third, PwMergeMethod.Synchronize, false);
                    }

                    return ourKey;
                };

                chooser.AskAll();
                Assert.That(asked, Is.EqualTo(new[] { 2 }));
                using (var reading = Store(ours).Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Split), "the answer about two keys is not written over three");
                    Assert.That(reading.Standing, Has.Count.EqualTo(3));
                }

                AuthorityChooserInRealDatabaseTests.Comes(() => asked.Count == 2, "the chooser asks again by itself");
                Assert.That(asked, Is.EqualTo(new[] { 2, 3 }), "the question put again, over three keys");
                using (var reading = Store(ours).Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                    Assert.That(reading.Standing, Is.EqualTo(new[] { ourKey }));
                }
            }
        }

        [Test]
        public void Another_copy_s_answer_brought_under_the_question_decides_the_store_and_the_operator_is_told_what_is_served()
        {
            var ours = Split(out var ourKey, out var theirKey);
            ours.Save();
            var other = Opened(ours);
            var kept = new AuthorityService(Store(other), NullGateLog.Instance).KeepStore(theirKey, new[] { ourKey, theirKey }, true);
            Assert.That(kept.Succeeded, Is.True, kept.Message);
            other.Save();

            var asked = 0;
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    asked++;
                    Merge(ours, other, PwMergeMethod.Synchronize, false);
                    return ourKey;
                };

                chooser.AskAll();
                chooser.AskAll();
            }

            Assert.That(asked, Is.EqualTo(1), "nothing is left to ask");
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { theirKey }), "the other copy's answer stands");
                Assert.That(_prompt.Told, Does.StartWith("The store was not kept: "));
                Assert.That(_prompt.Told, Does.Contain(AuthorityShown.Of(StoreAuthorities.Served(reading))));
            }
        }

        [Test]
        public void Another_copy_s_answer_arriving_under_the_question_is_not_replaced_by_an_answer_given_before_it()
        {
            // Three stores stand here, and another copy that holds two of them kept one. Merged in
            // under the question, its answer leaves the store split between two of the three, with
            // the same keys found, and an answer written over that would replace the other copy's.
            var ours = Split(out var ourKey, out var theirKey);
            ours.Save();
            var other = Opened(ours);
            KeptAtTheMainWindow(other, theirKey);
            var third = Seeded();
            third.RootGroup.Uuid = ours.RootGroup.Uuid;
            Merge(ours, third, PwMergeMethod.Synchronize);
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                var asked = new List<int>();
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    asked.Add(choice.Options.Count);
                    if (asked.Count > 1)
                    {
                        return null;
                    }

                    Merge(ours, other, PwMergeMethod.Synchronize);
                    return ourKey;
                };

                chooser.AskAll();
                using (var reading = Store(ours).Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                    Assert.That(reading.Standing, Is.EquivalentTo(new[] { theirKey, KeyOf(third) }), "the other copy's answer stands");
                }

                chooser.AskAll();
                Assert.That(asked, Is.EqualTo(new[] { 3, 2 }), "the question put again, over the stores that stand");
            }
        }

        [Test]
        public void An_answer_another_copy_gave_as_well_is_told_to_nobody()
        {
            var ours = Split(out var ourKey, out _);
            ours.Save();
            var other = Opened(ours);
            KeptAtTheMainWindow(other, ourKey);
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    Merge(ours, other, PwMergeMethod.Synchronize);
                    return ourKey;
                };

                chooser.AskAll();
                Assert.That(_prompt.Told, Is.Null, "the database is as the operator asked for it");
                using (var reading = Store(ours).Read())
                {
                    Assert.That(reading.Standing, Is.EqualTo(new[] { ourKey }));
                }
            }
        }

        [Test]
        public void An_entry_dialog_on_the_kept_store_s_summary_entry_refuses_the_keep_and_the_operator_is_told()
        {
            // The dialog puts its copy of the entry back at its OK, over the summary entry the keep
            // replaces. Refused, the operator is told, and nothing is written.
            var ours = Split(out var ourKey, out _);
            PwEntry head;
            using (var reading = Store(ours).Read())
            using (var alone = reading.AsIf(ourKey))
            {
                var hex = alone.InForce.HeadsInForce.Single().Hex;
                head = ours.RootGroup.GetEntries(true).Single(entry => entry.Uuid.ToHexString().Equals(hex, StringComparison.OrdinalIgnoreCase));
            }

            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            using (var icons = new ImageList())
            using (var form = new PwEntryForm())
            {
                chooser.AskWhichStoreToKeep = (choice, name) => ourKey;
                form.InitEx(head, PwEditMode.EditExistingEntry, ours.Database, icons, false, false);
                GlobalWindowManager.AddWindow(form);
                try
                {
                    chooser.AskAll();
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_prompt.Told, Is.Not.Null.And.StartsWith("The store could not be kept: "), "named once, as the writer names it");
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Split), "nothing was written");
            }
        }

        [Test]
        public void Database_Maintenance_open_lets_the_keep_be_written()
        {
            // `STORE.md` §626: that dialog holds a copy of the custom data and no entry, and a keep
            // writes no custom data, so nothing of it is taken back.
            var ours = Split(out var ourKey, out _);
            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            using (var form = new DatabaseOperationsForm())
            {
                chooser.AskWhichStoreToKeep = (choice, name) => ourKey;
                form.InitEx(ours.Database);
                GlobalWindowManager.AddWindow(form);
                try
                {
                    chooser.AskAll();
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_prompt.Told, Is.Null);
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Standing, Is.EqualTo(new[] { ourKey }));
            }
        }

        /// <summary>The node a file from outside writes a rule version for, with no rule of its own under the database's key.</summary>
        private static readonly string OutsideNode = new string('b', 32);

        /// <summary>
        /// Copies made apart and synchronized into the first, each with a first authority and a
        /// client of its own: the copy split, with the names of its key and of the other.
        /// </summary>
        private TemporaryDatabase Split(out string ourKey, out string theirKey)
        {
            var ours = MadeApart(out var theirs);
            Paired(ours, "agent-ours");
            Paired(theirs, "agent-theirs");
            ourKey = KeyOf(ours);
            theirKey = KeyOf(theirs);
            theirs.Save();
            Merge(ours, theirs, PwMergeMethod.Synchronize);
            using (var reading = Store(ours).Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
            }

            return ours;
        }

        /// <summary>
        /// Two copies of one saved file, each given a first authority of its own by Create, with
        /// the name pf: the first, and the second in <paramref name="theirs"/>.
        /// </summary>
        private TemporaryDatabase MadeApart(out TemporaryDatabase theirs)
        {
            var origin = New();
            origin.Save();
            var ours = Opened(origin);
            theirs = Opened(origin);
            foreach (var copy in new[] { ours, theirs })
            {
                var created = DatabaseAuthority.Of(copy.Database, NullGateLog.Instance).Create();
                Assume.That(created.Succeeded, Is.True, created.Message);
                StoreSeeds.Name(Store(copy), "pf");
            }

            Assume.That(KeyOf(ours), Is.Not.EqualTo(KeyOf(theirs)), "each copy made a key of its own");
            return ours;
        }

        /// <summary>A new database holding an authority made by Create, with the name pf.</summary>
        private TemporaryDatabase Seeded()
        {
            var database = New();
            var created = DatabaseAuthority.Of(database.Database, NullGateLog.Instance).Create();
            Assume.That(created.Succeeded, Is.True, created.Message);
            StoreSeeds.Name(Store(database), "pf");
            return database;
        }

        /// <summary>
        /// A file from outside, a copy of the database as KeePass matches it, holding a store under
        /// a key of its own: a retirement naming no authority of the database, a rule version for
        /// <see cref="OutsideNode"/> and a summary entry restating both; or, where an authority of
        /// the database is named, an authority of its own made by Create and a retirement of the
        /// database's authority. Saved and opened afresh, as an import opens it.
        /// </summary>
        private TemporaryDatabase FromOutside(TemporaryDatabase database, string retiring, out string keyName)
        {
            var outside = New();
            outside.RootGroup.Uuid = database.RootGroup.Uuid;
            if (retiring != null)
            {
                var created = DatabaseAuthority.Of(outside.Database, NullGateLog.Instance).Create();
                Assume.That(created.Succeeded, Is.True, created.Message);
                StoreSeeds.Retire(Store(outside), retiring);
                keyName = KeyOf(outside);
            }
            else
            {
                var key = StoreComposer.Key("from outside");
                keyName = StoreComposer.KeyName(key);
                var retired = new string('9', 64);
                var version = StoreComposer.RuleVersion(key, StoreComposer.RowObject(OutsideNode, "pf"), "row:RU");
                var records = new[]
                {
                    StoreComposer.Record(key, "retired", "authority:" + retired, StoreComposer.Content(("authority", retired), ("storeKey", StoreComposer.HexOf(key)))),
                    version,
                    StoreComposer.Record(
                        key,
                        "head",
                        "store",
                        StoreComposer.Content(("after", string.Empty), ("height", "1")),
                        1,
                        new[]
                        {
                            StoreComposer.Item(("format", StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")),
                            StoreComposer.Item(("authority", retired), ("kind", "retired")),
                            StoreComposer.Item(("after", string.Empty), ("doc", "row:RU"), ("id", version.Hex), ("kind", "version"), ("object", StoreComposer.RowObject(OutsideNode, "pf"))),
                        }),
                };
                foreach (var record in records)
                {
                    outside.RootGroup.AddEntry(StoreEntries.Of(record), true);
                }
            }

            outside.Save();
            return Opened(outside);
        }

        /// <summary>A client issued by the authority the database serves and admitted with the name pf; its certificate.</summary>
        private X509Certificate2 Paired(TemporaryDatabase database, string name)
        {
            var store = Store(database);
            var served = StoreSeeds.Served(store);
            var authority = StoreSeeds.KeyOf(store, served);
            var client = new AuthorityIssuer().IssueClient(authority, name, new[] { "pf" }).Read();
            _clients.Add(client);
            var record = AdmissionRecord.For(client, DateTimeOffset.UtcNow.AddDays(-1), new[] { "pf" }, served, CertificateDigest.ClientKeyOf(client), null);
            StoreSeeds.Client(store, record.Members());
            return client;
        }

        /// <summary>
        /// Another copy brought into this one by KeePass's merge, the other copy opened afresh from
        /// its saved file, as KeePass's synchronize and import open it.
        /// </summary>
        private void Merge(TemporaryDatabase into, TemporaryDatabase from, PwMergeMethod method, bool fromTheFile = true)
        {
            if (fromTheFile)
            {
                from.Save();
                var opened = Opened(from);
                into.Database.MergeIn(opened.Database, method, null);
                return;
            }

            into.Database.MergeIn(from.Database, method, null);
        }

        [Test]
        public void A_keep_writes_into_the_kept_store_s_group_and_protects_its_own_key_again()
        {
            // `STORE.md` §606 and §628, for a store split and for a store set aside kept later.
            var database = Split(out var ourKey, out var theirKey);
            var groups = database.Database.RootGroup.GetGroups(true)
                .Where(group => StoreFormat.IsGroupIdentifier(group.Uuid.UuidBytes))
                .ToDictionary(group => KeyUnder(database, group), StringComparer.Ordinal);
            Assert.That(groups.Keys, Is.EquivalentTo(new[] { ourKey, theirKey }), "a group for each store");
            var authorities = groups.ToDictionary(
                pair => pair.Key, pair => pair.Value.Entries.Single(entry => entry.Strings.ReadSafe("KPG.Kind") == "authority"), StringComparer.Ordinal);

            foreach (var kept in new[] { ourKey, theirKey })
            {
                var aside = kept == ourKey ? theirKey : ourKey;
                foreach (var authority in authorities.Values)
                {
                    authority.Strings.Set("KPG.Data", authority.Strings.Get("KPG.Data").WithProtection(false));
                }

                var untouched = groups[aside].Entries.Select(entry => entry.Uuid).ToList();
                using (var reading = Store(database).Read())
                {
                    var listed = reading.Found.Select(key => key.Name).ToList();
                    var answer = new AuthorityService(Store(database), NullGateLog.Instance).KeepStore(kept, listed, reading.State == StoreState.Split);
                    Assert.That(answer.Succeeded, Is.True, answer.Message);
                }

                Assert.That(
                    database.Database.RootGroup.GetGroups(true).Count(group => StoreFormat.IsGroupIdentifier(group.Uuid.UuidBytes)), Is.EqualTo(2), "no group made");
                Assert.That(groups[aside].Entries.Select(entry => entry.Uuid), Is.EqualTo(untouched), "nothing written into the group of the store set aside");
                Assert.That(authorities[kept].Strings.Get("KPG.Data").IsProtected, Is.True, "the kept store's key");
                Assert.That(authorities[aside].Strings.Get("KPG.Data").IsProtected, Is.False, "an entry of the store set aside is left alone");
            }
        }

        [Test]
        public void Nothing_is_written_at_an_open_a_read_an_unlock_or_a_synchronize_over_a_store_a_write_would_repair()
        {
            // `STORE.md` §630. Each copy holds everything a write sets right: an entry edited, the
            // key's content unprotected, and a recycle bin no version records.
            var ours = Seeded();
            ours.Save();
            var theirs = Opened(ours);
            Spoiled(theirs, "edited there");
            Spoiled(ours, "edited here");
            ours.Database.Modified = false;

            using (var targets = Targets(ours))
            using (var chooser = Chooser(targets, out _))
            {
                chooser.AskWhichStoreToKeep = (choice, name) => throw new AssertionException("nothing is to be asked");
                Untouched(ours, targets, chooser, false);

                Merge(ours, theirs, PwMergeMethod.Synchronize);
                Untouched(ours, targets, chooser, ours.Database.Modified);
            }

            Assert.That(_saves, Is.Zero);
        }

        /// <summary>An entry of the store edited, the key's content unprotected and a recycle bin made.</summary>
        private static void Spoiled(TemporaryDatabase database, string title)
        {
            var name = database.RootGroup.GetEntries(true).Single(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == StoreKinds.Profile);
            name.CreateBackup(null);
            name.Strings.Set(StoreComposer.Data, new KeePassLib.Security.ProtectedString(false, title));
            name.Touch(true, false);
            var authority = database.RootGroup.GetEntries(true).Single(entry => entry.Strings.ReadSafe(StoreComposer.Kind) == StoreKinds.Authority);
            authority.Strings.Set(StoreComposer.Data, authority.Strings.Get(StoreComposer.Data).WithProtection(false));
            var bin = new PwGroup(true, true, "Recycle Bin", PwIcon.TrashBin);
            database.RootGroup.AddGroup(bin, true);
            database.Database.RecycleBinEnabled = true;
            database.Database.RecycleBinUuid = bin.Uuid;
        }

        /// <summary>That the store is served through every reader of it, and no entry changed.</summary>
        private static void Untouched(TemporaryDatabase database, OpenDatabaseTargets targets, AuthorityChooser chooser, bool modified)
        {
            var before = Entries(database);
            targets.Unlock(database.Path);
            chooser.AskAll();
            using (var served = targets.Current().Single())
            {
                Assert.That(served.Unavailable, Is.Null);
                Assert.That(served.Admission(new string('a', 64)), Is.Null);
            }

            Assert.That(Entries(database), Is.EqualTo(before));
            Assert.That(database.Database.Modified, Is.EqualTo(modified), "the database's mark");
        }

        /// <summary>Every entry with its place, its time, its revisions and its strings, and every deletion record.</summary>
        private static List<string> Entries(TemporaryDatabase database)
        {
            return database.RootGroup.GetEntries(true)
                .Select(entry => string.Join(
                    "\n",
                    new[]
                    {
                        entry.Uuid.ToHexString(), entry.ParentGroup.Uuid.ToHexString(),
                        entry.LastModificationTime.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        entry.History.UCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    }.Concat(entry.Strings.Select(pair => pair.Key + "=" + pair.Value.IsProtected + ":" + pair.Value.ReadString()))))
                .Concat(database.Database.DeletedObjects.Select(deleted => deleted.Uuid.ToHexString()))
                .ToList();
        }

        /// <summary>The name of the store key whose authority lies in this group.</summary>
        private static string KeyUnder(TemporaryDatabase database, PwGroup group)
        {
            var held = group.Entries.Select(entry => entry.Uuid.ToHexString().ToLowerInvariant()).ToList();
            using (var reading = Store(database).Read())
            {
                return reading.Found.Select(key => key.Name).Single(name =>
                {
                    using (var alone = reading.AsIf(name))
                    {
                        return alone.InForce.Records.Any(record => record.Is(StoreKinds.Authority) && held.Contains(record.Hex));
                    }
                });
            }
        }

        [Test]
        public void A_bin_only_the_store_set_aside_records_stays_out_of_reach()
        {
            // `STORE.md` §619 and §649: each copy's Create made a bin of its own, and a synchronize
            // keeps the bin of a single copy.
            var ours = MadeApart(out var theirs);
            var ourKey = KeyOf(ours);
            var theirBin = KdbxVault.Bin(theirs.Database, theirs.RootGroup).Uuid;
            Assume.That(theirBin, Is.Not.EqualTo(ours.Database.RecycleBinUuid));
            theirs.Save();
            Merge(ours, theirs, PwMergeMethod.Synchronize);
            Assume.That(ours.Database.RecycleBinUuid, Is.Not.EqualTo(theirBin));
            Assume.That(ours.RootGroup.FindGroup(theirBin, true), Is.Not.Null, "an ordinary group from now on");

            KeptAtTheMainWindow(ours, ourKey);

            var vault = new KdbxVault(ours.Database, new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, null), TestTags.Fixed, null);
            Assert.That(vault.Group(theirBin.ToHexString()), Is.Null, "served by no route");
            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Has.Member(KeePassGate.Hex.Of(theirBin.UuidBytes)), "recorded in the store kept");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_later_keep_leaves_a_released_bin_released_and_takes_over_a_bin_recorded_since(bool keepDeleted)
        {
            // `STORE.md` §619: the bin of the store set aside is taken over by the keep and then
            // released. Its own copy goes on writing and records another bin there, and a third
            // store arrives, so the operator is asked again. The keep's own record may be gone by
            // hand, the summary entry carrying it.
            var ours = MadeApart(out var theirs);
            var ourKey = KeyOf(ours);
            var theirBin = KeePassGate.Hex.Of(theirs.Database.RecycleBinUuid.UuidBytes);
            Merge(ours, theirs, PwMergeMethod.Synchronize);
            KeptAtTheMainWindow(ours, ourKey);
            StoreAct release;
            using (var reading = Store(ours).Read())
            {
                var former = BinActs.Releasable(reading).Single(bin => bin.Group == theirBin);
                release = BinActs.Release(reading, former.Group, former.Standing, former.Lost);
            }

            Assert.That(Store(ours).Write(new[] { release }).Taken, Is.True);
            if (keepDeleted)
            {
                var kept = ours.RootGroup.GetEntries(true).Single(
                    entry => entry.Strings.ReadSafe(StoreComposer.Kind) == StoreKinds.Kept && entry.Strings.ReadSafe(StoreComposer.Data).Contains(KeyOf(theirs)));
                kept.ParentGroup.Entries.Remove(kept);
                ours.Database.DeletedObjects.Add(new PwDeletedObject(kept.Uuid, DateTime.UtcNow));
            }

            var later = new PwGroup(true, true, "Later bin", PwIcon.TrashBin);
            theirs.RootGroup.AddGroup(later, true);
            theirs.Database.RecycleBinUuid = later.Uuid;
            theirs.Database.RecycleBinChanged = ours.Database.RecycleBinChanged.AddDays(-1);
            StoreSeeds.Name(Store(theirs), "later");
            Merge(ours, theirs, PwMergeMethod.Synchronize);

            var third = Seeded();
            third.RootGroup.Uuid = ours.RootGroup.Uuid;
            Merge(ours, third, PwMergeMethod.Synchronize);
            Assume.That(ours.Database.RecycleBinUuid, Is.Not.EqualTo(later.Uuid), "the later bin is an ordinary group here");

            KeptAtTheMainWindow(ours, ourKey);

            using (var reading = Store(ours).Read())
            {
                Assert.That(reading.InForce.BinsOutOfReach, Has.No.Member(theirBin), "released, and not taken over again");
                Assert.That(reading.InForce.BinsOutOfReach, Has.Member(KeePassGate.Hex.Of(later.Uuid.UuidBytes)), "recorded since in the store set aside");
                Assert.That(reading.InForce.BinsOutOfReach, Has.Member(KeePassGate.Hex.Of(third.Database.RecycleBinUuid.UuidBytes)), "the third store's");
            }
        }

        /// <summary>The key named kept through the real chooser and writer, answered by the test.</summary>
        private void KeptAtTheMainWindow(TemporaryDatabase database, string keyName)
        {
            using (var targets = Targets(database))
            using (var chooser = Chooser(targets, out _))
            {
                var asked = 0;
                chooser.AskWhichStoreToKeep = (choice, name) =>
                {
                    asked++;
                    return keyName;
                };

                chooser.AskAll();
                Assert.That(asked, Is.EqualTo(1), "asked which store to keep");
                Assert.That(_prompt.Told, Is.Null, "and the answer written");
            }

            using (var reading = Store(database).Read())
            {
                Assert.That(reading.Standing, Is.EqualTo(new[] { keyName }), "exactly the key kept stands");
            }
        }

        /// <summary>Start store again pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void StartAtOk(TemporaryDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).StartAgain();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the start");
        }

        /// <summary>Seal store again pressed on the tab's buffer over the live database, and the dialog's OK.</summary>
        private static void SealAtOk(TemporaryDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, NullGateLog.Instance);
            var pending = new PendingDatabase(new OpenDatabase(database.Database, delegate { }, writer, NullGateLog.Instance), NullGateLog.Instance);
            var pressed = new AuthorityService(pending.Store, NullGateLog.Instance).Seal();
            Assert.That(pressed.Succeeded, Is.True, pressed.Message);
            Assert.That(pending.Apply(), Is.True, "OK wrote the seal");
        }

        private OpenDatabaseTargets Targets(TemporaryDatabase database)
        {
            var writer = new DatabaseWriter(CurrentThread.Instance, saved => _saves++, null, _dialogs, NullGateLog.Instance);
            return new OpenDatabaseTargets(delegate { return new List<PwDatabase> { database.Database }; }, writer, NullGateLog.Instance);
        }

        private AuthorityChooser Chooser(OpenDatabaseTargets targets, out DatabaseWriter writer)
        {
            writer = new DatabaseWriter(CurrentThread.Instance, saved => _saves++, null, _dialogs, NullGateLog.Instance);
            return new AuthorityChooser(new NoEvents(), targets, writer, _owner, null, _prompt, null, NullGateLog.Instance)
            {
                After = Waited,
                AskWhichToKeep = (choice, name) =>
                {
                    Assert.Fail("no authority is asked about over a split store");
                    return null;
                },
            };
        }

        private TemporaryDatabase New()
        {
            var database = TemporaryDatabase.New();
            _databases.Add(database);
            return database;
        }

        /// <summary>A saved database opened afresh from a copy of its file.</summary>
        private TemporaryDatabase Opened(TemporaryDatabase saved)
        {
            var copy = New();
            File.Copy(saved.Path, copy.Path, true);
            copy.Reopen();
            return copy;
        }

        private static IGateStore Store(TemporaryDatabase database)
        {
            return new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance);
        }

        private static string KeyOf(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return reading.InForce.Key.Name;
            }
        }

        private static string Served(TemporaryDatabase database)
        {
            using (var reading = Store(database).Read())
            {
                return StoreAuthorities.Served(reading);
            }
        }

        /// <summary>The identifiers of every entry of the plugin's store.</summary>
        private static List<string> StoreEntryIds(TemporaryDatabase database)
        {
            return database.RootGroup.GetEntries(true)
                .Where(entry => entry.Strings.ReadSafe(StoreComposer.Kind).Length > 0)
                .Select(entry => entry.Uuid.ToHexString())
                .ToList();
        }

        /// <summary>The chooser's timer, as a wait where the test stands.</summary>
        private static void Waited(TimeSpan delay, Action work)
        {
            Thread.Sleep(delay);
            work();
        }

        private sealed class NoEvents : IDatabaseEvents
        {
            public event EventHandler<GateDatabaseEventArgs> Opened
            {
                add { }
                remove { }
            }

            public event EventHandler Closing
            {
                add { }
                remove { }
            }

            public event EventHandler<GateDatabaseEventArgs> Closed
            {
                add { }
                remove { }
            }

            public event EventHandler<GateDatabaseEventArgs> Saved
            {
                add { }
                remove { }
            }
        }

        private sealed class TellingPrompt : IOperatorPrompt
        {
            public string Told { get; private set; }

            public bool Confirm(string title, string question)
            {
                return false;
            }

            public void Tell(string title, string news)
            {
                Told = news;
            }
        }
    }
}
