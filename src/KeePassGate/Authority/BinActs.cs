using System;
using System.Linq;
using KeePassGate.Store;

namespace KeePassGate.Authority
{
    /// <summary>
    /// The acts about the recycle bins the store records, `STORE.md` §619: the version that
    /// records the database's bin where a change through the API leaves one no version holds.
    /// </summary>
    /// <remarks>
    /// **Every other write records the bin in its own plan**, `StoreWrite`, so the record is for
    /// the one write of the plugin's that has no act of the store: a change of the operator's
    /// entries through the API, whose removal may have made the bin. It is staged in the change's
    /// own turn and saved with it.
    /// </remarks>
    internal static class BinActs
    {
        /// <summary>The name of the act that records the bin, as the log names it.</summary>
        public const string RecordName = "recording the recycle bin";


        /// <summary>
        /// The act recording the database's bin as this reading found it, or null where there is
        /// nothing to record: the database keeps no bin or has none, no store key stands, or a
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
    }
}
