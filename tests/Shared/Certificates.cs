using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using KeePassGate.Authority;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;

namespace KeePassGate.Testing
{
    /// <summary>
    /// A certificate the plugin issued, in the two forms most tests hand Windows: without its key,
    /// to read, and with a key file, for an `SslStream` client.
    /// </summary>
    /// <remarks>
    /// In `tests/Shared` because both tiers do it, for the reason <see cref="PrivateKeyFiles"/>
    /// gives. A test asking what Windows makes of the stored form itself loads the PKCS#12 under
    /// `EphemeralKeySet` where it asks, rather than through here.
    /// </remarks>
    internal static class Certificates
    {
        /// <summary>
        /// Windows's reading of the certificate, without its key, which is the only form in which
        /// the plugin gives Windows a certificate whose key it holds. For the caller to dispose.
        /// </summary>
        public static X509Certificate2 Read(this CertifiedKey certified)
        {
            return new X509Certificate2(certified.CertificateDer);
        }

        /// <summary>
        /// The certificate with its key in a container, which is what an `SslStream` client has to
        /// present and what the plugin never makes. For the caller to dispose.
        /// </summary>
        /// <remarks>
        /// The key is written under the profile for as long as the certificate is held, and a test
        /// watching for key files tells it from a key of its own by the key in the file,
        /// <see cref="PrivateKeyFiles.AssertNoneWritten"/>.
        /// </remarks>
        public static X509Certificate2 WithKeyFile(this CertifiedKey certified)
        {
            return LoadWithKeyFile(certified.ToPkcs12());
        }

        /// <summary>
        /// The certificate in a PKCS#12 without a password, with its key in a container of its own.
        /// For the caller to dispose.
        /// </summary>
        /// <remarks>
        /// **The entry is renamed first**, because Windows names the container after the entry, and
        /// the plugin gives every entry one name. Of two keys loaded at one moment under one name,
        /// the first certificate disposed takes the file of both: with two other threads loading and
        /// disposing keys, 26 of 244 keys were lost while their certificate was held, and none of
        /// 277 under names of their own.
        /// </remarks>
        public static X509Certificate2 LoadWithKeyFile(byte[] pkcs12)
        {
            var store = new Pkcs12StoreBuilder().Build();
            using (var given = new MemoryStream(pkcs12))
            {
                store.Load(given, Array.Empty<char>());
            }

            var alias = store.Aliases.Single(store.IsKeyEntry);

            var renamed = new Pkcs12StoreBuilder().Build();
            renamed.SetKeyEntry(Guid.NewGuid().ToString(), store.GetKey(alias), store.GetCertificateChain(alias));
            using (var saved = new MemoryStream())
            {
                renamed.Save(saved, Array.Empty<char>(), new SecureRandom());
                return new X509Certificate2(saved.ToArray(), (string)null, X509KeyStorageFlags.Exportable);
            }
        }
    }
}
