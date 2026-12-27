using System;
using System.Runtime.Serialization;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Holding the thread that owns KeePass's windows still while another thread reads what it
    /// owns.
    /// </summary>
    /// <remarks>
    /// **Every read of KeePass's objects off its own thread goes through this**, `DESIGN.md`
    /// §119. KeePass changes its tree on that thread with no sign that it is doing so: an
    /// operator's edit, a merge, or this plugin's own writer. A connection thread reading the same
    /// lists meanwhile threw, found a slot a removal had emptied, or missed a key that was there,
    /// and none of that can be detected from the reading side, where a list bumps its version
    /// too late to show. A thread that is waiting for a read to finish changes nothing, so the read
    /// sees a tree standing still.
    ///
    /// **Held for one read step**: a sweep, a lookup, a walk up the rules, an admission record,
    /// the whole of a request that changes nothing, or a change's asking before its turn, each of
    /// which the router holds once so that all of those are read from one database. Nothing that
    /// waits belongs inside a hold, because KeePass's window waits with it: not the writer, not the
    /// audit's pacing or its file, not a dialog, and not the network. **What the audit is given
    /// inside a hold is queued**, as a line given on KeePass's own thread is, past the bound at
    /// which a connection's line waits for room: `ControlUiThread.MayNotWait`. What is logged
    /// anywhere is handed to the log's own writer, which nothing waits for.
    /// </remarks>
    public interface IReadHold
    {
        /// <summary>
        /// What <paramref name="read"/> returned, having run on the calling thread while KeePass's
        /// thread waited for it.
        /// </summary>
        /// <remarks>
        /// **Throws `VaultUnsettled` when the read cannot be trusted**, which a handler answers as
        /// `503 busy`: KeePass's thread could not be held within the wait, or the read outlasted
        /// the limit and KeePass's thread was let go before it finished, whether it returned or
        /// threw. Anything else the read threw is thrown as it was.
        ///
        /// A read already inside a hold, or running on KeePass's own thread, is simply run: the
        /// tree cannot move under it either way.
        /// </remarks>
        T Hold<T>(Func<T> read);

        /// <summary>
        /// A number naming the outermost hold the calling thread is inside, never the same for two
        /// holds, and 0 inside none and on KeePass's own thread.
        /// </summary>
        /// <remarks>
        /// **What lets a hold read the plugin's store once**, `STORE.md` §620: inside a hold by a
        /// connection the tree cannot move, so every question of that hold is answered from the
        /// reading made for it, and a reading is used by no other hold. On KeePass's own thread
        /// the tree can move between two questions of a single turn, so nothing is shared there,
        /// and every question reads afresh.
        /// </remarks>
        long Stamp { get; }
    }

    /// <summary>
    /// A thread holding KeePass's thread still asked that thread for something, which it cannot do
    /// until the hold ends.
    /// </summary>
    /// <remarks>
    /// A defect here rather than anything a caller or the operator did, so it is thrown as one, to
    /// be counted where the catch-alls count everything: waited out instead, it would hold
    /// KeePass's window for the length of the hold's limit and then fail anyway. Deliberately not
    /// a `GateFailure`, which several filters take as an ordinary failure to read custom data.
    /// </remarks>
    [Serializable]
    public sealed class HoldMisused : Exception
    {
        public HoldMisused(string message)
            : base(message)
        {
        }

        private HoldMisused(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
        }
    }
}
