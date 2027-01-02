using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pipeline;
using KeePassGate.Transport;
using Newtonsoft.Json;

namespace KeePassGate.Pairing
{
    /// <summary>
    /// `renewCertificate`: an admitted client asking for a new certificate, which the operator
    /// approves or refuses on screen.
    /// </summary>
    /// <remarks>
    /// `PAIRING.md` §312. **Pairing's request, with the client already known.** No invitation and
    /// no proofs, because the certificate on the connection is the proof: the router has checked it
    /// chains, is current and has a record. The rest is the order that makes pairing safe, kept
    /// exactly: refused before the operator is disturbed while KeePass is part way through work of
    /// its own, a window holds the database's saves back (`DESIGN.md` §124) or the save would stop
    /// to ask something, asked again once the operator has answered, then issued, written and
    /// saved, and only then handed over. A dialog holding an entry the write touches is met at the
    /// write, with the approval held. A certificate whose record never landed is handed to nobody.
    ///
    /// **The old record is left as it is.** The client revokes it itself, with the old certificate,
    /// once the new one is stored, so an answer lost on the way costs nothing: the old certificate
    /// still works and the client asks again. A record orphaned by a lost answer stays
    /// listed, as expired in the end, until the operator takes the certificate away. **The new
    /// record is the same client**: it carries the client key of the record that asked, so the two
    /// count as one client while both stand.
    ///
    /// **Never wider than the record.** The new certificate carries what the operator left checked
    /// of the profiles the old record holds and the database still names, and nothing else, whatever
    /// the dialog answered.
    ///
    /// **A standing answer is answered without the dialog.** When the operator refused a renewal of
    /// this client forever, in this session, or until a moment that has not come, every renewal by
    /// any certificate of the client is answered `409` before anybody is disturbed, `STORE.md`
    /// §618. The stored answer is read with the record it renews, in the reading of a single hold,
    /// and a lost answer and a text out of form refuse forever.
    ///
    /// **One renewal per client at a time.** A second renewal of a client whose first is still
    /// being answered is told `503 busy` at once, by the same certificate or by another, and the
    /// first stays in flight until its answer, standing half included, has been kept. Without
    /// that, the second read the standing answer before the operator gave it, waited its turn for
    /// the screen, and raised the same dialog again the moment the first closed.
    ///
    /// **An approval held for a retry belongs to the request, not the client.** It is held under
    /// the certificate that asked and the lifetime as written, so another renewal of the client,
    /// by another certificate or for another lifetime, is put to the operator again, and every
    /// approval given is written. **Any refusal of the client lets go of every approval held for
    /// it**, a refusal once and a refusal without asking among them, `PAIRING.md` §312.
    ///
    /// **Every answer is written to the audit**, against the certificate that asked: approved, with
    /// the key issued in its place, once the new record is in the database, by the write that put
    /// it there; refused, with which of the operator's four answers it was, or by one they gave
    /// before; and unanswered. Nothing is written when nobody could be asked. `AdmissionAudit`
    /// describes what a line holds.
    /// </remarks>
    public sealed class RenewalHandler
    {
        /// <summary>The path at which the routing table declares this operation.</summary>
        public const string Path = "/gate/renew";

        private readonly IRenewalApproval _approval;
        private readonly PairingOptions _options;
        private readonly AuthorityIssuer _issuer;
        private readonly PairingClock _clock;
        private readonly SessionRefusals _session;
        private readonly HashSet<string> _inFlight = new HashSet<string>(StringComparer.Ordinal);
        private readonly AdmissionAudit _audit;
        private readonly IGateLog _log;
        private readonly ApprovalBook _held;
        private readonly GateIncidents _incidents;

        /// <summary>
        /// The handler this plugin runs, with the session's refusals it shares with the KPG tab.
        /// </summary>
        /// <remarks>
        /// Built once, as the gate starts, and the plugin holds the refusals until KeePass exits,
        /// which makes them last exactly as long as the session their answers name. The clients
        /// page reads the same ones, and lifts one on the operator's word.
        /// </remarks>
        /// <param name="session">
        /// The clients whose renewals the operator refused in this session, or null for a set of
        /// this handler's own.
        /// </param>
        /// <param name="audit">
        /// The audit that records each renewal the operator answers, or answered before, or null
        /// for none.
        /// </param>
        public RenewalHandler(
            IRenewalApproval approval, SessionRefusals session, AdmissionAudit audit, IGateLog log)
            : this(approval, new PairingOptions(), new AuthorityIssuer(), null, session, audit, log)
        {
        }

        /// <summary>The same, with the plugin's one book of approvals waiting to be written.</summary>
        /// <param name="held">
        /// The approvals held for a retry, which a lock, a close of their database and an exit
        /// clear, shared with pairing, or null for a book of this handler's own.
        /// </param>
        /// <param name="incidents">
        /// Counts an answer from the screen that this handler does not name. Null for the log
        /// alone.
        /// </param>
        public RenewalHandler(
            IRenewalApproval approval,
            SessionRefusals session,
            ApprovalBook held,
            AdmissionAudit audit,
            IGateLog log,
            GateIncidents incidents = null)
            : this(approval, new PairingOptions(), new AuthorityIssuer(), null, session, audit, log, held, incidents)
        {
        }

