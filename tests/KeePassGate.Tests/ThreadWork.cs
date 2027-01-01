using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The processor time or the processor cycles a computation takes on the calling thread, for
    /// the tests that bound what a computation costs.
    /// </summary>
    /// <remarks>
    /// On a busy machine the clock also counts the time other programs had the processor, so a
    /// bound by the clock fails with nothing wrong. Both measures here leave that out, and with it
    /// every wait: a test whose subject is a wait or a timeout keeps the clock. Work the
    /// computation hands to another thread is not counted either.
    ///
    /// **Time for a bound of a second, cycles to compare short runs.** Windows counts the processor
    /// time of a thread in steps of about 16 ms, which is too coarse for a run of a few steps or
    /// less. A sum of such runs is no better on a busy machine: eleven readings that came to 469 ms
    /// on an idle machine came to 219 ms beside four busy processes on a single processor. The
    /// cycles of the same readings stayed within a quarter. They are no time, and a test only
    /// compares them with the cycles of another run.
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

        /// <summary>The result, and the processor cycles this thread used for it.</summary>
        public static (T Result, double Cycles) Counted<T>(Func<T> work)
        {
            var before = Cycles();
            var result = work();
            return (result, Cycles() - before);
        }

        private static ulong Cycles()
        {
            ulong cycles;
            if (!TestNativeMethods.QueryThreadCycleTime(TestNativeMethods.GetCurrentThread(), out cycles))
            {
                throw new Win32Exception();
            }

            return cycles;
        }
    }
}
