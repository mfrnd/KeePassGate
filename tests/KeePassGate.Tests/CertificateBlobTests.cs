using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KeePassGate.Authority;
using KeePassGate.Testing;
using NUnit.Framework;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Oiw;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;

namespace KeePassGate.Tests
{
    [TestFixture]
    public sealed class CertificateBlobTests
    {
        private CertifiedKey _certificate;

        [SetUp]
        public void SetUp()
        {
            _certificate = new AuthorityIssuer().CreateAuthority();
        }

        [Test]
        public void A_certificate_survives_the_round_trip_with_its_key()
        {
            var blob = CertificateBlob.Save(_certificate);

            var restored = CertificateBlob.Load(blob);
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.CertificateDer, Is.EqualTo(_certificate.CertificateDer));
            Assert.That(((ECPrivateKeyParameters)restored.PrivateKey).D,
                Is.EqualTo(((ECPrivateKeyParameters)_certificate.PrivateKey).D));
        }

        [Test]
        public void The_stored_form_is_the_shape_Windows_wrote()
        {
            // A SHA-1 MAC and both bags under three-key triple DES, which is what a database
            // already holds. The certificate's bag is the one that would have changed: Bouncy
            // Castle's own choice is RC2 with a forty-bit key, which OpenSSL reads only through
            // its legacy provider, so wherever that provider is not loaded the client's
            // `cryptography` would have refused the identity.
            //
            // And the rest of what `CertifiedKey.ToPkcs12` claims for it: Bouncy Castle's own count
            // of 1024 and salts of twenty bytes, for the MAC and for both bags, which the reader is
            // bounded against, and the one entry under the name Windows shows when somebody
            // imports the file.
            var pfx = Pfx.GetInstance(Asn1Object.FromByteArray(CertificateBlob.Bytes(CertificateBlob.Save(_certificate))));
            Assert.That(pfx.MacData.Mac.DigestAlgorithm.Algorithm, Is.EqualTo(OiwObjectIdentifiers.IdSha1));
            Assert.That(pfx.MacData.IterationCount.IntValueExact, Is.EqualTo(1024));
            Assert.That(pfx.MacData.GetSalt(), Has.Length.EqualTo(20));

            var inside = Asn1OctetString.GetInstance(pfx.AuthSafe.Content).GetOctets();
            var parts = AuthenticatedSafe.GetInstance(Asn1Object.FromByteArray(inside)).GetContentInfo();
            var algorithms = parts.SelectMany(Algorithms).ToArray();

            Assert.That(algorithms, Has.Length.EqualTo(2), "one bag for the key and one for the certificate");
            Assert.That(algorithms.Select(algorithm => algorithm.Algorithm),
                Is.All.EqualTo(PkcsObjectIdentifiers.PbeWithShaAnd3KeyTripleDesCbc));
            foreach (var parameters in algorithms.Select(algorithm => Pkcs12PbeParams.GetInstance(algorithm.Parameters)))
            {
                Assert.That(parameters.Iterations.IntValueExact, Is.EqualTo(1024));
                Assert.That(parameters.GetIV(), Has.Length.EqualTo(20));
            }

            var key = parts.SelectMany(Bags).Single(bag => bag.BagID.Equals(PkcsObjectIdentifiers.Pkcs8ShroudedKeyBag));
            var named = key.BagAttributes.Cast<Asn1Encodable>().Select(Asn1Sequence.GetInstance)
                .Single(attribute => PkcsObjectIdentifiers.Pkcs9AtFriendlyName.Equals(attribute[0]));
            Assert.That(DerBmpString.GetInstance(Asn1Set.GetInstance(named[1])[0]).GetString(), Is.EqualTo("KeePassGate"));
        }

        [Test]
        public void The_stored_form_is_DER_throughout()
        {
            // Bouncy Castle's own encoding is BER, with lengths left open, and the client's
            // `cryptography` reads that only through a fallback it warns is deprecated and
            // promises to turn into an error, on every pairing and every renewal. Bouncy Castle
            // and Windows read either, so nothing else would notice the setting going.
            var stored = CertificateBlob.Bytes(CertificateBlob.Save(_certificate));
            var pfx = Pfx.GetInstance(Asn1Object.FromByteArray(stored));
            var inside = Asn1OctetString.GetInstance(pfx.AuthSafe.Content).GetOctets();

            Assert.That(stored[1], Is.Not.EqualTo(0x80), "a length left open");
            Assert.That(Asn1Object.FromByteArray(stored).GetDerEncoded(), Is.EqualTo(stored));
            Assert.That(Asn1Object.FromByteArray(inside).GetDerEncoded(), Is.EqualTo(inside));
        }

