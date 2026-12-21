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
    /// see <see cref="QueueBound"/>. The writer, `LineWriter`, lives as long as the audit, since a
    /// thread started for a refused value's line against nothing for a name the entry does not hold
    /// would be a smaller copy of the very difference that handing lines over takes away.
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
        /// <remarks>
        /// Checked before each pass of the writer, which appends every line waiting at once, so a
        /// file set aside has passed this by at most the lines of a pass, <see cref="QueueBound"/>
        /// at most, which are well under a megabyte.
        /// </remarks>
        public const long RollAt = 8 * 1024 * 1024;

        /// <summary>
        /// How many lines may wait for the writer, the lines it is writing among them, before a
        /// line recorded on a connection waits for room: a thousand.
        /// </summary>
        /// <remarks>
        /// **A line waits for room rather than being dropped**, the operator's ruling of
        /// 2026-12-20, because locking clients out is better than losing audit lines. On storage
        /// that answers, the writer keeps the queue near empty, so the bound is met once the
        /// storage has stopped answering, or where other programs keep the cores busy enough that
        /// the writer, below normal priority, falls behind, `LineWriter.WriteInTurn`. Every line
        /// held to it is a line already answered that a crash would lose: the bound is what that
        /// cost is counted in. A thousand is the burst a single client is allowed at once,
        /// `DecisionPace.Burst`, so a client spending its whole burst against a writer that has
        /// stopped meets the bound and goes no further, and a thousand lines are well under a
        /// megabyte. The queue is made with room for that many, so that a line added below the
        /// bound never grows it.
        /// </remarks>
        public const int QueueBound = 1000;

        private readonly string _path;
        private readonly IGateLog _log;
        private readonly GateIncidents _incidents;
        private readonly Func<bool> _mayNotWait;

        // The audit's own writer, and null where nothing is kept.
        private readonly LineWriter<AuditEntry> _lines;

        // Whether a line handed over after the writer ended, or released from waiting for room as
        // it was told to, has been reported: set once, by whichever such line comes first.
        private int _closedReported;

        // The writer's alone, since nothing else writes the file: whether the last append failed,
        // which is reported as the failure begins, whether an append has been made since the
        // audit opened, whether a file that could not be set aside has been reported, and how many
        // decisions have not been written since the file last took a pass.
        private bool _reported;
        private bool _appended;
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
                _log.Error(
                    "no audit file could be named, so no decision this session makes is being " +
                    "recorded. Set " + AuditFileVariable + " to the full path of a file and " +
                    "restart KeePass.", null);
                return;
            }

            _log.Info("decisions are being recorded to " + _path);

            // Last, once everything the writer reads is set.
            _lines = new LineWriter<AuditEntry>("KeePassGate audit", QueueBound, Write);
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
        /// the scheduler does around the step is in `LineWriter.WriteInTurn`, and it is not the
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
        /// line is in the file, or far longer where other programs keep the processor busy, and a
        /// process that ends in between loses the line. An ordinary exit waits for the writer,
        /// <see cref="Drain"/>, for `PluginFiles.ExitWait` at most, and a line still queued
        /// when the process ends is lost, which `docs/audit.md` states.
        ///
        /// **Past <see cref="QueueBound"/>, a line recorded on a connection waits for room**, with
        /// no limit on the wait, and is then queued: no line is dropped for the bound. A line
        /// recorded where the thread may not wait, KeePass's own and a thread holding it still, is
        /// queued past the bound at once, since KeePass's window may not wait on the file however
        /// long the storage takes.
        ///
        /// **Every line keeps its place**, since the writer takes the lines in the order they were
        /// queued, `LineWriter`, so a pairing's line, queued inside the write that admits the
        /// client and before the client holds its certificate, is never written after the first
        /// request of the client it admitted, and each connection's own lines keep their order.
        ///
        /// **A line handed over once the writer has ended is lost**, counted in <see cref="Lost"/>
        /// and stated once in the log, and so is a line that still finds the queue full when the
        /// close, <see cref="Close"/>, lets it go from waiting for room, which the close does so
        /// that no connection waits on a writer that is ending. The writer ends only once the
        /// audit is closed, and only once it has written every line queued until then. The log's
        /// writer is never ended, so the statement reaches the log's file for as long as KeePass
        /// runs.
        /// </remarks>
        public void Record(AuditEntry entry)
        {
            if (entry == null || _lines == null)
            {
                return;
            }

            if (_lines.Hand(entry, !_mayNotWait()) == Handed.Queued)
            {
                return;
            }

            Interlocked.Increment(ref _lost);
            if (Interlocked.Exchange(ref _closedReported, 1) != 0)
            {
                return;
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
            if (_lines == null)
            {
                return;
            }

            _lines.WaitForRoom(!_mayNotWait());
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
        /// waits for it: see `LineWriter.WriteInTurn`.
        /// </remarks>
        internal void Close()
        {
            if (_lines != null)
            {
                _lines.Close();
            }
        }

        /// <summary>
        /// Closes the audit, as <see cref="Close"/> does, without waiting for its writer.
        /// </summary>
        /// <remarks>
        /// The only disposable the audit holds is its writer, whose event the writer's thread
        /// releases itself as it ends: see `LineWriter.Dispose`.
        /// </remarks>
        public void Dispose()
        {
            if (_lines != null)
            {
                _lines.Dispose();
            }
        }

        /// <summary>
        /// Waits until every line handed over so far is written, and, once the audit is closed,
        /// until its writer has ended, or until <paramref name="within"/> has passed, and answers
        /// whether that came.
        /// </summary>
        /// <remarks>
        /// For KeePass exiting, the one moment its thread waits for this file, and only briefly:
        /// `PluginFiles.ExitWait` states for how long and why. An audit that keeps nothing has no
        /// writer, and nothing to wait for.
        /// </remarks>
        internal bool Drain(TimeSpan within)
        {
            return _lines == null || _lines.Drain(within);
        }

        /// <summary>
        /// Shapes the lines of a pass and appends them, on the writer's thread, which is the only
        /// thread that writes the file.
        /// </summary>
        /// <remarks>
        /// **A single roll and a single append for the whole pass**, however many lines it
        /// carries, with a single look for the directory beside them, since each touches the file
        /// system below normal priority and on a busy host each such call can wait seconds for the
        /// scheduler, `LineWriter.WriteInTurn`. A line that cannot be
        /// shaped is counted and left out, and the others are written. An append the file refuses
        /// costs every line of the pass, counted in <see cref="Lost"/> and reported as a single
        /// failure. The roll comes before the append, so the file can pass <see cref="RollAt"/> by
        /// the lines of a pass before it is set aside.
        ///
        /// **An append that fails part way can leave the start of its text in the file**, which a
        /// share can do, so lines counted in <see cref="Lost"/> can be in the file, whole or
        /// cut short. The next pass after a failed append therefore begins with a line break where
        /// the file ends partway through a line, or cannot be read to find out,
        /// `PluginFiles.EndsInsideLine`, so that its first line is never joined onto what was left.
        /// So does the first pass since the audit opened, where the file can be read and ends
        /// partway through a line, which a KeePass that ended in the middle of an append leaves.
        ///
        /// **Total, since the writer's thread is a root**, `LineWriter.WriteInTurn`: the shaping
        /// catches everything for the reason it gives, every file call is filtered by
        /// `Expected.OfStorage`, and the log and the incidents are total. Anything added here has
        /// to keep that true. The roll and the append touch the file below normal priority,
        /// `LineWriter.Unhurried`, and what reports them runs at normal priority once each call
        /// has returned, since the log's and the incidents' locks are taken by KeePass's thread
        /// and the connections as well.
        /// </remarks>
        private void Write(IReadOnlyList<AuditEntry> entries)
        {
            var text = new StringBuilder();
            var shaped = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                string line;

                try
                {
                    line = entries[i].Line();
                }
                // codeql[cs/catch-of-all-exceptions] the audit line its writer shapes, which may not end the writer
                catch (Exception error)
                {
                    // Deliberately everything, and for the reason the log gives about its own
                    // formatting: the writer's thread is a root, so an exception the audit added
                    // of its own would end KeePass's process, and every line still queued with it,
                    // where the audit exists to watch passively. Shaping the line inside the
                    // storage filter below was worse than that. `ArgumentOutOfRangeException`
                    // derives from `ArgumentException`, so a bad moment was caught there and
                    // reported as a file that could not be written, naming a path that was never
                    // the trouble.
                    //
                    // **Counted as an incident, every time**, because nothing a line is made of
                    // can fail but a defect here, and the audit is no part of how an incident is
                    // reported, so recording an incident adds nothing that could come back. Logged
                    // once instead, a defect would hide every later decision behind one line, with
                    // nothing on the window under Tools.
                    Interlocked.Increment(ref _lost);
                    _incidents.Record(
                        "an audit line could not be written down, and is lost", error);
                    continue;
                }

                text.Append(line).Append(Environment.NewLine);
                shaped++;
            }

            if (shaped == 0)
            {
                return;
            }

            // Made at normal priority, before either file call.
            var whole = text.ToString();

            try
            {
                _lines.Unhurried(Roll);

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
                _lines.Unhurried(() =>
                {
                    var directory = IoPath.GetDirectoryName(_path);
                    if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    // After an append that failed, or that never came since the audit opened,
                    // either of which can have left part of a line in the file: see the remarks.
                    var torn = _reported
                        ? PluginFiles.EndsInsideLine(_path, true)
                        : !_appended && PluginFiles.EndsInsideLine(_path, false);
                    Append(torn ? Environment.NewLine + whole : whole);
                });
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                Interlocked.Add(ref _lost, shaped);
                _unrecorded += shaped;

                if (!_reported)
                {
                    _reported = true;
                    _log.Error("the audit could not be written to " + _path +
                               ", so decisions are not being recorded until it can be", error);
                }

                return;
            }

            _appended = true;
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
        /// file that did roll gives once those lines have gone. A file that did roll can have
        /// passed its bound, <see cref="RollAt"/>, by the lines of the writer's last pass on it, so
        /// the first of its lines can go unread the same way.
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
