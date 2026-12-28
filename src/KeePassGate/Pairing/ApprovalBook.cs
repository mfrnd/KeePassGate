using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;

namespace KeePassGate.Pairing
{
    /// <summary>
    /// One approval the operator gave that has not been written yet, and what it was given against.
    /// </summary>
    /// <remarks>
    /// Built by <see cref="ApprovalBook.Hold"/> and <see cref="ApprovalBook.HoldRenewal"/> and
    /// nowhere else. It holds the profiles and the lifetime the operator decided on, and the state
    /// that decision was made against: the authority being served, which the write's plan holds the
    /// admission to; which of the names the decision rested on were on the database's list as the
    /// dialog showed it; the removals of each approved name off the list that the dialog's reading
    /// held, and the clients it showed regaining that name; and, for a renewal, the record being
    /// renewed. <see cref="Stale(IWriteGround, string, out string)"/> compares the last three with
    /// the database's own under the writer's lock, at the moment of writing.
    /// </remarks>
    public sealed class HeldApproval
    {
        private readonly HashSet<string> _asked;
        private readonly HashSet<string> _listed;
        private readonly AskedProfiles _shown;

        internal HeldApproval(
            string key,
            string databaseId,
            IReadOnlyList<string> profiles,
            TimeSpan lifetime,
            IEnumerable<string> asked,
            IEnumerable<string> listed,
            AskedProfiles shown,
            string record,
            string clientKey,
            PairingMoment until)
        {
            Key = key;
            DatabaseId = databaseId;
            Profiles = profiles ?? Array.Empty<string>();
            Lifetime = lifetime;
            _asked = new HashSet<string>(asked ?? Array.Empty<string>(), StringComparer.Ordinal);
            _asked.UnionWith(Profiles);
            _listed = new HashSet<string>(listed ?? Array.Empty<string>(), StringComparer.Ordinal);
            _shown = shown;
            Record = record;
            ClientKey = clientKey;
            Ends = until;
        }

        /// <summary>The digest of the request it approved.</summary>
        public string Key { get; private set; }

        /// <summary>The authority it was approved under.</summary>
        public string DatabaseId { get; private set; }

        /// <summary>The profiles the operator approved, once each.</summary>
        public IReadOnlyList<string> Profiles { get; private set; }

        /// <summary>The lifetime the operator picked.</summary>
        public TimeSpan Lifetime { get; private set; }

        /// <summary>
        /// The reading that the dialog of a pairing's approval was built from: the names on the
        /// list, how each name asked for was marked, the removals it held and the clients it showed
        /// regaining each name. Null for a renewal's.
        /// </summary>
        internal AskedProfiles Shown
        {
            get { return _shown; }
        }

        /// <summary>
        /// The identifier of the entry of the admission a renewal renews, as it was when the
        /// operator approved, or null for a pairing: a record is written once, so the same entry
        /// under the same store key is the same content, `STORE.md` §627.
        /// </summary>
        public string Record { get; private set; }

        /// <summary>
        /// The client key of the admission a renewal renews, by which a refusal of the client's
        /// renewals lets it go, or null for a pairing.
        /// </summary>
        public string ClientKey { get; private set; }

        /// <summary>
        /// When it stops being held, which is the end of the pairing budget it was given in, as the
        /// wall clock read it then: what a `503 busy` sends as `heldUntil`.
        /// </summary>
        public DateTimeOffset Until
        {
            get { return Ends.Wall; }
        }

        /// <summary>The same end on both clocks, of which elapsed time decides.</summary>
        internal PairingMoment Ends { get; private set; }

        /// <summary>
        /// Whether a lock, a close or KeePass exiting took it away, rather than its time running out
        /// or a write taking it.
        /// </summary>
        public bool Cleared { get; internal set; }

        /// <summary>
        /// Whether another request asking for the same thing took it: a write took it out to be
        /// written, or the same request approved again took its place.
        /// </summary>
        public bool Taken { get; internal set; }

        /// <summary>
        /// Whether the authority it was approved under was set aside, by a start of the store, a
        /// Recreate or a Delete, which lets it go: no write under that authority can be made.
        /// </summary>
        public bool SetAside { get; internal set; }

