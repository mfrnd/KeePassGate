using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace KeePassGate.Diagnostics
{
    /// <summary>
    /// Writes to <see cref="Trace"/>, and to a file as well: the one the environment names, or one
    /// beside the audit, under this account's own application data.
    /// </summary>
    /// <remarks>
    /// **A file whether or not anybody asked for one**, because what the plugin shows sends the
    /// operator to the log, and a log that reached only a debugger was one that nobody following
    /// that pointer could find. It is also what an automated end to end test reads to find out what
    /// the plugin did inside a KeePass it does not otherwise have a handle on, and the test names a
    /// file of its own so that its lines stay out of the account's.
    ///
    /// **Bounded the way the audit is.** At <see cref="RollAt"/> the file is set aside and a new
    /// one begun, and one previous file is kept. This is written on every machine the plugin is
    /// installed on, and a connection writes a line, so a file with no bound would grow for as long
    /// as the plugin is used.
    ///
    /// Nothing here throws. A log that cannot be written is worth less than a running password
    /// manager, so a line the file will not take is dropped, the failure is reported to
    /// <see cref="Trace"/> once as it begins, and the file is tried again with the next lines.
    ///
    /// **Nothing waits for the file.** Every line goes to the trace at once and is handed to a
    /// writer of the log's own, which writes the lines in the order they were handed over, up to a
    /// bound past which a line is dropped and counted: see the constructor.
    /// </remarks>
    public sealed class TraceGateLog : IGateLog, IDisposable
    {
        /// <summary>
        /// Names the file to append to in place of the default. Read from the environment rather
        /// than from KeePass's configuration so that a test can set it without writing to the
        /// host's settings.
        /// </summary>
        public const string LogFileVariable = "KEEPASSGATE_LOG_FILE";

        /// <summary>What the file is called when nothing names one.</summary>
        public const string DefaultFileName = "plugin.log";

        /// <summary>
        /// How large the file grows before the last one is set aside: the audit's bound, which a
        /// text editor still opens.
        /// </summary>
        /// <remarks>
        /// Checked before each pass of the writer, which appends every line waiting at once, as
        /// the audit's does, so a file set aside has passed this by at most the lines of a pass,
        /// <see cref="QueueBound"/> at most.
        /// </remarks>
        public const long RollAt = 8 * 1024 * 1024;

        /// <summary>
        /// How many lines may wait for the log's writer, the lines it is writing among them, before
        /// a line is dropped: 4096.
        /// </summary>
        /// <remarks>
        /// **A line past it is dropped and counted rather than waited for**, the operator's ruling
        /// of 2026-12-21, and the reverse of the audit's, `JsonLinesAudit.QueueBound`. An audit
        /// line is evidence, and holding a request for room is the price of keeping it; a log line
        /// is a diagnostic the trace has already had, and a thread held for a log line was the
        /// fault this writer was made for: see the constructor.
        ///
        /// **On storage that answers, the writer keeps the queue near empty**, so the bound is met
        /// once the storage has stopped answering, or once lines come faster than it takes them.
        /// 4096 is more than the requests the audit holds make by themselves while the same storage
        /// stalls: each request the audit's thousand lines answer logs a line or two as its
        /// connection is served, the connections held past that are capped by
        /// `GateOptions.MaxConnections`, and the thread accepting them logs a refusal at the
        /// ceiling once a minute at most, `GateListener.Refused`.
        ///
        /// **It bounds nothing else.** Every connection naming a database logs a line as it is
        /// served or turned away, a handshake that fails and a database that is locked or cannot be
        /// served among them, and no such line is paced, so a program that can name the database,
        /// which every paired client can, fills the queue within seconds by making such connections
        /// as fast as it can. A connection past the ceiling is still refused then, since refusing
        /// waits for nothing, and the line refusing it is dropped and counted like any other; on
        /// storage that has stalled, a line the queue kept reaches the file only once the storage
        /// answers again.
        ///
        /// A typical line is a few hundred bytes, so a full queue holds about a megabyte, and room
        /// for 4096 references is made at once, below the size at which the runtime puts an array
        /// in its large object heap.
        /// </remarks>
        public const int QueueBound = 4096;

        // What the file is written in: UTF-8, with no byte order mark.
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly string _filePath;
        private readonly Func<DateTime> _clock;

        // The log's writer, or null where the log is kept in no file.
        private readonly LineWriter<LogLine> _lines;

        // Touched by the writer's thread alone, in `WriteLines`, and so under no lock: whether the
        // file not being set aside has been reported, whether the last pass could not be written
        // and how many lines have not been since the file last took a pass, whether a pass has
        // been written since the log opened, and how many lines were dropped behind a line the
        // file did not take, with when the first and the last were logged, which the next line the
        // file takes carries.
        private bool _rollReported;
        private bool _failing;
        private bool _appended;
        private int _missed;
        private long _carried;
        private DateTime _firstCarried;
        private DateTime _lastCarried;

        /// <summary>
        /// Writes to the file the environment names, or to one beside the audit, which is also
        /// where it writes when the environment names something that is not a path.
        /// </summary>
        public TraceGateLog()
            : this(PluginFiles.Resolve(LogFileVariable, DefaultFileName, out var refused), refused, null)
        {
        }

        public TraceGateLog(string filePath)
            : this(filePath, null, null)
        {
        }

        internal TraceGateLog(string filePath, Func<DateTime> clock)
            : this(filePath, null, clock)
        {
        }

        /// <summary>The log at this path, by this clock, beginning with a name refused in its place.</summary>
        /// <remarks>
        /// **Nobody waits for the file**, the operator's ruling of 2026-12-21: not KeePass's own
        /// thread, not a connection, and not the thread accepting them. A line goes to the trace at
        /// once, on the thread that logs it, and is handed to the log's writer, `LineWriter`, which
        /// writes the lines in the order they were handed over, so every line keeps its place.
        /// Each thread used to write its own line in place, under a lock of the log's, and only
        /// KeePass's thread and a thread holding it still handed theirs over. By default the log is
        /// beside the audit, so storage that stopped answering held every connection on the log as
        /// well, and the thread accepting them on the line it logs for a connection refused at the
        /// ceiling: connections past it waited unaccepted, with nothing logged, where the audit's
        /// own bound relies on their being refused, `DESIGN.md` §120.
        ///
        /// **Past <see cref="QueueBound"/> a line is dropped and counted**, whichever thread logs
        /// it, rather than waited for. The count is kept on the line queued last, which the dropped
        /// line would have followed, and is written as a single line after it once the file takes
        /// it, naming how many lines were dropped and when the first of them was logged, stamped
        /// with when the last was: see <see cref="WriteLines"/>. A dropped line still reaches the
        /// trace, and the first drop is reported there too, once until the writer has caught up.
        ///
        /// **A drop is no incident**, and the window under Tools counts none: storage that does not
        /// answer is no defect of the plugin's, every line dropped is a line the trace still had,
        /// and the line the file is given once it answers again is where the operator finds it.
        ///
        /// **The writer runs for as long as the process does.** An ordinary exit waits for it,
        /// briefly: what KeePass logs as it closes, the gate stopping among it, is handed over just
        /// before the process ends, and the writer is a background thread, ended with the process
        /// wherever it had got to. So `Terminate` waits for it, <see cref="Drain"/>, once the
        /// audit's writer has been waited for, within what is left of `PluginFiles.ExitWait`, and
        /// then lets the process end anyway, so that storage that does not answer never keeps
        /// KeePass's process alive or holds up a logoff. It does not end the writer. A line logged
        /// after the wait, such as the audit's statement that a decision went unrecorded, is still
        /// written while the process lives; and after a load the plugin refused, after which
        /// KeePass carries on, whatever a teardown that failed part way left reporting here is
        /// still written for the rest of the session, at the cost of a thread waiting for lines. A
        /// line still queued when the process ends is lost, however the process ends, closed or
        /// crashed, which `docs/getting-started.md` states.
        ///
        /// **The writer runs at normal priority throughout**, waiting for work and touching the
        /// file alike, where the audit's lowers itself for both: `LineWriter.WriteInTurn` explains
        /// why the log's has no reason to, and what lowering itself cost it on a busy host. So the
        /// exit's wait for it is never spent on a writer the scheduler has not run, whatever the
        /// audit's wait left of it.
        ///
        /// **The writer is a root**, in the sense `GateIncidents` means: its thread has nothing
        /// above it, and an exception escaping it ends the process. It is safe the way the accept
        /// thread is, `DESIGN.md` §141: what it writes goes through
        /// <see cref="WriteLines"/>, whose every call is filtered or guarded like the rest of this
        /// log. Anything added there has to keep that true.
        /// </remarks>
        /// <param name="refused">
        /// What <see cref="LogFileVariable"/> held when it named no path, which the first line
        /// names beside where the log is kept instead, or null when nothing was refused.
        /// </param>
        internal TraceGateLog(string filePath, string refused, Func<DateTime> clock)
        {
            _filePath = string.IsNullOrEmpty(filePath) ? null : filePath;
            _clock = clock ?? (() => DateTime.UtcNow);

            if (_filePath != null)
            {
                _lines = new LineWriter<LogLine>(
                    "KeePassGate log", QueueBound, WriteLines, Count, false);
            }

            if (refused != null)
            {
                Warn(LogFileVariable + " names " + refused + ", which is not a path, so the log is kept " +
                     (_filePath == null ? "in no file and reaches debug output alone" : "at " + _filePath));
            }
        }

        public void Info(string message)
        {
            Write(GateLogFormat.InfoLevel, message, null);
        }

        public void Warn(string message)
        {
            Write(GateLogFormat.WarnLevel, message, null);
        }

        public void Error(string message, Exception error)
        {
            Write(GateLogFormat.ErrorLevel, message, error);
        }

        public void Unexpected(string message, Exception error)
        {
            Write(GateLogFormat.UnexpectedLevel, message, error);
        }

        /// <summary>
        /// Ends the log's writer once it has written every line handed over, without waiting for
        /// it: <see cref="Drain"/> is the wait.
        /// </summary>
        /// <remarks>
        /// Only a test disposes a log, so that no writer it made outlives it: the plugin's own log
        /// is never ended, as the constructor explains. A line logged after this reaches the trace
        /// alone.
        /// </remarks>
        public void Dispose()
        {
            if (_lines != null)
            {
                _lines.Dispose();
            }
        }

        /// <summary>
        /// Waits until every line handed over so far is written, and, once the log is disposed,
        /// until its writer has ended, or until <paramref name="within"/> has passed, and answers
        /// whether that came.
        /// </summary>
        /// <remarks>
        /// The log's turn in the exit's wait, after the audit's, which leaves the writer running,
        /// so that a line logged after the wait is still written; and what a test waits on before
        /// it reads the file, since a line is in it only once the writer has written it.
        /// </remarks>
        internal bool Drain(TimeSpan within)
        {
            return _lines == null || _lines.Drain(within);
        }

        private void Write(string level, string message, Exception error)
        {
            LogLine line;
            try
            {
                var at = _clock();
                line = new LogLine(at, GateLogFormat.Line(at, level, message, error));
            }
            // codeql[cs/catch-of-all-exceptions] the log the catch-alls report to, which may not throw
            catch (Exception)
            {
                // Deliberately everything, and the one rule this file lives by. A logger is called
                // from inside catch handlers, the catch-alls among them, so it may never add
                // an exception of its own, which would escape the very catch reporting through it.
                // Formatting reaches Exception.ToString on an object this plugin did not write.
                return;
            }

            try
            {
                Trace.WriteLine(line.Text);
            }
            // codeql[cs/catch-of-all-exceptions] a trace listener can throw anything, and the log may not
            catch (Exception)
            {
                // A trace listener is somebody else's code, attached by somebody else, and it can
                // throw anything at all. Losing the line is the lesser failure.
            }

            if (_lines == null)
            {
                return;
            }

            // Never waits for room: a caller that may wait is a caller the writer would hold at
            // the bound, and nothing is held for the log. Whether the drop is the first since the
            // writer last caught up is decided under the writer's own lock, so a run of drops is
            // reported once however the writer and the callers interleave. A line handed over once
            // the log is disposed, which only a test does, has no writer left and reaches the trace
            // alone.
            if (_lines.Hand(line, false) == Handed.FirstDropped)
            {
                ToTrace(line.At, "log file behind by more than its queue holds, so lines reach the trace" +
                        " alone until it catches up", null);
            }
        }

        /// <summary>
        /// Counts a dropped line on the line queued last, which it would have followed. Called by
        /// the writer under its queue's lock, so it takes no lock and throws nothing.
        /// </summary>
        private static void Count(LogLine last, LogLine dropped)
        {
            if (last.Dropped == 0)
            {
                last.FirstDropped = dropped.At;
            }

            last.Dropped++;
            last.LastDropped = dropped.At;
        }

        /// <summary>
        /// Writes the lines of a pass, on the writer's thread: the file set aside where it has
        /// reached its bound, then the lines, after the lines counting what earlier lines left out
        /// of the file, each before the line counting the lines dropped behind it.
        /// </summary>
        /// <remarks>
        /// **A single roll and a single append for the whole pass**, however many lines it
        /// carries, as the audit's writer does, so that a log behind by many lines opens the file
        /// once to catch up rather than once a line. An append the file refuses costs every line
        /// of the pass, and the roll comes before it, so the file can pass <see cref="RollAt"/> by
        /// the lines of a pass before it is set aside.
        ///
        /// **Tried again at every pass, as the audit is**, because not every failure lasts. A
        /// program reading the file without letting anybody write to it stops every append for
        /// exactly as long as it holds the file, and then the next append works: given up on after
        /// a single failure, the file stayed silent for the rest of the session behind a single
        /// line to the trace, while everything the plugin shows sends the operator to it. The
        /// failure is reported to the trace once when it begins, since a line written through this
        /// log would come straight back here, and its end goes into the file, with what it cost.
        ///
        /// **The lines dropped are counted in the file as a single line, written with the line
        /// they came after.** The count comes with the line queued last before the drops, and is
        /// written straight after it, in the same append, stamped with when the last line dropped
        /// was logged, so the file reads in the order the lines were handed over, and setting the
        /// file aside never parts a count from its line. **Where that line is not written, its
        /// count is carried** to the next pass the file takes, and written first, ahead of the line
        /// naming how many went unwritten and of the lines themselves, since every line it counts
        /// was handed over before them. A count is no line the trace had, so it is never counted
        /// among those not written. **A count still carried when the writer can no longer write is
        /// lost**, which is only as the process ends with the file still refusing, since the
        /// plugin never ends its log's writer, and the trace had every line it counts.
        ///
        /// **Total, by what it calls**, because its thread is a root: every call that touches the
        /// file is filtered by `Expected.OfStorage`, and what is formatted inside the filter is a
        /// moment that was already formatted once inside the catch of <see cref="Write"/>. All of
        /// it runs at normal priority, the calls that touch the file as well as the reports to the
        /// trace, whose lock every thread logging a line takes too: see the constructor.
        /// </remarks>
        private void WriteLines(IReadOnlyList<LogLine> lines)
        {
            try
            {
                Roll();
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                // Its own attempt, as the audit's is: setting the file aside bounds it and is no
                // condition for writing to it, and a viewer holding the previous file, which is
                // how anything following a log holds it, would otherwise end the log for the rest
                // of the session. Reported once until it works again, and to the trace alone: a
                // line written through this log would come straight back here.
                if (!_rollReported)
                {
                    _rollReported = true;
                    ToTrace(null, "log file not set aside, so it grows past its bound", error);
                }
            }

            try
            {
                Append(lines);
            }
            catch (Exception error) when (Expected.OfStorage(error))
            {
                // Every way a path can be unusable: gone, locked, forbidden, or not a path at
                // all, named once in `Expected` now that the audit needs the same list. Two
                // spellings of one list can only ever be found to disagree by a failure neither
                // anticipated.
                _missed += lines.Count;
                for (var i = 0; i < lines.Count; i++)
                {
                    Carry(lines[i]);
                }

                if (!_failing)
                {
                    _failing = true;
                    ToTrace(null, "log file not written, so lines reach the trace alone until it can be", error);
                }

                return;
            }

            _failing = false;
            _appended = true;
            _missed = 0;
            _carried = 0;
        }

        /// <summary>
        /// Adds the count a line brought, which was not written with it, to the count the next
        /// pass the file takes carries. Called for the lines of a pass in their order, so the
        /// first moment carried is the earliest and the last the latest.
        /// </summary>
        private void Carry(LogLine line)
        {
            if (line.Dropped == 0)
            {
                return;
            }

            if (_carried == 0)
            {
                _firstCarried = line.FirstDropped;
            }

            _carried += line.Dropped;
            _lastCarried = line.LastDropped;
        }

        /// <summary>
        /// Adds the lines of a pass to the file, with the lines <see cref="WriteLines"/> names
        /// around them, making the directory they go in first.
        /// </summary>
        /// <remarks>
        /// **The whole text in a single write.** Written line by line, a long line, such as a stack
        /// trace, on a disk that filled could leave the carried count in the file and fail on the
        /// rest, and the next pass the file took wrote the count again. What remains is what
        /// Windows does with a single write that fails part way, which a share can do: the part it
        /// wrote stays in the file, the lines it held are counted among those not written, and the
        /// counts it held are written again with the next pass, which begins with a line break
        /// where the file ends partway through a line, or cannot be read to find out,
        /// `PluginFiles.EndsInsideLine`, so that its first line is never joined onto what was left.
        /// So does the first pass since the log opened, where the file can be read and ends partway
        /// through a line, which a KeePass that ended in the middle of a write leaves. The stream
        /// the text goes through keeps none of it back, see <see cref="Appending"/>.
        /// </remarks>
        private void Append(IReadOnlyList<LogLine> lines)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var text = new StringBuilder();
            var torn = _failing
                ? PluginFiles.EndsInsideLine(_filePath, true)
                : !_appended && PluginFiles.EndsInsideLine(_filePath, false);
            if (torn)
            {
                // After a pass the file refused, or before the first since the log opened, either
                // of which can have left part of a line behind.
                text.AppendLine();
            }

            if (_carried > 0)
            {
                text.AppendLine(Counted(_carried, _firstCarried, _lastCarried));
            }

            if (_failing)
            {
                text.AppendLine(GateLogFormat.Line(
                    lines[0].At,
                    GateLogFormat.WarnLevel,
                    "the log file is being written again, and " + Lines(_missed) +
                    " written while it could not be are not in it",
                    null));
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                text.AppendLine(line.Text);

                if (line.Dropped > 0)
                {
                    text.AppendLine(Counted(line.Dropped, line.FirstDropped, line.LastDropped));
                }
            }

            var bytes = Utf8.GetBytes(text.ToString());

            using (var stream = Appending(_filePath))
            {
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>
        /// The file at <paramref name="path"/>, opened to append to and shared so that a reader
        /// can watch it while KeePass is running.
        /// </summary>
        /// <remarks>
        /// **A buffer of a single byte**, which every write goes past, so that the text reaches the
        /// file in the call that writes it and a write the file refuses leaves nothing behind.
        /// Through a buffer as large as the default, a text shorter than the buffer stayed in it
        /// when the flush after the write failed, and the stream wrote it as it was disposed: where
        /// what refused the flush was a byte-range lock let go in between, the text was in the file
        /// while the log counted its line as missed, and a count the text held was written again
        /// with the next line. Measured on .NET Framework 4.8.1, and pinned by
        /// `A_write_the_file_refuses_leaves_nothing_for_the_stream_to_write_as_it_is_disposed`.
        /// </remarks>
        internal static FileStream Appending(string path)
        {
            return new FileStream(
                path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite, bufferSize: 1);
        }

        /// <summary>
        /// The line counting lines dropped, logged from <paramref name="first"/> to
        /// <paramref name="last"/>, and stamped with the last.
        /// </summary>
        private static string Counted(long dropped, DateTime first, DateTime last)
        {
            return GateLogFormat.Line(
                last,
                GateLogFormat.WarnLevel,
                "the log file fell behind by more than its queue holds, so " + Lines(dropped) +
                " logged from " + Moments.Log(first) + " on are not in it",
                null);
        }

        /// <summary>
        /// Sets the file aside once it has reached <see cref="RollAt"/>, keeping one previous file.
        /// </summary>
        /// <remarks>
        /// **It goes by what the ACLs allow, as the audit's does**, through
        /// `PluginFiles.SetAside`. The log is beside the audit by default, so a directory sealed
        /// against adding files for an append-only audit holds the log too. There a process with
        /// the backup and restore privileges enabled set the log aside and then could not make the
        /// next file, which gave the log up for the session; and wherever the log's own ACL lets
        /// it be removed, any process lost the previous file to the removal before the rename was
        /// refused.
        /// </remarks>
        private void Roll()
        {
            var file = new FileInfo(_filePath);
            if (!file.Exists || file.Length < RollAt)
            {
                return;
            }

            PluginFiles.SetAside(_filePath);
            _rollReported = false;
        }

        /// <summary>
        /// Writes a report about the log to the trace alone, where a line written through the log
        /// would come straight back here, stamped as the line it is about was or, where it is about
        /// none, by the clock.
        /// </summary>
        private void ToTrace(DateTime? at, string message, Exception error)
        {
            try
            {
                Trace.WriteLine(GateLogFormat.Line(at ?? _clock(), GateLogFormat.WarnLevel, message, error));
            }
            // codeql[cs/catch-of-all-exceptions] the log the catch-alls report to, which may not throw
            catch (Exception)
            {
                // As above: there is nowhere left to report a logger that cannot report.
            }
        }

        private static string Lines(long count)
        {
            return count == 1
                ? "1 line"
                : count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " lines";
        }

        /// <summary>
        /// A line as it was logged, with when, and the lines dropped while it was the line queued
        /// last.
        /// </summary>
        private sealed class LogLine
        {
            internal LogLine(DateTime at, string text)
            {
                At = at;
                Text = text;
            }

            internal DateTime At { get; }

            internal string Text { get; }

            // Written under the writer's queue lock while this is the line queued last and not yet
            // taken, and read by the writer once a pass has taken this line, after which nothing
            // writes them again.
            internal long Dropped { get; set; }

            internal DateTime FirstDropped { get; set; }

            internal DateTime LastDropped { get; set; }
        }
    }
}
