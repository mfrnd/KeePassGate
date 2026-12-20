using System;
using System.Globalization;
using System.Linq;
using System.Text;
using KeePassGate.Pipeline;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The identifier a create key gives, held to what `API.md` §413 and `NewEntry` set out
    /// beyond the values `ProtocolVectorsTests` pins.
    /// </summary>
    [TestFixture]
    public sealed class CreateKeyTests
    {
        private static readonly string Client = KeePassGate.Hex.Of(Enumerable.Range(64, 32).Select(i => (byte)i).ToArray());

        [Test]
        public void Every_identifier_is_marked_as_a_version_8_identifier_of_the_RFC_variant()
        {
            // Bytes 7 and 8 in the order KeePass keeps an identifier's bytes, where its own carry
            // version 4, so a derived identifier is never the identifier KeePass reserves for none.
            for (var n = 0; n < 1000; n++)
            {
                var uuid = CreateKey.Uuid(Client, n.ToString(CultureInfo.InvariantCulture));
                var seventh = byte.Parse(uuid.Substring(14, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
                var eighth = byte.Parse(uuid.Substring(16, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

                Assert.That(uuid, Does.Match("^[0-9A-F]{32}$"));
                Assert.That(seventh >> 4, Is.EqualTo(8), uuid);
                Assert.That(eighth >> 6, Is.EqualTo(2), uuid);
            }
        }

        [Test]
        public void The_client_key_is_part_of_the_digest()
        {
            var other = KeePassGate.Hex.Of(Enumerable.Range(96, 32).Select(i => (byte)i).ToArray());

            Assert.That(CreateKey.Uuid(other, "a"), Is.Not.EqualTo(CreateKey.Uuid(Client, "a")));
        }

        [Test]
        public void Text_that_is_no_client_key_is_a_defect_rather_than_a_digest()
        {
            // The admission record holds every client key to being a digest, so anything else
            // arriving here is a fault on this side and is not hashed into an identifier.
            foreach (var key in new[] { null, string.Empty, Client.ToUpperInvariant(), Client.Substring(2), Client + "00" })
            {
                Assert.Throws<ArgumentException>(() => CreateKey.Uuid(key, "a"), key);
            }
        }

        [Test]
        public void Half_a_character_is_refused_rather_than_hashed_as_another_character()
        {
            // The reader never hands such text over, and the client refuses to derive from it, so
            // the two halves never hash different bytes for the same text.
            Assert.Throws<EncoderFallbackException>(() => CreateKey.Uuid(Client, "a\ud800"));
            Assert.Throws<ArgumentNullException>(() => CreateKey.Uuid(Client, null));
        }
    }
}
