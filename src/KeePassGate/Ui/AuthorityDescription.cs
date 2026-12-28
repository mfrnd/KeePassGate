using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Drawing;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Store;

namespace KeePassGate.Ui
{
    /// <summary>
    /// Describes an authority for the KPG tab: the texts shown about it, and the buttons its state
    /// leaves available. Separate from the panel because the wording is worth testing, and not
    /// worth testing through a form.
    /// </summary>
    public sealed class AuthorityDescription
    {
        /// <summary>
        /// The furthest ahead of its end a client is warned about, `CA.md` §219. The authority and
        /// its host certificate are not warned about: they are issued for a hundred years.
        /// </summary>
        public static readonly TimeSpan LongestClientWarning = TimeSpan.FromDays(30);

        public const string NoDatabaseHeadline = "No database is open on this dialog.";

        public const string AbsentHeadline =
            "This database has no authority yet, so nothing can pair with it.";

        public const string PresentHeadline =
            "This database is its own certificate authority.";

        public const string DamagedHeadline =
            "This database holds an authority that cannot be used.";

        public const string UndecidedHeadline =
            "This database holds more than one authority, so nothing is served.";

        /// <summary>The headline of a page over a store nothing pressed on the tab is written into in this session.</summary>
        public const string UnwritableHeadline =
            "Nothing is written into the store of this database in this session.";

        public const string RetiredHeadline =
            "Every authority this database has held is retired, so nothing is served.";

        /// <summary>
        /// Explains how a database comes to have retired every authority it held, and what is left
        /// to do. Shown under <see cref="RetiredHeadline"/>.
        /// </summary>
        public const string RetiredLine =
            "Deleting an authority retires it for good, and so does keeping another authority in its " +
            "place. Copies of this database that each kept a different authority therefore retire " +
            "every authority once they are synchronized. A new authority has to be created, and " +
            "every client paired again.";

        private readonly string _headline;
        private readonly List<Fact> _facts;
        private readonly List<string> _details;
        private readonly bool _canCreate;
        private readonly bool _canRecreate;
        private readonly bool _canDelete;
        private readonly bool _isServed;

        private AuthorityDescription(
            string headline,
            IEnumerable<Fact> facts,
            IEnumerable<string> details,
            bool canCreate,
            bool canRecreate,
            bool canDelete)
            : this(headline, facts, details, canCreate, canRecreate, canDelete, false)
        {
        }

        private AuthorityDescription(
            string headline,
            IEnumerable<Fact> facts,
            IEnumerable<string> details,
            bool canCreate,
            bool canRecreate,
            bool canDelete,
            bool isServed)
        {
            _headline = headline;
            _facts = facts == null ? new List<Fact>() : new List<Fact>(facts);
            _details = details == null ? new List<string>() : new List<string>(details);
            _canCreate = canCreate;
            _canRecreate = canRecreate;
            _canDelete = canDelete;
            _isServed = isServed;
        }

        public string Headline
        {
            get { return _headline; }
        }

        /// <summary>
        /// The facts about this authority as a table, a name and a value each, in the order they
        /// should be read. Empty when there is no authority to describe.
        /// </summary>
        public IReadOnlyList<Fact> Facts
        {
            get { return _facts; }
        }

        /// <summary>
        /// Current and upcoming problems, one sentence each. Separate from the facts because these
        /// are read rather than scanned, and because most of the time there are none.
        /// </summary>
        public IReadOnlyList<string> Details
        {
            get { return _details; }
        }

        /// <summary>The details as the page shows them: a line each.</summary>
        /// <remarks>
        /// Joined here rather than where they are drawn, so that what the tab is measured against
        /// is joined the same way. It was not: the longest detail was one paragraph joined with
        /// spaces, and a paragraph wraps to fewer rows than the same sentences a line each.
        /// </remarks>
        public string DetailText
        {
            get { return string.Join(Environment.NewLine, _details); }
        }

        public bool CanCreate
        {
            get { return _canCreate; }
        }

        public bool CanRecreate
        {
            get { return _canRecreate; }
        }

        public bool CanDelete
        {
            get { return _canDelete; }
        }

        /// <summary>
        /// Whether there are several authorities to choose between, which is the one state the
        /// page offers the chooser in, in the place Create has.
        /// </summary>
        public bool CanChoose { get; private set; }

        /// <summary>
        /// Whether the store is stopped and its seal would be written at OK, which is the one
        /// state the page offers Seal store again in, in the place Recreate has, `STORE.md` §625.
        /// </summary>
        public bool CanSeal { get; private set; }

        /// <summary>
        /// Whether the page offers Start store again, in the place Create has, `STORE.md` §632:
        /// wherever a key is found and judged and Create has nothing to do, a whole store with an
        /// authority standing or damaged, a stopped store with room or without, a split store
        /// within the ceiling on keys and an outdated store; never where nothing is written into
        /// the store in this session.
        /// </summary>
        public bool CanStartAgain { get; private set; }

        /// <summary>The line under a store held back that only a store started again lifts here.</summary>
        public const string StartLine = AuthorityService.StartMakesRoom;

        /// <summary>
        /// The line under a store a later release wrote into, on this page and on the Store page,
        /// `STORE.md` §652.
        /// </summary>
        public const string UpdateLine = "Updating the plugin lifts this.";