        [Test]
        public void A_replica_still_running_0_1_0_reads_the_stored_form_and_signs_with_its_key()
        {
            // The released 0.1.0 loads every stored authority and host exactly this way, with its
            // key, and issues with what it loaded, so a database this plugin writes stays usable on
            // a replica that has not been upgraded. Nothing in this plugin reads them through
            // Windows now; the test clients and anybody importing an identity a pairing handed
            // out still do.
            var stored = CertificateBlob.Bytes(CertificateBlob.Save(_certificate));
            using (var windows = new X509Certificate2(
                       stored, (string)null, X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable))
            using (var key = windows.GetECDsaPrivateKey())
            {
                Assert.That(windows.RawData, Is.EqualTo(_certificate.CertificateDer));
                Assert.That(windows.HasPrivateKey, Is.True);
                Assert.That(windows.FriendlyName, Is.EqualTo("KeePassGate"));
                Assert.That(key, Is.Not.Null);

                // What 0.1.0 does with it: sign, and the signature has to be one the certificate's
                // own key, as Bouncy Castle reads it, accepts.
                var data = new byte[] { 1, 2, 3 };
                var signature = key.SignData(data, HashAlgorithmName.SHA256);
                // cspell:ignore WITHPLAIN
                var verifier = SignerUtilities.GetSigner("SHA256WITHPLAIN-ECDSA");
                verifier.Init(false, _certificate.Certificate.GetPublicKey());
                verifier.BlockUpdate(data, 0, data.Length);
                Assert.That(verifier.VerifySignature(signature), Is.True);
            }
        }

        [Test]
        public void A_certificate_Windows_stored_still_loads_with_its_key_and_its_name()
        {
            // Windows read it when it was stored, and its digest is the name every record and
            // retirement in that database carries.
            var stored = CertificateBlob.Load(SeededAuthority.Authority);

            Assert.That(stored, Is.Not.Null);
            using (var windows = new X509Certificate2(
                       CertificateBlob.Bytes(SeededAuthority.Authority), (string)null, X509KeyStorageFlags.EphemeralKeySet))
            {
                Assert.That(CertificateDigest.Of(stored.CertificateDer), Is.EqualTo(CertificateDigest.Of(windows)),
                    "the digest a database names it by has not moved");
            }
        }

        [Test]
        public void The_stored_form_is_base64_so_it_can_live_in_a_string_dictionary()
        {
            var blob = CertificateBlob.Save(_certificate);

            Assert.DoesNotThrow(() => Convert.FromBase64String(blob));
            Assert.That(blob, Does.Not.Contain("\n"));
            Assert.That(blob, Does.Not.Contain("\r"));
        }

        [Test]
        [NonParallelizable]
        public void No_key_reaches_the_disk_from_minting_one_to_loading_it_back()
        {
            // Measured: importing a PKCS#12 without EphemeralKeySet writes a key file into the
            // user's profile, which would put a key outside the database that is meant to be the
            // only place it lives. No key this plugin holds is handed to Windows at all now, and
            // keeping one off the disk is what decided the transport, `CA.md` §222: an ephemeral
            // key cannot be used with SChannel at all, so the platform's own TLS would have meant a
            // host key on the disk.
            //
            // The baseline used to be taken after this fixture had already minted an authority,
            // which left the two steps most likely to write a key outside what was measured:
            // generating the key pair, and giving each leaf its key. Every step from the first key
            // pair to the last load is inside the window now.
            //
            // **Only a key minted here counts**, because the directories are not ours. They belong
            // to the whole account, and a lock between test runs reached only its own logon
            // session, so a run on the desktop failed while a run over a remote shell wrote keys
            // beside it, with three key files of the other run's for evidence: three attempts
            // and a quiet moment after them did not tell the two apart, since the other run wrote
            // in the attempts and not in the moment. A key file is the code's own when the key in
            // it is among the keys minted here, which nothing else can hold, so no lock is needed.
            // The test is still marked, because a file another fixture of the run writes and
            // deletes before it can be read clears nothing, and a full tier writes them
            // throughout. Each file is read as it appears, since a certificate dropped on the way
            // takes its key file with it when it is finalized, and a verdict taken afterwards
            // would acquit it.
            PrivateKeyFiles.AssertNoneWritten(() =>
            {
                var issuer = new AuthorityIssuer();
                var authority = issuer.CreateAuthority();
                var host = issuer.IssueHost(authority);
                var client = issuer.IssueClient(authority, "agent-fictitious", new[] { "ops" });
                using (var reading = new AuthorityMaterial(authority, host, new byte[AuthorityMaterial.SniKeyLength]))
                {
                    Assert.That(CertificateBlob.Load(CertificateBlob.Save(reading.HostKey)), Is.Not.Null);
                }

                return new[] { authority, host, client }.Select(PublicKey);
            });
        }

