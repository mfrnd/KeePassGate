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
    /// **What appears, and both directories.** These are shared by the whole account, so a count
    /// changes when anything else on the machine creates or removes a key, and a test that compared
    /// counts failed while nothing was wrong. Watching only what appears leaves the far commoner
    /// case, something else tidying up its own key, unable to fail anything. And `Crypto\Keys` is
    /// CNG only: a regression that wrote through a legacy provider would land in `Crypto\RSA` and
    /// go unseen, so both are watched.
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
                "a key file appeared and went before it could be read, on every attempt: " +
                string.Join(", ", unread));
        }

        /// <summary>
        /// How many attempts in a row have to leave a file unread before the code is accused.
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
        /// </remarks>
        public static Written WrittenDuring(Func<IEnumerable<ECPublicKeyParameters>> window)
        {
            var arrivals = new List<Arrival>();
            var gate = new object();
            var watching = true;
            var reading = 0;
            var watchers = new List<FileSystemWatcher>();
            ECPublicKeyParameters[] keys;

            try
            {
                foreach (var watcher in Directories().Select(path => new FileSystemWatcher(path)
                         {
                             IncludeSubdirectories = true,
                             NotifyFilter = NotifyFilters.FileName,
                             InternalBufferSize = 64 * 1024,
                         }))
                {
                    watcher.Created += (sender, e) =>
                    {
                        var arrival = new Arrival(e.FullPath);
                        lock (gate)
                        {
                            if (!watching)
                            {
                                return;
                            }

                            // Recorded before it is read, so a file still being read when the
                            // window closes counts as unread rather than as nothing.
                            arrivals.Add(arrival);
                            reading++;
                        }

                        var bytes = ReadAsWritten(e.FullPath);
                        lock (gate)
                        {
                            arrival.Bytes = bytes;
                            reading--;
                            Monitor.PulseAll(gate);
                        }
                    };

                    // A watch that lost events may have lost the very file, so the attempt is not
                    // clean.
                    watcher.Error += (sender, e) =>
                    {
                        lock (gate)
                        {
                            if (watching)
                            {
                                arrivals.Add(new Arrival(
                                    "the watch lost events: " + e.GetException().Message));
                            }
                        }
                    };

                    watcher.EnableRaisingEvents = true;
                    watchers.Add(watcher);
                }

                keys = window().ToArray();
                Thread.Sleep(TimeSpan.FromMilliseconds(250));
            }
            finally
            {
                // codeql[cs/missed-using-statement] each in a list the `finally` disposes, which no `using` holds
                foreach (var watcher in watchers)
                {
                    watcher.Dispose();
                }
            }

            lock (gate)
            {
                watching = false;
                var patience = System.Diagnostics.Stopwatch.StartNew();
                while (reading > 0)
                {
                    var left = ReadPatience + Settle - patience.Elapsed;
                    if (left <= TimeSpan.Zero)
                    {
                        break;
                    }

                    Monitor.Wait(gate, left);
                }

                var points = keys.Select(Point).ToList();
                return new Written(
                    arrivals.Where(arrival => arrival.Bytes != null
                                              && points.Any(point => Contains(arrival.Bytes, point)))
                        .Select(arrival => arrival.Path).ToArray(),
                    arrivals.Where(arrival => arrival.Bytes == null)
                        .Select(arrival => arrival.Path).ToArray());
            }
        }

        /// <summary>
        /// How long a file is waited for while its writer holds it. A read still going when the
        /// window closes is waited for as long as it can last, this and a <see cref="Settle"/>.
        /// </summary>
        private static readonly TimeSpan ReadPatience = TimeSpan.FromSeconds(2);

        /// <summary>
        /// How long a file has to have lived before it is opened, and how long a refused open
        /// waits before the next: twice the 25 ms after which no key made and deleted inside a
        /// `using` was there to be read.
        /// </summary>
        private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(50);

        /// <summary>
        /// What a file holds once it has lived a moment and its writer has let go of it, or null if
        /// it went first.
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
            public Arrival(string path)
            {
                Path = path;
            }

            public string Path { get; }

            public byte[] Bytes { get; set; }
        }

        /// <summary>What appeared while a window ran.</summary>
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
            /// The files that went before they could be read, and any events the watch lost.
            /// </summary>
            public string[] Unread { get; }
        }

        /// <summary>Where this account's private keys are written, those of the two that exist.</summary>
        private static IEnumerable<string> Directories()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            foreach (var path in new[] { @"Microsoft\Crypto\Keys", @"Microsoft\Crypto\RSA" }
                         .Select(directory => Paths.Join(appData, directory))
                         .Where(Directory.Exists))
            {
                yield return path;
            }
        }
    }
}