        /// <summary>The same where the page offers a start, for an operator staying on the older plugin.</summary>
        public const string UpdateOrStartLine = UpdateLine + " Start store again is for staying on this version.";

        /// <summary>
        /// The line under a split store, which the question over KeePass's main window lifts by a
        /// store kept, `STORE.md` §649, and a store started again lifts here.
        /// </summary>
        public const string SplitLine = "KeePass asks which store to keep; Start store again is the other way out.";

        /// <summary>
        /// The line in place of <see cref="SplitLine"/> where the page offers no start.
        /// </summary>
        public const string SplitAskLine = "KeePass asks which store to keep.";

        /// <summary>
        /// The line under a store past the ceiling on store keys, `StoreFormat.MaxKeys`: nothing
        /// of it is judged, so KeePass asks no question about it and no start is offered.
        /// </summary>
        public const string BeyondLine = "Delete the entries that brought the store keys. The store is judged again after that.";

        /// <summary>The line under a stopped store whose seal the page offers.</summary>
        public const string SealLine = "Seal store again lifts the stop. The losses are shown first.";

        /// <summary>
        /// The start of the line under a stopped store the seal cannot lift. The reason follows it.
        /// </summary>
        /// <remarks>
        /// **No colon of its own**, since the reason can carry a colon: the seal's write refused for
        /// its room is named with the room's reason after a colon.
        /// </remarks>
        public const string UnsealableStart = "It cannot be sealed again, since ";

        /// <summary>
        /// The line under a stopped store the seal cannot lift: why, cut as the page cuts what it
        /// did not compose, ended as a sentence where the cut did not end it, and
        /// <see cref="StartLine"/> after it where the page offers a start.
        /// </summary>
        internal static string UnsealableLine(string unsealable, bool offersStart)
        {
            var sentence = UnsealableStart + Ended(Clipped.Message(unsealable));
            return offersStart ? sentence + " " + StartLine : sentence;
        }

        /// <summary>
        /// A reason the store or the session gives, on a line of its own: cut as the page cuts what
        /// it did not compose, its first letter a capital, and ended as a sentence where the cut did
        /// not end it.
        /// </summary>
        /// <remarks>
        /// The reasons are composed for the log and for the place after a colon, so each begins in
        /// lower case and ends with no period.
        /// </remarks>
        internal static string ReasonLine(string reason)
        {
            var clipped = Clipped.Message(reason);
            return clipped.Length == 0 ? clipped : Ended(char.ToUpperInvariant(clipped[0]) + clipped.Substring(1));
        }

        private static string Ended(string clipped)
        {
            return clipped.EndsWith(".", StringComparison.Ordinal) ? clipped : clipped + ".";
        }

        /// <summary>
        /// Whether a code minted now could ever be redeemed, which is a narrower question than
        /// any of the three buttons on the first page answer.
        /// </summary>
        /// <remarks>
        /// Narrower where it matters: a damaged authority is one recreating is the answer to, and
        /// it can sign nothing, so the button that offers to recreate is alive in exactly the
        /// state where the button that hands out a code must not be. Dates are not asked about,
        /// because the authority and its host certificate are issued for a hundred years and
        /// `CA.md` §219 refuses nothing ahead of that.
        /// </remarks>
        public bool CanInvite
        {
            get { return _isServed; }
        }