        /// <summary>The same, given its options, issuer and clock rather than the defaults.</summary>
        /// <param name="session">
        /// The clients whose renewals the operator refused in this session, which outlast any one
        /// request.
        /// </param>
        public RenewalHandler(
            IRenewalApproval approval,
            PairingOptions options,
            AuthorityIssuer issuer,
            Func<DateTimeOffset> clock,
            SessionRefusals session,
            AdmissionAudit audit,
            IGateLog log,
            ApprovalBook held = null,
            GateIncidents incidents = null)
        {
            _approval = approval ?? NoRenewalApproval.Instance;
            _options = options ?? new PairingOptions();
            _issuer = issuer ?? new AuthorityIssuer();
            _clock = PairingClock.For(clock);
            _session = session ?? new SessionRefusals();
            _audit = audit ?? new AdmissionAudit(NullGateAudit.Instance);
            _log = log ?? NullGateLog.Instance;
            _held = held ?? new ApprovalBook(_clock);
            _incidents = incidents ?? new GateIncidents(_log);
        }

        /// <summary>`renewCertificate`, once the router has decided this is the operation.</summary>
        public void Renew(IGateContext context)
        {
            // When the pairing budget began, near enough, which an approval is held against.
            var arrived = _clock.Read();

            var client = context.Client;
            if (!client.IsPaired || string.IsNullOrEmpty(client.AdmissionKey))
            {
                // The router refuses a caller with no admission before any handler runs.
                context.Respond(401, HttpResponse.ErrorBody("unpaired"));
                return;
            }

            var target = ServedDatabase.TargetOf(context);
            if (target == null)
            {
                context.Respond(500, HttpResponse.ErrorBody("internal error"));
                return;
            }

            // The document holds the body to one object whose one member is optional, and this
            // reads it again, for the reason pairing's request does.
            var body = JsonBody.Read(context.Body);
            var lifetimeWritten = body == null ? null : body.Text("lifetime");
            var lifetime = Lifetime.Read(lifetimeWritten);
            if (body == null || (body.Names.Contains("lifetime") && lifetime == null))
            {
                context.Respond(400, HttpResponse.ErrorBody("malformed"));
                return;
            }

            var key = client.AdmissionKey;
            // Every paired identity carries the client key its record names it by, so there is
            // nothing to fall back on.
            var clientKey = client.ClientKey;
            if (!Enter(clientKey))
            {
                _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " was refused for now: " +
                          "a renewal of the same client is already being answered");
                context.Respond(503, HttpResponse.ErrorBody("busy"));
                return;
            }

            try
            {
                Renew(context, target, key, lifetime, ApprovalBook.Renewal(key, lifetimeWritten), arrived);
            }
            finally
            {
                Leave(clientKey);
            }
        }

        /// <summary>
        /// Takes the client's one place in flight, by its client key, or answers false where
        /// another renewal of the client holds it.
        /// </summary>
        private bool Enter(string key)
        {
            lock (_inFlight)
            {
                return _inFlight.Add(key);
            }
        }

        private void Leave(string key)
        {
            lock (_inFlight)
            {
                _inFlight.Remove(key);
            }
        }