        [Test]
        public void A_key_file_written_while_the_disk_is_watched_is_found_by_the_key_in_it()
        {
            // The watch above acquits whatever it cannot find, so what it finds a key by is held
            // to every run: the coordinates of the public key, in the clear in the file the
            // software key storage provider writes, which is a measurement of somebody else's
            // format rather than anything documented.
            X509Certificate2 loaded = null;
            try
            {
                var written = PrivateKeyFiles.WrittenDuring(() =>
                {
                    var key = new AuthorityIssuer().CreateAuthority();
                    loaded = key.WithKeyFile();
                    return new[] { PublicKey(key) };
                });

                Assert.That(written.Holding, Is.Not.Empty,
                    "a certificate loaded with its key file left no file found by its key, and went unread: " +
                    string.Join(", ", written.Unread));
            }
            finally
            {
                loaded?.Reset();
            }
        }

        private static ECPublicKeyParameters PublicKey(CertifiedKey key)
        {
            return (ECPublicKeyParameters)key.Certificate.GetPublicKey();
        }

        [Test]
        public void Saving_nothing_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => CertificateBlob.Save(null));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not base64 at all")]
        [TestCase("AAAA")]
        public void Anything_unreadable_comes_back_as_nothing(string blob)
        {
            Assert.That(CertificateBlob.Load(blob), Is.Null);
        }

        [Test]
        public void A_certificate_stored_without_its_key_comes_back_as_nothing()
        {
            // Half an authority is damage, and damage must never be mistaken for something usable.
            var withoutKey = Convert.ToBase64String(_certificate.CertificateDer);

            Assert.That(CertificateBlob.Load(withoutKey), Is.Null);
        }

        [Test]
        public void A_PKCS12_holding_the_certificate_and_no_key_comes_back_as_nothing()
        {
            var store = new Pkcs12StoreBuilder()
                .SetCertAlgorithm(PkcsObjectIdentifiers.PbeWithShaAnd3KeyTripleDesCbc)
                .Build();
            store.SetCertificateEntry("certificate only", new X509CertificateEntry(_certificate.Certificate));

            using (var bytes = new MemoryStream())
            {
                store.Save(bytes, Array.Empty<char>(), new SecureRandom());
                Assert.That(CertificateBlob.Load(Convert.ToBase64String(bytes.ToArray())), Is.Null);
            }
        }

        [Test]
        public void A_truncated_blob_comes_back_as_nothing()
        {
            var blob = CertificateBlob.Save(_certificate);
            var bytes = Convert.FromBase64String(blob);
            var truncated = Convert.ToBase64String(bytes.Take(bytes.Length / 2).ToArray());

            Assert.That(CertificateBlob.Load(truncated), Is.Null);
        }

        /// <summary>The algorithm each bag in one part of a PKCS#12 is encrypted under, with its parameters.</summary>
        private static AlgorithmIdentifier[] Algorithms(ContentInfo part)
        {
            if (part.ContentType.Equals(PkcsObjectIdentifiers.EncryptedData))
            {
                return new[] { EncryptedData.GetInstance(part.Content).EncryptionAlgorithm };
            }

            return Bags(part)
                .Where(bag => bag.BagID.Equals(PkcsObjectIdentifiers.Pkcs8ShroudedKeyBag))
                .Select(bag => EncryptedPrivateKeyInfo.GetInstance(bag.BagValue).EncryptionAlgorithm)
                .ToArray();
        }

        /// <summary>The bags one part holds in the clear, which is none for an encrypted part.</summary>
        private static SafeBag[] Bags(ContentInfo part)
        {
            if (!part.ContentType.Equals(PkcsObjectIdentifiers.Data))
            {
                return Array.Empty<SafeBag>();
            }

            var bags = Asn1Sequence.GetInstance(
                Asn1Object.FromByteArray(Asn1OctetString.GetInstance(part.Content).GetOctets()));
            return bags.Cast<Asn1Encodable>().Select(SafeBag.GetInstance).ToArray();
        }
    }
}