        /// <summary>
        /// Whether the database still holds what this was approved against, and where it does not,
        /// which parts it no longer holds. Asked under the writer's lock, on KeePass's thread, as
        /// part of the write.
        /// </summary>
        /// <param name="reason">
        /// The causes, each kind once, for the log, when the database no longer holds what this was
        /// approved against: the record a renewal renews, a profile that moved on the list, a
        /// removal of an approved profile that the dialog did not show, or a client regaining an
        /// approved profile that the dialog did not show regaining it. Null when it still does.
        /// **No profile is named**: the log keeps who and where, and a profile named there is a
        /// second copy of what an admission holds, in a file nothing encrypts.
        /// </param>
        /// <remarks>
        /// **The authority is not asked here**: the write's plan holds the admission to the
        /// authority that issued its certificate, which is the authority this was approved under,
        /// standing alone, before this is asked, and answers a write it leaves out for that.
        ///
        /// **The profiles**, name by name: each name the decision rested on has to be on the list
        /// exactly when the dialog showed it there. A name the operator took off the list since
        /// would be put back by the write, with every rule naming it and every client holding it,
        /// and a name put on it since is not the new name the dialog showed. A name the
        /// decision did not rest on changes nothing it decided, so a pairing landing in between and
        /// naming something else voids nothing.
        ///
        /// **The removals of each approved name off the list**: the write puts such a name back
        /// over every removal of it the store holds then, `StoreInForce.RemovalsOnceKnown`, and
        /// each has to be a removal the dialog's last reading held. A removal beyond those, which a
        /// synchronize can bring between Approve and the write or while this is held, however long
        /// ago it was made, is a removal the operator was not shown, and a removal wins over an
        /// addition that did not see it, `STORE.md` §627. An approved name on the list is held to
        /// its place there alone.
        ///
        /// **The clients regaining each approved name off the list**: the write gives such a name
        /// back to every client whose admission holds it, `IWriteGround.Regaining`, and each has to
        /// be a client the dialog showed regaining it, by client key. A client beyond those, which
        /// a synchronize brings in from a copy that admitted it holding the name, is a client no
        /// table named; a client fewer is narrower than what the operator approved, and stands.
        ///
        /// **Every part in a single pass**: a name that moved on the list does not stop the
        /// removals and the clients of the others being compared, so that the log names every
        /// cause the write found.
        ///
        /// **This is the read a record's names are written from**, `DESIGN.md` §124: what the
        /// dialog read built the dialog and nothing more. A renewal's
        /// decision rests on every name its record carries, those the dialog offered and those it
        /// showed as dropped, so a dialog built from a reading the list changed after, which
        /// offered fewer names than the write's reading holds, is caught here rather than written
        /// as a record with fewer profiles.
        ///
        /// **The admission**, for a renewal: still admitting, and still the entry the operator
        /// approved against. A revocation or a certificate taken away that landed after the
        /// operator answered, or after the handler last read it, is what this catches, read from
        /// the store in the write's own turn, under the lock every such write is made under. A
        /// retirement of the authority it was issued under is answered by the write before this
        /// is asked, in its plan, or before it plans anything where several authorities stand.
        /// </remarks>
        public HeldStaleness Stale(IWriteGround ground, string admissionKey, out string reason)
        {
            reason = null;
            if (Record != null)
            {
                var admission = ground.Admission(admissionKey);
                if (admission == null || !string.Equals(admission.Entry, Record, StringComparison.Ordinal))
                {
                    reason = "the record it renews went, or changed, after the operator answered";
                    return HeldStaleness.Unpaired;
                }
            }

            var named = new HashSet<string>(_asked.Where(ground.Named), StringComparer.Ordinal);
            var moving = new HashSet<string>(_asked.Where(profile => named.Contains(profile) != _listed.Contains(profile)), StringComparer.Ordinal);

            // Each approved name the dialog showed off the list and the write reads off it. Not
            // for a renewal, which adds no name and approves only names its dialog offered from
            // the list, so that a name of it off the list now has moved, which is its cause.
            var off = Record != null
                ? new List<string>()
                : Profiles.Where(profile => !named.Contains(profile) && !moving.Contains(profile)).Distinct(StringComparer.Ordinal).ToList();

            var causes = new List<string>();
            if (moving.Any(_listed.Contains))
            {
                causes.Add(LeftTheList);
            }

            if (moving.Any(profile => !_listed.Contains(profile)))
            {
                causes.Add(JoinedTheList);
            }

            if (off.Any(profile => ground.Removals(profile).Any(removal => !_shown.Held(profile, removal))))
            {
                causes.Add(RemovedUnshown);
            }

            // The clients regaining every such name, from a single listing of the admissions.
            var regaining = off.Count == 0
                ? new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
                : ground.Regaining(off);
            if (regaining.Any(pair => pair.Value.Any(client => !_shown.Regains(pair.Key, client))))
            {
                causes.Add(RegainedUnshown);
            }

            if (causes.Count == 0)
            {
                return HeldStaleness.None;
            }

            reason = string.Join("; ", causes);
            return HeldStaleness.Profiles;
        }

