using System;
using System.Collections.Generic;
using System.Threading;
using KeePassGate.Diagnostics;

namespace KeePassGate.Tests.Fakes
{
    /// <summary>
    /// A log whose first error is not answered until the test lets it go, so that whoever reported
    /// it is held where it reported it: the audit's writer, held inside a write a held file
    /// refused, is what the tests of its queue use it for.
    /// </summary>
    internal sealed class HeldLog : IGateLog
    {
        private readonly object _lock = new object();
        private readonly List<string> _messages = new List<string>();
        private int _errors;

        /// <summary>Set once the first error has been reported, and is being held.</summary>
        public ManualResetEventSlim Reporting { get; } = new ManualResetEventSlim(false);

        /// <summary>
        /// Lets the first error's reporter go, which waits for it for half a minute at most.
        /// </summary>
        public ManualResetEventSlim Release { get; } = new ManualResetEventSlim(false);

        /// <summary>The thread that reported the first error, once it has.</summary>
        public Thread Reporter { get; private set; }

        /// <summary>The priority that thread ran at as it reported the first error.</summary>
        public ThreadPriority ReportedAt { get; private set; }

        /// <summary>Every error reported so far, in the order each was reported.</summary>
        public IReadOnlyList<string> Errors
        {
            get
            {
                lock (_lock)
                {
                    return _messages.ToArray();
                }
            }
        }

        public void Info(string message)
        {
        }

        public void Warn(string message)
        {
        }

        public void Error(string message, Exception error)
        {
            lock (_lock)
            {
                _messages.Add(message);
            }

            if (Interlocked.Increment(ref _errors) == 1)
            {
                Reporter = Thread.CurrentThread;
                ReportedAt = Reporter.Priority;
                Reporting.Set();
                Release.Wait(TimeSpan.FromSeconds(30));
            }
        }

        public void Unexpected(string message, Exception error)
        {
        }
    }
}
