using System;
using System.Collections.Generic;
using KeePassGate.Acl;

namespace KeePassGate.Vault
{
    /// <summary>
    /// A group, as the API answers about one.
    /// </summary>
    /// <remarks>
    /// Carries its own <see cref="Node"/> rather than leaving the caller to look one up, so the
    /// thing being described and the thing being authorized cannot come apart. That matters most
    /// where a handler filters a list: it asks about the node it is holding, not about a node it
    /// fetched again by name.
    /// </remarks>
    public sealed class VaultGroup
    {
        public VaultGroup(
            string uuid, string name, string notes, string parent,
            DateTimeOffset created, DateTimeOffset modified, IAclNode node)
        {
            Uuid = uuid;
            Name = name;
            Notes = notes;
            Parent = parent;
            Created = created;
            Modified = modified;
            Node = node;
        }

        /// <summary>Uppercase hex, as KeePass's `PwUuid.ToHexString` writes a UUID.</summary>
        public string Uuid { get; private set; }

        public string Name { get; private set; }

        public string Notes { get; private set; }

        /// <summary>The group above, or null at the root.</summary>
        public string Parent { get; private set; }

        public DateTimeOffset Created { get; private set; }

        public DateTimeOffset Modified { get; private set; }

        /// <summary>
        /// The node the rules are asked about when a request is about this group.
        /// </summary>
        public IAclNode Node { get; private set; }
    }

    /// <summary>An entry, without its fields, which are asked for separately.</summary>
    public sealed class VaultEntry
    {
        private Func<string> _readTitle;
        private Func<string> _readUrl;
        private string _title;
        private string _url;

        /// <summary>An entry whose title and URL are already in hand.</summary>
        public VaultEntry(
            string uuid, string group, string title, string url,
            DateTimeOffset created, DateTimeOffset modified, IAclNode node,
            bool titleProtected, bool urlProtected, DateTimeOffset? expires, VaultIcon icon = null)
            : this(uuid, group, (Func<string>)null, null, created, modified, node, titleProtected, urlProtected, expires, icon)
        {
            _title = title;
            _url = url;
        }

        /// <summary>
        /// An entry whose title and URL are read when they are first asked for, and not at all
        /// when nothing asks.
        /// </summary>
        /// <param name="title">Reads the title, or null for a description holding none.</param>
        /// <param name="url">Reads the URL, or null for a description holding none.</param>
        /// <param name="icon">The icon, or null for a listing, which shows none.</param>
        public VaultEntry(
            string uuid, string group, Func<string> title, Func<string> url,
            DateTimeOffset created, DateTimeOffset modified, IAclNode node,
            bool titleProtected, bool urlProtected, DateTimeOffset? expires, VaultIcon icon = null)
        {
            Uuid = uuid;
            Group = group;
            _readTitle = title;
            _readUrl = url;
            Created = created;
            Modified = modified;
            Node = node;
            TitleProtected = titleProtected;
            UrlProtected = urlProtected;
            Expires = expires;
            Icon = icon;
        }

        public string Uuid { get; private set; }

        /// <summary>The group holding it.</summary>
        public string Group { get; private set; }

        /// <summary>
        /// The entry's title, which a listing shows beside its identifier.
        /// </summary>
        /// <remarks>
        /// A title and a URL are what make a list usable at all, and granting `list` is how an
        /// operator says they may be seen. Everything else an entry holds needs `read`.
        ///
        /// Either of them can be protected, and then `list` is not enough on its own:
        /// <see cref="TitleProtected"/> and <see cref="UrlProtected"/> show which are, and the
        /// handler withholds those without the `protected` switch, as the read route does.
        ///
        /// **Null, both of them, in the description a view carries**, <see cref="VaultEntryView"/>:
        /// a view holds a string only as one of its fields, where the caller's sight decides
        /// whether the value is there, and reads neither to be built.
        ///
        /// **Read when first asked for, and kept.** An entry is described to find the node the
        /// rules are asked about, for every request about it and every change to it, and for
        /// every entry a listing walks, and only a listing that shows a title or a URL asks
        /// for it. Read as the description is made, a protected title was decoded for a
        /// caller it is withheld from and for a request that serves no title at all.
        /// </remarks>
        public string Title
        {
            get
            {
                if (_readTitle != null)
                {
                    _title = _readTitle();
                    _readTitle = null;
                }

                return _title;
            }
        }