        /// <summary>
        /// This description as the page shows it beside the store it was read from, `STORE.md`
        /// §636: under a store that holds the gate back, the word, why, and no command offered;
        /// under a store nothing is written into in this session, that and why, and no command
        /// offered; under a store past the share at which it compacts itself, a line with how full
        /// it is, <see cref="Fullness"/>.
        /// </summary>
        /// <remarks>
        /// **Every command is off while the store holds the gate back**, Create among them, since
        /// a write into such a store is refused at the press and again at the dialog's OK,
        /// `STORE.md` §624. The words and what ends each are those of `STORE.md` §656.
        ///
        /// **And while nothing is written into it at all**, as where the dialogs that would take a
        /// write back are not watched: the plugin's load logs it, and every OK refuses what the tab
        /// holds for the store. A code handed out is not offered either, since no client is
        /// paired then.
        ///
        /// **Create and Recreate are off where the store would refuse the write or be left held
        /// back by it**, a store left full among it, `AuthorityService.IssueRefusal`. The page
        /// offers no press that could only be refused, and a line names the button and the reason.
        /// If the store would be left full, the line names Start store again where the page offers
        /// it, since a start leaves room, and otherwise names no command, <see cref="Off"/>. A
        /// store past the line at which a write compacts it first is left full only where a
        /// compaction gives it no room. The panel offers no second start while a start waits for
        /// OK, and the store it reads then is the store the start leaves, which no single Create or
        /// Recreate leaves full.
        ///
        /// **Over a store a compaction gives no room the line states that the store is full** and
        /// what gives it room, in the place of the line naming the button, <see cref="FullLine"/>:
        /// every press whose write needs room is refused at the press until it has room, `STORE.md`
        /// §643, and Delete stays on, and is asked before its question whether the store has room
        /// for it. A store full for want of names is drawn by how full it is, since every write of
        /// the plugin's own over it compacts it first.
        ///
        /// **Whether the page offers Start store again over a whole store** is
        /// `AuthorityService.StartOffered`, the question every refusal naming the start asks.
        /// </remarks>
        /// <param name="unwritable">
        /// The reason nothing is written into the store in this session, or null.
        /// </param>
        /// <param name="issueRefusal">
        /// The reason the store would not take the write of a Create or a Recreate, or would be
        /// left held back by it. Null where it would take the write and stay whole.
        /// </param>
        /// <param name="unsealable">
        /// The reason a stopped store cannot be sealed again, found by composing and planning the
        /// seal over it, or null where it can, `STORE.md` §625. A stopped store whose seal OK would
        /// write is the one store held back that the page offers a command on.
        /// </param>
        internal AuthorityDescription Under(StoreReading store, string unwritable, string issueRefusal, string unsealable)
        {
            var word = store == null ? null : StoreWords.Of(store.State);
            // A store started again sets aside whatever holds the gate back, wherever its keys
            // are judged, `STORE.md` §632.
            var offersStart = unwritable == null && store != null && StoreWrite.StartsOver(store);
            if (word == StoreWords.Stopped)
            {
                var sealable = unwritable == null && unsealable == null;
                var remedy = unwritable != null
                    ? ReasonLine(unwritable)
                    : sealable ? SealLine : UnsealableLine(unsealable, offersStart);
                return new AuthorityDescription(
                    HeldBackHeadline(word), null, new[] { HeldBackLine(word), ReasonLine(store.Reason), remedy }, false, false, false)
                {
                    CanSeal = sealable,
                    CanStartAgain = offersStart,
                };
            }

            if (word != null)
            {
                var lines = new List<string> { HeldBackLine(word), ReasonLine(store.Reason) };
                if (word == StoreWords.Split)
                {
                    lines.Add(!store.Judged ? BeyondLine : offersStart ? SplitLine : SplitAskLine);
                }
                else if (store.Later)
                {
                    lines.Add(offersStart ? UpdateOrStartLine : UpdateLine);
                }
                else if (offersStart)
                {
                    lines.Add(StartLine);
                }

                return new AuthorityDescription(HeldBackHeadline(word), null, lines, false, false, false)
                {
                    CanStartAgain = offersStart,
                };
            }

            if (unwritable != null)
            {
                return new AuthorityDescription(UnwritableHeadline, null, new[] { ReasonLine(unwritable) }, false, false, false);
            }

            if (store == null)
            {
                return this;
            }

            // Over a whole store, where an authority stands or is damaged: Create has nothing to
            // do there, and the chooser takes its place where several stand.
            var room = store.Room;
            var past = room != null && room.PastShare;
            var off = issueRefusal != null && (_canCreate || _canRecreate);
            var startOffered = AuthorityService.StartOffered(store);

            // Create is offered only where no authority stands and Recreate only where an
            // authority stands, so the line names the button the page holds back. It takes the
            // place of the line of how full the store is, since it tells of the room left. A store
            // full for want of names is drawn by how full it is, since its next write compacts it
            // first, `CompactActs.Planned`.
            var details = new List<string>(_details);
            if (CompactActs.Frozen(store))
            {
                details.Add(FullLine(startOffered));
            }
            else if (off)
            {
                details.Add(Off(_canCreate ? GateTab.CreateButtonText : GateTab.RecreateButtonText, issueRefusal, startOffered));
            }
            else if (past)
            {
                details.Add(Fullness(room));
            }

            return new AuthorityDescription(
                _headline, _facts, details, _canCreate && !off, _canRecreate && !off, _canDelete, _isServed)
            {
                CanChoose = CanChoose,
                CanStartAgain = startOffered,
            };
        }

        /// <summary>The page's headline over a store that holds the gate back.</summary>
        internal static string HeldBackHeadline(string word)
        {
            return "The store of this database is " + word + ".";
        }

        /// <summary>
        /// Describes a store that holds the gate back, and what that costs, `STORE.md` §656.
        /// </summary>
        /// <remarks>
        /// **Only what is so, and no remedy**: what ends a state is a command of the tab's, and a
        /// page naming a command it does not hold sends the operator looking for a button that is
        /// not there. The seal's line is added where the page offers the seal, <see cref="Under"/>.
        /// </remarks>
        internal static string HeldBackLine(string word)
        {
            switch (word)
            {
                case StoreWords.Split:
                    return "It holds records under more than one store key. Nothing is served for this database.";
                case StoreWords.Outdated:
                    return "An earlier or a later plugin wrote it, or it holds a record this plugin does not know. "
                           + "Nothing is served for this database.";
                default:
                    return "It is not whole. Nothing is served for this database.";
            }
        }

        /// <summary>
        /// The reason a button is off when the store would refuse its write, or would be left held
        /// back by it for a reason other than room. The sentence is fixed, since no write of the
        /// authority's over a whole store is known to meet such a reason, and the page is measured
        /// whole with it.
        /// </summary>
        public const string NotTaken = "the store would not take the write as it stands";

