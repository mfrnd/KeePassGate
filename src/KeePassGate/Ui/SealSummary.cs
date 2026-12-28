using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Store;

namespace KeePassGate.Ui
{
    /// <summary>A row of the seal's dialog: an entry, its owner, and its state after sealing.</summary>
    internal sealed class SealRow
    {
        public SealRow(string entry, string belongsTo, string after, string sentence, IEnumerable<string> identifiers)
        {
            Entry = entry;
            BelongsTo = belongsTo;
            After = after;
            Tip = Tooltips.OnARow(
                Tooltips.Folded(sentence) + Environment.NewLine + entry + ", " + belongsTo, identifiers);
        }

        /// <summary>The kind of the entry: the first column.</summary>
        public string Entry { get; private set; }

        /// <summary>The group, entry, client or other subject the entry is about: the second column.</summary>
        public string BelongsTo { get; private set; }

        /// <summary>The result for the operator: the third column.</summary>
        public string After { get; private set; }

        /// <summary>
        /// The row's tooltip: a sentence on the result, the first two columns whole, and the whole
        /// identifiers of the deletion records that tell of the entry, as many as a tooltip holds.
        /// </summary>
        public string Tip { get; private set; }
    }

    /// <summary>
    /// Every text the seal's dialog shows of a stopped store, `STORE.md` §625: the reason, a row for
    /// each loss, and the line that counts what the seal keeps.
    /// </summary>
    /// <remarks>
    /// **Apart from the dialog**, so that every string it shows is held by a test with no window,
    /// as the authority page's are by `AuthorityDescription`.
    ///
    /// **The third column names the result for the operator** and nothing of how the seal writes
    /// it: a rule the seal writes granting nothing and a rule it leaves refusing read alike, since
    /// both grant nothing until the rule is set again.
    /// </remarks>
    internal sealed class SealSummary
    {
        public const string SummaryEntry = "Summary entry";
        public const string Ledger = "List of replaced entries";
        public const string Switch = "Switch for unnamed profiles";
        public const string Answer = "Answer to renewals";
        public const string RecycleBin = "Recycle bin";
        public const string Revocation = "Revocation";
        public const string Removal = "Removal of a profile";
        public const string Withdrawn = "Certificate taken away";
        public const string Retirement = "Retirement of an authority";
        public const string Damaged = "Damaged entry";
        public const string SetAside = "Record of a replaced store";
        public const string Other = "Other entry";

        public const string TheStore = "The store";
        public const string NotHeld = "Not in this database";

        public const string Replaced = "Replaced by a new one";
        public const string GrantsNothing = "Grants nothing until set again";
        public const string RefusesUnnamed = "Refuses them until set again";
        public const string RefusesRenewals = "Refused until allowed again";
        public const string StaysHidden = "Stays hidden from clients";
        public const string ServedAgain = "This store is served again";

        /// <summary>The line over the list where a deletion record tells of every loss.</summary>
        public const string OverDeleted = "Deleted entries:";

        /// <summary>The line over the list where a row is about an entry the database still holds.</summary>
        public const string OverAffected = "Affected entries:";

        /// <summary>The line in the list's place where there is no row.</summary>
        public const string NoneFound = "Deleted entries: none found.";

        /// <summary>The length of a key's start, as every short key on the tab shows it.</summary>
        private const int Short = 8;

        internal SealSummary(string reason, string over, IReadOnlyList<SealRow> rows, string kept)
        {
            Reason = reason;
            Over = over;
            Rows = rows;
            Kept = kept;
        }

        /// <summary>The first line: the reason the store is stopped.</summary>
        public string Reason { get; private set; }

        /// <summary>The line over the list, or in its place where there is no row.</summary>
        public string Over { get; private set; }

        /// <summary>The rows, in the order the dialog lists them.</summary>
        public IReadOnlyList<SealRow> Rows { get; private set; }

        /// <summary>The last line: the count of what the seal keeps.</summary>
        public string Kept { get; private set; }

        /// <summary>The texts for a stopped store.</summary>
        /// <param name="sealedStore">The store as the seal leaves it, whole, `SealActs.Sealed`.</param>
        /// <param name="nodeTitle">A node's title by its identifier, or null where the tree does not hold it.</param>
        /// <param name="clientName">A client's name by its client key, or null where no admission names it.</param>
        public static SealSummary Of(
            StoreLosses losses, StoreReading sealedStore, Func<string, string> nodeTitle, Func<string, string> clientName)
        {
            var rows = RowsOf(losses, nodeTitle, clientName);
            var over = rows.Count == 0 ? NoneFound : losses.DeletedAlone ? OverDeleted : OverAffected;
            return new SealSummary(ReasonOf(losses), over, rows, KeptOf(sealedStore));
        }

