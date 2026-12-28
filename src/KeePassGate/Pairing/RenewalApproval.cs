using System;
using System.Collections.Generic;
using KeePassGate.Authority;

namespace KeePassGate.Pairing
{
    /// <summary>
    /// The question the operator is asked when an admitted client asks for a new certificate.
    /// </summary>
    /// <remarks>
    /// Everything here was read from the database or from the connection rather than from what the
    /// client sent, except the lifetime: who it is comes from its record, which profiles from the
    /// record less every name the database no longer holds, and where it connected from from the
    /// socket. A renewal is asked with the certificate it renews, so there is nothing for it to
    /// claim about itself.
    /// </remarks>
    public sealed class RenewalRequest
    {
        private static readonly string[] Nothing = Array.Empty<string>();

        /// <summary>The question the operator is asked, and who asked it.</summary>
        /// <param name="client">
        /// The certificate that asked, by admission key, which the audit names a line about this
        /// request by, or null where nothing writes a line down.
        /// </param>
        /// <param name="clientKey">
        /// The client key on that certificate's record, or null as well.
        /// </param>
        /// <param name="stands">
        /// Whether the store serves the certificate that asked and holds its record, asked on
        /// KeePass's thread as the dialog is to come up, or null for always.
        /// </param>
        public RenewalRequest(
            string databaseId,
            string databaseName,
            string name,
            DateTimeOffset admitted,
            DateTimeOffset expires,
            IReadOnlyList<string> profiles,
            IReadOnlyList<string> dropped,
            string peer,
            TimeSpan? lifetime,
            string client = null,
            string clientKey = null,
            Func<bool> stands = null)
        {
            Stands = stands ?? (() => true);
            DatabaseId = databaseId ?? string.Empty;
            DatabaseName = databaseName ?? string.Empty;
            Name = name ?? string.Empty;
            Admitted = admitted;
            Expires = expires;
            Profiles = profiles ?? Nothing;
            Dropped = dropped ?? Nothing;
            Peer = peer ?? string.Empty;
            Lifetime = lifetime;
            Client = client;
            ClientKey = clientKey;
        }

        /// <summary>The database, by its authority's digest.</summary>
        public string DatabaseId { get; private set; }

        /// <summary>
        /// The name KeePass calls the database by, or empty when it has nothing to be called.
        /// </summary>
        public string DatabaseName { get; private set; }

        /// <summary>The name the client was issued under when it paired.</summary>
        public string Name { get; private set; }

        /// <summary>When the record it renews was written.</summary>
        public DateTimeOffset Admitted { get; private set; }

        /// <summary>When the certificate it holds now stops working.</summary>
        public DateTimeOffset Expires { get; private set; }

        /// <summary>
        /// The profiles the new certificate would carry: the ones its record holds that the
        /// database still names. The operator may take any of them away and can add none.
        /// </summary>
        public IReadOnlyList<string> Profiles { get; private set; }

        /// <summary>
        /// The ones its record holds that the database no longer names, which are not carried over.
        /// </summary>
        public IReadOnlyList<string> Dropped { get; private set; }

        /// <summary>The address the request came from.</summary>
        public string Peer { get; private set; }

        /// <summary>
        /// The lifetime the client requested for the new certificate, or null for nothing.
        /// </summary>
        public TimeSpan? Lifetime { get; private set; }

        /// <summary>The certificate that asked, by admission key, or null.</summary>
        public string Client { get; private set; }

        /// <summary>The client key on the record of the certificate that asked, or null.</summary>
        public string ClientKey { get; private set; }

        /// <summary>
        /// Whether the renewal can still be put to the operator: the store serves the certificate
        /// that asked and holds its record.
        /// </summary>
        public Func<bool> Stands { get; private set; }
    }

    /// <summary>The operator's decision about a renewal.</summary>
    public sealed class RenewalApproval
    {
        private static readonly string[] Nothing = Array.Empty<string>();

        private RenewalApproval(
            PairingDecision decision,
            IReadOnlyList<string> profiles,
            TimeSpan? lifetime,
            RenewalRefusal standing,
            string reason,
            bool shown = true)
        {
            Decision = decision;
            Profiles = profiles ?? Nothing;
            Lifetime = lifetime ?? Authority.Lifetime.Unasked;
            Standing = standing;
            Reason = reason ?? string.Empty;
            Shown = shown;
        }

        public PairingDecision Decision { get; private set; }

