using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Audit;
using KeePassGate.Bridge;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// Measures what the versions' lists trimmed by a ledger of replaced entries would save a hold
    /// and an OK above many versions, against the same store with the lists whole, `STORE.md` §643
    /// and §644 item 33: the shapes of §643, 2,000 and 9,000 versions below the root naming 400,000
    /// and 360,000 renewals, composed both ways, `RenewedShapes`.
    /// </summary>
    /// <remarks>
    /// **Interleaved run by run**, so that whatever else the machine runs falls on both alike: each
    /// run times the untrimmed store and the trimmed store in turn, the order changing every run,
    /// and records beside each time the share of the machine's processors that other processes
    /// took meanwhile. A hold reading an entry, as the fixture's other holds; an OK at the root
    /// group's dialog above every version, the reading in the writer's turn, the composition and
    /// the plan, not applied, on the same two databases; and the same OK applied, timed whole,
    /// each run on a pair of databases composed afresh. The median of 21 after a first. Each line
    /// is written to the file `KPG_TRIM_COST_OUT` names as well, where it names a file.
    /// </remarks>
    public sealed partial class StoreReadingCostTests
    {
        private const int TrimmedRuns = 21;

        [TestCase(2000, 400000)]
        [TestCase(9000, 360000)]
        public void The_cost_of_a_hold_and_an_OK_with_the_lists_trimmed_and_untrimmed(int standing, int renewals)
        {
            var what = standing.ToString(CultureInfo.InvariantCulture) + " versions, " + renewals.ToString(CultureInfo.InvariantCulture) + " renewals";
            Line(string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] {1}: a 64-bit process {2}, {3} logical processors",
                Built,
                what,
                Environment.Is64BitProcess,
                Environment.ProcessorCount));

            var holds = new[] { new List<double>(), new List<double>() };
            var oks = new[] { new List<double>(), new List<double>() };
            var parts = new[] { new[] { new List<double>(), new List<double>(), new List<double>() }, new[] { new List<double>(), new List<double>(), new List<double>() } };
            using (var untrimmed = Shaped.Of(standing, renewals, false))
            using (var trimmed = Shaped.Of(standing, renewals, true))
            {
                var sides = new[] { untrimmed, trimmed };
                foreach (var side in sides)
                {
                    Line(string.Format(CultureInfo.InvariantCulture, "[{0}] {1}, {2}: {3}", Built, what, side.Name, side.Sizes()));
                }

                for (var run = 0; run <= TrimmedRuns; run++)
                {
                    foreach (var at in Order(run))
                    {
                        var side = sides[at];
                        var load = MachineLoad.Now();
                        side.Hold.Times.Clear();
                        Send(side.Router, side.Vault, side.Read);
                        var time = side.Hold.Times.Sum();
                        Recorded(what, side.Name, "hold", run, time, load);
                        if (run > 0)
                        {
                            holds[at].Add(time);
                        }
                    }
                }

                for (var run = 0; run <= TrimmedRuns; run++)
                {
                    foreach (var at in Order(run))
                    {
                        var side = sides[at];
                        var load = MachineLoad.Now();
                        var timed = side.Ok("RU", false);
                        Recorded(what, side.Name, "OK not applied", run, timed[0], load);
                        if (run > 0)
                        {
                            oks[at].Add(timed[0]);
                            for (var part = 0; part < 3; part++)
                            {
                                parts[at][part].Add(timed[part + 1]);
                            }
                        }
                    }
                }
            }

            var applied = new[] { new List<double>(), new List<double>() };
            for (var run = 0; run <= TrimmedRuns; run++)
            {
                foreach (var at in Order(run))
                {
                    using (var side = Shaped.Of(standing, renewals, at == 1))
                    {
                        var load = MachineLoad.Now();
                        var timed = side.Ok("RU", true);
                        Recorded(what, side.Name, "OK applied", run, timed[0], load);
                        if (run > 0)
                        {
                            applied[at].Add(timed[0]);
                        }
                    }
                }
            }

            for (var at = 0; at < 2; at++)
            {
                var name = at == 0 ? "untrimmed" : "trimmed";
                Summary(what + ", " + name + ", a hold reading an entry", holds[at]);
                Summary(what + ", " + name + ", an OK above them not applied, whole", oks[at]);
                Summary(what + ", " + name + ", an OK above them not applied, the reading", parts[at][0]);
                Summary(what + ", " + name + ", an OK above them not applied, the composition", parts[at][1]);
                Summary(what + ", " + name + ", an OK above them not applied, the plan", parts[at][2]);
                Summary(what + ", " + name + ", an OK above them applied, whole", applied[at]);
            }
        }

        /// <summary>The order of the two sides in a run: untrimmed first in even runs, trimmed first in odd.</summary>
        private static int[] Order(int run)
        {
            return run % 2 == 0 ? new[] { 0, 1 } : new[] { 1, 0 };
        }

        private static void Recorded(string what, string side, string measure, int run, double milliseconds, MachineLoad load)
        {
            var shares = load.Since();
            Line(string.Format(
                CultureInfo.InvariantCulture,
                "RUN\t{0}\t{1}\t{2}\t{3}\t{4:F2}\t{5:F1}\t{6:F1}",
                what,
                side,
                measure,
                run,
                milliseconds,
                shares[0],
                shares[1]));
        }

        private static void Summary(string what, List<double> times)
        {
            var sorted = times.OrderBy(time => time).ToList();
            Line(string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] {1}: median {2:F2} ms, best {3:F2} ms, worst {4:F2} ms, of {5}",
                Built,
                what,
                sorted[sorted.Count / 2],
                sorted[0],
                sorted[sorted.Count - 1],
                sorted.Count));
        }

        private static void Line(string line)
        {
            TestContext.Out.WriteLine(line);
            var path = Environment.GetEnvironmentVariable("KPG_TRIM_COST_OUT");
            if (!string.IsNullOrEmpty(path))
            {
                File.AppendAllText(path, line + Environment.NewLine);
            }
        }

        /// <summary>
        /// A database of the fixture's entries whose store holds a shape of `RenewedShapes`, with
        /// a gate's vault and router over it, its holds timed.
        /// </summary>
        private sealed class Shaped : IDisposable
        {
            private readonly TemporaryDatabase _database;
            private readonly StoreReadings _readings;

            private Shaped(TemporaryDatabase database, bool trimmed)
            {
                _database = database;
                Name = trimmed ? "trimmed" : "untrimmed";
                Entries = Fill(database.Database, 0);
                Counted(database.Database);
                Store = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                StoreSeeds.Authority(Store);
                byte[] key;
                using (var reading = Store.Read())
                {
                    key = (byte[])reading.InForce.Key.Bytes.Clone();
                }

                Hold = new Timed();
                _readings = new StoreReadings(database.Database, Hold, null);
                Vault = new KdbxVault(
                    database.Database,
                    new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, null),
                    TestTags.Fixed,
                    Hold,
                    null,
                    _readings);
                Router = GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance));
                Read = "/entries/" + Entries[0].Uuid.ToHexString();
                Key = key;
            }

            public string Name { get; private set; }

            public List<PwEntry> Entries { get; private set; }

            public KdbxStore Store { get; private set; }

            public Timed Hold { get; private set; }

            public KdbxVault Vault { get; private set; }

            public SpecRouter Router { get; private set; }

            public string Read { get; private set; }

            private byte[] Key { get; set; }

            public static Shaped Of(int standing, int renewals, bool trimmed)
            {
                var database = TemporaryDatabase.New();
                try
                {
                    var shaped = new Shaped(database, trimmed);
                    RenewedShapes.Compose(database.Database, shaped.Store, shaped.Key, shaped.Entries, standing, renewals, trimmed);
                    Assert.That(
                        database.Database.DeletedObjects.UCount, Is.EqualTo((uint)renewals + 1), "a deletion record for every renewal, and for the summary entry replaced");
                    using (var reading = shaped.Store.Read())
                    {
                        Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                        Assert.That(reading.InForce.Objects.Count(objectText => reading.InForce.LostOf(objectText).Count > 0), Is.Zero, "nothing lost");
                    }

                    return shaped;
                }
                catch
                {
                    database.Dispose();
                    throw;
                }
            }

            /// <summary>
            /// An OK at the root group's dialog setting the profile's row to these letters above
            /// every version: the whole, the reading, the composition and the plan, in milliseconds.
            /// </summary>
            public double[] Ok(string letters, bool apply)
            {
                var database = _database.Database;
                var root = Hex.Of(database.RootGroup.Uuid.UuidBytes);
                RuleChanges changes;
                using (var reading = Store.Read())
                {
                    var rules = StoredRules.Of(reading);
                    var below = rules.Below(root, new DatabaseNodes(database).Tree(reading, rules, database.RootGroup));
                    changes = new RuleChanges(
                        new[] { new RowChange(RowChangeKind.Set, RenewedShapes.Profile, Rules.Letters(letters), null, rules.At(root), below) }, null);
                }

                double readingTime;
                double composition;
                double plan;
                var whole = Stopwatch.StartNew();
                using (var reading = Store.ForWrite())
                {
                    readingTime = whole.Elapsed.TotalMilliseconds;
                    var part = Stopwatch.StartNew();
                    var act = RuleActs.Of(
                        reading, root, null, rules => new DatabaseNodes(database).Tree(reading, rules, database.RootGroup), changes, out var left);
                    composition = part.Elapsed.TotalMilliseconds;
                    Assert.That(left, Is.Empty);
                    try
                    {
                        part = Stopwatch.StartNew();
                        var staged = Store.Stage(reading, new[] { act });
                        plan = part.Elapsed.TotalMilliseconds;
                        Assert.That(staged.Refused ?? staged.Held, Is.Null);
                        if (apply)
                        {
                            staged.Apply();
                        }
                    }
                    finally
                    {
                        act.Forget();
                    }
                }

                return new[] { whole.Elapsed.TotalMilliseconds, readingTime, composition, plan };
            }

            /// <summary>The characters of the store's strings, by the kind of the record holding them, and the longest `after` of a version.</summary>
            public string Sizes()
            {
                var byKind = new SortedDictionary<string, long>(StringComparer.Ordinal);
                foreach (var entry in _database.Database.RootGroup.GetEntries(true))
                {
                    var kind = entry.Strings.ReadSafe(StoreComposer.Kind);
                    if (string.IsNullOrEmpty(kind))
                    {
                        continue;
                    }

                    long characters;
                    byKind.TryGetValue(kind, out characters);
                    byKind[kind] = characters + entry.Strings.Sum(pair => (long)pair.Key.Length + pair.Value.Length);
                }

                int longest;
                using (var reading = Store.Read())
                {
                    longest = reading.InForce.Objects.SelectMany(reading.InForce.VersionsOf).Max(version => version.Named.Count);
                }

                return string.Join(", ", byKind.Select(pair => pair.Key + " " + pair.Value.ToString(CultureInfo.InvariantCulture) + " characters"))
                       + ", the longest after " + longest.ToString(CultureInfo.InvariantCulture) + " identifiers";
            }

            public void Dispose()
            {
                _readings.Dispose();
                _database.Dispose();
            }
        }

        /// <summary>
        /// The processor time of the whole machine and of this process at a moment, and from it,
        /// later, the share of every logical processor's time that other processes and this
        /// process took meanwhile.
        /// </summary>
        private sealed class MachineLoad
        {
            private long _idle;
            private long _kernel;
            private long _user;
            private long _own;

            public static MachineLoad Now()
            {
                var load = new MachineLoad();
                TestNativeMethods.GetSystemTimes(out load._idle, out load._kernel, out load._user);
                using (var process = Process.GetCurrentProcess())
                {
                    load._own = process.TotalProcessorTime.Ticks;
                }

                return load;
            }

            /// <summary>
            /// The percentage of every processor's time other processes took since this moment,
            /// and this process.
            /// </summary>
            public double[] Since()
            {
                var now = Now();
                var total = (now._kernel - _kernel) + (now._user - _user);
                var busy = total - (now._idle - _idle);
                var own = now._own - _own;
                return total <= 0
                    ? new[] { 0.0, 0.0 }
                    : new[] { Math.Max(0, 100.0 * (busy - own) / total), 100.0 * own / total };
            }
        }
    }
}