        /// <summary>A cause of staleness: a name the decision rested on left the list.</summary>
        private const string LeftTheList =
            "a profile the approval rests on is off the list, and the dialog showed that profile on the list";

        /// <summary>A cause of staleness: a name the decision rested on is on the list since.</summary>
        private const string JoinedTheList =
            "a profile the approval rests on is on the list, and the dialog showed that profile off the list";

        /// <summary>A cause of staleness: a removal of an approved name off the list beyond the dialog's.</summary>
        private const string RemovedUnshown =
            "the store holds a removal of an approved profile that the dialog did not show";

        /// <summary>A cause of staleness: a client regaining an approved name off the list beyond the dialog's.</summary>
        private const string RegainedUnshown =
            "a client regains an approved profile, and the dialog did not show that client regaining that profile";
    }

    /// <summary>
    /// The change, if any, that made a held approval stale after the operator gave it.
    /// </summary>
    public enum HeldStaleness
    {
        /// <summary>Nothing: it can be written.</summary>
        None,

        /// <summary>The record a renewal renews has gone, been revoked or changed.</summary>
        Unpaired,

        /// <summary>
        /// An approved profile's place on the list is not what it was, or a removal of an approved
        /// profile off the list stands that the dialog's reading did not hold, or a client regains
        /// an approved profile off the list that the dialog did not show regaining it.
        /// </summary>
        Profiles,
    }

    /// <summary>
    /// The approvals the operator gave that could not be written when they were given, in plugin
    /// memory and nowhere else, beside <see cref="InvitationBook"/>.
    /// </summary>
    /// <remarks>
    /// The operator's ruling of 2026-10-14. An approval used to be answered `503 busy` and thrown
    /// away when KeePass was busy a moment after it, so the client asked again and the operator
    /// was shown the dialog they had just answered. Now the approval is kept here and the client is
    /// told until when, and a retry asking for exactly the same thing is written without the
    /// dialog.
    ///
    /// **Keyed by a digest of exactly the approved request**: for a pairing the invitation, the
    /// name, the profiles asked for and the lifetime as written, and for a renewal the admission
    /// key and the lifetime as written. A retry that differs in anything is a different request,
    /// and the dialog comes up for it. The gate makes a client's key pair itself, so no key is on
    /// the wire to be part of it.
    ///
    /// **Single use**: the write that lands takes the entry, under the writer's lock, before it
    /// changes anything. **Bounded by the pairing budget** the request arrived in, by elapsed time
    /// rather than the system clock, `PAIRING.md` §306, and **cleared by a lock, a close of its
    /// database and KeePass exiting**, so an approval never outlives the session of the database
    /// it was given in, and an approval still settling when KeePass locks is never written after
    /// the unlock for a client whose connection the unlock closed. **A refusal of a client's
    /// renewal lets go of every renewal approval held for that client** in that database,
    /// <see cref="Refused"/>: the approval belongs to the request exactly as written, and the
    /// operator's latest word about the client is the word that counts. **An authority set
    /// aside lets go of every approval held under it**, <see cref="SetAside"/>, at the settings
    /// dialog's OK of a start of the store, a Recreate or a Delete, since no write under it can be
    /// made, `PAIRING.md` §311.
    ///
    /// **An answer given across a clear is cleared with it**, which is what <see cref="Mark"/> is
    /// for. The handler takes a mark before the operator is asked and hands it to
    /// <see cref="Hold"/>, and an approval whose database was locked or closed in between is let
    /// go as it arrives rather than held. Otherwise an answer a lock or a close overtook between
    /// the dialog and the hold went into the book the clear had already emptied, and the same
    /// request asked again once the database was open again was written without the dialog. An
    /// answer given on a dialog left standing over a closed database went the same way, until the
    /// operator's ruling of 2026-11-08 had a close take the dialog with it, as a lock does.
    ///
    /// **Every approval passes through here**, the ones written at once included, because the
    /// same three things decide whether any of them may still be written: the entry is still
    /// held, the database still holds what it was approved against, and, for a pairing, the
    /// invitation is still unspent.
    ///
    /// **An approval its write finds stale is used up here like any other**, and what that write
    /// found is no part of the book: the request that was approved puts the dialog to the operator
    /// again itself, and what it carries from one dialog to the next is its own,
    /// `PairingHandler`. A held approval is the only approval a later request can find stale, and
    /// that request is then the request putting the dialog to the operator again.
    /// </remarks>
    public sealed class ApprovalBook : IApprovalScreen
    {
        private readonly PairingClock _clock;
        private readonly object _lock = new object();
        private readonly Dictionary<string, HeldApproval> _held =
            new Dictionary<string, HeldApproval>(StringComparer.Ordinal);

