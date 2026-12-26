using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Store;

namespace KeePassGate.Authority
{
    /// <summary>
    /// The acts about the recycle bins the store records, `STORE.md` §619: the version that
    /// records the database's bin where a change through the API leaves one no version holds,
    /// and the version that releases a former bin on the Store page.
    /// </summary>
    /// <remarks>
    /// **Every other write records the bin in its own plan**, `StoreWrite`, so the record is for
    /// the one write of the plugin's that has no act of the store: a change of the operator's
    /// entries through the API, whose removal may have made the bin. It is staged in the change's
    /// own turn and saved with it.
    ///
    /// **A release names what its press was shown**, as a lift of an answer to a renewal does,
    /// `RenewalActs`: in `after` each standing version of the group's object the page showed that
    /// still stands, with what those name, and in `lost` each lost version it showed that is still
    /// lost. A version that arrived by a merge while the dialog stood is named by nothing, stands
    /// beside the release, and holds the group out of reach. It is composed again over the store as
    /// it stands at each read of the KPG tab's buffer and at OK, `StoreAct.Again`.
    ///
    /// **Each composition refuses the bin**, the current bin and the bin a start makes, as
    /// <see cref="Releasable"/> leaves them out: the Recycle Bin tab of the same dialog can name
    /// the group as the bin, and KeePass's OK writes that choice before the tab's buffer is written, so
    /// a group offered at the press can be the bin at OK.
    /// </remarks>
    internal static class BinActs
    {
        /// <summary>The name of the act that records the bin, as the log names it.</summary>
        public const string RecordName = "recording the recycle bin";

        /// <summary>The name of the act that releases a former bin, as the log names it.</summary>
        public const string ReleaseName = "releasing a former recycle bin";

        /// <summary>
        /// The act recording the database's bin as this reading found it, or null where there is
        /// nothing to record: the database names no group of the tree, no store key stands, or a
        /// version in force holds the bin already.
        /// </summary>
        /// <remarks>
        /// A version that would not fit what the plugin writes is composed all the same, longer
        /// than the plugin writes, so that the plan refuses the write as a write that does not
        /// fit, `STORE.md` §643: a change is never made without the bin it leaves recorded.
        /// </remarks>
        public static StoreAct Record(StoreReading reading)
        {
            var bin = reading == null ? null : reading.RecycleBin;
            var inForce = reading == null ? null : reading.InForce;
            if (bin == null || bin.Current == null || inForce == null || StoreBins.HoldsOutOfReach(inForce, bin.Current))
            {
                return null;
            }

            var key = (byte[])inForce.Key.Bytes.Clone();
            try
            {
                var objectText = StoreBins.ObjectOf(bin.Current);
                var version = StoreBins.Compose(
                    key, inForce, bin.Current, StoreBins.Held, inForce.VersionsOf(objectText).Select(standing => standing.Id), null);
                return new StoreAct(RecordName, key, inForce.Key.Name, new[] { version }, null);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        /// <summary>
        /// The groups a release is offered for over this reading: every group the store holds out
        /// of reach but the current bin and the bin a start makes, which no release would serve,
        /// `STORE.md` §619 and §636. None where no store key stands.
        /// </summary>
        public static IReadOnlyList<StoreBin> Releasable(StoreReading reading)
        {
            var inForce = reading == null ? null : reading.InForce;
            if (inForce == null)
            {
                return Array.Empty<StoreBin>();
            }

            var bin = TheBin(reading);
            return StoreBins.Recorded(inForce)
                .Where(found => found.OutOfReach && !bin(found.Group))
                .ToList();
        }

        /// <summary>
        /// Whether the group is the current bin of this reading or the bin a start over it makes,
        /// which no release serves, `STORE.md` §619.
        /// </summary>
        public static bool IsTheBin(StoreReading reading, string group)
        {
            return TheBin(reading)(group);
        }

        /// <summary>
        /// An act of a single version `released` of the group, naming in `after` the versions in
        /// <paramref name="standing"/> that still stand and what they name there, and in `lost` the
        /// versions in <paramref name="lost"/> that are still lost and what the versions it
        /// replaces name there; or null where the reading holds no store key, the group is the
        /// reading's bin, <see cref="IsTheBin"/>, or the release names nothing. Composed again
        /// under the key of each later reading.
        /// </summary>
        /// <param name="standing">The identifiers of the standing versions the press was shown.</param>
        /// <param name="lost">The identifiers of the lost versions the press was shown.</param>
        public static StoreAct Release(StoreReading reading, string group, IReadOnlyCollection<string> standing, IReadOnlyCollection<string> lost)
        {
            if (StoreBins.GroupOf(StoreBins.ObjectOf(group ?? string.Empty)) == null)
            {
                throw new ArgumentException("A release is about a group by its identifier.", nameof(group));
            }

            var inForce = reading == null ? null : reading.InForce;
            if (inForce == null || IsTheBin(reading, group))
            {
                return null;
            }

            var key = (byte[])inForce.Key.Bytes.Clone();
            try
            {
                var version = StoreBins.Compose(key, inForce, group, StoreBins.Released, standing, lost);
                if (version.Member(StoreKinds.After).Length == 0 && version.Member(StoreKinds.Lost) == null)
                {
                    // Shown only versions replaced since.
                    return null;
                }

                return new StoreAct(ReleaseName, key, inForce.Key.Name, new[] { version }, null, again => Release(again, group, standing, lost));
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        /// <summary>
        /// The test of a group against the current bin of this reading and the bin a start over it
        /// makes, each read once.
        /// </summary>
        private static Func<string, bool> TheBin(StoreReading reading)
        {
            var bin = reading == null ? null : reading.RecycleBin;
            var current = bin == null ? null : bin.Current;
            var toMake = bin == null ? null : bin.ToMake;
            var making = toMake == null ? null : Hex.Of(toMake);
            return group => group != null
                            && (string.Equals(group, current, StringComparison.Ordinal)
                                || string.Equals(group, making, StringComparison.Ordinal));
        }

        /// <summary>The group a release is about, or null for every other act.</summary>
        public static string Released(StoreAct act)
        {
            if (act == null || !string.Equals(act.Name, ReleaseName, StringComparison.Ordinal))
            {
                return null;
            }

            return act.Records
                .Where(record => record.Kind == StoreKinds.Version)
                .Select(record => StoreBins.GroupOf(record.Member(StoreKinds.ObjectMember)))
                .FirstOrDefault(group => group != null);
        }
    }
}
