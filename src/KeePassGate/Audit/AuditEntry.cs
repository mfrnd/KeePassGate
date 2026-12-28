using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using KeePassGate.Authority;
using Newtonsoft.Json;

namespace KeePassGate.Audit
{
    /// <summary>
    /// One decision, as it is written down: the rules', or the operator's about an admission.
    /// </summary>
    /// <remarks>
    /// **The omissions are the design.** No entry title, no field name, no value, no group path, no
    /// profile a client asked about that it does not hold. A log of titles is an inventory of the
    /// database sitting beside the database, readable by anybody who can read a file, and it would
    /// be the easiest way to lose everything this plugin is for. A node is identified by its UUID,
    /// a certificate by its admission key and a client by its client key, all of which mean
    /// something to somebody holding the database and nothing to anybody else.
    ///
    /// **Both keys, under the names `/gate/whoami` answers them by**, so that one word means one
    /// thing wherever it is read. `admissionKey` is the certificate on the connection, or a
    /// certificate the operator's revocation ended, and a renewal changes it. `clientKey` is the
    /// client it belongs to, which each of its admissions carries and a renewal keeps, so every
    /// line a client caused while it was admitted is found under one value however often it
    /// renewed. A pairing makes it as a digest of the certificate it issues under a label of its
    /// own, which keeps it apart from that certificate's admission key. Taken from the admission
    /// the request already read, never read again for the line; the operator's revocation, which no
    /// request asked for, names the client key it revokes, beside each certificate of that client
    /// the copy admitted, read from the store once before the dialog's OK is applied. Null wherever
    /// no admission stands behind the line: a pairing nobody approved, a certificate refused before
    /// or without an admission, and a line about the store.
    ///
    /// The reason is a phrase this plugin chose from a fixed set, never text a caller sent. A log
    /// that echoed a request would be a log an attacker could write into.
    ///
    /// One JSON object per line, because that is the shape every log reader already has: a line is
    /// a record, a truncated write costs one record, and appending needs no rewriting of what came
    /// before.
    ///
    /// **The decision is a word**, so that a line has `"decision":"refused"` rather than `false`,
    /// which a person skimming a file can read rather than a flag they have to remember the sense
    /// of.
    ///
    /// **Three kinds of line, in one form.** Most state what the rules decided about a request, and
    /// their decision is `permitted` or `refused`. A line about an admission, which no rule decides,
    /// carries the operator's word or the act's: a pairing or a renewal `approved`, `refused` or
    /// `unanswered`, and a revocation `revoked`, the operator's or a client's own. A line about the
    /// store or its authority carries the act's. Their own words keep `permitted` meaning one
    /// thing, that the rules allowed something.
    ///
    /// **Every line has the first nine members**, `at` to `reason`, and one that does not apply is
    /// written as a bare `null` rather than left out, because a reader that has to tell "absent"
    /// from "not applicable" is a reader that will guess. Every further member belongs to one kind
    /// of line and is written on it alone: as `null` on every other line each would change every
    /// line to explain a few. `docs/audit.md` describes each.
    ///
    /// **That null is why `JsonBody` cannot read a line back**, since that reader takes strings and
    /// arrays of strings and nothing else. It is a real cost and it is paid deliberately: the lines
    /// it refuses are exactly the interesting ones, a question that never reached a node, which is
    /// every certificate this authority issued and the gate refused, and nothing in the plugin
    /// parses a line back: the one reader, `JsonLinesAudit.LastSeen`, finds the members it needs
    /// by position for the choosers. A decision of the rules always names an admission key, since a
    /// caller that proved nothing to this authority is not written down at all. The reader this
    /// file is written for is whatever the operator already greps with.
    /// </remarks>
    public sealed class AuditEntry
    {
        /// <summary>Marks the line of a request the rules permitted.</summary>
        public const string Granted = "permitted";

        /// <summary>Marks the line of a refusal, the rules' or the operator's.</summary>
        public const string Refused = "refused";

        /// <summary>Marks the line of a pairing or a renewal the operator approved.</summary>
        public const string Approved = "approved";

        /// <summary>Marks the line of a pairing or a renewal nobody answered.</summary>
        public const string Unanswered = "unanswered";

        /// <summary>Marks the line of a revocation, the operator's or a client's own.</summary>
        public const string Revoked = "revoked";

