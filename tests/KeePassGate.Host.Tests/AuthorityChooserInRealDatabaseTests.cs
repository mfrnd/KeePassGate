using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.UI;
using KeePassLib;
using KeePassLib.Keys;
using KeePassLib.Serialization;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// Asking the operator which authority to keep, and writing the answer, against a real
    /// database and KeePass's own dialogs.
    /// </summary>
    /// <remarks>
    /// The dialog itself is answered by the test rather than put on a screen: what is under test
    /// here is when it is asked, how often, and what the answer does to the database. The one test
    /// that shows the windows is about a lock closing them.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class AuthorityChooserInRealDatabaseTests
    {
        private TemporaryDatabase _database;
        private GlobalWindowManagerWindows _windows;
        private GroupDialogs _dialogs;
        private DatabaseWriter _writer;
        private OpenDatabaseTargets _targets;
        private Form _owner;
        private TellingPrompt _prompt;
        private AuthorityChooser _chooser;
        private string[] _candidates;
        private int _saves;
        private int _asked;
        private string _answer;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _candidates = Undecided(_database);
            _database.Save();

            _windows = new GlobalWindowManagerWindows();
            _dialogs = new GroupDialogs(_windows, NullGateLog.Instance);
            _dialogs.Start();

            _saves = 0;
            _writer = new DatabaseWriter(CurrentThread.Instance, database => _saves++, null, _dialogs, NullGateLog.Instance);
            _targets = new OpenDatabaseTargets(
                delegate { return new List<PwDatabase> { _database.Database }; }, _writer, NullGateLog.Instance);

            _owner = new Form();
            _ = _owner.Handle;
            _prompt = new TellingPrompt();
            _chooser = new AuthorityChooser(
                new NoEvents(), _targets, _writer, _owner, null, _prompt, null, NullGateLog.Instance);

            _asked = 0;
            _answer = null;
            _chooser.After = Waited;
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                _asked++;
                Assert.That(choice.Options.Select(o => o.Fingerprint), Is.EquivalentTo(_candidates));
                return _answer;
            };
        }

        [TearDown]
        public void TearDown()
        {
            _chooser.Dispose();
            _owner.Dispose();
            _targets.Dispose();
            _dialogs.Dispose();
            _windows.Dispose();
            _database.Dispose();
        }

        [Test]
        public void A_choice_is_written_marked_and_not_saved_and_serving_starts_at_once()
        {
            _answer = _candidates[0];
            _database.Database.Modified = false;
            var loser = EntryOf(_candidates[1]);

            _chooser.AskAll();

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(_saves, Is.Zero, "the operator saves, as they would any other change");
            Assert.That(_database.Database.Modified, Is.True, "and KeePass knows there is something to save");
            Assert.That(Retired(_candidates[1]), Is.True);
            Assert.That(_database.RootGroup.FindEntry(loser, true), Is.Null,
                "the entry of the authority not kept is deleted in the same write");
            Assert.That(_database.Database.DeletedObjects.Any(deleted => deleted.Uuid.Equals(loser)), Is.True,
                "with a deletion record");

            using (var served = _targets.Current().Single())
            {
                Assert.That(served.DatabaseId, Is.EqualTo(_candidates[0]));
                Assert.That(served.Unavailable, Is.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        [Desktop]
        public void A_lock_closes_the_window_that_asks(bool split)
        {
            // The windows themselves, where the tests around answer for the operator: a lock has
            // to reach whichever stands. The deadline closes a window the lock left standing, so
            // that a failure ends.
            using (var database = TemporaryDatabase.New())
            {
                if (split)
                {
                    StoreSeeds.Authority(new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance));
                    Foreign(database.Database, StoreComposer.Key("from outside"));
                }
                else
                {
                    Undecided(database);
                }

                var writer = new DatabaseWriter(CurrentThread.Instance, saved => _saves++, null, _dialogs, NullGateLog.Instance);
                using (var targets = new OpenDatabaseTargets(delegate { return new List<PwDatabase> { database.Database }; }, writer, NullGateLog.Instance))
                using (var chooser = new AuthorityChooser(new NoEvents(), targets, writer, _owner, null, _prompt, null, NullGateLog.Instance))
                using (var timer = new System.Windows.Forms.Timer { Interval = 50 })
                {
                    Form shown = null;
                    var locked = false;
                    var left = false;
                    var since = System.Diagnostics.Stopwatch.StartNew();
                    timer.Tick += (sender, e) =>
                    {
                        shown = shown ?? Application.OpenForms.Cast<Form>().SingleOrDefault(form => form is StoreChooserForm || form is AuthorityChooserForm);
                        if (shown != null && !locked)
                        {
                            locked = true;
                            ((IApprovalScreen)chooser).Locked();
                        }
                        else if (since.Elapsed > TimeSpan.FromSeconds(10) && shown != null && shown.Visible)
                        {
                            left = true;
                            shown.Close();
                        }
                    };
                    timer.Start();

                    Assert.That(chooser.Ask(database.Database), Is.Null);

                    Assert.That(shown, Is.InstanceOf(split ? typeof(StoreChooserForm) : typeof(AuthorityChooserForm)));
                    Assert.That(left, Is.False, "the lock left the window standing");
                }
            }
        }

        [Test]
        public void A_split_store_is_asked_which_store_to_keep_and_the_answer_is_written_marked_and_audited()
        {
            // `STORE.md` §649: a file from outside merged in under a key of its own, the database's
            // authority the only authority standing. The question is about the stores; the answer is
            // written through the writer, marked and not saved, written down in the audit, and the
            // database is served from the next hold. A question dismissed is not put again by a
            // round the chooser starts itself.
            using (var database = TemporaryDatabase.New())
            {
                var store = new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance);
                var served = StoreSeeds.Authority(store);
                string own;
                using (var reading = store.Read())
                {
                    own = reading.Standing.Single();
                }

                var foreignKey = StoreComposer.Key("from outside");
                Foreign(database.Database, foreignKey);
                database.Database.Modified = false;

                var kept = new List<StoreKeptStore>();
                var writer = new DatabaseWriter(CurrentThread.Instance, saved => _saves++, null, _dialogs, NullGateLog.Instance)
                {
                    KeptAudit = (databaseId, keep) =>
                    {
                        Assert.That(databaseId, Is.EqualTo(served), "the line names the authority the store kept serves");
                        kept.Add(keep);
                    },
                };
                using (var targets = new OpenDatabaseTargets(delegate { return new List<PwDatabase> { database.Database }; }, writer, NullGateLog.Instance))
                using (var chooser = new AuthorityChooser(new NoEvents(), targets, writer, _owner, null, _prompt, null, NullGateLog.Instance))
                {
                    chooser.After = Waited;
                    chooser.AskToKeepAuthority = (choice, name) =>
                    {
                        Assert.Fail("no authority is asked about over a split store");
                        return null;
                    };
                    var listed = 0;
                    string answer = null;
                    chooser.AskToKeepStore = (choice, name) =>
                    {
                        listed++;
                        Assert.That(choice.Options.Select(option => option.Name), Is.EquivalentTo(new[] { own, StoreComposer.KeyName(foreignKey) }));
                        return answer;
                    };

                    chooser.AskAll();
                    Assert.That(listed, Is.EqualTo(1), "asked once");
                    chooser.AskAll();
                    Assert.That(listed, Is.EqualTo(1), "a question dismissed, not put again by a round the chooser starts itself");

                    targets.AskAgain(new[] { database.Database });
                    answer = own;
                    _saves = 0;
                    Assert.That(chooser.Ask(database.Database).Succeeded, Is.True);

                    Assert.That(_saves, Is.Zero, "the operator saves, as for any other change");
                    Assert.That(database.Database.Modified, Is.True, "and KeePass knows there is something to save");
                    using (var reading = store.Read())
                    {
                        Assert.That(reading.Standing, Is.EqualTo(new[] { own }), "exactly the store kept stands");
                    }

                    Assert.That(kept.Single().Key, Is.EqualTo(own));
                    Assert.That(kept.Single().SetAside, Is.EqualTo(new[] { StoreComposer.KeyName(foreignKey) }));
                    using (var target = targets.Current().Single())
                    {
                        Assert.That(target.DatabaseId, Is.EqualTo(served), "served from the next hold");
                    }
                }
            }
        }

        [Test]
        public void A_store_s_question_dismissed_is_asked_again_at_the_next_open_unlock_or_save_KeePass_announces()
        {
            // `STORE.md` §649: no page of the KPG tab asks which store to keep, so a question
            // dismissed is put again at the next open, unlock or save, and a round the chooser
            // starts itself passes it. Through KeePass's own events, the main window's
            // `FileOpened` and `FileSaved` as `MainWindowDatabases` hands them on, each posting a
            // round to the owner's queue.
            using (var database = TemporaryDatabase.New())
            using (var owner = new Form())
            {
                StoreSeeds.Authority(new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance));
                Foreign(database.Database, StoreComposer.Key("from outside"));
                _ = owner.Handle;

                var window = (MainForm)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MainForm));
                var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, _dialogs, NullGateLog.Instance);
                using (var events = new MainWindowDatabases(window))
                using (var targets = new OpenDatabaseTargets(delegate { return new List<PwDatabase> { database.Database }; }, writer, NullGateLog.Instance))
                using (var chooser = new AuthorityChooser(events, targets, writer, owner, null, _prompt, null, NullGateLog.Instance))
                {
                    chooser.After = Waited;
                    chooser.AskToKeepAuthority = (choice, name) =>
                    {
                        Assert.Fail("no authority is asked about over a split store");
                        return null;
                    };
                    var asked = 0;
                    chooser.AskToKeepStore = (choice, name) =>
                    {
                        asked++;
                        return null;
                    };
                    chooser.Start();

                    Raise(window, "FileOpened", new FileOpenedEventArgs(database.Database));
                    Application.DoEvents();
                    Assert.That(asked, Is.EqualTo(1), "asked at the open");

                    chooser.AskAll();
                    Assert.That(asked, Is.EqualTo(1), "a round the chooser starts itself passes the question dismissed");

                    Raise(window, "FileSaved", new FileSavedEventArgs(false, database.Database, Guid.NewGuid()));
                    Application.DoEvents();
                    Assert.That(asked, Is.EqualTo(1), "a save that failed announces nothing");

                    Raise(window, "FileSaved", new FileSavedEventArgs(true, database.Database, Guid.NewGuid()));
                    Application.DoEvents();
                    Assert.That(asked, Is.EqualTo(2), "asked again at the save");

                    database.Lock();
                    database.Unlock();
                    Raise(window, "FileOpened", new FileOpenedEventArgs(database.Database));
                    Application.DoEvents();
                    Assert.That(asked, Is.EqualTo(3), "and again at the unlock");
                }
            }
        }

        [Test]
        public void A_store_s_question_dismissed_is_asked_again_at_that_database_s_save_and_not_at_another_s()
        {
            // Each database keeps its own dismissal: a save of one database asks that database
            // again, and a question dismissed in another database waits for that database's own
            // open, unlock or save.
            using (var first = TemporaryDatabase.New())
            using (var second = TemporaryDatabase.New())
            using (var owner = new Form())
            {
                first.Database.Name = "First";
                second.Database.Name = "Second";
                foreach (var database in new[] { first, second })
                {
                    StoreSeeds.Authority(new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance));
                    Foreign(database.Database, StoreComposer.Key("from outside"));
                }

                _ = owner.Handle;
                var window = (MainForm)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MainForm));
                var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, _dialogs, NullGateLog.Instance);
                using (var events = new MainWindowDatabases(window))
                using (var targets = new OpenDatabaseTargets(delegate { return new List<PwDatabase> { first.Database, second.Database }; }, writer, NullGateLog.Instance))
                using (var chooser = new AuthorityChooser(events, targets, writer, owner, null, _prompt, null, NullGateLog.Instance))
                {
                    chooser.After = Waited;
                    var asked = new List<string>();
                    chooser.AskToKeepStore = (choice, name) =>
                    {
                        asked.Add(name);
                        return null;
                    };
                    chooser.Start();

                    Raise(window, "FileOpened", new FileOpenedEventArgs(first.Database));
                    Application.DoEvents();
                    Assume.That(asked, Is.EquivalentTo(new[] { "First", "Second" }), "both asked, both dismissed");

                    Raise(window, "FileSaved", new FileSavedEventArgs(true, first.Database, Guid.NewGuid()));
                    Application.DoEvents();
                    Assert.That(asked.Count(name => name == "First"), Is.EqualTo(2), "asked again at its own save");
                    Assert.That(asked.Count(name => name == "Second"), Is.EqualTo(1), "and the other database not at a save of the first");

                    Raise(window, "FileSaved", new FileSavedEventArgs(true, second.Database, Guid.NewGuid()));
                    Application.DoEvents();
                    Assert.That(asked.Count(name => name == "Second"), Is.EqualTo(2), "until its own save");
                    Assert.That(asked.Count(name => name == "First"), Is.EqualTo(2));
                }
            }
        }

        [Test]
        public void Two_databases_never_saved_keep_a_dismissal_each()
        {
            // A database never saved names no file, so two of them share the empty path: the open
            // of the second database asks that database again and not the first.
            var first = new PwDatabase();
            var second = new PwDatabase();
            first.New(new IOConnectionInfo(), Unsaved());
            second.New(new IOConnectionInfo(), Unsaved());
            try
            {
                using (var owner = new Form())
                {
                    first.Name = "First";
                    second.Name = "Second";
                    foreach (var database in new[] { first, second })
                    {
                        Assume.That(database.IOConnectionInfo.Path, Is.Empty, "never saved");
                        StoreSeeds.Authority(new KdbxStore(database, GateVersion.Current, NullGateLog.Instance));
                        Foreign(database, StoreComposer.Key("from outside"));
                    }

                    _ = owner.Handle;
                    var window = (MainForm)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MainForm));
                    var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, _dialogs, NullGateLog.Instance);
                    using (var events = new MainWindowDatabases(window))
                    using (var targets = new OpenDatabaseTargets(delegate { return new List<PwDatabase> { first, second }; }, writer, NullGateLog.Instance))
                    using (var chooser = new AuthorityChooser(events, targets, writer, owner, null, _prompt, null, NullGateLog.Instance))
                    {
                        chooser.After = Waited;
                        var asked = new List<string>();
                        chooser.AskToKeepStore = (choice, name) =>
                        {
                            asked.Add(name);
                            return null;
                        };
                        chooser.Start();

                        Raise(window, "FileCreated", new FileCreatedEventArgs(first));
                        Application.DoEvents();
                        Assume.That(asked, Is.EquivalentTo(new[] { "First", "Second" }), "both asked, both dismissed");

                        Raise(window, "FileCreated", new FileCreatedEventArgs(second));
                        Application.DoEvents();
                        Assert.That(asked.Count(name => name == "Second"), Is.EqualTo(2), "asked again at its own open");
                        Assert.That(asked.Count(name => name == "First"), Is.EqualTo(1), "and the other database never saved not at that open");

                        Raise(window, "FileSaved", new FileSavedEventArgs(true, first, Guid.NewGuid()));
                        Application.DoEvents();
                        Assert.That(asked.Count(name => name == "First"), Is.EqualTo(2), "until its own save");
                        Assert.That(asked.Count(name => name == "Second"), Is.EqualTo(2));
                    }
                }
            }
            finally
            {
                first.Close();
                second.Close();
            }
        }

        [Test]
        public void A_store_s_refusal_whose_reason_ends_a_sentence_ends_that_sentence_once()
        {
            // An exception's message ends in a stop of its own and a reason of the writer's own may
            // or may not; either way the refusal ends in a single stop.
            using (var database = TemporaryDatabase.New())
            {
                StoreSeeds.Authority(new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance));
                Foreign(database.Database, StoreComposer.Key("from outside"));
                List<string> listed;
                using (var reading = new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance).Read())
                {
                    Assume.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                    listed = reading.Found.Select(key => key.Name).ToList();
                }

                var thrown = new DatabaseWriter(new ThrowingUi(new InvalidOperationException("The window is gone.")), saved => { }, null, null, null, _dialogs, NullGateLog.Instance);
                Assert.That(thrown.KeepStore(database.Database, listed[0], listed).Message, Is.EqualTo("The store could not be kept: The window is gone."));

                var stopped = new DatabaseWriter(CurrentThread.Instance, saved => { }, () => "KeePass is busy.", null, null, _dialogs, NullGateLog.Instance);
                Assert.That(stopped.KeepStore(database.Database, listed[0], listed).Message, Is.EqualTo("The store could not be kept: KeePass is busy."));

                var bare = new DatabaseWriter(CurrentThread.Instance, saved => { }, () => "KeePass is busy", null, null, _dialogs, NullGateLog.Instance);
                Assert.That(bare.KeepStore(database.Database, listed[0], listed).Message, Is.EqualTo("The store could not be kept: KeePass is busy."));

                using (var reading = new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance).Read())
                {
                    Assert.That(reading.State, Is.EqualTo(StoreState.Split), "nothing was written");
                }
            }
        }

        /// <summary>The key of a database never saved, which no file holds.</summary>
        private static CompositeKey Unsaved()
        {
            var key = new CompositeKey();
            key.AddUserKey(new KcpPassword("not-a-real-password-5e21"));
            return key;
        }

        [Test]
        public void A_store_kept_that_holds_several_authorities_is_followed_by_the_question_of_which_authority_to_keep()
        {
            // The store's question comes first, since a split store judges no authority; the store
            // kept may hold several authorities, and the question about those follows the keep
            // without waiting for another open, unlock or save.
            using (var database = TemporaryDatabase.New())
            using (var owner = new Form())
            {
                var store = new KdbxStore(database.Database, GateVersion.Current, NullGateLog.Instance);
                var candidates = StoreSeeds.Undecided(store);
                string own;
                using (var reading = store.Read())
                {
                    own = reading.Standing.Single();
                }

                Foreign(database.Database, StoreComposer.Key("from outside"));
                _ = owner.Handle;
                var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, _dialogs, NullGateLog.Instance);
                using (var targets = new OpenDatabaseTargets(delegate { return new List<PwDatabase> { database.Database }; }, writer, NullGateLog.Instance))
                using (var chooser = new AuthorityChooser(new NoEvents(), targets, writer, owner, null, _prompt, null, NullGateLog.Instance))
                {
                    chooser.After = Waited;
                    var asked = new List<string>();
                    chooser.AskToKeepStore = (choice, name) =>
                    {
                        asked.Add("store");
                        return own;
                    };
                    chooser.AskToKeepAuthority = (choice, name) =>
                    {
                        asked.Add("authority");
                        Assert.That(choice.Options.Select(option => option.Fingerprint), Is.EquivalentTo(candidates));
                        return candidates[0];
                    };

                    chooser.AskAll();
                    var until = DateTime.UtcNow + TimeSpan.FromSeconds(10);
                    while (asked.Count < 2 && DateTime.UtcNow < until)
                    {
                        Application.DoEvents();
                        Thread.Sleep(10);
                    }

                    Assert.That(asked, Is.EqualTo(new[] { "store", "authority" }), "the store first, the authorities of the store kept next");
                    using (var served = targets.Current().Single())
                    {
                        Assert.That(served.DatabaseId, Is.EqualTo(candidates[0]), "the authority kept served");
                    }
                }
            }
        }

        /// <summary>
        /// Raises one of `MainForm`'s events, which are field-like, so the delegate is reachable
        /// even on a window that was never constructed, as `MainWindowDatabasesTests` raises them.
        /// </summary>
        private static void Raise(MainForm window, string name, EventArgs args)
        {
            var field = typeof(MainForm).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, "MainForm no longer raises " + name);
            var handler = field.GetValue(window) as Delegate ?? throw new AssertionException("nothing subscribed to " + name);
            handler.DynamicInvoke(window, args);
        }

        /// <summary>
        /// A file from outside merged in: a retirement holding a key of its own and naming no
        /// authority of the database, a rule version and a summary entry restating both.
        /// </summary>
        internal static void Foreign(PwDatabase database, byte[] key)
        {
            var retired = new string('9', 64);
            var node = new string('b', 32);
            var version = StoreComposer.RuleVersion(key, StoreComposer.RowObject(node, "pf"), "row:RU");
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
                        StoreComposer.Item(("after", string.Empty), ("doc", "row:RU"), ("id", version.Hex), ("kind", "version"), ("object", StoreComposer.RowObject(node, "pf"))),
                    }),
            };
            foreach (var record in records)
            {
                database.RootGroup.AddEntry(StoreEntries.Of(record), true);
            }
        }

        [Test]
        public void A_database_decided_before_it_was_asked_about_asks_nobody_and_logs_no_choice()
        {
            // The tab, or another save, can decide it between the notice and the question.
            var log = new LinesLog();
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, _writer, _owner, null, _prompt, null, log);
            chooser.AskToKeepAuthority = (choice, name) =>
            {
                _asked++;
                return null;
            };

            using (chooser)
            {
                Assume.That(
                    DatabaseAuthority.Of(_database.Database, NullGateLog.Instance)
                        .Keep(_candidates[0], _candidates).Succeeded,
                    Is.True);

                Assert.That(chooser.Ask(_database.Database), Is.Null);
            }

            Assert.That(_asked, Is.Zero, "nobody was asked");
            Assert.That(log.Lines, Has.None.Contains("kept no authority"),
                "and the log does not credit the operator with a choice nobody put to them");
        }

        [Test]
        public void A_lock_closes_the_question_and_an_answer_given_as_it_lands_is_not_written()
        {
            // The chooser is not registered with KeePass's window manager, so KeePass locks under
            // it, and it went on listing every authority's clients over a locked KeePass.
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                _asked++;
                ((IApprovalScreen)_chooser).Locked();
                return _candidates[0];
            };

            Assert.That(_chooser.Ask(_database.Database), Is.Null);
            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(Retired(_candidates[1]), Is.False,
                "nothing was kept");
            Assert.That(_prompt.Told, Is.Null);

            // KeePass left this database open, its save question canceled, so the question has to
            // come back without an unlock.
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                _asked++;
                return null;
            };
            ((IApprovalScreen)_chooser).Locked();
            _chooser.AskAll();
            Assert.That(_asked, Is.EqualTo(2), "asked again at the next round");
        }

        [Test]
        public void A_choice_its_database_closed_under_is_not_sent_back_to_the_tab()
        {
            // The unlock asks again by itself, so a box sending the operator to the settings tab
            // was about a question already on its way back.
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                _asked++;
                _database.Database.Close();
                return _candidates[0];
            };

            _chooser.Ask(_database.Database);

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(_prompt.Told, Is.Null);
        }

        [Test]
        public void Cancel_serves_nothing_and_is_not_asked_again_for_the_same_authorities()
        {
            _chooser.AskAll();
            _chooser.AskAll();
            StoreSeeds.Name(Store(), "agent");
            _chooser.AskAll();

            Assert.That(_asked, Is.EqualTo(1), "asked a single time about the same authorities");
            Assert.That(_targets.Current().All(t => t.Unavailable == Gate.HeldBackTarget.Undecided), Is.True);
        }

        [Test]
        public void A_different_set_of_authorities_is_asked_about_again()
        {
            _chooser.AskAll();

            Third();

            _chooser.AskAll();

            Assert.That(_asked, Is.EqualTo(2));
        }

        [Test]
        public void An_answer_retires_no_authority_that_arrived_while_the_question_stood()
        {
            // The chooser is not registered with KeePass's window manager, so a periodic trigger
            // synchronizes under it. The answer was written to whatever the database held by
            // then, and retired an authority, with every client it admitted, that the question
            // never listed.
            var first = _candidates[0];
            var second = _candidates[1];
            string third = null;
            var listed = new List<string[]>();
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                listed.Add(choice.Options.Select(o => o.Fingerprint).ToArray());
                if (listed.Count == 1)
                {
                    // The synchronize, and the round its save posts, which the dialog's own loop
                    // delivers.
                    third = Third();
                    _chooser.AskAll();
                }

                return first;
            };

            _chooser.AskAll();

            Assert.That(listed.Count, Is.EqualTo(1), "nothing is asked on top of the question standing");
            Assert.That(Retired(third), Is.False,
                "the authority nobody was shown is not retired");
            Assert.That(Retired(second), Is.False,
                "and nothing else is, since the answer was about a database that is no longer there");
            Assert.That(_prompt.Told, Is.Null, "the operator is asked again rather than sent to the tab");

            Comes(() => listed.Count == 2, "the round a moment later");

            Assert.That(listed.Count, Is.EqualTo(2), "the authorities the database holds now are asked about");
            Assert.That(listed[1], Is.EquivalentTo(new[] { first, second, third }));
            Assert.That(Retired(second), Is.True);
            Assert.That(Retired(third), Is.True,
                "and an answer about all of them retires the rest");

            using (var served = _targets.Current().Single())
            {
                Assert.That(served.DatabaseId, Is.EqualTo(first));
            }
        }

        [Test]
        public void An_authority_that_arrived_under_a_question_canceled_is_asked_about()
        {
            // The round for the new set came while the question about the old set stood, asked
            // nobody, and left the new set marked as asked about.
            var listed = new List<int>();
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                listed.Add(choice.Options.Count);
                if (listed.Count == 1)
                {
                    Third();
                    _chooser.AskAll();
                }

                return null;
            };

            _chooser.AskAll();
            Comes(() => listed.Count == 2, "the round a moment later");
            _chooser.AskAll();

            Assert.That(listed, Is.EqualTo(new[] { 2, 3 }), "each set once, the set that arrived among them");
        }

        [Test]
        public void An_answer_is_not_written_once_an_authority_listed_has_been_retired_under_it()
        {
            // A retirement that arrives is another copy's answer, so the answer here was given
            // about a choice that has changed, and is asked for again.
            var third = Third();
            var first = _candidates[0];
            var second = _candidates[1];
            var listed = new List<string[]>();
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                listed.Add(choice.Options.Select(o => o.Fingerprint).ToArray());
                if (listed.Count == 1)
                {
                    StoreSeeds.Retire(Store(), third);
                    _chooser.AskAll();
                }

                return listed.Count == 1 ? first : null;
            };

            _chooser.AskAll();

            Assert.That(Retired(second), Is.False);
            Assert.That(_prompt.Told, Is.Null);

            _chooser.AskAll();

            Assert.That(listed.Count, Is.EqualTo(2));
            Assert.That(listed[1], Is.EquivalentTo(new[] { first, second }));
        }

        [Test]
        public void A_choice_being_tried_again_is_not_written_once_another_authority_has_arrived()
        {
            // The same answer, refused for a moment and tried again: the synchronize that brings
            // the third authority can end between the two tries.
            var first = _candidates[0];
            var second = _candidates[1];
            string third = null;
            var questions = 0;
            var writer = new DatabaseWriter(
                CurrentThread.Instance,
                database => { },
                () =>
                {
                    // The round's own question, then the first try, refused, then the second.
                    if (++questions != 2)
                    {
                        return null;
                    }

                    third = Third();
                    return "KeePass is synchronizing";
                },
                null,
                null,
                _dialogs,
                NullGateLog.Instance);
            var listed = new List<int>();
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, writer, _owner, null, _prompt, null, NullGateLog.Instance)
            {
                After = Waited,
                AskToKeepAuthority = (choice, name) =>
                {
                    listed.Add(choice.Options.Count);
                    return listed.Count == 1 ? first : null;
                }
            };

            using (chooser)
            {
                chooser.AskAll();

                Assert.That(third, Is.Not.Null, "the first try was refused");
                Assert.That(Retired(third), Is.False);
                Assert.That(Retired(second), Is.False);
                Assert.That(_prompt.Told, Is.Null);

                Comes(() => listed.Count == 2, "no round was announced, so the chooser asks again by itself");
                Assert.That(listed, Is.EqualTo(new[] { 2, 3 }));
            }
        }

        [Test]
        public void A_choice_another_copy_s_answer_made_moot_is_not_tried_again_and_names_what_is_served()
        {
            // While the question stood, a synchronize brought the retirement another copy wrote,
            // so the database serves what that copy kept. Tried again like any refusal, the
            // answer here was refused every quarter of a second, each try logged as an error,
            // and then reported as nothing being served, over a database being served.
            var log = new LinesLog();
            var tries = 0;
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, _writer, _owner, null, _prompt, null, log)
            {
                After = (delay, work) =>
                {
                    tries++;
                    Waited(delay, work);
                },
                AskToKeepAuthority = (choice, name) =>
                {
                    StoreSeeds.Retire(Store(), _candidates[0]);
                    return _candidates[0];
                }
            };

            using (chooser)
            {
                chooser.AskAll();
            }

            Assert.That(tries, Is.Zero, "an answer no later try can make right is not tried again");
            Assert.That(log.Lines, Has.None.Contains("could not be kept"), "nor logged as an error");
            Assert.That(_prompt.Told, Does.Contain(AuthorityShown.Of(_candidates[1])),
                "the operator is told which authority is served");
            Assert.That(_prompt.Told, Does.Not.Contain("Nothing is served"));

            using (var served = _targets.Current().Single())
            {
                Assert.That(served.DatabaseId, Is.EqualTo(_candidates[1]), "the other copy's answer stands");
            }
        }

        [Test]
        public void A_choice_the_database_came_to_serve_alone_tells_nothing()
        {
            // The other copy kept the same authority, so the database is as the operator asked.
            var tries = 0;
            _chooser.After = (delay, work) =>
            {
                tries++;
                Waited(delay, work);
            };
            _chooser.AskToKeepAuthority = (choice, name) =>
            {
                StoreSeeds.Retire(Store(), _candidates[1]);
                return _candidates[0];
            };

            _chooser.AskAll();
            _chooser.AskAll();

            Assert.That(tries, Is.Zero);
            Assert.That(_prompt.Told, Is.Null);

            using (var served = _targets.Current().Single())
            {
                Assert.That(served.DatabaseId, Is.EqualTo(_candidates[0]));
            }
        }

        [Test]
        public void A_defect_asking_about_one_database_leaves_the_others_to_be_asked()
        {
            // B167. Every database a round would ask about is marked as asked before the first
            // question, and a defect asking about the first left each database after it marked and
            // never asked until a lock and an unlock. Nothing catches the defect: it reaches
            // `Unattended`, which counts it. The next round, a moment later, asks about the rest.
            using (var second = TemporaryDatabase.New())
            {
                Undecided(second);
                second.Save();

                var targets = new OpenDatabaseTargets(
                    delegate { return new List<PwDatabase> { _database.Database, second.Database }; }, _writer,
                    NullGateLog.Instance);
                var asked = 0;
                var chooser = new AuthorityChooser(
                    new NoEvents(), targets, _writer, _owner, null, _prompt, null, NullGateLog.Instance)
                {
                    After = Waited,
                    AskToKeepAuthority = (choice, name) =>
                    {
                        if (++asked == 1)
                        {
                            throw new InvalidOperationException("a defect asking about the first database");
                        }

                        return null;
                    }
                };

                using (targets)
                using (chooser)
                {
                    Assert.Throws<InvalidOperationException>(() => chooser.AskAll(), "not caught on the way");

                    Comes(() => asked == 2, "the round a moment later");
                    Assert.That(asked, Is.EqualTo(2), "the operator is asked about the database the failed round never reached");

                    chooser.AskAll();
                    Assert.That(asked, Is.EqualTo(2), "and each database once, the database that failed among them");
                }
            }
        }

        [Test]
        public void Database_Maintenance_open_lets_the_choice_be_written()
        {
            // `STORE.md` §626: that dialog holds a copy of the custom data and no entry, and a
            // choice writes no custom data, so nothing of it is taken back.
            _answer = _candidates[0];

            using (var form = new DatabaseOperationsForm())
            {
                form.InitEx(_database.Database);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    _chooser.AskAll();
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(_prompt.Told, Is.Null);
            Assert.That(Retired(_candidates[1]), Is.True);
        }

        [Test]
        public void An_entry_dialog_on_the_authority_retired_refuses_the_choice_and_the_operator_is_told()
        {
            // The dialog puts its copy of the entry back at its OK, over the entry the choice
            // deletes. Refused, the operator is told, and nothing is written.
            _answer = _candidates[0];
            var loser = _database.RootGroup.FindEntry(EntryOf(_candidates[1]), true);

            using (var icons = new ImageList())
            using (var form = new PwEntryForm())
            {
                form.InitEx(loser, PwEditMode.EditExistingEntry, _database.Database, icons, false, false);
                GlobalWindowManager.AddWindow(form);

                try
                {
                    _chooser.AskAll();
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(_prompt.Told, Is.Not.Null.And.Contains("was not kept"));
            Assert.That(Retired(_candidates[1]), Is.False);
            Assert.That(_database.RootGroup.FindEntry(EntryOf(_candidates[1]), true), Is.Not.Null, "and no entry is deleted");
        }

        [Test]
        public void A_choice_the_writer_refuses_for_a_moment_is_kept_without_asking_again()
        {
            // Another client's write, or KeePass saving: over in a moment, and not something the
            // operator should have to choose again for. Tried again for a few seconds first. It
            // begins once the question is answered, since the question waits for a KeePass that
            // is already busy.
            var refusals = 2;
            var writer = new DatabaseWriter(
                CurrentThread.Instance,
                database => { },
                () => _asked > 0 && refusals-- > 0 ? "KeePass is saving" : null,
                null,
                null,
                _dialogs,
                NullGateLog.Instance);
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, writer, _owner, null, _prompt, null, NullGateLog.Instance)
            {
                After = Waited,
                AskToKeepAuthority = (choice, name) =>
                {
                    _asked++;
                    return _candidates[0];
                }
            };

            using (chooser)
            {
                chooser.AskAll();
            }

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(_prompt.Told, Is.Null, "the operator is not told about a refusal that cleared");
            Assert.That(Retired(_candidates[1]), Is.True);
        }

        [Test]
        public void A_choice_given_up_is_told_once_KeePass_is_no_longer_part_way_through_something()
        {
            // The message came from the tick on which the bound passed, which KeePass's own
            // pump delivers inside a save or a synchronize: the box stood inside that operation,
            // and a save waited under it for as long as it was left.
            var busy = false;
            var writer = new DatabaseWriter(
                CurrentThread.Instance, database => { }, () => busy ? "KeePass is saving" : null, null, null,
                _dialogs, NullGateLog.Instance);

            bool? toldWhileBusy = null;
            _prompt.Telling = () => toldWhileBusy = busy;

            var waited = TimeSpan.Zero;
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, writer, _owner, null, _prompt, null, NullGateLog.Instance)
            {
                AskToKeepAuthority = (choice, name) =>
                {
                    // KeePass starts a save as the question is answered.
                    busy = true;
                    return _candidates[0];
                },
                Elapsed = () => waited,
                After = (delay, work) =>
                {
                    waited += delay;

                    // And is done with it a second after the bound has passed.
                    if (waited > AuthorityChooser.KeepTrying + TimeSpan.FromSeconds(1))
                    {
                        busy = false;
                    }

                    work();
                }
            };

            using (chooser)
            {
                chooser.AskAll();
            }

            Assert.That(_prompt.Told, Is.Not.Null.And.Contains("was not kept"));
            Assert.That(toldWhileBusy, Is.False, "the message stood inside an operation of KeePass's own");
            Assert.That(Retired(_candidates[1]), Is.False,
                "and the answer given up when the bound passed is not written afterwards");
        }

        [Test]
        public void A_retry_still_waiting_when_the_plugin_is_let_go_never_runs()
        {
            // The retries above wait on timers of KeePass's thread. One still waiting when KeePass
            // let the plugin go ticked at the next pump, tried to keep the authority for a plugin
            // that had gone and told the operator it was not kept. KeePass is busy from the moment
            // the question is answered, since the question waits for a KeePass already busy.
            var tries = 0;
            var writer = new DatabaseWriter(
                CurrentThread.Instance, database => { }, () =>
                {
                    if (_asked == 0)
                    {
                        return null;
                    }

                    tries++;
                    return "KeePass is saving";
                }, null, null, _dialogs, NullGateLog.Instance);

            using (var owner = new Form())
            {
                Assume.That(owner.Handle, Is.Not.EqualTo(IntPtr.Zero), "the retries post onto this window");

                // Disposed twice, by the test and by the `using`, which a dispose has to take.
                using (var chooser = new AuthorityChooser(
                           new NoEvents(), _targets, writer, owner, null, _prompt, null, NullGateLog.Instance)
                       {
                           AskToKeepAuthority = (choice, name) =>
                           {
                               _asked++;
                               return _candidates[0];
                           }
                       })
                {
                    chooser.AskAll();
                    Assume.That(tries, Is.EqualTo(1), "the first try was refused, which leaves a retry waiting");

                    chooser.Dispose();

                    var until = DateTime.UtcNow + AuthorityChooser.KeepEvery + AuthorityChooser.KeepEvery;
                    while (DateTime.UtcNow < until)
                    {
                        Application.DoEvents();
                        Thread.Sleep(10);
                    }

                    Assert.That(tries, Is.EqualTo(1), "a retry ran after the chooser was disposed");
                    Assert.That(_prompt.Told, Is.Null, "and the operator was told about a plugin that had gone");
                }
            }
        }

        [Test]
        public void KeePass_busy_with_something_of_its_own_is_waited_for_rather_than_asked_through()
        {
            // The writer's own question, which is what the answer would be refused on.
            var busy = "KeePass is synchronizing";
            var writer = new DatabaseWriter(
                CurrentThread.Instance, database => { }, () => busy, null, null, _dialogs,
                NullGateLog.Instance);
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, writer, _owner, null, _prompt, null, NullGateLog.Instance);
            chooser.AskToKeepAuthority = (choice, name) =>
            {
                _asked++;
                return null;
            };

            using (chooser)
            {
                chooser.AskAll();
                Assert.That(_asked, Is.Zero);

                busy = null;
                Comes(() => _asked == 1, "asked once KeePass is free, with nothing announced");
            }
        }

        [Test]
        public void An_approval_dialog_standing_is_waited_for_rather_than_asked_over()
        {
            // The approval dialog is in front of the operator with a countdown running. A question
            // over it disables it, so that it can be neither answered nor leave at its end.
            var standing = "a request is in front of the operator";
            _chooser.Approving = () => standing;

            _chooser.AskAll();
            Assert.That(_asked, Is.Zero);

            standing = null;
            Comes(() => _asked == 1, "asked once the dialog has gone, with nothing announced");
        }

        [Test]
        public void A_question_about_another_database_waits_for_the_question_standing_and_for_its_message()
        {
            // A modal question over a modal question: the later question took the place of the
            // earlier in the chooser's own account, so a lock closed only the later. An entry's
            // dialog open on an authority not kept has the first answer refused and told.
            using (var second = TemporaryDatabase.New())
            {
                Undecided(second);
                second.Save();

                var databases = new List<PwDatabase> { _database.Database };
                var asked = new List<string>();
                var over = new List<string>();
                using (var targets = new OpenDatabaseTargets(delegate { return databases.ToList(); }, _writer, NullGateLog.Instance))
                using (var chooser = new AuthorityChooser(new NoEvents(), targets, _writer, _owner, null, _prompt, null, NullGateLog.Instance))
                {
                    _database.Database.Name = "First";
                    second.Database.Name = "Second";
                    chooser.AskToKeepAuthority = (choice, name) =>
                    {
                        asked.Add(name);
                        if (asked.Count == 1)
                        {
                            databases.Add(second.Database);
                            chooser.AskAll();
                            Pumped(AuthorityChooser.Retry + AuthorityChooser.Retry);
                            over.AddRange(asked.Skip(1));
                            return _candidates[0];
                        }

                        return null;
                    };
                    chooser.After = Waited;
                    _prompt.Telling = () =>
                    {
                        Pumped(AuthorityChooser.Retry + AuthorityChooser.Retry);
                        over.AddRange(asked.Skip(1));
                    };

                    using (var icons = new ImageList())
                    using (var form = new PwEntryForm())
                    {
                        form.InitEx(
                            _database.RootGroup.FindEntry(EntryOf(_candidates[1]), true),
                            PwEditMode.EditExistingEntry, _database.Database, icons, false, false);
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

                    Assert.That(_prompt.Told, Does.Contain("was not kept"));
                    Assert.That(over, Is.Empty, "nothing came up over the question or over its message");
                    Comes(() => asked.Count == 2, "and the second database is asked about afterwards");
                    Assert.That(asked, Is.EqualTo(new[] { "First", "Second" }));
                }
            }
        }

        [Test]
        public void A_choice_refused_for_a_moment_is_tried_again_on_the_chooser_s_own_timer()
        {
            // The timer itself, which every other test replaces.
            var refused = 0;
            var writer = new DatabaseWriter(
                CurrentThread.Instance, database => { }, () => _asked > 0 && refused++ == 0 ? "KeePass is saving" : null,
                null, null, _dialogs, NullGateLog.Instance);
            using (var chooser = new AuthorityChooser(new NoEvents(), _targets, writer, _owner, null, _prompt, null, NullGateLog.Instance))
            {
                chooser.AskToKeepAuthority = (choice, name) =>
                {
                    _asked++;
                    return _candidates[0];
                };
                chooser.AskAll();
                Assert.That(Retired(_candidates[1]), Is.False, "refused at first");
                Comes(() => Retired(_candidates[1]), "and kept at the next try");

                Third();
                chooser.AskAll();
                Assert.That(_asked, Is.EqualTo(2), "an answer that landed holds no later question back");
            }
        }

        [Test]
        public void KeePass_s_progress_window_is_waited_for_rather_than_asked_under()
        {
            // A synchronize shown in KeePass's status dialog pumps with that window open before
            // it blocks interaction, and the writer refuses every choice while the window stands:
            // the question was put over a synchronize that had not merged, for an answer that
            // could not be written.
            _answer = _candidates[0];

            using (var window = new StatusProgressForm())
            {
                window.InitEx("Synchronizing", true, false, null);
                GlobalWindowManager.AddWindow(window);

                try
                {
                    _chooser.AskAll();

                    Assert.That(_asked, Is.Zero, "nobody is asked while the answer would be refused");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(window);
                }
            }

            Comes(() => _asked == 1, "the round a moment later, with the synchronize over");

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(_prompt.Told, Is.Null);
            Assert.That(Retired(_candidates[1]), Is.True);
        }

        [Test]
        public void A_merge_is_waited_for_rather_than_asked_inside()
        {
            // A merge another plugin runs pumps from its status logger and raises neither of
            // KeePass's signals nor its progress window. The round waiting was delivered there,
            // the question was put over a tree half merged, and the answer was written inside
            // the merge that could have been bringing another copy's.
            _writer.Merging = KeePassMerges.Watch();
            Assert.That((object)_writer.Merging, Is.Not.Null, "this KeePass has no merge to look for");
            _answer = _candidates[0];

            var rounds = Merged(() => _chooser.AskAll());

            Assert.That(rounds, Is.GreaterThan(0), "the merge came back to its logger, where it pumps");
            Assert.That(_asked, Is.Zero, "nobody is asked inside a merge");
            Assert.That(Retired(_candidates[1]), Is.False);

            Comes(() => _asked == 1, "the round a moment later, with the merge over");

            Assert.That(_asked, Is.EqualTo(1));
            Assert.That(Retired(_candidates[1]), Is.True);
        }

        [Test]
        public void The_writer_refuses_to_keep_inside_a_merge()
        {
            // The chooser's retries are timer ticks, which a merge's pump delivers as it does a
            // round, and this write takes no turn that would keep it out.
            _writer.Merging = KeePassMerges.Watch();
            Assert.That((object)_writer.Merging, Is.Not.Null, "this KeePass has no merge to look for");

            var answers = new List<AuthorityChange>();
            Merged(() => answers.Add(_writer.Keep(_database.Database, _candidates[0], _candidates)));

            Assert.That(answers, Is.Not.Empty);
            Assert.That(answers.Select(kept => kept.Succeeded), Has.All.False);
            Assert.That(answers.Select(kept => kept.Message), Has.All.Contains("merging"));
            Assert.That(Retired(_candidates[1]), Is.False);

            Assert.That(_writer.Keep(_database.Database, _candidates[0], _candidates).Succeeded, Is.True,
                "and takes the same answer once the merge is over");
        }

        [Test]
        public void The_writer_refuses_to_keep_while_KeePass_is_part_way_through_something()
        {
            var writer = new DatabaseWriter(
                CurrentThread.Instance, database => { }, () => "KeePass is importing", null, null, _dialogs,
                NullGateLog.Instance);

            var kept = writer.Keep(_database.Database, _candidates[0], _candidates);

            Assert.That(kept.Succeeded, Is.False);
            Assert.That(kept.Message, Does.Contain("importing"));
            Assert.That(Retired(_candidates[1]), Is.False);
        }

        [Test]
        public void The_writer_refuses_at_once_to_keep_while_another_write_holds_it()
        {
            // Keep runs on KeePass's thread, and a write holding the lock waits for that very
            // thread to run its half: waiting for the lock there froze KeePass for the whole
            // timeout and then refused anyway.
            var held = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            var ui = new HoldingUi(held, release);
            var writer = new DatabaseWriter(ui, database => { }, null, null, null, _dialogs, NullGateLog.Instance);

            var other = new Thread(() =>
            {
                ui.Holding = Thread.CurrentThread;
                writer.Change(_database.Database, () => null);
            });

            other.IsBackground = true;
            other.Start();

            try
            {
                Assert.That(held.Wait(TimeSpan.FromSeconds(10)), Is.True, "the other write has the lock");

                var spent = System.Diagnostics.Stopwatch.StartNew();
                var kept = writer.Keep(_database.Database, _candidates[0], _candidates);
                spent.Stop();

                Assert.That(kept.Succeeded, Is.False);
                Assert.That(kept.IsBehindAnotherWrite, Is.True, "and as a refusal that ends by itself");
                Assert.That(spent.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)), "refused at once rather than waited");
            }
            finally
            {
                release.Set();
                other.Join(TimeSpan.FromSeconds(10));
            }
        }

        [Test]
        public void A_choice_behind_another_write_is_kept_once_that_write_is_done_however_long_it_takes()
        {
            // A save is a whole-database write and a large one takes a minute and more. Tried for
            // three seconds and then given up, the choice was reported as not kept, and the
            // operator sent to the tab, for a wait that would have ended by itself.
            var held = new ManualResetEventSlim(false);
            var release = new ManualResetEventSlim(false);
            var ui = new HoldingUi(held, release);
            var writer = new DatabaseWriter(ui, database => { }, null, null, null, _dialogs, NullGateLog.Instance);

            var other = new Thread(() =>
            {
                ui.Holding = Thread.CurrentThread;
                writer.Change(_database.Database, () => null);
            });

            other.IsBackground = true;
            other.Start();

            var waited = TimeSpan.Zero;
            var chooser = new AuthorityChooser(
                new NoEvents(), _targets, writer, _owner, null, _prompt, null, NullGateLog.Instance)
            {
                AskToKeepAuthority = (choice, name) => _candidates[0],
                Elapsed = () => waited,
                After = (delay, work) =>
                {
                    waited += delay;

                    // Past the bound a refusal that does not end by itself is given.
                    if (waited > AuthorityChooser.KeepTrying + TimeSpan.FromSeconds(1))
                    {
                        release.Set();
                        other.Join(TimeSpan.FromSeconds(10));
                    }

                    work();
                },
            };

            try
            {
                Assert.That(held.Wait(TimeSpan.FromSeconds(10)), Is.True, "the other write has the lock");

                using (chooser)
                {
                    chooser.Ask(_database.Database);
                }

                Assert.That(_prompt.Told, Is.Null, "the operator is not sent back to choose again");
                Assert.That(Retired(_candidates[1]), Is.True,
                    "and the choice is kept");
            }
            finally
            {
                release.Set();
                other.Join(TimeSpan.FromSeconds(10));
            }
        }

        /// <summary>Pumps KeePass's thread, where the chooser's own timers tick, for this long.</summary>
        private static void Pumped(TimeSpan time)
        {
            Comes(time, () => false);
        }

        /// <summary>Pumps until the chooser itself has brought this about.</summary>
        internal static void Comes(Func<bool> about, string expected)
        {
            Assert.That(Comes(TimeSpan.FromSeconds(10), about), Is.True, expected);
        }

        private static bool Comes(TimeSpan within, Func<bool> about)
        {
            var spent = System.Diagnostics.Stopwatch.StartNew();
            while (!about())
            {
                if (spent.Elapsed > within)
                {
                    return false;
                }

                Application.DoEvents();
                Thread.Sleep(10);
            }

            return true;
        }

        /// <summary>The chooser's timer, as a wait where the test stands.</summary>
        private static void Waited(TimeSpan delay, Action work)
        {
            Thread.Sleep(delay);
            work();
        }

        /// <summary>A user interface whose every turn throws, as a window gone under a write throws.</summary>
        private sealed class ThrowingUi : IUiThread
        {
            private readonly Exception _error;

            public ThrowingUi(Exception error)
            {
                _error = error;
            }

            public string Stalled
            {
                get { return null; }
            }

            public bool Run(Action work, TimeSpan timeout)
            {
                throw _error;
            }
        }

        /// <summary>
        /// A user interface that runs work where it is asked, except for one thread, whose work
        /// it holds until told to let go: a write holding the lock while its half waits.
        /// </summary>
        private sealed class HoldingUi : IUiThread
        {
            private readonly ManualResetEventSlim _held;
            private readonly ManualResetEventSlim _release;

            public HoldingUi(ManualResetEventSlim held, ManualResetEventSlim release)
            {
                _held = held;
                _release = release;
            }

            public Thread Holding { get; set; }

            public string Stalled
            {
                get { return null; }
            }

            public bool Run(Action work, TimeSpan timeout)
            {
                if (Thread.CurrentThread == Holding)
                {
                    _held.Set();
                    _release.Wait(TimeSpan.FromSeconds(30));
                    return false;
                }

                work();
                return true;
            }
        }

        /// <summary>
        /// Makes the database undecided, as copies that each recreated an authority leave it once
        /// they are merged: authorities side by side and none of them retired, two here. Answers
        /// with their digests.
        /// </summary>
        private static string[] Undecided(TemporaryDatabase database)
        {
            return StoreSeeds.Undecided(
                new KdbxStore(database.Database, GateVersion.Current, null));
        }

        /// <summary>
        /// Adds one more authority beside those the database holds, as another synchronize would
        /// bring it, and answers with its digest.
        /// </summary>
        private string Third()
        {
            var third = StoreSeeds.Beside(Store());
            _candidates = _candidates.Concat(new[] { third }).ToArray();
            return third;
        }

        /// <summary>The database's store, read and written directly.</summary>
        private KdbxStore Store()
        {
            return new KdbxStore(_database.Database, GateVersion.Current, null);
        }

        /// <summary>Whether the database's store holds a retirement of this authority.</summary>
        private bool Retired(string id)
        {
            using (var reading = Store().Read())
            {
                return reading.InForce.Taken(StoreKinds.Retired).Contains(id);
            }
        }

        /// <summary>The identifier of the entry holding this authority's record.</summary>
        private KeePassLib.PwUuid EntryOf(string id)
        {
            using (var reading = Store().Read())
            {
                var record = reading.InForce.Authorities.Single(found => found.Form.Member(StoreKinds.Id) == id);
                return new KeePassLib.PwUuid(KeePassGate.Testing.StoreComposer.BytesOf(record.Hex));
            }
        }

        /// <summary>
        /// Merges another copy into the database with KeePass's own merge, doing something
        /// wherever the merge comes back to its status logger, which is where a merge pumps.
        /// Answers with how often it came back.
        /// </summary>
        private int Merged(Action inside)
        {
            using (var elsewhere = TemporaryDatabase.New())
            {
                // A copy of the same database, as KeePass matches them, with entries of its own
                // for the merge to bring.
                elsewhere.Database.RootGroup.Uuid = _database.Database.RootGroup.Uuid;
                for (var i = 0; i < 20; i++)
                {
                    var entry = new PwEntry(true, true);
                    entry.Strings.Set(
                        PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, "an invented service " + i));
                    elsewhere.Database.RootGroup.AddEntry(entry, true);
                }

                var calls = 0;
                _database.Database.MergeIn(
                    elsewhere.Database,
                    PwMergeMethod.Synchronize,
                    new Calling(() =>
                    {
                        calls++;
                        inside();
                    }));
                return calls;
            }
        }

        /// <summary>A status logger that does one thing wherever the merge comes back to it.</summary>
        private sealed class Calling : KeePassLib.Interfaces.IStatusLogger
        {
            private readonly Action _called;

            public Calling(Action called)
            {
                _called = called;
            }

            public void StartLogging(string strOperation, bool bWriteOperationToLog)
            {
            }

            public void EndLogging()
            {
            }

            public bool SetProgress(uint uPercent)
            {
                _called();
                return true;
            }

            public bool SetText(string strNewText, KeePassLib.Interfaces.LogStatusType lsType)
            {
                _called();
                return true;
            }

            public bool ContinueWork()
            {
                _called();
                return true;
            }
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

        /// <summary>Every line logged, in order.</summary>
        private sealed class LinesLog : IGateLog
        {
            public List<string> Lines { get; } = new List<string>();

            public void Info(string message)
            {
                Lines.Add(message);
            }

            public void Warn(string message)
            {
                Lines.Add(message);
            }

            public void Error(string message, Exception error)
            {
                Lines.Add(message);
            }

            public void Unexpected(string message, Exception error)
            {
                Lines.Add(message);
            }
        }

        private sealed class TellingPrompt : IOperatorPrompt
        {
            public string Told { get; private set; }

            /// <summary>Called as the operator is told, for a test that asks what was going on then.</summary>
            public Action Telling { get; set; }

            public bool Confirm(string title, string question)
            {
                return false;
            }

            public void Tell(string title, string news)
            {
                if (Telling != null)
                {
                    Telling();
                }

                Told = news;
            }
        }
    }
}
