using System;
using System.Collections.Generic;
using System.Threading;

namespace KeePassGate.Diagnostics
{
    /// <summary>
    /// A queue of lines with a thread of its own that writes each line in the order it was handed
    /// over, waiting for the next between them, until it is closed and nothing is left to write.
    /// </summary>
    /// <remarks>
    /// **The audit's writer**, `JsonLinesAudit`. The owner decides what a line is, how it reaches
    /// its file and what becomes of a line the writer did not take; this holds what has to be right
    /// about a thread that writes for as long as its owner lives: the order, the bound, the wake,
    /// the priority the thread runs at, and the close and the wait for it.
    ///
    /// **It lives as long as its owner**, started as the owner opens, rather than started whenever
    /// a line found it idle, as the audit's was while KeePass's thread alone handed lines over.
    /// With every line handed over, that started a thread on nearly every request.
    ///
    /// **Every line keeps its place.** There is one queue and one writer, which takes the lines in
    /// the order they were queued. A line that waited for room takes its place as it is queued, and
    /// lines that waited at once are queued in whichever order their threads come to the queue's
    /// lock, so each thread's own lines keep their order.
    ///
    /// **Up to a bound**, past which a line handed over by a caller that may wait waits for room,
    /// and a line handed over by a caller that may not is queued past the bound at once: see
    /// <see cref="Hand"/>. The queue is made with room for the bound, so that a line added below
    /// it never grows the queue.
    /// </remarks>
    /// <typeparam name="T">A line, as its owner hands it over and writes it.</typeparam>
    internal sealed class LineWriter<T> : IDisposable
    {
        private readonly int _bound;
        private readonly Action<T> _write;

        // The lines handed over and not yet taken by the writer, and where the writer has got to,
        // all under the queue's lock: whether it holds a line it took and has not yet written,
        // whether it has been told to end, and whether it has ended. Whether it has been told to
        // end is written under the lock and read by the writer outside it as well, `Lower`, which
        // takes no lock.
        private readonly object _queueLock = new object();
        private readonly Queue<T> _queued;
        private bool _writing;
        private bool _closing;
        private bool _ended;

        // Set under the queue's lock once a line is queued or the writer is told to end, so that
        // the writer waits for work holding no lock of the plugin's, `WriteInTurn`, and released by
        // the writer as it ends, once nothing can set it again.
        private readonly AutoResetEvent _work = new AutoResetEvent(false);

        // The writer's own thread, which the close raises to normal priority, `WriteInTurn`.
        private readonly Thread _writer;

        /// <summary>
        /// Makes the queue, with room for <paramref name="bound"/> lines, and starts the writer.
        /// </summary>
        /// <remarks>
        /// Made last by its owner, once everything <paramref name="write"/> reads is set. A
        /// background thread, so that storage that does not answer never keeps KeePass's process
        /// alive: an exit waits for it no longer than `PluginFiles.ExitWait`. At normal priority,
        /// which it leaves only while it holds no lock of the plugin's, for the reason
        /// <see cref="WriteInTurn"/> gives.
        /// </remarks>
        /// <param name="name">What the writer's thread is called.</param>
        /// <param name="bound">
        /// How many lines may wait for the writer before a line waits for room.
        /// </param>
        /// <param name="write">
        /// Writes a line, on the writer's thread, at normal priority, and throws nothing: the
        /// writer's thread is a root, see <see cref="WriteInTurn"/>. It touches its file through
        /// <see cref="Unhurried"/>.
        /// </param>
        internal LineWriter(string name, int bound, Action<T> write)
        {
            _bound = bound;
            _write = write;
            _queued = new Queue<T>(bound);
            _writer = new Thread(WriteInTurn)
            {
                IsBackground = true,
                Name = name,
            };
            _writer.Start();
        }