        /// <summary>The entry's URL, read as <see cref="Title"/> is.</summary>
        public string Url
        {
            get
            {
                if (_readUrl != null)
                {
                    _url = _readUrl();
                    _readUrl = null;
                }

                return _url;
            }
        }

        /// <summary>Whether the title is protected.</summary>
        /// <remarks>
        /// True when the string's own flag or the database's `MemoryProtection` protects it, which
        /// is what the write side has always asked. A standard string stored unflagged in a
        /// database that protects the name is still a secret, and reading only the flag handed it
        /// to a listing that `read` without the `protected` scope refused. Two flags rather than a
        /// list of names, so that nothing above the vault has to know what a field is called in
        /// KeePass.
        /// </remarks>
        public bool TitleProtected { get; private set; }

        /// <summary>Whether the entry protects its URL.</summary>
        public bool UrlProtected { get; private set; }

        public DateTimeOffset Created { get; private set; }

        public DateTimeOffset Modified { get; private set; }

        /// <summary>When the entry expires, or null when it does not.</summary>
        /// <remarks>
        /// KeePass keeps two things, whether an entry expires and when, and keeps the moment while
        /// the entry does not expire as well. One value here, null for an entry that does not
        /// expire, so that nothing above the vault can read a moment that is not in force. `read`
        /// answers it, and a listing asked to leave expired entries out judges it against the
        /// gate's clock.
        /// </remarks>
        public DateTimeOffset? Expires { get; private set; }

        /// <summary>The icon, as a read answers it, or null in the description a listing is made from.</summary>
        public VaultIcon Icon { get; private set; }

        public IAclNode Node { get; private set; }
    }

    /// <summary>
    /// The node a change found where the change is to be made, as the node stands inside the
    /// change's own turn. The rules are asked about this node.
    /// </summary>
    /// <remarks>
    /// The entry for a change to an entry or to anything inside it, the group for a change to a
    /// group, and the group that would hold it for a group or an entry being created: the node
    /// the routing table has the router ask about, found again by the write itself.
    ///
    /// **A view asks with the same thing**, the entry it is about to be taken of, so that what
    /// a caller may read is answered about the entry as the read finds it:
    /// <see cref="IVault.View"/>. A view names no string, so <see cref="Guarded"/> is false
    /// for it: how far a caller may read is asked whatever the entry holds.
    /// </remarks>
    public sealed class VaultFound
    {
        public VaultFound(VaultGroup group)
        {
            if (group == null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            Group = group;
        }

        public VaultFound(VaultEntry entry, bool guarded)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            Entry = entry;
            Guarded = guarded;
        }

        private VaultFound()
        {
        }

        /// <summary>No node: what the change names went before its turn came.</summary>
        public static VaultFound Nothing
        {
            get { return new VaultFound(); }
        }

        /// <summary>
        /// The same group, as the group a new entry would be made in.
        /// </summary>
        /// <param name="guarded">Whether a string the entry would be made with is protected.</param>
        public static VaultFound Holding(VaultGroup group, bool guarded)
        {
            return new VaultFound(group) { Guarded = guarded };
        }

        /// <summary>
        /// An entry found for a change of the string its path names, an update of that string or
        /// its removal, with whether the change is answered as naming a string the entry lacks.
        /// </summary>
        /// <param name="guarded">Whether the string is protected.</param>
        /// <param name="absent"><see cref="Absent"/>.</param>
        public static VaultFound Naming(VaultEntry entry, bool guarded, bool absent)
        {
            return new VaultFound(entry, guarded) { Absent = absent };
        }

