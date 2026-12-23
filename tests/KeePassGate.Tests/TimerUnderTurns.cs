using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using KeePassGate.Testing;

namespace KeePassGate.Tests
{
    /// <summary>
    /// A 100 ms timer on KeePass's thread, and how long it goes without a tick while eight threads
    /// take turns on that thread, for four seconds and past them until enough turns were taken.
    /// </summary>
    /// <remarks>
    /// **What is measured is the longest stretch of the stream with no tick in it**, from the
    /// timer's start through every tick to the stream's end, and a test holds it to half the
    /// stream. A turn that goes ahead of the timer holds it off for the whole stream, and then
    /// there is no gap between two ticks to measure at all: the stretch is the stream itself.
    ///
    /// **The two outcomes are far apart, and the limit sits a factor of two from each.** With the
    /// turns started from a posted message, the timer ticked not once in any of 260 runs, alone
    /// and inside the unit tier, on a workstation and on hosted `windows-latest` runners, so the
    /// stretch is the whole stream. Started on Idle, it was 398 ms at most over 600 runs inside
    /// the unit tier on hosted runners, and 919 ms at most on a workstation with a virtual machine
    /// of its own busy beside it: there the whole process is sometimes not scheduled for most of a
    /// second, which is nothing a turn did. A fixed limit of 400 ms failed once in the gate on a
    /// hosted runner, at 421.7 ms, and the stream is four seconds rather than two so that half of
    /// it clears the worst stall by as much as the whole of it clears the limit.
    /// `FINDINGS.md` has the figures.
    /// </remarks>
    internal static class TimerUnderTurns
    {
        /// <summary>
        /// The turns a stream has to pass for its stretch to answer for anything. The stream goes
        /// on until it has, up to a minute, since how many turns four seconds hold is the
        /// machine's doing.
        /// </summary>
        public const int Enough = 50;

        private static readonly TimeSpan Stream = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan LongestStream = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Starts the timer on the loop's thread, has eight threads repeat the turn until the
        /// stream ends, and answers with what the timer did meanwhile.
        /// </summary>
        public static Measured Measure(UiLoop loop, Action turn)
        {
            using (var ticker = loop.Own(() => new System.Windows.Forms.Timer { Interval = 100 }))
            {
                var clock = Stopwatch.StartNew();
                var ticks = new List<double>();
                var began = 0.0;

                loop.Invoke(() =>
                {
                    ticker.Value.Tick += delegate { ticks.Add(clock.Elapsed.TotalMilliseconds); };
                    ticker.Value.Start();
                    began = clock.Elapsed.TotalMilliseconds;
                });

                var stop = 0;
                var turns = 0;
                var takers = Enumerable.Range(0, 8).Select(_ =>
                {
                    var taker = new Thread(() =>
                    {
                        while (Volatile.Read(ref stop) == 0)
                        {
                            turn();
                            Interlocked.Increment(ref turns);
                        }
                    }) { IsBackground = true };
                    taker.Start();
                    return taker;
                }).ToList();

                Thread.Sleep(Stream);
                while (Volatile.Read(ref turns) <= Enough && clock.Elapsed < LongestStream)
                {
                    Thread.Sleep(50);
                }

                var ended = clock.Elapsed.TotalMilliseconds;
                Volatile.Write(ref stop, 1);
                takers.ForEach(taker => taker.Join(Patience));

                var marks = new List<double> { began };
                loop.Invoke(() =>
                {
                    ticker.Value.Stop();
                    marks.AddRange(ticks.Where(tick => tick > began && tick < ended));
                });

                marks.Add(ended);
                var longest = marks.Zip(marks.Skip(1), (earlier, later) => later - earlier).Max();
                return new Measured(longest, ended - began, Volatile.Read(ref turns));
            }
        }

        /// <summary>What the timer did while the turns were taken.</summary>
        internal sealed class Measured
        {
            public Measured(double longest, double stream, int turns)
            {
                Longest = longest;
                Stream = stream;
                Turns = turns;
            }

            /// <summary>The longest stretch with no tick, in milliseconds.</summary>
            public double Longest { get; }

            /// <summary>How long the turns were taken for, in milliseconds.</summary>
            public double Stream { get; }

            /// <summary>How many turns were taken.</summary>
            public int Turns { get; }
        }
    }
}