        /// <summary>
        /// Queues a line for the writer, which writes it after every line handed over before it,
        /// and answers whether it was queued.
        /// </summary>
        /// <remarks>
        /// What this runs on its caller's thread is the queue's lock, the wait for room where the
        /// queue is full and the caller may wait, the line added and the writer's event set. Below
        /// the bound a line goes into room already made for it, and setting the event costs a
        /// little more where the writer waits on it than where it is busy, so the cost depends on
        /// the writer and never on the line.
        ///
        /// **Past the bound, a caller that may wait waits for room**, with no limit on the wait,
        /// and its line is then queued. A caller that may not wait is queued past the bound at
        /// once. **A line is not queued once the writer has ended**, nor where the close, <see
        /// cref="Close"/>, let its caller go from waiting for room with the queue still full,
        /// which the close does so that nothing waits on a writer that is ending. The writer ends
        /// only once it is closed, and only once it has written every line queued until then.
        /// </remarks>
        /// <param name="mayWait">Whether the caller may wait for room at the bound.</param>
        internal bool Hand(T line, bool mayWait)
        {
            lock (_queueLock)
            {
                if (!Room(mayWait))
                {
                    return false;
                }

                _queued.Enqueue(line);

                // Under the lock, so that no line sets the event once the writer has ended and
                // released it. A writer it wakes takes this lock at normal priority, so a lock
                // still held here is waited for there and never held below normal. A line queued
                // after the writer last looked is found when it next looks, which is at once where
                // it is waiting, since this leaves the event set until it wakes.
                _work.Set();
                return true;
            }
        }

        /// <summary>
        /// Waits as long as a line handed over now would wait for room, and queues nothing.
        /// </summary>
        /// <remarks>
        /// The wait of <see cref="Hand"/> without its line, taken under the same lock in the same
        /// way, so that a full queue holds a caller that queues nothing as long as it holds a line.
        /// Returns at once where the caller may not wait.
        /// </remarks>
        /// <param name="mayWait">Whether the caller may wait for room at the bound.</param>
        internal void WaitForRoom(bool mayWait)
        {
            lock (_queueLock)
            {
                Room(mayWait);
            }
        }

        /// <summary>
        /// Waits, where the caller may, until the queue has room or the writer is told to end, and
        /// answers whether a line may be queued now. Called under the queue's lock.
        /// </summary>
        /// <remarks>
        /// A line is queued while the writer has not ended, and, for a caller that may wait, only
        /// below the bound: a caller released by <see cref="Close"/> with the queue still full
        /// queues nothing, so that an unload never waits for a caller, nor a caller for a writer
        /// that is ending. A caller that may not wait goes past the bound.
        /// </remarks>
        private bool Room(bool mayWait)
        {
            while (mayWait && !_closing && _queued.Count >= _bound)
            {
                Monitor.Wait(_queueLock);
            }

            return !_ended && (!mayWait || _queued.Count < _bound);
        }

        /// <summary>
        /// Tells the writer to end once it has written every line handed over, without waiting for
        /// it: <see cref="Drain"/> is the wait.
        /// </summary>
        /// <remarks>
        /// For the plugin stopping, which is KeePass exiting and also a load the plugin refused,
        /// after which KeePass carries on: a writer left waiting there would wait for the rest of
        /// the session for lines that never come. Every caller waiting for room is let go as well,
        /// its line not queued, so that nothing waits on a writer that is ending. **It raises the
        /// writer to normal priority**, where the writer stays until it ends, because the exit
        /// waits for it: see <see cref="WriteInTurn"/>.
        /// </remarks>
        internal void Close()
        {
            lock (_queueLock)
            {
                _closing = true;
                if (!_ended)
                {
                    // Alive, since it ends only under this lock. The barrier keeps the write above
                    // ahead of the raise, for the writer's own reading after it lowers itself.
                    Thread.MemoryBarrier();
                    _writer.Priority = ThreadPriority.Normal;
                    _work.Set();
                }

                // Every caller waiting for room, which waits on the queue's lock rather than on the
                // writer's event.
                Monitor.PulseAll(_queueLock);
            }
        }

        /// <summary>
        /// Closes the writer, as <see cref="Close"/> does, without waiting for it.
        /// </summary>
        /// <remarks>
        /// The only disposable held here is the writer's event, and the writer releases it itself
        /// as it ends. It is the only thread that waits on the event, and on storage that does not
        /// answer it can outlive this call, so releasing the event here could end a thread with
        /// nothing above it. Nothing sets the event once the writer has ended, since a line and a
        /// close set it under the queue's lock and only while the writer has not ended.
        /// </remarks>
        public void Dispose()
        {
            Close();
        }