        /// <summary>The group, or null when an entry was found.</summary>
        public VaultGroup Group { get; private set; }

        /// <summary>The entry, or null when a group was found.</summary>
        public VaultEntry Entry { get; private set; }

        /// <summary>
        /// Whether the change sets or takes away a string that is protected, by the database for
        /// what it is called or by the flag the string itself carries. False for a change that
        /// touches no string, and for a view.
        /// </summary>
        public bool Guarded { get; private set; }

        /// <summary>
        /// Whether the change names in its path a string the entry does not hold, which it answers
        /// as nothing there once its questions let it through. True for every name of the
        /// plugin's store, which no entry holds for a route. False for every other change, and
        /// for a view.
        /// </summary>
        /// <remarks>
        /// Told to the questions so that the answer pays the refusal's turn wherever the rules
        /// would refuse a protected string there: such a string is answered alike, and the two
        /// are paced alike, `DESIGN.md` §120. Nothing about the answer depends on it.
        /// </remarks>
        public bool Absent { get; private set; }

        /// <summary>The node the rules are asked about, or null where the change found none.</summary>
        public IAclNode Node
        {
            get { return Entry != null ? Entry.Node : Group == null ? null : Group.Node; }
        }
    }

    /// <summary>
    /// The questions a change asks about its caller once it has found its node, inside its own
    /// turn: whether the change may be made at all, and what it does about the node's tag.
    /// </summary>
    /// <remarks>
    /// **A change is decided where it is made.** A request waits for its turn on KeePass's thread,
    /// and whatever was decided before the wait was decided about a database the operator went on
    /// editing: a string marked protected, a rule taken away, an entry moved under a group that
    /// refuses. So the vault is handed the questions instead of their answers, and asks them of
    /// the node it found, in the turn the change is made in, where nothing else moves.
    ///
    /// **Asked before anything else is answered about the node.** A caller the rules refuse is
    /// told nothing of a name already taken, a dialog open on the entry or a tag that no longer
    /// matches, since each of those is a fact about a node it may not reach.
    ///
    /// **The caller's sight is asked for twice**, of the node as the change found it, for the
    /// request's `If-Match`, and of the node as the change left it, for the tag in the answer: a
    /// change that makes a string protected leaves a view its own caller reads less of, and the tag
    /// in the answer is of the view after. A tag is taken of what its caller may read and handed to
    /// every caller holding `read`, which is what keeps a tag from telling a client anything about
    /// a value its rule does not let it read, `API.md` §410. This reverses the rule that only a
    /// caller whose one rule read the whole node was handed a tag, the operator's ruling of
    /// 2026-11-10.
    ///
    /// **One answer for the tag and for the skip.** Whether an update that would change
    /// nothing is skipped is decided by whether the caller may read what the change names,
    /// <see cref="VaultEntryView.Reads"/>, and that is read off the view the tag is taken of,
    /// so the two cannot come to disagree about what the caller reads.
    ///
    /// **A change handed no questions is refused**, as is a change whose questions are answered
    /// by nobody, so a caller that forgets the rules does not compile into a write that ignores
    /// them.
    /// </remarks>
    public sealed class VaultAsking
    {
        private readonly Func<VaultFound, bool> _allowed;
        private readonly Func<VaultFound, VaultSight> _sight;
        private readonly VaultPrecondition _precondition;
        private readonly bool _answers;
        private readonly Func<VaultFound, bool> _field;

