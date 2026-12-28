using System;
using System.Collections.Generic;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Spec;

namespace KeePassGate.Pipeline
{
    /// <summary>
    /// Writes down what happens to a database's admissions: every pairing and renewal the operator
    /// answers, every revocation, the operator's and a client's own, and every authority kept and
    /// store started, kept, sealed or compacted, which decide which admissions count.
    /// </summary>
    /// <remarks>
    /// **No rule decides any of these, and the audit is still where they belong.** It is the one
    /// record an operator reads to see what reached the database, and a client's history there
    /// began with the pairing that admitted it, which until this was a line in the plugin's log
    /// and nowhere else. Same file and form as the rules' decisions, with the operator's or the
    /// act's own word as the decision and a phrase from the fixed set below as the reason.
    ///
    /// **The identifiers each line carries.** A pairing names the invitation it arrived on, and an
    /// approved pairing names the admission key of the certificate it issued and the client key
    /// made from that certificate; its asker holds no certificate yet, so it names no certificate
    /// that asked, and a pairing nobody approved names no client either. A renewal names the
    /// certificate that asked and, approved, the certificate issued in its place. A certificate
    /// taken away, by its client or by the operator, is named by its line. The operator's
    /// revocation names the client, on a line for each certificate it ended, or on a single line
    /// naming no certificate. A line naming a client names it by the client key its record carries,
    /// which a renewal copies, so it is the same before and after, and which a pairing makes under
    /// a label as no certificate's admission key. **Never a profile**: none of these lines names
    /// what a client asked for, was approved for or kept, because which profiles a client holds is
    /// in its record, and a second copy of that is the thing worth stealing. The one place the file
    /// names profiles is a refusal of the rules that a removed profile would have permitted,
    /// `AccessCheck.Decide`, and a removed name grants nothing.
    ///
    /// **An approval is written once its record is in the database**, so `approved` always names a
    /// key that was admitted. An approval that admitted nobody, because the record did not land,
    /// the invitation was spent elsewhere or no certificate could be issued, was answered as a
    /// failure, which the plugin's log records, and gets no line. **The write itself writes the
    /// line**: `DatabaseWriter` does, on its own path for a change that landed and before anything
    /// drawn from the records is told. It writes the line of a client's revocation of itself there
    /// too, so nothing that runs after the write can lose the line about a change that is on the
    /// disk.
    ///
    /// **Paced where a client could set the pace.** A renewal's and a self-revocation's lines are
    /// counted against the same allowance as the client's decisions, kept by client key, because a
    /// renewal refused by a standing answer is answered at once and could otherwise roll the file,
    /// and an approved one must not hand the client a fresh allowance. A renewal refused by a
    /// standing answer is written on the client's own connection and waits there. An approved
    /// renewal, a renewal the operator refuses and a self-revocation can be recorded by the writer,
    /// from KeePass's own thread, which must not wait for anything, a client's turn included. So
    /// these are recorded without waiting, and the client's turn for each is taken by
    /// <see cref="TakeTurn"/> once the write returns, on its own connection. A pairing's line is
    /// not counted, approved or not, because it waits on a person, who is its pace. The operator's
    /// revocation is recorded from KeePass's own thread too.
    ///
    /// **So is the line of a dialog a lock or a close takes away**, by the screen as it takes the
    /// dialog away, and not by the handler once the answer reaches its connection. KeePass's exit
    /// closes every database inside the same press that unloads the plugin, and unloading waits
    /// for the lines queued by then and for nothing after, while the dialog's answer reaches its
    /// connection only once that press is over. A renewal's line is then recorded without
    /// waiting, as an approved renewal's is, and its turn taken on its connection.
    /// </remarks>
    public sealed class AdmissionAudit
    {
        /// <summary>The reason on the line of an approved pairing or renewal.</summary>
        public const string ApprovedReason = "the operator approved it";

        /// <summary>The reason on the line of a refused pairing.</summary>
        public const string RefusedReason = "the operator refused it";

        /// <summary>The reason on the line of a pairing or a renewal nobody answered.</summary>
        public const string UnansweredReason = "nobody answered";

        /// <summary>A renewal the operator refused once, which asks again next time.</summary>
        public const string RefusedOnceReason = "the operator refused it once";

        /// <summary>A renewal the operator refused until KeePass exits.</summary>
        public const string RefusedThisSessionReason = "the operator refused it in this session";

        /// <summary>A renewal the operator refused until a date of their choosing.</summary>
        public const string RefusedUntilReason = "the operator refused it until a later date";

        /// <summary>A renewal the operator refused for every later request too.</summary>
        public const string RefusedForeverReason = "the operator refused it forever";

        /// <summary>A renewal refused without the dialog, until KeePass exits.</summary>
        public const string StandingThisSessionReason = "refused in this session, without asking";

