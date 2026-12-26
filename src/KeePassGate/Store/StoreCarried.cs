using System;

namespace KeePassGate.Store
{
    /// <summary>
    /// A statement that took a certificate away, `STORE.md` §648, as its record, an item or a ledger
    /// (§611) holds it: under the identifier of the record, its `certificate`, its `renewed` and its
    /// `from`, each text for text.
    /// </summary>
    /// <remarks>
    /// **Two statements are the same only where every text is**, the identifier among them. A
    /// record is restated, and a statement is carried by a ledger, only by the same statement.
    ///
    /// **A text is kept as it is**: a `certificate` or a `from` that is no admission key, or a
    /// `renewed` holding a text that is none, is passed over where an admission key is asked for,
    /// `STORE.md` §658.
    /// </remarks>
    internal sealed class StoreCarried : IEquatable<StoreCarried>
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

        /// <summary>
        /// The text of its `certificate`; empty in a ledger's statement whose certificate the file
        /// named nowhere, `STORE.md` §611.
        /// </summary>
        public string Certificate { get; private set; }

        /// <summary>
        /// The text of its `renewed`: admission keys separated by single spaces, or empty; null where
        /// a record or an item holds none.
        /// </summary>
        public string Renewed { get; private set; }

        /// <summary>The text of its `from`, or null where it holds none.</summary>
        public string From { get; private set; }

        public bool Equals(StoreCarried other)
        {
            return other != null
                   && string.Equals(Id, other.Id, StringComparison.Ordinal)
                   && string.Equals(Certificate, other.Certificate, StringComparison.Ordinal)
                   && string.Equals(Renewed, other.Renewed, StringComparison.Ordinal)
                   && string.Equals(From, other.From, StringComparison.Ordinal);
        }

        public override bool Equals(object other)
        {
            return Equals(other as StoreCarried);
        }

        /// <summary>
        /// Over every text, since a file somebody made can hold thousands of statements under a
        /// single identifier, and a hash of that alone would compare each with every other.
        /// </summary>
        public override int GetHashCode()
        {
            return (Id, Certificate, Renewed, From).GetHashCode();
        }
    }
}