        /// <summary>
        /// The line of a page that withholds a button, Create or Recreate, whose write the store
        /// would refuse or that would leave the store held back: the button and why, and where
        /// the store would be left full, what makes room: Start store again where the page offers
        /// it, since a start leaves room (§632), and otherwise that nothing on the page does, which
        /// names no command the tab does not hold. A compaction is never named: the write of
        /// either button compacts first past the store's line, `CompactActs.Planned`, so a store
        /// it would leave full is a store a compaction gives no room (`STORE.md` §643).
        /// </summary>
        /// <param name="offersStart">Whether the page offers Start store again beside the button.</param>
        internal static string Off(string button, string reason, bool offersStart)
        {
            return reason == AuthorityService.Full
                ? button + " is off: " + AuthorityService.Full + ". " + AuthorityService.RoomRemedy(offersStart)
                : button + " is off: " + NotTaken + ".";
        }

        /// <summary>
        /// The line of how full the store is, `STORE.md` §643, true of the store it is drawn over:
        /// the fuller of its two measures, in whole percent, `StoreRoom.Full`. Below the share at
        /// which the store compacts itself, `StoreRoom.CompactsAt`, that share and what a full store
        /// takes; where its names have reached it, that its next write compacts it first, in the
        /// place of the share, since that write takes it, `StoreRoom.CompactsFirst`; and where the
        /// items are the fuller and a compaction leaves them past that share, that instead,
        /// `StoreRoom.ItemsPast`. The Store page's headline over a store that is not full, and the
        /// Certificate Authority page's line from that share on.
        /// </summary>
        internal static string Fullness(StoreRoom room)
        {
            if (room.ItemsPast)
            {
                return "The store is " + Percent(room.ItemsFull) + " full in items; compacting leaves it past " + Percent(StoreRoom.CompactsAt) + ". " + FullCost;
            }

            return room.CompactsFirst
                ? "The store is " + Percent(room.Full) + " full; its next write compacts it first."
                : "The store is " + Percent(room.Full) + " full. It compacts itself at " + Percent(StoreRoom.CompactsAt)
                  + "; a full store " + FullCostTail;
        }

        /// <summary>
        /// States what a full store costs, at the end of <see cref="Fullness"/>, `STORE.md` §643
        /// and §656.
        /// </summary>
        internal const string FullCost = "A full store " + FullCostTail;

        /// <summary>
        /// States that a full store takes no write that needs room, which is true of a store that
        /// serves every read and refuses a pairing, a renewal and a certificate given up.
        /// </summary>
        private const string FullCostTail = "takes no write that needs room.";

        /// <summary>A share in whole percent, as the lines write it.</summary>
        private static string Percent(int share)
        {
            return share.ToString(CultureInfo.CurrentCulture) + "%";
        }

        /// <summary>
        /// The start of the line over a frozen store, `STORE.md` §643 and §656. The store refuses
        /// every write that needs room, for one more item or a longer `after`, a pairing, a renewal
        /// and a certificate given up among them. It takes a write that fits.
        /// </summary>
        public const string FullStart = "The store is full, and takes no write that needs room.";

        /// <summary>
        /// The line of a store that answers a client's write `frozen`, `CompactActs.Frozen`:
        /// <see cref="FullStart"/> and what gives it room, Start store again where the page offers
        /// it, and otherwise that nothing on the page does, as <see cref="Off"/> names it.
        /// </summary>
        internal static string FullLine(bool offersStart)
        {
            return FullStart + " " + AuthorityService.RoomRemedy(offersStart);
        }

        public static AuthorityDescription NoDatabase()
        {
            return new AuthorityDescription(NoDatabaseHeadline, null, null, false, false, false);
        }

        /// <summary>
        /// Describes this authority, given the records it admits and the gate's verdict on each
        /// before it looks at the dates.
        /// </summary>
        /// <remarks>
        /// The records are a parameter rather than an overload that defaults them away. Such an
        /// overload existed, and every caller that took it silently lost the client expiry
        /// warnings. This class was given records to prevent exactly that failure: a client that
        /// stops being admitted one morning without any warning. Null still means "not asked for",
        /// and now a caller has to write it down. The same goes for the reaches, where null counts
        /// every record.
        /// </remarks>
        /// <param name="reaches">
        /// The gate's verdict on each record before it looks at the dates, by admission key, as the
        /// clients page gets it. A record the gate refuses before its dates is left out of the
        /// expiry warnings, which exist to warn that a client is about to stop being admitted.
        /// </param>
        public static AuthorityDescription Of(
            AuthorityReading reading,
            AdmissionListing clients,
            IDictionary<string, ClientReach> reaches,
            DateTimeOffset now)
        {
            if (reading == null)
            {
                throw new ArgumentNullException(nameof(reading));
            }

            switch (reading.Presence)
            {
                case AuthorityPresence.None:
                    // A database that retired every authority it held is told apart from a
                    // database that never had an authority, since "no authority yet" sent the
                    // operator looking for a step they had missed rather than at what retired it.
                    // Nothing is offered to delete: no authority stands, and the records a
                    // retired store still holds are left by every write of the plugin's own
                    // because they name nothing a decision refuses, `STORE.md` §627.
                    return new AuthorityDescription(
                        reading.IsRetired ? RetiredHeadline : AbsentHeadline, null, Absence(reading), true, false, false);

                case AuthorityPresence.Damaged:
                    return new AuthorityDescription(
                        DamagedHeadline, null, Damage(reading), false, true, true);

                case AuthorityPresence.Undecided:
                    // Recreating and deleting both still do what their names promise: every one of
                    // the candidates is retired either way, so both are offered. Creating is not,
                    // because there is no absence to fill.
                    return new AuthorityDescription(
                        UndecidedHeadline, null, Undecided(reading), false, true, true)
                    {
                        CanChoose = true
                    };

                default:
                    return new AuthorityDescription(
                        PresentHeadline, FactsOf(reading), Warnings(reading, clients, reaches, now),
                        false, true, true, true);
            }
        }

