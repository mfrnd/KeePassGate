using System;

namespace KeePassGate.Store
{
    /// <summary>
    /// The database's recycle bin as a reading of the store found it, `STORE.md` §619: what a write
    /// of the plugin's own records, and the bin a store started makes where the database keeps a
    /// bin and has none.
    /// </summary>
    internal sealed class StoreRecycleBin
    {
        private readonly byte[] _toMake;

        private StoreRecycleBin(string current, byte[] toMake)
        {
            Current = current;
            _toMake = toMake;
        }

        /// <summary>
        /// The identifier of the current bin, 32 lowercase hexadecimal characters: the group the
        /// database names as its recycle bin, switched on or off, where the tree holds that group.
        /// Null otherwise.
        /// </summary>
        public string Current { get; private set; }

        /// <summary>
        /// The identifier a store started makes the bin under, where the recycle bin is switched
        /// on and the tree holds none, or null: drawn once for the reading, so that every plan over
        /// it names the same group.
        /// </summary>
        public byte[] ToMake
        {
            get { return _toMake == null ? null : (byte[])_toMake.Clone(); }
        }

        /// <summary>A database whose current bin is the group of this identifier.</summary>
        public static StoreRecycleBin Of(byte[] current)
        {
            if (current == null)
            {
                throw new ArgumentNullException(nameof(current));
            }

            return new StoreRecycleBin(Hex.Of(current), null);
        }

        /// <summary>A database whose recycle bin is on and not there yet, which a store started makes under this identifier.</summary>
        public static StoreRecycleBin Making(byte[] toMake)
        {
            if (toMake == null)
            {
                throw new ArgumentNullException(nameof(toMake));
            }

            return new StoreRecycleBin(null, (byte[])toMake.Clone());
        }

        /// <summary>A database with no bin to record and none to make.</summary>
        public static StoreRecycleBin None()
        {
            return new StoreRecycleBin(null, null);
        }
    }
}
