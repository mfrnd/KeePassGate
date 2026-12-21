using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using KeePassGate.Audit;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    [TestFixture]
    public sealed class GateLogFormatTests
    {
        private static readonly DateTime Stamp = new DateTime(2026, 3, 4, 5, 6, 7, 89, DateTimeKind.Utc);

        [Test]
        public void A_line_leads_with_the_time_the_prefix_and_the_level()
        {
            var line = GateLogFormat.Line(Stamp, GateLogFormat.InfoLevel, "started", null);

            Assert.That(line, Is.EqualTo("2026-03-04T05:06:07.089Z KPG INFO started"));
        }

        [Test]
        public void An_exception_is_folded_onto_the_same_line()
        {
            var line = GateLogFormat.Line(Stamp, GateLogFormat.ErrorLevel, "attach failed",
                new InvalidOperationException("no tab control"));

            Assert.That(line, Does.StartWith("2026-03-04T05:06:07.089Z KPG ERROR attach failed | "));
            Assert.That(line, Does.Contain("InvalidOperationException"));
            Assert.That(line, Does.Not.Contain("\n"));
            Assert.That(line, Does.Not.Contain("\r"));
        }

        [Test]
        public void A_message_carrying_line_breaks_stays_one_line()
        {
            var line = GateLogFormat.Line(Stamp, GateLogFormat.WarnLevel, "first\r\nsecond\nthird\rfourth", null);

            Assert.That(line, Does.Not.Contain("\n"));
            Assert.That(line, Does.Not.Contain("\r"));
            Assert.That(line, Does.Contain("first | second third fourth"));
        }

        [TestCase(null)]
        [TestCase("")]
        public void An_empty_message_is_formatted_rather_than_refused(string message)
        {
            Assert.That(GateLogFormat.Line(Stamp, GateLogFormat.InfoLevel, message, null),
                Is.EqualTo("2026-03-04T05:06:07.089Z KPG INFO "));
        }

        [Test]
        public void The_format_is_invariant_of_the_current_culture()
        {
            var culture = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    new System.Globalization.CultureInfo("de-DE");

                Assert.That(GateLogFormat.Line(Stamp, GateLogFormat.InfoLevel, "started", null),
                    Is.EqualTo("2026-03-04T05:06:07.089Z KPG INFO started"));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = culture;
            }
        }
    }

    // Alone, because `Trace.Listeners` belongs to the process and the lines reaching it are counted
    // exactly.
    [TestFixture]
    [NonParallelizable]
    public sealed class TraceGateLogTests
    {
        /// <summary>
        /// How long a test waits for the log's writer, or for a thread logging a line, before it
        /// gives up on either: a minute, since a wait that ends as it should costs a passing test
        /// nothing, and a shorter wait would fail a test on a host that is merely busy.
        /// </summary>
        private static readonly TimeSpan WriterWait = TimeSpan.FromMinutes(1);

        private sealed class CapturingListener : TraceListener
        {
            public System.Collections.Generic.List<string> Lines { get; } = new System.Collections.Generic.List<string>();

            public override void Write(string message)
            {
                Lines.Add(message);
            }

            public override void WriteLine(string message)
            {
                Lines.Add(message);
            }
        }

        private CapturingListener _listener;
        private string _directory;
        private System.Collections.Generic.List<TraceGateLog> _opened;

        [SetUp]
        public void SetUp()
        {
            _listener = new CapturingListener();
            Trace.Listeners.Add(_listener);
            _directory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _opened = new System.Collections.Generic.List<TraceGateLog>();
        }

        [TearDown]
        public void TearDown()
        {
            // Every log the test opened has written what it was handed, and its writer has ended,
            // before its directory goes: no writer makes the directory again after it has gone,
            // and no test leaves a writer waiting for the rest of the run.
            foreach (var log in _opened)
            {
                log.Dispose();
                log.Drain(WriterWait);
            }

            Trace.Listeners.Remove(_listener);
            try
            {
                Directory.Delete(_directory, true);
            }
            catch (IOException)
            {
                // A log file still open somewhere as the test ends. The directory is named for
                // this test alone, under the temporary folder, so a leftover is in no other test's way.
            }
        }

        /// <summary>The log at this path, which the test's end disposes and waits for.</summary>
        private TraceGateLog Opened(string path)
        {
            return Opened(path, null);
        }

        /// <summary>The same, by this clock.</summary>
        private TraceGateLog Opened(string path, Func<DateTime> clock)
        {
            var log = new TraceGateLog(path, clock);
            _opened.Add(log);
            return log;
        }

        /// <summary>
        /// Returns once every line the log was handed is written, which is when the file can be
        /// read for them.
        /// </summary>
        private static void Written(TraceGateLog log)
        {
            Assert.That(log.Drain(WriterWait), Is.True, "the log did not write what it was handed");
        }

        /// <summary>
        /// Runs <paramref name="work"/> on a thread of its own, which ends with the test run
        /// however the test ends, and answers whether it came back within the wait.
        /// </summary>
        private static bool Returned(Action work)
        {
            var thread = new System.Threading.Thread(() => work()) { IsBackground = true };
            thread.Start();
            return thread.Join(WriterWait);
        }

        /// <summary>What a flood's thread is called, which is how its clock knows it.</summary>
        private const string FloodThread = "flood";

        /// <summary>What the trace is told as a run of drops begins.</summary>
        private const string DropReport = "log file behind by more than its queue holds";

        /// <summary>
        /// A clock that reads a second later each time a flood's thread reads it, from a second
        /// after <paramref name="start"/>, and the time of day on every other thread, so that the
        /// first line dropped and the last are told apart.
        /// </summary>
        private static Func<DateTime> FloodClock(DateTime start)
        {
            var read = 0;
            return () => System.Threading.Thread.CurrentThread.Name == FloodThread
                ? start.AddSeconds(System.Threading.Interlocked.Increment(ref read))
                : DateTime.UtcNow;
        }

        /// <summary>
        /// Logs this many lines, `line 0` on, on a flood's thread, which ends with the test run
        /// however the test ends, and answers whether it came back within the wait.
        /// </summary>
        private static bool Flooded(TraceGateLog log, int lines)
        {
            var flood = new System.Threading.Thread(() =>
            {
                for (var i = 0; i < lines; i++)
                {
                    log.Info("line " + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            })
            {
                IsBackground = true,
                Name = FloodThread,
            };
            flood.Start();
            return flood.Join(WriterWait);
        }

        /// <summary>
        /// How many lines the queue holds behind the line the log is held writing, which counts
        /// against the bound until it is written.
        /// </summary>
        private const int Behind = TraceGateLog.QueueBound - 1;

        /// <summary>
        /// Holds the log inside its report of a refused write, floods it with this many lines, and
        /// keeps the file refused while the writer goes through every line it queued, so that none
        /// of them reaches the file; then lets the file go.
        /// </summary>
        private static void RefusedThroughAFlood(TraceGateLog log, string path, int lines)
        {
            using (var held = Fakes.HeldTrace.Stalled(log, path))
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.That(Flooded(log, lines), Is.True, "a line past the bound waited for room");
                held.Release.Set();
                Assert.That(log.Drain(WriterWait), Is.True, "the writer went through the queue");
            }
        }

        /// <summary>
        /// The line counting this many lines dropped, more than one, from a flood by
        /// <see cref="FloodClock"/> from <paramref name="start"/>, behind a line the log is held
        /// writing and past a queue that held its bound: stamped with the last line dropped, and
        /// naming the first.
        /// </summary>
        private static string Counted(int dropped, DateTime start)
        {
            return GateLogFormat.Line(
                start.AddSeconds(Behind + dropped),
                GateLogFormat.WarnLevel,
                "the log file fell behind by more than its queue holds, so " +
                dropped.ToString(System.Globalization.CultureInfo.InvariantCulture) + " lines logged from " +
                Moments.Log(start.AddSeconds(Behind + 1)) + " on are not in it",
                null);
        }

        [Test]
        public void Every_level_reaches_the_trace_listeners()
        {
            // No file, because the one a log with nothing named writes to is this account's own.
            var log = Opened(null);

            log.Info("one");
            log.Warn("two");
            log.Error("three", new InvalidOperationException("boom"));

            Assert.That(_listener.Lines.Count(l => l.Contains("KPG INFO one")), Is.EqualTo(1));
            Assert.That(_listener.Lines.Count(l => l.Contains("KPG WARN two")), Is.EqualTo(1));
            Assert.That(_listener.Lines.Count(l => l.Contains("KPG ERROR three")), Is.EqualTo(1));
        }

        [Test]
        public void A_named_file_receives_one_line_per_event()
        {
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);

            log.Info("one");
            log.Warn("two");
            Written(log);

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(2));
            Assert.That(lines[0], Does.Contain("KPG INFO one"));
            Assert.That(lines[1], Does.Contain("KPG WARN two"));
        }

        [Test]
        public void A_second_log_appends_rather_than_truncates()
        {
            var path = Paths.Join(_directory, "gate.log");
            var first = Opened(path);
            first.Info("first run");
            Written(first);
            var second = Opened(path);
            second.Info("second run");
            Written(second);

            Assert.That(File.ReadAllLines(path).Length, Is.EqualTo(2));
        }

        [Test]
        public void The_file_can_be_read_while_the_plugin_is_still_writing_it()
        {
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);
            log.Info("first");
            Written(log);

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                log.Info("second");
                Written(log);

                Assert.That(Shared(path), Does.Contain("KPG INFO second"), "written while a reader holds the file");
            }

            Assert.That(_listener.Lines.Any(l => l.Contains("log file not written")), Is.False);
        }

        [Test]
        public void A_file_that_cannot_be_written_does_not_stop_the_plugin()
        {
            // A file where the directory would have to be, which no write can get past.
            var blocker = Paths.Join(_directory, "not-a-directory");
            File.WriteAllText(blocker, string.Empty);
            var log = Opened(Paths.Join(blocker, "gate.log"));

            Assert.DoesNotThrow(() => log.Info("one"));
            Assert.DoesNotThrow(() => log.Info("two"));
            Written(log);

            Assert.That(_listener.Lines.Any(l => l.Contains("log file not written")), Is.True);
            // Reported once for as long as it lasts, rather than once a line.
            Assert.That(_listener.Lines.Count(l => l.Contains("log file not written")), Is.EqualTo(1));
        }

        [Test]
        public void No_thread_waits_for_a_file_that_does_not_answer()
        {
            // The operator's ruling of 2026-12-21. Each thread wrote its own line in place, under
            // a lock of the log's, so a write the storage did not answer held every thread logging
            // a line behind it, the accept thread among them, and KeePass's thread and a read hold
            // alone handed theirs over. Here the log is held inside its report of a write the file
            // refused, as storage that stops answering holds it inside a write, and a line logged
            // on each of three threads in turn comes back at once.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);

            using (var held = Fakes.HeldTrace.Stalled(log, path))
            {
                Assert.That(Returned(() => log.Info("from KeePass")), Is.True, "KeePass's thread waited for the log");
                Assert.That(Returned(() => log.Info("from a connection")), Is.True, "a connection waited for the log");
                Assert.That(Returned(() => log.Warn("from the accept thread")), Is.True, "the accept thread waited for the log");
                held.Release.Set();
            }

            Written(log);
            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(4), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Does.Contain("KPG WARN the log file is being written again, and 1 line"));
            Assert.That(lines[1], Does.Contain("KPG INFO from KeePass"));
            Assert.That(lines[2], Does.Contain("KPG INFO from a connection"));
            Assert.That(lines[3], Does.Contain("KPG WARN from the accept thread"));
        }

        [Test]
        public void Lines_past_the_bound_are_dropped_and_counted_in_the_file_once_it_answers()
        {
            // Nothing waits for room, so a queue that cannot be written has to stop somewhere. The
            // lines past the bound reach the trace alone, and the file is told how many and since
            // when, on a single line after the last line it was given before them. The flood reads
            // a clock a second apart, so the first line dropped and the last are told apart.
            var path = Paths.Join(_directory, "gate.log");
            var start = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
            var log = Opened(path, FloodClock(start));
            const int dropped = 10;

            using (var held = Fakes.HeldTrace.Stalled(log, path))
            {
                Assert.That(Flooded(log, Behind + dropped), Is.True, "a line past the bound waited for room");
                held.Release.Set();
            }

            Written(log);
            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(Behind + 2), "every line queued, and a line counting the rest");
            Assert.That(lines[0], Does.Contain("KPG WARN the log file is being written again, and 1 line"));
            Assert.That(lines[Behind], Does.EndWith(
                "KPG INFO line " + (Behind - 1).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(lines[Behind + 1], Is.EqualTo(Counted(dropped, start)),
                "stamped as the last line dropped, and naming the first");

            var last = "KPG INFO line " + (Behind + dropped - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(_listener.Lines.Count(l => l.EndsWith(last, StringComparison.Ordinal)), Is.EqualTo(1),
                "a line dropped still reaches the trace");
            Assert.That(_listener.Lines.Count(l => l.Contains(DropReport)), Is.EqualTo(1),
                "and the trace is told once as the drops begin");
        }

        [Test]
        public void A_count_whose_line_the_file_refused_is_written_ahead_of_the_next_line_it_takes()
        {
            // The line queued last before the drops carries their count, and here the file refuses
            // it, as it refuses every line the queue held. The count waits for the next line the
            // file takes and goes in ahead of it, and ahead of the line naming the lines not
            // written, since every line it counts was handed over before both.
            var path = Paths.Join(_directory, "gate.log");
            var start = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
            var log = Opened(path, FloodClock(start));
            const int dropped = 10;

            RefusedThroughAFlood(log, path, Behind + dropped);
            log.Info("after the stall");
            Written(log);

            // Not written: the line held and every line queued behind it.
            var refused = Behind + 1;
            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(3), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Is.EqualTo(Counted(dropped, start)), "the count carried, first");
            Assert.That(lines[1], Does.EndWith(
                "KPG WARN the log file is being written again, and " +
                refused.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                " lines written while it could not be are not in it"));
            Assert.That(lines[2], Does.EndWith("KPG INFO after the stall"));
        }

        [Test]
        public void A_write_the_file_refuses_leaves_nothing_for_the_stream_to_write_as_it_is_disposed()
        {
            // A text far shorter than a stream's default buffer, refused by a byte-range lock that
            // goes before the stream is disposed. Written and flushed through the default buffer,
            // the disposal writes it after all, so that a log counting its line as missed would
            // count a line the file holds. Through the stream the log writes with, nothing is left
            // for the disposal to write.
            Assert.That(
                GrowthAfterARefusedWrite(path => new FileStream(
                    path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)),
                Is.EqualTo(RefusedText.Length),
                "the default buffer no longer writes a refused text as it is disposed");
            Assert.That(GrowthAfterARefusedWrite(TraceGateLog.Appending), Is.Zero,
                "the log's stream wrote a refused text as it was disposed");
        }

        /// <summary>The text <see cref="GrowthAfterARefusedWrite"/> writes.</summary>
        private static readonly byte[] RefusedText =
            new System.Text.UTF8Encoding(false).GetBytes("a line the file refuses" + Environment.NewLine);

        /// <summary>
        /// How many bytes a file grows by when a stream from <paramref name="open"/> writes and
        /// flushes <see cref="RefusedText"/> while another handle holds a byte-range lock on the
        /// end of the file, and the lock goes before the stream is disposed.
        /// </summary>
        private long GrowthAfterARefusedWrite(Func<string, FileStream> open)
        {
            const long locked = 1 << 20;
            var path = Paths.Join(_directory, Guid.NewGuid().ToString("N") + ".log");
            File.WriteAllText(path, "a line already there" + Environment.NewLine);
            var before = new FileInfo(path).Length;

            using (var stream = open(path))
            using (var locker = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
            {
                locker.Lock(before, locked);
                Assert.That(
                    () =>
                    {
                        stream.Write(RefusedText, 0, RefusedText.Length);
                        stream.Flush();
                    },
                    Throws.InstanceOf<IOException>(),
                    "the lock did not refuse the text");
                locker.Unlock(before, locked);
            }

            return new FileInfo(path).Length - before;
        }

        [Test]
        public void A_count_carried_past_the_file_being_set_aside_goes_into_the_new_file()
        {
            // A count goes into the file in the same append as its line, so setting the file aside
            // never parts the two. A count carried past a line the file refused goes wherever the
            // next line the file takes goes, and here the file is due to be set aside as it comes.
            var path = Paths.Join(_directory, "gate.log");
            Grow(path, TraceGateLog.RollAt + 1);
            var start = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
            var log = Opened(path, FloodClock(start));
            const int dropped = 10;

            RefusedThroughAFlood(log, path, Behind + dropped);
            log.Info("after the stall");
            Written(log);

            Assert.That(new FileInfo(path + ".1").Length, Is.EqualTo(TraceGateLog.RollAt + 1),
                "the old file set aside as it was");
            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(3), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Is.EqualTo(Counted(dropped, start)), "the count carried into the new file");
            Assert.That(lines[2], Does.EndWith("KPG INFO after the stall"));
        }

        [Test]
        public void A_run_of_drops_is_reported_once_and_the_next_run_once_again()
        {
            // Whether a drop is the first since the writer last had nothing left to write is
            // decided under the writer's own lock, so a run is reported once however the writer
            // and the callers interleave, and a run after the writer has caught up is reported
            // again. Each run is a single line past the bound.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path, FloodClock(new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc)));

            RefusedThroughAFlood(log, path, Behind + 1);
            log.Info("between the runs");
            Written(log);
            Assert.That(_listener.Lines.Count(l => l.Contains(DropReport)), Is.EqualTo(1), "the first run");

            RefusedThroughAFlood(log, path, Behind + 1);
            log.Info("after the runs");
            Written(log);
            Assert.That(_listener.Lines.Count(l => l.Contains(DropReport)), Is.EqualTo(2), "and the second");

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(6), string.Join(Environment.NewLine, lines));
            Assert.That(lines.Count(l => l.Contains("so 1 line logged from ")), Is.EqualTo(2), "a count for each run");
        }

        [Test]
        public void Lines_reach_the_file_in_the_order_they_were_handed_over_whichever_thread_handed_them_over()
        {
            // One queue and one writer. In turn, a thread each, which is the order across threads;
            // and at once, four threads of a hundred lines each, which is each thread's own order.
            // All of it while the log is held, so that every line waits in the queue.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);
            const int threads = 4;
            const int each = 100;

            using (var held = Fakes.HeldTrace.Stalled(log, path))
            {
                for (var i = 0; i < 10; i++)
                {
                    var turn = i;
                    Assert.That(Returned(() => log.Info("turn " + turn.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                        Is.True, "a line in turn waited for the log");
                }

                var at = Enumerable.Range(0, threads)
                    .Select(t => new System.Threading.Thread(() =>
                    {
                        for (var n = 0; n < each; n++)
                        {
                            log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "thread {0} line {1}", t, n));
                        }
                    })
                    {
                        IsBackground = true,
                    })
                    .ToList();
                at.ForEach(t => t.Start());
                Assert.That(at.All(t => t.Join(WriterWait)), Is.True, "a line at once waited for the log");
                held.Release.Set();
            }

            Written(log);
            var lines = File.ReadAllLines(path).Skip(1).ToList();
            Assert.That(lines.Take(10).Select(l => l.Substring(l.IndexOf("turn ", StringComparison.Ordinal))),
                Is.EqualTo(Enumerable.Range(0, 10).Select(i => "turn " + i.ToString(System.Globalization.CultureInfo.InvariantCulture))));
            for (var t = 0; t < threads; t++)
            {
                var prefix = "thread " + t.ToString(System.Globalization.CultureInfo.InvariantCulture) + " line ";
                var own = lines.Skip(10).Where(l => l.Contains(prefix))
                    .Select(l => int.Parse(l.Substring(l.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length), System.Globalization.CultureInfo.InvariantCulture));
                Assert.That(own, Is.EqualTo(Enumerable.Range(0, each)), "thread " + t + "'s own lines in its own order");
            }
        }

        [Test]
        public void The_exit_s_wait_is_bounded_and_leaves_the_log_writing()
        {
            // As `Terminate` waits for the log: within a bound, which a log held inside a write
            // runs out. Let go, it writes what it was handed, and it goes on writing what it is
            // handed after that, since the plugin never ends its log's writer: a line logged after
            // the wait, such as the audit's statement that a decision went unrecorded, still
            // reaches the file.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);
            bool written;
            TimeSpan spent;

            using (var held = Fakes.HeldTrace.Stalled(log, path))
            {
                Assert.That(Returned(() => log.Info("stopped listening")), Is.True, "the line waited for the log");

                var waited = Stopwatch.StartNew();
                written = log.Drain(TimeSpan.FromMilliseconds(300));
                waited.Stop();
                spent = waited.Elapsed;
                held.Release.Set();
            }

            Assert.That(written, Is.False, "the log is held inside a write");
            Assert.That(spent, Is.LessThan(TimeSpan.FromSeconds(2)), "and the wait ran out as it should");
            Written(log);
            Assert.That(File.ReadAllText(path), Does.Contain("KPG INFO stopped listening"));

            log.Info("after the wait");
            Written(log);
            Assert.That(File.ReadAllText(path), Does.Contain("KPG INFO after the wait"), "logged after the wait");
        }

        [Test]
        public void The_writer_writes_and_waits_for_work_at_normal_priority()
        {
            // Unlike the audit's writer, `LineWriter`: the log's never lowers itself, so on a busy
            // host it is not left behind other programs at every file call, and the exit's wait is
            // never spent on a writer the scheduler has not run. It reports to the trace at normal
            // priority, writes the lines the file takes after that, and waits for more, all
            // without leaving it.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);
            System.Threading.Thread writer;

            using (var held = Fakes.HeldTrace.Stalled(log, path))
            {
                writer = held.Reporter;
                Assert.That(held.ReportedAt, Is.EqualTo(System.Threading.ThreadPriority.Normal), "the trace was told at normal priority");
                held.Release.Set();
            }

            log.Info("written once the file answers");
            Written(log);
            Assert.That(File.ReadAllText(path), Does.Contain("KPG INFO written once the file answers"));
            var lowered = System.Threading.SpinWait.SpinUntil(
                () => writer.Priority != System.Threading.ThreadPriority.Normal, TimeSpan.FromMilliseconds(500));
            Assert.That(lowered, Is.False, "and the writer, with nothing left to write, waits at normal priority");
        }

        /// <summary>What the file holds, read sharing writing so that the log's writer is not refused.</summary>
        private static string Shared(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException)
            {
                return string.Empty;
            }
        }

        [Test]
        public void A_file_that_could_not_be_written_for_a_while_is_written_again_with_what_it_missed()
        {
            // A program reading the log without letting anybody write to it stops every line for
            // exactly as long as it holds the file, and then the next one works. Given up on after
            // the first failure, the file took nothing more for the rest of the session.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);
            log.Info("before");
            Written(log);

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                log.Info("while held");
                log.Info("still held");
                Written(log);
            }

            log.Info("after");
            Written(log);

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(3), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Does.Contain("KPG INFO before"));
            Assert.That(lines[1], Does.Contain("KPG WARN the log file is being written again, and 2 lines"));
            Assert.That(lines[2], Does.Contain("KPG INFO after"));
            Assert.That(_listener.Lines.Count(l => l.Contains("log file not written")), Is.EqualTo(1),
                "the trace is told once as the failure begins");
        }

        [TestCase("2026-12-22 09:00:00.000Z KPG INFO a line cut sho")]
        [TestCase("2026-12-22 09:00:00.000Z KPG INFO a whole line\r\n")]
        public void A_pass_after_a_write_that_failed_starts_on_a_line_of_its_own(string left)
        {
            // A single write that fails part way, which a share can do, can leave the start of its
            // text in the file. So the pass after it begins with a line break where the file ends
            // partway through a line, and only there. What the failed write left is written here
            // through the handle holding the file.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);

            using (var held = new FileStream(
                       path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read))
            {
                log.Info("while held");
                Written(log);
                var bytes = new System.Text.UTF8Encoding(false).GetBytes(left);
                held.Write(bytes, 0, bytes.Length);
            }

            log.Info("after");
            Written(log);

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(3), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Is.EqualTo(left.TrimEnd('\r', '\n')),
                "what the failed write left");
            Assert.That(
                lines[1], Does.Contain("KPG WARN the log file is being written again, and 1 line"),
                "and the pass after it, on a line of its own");
            Assert.That(lines[2], Does.EndWith("KPG INFO after"));
        }

        [TestCase("2026-12-22 09:00:00.000Z KPG INFO a line cut sho")]
        [TestCase("2026-12-22 09:00:00.000Z KPG INFO a whole line\r\n")]
        public void The_first_pass_since_the_log_opened_starts_on_a_line_of_its_own(string left)
        {
            // A KeePass that ended in the middle of a write can have left the start of its text in
            // the file, so the first pass of the next begins with a line break where the file ends
            // partway through a line, and only there.
            var path = Paths.Join(_directory, "gate.log");
            File.WriteAllText(path, left);
            var log = Opened(path);

            log.Info("first");
            Written(log);

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(2), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Is.EqualTo(left.TrimEnd('\r', '\n')), "what the last session left");
            Assert.That(lines[1], Does.EndWith("KPG INFO first"),
                "and the first pass of this one, on a line of its own");
        }

        [Test]
        public void A_pass_after_a_write_that_failed_starts_with_a_line_break_where_the_file_cannot_be_read()
        {
            // Whether the failed write left part of a line cannot be told, so the pass after it
            // begins with a line break anyway: an empty line costs a reader less than a line joined
            // onto part of another. The file is first held so that the write fails, then held by a
            // handle that shares it for writing and not for reading, which lets the log append and
            // keeps the pass from reading how the file ends.
            var path = Paths.Join(_directory, "gate.log");
            File.WriteAllText(path, string.Empty);
            var log = Opened(path);

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                log.Info("while held");
                Written(log);
            }

            using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Write))
            {
                log.Info("after");
                Written(log);
            }

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(3), string.Join(Environment.NewLine, lines));
            Assert.That(lines[0], Is.Empty, "the line break a file that cannot be read is given");
            Assert.That(lines[1], Does.Contain("KPG WARN the log file is being written again, and 1 line"));
            Assert.That(lines[2], Does.EndWith("KPG INFO after"));
        }

        [Test]
        public void The_first_pass_since_the_log_opened_adds_no_line_break_where_the_file_cannot_be_read()
        {
            // Nothing points to anything having been left as the log opens, and a file that
            // cannot be read at every start would gain an empty line at every start. The file is
            // held by a handle that shares it for writing and not for reading.
            var path = Paths.Join(_directory, "gate.log");
            File.WriteAllText(path, "2026-12-22 09:00:00.000Z KPG INFO a whole line\r\n");

            using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Write))
            {
                var log = Opened(path);
                log.Info("first");
                Written(log);
            }

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(2), string.Join(Environment.NewLine, lines));
            Assert.That(lines[1], Does.EndWith("KPG INFO first"), "with no empty line before it");
        }

        [Test]
        public void A_pass_after_a_write_that_landed_does_not_look_for_part_of_a_line()
        {
            // Each call that touches the file costs the writer a wait, so only the first pass since
            // the log opened and a pass after a write that failed look at how the file ends. Here
            // part of a line is left after the first pass has landed, by a writer that is not the
            // log's, and the next pass goes on straight after it, as a pass that does not look
            // writes.
            var path = Paths.Join(_directory, "gate.log");
            var log = Opened(path);

            log.Info("first");
            Written(log);
            File.AppendAllText(path, "left by another writer");
            log.Info("second");
            Written(log);

            var lines = File.ReadAllLines(path);
            Assert.That(lines.Length, Is.EqualTo(2), string.Join(Environment.NewLine, lines));
            Assert.That(lines[1], Does.StartWith("left by another writer").And.EndWith("KPG INFO second"),
                "the pass did not look at how the file ends");
        }

        [Test]
        public void Without_a_file_nothing_is_written_to_disk()
        {
            var log = Opened(null);

            log.Info("one");

            Assert.That(Directory.GetFiles(_directory), Is.Empty);
        }

        [Test]
        public void A_directory_that_is_not_there_yet_is_made_rather_than_the_log_given_up()
        {
            // The default is under this account's application data, in a directory nothing makes
            // until something is written there.
            var path = Paths.Join(_directory, "not-yet", "gate.log");
            var log = Opened(path);

            log.Info("one");
            Written(log);

            Assert.That(File.ReadAllLines(path), Has.Length.EqualTo(1));
        }

        [Test]
        public void The_file_rolls_rather_than_growing_without_end()
        {
            var path = Paths.Join(_directory, "gate.log");
            Grow(path, TraceGateLog.RollAt + 1);
            var log = Opened(path);

            log.Info("one");
            Written(log);

            Assert.That(File.Exists(path + ".1"), Is.True, "the old lines are set aside, not deleted");
            Assert.That(File.ReadAllLines(path), Has.Length.EqualTo(1), "and the new file starts clean");
        }

        [Test]
        public void Rolling_twice_keeps_one_previous_file_and_no_more()
        {
            var path = Paths.Join(_directory, "gate.log");
            File.WriteAllText(path + ".1", "older");
            Grow(path, TraceGateLog.RollAt + 1);
            var log = Opened(path);

            log.Info("one");
            Written(log);

            Assert.That(File.ReadAllText(path + ".1"), Does.Not.Contain("older"));
        }

        [Test]
        public void A_file_that_cannot_be_set_aside_is_still_written_to()
        {
            // Setting the file aside bounds it and is no condition for writing to it. A viewer
            // holding the previous file stops it being replaced, and the log goes on regardless.
            var path = Paths.Join(_directory, "gate.log");
            Grow(path, TraceGateLog.RollAt + 1);

            using (new FileStream(path + ".1", FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            {
                var log = Opened(path);
                log.Info("one");
                log.Info("two");
                Written(log);

                Assert.That(File.ReadAllText(path), Does.Contain("KPG INFO one").And.Contain("KPG INFO two"));
                Assert.That(_listener.Lines.Count(l => l.Contains("not set aside")), Is.EqualTo(1),
                    "said once rather than at every line");
                Assert.That(_listener.Lines.Any(l => l.Contains("log file not written")), Is.False);
            }
        }

        [Test]
        public void A_directory_that_refuses_adding_files_keeps_the_log_and_its_previous_file()
        {
            // The audit's directory by default, sealed as an administrator seals it for an
            // append-only audit. Setting the log aside removed the previous file, which its own ACL
            // let go, and then the rename was refused, so the older lines went for nothing.
            WrittenPastItsBound(BackupPrivileges.AsHeld);
        }

        [Test]
        public void A_directory_that_refuses_adding_files_keeps_the_log_and_its_previous_file_with_the_backup_and_restore_privileges_enabled()
        {
            // With both privileges enabled the rename went through as well, and then the next file
            // could not be made, so the log was given up for the rest of the session.
            WrittenPastItsBound(BackupPrivileges.Run);
        }

        /// <summary>
        /// Logs through <paramref name="run"/> to a file past its bound in a sealed directory,
        /// where both files may be changed and removed but nothing may be added, and holds the log
        /// to having gone on writing and kept the previous file.
        /// </summary>
        private void WrittenPastItsBound(Func<Action, bool> run)
        {
            var path = Paths.Join(_directory, "gate.log");
            Grow(path, TraceGateLog.RollAt + 1);
            File.WriteAllText(path + ".1", "older\n");
            FileAcls.Allow(path, FileSystemRights.FullControl);
            FileAcls.Allow(path + ".1", FileSystemRights.FullControl);
            FileAcls.Seal(_directory);

            try
            {
                // Opened inside, because the log's writer is a thread of its own and starts as the
                // log opens: a thread started inside the work wears what the work's thread wears,
                // the enabled privileges among them.
                if (!run(() =>
                    {
                        var log = Opened(path);
                        log.Info("one");
                        log.Info("two");
                        Written(log);
                    }))
                {
                    Assert.Ignore(BackupPrivileges.NotHeld);
                }
            }
            finally
            {
                FileAcls.Unseal(_directory);
            }

            Assert.That(File.ReadAllText(path), Does.Contain("KPG INFO one").And.Contain("KPG INFO two"));
            Assert.That(_listener.Lines.Count(l => l.Contains("not set aside")), Is.EqualTo(1),
                "the trace is told once that the log grows past its bound");
            Assert.That(_listener.Lines.Any(l => l.Contains("log file not written")), Is.False);
            Assert.That(File.ReadAllText(path + ".1"), Is.EqualTo("older\n"), "and the previous file is as it was");
        }

        [Test]
        public void A_log_with_nothing_named_writes_where_the_environment_says()
        {
            var path = Paths.Join(_directory, "named.log");
            var was = Environment.GetEnvironmentVariable(TraceGateLog.LogFileVariable);
            try
            {
                Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, path);

                using (var log = new TraceGateLog())
                {
                    log.Info("one");
                    Written(log);
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, was);
            }

            Assert.That(File.ReadAllText(path), Does.Contain("KPG INFO one"));
        }

        // Alone, because the variable it sets names the log for the whole process.
        [Test]
        [NonParallelizable]
        public void A_variable_naming_no_path_keeps_the_log_where_it_would_be_and_the_audit_nowhere()
        {
            // `GetFullPath` refuses a name holding a character no path can, and the log went on
            // with no file and not a word about why, while every pointer to it led nowhere. The
            // log takes its default instead; the audit, which nobody looks for anywhere else,
            // still takes none and states that it records nothing.
            const string named = "bad|name.log";
            var was = Environment.GetEnvironmentVariable(TraceGateLog.LogFileVariable);
            try
            {
                Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, named);

                string refused;
                var resolved = PluginFiles.Resolve(TraceGateLog.LogFileVariable, TraceGateLog.DefaultFileName, out refused);
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

                Assert.That(refused, Is.EqualTo(named));
                Assert.That(resolved, Is.EqualTo(Paths.Join(local, "KeePassGate", TraceGateLog.DefaultFileName)));
                Assert.That(PluginFiles.Resolve(TraceGateLog.LogFileVariable, TraceGateLog.DefaultFileName), Is.Null,
                    "the audit's answer");
            }
            finally
            {
                Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, was);
            }
        }

        [Test]
        public void A_log_kept_in_place_of_a_name_refused_begins_by_naming_both()
        {
            var path = Paths.Join(_directory, "gate.log");

            using (var log = new TraceGateLog(path, "bad|name.log", null))
            {
                log.Info("one");
                Written(log);
            }

            var lines = File.ReadAllLines(path);
            Assert.That(lines[0], Does.Contain(
                "KPG WARN " + TraceGateLog.LogFileVariable + " names bad|name.log, which is not a path, so the log is kept at " + path));
            Assert.That(lines[1], Does.Contain("KPG INFO one"));
        }

        [Test]
        public void Without_a_name_the_log_is_kept_beside_the_audit()
        {
            // Resolved rather than written to, since the answer is this account's own directory.
            var log = Environment.GetEnvironmentVariable(TraceGateLog.LogFileVariable);
            var audit = Environment.GetEnvironmentVariable(JsonLinesAudit.AuditFileVariable);
            try
            {
                Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, null);
                Environment.SetEnvironmentVariable(JsonLinesAudit.AuditFileVariable, null);

                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                var logPath = PluginFiles.Resolve(TraceGateLog.LogFileVariable, TraceGateLog.DefaultFileName);

                Assert.That(logPath, Is.EqualTo(Paths.Join(local, "KeePassGate", "plugin.log")));
                Assert.That(Path.GetDirectoryName(JsonLinesAudit.DefaultPath()), Is.EqualTo(Path.GetDirectoryName(logPath)));
            }
            finally
            {
                Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, log);
                Environment.SetEnvironmentVariable(JsonLinesAudit.AuditFileVariable, audit);
            }
        }

        /// <summary>A file of a given length, without the bytes to fill it.</summary>
        private static void Grow(string path, long bytes)
        {
            using (var file = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                file.SetLength(bytes);
            }
        }
    }
}