        /// <summary>A renewal refused without the dialog, because of a date the operator set.</summary>
        public const string StandingUntilReason = "refused until a later date, without asking";

        /// <summary>A renewal refused without the dialog, because the operator refused every one.</summary>
        public const string StandingForeverReason = "refused forever, without asking";

        /// <summary>A client giving up its own admission.</summary>
        public const string RevokedItselfReason = "the client revoked its own certificate";

        /// <summary>
        /// The same where nothing confirms that the file holds it. The next open may admit the
        /// certificate again.
        /// </summary>
        public const string RevokedItselfUnverifiedReason =
            "the client revoked its own certificate, and the file was not verified to hold it";

        /// <summary>The operator taking a client's admission away on the Clients page.</summary>
        public const string RevokedByOperatorReason = "the operator revoked it";

        /// <summary>The reason of the line of the operator's seal of a stopped store, `STORE.md` §625.</summary>
        public const string SealedReason = "store sealed again";

        /// <summary>The reason of the line of the operator's store started again, `STORE.md` §632.</summary>
        public const string StartedReason = "store started again";

        /// <summary>The reason of the line of the operator's compaction of the store, `STORE.md` §643.</summary>
        public const string CompactedReason = "store compacted";

        /// <summary>The reason of the line of a store the operator kept among several, `STORE.md` §649.</summary>
        public const string KeptReason = "store kept";

        /// <summary>The reason of the line of an authority the operator kept among several, `STORE.md` §614.</summary>
        public const string AuthorityKeptReason = "authority kept";

        private readonly IGateAudit _audit;
        private readonly Func<DateTimeOffset> _clock;
        private readonly DecisionPace _pace;

        /// <summary>Writing to this audit, paced on an allowance of its own.</summary>
        public AdmissionAudit(IGateAudit audit)
            : this(audit, null, null)
        {
        }

        /// <summary>Writing to this audit by the caller's clock, on the caller's allowance.</summary>
        /// <param name="pace">
        /// The allowance the clients' decision lines are counted against, which these share: a
        /// client gets one allowance for everything it can make the audit write, not one per kind.
        /// </param>
        internal AdmissionAudit(IGateAudit audit, Func<DateTimeOffset> clock, DecisionPace pace)
        {
            _audit = audit ?? NullGateAudit.Instance;
            _clock = clock ?? (() => DateTimeOffset.UtcNow);
            _pace = pace ?? new DecisionPace();
        }

        /// <summary>A pairing the operator approved, once the record it issued is in the database.</summary>
        /// <param name="issued">The admission key of the certificate the pairing issued.</param>
        /// <param name="clientKey">The client key the record names the new client by.</param>
        public void Paired(string databaseId, string invitationId, string issued, string clientKey)
        {
            Pairing(databaseId, invitationId, AuditEntry.Approved, ApprovedReason, issued, clientKey);
        }

        /// <summary>A pairing the operator refused, which spent its invitation.</summary>
        public void PairingRefused(string databaseId, string invitationId)
        {
            Pairing(databaseId, invitationId, AuditEntry.Refused, RefusedReason, null, null);
        }

        /// <summary>A pairing nobody answered, which left its invitation as it was.</summary>
        public void PairingUnanswered(string databaseId, string invitationId)
        {
            Pairing(databaseId, invitationId, AuditEntry.Unanswered, UnansweredReason, null, null);
        }

        /// <summary>A renewal the operator approved, once the new record is in the database.</summary>
        /// <remarks>
        /// Recorded by the writer from KeePass's own thread, so it does not wait: the renewal
        /// takes the client's turn for it with <see cref="TakeTurn"/> once the write returns.
        /// </remarks>
        /// <param name="client">The certificate that asked, by admission key.</param>
        /// <param name="clientKey">
        /// The client key on that certificate's record, which the new record copies, so the line
        /// names the one client the renewal leaves unchanged.
        /// </param>
        /// <param name="issued">The certificate issued in its place, by admission key.</param>
        public void Renewed(string databaseId, string client, string clientKey, string issued)
        {
            Write(
                databaseId,
                client,
                clientKey,
                GateOperations.RenewCertificate,
                AuditEntry.Approved,
                ApprovedReason,
                issued);
        }

        /// <summary>
        /// A renewal the operator refused in the dialog, with which of the four answers they gave.
        /// </summary>
        /// <remarks>
        /// Recorded without waiting, since the writer records an answer it saved from KeePass's own
        /// thread. The renewal takes the client's turn for it with <see cref="TakeTurn"/> once the
        /// refusal is done.
        /// </remarks>
        /// <param name="standing">
        /// The operator's answer for later renewals too, or null when they refused this one alone.
        /// </param>
        public void RenewalRefused(string databaseId, string client, string clientKey, RenewalRefusal standing)
        {
            var reason = standing == null ? RefusedOnceReason
                : standing.IsThisSession ? RefusedThisSessionReason
                : standing.IsForever ? RefusedForeverReason
                : RefusedUntilReason;

            Write(databaseId, client, clientKey, GateOperations.RenewCertificate, AuditEntry.Refused, reason, null);
        }

