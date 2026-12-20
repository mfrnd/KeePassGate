using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Text;
using System.Threading;
using KeePassGate.Diagnostics;
using IoPath = System.IO.Path;

namespace KeePassGate.Audit
{
    /// <summary>
    /// The audit as a file of JSON lines, outside the database.
    /// </summary>
    /// <remarks>
    /// **Outside the database on purpose.** A record of what an agent reached, kept inside the
    /// thing it reached, is a record that whoever compromised the database can edit. It is also a
    /// record nobody can read while KeePass is locked, which is exactly when somebody wants to
    /// read it.
    ///
    /// **A failed write is reported, never fatal.** A full disk, a file somebody opened
    /// exclusively, a directory that has gone away: none of those may stop the gate answering,
    /// because a plugin that refused every request when it could not write a log would be a denial
    /// of service anybody could arrange. A failure is logged when it begins and the decisions it
    /// costs are counted, so one broken path does not turn into a line of noise per request.
    ///
    /// **And the end of a failure is logged too, because not every failure lasts.** A program
    /// reading the file without letting anybody write to it stops every append for exactly as long
    /// as it holds the file, and then the next append works. So the first line written after a
    /// failure states how many decisions went unrecorded in between, and the next failure is
    /// reported in its turn rather than lost behind the first: reporting only ever once claimed
    /// that nothing would be recorded from then on, which was false as soon as the reader let go,
    /// and it left a later failure that did last, a full disk or a directory taken away, with
    /// nothing reported at all. The same holds for setting the file aside.
    ///
    /// **It rolls at a size rather than growing without end.** One previous file is kept, which is
    /// the smallest thing that stops an unbounded file on somebody's disk while leaving the recent
    /// past readable. Anybody who needs more than that is shipping the lines somewhere else, and
    /// this is a line-per-decision format precisely so that they can. A bound by size is a bound
    /// the caller can spend, so how fast one client's lines arrive is held down before they get
    /// here: see `DecisionPace`.
    ///
    /// **Where it is writing is said as it opens**, and so is having nowhere to write. See the
    /// constructor. `docs/audit.md` is the same answer for whoever runs this rather than reads it.
    ///
    /// **Every line is handed to a writer of the audit's own** rather than written by the thread
    /// that records it, so neither an answer nor KeePass's own thread waits on the file, and every
    /// line keeps its place: see <see cref="Record"/>. **Up to a bound**, past which a line
    /// recorded on a connection waits for room and KeePass's own thread still waits for nothing:
    /// see <see cref="QueueBound"/>.
    ///
    /// **It asks for the right to append and no other**, so it goes on working on a file an
    /// administrator has made append only, where it can no longer set the file aside. See
    /// <see cref="Append"/>. That is an arrangement it works under rather than a protection it
    /// gives, since code running as the user is conceded throughout. **And it sets the file aside
    /// only where the ACLs let it, whatever privileges the account holds**, which
    /// `PluginFiles.SetAside` is about.
    /// </remarks>
    public sealed class JsonLinesAudit : IGateAudit, IDisposable
    {
        /// <summary>
        /// Names the file to append to. Read from the environment, like the plugin log, so that a
        /// test can put it somewhere of its own without writing to the host's settings.
        /// </summary>
        public const string AuditFileVariable = "KEEPASSGATE_AUDIT_FILE";

        /// <summary>What the file is called when nothing names a file.</summary>
        public const string DefaultFileName = "audit.jsonl";

        /// <summary>
        /// How large the file grows before it is set aside. Eight megabytes is tens of thousands
        /// of decisions, and small enough that a text editor still opens it.
        /// </summary>
        public const long RollAt = 8 * 1024 * 1024;

