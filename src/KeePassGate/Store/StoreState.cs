namespace KeePassGate.Store
{
    /// <summary>
    /// The state of the store as a whole, as the reading judges it. The values are in the order
    /// `STORE.md` §656 answers them: a store in two of these states is in the earlier.
    /// </summary>
    public enum StoreState
    {
        /// <summary>No store key is found, so nothing is recognized as the store's, `STORE.md` §632.</summary>
        None,

        /// <summary>Records under more than a single store key stand, `STORE.md` §649.</summary>
        Split,

        /// <summary>
        /// The store states a format other than the plugin's, above it or below it, or holds a
        /// record, an item or an object of a kind the plugin does not know, `STORE.md` §651 and
        /// §621.
        /// </summary>
        Outdated,

        /// <summary>The store is not whole, `STORE.md` §624.</summary>
        Stopped,

        /// <summary>
        /// The store is whole and has no room for its next write, `STORE.md` §643: served for every
        /// read and every change of the operator's own entries, a client's write into it answered
        /// `frozen` until a write of the operator's gives it room, §656, a change that has to record
        /// the recycle bin among them, §619, and every write that needs room, an item more or a
        /// longer `after`, refused by the ceilings.
        /// </summary>
        Frozen,

        /// <summary>
        /// A single store key stands, the store is of the plugin's format, it is whole, and it has
        /// room for its next write.
        /// </summary>
        Whole,
    }

    /// <summary>
    /// The words a client is answered with under `503` while the store holds the gate back,
    /// `STORE.md` §656, each sent in the body's `error` and in `KPG-Unavailable` as `locked` and
    /// `undecided` are.
    /// </summary>
    /// <remarks>
    /// **Part of the contract**: the routing document declares each, and the reference client has
    /// a class for each. A word added here alone fails the test that holds the document's words to
    /// the words the code can send.
    /// </remarks>
    public static class StoreWords
    {
        /// <summary>Several store keys stand, until the operator keeps a store.</summary>
        public const string Split = "split";

        /// <summary>
        /// The store states a format other than the plugin's, or holds a record of a kind it does
        /// not know, until a plugin of the store's format reads it or the store is started again.
        /// </summary>
        public const string Outdated = "outdated";

        /// <summary>The store is stopped, until it is sealed again.</summary>
        public const string Stopped = "stopped";

        /// <summary>
        /// The store has no room for its next write and a compaction gives it none, answered to a
        /// request through which a client writes into the store, a change that has to record the
        /// recycle bin among them, and to no other, until the operator gives the store room,
        /// `STORE.md` §656: never by <see cref="Of"/>, since every other request is served.
        /// </summary>
        public const string Frozen = "frozen";

        /// <summary>
        /// The file holds no store key, answered only by a gate that was serving the database when
        /// the key went, from what it served with, until the database is locked or closed.
        /// </summary>
        public const string Lost = "lost";

        /// <summary>
        /// The word the gate answers a store in this state with, or null where it holds nothing
        /// back: <see cref="Of"/>, and <see cref="Lost"/> for a file with no store key.
        /// </summary>
        /// <remarks>
        /// **Apart from <see cref="Of"/>, because a write and the tab read the same state as no
        /// store yet**, which a Create starts and the tab offers to create: nothing in a file
        /// tells a key lost from a store never made. The gate answers it only from what it last
        /// served a database with, so the word reaches only a client that was being served when
        /// the key went.
        /// </remarks>
        public static string Answered(StoreState state)
        {
            return state == StoreState.None ? Lost : Of(state);
        }

        /// <summary>
        /// The word every request to a database whose store is in this state is answered with, or
        /// null where the store holds no request back: a store that is whole, frozen or not, and a
        /// database with no store key.
        /// </summary>
        public static string Of(StoreState state)
        {
            switch (state)
            {
                case StoreState.Split:
                    return Split;
                case StoreState.Outdated:
                    return Outdated;
                case StoreState.Stopped:
                    return Stopped;
                case StoreState.None:
                case StoreState.Frozen:
                case StoreState.Whole:
                    return null;
                default:
                    // A state nothing here names holds the gate back, in the strictest word.
                    return Stopped;
            }
        }
    }
}