        /// <summary>A renewal refused without the dialog, by an answer the operator gave before.</summary>
        /// <exception cref="ArgumentNullException">
        /// For no standing answer, which refuses nothing and has no reason to write down.
        /// </exception>
        public void RenewalRefusedWithoutAsking(
            string databaseId, string client, string clientKey, RenewalRefusal standing)
        {
            if (standing == null)
            {
                throw new ArgumentNullException(nameof(standing));
            }

            var reason = standing.IsThisSession ? StandingThisSessionReason
                : standing.IsForever ? StandingForeverReason
                : StandingUntilReason;

            Renewal(databaseId, client, clientKey, AuditEntry.Refused, reason);
        }

        /// <summary>A renewal nobody answered.</summary>
        public void RenewalUnanswered(string databaseId, string client, string clientKey)
        {
            Renewal(databaseId, client, clientKey, AuditEntry.Unanswered, UnansweredReason);
        }

        /// <summary>
        /// A renewal whose dialog a lock or a close of its database took away unanswered, as it is
        /// taken away.
        /// </summary>
        /// <remarks>
        /// The same line as <see cref="RenewalUnanswered"/>, recorded by the screen from KeePass's
        /// own thread, so it does not wait: the renewal takes the client's turn for it with
        /// <see cref="TakeTurn"/> once the answer reaches its connection.
        /// </remarks>
        public void RenewalWithdrawn(string databaseId, string client, string clientKey)
        {
            Write(
                databaseId,
                client,
                clientKey,
                GateOperations.RenewCertificate,
                AuditEntry.Unanswered,
                UnansweredReason,
                null);
        }

        /// <summary>
        /// A client's revocation of its own certificate, once the revocation is in the database.
        /// </summary>
        /// <remarks>
        /// Recorded by the writer from KeePass's own thread, so it does not wait: the revocation
        /// takes the client's turn for it with <see cref="TakeTurn"/> once the write returns.
        /// </remarks>
        /// <param name="verified">Whether the file was verified to hold the revocation.</param>
        public void RevokedItself(string databaseId, string client, string clientKey, bool verified)
        {
            Write(
                databaseId,
                client,
                clientKey,
                GateOperations.RevokeCertificate,
                AuditEntry.Revoked,
                verified ? RevokedItselfReason : RevokedItselfUnverifiedReason,
                null);
        }

        /// <summary>
        /// Returns when a client's turn has come for a line written about it without waiting,
        /// which is <see cref="Renewed"/>, <see cref="RenewalRefused"/>,
        /// <see cref="RevokedItself"/> and <see cref="RenewalWithdrawn"/>.
        /// </summary>
        /// <remarks>
        /// Called on the client's own connection once the write or the dialog has returned, where
        /// a wait holds nobody else up. It is the turn those lines took when the operation wrote
        /// them itself, taken at the same point, before the answer, and counted against the same
        /// allowance.
        /// </remarks>
        /// <param name="clientKey">The client the line was about, by its client key.</param>
        public void TakeTurn(string clientKey)
        {
            Pace(clientKey);
        }

        /// <summary>
        /// The operator's seal of a stopped store, once the settings dialog's OK has written it,
        /// `STORE.md` §625: why the store was stopped, the versions granting nothing it wrote and
        /// the damaged entries it deleted, each by its whole identifier. Never paced, as the
        /// operator's revocation is not.
        /// </summary>
        public void StoreSealed(string databaseId, string stopped, IReadOnlyList<string> written, IReadOnlyList<string> deleted)
        {
            _audit.Record(AuditEntry.Store(_clock(), databaseId, AuditEntry.Sealed, SealedReason, stopped, written, deleted));
        }

        /// <summary>
        /// The operator's store started again, once the settings dialog's OK has written it,
        /// `STORE.md` §632: the new key's name, the name of every key set aside, and how many
        /// clients stopped being admitted. Never paced, as the operator's revocation is not.
        /// </summary>
        public void StoreStarted(string databaseId, string key, IReadOnlyList<string> setAside, int clients)
        {
            _audit.Record(AuditEntry.Start(_clock(), databaseId, StartedReason, key, setAside, clients));
        }

        /// <summary>
        /// A store the operator kept among several, once its write stands, `STORE.md` §649: the
        /// name of the key kept, the name of every key set aside, and how many clients stopped
        /// being admitted. Never paced, as the operator's revocation is not.
        /// </summary>
        /// <param name="databaseId">The authority the store kept serves, or null where it serves none.</param>
        public void StoreKept(string databaseId, string key, IReadOnlyList<string> setAside, int clients)
        {
            _audit.Record(AuditEntry.Keep(_clock(), databaseId, KeptReason, key, setAside, clients));
        }