        /// <summary>The questions one change asks, each of the node the change finds.</summary>
        /// <param name="allowed">Whether the caller may make this change to what was found.</param>
        /// <param name="sight">
        /// Answers how far the caller may read into what was found, or null for a caller that may
        /// read nothing, which deals in no tag. For a group, whether the caller holds `read` is the
        /// whole of the answer.
        /// </param>
        /// <param name="precondition">The condition `If-Match` sets on the node, or null.</param>
        /// <param name="answers">Whether the answer carries the tag the change leaves.</param>
        /// <param name="field">
        /// Whether the caller may change the string a route naming that string names, asked of
        /// the entry the change found once <paramref name="allowed"/> has let it through, or null
        /// for a change that asks nothing of the kind: <see cref="AllowsField"/>.
        /// </param>
        public VaultAsking(
            Func<VaultFound, bool> allowed,
            Func<VaultFound, VaultSight> sight,
            VaultPrecondition precondition,
            bool answers,
            Func<VaultFound, bool> field = null)
        {
            _allowed = allowed;
            _sight = sight;
            _precondition = precondition;
            _answers = answers;
            _field = field;
        }

        /// <summary>Whether the change may be made to what it found.</summary>
        public bool Allows(VaultFound found)
        {
            return _allowed != null && found != null && _allowed(found);
        }

        /// <summary>
        /// Whether the change may be made to the string it names, once it may be made to the entry
        /// holding it.
        /// </summary>
        /// <remarks>
        /// **A question of its own because its refusal reads as a part and not as a node.** The
        /// two routes naming a string to change or take away ask here whether the string is a
        /// protected value the caller may not set or take away, and a refusal is answered as a
        /// string the entry does not carry, <see cref="VaultWrite.Lacks"/>: a refusal that read
        /// differently from that absence would tell a caller which names hold a secret, and the
        /// caller reached the entry, so answering it as the entry not reached would be a
        /// different answer from the absence beside it. A change naming no string in its path asks
        /// its question inside <see cref="Allows"/>, and its refusal is the node's.
        ///
        /// **True for a change handed no such question**, since <see cref="Allows"/> is what a
        /// change with no questions is refused by.
        /// </remarks>
        public bool AllowsField(VaultFound found)
        {
            return _field == null || (found != null && _field(found));
        }

        /// <summary>
        /// Decides what the change does about the tag of the node as it stands, and how far its
        /// caller may read there. Asked once of the node the change found, and again of the node
        /// the change left.
        /// </summary>
        /// <remarks>
        /// **The sight is asked once per asking**, and the precondition, the tag in the answer
        /// and, through the view taken with it, the skip are all read off that answer. A
        /// question nobody answers is <see cref="VaultSight.Least"/>, which reads nothing and is
        /// handed no tag.
        ///
        /// **A caller that is handed no tag has its `If-Match` failed rather than ignored.**
        /// Ignoring it would make the write unconditional, which is the one thing a client
        /// sending a precondition did not ask for. Failed where the vault asks it, so that a
        /// node gone, taken or busy is still answered first, as RFC 9110 section 13.2.1 orders
        /// it.
        /// </remarks>
        public VaultTagging Tagging(VaultFound found)
        {
            // Nothing found is nothing in sight: no tag, a condition nothing meets, and nothing
            // its caller reads.
            var sight = found == null || _sight == null ? null : _sight(found);
            sight = sight ?? VaultSight.Least;

            var precondition = _precondition;
            if (!sight.Reads && precondition != null)
            {
                precondition = VaultPrecondition.Withheld();
            }

            return new VaultTagging(precondition, sight.Reads && _answers, sight);
        }
    }

    /// <summary>
    /// The decisions about one change, taken for its caller and for the node as it stands at one
    /// moment: whether the change is made only while the node still holds what `If-Match` named,
    /// whether it answers with the tag it leaves, and how far its caller may read. Both tags are
    /// taken of the caller's view, and the same view decides whether the caller reads the values
    /// the change names.
    /// </summary>
    /// <remarks>
    /// Answered by <see cref="VaultAsking.Tagging"/> inside the change's turn, never handed in
    /// from outside it, so every part is decided from who is asking about the node as it is.
    /// A field or an attachment created answers with its entry's tag; a group or an entry
    /// created does not, since its request is sent to a collection and declares no `If-Match`,
    /// `API.md` §410.
    /// </remarks>
    public sealed class VaultTagging
    {
        public VaultTagging(VaultPrecondition precondition, bool answers, VaultSight sight)
        {
            Precondition = precondition;
            Answers = answers;
            Sight = sight ?? VaultSight.Least;
        }