        /// <summary>
        /// The first line, for the first condition of `STORE.md` §624 the store fails. A deleted
        /// list of replaced entries goes before the summary entries, since the plugin deleted
        /// those itself and only the list tells so.
        /// </summary>
        internal static string ReasonOf(StoreLosses losses)
        {
            return "The store is stopped: " + Condition(losses) + ".";
        }

        /// <summary>The rows of what a stopped store lost.</summary>
        internal static IReadOnlyList<SealRow> RowsOf(
            StoreLosses losses, Func<string, string> nodeTitle, Func<string, string> clientName)
        {
            var rows = new List<SealRow>();

            rows.AddRange(losses.SetAside.Select(stop => new SealRow(
                SetAside,
                "Store key " + Start(stop.Value),
                ServedAgain,
                "This store was replaced by the store with that key, which is no longer in this database. "
                + "If the key comes back, no client is served until a store is kept.",
                new[] { stop.Key })));

            // A ledger deleted with no deletion record has no row, and the summary entries it
            // answered are listed alone, `STORE.md` §625.
            if (losses.LedgerLost)
            {
                rows.Add(new SealRow(
                    Ledger,
                    TheStore,
                    Replaced,
                    "Every deleted summary entry is taken as replaced by the plugin, "
                    + "since an entry deleted by hand looks the same. "
                    + "Every rule with a deleted version grants nothing until it is set again.",
                    losses.LedgerDeletions));
            }

            if (losses.Heads.Count > 0)
            {
                rows.Add(new SealRow(
                    losses.Heads.Count == 1 ? SummaryEntry : Counted(losses.Heads.Count, null, "summary entries"),
                    TheStore,
                    Replaced,
                    "A new summary entry is written from the entries that are left.",
                    losses.Heads));
            }

            rows.AddRange(losses.Lost.Select(loss => ObjectRow(loss.Object, nodeTitle, clientName, loss.Lost)));

            const string clientRefused = "The client is refused, as before.";
            const string profileRemoved = "The profile stays off the list of profiles and grants nothing.";
            const string certificateRefused = "The certificate is refused, as before.";
            const string authorityRefused = "Certificates of the authority are refused, as before.";
            rows.AddRange(losses.Revoked.Select(client =>
                new SealRow(Revocation, Client(client, clientName), "Stays revoked", clientRefused, Told(client, losses.RevokedBy))));
            rows.AddRange(Unnamed(losses, StoreKinds.Revoked, Revocation, "Stays revoked", clientRefused));
            rows.AddRange(losses.Removed.Select(removal =>
                new SealRow(Removal, "Profile \"" + removal.Key + "\"", "Stays removed", profileRemoved, new[] { removal.Value })));
            rows.AddRange(Unnamed(losses, StoreKinds.Removed, Removal, "Stays removed", profileRemoved));
            rows.AddRange(losses.Withdrawn.Select(statement =>
                new SealRow(Withdrawn, "Certificate " + Start(statement.Value), "Stays taken away", certificateRefused, new[] { statement.Key })));
            rows.AddRange(Unnamed(losses, StoreKinds.Withdrawn, Withdrawn, "Stays taken away", certificateRefused));
            rows.AddRange(losses.Retired.Select(authority =>
                new SealRow(Retirement, "Authority " + Start(authority), "Stays retired", authorityRefused, Told(authority, losses.RetiredBy))));
            rows.AddRange(Unnamed(losses, StoreKinds.Retired, Retirement, "Stays retired", authorityRefused));

            rows.AddRange(losses.Damaged.Select(damaged =>
            {
                var title = damaged.Title();
                return new SealRow(
                    Damaged, string.IsNullOrEmpty(title) ? Start(damaged.Hex) : title, "Deleted", "The entry cannot be read, so it is deleted.", new[] { damaged.Hex });
            }));

            rows.AddRange(losses.RefusesAfter.Select(objectText => ObjectRow(objectText, nodeTitle, clientName, Array.Empty<string>())));
            return rows;
        }

        /// <summary>
        /// The line counting what the seal keeps: the authorities, the clients as the Clients page
        /// counts them, the profiles, the nodes with rules and the refusals of renewals, a count of
        /// none left out.
        /// </summary>
        internal static string KeptOf(StoreReading sealedStore)
        {
            var inForce = sealedStore.InForce;
            var nodes = inForce.Objects
                .Where(objectText => inForce.VersionsOf(objectText).Count > 0)
                .Select(NodeOf)
                .Where(node => node != null)
                .Distinct(StringComparer.Ordinal)
                .Count();
            var refusals = inForce.Objects
                .Select(objectText =>
                {
                    string client;
                    return RenewalText.ReadObject(objectText, out client) ? client : null;
                })
                .Count(client => client != null && StoredRenewals.AnswerOf(inForce, client) != null);

            var parts = new[]
                {
                    Counted(inForce.Authorities.Count, "authority", "authorities"),
                    Counted(ClientReaches.Admitted(sealedStore, DateTimeOffset.UtcNow), "client", "clients"),
                    Counted(ProfileNames.Of(sealedStore).Names.Count, "profile", "profiles"),
                    Counted(nodes, "group or entry with rules", "groups or entries with rules"),
                    Counted(refusals, "refusal of renewals", "refusals of renewals"),
                }
                .Where(part => part != null)
                .ToList();
            return "Kept: " + (parts.Count == 0 ? "nothing" : string.Join(", ", parts)) + ".";
        }

