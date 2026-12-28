using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using KeePassGate.Diagnostics;
using NUnit.Framework;
using Org.BouncyCastle.Crypto.Parameters;

namespace KeePassGate.Testing
{
    /// <summary>
    /// The private key files this account holds, for the tests that assert none appears.
    /// </summary>
    /// <remarks>
    /// **The watch covers the files that appear, in both directories.** These are shared by the
    /// whole account, so a count changes when anything else on the machine creates or removes a
    /// key, and a test that compared counts failed while nothing was wrong. Watching only what
    /// appears leaves the far commoner case, something else tidying up its own key, unable to fail
    /// anything. And `Crypto\Keys` is CNG only: a regression that wrote through a legacy provider
    /// would land in `Crypto\RSA` and go unseen, so the directory both are in is watched.
    ///
    /// **And only a key the test made counts**, because what appears is not the test's alone. A
    /// fixture whose client is `SslStream` loads a key that lands here, through
    /// `Certificates.WithKeyFile` or `PairingClient`, and every other test run writes into the same
    /// two directories, since they belong to the account and not to the process: pointing `APPDATA`
    /// elsewhere was measured to change nothing. A lock between runs does not reach far enough, a
    /// mutex named under `Local\` excluding nothing a run in another logon session writes, so a
    /// test holding such a lock failed on the desktop while a run over a remote shell wrote keys
    /// beside it. A key made at random for a test is held by nothing else, so a file holding it is
    /// the test's own, and a test asking <see cref="AssertNoneWritten"/> needs no lock. It keeps
    /// `NonParallelizable`, since a file another fixture writes and deletes before it can be read
    /// clears nothing, and a full unit tier writes them throughout: unmarked, the key tests failed
    /// on every attempt there.
    ///
    /// Here rather than on one fixture because more than one of them asks the question, and two
    /// copies of it would be two answers to how it is asked. In `tests/Shared` rather than in the
    /// unit tier because the host tier asks it too and cannot reference that assembly, which is
    /// what this folder is for: the file is compiled into each of them from one source.
    /// </remarks>
    internal static class PrivateKeyFiles
    {
        /// <summary>
        /// Fails the test when a key file holding any of the keys the window answers appears while
        /// the window runs.
        /// </summary>
        /// <remarks>
        /// **A key file appearing proves nothing on its own**, since anything on the machine writes
        /// here, a test run in another logon session among them. A key made at random for a test is
        /// held by nothing else, so a file holding such a key is that test's own, and a single
        /// attempt answers.
        ///
        /// **More attempts only for a file nobody could read.** A file that went before it could be
        /// read is nobody's for certain, and a key made and deleted inside a single call leaves
        /// exactly that, so it acquits nothing: a test is cleared by an attempt in which every file
        /// that appeared was read and none held its keys. Each attempt calls the window again, so a
        /// window making its keys makes new keys each time.
        ///
        /// **A key written once the window has answered is not seen**, by a thread it left running.
        /// </remarks>
        public static void AssertNoneWritten(Func<IEnumerable<ECPublicKeyParameters>> window)
        {
            var unread = new List<string>();

            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                var written = WrittenDuring(window);
                Assert.That(written.Holding, Is.Empty, "a private key made here reached the disk");

                if (written.Unread.Length == 0)
                {
                    return;
                }

                unread.AddRange(written.Unread);
            }

            Assert.Fail(
                "on every attempt a key file went before it could be read, or the watch lost track: " +
                string.Join(", ", unread));
        }

        /// <summary>
        /// The number of attempts in a row that have to leave a file unread before the code is
        /// accused.
        /// </summary>
        private const int Attempts = 3;