        /// <summary>The condition `If-Match` sets on the node, or null when it sets none.</summary>
        public VaultPrecondition Precondition { get; private set; }

        /// <summary>Whether the answer carries the tag the change left.</summary>
        public bool Answers { get; private set; }

        /// <summary>
        /// The caller's sight of the node as it stands, never null: the sight an entry's tag is
        /// taken with, for the precondition and for the answer alike.
        /// </summary>
        /// <remarks>
        /// The tag a change is asked against and the tag it answers with are the tags of the
        /// caller's own view, the tag every read route hands the same caller, `API.md` §410. A
        /// sight that does not read has no tag, so its caller is handed none and its `If-Match`
        /// fails.
        ///
        /// **And the sight the skip is decided with.** Whether an update that would change
        /// nothing is skipped is whether the view taken with this sight holds every value the
        /// update names, <see cref="VaultEntryView.Reads"/>, and for a group, which has no
        /// view, whether this sight reads.
        /// </remarks>
        public VaultSight Sight { get; private set; }
    }

    /// <summary>The outcome of a change, and whether it is worth trying again.</summary>
    /// <remarks>
    /// Pairing's answers with those a change to a named node can have and an admission
    /// record cannot: a create's identifier, a conflict, a node that is not there, a part an
    /// entry does not carry, and a node that no longer holds what `If-Match` named. `Busy` is told
    /// apart from a failure because a dialog open on the node will not be open forever, and a
    /// client that knows the difference can wait instead of giving up.
    ///
    /// **The refusals are told apart from this plugin failing**, which is what `IsFailed`,
    /// `IsUnsaved` and `IsUnverified` are for. Everything else here is an answer about the
    /// request; those three are an answer about the gate, and a caller acts on them differently.
    /// </remarks>
    public sealed class VaultWrite
    {
        private VaultWrite(bool ok, bool busy, bool conflict, string uuid, string reason)
        {
            Ok = ok;
            IsBusy = busy;
            IsConflict = conflict;
            Uuid = uuid;
            Reason = reason ?? string.Empty;
        }

        public bool Ok { get; private set; }

        /// <summary>Try again shortly: a dialog is open on it, or another write holds the lock.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>The change conflicts with what the database already holds.</summary>
        public bool IsConflict { get; private set; }

        /// <summary>
        /// A conflict of one kind: the identifier the create key gives is taken already, which on
        /// a try after the first means an earlier try of the create landed.
        /// </summary>
        /// <remarks>
        /// **Told apart from every other conflict**, because the two ask opposite things of the
        /// client that sent the create. Any other conflict on a create is a body that can never be
        /// made, and this is a try of a create that landed before, `API.md` §413, which is what a
        /// client sending again a create whose answer never reached it is asking about.
        /// </remarks>
        public bool IsAlreadyCreated { get; private set; }

        /// <summary>
        /// A conflict of another kind: the icon the request names is not in the database, or several
        /// have the name, `openapi.yaml` §517.
        /// </summary>
        public bool IsNoIcon { get; private set; }

        /// <summary>
        /// The change was made and did not reach the disk.
        /// </summary>
        /// <remarks>
        /// Its own state because it is none of the others. It is not a refusal, not a conflict and
        /// not an absence, and answering it as any of those tells a caller something untrue about
        /// its own request: `Failed` and `Missing` are the same triple, so a save that never
        /// reached the disk came back as "no such route" and a client retrying that made a second
        /// entry beside the first.
        /// </remarks>
        public bool IsUnsaved { get; private set; }

