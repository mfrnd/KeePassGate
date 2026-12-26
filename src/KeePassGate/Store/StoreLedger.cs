using System;
using System.Collections.Generic;
using System.Linq;

namespace KeePassGate.Store
{
    /// <summary>
    /// The ledgers of replaced entries under a store key, `STORE.md` §611: every record of kind
    /// `replaced` that reads, those in force, and whether a write of the plugin's own replaced an
    /// identifier.
    /// </summary>
    /// <remarks>
    /// **A ledger is in force** where it is a record, no deletion record names it and no other
    /// ledger present names it; several in force are a union, `STORE.md` §623.
    ///
    /// **Read once, and kept with the checked form**, `StoreChecked.Replaces`: the names of a
    /// ledger nothing changed are never read again, and a hold asks whether an identifier is
    /// named by a search of the lone ledger's own list. Compact store leaves a single ledger. For
    /// several in force the reading makes a union of their lists once.
    /// </remarks>
    internal sealed class StoreLedger
    {
        private readonly StoreNames _names;
        private readonly Func<StoreCarried, bool> _carries;

        private StoreLedger(IReadOnlyList<FoundRecord> present, IReadOnlyList<FoundRecord> inForce)
        {
            Present = present;
            _names = StoreNames.Union(inForce.Select(ledger => ledger.Form.Replaces).ToList());
            _carries = inForce.Count == 1
                ? (Func<StoreCarried, bool>)inForce[0].Form.Carries
                : new HashSet<StoreCarried>(inForce.SelectMany(ledger => ledger.Form.Carried)).Contains;
        }

        /// <summary>Every ledger present that reads, in the order the entries were walked.</summary>
        public IReadOnlyList<FoundRecord> Present { get; private set; }

        /// <summary>
        /// Whether a ledger in force carries this very statement, every text of it, `STORE.md`
        /// §611. A write with no ledger of its own writes no item for such a statement.
        /// </summary>
        public bool Carries(StoreCarried statement)
        {
            return _carries(statement);
        }

        /// <summary>The ledgers among these records, and those in force.</summary>
        /// <remarks>
        /// **The names of several ledgers are put in a single list first**, here and for those in
        /// force, so that a file anybody can make, holding thousands of ledgers, costs a search
        /// for each question and not a look at every ledger.
        /// </remarks>
        public static StoreLedger Of(IEnumerable<FoundRecord> records)
        {
            var present = records.Where(record => record.Is(StoreKinds.Replaced)).ToList();
            var named = present.Count < 2
                ? StoreNames.None
                : StoreNames.Of(present.SelectMany(OfOthers).ToArray());
            return new StoreLedger(present, present.Where(ledger => ledger.InForce && !named.Names(Identifier(ledger))).ToList());
        }

        /// <summary>The identifiers a ledger names, but its own, which takes no ledger out of force.</summary>
        private static IEnumerable<StoreId> OfOthers(FoundRecord ledger)
        {
            var own = Identifier(ledger);
            return ledger.Form.Replaces.All.Where(name => name != own);
        }

        private static StoreId Identifier(FoundRecord ledger)
        {
            StoreId identifier;
            return StoreId.TryParse(ledger.Hex, out identifier) ? identifier : default(StoreId);
        }

        /// <summary>Whether a ledger in force names anything, so that asking it of an identifier can answer yes.</summary>
        public bool Naming
        {
            get { return _names.Count > 0; }
        }

        /// <summary>Whether a ledger in force names this identifier.</summary>
        public bool Replaced(StoreId identifier)
        {
            return _names.Names(identifier);
        }

        /// <summary>Whether a ledger in force names this identifier, written as lowercase hexadecimal.</summary>
        public bool Replaced(string hex)
        {
            StoreId identifier;
            return _names.Count > 0 && StoreId.TryParse(hex, out identifier) && Replaced(identifier);
        }

        /// <summary>Every identifier the ledgers in force name, each once, ascending.</summary>
        public IEnumerable<StoreId> Names()
        {
            return _names.All;
        }
    }
}
