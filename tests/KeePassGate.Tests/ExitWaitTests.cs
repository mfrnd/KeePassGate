using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using KeePassGate.Audit;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// What KeePass's exit waits for: the lines the audit and the log still have queued, both
    /// together for <see cref="PluginFiles.ExitWait"/> at most, and then the process is let end.
    /// </summary>
    /// <remarks>
    /// The operator's ruling of 2026-11-08. The writers are background threads, so that storage
    /// that does not answer never keeps KeePass's process alive or holds up a logoff, and the wait
    /// at the end of `Terminate` is what keeps the normal case from losing what KeePass recorded
    /// and logged as it closed.
    /// </remarks>
    [TestFixture]
    public sealed class ExitWaitTests
    {
        /// <summary>
        /// How long a test waits for a writer, or for a thread handing it a line, before it gives
        /// up on either: a minute, since below normal priority on a host whose cores other
        /// programs keep busy, a single call that touches the file can wait longer than ten
        /// seconds, `FINDINGS.md` section 26, and a wait that ends as it should costs a passing
        /// test nothing.
        /// </summary>
        private static readonly TimeSpan WriterWait = TimeSpan.FromMinutes(1);

        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                Directory.Delete(_directory, true);
            }
            catch (IOException)
            {
                // A file still open somewhere as the test ends, in a directory of this test's own.
            }
        }

        [Test]
        [NonParallelizable]
        public void Lines_still_queued_as_the_exit_s_wait_runs_out_do_not_hold_the_exit()
        {
            // Neither writer is let go. The audit's own writer is held inside a write, by the log
            // it reports the refused write to, and the log's writer inside its report of a write
            // of its own the file refused, by the trace it reports to. KeePass's thread then hands
            // a line to each. Alone, because the trace the log is held in belongs to the process.
            var auditPath = Paths.Join(_directory, "audit.jsonl");
            var logPath = Paths.Join(_directory, "plugin.log");
            using (var release = new ManualResetEventSlim(false))
            {
                Thread keePass = null;
                Func<bool> onKeePass = () => Thread.CurrentThread == keePass;

                var reporting = new HoldingLog(release);
                var audit = new JsonLinesAudit(auditPath, reporting, null, onKeePass);
                // codeql[cs/missed-using-statement] disposed in the exit's order, after the audit, and drained once disposed, which no `using` can do
                var log = new TraceGateLog(logPath);

                try
                {
                    // The file is let go before the writer is, so the writer finds it free.
                    using (new FileStream(auditPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                    {
                        audit.Record(Entry("readEntry"));
                        Assert.That(reporting.Holding.Wait(WriterWait), Is.True, "the audit's writer is held");
                    }

                    using (var held = Fakes.HeldTrace.Stalled(log, logPath))
                    {
                        try
                        {
                            keePass = new Thread(() =>
                            {
                                audit.Record(Entry("revokeCertificate"));
                                log.Info("stopped listening");
                            });
                            keePass.Start();
                            Assert.That(keePass.Join(WriterWait), Is.True, "KeePass's thread handed both over");

                            // As `Terminate` waits: the audit's writer told to end first, and the
                            // log's waited for in its own turn.
                            audit.Close();
                            var waited = Stopwatch.StartNew();
                            var written = PluginFiles.WaitForQueuedLines(TimeSpan.FromMilliseconds(300), audit.Drain, log.Drain);
                            waited.Stop();

                            Assert.That(written, Is.False, "the lines are still queued");
                            Assert.That(waited.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)), "and the exit was let go as its wait ran out");
                        }
                        finally
                        {
                            release.Set();
                            held.Release.Set();
                        }
                    }

                    Assert.That(PluginFiles.WaitForQueuedLines(WriterWait, audit.Drain, log.Drain), Is.True,
                        "once the files answer, the same wait finds everything written");
                    Assert.That(File.ReadAllText(auditPath), Does.Contain("revokeCertificate"));
                    Assert.That(File.ReadAllText(logPath), Does.Contain("stopped listening"));

                    // The audit's writer has ended, and the log's has not: a line logged after the
                    // exit's wait is still written.
                    log.Info("logged after the wait");
                    Assert.That(log.Drain(WriterWait), Is.True, "the log's writer is still running");
                    Assert.That(File.ReadAllText(logPath), Does.Contain("logged after the wait"));
                }
                finally
                {
                    // Whatever the test came to, so that no writer makes the directory again once
                    // the test's end has taken it away.
                    release.Set();
                    audit.Close();
                    audit.Drain(WriterWait);
                    log.Dispose();
                    log.Drain(WriterWait);
                }
            }
        }

        [Test]
        public void Lines_queued_on_a_disk_that_answers_are_all_written_before_the_exit_goes_on()
        {
            // As `Terminate` waits: the audit's writer told to end once it has written what it
            // holds, and both waited for together, within `PluginFiles.ExitWait`.
            var auditPath = Paths.Join(_directory, "audit.jsonl");
            var logPath = Paths.Join(_directory, "plugin.log");
            Thread keePass = null;
            Func<bool> onKeePass = () => Thread.CurrentThread == keePass;
            var audit = new JsonLinesAudit(auditPath, null, null, onKeePass);
            // codeql[cs/missed-using-statement] disposed in the exit's order, after the audit, and drained once disposed, which no `using` can do
            var log = new TraceGateLog(logPath);

            try
            {
                keePass = new Thread(() =>
                {
                    audit.Record(Entry("revokeCertificate"));
                    log.Info("stopped listening");
                });
                keePass.Start();
                keePass.Join();

                audit.Close();
                Assert.That(PluginFiles.WaitForQueuedLines(PluginFiles.ExitWait, audit.Drain, log.Drain), Is.True);
                Assert.That(File.ReadAllText(auditPath), Does.Contain("revokeCertificate"));
                Assert.That(File.ReadAllText(logPath), Does.Contain("stopped listening"));
            }
            finally
            {
                // Whatever the test came to, as above.
                audit.Close();
                audit.Drain(WriterWait);
                log.Dispose();
                log.Drain(WriterWait);
            }
        }

        [Test]
        [NonParallelizable]
        public void A_wait_the_audit_spends_whole_leaves_the_log_s_writer_at_normal_priority()
        {
            // The audit's writer is held inside its report of a refused write, so its turn takes
            // the whole of the exit's wait and the log is never waited for. The log's writer is
            // then still at normal priority, as it always is, rather than left to wait below it
            // on a busy host, and a line logged after the wait is written. Alone, because the
            // trace the log's writer is found through belongs to the process.
            var auditPath = Paths.Join(_directory, "audit.jsonl");
            var logPath = Paths.Join(_directory, "plugin.log");
            using (var release = new ManualResetEventSlim(false))
            {
                var reporting = new HoldingLog(release);
                var audit = new JsonLinesAudit(auditPath, reporting);
                // codeql[cs/missed-using-statement] disposed in the exit's order, after the audit, and drained once disposed, which no `using` can do
                var log = new TraceGateLog(logPath);

                try
                {
                    Thread writer;
                    using (var held = Fakes.HeldTrace.Stalled(log, logPath))
                    {
                        writer = held.Reporter;
                        held.Release.Set();
                    }

                    Assert.That(log.Drain(WriterWait), Is.True, "the log wrote what it held");

                    using (new FileStream(auditPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                    {
                        audit.Record(Entry("readEntry"));
                        Assert.That(reporting.Holding.Wait(WriterWait), Is.True, "the audit's writer is held");
                    }

                    audit.Close();
                    Assert.That(
                        PluginFiles.WaitForQueuedLines(TimeSpan.FromMilliseconds(300), audit.Drain, log.Drain),
                        Is.False,
                        "the audit's turn took the whole wait");

                    var lowered = SpinWait.SpinUntil(
                        () => writer.Priority != ThreadPriority.Normal, TimeSpan.FromMilliseconds(500));
                    Assert.That(lowered, Is.False, "the log's writer waits for work at normal priority");

                    log.Info("logged after the wait");
                    Assert.That(log.Drain(WriterWait), Is.True, "the log's writer is still running");
                    Assert.That(File.ReadAllText(logPath), Does.Contain("logged after the wait"));
                }
                finally
                {
                    // Whatever the test came to, as above.
                    release.Set();
                    audit.Close();
                    audit.Drain(WriterWait);
                    log.Dispose();
                    log.Drain(WriterWait);
                }
            }
        }

        private static AuditEntry Entry(string operationId)
        {
            return new AuditEntry(
                DateTimeOffset.UtcNow, "d1e2f3", "9f86d081", "c0ffee11", operationId, "7b1c", "3a9f", true, "why");
        }

        /// <summary>A log whose first error is not answered until the test lets it go.</summary>
        private sealed class HoldingLog : IGateLog
        {
            private readonly ManualResetEventSlim _release;
            private int _errors;

            public HoldingLog(ManualResetEventSlim release)
            {
                _release = release;
            }

            public ManualResetEventSlim Holding { get; } = new ManualResetEventSlim(false);

            public void Info(string message)
            {
            }

            public void Warn(string message)
            {
            }

            public void Error(string message, Exception error)
            {
                if (Interlocked.Increment(ref _errors) == 1)
                {
                    Holding.Set();
                    _release.Wait(TimeSpan.FromSeconds(30));
                }
            }

            public void Unexpected(string message, Exception error)
            {
            }
        }
    }
}
