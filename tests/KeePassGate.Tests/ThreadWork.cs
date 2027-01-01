using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The processor time a computation takes on the calling thread, for the tests that bound what
    /// a computation costs.
    /// </summary>
    /// <remarks>
    /// On a busy machine the clock also counts the time other programs had the processor, so a
    /// bound by the clock fails with nothing wrong. The processor time leaves that out, and with it
    /// every wait: a test whose subject is a wait or a timeout keeps the clock. Work the
    /// computation hands to another thread is not counted either.
    ///
    /// Windows counts the processor time of a thread in steps of about 16 ms, which is enough for a
    /// bound of a second and not for a figure of a few milliseconds.
    /// </remarks>
    internal static class ThreadWork
    {
        /// <summary>
        /// The result, and the processor time this thread spent on it, with that time and the
        /// clock's written to the output.
        /// </summary>
        public static (T Result, TimeSpan Worked) Timed<T>(string name, Func<T> work)
        {
            using (var process = Process.GetCurrentProcess())
            {
                var id = (int)TestNativeMethods.GetCurrentThreadId();
                var thread = process.Threads.Cast<ProcessThread>().Single(candidate => candidate.Id == id);
                var before = thread.TotalProcessorTime;
                var clock = Stopwatch.StartNew();
                var result = work();
                var elapsed = clock.Elapsed;
                var worked = thread.TotalProcessorTime - before;

                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "figure: {0}, {1:F0} ms by the clock, {2:F0} ms of processor time",
                    name,
                    elapsed.TotalMilliseconds,
                    worked.TotalMilliseconds));
                return (result, worked);
            }
        }
    }
}