        /// <summary>
        /// Waits until every line handed over so far is written, and, once the writer is closed,
        /// until it has ended, or until <paramref name="within"/> has passed, and answers whether
        /// that came.
        /// </summary>
        /// <remarks>
        /// For KeePass exiting, the one moment its thread waits for the file, and only briefly:
        /// `PluginFiles.ExitWait` states for how long and why.
        /// </remarks>
        internal bool Drain(TimeSpan within)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            lock (_queueLock)
            {
                while (_writing || _queued.Count > 0 || (_closing && !_ended))
                {
                    var left = within - waited.Elapsed;
                    if (left <= TimeSpan.Zero)
                    {
                        return false;
                    }

                    Monitor.Wait(_queueLock, left);
                }

                return true;
            }
        }

        /// <summary>
        /// The writer: each line in the order it was handed over, waiting for the next between
        /// them, until it is closed and nothing is left to write.
        /// </summary>
        /// <remarks>
        /// **It waits for work below normal priority**, so that waking it seldom takes the
        /// processor from the thread that woke it, and it touches the file below normal priority
        /// too, so that the disk's answer seldom does either. Windows raises a thread a wait
        /// released, and at normal priority that put the writer above the connection that handed it
        /// a line: on a host with no idle core the writer could run at once and append before the
        /// connection sent its answer, so a request handing over two lines could wait for two
        /// appends where a request handing over a single line waited for a single append. Below
        /// normal, the raise usually brings the writer no higher than that connection, and Windows
        /// hands the processor to a thread made ready only when it outranks the thread running.
        /// **That is not a guarantee.** Windows can add a raise of its own for a thread of the
        /// foreground process whose wait ends, which can lift the writer above a connection running
        /// at its base priority, and any connection's time slice can end between its hand-off and
        /// its answer. So on a host with no idle core the scheduler can still run the writer
        /// between a hand-off and its answer, and the plugin does not control that; what it
        /// controls is the connection's own thread, whose work differs by the hand-off alone. The
        /// writer cannot be starved for long: Windows' balance set manager raises a thread that has
        /// been ready for about four seconds without running to the top of the dynamic range for a
        /// time slice, and a connection waiting for room at the bound runs nothing meanwhile, which
        /// leaves the processor to the writer.
        ///
        /// **It never holds a lock of the plugin's while below normal.** A monitor lends no
        /// priority to the thread holding it, so a writer below normal that was preempted inside
        /// the queue's lock held KeePass's thread in <see cref="Hand"/>, and every connection
        /// behind it, until Windows ran the writer again, which on a host with no idle core could
        /// be the four seconds the balance set manager waits. So the writer runs at normal priority
        /// except in two places that hold no lock of the plugin's: waiting for work, on an event,
        /// and the calls that touch the file, <see cref="Unhurried"/>. It raises itself back to
        /// normal as it wakes and as the file call returns, so the queue's lock, where it takes a
        /// line and wakes whoever waits for room, and the locks of the log and the incidents, which
        /// KeePass's thread and the connections take as well, are only ever taken at normal
        /// priority. <see cref="Hand"/> and <see cref="Close"/> set the event under the queue's
        /// lock, so a writer woken while that lock is still held waits for it at normal priority,
        /// and nothing can set the event once the writer has ended and released it.
        /// `The_writer_logs_at_normal_priority_and_waits_for_work_below_it` and
        /// `The_writer_is_back_at_normal_priority_as_it_takes_the_line_that_woke_it` pin what a
        /// test can see. No wake is lost: a line queued after the writer found the queue empty sets
        /// the event, which stays set until the writer waits on it, and the close sets it as well,
        /// so a writer told to end finds that out at once.
        ///
        /// **The runtime's and the process's own locks are not the plugin's to control**, as the
        /// scheduler is not. Below normal, the calls that touch the file allocate and call into
        /// Windows, which takes the runtime's allocator lock and the process heap's lock and, the
        /// first time a call runs, the runtime's locks for loading and initializing code, and none
        /// of those lends priority either.
        ///
        /// **Once it is closed, it runs at normal priority to its end**, because the exit waits for
        /// it, for `PluginFiles.ExitWait` at most. Ready below normal on a host with no idle core
        /// and other programs busy at normal priority, a writer woken for the close or coming back
        /// from the disk could wait about four seconds to run: a line KeePass's thread recorded as
        /// it closed was lost on storage that answers, and with nothing queued the exit waited out
        /// its two seconds. So <see cref="Close"/> raises it under the queue's lock while it has
        /// not ended, and <see cref="Lower"/> lowers it no more once it is closing.
        /// `Closing_raises_the_writer_to_normal_priority` pins the raise.
        ///
        /// **It is a root**, in the sense `GateIncidents` means: its thread has nothing above it,
        /// and an exception escaping it ends the process. It is safe the way the accept thread is,
        /// `DESIGN.md` §141: what it calls is total or filtered, the queue's lock, the event and
        /// the running thread's own priority set to a defined level throwing nothing, and the
        /// owner's write, which is total by what its owner keeps true of it.
        ///
        /// **What waits for storage that does not answer is the queue, and past its bound the
        /// callers that may wait.** A write takes as long as the storage makes it take, and every
        /// line handed over meanwhile waits behind it, up to the bound, past which each caller
        /// that may wait waits for room, `DESIGN.md` §120.
        /// </remarks>
        private void WriteInTurn()
        {
            while (true)
            {
                // At normal priority, as every pass begins: the queue's lock is taken by KeePass's
                // thread and by every connection.
                var next = default(T);
                var taken = false;
                lock (_queueLock)
                {
                    _writing = false;
                    if (_queued.Count > 0)
                    {
                        next = _queued.Dequeue();
                        taken = true;
                        _writing = true;

                        // Room has come, so whoever waits for it is woken: every waiter, since a
                        // pulse to a single waiter could reach a drain in place of a caller. Only
                        // as the queue falls below the bound, which every fall from it passes.
                        if (_queued.Count == _bound - 1)
                        {
                            Monitor.PulseAll(_queueLock);
                        }
                    }
                    else
                    {
                        // Under the queue's lock, where a line handed over after this either sets
                        // the event waited on below or, once the writer has ended, is not queued.
                        // Every drain is woken, since nothing is left for it to wait for.
                        Monitor.PulseAll(_queueLock);
                        if (_closing)
                        {
                            // Nothing sets the event after this, so its only waiter lets it go.
                            _ended = true;
                            _work.Dispose();
                            return;
                        }
                    }
                }

                if (taken)
                {
                    _write(next);
                    continue;
                }

                // Holding no lock of the plugin's, below normal while it waits unless it is
                // closing, and back to normal as it wakes.
                Lower();
                _work.WaitOne();
                _writer.Priority = ThreadPriority.Normal;
            }
        }

