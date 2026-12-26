using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KeePassGate.Gate;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// KeePass's lock after global user inactivity, falling due while two clients write without a
    /// pause.
    /// </summary>
    /// <remarks>
    /// KeePass compares its deadline once a second and not inside a save. Two clients whose saves
    /// follow each other leave it hardly a moment outside of a save, so the deadline passed without
    /// a lock for as long as they went on. The gate answers `locked` from the deadline on, which
    /// leaves KeePass the moment it needs.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveLockUnderLoadTests
    {
        private const int LockAfterSeconds = 10;
        private const int Writers = 2;

        /// <summary>The flag of a mouse that moved.</summary>
        private const int Moved = 0x0001;

        /// <summary>How long deriving the key takes, which is most of each save.</summary>
        private static readonly TimeSpan KeyDerivation = TimeSpan.FromSeconds(1);

        /// <summary>The deadline, a save under way as it passes, KeePass's next check, and room for a slow runner.</summary>
        private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(LockAfterSeconds + 10);

        private static readonly string CreatePath = "/groups/" + ThrowawayKeePass.AutomationUuid + "/entries";

        private LiveSession _session;
        private bool _locked;
        private int _landed;
        private string[] _refusals;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(true);
            var keePass = _session.KeePass;

            keePass.FillWithInventedContent();
            keePass.Grant(("agent", "CRUSDLA"));
            keePass.LockAfterGlobalInactivity(LockAfterSeconds);

            using (var admitted = keePass.IssueClientCertificate("agent-fictitious"))
            {
                keePass.Admit(admitted, "agent");

                // Read before the key derivation is made long, since reading the authority opens
                // the file.
                byte[] gateKey;
                using (var reading = keePass.ReadAuthority())
                {
                    gateKey = (byte[])reading.Material.SniKey.Clone();
                }

                keePass.DeriveTheKeyFor(KeyDerivation);

                var driver = KeePassDriver.Start(keePass);
                LiveApiTests.WaitUntilServing(keePass, keePass.Process);

                var refusals = new System.Collections.Concurrent.ConcurrentQueue<string>();
                using (var stop = new CancellationTokenSource())
                {
                    var writers = Enumerable.Range(0, Writers).Select(n => Task.Run(() =>
                    {
                        while (!stop.IsCancellationRequested)
                        {
                            var reply = LiveGateClient.Send(
                                keePass.Port, SniName.For(gateKey), admitted, "POST", CreatePath, Bodies.Of(("Title", "Invented")));
                            if (reply.Answered && reply.Status == 201)
                            {
                                Interlocked.Increment(ref _landed);
                                continue;
                            }

                            refusals.Enqueue(reply.Failure ?? reply.Body);

                            // As a client that comes back later does, `Retry-After`.
                            stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(1));
                        }
                    })).ToArray();

                    // The last input Windows sees, which the deadline counts from.
                    var screen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                    TestNativeMethods.SetPhysicalCursorPos(screen.Right - 1, screen.Bottom - 1);
                    TestNativeMethods.mouse_event(Moved, 1, 1, 0, UIntPtr.Zero);

                    var until = DateTime.UtcNow + LockTimeout;
                    while (!_locked && DateTime.UtcNow < until)
                    {
                        Thread.Sleep(100);
                        _locked = LiveRules.Title(driver).Contains("[Locked]");
                    }

                    stop.Cancel();
                    Task.WaitAll(writers, TimeSpan.FromSeconds(60));
                }

                _refusals = refusals.ToArray();
                driver.ShutDown();
                TestContext.Out.WriteLine(driver.Diagnostics);
            }

            TestContext.Out.WriteLine(_landed + " writes landed; refused: " + string.Join(" | ", _refusals));
            TestContext.Out.WriteLine(keePass.ReadPluginLog());
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            if (_session != null)
            {
                _session.Dispose();
            }
        }

        [Test]
        public void KeePass_locks_at_its_deadline_though_the_writes_go_on()
        {
            Assume.That(_landed, Is.Positive, "the clients never wrote: " + string.Join(" | ", _refusals));
            Assert.That(_locked, Is.True, "KeePass was still open " + LockTimeout.TotalSeconds + " s after the last input");
        }
    }
}