        /// <summary>
        /// For each database a close has let go of, the clear that did it last, which grows by
        /// one entry for each database closed in the session.
        /// </summary>
        private readonly Dictionary<string, long> _closed = new Dictionary<string, long>(StringComparer.Ordinal);

        /// <summary>The number of clears so far, which is what a mark records.</summary>
        private long _clears;

        /// <summary>The last clear that let go of every database's approvals.</summary>
        private long _clearedAll;

        public ApprovalBook()
            : this(PairingClock.Default)
        {
        }

        /// <summary>
        /// A book letting approvals go by this wall clock, or by the system's for null.
        /// </summary>
        public ApprovalBook(Func<DateTimeOffset> clock)
            : this(PairingClock.For(clock))
        {
        }

        /// <summary>The same, by a clock whose two readings a test sets apart.</summary>
        internal ApprovalBook(PairingClock clock)
        {
            _clock = clock ?? PairingClock.Default;
        }

        /// <summary>The number of approvals held now.</summary>
        public int Count
        {
            get
            {
                lock (_lock)
                {
                    Sweep();
                    return _held.Count;
                }
            }
        }

        /// <summary>The key a pairing request is held under.</summary>
        public static string Pairing(
            string invitationId, string name, IReadOnlyList<string> profiles, string lifetime)
        {
            var parts = new List<string> { "pairing", invitationId, name, lifetime ?? string.Empty };
            parts.AddRange(profiles ?? Array.Empty<string>());
            return Of(parts);
        }

        /// <summary>The key a renewal request is held under.</summary>
        public static string Renewal(string admissionKey, string lifetime)
        {
            return Of(new[] { "renewal", admissionKey, lifetime ?? string.Empty });
        }

        /// <summary>Lowercase hexadecimal SHA-256 of a text's UTF-8 bytes.</summary>
        internal static string Digest(string text)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                return string.Concat(hash.Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
            }
        }

