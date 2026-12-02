using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// What the question of which store to keep holds KeePass's thread for, `STORE.md` §649: the
    /// reading of a split store and `StoreChoice.From` over it, which reads each store as if its
    /// key were kept and plans the keep's write for each, and the keep written after it, recorded
    /// in `FINDINGS.md`.
    /// </summary>
    public sealed partial class StoreReadingCostTests
    {
        /// <summary>The store keys standing in the measurement of the question over a split store.</summary>
        private const int SplitKeys = 32;

        /// <summary>The questions timed after a first.</summary>
        private const int ChoiceRuns = 5;

        [TestCase(0)]
        [TestCase(10)]
        public void What_the_question_of_which_store_to_keep_holds_the_thread_for_over_32_keys(int history)
        {
            // Thirty-two copies of one database, each with a first authority made apart, a client
            // and a name, synchronized into a database of 10,000 entries: every key stands. The
            // question reads the store once, then each of the 32 stores as if its key were kept,
            // with its authority, its clients, its names and its rules, and plans the keep's write
            // of each to tell whether it can be kept.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                var store = new KdbxStore(database.Database, GateVersion.Current, null);
                for (var copy = 0; copy < SplitKeys; copy++)
                {
                    using (var apart = TemporaryDatabase.New())
                    {
                        apart.RootGroup.Uuid = database.RootGroup.Uuid;
                        var made = new KdbxStore(apart.Database, GateVersion.Current, null);
                        var served = StoreSeeds.Authority(made);
                        StoreSeeds.Name(made, "pf");
                        using (var client = new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(made, served), "agent-" + copy.ToString("00", CultureInfo.InvariantCulture), new[] { "pf" }).Read())
                        {
                            StoreSeeds.Client(made, AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "pf" }, served, CertificateDigest.Of(client), null).Members());
                        }

                        database.Database.MergeIn(apart.Database, PwMergeMethod.Synchronize, null);
                    }
                }

                var holds = new List<double>();
                var reads = new List<double>();
                for (var run = 0; run <= ChoiceRuns; run++)
                {
                    var clock = Stopwatch.StartNew();
                    using (var reading = store.Read())
                    {
                        reads.Add(clock.Elapsed.TotalMilliseconds);
                        Assert.That(reading.State, Is.EqualTo(StoreState.Split), reading.Reason);
                        Assert.That(reading.Standing, Has.Count.EqualTo(SplitKeys));
                        var choice = StoreChoice.From(reading, store.Line, null, NullGateLog.Instance);
                        holds.Add(clock.Elapsed.TotalMilliseconds);
                        Assert.That(choice.Options, Has.Count.EqualTo(SplitKeys));
                        Assert.That(choice.Options.All(option => option.CanKeep && option.ClientCount == 1), Is.True, "each store keepable, with its client");
                    }
                }

                PrintChoice("the store's reading over " + SplitKeys + " keys standing, history " + history, reads);
                PrintChoice("the reading and the question of which store to keep over " + SplitKeys + " keys standing, history " + history, holds);

                // The keep written once the operator answered, as the writer's turn makes it: the
                // store read, the keep planned to tell whether it can be kept, then read, planned
                // and written again, and the clients of the 31 stores set aside counted once for
                // the audit's line. Once, since it sets every other key aside.
                string kept;
                IReadOnlyList<string> listed;
                using (var reading = store.Read())
                {
                    kept = reading.Standing[0];
                    listed = reading.Found.Select(found => found.Name).ToList();
                }

                var written = Stopwatch.StartNew();
                var change = new AuthorityService(store, NullGateLog.Instance).KeepStore(kept, listed, true);
                var took = written.Elapsed.TotalMilliseconds;
                Assert.That(change.Succeeded, Is.True, change.Message);
                Assert.That(store.Kept.Clients, Is.EqualTo(SplitKeys - 1), "a client for each store set aside");
                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "[{0}] the keep written over {1} keys standing, history {2}: {3:F2} ms",
                    Built,
                    SplitKeys,
                    history,
                    took));
            }
        }

        /// <summary>The first of a series, and the median and worst of the rest, with the configuration.</summary>
        private static void PrintChoice(string what, List<double> times)
        {
            var later = times.Skip(1).OrderBy(time => time).ToList();
            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] {1}: the first of the series {2:F2} ms, median {3:F2} ms, worst {4:F2} ms",
                Built,
                what,
                times[0],
                later[later.Count / 2],
                later[later.Count - 1]));
        }
    }
}