        /// <summary>
        /// An authority the operator kept among several, once its write stands, `STORE.md` §614,
        /// about the authority kept. Never paced, as the operator's revocation is not.
        /// </summary>
        public void AuthorityKept(string databaseId)
        {
            _audit.Record(AuditEntry.Store(_clock(), databaseId, AuditEntry.AuthorityKept, AuthorityKeptReason, null, null, null));
        }

        /// <summary>
        /// A compaction of the store, `STORE.md` §643: the operator's, once the settings dialog's
        /// OK has written it, or a compaction a write of the plugin's own made first at the line,
        /// once that write stands. The line records how many identifiers the compaction's ledger of
        /// replaced entries names, how many statements of certificates taken away it carries, how
        /// many of those it took out of the summary entry, and which of the two compactions it was.
        /// Never paced, as the operator's revocation is not: a client's write makes a compaction at
        /// most once in as many writes as the line names.
        /// </summary>
        public void StoreCompacted(string databaseId, int named, int carried, int moved, bool automatic)
        {
            _audit.Record(AuditEntry.Compaction(_clock(), databaseId, CompactedReason, named, carried, moved, automatic));
        }

        /// <summary>
        /// The operator's revocation of a client or a certificate taken away by the operator, as
        /// the settings dialog's OK puts it into the database.
        /// </summary>
        /// <remarks>
        /// Never paced: it is recorded from KeePass's own thread, and an operator cannot revoke
        /// faster than they can press a button and accept a dialog.
        /// </remarks>
        /// <param name="client">
        /// The admission key of the certificate the line is about: a certificate of the revoked
        /// client that the copy admitted, read from the store before OK applied the revocation, or
        /// the certificate taken away, which ended nothing where it admitted nobody before OK.
        /// Null for a revocation where the copy admitted none of the client's certificates or the
        /// store could not be read then.
        /// </param>
        /// <param name="clientKey">
        /// The client key the revocation names, or the client key of the admission that admitted
        /// the certificate taken away before OK; null for a certificate taken away that admitted
        /// nobody then, or where the store could not be read then.
        /// </param>
        public void RevokedByOperator(string databaseId, string client, string clientKey)
        {
            _audit.Record(AuditEntry.Admission(
                _clock(),
                databaseId,
                client,
                clientKey,
                null,
                AuditEntry.Revoked,
                RevokedByOperatorReason,
                null,
                null));
        }

        /// <summary>A pairing as the operator answered it, or left it to close itself.</summary>
        /// <remarks>
        /// An approved pairing's client key is the key its record names the new client by, made
        /// from the certificate it issued, which is the client's first; the certificate itself is
        /// `issued`. A pairing refused or unanswered admitted nobody, and names no client.
        /// </remarks>
        private void Pairing(
            string databaseId, string invitationId, string decision, string reason, string issued, string clientKey)
        {
            // Not paced, even where it names the client it admitted: the dialog it answers is the
            // pace, one at a time and none faster than somebody can answer or a timeout runs.
            _audit.Record(AuditEntry.Admission(
                _clock(),
                databaseId,
                null,
                clientKey,
                GateOperations.PairRequest,
                decision,
                reason,
                invitationId,
                issued));
        }

        private void Renewal(string databaseId, string client, string clientKey, string decision, string reason)
        {
            // Stamped as it is answered, and not once the wait below is over, for the reason
            // `AccessCheck` stamps a decision before its wait.
            var at = _clock();

            // By the client, which the renewal leaves as it was, so the certificate it ends with
            // spends the allowance the one that asked had spent.
            Pace(clientKey);

            Write(at, databaseId, client, clientKey, GateOperations.RenewCertificate, decision, reason, null);
        }

        /// <summary>
        /// Waits for this client's turn, unless the audit keeps nothing, which the pace has nothing
        /// to protect in.
        /// </summary>
        private void Pace(string clientKey)
        {
            if (_audit.Keeps)
            {
                _pace.Take(clientKey);
            }
        }

        /// <summary>A line about a client's own admission, written without waiting for its turn.</summary>
        private void Write(
            string databaseId,
            string client,
            string clientKey,
            string operation,
            string decision,
            string reason,
            string issued)
        {
            Write(_clock(), databaseId, client, clientKey, operation, decision, reason, issued);
        }

        /// <summary>The same, stamped with a moment taken earlier.</summary>
        private void Write(
            DateTimeOffset at,
            string databaseId,
            string client,
            string clientKey,
            string operation,
            string decision,
            string reason,
            string issued)
        {
            _audit.Record(AuditEntry.Admission(
                at, databaseId, client, clientKey, operation, decision, reason, null, issued));
        }
    }
}