        /// <summary>
        /// The change was made, and after its save the file does not hold what KeePass last read or
        /// wrote.
        /// </summary>
        /// <remarks>
        /// Its own state rather than <see cref="IsUnsaved"/>, because the two mean opposite things
        /// about what is left behind. That one is a change that never reached the disk and has
        /// been taken back out, so a retry cannot duplicate anything. This one is a change that
        /// was written to a file which then disagreed with what was written, and nothing knows
        /// which of the two the file holds: it is not taken back out, and a retry may well make a
        /// second copy. A caller cannot be told to treat them alike.
        /// </remarks>
        public bool IsUnverified { get; private set; }

        /// <summary>
        /// The change could not be attempted, and not because of anything the client sent.
        /// </summary>
        /// <remarks>
        /// Its own state for the reason <see cref="IsUnsaved"/> has one, and it is the other half
        /// of the same mistake: `Failed` and `Missing` were the same triple, so a database that
        /// closed under a request, a change KeePass answered with an error, and a vault that
        /// decided nothing all came back as `404 no such route`. That answer means the request had
        /// nowhere to go. It is right for a node the rules refuse and for a node that is not there,
        /// which are answered alike on purpose; a failure here is neither of them, and reporting it
        /// as one sent a caller looking at its own identifiers for a fault that was on this side.
        ///
        /// **A call breaking what `IVault` asks of its caller is answered this way as well**, which
        /// is an empty name for a new group, field or attachment, or <see cref="VaultExpiry.Auto"/>
        /// for an entry that exists already. The routing table's lengths keep the first from every
        /// client and the handler refuses the second, so only a defect above the vault can send
        /// either, and a failure on this side is exactly what that is.
        /// </remarks>
        public bool IsFailed { get; private set; }

        /// <summary>
        /// The node did not hold what the request's `If-Match` required, so nothing was changed.
        /// </summary>
        /// <remarks>
        /// A refusal about the request, answered `412`, and decided under the writer's lock, on
        /// KeePass's thread, against the node as the change would have found it: a precondition
        /// checked on a connection thread before the write could be overtaken by a write landing in
        /// between, which is the lost update the precondition is there to prevent.
        /// </remarks>
        public bool IsPreconditionFailed { get; private set; }

        /// <summary>
        /// The word the write met the database with, or null: the word the plugin's store holds
        /// the gate back with, `STORE.md` §656, or `undecided` where several authorities stand,
        /// the connection's own among them, answered under `503` as a connection is, with nothing
        /// changed.
        /// </summary>
        public string Word { get; private set; }

        /// <summary>
        /// The kind of part the change named inside an entry it reached and did not find there,
        /// or null for every other answer.
        /// </summary>
        /// <remarks>
        /// **Told apart from <see cref="Missing"/> and <see cref="Refused"/>**, which are about the
        /// node and are answered alike, so that a caller the rules let reach the entry learns that
        /// the entry is there and the part is not, `openapi.yaml` §515. A caller that may reach
        /// the entry learns nothing by it that the entry's own routes do not already show it.
        /// </remarks>
        public VaultPart? Lacking { get; private set; }

        /// <summary>The identifier or the name of what was created, when something was.</summary>
        public string Uuid { get; private set; }

        /// <summary>
        /// The tag of the node the request was about as the change left it, when the write was
        /// asked for it, and null otherwise.
        /// </summary>
        /// <remarks>
        /// Asked for through <see cref="VaultTagging.Answers"/>, by a caller that may be handed the
        /// node's tag, and never given for a group or an entry removed, which leaves nothing to
        /// tag, or one created, whose request was sent to a collection. Taken where the change was
        /// made, before the save, so that it is the tag of exactly what was written.
        /// </remarks>
        public string Tag { get; private set; }