        /// <summary>
        /// Each part with its length before it, so that no two lists of parts make the same text.
        /// </summary>
        private static string Of(IEnumerable<string> parts)
        {
            var text = new StringBuilder();
            foreach (var value in parts.Select(part => part ?? string.Empty))
            {
                text.Append(value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .Append(':')
                    .Append(value)
                    .Append(';');
            }

            return Digest(text.ToString());
        }

        /// <summary>
        /// The number of clears so far, taken before the operator is asked and handed back to
        /// <see cref="Hold"/> with their answer.
        /// </summary>
        public long Mark()
        {
            lock (_lock)
            {
                return _clears;
            }
        }

        /// <summary>
        /// Holds the operator's approval of a pairing until <paramref name="until"/>, replacing
        /// anything held under the same key, unless its database was locked or closed since
        /// <paramref name="mark"/>.
        /// </summary>
        /// <param name="shown">
        /// The reading the dialog was built from: which of the approved names the list held, the
        /// removals of each approved name off the list that the reading held, and the clients the
        /// dialog showed regaining that name. Required: an approval held without it would be
        /// compared with nothing, `PairingApproval.Against`.
        /// </param>
        /// <param name="mark">
        /// The value <see cref="Mark"/> returned before the operator was asked. When a lock or a
        /// close has let go of the database's approvals since then, it takes this approval away as
        /// well: the approval comes back with <see cref="HeldApproval.Cleared"/> set and is not
        /// held.
        /// </param>
        /// <exception cref="ArgumentNullException">No dialog's reading was given.</exception>
        public HeldApproval Hold(
            string key,
            string databaseId,
            IReadOnlyList<string> profiles,
            TimeSpan lifetime,
            AskedProfiles shown,
            PairingMoment until,
            long mark)
        {
            if (shown == null)
            {
                throw new ArgumentNullException(nameof(shown), "A pairing's approval is held to what its dialog showed.");
            }

            var listed = (profiles ?? Array.Empty<string>()).Where(shown.Listed.Contains);
            return Held(new HeldApproval(key, databaseId, profiles, lifetime, null, listed, shown, null, null, until), mark);
        }

        /// <summary>
        /// Holds the operator's approval of a renewal, as <see cref="Hold"/> holds a pairing's,
        /// with the entry of the admission it renews, which the write compares.
        /// </summary>
        /// <param name="record">
        /// The identifier of the admission's entry, `STORE.md` §627. Required: an approval held
        /// without it would be compared as a pairing's, with no admission asked about.
        /// </param>
        /// <param name="clientKey">
        /// The client key of that admission, by which a refusal of the client's renewals lets the
        /// approval go, <see cref="Refused"/>.
        /// </param>
        /// <param name="asked">
        /// The names the decision rested on beyond the approved ones, which the write compares as
        /// well: a renewal's record carries names the operator was shown as dropped and did not
        /// approve.
        /// </param>
        /// <exception cref="ArgumentException">No entry was given.</exception>
        public HeldApproval HoldRenewal(
            string key,
            string databaseId,
            IReadOnlyList<string> profiles,
            TimeSpan lifetime,
            IEnumerable<string> listed,
            string record,
            string clientKey,
            PairingMoment until,
            long mark,
            IEnumerable<string> asked)
        {
            if (string.IsNullOrEmpty(record))
            {
                throw new ArgumentException("A renewal is held with the entry of the admission it renews.", nameof(record));
            }

            return Held(new HeldApproval(key, databaseId, profiles, lifetime, asked, listed, null, record, clientKey, until), mark);
        }

        /// <summary>
        /// Lets go of every approval held for a renewal of this client in this database, whichever
        /// certificate or lifetime it was given for: what a refusal of the client's renewals does,
        /// `PAIRING.md` §312.
        /// </summary>
        /// <remarks>
        /// **The operator's latest word about the client is the word that counts**: an approval
        /// given before a refusal, held for a retry, is not written after it. **Neither flag is
        /// set on what goes**, since no request holds such an approval while the refusal is given:
        /// a client has a single renewal in flight at a time, `RenewalHandler`, and that renewal is
        /// the renewal refused. A retry finds nothing held and is a request like any other.
        /// </remarks>
        public void Refused(string databaseId, string clientKey)
        {
            if (clientKey == null)
            {
                return;
            }

            lock (_lock)
            {
                foreach (var key in _held
                    .Where(pair => string.Equals(pair.Value.ClientKey, clientKey, StringComparison.Ordinal)
                                   && string.Equals(pair.Value.DatabaseId, databaseId, StringComparison.Ordinal))
                    .Select(pair => pair.Key)
                    .ToList())
                {
                    _held.Remove(key);
                }
            }
        }

        /// <summary>
        /// Holds an approval, unless its database was locked or closed since the mark.
        /// </summary>
        private HeldApproval Held(HeldApproval held, long mark)
        {
            var databaseId = held.DatabaseId;
            var key = held.Key;
            lock (_lock)
            {
                if (ClearedSince(databaseId, mark))
                {
                    held.Cleared = true;
                    return held;
                }

                HeldApproval replaced;
                if (_held.TryGetValue(key, out replaced))
                {
                    replaced.Taken = true;
                }

                _held[key] = held;
            }

            return held;
        }

        /// <summary>
        /// Whether KeePass locked, or closed this database, since <paramref name="mark"/>: what a
        /// pairing request asks before it puts the dialog to the operator again, so that a lock or
        /// a close between two of its dialogs is answered as a lock is.
        /// </summary>
        public bool Cleared(string databaseId, long mark)
        {
            lock (_lock)
            {
                return ClearedSince(databaseId, mark);
            }
        }

        /// <summary>
        /// Whether a clear since this mark let go of this database's approvals. Called with the
        /// lock held.
        /// </summary>
        private bool ClearedSince(string databaseId, long mark)
        {
            long closed;
            return _clearedAll > mark
                   || (_closed.TryGetValue(databaseId ?? string.Empty, out closed) && closed > mark);
        }

        /// <summary>
        /// The approval held for this request on this database, or null when there is none or its
        /// time is up.
        /// </summary>
        public HeldApproval Find(string key, string databaseId)
        {
            lock (_lock)
            {
                Sweep();

                HeldApproval held;
                return _held.TryGetValue(key ?? string.Empty, out held)
                       && string.Equals(held.DatabaseId, databaseId, StringComparison.Ordinal)
                    ? held
                    : null;
            }
        }

        /// <summary>Whether this approval is still held.</summary>
        public bool Holds(HeldApproval held)
        {
            lock (_lock)
            {
                Sweep();

                HeldApproval found;
                return held != null && _held.TryGetValue(held.Key, out found) && ReferenceEquals(found, held);
            }
        }

        /// <summary>
        /// Takes this approval out to be written, and returns whether it was still there to take. A
        /// write that takes it uses it up, whatever comes of the write.
        /// </summary>
        public bool Take(HeldApproval held)
        {
            lock (_lock)
            {
                if (!Holds(held))
                {
                    return false;
                }

                held.Taken = true;
                _held.Remove(held.Key);
                return true;
            }
        }

        /// <summary>
        /// Lets go of every approval held under these authorities, which the settings dialog's OK
        /// of a start of the store, a Recreate or a Delete of the authority does, `PAIRING.md` §311.
        /// </summary>
        /// <remarks>
        /// **Each is marked with why it went**, <see cref="HeldApproval.SetAside"/>, so that a
        /// request whose approval goes while it waits for KeePass is answered as its write's plan
        /// would answer it, `409 no invitation` or `401 unpaired`, and not `503 busy`, which would
        /// invite a retry that no write under that authority can take. No mark is taken for it: an
        /// answer given after the OK is held under the authority it was asked under, and the
        /// write's plan, or for a renewal the reading after the dialog, refuses it.
        /// </remarks>
        /// <returns>The number of approvals it let go.</returns>
        public int SetAside(IReadOnlyCollection<string> databaseIds)
        {
            if (databaseIds == null || databaseIds.Count == 0)
            {
                return 0;
            }

            lock (_lock)
            {
                var going = _held.Where(pair => databaseIds.Contains(pair.Value.DatabaseId, StringComparer.Ordinal)).ToList();
                foreach (var pair in going)
                {
                    pair.Value.SetAside = true;
                    _held.Remove(pair.Key);
                }

                return going.Count;
            }
        }

        /// <summary>Lets go of every approval held, which a lock and an exit do.</summary>
        public void Clear()
        {
            lock (_lock)
            {
                _clearedAll = ++_clears;
                Clear(held => true);
            }
        }

        /// <summary>A lock: nothing held survives it.</summary>
        void IApprovalScreen.Locked()
        {
            Clear();
        }

        /// <summary>
        /// A database closed for real, which takes its own approvals with it as a lock does, and
        /// leaves every other database's, the operator's ruling R1.
        /// </summary>
        /// <remarks>
        /// It took every approval, so closing a database told a pairing approved for another
        /// database that its database was locked, and the operator had to answer it again. Null
        /// is a close whose database nothing could name, and lets every approval go, as a close
        /// used to.
        /// </remarks>
        void IApprovalScreen.Closed(IReadOnlyCollection<string> databaseIds)
        {
            if (databaseIds == null)
            {
                Clear();
                return;
            }

            lock (_lock)
            {
                var clear = ++_clears;
                foreach (var databaseId in databaseIds.Where(databaseId => databaseId != null))
                {
                    _closed[databaseId] = clear;
                }

                Clear(held => databaseIds.Contains(held.DatabaseId, StringComparer.Ordinal));
            }
        }

        /// <summary>Lets go of every approval held that this chooses.</summary>
        private void Clear(Func<HeldApproval, bool> chosen)
        {
            lock (_lock)
            {
                foreach (var pair in _held.Where(pair => chosen(pair.Value)).ToList())
                {
                    pair.Value.Cleared = true;
                    _held.Remove(pair.Key);
                }
            }
        }

        /// <summary>Drops whatever has run out. Called with the lock held.</summary>
        private void Sweep()
        {
            foreach (var key in _held.Where(pair => _clock.HasReached(pair.Value.Ends)).Select(pair => pair.Key).ToList())
            {
                _held.Remove(key);
            }
        }
    }
}