        /// <summary>Marks the line of the operator's seal of a stopped store, `STORE.md` §625.</summary>
        public const string Sealed = "sealed";

        /// <summary>Marks the line of the operator's store started again, `STORE.md` §632.</summary>
        public const string Started = "started";

        /// <summary>Marks the line of the operator's compaction of the store, `STORE.md` §643.</summary>
        public const string Compacted = "compacted";

        /// <summary>Marks the line of a store the operator kept among several, `STORE.md` §649.</summary>
        public const string Kept = "kept";

        /// <summary>Marks the line of an authority the operator kept among several, `STORE.md` §614.</summary>
        public const string AuthorityKept = "authority kept";

        public AuditEntry(
            DateTimeOffset at,
            string databaseId,
            string admissionKey,
            string clientKey,
            string operationId,
            string node,
            string decidedAt,
            bool permitted,
            string reason,
            IReadOnlyList<string> removedProfiles = null,
            string requested = null)
            : this(
                at,
                databaseId,
                admissionKey,
                clientKey,
                operationId,
                node,
                decidedAt,
                permitted ? Granted : Refused,
                reason,
                removedProfiles,
                null,
                null)
        {
            Requested = node == null ? requested : null;
        }

        private AuditEntry(
            DateTimeOffset at,
            string databaseId,
            string admissionKey,
            string clientKey,
            string operationId,
            string node,
            string decidedAt,
            string decision,
            string reason,
            IReadOnlyList<string> removedProfiles,
            string invitation,
            string issued)
        {
            At = at;
            DatabaseId = databaseId;
            AdmissionKey = admissionKey;
            ClientKey = clientKey;
            OperationId = operationId;
            Node = node;
            DecidedAt = decidedAt;
            Decision = decision;
            Reason = reason;
            RemovedProfiles = removedProfiles;
            Invitation = invitation;
            Issued = issued;
        }

        /// <summary>
        /// A line about an admission rather than a rule: a pairing or a renewal as the operator
        /// answered it, or a revocation.
        /// </summary>
        /// <remarks>
        /// About no node, so `node` and `decidedAt` are null: what decided is a person or a client
        /// giving its own admission up, and neither is a rule anywhere in the tree.
        /// </remarks>
        /// <param name="admissionKey">
        /// The certificate the line is about: the one that asked, or the one revoked. Null on a
        /// pairing, whose asker holds no certificate yet.
        /// </param>
        /// <param name="clientKey">
        /// The client that certificate belongs to, from its admission record; on an approved
        /// pairing the key made from the certificate it issued, and null on a pairing nobody
        /// approved, which admitted nobody.
        /// </param>
        /// <param name="operationId">
        /// The operation requested, or null for the operator's revocation, which no route asked
        /// for.
        /// </param>
        /// <param name="invitation">The invitation a pairing arrived on, or null on anything else.</param>
        /// <param name="issued">The admission key an approval admitted, or null on anything else.</param>
        internal static AuditEntry Admission(
            DateTimeOffset at,
            string databaseId,
            string admissionKey,
            string clientKey,
            string operationId,
            string decision,
            string reason,
            string invitation,
            string issued)
        {
            return new AuditEntry(
                at,
                databaseId,
                admissionKey,
                clientKey,
                operationId,
                null,
                null,
                decision,
                reason,
                null,
                invitation,
                issued);
        }

        public DateTimeOffset At { get; private set; }

        /// <summary>
        /// The database that answered, as the whole digest of its authority, of which the status
        /// route shows the first characters. Never its path.
        /// </summary>
        public string DatabaseId { get; private set; }

        /// <summary>
        /// The certificate the line is about, by admission key, so a certificate refused since
        /// stays identifiable: the certificate that asked, a certificate the operator's revocation
        /// ended, or a certificate the operator took away. Null on a pairing, and on the
        /// operator's revocation of a client of which the copy admitted no certificate, or whose
        /// store could not be read at the OK. Written as `admissionKey`.
        /// </summary>
        public string AdmissionKey { get; private set; }