        /// <summary>
        /// Whether the picture the request named was stored under that name, and null where the
        /// request named no picture.
        /// </summary>
        public bool? IconNameStored { get; private set; }

        /// <summary>
        /// The reason for this outcome, for the operator: `KdbxVault` writes it to the log when a
        /// change is refused. Never sent to a caller, who is told the kind of refusal and nothing
        /// more.
        /// </summary>
        public string Reason { get; private set; }

        public static VaultWrite Done(string tag = null, bool? iconNameStored = null)
        {
            return new VaultWrite(true, false, false, null, null) { Tag = tag, IconNameStored = iconNameStored };
        }

        public static VaultWrite Created(string uuid, string tag = null, bool? iconNameStored = null)
        {
            return new VaultWrite(true, false, false, uuid, null) { Tag = tag, IconNameStored = iconNameStored };
        }

        /// <summary>The node did not meet what `If-Match` asked, and nothing was changed.</summary>
        /// <param name="precondition">
        /// The precondition that failed, whose <see cref="VaultPrecondition.Refusal"/> is the
        /// reason.
        /// </param>
        public static VaultWrite PreconditionFailed(VaultPrecondition precondition)
        {
            if (precondition == null)
            {
                throw new ArgumentNullException(nameof(precondition));
            }

            return new VaultWrite(false, false, false, null, precondition.Refusal)
            {
                IsPreconditionFailed = true,
            };
        }

        public static VaultWrite Busy(string reason)
        {
            return new VaultWrite(false, true, false, null, reason);
        }

        /// <summary>
        /// The database is answered this word as a connection is, `STORE.md` §656, the store's
        /// word or `undecided` where several authorities stand, the connection's own among them,
        /// and nothing was changed.
        /// </summary>
        public static VaultWrite Unavailable(string word)
        {
            return new VaultWrite(false, false, false, null, "the database is answered " + word) { Word = word };
        }

        public static VaultWrite Conflict(string reason)
        {
            return new VaultWrite(false, false, true, null, reason);
        }

        /// <summary>
        /// The identifier a create key gives is held already, or was held by a node deleted for
        /// good, and nothing was made.
        /// </summary>
        public static VaultWrite AlreadyCreated(string reason)
        {
            return new VaultWrite(false, false, true, null, reason) { IsAlreadyCreated = true };
        }

        /// <summary>The database holds no such icon, or several of the name, and nothing was changed.</summary>
        /// <remarks>
        /// One reason for both, for the log as for the client, since a name a client guesses is not
        /// worth telling apart.
        /// </remarks>
        public static VaultWrite NoIcon()
        {
            return new VaultWrite(false, false, true, null, "the database holds no custom icon the request names, or several of that name")
            {
                IsNoIcon = true,
            };
        }

        /// <summary>Nothing was changed, because this plugin could not change it.</summary>
        public static VaultWrite Failed(string reason)
        {
            return new VaultWrite(false, false, false, null, reason) { IsFailed = true };
        }

        /// <summary>Made, not saved, and taken back out: the database is as it was.</summary>
        public static VaultWrite Unsaved(string reason)
        {
            return new VaultWrite(false, false, false, null, reason) { IsUnsaved = true };
        }

        /// <summary>Saved, and the file does not hold what was written to it.</summary>
        public static VaultWrite Unverified(string reason)
        {
            return new VaultWrite(false, false, false, null, reason) { IsUnverified = true };
        }

        /// <summary>
        /// A node that is not there, which every route answers as it answers a node the rules
        /// refuse. A part an entry does not carry is <see cref="Lacks"/>.
        /// </summary>
        public static VaultWrite Missing()
        {
            return new VaultWrite(false, false, false, null, "there is nothing there");
        }