        /// <summary>
        /// How many lines may wait for the writer before a line recorded on a connection waits
        /// for room: a thousand.
        /// </summary>
        /// <remarks>
        /// **A line waits for room rather than being dropped**, the operator's ruling of
        /// 2026-12-20, because locking clients out is better than losing audit lines. On storage
        /// that answers, the writer keeps the queue near empty, so the bound is met only once the
        /// storage has stopped answering, and every line held to it is a line already answered
        /// that a crash would lose: the bound is what that cost is counted in. A thousand is the
        /// burst a single client is allowed at once, `DecisionPace.Burst`, so a client spending its
        /// whole burst against a writer that has stopped meets the bound and goes no further, and
        /// a thousand lines are well under a megabyte. The queue is made with room for that many,
        /// so that a line added below the bound never grows it.
        /// </remarks>
        public const int QueueBound = 1000;

        private readonly string _path;
        private readonly IGateLog _log;
        private readonly GateIncidents _incidents;
        private readonly Func<bool> _mayNotWait;

        // The lines handed over and not yet taken by the writer, and where the writer has got to,
        // all under the queue's lock: whether it holds a line it took and has not yet written,
        // whether it has been told to end, whether it has ended, and whether a line handed over
        // after it ended, or released from waiting for room as it was told to, has been reported.
        // Whether it has been told to end is written under the lock and read by the writer outside
        // it as well, `Lower`, which takes no lock.
        private readonly object _queueLock = new object();
        private readonly Queue<AuditEntry> _queued = new Queue<AuditEntry>(QueueBound);
        private bool _writing;
        private bool _closing;
        private bool _ended;
        private bool _closedReported;

        // Set under the queue's lock once a line is queued or the audit is told to end, so that the
        // writer waits for work holding no lock of the plugin's, `WriteInTurn`, and released by the
        // writer as it ends, once nothing can set it again.
        private readonly AutoResetEvent _work = new AutoResetEvent(false);

        // The writer's own thread, which the close raises to normal priority, `WriteInTurn`, and
        // null where nothing is kept.
        private readonly Thread _writer;

        // The writer's alone, since nothing else writes the file.
        private bool _reported;
        private bool _rollReported;
        private int _unrecorded;

        // Counted by the writer, by a line handed over after it ended, and by a line released from
        // waiting for room as it was told to end.
        private int _lost;

        /// <summary>
        /// The audit at this path, with a line that could not be shaped counted in the log alone,
        /// and every thread that records a line free to wait for room.
        /// </summary>
        public JsonLinesAudit(string path, IGateLog log)
            : this(path, log, null, null)
        {
        }

        /// <summary>
        /// Opens the audit, states in the plugin's log where it is writing, and starts its writer.
        /// </summary>
        /// <remarks>
        /// **Said once, as the plugin loads, rather than left to be worked out.** Nothing on a
        /// screen names this file, and the operator's page for it can only give the default; a
        /// machine where `KEEPASSGATE_AUDIT_FILE` is set, or where the default resolved to
        /// somewhere else, is a machine where the only way to find the record of what an agent
        /// reached was to guess at it.
        ///
        /// **And having nowhere is said out loud**, at a level that means something went wrong,
        /// because that is the case worth hearing about: `Record` returns at once, `Lost` stays
        /// zero, the gate answers every request as usual, and not one decision is written down.
        /// An audit that is not being written and an audit with nothing in it look the same in
        /// the place somebody would look, which is the file that is not there. Such an audit
        /// starts no writer, and has nothing to end.
        /// </remarks>
        /// <param name="incidents">
        /// Where a line that could not be shaped is counted, or null for a count of this audit's
        /// own, which reaches the log and no window.
        /// </param>
        /// <param name="mayNotWait">
        /// Whether the thread recording a line may not wait for room, which is true of KeePass's
        /// own thread and of a thread holding it still, or null when every thread may.
        /// </param>
        public JsonLinesAudit(string path, IGateLog log, GateIncidents incidents, Func<bool> mayNotWait)
        {
            _path = string.IsNullOrEmpty(path) ? null : path;
            _log = log ?? NullGateLog.Instance;
            _incidents = incidents ?? new GateIncidents(_log);
            _mayNotWait = mayNotWait ?? (() => false);

            if (_path == null)
            {
                _ended = true;
                _log.Error(
                    "no audit file could be named, so no decision this session makes is being " +
                    "recorded. Set " + AuditFileVariable + " to the full path of a file and " +
                    "restart KeePass.", null);
                return;
            }

            _log.Info("decisions are being recorded to " + _path);

            // Last, once everything the writer reads is set. A background thread, so that storage
            // that does not answer never keeps KeePass's process alive: an exit waits for it no
            // longer than `PluginFiles.ExitWait`. At normal priority, which it leaves only while it
            // holds no lock of the plugin's, for the reason `WriteInTurn` gives.
            _writer = new Thread(WriteInTurn)
            {
                IsBackground = true,
                Name = "KeePassGate audit",
            };
            _writer.Start();
        }

