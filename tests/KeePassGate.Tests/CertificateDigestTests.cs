using System.Linq;
using KeePassGate.Authority;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The client key's derivation, held to the rule `CA.md` §217 documents.
    /// </summary>
    /// <remarks>
    /// The rule is the gate's alone: the pairing's answer hands the key over and the client stores
    /// it as it came, so no value here has a copy on the client's side, and nothing but this test
    /// fails when the code moves away from the document. The input is ten bytes, 1 to 10, as
    /// boring as the protocol vectors' inputs and for the same reason: reproducible anywhere.
    /// </remarks>
    [TestFixture]
    public sealed class CertificateDigestTests
    {
        [Test]
        public void The_client_key_is_the_labeled_digest_of_the_first_certificate()
        {
            // SHA-256 over the ASCII label and the certificate's DER: what every pairing writes
            // into the record it admits and hands over in its answer.
            Assert.That(
                CertificateDigest.ClientKeyOf(Run(1, 10)),
                Is.EqualTo("f05f7ad80592d13febe4fdf52e793d413de4a6a038a0a5a8db2622cfa7841de9"));
        }

        [Test]
        public void A_client_key_is_never_the_admission_key_of_the_certificate_it_is_made_of()
        {
            var der = Run(1, 10);

            Assert.That(CertificateDigest.ClientKeyOf(der), Is.Not.EqualTo(CertificateDigest.Of(der)));
        }

        /// <summary>The bytes from `first` on, `count` of them.</summary>
        private static byte[] Run(int first, int count)
        {
            return Enumerable.Range(first, count).Select(i => (byte)i).ToArray();
        }
    }
}