        /// <summary>
        /// The entry is there and the change may be made to it, and no part of that name is there
        /// for the change.
        /// </summary>
        /// <remarks>
        /// The field kind covers a field the entry does not carry, a string whose name begins
        /// `KPG.`, which is the plugin's own and no part of any entry a route serves, `STORE.md`
        /// §633, and a protected string the caller may not set
        /// or take away, <see cref="VaultAsking.AllowsField"/>. The attachment kind covers an
        /// attachment the entry does not carry.
        /// </remarks>
        public static VaultWrite Lacks(VaultPart part)
        {
            var reason = "no such " + Named(part) + " is there for this change";
            return new VaultWrite(false, false, false, null, reason) { Lacking = part };
        }

        private static string Named(VaultPart part)
        {
            return part == VaultPart.Attachment ? "attachment" : "field";
        }

        /// <summary>
        /// The rules refuse the change, asked inside its own turn. Answered as a node that is not
        /// there is, since telling the two apart would let a client map a database by asking.
        /// </summary>
        public static VaultWrite Refused()
        {
            return new VaultWrite(false, false, false, null, "the rules refuse it");
        }
    }

    /// <summary>
    /// A custom field an entry is made with: its name, its value, and whether the request marks
    /// it protected.
    /// </summary>
    /// <remarks>
    /// **The arguments of `CreateField` for one field, gathered so that an entry can take
    /// several.** A name the database protects is stored protected whichever way
    /// <see cref="IsProtected"/> is, as <see cref="IVault.CreateField"/> stores it, and that is
    /// settled inside the change.
    /// </remarks>
    public sealed class VaultNewField
    {
        public VaultNewField(string name, string value, bool isProtected)
        {
            Name = name;
            Value = value;
            IsProtected = isProtected;
        }

        /// <summary>The name, as the request spelled it.</summary>
        public string Name { get; private set; }

        /// <summary>The value, as the request spelled it.</summary>
        public string Value { get; private set; }

        /// <summary>Whether the request marks the value protected.</summary>
        public bool IsProtected { get; private set; }
    }

    /// <summary>
    /// A part of an entry a route names: a string it holds, or an attachment it holds.
    /// </summary>
    public enum VaultPart
    {
        Field,
        Attachment,
    }

    /// <summary>The expiry a create or an update asks for.</summary>
    /// <remarks>
    /// **Null wherever one is taken means the request named none**, which a create reads as an
    /// entry that does not expire and an update as the expiry the entry already has: an absent
    /// member means the same on those two routes as it does for every other member of their bodies.
    ///
    /// The three values are the three things a request can ask for. `openapi.yaml` §506 states how
    /// each is spelled on the wire and why `auto` is a create's alone.
    /// </remarks>
    public sealed class VaultExpiry
    {
        private VaultExpiry(DateTimeOffset? when, bool auto)
        {
            When = when;
            IsAuto = auto;
        }

        /// <summary>
        /// The entry does not expire, and one that did stops: KeePass's `Expires` is cleared and
        /// its `ExpiryTime` left as it was, which is what KeePass's own entry dialog does.
        /// </summary>
        public static readonly VaultExpiry Never = new VaultExpiry(null, false);

        /// <summary>
        /// Whatever expiry KeePass's options give every new entry, applied where KeePass's own Add
        /// Entry applies it, and none where it applies none.
        /// </summary>
        /// <remarks>
        /// A create's alone. An entry that exists already has an expiry, or has none, because
        /// somebody decided so, and an update asking for this would be asking KeePass's options to
        /// decide it over again.
        /// </remarks>
        public static readonly VaultExpiry Auto = new VaultExpiry(null, true);

        /// <summary>When the entry expires, or null for <see cref="Never"/> and <see cref="Auto"/>.</summary>
        public DateTimeOffset? When { get; private set; }

        /// <summary>Whether this is <see cref="Auto"/>.</summary>
        public bool IsAuto { get; private set; }

        /// <summary>An entry that expires at this moment.</summary>
        public static VaultExpiry At(DateTimeOffset when)
        {
            return new VaultExpiry(when, false);
        }
    }
}