        /// <summary>Where this is writing, or null when nowhere is. The log says it too.</summary>
        public string Path
        {
            get { return _path; }
        }

        /// <summary>Whether anything recorded here is kept, which is whether a file was named.</summary>
        /// <remarks>
        /// A file that cannot be written for now still keeps what it can, so a failing write leaves
        /// this true: having nowhere at all is the one case that keeps nothing.
        /// </remarks>
        public bool Keeps
        {
            get { return _path != null; }
        }

        /// <summary>How many decisions could not be written down. Zero, on a working machine.</summary>
        public int Lost
        {
            get { return Volatile.Read(ref _lost); }
        }

        /// <summary>
        /// The file named by the environment, made absolute, or a file under this user's own
        /// application data.
        /// </summary>
        /// <remarks>
        /// Not beside the `.kdbx`. A database is often on a share or in somebody's cloud folder,
        /// and a record of which agent read which entry does not belong in either.
        ///
        /// `PluginFiles` decides where, for the plugin's log as well, and gives the reason a name
        /// that is not a full path is made into a full path.
        /// </remarks>
        public static string DefaultPath()
        {
            return PluginFiles.Resolve(AuditFileVariable, DefaultFileName);
        }

        /// <summary>
        /// Hands one line to the audit's own writer, which writes it after every line handed over
        /// before it.
        /// </summary>
        /// <remarks>
        /// **Nothing that records a line waits on the file**, the operator's ruling of 2026-12-19,
        /// and a connection waits only for room in a full queue, the ruling of 2026-12-20, below.
        /// What recording runs on its caller's thread is the queue's lock, the wait for room where
        /// the queue is full, the line added and the writer's event set, and a turn charged for a
        /// line that is not written, `AccessCheck.Write`, runs the same but for the line added and
        /// the event set, <see cref="WaitForRoom"/>, so what the two requests run on their own
        /// threads differs by that step alone. The step's own cost depends on the writer and never
        /// on the request: below the bound a line goes into room already made for it, and setting
        /// the event costs a little more where the writer waits on it than where it is busy. What
        /// the scheduler does around the step is in <see cref="WriteInTurn"/>, and it is not the
        /// plugin's to decide. Written on the connection that recorded it, as every line not
        /// recorded on KeePass's thread used to be, a refused protected value's line was appended
        /// before its answer where a name the entry does not hold appended nothing, and every
        /// answer waited for the disk and for every line ahead of it on the file's lock. KeePass's
        /// own thread, which records a line when a pairing, a renewal or a client's revocation of
        /// itself lands, inside the writer's turn, and when the settings dialog's OK puts the
        /// operator's revocation into the database, handed its lines over already, since a slow or
        /// unreachable audit path held KeePass's window for every line written there.
        ///
        /// **The cost is accepted**: an answer can reach its client a few milliseconds before its
        /// line is in the file, and a process that ends in between loses the line. An ordinary
        /// exit waits for the writer, <see cref="Drain"/>, for `PluginFiles.ExitWait` at most, and
        /// a line still queued when the process ends is lost, which `docs/audit.md` states.
        ///
        /// **Past <see cref="QueueBound"/>, a line recorded on a connection waits for room**, with
        /// no limit on the wait, and is then queued: no line is dropped for the bound. A line
        /// recorded where the thread may not wait, KeePass's own and a thread holding it still, is
        /// queued past the bound at once, since KeePass's window may not wait on the file however
        /// long the storage takes.
        ///
        /// **Every line keeps its place.** There is one queue and one writer, which takes the lines
        /// in the order they were queued, so a pairing's line, queued inside the write that admits
        /// the client and before the client holds its certificate, is never written after the
        /// first request of the client it admitted. A line that waited for room takes its place as
        /// it is queued, and lines that waited at once are queued in whichever order their threads
        /// come to the queue's lock, so each connection's own lines keep their order.
        ///
        /// **A line handed over once the writer has ended is lost**, counted in <see cref="Lost"/>
        /// and stated once in the log, and so is a line that still finds the queue full when the
        /// close, <see cref="Close"/>, lets it go from waiting for room, which the close does so
        /// that no connection waits on a writer that is ending. The writer ends only once the
        /// audit is closed, and only once it has written every line queued until then.
        /// </remarks>
        public void Record(AuditEntry entry)
        {
            if (entry == null || _path == null)
            {
                return;
            }

            var mayWait = !_mayNotWait();
            lock (_queueLock)
            {
                if (Room(mayWait))
                {
                    _queued.Enqueue(entry);

                    // Under the lock, so that no line sets the event once the writer has ended and
                    // released it. A writer it wakes takes this lock at normal priority, so a lock
                    // still held here is waited for there and never held below normal. A line
                    // queued after the writer last looked is found when it next looks, which is at
                    // once where it is waiting, since this leaves the event set until it wakes.
                    _work.Set();
                    return;
                }

                Interlocked.Increment(ref _lost);
                if (_closedReported)
                {
                    return;
                }

                _closedReported = true;
            }

            _log.Error(
                "the audit at " + _path + " was closed as the plugin stopped, so no decision still " +
                "waiting for room in its queue or made after that is recorded", null);
        }

