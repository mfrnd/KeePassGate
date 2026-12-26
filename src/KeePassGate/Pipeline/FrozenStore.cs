using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Store;
using KeePassGate.Transport;

namespace KeePassGate.Pipeline
{
    /// <summary>
    /// What a request through which a client writes into the plugin's store is answered while the
    /// store is frozen, `STORE.md` §643 and §656: `503 frozen`, before its body is checked, before
    /// the operator is asked and before anything is spent.
    /// </summary>
    /// <remarks>
    /// **Frozen is a store a compaction gives no room**, `IGateTarget.IsFrozen`: a store full for
    /// want of the names of its summary entry is let through, and the request's write compacts it
    /// first, `Authority.CompactActs.Planned`.
    ///
    /// **A guard of the operations through which a client writes into the store**, which
    /// `STORE.md` §656 lists, and of no other, `Spec.GateOperations.Guards`: every other route
    /// serves a frozen store as a store with room, a change to the operator's own entries among
    /// them. Such a change writes into the store only where it leaves a recycle bin the store does
    /// not record, §619, and is then taken back and answered `503 frozen` by its write. A route
    /// added later that writes into the store by itself joins that list and is guarded in the
    /// change that adds it.
    ///
    /// **Asked once the route is reached**, the order of §656: the connection was answered no
    /// word, the caller reached the route, and a pairing's own guard let it in. It is asked before
    /// the body is checked and before the handler judges the client's standing again, so a
    /// renewal or a certificate given up by a client whose admission went after its connection
    /// was judged is answered `frozen` rather than `401 unpaired`.
    ///
    /// **A store that freezes after this is asked** is answered the same word by the write in its
    /// own turn, which reads the store again, `Bridge.StoreReadings.WriteWordOf`.
    /// </remarks>
    public static class FrozenStore
    {
        /// <summary>
        /// Whether the request goes on: answered `503 frozen` and false where the database's store
        /// is frozen, `503 locked` and false where the database shut as it was read, `500` and
        /// false where no database is served on the request, and true otherwise.
        /// </summary>
        /// <remarks>
        /// **No database is no answer that the store has room**: every connection carries the
        /// database it is served from, so a request without one is this plugin failing, and it is
        /// refused as the handlers behind this guard refuse it.
        ///
        /// A reading that could not be made throws `VaultUnsettled` to the router, which answers it
        /// `503 busy`, as every reading the router meets is answered.
        /// </remarks>
        public static bool Writable(IGateContext context)
        {
            var target = ServedDatabase.TargetOf(context);
            if (target == null)
            {
                context.Respond(500, HttpResponse.ErrorBody("internal error"));
                return false;
            }

            bool frozen;
            try
            {
                frozen = target.IsFrozen;
            }
            catch (DatabaseShut error)
            {
                ServedDatabase.LogOf(context).Info("a write into the store could not be judged, because " + error.Message);
                context.Respond(503, HttpResponse.ErrorBody(LockedTarget.Error));
                return false;
            }

            if (!frozen)
            {
                return true;
            }

            ServedDatabase.LogOf(context).Info("a write into the store of " + CertificateDigest.Shorten(target.DatabaseId)
                                               + " was answered " + StoreWords.Frozen + ", since the store has no room for its next write and a compaction gives it none");
            context.Respond(503, HttpResponse.ErrorBody(StoreWords.Frozen));
            return false;
        }
    }
}