        /// <summary>
        /// The key files that appeared while the window ran, each read as the watch saw it, against
        /// the public keys the window answers.
        /// </summary>
        /// <remarks>
        /// **Read as each file appears**, because what a test watches for need not stay. A key
        /// Windows loads without `EphemeralKeySet` is deleted when its certificate is disposed, or
        /// finalized when nothing holds it, so a file read later can be gone and a verdict taken
        /// later acquits it.
        ///
        /// **But never at once, and never through its deletion**, because a read can keep a key on
        /// the disk. Measured on .NET Framework 4.8: a key file a test held open, with every share,
        /// deletion among them, while its certificate was disposed was left behind three times of
        /// three, and none of three when nothing held it. A file read the moment its writer let
        /// go of it is read just as a certificate disposed straight after loading deletes it: of
        /// 20 keys made and deleted inside a `using`, 14 were left behind. Read 25 ms after it
        /// appeared, none of 41 was left behind, every file being gone by then. So a file is
        /// opened only once it has lived <see cref="Settle"/>, twice that, and again that long
        /// after each refusal while its writer still holds it: a key made and deleted inside a
        /// single call goes unread, which acquits nothing, and a key that outlives the moment is
        /// read. A file deleted during the millisecond it is read is still left behind, which is
        /// now a coincidence rather than the fate of every key a call makes and deletes.
        ///
        /// **A file holds its public key in the clear**, measured on the software key storage
        /// provider: both coordinates, back to back, after the key's name. So a key is found in a
        /// file by its two coordinates, and nothing has to open it through a provider that needs
        /// the file to still be there. `Crypto\RSA` is read as well and never holds such a key,
        /// since no legacy provider holds a key on P-256, which every key here is.
        /// `CertificateBlobTests` holds every run to this measurement, by finding the key of
        /// a certificate Windows was handed with its key file.
        ///
        /// **The watch closes once it has caught up, and not after a time.** It reports files in the
        /// order they appeared and reads each before it reports the next, so every file ahead keeps a
        /// key waiting, for 50 ms at least and up to two seconds while its writer holds it. Once it
        /// reports a marker made after the window, it has read every file made in the window.
        /// </remarks>
        public static Written WrittenDuring(Func<IEnumerable<ECPublicKeyParameters>> window)
        {
            var crypto = Paths.Join(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Crypto");
            var marker = Paths.Join(crypto, Marker + Guid.NewGuid().ToString("N"));
            var arrivals = new List<Arrival>();

            Directory.CreateDirectory(crypto);
            using (var caughtUp = new ManualResetEventSlim())
            using (var watcher = new FileSystemWatcher(crypto)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName,
                InternalBufferSize = 64 * 1024,
            })
            {
                watcher.Created += (sender, e) =>
                {
                    if (e.FullPath == marker)
                    {
                        caughtUp.Set();
                    }
                    else if (!caughtUp.IsSet && !Path.GetFileName(e.FullPath).StartsWith(Marker, StringComparison.Ordinal))
                    {
                        arrivals.Add(new Arrival(e.FullPath, ReadAsWritten(e.FullPath)));
                    }
                };

                // A watch that lost events may have lost the very file, so the attempt is not clean.
                watcher.Error += (sender, e) =>
                {
                    if (!caughtUp.IsSet)
                    {
                        arrivals.Add(new Arrival("the watch lost events: " + e.GetException().Message, null));
                    }
                };

                watcher.EnableRaisingEvents = true;

                var points = window().Select(Point).ToList();
                File.Create(marker, 1, FileOptions.DeleteOnClose).Dispose();
                if (!caughtUp.Wait(WatchPatience))
                {
                    return new Written(Array.Empty<string>(), new[] { "the watch did not catch up" });
                }

                return new Written(
                    arrivals.Where(arrival => arrival.Bytes != null
                                              && points.Any(point => Contains(arrival.Bytes, point)))
                        .Select(arrival => arrival.Path).ToArray(),
                    arrivals.Where(arrival => arrival.Bytes == null)
                        .Select(arrival => arrival.Path).ToArray());
            }
        }

        /// <summary>
        /// The start of every marker's name, so that a test run passes over the markers of another.
        /// </summary>
        private const string Marker = "KeePassGate.Tests.";

        /// <summary>
        /// The time the watch may take to catch up with the files ahead of the marker.
        /// </summary>
        private static readonly TimeSpan WatchPatience = TimeSpan.FromSeconds(30);

        /// <summary>The time a file is waited for while its writer holds it.</summary>
        private static readonly TimeSpan ReadPatience = TimeSpan.FromSeconds(2);

        /// <summary>
        /// The time a file has to have lived before it is opened, and the time from a refused open
        /// to the next: twice the 25 ms after which no key made and deleted inside a `using` was
        /// there to be read.
        /// </summary>
        private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(50);

        /// <summary>
        /// Reads a file once it has lived a moment and its writer has let go of it. Null if it went
        /// first.
        /// </summary>
        private static byte[] ReadAsWritten(string path)
        {
            var patience = System.Diagnostics.Stopwatch.StartNew();

            while (true)
            {
                Thread.Sleep(Settle);

                try
                {
                    using (var file = new FileStream(
                               path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var copy = new MemoryStream())
                    {
                        file.CopyTo(copy);
                        return copy.ToArray();
                    }
                }
                catch (Exception error) when (error is FileNotFoundException
                                              || error is DirectoryNotFoundException
                                              || error is UnauthorizedAccessException)
                {
                    // Gone, or going: a file whose deletion is pending refuses every open.
                    return null;
                }
                catch (IOException) when (patience.Elapsed < ReadPatience)
                {
                    // Still held by its writer, which shares it with nobody until it is written.
                }
                catch (IOException)
                {
                    return null;
                }
            }
        }

        private static bool Contains(byte[] bytes, byte[] point)
        {
            for (var start = 0; start + point.Length <= bytes.Length; start++)
            {
                var at = 0;
                while (at < point.Length && bytes[start + at] == point[at])
                {
                    at++;
                }

                if (at == point.Length)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A public key as a key file holds it: its two coordinates.
        /// </summary>
        private static byte[] Point(ECPublicKeyParameters key)
        {
            var q = key.Q.Normalize();
            return q.AffineXCoord.GetEncoded().Concat(q.AffineYCoord.GetEncoded()).ToArray();
        }

        /// <summary>A file the watch saw appear, and what it held when it could be read.</summary>
        private sealed class Arrival
        {
            public Arrival(string path, byte[] bytes)
            {
                Path = path;
                Bytes = bytes;
            }

            public string Path { get; }

            public byte[] Bytes { get; }
        }

        /// <summary>The files that appeared while a window ran.</summary>
        internal sealed class Written
        {
            public Written(string[] holding, string[] unread)
            {
                Holding = holding;
                Unread = unread;
            }

            /// <summary>The files holding a key the window answered.</summary>
            public string[] Holding { get; }

            /// <summary>
            /// The files that went before they could be read, and whatever the watch lost track of.
            /// </summary>
            public string[] Unread { get; }
        }
    }
}
