using System.Collections.Generic;
using KeePassGate.Store;
using KeePassLib;
using KeePassLib.Utility;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The groups out of the API's reach as a recycle bin, each with everything inside it,
    /// `DESIGN.md` §138 and `STORE.md` §619: the group the database names as its bin, and every
    /// group a version in force of the plugin's store holds out of reach, wherever it sits.
    /// </summary>
    /// <remarks>
    /// **Asked once per read**, as the bin alone was: the bin is a search of the tree, and the
    /// groups the store holds are told by their identifiers, so asking whether a node is out of
    /// reach climbs from it and searches nothing.
    ///
    /// **A store read with nothing in force records no bin**, and the bin alone is out of reach:
    /// the gate serves nothing from a store with nothing in force, `STORE.md` §656, so no route
    /// reaches the vault over one, and what does read such a database is the tab's count of rules
    /// and a database with no store at all.
    /// </remarks>
    internal sealed class Discards
    {
        private static readonly HashSet<PwUuid> NoneRecorded = new HashSet<PwUuid>();

        private readonly PwGroup _bin;
        private readonly HashSet<PwUuid> _recorded;

        private Discards(PwGroup bin, HashSet<PwUuid> recorded)
        {
            _bin = bin;
            _recorded = recorded;
        }

        /// <summary>The group the database names as its recycle bin, or null where it names none under this root.</summary>
        public PwGroup Bin
        {
            get { return _bin; }
        }

        /// <summary>
        /// The groups out of reach under this root, by the store as this reading found it, or the
        /// recycle bin alone where <paramref name="reading"/> is null or holds nothing in force.
        /// </summary>
        public static Discards Of(PwDatabase database, PwGroup root, StoreReading reading)
        {
            var bin = KdbxVault.Bin(database, root);
            var inForce = reading == null ? null : reading.InForce;
            if (inForce == null || inForce.BinsOutOfReach.Count == 0)
            {
                return new Discards(bin, NoneRecorded);
            }

            var recorded = new HashSet<PwUuid>();
            foreach (var group in inForce.BinsOutOfReach)
            {
                recorded.Add(new PwUuid(MemUtil.HexStringToByteArray(group)));
            }

            return new Discards(bin, recorded);
        }

        /// <summary>Whether this group is out of reach, or sits inside a group that is.</summary>
        public bool Holds(PwGroup group)
        {
            if (group == null)
            {
                return false;
            }

            for (var current = group; current != null; current = current.ParentGroup)
            {
                if (ReferenceEquals(current, _bin) || _recorded.Contains(current.Uuid))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether this entry sits in a group out of reach.</summary>
        public bool Holds(PwEntry entry)
        {
            return entry != null && Holds(entry.ParentGroup);
        }
    }
}
