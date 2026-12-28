using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using KeePassGate.Acl;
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
    /// Measures how long the question of which store to keep holds KeePass's thread, `STORE.md`
    /// §649: the reading of a split store and `StoreChoice.From` over it, which reads each store as
    /// if its key were kept and plans the keep's write for each, and the keep written after it,
    /// recorded in `FINDINGS.md`.
    /// </summary>
    public sealed partial class StoreReadingCostTests
    {
        /// <summary>The store keys standing in the measurement of the question over a split store.</summary>
        private const int SplitKeys = 32;

        /// <summary>The questions timed after a first.</summary>
        private const int ChoiceRuns = 5;

        [TestCase(0)]
        [TestCase(10)]
        public void The_time_the_question_of_which_store_to_keep_holds_the_thread_over_32_keys(int history)
        {
            // Thirty-two copies of one database, each with a first authority made apart, a client
            // and a name, synchronized into a database of 10,000 entries: every key stands. The
            // question reads the store once, then each of the 32 stores as if its key were kept,
            // with its authority, its clients, its names and its rules, and plans the keep's write
            // of each to tell whether it can be kept.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                var store = Split(database.Database, SplitKeys);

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

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(8)]
        [TestCase(SplitKeys)]
        public void The_time_each_part_of_the_question_of_which_store_to_keep_and_of_the_keep_holds_the_thread(int keys)
        {
            // As many copies of one database as keys, made as above and synchronized into a
            // database of 10,000 entries without history: every key stands. The question timed
            // part by part, each part made as `StoreChoice.From` makes it for each row and summed
            // over the rows of a question, and the question made whole beside it; then the keep's
            // write timed part by part, as `AuthorityService.KeepStore` makes it and up to the
            // application, which is left out so that every run finds the store split; and the keep
            // written whole once, after them.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, 0);
                var store = Split(database.Database, keys);
                var parts = new Parts();
                for (var run = 0; run <= ChoiceRuns; run++)
                {
                    parts.Next();
                    using (var reading = parts.Time("the question, the store's reading", () => store.Read()))
                    {
                        Assert.That(reading.Standing, Has.Count.EqualTo(keys));
                        foreach (var name in reading.Standing)
                        {
                            Row(parts, reading, name, store.Line);
                        }

                        var choice = parts.Time("the question made whole, the store's reading left out", () => StoreChoice.From(reading, store.Line, null, NullGateLog.Instance));
                        Assert.That(choice.Options.All(option => option.CanKeep && option.ClientCount == 1), Is.True, "each store keepable, with its client");
                    }

                    Keep(parts, store, keys);
                }

                parts.Print(keys + " keys standing");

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
                Assert.That(store.Kept.Clients, Is.EqualTo(keys - 1), "a client for each store set aside");
                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "[{0}] {1} keys standing, the keep written whole: {2:F2} ms",
                    Built,
                    keys,
                    took));
            }
        }

        /// <summary>
        /// A row of the question, part by part, as `StoreChoice.From` makes it: the store read as
        /// if the key were kept, the keep composed and planned over that reading, the reading of
        /// what the keep leaves timed again apart, the authority, the clients it admits, and the
        /// names and the rules.
        /// </summary>
        private static void Row(Parts parts, StoreReading reading, string name, int line)
        {
            using (var alone = parts.Time("the question, the readings as if a key were kept", () => reading.AsIf(name)))
            {
                string refused = null;
                var act = parts.Time("the question, the keeps composed", () => KeepActs.Keep(reading, name, out refused));
                Assert.That(act, Is.Not.Null, refused);
                try
                {
                    var write = parts.Time("the question, the keeps planned, what each leaves read among it", () => CompactActs.Planned(reading, new[] { act }, GateVersion.Current, line, alone));
                    Assert.That(write.Refused, Is.Null);
                    Assert.That(write.Left.Standing, Is.EqualTo(new[] { name }));
                    parts.Time("the question, of the plans the readings of what each keep leaves, timed again apart", () => Leaves(reading, alone, write));
                }
                finally
                {
                    act.Forget();
                }

                using (var authority = parts.Time("the question, the authorities", () => AuthorityService.Read(alone)))
                {
                    Assert.That(authority.IsPresent, Is.True);
                    var admitted = parts.Time("the question, the clients each admits", () =>
                    {
                        var listing = StoreAdmissions.Listing(alone);
                        return listing.Records.Count(record => listing.StandingOf(record) == AdmissionStanding.Admitted
                                                               && ClientReaches.GetsIn(record, authority.Material.Authority, DateTimeOffset.UtcNow));
                    });
                    Assert.That(admitted, Is.EqualTo(1));
                }

                parts.Time("the question, the names and the rules", () => ProfileNames.Of(alone).Names.Count + StoredRules.Of(alone).Profiles.Count);
            }
        }

        /// <summary>
        /// The store a keep's write leaves, read as `StoreWrite.Plan` reads it, with the forms of
        /// the store read as if the key were kept.
        /// </summary>
        private static int Leaves(StoreReading reading, StoreReading alone, StoreWrite write)
        {
            var applied = write.Applied(reading.Candidates, reading.Deletions);
            using (var after = alone.AsApplied(applied.Key, applied.Value))
            {
                return after.Standing.Count;
            }
        }

        /// <summary>
        /// The keep's write, part by part, as `AuthorityService.KeepStore` makes it, up to the
        /// application: the store read and the keep composed and planned over it, then the
        /// writer's reading, the keep composed again, staged, and the clients of the stores set
        /// aside counted.
        /// </summary>
        private static void Keep(Parts parts, KdbxStore store, int keys)
        {
            string name;
            using (var reading = parts.Time("the keep, the store's reading", () => store.Read()))
            {
                name = reading.Standing[0];
                string refused = null;
                var act = parts.Time("the keep, composed", () => KeepActs.Keep(reading, name, out refused));
                try
                {
                    Assert.That(parts.Time("the keep, planned over a reading as if its key were kept", () => KeepActs.Unkept(reading, act, store.Line, null)), Is.Null);
                }
                finally
                {
                    act.Forget();
                }
            }

            using (var reading = parts.Time("the keep, the writer's reading", () => store.ForWrite()))
            {
                string refused = null;
                var act = parts.Time("the keep, composed again", () => KeepActs.Keep(reading, name, out refused));
                try
                {
                    var staged = parts.Time("the keep, staged", () => store.Stage(reading, new[] { act }));
                    Assert.That(staged.Refused ?? staged.Held, Is.Null);
                    parts.Time("the keep, the clients of the stores set aside counted", () => staged.Write.CountKept(reading));
                    Assert.That(staged.Write.Kept.Clients, Is.EqualTo(keys - 1));
                }
                finally
                {
                    act.Forget();
                }
            }
        }

        /// <summary>
        /// As many copies of one database as <paramref name="keys"/>, each with a first authority
        /// made apart, a client and a name, synchronized into the database: every key stands.
        /// </summary>
        private static KdbxStore Split(PwDatabase database, int keys)
        {
            for (var copy = 0; copy < keys; copy++)
            {
                using (var apart = TemporaryDatabase.New())
                {
                    apart.RootGroup.Uuid = database.RootGroup.Uuid;
                    var made = new KdbxStore(apart.Database, GateVersion.Current, null);
                    var served = StoreSeeds.Authority(made);
                    StoreSeeds.Name(made, "pf");
                    using (var client = new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(made, served), "agent-" + copy.ToString("00", CultureInfo.InvariantCulture), new[] { "pf" }).Read())
                    {
                        StoreSeeds.Client(made, AdmissionRecord.For(client, DateTimeOffset.UtcNow, new[] { "pf" }, served, CertificateDigest.ClientKeyOf(client), null).Members());
                    }

                    database.MergeIn(apart.Database, PwMergeMethod.Synchronize, null);
                }
            }

            return new KdbxStore(database, GateVersion.Current, null);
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

        /// <summary>
        /// Parts of a run timed apart, each summed over a run, in the order first timed: the median
        /// and the worst of the runs after a first.
        /// </summary>
        private sealed class Parts
        {
            private readonly List<string> _order = new List<string>();
            private readonly Dictionary<string, List<double>> _runs = new Dictionary<string, List<double>>(StringComparer.Ordinal);
            private int _run = -1;

            /// <summary>Starts the next run.</summary>
            public void Next()
            {
                _run++;
            }

            /// <summary>
            /// The answer of the work, its time added to the part's sum in this run.
            /// </summary>
            public T Time<T>(string part, Func<T> work)
            {
                var clock = Stopwatch.StartNew();
                var answer = work();
                Add(part, clock.Elapsed.TotalMilliseconds);
                return answer;
            }

            /// <summary>The work, its time added to the part's sum in this run.</summary>
            public void Time(string part, Action work)
            {
                var clock = Stopwatch.StartNew();
                work();
                Add(part, clock.Elapsed.TotalMilliseconds);
            }

            public void Print(string what)
            {
                foreach (var part in _order)
                {
                    var later = _runs[part].Skip(1).OrderBy(time => time).ToList();
                    TestContext.Out.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "[{0}] {1}, {2}: median {3:F2} ms, worst {4:F2} ms",
                        Built,
                        what,
                        part,
                        later[later.Count / 2],
                        later[later.Count - 1]));
                }
            }

            private void Add(string part, double time)
            {
                List<double> runs;
                if (!_runs.TryGetValue(part, out runs))
                {
                    runs = new List<double>();
                    _runs[part] = runs;
                    _order.Add(part);
                }

                while (runs.Count <= _run)
                {
                    runs.Add(0);
                }

                runs[_run] += time;
            }
        }
    }
}
