using System.Linq;
using KeePassGate.Bridge;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The place of each entry, as a store's reading is handed it, `STORE.md` §636: the entries
    /// that carry a string of the store in the order of KeePass's tree, each with its title and the
    /// path of its group, by which the Store page names an entry passed over.
    /// </summary>
    [TestFixture]
    public sealed class StoreSourcePlacesTests
    {
        [Test]
        public void Each_entry_is_handed_over_in_the_order_of_KeePass_s_tree_with_its_title_and_the_path_of_its_group()
        {
            using (var database = TemporaryDatabase.New())
            {
                var root = database.RootGroup;
                var mail = Group(root, "Mail");
                var old = Group(mail, "Old");
                var bin = Group(root, "Recycle Bin");
                var inOld = Entry(old, "In old");
                var inMail = Entry(mail, "In mail");
                var inBin = Entry(bin, "In the bin");
                var atRoot = Entry(root, "At the root");
                var untitled = Entry(root, null);
                Entry(mail, "Ordinary", carries: false);

                var walk = StoreSource.Of(database.Database, root);

                Assert.That(
                    walk.Candidates.Select(candidate => candidate.Hex),
                    Is.EqualTo(new[] { atRoot, untitled, inMail, inOld, inBin }.Select(entry => Hex.Of(entry.Uuid.UuidBytes))),
                    "a group's own entries first, then each group below it in turn, as KeePass's tree lists them");
                Assert.That(
                    walk.Candidates.Select(candidate => candidate.Place() + "|" + candidate.Title()),
                    Is.EqualTo(new[] { "|At the root", "|", "Mail|In mail", "Mail / Old|In old", "Recycle Bin|In the bin" }),
                    "the root's own name in no path");
            }
        }

        [Test]
        public void The_path_is_of_the_group_the_entry_sits_in_when_it_is_asked_for()
        {
            using (var database = TemporaryDatabase.New())
            {
                var root = database.RootGroup;
                var group = Group(root, "Before");
                Entry(group, "Moved");

                var walk = StoreSource.Of(database.Database, root);
                group.Name = "After";

                Assert.That(walk.Candidates.Single().Place(), Is.EqualTo("After"), "worked out on request, never kept from the walk");
            }
        }

        [Test]
        public void The_size_is_what_the_next_item_of_the_entry_s_history_weighs_against_the_size_limit()
        {
            // `STORE.md` §622: `MaintainBackups` adds up `GetSize` over the history's items, and
            // `GetSize` of the entry counts its history as well.
            using (var database = TemporaryDatabase.New())
            {
                var entry = Entry(database.RootGroup, "Edited");
                for (var edit = 0; edit < 3; edit++)
                {
                    entry.CreateBackup(database.Database);
                    entry.Strings.Set("KPG.Data", new ProtectedString(true, new string('x', 100 * (edit + 1))));
                }

                var walk = StoreSource.Of(database.Database, database.RootGroup);
                var candidate = walk.Candidates.Single();
                var size = candidate.Size();
                Assert.That(entry.GetSize(), Is.GreaterThan((ulong)size), "the entry's own measure counts its history");
                Assert.That(
                    Enumerable.Range(1, 3).Select(item => candidate.Size(item)),
                    Is.EqualTo(Enumerable.Range(1, 3).Select(item => (long)entry.History.GetAt(entry.History.UCount - (uint)item).GetSize())),
                    "each item of the history by its place from the newest, as the reading walks the versions");
                Assert.That(candidate.Size(4), Is.EqualTo(0), "no fourth item");

                entry.CreateBackup(database.Database);
                Assert.That(size, Is.EqualTo((long)entry.History.GetAt(entry.History.UCount - 1).GetSize()), "the item that backup added");
            }
        }

        private static PwGroup Group(PwGroup parent, string name)
        {
            var group = new PwGroup(true, true, name, PwIcon.Folder);
            parent.AddGroup(group, true);
            return group;
        }

        private static PwEntry Entry(PwGroup parent, string title, bool carries = true)
        {
            var entry = new PwEntry(true, true);
            if (title != null)
            {
                entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, title));
            }

            if (carries)
            {
                entry.Strings.Set("KPG.Kind", new ProtectedString(false, "note"));
            }

            parent.AddEntry(entry, true);
            return entry;
        }
    }
}
