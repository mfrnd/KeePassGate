using System;
using System.Linq;
using System.Threading;
using KeePassGate.Spec;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// A store past its line compacted in a real KeePass by a client's own write, `STORE.md` §643
    /// and §656: no press, no dialog.
    /// </summary>
    /// <remarks>
    /// **What no other tier shows**: a client's write on KeePass's real thread, through the real
    /// writer and KeePass's own save, compacting a store seeded past its line before the file was
    /// opened, the log naming the compaction as made first by a write of the plugin's own, and the
    /// audit holding its `compacted` line with `automatic` `true` after the line of the
    /// certificate given up. Another client is served after it.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveAutoCompactTests
    {
        private LiveSession _session;
        private LiveReply _givenUp;
        private LiveReply _after;
        private bool _exited;
        private string _pluginLog;
        private string _audit;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(true);
            var keePass = _session.KeePass;

            using (var leaving = keePass.IssueClientCertificate("agent-fictitious"))
            using (var staying = keePass.IssueClientCertificate("agent-fictitious"))
            {
                keePass.Admit(leaving, "ops");
                keePass.Admit(staying, "ops");
                keePass.ChangeTheStore(database => LiveCompactTests.PastHalf(database, LiveCompactTests.Seeded));

                var driver = KeePassDriver.Start(keePass);
                LivePairingTests.WaitUntilServing(keePass, driver);

                _givenUp = LiveGateClient.Send(keePass.Port, keePass.NewGateName(), leaving, "DELETE", "/gate/certificate", null);
                _after = LiveGateClient.Get(keePass.Port, keePass.NewGateName(), staying, GateOperations.StatusPath);

                _exited = driver.ShutDown();
                TestContext.Out.WriteLine(driver.Diagnostics);
            }

            _pluginLog = keePass.ReadPluginLog();
            _audit = System.IO.File.Exists(keePass.AuditPath) ? System.IO.File.ReadAllText(keePass.AuditPath) : string.Empty;
            TestContext.Out.WriteLine("Plugin log:");
            TestContext.Out.WriteLine(_pluginLog);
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
        public void The_certificate_given_up_is_written()
        {
            Assert.That(_givenUp.Status, Is.InRange(200, 299), _givenUp.Failure ?? _givenUp.Body);
        }

        [Test]
        public void Its_write_compacted_the_store_first_and_the_log_names_it()
        {
            Assert.That(_pluginLog, Does.Contain("Compact store, made first by a write of the plugin's own, since the store reached 50% of its room"));
        }

        [Test]
        public void The_audit_holds_the_compaction_as_automatic_after_the_line_of_the_certificate_given_up()
        {
            var lines = _audit.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var compacted = Array.FindIndex(lines, line => line.Contains("\"decision\":\"compacted\""));
            Assert.That(compacted, Is.GreaterThan(0), _audit);
            Assert.That(lines[compacted], Does.Contain("\"automatic\":true"));
            Assert.That(lines.Take(compacted).Any(line => line.Contains("\"decision\":\"revoked\"")), Is.True, _audit);
        }

        [Test]
        public void The_other_certificate_is_served_after_it()
        {
            Assert.That(_after.Status, Is.EqualTo(200), _after.Failure ?? _after.Body);
        }

        [Test]
        public void KeePass_exited_cleanly()
        {
            Assert.That(_exited, Is.True, "KeePass did not exit cleanly after a client's write compacted the store.");
        }
    }
}
