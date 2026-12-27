using System.Collections.Generic;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The recycle bin as a record of the plugin's store over a real database, `STORE.md` §619:
    /// made with the store, recorded by a removal that makes it in the removal's own save, and
    /// every group recorded out of the API's reach wherever it sits, until it is released.
    /// </summary>
    /// <remarks>
    /// Everything in here is invented, and the database is built and deleted by the fixture.
    /// </remarks>
    [TestFixture]
    public sealed class RecycleBinRecordTests
    {
        private TemporaryDatabase _database;
        private int _saves;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _saves = 0;
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void Create_makes_the_bin_where_the_database_keeps_one_and_has_none_and_records_it()
        {
            // As KeePass makes the bin, and leaving when the bin was last decided about as it was.
            _database.Database.RecycleBinEnabled = true;
            _database.Database.RecycleBinUuid = PwUuid.Zero;
            var changed = _database.Database.RecycleBinChanged;

            StoreSeeds.Authority(Store());

            var bin = KdbxVault.Bin(_database.Database, _database.RootGroup);
            Assert.That(bin, Is.Not.Null, "a bin made");
            Assert.That(bin.ParentGroup, Is.SameAs(_database.RootGroup));
            Assert.That(bin.Name, Is.EqualTo(RecycleBins.Name));
            Assert.That(bin.IconId, Is.EqualTo(PwIcon.TrashBin));
            Assert.That(bin.EnableSearching, Is.False);
            Assert.That(bin.EnableAutoType, Is.False);
            Assert.That(_database.Database.RecycleBinChanged, Is.EqualTo(changed));
            Assert.That(OutOfReach(), Is.EquivalentTo(new[] { Hex.Of(bin.Uuid.UuidBytes) }));
        }

        [Test]
        public void Create_makes_no_bin_where_the_database_keeps_none()
        {
            _database.Database.RecycleBinEnabled = false;

            StoreSeeds.Authority(Store());

            Assert.That(KdbxVault.Bin(_database.Database, _database.RootGroup), Is.Null);
            Assert.That(OutOfReach(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_bin_switched_off_is_recorded_and_stays_out_of_reach_once_another_group_is_named(bool madeBefore)
        {
            // Switching the bin off in KeePass leaves the group named, with what was deleted into
            // it. The first case records it with the store's first write, the second with a change
            // through the API.
            var former = new PwGroup(true, true, RecycleBins.Name, PwIcon.TrashBin);
            _database.RootGroup.AddGroup(former, true);
            _database.Database.RecycleBinEnabled = false;
            _database.Database.RecycleBinUuid = madeBefore ? PwUuid.Zero : former.Uuid;
            StoreSeeds.Authority(Store());
            var vault = Vault();
            if (madeBefore)
            {
                _database.Database.RecycleBinUuid = former.Uuid;
                Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            }

            Assert.That(OutOfReach(), Is.EqualTo(new[] { Hex.Of(former.Uuid.UuidBytes) }));

            var other = new PwGroup(true, true, "Another bin", PwIcon.TrashBin);
            _database.RootGroup.AddGroup(other, true);
            _database.Database.RecycleBinEnabled = true;
            _database.Database.RecycleBinUuid = other.Uuid;
            Assert.That(vault.Group(former.Uuid.ToHexString()), Is.Null);
        }

        [Test]
        public void Start_store_again_makes_the_bin_where_the_database_has_none_and_records_it()
        {
            _database.Database.RecycleBinEnabled = false;
            var store = Store();
            StoreSeeds.Authority(store);
            _database.Database.RecycleBinEnabled = true;

            var started = new AuthorityService(store, NullGateLog.Instance).StartAgain();

            Assert.That(started.Succeeded, Is.True, started.Message);
            var bin = KdbxVault.Bin(_database.Database, _database.RootGroup);
            Assert.That(bin, Is.Not.Null);
            Assert.That(OutOfReach(), Is.EquivalentTo(new[] { Hex.Of(bin.Uuid.UuidBytes) }));
        }

        [Test]
        public void A_removal_that_makes_the_first_bin_records_it_in_its_own_save()
        {
            _database.Database.RecycleBinEnabled = false;
            StoreSeeds.Authority(Store());
            _database.Database.RecycleBinEnabled = true;
            var vault = Vault();
            var entry = Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            _saves = 0;

            var removed = vault.DeleteEntry(entry, VaultAskings.Free);

            Assert.That(removed.Ok, Is.True, removed.Reason);
            Assert.That(_saves, Is.EqualTo(1), "the record is saved with the removal");
            Assert.That(_database.Database.Modified, Is.False);
            var bin = KdbxVault.Bin(_database.Database, _database.RootGroup);
            Assert.That(bin, Is.Not.Null, "the removal made the bin");
            Assert.That(OutOfReach(), Is.EquivalentTo(new[] { Hex.Of(bin.Uuid.UuidBytes) }));
            Assert.That(State(), Is.EqualTo(StoreState.Whole));
        }

        [Test]
        public void A_change_that_leaves_the_bin_recorded_writes_nothing_into_the_store()
        {
            StoreSeeds.Authority(Store());
            var vault = Vault();
            var entry = Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            var records = Records();

            Assert.That(vault.DeleteEntry(entry, VaultAskings.Free).Ok, Is.True);

            Assert.That(Records(), Is.EqualTo(records), "the bin Create made is recorded already");
        }

        [Test]
        public void A_former_bin_and_what_it_holds_are_out_of_reach_wherever_it_sits()
        {
            // A merge that keeps the other copy's bin leaves this one an ordinary group, which an
            // operator or a merge may then move anywhere.
            StoreSeeds.Authority(Store());
            var vault = Vault();
            var entry = Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            Assert.That(vault.DeleteEntry(entry, VaultAskings.Free).Ok, Is.True);
            var former = KdbxVault.Bin(_database.Database, _database.RootGroup);
            var shelf = Created(vault.CreateGroup(vault.RootAlias, "Shelf", null));

            var other = new PwGroup(true, true, "Another copy's bin", PwIcon.TrashBin);
            _database.RootGroup.AddGroup(other, true);
            _database.Database.RecycleBinUuid = other.Uuid;
            former.ParentGroup.Groups.Remove(former);
            Group(shelf).AddGroup(former, true);
            var inside = new PwGroup(true, true, "Inside", PwIcon.Folder);
            former.AddGroup(inside, true);

            var id = former.Uuid.ToHexString();
            Assert.That(vault.Group(id), Is.Null);
            Assert.That(vault.Group(inside.Uuid.ToHexString()), Is.Null, "nor anything inside it");
            Assert.That(vault.Entries(id), Is.Null);
            Assert.That(vault.Entry(entry), Is.Null);
            Assert.That(vault.Groups().Select(group => group.Uuid), Has.No.Member(id).And.No.Member(inside.Uuid.ToHexString()));
            Assert.That(vault.Subgroups(shelf), Is.Empty);
            Assert.That(vault.Entries().Select(found => found.Uuid), Has.No.Member(entry));
            Assert.That(vault.CreateEntry(id, Named("an entry put into it")).Ok, Is.False, "nothing is put into it");
            Assert.That(vault.DeleteGroup(shelf, VaultAskings.Free).IsConflict, Is.True, "and a group holding it is not empty");
        }

        [Test]
        public void A_record_deleted_by_hand_still_holds_the_group_out_of_reach_by_its_summary_entry()
        {
            StoreSeeds.Authority(Store());
            var former = KdbxVault.Bin(_database.Database, _database.RootGroup);
            _database.Database.RecycleBinUuid = PwUuid.Zero;
            var version = _database.RootGroup.GetEntries(true)
                .Single(record => record.Strings.ReadSafe(StoreFormat.KindField) == StoreKinds.Version);
            version.ParentGroup.Entries.Remove(version);
            _database.Database.DeletedObjects.Add(new PwDeletedObject(version.Uuid, System.DateTime.UtcNow));

            Assert.That(State(), Is.EqualTo(StoreState.Whole));
            Assert.That(Vault().Group(former.Uuid.ToHexString()), Is.Null);
        }

        [Test]
        public void A_bin_that_is_the_plugin_s_own_group_is_not_recorded()
        {
            // An arrangement `STORE.md` §637 names as unsupported: the group is out of reach as
            // the store is, and a record of it would offer the store's own group for release.
            StoreSeeds.Authority(Store());
            var plugin = _database.RootGroup.Groups.Single(StoreNodes.Holds);
            _database.Database.RecycleBinUuid = plugin.Uuid;
            var vault = Vault();
            var entry = Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            var before = OutOfReach();

            var removed = vault.DeleteEntry(entry, VaultAskings.Free);

            Assert.That(removed.Ok, Is.True, removed.Reason);
            Assert.That(OutOfReach(), Is.EquivalentTo(before), "the store's own group recorded as a bin");
        }

        [Test]
        public void A_change_that_leaves_a_bin_a_stopped_store_cannot_record_is_taken_back_and_answered_with_the_store_s_word()
        {
            _database.Database.RecycleBinEnabled = false;
            StoreSeeds.Authority(Store());
            _database.Database.RecycleBinEnabled = true;
            var vault = Vault();
            var entry = Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            var summary = _database.RootGroup.GetEntries(true)
                .First(record => record.Strings.ReadSafe(StoreFormat.KindField) == StoreKinds.Head);
            summary.Strings.Set(StoreFormat.DataField, new KeePassLib.Security.ProtectedString(false, "damaged"));
            Assume.That(State(), Is.EqualTo(StoreState.Stopped));

            var refused = vault.DeleteEntry(entry, VaultAskings.Free);

            Assert.That(refused.Word, Is.EqualTo(StoreWords.Stopped), refused.Reason);
            Assert.That(vault.Entry(entry), Is.Not.Null, "the removal was taken back");
            Assert.That(KdbxVault.Bin(_database.Database, _database.RootGroup), Is.Null, "with the bin it made");
        }

        [Test]
        public void A_change_that_leaves_a_bin_a_full_store_has_no_room_to_record_is_taken_back_and_answered_frozen()
        {
            // `STORE.md` §619 and §643: a change is never made without the record of the bin it
            // leaves, so a store a compaction gives no room refuses it as a write that does not fit.
            _database.Database.RecycleBinEnabled = false;
            StoreSeeds.Authority(Store());
            _database.Database.RecycleBinEnabled = true;
            var vault = Vault();
            var entry = Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
            new StoredAdmissions(_database.Database).FillTo(StoreFormat.MaxItems);
            Assume.That(State(), Is.EqualTo(StoreState.Frozen));
            _saves = 0;

            var refused = vault.DeleteEntry(entry, VaultAskings.Free);

            Assert.That(refused.Word, Is.EqualTo(StoreWords.Frozen), refused.Reason);
            Assert.That(vault.Entry(entry), Is.Not.Null, "the removal was taken back");
            Assert.That(KdbxVault.Bin(_database.Database, _database.RootGroup), Is.Null, "with the bin it made");
            Assert.That(_saves, Is.Zero, "and nothing saved");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_bin_made_in_a_copy_from_before_the_store_is_an_ordinary_group_once_a_merge_keeps_the_recorded_bin(bool intoTheOlder)
        {
            // An open case `STORE.md` §619 states: nothing records the older copy's bin, and a bin
            // is recognized by nothing but its record.
            _database.Save();
            using (var older = TemporaryDatabase.New())
            {
                System.IO.File.Copy(_database.Path, older.Path, true);
                older.Reopen();
                var bin = new PwGroup(true, true, RecycleBins.Name, PwIcon.TrashBin);
                older.RootGroup.AddGroup(bin, true);
                older.Database.RecycleBinUuid = bin.Uuid;
                StoreSeeds.Authority(Store());
                if (intoTheOlder)
                {
                    _database.Database.RecycleBinChanged = older.Database.RecycleBinChanged.AddMinutes(1);
                }

                var into = intoTheOlder ? older.Database : _database.Database;
                into.MergeIn(intoTheOlder ? _database.Database : older.Database, PwMergeMethod.Synchronize, null);

                Assert.That(into.RecycleBinUuid, Is.Not.EqualTo(bin.Uuid), "the recorded bin kept");
                var vault = new KdbxVault(into, new DatabaseWriter(CurrentThread.Instance, Save, null, null, null), TestTags.Fixed, null);
                Assert.That(vault.Group(bin.Uuid.ToHexString()), Is.Not.Null, "and the other served, as documented");
            }
        }

        [Test]
        public void A_removal_whose_save_does_not_land_is_taken_back_with_the_record_and_the_bin_it_made()
        {
            var entry = Unrecorded();
            var records = Records();
            var vault = Vault(new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, null));

            var unsaved = vault.DeleteEntry(entry, VaultAskings.Free);

            Assert.That(unsaved.IsUnsaved, Is.True, unsaved.Reason);
            Assert.That(vault.Entry(entry), Is.Not.Null, "the removal was taken back");
            Assert.That(KdbxVault.Bin(_database.Database, _database.RootGroup), Is.Null, "with the bin it made");
            Assert.That(Records(), Is.EqualTo(records), "and the record of the bin");
            Assert.That(State(), Is.EqualTo(StoreState.Whole));
            Assert.That(_database.Database.Modified, Is.False);
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void A_removal_whose_record_replaces_an_entry_a_dialog_holds_is_taken_back_and_answered_busy()
        {
            var entry = Unrecorded();
            var summary = _database.RootGroup.GetEntries(true)
                .Single(record => record.Strings.ReadSafe(StoreFormat.KindField) == StoreKinds.Head);

            using (var windows = new GlobalWindowManagerWindows())
            using (var dialogs = new GroupDialogs(windows, NullGateLog.Instance))
            using (var icons = new System.Windows.Forms.ImageList())
            using (var form = new KeePass.Forms.PwEntryForm())
            {
                dialogs.Start();
                form.InitEx(summary, KeePass.Forms.PwEditMode.EditExistingEntry, _database.Database, icons, false, false);
                KeePass.UI.GlobalWindowManager.AddWindow(form);
                try
                {
                    var vault = Vault(new DatabaseWriter(CurrentThread.Instance, Save, null, dialogs, null));
                    _saves = 0;

                    var busy = vault.DeleteEntry(entry, VaultAskings.Free);

                    Assert.That(busy.IsBusy, Is.True, busy.Reason);
                    Assert.That(vault.Entry(entry), Is.Not.Null, "the removal was taken back");
                    Assert.That(_saves, Is.Zero);
                }
                finally
                {
                    KeePass.UI.GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void A_removal_whose_record_compacts_the_store_first_writes_the_compaction_down()
        {
            var entry = Unrecorded();
            Live.LiveCompactTests.PastHalf(_database.Database, Live.LiveCompactTests.Seeded);
            var compacted = 0;
            var writer = new DatabaseWriter(CurrentThread.Instance, Save, null, null, null)
            {
                CompactionAudit = (id, made) => compacted++,
            };

            Assert.That(Vault(writer).DeleteEntry(entry, VaultAskings.Free).Ok, Is.True);

            Assert.That(compacted, Is.EqualTo(1));
        }

        [Test]
        public void A_removal_whose_record_throws_is_taken_back()
        {
            var entry = Unrecorded();
            var vault = Vault(new DatabaseWriter(CurrentThread.Instance, Save, null, null, new ThrowingLog()));
            new StoredAdmissions(_database.Database).FillTo(StoreFormat.MaxItems);
            Assume.That(State(), Is.EqualTo(StoreState.Frozen));

            Assert.Throws<System.NullReferenceException>(() => vault.DeleteEntry(entry, VaultAskings.Free));

            Assert.That(vault.Entry(entry), Is.Not.Null);
            Assert.That(KdbxVault.Bin(_database.Database, _database.RootGroup), Is.Null);
        }

        /// <summary>An entry in a database whose store was made before the database kept a bin.</summary>
        private string Unrecorded()
        {
            _database.Database.RecycleBinEnabled = false;
            StoreSeeds.Authority(Store());
            _database.Database.RecycleBinEnabled = true;
            var vault = Vault();
            return Created(vault.CreateEntry(vault.RootAlias, Named("an invented service")));
        }

        private KdbxVault Vault()
        {
            return Vault(new DatabaseWriter(CurrentThread.Instance, Save, null, null, null));
        }

        private KdbxVault Vault(DatabaseWriter writer)
        {
            return new KdbxVault(_database.Database, writer, TestTags.Fixed, null);
        }

        private void Save(PwDatabase database)
        {
            _saves++;
            database.Save(null);
        }

        private IGateStore Store()
        {
            return DatabaseAuthority.Store(_database.Database);
        }

        private ISet<string> OutOfReach()
        {
            using (var reading = Store().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                return reading.InForce.BinsOutOfReach;
            }
        }

        private StoreState State()
        {
            using (var reading = Store().Read())
            {
                return reading.State;
            }
        }

        /// <summary>The identifiers of the store's records the tree holds, ordered.</summary>
        private IReadOnlyList<string> Records()
        {
            return _database.RootGroup.GetEntries(true)
                .Where(record => record.Strings.Exists(StoreFormat.KindField))
                .Select(record => record.Uuid.ToHexString())
                .OrderBy(id => id, System.StringComparer.Ordinal)
                .ToList();
        }

        private PwGroup Group(string uuid)
        {
            return _database.RootGroup.FindGroup(new PwUuid(KeePassLib.Utility.MemUtil.HexStringToByteArray(uuid)), true);
        }

        private static IReadOnlyDictionary<string, string> Named(string title)
        {
            return new Dictionary<string, string> { { PwDefs.TitleField, title } };
        }

        private static string Created(VaultWrite write)
        {
            Assert.That(write.Ok, Is.True, write.Reason);
            return write.Uuid;
        }

        /// <summary>A log whose warning throws what no filter of the plugin's names.</summary>
        private sealed class ThrowingLog : IGateLog
        {
            public void Info(string message)
            {
            }

            public void Warn(string message)
            {
                throw new System.NullReferenceException("a log's defect");
            }

            public void Error(string message, System.Exception error)
            {
            }

            public void Unexpected(string message, System.Exception error)
            {
            }
        }
    }
}