        /// <summary>
        /// The client the line is about, by the client key its admission carries and a renewal
        /// keeps, which a pairing makes as a digest of the certificate it issues under a label of
        /// its own. Written as `clientKey`.
        /// </summary>
        /// <remarks>
        /// On an approved pairing, the client key of the certificate issued, which is that client's
        /// first. Null where no admission stands behind the line: a pairing refused or unanswered,
        /// which admitted nobody, a certificate the operator took away that admitted nobody before
        /// the OK, or whose store could not be read then, and a certificate refused for having no
        /// admission, for not being for client authentication or for being outside its dates. The
        /// last two are refused before the admission is read, and the admission of a certificate a
        /// decision refuses is deleted by the next write, so naming a client there would cost each
        /// such request a read of its own for a certificate that reaches nothing. Its admission key
        /// is the name the operator has for it on the Clients page.
        /// </remarks>
        public string ClientKey { get; private set; }

        /// <summary>
        /// The operation requested, by its name in the routing table, or null for the operator's
        /// revocation, which no route asked for.
        /// </summary>
        public string OperationId { get; private set; }

        /// <summary>
        /// The UUID of the group or entry the request was about, or null when it never reached a
        /// node.
        /// </summary>
        public string Node { get; private set; }

        /// <summary>
        /// The UUID of the node whose rule answered, or null when no rule did.
        /// </summary>
        /// <remarks>
        /// Not the same as <see cref="Node"/>, and the difference is the whole reason this is
        /// written down. Nearest wins, so a refusal is usually decided somewhere above the node
        /// asked about: without this, an operator reading "a rule here refuses anything it does not
        /// name" against an entry opens that entry, finds no rule on it, and concludes the audit is
        /// wrong. A removal is worse. It is decided on two nodes, the container it leaves and the
        /// node itself, and without this the line could not show which of them refused.
        /// </remarks>
        public string DecidedAt { get; private set; }

        /// <summary>
        /// The word the line is written with: `permitted` or `refused` for the rules, and
        /// `approved`, `refused`, `unanswered` or `revoked` for an admission.
        /// </summary>
        public string Decision { get; private set; }

        /// <summary>
        /// True when the rules permitted the request, so never on a line about an admission.
        /// </summary>
        public bool Permitted
        {
            get { return string.Equals(Decision, Granted, StringComparison.Ordinal); }
        }

        /// <summary>The reason, in this plugin's own words. Never anything a caller sent.</summary>
        public string Reason { get; private set; }

        /// <summary>
        /// The profiles the operator removed that would have permitted this, or null on every
        /// line but a refusal they caused, where the line then leaves the member out.
        /// </summary>
        /// <remarks>
        /// **The one place a profile name reaches this file, and only a name that grants nothing.**
        /// A client's profiles are its record's less every name the database no longer lists, so a
        /// refusal caused by a name the operator had removed used to read exactly like a refusal by
        /// a rule. When the record's whole list would have been permitted, the reason is
        /// `AccessCheck.ProfileRemoved`, and this names the removed profiles that would have done
        /// it. A profile the client still holds is never written, which is the rule the line keeps.
        /// </remarks>
        public IReadOnlyList<string> RemovedProfiles { get; private set; }

        /// <summary>
        /// The invitation a pairing arrived on, as the KPG tab and the approval dialog show it, or
        /// null on every other line, which then leaves the member out.
        /// </summary>
        public string Invitation { get; private set; }

        /// <summary>
        /// The admission key an approval admitted, on a pairing or a renewal, or null on every
        /// other line, which then leaves the member out.
        /// </summary>
        /// <remarks>
        /// Written only once the record it names is in the database, so a key here is always one
        /// that was admitted: an approval whose record never landed admitted nobody and gets no
        /// line at all. On a pairing it is the certificate the client's lines name under
        /// `admissionKey` until it renews, and the line names the client key made from it under
        /// `clientKey`, as every later line from that client does.
        /// </remarks>
        public string Issued { get; private set; }

        /// <summary>
        /// The identifier a request named for a node it never reached, or null on every other
        /// line, which then leaves the member out.
        /// </summary>
        /// <remarks>
        /// A request for an entry that is not there, or is in the recycle bin, reaches no node, so
        /// `node` is null, and without this nothing on the line would show which entry was asked
        /// for. An operator following a failed reference opens the file to find out exactly that.
        /// Only an identifier as the routes write one, 32 hexadecimal characters or `root`, so the
        /// member holds nothing a caller could spell freely; anything else is left out. Telling the
        /// operator the identifier tells the caller nothing, since the caller sent it.
        /// </remarks>
        public string Requested { get; private set; }

