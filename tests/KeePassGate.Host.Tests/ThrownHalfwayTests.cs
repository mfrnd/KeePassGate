using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Collections;
using KeePassLib.Security;
using KeePassLib.Serialization;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A change through the API that throws once the database is changed, as KeePass's touched
    /// events let a handler of another plugin make it: the whole database is as it was.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    public sealed class ThrownHalfwayTests
    {
        private static readonly byte[] Content = { 1, 2, 3 };

        private static readonly Dictionary<string, Action<KdbxVault, string, string>> Changes =
            new Dictionary<string, Action<KdbxVault, string, string>>
            {
                { "updateGroup", (vault, entry, group) => vault.UpdateGroup(group, "Renamed", "noted", VaultAskings.Free) },
                { "deleteGroup", (vault, entry, group) => vault.DeleteGroup(group, VaultAskings.Free) },
                { "updateEntry", (vault, entry, group) => vault.UpdateEntry(entry, new Dictionary<string, string> { { PwDefs.PasswordField, "other" } }, VaultAskings.Free) },
                { "deleteEntry", (vault, entry, group) => vault.DeleteEntry(entry, VaultAskings.Free) },
                { "createField", (vault, entry, group) => vault.CreateField(entry, "new", "value", true, VaultAskings.Free) },
                { "updateField", (vault, entry, group) => vault.UpdateField(entry, "custom", "other", VaultAskings.Free) },
                { "deleteField", (vault, entry, group) => vault.DeleteField(entry, "custom", VaultAskings.Free) },
                { "createAttachment", (vault, entry, group) => vault.CreateAttachment(entry, "new.txt", Content, VaultAskings.Free) },
                { "updateAttachment", (vault, entry, group) => vault.UpdateAttachment(entry, "notes.txt", Content, VaultAskings.Free) },
                { "deleteAttachment", (vault, entry, group) => vault.DeleteAttachment(entry, "notes.txt", VaultAskings.Free) },
            };

        private static IEnumerable<string> Names
        {
            get { return Changes.Keys; }
        }

        [TestCaseSource(nameof(Names))]
        public void A_touched_handler_that_throws_leaves_the_database_as_it_was(string name)
        {
            using (var database = TemporaryDatabase.New())
            {
                database.Database.RecycleBinEnabled = true;
                var group = new PwGroup(true, true, "Empty", PwIcon.Folder);
                database.RootGroup.AddGroup(group, true);
                var entry = new PwEntry(true, true);
                entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "invented"));
                entry.Strings.Set("custom", new ProtectedString(false, "invented"));
                entry.Binaries.Set("notes.txt", new ProtectedBinary(true, new byte[] { 9 }));
                database.RootGroup.AddEntry(entry, true);
                database.Save();

                var saves = 0;
                var vault = new KdbxVault(
                    database.Database,
                    new DatabaseWriter(CurrentThread.Instance, saved => saves++, null, null, null),
                    TestTags.Fixed,
                    null);
                var before = Written(database.Database);

                EventHandler<ObjectTouchedEventArgs> defect =
                    (sender, args) => throw new NullReferenceException("a touched handler's defect");
                PwEntry.EntryTouched += defect;
                PwGroup.GroupTouched += defect;
                try
                {
                    Assert.Throws<NullReferenceException>(
                        () => Changes[name](vault, entry.Uuid.ToHexString(), group.Uuid.ToHexString()));
                }
                finally
                {
                    PwEntry.EntryTouched -= defect;
                    PwGroup.GroupTouched -= defect;
                }

                Assert.That(Written(database.Database), Is.EqualTo(before));
                Assert.That(database.Database.Modified, Is.False);
                Assert.That(saves, Is.Zero);
            }
        }

        /// <summary>The whole database as KeePass's own XML.</summary>
        private static string Written(PwDatabase database)
        {
            using (var stream = new MemoryStream())
            {
                new KdbxFile(database).Save(stream, null, KdbxFormat.PlainXml, null);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
    }
}
