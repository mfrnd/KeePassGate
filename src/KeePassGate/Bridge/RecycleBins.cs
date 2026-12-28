using System;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassLib;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The database's recycle bin as the plugin makes it and as a write of the plugin's own
    /// records it, `STORE.md` §619.
    /// </summary>
    internal static class RecycleBins
    {
        /// <summary>The name of a bin the plugin makes, KeePass's own in English.</summary>
        public const string Name = "Recycle Bin";

        /// <summary>
        /// The bin as a reading of the store finds it, for every write planned over that reading:
        /// the group the database names, where the tree holds that group, and otherwise, where the
        /// recycle bin is switched on, an identifier drawn for the bin a store started makes.
        /// </summary>
        /// <remarks>
        /// **A group named is recorded with the recycle bin switched off as well.** KeePass's
        /// settings dialog leaves the group named when the switch goes off, and the group still
        /// holds what was deleted into it, so it is served by no route, `KdbxVault.Bin`, and has
        /// to stay so once the database names another group. Only making a bin asks the switch.
        ///
        /// **A bin that is a group of the store, or sits inside one, is no bin to record**: it is
        /// out of reach as the store is, `STORE.md` §633, in an arrangement §637 names as
        /// unsupported, and a record of it would offer the store's own group for release on the
        /// Store page.
        /// </remarks>
        public static StoreRecycleBin Of(PwDatabase database)
        {
            var root = database == null ? null : database.RootGroup;
            var bin = KdbxVault.Bin(database, root);
            if (bin != null)
            {
                return Recordable(bin) ? StoreRecycleBin.Of(bin.Uuid.UuidBytes) : StoreRecycleBin.None();
            }

            return root != null && database.RecycleBinEnabled
                ? StoreRecycleBin.Making(new PwUuid(true).UuidBytes)
                : StoreRecycleBin.None();
        }

        /// <summary>Whether a write of the plugin's own records this bin: every bin but a group of the store.</summary>
        public static bool Recordable(PwGroup bin)
        {
            return bin != null && !StoreNodes.Holds(bin);
        }

        /// <summary>
        /// Makes the recycle bin under this identifier at the end of the root, as KeePass's own
        /// first delete makes it, and names it as the database's bin; <paramref name="unmake"/>
        /// takes both back.
        /// </summary>
        /// <remarks>
        /// **`RecycleBinChanged` is left alone**, as KeePass's own first delete leaves it. A merge
        /// reads it as the moment somebody decided about the bin, so a stamp here made a bin the
        /// plugin made outrank, at the next synchronize, an operator turning the bin off on
        /// another copy.
        /// </remarks>
        public static PwGroup Make(PwDatabase database, PwUuid identifier, out Action unmake)
        {
            if (database == null)
            {
                throw new ArgumentNullException(nameof(database));
            }

            var root = database.RootGroup;
            if (root == null)
            {
                throw new DatabaseShut("the database is not open");
            }

            var wasUuid = database.RecycleBinUuid;
            var bin = new PwGroup(false, true, Name, PwIcon.TrashBin) { Uuid = identifier, EnableAutoType = false, EnableSearching = false };
            root.AddGroup(bin, true);
            database.RecycleBinUuid = bin.Uuid;

            unmake = () =>
            {
                root.Groups.Remove(bin);
                database.RecycleBinUuid = wasUuid;
            };

            return bin;
        }
    }
}
