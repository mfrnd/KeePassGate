using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Pipeline;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Utility;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A create under a create key, against a real database: the identifier it makes the entry
    /// under, and every place KeePass can hold that identifier afterwards, `API.md` §413.
    /// </summary>
    /// <remarks>
    /// The unit tier holds the handler and the order of the answers against the fake. These tests
    /// ask what only KeePass can answer: that a `PwEntry` takes the identifier and keeps it in the
    /// file, that the recycle bin, another group, a group of the same identifier and the deleted
    /// objects are all found, an entry of the plugin's store among them, that the identifier is
    /// answered after the body and before an Add Group dialog that may take the group back out, and
    /// that two tries at once meet in the writer's lock. Everything here is invented.
    /// </remarks>
    [TestFixture]
    public sealed class CreateKeyInRealDatabaseTests
    {
        /// <summary>A client key, bytes 64 to 95, as the protocol vectors spell it.</summary>
        private static readonly string Client = KeePassGate.Hex.Of(Enumerable.Range(64, 32).Select(i => (byte)i).ToArray());

        /// <summary>A create key made fresh for one create, bytes 128 to 143 in hexadecimal.</summary>
        private const string Fresh = "808182838485868788898a8b8c8d8e8f";

        private TemporaryDatabase _database;
        private IVault _vault;
        private int _saves;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _saves = 0;
            _vault = new KdbxVault(_database.Database, Writer(), TestTags.Fixed, null);
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void An_entry_made_under_a_create_key_carries_the_identifier_into_the_file()
        {
            var uuid = CreateKey.Uuid(Client, Fresh);
            _database.Database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(true), DateTime.UtcNow));

            var write = Create(_vault.RootAlias, uuid);

            Assert.That(write.Ok, Is.True, write.Reason + ", with the deletion of another node recorded");
            Assert.That(write.Uuid, Is.EqualTo(uuid), "answered as KeePass writes an identifier");
            Assert.That(write.Uuid, Is.EqualTo("A9C669ABDFBABA859215C4416AB40CAA"), "the value the client is held to");

            _database.SaveCloseAndReopen();
            var kept = Kept(uuid);

            Assert.That(kept, Is.Not.Null, "the file holds the entry under that identifier");
            Assert.That(kept.Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo("an invented service"));
        }

        [Test]
        public void A_try_after_the_entry_was_made_is_already_created_and_neither_changes_nor_saves()
        {
            var uuid = CreateKey.Uuid(Client, Fresh);
            Assert.That(Create(_vault.RootAlias, uuid).Ok, Is.True);
            var saves = _saves;
            var count = _database.RootGroup.GetEntries(true).UCount;

            var again = Create(_vault.RootAlias, uuid);

            Assert.That(again.IsAlreadyCreated, Is.True, again.Reason);
            Assert.That(again.IsConflict, Is.True, "a conflict, of its own kind");
            Assert.That(_database.RootGroup.GetEntries(true).UCount, Is.EqualTo(count), "nothing was made");
            Assert.That(_saves, Is.EqualTo(saves), "and nothing was saved");
        }

        [Test]
        public void An_entry_in_the_recycle_bin_still_carries_the_identifier()
        {
            _database.Database.RecycleBinEnabled = true;
            var uuid = CreateKey.Uuid(Client, Fresh);
            Assert.That(Create(_vault.RootAlias, uuid).Ok, Is.True);
            Assert.That(_vault.DeleteEntry(uuid, VaultAskings.Free).Ok, Is.True);
            Assert.That(_vault.Entry(uuid), Is.Null, "out of the API's reach");

            var again = Create(_vault.RootAlias, uuid);

            Assert.That(again.IsAlreadyCreated, Is.True, again.Reason);
            Assert.That(Kept(uuid).ParentGroup.Uuid, Is.EqualTo(_database.Database.RecycleBinUuid), "still in the bin");
        }

        [Test]
        public void An_entry_deleted_for_good_takes_the_identifier_while_the_database_records_it()
        {
            // The operator's ruling of 2026-12-20, and its limit: emptying the record of deleted
            // objects, which KeePass's Database Maintenance offers, frees the identifier again.
            _database.Database.RecycleBinEnabled = false;
            var uuid = CreateKey.Uuid(Client, Fresh);
            Assert.That(Create(_vault.RootAlias, uuid).Ok, Is.True);
            Assert.That(_vault.DeleteEntry(uuid, VaultAskings.Free).Ok, Is.True);
            Assert.That(Kept(uuid), Is.Null, "gone from the tree");

            var again = Create(_vault.RootAlias, uuid);

            Assert.That(again.IsAlreadyCreated, Is.True, again.Reason);
            Assert.That(Kept(uuid), Is.Null, "and not brought back");

            _database.Database.DeletedObjects.Clear();
            var after = Create(_vault.RootAlias, uuid);

            Assert.That(after.Ok, Is.True, after.Reason);
            Assert.That(after.Uuid, Is.EqualTo(uuid), "made again once nothing records the removal");
        }

        [Test]
        public void An_entry_moved_to_another_group_still_carries_the_identifier()
        {
            var first = Created(_vault.CreateGroup(_vault.RootAlias, "Invented", null));
            var second = Created(_vault.CreateGroup(_vault.RootAlias, "Also invented", null));
            var uuid = CreateKey.Uuid(Client, Fresh);
            Assert.That(Create(first, uuid).Ok, Is.True);

            var entry = Kept(uuid);
            entry.ParentGroup.Entries.Remove(entry);
            Group(second).AddEntry(entry, true);

            Assert.That(Create(first, uuid).IsAlreadyCreated, Is.True, "the identifier is looked up in the whole tree, not in the group alone");
        }

        [Test]
        public void A_group_carrying_the_identifier_takes_it_as_an_entry_does()
        {
            var uuid = CreateKey.Uuid(Client, Fresh);
            var group = new PwGroup(false, true, "Invented", PwIcon.Folder) { Uuid = Identifier(uuid) };
            _database.RootGroup.AddGroup(group, true);

            var write = Create(_vault.RootAlias, uuid);

            Assert.That(write.IsAlreadyCreated, Is.True, write.Reason);
            Assert.That(Kept(uuid), Is.Null, "no entry beside the group");
        }

        [Test]
        public void An_entry_of_the_plugin_s_store_carries_its_identifier_as_any_entry_does()
        {
            // Out of every route's reach, and still an entry of the tree, so an identifier it
            // carries is taken, and the record is left as it was.
            StoreSeeds.Name(DatabaseRules.Keyed(_database.Database), "auditor");
            var record = _database.RootGroup.GetEntries(true).First(entry => entry.ParentGroup.Name == StoreFormat.GroupName);
            var uuid = record.Uuid.ToHexString();
            var count = _database.RootGroup.GetEntries(true).UCount;

            var write = Create(_vault.RootAlias, uuid);

            Assert.That(write.IsAlreadyCreated, Is.True, write.Reason);
            Assert.That(Kept(uuid), Is.SameAs(record), "the record still carries it");
            Assert.That(_database.RootGroup.GetEntries(true).UCount, Is.EqualTo(count), "nothing was made");
        }

        [Test]
        public void A_taken_identifier_is_answered_after_the_body_and_before_a_group_an_add_dialog_may_take_away()
        {
            // The order `AlreadyCreated` in `openapi.yaml` gives: a body that can never be made
            // is a conflict whatever the identifier, a taken identifier is answered whatever
            // Add Group dialog is open on the group, and only a create that could land waits
            // for that dialog.
            var adding = new PwGroup(true, true, "Adding", PwIcon.Folder);
            _database.RootGroup.AddGroup(adding, true);
            var group = adding.Uuid.ToHexString();
            var taken = CreateKey.Uuid(Client, Fresh);
            Assert.That(Create(_vault.RootAlias, taken).Ok, Is.True);
            var free = CreateKey.Uuid(Client, Fresh + "0");

            using (var windows = new GlobalWindowManagerWindows())
            using (var dialogs = new GroupDialogs(windows, NullGateLog.Instance))
            using (var add = new KeePass.Forms.GroupForm())
            {
                Assert.That(dialogs.Start(), Is.True);
                var vault = new KdbxVault(
                    _database.Database, new DatabaseWriter(CurrentThread.Instance, Save, null, dialogs, null), TestTags.Fixed, null);

                add.InitEx(adding, true, null, _database.Database);
                KeePass.UI.GlobalWindowManager.AddWindow(add);
                try
                {
                    var planted = new[] { new VaultNewField(PwDefs.TitleField, "planted", false) };
                    var conflict = vault.CreateEntry(group, Named(), VaultAskings.Free, null, planted, taken);
                    var already = vault.CreateEntry(group, Named(), VaultAskings.Free, null, null, taken);
                    var iconAbsent = vault.CreateEntry(
                        group, Named(), VaultAskings.Free, null, null, taken, VaultIconAsked.Named("absent"));
                    var waiting = vault.CreateEntry(group, Named(), VaultAskings.Free, null, null, free);

                    Assert.That(conflict.IsConflict, Is.True, conflict.Reason);
                    Assert.That(conflict.IsAlreadyCreated, Is.False, "the body first");
                    Assert.That(already.IsAlreadyCreated, Is.True, "then the identifier: " + already.Reason);
                    Assert.That(iconAbsent.IsAlreadyCreated, Is.True, "whatever icon it names: " + iconAbsent.Reason);
                    Assert.That(waiting.IsBusy, Is.True, "and only then the dialog: " + waiting.Reason);
                }
                finally
                {
                    KeePass.UI.GlobalWindowManager.RemoveWindow(add);
                }
            }

            Assert.That(adding.Entries.UCount, Is.EqualTo(0u), "nothing was made");
        }

        [Test]
        public void Two_tries_at_once_make_a_single_entry()
        {
            // Two connections sending the same try, each on a thread of its own, meet in the
            // writer's lock, and the second finds what the first made.
            var uuid = CreateKey.Uuid(Client, Fresh);
            var writes = new VaultWrite[2];
            var failures = new Exception[2];
            using (var start = new Barrier(2))
            {
                var threads = Enumerable.Range(0, 2).Select(n => new Thread(() =>
                    failures[n] = Thrown.By(() =>
                    {
                        start.SignalAndWait();
                        writes[n] = Create(_vault.RootAlias, uuid);
                    }))).ToList();

                threads.ForEach(thread => thread.Start());
                threads.ForEach(thread => Assert.That(thread.Join(TimeSpan.FromMinutes(1)), Is.True));
            }

            Assert.That(failures, Has.All.Null);
            Assert.That(writes.Count(write => write.Ok), Is.EqualTo(1), string.Join("; ", writes.Select(write => write.Reason)));
            Assert.That(writes.Count(write => write.IsAlreadyCreated), Is.EqualTo(1));
            Assert.That(
                _database.RootGroup.GetEntries(true).Count(entry => entry.Uuid.Equals(Identifier(uuid))),
                Is.EqualTo(1));
        }

        [Test]
        public void A_try_whose_save_was_taken_back_out_leaves_the_identifier_free()
        {
            var uuid = CreateKey.Uuid(Client, Fresh);
            var notSaving = new KdbxVault(
                _database.Database, new DatabaseWriter(CurrentThread.Instance, db => { }, null, null, null), TestTags.Fixed, null);

            var lost = notSaving.CreateEntry(_vault.RootAlias, Named(), VaultAskings.Free, null, null, uuid);

            Assert.That(lost.IsUnsaved, Is.True, lost.Reason);
            Assert.That(Kept(uuid), Is.Null, "taken back out");

            var again = Create(_vault.RootAlias, uuid);

            Assert.That(again.Ok, Is.True, again.Reason);
            Assert.That(again.Uuid, Is.EqualTo(uuid));
        }

        [Test]
        public void Text_that_is_no_identifier_is_a_failure_on_this_side_and_makes_nothing()
        {
            // Only the handler names an identifier, and only an identifier it derived.
            var count = _database.RootGroup.GetEntries(true).UCount;

            foreach (var nonsense in new[] { "", "7b1c", new string('z', 32), new string('0', 32) })
            {
                var write = Create(_vault.RootAlias, nonsense);

                Assert.That(write.IsFailed, Is.True, nonsense);
            }

            Assert.That(_database.RootGroup.GetEntries(true).UCount, Is.EqualTo(count));
        }

        private VaultWrite Create(string group, string uuid)
        {
            return _vault.CreateEntry(group, Named(), VaultAskings.Free, null, null, uuid);
        }

        private static IReadOnlyDictionary<string, string> Named()
        {
            return new Dictionary<string, string> { { PwDefs.TitleField, "an invented service" } };
        }

        private static PwUuid Identifier(string uuid)
        {
            return new PwUuid(MemUtil.HexStringToByteArray(uuid));
        }

        /// <summary>The entry itself, wherever it sits in the tree, the recycle bin included.</summary>
        private PwEntry Kept(string uuid)
        {
            return _database.RootGroup.FindEntry(Identifier(uuid), true);
        }

        private PwGroup Group(string uuid)
        {
            return _database.RootGroup.FindGroup(Identifier(uuid), true);
        }

        private static string Created(VaultWrite write)
        {
            Assert.That(write.Ok, Is.True, write.Reason);
            return write.Uuid;
        }

        private DatabaseWriter Writer()
        {
            return new DatabaseWriter(CurrentThread.Instance, Save, null, null, null);
        }

        private void Save(PwDatabase database)
        {
            Interlocked.Increment(ref _saves);
            database.Save(null);
        }
    }
}
