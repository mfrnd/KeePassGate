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
    /// named by a search of each ledger in force, with no union made of them.
    /// </remarks>
    internal sealed class StoreLedger
    {
        private readonly IReadOnlyList<StoreNames> _names;
        private readonly IReadOnlyList<StoreChecked> _inForce;

        private StoreLedger(IReadOnlyList<FoundRecord> present, IReadOnlyList<FoundRecord> inForce)
        {
            Present = present;
            _names = inForce.Select(ledger => ledger.Form.Replaces).ToList();
            _inForce = inForce.Select(ledger => ledger.Form).ToList();
        }

        /// <summary>Every ledger present that reads, in the order the entries were walked.</summary>
        public IReadOnlyList<FoundRecord> Present { get; private set; }

        /// <summary>
        /// Whether a ledger in force carries this very statement, every text of it, `STORE.md`
        /// §611. A write with no ledger of its own writes no item for such a statement.
        /// </summary>
        public bool Carries(StoreCarried statement)
        {
            for (var index = 0; index < _inForce.Count; index++)
            {
                if (_inForce[index].Carries(statement))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The ledgers among these records, and those in force.</summary>
        public static StoreLedger Of(IEnumerable<FoundRecord> records)
        {
            var present = records.Where(record => record.Is(StoreKinds.Replaced)).ToList();
            var inForce = new List<FoundRecord>();
            foreach (var ledger in present.Where(ledger => ledger.InForce))
            {
                StoreId identifier;
                if (!StoreId.TryParse(ledger.Hex, out identifier)
                    || !present.Any(other => !ReferenceEquals(other, ledger) && other.Form.Replaces.Names(identifier)))
                {
                    inForce.Add(ledger);
                }
            }

            return new StoreLedger(present, inForce);
        }

        /// <summary>Whether a ledger in force names anything, so that asking it of an identifier can answer yes.</summary>
        public bool Naming
        {
            get
            {
                for (var index = 0; index < _names.Count; index++)
                {
                    if (_names[index].Count > 0)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Whether a ledger in force names this identifier.</summary>
        public bool Replaced(StoreId identifier)
        {
            for (var index = 0; index < _names.Count; index++)
            {
                if (_names[index].Names(identifier))
                {
                    return true;
                }
            }

            return false;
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
            if (_names.Count == 1)
            {
                return _names[0].All;
            }

            return Merged();
        }

        private IEnumerable<StoreId> Merged()
        {
            var at = new int[_names.Count];
            while (true)
            {
                var least = -1;
                for (var index = 0; index < _names.Count; index++)
                {
                    if (at[index] < _names[index].Count
                        && (least < 0 || _names[index].All[at[index]].CompareTo(_names[least].All[at[least]]) < 0))
                    {
                        least = index;
                    }
                }

                if (least < 0)
                {
                    yield break;
                }

                var next = _names[least].All[at[least]];
                yield return next;
                for (var index = 0; index < _names.Count; index++)
                {
                    while (at[index] < _names[index].Count && _names[index].All[at[index]].CompareTo(next) == 0)
                    {
                        at[index]++;
                    }
                }
            }
        }
    }
}
