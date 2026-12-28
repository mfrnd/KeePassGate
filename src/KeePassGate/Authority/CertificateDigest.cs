using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace KeePassGate.Authority
{
    /// <summary>
    /// SHA-256 over a certificate's DER, lowercase hex, which is the identifier the design uses
    /// everywhere a certificate has to be named, and the same digest under a label, which makes
    /// the key a pairing names its client by.
    /// </summary>
    /// <remarks>
    /// Not <see cref="X509Certificate2.Thumbprint"/>, which is SHA-1: measured at 40 hex
    /// characters. A design that specifies SHA-256 throughout should not key anything on it.
    /// </remarks>
    public static class CertificateDigest
    {
        public static string Of(X509Certificate2 certificate)
        {
            if (certificate == null)
            {
                throw new ArgumentNullException(nameof(certificate));
            }

            return Of(certificate.RawData);
        }

        public static string Of(byte[] der)
        {
            if (der == null)
            {
                throw new ArgumentNullException(nameof(der));
            }

            using (var sha256 = SHA256.Create())
            {
                return KeePassGate.Hex.Of(sha256.ComputeHash(der));
            }
        }

        /// <summary>
        /// The prefix of the input to a client key's digest, ahead of the certificate's DER: ASCII,
        /// with no terminator, since it never varies.
        /// </summary>
        public const string ClientKeyLabel = "kpg-client-key";

        /// <summary>
        /// The client key of a client whose first certificate this is: SHA-256 over
        /// <see cref="ClientKeyLabel"/> and the certificate's DER, lowercase hex, `CA.md` §217.
        /// </summary>
        /// <remarks>
        /// **Never the certificate's own admission key, and that reverses a client key that was
        /// the first certificate's admission key.** The two were equal until the client's first
        /// renewal, so code reading one key where it meant the other worked on every client that
        /// had not renewed and failed on the first that had. Taken apart by the label from the
        /// start, a mix-up fails on the first pairing. Only the gate makes it: the pairing's
        /// answer hands the client the key its record carries, the client stores it as it came,
        /// and a renewal copies the key from the record that asked, so it never changes.
        /// `CertificateDigestTests` holds this to the derivation `CA.md` documents.
        /// </remarks>
        public static string ClientKeyOf(X509Certificate2 first)
        {
            if (first == null)
            {
                throw new ArgumentNullException(nameof(first));
            }

            return ClientKeyOf(first.RawData);
        }

        /// <summary>The same, over the DER of the client's first certificate.</summary>
        internal static string ClientKeyOf(byte[] firstDer)
        {
            if (firstDer == null)
            {
                throw new ArgumentNullException(nameof(firstDer));
            }

            var label = System.Text.Encoding.ASCII.GetBytes(ClientKeyLabel);
            var input = new byte[label.Length + firstDer.Length];
            Buffer.BlockCopy(label, 0, input, 0, label.Length);
            Buffer.BlockCopy(firstDer, 0, input, label.Length, firstDer.Length);

            using (var sha256 = SHA256.Create())
            {
                return KeePassGate.Hex.Of(sha256.ComputeHash(input));
            }
        }

        /// <summary>The first bytes of a digest, for a display that has to fit on one line.</summary>
        public static string Shorten(string digest)
        {
            if (string.IsNullOrEmpty(digest))
            {
                return string.Empty;
            }

            return digest.Length <= 16 ? digest : digest.Substring(0, 16);
        }

        /// <summary>
        /// Whether this is a digest as <see cref="Of(byte[])"/> writes one: sixty-four characters
        /// of lowercase hex, and nothing else.
        /// </summary>
        public static bool IsDigest(string text)
        {
            if (text == null || text.Length != 64)
            {
                return false;
            }

            foreach (var c in text)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