        /// <summary>
        /// Runs a call that touches the file below normal priority, unless the writer is closing,
        /// and comes back to normal whatever it threw.
        /// </summary>
        /// <remarks>
        /// The owner's write calls it, on the writer's thread, around the calls that touch its
        /// file and take no lock of the plugin's: an exception they throw is judged by the owner's
        /// filter before this comes back to normal, so the filter has to take no lock either. What
        /// they take of the runtime's and of Windows' own is not the plugin's to control: see
        /// <see cref="WriteInTurn"/>.
        /// </remarks>
        internal void Unhurried(Action touch)
        {
            Lower();
            try
            {
                touch();
            }
            finally
            {
                _writer.Priority = ThreadPriority.Normal;
            }
        }

        /// <summary>
        /// Lowers the writer below normal priority, unless it is closing.
        /// </summary>
        /// <remarks>
        /// The writer's own call, before it waits for work and before a file call. Read again after
        /// the lowering, behind a barrier, so that a close whose raise came just before the
        /// lowering is still found and the lowering taken back: <see cref="Close"/> writes that the
        /// writer is closing before it raises the writer, and the two changes to the writer's
        /// priority are made in turn, so where the lowering comes after the raise, the reading
        /// after the lowering comes after that write and finds it.
        /// </remarks>
        private void Lower()
        {
            if (Volatile.Read(ref _closing))
            {
                return;
            }

            _writer.Priority = ThreadPriority.BelowNormal;
            Thread.MemoryBarrier();
            if (Volatile.Read(ref _closing))
            {
                _writer.Priority = ThreadPriority.Normal;
            }
        }
    }
}