        /// <summary>
        /// Describes a database that holds several authorities, and what to do about it.
        /// </summary>
        /// <remarks>
        /// The cause comes before the cost, because the state is surprising and nothing the
        /// operator did on this machine explains it: two copies of the file each made an authority
        /// of their own, and a merge brought both back. The cost is that nothing is served, which a
        /// client somewhere is already finding out.
        /// </remarks>
        private static IEnumerable<string> Undecided(AuthorityReading reading)
        {
            return new List<string> { UndecidedLine(reading.Candidates.Count) };
        }

        private static string UndecidedLine(int candidates)
        {
            return candidates.ToString(CultureInfo.InvariantCulture) +
                   " authorities were made separately in copies of this database that were later " +
                   "merged. Nothing is served until one of these authorities is kept: press " +
                   GateTab.ChooseButtonText + " below.";
        }

        /// <summary>
        /// The lines under a database that serves no authority. There are none where the database
        /// never had a store key, since it can hold no admission. After a retirement they report
        /// the retirement, and the records the database still holds as inert.
        /// </summary>
        private static IEnumerable<string> Absence(AuthorityReading reading)
        {
            var lines = new List<string>();
            if (!reading.IsRetired)
            {
                return lines;
            }

            lines.Add(RetiredLine);
            if (reading.ClientRecordCount > 0)
            {
                lines.Add(RecordsOnlyLine(reading.ClientRecordCount));
            }

            return lines;
        }

        private static string RecordsOnlyLine(int records)
        {
            return Records(records) +
                   " left without an authority to make sense of them, so every one of them is inert.";
        }

        /// <summary>
        /// Names the problems of an authority that will not read, and what they cost.
        /// </summary>
        /// <remarks>
        /// **The problems are cut, because one of them carries somebody else's exception message.**
        /// `AuthorityRecord.Read` composes it as
        /// `The authority could not be read: ` followed by whatever threw, and the length of that
        /// is not this plugin's to choose. The detail label has `AutoScroll` off like everything
        /// else on the tab, so an untrimmed one grew the page past it and pushed the three buttons
        /// out of reach with no way to scroll to them. The whole message is in the log.
        ///
        /// The two lines added under them are this plugin's own words at a length it chose, so
        /// they are not cut, and <see cref="LongestDescriptions"/> holds them whole by asking this
        /// for them.
        /// </remarks>
        private static IEnumerable<string> Damage(AuthorityReading reading)
        {
            var lines = new List<string>();
            foreach (var problem in reading.Problems)
            {
                lines.Add(Clipped.Message(problem));
            }

            lines.Add("Nothing is served while this is true. Recreating replaces it, and every client pairs again.");
            if (reading.ClientRecordCount > 0)
            {
                lines.Add(Records(reading.ClientRecordCount) + " would be removed with it.");
            }

            return lines;
        }

        /// <summary>
        /// The rows of the table, one name and one value at a time. A reader asking when this stops
        /// working should be answered by looking rather than by parsing a sentence.
        /// </summary>
        private static IEnumerable<Fact> FactsOf(AuthorityReading reading)
        {
            // Two rows. The tab is 449 by 314 and every row costs the same seventeen pixels, so the
            // table holds what an operator opens this tab to ask: which authority this is, and how
            // many records of programs it has let in, two for a program that renewed until it gives
            // the old certificate up, `docs/clients.md`. No date is among them. Nobody asks here
            // when the authority was created, and the authority and its host certificate are good
            // for a hundred years, so nobody asks when they end either, `CA.md` §219.
            return new List<Fact>
            {
                new Fact("Fingerprint", CertificateDigest.Shorten(reading.Material.AuthorityDigest)),
                new Fact("Admission records", Count(reading.ClientRecordCount))
            };
        }

        private static IEnumerable<string> Warnings(
            AuthorityReading reading,
            AdmissionListing clients,
            IDictionary<string, ClientReach> reaches,
            DateTimeOffset now)
        {
            // The admissions that admit, as the clients page lists its clients: an admission of
            // another authority, a certificate listed twice and a renewal that does not count
            // admit nobody, so none of them is a client about to stop being admitted.
            var warnings = new List<string>();
            Clients(
                warnings,
                clients == null
                    ? null
                    : clients.Records.Where(record => clients.StandingOf(record) == AdmissionStanding.Admitted).ToList(),
                reaches,
                now);
            Unreadable(warnings, clients, reading.ClientRecordCount);

            return OneLine(warnings);
        }