        /// <summary>The renewal itself, once it is the only one of this client in flight.</summary>
        private void Renew(
            IGateContext context,
            IGateTarget target,
            string key,
            TimeSpan? lifetime,
            string approval,
            PairingMoment arrived)
        {
            var what = "a renewal by " + CertificateDigest.Shorten(key);

            // The word first, as a connection is judged, so a store that came to hold the gate back
            // since this connection was admitted, or to hold several authorities with this
            // connection's among them, is told as such and not as a record that went. Several
            // without this connection's are a record that went, which no decision brings back.
            Admitted admitted;
            if (!Found(context, target, key, what, out admitted))
            {
                return;
            }

            var held = _held.Find(approval, target.DatabaseId);
            if (held != null)
            {
                // Approved on an earlier connection and held because KeePass was busy then: the
                // operator has answered exactly this, so nothing is put in front of them again.
                // **A standing answer given since outranks it**, as it outranks the dialog: a merge
                // can bring one in, and so can the dialog of a renewal that asked for another
                // lifetime, which is a request of its own. The refusal lets the approval go with
                // every other approval held for the client, so the next renewal after the answer is
                // lifted asks the operator rather than using it.
                if (Refusing(context, target, key, admitted))
                {
                    return;
                }

                _log.Info(what + " was approved earlier and held, so it is written now without asking again");
            }
            else
            {
                held = Approve(context, target, key, admitted, lifetime, approval, arrived);
                if (held == null)
                {
                    return;
                }
            }

            // Asked again, for the reason pairing asks again: the answer before the dialog is as
            // old as the dialog. Nothing is issued yet, so a busy KeePass costs a retry and not the
            // approval, which is held for it.
            var blocked = PairingHandler.Settled(target, _options.ApprovalSettle, Blocked, () => _held.Holds(held));
            if (!_held.Holds(held))
            {
                Gone(context, held, what);
                return;
            }

            if (blocked != null)
            {
                PairingHandler.Busy(context, held, what, blocked, _log);
                return;
            }

            // The record too, for pairing's reason that its invitation is spent only after the
            // dialog: a renewal renews a record, and that record can go while the operator decides,
            // by the client's own revocation on another connection, by the operator's, or with an
            // authority recreated or deleted, which the target answers as no record. The client
            // is then told what every connection with this certificate is told, and nothing is
            // audited, since nothing was admitted. The write asks once more, under the writer's
            // lock, for one that goes after this. **A store that came to hold the gate back
            // meanwhile, or to hold several authorities with this connection's among them**, is
            // answered its word as a connection made now is and as the write would answer it,
            // `undecided` for the second, with the approval let go.
            string word;
            Admitted still;
            if (!Read(context, target, key, out word, out still))
            {
                return;
            }

            if (word != null)
            {
                _held.Take(held);
                _log.Warn(what + " was approved and not issued, since "
                          + HeldBackTarget.ReasonFor(word));
                context.Respond(503, HttpResponse.ErrorBody(word));
                return;
            }

            var name = still == null ? null : NameIn(still.Record.Subject);
            if (still == null || name == null)
            {
                _held.Take(held);
                _log.Warn(what + " was approved after its record went, so nothing was issued");
                context.Respond(401, HttpResponse.ErrorBody("unpaired"));
                return;
            }

            Issue(context, target, key, name, still.Record.ClientKey, held);
        }

        /// <summary>
        /// The identifiers of the standing versions of the client's answer in this reading: what a
        /// refusal given on the dialog names, and nothing that arrived since.
        /// </summary>
        private static IReadOnlyCollection<string> Shown(Admitted admitted)
        {
            return admitted.Renewal.Standing;
        }

        /// <summary>
        /// Puts the renewal to the operator and holds their approval. When there is none, answers
        /// the client and returns null.
        /// </summary>
        /// <param name="admitted">
        /// The admission being renewed, with the profiles the database names in the reading that
        /// found it, which is the list the dialog shows.
        /// </param>
        private HeldApproval Approve(
            IGateContext context,
            IGateTarget target,
            string key,
            Admitted admitted,
            TimeSpan? lifetime,
            string approval,
            PairingMoment arrived)
        {
            // Before anything is put to the operator, for pairing's reason: a lock or a close of
            // this database between the question and the answer lets the answer go.
            var mark = _held.Mark();

            var record = admitted.Record;
            if (Refusing(context, target, key, admitted))
            {
                return null;
            }

            var blocked = Blocked(target);
            if (blocked != null)
            {
                _log.Warn("a renewal was refused for now: " + blocked);
                context.Respond(503, HttpResponse.ErrorBody("busy"));
                return null;
            }

            var request = Request(context, target, key, admitted, lifetime);
            if (request == null)
            {
                context.Respond(500, HttpResponse.ErrorBody("internal error"));
                return null;
            }

            RenewalApproval decision;
            try
            {
                var left = _options.DialogLeft(arrived, _clock);
                decision = _approval.Ask(request, _options.ApprovalTimeout, left)
                    ?? RenewalApproval.TimedOut();
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                _log.Error("the renewal dialog failed", error);
                context.Respond(503, HttpResponse.ErrorBody("busy"));
                return null;
            }

            switch (decision.Decision)
            {
                case PairingDecision.Approved:
                    break;

                case PairingDecision.TimedOut:
                    _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " went unanswered");
                    _audit.RenewalUnanswered(target.DatabaseId, key, record.ClientKey);
                    context.Respond(504, HttpResponse.ErrorBody("unanswered"));
                    return null;

                case PairingDecision.Unavailable:
                    // Nobody was asked, so nothing was decided and the audit has nothing to record.
                    _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " could not be put to anybody: " +
                              decision.Reason);
                    context.Respond(503, HttpResponse.ErrorBody("busy"));
                    return null;

                case PairingDecision.Unserved:
                    // No dialog came up, since the store stopped serving this certificate while the
                    // request waited for the screen. Answered as before the wait, and `busy` where
                    // it serves the certificate again by now, so that the client asks again.
                    Admitted again;
                    if (Found(context, target, key, "a renewal by " + CertificateDigest.Shorten(key), out again))
                    {
                        context.Respond(503, HttpResponse.ErrorBody("busy"));
                    }

                    return null;