        /// <summary>The profiles the new certificate carries, when it was approved.</summary>
        public IReadOnlyList<string> Profiles { get; private set; }

        /// <summary>The lifetime of the new certificate, when it was approved.</summary>
        public TimeSpan Lifetime { get; private set; }

        /// <summary>
        /// The answer to every later renewal by the same client, when the operator refused
        /// it and meant more than once; null otherwise.
        /// </summary>
        public RenewalRefusal Standing { get; private set; }

        public string Reason { get; private set; }

        /// <summary>
        /// Whether the question reached the operator's screen, as a pairing's answer holds it.
        /// </summary>
        public bool Shown { get; private set; }

        /// <summary>The operator's yes, and the profiles the new certificate is to carry.</summary>
        /// <param name="lifetime">The lifetime of the new certificate, or null for a year.</param>
        public static RenewalApproval Approved(IReadOnlyList<string> profiles, TimeSpan? lifetime = null)
        {
            return new RenewalApproval(PairingDecision.Approved, profiles, lifetime, null, "approved");
        }

        /// <summary>The operator's no to this renewal.</summary>
        /// <param name="standing">
        /// The answer to every later renewal by this client, or null for once only.
        /// </param>
        public static RenewalApproval Refused(RenewalRefusal standing = null)
        {
            return new RenewalApproval(PairingDecision.Refused, null, null, standing, RefusedReason(standing));
        }

        /// <summary>The log's text for a refusal, in the words of the menu it was chosen from.</summary>
        private static string RefusedReason(RenewalRefusal standing)
        {
            if (standing == null)
            {
                return "refused once";
            }

            if (standing.IsThisSession)
            {
                return "refused in this session";
            }

            return standing.IsForever ? "refused forever" : "refused until a date";
        }

        public static RenewalApproval TimedOut()
        {
            return new RenewalApproval(PairingDecision.TimedOut, null, null, null, "nobody answered");
        }

        public static RenewalApproval Unavailable(string reason)
        {
            return new RenewalApproval(PairingDecision.Unavailable, null, null, null, reason, false);
        }

        /// <summary>A dialog the lock closed as unanswered.</summary>
        public static RenewalApproval Locked()
        {
            return new RenewalApproval(PairingDecision.Locked, null, null, null, PairingApproval.LockedReason);
        }

        /// <summary>A dialog its database's close closed as unanswered, as a pairing's is.</summary>
        public static RenewalApproval Closed()
        {
            return new RenewalApproval(PairingDecision.Locked, null, null, null, PairingApproval.ClosedReason);
        }

        /// <summary>No dialog, since the renewal no longer stood as it was to come up.</summary>
        public static RenewalApproval Unserved()
        {
            return new RenewalApproval(PairingDecision.Unserved, null, null, null, "never shown", false);
        }
    }

    /// <summary>Puts a renewal to the operator and waits for the answer.</summary>
    public interface IRenewalApproval
    {
        /// <summary>Puts the renewal to the operator and answers with what they decided.</summary>
        /// <param name="request">The renewal the operator is asked about.</param>
        /// <param name="timeout">
        /// The time the operator is given to answer a dialog shown at once.
        /// </param>
        /// <param name="left">
        /// The longest time from now a dialog may stand, as for a pairing:
        /// <see cref="PairingOptions.DialogLeft"/>.
        /// </param>
        RenewalApproval Ask(RenewalRequest request, TimeSpan timeout, TimeSpan left);

        /// <summary>
        /// Reports to the operator that a standing answer given on the dialog was not kept as
        /// given, once the dialog has closed, without waiting for the operator to read it.
        /// </summary>
        /// <remarks>
        /// Asked from a connection thread, after the answer's write, and shown when KeePass is
        /// not part way through work of its own: `RenewalAnswerNotice` has the words.
        /// </remarks>
        void Tell(string news);
    }

    /// <summary>
    /// The answer of a plugin with no screen: nothing is renewed and nothing is stored.
    /// </summary>
    public sealed class NoRenewalApproval : IRenewalApproval
    {
        public static readonly NoRenewalApproval Instance = new NoRenewalApproval();

        public RenewalApproval Ask(RenewalRequest request, TimeSpan timeout, TimeSpan left)
        {
            return RenewalApproval.Unavailable("there is no screen to ask");
        }

        /// <summary>Nobody was asked, so no answer was given and nothing is told.</summary>
        public void Tell(string news)
        {
        }
    }
}