        /// <summary>
        /// One line however many there are, because this is the line that has to be read and
        /// separate sentences are a paragraph nobody reads.
        /// </summary>
        private static List<string> OneLine(List<string> warnings)
        {
            if (warnings.Count == 0)
            {
                return warnings;
            }

            return new List<string> { string.Join(" ", warnings.ToArray()) };
        }

        /// <summary>
        /// The longest the page can be under each headline, so that the tab is measured against
        /// what it will ever have to show rather than against what it happens to show today.
        /// </summary>
        /// <remarks>
        /// **Composed by what composes the page, and joined the way the page joins it.** This was
        /// one paragraph written out by hand, with a remark that `GateTabFitsTests` kept it in
        /// step. That test cannot do so: it measures what it is given, and with the paragraph cut
        /// to six characters every test stayed green. The paragraph held neither of the two lines
        /// `Damage` adds, mixed damage with warnings that are never on screen with it, and was
        /// joined with spaces where the page puts each detail on a line of its own. Now the page's
        /// own composer makes each text from the longest input it can be given, and
        /// <see cref="DetailText"/> joins them.
        ///
        /// **Only the choice of inputs that can arrive together is still written down**, each
        /// beside the code that decides it. `AuthorityRecord.LongestProblems` holds the problems
        /// one authority can be reported with at once. The warnings are chosen here: a listing that
        /// could not be made is reported in place of the records it could not read, so the longer
        /// of those two is taken rather than both.
        ///
        /// **The problem that ends in an exception's message is a cut one**, which is what bounds
        /// a damaged page at all: `Damage` cuts it at `Clipped.Limit`, and the message given here
        /// is long enough to be cut, in words of ordinary length so that it wraps the way a real
        /// one does.
        /// </remarks>
        public static IReadOnlyList<AuthorityDescription> LongestDescriptions()
        {
            var most = Counts.Max();

            List<string> damage;
            using (var damaged = AuthorityReading.Damaged(AuthorityRecord.LongestProblems(Thrown), most))
            {
                damage = Damage(damaged).ToList();
            }

            var warnings = new List<string>();
            warnings.Add(Longest(Expired));
            warnings.Add(Longest(clients => Expiring(clients, (int)LongestClientWarning.TotalDays)));
            warnings.Add(new[] { Longest(Unreadable), CouldNotList }.OrderByDescending(line => line.Length).First());

            // In the font the tab draws the values in until a dialog hands it another, since which
            // fingerprint is widest is a question about a font and nothing here has another to ask.
            // `AuthorityPanel.DrawLongestFacts` asks the font the tab really has.
            IReadOnlyList<Fact> facts;
            using (var values = new Font(Control.DefaultFont, FontStyle.Bold))
            {
                facts = LongestFacts(values);
            }

            // The line of how full the store is beside the longest warnings, at the fullest it
            // states either measure, and the store that holds the gate back, by each word, with the
            // longest reason a page shows.
            // And beside each page that offers Create or Recreate, the line that withholds it where
            // it shows, in the place of the line of how full the store is, whichever of the lines
            // is longer.
            // A page that offers Start store again beside Recreate names it in that line, and the
            // chooser's page and every page that offers Create offer no start. Over a store a
            // compaction gives no room the line of a full store takes the place of either.
            var fullest = LongestOf(Fullness(new StoreRoom(1, 2, StoreFormat.MaxItems)), Fullness(new StoreRoom(7941, 9999, 0)));
            var recreateRoom = LongestOf(fullest, Off(GateTab.RecreateButtonText, AuthorityService.Full, true), Off(GateTab.RecreateButtonText, NotTaken, true), FullLine(true));
            var chooserRoom = LongestOf(fullest, Off(GateTab.RecreateButtonText, AuthorityService.Full, false), Off(GateTab.RecreateButtonText, NotTaken, false), FullLine(false));
            var createRoom = LongestOf(fullest, Off(GateTab.CreateButtonText, AuthorityService.Full, false), Off(GateTab.CreateButtonText, NotTaken, false), FullLine(false));

            var present = OneLine(warnings);
            present.Add(recreateRoom);
            damage.Add(recreateRoom);

            return new List<AuthorityDescription>
            {
                new AuthorityDescription(DamagedHeadline, null, damage, false, true, true) { CanStartAgain = true },
                new AuthorityDescription(PresentHeadline, facts, present, false, true, true) { CanStartAgain = true },
                new AuthorityDescription(HeldBackHeadline(StoreWords.Outdated), null, new[] { HeldBackLine(StoreWords.Outdated), ReasonLine(Thrown), UpdateOrStartLine }, false, false, false) { CanStartAgain = true },
                new AuthorityDescription(HeldBackHeadline(StoreWords.Stopped), null, new[] { HeldBackLine(StoreWords.Stopped), ReasonLine(Thrown), SealLine }, false, false, false) { CanSeal = true, CanStartAgain = true },
                new AuthorityDescription(HeldBackHeadline(StoreWords.Stopped), null, new[] { HeldBackLine(StoreWords.Stopped), ReasonLine(Thrown), UnsealableLine(Thrown, true) }, false, false, false) { CanStartAgain = true },
                new AuthorityDescription(HeldBackHeadline(StoreWords.Split), null, new[] { HeldBackLine(StoreWords.Split), ReasonLine(Thrown), SplitLine }, false, false, false) { CanStartAgain = true },
                new AuthorityDescription(UnwritableHeadline, null, new[] { ReasonLine(Thrown) }, false, false, false),
                new AuthorityDescription(UndecidedHeadline, null, new[] { Longest(UndecidedLine), chooserRoom }, false, true, true)
                {
                    CanChoose = true
                },
                new AuthorityDescription(AbsentHeadline, null, new[] { createRoom }, true, false, false),
                new AuthorityDescription(RetiredHeadline, null, new[] { RetiredLine, Longest(RecordsOnlyLine), createRoom }, true, false, false)
            };
        }