        /// <summary>
        /// The reason the store was stopped, as the reading gave it, on the line of the operator's
        /// seal, or null on every other line, which then leaves the member out.
        /// </summary>
        public string Stopped { get; private set; }

        /// <summary>
        /// The identifiers of the records the operator's seal wrote, the versions granting nothing
        /// and the keep records over a store started again, or null on every other line, which
        /// then leaves the member out.
        /// </summary>
        public IReadOnlyList<string> Written { get; private set; }

        /// <summary>
        /// The identifiers of the entries the operator's seal deleted as damage, or null on every
        /// other line, which then leaves the member out.
        /// </summary>
        public IReadOnlyList<string> Deleted { get; private set; }

        /// <summary>
        /// The first characters of the name of the key a store was started again under, on the line
        /// of the operator's start, or of the key kept, on the line of a store kept, or null on
        /// every other line, which then leaves the member out.
        /// </summary>
        /// <remarks>
        /// **Shortened as the log shortens it.** The whole name is all a keep record of `STORE.md`
        /// §649 needs, and this file is read by people who never held the key.
        /// </remarks>
        public string StoreKey { get; private set; }

        /// <summary>
        /// The first characters of the name of every key the operator's start or keep set aside, or
        /// null on every other line, which then leaves the member out.
        /// </summary>
        public IReadOnlyList<string> SetAside { get; private set; }

        /// <summary>
        /// The number of clients the store admitted before the operator's start, none of whom it
        /// admits after, or null on every other line, which then leaves the member out.
        /// </summary>
        public int? Clients { get; private set; }

        /// <summary>
        /// The number of identifiers the ledger of the operator's compaction names, or null on
        /// every other line, which then leaves the member out.
        /// </summary>
        public int? Named { get; private set; }

        /// <summary>
        /// The number of statements of certificates taken away that the ledger of a compaction
        /// carries, or null on every other line, which then leaves the member out.
        /// </summary>
        public int? Carried { get; private set; }

        /// <summary>
        /// The number of statements in a compaction's ledger that the compaction took out of the
        /// summary entry, since no ledger in force carried them before, or null on every other
        /// line, which then leaves the member out.
        /// </summary>
        public int? Moved { get; private set; }

        /// <summary>
        /// Whether the compaction was made first by a write of the plugin's own at the store's
        /// line, `STORE.md` §643, rather than pressed by the operator, or null on every other line,
        /// which then leaves the member out.
        /// </summary>
        public bool? Automatic { get; private set; }

        /// <summary>
        /// A line about the store as a whole rather than a request or an admission: the operator's
        /// seal of a stopped store, `STORE.md` §625, about no certificate, client, operation or node.
        /// </summary>
        internal static AuditEntry Store(
            DateTimeOffset at,
            string databaseId,
            string decision,
            string reason,
            string stopped,
            IReadOnlyList<string> written,
            IReadOnlyList<string> deleted)
        {
            return new AuditEntry(at, databaseId, null, null, null, null, null, decision, reason, null, null, null)
            {
                Stopped = stopped,
                Written = written,
                Deleted = deleted,
            };
        }

        /// <summary>
        /// The line of the operator's store started again, `STORE.md` §632: the new key's name and
        /// the name of every key set aside, each shortened, and how many clients stopped being
        /// admitted.
        /// </summary>
        internal static AuditEntry Start(DateTimeOffset at, string databaseId, string reason, string key, IReadOnlyList<string> setAside, int clients)
        {
            return new AuditEntry(at, databaseId, null, null, null, null, null, Started, reason, null, null, null)
            {
                StoreKey = CertificateDigest.Shorten(key),
                SetAside = setAside.Select(CertificateDigest.Shorten).ToList(),
                Clients = clients,
            };
        }

        /// <summary>
        /// The line of a store the operator kept among several, `STORE.md` §649: the name of the
        /// key kept and the name of every key set aside, each shortened, and how many clients the
        /// stores under those keys admitted, none of whom the store kept admits.
        /// </summary>
        internal static AuditEntry Keep(DateTimeOffset at, string databaseId, string reason, string key, IReadOnlyList<string> setAside, int clients)
        {
            return new AuditEntry(at, databaseId, null, null, null, null, null, Kept, reason, null, null, null)
            {
                StoreKey = CertificateDigest.Shorten(key),
                SetAside = setAside.Select(CertificateDigest.Shorten).ToList(),
                Clients = clients,
            };
        }

