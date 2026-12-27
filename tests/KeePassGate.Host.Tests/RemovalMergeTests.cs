using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// What KeePass's own synchronize makes of a removal through the API, against two real copies
    /// of one database.
    /// </summary>
    /// <remarks>
    /// A merge decides a group, an entry and the recycle bin setting by their times, and takes a
    /// group whole, its own fields with it, from whichever copy's group was modified last. So
    /// whatever a removal stamps claims to be the newer edit at the next synchronize, and these
    /// hold the vault to stamping what KeePass's own delete stamps and nothing more. The other
    /// copy's edit is given a time of its own, after the copies were made and before the removal,
    /// so that the order is the test's rather than the clock's. Both directions are asked, since
    /// `File > Synchronize` can be run on either copy. A rule is a record of the plugin's store,
    /// merged as an entry of its own, and a rule narrowed on the other copy is held beside the
    /// group's fields.
    /// </remarks>
    [TestFixture]
    [NonParallelizable]
    public sealed class RemovalMergeTests
    {
        private const string Notes = "notes written on the other copy";

        private TemporaryDatabase _here;
        private TemporaryDatabase _elsewhere;
        private KdbxVault _vault;
        private DateTime _made;
        private PwGroup _shared;
        private PwGroup _empty;
        private PwEntry _entry;

        [SetUp]
        public void SetUp()
        {
            _here = TemporaryDatabase.New();
            _elsewhere = TemporaryDatabase.New();
            _made = DateTime.UtcNow.AddMinutes(-10);

            // Two copies of one database. KeePass matches nodes by identifier, so the other copy is
            // made by merging this copy into an empty database with the same root.
            _elsewhere.Database.RootGroup.Uuid = _here.Database.RootGroup.Uuid;

            _shared = new PwGroup(true, true, "Shared", PwIcon.Folder);
            _here.Database.RootGroup.AddGroup(_shared, true);
            DatabaseRules.Rule(_here.Database, _shared, ("agent", "RDL"));
            _empty = new PwGroup(true, true, "Empty", PwIcon.Folder);
            _shared.AddGroup(_empty, true);
            _entry = new PwEntry(true, true);
            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
            _shared.AddEntry(_entry, true);

            foreach (var database in new[] { _here.Database, _elsewhere.Database })
            {
                database.RecycleBinEnabled = true;
                database.RecycleBinChanged = _made;
            }

            foreach (var group in new[] { _here.Database.RootGroup, _shared, _empty })
            {
                group.LastModificationTime = _made;
                group.LocationChanged = _made;
            }

            _entry.LastModificationTime = _made;
            _entry.LocationChanged = _made;

            _elsewhere.Database.MergeIn(_here.Database, PwMergeMethod.Synchronize, null);
            _here.Save();

            _vault = new KdbxVault(
                _here.Database,
                new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, null),
                TestTags.Fixed,
                null);
        }

        [TearDown]
        public void TearDown()
        {
            _here.Dispose();
            _elsewhere.Dispose();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_removal_taken_back_out_after_a_merge_inside_the_save_leaves_a_single_node_under_its_identifier(bool bin)
        {
            // A trigger can synchronize inside the save. The other copy moved the node after the
            // removal, so the merge brings it back, and the save fails afterwards.
            _here.Database.RecycleBinEnabled = bin;
            foreach (var moved in new KeePassLib.Interfaces.IStructureItem[] { Find(_elsewhere, _empty), _elsewhere.Database.RootGroup.FindEntry(_entry.Uuid, true) })
            {
                Move(moved, _elsewhere.Database.RootGroup);
            }

            var vault = new KdbxVault(
                _here.Database,
                new DatabaseWriter(CurrentThread.Instance, database => database.MergeIn(_elsewhere.Database, PwMergeMethod.Synchronize, null), null, null, null),
                TestTags.Fixed,
                null);

            Assert.That(vault.DeleteEntry(Hex(_entry), VaultAskings.Free).Ok, Is.False);
            Assert.That(vault.DeleteGroup(Hex(_empty), VaultAskings.Free).Ok, Is.False);

            var root = _here.Database.RootGroup;
            Assert.That(root.GetEntries(true).Count(entry => entry.Uuid.Equals(_entry.Uuid)), Is.EqualTo(1));
            Assert.That(root.GetGroups(true).Count(group => group.Uuid.Equals(_empty.Uuid)), Is.EqualTo(1));
            Assert.That(root.FindEntry(_entry.Uuid, true).ParentGroup, Is.SameAs(root), "as the merge left it");
            Assert.That(root.FindGroup(_empty.Uuid, true).ParentGroup, Is.SameAs(root));
        }

        /// <summary>Moved and edited on a copy whose clock is ahead.</summary>
        private static void Move(KeePassLib.Interfaces.IStructureItem node, PwGroup into)
        {
            if (node is PwGroup group)
            {
                group.ParentGroup.Groups.Remove(group);
                into.AddGroup(group, true);
                group.LastModificationTime = group.LocationChanged = DateTime.UtcNow.AddHours(1);
                return;
            }

            var entry = (PwEntry)node;
            entry.ParentGroup.Entries.Remove(entry);
            into.AddEntry(entry, true);
            entry.LastModificationTime = entry.LocationChanged = DateTime.UtcNow.AddHours(1);
        }

        [TestCase(true, true, TestName = "a group's notes and rule changed elsewhere survive a subgroup binned here, synchronized here")]
        [TestCase(false, true, TestName = "a group's notes and rule changed elsewhere survive a subgroup binned here, synchronized elsewhere")]
        [TestCase(true, false, TestName = "a group's notes and rule changed elsewhere survive a subgroup deleted here, synchronized here")]
        [TestCase(false, false, TestName = "a group's notes and rule changed elsewhere survive a subgroup deleted here, synchronized elsewhere")]
        public void A_group_changed_on_another_copy_survives_a_subgroup_removed_here(bool intoHere, bool bin)
        {
            // The parent was stamped as modified by the removal of its child, which KeePass's own
            // delete never does, and a group keeps no history: the next synchronize took this
            // copy's parent whole, and what the operator had written on the other copy was gone,
            // with nothing to show it. The rule narrowed there is a version of the store, which a
            // merge brings beside the version it replaces, and the narrower answer stands.
            _here.Database.RecycleBinEnabled = bin;
            var there = Find(_elsewhere, _shared);
            there.Notes = Notes;
            there.LastModificationTime = _made.AddMinutes(5);
            DatabaseRules.Rule(_elsewhere.Database, there, ("agent", ""));

            Assert.That(_vault.DeleteGroup(Hex(_empty), VaultAskings.Free).Ok, Is.True);

            var merged = Synchronize(intoHere);

            Assert.That(Find(merged, _shared).Notes, Is.EqualTo(Notes));
            using (var reading = DatabaseAuthority.Store(merged).Read())
            {
                var row = StoredRules.Of(reading).At(DatabaseRules.Id(_shared.Uuid)).Row("agent");
                Assert.That(row.Answers, Is.True);
                Assert.That(row.Grants.SameAs(AclGrant.Nothing), Is.True, "the rule narrowed on the other copy");
            }
        }

        [TestCase(true, TestName = "an edit made elsewhere stays an entry's content after it is binned here, synchronized here")]
        [TestCase(false, TestName = "an edit made elsewhere stays an entry's content after it is binned here, synchronized elsewhere")]
        public void An_edit_made_on_another_copy_stays_what_the_entry_holds_after_it_is_binned_here(bool intoHere)
        {
            // Stamped as modified by its removal, the binned copy was the newer content, and the
            // other copy's edit, made before the removal, went into the entry's history.
            var there = Find(_elsewhere, _entry);
            there.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "edited on the other copy"));
            there.LastModificationTime = _made.AddMinutes(5);

            Assert.That(_vault.DeleteEntry(Hex(_entry), VaultAskings.Free).Ok, Is.True);

            var merged = Synchronize(intoHere);
            var entry = Find(merged, _entry);

            Assert.That(entry.Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo("edited on the other copy"));
            Assert.That(entry.ParentGroup.Uuid, Is.EqualTo(_here.Database.RecycleBinUuid),
                "and the entry is still in the bin, where its removal moved it");
        }

        [TestCase(true, TestName = "a recycle bin turned off elsewhere stays off after the first removal here, synchronized here")]
        [TestCase(false, TestName = "a recycle bin turned off elsewhere stays off after the first removal here, synchronized elsewhere")]
        public void A_recycle_bin_turned_off_on_another_copy_stays_off_after_the_first_removal_here(bool intoHere)
        {
            // Making the first bin stamped the moment the bin was last decided about, which
            // KeePass's own first delete leaves alone, and a merge reads that moment. So this
            // copy's first removal outranked the operator turning the bin off on the other copy,
            // which `DESIGN.md` §138 gives as the way to make a client's removals final.
            _elsewhere.Database.RecycleBinEnabled = false;
            _elsewhere.Database.RecycleBinChanged = _made.AddMinutes(5);

            Assert.That(_vault.DeleteEntry(Hex(_entry), VaultAskings.Free).Ok, Is.True);
            Assume.That(_here.Database.RecycleBinUuid, Is.Not.EqualTo(PwUuid.Zero), "the removal made this copy's first bin");

            Assert.That(Synchronize(intoHere).RecycleBinEnabled, Is.False);
        }

        [Test]
        public void A_change_taken_back_leaves_another_copy_s_version_a_merge_put_in_its_place()
        {
            // A trigger merges the other copy inside the save, and the save then fails. The other
            // copy's version is the later, by a clock ahead of this copy's. Taken back out of it,
            // the change left its fields under the earlier time, a mix neither copy ever held.
            var theirs = _elsewhere.Database.RootGroup.FindEntry(_entry.Uuid, true);
            theirs.CreateBackup(_elsewhere.Database);
            theirs.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "their title"));
            theirs.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "their name"));
            theirs.LastModificationTime = DateTime.UtcNow.AddMinutes(5);
            var group = _elsewhere.Database.RootGroup.FindGroup(_shared.Uuid, true);
            group.Notes = "their notes";
            group.Name = "Their name";
            group.LastModificationTime = DateTime.UtcNow.AddMinutes(5);
            var stuck = new KdbxVault(
                _here.Database,
                new DatabaseWriter(CurrentThread.Instance, database => Synchronize(true), null, null, null),
                TestTags.Fixed,
                null);

            var fields = new Dictionary<string, string> { { PwDefs.TitleField, "written by a client" } };
            Assert.That(stuck.UpdateEntry(Hex(_entry), fields, VaultAskings.Free).IsUnsaved, Is.True);
            Assert.That(_entry.Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo("their title"));
            Assert.That(_entry.Strings.ReadSafe(PwDefs.UserNameField), Is.EqualTo("their name"));
            Assert.That(_entry.LastModificationTime, Is.EqualTo(theirs.LastModificationTime), "and it is dated as theirs");

            group.LastModificationTime = DateTime.UtcNow.AddMinutes(10);
            Assert.That(stuck.UpdateGroup(_shared.Uuid.ToHexString(), "written by a client", null, VaultAskings.Free).IsUnsaved, Is.True);
            Assert.That(_shared.Name, Is.EqualTo("Their name"));
            Assert.That(_shared.LastModificationTime, Is.EqualTo(group.LastModificationTime));
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void The_bin_a_synchronize_does_not_keep_stays_out_of_reach_with_what_it_holds(bool intoHere, bool hereLater)
        {
            // Each copy removes an entry of its own, which makes and records a bin there, and
            // KeePass's merge keeps the bin whose setting changed last. The other bin is an
            // ordinary group to KeePass from then on.
            var bins = new List<PwGroup>();
            var removed = new List<string>();
            foreach (var copy in new[] { _here, _elsewhere })
            {
                var vault = Vault(copy);
                var made = vault.CreateEntry(
                    _shared.Uuid.ToHexString(), new Dictionary<string, string> { { PwDefs.TitleField, "an invented service" } }).Uuid;
                Assert.That(vault.DeleteEntry(made, VaultAskings.Free).Ok, Is.True);
                removed.Add(made);
                bins.Add(KdbxVault.Bin(copy.Database, copy.Database.RootGroup));
                copy.Database.RecycleBinChanged = _made.AddMinutes((copy == _here) == hereLater ? 6 : 5);
            }

            var merged = Synchronize(intoHere);

            var reached = Vault(intoHere ? _here : _elsewhere);
            Assert.That(merged.RecycleBinUuid, Is.EqualTo(bins[hereLater ? 0 : 1].Uuid));
            foreach (var bin in bins)
            {
                Assert.That(merged.RootGroup.FindGroup(bin.Uuid, true), Is.Not.Null, "the merge brought both");
                Assert.That(reached.Group(Hex(bin)), Is.Null);
            }

            foreach (var entry in removed)
            {
                Assert.That(reached.Entry(entry), Is.Null);
            }
        }

        [Test]
        public void A_change_whose_save_synchronizes_and_saves_again_is_answered_as_landed()
        {
            // An operator's trigger that synchronizes on every save runs inside the writer's own,
            // `DESIGN.md` §119.
            var elsewhere = new PwEntry(true, true);
            elsewhere.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "written on the other copy"));
            Find(_elsewhere, _shared).AddEntry(elsewhere, true);
            var saves = 0;
            var vault = new KdbxVault(
                _here.Database,
                new DatabaseWriter(
                    CurrentThread.Instance,
                    database =>
                    {
                        saves++;
                        database.Save(null);
                        Synchronize(true);
                        database.Save(null);
                    },
                    null,
                    null,
                    null),
                TestTags.Fixed,
                null);

            var fields = new Dictionary<string, string> { { PwDefs.TitleField, "written by a client" } };
            var written = vault.UpdateEntry(Hex(_entry), fields, VaultAskings.Free);

            Assert.That(written.Ok, Is.True, written.Reason);
            Assert.That(saves, Is.EqualTo(1));
            Assert.That(_entry.Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo("written by a client"));
            Assert.That(Find(_here, elsewhere), Is.Not.Null);
            Assert.That(_here.Database.Modified, Is.False);
        }

        private static KdbxVault Vault(TemporaryDatabase copy)
        {
            return new KdbxVault(
                copy.Database,
                new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, null),
                TestTags.Fixed,
                null);
        }

        private PwDatabase Synchronize(bool intoHere)
        {
            var target = intoHere ? _here.Database : _elsewhere.Database;
            target.MergeIn(intoHere ? _elsewhere.Database : _here.Database, PwMergeMethod.Synchronize, null);
            return target;
        }

        private static PwGroup Find(TemporaryDatabase database, PwGroup group)
        {
            return Find(database.Database, group);
        }

        private static PwGroup Find(PwDatabase database, PwGroup group)
        {
            return database.RootGroup.FindGroup(group.Uuid, true);
        }

        private static PwEntry Find(TemporaryDatabase database, PwEntry entry)
        {
            return Find(database.Database, entry);
        }

        private static PwEntry Find(PwDatabase database, PwEntry entry)
        {
            return database.RootGroup.FindEntry(entry.Uuid, true);
        }

        private static string Hex(PwGroup group)
        {
            return group.Uuid.ToHexString();
        }

        private static string Hex(PwEntry entry)
        {
            return entry.Uuid.ToHexString();
        }
    }
}