        /// <summary>The longest of these lines, the first of them where several are as long.</summary>
        private static string LongestOf(params string[] lines)
        {
            return lines.OrderByDescending(line => line.Length).First();
        }

        /// <summary>
        /// Stands in for an exception's message where the longest page is composed.
        /// </summary>
        private const string Thrown =
            "the key set for this certificate is not available on this machine, and the profile it " +
            "would have been read from could not be loaded either. Ask whoever administers this computer.";

        /// <summary>
        /// Warns about the clients that are about to stop working. Nobody sees that coming
        /// otherwise: a client that expires simply stops being admitted one morning.
        /// </summary>
        /// <remarks>
        /// **Only records whose dates the gate would look at.** A record from another
        /// authority, a record issued for something other than a client, and a record not valid yet
        /// are refused before their end matters, and the clients page names them so. A warning that
        /// such a record expires within the month sent the operator off to pair a program again,
        /// although the clients page showed that it had never reached the database at all.
        ///
        /// **By client rather than by record**, which is the client key every record carries. A
        /// client that renewed keeps the record it renewed from until it gives that certificate
        /// up, and counting that record warned that a client was expiring, then that it had
        /// expired, while its renewed certificate had a year left. Each client is judged by the
        /// reaching record that ends last. By client key and not by name, since two programs
        /// that paired under one name are two clients, and judged by name the one ending first
        /// went unwarned about.
        /// </remarks>
        private static void Clients(
            ICollection<string> lines,
            IReadOnlyList<AdmissionRecord> records,
            IDictionary<string, ClientReach> reaches,
            DateTimeOffset now)
        {
            if (records == null || records.Count == 0)
            {
                return;
            }

            var expired = 0;
            var soon = 0;
            var latest = TimeSpan.Zero;

            foreach (var record in Newest(records, reaches))
            {
                using (var certificate = record.Certificate())
                {
                    // Through `CertificateValidity`, so the tab cannot call a client expired at an
                    // instant the gate is still serving it.
                    if (CertificateValidity.HasExpired(certificate, now))
                    {
                        expired++;
                        continue;
                    }

                    var left = CertificateValidity.RemainingOn(certificate, now);
                    if (left <= ClientWarning(certificate))
                    {
                        soon++;
                        latest = left > latest ? left : latest;
                    }
                }
            }

            // Short, because these share one line with each other and with the records that cannot
            // be read, and that line is the tallest thing the tab ever has to fit. An expired client
            // is refused, which is what expired means here and does not need stating twice.
            if (expired > 0)
            {
                lines.Add(Expired(expired));
            }

            if (soon > 0)
            {
                lines.Add(Expiring(soon, WholeDays(latest)));
            }
        }

        /// <summary>
        /// For each client, by its client key, the record that ends last among those whose dates
        /// the gate would look at.
        /// </summary>
        private static IEnumerable<AdmissionRecord> Newest(
            IReadOnlyList<AdmissionRecord> records, IDictionary<string, ClientReach> reaches)
        {
            var newest = new Dictionary<string, AdmissionRecord>(StringComparer.Ordinal);
            var ends = new Dictionary<string, DateTime>(StringComparer.Ordinal);

            foreach (var record in records)
            {
                ClientReach reach;
                if (reaches != null && reaches.TryGetValue(record.AdmissionKey, out reach)
                    && reach != ClientReach.Reaches)
                {
                    continue;
                }

                DateTime end;
                using (var certificate = record.Certificate())
                {
                    end = certificate.NotAfter.ToUniversalTime();
                }

                var client = record.ClientKey;
                DateTime known;
                if (!ends.TryGetValue(client, out known) || end > known)
                {
                    ends[client] = end;
                    newest[client] = record;
                }
            }

            return newest.Values;
        }

        /// <summary>
        /// The time from the first warning to this certificate's end: the last third of the
        /// certificate's own life, and never more than <see cref="LongestClientWarning"/>.
        /// </summary>
        /// <remarks>
        /// **Scaled to the certificate, because how long one lasts is the operator's pick from what
        /// the client asked, a day at the shortest.** A fixed thirty days warned about a week-long
        /// certificate from the moment it was issued, and a warning that is always there warns of
        /// nothing. A third is when ACME clients usually renew a ninety-day certificate, thirty
        /// days before its end, which is long enough to act on without being most of the
        /// certificate's life; the cap keeps a year-long certificate warned about thirty days
        /// ahead, as every client was when every one lasted a year.
        ///
        /// Over its life as issued, `notBefore` to `notAfter`, so the five minutes the issuer
        /// backdates by count too, and a certificate cut short at its authority's end is warned
        /// about over the life it has rather than the one the operator picked.
        /// </remarks>
        public static TimeSpan ClientWarning(X509Certificate2 certificate)
        {
            if (certificate == null)
            {
                throw new ArgumentNullException(nameof(certificate));
            }

            var life = certificate.NotAfter.ToUniversalTime() - certificate.NotBefore.ToUniversalTime();
            var third = TimeSpan.FromTicks(life.Ticks / 3);

            return third < LongestClientWarning ? third : LongestClientWarning;
        }

