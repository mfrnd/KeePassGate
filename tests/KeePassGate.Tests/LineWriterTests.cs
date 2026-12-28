using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The queue both writers share, `LineWriter`, seen through the passes it hands its owner.
    /// </summary>
    [TestFixture]
    public sealed class LineWriterTests
    {
        /// <summary>
        /// The time a test waits for the writer, or for a thread handing it a line, before it gives
        /// up on either: a minute, since a wait that ends as it should costs a passing test
        /// nothing, and a shorter wait would fail a test on a host that is merely busy.
        /// </summary>
        private static readonly TimeSpan WriterWait = TimeSpan.FromMinutes(1);

        /// <summary>
        /// The time a held pass waits to be let go before it goes on regardless. It is longer than
        /// <see cref="WriterWait"/>, so that a test waiting for something the hold is not meant to
        /// release gives up first, rather than being let through by the pass ending.
        /// </summary>
        private static readonly TimeSpan HoldWait = TimeSpan.FromMinutes(2);

        [Test]
        public void Lines_handed_over_while_the_writer_is_held_inside_a_write_reach_its_next_write_together()
        {
            // On a host whose cores other programs keep busy, each call that touches the file can
            // wait for the scheduler, so a writer writing a line at a time pays that wait for every
            // line. Every line queued while a pass is written goes to the owner in the pass after
            // it, once.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(10, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                writer.Hand("b", true);
                writer.Hand("c", true);
                writer.Hand("d", true);
                owner.Release();

                Assert.That(writer.Drain(WriterWait), Is.True,
                    "the writer wrote what it was handed");
                Assert.That(owner.Passes,
                    Is.EqualTo(new[] { new[] { "a" }, new[] { "b", "c", "d" } }));
            }
        }

        [Test]
        public void The_lines_being_written_count_against_the_bound_until_they_are_written()
        {
            // So that the bound is every line not yet in the file. The writer is held inside a
            // pass of a single line with two more queued behind it, which fills a bound of three,
            // and a caller that may wait is let in only once the pass is removed from the queue.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(3, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                writer.Hand("b", true);
                writer.Hand("c", true);
                var caller = new Thread(() => writer.Hand("d", true)) { IsBackground = true };
                caller.Start();
                var waited = !caller.Join(TimeSpan.FromMilliseconds(300));
                owner.Release();

                Assert.That(waited, Is.True,
                    "the caller waited for room while the pass was written");
                Assert.That(caller.Join(WriterWait), Is.True,
                    "and went on once the pass was removed");
                Assert.That(writer.Drain(WriterWait), Is.True,
                    "the writer wrote what it was handed");
                Assert.That(owner.Passes,
                    Is.EqualTo(new[] { new[] { "a" }, new[] { "b", "c" }, new[] { "d" } }),
                    "the line that waited goes in the pass after the lines queued as it waited");
            }
        }

        [Test]
        public void A_pass_carries_no_more_lines_than_the_bound()
        {
            // A caller that may not wait goes past the bound, and the pass is built whole, so a
            // pass stops at the bound and the next pass takes the rest.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(2, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                writer.Hand("b", true);
                Assert.That(writer.Hand("c", false), Is.EqualTo(Handed.Queued));
                Assert.That(writer.Hand("d", false), Is.EqualTo(Handed.Queued));
                owner.Release();

                Assert.That(writer.Drain(WriterWait), Is.True,
                    "the writer wrote what it was handed");
                Assert.That(owner.Passes,
                    Is.EqualTo(new[] { new[] { "a" }, new[] { "b", "c" }, new[] { "d" } }));
            }
        }

        [Test]
        public void A_drop_is_counted_on_a_line_the_writer_has_not_taken()
        {
            // The drops counted on a line are read once a pass has taken the line, so a line being
            // written is no line to count on. With the bound of one filled by the line being
            // written, the next line goes past the bound, and the drops after it are counted on it.
            var counted = new List<string>();
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(
                1, (last, dropped) => counted.Add(last + " < " + dropped)))
            {
                writer.Hand("a", false);
                owner.Entered();

                Assert.That(writer.Hand("b", false), Is.EqualTo(Handed.Queued),
                    "no line was left to count a drop on");
                Assert.That(writer.Hand("c", false), Is.EqualTo(Handed.FirstDropped));
                Assert.That(writer.Hand("d", false), Is.EqualTo(Handed.Dropped));
                owner.Release();

                Assert.That(writer.Drain(WriterWait), Is.True,
                    "the writer wrote what it was handed");
                Assert.That(owner.Passes, Is.EqualTo(new[] { new[] { "a" }, new[] { "b" } }));
                Assert.That(counted, Is.EqualTo(new[] { "b < c", "b < d" }),
                    "counted on the line not yet taken");
            }
        }

        [Test]
        public void A_caller_waiting_for_room_is_let_in_as_the_next_pass_begins()
        {
            // The lines of a pass leave the queue as the pass after it begins, which is where room
            // comes, so a caller waiting for room is let in there, while the writer writes that
            // next pass, and not only once the queue is empty. With a bound of two, the pass of
            // "a" is held with "b" queued behind it, a caller handing "c" waits, and the writer is
            // held again in the pass of "b" once the first is let go.
            using (var owner = new HeldOwner(2))
            using (var writer = owner.Writer(2, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                writer.Hand("b", true);
                var caller = new Thread(() => writer.Hand("c", true)) { IsBackground = true };
                caller.Start();
                var waited = !caller.Join(TimeSpan.FromMilliseconds(300));
                owner.Release();
                owner.Entered();
                var letIn = caller.Join(WriterWait);
                owner.Release();

                Assert.That(waited, Is.True,
                    "the caller waited for room while the first pass was written");
                Assert.That(letIn, Is.True, "and was let in while the second was");
                Assert.That(writer.Drain(WriterWait), Is.True,
                    "the writer wrote what it was handed");
                Assert.That(owner.Passes,
                    Is.EqualTo(new[] { new[] { "a" }, new[] { "b" }, new[] { "c" } }));
            }
        }

        [Test]
        public void A_drain_that_runs_out_before_the_lines_are_written_answers_false()
        {
            // So that an exit waiting on storage that does not answer goes on once its wait is
            // spent, and is told the lines it leaves are not written.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(10, null))
            {
                writer.Hand("a", true);
                owner.Entered();

                Assert.That(writer.Drain(TimeSpan.FromMilliseconds(100)), Is.False,
                    "the line being written is not written yet");
                owner.Release();
                Assert.That(writer.Drain(WriterWait), Is.True, "and is once the pass is let go");
            }
        }

        [Test]
        public void Closing_lets_a_caller_waiting_for_room_go_without_its_line()
        {
            // So that nothing waits on a writer that is ending: with the queue still full, the
            // caller is let go and its line is not queued, and the writer writes what it was
            // handed before and ends.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(1, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                var handed = Handed.Queued;
                var caller = new Thread(() => handed = writer.Hand("b", true)) { IsBackground = true };
                caller.Start();
                var waited = !caller.Join(TimeSpan.FromMilliseconds(300));
                writer.Close();
                var letGo = caller.Join(WriterWait);
                owner.Release();

                Assert.That(waited, Is.True, "the caller waited for room");
                Assert.That(letGo, Is.True, "and was let go by the close");
                Assert.That(handed, Is.EqualTo(Handed.Lost), "without its line");
                Assert.That(writer.Drain(WriterWait), Is.True, "the writer ended");
                Assert.That(owner.Passes, Is.EqualTo(new[] { new[] { "a" } }));
            }
        }

        [Test]
        public void A_line_handed_over_after_the_close_is_written_while_the_writer_is_still_writing()
        {
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(2, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                writer.Close();

                Assert.That(writer.Hand("b", true), Is.EqualTo(Handed.Queued), "there is room");
                Assert.That(writer.Hand("c", false), Is.EqualTo(Handed.Queued), "a caller that may not wait");
                owner.Release();

                Assert.That(writer.Drain(WriterWait), Is.True, "the writer ended");
                Assert.That(owner.Passes, Is.EqualTo(new[] { new[] { "a" }, new[] { "b", "c" } }));
            }
        }

        [Test]
        public void A_line_handed_over_once_the_writer_has_ended_is_not_queued()
        {
            // Nothing is left to write it, and nothing sets the writer's event once it has let it
            // go.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(10, null))
            {
                writer.Close();
                Assert.That(writer.Drain(WriterWait), Is.True, "the writer ended");

                Assert.That(writer.Hand("a", true), Is.EqualTo(Handed.Lost));
                Assert.That(writer.Hand("b", false), Is.EqualTo(Handed.Lost));
                Assert.That(owner.Passes, Is.Empty);
            }
        }

        [Test]
        public void The_writer_runs_at_normal_priority_and_is_never_raised_above_it()
        {
            // Below normal, a writer could hold every garbage collection, and every managed thread
            // with it, for as long as Windows left it waiting, and raised as its wait ends, it ran
            // ahead of the connection that woke it: `LineWriter.WriteInTurn`. So it writes at
            // normal priority with that raise turned off, on its first pass and on a pass it woke
            // for, and waits for work at normal priority between them.
            using (var owner = new HeldOwner())
            using (var writer = owner.Writer(10, null))
            {
                writer.Hand("a", true);
                owner.Entered();
                owner.Release();
                Assert.That(writer.Drain(WriterWait), Is.True, "the writer wrote its first pass");

                var left = SpinWait.SpinUntil(
                    () => owner.WritingThread.Priority != ThreadPriority.Normal, TimeSpan.FromMilliseconds(500));
                Assert.That(left, Is.False, "and waits for work at normal priority");

                writer.Hand("b", true);
                Assert.That(writer.Drain(WriterWait), Is.True, "the writer woke for the second");
                Assert.That(owner.Ran, Is.EqualTo(new[] { "Normal, not raised", "Normal, not raised" }));
            }
        }

        /// <summary>
        /// Whether Windows raises the calling thread as a wait of its ends, as Windows answers for
        /// the thread, or that it did not answer.
        /// </summary>
        private static string Raised()
        {
            bool disabled;
            if (!TestNativeMethods.GetThreadPriorityBoost(TestNativeMethods.GetCurrentThread(), out disabled))
            {
                return "unanswered";
            }

            return disabled ? "not raised" : "raised";
        }

        /// <summary>
        /// The owner of a writer, which notes the lines of every pass it is handed, and the
        /// priority it was written at, and holds each of its first passes until the test lets it
        /// go.
        /// </summary>
        private sealed class HeldOwner : IDisposable
        {
            private readonly List<string[]> _passes = new List<string[]>();
            private readonly List<string> _ran = new List<string>();
            private readonly SemaphoreSlim _entered = new SemaphoreSlim(0);
            private readonly SemaphoreSlim _released = new SemaphoreSlim(0);
            private readonly int _held;
            private LineWriter<string> _writer;

            /// <summary>An owner that holds its first pass.</summary>
            public HeldOwner()
                : this(1)
            {
            }

            /// <summary>An owner holding each of its first <paramref name="held"/> passes.</summary>
            public HeldOwner(int held)
            {
                _held = held;
            }

            /// <summary>The lines of every pass so far, in the order the passes came.</summary>
            public IReadOnlyList<string[]> Passes
            {
                get
                {
                    lock (_passes)
                    {
                        return _passes.ToArray();
                    }
                }
            }

            /// <summary>
            /// For each pass so far, the priority the writer ran at as it wrote it, and whether
            /// Windows raised it as its waits ended.
            /// </summary>
            public IReadOnlyList<string> Ran
            {
                get
                {
                    lock (_passes)
                    {
                        return _ran.ToArray();
                    }
                }
            }

            /// <summary>The writer's thread, once it has written its first pass.</summary>
            public Thread WritingThread { get; private set; }

            /// <summary>
            /// A writer of this owner's, with this bound, that drops and counts with
            /// <paramref name="dropped"/>, or lets a caller that may not wait past the bound where
            /// that is null.
            /// </summary>
            public LineWriter<string> Writer(int bound, Action<string, string> dropped)
            {
                _writer = new LineWriter<string>("KeePassGate test writer", bound, Write, dropped);
                return _writer;
            }

            /// <summary>Returns once the next pass held is being held.</summary>
            public void Entered()
            {
                Assert.That(_entered.Wait(WriterWait), Is.True,
                    "the writer is held inside a pass");
            }

            /// <summary>Lets the pass being held go.</summary>
            public void Release()
            {
                _released.Release();
            }

            /// <summary>
            /// Lets every pass held go, ends the writer and waits for it, so that no test leaves a
            /// writer waiting for the rest of the run, and lets the semaphores go once nothing can
            /// touch them.
            /// </summary>
            public void Dispose()
            {
                _released.Release(_held);
                if (_writer != null)
                {
                    _writer.Close();
                    if (!_writer.Drain(WriterWait))
                    {
                        return;
                    }
                }

                _entered.Dispose();
                _released.Dispose();
            }

            private void Write(IReadOnlyList<string> lines)
            {
                bool held;
                var ran = Thread.CurrentThread.Priority + ", " + Raised();
                lock (_passes)
                {
                    _passes.Add(lines.ToArray());
                    _ran.Add(ran);
                    held = _passes.Count <= _held;
                    if (_passes.Count == 1)
                    {
                        WritingThread = Thread.CurrentThread;
                    }
                }

                if (held)
                {
                    _entered.Release();
                    _released.Wait(HoldWait);
                }
            }
        }
    }
}