                case PairingDecision.Locked:
                    // Unanswered, as a timeout is, so nothing changes; told as every connection to
                    // a locked database is told, since that is what this connection now is, and the
                    // same for a dialog its database's close took away. Written down only when it
                    // was shown, as pairing's is, and by the screen as it took the dialog away, on
                    // KeePass's thread, which does not wait: the client's turn for that line is
                    // taken here, as an approved renewal's is.
                    _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " was " + decision.Reason);
                    if (decision.Shown)
                    {
                        _audit.TakeTurn(record.ClientKey);
                    }

                    context.Respond(503, HttpResponse.ErrorBody(LockedTarget.Error));
                    return null;

                case PairingDecision.Refused:
                    // Every approval held for the client goes with any of the four answers, once
                    // among them, so that the operator's latest word about the client counts,
                    // `PAIRING.md` §312: a retry of a request approved before is put to the
                    // operator again, or answered with the answer that stands.
                    _held.Refused(target.DatabaseId, record.ClientKey);
                    Refused(context, target, key, record.ClientKey, decision.Standing, Shown(admitted));
                    _audit.TakeTurn(record.ClientKey);
                    context.Respond(403, HttpResponse.ErrorBody("refused"));
                    return null;

                default:
                    // Named for pairing's reason: only an approval renews, and an answer nothing
                    // here names is a defect rather than a yes, which changes nothing.
                    _incidents.Record(
                        "a renewal by " + CertificateDigest.Shorten(key) + " was answered " + decision.Decision +
                        ", which this handler does not name, so it was refused for now", null);
                    context.Respond(503, HttpResponse.ErrorBody("busy"));
                    return null;
            }

            // Never wider than the record: whatever the screen answered, the new certificate holds
            // only what was offered, once each.
            var offered = new HashSet<string>(request.Profiles, StringComparer.Ordinal);
            var profiles = decision.Profiles.Where(offered.Contains).Distinct(StringComparer.Ordinal).ToList();

            // Held from here until it is written, with the record it renews as the operator saw it,
            // and the list as the dialog showed it: which of the record's names it offered as
            // listed and which it showed as dropped. The write reads the store again under the
            // writer's lock and compares each of those names, `DESIGN.md` §124, so a name put on
            // or taken off the list while the operator decided makes this stale rather than part
            // of the record. A record is written from the write's read and never from this
            // thread's.
            return _held.HoldRenewal(
                approval,
                target.DatabaseId,
                profiles,
                decision.Lifetime,
                request.Profiles,
                record.Entry,
                record.ClientKey,
                arrived.After(_options.ApprovalHeld),
                mark,
                request.Profiles.Concat(request.Dropped));
        }

        /// <summary>
        /// Answers a renewal the operator has already answered, and tells whether it did.
        /// </summary>
        /// <remarks>
        /// **The database's answer is asked first, and the session's after it.** The dialog is
        /// raised only while neither refuses, so the two stand together only where a merge, or a
        /// file opened again or in another copy, brought in a stored answer under the session's,
        /// and then the stored answer is the better thing to tell the client: forever tells it that
        /// nothing short of the operator allowing renewal again, or pairing again, helps, which an
        /// answer about this session would leave it to find out after KeePass next starts. A stored
        /// until-date is told there too, and once its day begins the session's answer takes over,
        /// so its `notBefore` is not then a moment the operator is asked again.
        ///
        /// **The database's answer is the reading's that found the record**, `Admitted.Renewal`,
        /// so the record renewed and the answer refusing it are of a single store, and a reading
        /// that could not be made was answered before this is asked. Of versions made apart the
        /// strictest refuses, of two moments the later; a lost version and a text out of form
        /// refuse forever, and the log names the cause at each.
        /// </remarks>
        /// <param name="admitted">The admission being renewed, read with the answer about its client.</param>
        private bool Refusing(IGateContext context, IGateTarget target, string key, Admitted admitted)
        {
            var record = admitted.Record;
            var stored = admitted.Renewal;
            var standing = stored.Refuses(_clock.Now) ? stored.Answer : null;
            if (standing == null)
            {
                // The plugin's memory after the database: this session's answer, an answer for
                // longer that the database did not take when it was given among them.
                standing = _session.Refuses(record.ClientKey) ? RenewalRefusal.ThisSession() : null;
            }
            else if (stored.Cause == RenewalCause.Lost)
            {
                _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " is refused forever: an answer " +
                          "to its client's renewals was deleted from the database (" + string.Join(" ", stored.Lost) + ")");
            }
            else if (stored.Cause == RenewalCause.Unreadable)
            {
                _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " is refused forever: an answer " +
                          "to its client's renewals in the database does not read");
            }

            if (standing == null)
            {
                return false;
            }

            RefusedWithoutAsking(context, target.DatabaseId, key, record.ClientKey, standing);
            return true;
        }

        /// <summary>
        /// Answers a renewal with a standing answer that refuses it, `409` with the answer's word,
        /// and writes it down as refused without asking.
        /// </summary>
        private void RefusedWithoutAsking(
            IGateContext context, string databaseId, string key, string clientKey, RenewalRefusal standing)
        {
            // A refusal like any other, which lets go of every approval held for the client, so
            // that an answer lifted before the retry leaves nothing approved before it to write.
            _held.Refused(databaseId, clientKey);

            // Written down like the dialog's refusals, and paced: nobody is asked, so a client can
            // send these as fast as it likes, and every one is answered at once.
            _audit.RenewalRefusedWithoutAsking(databaseId, key, clientKey, standing);

            if (standing.IsForever)
            {
                _log.Info("a renewal by " + CertificateDigest.Shorten(key) +
                          " was refused without asking: its client's renewals are refused forever");
                context.Respond(409, HttpResponse.ErrorBody("forever"));
                return;
            }

            if (standing.IsThisSession)
            {
                _log.Info("a renewal by " + CertificateDigest.Shorten(key) +
                          " was refused without asking: its client's renewals are refused in this session");
                context.Respond(409, HttpResponse.ErrorBody("this session"));
                return;
            }

            var notBefore = Moments.Wire(standing.NotBefore.Value);
            _log.Info("a renewal by " + CertificateDigest.Shorten(key) +
                      " was refused without asking: its client's renewals are refused until " + notBefore);
            context.Respond(409, TooEarly(notBefore));
        }

        /// <summary>The body of `409 too early`, which carries the moment to ask again from.</summary>
        private static string TooEarly(string notBefore)
        {
            return "{\"error\":\"too early\",\"notBefore\":" + JsonConvert.ToString(notBefore) + "}";
        }

        /// <summary>
        /// Keeps the operator's standing answer about the client, when they gave such an answer,
        /// tells the operator where it was not kept as given, and writes to the log what came of
        /// it. The refusal stands either way.
        /// </summary>
        /// <remarks>
        /// An answer for this session is kept in memory and cannot fail to be. **The other two are
        /// written and saved as an approval's record is**: a version of the plugin's store,
        /// `STORE.md` §618, in a turn of the writer, through `MainForm.SaveDatabase`, and believed
        /// on the flag and the file, `DESIGN.md` §119, so the file holds the answer before the
        /// client is answered and nothing waits for a later save. **The version names what the
        /// reading before the dialog held**, <paramref name="shown"/>, and nothing else: an answer
        /// a merge brought in while the dialog stood stands beside it, and the stricter refuses.
        ///
        /// **If the write is refused or its save does not land**, the writer has taken the
        /// change back out, and the answer holds for this session instead, answered
        /// `409 this session` until KeePass exits; the operator is told at once, with the writer's
        /// reason, once the dialog has closed. **If the save ran and the file does not hold what
        /// KeePass wrote**, the answer stays in the open database, in force and marked, as a
        /// change of the API's stays, and the operator is told that the save was not confirmed.
        /// `PAIRING.md` §312.
        ///
        /// **The audit line names the answer the operator gave**, whether or not it was written, and
        /// the client is refused either way. The writer writes the line with an answer that lands,
        /// and it is written here for every other.
        /// </remarks>
        private void Refused(
            IGateContext context,
            IGateTarget target,
            string key,
            string clientKey,
            RenewalRefusal standing,
            IReadOnlyCollection<string> shown)
        {
            var what = "a renewal by " + CertificateDigest.Shorten(key);
            var databaseId = target.DatabaseId;
            var audited = false;
            Action audit = () =>
            {
                audited = true;
                _audit.RenewalRefused(databaseId, key, clientKey, standing);
            };

            if (standing == null)
            {
                audit();
                _log.Warn(what + " was refused once");
                return;
            }

            if (standing.IsThisSession)
            {
                _session.Refuse(clientKey);
                audit();
                _log.Warn(what + " was refused in this session, which holds until KeePass exits");
                return;
            }

            var given = standing.IsForever ? "forever" : "until " + Moments.Wire(standing.NotBefore.Value);

            // The connection's deadline ends here, as before Approve's write: the save that
            // follows is bounded by nothing, and a refusal it outlasts would land with the client
            // told nothing.
            ConnectionDeadline.Drop(context);

            Vault.VaultWrite written;
            try
            {
                written = target.AnswerRenewal(clientKey, standing, shown, audit)
                          ?? Vault.VaultWrite.Failed("nothing was reported");
            }
            catch (Exception error) when (Expected.OfCustomData(error) || Expected.OfUserInterface(error))
            {
                _log.Error("a standing answer to a renewal could not be written", error);
                written = Vault.VaultWrite.Failed(error.Message);
            }

            if (!audited)
            {
                audit();
            }

            if (written.Ok)
            {
                _log.Warn(what + " was refused " + given);
                return;
            }

            if (written.IsUnverified)
            {
                _log.Warn(what + " was refused " + given + ", and the answer is in the database without the " +
                          "file confirmed to hold it: " + written.Reason);
                _approval.Tell(RenewalAnswerNotice.NotConfirmed(written.Reason));
                return;
            }

            _session.Refuse(clientKey);
            _log.Warn(what + " was refused " + given + ", and the answer was not written, so it holds until " +
                      "KeePass exits: " + written.Reason);
            _approval.Tell(RenewalAnswerNotice.NotWritten(written.Reason));
        }

        /// <summary>
        /// Builds the request the operator is shown, from the record and the database rather than
        /// from what the client sent, or null when the record cannot tell. It carries the
        /// certificate that asked and its client, which the screen names when a lock or a close
        /// takes the dialog away, and the record's names as the reading that found it lists them.
        /// </summary>
        private RenewalRequest Request(
            IGateContext context, IGateTarget target, string key, Admitted admitted, TimeSpan? lifetime)
        {
            var record = admitted.Record;
            var name = NameIn(record.Subject);
            if (name == null)
            {
                _log.Error("a renewal was asked for under a record whose subject is not a name this " +
                           "authority issues", null);
                return null;
            }

            DateTimeOffset expires;
            try
            {
                using (var certificate = record.Certificate())
                {
                    expires = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero);
                }
            }
            catch (Exception error) when (Expected.OfCryptography(error))
            {
                _log.Error("a renewal was asked for under a record whose certificate would not read", error);
                return null;
            }

            var known = new HashSet<string>(admitted.Named, StringComparer.Ordinal);
            var held = record.Profiles ?? Array.Empty<string>();

            return new RenewalRequest(
                target.DatabaseId,
                Named(target),
                name,
                record.Admitted,
                expires,
                held.Where(known.Contains).Distinct(StringComparer.Ordinal).ToList(),
                held.Where(profile => !known.Contains(profile)).Distinct(StringComparer.Ordinal).ToList(),
                ConnectionPeer.Of(context),
                lifetime,
                key,
                record.ClientKey,
                () => Stands(target, key));
        }

        /// <summary>Issue, write, save, and only then hand anything over, as pairing does.</summary>
        /// <param name="clientKey">
        /// The client key of the record that asked, which the new record carries: a renewal is the
        /// same client under a new certificate.
        /// </param>
        private void Issue(
            IGateContext context, IGateTarget target, string key, string name, string clientKey, HeldApproval held)
        {
            var profiles = held.Profiles;
            var lifetime = held.Lifetime;
            var what = "a renewal by " + CertificateDigest.Shorten(key);

            // Outside the filter below, which names `ArgumentException` among the ways a key
            // fails to sign: a lifetime no dialog offers is a defect here, and it travels to the
            // connection thread's catch-all, which counts it, rather than reading as a failed
            // issuance.
            if (!Lifetime.IsAllowed(lifetime))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(held), "The approval carried a lifetime no dialog offers.");
            }

            CertifiedKey identity;
            X509Certificate2 certificate;
            try
            {
                identity = _issuer.IssueClient(target.AuthorityKey, name, profiles, lifetime);
                certificate = new X509Certificate2(identity.CertificateDer);
            }
            catch (Exception error) when (Expected.OfIssuance(error))
            {
                // The approval goes with it, as pairing's does.
                _held.Take(held);
                _log.Error("a renewed client certificate could not be issued", error);
                context.Respond(500, HttpResponse.ErrorBody("internal error"));
                return;
            }

            using (certificate)
            {
                var record = AdmissionRecord.For(certificate, _clock.Now, profiles, target.DatabaseId, clientKey, key);

                // Written by the write, as pairing's is, once the new record has landed and before
                // anything else hears of it. It waits for nothing there, on KeePass's own thread,
                // so the client's turn for it is taken below, on this connection.
                var databaseId = target.DatabaseId;
                var issued = record.AdmissionKey;

                // Asked under the writer's lock, once the database is known to be writable, as
                // pairing's is: the approval is still held and is used up, and the database still
                // holds what it was given against. **The record renewed is part of that**, so a
                // revocation that lands after the handler last read it, by the client's own
                // `DELETE /gate/certificate` on another connection or by the operator, is found
                // here rather than overtaken: each is made on KeePass's thread. **So is a
                // standing answer about the client** that arrived since the handler last read the
                // store, by a merge: the approval is let go, nothing is issued, and the renewal is
                // answered with that answer at once, as before any dialog, `STORE.md` §618.
                string refused = null;
                RenewalRefusal answered = null;
                var taken = false;
                Func<IWriteGround, string> condition = ground =>
                {
                    if (!_held.Take(held))
                    {
                        refused = held.Cleared ? "locked" : "expired";
                        return "the approval is no longer held";
                    }

                    taken = true;
                    var answer = ground.Renewal(clientKey);
                    if (answer != null && answer.Refuses(_clock.Now))
                    {
                        refused = "answered";
                        answered = answer;
                        return "a standing answer refuses the client's renewals";
                    }

                    string why;
                    var stale = held.Stale(ground, key, out why);
                    if (stale == HeldStaleness.Unpaired)
                    {
                        refused = "unpaired";
                        return why;
                    }

                    if (stale != HeldStaleness.None)
                    {
                        refused = "stale";
                        return why;
                    }

                    return null;
                };

                // The connection's deadline ends here, as pairing's does: the save that follows is
                // bounded by nothing, and a renewal it outlasts would orphan a record that lands
                // anyway and ask the operator a second time.
                ConnectionDeadline.Drop(context);

                AdmissionWrite written;
                try
                {
                    written = target.Admit(record, condition, () => _audit.Renewed(databaseId, key, clientKey, issued))
                              ?? AdmissionWrite.Failed("nothing was reported");
                }
                catch (Exception error) when (Expected.OfCustomData(error) || Expected.OfUserInterface(error))
                {
                    _log.Error("a renewed admission record could not be written", error);
                    written = AdmissionWrite.Failed(error.Message);
                }

                if (!written.Ok)
                {
                    Unwritten(
                        context, held, written, refused, taken, what,
                        () => RefusedWithoutAsking(context, databaseId, key, clientKey, answered));
                    return;
                }

                _log.Info("renewed " + CertificateDigest.Shorten(key) + " as " +
                          CertificateDigest.Shorten(record.AdmissionKey) + " with " +
                          CertificateDigest.Shorten(target.DatabaseId));
                _audit.TakeTurn(clientKey);

                // The renewed record's client key, which is the key copied from the record that
                // asked, and which the client stores in place of the key it held, so that once
                // this lands it is the key the client holds.
                context.Respond(200, PairingHandler.Bundle(target, identity, profiles, record.ClientKey));
            }
        }

        /// <summary>
        /// Answers a renewal whose approval is not held any more, as pairing's is answered, unless
        /// its authority was set aside, by the OK of a start of the store, a Recreate or a Delete:
        /// that renewal is told `401 unpaired`, as the write's plan tells it, since no retry under
        /// that authority can be written, `PAIRING.md` §311.
        /// </summary>
        private void Gone(IGateContext context, HeldApproval held, string what)
        {
            if (held.SetAside)
            {
                _log.Warn(what + " was approved, and the authority it was asked under was set aside before it " +
                          "could be written, so nothing was issued");
                context.Respond(401, HttpResponse.ErrorBody("unpaired"));
                return;
            }

            PairingHandler.Gone(context, held, what, _log);
        }

        /// <summary>Answers a renewal whose new record was not written.</summary>
        /// <remarks>
        /// Busy keeps the approval held, as pairing's does. A refusal by the write's condition uses
        /// the approval up, and the client is told the cause: a lock or a close, the record gone, a
        /// standing answer refusing the client, answered `409` as before any dialog, or a list that
        /// differs from the list the operator approved against, which asks them again. A store that
        /// holds the gate back where the write meets it, or holds several authorities with the
        /// authority the renewal was approved under among them, is answered its word as a
        /// connection is, `undecided` for the second, and lets the approval go. An authority
        /// retired since the operator answered, which the write finds before the condition is
        /// asked, beside a single authority or none in its plan and beside several before it plans
        /// anything, uses it up as well and is told as a record that went, which it is: no decision
        /// of the operator's lets a renewal under that authority be written. A write that failed
        /// once the approval was taken is pairing's `500 not recorded`: the operator's approval is
        /// spent, nothing is handed over that the database does not know about, and the old
        /// certificate still works.
        /// </remarks>
        /// <param name="answer">
        /// Answers the renewal with the standing answer the write's condition found refusing it.
        /// </param>
        private void Unwritten(
            IGateContext context, HeldApproval held, AdmissionWrite written, string refused, bool taken, string what, Action answer)
        {
            if (written.IsBusy)
            {
                if (_held.Holds(held))
                {
                    PairingHandler.Busy(context, held, what, written.Reason, _log);
                    return;
                }

                Gone(context, held, what);
                return;
            }

            if (written.Word != null)
            {
                // The plugin's store holds the gate back where the write met it, or several
                // authorities stand, the authority the renewal was approved under among them, as
                // for a pairing.
                _held.Take(held);
                _log.Warn(what + " was approved and not written, since " + HeldBackTarget.ReasonFor(written.Word));
                context.Respond(503, HttpResponse.ErrorBody(written.Word));
                return;
            }

            if (written.IsUnserved)
            {
                _held.Take(held);
                _log.Warn(what + " was approved under an authority that is no longer the authority served, " +
                          "so nothing was issued: " + written.Reason);
                context.Respond(401, HttpResponse.ErrorBody("unpaired"));
                return;
            }

            switch (refused)
            {
                case "locked":
                case "expired":
                    Gone(context, held, what);
                    return;

                case "unpaired":
                    _log.Warn(what + " was approved after its record went, so nothing was issued: " + written.Reason);
                    context.Respond(401, HttpResponse.ErrorBody("unpaired"));
                    return;

                case "stale":
                    _log.Warn(what + " was approved and not written, so the operator is asked again: " +
                              written.Reason);
                    context.Respond(503, HttpResponse.ErrorBody("busy"));
                    return;

                case "answered":
                    _log.Warn(what + " was approved and not issued, since " + written.Reason);
                    answer();
                    return;
            }

            // As for a pairing: a lock or a close let the approval go while the write waited for its
            // turn, which then found nothing to write to.
            if (held.Cleared)
            {
                Gone(context, held, what);
                return;
            }

            if (!taken)
            {
                // Nothing was touched and the approval was not used: the database closed under
                // the write, or the write could not be attempted. It goes all the same, and asking
                // again asks the operator again.
                _held.Take(held);
                _log.Warn(what + " was approved and not written, and nothing changed: " + written.Reason);
                context.Respond(503, HttpResponse.ErrorBody("busy"));
                return;
            }

            _log.Warn("a renewal was abandoned after the record did not land: " + written.Reason);
            context.Respond(500, HttpResponse.ErrorBody("not recorded"));
        }

        /// <summary>
        /// The name a subject was issued under, or null when it is not one this authority issues.
        /// </summary>
        /// <remarks>
        /// Read off the subject the record keeps, which the issuer wrote as `CN=` and the name and
        /// nothing else; a name it issues holds no character a distinguished name would quote.
        /// </remarks>
        internal static string NameIn(string subject)
        {
            const string Prefix = "CN=";
            if (subject == null || !subject.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return null;
            }

            var name = subject.Substring(Prefix.Length);
            return AuthorityIssuer.IsUsableSubjectName(name) ? name : null;
        }

        /// <summary>
        /// Reads the record a renewal rests on before the operator is asked, and answers and
        /// returns false where there is none to ask about.
        /// </summary>
        private bool Found(IGateContext context, IGateTarget target, string key, string what, out Admitted admitted)
        {
            string word;
            if (!Read(context, target, key, out word, out admitted))
            {
                return false;
            }

            if (word != null)
            {
                _log.Warn(what + " was not put to the operator, since "
                          + HeldBackTarget.ReasonFor(word));
                context.Respond(503, HttpResponse.ErrorBody(word));
                return false;
            }

            if (admitted == null)
            {
                // Revoked between this connection and now. The answer is the one every connection
                // with this certificate gets from here on.
                context.Respond(401, HttpResponse.ErrorBody("unpaired"));
                return false;
            }

            return true;
        }

        /// <summary>
        /// Whether the store serves the certificate and holds its record, as the dialog is to come
        /// up; a reading that could not be made is a no, and the answer is read again for it.
        /// </summary>
        private static bool Stands(IGateTarget target, string key)
        {
            try
            {
                return target.Unavailable == null && target.Admission(key) != null;
            }
            catch (Exception error) when (error is DatabaseShut || Expected.OfCustomData(error))
            {
                return false;
            }
        }

        /// <summary>
        /// The word a connection to the database is answered with under `503` now, or null where
        /// it is served, `IGateTarget.Unavailable`, and where it is served the record with the
        /// profiles the database names, read in a single hold of the database, so that all of it
        /// is of the same store. Answers `503 locked` or `503 busy` and returns false when they
        /// could not be read, which tells nothing about whether the record is there.
        /// </summary>
        private bool Read(IGateContext context, IGateTarget target, string key, out string word, out Admitted record)
        {
            string heldWord = null;
            Admitted heldRecord = null;
            Func<bool> both = () =>
            {
                heldWord = target.Unavailable;
                heldRecord = heldWord == null ? target.Admission(key) : null;
                return true;
            };

            try
            {
                var vault = target.Vault;
                if (vault == null)
                {
                    both();
                }
                else
                {
                    vault.Held(both);
                }

                word = heldWord;
                record = heldRecord;
                return true;
            }
            catch (DatabaseShut error)
            {
                _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " was refused: " + error.Message);
                context.Respond(503, HttpResponse.ErrorBody(LockedTarget.Error));
                word = null;
                record = null;
                return false;
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Warn("a renewal by " + CertificateDigest.Shorten(key) + " was refused for now: " + error.Message);
                context.Respond(503, HttpResponse.ErrorBody("busy"));
                word = null;
                record = null;
                return false;
            }
        }

        private string Named(IGateTarget target)
        {
            try
            {
                return target.DatabaseName ?? string.Empty;
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Warn("the name of a database could not be read: " + error.Message);
                return string.Empty;
            }
        }

        private string Blocked(IGateTarget target)
        {
            try
            {
                return target.AdmissionBlocked;
            }
            catch (Exception error) when (Expected.OfCustomData(error) || Expected.OfUserInterface(error))
            {
                _log.Error("whether a record could be written could not be established", error);
                return "the database could not be reached";
            }
        }
    }
}