        private static string Condition(StoreLosses losses)
        {
            if (losses.Stops.Contains(StoreStop.LedgerDeleted))
            {
                return "its list of replaced entries was deleted";
            }

            switch (losses.Stops[0])
            {
                case StoreStop.Damage:
                    return losses.Damaged.Count == 1 ? "1 entry is damaged" : Counted(losses.Damaged.Count, null, "entries are damaged");
                case StoreStop.NotRestated:
                    return losses.SetAside.Count > 0
                        ? "it was replaced by a store that is no longer in this database"
                        : "its summary entry leaves out an entry";
                default:
                    return losses.Heads.Count == 0 ? "it has no valid summary entry"
                        : losses.Heads.Count == 1 ? "its summary entry was deleted"
                        : Counted(losses.Heads.Count, null, "summary entries were deleted");
            }
        }

        /// <summary>The row of a rule, a switch, an answer to renewals or a recycle bin.</summary>
        /// <param name="told">The deletion records that tell of the object; none, and the row
        /// carries the object's text.</param>
        private static SealRow ObjectRow(string objectText, Func<string, string> nodeTitle, Func<string, string> clientName, IReadOnlyList<string> told)
        {
            var identifiers = told.Count == 0 ? new[] { objectText } : told;
            string node;
            string profile;
            if (RuleText.ReadObject(objectText, out node, out profile))
            {
                return profile == null
                    ? new SealRow(
                        Switch, Node(node, nodeTitle), RefusesUnnamed,
                        "The box \"" + GrantTab.SealCheckBoxText + "\" is ticked on the KPG tab of the group or the entry.", identifiers)
                    : new SealRow(
                        "Rule for \"" + profile + "\"", Node(node, nodeTitle), GrantsNothing,
                        "The rule can be set again on the KPG tab of the group or the entry.", identifiers);
            }

            var group = StoreBins.GroupOf(objectText);
            if (group != null)
            {
                return new SealRow(
                    RecycleBin, Node(group, nodeTitle), StaysHidden,
                    "Clients cannot see this group until it is released on the Store page.", identifiers);
            }

            string client;
            return RenewalText.ReadObject(objectText, out client)
                ? new SealRow(
                    Answer, Client(client, clientName), RefusesRenewals,
                    "The client cannot renew its certificate until its renewals are allowed on the Clients page.", identifiers)
                : new SealRow(Other, objectText, "Stays refused", "This version of the plugin does not know the entry.", identifiers);
        }

        private static string Node(string node, Func<string, string> nodeTitle)
        {
            var title = nodeTitle(node);
            return string.IsNullOrEmpty(title) ? NotHeld : title;
        }

        private static string Client(string client, Func<string, string> clientName)
        {
            var name = clientName(client);
            return string.IsNullOrEmpty(name) ? "Client " + Start(client) : name + " (" + Start(client) + ")";
        }

        /// <summary>The whole client key or authority `id`, and each deletion record that tells of it.</summary>
        private static IEnumerable<string> Told(string value, IReadOnlyDictionary<string, IReadOnlyList<string>> by)
        {
            IReadOnlyList<string> told;
            return new[] { value }.Concat(by.TryGetValue(value, out told) ? told : Enumerable.Empty<string>());
        }

        /// <summary>
        /// The rows of the decisions of a kind whose subject the database names nowhere, `STORE.md`
        /// §611.
        /// </summary>
        private static IEnumerable<SealRow> Unnamed(StoreLosses losses, string kind, string entry, string after, string sentence)
        {
            return losses.Unnamed
                .Where(decision => decision.Kind == kind)
                .Select(decision => new SealRow(entry, NotHeld, after, sentence, decision.Told));
        }

        /// <summary>The node of an object of a rule or a switch, or null for any other object.</summary>
        private static string NodeOf(string objectText)
        {
            string node;
            string profile;
            return RuleText.ReadObject(objectText, out node, out profile) ? node : null;
        }

        private static string Start(string key)
        {
            return key == null || key.Length <= Short ? key : key.Substring(0, Short);
        }

        /// <summary>A count and its noun, or null for none.</summary>
        private static string Counted(int count, string one, string many)
        {
            return count == 0 ? null : count.ToString("N0", CultureInfo.CurrentCulture) + " " + (count == 1 ? one : many);
        }
    }
}
