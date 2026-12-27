using System.Globalization;
using KeePassGate.Store;
using KeePassLib;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The nodes of the plugin's store in one database's tree, which the API leaves out as it
    /// leaves out the recycle bin, `STORE.md` §633.
    /// </summary>
    /// <remarks>
    /// **A group is the store's by its identifier, with everything inside it**, wherever it sits,
    /// so this needs nothing but the group and its parents: <see cref="Holds(PwGroup)"/>.
    ///
    /// **An entry is the store's when it sits in the plugin's group, or when it carries a string
    /// whose name begins `KPG.`**, in its current version or in its history, as the store's reading
    /// of the hold the lookup is made in found it. So a record is hidden wherever it sits, damaged,
    /// copied or under any key, and with no key in the file at all, and no entry any route answers
    /// for carries an authority's private key. An entry of the operator's own with a field named
    /// so is hidden as well.
    ///
    /// **Hiding asks nothing of what the reading makes of a record**: not whether it counts, not
    /// whether it is damage, not whether the store is stopped.
    /// </remarks>
    internal sealed class StoreNodes
    {
        private readonly StoreReading _reading;

        private StoreNodes(StoreReading reading)
        {
            _reading = reading;
        }

        /// <summary>The store's nodes as this reading of the database found them.</summary>
        public static StoreNodes Of(StoreReading reading)
        {
            return new StoreNodes(reading);
        }

        /// <summary>
        /// Whether this group is a group of the plugin's, or sits inside such a group.
        /// </summary>
        public static bool Holds(PwGroup group)
        {
            for (var current = group; current != null; current = current.ParentGroup)
            {
                if (StoreFormat.IsGroupIdentifier(current.Uuid.UuidBytes))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether a string of this name belongs to the store, on whichever entry it is.
        /// </summary>
        /// <remarks>
        /// **Byte for byte, and as the entry's own dictionary compares names**, since that
        /// dictionary finds a stored name by a spelling its collation cannot tell from it,
        /// `KdbxVault.Holds`: a name the culture reads as beginning with the prefix is the
        /// store's as well. Asked in KeePass's culture, as every read is. An entry carrying a name
        /// that begins with the prefix byte for byte is hidden whole, so this answers for a name
        /// only the culture reads so, and for a name a request brings.
        /// </remarks>
        public static bool IsField(string name)
        {
            var collation = CultureInfo.CurrentCulture.CompareInfo;
            return StoreFormat.IsField(name) || (name != null && collation.IsPrefix(name, StoreFormat.FieldPrefix));
        }

        /// <summary>Whether this entry belongs to the store.</summary>
        public bool Holds(PwEntry entry)
        {
            if (entry == null)
            {
                return false;
            }

            return Holds(entry.ParentGroup) || _reading.Holds(entry.Uuid.UuidBytes);
        }
    }
}