        /// <summary>
        /// Waits as long as a line recorded now on this thread would wait for room, and queues
        /// nothing.
        /// </summary>
        /// <remarks>
        /// The wait of <see cref="Record"/> without its line, taken under the same lock in the
        /// same way, so that a full queue holds a turn charged with nothing written as long as it
        /// holds a line. The wait for room at a full queue is the operator's ruling of 2026-12-20,
        /// and this keeps the ruling of 2026-12-19, that two cases answered alike wait alike,
        /// true there too. Returns at once where the thread may not wait or nothing is kept.
        /// </remarks>
        public void WaitForRoom()
        {
            if (_path == null)
            {
                return;
            }

            var mayWait = !_mayNotWait();
            lock (_queueLock)
            {
                Room(mayWait);
            }
        }

        /// <summary>
        /// Waits, where the caller may, until the queue has room or the audit is told to end, and
        /// answers whether a line may be queued now. Called under the queue's lock.
        /// </summary>
        /// <remarks>
        /// A line is queued while the writer has not ended, and, for a caller that may wait, only
        /// below the bound: a caller released by <see cref="Close"/> with the queue still full
        /// queues nothing, so that the plugin's unload never waits for a connection, nor a
        /// connection for a writer that is ending. A caller that may not wait goes past the bound.
        /// </remarks>
        private bool Room(bool mayWait)
        {
            while (mayWait && !_closing && _queued.Count >= QueueBound)
            {
                Monitor.Wait(_queueLock);
            }

            return !_ended && (!mayWait || _queued.Count < QueueBound);
        }

        /// <summary>
        /// Tells the audit's writer to end once it has written every line handed over, without
        /// waiting for it: <see cref="Drain"/> is the wait.
        /// </summary>
        /// <remarks>
        /// For the plugin stopping, which is KeePass exiting and also a load the plugin refused,
        /// after which KeePass carries on: a writer left waiting there would wait for the rest of
        /// the session for lines that never come. Every connection waiting for room is let go as
        /// well, its line lost, so that nothing waits on a writer that is ending. **It raises the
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

