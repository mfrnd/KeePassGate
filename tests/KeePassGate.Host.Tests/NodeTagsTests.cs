using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using KeePassLib;
using KeePassLib.Security;
using KeePassLib.Serialization;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The tag a group or an entry is answered with, against real KeePass objects changed the way
    /// KeePass itself changes them.
    /// </summary>
    /// <remarks>
    /// **The changes here are made the way KeePass makes them, not through the API**, because the
    /// tag is worth something only if it moves for the changes this plugin did not make: the
    /// operator's edit, a drag to another group, a merge, another plugin setting a value. Each of
    /// those cases is one that KeePass's own modification time was measured to miss, or one it
    /// moves for without anything a route serves having changed.
    ///
    /// Everything in here is invented.
    /// </remarks>
    [TestFixture]
    public sealed class NodeTagsTests
    {
        /// <summary>A moment on a whole second, so that a tag taken of it is the tag of that second.</summary>
        private static readonly DateTime Moment = new DateTime(2030, 6, 7, 8, 9, 10, DateTimeKind.Utc);

        private TemporaryDatabase _database;
        private IVault _vault;
        private PwGroup _group;
        private PwEntry _entry;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _vault = Vault(CurrentThread.Instance);

            _group = new PwGroup(true, true, "Fictitious", PwIcon.Folder);
            _database.RootGroup.AddGroup(_group, true);

            _entry = new PwEntry(true, true);
            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
            _entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "an invented name"));
            _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "not-a-real-password"));
            _entry.Binaries.Set("notes.txt", new ProtectedBinary(true, Encoding.UTF8.GetBytes("invented")));
            _group.AddEntry(_entry, true);
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_value_is_digested_from_its_stored_bytes_as_the_value_a_read_serves_is()
        {
            // A value KeePass protects in memory is digested from its bytes, a piece at a time
            // from where KeePass keeps them, so that no string is made of it. The bytes are the
            // store's, and a file another program wrote can hold bytes that are not UTF-8,
            // which a read serves with each bad sequence replaced. Either way the digest has
            // to be the digest of the string a read serves, or a tag would move with how a
            // value is held, wherever a piece of the bytes or a step of the decoder ends.
            const int Piece = NodeTags.Pieces.Characters;
            const int Step = StoredStrings.Step;
            const int Bytes = StoredBinaries.Piece;
            var values = new List<byte[]>
            {
                Array.Empty<byte>(),
                Encoding.UTF8.GetBytes("short"),
                Encoding.UTF8.GetBytes(new string('\u20AC', Piece + 5)),
                Encoding.UTF8.GetBytes("\U0001F511 a key"),
                new byte[] { 0xEF, 0xBB, 0xBF, 0x61 },
                new byte[] { 0x61, 0xFF, 0x62 },
                new byte[] { 0x61, 0xE2, 0x82 },
                new byte[] { 0xC0, 0x80 },
                new byte[] { 0xED, 0xA0, 0x80, 0x61 },
                new byte[] { 0xF4, 0x90, 0x80, 0x80 },
                Enumerable.Repeat((byte)0x61, Piece + 1).Concat(new byte[] { 0xFF }).ToArray(),
                Enumerable.Repeat((byte)0xFF, (2 * Piece) + 3).ToArray(),
                Encoding.UTF8.GetBytes(new string('\u20AC', Bytes + 1)),
                Encoding.UTF8.GetBytes("a" + string.Concat(Enumerable.Repeat("\U0001F511", Bytes / 2))),
                Enumerable.Repeat((byte)0x61, Step - 1).Concat(new byte[] { 0xE2, 0x82, 0x61, 0x62 }).ToArray(),
                Enumerable.Repeat((byte)0x61, Step - 2).Concat(new byte[] { 0xF0, 0x9F, 0x98, 0x41 }).ToArray(),
                Enumerable.Repeat((byte)0x61, Bytes - 1).Concat(new byte[] { 0xE2, 0x82, 0x61, 0x62 }).ToArray(),
                Enumerable.Repeat((byte)0x61, Bytes - 1).Concat(new byte[] { 0xF0, 0x9F }).ToArray(),
                Enumerable.Repeat((byte)0x61, Bytes + 3).Concat(new byte[] { 0xE2, 0x82 }).ToArray(),
            };

            using (var pieces = new NodeTags.Pieces())
            {
                foreach (var stored in values)
                {
                    var served = Encoding.UTF8.GetString(stored);

                    Assert.That(
                        NodeTags.Digested(stored, pieces),
                        Is.EqualTo(NodeTags.Digested(served, pieces)),
                        BitConverter.ToString(stored.Take(8).ToArray()));

                    // And from the bytes where KeePass keeps them, protected or in the open.
                    foreach (var guarded in new[] { true, false })
                    {
                        Assert.That(
                            NodeTags.Digested(new ProtectedBinary(guarded, stored), pieces),
                            Is.EqualTo(NodeTags.Digested(served, pieces)),
                            BitConverter.ToString(stored.Take(8).ToArray()));
                    }

                    // And as KeePass holds either: protected, as bytes, and in the open, as text.
                    Assert.That(
                        NodeTags.DigestOf(new ProtectedString(true, stored)),
                        Is.EqualTo(NodeTags.DigestOf(new ProtectedString(false, served))),
                        BitConverter.ToString(stored.Take(8).ToArray()));
                }
            }
        }

        [Test]
        public void A_long_value_is_digested_in_pieces_as_the_value_whole_is()
        {
            // A value held in the open and longer than a piece is encoded a piece at a time, so
            // that digesting megabytes allocates no second copy of them. The bytes digested
            // have to be the bytes of the value encoded whole, wherever a piece ends: inside a
            // character of several bytes, between the halves of a pair of surrogates, on a
            // surrogate with no other half, which the encoding replaces.
            const int Piece = NodeTags.Pieces.Characters;
            const string Pair = "\U0001F511";
            var values = new List<string>
            {
                string.Empty,
                "short",
                new string('a', Piece),
                new string('a', Piece + 1),
                new string('\u00E9', (2 * Piece) + 1),
                new string('\u20AC', (3 * Piece) + 7),
                new string('a', Piece - 1) + Pair + new string('b', Piece),
                new string('a', Piece - 2) + Pair + new string('b', Piece),
                new string('a', (2 * Piece) - 1) + Pair,
                new string('a', Piece - 1) + "\uD83D" + new string('b', Piece),
                new string('a', Piece) + "\uDD11" + new string('b', Piece),
                new string('a', Piece - 1) + "\uDD11\uD83D" + new string('b', Piece),
                new string('a', (2 * Piece) - 1) + "\uD83D",
                string.Concat(Enumerable.Repeat(Pair, Piece + 3)),
            };

            using (var pieces = new NodeTags.Pieces())
            {
                foreach (var value in values)
                {
                    byte[] whole;
                    using (var sha256 = SHA256.Create())
                    {
                        whole = sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
                    }

                    Assert.That(
                        NodeTags.Digested(value, pieces), Is.EqualTo(whole), "a value of " + value.Length + " characters");
                }
            }
        }

        [Test]
        public void A_string_s_digest_is_kept_against_its_object_and_handed_out_as_a_copy()
        {
            // The digest is taken once for as long as KeePass keeps the string, so what is
            // handed out has to be a copy: a tag overwrites the digest it was handed, and
            // overwriting the kept digest would leave every later tag over that value wrong.
            // A protected value's digest is taken with the value left as KeePass held it.
            foreach (var isProtected in new[] { true, false })
            {
                var value = new ProtectedString(isProtected, Encoding.UTF8.GetBytes("not-a-real-password"));

                byte[] expected;
                using (var sha256 = SHA256.Create())
                {
                    expected = sha256.ComputeHash(Encoding.UTF8.GetBytes("not-a-real-password"));
                }

                var first = NodeTags.DigestOf(value);
                Assert.That(first, Is.EqualTo(expected), "protected: " + isProtected);

                Array.Clear(first, 0, first.Length);
                var second = NodeTags.DigestOf(value);
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(second, Is.EqualTo(expected), "the kept digest was overwritten through a copy of it");

                Assert.That(KeePassMemory.KeepsText(value), Is.EqualTo(!isProtected));
            }

            // Another object holding the same value has the same digest, and another value
            // another.
            Assert.That(
                NodeTags.DigestOf(new ProtectedString(true, Encoding.UTF8.GetBytes("the same"))),
                Is.EqualTo(NodeTags.DigestOf(new ProtectedString(true, Encoding.UTF8.GetBytes("the same")))));
            Assert.That(
                NodeTags.DigestOf(new ProtectedString(true, Encoding.UTF8.GetBytes("the same"))),
                Is.Not.EqualTo(NodeTags.DigestOf(new ProtectedString(true, Encoding.UTF8.GetBytes("another")))));
        }

        [Test]
        public void One_entry_holding_the_same_gives_the_same_tag_however_often_it_is_asked()
        {
            var tag = EntryTag();

            Assert.That(tag, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(EntryTag(), Is.EqualTo(tag), "asked again");
            Assert.That(Vault(CurrentThread.Instance).EntryTag(Uuid(_entry)), Is.EqualTo(tag),
                "and read from another vault with the same key, as a restarted KeePass builds");
        }

        [Test]
        public void A_tag_is_keyed_by_the_host_certificate_it_was_derived_from()
        {
            var one = Encoding.UTF8.GetBytes("one stored host certificate");
            var other = Encoding.UTF8.GetBytes("another stored host certificate");

            Assert.That(NodeTags.KeyFrom(one), Is.EqualTo(NodeTags.KeyFrom(one)), "the same file gives the same key");
            Assert.That(NodeTags.KeyFrom(one), Is.Not.EqualTo(NodeTags.KeyFrom(other)));

            var keyed = new NodeTags(NodeTags.KeyFrom(one));
            var rekeyed = new NodeTags(NodeTags.KeyFrom(other));
            Assert.That(keyed.Of(_group), Is.Not.EqualTo(rekeyed.Of(_group)),
                "an authority recreated is a new host certificate, and every tag changes with it");

            Assert.Throws<ArgumentException>(() => NodeTags.KeyFrom(null));
            Assert.Throws<ArgumentException>(() => NodeTags.KeyFrom(Array.Empty<byte>()));
            Assert.Throws<ArgumentException>(() => new NodeTags(null));
        }

        [Test]
        public void Every_kind_of_change_a_route_could_serve_is_a_new_tag()
        {
            // In order, each on top of the one before, so that no two of them could pass by
            // landing back on a tag already seen.
            var icon = new PwCustomIcon(new PwUuid(true), Encoding.UTF8.GetBytes("an invented picture"));
            var changes = new List<KeyValuePair<string, Action>>
            {
                Change("a value", () => Title(false, "renamed")),
                Change("a new string", () => _entry.Strings.Set("Account", new ProtectedString(false, "invented"))),
                Change("a string taken off", () => _entry.Strings.Remove(PwDefs.PasswordField)),
                Change("a string's protection", () => Title(true, "renamed")),
                Change("the database protecting a name", () => _database.Database.MemoryProtection.ProtectUserName = true),
                Change("an attachment's bytes", () => Attach("notes.txt", "changed")),
                Change("an attachment's name", () => Rename(_entry, "notes.txt", "renamed.txt")),
                Change("an expiry put on", () =>
                {
                    _entry.Expires = true;
                    _entry.ExpiryTime = new DateTime(2031, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                }),
                Change("an expiry moved", () => _entry.ExpiryTime = new DateTime(2032, 1, 2, 3, 4, 5, DateTimeKind.Utc)),
                Change("a move to another group", () => Move(_entry, _database.RootGroup)),
                Change("a modification time", () => _entry.LastModificationTime = Moment),
                Change("a creation time", () => _entry.CreationTime = Moment),
                Change("a built-in icon", () => _entry.IconId = PwIcon.World),
                Change("a custom icon", () =>
                {
                    _database.Database.CustomIcons.Add(icon);
                    _entry.CustomIconUuid = icon.Uuid;
                }),
                Change("the icon renamed", () => icon.Name = "invented"),
            };

            var seen = new HashSet<string> { EntryTag() };

            foreach (var change in changes)
            {
                change.Value();

                Assert.That(seen.Add(EntryTag()), Is.True, change.Key + " left the tag where it was");
            }
        }

        [Test]
        public void A_withheld_value_is_not_in_the_view_and_never_moves_its_tag()
        {
            // A caller whose rule reads the entry and not its protected values. The tag of its
            // view covers what the view holds, so nothing about the password is in it: not the
            // value, and not how long the value is.
            var sight = new VaultSight(true, false, VaultAttachmentSight.Read);
            var view = Seen(sight);
            var password = view.Field(PwDefs.PasswordField);

            Assert.That(password.IsProtected, Is.True);
            Assert.That(password.IsWithheld, Is.True);
            Assert.That(password.Read(), Is.Null);
            Assert.That(view.Field(PwDefs.TitleField).Read(), Is.EqualTo("an invented service"));
            Assert.That(view.Protected, Does.Contain(PwDefs.PasswordField), "the view still names it as protected");

            var tag = view.Tag;
            var whole = EntryTag();
            Assert.That(tag, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(tag, Is.Not.EqualTo(whole), "a view holding less is tagged as what it holds");

            _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "another password, and a longer password"));
            Assert.That(Seen(sight).Tag, Is.EqualTo(tag));
            Assert.That(EntryTag(), Is.Not.EqualTo(whole), "while the whole entry's tag moved");

            _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, string.Empty));
            Assert.That(Seen(sight).Tag, Is.EqualTo(tag), "a value emptied is as far out of sight as a value set");

            Title(false, "renamed");
            Assert.That(Seen(sight).Tag, Is.Not.EqualTo(tag), "and a string in sight moves it as ever");
        }

        [Test]
        public void Attachments_out_of_sight_are_not_in_the_view_and_no_change_to_them_moves_its_tag()
        {
            var sight = new VaultSight(true, true, VaultAttachmentSight.None);
            var view = Seen(sight);

            Assert.That(view.Attachments, Is.Null);
            Assert.That(view.Attachment("notes.txt"), Is.Null);
            Assert.That(view.Field(PwDefs.PasswordField).Read(), Is.EqualTo("not-a-real-password"));

            var tag = view.Tag;
            var whole = EntryTag();
            Assert.That(tag, Is.Not.EqualTo(whole));

            var changes = new List<KeyValuePair<string, Action>>
            {
                Change("an attachment's bytes", () => Attach("notes.txt", "changed")),
                Change("an attachment's size", () => Attach("notes.txt", "changed, and longer")),
                Change("an attachment's name", () => Rename(_entry, "notes.txt", "renamed.txt")),
                Change("an attachment added", () => Attach("another.txt", "invented")),
                Change("every attachment taken off", () => _entry.Binaries.Clear()),
            };

            foreach (var change in changes)
            {
                change.Value();

                Assert.That(Seen(sight).Tag, Is.EqualTo(tag), change.Key + " moved the tag of a view that holds none");
                Assert.That(EntryTag(), Is.Not.EqualTo(whole), change.Key + " left the whole entry's tag where it was");
                whole = EntryTag();
            }

            // An entry holding no attachment shows a caller that may read attachments what it
            // shows a caller that may not, which is none, so the two views are one tag: nothing
            // about how far a rule reaches is in a tag.
            Assert.That(Seen(Sights.Whole).Attachments, Is.Empty);
            Assert.That(Seen(Sights.Whole).Tag, Is.EqualTo(tag),
                "a view holding no attachment is tagged by what it holds, whatever its sight reaches");
        }

        [Test]
        public void A_view_asked_for_with_no_sight_is_taken_with_the_least()
        {
            foreach (var view in new[]
            {
                _vault.View(Uuid(_entry), null),
                _vault.View(Uuid(_entry), found => null),
            })
            {
                Assert.That(view.Field(PwDefs.PasswordField).IsWithheld, Is.True);
                Assert.That(view.Field(PwDefs.PasswordField).Read(), Is.Null);
                Assert.That(view.Attachments, Is.Null);
                Assert.That(view.Field(PwDefs.UserNameField).IsWithheld, Is.True);
                Assert.That(view.Field(PwDefs.UserNameField).Read(), Is.Null,
                    "the least does not read, so a string nothing protects is out of its sight too");
                Assert.That(view.Protected, Does.Contain(PwDefs.PasswordField), "the view still names it as protected");
                Assert.That(view.Sight.Reads, Is.False);
                Assert.That(view.Tag, Is.Null, "and the least is handed no tag");
            }
        }

        [Test]
        public void Attachments_listed_and_not_read_are_in_the_view_by_name_and_size_and_in_its_tag_by_no_more()
        {
            // The three levels of the same entry, changed the way KeePass or another plugin
            // changes an attachment, with nothing touched: a tag moves with what its view holds
            // and with nothing else.
            var none = new VaultSight(true, true, VaultAttachmentSight.None);
            var listed = new VaultSight(true, true, VaultAttachmentSight.Listed);
            var read = Sights.Whole;

            var view = Seen(listed);
            var attachment = view.Attachment("notes.txt");
            Assert.That(view.Attachments, Has.Count.EqualTo(1));
            Assert.That(attachment.Name, Is.EqualTo("notes.txt"));
            Assert.That(attachment.Size, Is.EqualTo(8));
            Assert.That(attachment.IsWithheld, Is.True);
            Assert.That(attachment.Bytes(), Is.Empty, "nothing reads the bytes of an attachment that is only listed");
            Assert.That(attachment.Digest, Is.Null);
            Assert.That(Seen(read).Attachment("notes.txt").IsWithheld, Is.False);

            var tags = new[] { Seen(none).Tag, Seen(listed).Tag, Seen(read).Tag };
            Assert.That(tags, Is.Unique, "three views holding different things of the attachments");
            Assert.That(tags, Has.All.Match("^[0-9a-f]{32}$"));

            Attach("notes.txt", "INVENTED");
            Assert.That(Seen(none).Tag, Is.EqualTo(tags[0]), "bytes changed, to a view holding no attachment");
            Assert.That(Seen(listed).Tag, Is.EqualTo(tags[1]), "bytes changed at the same size, to a view listing them");
            Assert.That(Seen(read).Tag, Is.Not.EqualTo(tags[2]), "bytes changed, to a view reading them");
            tags[2] = Seen(read).Tag;

            var changes = new List<KeyValuePair<string, Action>>
            {
                Change("an attachment added", () => Attach("another.txt", "invented")),
                Change("an attachment renamed", () => Rename(_entry, "notes.txt", "renamed.txt")),
                Change("an attachment's size", () => Attach("renamed.txt", "invented, and longer")),
                Change("an attachment taken off", () => _entry.Binaries.Remove("another.txt")),
            };

            foreach (var change in changes)
            {
                change.Value();

                Assert.That(Seen(none).Tag, Is.EqualTo(tags[0]), change.Key + " moved the tag of a view holding none");
                Assert.That(Seen(listed).Tag, Is.Not.EqualTo(tags[1]), change.Key + " left the tag of a view listing them");
                Assert.That(Seen(read).Tag, Is.Not.EqualTo(tags[2]), change.Key + " left the tag of a view reading them");
                tags[1] = Seen(listed).Tag;
                tags[2] = Seen(read).Tag;
            }

            // With every attachment gone the three views hold the same, so they are one tag: a
            // rule widened over an entry where nothing new comes into sight moves no tag.
            _entry.Binaries.Clear();
            Assert.That(Seen(none).Tag, Is.EqualTo(tags[0]));
            Assert.That(Seen(listed).Tag, Is.EqualTo(tags[0]), "no attachment listed is no attachment in the view");
            Assert.That(Seen(read).Tag, Is.EqualTo(tags[0]), "and no attachment to read is the same");
        }

        [Test]
        public void An_attachment_larger_than_a_write_takes_is_tagged_apart_listed_and_read(
            [Values(true, false)] bool isProtected)
        {
            // Such an attachment was served by no route, so its bytes were in neither view and
            // the two were tagged alike. A read serves it at any size now, so its bytes are in
            // the view that reads attachments and in its tag, as a short attachment's are, and
            // in the view that lists them by name and size alone.
            var size = KeePassGate.Pipeline.VaultHandlers.MaxAttachmentBytes + 1;
            _entry.Binaries.Set("notes.txt", new ProtectedBinary(isProtected, Filled(size, 7)));

            var none = new VaultSight(true, true, VaultAttachmentSight.None);
            var listed = new VaultSight(true, true, VaultAttachmentSight.Listed);

            var tags = new[] { Seen(none).Tag, Seen(listed).Tag, EntryTag() };
            Assert.That(tags, Is.Unique, "three views holding different things of the attachment");

            _entry.Binaries.Set("notes.txt", new ProtectedBinary(isProtected, Filled(size, 8)));
            Assert.That(Seen(none).Tag, Is.EqualTo(tags[0]), "bytes changed, to a view holding no attachment");
            Assert.That(
                Seen(listed).Tag,
                Is.EqualTo(tags[1]),
                "bytes changed at the same size, to a view listing them");
            Assert.That(EntryTag(), Is.Not.EqualTo(tags[2]), "bytes changed, to a view reading them");
        }

        [Test]
        public void A_view_whose_sight_does_not_read_has_no_tag_and_nothing_read_reaches_into_it()
        {
            // The view decides who is handed a tag: a sight without `read` has none, and is built
            // reaching nothing `read` opens, whatever it was handed.
            var blind = new VaultSight(false, true, VaultAttachmentSight.Read);
            Assert.That(blind.Reads, Is.False);
            Assert.That(blind.Protected, Is.False);
            Assert.That(blind.Attachments, Is.EqualTo(VaultAttachmentSight.None));

            // `list` and `attachments` with no `read`: the listing of attachments and no tag.
            var lister = new VaultSight(false, false, VaultAttachmentSight.Listed);
            var view = Seen(lister);
            Assert.That(view.Attachments, Has.Count.EqualTo(1));
            Assert.That(view.Attachment("notes.txt").Bytes(), Is.Empty);
            Assert.That(view.Tag, Is.Null);

            // And no value of any string, protected or not: names and flags are what a
            // caller that only lists is served.
            foreach (var field in view.Fields)
            {
                Assert.That(field.IsWithheld, Is.True, field.Name);
                Assert.That(field.Read(), Is.Null, field.Name);
            }

            Assert.That(view.Fields, Has.Count.EqualTo(3));
            Assert.That(Seen(blind).Tag, Is.Null);

            // And the digest refuses it as well, were anything to ask it directly.
            var created = new DateTimeOffset(Moment);
            var byHand = new VaultEntryView(
                Described("A1", "B1", created, created, null),
                lister,
                Array.Empty<VaultViewField>(),
                Array.Empty<VaultViewAttachment>(),
                TestTags.Fixed.Of);
            Assert.That(TestTags.Fixed.Of(byHand), Is.Null);
            Assert.That(byHand.Tag, Is.Null);
        }

        [Test]
        public void The_sight_is_asked_once_of_the_entry_found_whatever_strings_the_entry_holds()
        {
            var asked = new List<VaultFound>();
            Func<VaultFound, VaultSight> sight = found =>
            {
                asked.Add(found);
                return Sights.Whole;
            };

            _vault.View(Uuid(_entry), sight);

            Assert.That(asked, Has.Count.EqualTo(1));
            Assert.That(asked[0].Entry.Uuid, Is.EqualTo(Uuid(_entry)));
            Assert.That(asked[0].Guarded, Is.False,
                "a view names no string, so the entry's protected strings do not mark it as guarded");

            _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(false, string.Empty));
            _database.Database.MemoryProtection.ProtectPassword = false;
            _vault.View(Uuid(_entry), sight);

            Assert.That(asked[1].Guarded, Is.False);
            Assert.That(asked[1].Entry.Uuid, Is.EqualTo(Uuid(_entry)));
            Assert.That(_vault.View(new PwUuid(true).ToHexString(), sight), Is.Null);
            Assert.That(asked, Has.Count.EqualTo(2), "no sight is requested for an entry that does not exist");
        }

        [Test]
        public void A_whole_view_s_tag_is_the_tag_of_a_view_that_withholds_nothing_there_is()
        {
            // The tag is of what the view holds, and never of the sight it was taken with: an
            // entry with no protected string and no reach to protected values withholds nothing,
            // so it is tagged as the whole entry is, and a rule widened over an entry where
            // nothing new comes into sight moves no tag.
            _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(false, "not-a-real-password"));
            _database.Database.MemoryProtection.ProtectPassword = false;

            Assert.That(Seen(new VaultSight(true, false, VaultAttachmentSight.Read)).Tag, Is.EqualTo(EntryTag()));
        }

        [Test]
        public void A_view_s_tag_moves_with_every_part_the_view_holds()
        {
            // Views made by hand, each differing from the first in one part, so that what is
            // pinned is the digest of a view and not what a vault happens to put into a view.
            var created = new DateTimeOffset(Moment);
            var bytes = Encoding.UTF8.GetBytes("invented");

            var views = new List<KeyValuePair<string, VaultEntryView>>
            {
                Viewed("the first", "A1", "B1", created, created, null, false, "a value", "notes.txt", bytes),
                Viewed("the identifier", "A2", "B1", created, created, null, false, "a value", "notes.txt", bytes),
                Viewed("the group", "A1", "B2", created, created, null, false, "a value", "notes.txt", bytes),
                Viewed("the creation time", "A1", "B1", created.AddSeconds(1), created, null, false, "a value", "notes.txt", bytes),
                Viewed("the modification time", "A1", "B1", created, created.AddSeconds(1), null, false, "a value", "notes.txt", bytes),
                Viewed("an expiry", "A1", "B1", created, created, created.AddDays(1), false, "a value", "notes.txt", bytes),
                Viewed("another expiry", "A1", "B1", created, created, created.AddDays(2), false, "a value", "notes.txt", bytes),
                Viewed("a string's protection", "A1", "B1", created, created, null, true, "a value", "notes.txt", bytes),
                Viewed("a string's value", "A1", "B1", created, created, null, false, "another value", "notes.txt", bytes),
                Viewed("an attachment's name", "A1", "B1", created, created, null, false, "a value", "other.txt", bytes),
                Viewed("an attachment's bytes", "A1", "B1", created, created, null, false, "a value", "notes.txt", Encoding.UTF8.GetBytes("changed!")),
                Viewed("an attachment's size", "A1", "B1", created, created, null, false, "a value", "notes.txt", Encoding.UTF8.GetBytes("longer than it was")),
                Viewed("a built-in icon", "A1", "B1", created, created, null, false, "a value", "notes.txt", bytes, VaultIcon.BuiltIn(1)),
                Viewed("a custom icon", "A1", "B1", created, created, null, false, "a value", "notes.txt", bytes, VaultIcon.Custom("C1", null, bytes)),
                Viewed("another custom icon", "A1", "B1", created, created, null, false, "a value", "notes.txt", bytes, VaultIcon.Custom("C2", null, bytes)),
                Viewed("an icon's name", "A1", "B1", created, created, null, false, "a value", "notes.txt", bytes, VaultIcon.Custom("C1", "invented", bytes)),
                Viewed("an icon's picture", "A1", "B1", created, created, null, false, "a value", "notes.txt", bytes, VaultIcon.Custom("C1", null, Encoding.UTF8.GetBytes("changed!"))),
            };

            var tags = TestTags.Fixed;
            var seen = new HashSet<string>();

            foreach (var view in views)
            {
                Assert.That(seen.Add(tags.Of(view.Value)), Is.True, view.Key + " left the tag where it was");
            }

            Assert.That(
                tags.Of(Viewed("a fraction of a second", "A1", "B1", created.AddMilliseconds(400), created, null, false, "a value", "notes.txt", bytes).Value),
                Is.EqualTo(tags.Of(views[0].Value)),
                "a moment enters as it is served, to the second");
            Assert.That(tags.Of((VaultEntryView)null), Is.Null);
        }

        [Test]
        public void A_withheld_value_enters_a_tag_as_the_same_mark_whatever_it_is()
        {
            // The digest itself, apart from any vault: two views that differ only in a value
            // neither holds are one tag, and a view holding the value is another.
            var created = new DateTimeOffset(Moment);
            var blind = new VaultSight(true, false, VaultAttachmentSight.Read);

            Func<VaultSight, string, VaultEntryView> viewed = (sight, value) => new VaultEntryView(
                Described("A1", "B1", created, created, null),
                sight,
                new[] { ViewFields.Of("Password", true, sight, () => value, false, Digesting(value)) },
                Array.Empty<VaultViewAttachment>(),
                null);

            var tags = TestTags.Fixed;

            Assert.That(tags.Of(viewed(blind, "one")), Is.EqualTo(tags.Of(viewed(blind, "another, and longer"))));
            Assert.That(tags.Of(viewed(blind, "withheld")), Is.Not.EqualTo(tags.Of(viewed(Sights.Whole, "withheld"))),
                "and a value that spells the mark is not the mark");
            Assert.That(tags.Of(viewed(Sights.Whole, "one")), Is.Not.EqualTo(tags.Of(viewed(Sights.Whole, "another"))));
        }

        [Test]
        public void A_tag_takes_a_value_by_the_digest_its_view_hands_it_and_reads_no_value()
        {
            // The tag itself, apart from any vault, so that what is pinned is which of a
            // field's answers a tag asks for. A view hands a tag the digest the store keeps for
            // a value, beside what reads the value as a string. A tag that asked for the string
            // read every value in its caller's sight for a request that served none of them,
            // however long they are, and made a string of every protected value among them,
            // which nothing can overwrite. Only a reader that counts shows which was asked.
            // The digest handed over is a copy, and the tag's to overwrite.
            const string Value = "not-a-real-password";
            var created = new DateTimeOffset(Moment);
            var reads = 0;
            var handed = new List<byte[]>();

            Func<string> read = () =>
            {
                reads++;
                return Value;
            };
            Func<byte[]> kept = () =>
            {
                using (var sha256 = SHA256.Create())
                {
                    var copy = sha256.ComputeHash(Encoding.UTF8.GetBytes(Value));
                    handed.Add(copy);
                    return copy;
                }
            };
            Func<Func<byte[]>, VaultEntryView> viewed = digest => new VaultEntryView(
                Described("A1", "B1", created, created, null),
                Sights.Whole,
                new[] { ViewFields.Of("Password", true, Sights.Whole, read, false, digest) },
                Array.Empty<VaultViewAttachment>(),
                null);

            var tags = TestTags.Fixed;
            var tag = tags.Of(viewed(kept));

            Assert.That(tag, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(reads, Is.Zero, "the tag read a value it was handed the digest of");
            Assert.That(handed, Is.Not.Empty, "the tag never requested the digest");
            Assert.That(handed.SelectMany(bytes => bytes), Has.All.EqualTo(0), "a digest the tag was handed was left as it was");

            // A string in sight that carries no digest is refused, and its value is not read in
            // the digest's place: read there, a protected value became a string for every tag
            // with the same tag coming out, and nothing would have shown it.
            Assert.Throws<InvalidOperationException>(() => tags.Of(viewed(null)));
            Assert.That(reads, Is.Zero, "a value was read where its digest was missing");
        }

        [Test]
        public void A_digest_is_taken_once_for_as_long_as_KeePass_keeps_the_string()
        {
            // The digests are kept for this: the first digest of a protected value copies the value
            // out to read it, and a digest of the same string after it reads nothing. Counted in
            // what each call allocates, since nothing else shows a value being read.
            const int Characters = 1000000;
            var value = new ProtectedString(true, Encoding.UTF8.GetBytes(new string('k', Characters)));

            var before = GC.GetAllocatedBytesForCurrentThread();
            var first = NodeTags.DigestOf(value);
            var taken = GC.GetAllocatedBytesForCurrentThread() - before;

            before = GC.GetAllocatedBytesForCurrentThread();
            var second = NodeTags.DigestOf(value);
            var kept = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(second, Is.EqualTo(first));
            Assert.That(taken, Is.GreaterThanOrEqualTo(Characters), "digesting a protected value copies it out");
            Assert.That(kept, Is.LessThan(16 * 1024), "a second digest of the same string read the value again");
        }

        [Test]
        public void An_attachment_s_digest_is_kept_as_the_attachment_is_and_handed_out_as_a_copy()
        {
            // A protected attachment can be as short and as guessable as a password, so its
            // digest is kept as a string's is: encrypted where KeePass keeps the attachment
            // encrypted, in the open where it does not. And handed out as a copy either way,
            // which the tag overwrites: handed the kept array itself, a tag overwriting it
            // would have left every later tag over that attachment wrong.
            foreach (var isProtected in new[] { true, false })
            {
                var attachment = new ProtectedBinary(isProtected, Encoding.UTF8.GetBytes("an invented attachment"));

                byte[] expected;
                using (var sha256 = SHA256.Create())
                {
                    expected = sha256.ComputeHash(Encoding.UTF8.GetBytes("an invented attachment"));
                }

                var first = NodeTags.DigestOf(attachment);
                Assert.That(first, Is.EqualTo(expected), "protected: " + isProtected);

                Array.Clear(first, 0, first.Length);
                Assert.That(NodeTags.DigestOf(attachment), Is.EqualTo(expected), "the kept digest was overwritten through a copy of it");

                var kept = Kept(attachment);
                var guarded = (ProtectedBinary)kept.GetType()
                    .GetField("_protected", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(kept);
                Assert.That(guarded != null, Is.EqualTo(isProtected), "protected: " + isProtected);
            }
        }

        [Test]
        public void The_digest_of_a_string_KeePass_holds_encrypted_is_kept_encrypted()
        {
            // A digest of a short secret is a way to guess the secret for whoever reads memory
            // that left the process, so the digest of a value KeePass keeps encrypted is kept
            // as the value is, inside KeePass's own protected container, and the digest of a
            // value KeePass keeps in the open is kept in the open beside it. By the string's
            // own flag, which is how KeePass holds the value. Read off the object the digest is
            // kept in, by the names it has here.
            foreach (var isProtected in new[] { true, false })
            {
                var value = new ProtectedString(isProtected, Encoding.UTF8.GetBytes("not-a-real-password"));
                var digest = NodeTags.DigestOf(value);

                var kept = Kept(value);
                var guarded = kept.GetType().GetField("_protected", BindingFlags.NonPublic | BindingFlags.Instance);
                var open = kept.GetType().GetField("_open", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.That(guarded, Is.Not.Null, "a kept digest no longer names what it keeps encrypted _protected");
                Assert.That(open, Is.Not.Null, "a kept digest no longer names what it keeps in the open _open");

                var container = guarded.GetValue(kept) as ProtectedBinary;
                if (container == null)
                {
                    Assert.That(isProtected, Is.False, "the digest of a protected value is kept nowhere encrypted");
                    Assert.That(open.GetValue(kept), Is.EqualTo(digest));
                    continue;
                }

                Assert.That(isProtected, Is.True, "the digest of a value held in the open is kept encrypted");
                Assert.That(open.GetValue(kept), Is.Null, "a digest kept encrypted is kept in the open beside it");
                Assert.That(container.IsProtected, Is.True);
                Assert.That(container.ReadData(), Is.EqualTo(digest));
            }
        }

        [Test]
        public void A_change_to_anything_no_route_serves_leaves_the_tag_where_it_was()
        {
            // The rules, the history, the access time and the usage count are not in what a route
            // answers, and a moment is served to the second, so a change to any of those is no
            // reason to refuse a write made against the content.
            _entry.LastModificationTime = Moment;
            var tag = EntryTag();

            DatabaseRules.Rule(_database.Database, _entry, ("reader", "R"));
            _entry.CreateBackup(_database.Database);
            _entry.LastAccessTime = Moment.AddDays(1);
            _entry.UsageCount += 5;
            _entry.LastModificationTime = Moment.AddMilliseconds(600);

            Assert.That(EntryTag(), Is.EqualTo(tag));
        }

        [Test]
        public void Putting_back_what_was_there_gives_back_the_tag_that_was_there()
        {
            var tag = EntryTag();

            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "renamed"));
            Assert.That(EntryTag(), Is.Not.EqualTo(tag));

            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
            Assert.That(EntryTag(), Is.EqualTo(tag));

            // An expiry taken off keeps its moment, as KeePass's own dialog leaves it, and a moment
            // that is not in force is not something a route serves.
            _entry.Expires = true;
            _entry.ExpiryTime = new DateTime(2031, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            Assert.That(EntryTag(), Is.Not.EqualTo(tag));

            _entry.Expires = false;
            Assert.That(EntryTag(), Is.EqualTo(tag));
        }

        [Test]
        public void An_attachment_of_any_size_enters_by_every_byte_it_holds(
            [Values(true, false)] bool isProtected,
            [Values(
                KeePassGate.Pipeline.VaultHandlers.MaxAttachmentBytes,
                KeePassGate.Pipeline.VaultHandlers.MaxAttachmentBytes + 1,
                (2 * 1024 * 1024) + 5)] int size)
        {
            // An attachment larger than a write takes entered a tag by its name and size
            // alone, since no route read its bytes. A read serves it at any size now, so a tag
            // covers its bytes whatever its size, held in the open or protected: the tag moves
            // with a byte changed in its first piece, in its last and between them, and with
            // its size.
            var bytes = Filled(size, 1);
            _entry.Binaries.Set("large.bin", new ProtectedBinary(isProtected, bytes));
            var seen = new HashSet<string> { EntryTag() };

            foreach (var at in new[] { 0, size / 2, size - 1 })
            {
                var changed = (byte[])bytes.Clone();
                changed[at] ^= 0x01;
                _entry.Binaries.Set("large.bin", new ProtectedBinary(isProtected, changed));

                Assert.That(seen.Add(EntryTag()), Is.True, "a byte changed at " + at + " left the tag where it was");
            }

            _entry.Binaries.Set("large.bin", new ProtectedBinary(isProtected, Filled(size + 1, 1)));
            Assert.That(seen.Add(EntryTag()), Is.True, "a byte more left the tag where it was");

            _entry.Binaries.Set("large.bin", new ProtectedBinary(isProtected, bytes));
            Assert.That(seen.Add(EntryTag()), Is.False, "and the bytes it held give the tag it had");
        }

        [Test]
        public void A_value_that_is_not_UTF_8_is_tagged_as_it_is_served()
        {
            // Bytes another program could have written, and which a read serves with the bad
            // sequence replaced. KeePass replaces it the same way the first time anything reads
            // the value as text, `ProtectedString.ReadString`, which KeePass's own code and any
            // other plugin are free to do, and from then on its object holds the text and hands
            // out the encoding of that: other bytes than the file held. A tag of whatever bytes
            // the object hands out moved at that moment, so a client's tag was refused for
            // nothing anybody wrote. The gate's own read copies the bytes and leaves KeePass's
            // object as it was, so KeePass is made to decode the value here, and the tag is
            // held to the value served on both sides of that.
            var stored = new byte[] { 0x41, 0xFF, 0x42 };
            var served = Encoding.UTF8.GetString(stored);
            _entry.Strings.Set("Invented", new ProtectedString(true, stored));
            var tag = EntryTag();

            Assert.That(_vault.Field(Uuid(_entry), "Invented"), Is.EqualTo(served), "read as a route reads it");

            var held = _entry.Strings.Get("Invented");
            Assert.That(KeePassMemory.KeepsText(held), Is.False, "a tag and a read by the gate left KeePass the bytes");

            Assert.That(held.ReadString(), Is.EqualTo(served), "decoded by KeePass, as anything reading it as text has it decoded");
            Assert.That(KeePassMemory.KeepsText(held), Is.True, "and KeePass now holds the text in place of the bytes");
            Assert.That(held.ReadUtf8(), Is.Not.EqualTo(stored), "so the bytes it hands out are no longer the bytes stored");
            Assert.That(EntryTag(), Is.EqualTo(tag), "the tag is of the value served, whichever of the two KeePass holds");

            // That tag came of the digest kept from the bytes, before KeePass swapped them for
            // the text inside the same object. It is still the digest of what a read serves.
            using (var pieces = new NodeTags.Pieces())
            {
                Assert.That(
                    NodeTags.DigestOf(held),
                    Is.EqualTo(NodeTags.Digested(StoredStrings.Read(held), pieces)),
                    "the digest kept across KeePass decoding the value in place");
            }

            // And the value made from that text to begin with, as a value typed into KeePass
            // is. Setting a string moves none of the entry's times, which a tag covers.
            _entry.Strings.Set("Invented", new ProtectedString(true, served));
            Assert.That(EntryTag(), Is.EqualTo(tag));
        }

        [Test]
        public void An_entry_s_tag_does_not_depend_on_the_culture_its_names_were_sorted_under()
        {
            // KeePass's dictionaries order their names by the culture they were compared under,
            // which is the culture the file was loaded in. The two sort these apart.
            // cspell:ignore Ärende
            var tags = new List<string>();
            var uuid = new PwUuid(true);

            foreach (var culture in new[] { "de-DE", "sv-SE" })
            {
                var entry = new PwEntry(false, false) { Uuid = uuid, CreationTime = Moment, LastModificationTime = Moment };
                var was = Thread.CurrentThread.CurrentCulture;
                try
                {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                    foreach (var name in new[] { "Zone", "Ärende", "Bank" })
                    {
                        entry.Strings.Set(name, new ProtectedString(false, "invented"));
                        entry.Binaries.Set(name + ".txt", new ProtectedBinary(false, Encoding.UTF8.GetBytes("invented")));
                    }
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = was;
                }

                // Tagged through the vault, which is the only way to a tag: of the entry's view. In
                // the same group both times, and taken out again, so the two differ in nothing but
                // the order their names were sorted in.
                _group.AddEntry(entry, true);
                try
                {
                    tags.Add(_vault.EntryTag(uuid.ToHexString()));
                }
                finally
                {
                    _group.Entries.Remove(entry);
                }
            }

            Assert.That(tags[1], Is.EqualTo(tags[0]));
        }

        [Test]
        public void Two_entries_holding_the_same_never_share_a_tag()
        {
            var twin = _entry.CloneDeep();
            twin.SetUuid(new PwUuid(true), false);
            _group.AddEntry(twin, true);

            Assert.That(_vault.EntryTag(Uuid(twin)), Is.Not.EqualTo(EntryTag()));
        }

        [Test]
        public void Two_groups_holding_the_same_never_share_a_tag()
        {
            var twin = _group.CloneDeep();
            twin.Uuid = new PwUuid(true);
            _group.ParentGroup.AddGroup(twin, true);

            Assert.That(_vault.GroupTag(Uuid(twin)), Is.Not.EqualTo(GroupTag()));
        }

        [Test]
        public void A_database_saved_and_opened_again_keeps_every_tag()
        {
            // The case a tag holding the time to a fraction cannot survive: the file keeps whole
            // seconds, so every moment read back is a different moment, and such a tag would
            // refuse every write made against what was read before the database was opened again.
            _entry.LastModificationTime = Moment.AddMilliseconds(250);
            var entry = EntryTag();
            var group = GroupTag();

            _database.LockAndUnlock();

            Assert.That(_vault.EntryTag(Uuid(_entry)), Is.EqualTo(entry));
            Assert.That(_vault.GroupTag(Uuid(_group)), Is.EqualTo(group));

            _database.SaveCloseAndReopen();
            var reopened = Vault(CurrentThread.Instance);

            Assert.That(reopened.EntryTag(Uuid(_entry)), Is.EqualTo(entry), "and a database closed and opened again");
            Assert.That(reopened.GroupTag(Uuid(_group)), Is.EqualTo(group));
        }

        [Test]
        public void A_merge_that_takes_other_strings_at_the_same_moment_is_a_new_tag()
        {
            // Measured against KeePass 2.61.1: a synchronize between two copies whose entry carries
            // the same modification time takes the other copy's strings and leaves the time where
            // it was, so a tag made of the time would have stood over content it no longer
            // described.
            var source = Copied(_database.Database);
            var theirs = source.RootGroup.FindEntry(_entry.Uuid, true);
            theirs.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "changed elsewhere"));
            theirs.LastModificationTime = _entry.LastModificationTime;

            var tag = EntryTag();
            var moment = _entry.LastModificationTime;

            _database.Database.MergeIn(source, PwMergeMethod.Synchronize, null);

            var merged = _database.RootGroup.FindEntry(_entry.Uuid, true);
            Assert.That(merged.Strings.ReadSafe(PwDefs.TitleField), Is.EqualTo("changed elsewhere"));
            Assert.That(merged.LastModificationTime, Is.EqualTo(moment), "KeePass left the time as it was");
            Assert.That(EntryTag(), Is.Not.EqualTo(tag), "and the tag moved anyway");
        }

        [Test]
        public void A_synchronize_needs_nothing_told_about_the_digests_a_tag_keeps()
        {
            // A tag is made of digests kept against the objects an entry's values are held in,
            // and nothing tells this plugin that a synchronize ran. Nothing has to: KeePass
            // replaces the object of a value a merge changes, which has no digest kept, and a
            // value a merge leaves as it was is the value its digest was taken of, whichever
            // object now holds it.
            _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, Encoding.UTF8.GetBytes("not-a-real-password")));
            var tag = EntryTag();

            _database.Database.MergeIn(Copied(_database.Database), PwMergeMethod.Synchronize, null);
            Assert.That(EntryTag(), Is.EqualTo(tag), "a synchronize that brought nothing");

            var source = Copied(_database.Database);
            var theirs = source.RootGroup.FindEntry(_entry.Uuid, true);
            theirs.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, Encoding.UTF8.GetBytes("changed elsewhere")));

            // At the moment the entry already carries, which KeePass takes the other copy's
            // strings at and leaves where it was: nothing but the password's digest is left to
            // move the tag, so a digest kept past the merge would leave the tag standing.
            theirs.LastModificationTime = _entry.LastModificationTime;
            var moment = _entry.LastModificationTime;

            _database.Database.MergeIn(source, PwMergeMethod.Synchronize, null);

            var merged = _database.RootGroup.FindEntry(_entry.Uuid, true);
            Assert.That(
                Encoding.UTF8.GetString(merged.Strings.Get(PwDefs.PasswordField).ReadUtf8()),
                Is.EqualTo("changed elsewhere"));
            Assert.That(merged.LastModificationTime, Is.EqualTo(moment), "KeePass left the time as it was");
            Assert.That(EntryTag(), Is.Not.EqualTo(tag), "a synchronize that brought a password");
        }

        [Test]
        public void A_group_s_tag_is_its_own_name_notes_times_and_place()
        {
            var tag = GroupTag();
            var seen = new HashSet<string> { tag };

            _group.AddEntry(new PwEntry(true, true), true);
            Assert.That(GroupTag(), Is.EqualTo(tag),
                "the contents of a group do not change its tag");

            var changes = new List<KeyValuePair<string, Action>>
            {
                Change("a name", () => _group.Name = "Renamed"),
                Change("notes", () => _group.Notes = "invented notes"),
                Change("a move", () => MoveGroup(_group)),
                Change("a modification time", () => _group.LastModificationTime = Moment),
                Change("a creation time", () => _group.CreationTime = Moment.AddDays(-1)),
            };

            foreach (var change in changes)
            {
                change.Value();

                Assert.That(seen.Add(GroupTag()), Is.True, change.Key + " left the tag where it was");
            }
        }

        [Test]
        public void An_attachment_is_read_for_the_first_tag_and_not_for_the_tags_after_it()
        {
            // Counted in what each tag allocates, as the digest of a string is above. An
            // attachment is read a piece at a time out of KeePass's own buffer, which no hook of
            // KeePass's sees, and a protected attachment is read through a copy of each piece,
            // so the first tag over a protected attachment allocates about the attachment's
            // size and a tag after it, handed the digest kept against the object, does not. An
            // attachment held in the open is read with nothing copied, so what shows there is
            // the digest kept: the same object for every tag.
            const int Size = 4 * 1024 * 1024;
            _entry.Binaries.Remove("notes.txt");
            var counted = new ProtectedBinary(true, Filled(Size, 0x69));
            var open = new ProtectedBinary(false, Filled(Size, 0x6A));
            _entry.Binaries.Set("counted.bin", counted);
            _entry.Binaries.Set("open.bin", open);

            var before = GC.GetAllocatedBytesForCurrentThread();
            var first = EntryTag();
            var taken = GC.GetAllocatedBytesForCurrentThread() - before;

            var kept = new[] { Kept(counted), Kept(open) };

            before = GC.GetAllocatedBytesForCurrentThread();
            Assert.That(EntryTag(), Is.EqualTo(first));
            Assert.That(EntryTag(), Is.EqualTo(first));
            var after = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(
                taken,
                Is.GreaterThanOrEqualTo(Size),
                "the first tag reads the protected attachment to hash it");
            Assert.That(taken, Is.LessThan(2 * Size), "and copies neither attachment whole beside the pieces");
            Assert.That(after, Is.LessThan(Size / 8), "the tags after it read an attachment again");
            Assert.That(Kept(counted), Is.SameAs(kept[0]), "the digest of the protected attachment was taken again");
            Assert.That(Kept(open), Is.SameAs(kept[1]), "the digest of the open attachment was taken again");
        }

        [Test]
        public void A_view_is_built_with_no_attachment_read_and_reads_a_value_when_asked_for_it()
        {
            // Shown through KeePass's own hook: made while another plugin's cipher stands,
            // `ProtectedBinary.ExtCrypt`, KeePass keeps a protected attachment through that
            // cipher, and the gate reads such an attachment through KeePass's own read, which
            // decrypts through the hook. So the hook counts every read of the attachment, and
            // whatever goes through here with nothing counted read nothing of it. KeePass
            // decrypts a protected attachment through the hook and, measured here, not a
            // protected string made from a string, which KeePass keeps as it was given. The
            // strings are held to the rest by what the view carries. A protected string KeePass
            // holds as bytes is the test after this. A view carries neither the title nor the
            // URL beside its fields, which is what a description of the entry would have read
            // to build it.
            var decrypted = 0;
            var was = ProtectedBinary.ExtCrypt;
            ProtectedBinary.ExtCrypt = (data, flags, id) =>
            {
                if (flags == PbCryptFlags.Decrypt)
                {
                    Interlocked.Increment(ref decrypted);
                }
            };

            try
            {
                _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(true, "a protected title"));
                _entry.Strings.Set(PwDefs.UrlField, new ProtectedString(true, "https://invented.example/"));
                _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "not-a-real-password"));
                Attach("notes.txt", "invented");
                Assume.That(KeePassMemory.KeptAs(_entry.Binaries.Get("notes.txt")), Is.EqualTo("ExtCrypt"));
                Volatile.Write(ref decrypted, 0);

                var sights = new[]
                {
                    Sights.Whole,
                    new VaultSight(true, false, VaultAttachmentSight.Listed),
                    VaultSight.Least,
                };

                foreach (var view in sights.Select(Seen))
                {
                    Assert.That(view.Entry.Title, Is.Null, "a title is in a view as a field or not at all");
                    Assert.That(view.Entry.Url, Is.Null);
                    Assert.That(
                        view.Field(PwDefs.PasswordField).IsWithheld,
                        Is.EqualTo(!view.Sight.Protected),
                        "a value is in a view whose sight reaches it, and in no other");
                    Assert.That(view.Protected, Does.Contain(PwDefs.TitleField).And.Contain(PwDefs.PasswordField));

                    if (view.Attachments != null)
                    {
                        Assert.That(view.Attachments[0].Size, Is.EqualTo(8), "an attachment is measured too");
                    }
                }

                Assert.That(Volatile.Read(ref decrypted), Is.Zero, "building a view decrypted an attachment");

                var whole = Seen(Sights.Whole);
                Assert.That(whole.Field(PwDefs.PasswordField).Read(), Is.EqualTo("not-a-real-password"));
                Assert.That(Volatile.Read(ref decrypted), Is.Zero, "reading a string read the attachment");

                // A view that holds no bytes of the attachment reads none of them for its tag,
                // whether it lists the attachment or is shown nothing of it.
                var listed = Seen(new VaultSight(true, false, VaultAttachmentSight.Listed));
                var narrow = Seen(new VaultSight(true, false, VaultAttachmentSight.None));
                Assert.That(narrow.Field(PwDefs.TitleField).Read(), Is.Null);
                Assert.That(listed.Tag, Is.Not.Null.And.Not.EqualTo(narrow.Tag));
                Assert.That(listed.Attachment("notes.txt").Bytes(), Is.Empty);

                // The bytes are read when they are asked for, by every asking, since a view
                // keeps nothing it read.
                var asked = whole.Attachment("notes.txt");
                Assert.That(asked.Bytes(), Is.EqualTo(Encoding.UTF8.GetBytes("invented")));
                Assert.That(Volatile.Read(ref decrypted), Is.EqualTo(1), "the attachment is read when its bytes are requested");
                Assert.That(asked.Bytes(), Is.EqualTo(Encoding.UTF8.GetBytes("invented")));
                Assert.That(Volatile.Read(ref decrypted), Is.EqualTo(2), "a view kept what it read");

                // And when a tag covers them. Nothing is counted past here: the digests a tag
                // keeps for the protected strings are kept in containers of KeePass's, which
                // are read through the hook while it stands.
                Assert.That(whole.Tag, Is.Not.Null);
            }
            finally
            {
                ProtectedBinary.ExtCrypt = was;
            }

            // And an attachment KeePass keeps as it keeps any is read when asked for, by every
            // asking, since a view keeps nothing it read.
            Attach("notes.txt", "invented");
            var read = Seen(Sights.Whole).Attachment("notes.txt");
            Assert.That(read.Bytes(), Is.EqualTo(Encoding.UTF8.GetBytes("invented")));
            Assert.That(read.Bytes(), Is.EqualTo(Encoding.UTF8.GetBytes("invented")));
        }

        [Test]
        public void A_protected_value_held_as_bytes_is_decrypted_each_time_it_is_read_and_never_where_it_is_withheld()
        {
            // A file's protected values are held as bytes once loaded, and reading such a
            // value decrypts it. So building a view decrypts nothing, a view that withholds the
            // value never decrypts it, whatever is asked of the view, and a view holding it
            // decrypts it when the value is asked for, every time, since a view keeps no value.
            var decrypted = 0;
            var was = ProtectedBinary.ExtCrypt;
            ProtectedBinary.ExtCrypt = (data, flags, id) =>
            {
                if (flags == PbCryptFlags.Decrypt)
                {
                    Interlocked.Increment(ref decrypted);
                }
            };

            try
            {
                var secret = Encoding.UTF8.GetBytes("not-a-real-password");
                _entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, secret));
                Volatile.Write(ref decrypted, 0);
                var narrow = Seen(new VaultSight(true, false, VaultAttachmentSight.None));
                Assert.That(narrow.Field(PwDefs.PasswordField).Read(), Is.Null);
                Assert.That(narrow.Field(PwDefs.PasswordField).Digest(), Is.Null);
                Assert.That(narrow.Tag, Is.Not.Null);
                Assert.That(Volatile.Read(ref decrypted), Is.Zero, "a withheld value was read");

                var whole = Seen(Sights.Whole);
                Assert.That(whole.Fields.Sum(field => field.Name.Length), Is.GreaterThan(0));
                Assert.That(whole.Protected, Does.Contain(PwDefs.PasswordField));
                Assert.That(Volatile.Read(ref decrypted), Is.Zero, "building a view read a value");

                Assert.That(whole.Field(PwDefs.PasswordField).Read(), Is.EqualTo("not-a-real-password"));
                var once = Volatile.Read(ref decrypted);
                Assert.That(once, Is.GreaterThan(0), "the value is decrypted where it is read");

                Assert.That(whole.Field(PwDefs.PasswordField).Read(), Is.EqualTo("not-a-real-password"));
                Assert.That(
                    Volatile.Read(ref decrypted),
                    Is.GreaterThan(once),
                    "a view keeps no value it read, so the asking after reads it again");
            }
            finally
            {
                ProtectedBinary.ExtCrypt = was;
            }
        }

        [Test]
        public void A_write_against_a_tag_the_operator_has_changed_since_is_refused_and_changes_nothing()
        {
            _entry.Strings.Set("Invented", new ProtectedString(false, "a value"));
            var stale = Asking(EntryTag());

            // As the entry dialog's OK leaves it.
            _entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "typed in KeePass"));
            _entry.Touch(true, false);

            var before = _database.Database.HashOfLastIO;
            var held = EntryTag();
            var revisions = _entry.History.UCount;

            foreach (var refused in new[]
            {
                _vault.UpdateEntry(Uuid(_entry), Fields(PwDefs.UserNameField, "written by a client"), stale),
                _vault.UpdateField(Uuid(_entry), PwDefs.TitleField, "x", stale),
                _vault.CreateField(Uuid(_entry), "Account", "x", false, stale),
                _vault.DeleteField(Uuid(_entry), "Invented", stale),
                _vault.CreateAttachment(Uuid(_entry), "other.txt", new byte[] { 1 }, stale),
                _vault.UpdateAttachment(Uuid(_entry), "notes.txt", new byte[] { 1 }, stale),
                _vault.DeleteAttachment(Uuid(_entry), "notes.txt", stale),
                _vault.DeleteEntry(Uuid(_entry), stale),
            })
            {
                Assert.That(refused.IsPreconditionFailed, Is.True, refused.Reason);
                Assert.That(refused.Tag, Is.Null, "a refusal hands back no tag");
            }

            Assert.That(_vault.Entry(Uuid(_entry)), Is.Not.Null, "the entry is where it was");
            Assert.That(EntryTag(), Is.EqualTo(held), "and holds what it held");
            Assert.That(_entry.Strings.ReadSafe(PwDefs.UserNameField), Is.EqualTo("typed in KeePass"));
            Assert.That(_entry.History.UCount, Is.EqualTo(revisions), "with no revision taken for a write that never ran");
            Assert.That(_database.Database.HashOfLastIO, Is.EqualTo(before), "and nothing was saved");
        }

        [Test]
        public void An_update_that_would_change_nothing_is_still_asked_its_condition()
        {
            // Every way an update can turn out to change nothing, which writes nothing, and which
            // used to be answered without asking the condition, or before it was asked.
            var stale = Asking("0123456789abcdef0123456789abcdef");
            var empty = new Dictionary<string, string>();

            foreach (var refused in new[]
            {
                _vault.UpdateEntry(Uuid(_entry), empty, stale),
                _vault.UpdateEntry(Uuid(_entry), Fields(PwDefs.TitleField, "an invented service"), stale),
                _vault.UpdateField(Uuid(_entry), PwDefs.TitleField, "an invented service", stale),
                _vault.UpdateAttachment(Uuid(_entry), "notes.txt", Encoding.UTF8.GetBytes("invented"), stale),
                _vault.UpdateGroup(Uuid(_group), null, null, stale),
                _vault.UpdateGroup(Uuid(_group), "Fictitious", null, stale),
            })
            {
                Assert.That(refused.IsPreconditionFailed, Is.True, refused.Reason);
            }

            var before = _database.Database.HashOfLastIO;
            var held = Asking(EntryTag());
            var unchanged = _vault.UpdateEntry(Uuid(_entry), empty, held);

            Assert.That(unchanged.Ok, Is.True, unchanged.Reason);
            Assert.That(unchanged.Tag, Is.EqualTo(EntryTag()), "and one that holds answers the tag the entry still has");
            foreach (var same in new[]
            {
                _vault.UpdateField(Uuid(_entry), PwDefs.TitleField, "an invented service", held),
                _vault.UpdateAttachment(Uuid(_entry), "notes.txt", Encoding.UTF8.GetBytes("invented"), held),
            })
            {
                Assert.That(same.Ok, Is.True, same.Reason);
                Assert.That(same.Tag, Is.EqualTo(EntryTag()));
            }

            var group = _vault.UpdateGroup(Uuid(_group), "Fictitious", null, Asking(GroupTag()));
            Assert.That(group.Ok, Is.True, group.Reason);
            Assert.That(group.Tag, Is.EqualTo(GroupTag()), "and a group's its own");
            Assert.That(_database.Database.HashOfLastIO, Is.EqualTo(before), "having saved nothing");
        }

        [Test]
        public void A_refusal_that_does_not_depend_on_the_tag_comes_before_it()
        {
            // RFC 9110 section 13.2.1: a node gone, a name taken or a group that is not empty is
            // answered as it would be without the condition, since no tag would have made the
            // request one that could be served.
            var stale = Asking("0123456789abcdef0123456789abcdef");
            _group.AddEntry(new PwEntry(true, true), true);

            Assert.That(_vault.DeleteGroup(Uuid(_group), stale).IsConflict, Is.True, "a group holding something");
            Assert.That(_vault.DeleteGroup(_vault.RootAlias, stale).IsConflict, Is.True, "the root group");
            Assert.That(_vault.CreateField(Uuid(_entry), PwDefs.TitleField, "x", false, stale).IsConflict, Is.True);
            Assert.That(_vault.CreateAttachment(Uuid(_entry), "notes.txt", new byte[] { 1 }, stale).IsConflict, Is.True);
            Assert.That(_vault.DeleteField(Uuid(_entry), PwDefs.TitleField, stale).IsConflict, Is.True,
                "a standard field, which is emptied and not taken off");

            foreach (var missing in new[]
            {
                _vault.UpdateField(Uuid(_entry), "NotThere", "x", stale),
                _vault.DeleteField(Uuid(_entry), "NotThere", stale),
                _vault.UpdateAttachment(Uuid(_entry), "not-there.txt", new byte[] { 1 }, stale),
                _vault.DeleteAttachment(Uuid(_entry), "not-there.txt", stale),
                _vault.UpdateEntry(new PwUuid(true).ToHexString(), Fields(PwDefs.TitleField, "x"), stale),
            })
            {
                Assert.That(missing.IsPreconditionFailed || missing.IsConflict || missing.Ok, Is.False, missing.Reason);
            }
        }

        [Test]
        public void A_refusal_names_whether_the_node_changed_or_the_condition_could_never_be_met()
        {
            var stale = _vault.UpdateEntry(
                Uuid(_entry), Fields(PwDefs.UserNameField, "written by a client"), Asking("0123456789abcdef0123456789abcdef"));
            Assert.That(stale.IsPreconditionFailed, Is.True);
            Assert.That(stale.Reason, Does.Contain("no longer holds"));

            // A client the gate hands no tag, which the operator would otherwise go looking for an
            // edit to the entry over.
            var withheld = _vault.UpdateEntry(
                Uuid(_entry), Fields(PwDefs.UserNameField, "written by a client"),
                VaultAskings.Tagged(VaultPrecondition.Withheld(), false));
            Assert.That(withheld.IsPreconditionFailed, Is.True);
            Assert.That(withheld.Reason, Is.EqualTo(VaultPrecondition.Withheld().Refusal));
            Assert.That(_entry.Strings.ReadSafe(PwDefs.UserNameField), Is.EqualTo("an invented name"));
        }

        [Test]
        public void A_write_against_the_tag_it_read_goes_ahead_and_hands_back_the_tag_a_read_then_gives()
        {
            var write = _vault.UpdateEntry(
                Uuid(_entry), Fields(PwDefs.UserNameField, "written by a client"), Asking(EntryTag()));

            Assert.That(write.Ok, Is.True, write.Reason);
            Assert.That(write.Tag, Is.EqualTo(EntryTag()));

            var field = _vault.UpdateField(Uuid(_entry), PwDefs.TitleField, "renamed", Asking(write.Tag));

            Assert.That(field.Ok, Is.True, field.Reason);
            Assert.That(field.Tag, Is.EqualTo(EntryTag()), "a field's write hands back its entry's tag");

            var unasked = _vault.UpdateField(Uuid(_entry), PwDefs.TitleField, "renamed again", VaultAskings.Free);
            Assert.That(unasked.Ok, Is.True, unasked.Reason);
            Assert.That(unasked.Tag, Is.Null, "and a write that requested no tag hands back none");
        }

        [Test]
        public void Taking_a_field_or_an_attachment_off_hands_back_the_tag_of_the_entry_that_is_left()
        {
            _entry.Strings.Set("Invented", new ProtectedString(false, "a value"));

            var field = _vault.DeleteField(Uuid(_entry), "Invented", Asking(EntryTag()));
            Assert.That(field.Ok, Is.True, field.Reason);
            Assert.That(field.Tag, Is.EqualTo(EntryTag()));

            var attachment = _vault.DeleteAttachment(Uuid(_entry), "notes.txt", Asking(EntryTag()));
            Assert.That(attachment.Ok, Is.True, attachment.Reason);
            Assert.That(attachment.Tag, Is.EqualTo(EntryTag()));

            var entry = _vault.DeleteEntry(Uuid(_entry), Asking(EntryTag()));
            Assert.That(entry.Ok, Is.True, entry.Reason);
            Assert.That(entry.Tag, Is.Null, "and an entry taken away leaves nothing to tag");
        }

        [Test]
        public void Adding_a_field_or_an_attachment_and_replacing_an_attachment_hand_back_the_entry_s_tag()
        {
            // The answer a client writes again under, so it is the tag a read then gives.
            var field = _vault.CreateField(Uuid(_entry), "Invented", "a value", false, Asking(EntryTag()));
            Assert.That(field.Ok, Is.True, field.Reason);
            Assert.That(field.Tag, Is.Not.Null.And.EqualTo(EntryTag()));

            var added = _vault.CreateAttachment(Uuid(_entry), "added.txt", Filled(3, 1), Asking(EntryTag()));
            Assert.That(added.Ok, Is.True, added.Reason);
            Assert.That(added.Tag, Is.Not.Null.And.EqualTo(EntryTag()));

            var replaced = _vault.UpdateAttachment(Uuid(_entry), "added.txt", Filled(3, 2), Asking(EntryTag()));
            Assert.That(replaced.Ok, Is.True, replaced.Reason);
            Assert.That(replaced.Tag, Is.Not.Null.And.EqualTo(EntryTag()));
        }

        [Test]
        public void A_group_write_asks_the_group_s_own_tag()
        {
            var stale = Asking(GroupTag());
            _group.Name = "Renamed in KeePass";

            Assert.That(_vault.UpdateGroup(Uuid(_group), null, "invented notes", stale).IsPreconditionFailed, Is.True);
            Assert.That(_group.Notes, Is.Empty);

            var write = _vault.UpdateGroup(Uuid(_group), null, "invented notes", Asking(GroupTag()));
            Assert.That(write.Ok, Is.True, write.Reason);
            Assert.That(write.Tag, Is.EqualTo(GroupTag()));

            // An empty group, since a group holding something is a `409` whatever the tag.
            var empty = new PwGroup(true, true, "Empty", PwIcon.Folder);
            _database.RootGroup.AddGroup(empty, true);
            var emptied = Asking(_vault.GroupTag(Uuid(empty)));
            empty.Notes = "changed in KeePass";

            Assert.That(_vault.DeleteGroup(Uuid(empty), emptied).IsPreconditionFailed, Is.True);
            Assert.That(_vault.Group(Uuid(empty)), Is.Not.Null);
        }

        [TestCase("entry")]
        [TestCase("field")]
        public void An_operator_edit_landing_before_the_queued_write_is_refused(string route)
        {
            // The condition is asked inside the change, on KeePass's thread under the writer's
            // lock. Asked against the handler's own read, the operator's OK landing between that
            // read and the queued write was carried straight over, and answered 200.
            var operatorFirst = new OperatorFirst(() =>
            {
                _entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "typed in KeePass"));
                _entry.Touch(true, false);
            });
            var vault = Vault(operatorFirst);

            // Read as the connection thread reads: fresh, before the write is queued.
            var fresh = Asking(vault.EntryTag(Uuid(_entry)));

            var write = route == "entry"
                ? vault.UpdateEntry(Uuid(_entry), Fields(PwDefs.UserNameField, "written by a client"), fresh)
                : vault.UpdateField(Uuid(_entry), PwDefs.UserNameField, "written by a client", fresh);

            Assert.That(operatorFirst.Ran, Is.True);
            Assert.That(write.IsPreconditionFailed, Is.True, write.Reason);
            Assert.That(_entry.Strings.ReadSafe(PwDefs.UserNameField), Is.EqualTo("typed in KeePass"));
        }

        private IVault Vault(IUiThread thread)
        {
            return new KdbxVault(
                _database.Database,
                new DatabaseWriter(thread, database => database.Save(null), null, null, null),
                TestTags.Fixed,
                null);
        }

        /// <summary>
        /// A write made only while the node holds what this tag stands for, answering the tag it
        /// leaves.
        /// </summary>
        private static VaultAsking Asking(string tag)
        {
            return VaultAskings.Tagged(VaultPrecondition.Read("\"" + tag + "\""), true);
        }

        private static IReadOnlyDictionary<string, string> Fields(string name, string value)
        {
            return new Dictionary<string, string> { { name, value } };
        }

        private static byte[] Filled(int size, byte value)
        {
            var bytes = new byte[size];
            for (var i = 0; i < size; i++)
            {
                bytes[i] = value;
            }

            return bytes;
        }

        /// <summary>
        /// Hands a view built by hand the digest of a value, as the store hands a view the digest
        /// it keeps: a copy each time, for the tag to overwrite.
        /// </summary>
        private static Func<byte[]> Digesting(string value)
        {
            return () =>
            {
                using (var sha256 = SHA256.Create())
                {
                    return sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
                }
            };
        }

        /// <summary>
        /// The object NodeTags keeps for a string or an attachment it has digested, read off its
        /// own table by the names the table and its members have, or a failure naming which went.
        /// </summary>
        private static object Kept(object value)
        {
            var name = value is ProtectedString ? "ValueDigests" : "Digests";
            var table = typeof(NodeTags).GetField(name, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(table, Is.Not.Null, "NodeTags no longer keeps these digests under " + name);

            var digests = table.GetValue(null);
            var arguments = new[] { value, null };
            var found = (bool)digests.GetType().GetMethod("TryGetValue").Invoke(digests, arguments);
            Assert.That(found, Is.True, "no digest is kept against what was digested");

            var deferred = arguments[1];
            return deferred.GetType().GetProperty("Value").GetValue(deferred);
        }

        private string EntryTag()
        {
            return _vault.EntryTag(Uuid(_entry));
        }

        /// <summary>The entry as a caller with this sight may read it.</summary>
        private VaultEntryView Seen(VaultSight sight)
        {
            return _vault.View(Uuid(_entry), found => sight);
        }

        /// <summary>
        /// An entry described by hand, with no rules behind it, for a view made by hand.
        /// </summary>
        private static VaultEntry Described(
            string uuid, string group, DateTimeOffset created, DateTimeOffset modified, DateTimeOffset? expires, VaultIcon icon = null)
        {
            return new VaultEntry(
                uuid, group, "an invented service", string.Empty, created, modified, null, false, false, expires,
                icon ?? VaultIcon.BuiltIn(0));
        }

        /// <summary>
        /// The whole of an invented entry holding one string and one attachment, named for the
        /// part it differs in.
        /// </summary>
        private static KeyValuePair<string, VaultEntryView> Viewed(
            string what,
            string uuid,
            string group,
            DateTimeOffset created,
            DateTimeOffset modified,
            DateTimeOffset? expires,
            bool guarded,
            string value,
            string attachment,
            byte[] bytes,
            VaultIcon icon = null)
        {
            Func<byte[]> digest = () =>
            {
                using (var sha256 = SHA256.Create())
                {
                    return sha256.ComputeHash(bytes);
                }
            };

            var view = new VaultEntryView(
                Described(uuid, group, created, modified, expires, icon),
                Sights.Whole,
                new[] { ViewFields.Of("Invented", guarded, Sights.Whole, () => value, false, Digesting(value)) },
                new[]
                {
                    new VaultViewAttachment(
                        attachment, bytes.Length, Sights.Whole, piece => piece(bytes, 0, bytes.Length), digest),
                },
                null);

            return new KeyValuePair<string, VaultEntryView>(what, view);
        }

        private string GroupTag()
        {
            return _vault.GroupTag(Uuid(_group));
        }

        private static string Uuid(PwEntry entry)
        {
            return entry.Uuid.ToHexString();
        }

        private static string Uuid(PwGroup group)
        {
            return group.Uuid.ToHexString();
        }

        /// <summary>A second copy of the database, as another machine's replica of the file is.</summary>
        private static PwDatabase Copied(PwDatabase database)
        {
            // codeql[cs/local-not-disposed] `KdbxFile` disposes the stream it is handed, as KeePass 2.61.1 does
            var file = new MemoryStream();
            new KdbxFile(database).Save(file, null, KdbxFormat.Default, null);

            var copy = new PwDatabase { MasterKey = database.MasterKey, RootGroup = new PwGroup(true, true) };
            // codeql[cs/local-not-disposed] `KdbxFile` disposes the stream it is handed, as KeePass 2.61.1 does
            new KdbxFile(copy).Load(new MemoryStream(file.ToArray()), KdbxFormat.Default, null);
            return copy;
        }

        private static KeyValuePair<string, Action> Change(string what, Action change)
        {
            return new KeyValuePair<string, Action>(what, change);
        }

        private void Title(bool isProtected, string value)
        {
            _entry.Strings.Set(PwDefs.TitleField, new ProtectedString(isProtected, value));
        }

        private void Attach(string name, string content)
        {
            _entry.Binaries.Set(name, new ProtectedBinary(true, Encoding.UTF8.GetBytes(content)));
        }

        private static void Rename(PwEntry entry, string from, string to)
        {
            var binary = entry.Binaries.Get(from);
            entry.Binaries.Remove(from);
            entry.Binaries.Set(to, binary);
        }

        /// <summary>A move as the main window makes one, by drag or by Move To.</summary>
        private static void Move(PwEntry entry, PwGroup to)
        {
            entry.ParentGroup.Entries.Remove(entry);
            to.AddEntry(entry, true, true);
        }

        private void MoveGroup(PwGroup group)
        {
            var other = new PwGroup(true, true, "Other", PwIcon.Folder);
            _database.RootGroup.AddGroup(other, true);

            group.ParentGroup.Groups.Remove(group);
            other.AddGroup(group, true, true);
        }

        /// <summary>An operator's edit that KeePass's thread runs just before the queued write.</summary>
        private sealed class OperatorFirst : IUiThread
        {
            private readonly Action _edit;

            public OperatorFirst(Action edit)
            {
                _edit = edit;
            }

            public bool Ran { get; private set; }

            public string Stalled
            {
                get { return null; }
            }

            public bool Run(Action work, TimeSpan timeout)
            {
                if (!Ran)
                {
                    Ran = true;
                    _edit();
                }

                work();
                return true;
            }
        }
    }
}
