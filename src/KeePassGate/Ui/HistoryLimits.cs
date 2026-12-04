namespace KeePassGate.Ui
{
    /// <summary>
    /// The history limits of a database as the open Database Settings dialog shows them on its
    /// Advanced tab, `STORE.md` §636: what that dialog's OK would write.
    /// </summary>
    public sealed class HistoryLimits
    {
        public HistoryLimits(int? items, long? size)
        {
            Items = items;
            Size = size;
        }

        /// <summary>The most history items kept of each entry, 0 for none; null where the limit is switched off.</summary>
        public int? Items { get; private set; }

        /// <summary>The most bytes of history kept of each entry, 0 for none; null where the limit is switched off.</summary>
        public long? Size { get; private set; }
    }
}
