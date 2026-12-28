using System.Collections.Generic;
using System.Linq;
using KeePassGate.Store;

namespace KeePassGate.Testing
{
    /// <summary>
    /// The ledgers of replaced entries a reading holds, as a test asks about them: those in force,
    /// and how many identifiers they name, `STORE.md` §611 and §623.
    /// </summary>
    /// <remarks>
    /// **Worked out here from what the reading holds**, the ledgers present and the names each
    /// holds, by the rule of `STORE.md` §623: a ledger is in force where no deletion record names
    /// it and no other ledger present names it.
    /// </remarks>
    internal static class StoreLedgers
    {
        /// <summary>The ledgers in force, in the order the entries were walked.</summary>
        public static IReadOnlyList<FoundRecord> InForce(StoreInForce inForce)
        {
            var present = inForce.Ledger.Present;
            return present
                .Where(ledger => ledger.InForce && !present.Any(other => !ReferenceEquals(other, ledger) && Names(other, ledger.Hex)))
                .ToList();
        }

        /// <summary>
        /// The number of identifiers the ledgers in force name, each counted once.
        /// </summary>
        public static int Named(StoreInForce inForce)
        {
            return inForce.Ledger.Names().Count();
        }

        private static bool Names(FoundRecord ledger, string hex)
        {
            StoreId identifier;
            return StoreId.TryParse(hex, out identifier) && ledger.Form.Replaces.Names(identifier);
        }
    }
}
