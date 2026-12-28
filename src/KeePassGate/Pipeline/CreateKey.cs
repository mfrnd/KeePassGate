using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using KeePassGate.Authority;

namespace KeePassGate.Pipeline
{
    /// <summary>
    /// The identifier an entry made under a create key is given, which the client that sent the
    /// key computes as well, `API.md` §413.
    /// </summary>
    /// <remarks>
    /// <c>SHA-256(label || client key || create key)</c>: the ASCII label, the client key as its 32
    /// bytes, and the create key in UTF-8, of which the first 16 bytes of the digest are the
    /// identifier, stamped with a version and a variant, <see cref="Stamp"/>. The label and the
    /// client key are of a fixed length, so no two pairs of a client key and a create key make the
    /// same input.
    ///
    /// **A create key is a random value the client makes fresh for one create**, so that every
    /// try of that create, and no other create, carries it: a try after an earlier try landed
    /// finds the identifier held, and a first try that finds it held learns only that the
    /// identifier is taken, which a new random key answers.
    ///
    /// **Derived rather than proposed by the client**, which was refused for what an identifier a
    /// client chose would reach: a dangling `{REF:..@I:&lt;uuid&gt;}` taken over, an entry
    /// living only in another copy of the database captured by the next merge, and an answer
    /// telling whether an identifier is held. Each of those needs an identifier somebody else
    /// picked, and reaching such an identifier through this takes a SHA-256 preimage. The client
    /// key is in the input, so no client can reach an identifier another client's create keys
    /// give.
    ///
    /// **The client key and not the admission key**, since a renewal keeps the first and changes
    /// the second, `CA.md` §217, so a try sent with a renewed certificate is still a try of the
    /// same create. A client that pairs again is a client with a key of its own, whose tries reach
    /// nothing the earlier pairing made.
    ///
    /// `ProtocolVectorsTests` holds this to the values `tests/pykeepassgate/test_protocol.py`
    /// holds the client to.
    /// </remarks>
    public static class CreateKey
    {
        /// <summary>
        /// The label that opens the digest's input, ahead of the client key: ASCII, with no
        /// terminator, since it never varies.
        /// </summary>
        public const string Label = "kpg-entry-uuid";

        /// <summary>
        /// The identifier, as KeePass writes an identifier and the gate answers it: 32 upper case
        /// hexadecimal characters, the bytes in the order KeePass keeps them.
        /// </summary>
        /// <param name="clientKey">
        /// The client key of the caller, as its admission record carries it: 64 lower case
        /// hexadecimal characters, <see cref="CertificateDigest.IsDigest"/>.
        /// </param>
        /// <param name="createKey">
        /// The create key as the body carried it, after the reader decoded it. Nothing about it is
        /// asked here beyond its being whole characters: the routing table holds it to its lengths
        /// and the reader to what every string on the wire is held to.
        /// </param>
        public static string Uuid(string clientKey, string createKey)
        {
            if (!CertificateDigest.IsDigest(clientKey))
            {
                throw new ArgumentException("A client key is 64 lower case hexadecimal characters.", nameof(clientKey));
            }

            if (createKey == null)
            {
                throw new ArgumentNullException(nameof(createKey));
            }

            var label = Encoding.ASCII.GetBytes(Label);
            var key = Bytes(clientKey);

            // Strict, so that half a character throws rather than becoming the replacement
            // character the client would not have hashed. Nothing off the wire arrives that way.
            var text = new UTF8Encoding(false, true).GetBytes(createKey);

            var input = new byte[label.Length + key.Length + text.Length];
            Buffer.BlockCopy(label, 0, input, 0, label.Length);
            Buffer.BlockCopy(key, 0, input, label.Length, key.Length);
            Buffer.BlockCopy(text, 0, input, label.Length + key.Length, text.Length);

            byte[] digest;
            using (var sha256 = SHA256.Create())
            {
                digest = sha256.ComputeHash(input);
            }

            var uuid = new byte[16];
            Buffer.BlockCopy(digest, 0, uuid, 0, uuid.Length);
            Stamp(uuid);

            return KeePassGate.Hex.Of(uuid).ToUpperInvariant();
        }

        /// <summary>
        /// Marks the identifier as RFC 9562 marks a version 8 identifier, where KeePass's own carry
        /// their version 4: the high four bits of byte 7 are 8, and the high two bits of byte 8 are
        /// 10.
        /// </summary>
        /// <remarks>
        /// **Bytes 7 and 8 because KeePass keeps an identifier in the order `Guid.ToByteArray`
        /// gives**, which writes the third group of a GUID low byte first, so a GUID's version
        /// nibble is the high half of byte 7 there. Stamped, a derived identifier has 122 bits of
        /// the digest, as many as KeePass leaves unpredictable in its own, and it can never be
        /// `PwUuid.Zero`, which KeePass reserves. The operator's ruling of 2026-12-20, over the
        /// first 16 bytes of the digest as they are.
        /// </remarks>
        private static void Stamp(byte[] uuid)
        {
            uuid[7] = (byte)((uuid[7] & 0x0F) | 0x80);
            uuid[8] = (byte)((uuid[8] & 0x3F) | 0x80);
        }

        /// <summary>A key <see cref="CertificateDigest.IsDigest"/> has accepted, as its bytes.</summary>
        private static byte[] Bytes(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (var at = 0; at < bytes.Length; at++)
            {
                bytes[at] = byte.Parse(hex.Substring(at * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            }

            return bytes;
        }
    }
}
