using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>The icon of an entry against a real database, `DESIGN.md` §148.</summary>
    [TestFixture]
    public sealed class EntryIconInRealDatabaseTests
    {
        private const int Kdbx40 = 0x00040000;
        private const int Kdbx41 = 0x00040001;

        private static readonly byte[] Teal = Pictures.Png(Color.Teal);
        private static readonly byte[] Orange = Pictures.Png(Color.Orange);

        private static readonly IReadOnlyDictionary<string, string> Nothing = new Dictionary<string, string>();

        private TemporaryDatabase _database;
        private IVault _vault;
        private int _saves;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _saves = 0;
            _vault = Vault(database =>
            {
                _saves++;
                database.Save(null);
            });
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_built_in_icon_reaches_the_file_and_takes_a_custom_icon_off()
        {
            var uuid = Create(VaultIconAsked.Of("12"));
            Assert.That(Icon(uuid).Id, Is.EqualTo("12"));

            Assert.That(Update(uuid, VaultIconAsked.Pictured(Teal, null)).Ok, Is.True);
            Assert.That(Entry(uuid).IconId, Is.EqualTo((PwIcon)12), "kept beside the custom icon, as KeePass keeps it");
            Assert.That(Update(uuid, VaultIconAsked.Of("68")).Ok, Is.True);

            _database.SaveCloseAndReopen();

            Assert.That(Entry(uuid).IconId, Is.EqualTo((PwIcon)68));
            Assert.That(Entry(uuid).CustomIconUuid.IsZero, Is.True);
            Assert.That(_database.Database.CustomIcons, Has.Count.EqualTo(1), "the icon stays in the database");
        }

        [Test]
        public void An_entry_made_without_an_icon_has_the_built_in_icon_0()
        {
            var icon = Icon(Create(null));

            Assert.That(icon.Id, Is.EqualTo("0"));
            Assert.That(icon.Name, Is.Null);
            Assert.That(icon.Sha256(), Is.Null);
        }

        [Test]
        public void A_picture_reaches_the_file_byte_for_byte_and_is_read_back_by_its_digest()
        {
            _database.Database.UINeedsIconUpdate = false;
            var uuid = Create(VaultIconAsked.Pictured(Teal, null));
            Assert.That(_database.Database.UINeedsIconUpdate, Is.True, "KeePass draws the icon only once told of it");

            _database.SaveCloseAndReopen();

            Assert.That(_database.Database.CustomIcons.Single().ImageDataPng, Is.EqualTo(Teal));
            Assert.That(EntryIcon.Of(_database.Database, Entry(uuid)).Sha256(), Is.EqualTo(Digest(Teal)));
        }

        [Test]
        public void A_picture_is_used_again_only_where_its_name_is_equal_too()
        {
            Named(Orange, "an icon of the operator's");

            var first = Icon(Create(VaultIconAsked.Pictured(Teal, null)));
            var again = Icon(Create(VaultIconAsked.Pictured(Teal, null)));
            var other = Icon(Create(VaultIconAsked.Pictured(Orange, null)));
            var named = Icon(Create(VaultIconAsked.Pictured(Teal, "invented")));
            var namedAgain = Icon(Create(VaultIconAsked.Pictured(Teal, "invented")));
            var capital = Icon(Create(VaultIconAsked.Pictured(Teal, "Invented")));

            Assert.That(again.Id, Is.EqualTo(first.Id));
            Assert.That(other.Name, Is.Null, "the name another entry's icon has is not handed to this client");
            Assert.That(namedAgain.Id, Is.EqualTo(named.Id));
            Assert.That(new[] { first.Id, other.Id, named.Id, capital.Id }, Is.Unique);
            Assert.That(_database.Database.CustomIcons, Has.Count.EqualTo(5));
        }

        [Test]
        public void A_name_is_stored_only_where_the_file_is_KDBX_4_1_already()
        {
            var dropped = Create(VaultIconAsked.Pictured(Teal, "invented"), stored: false);
            Assert.That(Icon(dropped).Name, Is.Null);
            _database.Save();
            Assert.That(Format(), Is.EqualTo(Kdbx40), "a name takes no file to 4.1");

            Named(Orange, "an icon of the operator's");

            var kept = Create(VaultIconAsked.Pictured(Teal, "invented"), stored: true);
            Assert.That(Icon(kept).Name, Is.EqualTo("invented"));

            // The entry's icon has no name yet, so the same request now changes it.
            var update = Update(dropped, VaultIconAsked.Pictured(Teal, "invented"));
            Assert.That(update.IconNameStored, Is.True);
            Assert.That(Icon(dropped).Id, Is.EqualTo(Icon(kept).Id));

            _database.SaveCloseAndReopen();
            Assert.That(Format(), Is.EqualTo(Kdbx41));
            Assert.That(EntryIcon.Of(_database.Database, Entry(kept)).Name, Is.EqualTo("invented"));
        }

        [Test]
        public void The_format_asked_for_is_the_format_KeePass_writes()
        {
            // Every condition KeePass 2.62 has, each alone in a database of its own, held to the
            // version in the file it saves.
            var conditions = new Dictionary<string, Action<PwDatabase>>
            {
                { "nothing", database => { } },
                { "an icon without a name", database => database.CustomIcons.Add(new PwCustomIcon(new PwUuid(true), Teal)) },
                { "an icon with a name", database => database.CustomIcons.Add(new PwCustomIcon(new PwUuid(true), Teal) { Name = "invented" }) },
                {
                    "an icon with a time",
                    database => database.CustomIcons.Add(new PwCustomIcon(new PwUuid(true), Teal) { LastModificationTime = DateTime.UtcNow })
                },
                { "a tag on a group", database => database.RootGroup.Tags.Add("invented") },
                {
                    "an entry left out of the quality report",
                    database => database.RootGroup.AddEntry(new PwEntry(true, true) { QualityCheck = false }, true)
                },
                { "custom data", database => database.CustomData.Set("invented", "a value") },
            };

            var formats = new List<int>();
            foreach (var condition in conditions)
            {
                using (var database = TemporaryDatabase.New())
                {
                    condition.Value(database.Database);
                    var keeps = EntryIcon.KeepsNames(database.Database);
                    database.Save();
                    formats.Add(Format(database));

                    Assert.That(keeps, Is.EqualTo(Format(database) >= Kdbx41), condition.Key);
                }
            }

            Assert.That(formats.Distinct(), Is.EquivalentTo(new[] { Kdbx40, Kdbx41 }), "both answers were seen");
        }

        [Test]
        public void An_icon_of_the_database_is_chosen_by_its_identifier_or_its_name()
        {
            var icon = Named(Teal, "invented");

            Assert.That(Icon(Create(VaultIconAsked.Of(icon.Uuid.ToHexString()))).Name, Is.EqualTo("invented"));
            Assert.That(Icon(Create(VaultIconAsked.Of(icon.Uuid.ToHexString().ToLowerInvariant()))).Name, Is.EqualTo("invented"));
            Assert.That(Icon(Create(VaultIconAsked.Named("invented"))).Id, Is.EqualTo(icon.Uuid.ToHexString()));
            Assert.That(_database.Database.CustomIcons, Has.Count.EqualTo(1));
        }

        [Test]
        public void An_icon_that_is_not_there_and_a_name_several_have_are_refused_alike_and_nothing_is_written()
        {
            Named(Teal, "twice");
            Named(Orange, "twice");
            var uuid = Create(null);
            var saves = _saves;
            var entries = _database.RootGroup.Entries.UCount;

            foreach (var asked in new[]
            {
                VaultIconAsked.Named("twice"), VaultIconAsked.Named("absent"), VaultIconAsked.Named("Twice"),
                VaultIconAsked.Of(new PwUuid(true).ToHexString()), VaultIconAsked.Of(PwUuid.Zero.ToHexString()),
            })
            {
                var created = _vault.CreateEntry(_vault.RootAlias, Nothing, VaultAskings.Free, icon: asked);
                var updated = Update(uuid, asked);

                Assert.That(created.IsNoIcon && updated.IsNoIcon, Is.True, asked.Name ?? asked.Uuid);
                Assert.That(created.Reason, Is.EqualTo(updated.Reason));
            }

            Assert.That(_saves, Is.EqualTo(saves));
            Assert.That(_database.RootGroup.Entries.UCount, Is.EqualTo(entries));
        }

        [Test]
        public void The_icon_an_entry_has_already_is_written_only_for_a_caller_that_may_not_read_it()
        {
            var uuid = Create(VaultIconAsked.Pictured(Teal, null));
            var saves = _saves;

            Assert.That(Update(uuid, VaultIconAsked.Pictured(Teal, null)).Ok, Is.True);
            Assert.That(Update(uuid, VaultIconAsked.Of(Icon(uuid).Id)).Ok, Is.True);
            Assert.That(_saves, Is.EqualTo(saves), "a caller that may read the entry changed nothing");

            Assert.That(_vault.UpdateEntry(uuid, Nothing, VaultAskings.Blind, icon: VaultIconAsked.Of(Icon(uuid).Id)).Ok, Is.True);
            Assert.That(_saves, Is.EqualTo(saves + 1), "and a skip would have told any other that it guessed the icon");
        }

        [Test]
        public void A_favicon_is_made_a_picture_once_and_sent_again_it_changes_nothing()
        {
            var favicon = Pictures.IcoOfBitmap(System.Drawing.Color.Teal, 32);
            var uuid = Create(VaultIconAsked.Pictured(_vault.IconPicture(favicon), null));
            var saves = _saves;

            Assert.That(Update(uuid, VaultIconAsked.Pictured(_vault.IconPicture(favicon), null)).Ok, Is.True);

            Assert.That(_saves, Is.EqualTo(saves), "nothing changed, so there was nothing to save");
        }

        [Test]
        public void Of_two_equal_icons_the_entry_keeps_the_icon_it_has()
        {
            Named(Teal, string.Empty);
            var second = Named(Teal, string.Empty);
            var uuid = Create(VaultIconAsked.Of(second.Uuid.ToHexString()));
            var saves = _saves;

            Assert.That(Update(uuid, VaultIconAsked.Pictured(Teal, null)).Ok, Is.True);

            Assert.That(Entry(uuid).CustomIconUuid, Is.EqualTo(second.Uuid));
            Assert.That(_saves, Is.EqualTo(saves), "nothing changed, so there was nothing to save");
        }

        [Test]
        public void A_change_whose_save_never_lands_takes_the_icon_back_out()
        {
            var uuid = Create(VaultIconAsked.Of("12"));
            var before = _database.Database.CustomIcons.ToList();
            var stuck = Vault(database => { });

            Assert.That(
                stuck.CreateEntry(stuck.RootAlias, Nothing, VaultAskings.Free, icon: VaultIconAsked.Pictured(Teal, null)).IsUnsaved,
                Is.True);
            Assert.That(
                stuck.UpdateEntry(uuid, Nothing, VaultAskings.Free, icon: VaultIconAsked.Pictured(Teal, null)).IsUnsaved,
                Is.True);

            Assert.That(_database.Database.CustomIcons, Is.EqualTo(before));
            Assert.That(Icon(uuid).Id, Is.EqualTo("12"));
            Assert.That(Entry(uuid).CustomIconUuid.IsZero, Is.True);
        }

        [Test]
        public void The_history_keeps_the_icon_an_entry_had()
        {
            var uuid = Create(VaultIconAsked.Of("12"));
            Assert.That(Update(uuid, VaultIconAsked.Of("13")).Ok, Is.True);

            Assert.That(Entry(uuid).History.Single().IconId, Is.EqualTo((PwIcon)12));
        }

        [Test]
        public void A_custom_icon_the_database_no_longer_holds_reads_as_the_built_in_icon_beside_it()
        {
            var uuid = Create(VaultIconAsked.Of("12"));
            Entry(uuid).CustomIconUuid = new PwUuid(true);

            Assert.That(Icon(uuid).Id, Is.EqualTo("12"));

            // Written although it reads as the same icon, so that the entry stops naming the other.
            Assert.That(Update(uuid, VaultIconAsked.Of("12")).Ok, Is.True);
            Assert.That(Entry(uuid).CustomIconUuid.IsZero, Is.True);
        }

        [Test]
        public void The_last_built_in_icon_is_the_last_KeePass_has()
        {
            Assert.That(VaultIconAsked.LastBuiltIn, Is.EqualTo((int)PwIcon.Count - 1));
        }

        private PwCustomIcon Named(byte[] picture, string name)
        {
            var icon = new PwCustomIcon(new PwUuid(true), picture) { Name = name };
            _database.Database.CustomIcons.Add(icon);
            return icon;
        }

        private string Create(VaultIconAsked icon, bool? stored = null)
        {
            var write = _vault.CreateEntry(_vault.RootAlias, Nothing, VaultAskings.Free, icon: icon);
            Assert.That(write.Ok, Is.True, write.Reason);

            if (stored.HasValue)
            {
                Assert.That(write.IconNameStored, Is.EqualTo(stored));
            }

            return write.Uuid;
        }

        private VaultWrite Update(string uuid, VaultIconAsked icon)
        {
            return _vault.UpdateEntry(uuid, Nothing, VaultAskings.Free, icon: icon);
        }

        private VaultIcon Icon(string uuid)
        {
            return EntryIcon.Of(_database.Database, Entry(uuid));
        }

        private PwEntry Entry(string uuid)
        {
            return _database.RootGroup.FindEntry(new PwUuid(KeePassLib.Utility.MemUtil.HexStringToByteArray(uuid)), true);
        }

        private KdbxVault Vault(Action<PwDatabase> save)
        {
            return new KdbxVault(
                _database.Database, new DatabaseWriter(CurrentThread.Instance, save, null, null, null), TestTags.Fixed, null);
        }

        private int Format()
        {
            return Format(_database);
        }

        /// <summary>The version in the header of the file, behind its two signatures.</summary>
        private static int Format(TemporaryDatabase database)
        {
            return BitConverter.ToInt32(File.ReadAllBytes(database.Path), 8);
        }

        private static string Digest(byte[] bytes)
        {
            using (var sha256 = SHA256.Create())
            {
                return BitConverter.ToString(sha256.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }
    }
}
