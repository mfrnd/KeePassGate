namespace KeePassGate.Store
{
    /// <summary>
    /// A statement that took a certificate away as a ledger carries it, `STORE.md` §611 and §648:
    /// under the identifier of the record it restates, its `certificate`, its `renewed` and its
    /// `from`, each text for text as the record holds it.
    /// </summary>
    /// <remarks>
    /// **A text is kept as it is**, as an item's is: a `certificate` or a `from` that is no
    /// admission key, or a `renewed` holding a text that is none, is passed over where an
    /// admission key is asked for, `STORE.md` §658.
    /// </remarks>
    internal sealed class StoreCarried
    {
        public StoreCarried(string id, string certificate, string renewed, string from)
        {
            Id = id;
            Certificate = certificate;
            Renewed = renewed;
            From = from;
        }

        /// <summary>The identifier of the record the statement restates, 32 lowercase hexadecimal characters.</summary>
        public string Id { get; private set; }

        public string Certificate { get; private set; }

        /// <summary>The text of its `renewed`: admission keys separated by single spaces, or empty.</summary>
        public string Renewed { get; private set; }

        /// <summary>The text of its `from`, or null where it holds none.</summary>
        public string From { get; private set; }
    }
}