        /// <summary>A stretch of time as the days it falls within, and at least one.</summary>
        private static int WholeDays(TimeSpan left)
        {
            return Math.Max(1, (int)Math.Ceiling(left.TotalDays));
        }

        /// <summary>
        /// The records the table counts and the warnings could not look at.
        /// </summary>
        /// <remarks>
        /// Without this the tab counts one thing and warns about another: the fact is every stored
        /// key, and only the readable ones can be checked for expiry, so a damaged record made the
        /// two numbers disagree with nothing on screen to explain it. The client it belonged to is
        /// refused, which is the safe half, and this is the half an operator can act on. The
        /// sentence names the Clients page, because that page lists such a record by its key, with
        /// an X that takes it away. The record used to be listed nowhere, and the one way to be rid
        /// of it on this tab was to recreate the authority and have every client pair again.
        /// </remarks>
        private static void Unreadable(
            ICollection<string> lines, AdmissionListing clients, int stored)
        {
            if (clients == null)
            {
                return;
            }

            if (!clients.Complete)
            {
                // **The difference is not damage when the listing could not be made.** The count
                // and the records are two reads of the same store; if the one that produced
                // the records failed, every stored record looks unreadable, and the tab would tell
                // the operator that intact records admit nobody. That points at Recreate, which
                // destroys the authority and every record with it.
                lines.Add(CouldNotList);
                return;
            }

            if (clients.Records.Count >= stored)
            {
                return;
            }

            lines.Add(Unreadable(stored - clients.Records.Count));
        }

        /// <summary>Shown when the admission records could not be listed at all.</summary>
        private const string CouldNotList =
            "The admission records could not be read, so this says nothing about who is admitted.";

        private static string Expired(int clients)
        {
            return clients == 1 ? "One client has expired." : clients + " clients have expired.";
        }

        /// <summary>
        /// The clients warned about, and the days within which the last of them expires, which is
        /// never more than the thirty <see cref="LongestClientWarning"/> allows.
        /// </summary>
        private static string Expiring(int clients, int days)
        {
            return (clients == 1 ? "One client expires within " : clients + " clients expire within ")
                   + days.ToString(CultureInfo.InvariantCulture) + (days == 1 ? " day." : " days.");
        }

        /// <summary>
        /// The longest a counted line can be, which is not the line for any one count.
        /// `Expiring(1, 30)` spells "One client" and is a character longer than `Expiring(16, 30)`;
        /// a fourth digit is longer again. Measuring one representative count therefore
        /// under-measures twice, on a tab whose whole contract is that it never scrolls.
        /// </summary>
        private static readonly int[] Counts = { 1, 16, 9999 };

        private static string Longest(Func<int, string> line)
        {
            return Counts.Select(line).OrderByDescending(text => text.Length).First();
        }

        private static string Unreadable(int records)
        {
            return records == 1
                ? Records(records) + " cannot be read and admits nobody. The Clients page lists it."
                : Records(records) + " cannot be read and admit nobody. The Clients page lists them.";
        }

        /// <summary>The widest the table can be, in the font its values are drawn in.</summary>
        /// <remarks>
        /// **The fingerprint is sixteen of whichever hex digit is widest in that font.** A real
        /// fingerprint is the start of a random digest, so it can be all wide digits, and every
        /// digit once is narrower: in bold Microsoft Sans Serif, Segoe UI and Tahoma,
        /// `0123456789abcdef` measured 115 or 116 pixels where sixteen zeros measured 119. The
        /// widest digit depends on the font, so the font is asked, as `GateTabFitsTests` asks the
        /// invitation line's. The count shares the column and is narrower at any count.
        /// </remarks>
        // cspell:ignore Tahoma
        public static IReadOnlyList<Fact> LongestFacts(Font values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            // As long as a shortened digest is, asked of the shortening rather than written down.
            var length = CertificateDigest.Shorten(CertificateDigest.Of(Array.Empty<byte>())).Length;
            var widest = HexDigits.OrderByDescending(
                digit => TextRenderer.MeasureText(new string(digit, length), values).Width).First();

            return new List<Fact>
            {
                new Fact("Fingerprint", new string(widest, length)),
                new Fact("Admission records", "16")
            };
        }

        /// <summary>The digits a fingerprint is spelled in, as `Hex` writes them.</summary>
        private const string HexDigits = "0123456789abcdef";

        /// <summary>The count on its own, for the table, where the noun is the column heading.</summary>
        private static string Count(int count)
        {
            return count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The count with its noun, for the sentences, where there is no heading.</summary>
        private static string Records(int count)
        {
            return count == 1 ? "One admission record" : count + " admission records";
        }

    }
}
