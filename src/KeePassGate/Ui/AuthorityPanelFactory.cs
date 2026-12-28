using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Store;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Builds the KPG tab for whichever database the dialog is about.
    /// </summary>
    /// <remarks>
    /// The dialog arrives rather than the database, because which database a settings dialog is
    /// editing is a KeePass question and `IGateDatabaseSource` is the only thing here that answers
    /// it. A dialog with no database behind it still gets a tab, which shows that no database is
    /// open.
    /// </remarks>
    public sealed class AuthorityPanelFactory : IGatePanelFactory
    {
        private readonly IGateDatabaseSource _databases;
        private readonly IOperatorPrompt _prompt;
        private readonly IGateLog _log;
        private readonly IInvitations _invitations;

        private readonly IAdmissionNotice _admissions;
        private readonly GateIncidents _incidents;
        private readonly AdmissionAudit _audit;
        private readonly SessionRefusals _session;
        private readonly ApprovalBook _approvals;

        /// <summary>
        /// Builds the KPG tab's panels, telling every panel what to listen to for a record landing,
        /// counting what escapes the dialog's close where the plugin's window shows it, writing
        /// down each revocation the dialog's OK lands, and letting go of the approvals held for a
        /// retry under an authority that OK sets aside.
        /// </summary>
        /// <remarks>
        /// One notice for the whole plugin, handed to each panel as it is built. A panel drops it
        /// when it is disposed, so the dialog being opened and closed all afternoon leaves nothing
        /// behind.
        ///
        /// The incidents are the plugin's own rather than a tally of this factory's, because the
        /// handler that applies what the tab held is one of the KeePass window event handlers that
        /// catch everything, and every one of those reports to the count the Tools window reads. A
        /// factory given none counts on one of its own, which is what a test builds.
        ///
        /// The audit is the gate's own, so that the operator's revocations sit in the file beside
        /// the client's requests they put an end to. **Required here**, because a factory given
        /// none wrote nothing down and gave no sign of it, so whether the operator's revocations
        /// reached the file was decided by one argument in the plugin's wiring that no test read.
        ///
        /// **The renewals refused in this session are the plugin's own too**, the set the renewal
        /// handler answers from, and required for the same reason: a tab given a set of its own
        /// would show none of the gate's answers, lift none of them, and give no sign of it.
        ///
        /// **The approvals held for a retry are the plugin's own as well**, the book the pairing
        /// and renewal handlers hold approvals in, which the dialog's OK lets go of under an
        /// authority it sets aside, and required for the same reason: a factory given a book of
        /// its own lets go of nothing the gate holds.
        /// </remarks>
        public AuthorityPanelFactory(
            IGateDatabaseSource databases,
            IOperatorPrompt prompt,
            IGateLog log,
            IInvitations invitations,
            IAdmissionNotice admissions,
            GateIncidents incidents,
            AdmissionAudit audit,
            SessionRefusals session,
            ApprovalBook approvals)
        {
            // Refused rather than tolerated, because the alternative is a tab that reads "no
            // database open on this dialog" whether that is true or whether this was wired up
            // wrongly, and those want different answers from whoever is looking at it.
            if (databases == null)
            {
                throw new ArgumentNullException(nameof(databases));
            }

            if (audit == null)
            {
                throw new ArgumentNullException(nameof(audit));
            }

            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            if (approvals == null)
            {
                throw new ArgumentNullException(nameof(approvals));
            }

            _approvals = approvals;
            _databases = databases;
            _prompt = prompt;
            _log = log;
            _invitations = invitations;
            _admissions = admissions;
            _incidents = incidents ?? new GateIncidents(Log());
            _audit = audit;
            _session = session;
        }

        /// <summary>
        /// The path the gate's audit is writing to, handed to every panel for its authority
        /// chooser, or null where there is no audit.
        /// </summary>
        public Func<string> AuditPath { get; set; }

        /// <summary>
        /// Whether a save of the plugin's own is running, handed to every panel, or null where
        /// there is no writer.
        /// </summary>
        public Func<bool> Saving { get; set; }

        /// <summary>Whether the gate is listening, handed to every panel, or null where there is none.</summary>
        public Func<bool> Listening { get; set; }

        public Control CreatePanel(Form dialog)
        {
            var found = _databases.ForDialog(dialog);

            // Held back until the dialog is accepted. Everything the pages do goes through this, so
            // none of them has to know, and the dialog's own OK and Cancel come to do what they
            // promise, on a tab that used to write the moment a button was pressed.
            var database = found == null ? null : new PendingDatabase(found, _log);

            // And so are the invitations made on it, which are the plugin's memory rather than the
            // database's: good the moment they are made, and taken back unless the dialog's answer
            // is OK.
            var invitations = _invitations == null ? null : new PendingInvitations(_invitations);

            // And so are the renewals the clients page lets through again, which are the
            // plugin's memory rather than the database's and wait beside the buffer for the same
            // OK.
            var session = new PendingSessionRefusals(_session);

            var panel = new AuthorityPanel(
                database,
                _prompt,
                _log,
                invitations,
                database == null ? null : new DatabaseProfiles(database, _log),
                _admissions,
                session)
            {
                AuditPath = AuditPath,
                Saving = Saving,
                Listening = Listening
            };

            Commit(dialog, found, database, invitations, session);
            return panel;
        }

        /// <summary>
        /// Arranges for the dialog's result to decide what happens to what is waiting.
        /// </summary>
        /// <remarks>
        /// **On `FormClosed` and not on `FormClosing`**, because closing can be refused: another
        /// handler canceling it would leave the changes already written and the dialog still open,
        /// which is the one state neither answer covers.
        ///
        /// **After the page has gone, and that is fine.** KeePass's own dialog subscribes a
        /// `FormClosed` handler in its constructor, and that handler takes the dialog off
        /// `GlobalWindowManager`, which is what detaches the page and disposes the panel, before
        /// this runs: read off 2.61.1, and `KeePassContractTests` keeps checking it. Nothing here
        /// needs the panel: what is applied or discarded is the buffer the panel wrote into, which
        /// outlives it. Subscribed while the panel is built only because that is when the buffer
        /// exists, and before the injector's own handler, which finds nothing left to take away.
        ///
        /// **The invitations made on the dialog go first when it is not accepted**, before the
        /// buffer is discarded, because a code still out is the one thing here a stranger can act
        /// on. Every answer that is not OK withdraws them: Cancel, the close box and Escape alike.
        ///
        /// **The log records what landed**, because nothing else is left to report it: the dialog
        /// that could have is closing. Each revocation and each certificate taken away that landed
        /// is also written to the audit, at the moment it takes effect. There is a line for each
        /// certificate of the client a revocation ended, and a line for each certificate taken away
        /// that no such line names. The certificates are read from the live store just before OK
        /// applies the buffer, since the write deletes the admissions it refuses, and only when
        /// either kind of act is waiting.
        ///
        /// **The answers lifted for this session are lifted whatever the buffer does.** They
        /// are the plugin's memory and not the database's, so nothing about the file decides them:
        /// a database that went away under the dialog, or a buffer with nothing else in it, still
        /// leaves the operator having allowed that renewal and pressed OK.
        /// </remarks>
        private void Commit(
            Form dialog,
            IGateDatabase live,
            PendingDatabase database,
            PendingInvitations invitations,
            PendingSessionRefusals session)
        {
            if (dialog == null || database == null)
            {
                return;
            }

            FormClosedEventHandler closed = null;
            closed = (sender, e) =>
            {
                dialog.FormClosed -= closed;

                try
                {
                    if (dialog.DialogResult == DialogResult.OK)
                    {
                        // The database's buffer first, revocations and certificates taken away
                        // among it, even where naming them for the audit failed. The names only go
                        // into the audit's lines, and the clients page already shows what these
                        // acts end as gone, so that failure must not keep them from landing. The
                        // steps that follow can only fail closed: a lifted answer left standing
                        // refuses, and an invitation made on the dialog is outstanding from the
                        // moment it was made, so accepting the dialog only stops it from being
                        // taken back.
                        BeforeOk before = null;
                        IReadOnlyCollection<string> standing = null;
                        try
                        {
                            standing = Standing(live, database);
                            before = Before(live, database);
                        }
                        finally
                        {
                            try
                            {
                                // The lines as soon as the store holds what they are about, so that
                                // a defect after them cannot lose the line of a revocation or a
                                // certificate taken away that stands.
                                if (database.Apply(() => Ended(live, database, before)))
                                {
                                    Log().Info("the changes held on the " + GateName.Product + " tab were put into "
                                        + "the database, which KeePass now shows as having unsaved changes");
                                }
                            }
                            finally
                            {
                                // The steps after the buffer, whether or not its lines could be
                                // written. They log the lifts of standing answers the store's write
                                // landed, let go of the approvals held under an authority the write
                                // set aside, lift the answers for this session and log each, and
                                // keep the invitations. An exception thrown above reaches the
                                // catch-all below once these have run; where a step here throws as
                                // well, its exception is the incident recorded.
                                Lifted(database);
                                SetAside(database, standing);
                                foreach (var key in session.Apply().Except(Landed(database, AdmissionActs.RevokeName, StoreKinds.Revoked, StoreKinds.ClientMember)))
                                {
                                    Log().Info("renewals of the client " + CertificateDigest.Shorten(key)
                                        + " are asked about again: the operator lifted the answer for this session");
                                }

                                if (invitations != null)
                                {
                                    invitations.Apply();
                                }
                            }
                        }

                        return;
                    }

                    if (invitations != null && invitations.Discard() > 0)
                    {
                        Log().Info("the invitation made on the " + GateName.Product
                            + " tab was withdrawn: the dialog closed without OK");
                    }

                    session.Discard();
                    database.Discard();
                }
                // codeql[cs/catch-of-all-exceptions] a handler of KeePass's own events, a kind of catch-all DESIGN.md §141 lists
                catch (Exception error)
                {
                    // A catch-all, because `FormClosed` is raised on KeePass's own thread as its
                    // settings dialog closes, with nothing of KeePass's around it. WinForms catches
                    // what escapes there, sets the dialog's result back to none, so that the dialog
                    // stays open, and puts its own error dialog over it, offering to quit KeePass.
                    // A narrow filter left every unpredicted type to do just that: a null
                    // reference, or a `TypeLoadException` after a KeePass upgrade. Counted as an
                    // incident, like every handler of KeePass's events that catches everything, so
                    // the Tools window shows it and the log has it whole. Its text is true whatever
                    // of the buffer was written before the throw, and the lines beside it in the
                    // log tell what landed.
                    _incidents.Record(
                        (dialog.DialogResult == DialogResult.OK ? "the OK" : "the Cancel") + " of the " + GateName.Product
                        + " tab did not run to its end",
                        error);
                }
            };

            try
            {
                dialog.FormClosed += closed;
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                // A dialog already gone. Nothing was written, which is the safe half of the two.
                Log().Warn("the " + GateName.Product + " tab could not watch for the dialog's result: "
                    + error.Message);
            }
        }

        /// <summary>
        /// The authority the database is served with, from a reading let go at once, or null where
        /// none is or the store could not be read: the audit then names no database.
        /// </summary>
        private string Served(IGateDatabase live)
        {
            if (live == null)
            {
                return null;
            }

            try
            {
                using (var reading = live.Store.Read())
                {
                    return StoreAuthorities.Served(reading);
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                Log().Warn("the plugin's store could not be read to name the database in the lines of what the tab ended: " + error.Message);
                return null;
            }
        }

        /// <summary>
        /// Writes down every revocation and every certificate taken away the dialog's OK just
        /// wrote into the plugin's store. A revocation: a line for each certificate of that client
        /// the copy admitted, and a single line with the client key alone where it admitted none.
        /// A certificate taken away: a single line, naming it and the client key of the admission
        /// that admitted it before OK, or naming it alone where it admitted nobody or the store
        /// could not be read before OK; and no line where a revocation on the same OK wrote its
        /// line.
        /// </summary>
        /// <remarks>
        /// **When it lands, which is now.** A press on the Clients page waits in the dialog's
        /// buffer with everything else on the tab, and Cancel takes it away with nothing written
        /// anywhere. Only the acts the store's write took are written down. An act the write
        /// refused or left out gets no line.
        ///
        /// The database is named by the authority it serves now, as the gate's own lines name it,
        /// or as nothing when it serves none. That is the authority served once OK is through, not
        /// necessarily the authority that issued the certificate: where the same dialog kept
        /// another authority it is the authority kept, and in a database whose two copies each
        /// made an authority it is nothing, as `docs/audit.md` has it beside the `database`
        /// member.
        /// </remarks>
        /// <param name="before">
        /// The certificates the live store admitted before OK, as <see cref="Before"/> read them,
        /// or null where it could not.
        /// </param>
        private void Ended(IGateDatabase live, PendingDatabase database, BeforeOk before)
        {
            // The authority the database serves once the write is through, read once, and only where
            // a line is written.
            var served = new Lazy<string>(() => Served(live));

            // The seal first, `STORE.md` §625: it is what lets every other act of the write in, and
            // the database is named by the authority the sealed store serves.
            var sealedAgain = database.Sealed;
            if (sealedAgain != null)
            {
                _audit.StoreSealed(served.Value, sealedAgain.Stopped, sealedAgain.Written, sealedAgain.Deleted);
            }

            // A store started again, `STORE.md` §632, the database named by the new authority.
            var started = database.Started;
            if (started != null)
            {
                _audit.StoreStarted(served.Value, started.Key, started.SetAside, started.Clients);
            }

            // A store kept among several, `STORE.md` §649, the database named by the authority the
            // store kept serves.
            var kept = database.Kept;
            if (kept != null)
            {
                _audit.StoreKept(served.Value, kept.Key, kept.SetAside, kept.Clients);
            }

            // A compaction, `STORE.md` §643, written first in its write.
            var compacted = database.Compacted;
            if (compacted != null)
            {
                _audit.StoreCompacted(served.Value, compacted.Named, compacted.Carried, compacted.Moved, compacted.Automatic);
            }

            // An authority kept among several on the authority page, `STORE.md` §614, the database
            // named by the authority kept, as the answer at KeePass's main window writes it.
            if (database.Landed.Any(landed => string.Equals(landed.Name, AuthorityService.KeepName, StringComparison.Ordinal)))
            {
                _audit.AuthorityKept(served.Value);
            }

            var revoked = Landed(database, AdmissionActs.RevokeName, StoreKinds.Revoked, StoreKinds.ClientMember);
            var taken = Landed(database, AdmissionActs.TakeAwayName, StoreKinds.Withdrawn, StoreKinds.Certificate);
            if (revoked.Count == 0 && taken.Count == 0)
            {
                return;
            }

            var databaseId = served.Value;
            var lined = new HashSet<string>(StringComparer.Ordinal);
            foreach (var clientKey in revoked)
            {
                var held = before == null ? new List<string>() : before.Certificates[clientKey].ToList();
                if (held.Count == 0)
                {
                    _audit.RevokedByOperator(databaseId, null, clientKey);
                }

                foreach (var key in held)
                {
                    _audit.RevokedByOperator(databaseId, key, clientKey);
                    lined.Add(key);
                }

                Log().Info("the operator's revocation of the client " + CertificateDigest.Shorten(clientKey) + " reached the database");
            }

            foreach (var certificate in taken)
            {
                if (!lined.Contains(certificate))
                {
                    string clientKey = null;
                    if (before != null)
                    {
                        before.Admitted.TryGetValue(certificate, out clientKey);
                    }

                    _audit.RevokedByOperator(databaseId, certificate, clientKey);
                }

                Log().Info("the operator's taking away of the certificate " + CertificateDigest.Shorten(certificate) + " reached the database");
            }
        }

        /// <summary>
        /// The texts of a member of every record of this kind the acts of this name that the OK
        /// wrote added, each once.
        /// </summary>
        private static List<string> Landed(PendingDatabase database, string act, string kind, string member)
        {
            return database.Landed
                .Where(landed => string.Equals(landed.Name, act, StringComparison.Ordinal))
                .SelectMany(landed => landed.Records)
                .Where(record => record.Kind == kind)
                .Select(record => record.Member(member))
                .Where(text => text != null)
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Writes down each lift of a standing answer to a renewal the dialog's OK wrote into the
        /// plugin's store, from the acts that landed.
        /// </summary>
        /// <remarks>
        /// Here rather than at the press on the clients page, which logged a lift that a Cancel
        /// then left standing, with nothing written to take the line back.
        /// </remarks>
        private void Lifted(PendingDatabase database)
        {
            foreach (var client in database.Landed.Select(RenewalActs.About).Where(client => client != null).Distinct(StringComparer.Ordinal))
            {
                Log().Info("renewals of the client " + CertificateDigest.Shorten(client)
                    + " are asked about again: the operator lifted the standing answer");
            }
        }

        /// <summary>
        /// The acts whose landing sets aside every authority that stood before them: a start of
        /// the store, a Recreate and a Delete.
        /// </summary>
        private static readonly string[] SettingAside =
        {
            AuthorityService.StartAgainName, AuthorityService.RecreateName, AuthorityService.DeleteName,
        };

        /// <summary>
        /// The authorities the live store holds standing, read while a start of the store, a
        /// Recreate or a Delete waits in the buffer, or null when none waits or the store could
        /// not be read.
        /// </summary>
        /// <remarks>
        /// **Read before OK applies the buffer**, since the write sets them aside. Read once per OK
        /// that carries such an act, never per request. A store that cannot be read logs it and
        /// lets go of nothing: an approval held under an authority set aside is refused by its
        /// write's plan all the same, and only lingers until its time is up.
        /// </remarks>
        private IReadOnlyCollection<string> Standing(IGateDatabase live, PendingDatabase database)
        {
            if (live == null || !live.IsOpen || !SettingAside.Any(database.ActWaiting))
            {
                return null;
            }

            try
            {
                using (var reading = live.Store.Read())
                {
                    return reading.Answering.Select(record => record.Form.Member(StoreKinds.Id)).Where(id => id != null).ToList();
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                Log().Warn("the plugin's store could not be read for the authorities the tab sets aside: " + error.Message);
                return null;
            }
        }

        /// <summary>
        /// Lets go of every approval held for a retry under the authorities that stood before OK,
        /// where the OK landed a start of the store, a Recreate or a Delete, `PAIRING.md` §311.
        /// </summary>
        /// <remarks>
        /// **No retry under such an authority can be written**: a pairing's is refused by the plan
        /// of its write, a renewal's by the reading that finds its admission gone, and a request
        /// waiting for KeePass when the approval goes is answered so at once. Letting go is
        /// memory the plugin holds, so it fails closed whatever the buffer's lines came to.
        /// </remarks>
        /// <param name="standing">The authorities <see cref="Standing"/> read before OK, or null.</param>
        private void SetAside(PendingDatabase database, IReadOnlyCollection<string> standing)
        {
            if (standing == null || !database.Landed.Any(act => SettingAside.Contains(act.Name, StringComparer.Ordinal)))
            {
                return;
            }

            var let = _approvals.SetAside(standing);
            if (let > 0)
            {
                Log().Info("approvals held for a retry were let go, since the authority they were given under was set aside: "
                    + let.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// Reads from the live store the admissions that the lines of a revocation and of a
        /// certificate taken away name, while either act is still waiting in the buffer. Null when
        /// neither is waiting or the store could not be read.
        /// </summary>
        /// <remarks>
        /// **Read before OK applies the buffer, because the write deletes the admissions it
        /// refuses**, `STORE.md` §627, and the lines are the only place the operator would look for
        /// which certificates the OK ended. Read once per OK that carries either, never per
        /// request. Every admission the listing has admitting before OK, by client and by
        /// certificate: an admission under an authority that is not served, a certificate several
        /// admissions name, a renewal that does not count and a record that does not read admitted
        /// nobody, so the OK ended none of them and names no client of them. A certificate the
        /// listing counts as admitted is named with its client also where it is past its dates,
        /// which admits nobody either: the line tells whose certificate ended. A store that cannot
        /// be read logs it and leaves the lines naming what the acts name alone, rather than
        /// keeping either from landing.
        /// </remarks>
        private BeforeOk Before(IGateDatabase live, PendingDatabase database)
        {
            if (live == null || !live.IsOpen
                || (!database.ActWaiting(AdmissionActs.RevokeName) && !database.ActWaiting(AdmissionActs.TakeAwayName)))
            {
                return null;
            }

            try
            {
                using (var reading = live.Store.Read())
                {
                    // An admission that admits is the single admission of its certificate.
                    var listing = StoreAdmissions.Listing(reading);
                    var admitted = listing.Records
                        .Where(record => listing.StandingOf(record) == AdmissionStanding.Admitted)
                        .ToList();
                    return new BeforeOk(
                        admitted.ToLookup(record => record.ClientKey, record => record.AdmissionKey, StringComparer.Ordinal),
                        admitted.ToDictionary(record => record.AdmissionKey, record => record.ClientKey, StringComparer.Ordinal));
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                Log().Warn("the plugin's store could not be read for the lines of what the tab ended: " + error.Message);
                return null;
            }
        }

        /// <summary>
        /// The certificates the live store admitted before OK, with the client of each, from which
        /// the lines name what OK ended.
        /// </summary>
        private sealed class BeforeOk
        {
            public BeforeOk(ILookup<string, string> certificates, IReadOnlyDictionary<string, string> admitted)
            {
                Certificates = certificates;
                Admitted = admitted;
            }

            /// <summary>The certificates admitted, by client key.</summary>
            public ILookup<string, string> Certificates { get; private set; }

            /// <summary>
            /// The client key of the admission that admits each certificate admitted.
            /// </summary>
            public IReadOnlyDictionary<string, string> Admitted { get; private set; }
        }

        private IGateLog Log()
        {
            return _log ?? NullGateLog.Instance;
        }
    }
}
