using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Tests.Fakes
{
    /// <summary>
    /// A trace listener that does not answer the first line holding both of its texts until the
    /// test lets it go, so that whoever wrote that line is held where it wrote it: the plugin's
    /// log, held inside its report of a write a held file refused, is what the tests of a log on
    /// storage that does not answer use it for, as `HeldLog` holds the audit's writer.
    /// </summary>
    /// <remarks>
    /// **Listening for as long as it lives**, and with the trace's global lock off, which it puts
    /// back as it goes. A listener that does not answer would otherwise hold that lock, and with it
    /// every thread writing a line to the trace, which is every thread logging a line: the test
    /// would measure the trace rather than the log. This listener reports itself safe to call from
    /// any thread, so the trace takes no lock around it either, and a line it is not waiting for
    /// passes it at once.
    ///
    /// **Process-wide**, since the trace is, so a test using it runs alone.
    /// </remarks>
    internal sealed class HeldTrace : TraceListener
    {
        // Whether the line held has yet to come, is being held, or has been let go, or will no
        // longer be held because the listener is being disposed.
        private const int Waiting = 0;
        private const int Holding = 1;
        private const int Done = 2;

        private readonly string _text;
        private readonly string _also;
        private readonly bool _globalLock;
        private int _held;

        /// <summary>
        /// Listens to the trace, holding the first line that holds both texts.
        /// </summary>
        /// <param name="text">Text in the line held, such as the report of a refused write.</param>
        /// <param name="also">What it also holds, such as the path of the file refused.</param>
        public HeldTrace(string text, string also)
        {
            _text = text;
            _also = also;
            _globalLock = Trace.UseGlobalLock;
            Trace.UseGlobalLock = false;
            Trace.Listeners.Add(this);
        }

        /// <summary>
        /// Holds <paramref name="log"/> inside its report of a write the file at
        /// <paramref name="path"/> refused, and lets the file go again, which is where storage
        /// that stops answering holds a log: inside a write, with every line after it waiting
        /// behind it.
        /// </summary>
        /// <remarks>
        /// The line refused is logged on a thread of its own, which ends with the test run however
        /// the test ends, and the file is held only until the report is being held. Whoever wrote
        /// the report is <see cref="Reporter"/>, which is the log's writer. A hold that no longer
        /// comes, because the report it waits for was reworded or is made elsewhere, fails the
        /// test rather than leaving it inconclusive, since every test using this is about the hold.
        /// </remarks>
        public static HeldTrace Stalled(IGateLog log, string path)
        {
            // codeql[cs/missed-using-statement] disposed only when it is not handed back, which no `using` can do
            var held = new HeldTrace("log file not written", path);
            var stalled = false;
            try
            {
                using (new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    new Thread(() => log.Info("refused while the file is held")) { IsBackground = true }.Start();
                    Assert.That(held.Reporting.Wait(TimeSpan.FromSeconds(10)), Is.True,
                        "the log is held inside its report of the refused write");
                }

                stalled = true;
                return held;
            }
            finally
            {
                if (!stalled)
                {
                    held.Dispose();
                }
            }
        }

        /// <summary>Set once the line is being held.</summary>
        public ManualResetEventSlim Reporting { get; } = new ManualResetEventSlim(false);

        /// <summary>
        /// Lets the writer of the line held go, which goes by itself after half a minute.
        /// </summary>
        public ManualResetEventSlim Release { get; } = new ManualResetEventSlim(false);

        /// <summary>The thread that wrote the line held, once it has.</summary>
        public Thread Reporter { get; private set; }

        /// <summary>The priority that thread ran at as it wrote the line.</summary>
        public ThreadPriority ReportedAt { get; private set; }

        public override bool IsThreadSafe
        {
            get { return true; }
        }

        public override void Write(string message)
        {
            Hold(message);
        }

        public override void WriteLine(string message)
        {
            Hold(message);
        }

        /// <summary>
        /// Lets the line held go, stops listening and puts the trace's global lock back.
        /// </summary>
        /// <remarks>
        /// The two events are released only once the thread held has left them, since an event
        /// may not be released while a thread waits on it: the hold is let go first, and a hold
        /// that has not begun by then never begins.
        /// </remarks>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Release.Set();
                Trace.Listeners.Remove(this);
                Trace.UseGlobalLock = _globalLock;
                Interlocked.CompareExchange(ref _held, Done, Waiting);
                var left = SpinWait.SpinUntil(() => Volatile.Read(ref _held) == Done, TimeSpan.FromSeconds(10));
                if (left)
                {
                    Reporting.Dispose();
                    Release.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private void Hold(string message)
        {
            if (message == null || !message.Contains(_text) || !message.Contains(_also)
                || Interlocked.CompareExchange(ref _held, Holding, Waiting) != Waiting)
            {
                return;
            }

            try
            {
                Reporter = Thread.CurrentThread;
                ReportedAt = Reporter.Priority;
                Reporting.Set();
                Release.Wait(TimeSpan.FromSeconds(30));
            }
            finally
            {
                Volatile.Write(ref _held, Done);
            }
        }
    }
}
