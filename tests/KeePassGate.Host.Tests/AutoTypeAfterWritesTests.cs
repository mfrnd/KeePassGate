using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using KeePass.Util;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Collections;
using KeePassLib.Security;
using KeePassLib.Utility;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// Whether KeePass would still type an entry after a client wrote it, asked of KeePass's own
    /// global auto-type.
    /// </summary>
    /// <remarks>
    /// **The window is KeePass's to pick, by the title of the entry**, so a client that writes the
    /// title picks it. `DESIGN.md` §147 has why the entry's own switch answers that and what
    /// leaves the switch alone.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class AutoTypeAfterWritesTests
    {
        private const string Title = "an invented service";
        private const string Address = "https://service.invalid/";
        private static readonly DateTimeOffset Moment = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

        private TemporaryDatabase _database;
        private KdbxVault _vault;
        private PwEntry _entry;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _vault = Vault(database => database.Save(null));
            _entry = new PwEntry(true, true);
            Set(PwDefs.TitleField, Title);
            Set(PwDefs.UserNameField, "alice");
            Set(PwDefs.PasswordField, "not-a-real-password");
            Set(PwDefs.UrlField, Address);
            Set(PwDefs.NotesField, "invented");
            Set("Invented", "a value");
            _database.RootGroup.AddEntry(_entry, true);
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void KeePass_types_an_entry_into_a_window_that_holds_its_title_and_nothing_else_is_asked()
        {
            // The reason for the switch: with no window associated and nothing switched on, the
            // title alone is enough. A KeePass that stops picking entries this way takes the reason
            // away.
            Assume.That(_entry.AutoType.AssociationsCount, Is.Zero);

            Assert.That(Typed(Title + " - an invented browser"), Is.EqualTo(new[] { PwDefs.DefaultAutoTypeSequence }));
            Assert.That(Typed("another window"), Is.Empty);
        }

        [Test]
        public void KeePass_types_nothing_for_an_entry_whose_own_switch_is_off()
        {
            // The entry's own switch is enough, whatever the group is set to and whatever window
            // the operator associated with the entry.
            _database.RootGroup.EnableAutoType = true;
            _entry.AutoType.Add(new AutoTypeAssociation("*", string.Empty));
            Assume.That(Typed("any window"), Is.Not.Empty);

            _entry.AutoType.Enabled = false;

            Assert.That(Typed("any window"), Is.Empty);
            Assert.That(Typed(Title), Is.Empty);
        }

        [Test]
        public void A_new_entry_is_not_typed_until_the_operator_switches_it_on()
        {
            var made = _vault.CreateEntry(
                _vault.RootAlias, new Dictionary<string, string> { { PwDefs.TitleField, "a page of the client's" } });

            _entry = _database.RootGroup.FindEntry(new PwUuid(MemUtil.HexStringToByteArray(made.Uuid)), true);

            Assert.That(Typed("a page of the client's - an invented browser"), Is.Empty);

            _entry.AutoType.Enabled = true;
            Assert.That(Typed("a page of the client's - an invented browser"), Is.Not.Empty);
        }

        [Test]
        public void An_entry_a_client_renamed_is_not_typed_and_one_with_a_new_password_is()
        {
            const string Page = "a page of the client's";

            Assert.That(_vault.UpdateEntry(Uuid, Named(PwDefs.PasswordField, "a new one"), VaultAskings.Free).Ok, Is.True);
            Assert.That(Typed(Title + " - an invented browser"), Is.Not.Empty);

            Assert.That(_vault.UpdateEntry(Uuid, Named(PwDefs.TitleField, Page), VaultAskings.Free).Ok, Is.True);
            Assert.That(Typed(Page + " - an invented browser"), Is.Empty);
        }

        [Test]
        public void A_title_under_a_name_KeePass_reads_as_the_title_is_the_title()
        {
            // A file another program wrote can key the title this way: a soft hyphen weighs nothing
            // where KeePass looks a string of an entry up by its name.
            const string Alias = "Tit\u00ADle";
            _entry.Strings.Remove(PwDefs.TitleField);
            Set(Alias, Title);
            Assume.That(_entry.Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo(Title));

            Assert.That(_vault.UpdateField(Uuid, Alias, "a page of the client's", VaultAskings.Free).Ok, Is.True);

            Assert.That(_entry.AutoType.Enabled, Is.False);
        }

        [Test]
        public void The_sequence_and_windows_the_operator_set_beside_the_switch_stay()
        {
            _entry.AutoType.DefaultSequence = "{PASSWORD}";
            _entry.AutoType.Add(new AutoTypeAssociation("an invented window*", "{USERNAME}"));

            Assert.That(_vault.UpdateEntry(Uuid, Named(PwDefs.TitleField, "renamed"), VaultAskings.Free).Ok, Is.True);

            Assert.That(_entry.AutoType.DefaultSequence, Is.EqualTo("{PASSWORD}"));
            Assert.That(_entry.AutoType.Associations.Select(window => window.WindowName), Is.EqualTo(new[] { "an invented window*" }));
        }

        [TestCase(PwDefsNames.Title, "a page of the client's")]
        [TestCase(PwDefsNames.Url, "https://client.invalid/")]
        public void A_changed_title_or_address_switches_auto_type_off(string field, string value)
        {
            Assert.That(_vault.UpdateEntry(Uuid, Named(field, value), VaultAskings.Free).Ok, Is.True);
            Assert.That(_entry.AutoType.Enabled, Is.False, "through the route about the entry");

            _entry.AutoType.Enabled = true;
            Assert.That(_vault.UpdateField(Uuid, field, value + "another", VaultAskings.Free).Ok, Is.True);
            Assert.That(_entry.AutoType.Enabled, Is.False, "and through the route about the field");
        }

        [TestCase(PwDefsNames.Title)]
        [TestCase(PwDefsNames.Url)]
        public void A_title_or_an_address_an_entry_lacked_switches_it_off_as_well(string field)
        {
            // KeePass keeps all five in every entry it makes, and another program need not.
            _entry.Strings.Remove(field);

            Assert.That(_vault.CreateField(Uuid, field, "of the client's", false, VaultAskings.Free).Ok, Is.True);

            Assert.That(_entry.AutoType.Enabled, Is.False);
        }

        [Test]
        public void A_change_to_anything_KeePass_picks_no_window_by_leaves_the_switch_alone()
        {
            // A program that rotates a password is the ordinary case, and one that cost the operator
            // the switch each time would have it switched on again unread.
            var changes = new Dictionary<string, Func<VaultWrite>>
            {
                { "password", () => _vault.UpdateEntry(Uuid, Named(PwDefs.PasswordField, "a new one"), VaultAskings.Free) },
                { "password by its field", () => _vault.UpdateField(Uuid, PwDefs.PasswordField, "another", VaultAskings.Free) },
                { "user name", () => _vault.UpdateEntry(Uuid, Named(PwDefs.UserNameField, "bob"), VaultAskings.Free) },
                { "notes", () => _vault.UpdateEntry(Uuid, Named(PwDefs.NotesField, "others"), VaultAskings.Free) },
                { "expiry", () => _vault.UpdateEntry(Uuid, new Dictionary<string, string>(), VaultAskings.Free, VaultExpiry.At(Moment)) },
                { "custom field", () => _vault.UpdateField(Uuid, "Invented", "another", VaultAskings.Free) },
                { "new custom field", () => _vault.CreateField(Uuid, "Another", "a value", true, VaultAskings.Free) },
                { "custom field taken off", () => _vault.DeleteField(Uuid, "Another", VaultAskings.Free) },
                { "attachment", () => _vault.CreateAttachment(Uuid, "note.txt", new byte[] { 1 }, VaultAskings.Free) },
                { "changed attachment", () => _vault.UpdateAttachment(Uuid, "note.txt", new byte[] { 2 }, VaultAskings.Free) },
                { "attachment taken off", () => _vault.DeleteAttachment(Uuid, "note.txt", VaultAskings.Free) },
            };

            // Each change leaves the version before it behind, which shows that it changed something.
            // KeePass keeps ten of them unless told otherwise, fewer than this makes.
            _database.Database.HistoryMaxItems = -1;

            foreach (var change in changes)
            {
                var versions = _entry.History.UCount;

                Assert.That(change.Value().Ok, Is.True, change.Key);
                Assert.That(_entry.History.UCount, Is.EqualTo(versions + 1), change.Key + " changed the entry");
                Assert.That(_entry.AutoType.Enabled, Is.True, change.Key);
            }
        }

        [Test]
        public void A_title_sent_back_as_it_was_leaves_the_switch_alone()
        {
            // With a new password beside it, so that the entry is written: a program that sends all
            // it knows of an entry changes the window no more than a program sending the password.
            var fields = new Dictionary<string, string>
            {
                { PwDefs.TitleField, Title }, { PwDefs.UrlField, Address }, { PwDefs.PasswordField, "a new one" },
            };

            Assert.That(_vault.UpdateEntry(Uuid, fields, VaultAskings.Free).Ok, Is.True);

            Assert.That(_entry.Strings.ReadSafe(PwDefs.PasswordField), Is.EqualTo("a new one"));
            Assert.That(_entry.AutoType.Enabled, Is.True);
        }

        [Test]
        public void The_version_before_the_change_keeps_the_switch_as_it_was()
        {
            // So an operator who restores it from the history has the entry back whole.
            Assert.That(_vault.UpdateEntry(Uuid, Named(PwDefs.TitleField, "renamed"), VaultAskings.Free).Ok, Is.True);

            Assert.That(_entry.History.Single().AutoType.Enabled, Is.True);
            Assert.That(_entry.History.Single().Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo(Title));
        }

        [Test]
        public void A_change_that_never_reaches_the_file_puts_the_switch_back()
        {
            var stuck = Vault(database => { });
            _entry.Strings.Remove(PwDefs.UrlField);

            Assert.That(stuck.UpdateEntry(Uuid, Named(PwDefs.TitleField, "renamed"), VaultAskings.Free).IsUnsaved, Is.True);
            Assert.That(_entry.AutoType.Enabled, Is.True, "the route about the entry");

            Assert.That(stuck.UpdateField(Uuid, PwDefs.TitleField, "renamed", VaultAskings.Free).IsUnsaved, Is.True);
            Assert.That(_entry.AutoType.Enabled, Is.True, "the route about the field");

            Assert.That(stuck.CreateField(Uuid, PwDefs.UrlField, "https://client.invalid/", false, VaultAskings.Free).IsUnsaved, Is.True);
            Assert.That(_entry.AutoType.Enabled, Is.True, "a field the entry lacked");
        }

        [Test]
        public void The_switch_is_off_in_the_file()
        {
            Assert.That(_vault.UpdateEntry(Uuid, Named(PwDefs.TitleField, "renamed"), VaultAskings.Free).Ok, Is.True);
            var uuid = _entry.Uuid;

            _database.SaveCloseAndReopen();

            Assert.That(_database.RootGroup.FindEntry(uuid, true).AutoType.Enabled, Is.False);
        }

        private string Uuid
        {
            get { return _entry.Uuid.ToHexString(); }
        }

        private KdbxVault Vault(Action<PwDatabase> save)
        {
            return new KdbxVault(
                _database.Database, new DatabaseWriter(CurrentThread.Instance, save, null, null, null), TestTags.Fixed, null);
        }

        private void Set(string field, string value)
        {
            _entry.Strings.Set(field, new ProtectedString(field == PwDefs.PasswordField, value));
        }

        private static IReadOnlyDictionary<string, string> Named(string field, string value)
        {
            return new Dictionary<string, string> { { field, value } };
        }

        /// <summary>The sequences KeePass would type for the entry with this window in front.</summary>
        private string[] Typed(string window)
        {
            var ask = typeof(AutoType).GetMethod("GetSequencesForWindow", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(ask, Is.Not.Null, "KeePass picks the entry for a window some other way");

            return ((IEnumerable)ask.Invoke(null, new object[] { _entry, IntPtr.Zero, window, _database.Database, 0 }))
                .Cast<string>().ToArray();
        }

        /// <summary>KeePass's own names, as constants, which an attribute needs and KeePass keeps as fields.</summary>
        private static class PwDefsNames
        {
            public const string Title = "Title";
            public const string Url = "URL";
        }
    }
}
