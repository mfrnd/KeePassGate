using System.Collections.Generic;
using KeePassGate.Acl;
using KeePassGate.Spec;
using KeePassGate.Transport;

namespace KeePassGate.Pipeline
{
    /// <summary>
    /// `getGroupAccess` and `getEntryAccess`: what the caller may do at one group or entry, profile
    /// by profile, in the notation the KPG tab shows a rule in.
    /// </summary>
    /// <remarks>
    /// **The router has already answered, which is what declaring `any` buys.** It found the node,
    /// asked the rules about every verb and switch for each profile the caller holds, wrote the
    /// decision down, and refused with the `404` an absent node gets unless some profile is granted
    /// some verb there. All that remains here is to report what the router found. The router left
    /// it on the request, from the same walk as the decision, so the answer and the line in the
    /// audit cannot disagree.
    ///
    /// **One mask per profile, because a switch belongs to its rule.** One profile's `R` and
    /// another's `P` do not add up to reading a protected value, and a single mask made of both
    /// would claim that they do; `DESIGN.md` §137 has the title and the URL as the exception. A
    /// profile granted nothing at the node is eight dots rather than
    /// left out, so the members are exactly the profiles `getIdentity` reports as held.
    ///
    /// **And whether the node's own rules seal it**, beside the masks rather than in any of them,
    /// since it is about the node and no profile: the box **Refuse any profile not named here** as
    /// the KPG tab shows it on the node, from the decision the masks came from.
    /// </remarks>
    public static class AccessOperation
    {
        public static void Handle(IGateContext context)
        {
            object found;
            var grants = context.Items.TryGetValue(SpecRouter.GrantsItem, out found)
                ? found as IReadOnlyList<KeyValuePair<string, AclGrant>>
                : null;
            var sealedHere = context.Items.TryGetValue(SpecRouter.SealedItem, out found)
                ? (found as bool?)
                : null;

            if (grants == null || sealedHere == null)
            {
                // Only an operation the router decided as `any` arrives with them, so arriving
                // without is a defect, and it is answered as every absence is.
                context.Respond(404, HttpResponse.ErrorBody(SpecRouter.UnreachableError));
                return;
            }

            var json = new JsonWriter();
            json.Object("grants");

            foreach (var grant in grants)
            {
                json.Text(grant.Key, VerbMask.Of(grant.Value));
            }

            json.End();
            json.Flag("sealed", sealedHere.Value);
            context.Respond(200, json.Done());
        }
    }
}
