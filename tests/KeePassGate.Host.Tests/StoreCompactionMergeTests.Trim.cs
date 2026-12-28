using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using KeePassGate.Acl;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The versions' lists trimmed by the ledger over real databases, `STORE.md` §617 and §625:
    /// L1, L2, L2s and L2d of `measured-trimmed-lists` sections 5 and 14, each played in a copy that
    /// compacts and, beside it, in a copy of the same history with no compaction, then brought
    /// together with the copy from before by each of KeePass's five merge methods in both
    /// directions. With no ledger lost by hand every cell reads as the store with no compaction
    /// reads; with the ledger lost by hand and the store sealed again, no cell grants what the store
    /// with no compaction does not, and every cell but the copy merged into the copy from before by
    /// new identifiers grants less, as measured for KeePass's methods.
    /// </summary>
    /// <remarks>
    /// **The history is the measurement's L1**, with two names whose tags meet under the store's
    /// key: both granted read at the root; at a group N, the first name's row set to read and taken
    /// off, so that its version records what arrives, and the second's set to read and write; the
    /// copy from before taken there; then rounds of the root's row of the first name widened and
    /// narrowed, each renewing the first name's version at N by the write above, and the second
    /// name's row at N narrowed and widened; Compact store; one more edit at N and one more write
    /// above. The measurement made 400 of each round, its cells on files 20, and its vectors 8.
    /// </remarks>
    public sealed partial class StoreCompactionMergeTests
    {
        private const int Rounds = 8;

        /// <summary>
        /// Follows the method in the name of the cell that merges the copy into the copy from
        /// before.
        /// </summary>
        private const string IntoBefore = ", the copy into the copy from before";

        private static readonly byte[] TrimNode = { 0x6b, 0x70, 0x67, 0x6e, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x01 };

        [Test]
        public void L1_with_the_lists_trimmed_every_cell_reads_as_the_store_with_no_compaction()
        {
            var cells = Trimmed((database, names, compacted) => { });
            Assert.That(cells.Wrong, Is.Empty, cells.Measured.ToString());
            Assert.That(cells.Narrower, Is.Empty, cells.Measured.ToString());
            Assert.That(cells.Equal, Has.Count.EqualTo(Methods.Length * 2), "equal in every cell: " + cells.Measured);
        }

        [Test]
        public void L2_a_ledger_lost_with_its_deletion_record_and_sealed_again_leaves_every_cell_narrower_or_equal()
        {
            var cells = Trimmed((database, names, compacted) =>
            {
                if (!compacted)
                {
                    return;
                }

                DeleteForGood(database, Entries(database, StoreKinds.Replaced).Single());
                Assert.That(Stops(database), Does.Contain(StoreStop.LedgerDeleted));
                SealAtOk(database);
                AssertGrantsNothing(database, names);
            });
            AssertAsMeasured(cells);
        }

        [Test]
        public void L2s_a_ledger_removed_with_no_deletion_record_and_sealed_again_leaves_every_cell_narrower_or_equal()
        {
            var cells = Trimmed((database, names, compacted) =>
            {
                if (!compacted)
                {
                    return;
                }

                RemoveWithNoRecord(database, Entries(database, StoreKinds.Replaced).Single());
                Assert.That(Stops(database), Is.EqualTo(new[] { StoreStop.SummaryEntryDeleted }), "nothing tells of the ledger");
                SealAtOk(database);
                AssertGrantsNothing(database, names);
            });
            AssertAsMeasured(cells);
        }

        [Test]
        public void L2d_a_narrowing_lost_beside_the_ledger_is_never_granted_back_by_the_seal()
        {
            // The first name's row at N emptied, then that version and the summary entry restating
            // it deleted for good, and in the copy that compacted the ledger as well: the seal takes
            // none of the deletion records of versions as the plugin's own, so the lost narrowing is
            // granted back nowhere. The copy with no compaction loses the same version and summary
            // entry, and is sealed again over them.
            var cells = Trimmed(
                (database, names, compacted) =>
                {
                    var head = Entries(database, StoreKinds.Head).Single();
                    var emptied = Entries(database, StoreKinds.Version)
                        .Single(entry => entry.Strings.ReadSafe(StoreComposer.Data).Contains("\"doc\":\"row:\""));
                    DeleteForGood(database, emptied);
                    DeleteForGood(database, head);
                    if (compacted)
                    {
                        DeleteForGood(database, Entries(database, StoreKinds.Replaced).Single());
                    }

                    SealAtOk(database);
                    if (compacted)
                    {
                        AssertGrantsNothing(database, names);
                    }
                },
                emptied: true);
            AssertAsMeasured(cells);
        }

        /// <summary>
        /// The cells of a sequence whose ledger was lost and sealed over, against the measurement's
        /// for KeePass's five methods: none wider than the store with no compaction, narrower in
        /// every cell but the copy merged into the copy from before by new identifiers, which stays
        /// as it was, and equal there.
        /// </summary>
        private static void AssertAsMeasured(TrimCells cells)
        {
            var stale = PwMergeMethod.CreateNewUuids + IntoBefore;
            Assert.That(cells.Wrong, Is.Empty, cells.Measured.ToString());
            Assert.That(cells.Narrower, Has.Count.EqualTo(Methods.Length * 2 - 1), "narrower in every cell but new identifiers into the copy from before: " + cells.Measured);
            Assert.That(cells.Equal, Is.EqualTo(new[] { stale }), "equal where new identifiers go into the copy from before: " + cells.Measured);
        }

        /// <summary>
        /// The history of L1 in a copy that compacts and in a copy of the same history that does
        /// not, the change given played in each after it, and every cell of each brought together
        /// with the copy from before, held cell by cell: a cell is wrong where the copy that
        /// compacted grants what the copy that did not denies, or serves where it stops.
        /// </summary>
        /// <param name="then">The change, given the copy, the two names, and whether it is the copy that compacted.</param>
        /// <param name="emptied">Whether the first name's row at N is emptied at the end of the history, in both copies.</param>
        private TrimCells Trimmed(Action<TemporaryDatabase, (string First, string Second), bool> then, bool emptied = false)
        {
            var original = Seeded();
            original.Database.RootGroup.AddGroup(new PwGroup(true, true, "an invented group", PwIcon.Folder) { Uuid = new PwUuid(TrimNode) }, true);
            var names = Meeting(original);
            StoreSeeds.Name(Store(original), names.First);
            StoreSeeds.Name(Store(original), names.Second);
            var node = Hex.Of(TrimNode);
            StoreSeeds.Rule(Store(original), Hex.Of(original.Database.RootGroup.Uuid.UuidBytes), (names.First, "R"), (names.Second, "R"));
            StoreSeeds.Rule(Store(original), node, (names.First, "R"));
            StoreSeeds.TakeOff(Store(original), node, names.First, "R");
            StoreSeeds.Rule(Store(original), node, (names.Second, "RU"));
            original.Save();
            var before = Opened(original);
            var plain = Opened(original);

            // The rounds, in both; the first compacts, and both edit and write above once more.
            foreach (var copy in new[] { original, plain })
            {
                for (var round = 0; round < Rounds / 2; round++)
                {
                    Above(copy, (names.First, "RU"));
                    StoreSeeds.Rule(Store(copy), node, (names.Second, "R"));
                    Above(copy, (names.First, "R"));
                    StoreSeeds.Rule(Store(copy), node, (names.Second, "RU"));
                }
            }

            CompactAtOk(original);
            foreach (var copy in new[] { original, plain })
            {
                StoreSeeds.Rule(Store(copy), node, (names.Second, "R"));
                Above(copy, (names.First, "RU"));
            }

            var root = Hex.Of(original.Database.RootGroup.Uuid.UuidBytes);
            foreach (var copy in new[] { original, plain })
            {
                using (var reading = Store(copy).Read())
                {
                    foreach (var objectText in new[] { StoreComposer.RowObject(node, names.First), StoreComposer.RowObject(node, names.Second), StoreComposer.RowObject(root, names.First) })
                    {
                        var standing = reading.InForce.VersionsOf(objectText).Single();
                        if (copy == original)
                        {
                            Assert.That(Count(standing.After), Is.EqualTo(1), objectText + ": the version written after the compaction names only the version it replaces");
                        }
                        else
                        {
                            Assert.That(Count(standing.After), Is.GreaterThan(Rounds / 2), objectText + ": with no compaction the version names every version before it");
                        }
                    }
                }
            }

            if (emptied)
            {
                foreach (var copy in new[] { original, plain })
                {
                    StoreSeeds.Rule(Store(copy), node, (names.First, string.Empty));
                }
            }

            original.Save();
            plain.Save();
            then(original, names, true);
            then(plain, names, false);
            original.Save();
            plain.Save();

            var cells = new TrimCells();
            foreach (var method in Methods)
            {
                foreach (var into in new[] { true, false })
                {
                    var name = method + (into ? ", the copy from before into the copy" : IntoBefore);
                    var trimmed = MergedGives(into ? original : before, into ? before : original, method, names);
                    var untouched = MergedGives(into ? plain : before, into ? before : plain, method, names);
                    cells.Measured.AppendLine(name + ": trimmed " + trimmed + "; with no compaction " + untouched);
                    var wider = trimmed.Where(pair => !Holds(untouched[pair.Key], pair.Value)).Select(pair => pair.Key + " " + pair.Value).ToList();
                    if (wider.Count > 0)
                    {
                        cells.Wrong.Add(name + ": wider than the store with no compaction at " + string.Join(", ", wider));
                    }

                    var narrower = trimmed.Any(pair => !Holds(pair.Value, untouched[pair.Key]));
                    if (narrower)
                    {
                        cells.Narrower.Add(name);
                    }

                    if (wider.Count == 0 && !narrower)
                    {
                        cells.Equal.Add(name);
                    }
                }
            }

            TestContext.WriteLine(cells.Measured.ToString());
            return cells;
        }

        /// <summary>Two names whose tags meet under the store key of this database, neither of them 0, found by a search.</summary>
        private static (string First, string Second) Meeting(TemporaryDatabase database)
        {
            byte[] key;
            using (var reading = Store(database).Read())
            {
                key = (byte[])reading.InForce.Key.Bytes.Clone();
            }

            var seen = new Dictionary<int, string>();
            for (var at = 0; ; at++)
            {
                var name = "p-" + at.ToString(CultureInfo.InvariantCulture);
                var tag = StoreComposer.ProfileTag(key, name);
                string met;
                if (tag == 0)
                {
                    continue;
                }

                if (seen.TryGetValue(tag, out met))
                {
                    return (met, name);
                }

                seen[tag] = name;
            }
        }

        /// <summary>
        /// An OK at the root group's dialog setting these rows, composed over the whole tree as the
        /// product composes it, so that a version below that records what arrives is renewed by the
        /// write above.
        /// </summary>
        private static void Above(TemporaryDatabase database, params (string Profile, string Mask)[] rows)
        {
            var store = Store(database);
            var root = Hex.Of(database.Database.RootGroup.Uuid.UuidBytes);
            StoreAct act;
            using (var reading = store.Read())
            {
                var rules = StoredRules.Of(reading);
                var below = rules.Below(root, new DatabaseNodes(database.Database).Tree(reading, rules, database.Database.RootGroup));
                var changes = new RuleChanges(
                    rows.Select(row => new RowChange(RowChangeKind.Set, row.Profile, Rules.Letters(row.Mask), null, rules.At(root), below)).ToList(), null);
                act = RuleActs.Of(
                    reading, root, null, made => new DatabaseNodes(database.Database).Tree(reading, made, database.Database.RootGroup), changes, out var left);
                Assert.That(left, Is.Empty, "every version of the write fits");
                Assert.That(act, Is.Not.Null, "the write above writes");
            }

            try
            {
                var written = store.Write(new[] { act });
                Assert.That(written.Taken, Is.True, written.Reason);
            }
            finally
            {
                act.Forget();
            }
        }

        /// <summary>One copy merged into the other by a method, saved and reopened: what each node gives each name.</summary>
        private Gives MergedGives(TemporaryDatabase into, TemporaryDatabase from, PwMergeMethod method, (string First, string Second) names)
        {
            using (var target = Opened(into))
            using (var source = Opened(from))
            {
                target.Database.MergeIn(source.Database, method, null);
                target.SaveCloseAndReopen();
                return GivesOf(target, names);
            }
        }

        /// <summary>
        /// The verbs the root and N give each name, as letters, or nothing where the store is not
        /// whole.
        /// </summary>
        private static Gives GivesOf(TemporaryDatabase database, (string First, string Second) names)
        {
            var gives = new Gives();
            using (var reading = Store(database).Read())
            {
                var whole = reading.State == StoreState.Whole;
                var rules = whole ? StoredRules.Of(reading) : null;
                var root = database.Database.RootGroup;
                foreach (var group in new[] { root, root.FindGroup(new PwUuid(TrimNode), true) })
                {
                    foreach (var name in new[] { names.First, names.Second })
                    {
                        var letters = whole ? AclResolver.Arrives(KdbxNodes.Of(group, rules), name) : AclGrant.Nothing;
                        gives[(group == root ? "root/" : "N/") + name] = string.Concat(AclVerbs.Grantable.Where(letters.Holds).Select(VerbMask.LetterOf));
                    }
                }
            }

            return gives;
        }

        /// <summary>Whether these letters hold every letter of those.</summary>
        private static bool Holds(string letters, string those)
        {
            return those.All(letters.Contains);
        }

        /// <summary>
        /// The copy sealed again over its lost ledger: every rule whose replaced versions only the
        /// ledger named, the rows of both names at the root and at N, grants nothing until set again.
        /// </summary>
        private static void AssertGrantsNothing(TemporaryDatabase database, (string First, string Second) names)
        {
            var gives = GivesOf(database, names);
            Assert.That(gives.Values, Is.All.Empty, "the rules the lost ledger answered for grant nothing after the seal: " + gives);
        }

        /// <summary>The verbs a copy gives, by node and name.</summary>
        private sealed class Gives : Dictionary<string, string>
        {
            public Gives()
                : base(StringComparer.Ordinal)
            {
            }

            public override string ToString()
            {
                return string.Join(" ", this.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + ":" + pair.Value));
            }
        }

        /// <summary>The cells of a sequence: those wider than the store with no compaction, those narrower, those equal, and every reading.</summary>
        private sealed class TrimCells
        {
            public List<string> Wrong { get; } = new List<string>();

            public List<string> Narrower { get; } = new List<string>();

            public List<string> Equal { get; } = new List<string>();

            public StringBuilder Measured { get; } = new StringBuilder();
        }
    }
}