                // Every connection waiting for room, which waits on the queue's lock rather than
                // on the writer's event.
                Monitor.PulseAll(_queueLock);
            }
        }

        /// <summary>
        /// Closes the audit, as <see cref="Close"/> does, without waiting for its writer.
        /// </summary>
        /// <remarks>
        /// The only disposable the audit holds is the writer's event, and the writer releases it
        /// itself as it ends. It is the only thread that waits on the event, and on storage that
        /// does not answer it can outlive this call, so releasing the event here could end a
        /// thread with nothing above it. Nothing sets the event once the writer has ended, since a
        /// line and a close set it under the queue's lock and only while the writer has not
        /// ended.
        /// </remarks>
        public void Dispose()
        {
            Close();
        }

        /// <summary>
        /// Waits until every line handed over so far is written, and, once the audit is closed,
        /// until its writer has ended, or until <paramref name="within"/> has passed, and answers
        /// whether that came.
        /// </summary>
        /// <remarks>
        /// For KeePass exiting, the one moment its thread waits for this file, and only briefly:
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
        /// The audit's own writer: each line in the order it was handed over, waiting for the next
        /// between them, until the audit is closed and nothing is left to write.
        /// </summary>
        /// <remarks>
        /// **It lives as long as the audit**, started as the audit opens, rather than started
        /// whenever a line found it idle, as it was while KeePass's thread alone handed lines over.
        /// With every line handed over, that started a thread on nearly every request, and a
        /// thread started for a refused value's line against nothing for a name the entry does not
        /// hold was a smaller copy of the very difference that handing lines over takes away.
        ///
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
        /// the queue's lock held KeePass's thread in <see cref="Record"/>, and every connection
        /// behind it, until Windows ran the writer again, which on a host with no idle core could
        /// be the four seconds the balance set manager waits. So the writer runs at normal priority
        /// except in two places that hold no lock of the plugin's: waiting for work, on an event,
        /// and the roll and the append, <see cref="Unhurried"/>. It raises itself back to normal as
        /// it wakes and as the file call returns, so the queue's lock, where it takes a line and
        /// wakes whoever waits for room, and the locks of the log and the incidents, which
        /// KeePass's thread and the connections take as well, are only ever taken at normal
        /// priority. <see cref="Record"/> and <see cref="Close"/> set the event under the queue's
        /// lock, so a writer woken while that lock is still held waits for it at normal priority,
        /// and nothing can set the event once the writer has ended and released it.
        /// `The_writer_logs_at_normal_priority_and_waits_for_work_below_it` and
        /// `The_writer_is_back_at_normal_priority_as_it_takes_the_line_that_woke_it` pin what a
        /// test can see. No wake is lost: a line queued after the writer found the queue empty sets
        /// the event, which stays set until the writer waits on it, and the close sets it as well,
        /// so a writer told to end finds that out at once.
        ///
        /// **The runtime's and the process's own locks are not the plugin's to control**, as the
        /// scheduler is not. Below normal, the roll and the append allocate and call into Windows,
        /// which takes the runtime's allocator lock and the process heap's lock and, the first time
        /// a call runs, the runtime's locks for loading and initializing code, and none of those
        /// lends priority either.
        ///
        /// **Once the audit is closed, it runs at normal priority to its end**, because the exit
        /// waits for it, for `PluginFiles.ExitWait` at most. Ready below normal on a host with no
        /// idle core and other programs busy at normal priority, a writer woken for the close or
        /// coming back from the disk could wait about four seconds to run: a line KeePass's thread
        /// recorded as it closed was lost on storage that answers, and with nothing queued the exit
        /// waited out its two seconds. So <see cref="Close"/> raises it under the queue's lock
        /// while it has not ended, and <see cref="Lower"/> lowers it no more once the audit is
        /// closing. `Closing_raises_the_writer_to_normal_priority` pins the raise.
        ///
        /// **It is a root**, in the sense `GateIncidents` means: its thread has nothing above it,
        /// and an exception escaping it ends the process. It is safe the way the accept thread is,
        /// `DESIGN.md` §141: what it calls is total or filtered, the shaping catching everything
        /// for the reason it gives, every file call filtered by `Expected.OfStorage`, the queue's
        /// lock, the event and the running thread's own priority set to a defined level throwing
        /// nothing, and the log and the incidents total. Anything added to <see cref="Write"/> has
        /// to keep that true.
        ///
        /// **What waits for storage that does not answer is the queue, and past its bound the
        /// connections.** A write takes as long as the storage makes it take, and every line handed
        /// over meanwhile waits behind it, up to <see cref="QueueBound"/>, past which each
        /// connection recording a line waits for room with its place among the connections the gate
        /// serves at once, `DESIGN.md` §120.
        /// </remarks>
        private void WriteInTurn()
        {
            while (true)
            {
                // At normal priority, as every pass begins: the queue's lock is taken by KeePass's
                // thread and by every connection.
                AuditEntry next = null;
                lock (_queueLock)
                {
                    _writing = false;
                    if (_queued.Count > 0)
                    {
                        next = _queued.Dequeue();
                        _writing = true;

                        // Room has come, so whoever waits for it is woken: every waiter, since a
                        // pulse to a single waiter could reach a drain in place of a connection.
                        // Only as the queue falls below the bound, which every fall from it passes.
                        if (_queued.Count == QueueBound - 1)
                        {
                            Monitor.PulseAll(_queueLock);
                        }
                    }
                    else
                    {
                        // Under the queue's lock, where a line handed over after this either sets
                        // the event waited on below or, once the writer has ended, is counted
                        // lost. Every drain is woken, since nothing is left for it to wait for.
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

                if (next != null)
                {
                    Write(next);
                    continue;
                }

                // Holding no lock of the plugin's, below normal while it waits unless the audit is
                // closing, and back to normal as it wakes.
                Lower();
                _work.WaitOne();
                _writer.Priority = ThreadPriority.Normal;
            }
        }

        /// <summary>
        /// Runs a call that touches the file below normal priority, unless the audit is closing,
        /// and comes back to normal whatever it threw.
        /// </summary>
        /// <remarks>
        /// Only around the roll and the append, which take no lock of the plugin's: an exception
        /// they throw is judged by its filter before this comes back to normal, and
        /// `Expected.OfStorage` takes no lock either. What they take of the runtime's and of
        /// Windows' own is not the plugin's to control: see <see cref="WriteInTurn"/>.
        /// </remarks>
        private void Unhurried(Action touch)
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
        /// Lowers the writer below normal priority, unless the audit is closing.
        /// </summary>
        /// <remarks>
        /// The writer's own call, before it waits for work and before a file call. Read again after
        /// the lowering, behind a barrier, so that a close whose raise came just before the
        /// lowering is still found and the lowering taken back: <see cref="Close"/> writes that the
        /// audit is closing before it raises the writer, and the two changes to the writer's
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

        /// <summary>
        /// Shapes one line and appends it, on the writer's thread, which is the only thread that
        /// writes the file.
        /// </summary>
        private void Write(AuditEntry entry)
        {
            string line;

            try
            {
                line = entry.Line();
            }
            // codeql[cs/catch-of-all-exceptions] the audit line its writer shapes, which may not end the writer
            catch (Exception error)
            {
                // Deliberately everything, and for the reason the log gives about its own
                // formatting: the writer's thread is a root, so an exception the audit added of
                // its own would end KeePass's process, and every line still queued with it, where
                // the audit exists to watch passively. Shaping the line inside the storage filter
                // below was worse than that. `ArgumentOutOfRangeException` derives from
                // `ArgumentException`, so a bad moment was caught there and reported as a file
                // that could not be written, naming a path that was never the trouble.
                //
                // **Counted as an incident, every time**, because nothing a line is made of can
                // fail but a defect here, and the audit is no part of how an incident is reported,
                // so recording an incident adds nothing that could come back. Logged once instead,
                // a defect would hide every later decision behind one line, with nothing on the
                // window under Tools.
                Interlocked.Increment(ref _lost);
                _incidents.Record("an audit line could not be written down, and is lost", error);
                return;
            }

            try
            {
                Unhurried(Roll);

                if (_rollReported)
                {
                    _rollReported = false;
                    _log.Info("the audit at " + _path + " is within its bound again");
                }
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                // Its own attempt, because rotation bounds the file and is not a precondition
                // for writing to it. Sharing the append's `try` meant that once the file passed
                // `RollAt`, anything holding the previous file stopped every later decision
                // being recorded, on a file the append itself would have succeeded on. A reader
                // tailing it counts, and so does a backup. Of the two failures, an audit that
                // grows past its bound is the failure worth having, so it is the failure taken.
                if (!_rollReported)
                {
                    _rollReported = true;
                    _log.Error("the audit at " + _path + " could not be set aside, so it grows" +
                               " past its bound until it can be", error);
                }
            }

            try
            {
                Unhurried(() =>
                {
                    var directory = IoPath.GetDirectoryName(_path);
                    if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    Append(line + Environment.NewLine);
                });
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                Interlocked.Increment(ref _lost);
                _unrecorded++;

                if (!_reported)
                {
                    _reported = true;
                    _log.Error("the audit could not be written to " + _path +
                               ", so decisions are not being recorded until it can be", error);
                }

                return;
            }

            if (_reported)
            {
                // Written again, which a sharing violation is the moment whoever held the file
                // lets go of it. Stated with what it cost, and the next failure is reported in
                // its own turn rather than swallowed by this failure.
                _reported = false;
                _log.Warn("the audit at " + _path + " is being written again, and " +
                          Decisions(_unrecorded) + " made while it could not be are not in it");
                _unrecorded = 0;
            }
        }

        /// <summary>
        /// When each of these clients was last written down, from the file and the file set aside
        /// before it, or null when neither could be read.
        /// </summary>
        /// <remarks>
        /// **For a person choosing between authorities, and for nothing that decides anything.**
        /// Which clients still use an authority is the best evidence of which authority to keep,
        /// and the audit is the only place that records it. A client absent from the answer made no
        /// request the two files still hold, which is not the same as never having connected, and
        /// whatever shows this states as much. Asked by admission key, the certificate a record
        /// admits, so every line naming a certificate under `admissionKey` is a request that
        /// certificate made, but the operator's revocation, which names the certificate it took
        /// away; nothing asks this about a certificate no longer admitted, so that line never
        /// stands in for a request. A pairing names its certificate under `issued`, so a
        /// certificate is last seen by its first request.
        ///
        /// **Cheap because what it reads is bounded**, which is what makes reading on the user
        /// interface thread acceptable: the last <see cref="RollAt"/> of each file at most, whole
        /// lines only, read once, line by line, with the two members this needs found by position
        /// rather than by parsing the line. `at` is always the first member and `admissionKey` is
        /// always written, so neither search can be fooled by anything a node or a reason could
        /// hold: both are this plugin's own text. A line whose `admissionKey` is null, a pairing's,
        /// holds `"admissionKey":null`, which the search for a quoted value does not match, and
        /// every member after it on such a line is a digest, a fixed word or an identifier this
        /// plugin wrote, none of which holds that text either.
        ///
        /// **Bounded here, because the files are not always bounded.** A file that could not be set
        /// aside grows past its bound until it can be, and a file that grew for months was read
        /// whole while KeePass's window waited. What lies before the last stretch of such a file is
        /// not read, so a client seen only there is answered as not seen, which is the answer a
        /// file that did roll gives once those lines have gone.
        ///
        /// Shared for reading and writing both, so a decision being appended while this reads is
        /// neither blocked nor lost.
        /// </remarks>
        public static IDictionary<string, DateTimeOffset> LastSeen(string path, ICollection<string> clients)
        {
            var seen = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(path) || clients == null || clients.Count == 0)
            {
                return seen;
            }

            var wanted = new HashSet<string>(clients, StringComparer.Ordinal);
            var read = false;

            foreach (var file in new[] { path + ".1", path })
            {
                try
                {
                    if (!File.Exists(file))
                    {
                        continue;
                    }

                    using (var stream = new FileStream(
                               file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        var whole = NearTheEnd(stream);
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            read = true;
                            if (!whole)
                            {
                                // The rest of a line that began before the stretch read.
                                reader.ReadLine();
                            }

                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                Seen(line, wanted, seen);
                            }
                        }
                    }
                }
                catch (Exception error) when (Expected.OfStorage(error))
                {
                    // A file that will not open is no evidence about the other, and an answer from
                    // either file is still an answer.
                }
            }

            return read ? seen : null;
        }

        /// <summary>
        /// Puts a file at its last <see cref="RollAt"/>, or leaves it at its start when it holds no
        /// more than that, and answers whether that is where a line begins.
        /// </summary>
        private static bool NearTheEnd(Stream stream)
        {
            var start = stream.Length - RollAt;
            if (start <= 0)
            {
                return true;
            }

            stream.Seek(start - 1, SeekOrigin.Begin);
            return stream.ReadByte() == '\n';
        }

        private const string AtMember = "{\"at\":\"";
        private const string AdmissionKeyMember = "\"admissionKey\":\"";

        private static void Seen(string line, HashSet<string> wanted, IDictionary<string, DateTimeOffset> seen)
        {
            if (!line.StartsWith(AtMember, StringComparison.Ordinal))
            {
                return;
            }

            var member = line.IndexOf(AdmissionKeyMember, StringComparison.Ordinal);
            if (member < 0)
            {
                return;
            }

            var keyStart = member + AdmissionKeyMember.Length;
            var keyEnd = line.IndexOf('"', keyStart);
            var atEnd = line.IndexOf('"', AtMember.Length);
            if (keyEnd < 0 || atEnd < 0)
            {
                return;
            }

            var key = line.Substring(keyStart, keyEnd - keyStart);
            if (!wanted.Contains(key))
            {
                return;
            }

            DateTimeOffset at;
            if (!DateTimeOffset.TryParseExact(
                    line.Substring(AtMember.Length, atEnd - AtMember.Length),
                    Moments.WireFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out at))
            {
                return;
            }

            DateTimeOffset known;
            if (!seen.TryGetValue(key, out known) || at > known)
            {
                seen[key] = at;
            }
        }

        /// <summary>Adds text to the end of the file, asking for the right to append and no other.</summary>
        /// <remarks>
        /// **So that it works on a file an administrator has made append only.** Such a file gives
        /// the account KeePass runs as the right to append and nothing else, beside the two rights
        /// Windows asks for on every open, synchronize and read attributes. `File.AppendAllText`,
        /// which this used, opens with `FileAccess.Write`, every write right at once: on that file
        /// it was refused, and every decision went unrecorded for as long as the plugin ran. A
        /// stream asking for `FileSystemRights.AppendData` alone is let in, and writes at the end.
        /// Measured on .NET Framework 4.8 and pinned by
        /// `A_file_that_allows_only_appending_refuses_AppendAllText_and_takes_the_append_right_alone`.
        ///
        /// It asks for no more on an ordinary file either, since appending is all this does. The
        /// file is shared for reading, as `File.AppendAllText` shared it, so that whatever follows
        /// the log can go on reading it.
        /// </remarks>
        private void Append(string text)
        {
            var bytes = new UTF8Encoding(false).GetBytes(text);

            using (var stream = new FileStream(
                       _path, FileMode.Append, FileSystemRights.AppendData, FileShare.Read, 4096, FileOptions.None))
            {
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        private void Roll()
        {
            var file = new FileInfo(_path);
            if (!file.Exists || file.Length < RollAt)
            {
                return;
            }

            PluginFiles.SetAside(_path);
        }

        private static string Decisions(int count)
        {
            return count == 1
                ? "1 decision"
                : count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " decisions";
        }
    }
}
