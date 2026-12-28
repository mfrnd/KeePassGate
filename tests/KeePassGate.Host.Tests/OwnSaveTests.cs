using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using KeePass.Ecas;
using KeePass.Forms;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Serialization;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The plugin's own save, over a real database and file, with the events KeePass's window
    /// raises around it in the order `MainForm.SaveDatabase` raises them.
    /// </summary>
    /// <remarks>
    /// The window is made without its constructor, since its events are all that is wanted. The
    /// end to end tier drives the same with a real window: `LiveMenuInsideASaveTests`.
    /// </remarks>
    [TestFixture]
    public sealed class OwnSaveTests
    {
        private TemporaryDatabase _database;
        private MainForm _window;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _database.Save();
            _window = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_save_that_landed_with_nothing_changed_beside_it_leaves_nothing_unsaved()
        {
            var own = Saved(Write);

            Assert.That(own.Landed, Is.True);
            Assert.That(own.Changed, Is.False);
            Assert.That(_database.Database.Modified, Is.False);
        }

        [Test]
        public void A_command_run_behind_the_point_the_save_had_reached_is_seen_though_the_save_lowers_the_flag_again()
        {
            var own = Saved(database =>
            {
                EventHandler<IOAccessEventArgs> chosen = (sender, access) => ChangedByCommand(database);
                IOConnection.IOAccessPre += chosen;
                try
                {
                    Write(database);
                }
                finally
                {
                    IOConnection.IOAccessPre -= chosen;
                }
            });

            Assert.That(own.Landed, Is.True);
            Assert.That(own.Changed, Is.True);
        }

        [Test]
        public void A_change_made_before_KeePass_writes_the_file_is_in_the_file()
        {
            var own = Saved(database =>
            {
                ChangedByCommand(database);
                Write(database);
            });

            Assert.That(own.Landed, Is.True);
            Assert.That(own.Changed, Is.False);
        }

        [Test]
        public void A_trigger_on_the_save_of_a_client_s_write_sees_the_unsaved_change()
        {
            // The condition Database has unsaved changes, over the database whose save raised the
            // trigger, asked of KeePass where `MainForm.SaveDatabase` raises Saving database file.
            var condition = typeof(EcasCondition).Assembly.GetType("KeePass.Ecas.EcasDefaultConditionProvider", true)
                .GetMethod("IsDatabaseModified", BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic);
            var properties = new EcasPropertyDictionary();
            properties.Set(EcasProperty.Database, _database.Database);
            var asked = new object[]
            {
                new EcasCondition { Parameters = new List<string> { "1" } },
                new EcasContext(new EcasTriggerSystem(), new EcasTrigger(true), new EcasEvent(), properties),
            };
            Func<bool> evaluate = () => (bool)condition.Invoke(
                condition.IsStatic ? null : Activator.CreateInstance(condition.DeclaringType, true), asked);

            var before = false;
            var after = true;
            var own = new OwnSave(_window, database =>
            {
                before = evaluate();
                Write(database);
                after = evaluate();
            });
            var outcome = Writer(own, null).Change(
                _database.Database, () => new VaultChange(VaultWrite.Created("abcd"), () => { }));

            Assert.That(outcome.Ok, Is.True, outcome.Reason);
            Assert.That(before, Is.True);
            Assert.That(after, Is.False);
        }

        [TestCase(false, TestName = "A change is not believed on a copy saved inside its save")]
        [TestCase(true, TestName = "An admission is not believed on a copy saved inside its save")]
        public void A_copy_saved_inside_the_save_is_not_the_save(bool admission)
        {
            var path = _database.Database.IOConnectionInfo.Path;
            var file = File.ReadAllBytes(path);
            var undone = 0;
            var own = new OwnSave(_window, database =>
            {
                // `MainForm.SaveDatabaseAs` for a copy, called by another plugin's handler of
                // `FileSaving`, and the save itself then failing.
                database.SaveAs(IOConnectionInfo.FromPath(path + ".copy"), false, null);
                Reported(database, true);
                Reported(database, false);
            });

            var outcome = Writer(own, null).Change(
                _database.Database,
                () =>
                {
                    var change = new VaultChange(VaultWrite.Created("abcd"), () => undone++);
                    return admission ? change.Proven(() => true) : change;
                });

            Assert.That(outcome.IsUnsaved, Is.True, outcome.Reason);
            Assert.That(undone, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(file));
        }

        [Test]
        public void A_database_marked_again_once_the_file_was_written_has_landed_and_was_changed()
        {
            // A trigger that imports, or another plugin's `FileSaved` handler.
            var own = Saved(database =>
            {
                Write(database);
                database.Modified = true;
            });

            Assert.That(own.Landed, Is.True);
            Assert.That(own.Changed, Is.True);
        }

        [Test]
        public void A_write_whose_save_failed_before_it_opened_a_file_leaves_nothing_to_save()
        {
            // KeePass's option of lock files, with the file of another user's KeePass standing.
            var database = _database.Database;
            database.UseFileLocks = true;
            var own = new OwnSave(_window, saved =>
            {
                Assert.Throws<FileLockException>(() => saved.Save(null));
                Reported(saved, false);
            });

            using (new FileLock(database.IOConnectionInfo))
            {
                var outcome = Writer(own, null).Change(
                    database, () => new VaultChange(VaultWrite.Created("abcd"), () => { }));

                Assert.That(outcome.IsUnsaved, Is.True, outcome.Reason);
            }

            Assert.That(database.Modified, Is.False, "KeePass would ask about changes that nobody made");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_save_that_wrote_nothing_did_not_land_whether_it_reported_so_or_was_called_off(bool reported)
        {
            var own = Saved(database =>
            {
                if (reported)
                {
                    Reported(database, false);
                }
            });

            Assert.That(own.Landed, Is.False);
            Assert.That(own.Changed, Is.False, "the plugin's own change is not taken for another's");
            Assert.That(_database.Database.Modified, Is.True);
        }

        [Test]
        public void A_file_written_with_no_event_raised_has_landed()
        {
            // KeePass synchronizes in place of the save on the operator's answer, and raises no
            // `FileSaved` for it. A redraw that throws after the write ends the same way.
            var own = Saved(database => database.Save(null));

            Assert.That(own.Landed, Is.True);
        }

        [Test]
        public void The_save_of_another_database_is_nothing_of_this_one()
        {
            var own = Saved(database => Raise(
                "FileSaved", new FileSavedEventArgs(true, new PwDatabase(), Guid.NewGuid())));

            Assert.That(own.Landed, Is.False);
        }

        [Test]
        public void KeePass_asks_about_the_changes_of_a_database_closed_before_the_file_is_written()
        {
            // `MainForm.CloseDocument` raises `FileClosingPre` and then asks where the flag is up.
            var asked = false;
            var own = Saved(database =>
            {
                Raise("FileClosingPre", new FileClosingEventArgs(database, FileEventFlags.None));
                asked = database.Modified;

                // Answered Yes: the close saves the database, and the save it was closed inside
                // then fails on the closed database.
                Write(database);
                database.Close();
                Reported(database, false);
            });

            Assert.That(asked, Is.True);
            Assert.That(own.Landed, Is.True, "the close wrote what memory held");
        }

        [Test]
        public void A_database_closed_before_the_file_is_written_has_not_landed()
        {
            // Answered by discarding the changes. The close takes the hash of the file away with
            // everything else, and the save it was closed inside then fails and is reported so.
            var own = Saved(database =>
            {
                Raise("FileClosingPre", new FileClosingEventArgs(database, FileEventFlags.None));
                database.Close();
                Reported(database, false);
            });

            Assert.That(own.Landed, Is.False, "the file holds nothing of the change");
        }

        [Test]
        public void A_database_another_plugin_closes_as_it_hears_of_the_save_has_landed()
        {
            // Its `FileSaved` handler was there before the save's own, so it runs first.
            var own = Saved(database =>
            {
                database.Save(null);
                Raise("FileClosingPre", new FileClosingEventArgs(database, FileEventFlags.None));
                database.Close();
                Reported(database, true);
            });

            Assert.That(own.Landed, Is.True);
        }

        [Test]
        public void A_database_closed_after_the_file_was_written_is_closed_with_no_question()
        {
            var asked = false;
            Saved(database =>
            {
                Write(database);
                Raise("FileClosingPre", new FileClosingEventArgs(database, FileEventFlags.None));
                asked = database.Modified;
            });

            Assert.That(asked, Is.False);
        }

        [Test]
        public void KeePass_asks_about_a_change_made_beside_a_save_that_landed_as_it_closes_the_database()
        {
            var asked = false;
            var own = Saved(database =>
            {
                EventHandler<IOAccessEventArgs> chosen = (sender, access) => ChangedByCommand(database);
                IOConnection.IOAccessPre += chosen;
                try
                {
                    Write(database);
                }
                finally
                {
                    IOConnection.IOAccessPre -= chosen;
                }

                Raise("FileClosingPre", new FileClosingEventArgs(database, FileEventFlags.None));
                asked = database.Modified;
                database.Close();
            });

            Assert.That(own.Landed, Is.True);
            Assert.That(asked, Is.True, "the file may not hold the other change");
        }

        [Test]
        public void A_write_that_landed_beside_another_change_is_answered_as_landed_and_leaves_the_database_unsaved()
        {
            var undone = 0;
            bool? drawn = null;
            var own = new OwnSave(_window, database =>
            {
                Write(database);
                ChangedByCommand(database);
            });
            var writer = Writer(own, (database, lists) => drawn = database.Modified);

            var outcome = writer.Change(
                _database.Database, () => new VaultChange(VaultWrite.Created("abcd"), () => undone++));

            Assert.That(outcome.Ok, Is.True, outcome.Reason);
            Assert.That(undone, Is.Zero, "the file holds the change");
            Assert.That(_database.Database.Modified, Is.True, "and may not hold the other");
            Assert.That(drawn, Is.True, "and the window is redrawn with the unsaved mark");
        }

        [Test]
        public void A_write_taken_back_out_leaves_another_change_made_inside_its_save_marked()
        {
            // A synchronize or an import run by a trigger on Saving database file, or another
            // plugin's handler, over a save that then failed.
            var undone = 0;
            var own = new OwnSave(_window, database =>
            {
                ChangedByCommand(database);
                Reported(database, false);
            });
            var writer = Writer(own, null);

            var outcome = writer.Change(
                _database.Database, () => new VaultChange(VaultWrite.Created("abcd"), () => undone++));

            Assert.That(outcome.IsUnsaved, Is.True, outcome.Reason);
            Assert.That(undone, Is.EqualTo(1));
            Assert.That(_database.Database.Modified, Is.True, "the other change is still to be saved");
        }

        [Test]
        public void A_save_that_throws_is_judged_as_the_database_was_left()
        {
            var own = new OwnSave(_window, database => { throw new IOException("the share went away"); });

            Assert.Throws<IOException>(() => own.Save(_database.Database));

            Assert.That(own.Landed, Is.False);
            Assert.That(_database.Database.Modified, Is.True);
            Assert.That(Handlers("FileSaved"), Is.Null, "and nothing stays subscribed");
        }

        private static DatabaseWriter Writer(OwnSave own, Action<PwDatabase, bool> redraw)
        {
            return new DatabaseWriter(CurrentThread.Instance, own.Save, redraw, null, NullGateLog.Instance) { Own = own };
        }

        /// <summary>The result of a save that ran this way.</summary>
        private OwnSave Saved(Action<PwDatabase> save)
        {
            var own = new OwnSave(_window, save);
            own.Save(_database.Database);
            return own;
        }

        /// <summary>The file written and reported, as KeePass does it.</summary>
        private void Write(PwDatabase database)
        {
            database.Save(null);
            Reported(database, true);
        }

        /// <summary>The end of every save of KeePass's: its window redrawn, and then the event.</summary>
        private void Reported(PwDatabase database, bool saved)
        {
            Raise("UIStateUpdated", EventArgs.Empty);
            Raise("FileSaved", new FileSavedEventArgs(saved, database, Guid.NewGuid()));
        }

        /// <summary>A command of KeePass's own that changes the database and redraws the window.</summary>
        private void ChangedByCommand(PwDatabase database)
        {
            database.Modified = true;
            Raise("UIStateUpdated", EventArgs.Empty);
        }

        private void Raise(string name, EventArgs args)
        {
            Handlers(name)?.DynamicInvoke(_window, args);
        }

        private Delegate Handlers(string name)
        {
            var field = typeof(MainForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, "MainForm no longer raises " + name);
            return (Delegate)field.GetValue(_window);
        }
    }
}
