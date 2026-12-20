using System.Collections.Generic;
using KeePassGate.Acl;

namespace KeePassGate.Pipeline
{
    /// <summary>Whether this caller may have the protected values on this node.</summary>
    /// <remarks>
    /// The one authorization question the handler of a change asks rather than the router, handed
    /// to it by the router so that the answer the handler acts on is the answer written down,
    /// through `AccessCheck.Reaches`, which records a refusal in the same walk that decides it. A
    /// protected value arrives inside the body of a change that is already allowed, so the only
    /// moment the question exists is while that change is being made. That is a reason for the
    /// handler to ask it, not a reason for the answer to go unrecorded, nor for the handler to
    /// decide it apart from what is recorded.
    ///
    /// A read asks nothing through this: what it serves is decided by the caller's view of the
    /// entry, and a value the view withholds is recorded through <see cref="ProtectedWithheld"/>.
    /// </remarks>
    /// <param name="profiles">
    /// The caller's profiles to ask with, for a question a change asks of each profile on its own,
    /// or null for every profile the caller holds.
    /// </param>
    /// <param name="written">
    /// Whether a refusal is written down. False for a string the entry does not hold, which the
    /// change answers as it answers a refused protected value: the refusal is then paced as its
    /// line would be and writes nothing, so that the two are paced alike, `DESIGN.md` §120.
    /// </param>
    public delegate bool ProtectedReach(
        IAclNode node, AclVerb verb, IReadOnlyList<string> profiles, bool written);
}