        /// <summary>
        /// The line of a compaction of the store, `STORE.md` §643: how many identifiers its ledger
        /// of replaced entries names, how many statements of certificates taken away it carries and
        /// how many of those it took out of the summary entry, and whether a write of the plugin's
        /// own made it first at the store's line or the operator pressed it.
        /// </summary>
        internal static AuditEntry Compaction(DateTimeOffset at, string databaseId, string reason, int named, int carried, int moved, bool automatic)
        {
            return new AuditEntry(at, databaseId, null, null, null, null, null, Compacted, reason, null, null, null)
            {
                Named = named,
                Carried = carried,
                Moved = moved,
                Automatic = automatic,
            };
        }

        /// <summary>
        /// The line this becomes. One object, flat, with every member always present but the notes
        /// that apply only to some lines.
        /// </summary>
        /// <remarks>
        /// Always present, including as `null`, because a reader that has to tell "absent" from
        /// "not applicable" is a reader that will guess. A missing member reads as a log written by
        /// a different version; an explicit null reads as a question that did not arise. The
        /// members after `reason` are the exceptions, for the reason the class gives: each belongs
        /// to one kind of line, whose reason or decision already tells that it is there.
        /// </remarks>
        public string Line()
        {
            // Written by `Json.NET`, which is here for the request bodies. A node's name comes
            // out of a database this plugin did not write, so what it looks like escaped is a
            // question with one answer in this repository and not two.
            using (var text = new StringWriter(CultureInfo.InvariantCulture))
            using (var json = new JsonTextWriter(text) { Formatting = Formatting.None })
            {
                json.WriteStartObject();

                json.WritePropertyName("at");
                json.WriteValue(Moments.Wire(At));

                Member(json, "database", DatabaseId);
                Member(json, "admissionKey", AdmissionKey);
                Member(json, "clientKey", ClientKey);
                Member(json, "operation", OperationId);
                Member(json, "node", Node);
                Member(json, "decidedAt", DecidedAt);

                Member(json, "decision", Decision);
                Member(json, "reason", Reason);

                if (RemovedProfiles != null)
                {
                    json.WritePropertyName("removedProfiles");
                    json.WriteStartArray();
                    foreach (var profile in RemovedProfiles)
                    {
                        json.WriteValue(profile);
                    }

                    json.WriteEndArray();
                }

                if (Invitation != null)
                {
                    Member(json, "invitation", Invitation);
                }

                if (Issued != null)
                {
                    Member(json, "issued", Issued);
                }

                if (Requested != null)
                {
                    Member(json, "requested", Requested);
                }

                if (Stopped != null)
                {
                    Member(json, "stopped", Stopped);
                }

                List(json, "written", Written);
                List(json, "deleted", Deleted);

                if (StoreKey != null)
                {
                    Member(json, "storeKey", StoreKey);
                }

                List(json, "setAside", SetAside);
                if (Clients.HasValue)
                {
                    json.WritePropertyName("clients");
                    json.WriteValue(Clients.Value);
                }

                if (Named.HasValue)
                {
                    json.WritePropertyName("named");
                    json.WriteValue(Named.Value);
                }

                if (Carried.HasValue)
                {
                    json.WritePropertyName("carried");
                    json.WriteValue(Carried.Value);
                }

                if (Moved.HasValue)
                {
                    json.WritePropertyName("moved");
                    json.WriteValue(Moved.Value);
                }

                if (Automatic.HasValue)
                {
                    json.WritePropertyName("automatic");
                    json.WriteValue(Automatic.Value);
                }

                json.WriteEndObject();
                json.Flush();

                return text.ToString();
            }
        }

        public override string ToString()
        {
            return Line();
        }

        private static void Member(JsonTextWriter json, string name, string value)
        {
            json.WritePropertyName(name);
            json.WriteValue(value);
        }

        /// <summary>A member that is a list of strings, left out where there is no list.</summary>
        private static void List(JsonTextWriter json, string name, IReadOnlyList<string> values)
        {
            if (values == null)
            {
                return;
            }

            json.WritePropertyName(name);
            json.WriteStartArray();
            foreach (var value in values)
            {
                json.WriteValue(value);
            }

            json.WriteEndArray();
        }
    }
}
