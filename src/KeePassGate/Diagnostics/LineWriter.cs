using System;
using System.Collections.Generic;
using System.Threading;

namespace KeePassGate.Diagnostics
{
    /// <summary>What became of a line handed to a <see cref="LineWriter{T}"/>.</summary>
    internal enum Handed
    {
        /// <summary>Queued, and written in its turn.</summary>
        Queued,

        /// <summary>
        /// Dropped, since the queue was full and its caller may not wait, and counted on the line
        /// queued last: the first line dropped since the writer last had nothing left to write.
        /// </summary>
        FirstDropped,

        /// <summary>
        /// Dropped as <see cref="FirstDropped"/> is, after another line dropped since the writer
        /// last had nothing left to write.
        /// </summary>
        Dropped,

        /// <summary>
        /// Not queued, since the writer has ended, or was told to end while the caller waited for
        /// room.
        /// </summary>
        Lost,
    }

    /// <summary>
    /// A queue of lines with a thread of its own that writes the lines in the order they were
    /// handed over, every line waiting at once, and waits for more between them, until it is
    /// closed and nothing is left to write.
    /// </summary>
    /// <remarks>
    /// **The audit's writer**, `JsonLinesAudit`, **and the plugin log's**, `TraceGateLog`. Each
    /// owner decides what a line is, how it reaches its file and what becomes of a line the writer
    /// did not take; this holds what has to be right about a thread that writes for as long as its
    /// owner lives: the order, the bound, the wake, the priority the thread runs at, and the close
    /// and the wait for it.
    ///
    /// **It lives as long as its owner**, started as the owner opens, rather than started whenever
    /// a line found it idle, as the audit's and the log's were while KeePass's thread alone handed
    /// lines over. With every line handed over, that started a thread on nearly every request.
    ///
    /// **Every line keeps its place.** There is one queue and one writer, which takes the lines in
    /// the order they were queued, every line waiting at once, and hands them to its owner's write
    /// together: see <see cref="WriteInTurn"/>. A line that waited for room takes its place as it
    /// is queued, and lines that waited at once are queued in whichever order their threads come to
    /// the queue's lock, so each thread's own lines keep their order.
    ///
    /// **Up to a bound**, which counts the lines the writer is writing until they are written, and
    /// what happens there is the first of two things the owners differ in. A caller that may wait
    /// waits for room, which only the audit's callers do. A caller that may not wait is queued past
    /// the bound at once, where the writer was made to let it, which is the audit's, or is dropped
    /// and counted, where the writer was made to drop, which is the log's: see <see cref="Hand"/>.
    /// The queue is made with room for the bound, so that a line added below it never grows the
    /// queue. **The other is the priority the writer runs at**: the audit's lowers itself to wait
    /// for work and to touch the file, and the log's never does, see <see cref="WriteInTurn"/>.
    /// </remarks>
    /// <typeparam name="T">A line, as its owner hands it over and writes it.</typeparam>
    internal sealed class LineWriter<T> : IDisposable
        where T : class
    {
        private readonly int _bound;
        private readonly Action<IReadOnlyList<T>> _write;

        // What counts a dropped line on the line queued last, or null for a queue that lets a
        // caller that may not wait go past its bound.
        private readonly Action<T, T> _dropped;

        // The lines handed over and not yet written, the lines the writer is writing at their
        // head, and where the writer has got to, all under the queue's lock: the line queued last,
        // held only until the writer takes it, whether a line has been dropped since the writer
        // last had nothing left to write, whether it has been told to end, whether it runs at
        // normal priority for good, and whether it has ended. Whether it runs at normal priority
        // for good is set as the writer is made, where it never lowers itself, is written under
        // the lock by the close, and is read by the writer outside it as well, `Lower`, which
        // takes no lock.
        private readonly object _queueLock = new object();
        private readonly Queue<T> _queued;
        private T _last;
        private bool _dropping;
        private bool _closing;
        private bool _hurried;
        private bool _ended;

        // Set under the queue's lock once a line is queued or the writer is told to end, so that
        // the writer waits for work holding no lock of the plugin's, `WriteInTurn`, and released by
        // the writer as it ends, once nothing can set it again.
        private readonly AutoResetEvent _work = new AutoResetEvent(false);

        // The writer's own thread, which the close raises to normal priority, `WriteInTurn`.
        private readonly Thread _writer;

        /// <summary>
        /// The writer of a queue that lets a caller that may not wait go past its bound, lowering
        /// itself below normal priority to wait for work and to touch the file, and starts it.
        /// </summary>
        /// <param name="name">What the writer's thread is called.</param>
        /// <param name="bound">
        /// How many lines may wait for the writer before a line waits for room.
        /// </param>
        /// <param name="write">Writes the lines of a pass, as the constructor below states.</param>
        internal LineWriter(string name, int bound, Action<IReadOnlyList<T>> write)
            : this(name, bound, write, null, true)
        {
        }

        /// <summary>
        /// Makes the queue, with room for <paramref name="bound"/> lines, and starts the writer.
        /// </summary>
        /// <remarks>
        /// Made last by its owner, once everything <paramref name="write"/> reads is set. A
        /// background thread, so that storage that does not answer never keeps KeePass's process
        /// alive: an exit waits for it no longer than `PluginFiles.ExitWait`. At normal priority,
        /// which a writer that lowers itself leaves only while it holds no lock of the plugin's,
        /// for the reason <see cref="WriteInTurn"/> gives.
        /// </remarks>
        /// <param name="name">What the writer's thread is called.</param>
        /// <param name="bound">
        /// How many lines may wait for the writer before a line waits for room or is dropped, at
        /// least one.
        /// </param>
        /// <param name="write">
        /// Writes the lines of a pass, never fewer than a line nor more than
        /// <paramref name="bound"/>, in the order they were queued, on the writer's thread, at
        /// normal priority, and throws nothing: the writer's thread is a root, see
        /// <see cref="WriteInTurn"/>. The list is the writer's own and is read only during the
        /// call. Where the writer lowers itself, it touches its file through
        /// <see cref="Unhurried"/>, the same few times a pass however many lines the pass carries,
        /// since each such call can wait for the scheduler however little it writes.
        /// </param>
        /// <param name="dropped">
        /// Counts a line dropped at the bound, the second, on the line queued last, the first,
        /// which the dropped line would have followed, or null for a queue that lets a caller that
        /// may not wait go past its bound. Called under the queue's lock, so it takes no lock and
        /// throws nothing. What it writes to a line is read by <paramref name="write"/> once the
        /// writer has taken that line, and is final by then: only the line queued last is written
        /// to, and only until the writer takes it.
        /// </param>
        /// <param name="lowers">
        /// Whether the writer lowers itself below normal priority to wait for work and to touch
        /// the file, as the audit's does, or runs at normal priority throughout, as the log's
        /// does: see <see cref="WriteInTurn"/>.
        /// </param>
        internal LineWriter(
            string name,
            int bound,
            Action<IReadOnlyList<T>> write,
            Action<T, T> dropped,
            bool lowers)
        {
            _bound = bound;
            _write = write;
            _dropped = dropped;
            _hurried = !lowers;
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
        /// and answers what became of it.
        /// </summary>
        /// <remarks>
        /// What this runs on its caller's thread is the queue's lock, the wait for room where the
        /// queue is full and the caller may wait, the line added or counted, and the writer's event
        /// set. Below the bound a line goes into room already made for it, and setting the event
        /// costs a little more where the writer waits on it than where it is busy, so the cost
        /// depends on the writer and never on the line.
        ///
        /// **Past the bound, a caller that may wait waits for room**, with no limit on the wait,
        /// and its line is then queued. The lines the writer is writing count against the bound
        /// until they are written, so the bound is every line handed over and not yet in the file.
        /// **A caller that may not wait** is queued past the bound at once, or, where the writer
        /// was made to drop, its line is dropped and counted on the line queued last, which it
        /// would have followed, so that whoever writes that line can state how many came after it
        /// and were not written. That needs a line the writer has not taken: where every line
        /// queued is being written, the line is queued past the bound instead, and the lines
        /// dropped after it are counted on it, so a queue made to drop holds at most a line more
        /// than its bound. Whether the drop is the first since the writer last had nothing left to
        /// write is decided under the queue's lock too, so that an owner reporting a run of drops
        /// once reports it once however the writer and the callers interleave. **A line is not
        /// queued once the writer has ended**, nor where the close, <see cref="Close"/>, let its
        /// caller go from waiting for room with the queue still full, which the close does so that
        /// nothing waits on a writer that is ending. The writer ends only once it is closed, and
        /// only once it has written every line queued until then.
        /// </remarks>
        /// <param name="mayWait">Whether the caller may wait for room at the bound.</param>
        internal Handed Hand(T line, bool mayWait)
        {
            lock (_queueLock)
            {
                if (!Room(mayWait))
                {
                    return Handed.Lost;
                }

                if (!mayWait && _dropped != null && _queued.Count >= _bound && _last != null)
                {
                    // Full, with the line queued last not yet taken: the writer takes it only
                    // after every line ahead of it, so what is counted on it is read once it is.
                    _dropped(_last, line);
                    if (_dropping)
                    {
                        return Handed.Dropped;
                    }

                    _dropping = true;
                    return Handed.FirstDropped;
                }

                _queued.Enqueue(line);
                _last = line;

                // Under the lock, so that no line sets the event once the writer has ended and
                // released it. A writer it wakes takes this lock at normal priority, so a lock
                // still held here is waited for there and never held below normal. A line queued
                // after the writer last looked is found when it next looks, which is at once where
                // it is waiting, since this leaves the event set until it wakes.
                _work.Set();
                return Handed.Queued;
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
                Raise();
                if (!_ended)
                {
                    _work.Set();
                }

                // Every caller waiting for room, which waits on the queue's lock rather than on the
                // writer's event.
                Monitor.PulseAll(_queueLock);
            }
        }

        /// <summary>
        /// Records that the writer runs at normal priority for good, and raises it there unless it
        /// has ended. Called under the queue's lock.
        /// </summary>
        private void Raise()
        {
            _hurried = true;
            if (!_ended)
            {
                // Alive, since it ends only under this lock. The barrier keeps the write above
                // ahead of the raise, for the writer's own reading after it lowers itself.
                Thread.MemoryBarrier();
                _writer.Priority = ThreadPriority.Normal;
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
                // The lines being written are still queued, until the pass after theirs.
                while (_queued.Count > 0 || (_closing && !_ended))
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
        /// The writer: the lines in the order they were handed over, every line waiting in a
        /// single pass, and a wait for more between passes, until it is closed and nothing is left
        /// to write.
        /// </summary>
        /// <remarks>
        /// **Each pass takes every line queued, up to the bound, and hands them to the owner's
        /// write together**, which touches the file once to set it aside where it is due and once
        /// to append, however many lines the pass carries. The lines taken stay at the head of the
        /// queue until the write returns, so they count against the bound while they are written,
        /// and are removed as the next pass begins, waking whoever waits for room where that makes
        /// some. The cost this takes away is a cost per file call: below normal on a host whose
        /// cores other programs keep busy at normal priority, a writer that had fallen behind wrote
        /// about a line every ten seconds a line at a time, which matches the wait of two lowered
        /// file calls a line, `DESIGN.md` §120. **The bound is also the cap on a pass**, for three
        /// reasons. The owner builds a pass's text whole, for a single write, so a cap in lines
        /// bounds the memory that text takes as well. The owner sets the file aside before a pass,
        /// so a file can pass its size for that by a pass's lines, and a pass bounded in lines
        /// keeps that bounded. And a smaller cap would bring back a pass for every so many lines,
        /// the very cost a pass carrying everything takes away. The only lines left past the cap
        /// are those a caller that may not wait put past the bound, which the next pass takes.
        ///
        /// **A writer that lowers itself, which is the audit's, waits for work below normal
        /// priority**, so that waking it seldom takes the processor from the thread that woke it,
        /// and it touches the file below normal priority too, so that the disk's answer seldom does
        /// either. Windows raises a thread a wait released, and at normal priority that put the
        /// writer above the connection that handed it a line: on a host with no idle core the
        /// writer could run at once and append before the connection sent its answer, so a request
        /// handing over two lines could wait for two appends where a request handing over a single
        /// line waited for a single append. Lines queued before the writer takes them share an
        /// append, so what makes the difference is the writer running between two hand-offs, which
        /// takes the first line alone. Below normal, the raise usually brings the writer no higher
        /// than that connection, and Windows hands the processor to a thread made ready only when
        /// it outranks the thread running. **That is not a guarantee.** Windows can add a raise of
        /// its own for a thread of the foreground process whose wait ends, which can lift the
        /// writer above a connection running at its base priority, and any connection's time slice
        /// can end between its hand-off and its answer. So on a host with no idle core the
        /// scheduler can still run the writer between a hand-off and its answer, and the plugin
        /// does not control that; what it controls is the connection's own thread, whose work
        /// differs by the hand-off alone.
        ///
        /// **Below normal, the writer can fall far behind.** Windows' balance set manager raises a
        /// thread that has been ready for about four seconds without running to the top of the
        /// dynamic range for a time slice, which bounds how long a single call waits and not how
        /// far the writer falls behind: where other programs keep the cores busy at normal
        /// priority, each file call below normal can wait that long, and a connection waiting for
        /// room at the bound leaves the processor to those programs rather than to the writer.
        /// Hence a pass carrying every line waiting, above. `DESIGN.md` §120 has the measurement.
        ///
        /// **A writer that does not lower itself, which is the log's, runs at normal priority
        /// throughout.** What the lowering buys is a connection's own work that does not differ by
        /// how many lines it handed over, and no line a request hands the log differs by a decision
        /// of the rules, so there it buys nothing. What it costs there is the log falling behind on
        /// a busy host: below normal, a file call let other programs busy at normal priority take
        /// the processor, and the writer went for tens of seconds writing next to nothing, since
        /// the log's callers never wait for room and so never leave the processor to it.
        /// `DESIGN.md` §120 has the measurement.
        ///
        /// **A writer that lowers itself never holds a lock of the plugin's while below normal.** A
        /// monitor lends no priority to the thread holding it, so a writer below normal that was
        /// preempted inside the queue's lock held KeePass's thread in <see cref="Hand"/>, and every
        /// connection behind it, until Windows ran the writer again, which on a host with no idle
        /// core could be the four seconds the balance set manager waits. So the writer runs at
        /// normal priority except in two places that hold no lock of the plugin's: waiting for
        /// work, on an event, and the calls that touch the file, <see cref="Unhurried"/>. It raises
        /// itself back to normal as it wakes and as the file call returns, so the queue's lock,
        /// where it takes the lines of a pass, removes the lines written and wakes whoever waits
        /// for room, and the locks its owner's reports take, the log's queue, the trace's and the
        /// incidents', which KeePass's thread and the connections take as well, are only ever
        /// taken at normal priority.
        /// <see cref="Hand"/> and <see cref="Close"/> set the event under the queue's lock, so a
        /// writer woken while that lock is still held waits for it at normal priority, and nothing
        /// can set the event once the writer has ended and released it.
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
        /// not ended, and <see cref="Lower"/> lowers it no more once it has been raised for good.
        /// `Closing_raises_the_writer_to_normal_priority` pins the raise. The log's writer, which
        /// the exit waits for without closing it, is never below normal to begin with, and
        /// `The_writer_writes_and_waits_for_work_at_normal_priority` pins that.
        ///
        /// **It is a root**, in the sense `GateIncidents` means: its thread has nothing above it,
        /// and an exception escaping it ends the process. It is safe the way the accept thread is,
        /// `DESIGN.md` §141: what it calls is total or filtered, the queue's lock, the event and
        /// the running thread's own priority set to a defined level throwing nothing, the queue
        /// read and emptied of a pass under its lock, where nothing else changes it and the lines
        /// removed are lines the pass took, a pass that never grows past the room it was made
        /// with, and the owner's write, which is total by what its owner keeps true of it.
        ///
        /// **What waits for storage that does not answer is the queue, and past its bound the
        /// callers that may wait.** A write takes as long as the storage makes it take, and every
        /// line handed over meanwhile waits behind the lines it is writing, up to the bound, past
        /// which each caller that may wait waits for room, and a line from a caller that may not is
        /// queued past the bound or dropped, by what the writer was made to do, `DESIGN.md` §120.
        /// </remarks>
        private void WriteInTurn()
        {
            // The lines of the pass under way, which only this thread touches, made with room for
            // the cap so that a pass never grows it.
            var pass = new List<T>(_bound);
            while (true)
            {
                // At normal priority, as every pass begins: the queue's lock is taken by KeePass's
                // thread and by every connection.
                lock (_queueLock)
                {
                    if (pass.Count > 0)
                    {
                        // The pass before, written, and removed only now, so that its lines
                        // counted against the bound for as long as they were being written.
                        Remove(pass.Count);
                        pass.Clear();
                    }

                    if (_queued.Count > 0)
                    {
                        Take(pass);
                    }
                    else
                    {
                        // Under the queue's lock, where a line handed over after this either sets
                        // the event waited on below or, once the writer has ended, is not queued.
                        // Every drain is woken, since nothing is left for it to wait for, and the
                        // next line dropped starts a run of its own.
                        _dropping = false;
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

                if (pass.Count > 0)
                {
                    _write(pass);
                    continue;
                }

                // Holding no lock of the plugin's, below normal while it waits unless it runs at
                // normal priority for good, and back to normal as it wakes.
                Lower();
                _work.WaitOne();
                _writer.Priority = ThreadPriority.Normal;
            }
        }

        /// <summary>
        /// Takes the lines at the head of the queue for a pass, every line queued up to the bound,
        /// and leaves them queued until they are written. Called under the queue's lock.
        /// </summary>
        /// <remarks>
        /// Copied rather than read in place, since a caller can queue a line while the pass is
        /// written, which a reading of the queue itself would then meet. Where the pass takes every
        /// line queued, the line queued last is among them and is no longer the line a drop is
        /// counted on, since the owner reads what was counted on a line once its pass has taken it.
        /// </remarks>
        private void Take(List<T> pass)
        {
            var count = Math.Min(_queued.Count, _bound);
            foreach (var line in _queued)
            {
                if (pass.Count == count)
                {
                    break;
                }

                pass.Add(line);
            }

            if (count == _queued.Count)
            {
                _last = null;
            }
        }

        /// <summary>
        /// Removes the lines a pass has written from the head of the queue. Called under the
        /// queue's lock.
        /// </summary>
        /// <remarks>
        /// Room has come where this takes the queue below the bound from the bound or past it, so
        /// whoever waits for room is woken: every waiter, since a pulse to a single waiter could
        /// reach a drain in place of a caller. Only there, since a caller waits for room only at
        /// the bound or past it, and only a removal takes the queue below it.
        /// </remarks>
        private void Remove(int count)
        {
            var full = _queued.Count >= _bound;
            for (var i = 0; i < count; i++)
            {
                _queued.Dequeue();
            }

            if (full && _queued.Count < _bound)
            {
                Monitor.PulseAll(_queueLock);
            }
        }

        /// <summary>
        /// Runs a call that touches the file below normal priority, unless the writer runs at
        /// normal priority for good, and comes back to normal whatever it threw.
        /// </summary>
        /// <remarks>
        /// The owner's write calls it, where the writer lowers itself, on the writer's thread,
        /// around the calls that touch its file and take no lock of the plugin's: an exception they
        /// throw is judged by the owner's filter before this comes back to normal, so the filter
        /// has to take no lock either. What they take of the runtime's and of Windows' own is not
        /// the plugin's to control: see <see cref="WriteInTurn"/>.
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
        /// Lowers the writer below normal priority, unless it runs at normal priority for good,
        /// which a writer that does not lower itself does from the start.
        /// </summary>
        /// <remarks>
        /// The writer's own call, before it waits for work and before a file call. Read again after
        /// the lowering, behind a barrier, so that a raise for good that came just before the
        /// lowering is still found and the lowering taken back: <see cref="Close"/> writes that the
        /// writer runs at normal priority for good before it raises it, and the two changes to the
        /// writer's priority are made in turn, so where the lowering comes after the raise, the
        /// reading after the lowering comes after that write and finds it.
        /// </remarks>
        private void Lower()
        {
            if (Volatile.Read(ref _hurried))
            {
                return;
            }

            _writer.Priority = ThreadPriority.BelowNormal;
            Thread.MemoryBarrier();
            if (Volatile.Read(ref _hurried))
            {
                _writer.Priority = ThreadPriority.Normal;
            }
        }
    }
}
