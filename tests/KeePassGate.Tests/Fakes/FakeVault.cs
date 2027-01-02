using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using KeePassGate.Pipeline;
using KeePassGate.Vault;

namespace KeePassGate.Tests.Fakes
{
    /// <summary>
    /// A database in a dictionary, so the API's handlers can be driven without a password manager.
    /// </summary>
    /// <remarks>
    /// This fake is the whole reason `IVault` is a seam. With it, a test decides in a few lines
    /// what the handlers do to a tree, what they answer about it and what they refuse.
    /// `KdbxVaultTests` runs the same operations against a real KDBX4, and asks whether the real
    /// vault holds to what is decided here.
    ///
    /// The nodes it hands out are `TestNode`s wired into the same shape as the tree, so a rule
    /// put at a group really does reach the entries under it.
    /// </remarks>
    internal sealed class FakeVault : IVault
    {
        /// <summary>The five strings every entry KeePass makes holds.</summary>
        private static readonly string[] Standard = { "Title", "UserName", "Password", "URL", "Notes" };

        private readonly Dictionary<string, Node> _groups = new Dictionary<string, Node>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Kept> _entries = new Dictionary<string, Kept>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The identifiers of the nodes removed, which the real vault finds among the database's
        /// deleted objects, in either case, as KeePass reads an identifier in either.
        /// </summary>
        private readonly HashSet<string> _deleted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Held for the whole of a change, as KeePass's thread and the writer's lock hold the real
        /// vault's, so that two changes from two threads take their turns in sequence.
        /// </summary>
        private readonly object _turn = new object();

        private readonly Node _root;

        private int _next;
        private string _writeBlocked;
        private int _lookupsBefore;
        private Action _then;
        private Action _waiting;
        private int _held;
        private int _changing;
        private bool _open = true;

        public FakeVault()
        {
            // Every node of the tree is a child of this root, and tells the count of what is asked
            // with nothing held of each walk up the rules made from it.
            _root = new Node(Identifier(), "Invented", string.Empty, null, TestNode.Root("root", Asked));
            _groups[_root.Uuid] = _root;
        }

        /// <summary>Set to refuse every change, the way a locked or busy database does.</summary>
        /// <remarks>A database <see cref="Lock"/> has locked refuses every change whatever is set
        /// here, with the reason the real vault gives. Asked of the vault, it is counted as every
        /// way of asking the vault is, <see cref="LooseLookups"/>.</remarks>
        public string WriteBlocked
        {
            get
            {
                Asked();
                return Blocked;
            }

            set
            {
                _writeBlocked = value;
            }
        }

        /// <summary>
        /// Whether the database is open, which it is until <see cref="Lock"/>, counted as every way
        /// of asking the vault is.
        /// </summary>
        public bool IsOpen
        {
            get
            {
                Asked();
                return _open;
            }
        }

        /// <summary>
        /// Locks the database, as KeePass's lock or File, Close does a real one: every lookup finds
        /// nothing from then on, and every change is refused the way a closed database refuses it.
        /// </summary>
        public void Lock()
        {
            _open = false;
        }

        /// <summary>
        /// The reason a change is refused before it is attempted, read by the fake itself.
        /// </summary>
        private string Blocked
        {
            get { return _open ? _writeBlocked : "the database is not open"; }
        }

        /// <summary>
        /// Runs something once this many lookups and changes have been answered, which is a delete,
        /// a lock or a close landing at a chosen moment of a request.
        /// </summary>
        /// <remarks>
        /// **For a change, one is the moment between the router and the write.** The router asks
        /// the vault once, for the node it may refuse the change at, and a write's handler asks
        /// for nothing before it writes, so one lookup answered lets the router pass a change
        /// whose turn then finds something else. The change counts as well: it is the handler's
        /// first and only call, and what it asks the rules is asked inside it.
        ///
        /// **Under a hold it waits for the hold.** What an operator does is done on KeePass's
        /// thread, and a read that holds that thread is over before any of it happens, so
        /// whatever comes due inside <see cref="Held"/> runs once the hold is let go. A hold set
        /// to lapse holds nothing, and there it runs where it came due, under the read.
        /// </remarks>
        public void After(int lookups, Action then)
        {
            _lookupsBefore = lookups;
            _then = then;
            _waiting = null;
        }

        /// <summary>
        /// Set to make every change come back busy, as a dialog on the node does. A create is about
        /// no node a dialog can hold, so only a dialog that holds back every change refuses it, and
        /// it answers this before anything else.
        /// </summary>
        public string Busy { get; set; }

        public string RootAlias
        {
            get { return "root"; }
        }

        /// <summary>
        /// The number of reads held by <see cref="Held"/>, each counted once however many holds it
        /// took inside itself.
        /// </summary>
        public int HeldReads { get; private set; }

        /// <summary>
        /// The number of times the vault was asked with nothing held: outside every
        /// <see cref="Held"/> and outside every change.
        /// </summary>
        /// <remarks>
        /// No request may ask that way. Two lookups each held alone are two moments of the
        /// database, with room between them for whatever the operator does next. **Every way a
        /// request can ask the vault is counted**: a lookup, a listing, a view, a tag, a change,
        /// whether the database is open, which names it protects, whether it can be written, and a
        /// walk up the rules from any of its nodes. <see cref="RootAlias"/> is a constant, which
        /// asks the database nothing, and <see cref="Attachment"/> and <see cref="NodeOf"/> are a
        /// test's own look at the fake, which no request reaches.
        /// </remarks>
        public int LooseLookups { get; private set; }

        /// <summary>
        /// The number of times any of these happened with a hold standing: a view's strings or
        /// attachments were made, a value or an attachment was read or digested, a tag was taken,
        /// or a title or a URL was read for a listing.
        /// </summary>
        /// <remarks>
        /// A read may never do any of this under a hold: each grows with what a client wrote, and
        /// the hold is KeePass's own thread standing still. A view and a listing's descriptions are
        /// taken inside the hold and asked for all of that after it.
        /// </remarks>
        public int ValueWorkHeld { get; private set; }

        /// <summary>Set to refuse every hold, as KeePass's thread does while it cannot be held.</summary>
        public bool RefusesHolds { get; set; }

        /// <summary>
        /// Set to let every hold lapse: the read runs to its end and is refused then, as a read
        /// that outlasted the hold on KeePass's thread is.
        /// </summary>
        public bool Lapses { get; set; }

        /// <summary>
        /// Reads where it is, since a database in a dictionary has no thread to hold, and keeps
        /// count of what was read inside a hold and what was not.
        /// </summary>
        public T Held<T>(Func<T> read)
        {
            if (_held > 0)
            {
                // A hold inside a hold is the same hold, as it is on KeePass's thread.
                return read();
            }

            if (RefusesHolds)
            {
                throw new VaultUnsettled("KeePass's thread could not be held");
            }

            HeldReads++;
            _held++;

            T answer;
            try
            {
                answer = read();
            }
            finally
            {
                _held--;

                // The first moment KeePass's thread has for what the operator asked of it
                // meanwhile.
                var waiting = _waiting;
                _waiting = null;
                waiting?.Invoke();
            }

            if (Lapses)
            {
                throw new VaultUnsettled("the read took longer than KeePass's thread could be held for");
            }

            return answer;
        }

        public string RootUuid
        {
            get { return _root.Uuid; }
        }

        /// <summary>A PNG as it came, and no other picture, which takes KeePass to read.</summary>
        public byte[] IconPicture(byte[] sent)
        {
            return PictureFile.IsPng(sent) ? sent : null;
        }

        /// <summary>
        /// Whether the field is among those a real database protects by default, which is enough to
        /// test with.
        /// </summary>
        /// <remarks>
        /// Asked with the comparer the store looks names up by, as the real one is, so that a key
        /// the database would read as the password is the password here too.
        /// </remarks>
        public bool Protects(string field)
        {
            Asked();
            return Protecting(field);
        }

        /// <summary>The same answer, as the fake itself asks it, counted nowhere.</summary>
        private static bool Protecting(string field)
        {
            return Comparer<string>.Default.Compare(field, "Password") == 0;
        }

        /// <summary>The real vault's rule, byte for byte and as the store compares names.</summary>
        /// <remarks>
        /// Counted nowhere, as the real rule asks the database nothing: <see cref="LooseLookups"/>
        /// counts what reads the database.
        /// </remarks>
        public bool Reserves(string field)
        {
            return field != null
                   && (field.StartsWith("KPG.", StringComparison.Ordinal)
                       || System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IsPrefix(field, "KPG."));
        }

        /// <summary>
        /// Those of the five fields every entry has, until a test sets another plugin's. Counted
        /// nowhere, as the real answer asks the database nothing.
        /// </summary>
        public IReadOnlyCollection<string> AnnouncedPlaceholders { get; set; } =
            new[] { "{Title}", "{UserName}", "{Password}", "{URL}", "{Notes}" };

        /// <summary>
        /// Whether one of an entry's strings is protected, which is the name or the flag.
        /// </summary>
        /// <remarks>
        /// The real vault asks both halves, so this does: a string is protected because of what it
        /// is called, which the database decides, or because somebody marked that one.
        /// </remarks>
        private bool Guards(Kept entry, string name)
        {
            return Protecting(name) || entry.Protected.Contains(name);
        }

        /// <summary>Whether the entry carries a name byte for byte, which is what a route resolves.</summary>
        /// <remarks>
        /// The real vault's rule, because the whole point of this class is that a handler cannot
        /// tell the two apart. A name the store cannot keep apart from a stored one is not a
        /// second name: reaching it is nothing there, and adding it is a conflict.
        /// </remarks>
        private static bool Holds(IEnumerable<string> keys, string name)
        {
            if (name == null)
            {
                return false;
            }

            foreach (var key in keys)
            {
                if (string.Equals(key, name, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Whether the entry carries a string a route can name, which is what the real vault's
        /// field routes ask.
        /// </summary>
        /// <remarks>
        /// No name of the plugin's store names such a string, whatever stands under it,
        /// `STORE.md` §633, so a string of the store planted on an entry is changed and stripped
        /// nowhere here either.
        /// </remarks>
        private bool HoldsField(Kept entry, string name)
        {
            return !Reserves(name) && Holds(entry.Fields.Keys, name);
        }

        /// <summary>Whether any of these names would be put onto a key spelled differently.</summary>
        private static bool Clashes(IEnumerable<string> keys, IEnumerable<string> names)
        {
            var stored = new SortedDictionary<string, string>();

            foreach (var key in keys)
            {
                stored[key] = key;
            }

            foreach (var name in names)
            {
                if (name == null)
                {
                    continue;
                }

                string kept;
                if (!stored.TryGetValue(name, out kept))
                {
                    stored[name] = name;
                    continue;
                }

                if (!string.Equals(kept, name, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Puts these rules on a group or an entry, as the store holds them after an OK on its dialog.</summary>
        public FakeVault Granting(string uuid, NodeRule rule)
        {
            var node = NodeOf(uuid)
                ?? throw new InvalidOperationException("there is nothing called " + uuid);
            node.Holding(rule);
            return this;
        }

        /// <summary>Adds a group, without going through the rules.</summary>
        public string Add(string parentUuid, string name)
        {
            var parent = Find(parentUuid)
                ?? throw new InvalidOperationException("there is no group called " + parentUuid);

            var uuid = Identifier();
            var group = new Node(uuid, name, string.Empty, parent.Uuid, parent.Rules.Child(uuid));
            _groups[group.Uuid] = group;
            return group.Uuid;
        }

        /// <summary>
        /// Adds an entry holding only its title, without going through the rules.
        /// </summary>
        /// <remarks>
        /// Not the shape KeePass or the gate makes: both give every entry all five standard
        /// strings, the password among them protected, which <see cref="CreateEntry"/> does here
        /// too. An entry holding only its title is how an entry another program wrote can arrive,
        /// and it holds no protected value, so the view of a rule without `protected` withholds
        /// nothing of it.
        /// </remarks>
        public string AddEntry(string groupUuid, string title)
        {
            return AddEntry(groupUuid, title, null);
        }

        /// <summary>The same, under this identifier, or under a new identifier for null.</summary>
        private string AddEntry(string groupUuid, string title, string uuid)
        {
            var group = Find(groupUuid)
                ?? throw new InvalidOperationException("there is no group called " + groupUuid);

            uuid = uuid ?? Identifier();
            var entry = new Kept(uuid, group.Uuid, group.Rules.Child(uuid));
            entry.Fields["Title"] = title;
            _entries[entry.Uuid] = entry;
            return entry.Uuid;
        }

        /// <summary>
        /// Sets a string on an entry without going through the rules or a route's own limits, as
        /// KeePass or a merge can.
        /// </summary>
        public void Plant(string entryUuid, string field, string value)
        {
            var entry = FindEntry(entryUuid)
                ?? throw new InvalidOperationException("there is no entry called " + entryUuid);
            entry.Fields[field] = value;
        }

        /// <summary>
        /// A string the entry holds, a string of the plugin's store included, or null.
        /// </summary>
        public string Planted(string entryUuid, string field)
        {
            string value;
            return FindEntry(entryUuid).Fields.TryGetValue(field, out value) ? value : null;
        }

        /// <summary>Marks a field this entry already has as protected.</summary>
        /// <remarks>
        /// The route for it would be a create, and a create refuses a name that is taken. A test
        /// wants the state here, not the journey.
        /// </remarks>
        public void Protect(string entryUuid, string field)
        {
            // `Add` answers whether it was new, so no `Contains` in front of it.
            _entries[entryUuid].Protected.Add(field);
        }

        /// <summary>
        /// Whether a field was stored with its own protection flag set, apart from whether the
        /// database protects its name.
        /// </summary>
        /// <remarks>
        /// The real vault stores the flag with the value, and every lookup here folds it into one
        /// answer with the name. Without this method, a write that dropped the flag for a name the
        /// database protects could not be told from a write that kept it.
        /// </remarks>
        public bool Flagged(string entryUuid, string field)
        {
            return _entries[entryUuid].Protected.Contains(field);
        }

        /// <summary>Gives an entry an expiry, or takes it away with null, as KeePass's dialog does.</summary>
        public void Expire(string entryUuid, DateTimeOffset? when)
        {
            _entries[entryUuid].Expires = when;
        }

        /// <summary>
        /// The number of days KeePass's options give a new entry before it expires, negative for
        /// none. KeePass itself answers a negative number until somebody switches the option on.
        /// </summary>
        public int NewEntryExpiresInDays { get; set; } = -1;

        public VaultGroup Group(string uuid)
        {
            Looking();

            if (string.Equals(uuid, Vanishes, StringComparison.Ordinal))
            {
                return null;
            }

            var group = Find(uuid);
            return group == null ? null : group.Describe();
        }

        /// <summary>
        /// The number of tags taken, so that a test can tell that a route took none.
        /// </summary>
        public int TagsTaken { get; private set; }

        /// <summary>
        /// Whether the caller of the last change the rules allowed was found to read every value
        /// that change named, which is what the real vault skips an update on.
        /// </summary>
        /// <remarks>
        /// This vault writes every update, so the skip itself is the host tier's to pin, over
        /// the real vault. The answer is pinned here, read off the caller's view of the node as the
        /// real vault reads it, from the sight a handler hands over.
        /// </remarks>
        public bool Saw { get; private set; }

        public string GroupTag(string uuid)
        {
            Looking();

            var group = Find(uuid);
            if (group == null)
            {
                return null;
            }

            TagsTaken++;
            return group.Tag();
        }

        public VaultEntryView View(string uuid, Func<VaultFound, VaultSight> sight)
        {
            Looking();

            if (string.Equals(uuid, Vanishes, StringComparison.Ordinal))
            {
                return null;
            }

            var entry = FindEntry(uuid);
            if (entry == null)
            {
                return null;
            }

            var described = entry.Placed();
            return Seen(
                entry,
                described,
                sight == null ? null : sight(new VaultFound(described, false)));
        }

        /// <summary>
        /// An entry's tag as a change finds the entry, of the view its caller has of the entry,
        /// as the real vault takes it: null for a sight that does not read.
        /// </summary>
        private string Found(Kept entry, VaultTagging tagging)
        {
            return Viewed(entry, tagging).Tag;
        }

        /// <summary>
        /// An entry as the caller of a change may read it, as the change finds the entry: the
        /// view its tag is taken of and the view that decides what its caller reads.
        /// </summary>
        private VaultEntryView Viewed(Kept entry, VaultTagging tagging)
        {
            return Seen(entry, entry.Placed(), tagging.Sight);
        }

        /// <summary>
        /// Whether a listing of entries shows the string stored under this name, as the real
        /// vault decides it: the title and the URL, which <see cref="Kept.Describe"/> reads for
        /// a listing, compared as the store compares names and not byte for byte.
        /// </summary>
        private static bool Listed(string name)
        {
            return Comparer<string>.Default.Compare(name, "Title") == 0
                   || Comparer<string>.Default.Compare(name, "URL") == 0;
        }

        /// <summary>
        /// An entry as far as a sight reaches into it, as the real vault builds a view: nothing
        /// read until it is asked for, a protected string out of sight holding no value and
        /// nothing its value could be digested with, no string holding a value for a sight
        /// that does not read, no attachments at all when nothing about them is in sight, and
        /// attachments holding no bytes when they are listed and not read.
        /// </summary>
        /// <remarks>
        /// Each value read counts in <see cref="StringReads"/>, every time it is read, since a
        /// view keeps no value it read. Each value digested for a tag counts in
        /// <see cref="StringDigests"/> and not as a read: the real vault reads a value for a
        /// tag the first time a tag is taken over that value, and hands every later tag the
        /// digest its store keeps against the value, so a digest is counted apart from what
        /// an answer's content reads. An attachment is counted apart the same way: each time
        /// its bytes are handed out counts in <see cref="AttachmentReads"/>, which is when
        /// an answer's content is written, and each digest of it for a tag counts in
        /// <see cref="AttachmentDigests"/>. Its bytes are handed out as the real vault hands
        /// out a protected attachment: in pieces of at most <see cref="Piece"/> bytes, each
        /// a copy that is overwritten once the piece has been taken, so that a route keeping
        /// what it was handed answers with zeros.
        /// </remarks>
        private VaultEntryView Seen(Kept entry, VaultEntry described, VaultSight sight)
        {
            // Copies of what the entry holds, taken as the view is, and made into the view's
            // strings and attachments when the view is first asked for them, as the real vault
            // does: making them is work that grows with the entry.
            var strings = entry.Fields.Where(pair => !Reserves(pair.Key)).ToList();
            var guarded = strings.Select(pair => Guards(entry, pair.Key)).ToList();

            Func<IReadOnlyList<VaultViewField>> fields = () =>
            {
                Working();

                var made = new List<VaultViewField>();
                for (var index = 0; index < strings.Count; index++)
                {
                    var value = strings[index].Value ?? string.Empty;
                    made.Add(ViewFields.Of(
                        strings[index].Key,
                        guarded[index],
                        sight,
                        () =>
                        {
                            StringReads++;
                            Working();
                            return value;
                        },
                        Listed(strings[index].Key),
                        () =>
                        {
                            StringDigests++;
                            Working();
                            using (var sha256 = System.Security.Cryptography.SHA256.Create())
                            {
                                return sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value));
                            }
                        }));
                }

                return made;
            };

            Func<IReadOnlyList<VaultViewAttachment>> attachments = null;
            if (sight != null && sight.Attachments != VaultAttachmentSight.None)
            {
                var binaries = entry.Attachments.ToList();
                attachments = () =>
                {
                    Working();

                    var made = new List<VaultViewAttachment>();
                    foreach (var pair in binaries)
                    {
                        var content = pair.Value;
                        made.Add(new VaultViewAttachment(
                            pair.Key,
                            content.Length,
                            sight,
                            piece =>
                            {
                                AttachmentReads++;
                                Working();
                                HandOut(content, piece);
                            },
                            () =>
                            {
                                AttachmentDigests++;
                                Working();
                                using (var sha256 = System.Security.Cryptography.SHA256.Create())
                                {
                                    return sha256.ComputeHash(content);
                                }
                            }));
                    }

                    return made;
                };
            }

            return new VaultEntryView(described, sight, fields, attachments, Tag);
        }

        /// <summary>
        /// Hands an attachment's bytes out in order, in pieces of at most <see cref="Piece"/>
        /// bytes, each a copy overwritten once the piece has been taken.
        /// </summary>
        private void HandOut(byte[] content, Action<byte[], int, int> piece)
        {
            for (var at = 0; at < content.Length; at += Piece)
            {
                var count = Math.Min(Piece, content.Length - at);
                var copy = new byte[count];
                Buffer.BlockCopy(content, at, copy, 0, count);
                try
                {
                    AttachmentPieces++;
                    piece(copy, 0, count);
                }
                finally
                {
                    Array.Clear(copy, 0, copy.Length);
                }
            }
        }

        /// <summary>Counts work on an entry's values that is done with a hold standing.</summary>
        private void Working()
        {
            if (_held > 0)
            {
                ValueWorkHeld++;
            }
        }

        /// <summary>
        /// The tag of a view: its content, condensed as the real vault condenses a view and from
        /// the view alone. Protection goes in as the database decides it, a value in sight by its
        /// digest and never by reading it, and a withheld value as a fixed mark. Each attachment
        /// the view holds goes in by name and size, with its digest only where attachments are
        /// read, whatever its size. Attachments the view does not hold add nothing, and no mark
        /// shows how far the sight reaches. The view never asks this for a sight that does not
        /// read.
        /// </summary>
        /// <remarks>
        /// **Less the two times**, because nothing here keeps any. The real vault's tag carries
        /// both to the second and every change it makes touches the modification time, so there a
        /// change that puts back what was there gives a new tag unless it lands within the same
        /// second, where here it always gives back the tag that was there.
        /// </remarks>
        private string Tag(VaultEntryView view)
        {
            TagsTaken++;
            Working();

            var parts = new List<string>
            {
                "entry",
                view.Entry.Uuid,
                view.Entry.Group,
                view.Entry.Expires.HasValue
                    ? view.Entry.Expires.Value.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : "never",
                view.Entry.Icon.Id,
                view.Entry.Icon.Name,
                view.Entry.Icon.Sha256(),
            };

            foreach (var field in view.Fields)
            {
                parts.Add(field.Name);
                parts.Add(field.IsProtected ? "protected" : "plain");
                parts.Add(field.IsWithheld ? "withheld" : "value");
                parts.Add(field.IsWithheld ? string.Empty : Convert.ToBase64String(field.Digest()));
            }

            // The attachments the view holds, and no mark for how far the sight reaches, as the
            // real tag is taken.
            foreach (var attachment in view.Attachments ?? Array.Empty<VaultViewAttachment>())
            {
                parts.Add("attachment");
                parts.Add(attachment.Name);
                parts.Add(attachment.Size.ToString(System.Globalization.CultureInfo.InvariantCulture));

                var digest = attachment.Digest;
                parts.Add(digest == null ? "unread" : Convert.ToBase64String(digest));
            }

            return Tags.Of(parts.ToArray());
        }

        public IReadOnlyList<VaultGroup> Subgroups(string uuid)
        {
            Looking();

            var group = Find(uuid);

            return group == null
                ? null
                : _groups.Values.Where(g => g.Parent == group.Uuid).Select(g => g.Describe()).ToList();
        }

        public IReadOnlyList<VaultGroup> Groups()
        {
            Looking();

            return _open ? _groups.Values.Select(g => g.Describe()).ToList() : null;
        }

        public VaultEntry Entry(string uuid)
        {
            Looking();

            if (string.Equals(uuid, Vanishes, StringComparison.Ordinal))
            {
                return null;
            }

            var entry = FindEntry(uuid);
            return entry == null ? null : entry.Describe();
        }

        /// <summary>An entry that is there until it is read, which is a delete mid-request.</summary>
        /// <remarks>
        /// The only way to hold still the race the read routes have to survive: the value is
        /// fetched, and by the time the entry is looked up again to ask the rules about it, the
        /// operator has moved it to the recycle bin.
        ///
        /// Both lookups that carry a node answer nothing for it, because a route reaching for the
        /// node it was going to ask about is what the race is: which of the two a handler happens
        /// to call is not something the operator's delete knows about.
        ///
        /// **A group as well**, whose lookup answers nothing for it the same way. Every change still
        /// finds the node, which is the other race: an operator's move, caught between taking the
        /// node out of one group and putting it into the other, misses a handler's lookup and is
        /// over by the time the write looks again.
        ///
        /// **And an entry's view**, which is the lookup every read of an entry makes after the
        /// router has found its node, so the move can miss that lookup alone.
        /// </remarks>
        public string Vanishes { get; set; }

        public IReadOnlyList<VaultEntry> Entries(string groupUuid)
        {
            Looking();

            var group = Find(groupUuid);

            return group == null
                ? null
                : _entries.Values.Where(e => e.Group == group.Uuid).Select(Listable).ToList();
        }

        /// <summary>
        /// An entry as a listing is handed it, as the real vault describes an entry: its title
        /// and its URL read when first asked for, which is counted as work on a value.
        /// </summary>
        private VaultEntry Listable(Kept entry)
        {
            string title;
            string url;

            entry.Fields.TryGetValue("Title", out title);
            entry.Fields.TryGetValue("URL", out url);

            return new VaultEntry(
                entry.Uuid,
                entry.Group,
                () =>
                {
                    Working();
                    return title ?? string.Empty;
                },
                () =>
                {
                    Working();
                    return url ?? string.Empty;
                },
                DateTimeOffset.MinValue,
                DateTimeOffset.MinValue,
                entry.Node,
                entry.Protected.Contains("Title"),
                entry.Protected.Contains("URL"),
                entry.Expires);
        }

        public IReadOnlyList<VaultEntry> Entries()
        {
            Looking();

            return _open ? _entries.Values.Select(Listable).ToList() : null;
        }

        /// <summary>
        /// The most bytes of an attachment handed out at a time, which is the real vault's
        /// piece: a multiple of three, so that the base64 of a piece joins the base64 of the
        /// piece after it.
        /// </summary>
        public const int Piece = KeePassGate.Bridge.StoredBinaries.Piece;

        /// <summary>
        /// The number of times a string value has been read off a view, each of which the real
        /// vault decrypts. A test can tell from it that an answer was refused before any value was
        /// read rather than after, that a value out of the caller's sight was never read, and
        /// that an answer read each value it wrote a single time.
        /// </summary>
        /// <remarks>
        /// A tag reads nothing here, <see cref="StringDigests"/>, so this counts what an answer's
        /// content read, at the time the content is written.
        /// </remarks>
        public int StringReads { get; set; }

        /// <summary>
        /// The number of times a string value has been digested for a tag. A test can tell from it
        /// that a value out of the caller's sight was never digested, and that an answer carrying
        /// no tag digested nothing.
        /// </summary>
        public int StringDigests { get; set; }

        /// <summary>
        /// The number of times an attachment's bytes have been read off a view, each of which the
        /// real vault reads out of KeePass's own buffer. A test can tell from it that an answer was
        /// refused, or handed over and never written, with no piece of an attachment read.
        /// </summary>
        /// <remarks>
        /// A tag reads nothing here, <see cref="AttachmentDigests"/>, so this counts what an
        /// answer's content read, at the time the content is written.
        /// </remarks>
        public int AttachmentReads { get; set; }

        /// <summary>
        /// The number of pieces of attachments handed out, over every read counted in
        /// <see cref="AttachmentReads"/>.
        /// </summary>
        public int AttachmentPieces { get; set; }

        /// <summary>
        /// The number of times an attachment has been digested for a tag. A test can tell from it
        /// that an attachment out of the caller's sight was never digested, and that an answer
        /// carrying no tag digested nothing.
        /// </summary>
        public int AttachmentDigests { get; set; }

        /// <summary>
        /// The content stored under this name, for a test to look at. Nothing is counted.
        /// </summary>
        public byte[] Attachment(string entryUuid, string name)
        {
            var entry = FindEntry(entryUuid);
            byte[] content;

            return entry != null && Holds(entry.Attachments.Keys, name)
                && entry.Attachments.TryGetValue(name, out content)
                    ? content
                    : null;
        }

        public VaultWrite CreateGroup(string parentUuid, string name, string notes, VaultAsking asking)
        {
            return Change(() =>
            {
                if (Busy != null)
                {
                    return VaultWrite.Busy(Busy);
                }

                var parent = Find(parentUuid);
                if (parent == null)
                {
                    return VaultWrite.Missing();
                }

                var refusal = Refusal(asking, new VaultFound(parent.Describe()));
                if (refusal != null)
                {
                    return refusal;
                }

                var uuid = Add(parent.Uuid, name);
                _groups[uuid].Notes = notes ?? string.Empty;
                return VaultWrite.Created(uuid);
            });
        }

        public VaultWrite UpdateGroup(string uuid, string name, string notes, VaultAsking asking)
        {
            return Change(() =>
            {
                var group = Find(uuid);
                if (group == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(group.Describe()), out tagging);
                Saw = tagging != null && tagging.Sight.Reads;
                if (refusal != null)
                {
                    return refusal;
                }

                var refused = Refused(tagging, () => group.Tag());
                if (refused != null)
                {
                    return refused;
                }

                group.Name = name ?? group.Name;
                group.Notes = notes ?? group.Notes;
                return VaultWrite.Done(Left(asking, group));
            });
        }

        public VaultWrite DeleteGroup(string uuid, VaultAsking asking)
        {
            return Change(() =>
            {
                var group = Find(uuid);
                if (group == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(group.Describe()), out tagging);
                if (refusal != null)
                {
                    return refusal;
                }

                if (group.Parent == null)
                {
                    return VaultWrite.Conflict("the root group cannot be removed");
                }

                if (_groups.Values.Any(g => g.Parent == group.Uuid) ||
                    _entries.Values.Any(e => e.Group == group.Uuid))
                {
                    return VaultWrite.Conflict("the group still holds something");
                }

                var refused = Refused(tagging, () => group.Tag());
                if (refused != null)
                {
                    return refused;
                }

                _groups.Remove(group.Uuid);
                _deleted.Add(group.Uuid);
                return VaultWrite.Done();
            });
        }

        public VaultWrite CreateEntry(
            string groupUuid,
            IReadOnlyDictionary<string, string> fields,
            VaultAsking asking,
            VaultExpiry expiry = null,
            IReadOnlyList<VaultNewField> custom = null,
            string uuid = null,
            VaultIconAsked icon = null)
        {
            // The real vault's rule: refused by the handler first, so a failure on this side.
            if (custom != null && custom.Any(field => field == null || string.IsNullOrEmpty(field.Name) || Reserves(field.Name)))
            {
                return VaultWrite.Failed("a custom field of a new entry needs a name the store does not keep");
            }

            // The real vault's rule: only the handler names an identifier, and only an identifier
            // it derived.
            if (uuid != null && (uuid.Length != 32 || !uuid.All(Uri.IsHexDigit) || uuid.All(c => c == '0')))
            {
                return VaultWrite.Failed("a new entry was asked to carry text that is no identifier");
            }

            return Change(() =>
            {
                if (Busy != null)
                {
                    return VaultWrite.Busy(Busy);
                }

                var group = Find(groupUuid);
                if (group == null)
                {
                    return VaultWrite.Missing();
                }

                var guarded = (fields != null && fields.Keys.Any(Protects))
                              || (custom != null && custom.Any(field => field.IsProtected || Protecting(field.Name)));
                var refusal = Refusal(asking, VaultFound.Holding(group.Describe(), guarded));
                if (refusal != null)
                {
                    return refusal;
                }

                // The real vault's rule and its order: a name among the five first, as the store
                // finds such a name, then the names against each other.
                var made = new SortedDictionary<string, string>();
                foreach (var name in Standard)
                {
                    made[name] = name;
                }

                var named = fields != null && Clashes(made.Keys, fields.Keys);
                var given = custom != null
                            && (custom.Any(field => made.ContainsKey(field.Name))
                                || Clashes(made.Keys, custom.Select(field => field.Name)));
                if (named || given)
                {
                    return VaultWrite.Conflict("that field is already there");
                }

                // The real vault's rule and its order: after the body and before the icon, of
                // every node there is, reachable or not, and of every node removed.
                if (uuid != null && Taken(uuid))
                {
                    return VaultWrite.AlreadyCreated("an entry or a group already carries the identifier the create key gives");
                }

                if (uuid != null && _deleted.Contains(uuid))
                {
                    return VaultWrite.AlreadyCreated("the identifier the create key gives belonged to a node deleted for good");
                }

                bool? nameStored;
                var wanted = Icon(icon, out nameStored);
                if (icon != null && wanted == null)
                {
                    return VaultWrite.NoIcon();
                }

                var created = AddEntry(group.Uuid, string.Empty, uuid);
                var entry = _entries[created];

                foreach (var name in Standard)
                {
                    entry.Fields[name] = string.Empty;
                }

                entry.Protected.Add("Password");

                if (fields != null)
                {
                    foreach (var field in fields)
                    {
                        entry.Fields[field.Key] = field.Value;
                    }
                }

                if (custom != null)
                {
                    foreach (var field in custom)
                    {
                        entry.Fields[field.Name] = field.Value ?? string.Empty;
                        if (field.IsProtected || Protecting(field.Name))
                        {
                            entry.Protected.Add(field.Name);
                        }
                    }
                }

                // The real vault's rule, templates group aside, which nothing here has.
                if (expiry != null && expiry.IsAuto)
                {
                    entry.Expires = NewEntryExpiresInDays < 0
                        ? (DateTimeOffset?)null
                        : DateTimeOffset.UtcNow.AddDays(NewEntryExpiresInDays);
                }
                else if (expiry != null)
                {
                    entry.Expires = expiry.When;
                }

                entry.Icon = wanted ?? entry.Icon;

                return VaultWrite.Created(created, null, nameStored);
            });
        }

        public VaultWrite UpdateEntry(
            string uuid,
            IReadOnlyDictionary<string, string> fields,
            VaultAsking asking,
            VaultExpiry expiry = null,
            VaultIconAsked icon = null)
        {
            if (expiry != null && expiry.IsAuto)
            {
                return VaultWrite.Failed("only a new entry takes the expiry the options set");
            }

            return Change(() =>
            {
                var entry = FindEntry(uuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                var guarded = fields != null && fields.Keys.Any(name => Guards(entry, name));
                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(entry.Describe(), guarded), out tagging);
                Saw = tagging != null && Viewed(entry, tagging).Reads(fields == null ? null : fields.Keys);
                if (refusal != null)
                {
                    return refusal;
                }

                if (fields != null && Clashes(entry.Fields.Keys, fields.Keys))
                {
                    return VaultWrite.Conflict("that field is already there");
                }

                bool? nameStored;
                var wanted = Icon(icon, out nameStored);
                if (icon != null && wanted == null)
                {
                    return VaultWrite.NoIcon();
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                if (fields != null)
                {
                    foreach (var field in fields)
                    {
                        if (!entry.Fields.ContainsKey(field.Key) && Protecting(field.Key))
                        {
                            entry.Protected.Add(field.Key);
                        }

                        entry.Fields[field.Key] = field.Value;
                    }
                }

                if (expiry != null)
                {
                    entry.Expires = expiry.When;
                }

                entry.Icon = wanted ?? entry.Icon;

                return VaultWrite.Done(Left(asking, entry), nameStored);
            });
        }

        public VaultWrite DeleteEntry(string uuid, VaultAsking asking)
        {
            return Change(() =>
            {
                var entry = FindEntry(uuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(entry.Describe(), false), out tagging);
                if (refusal != null)
                {
                    return refusal;
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                _entries.Remove(entry.Uuid);
                _deleted.Add(entry.Uuid);
                return VaultWrite.Done();
            });
        }

        public VaultWrite CreateField(
            string entryUuid, string name, string value, bool isProtected, VaultAsking asking)
        {
            // The real vault's rule: refused by the handler first, so a failure on this side.
            if (Reserves(name))
            {
                return VaultWrite.Failed("an entry was asked to carry a string of the plugin's store");
            }

            return Change(() =>
            {
                var entry = FindEntry(entryUuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                // The real vault's rule: what the rules are asked about is what is stored.
                var guarded = isProtected || (name != null && Protecting(name));
                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(entry.Describe(), guarded), out tagging);
                if (refusal != null)
                {
                    return refusal;
                }

                if (name == null || entry.Fields.ContainsKey(name))
                {
                    return VaultWrite.Conflict("that field is already there");
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                entry.Fields[name] = value ?? string.Empty;

                if (guarded)
                {
                    entry.Protected.Add(name);
                }

                return VaultWrite.Created(name, Left(asking, entry));
            });
        }

        public VaultWrite UpdateField(string entryUuid, string name, string value, VaultAsking asking)
        {
            return Change(() =>
            {
                var entry = FindEntry(entryUuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var found = VaultFound.Naming(
                    entry.Describe(),
                    name != null && !Reserves(name) && Guards(entry, name),
                    !HoldsField(entry, name));
                var refusal = Refusal(asking, found, out tagging);
                Saw = tagging != null && Viewed(entry, tagging).Reads(new[] { name });
                if (refusal != null)
                {
                    return refusal;
                }

                // After the rules, as the real vault asks it, so a refused caller learns no name.
                if (!HoldsField(entry, name))
                {
                    return VaultWrite.Lacks(VaultPart.Field);
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                entry.Fields[name] = value ?? string.Empty;
                return VaultWrite.Done(Left(asking, entry));
            });
        }

        public VaultWrite DeleteField(string entryUuid, string name, VaultAsking asking)
        {
            return Change(() =>
            {
                var entry = FindEntry(entryUuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var found = VaultFound.Naming(
                    entry.Describe(),
                    name != null && !Reserves(name) && Guards(entry, name),
                    !HoldsField(entry, name));
                var refusal = Refusal(asking, found, out tagging);
                if (refusal != null)
                {
                    return refusal;
                }

                if (!HoldsField(entry, name))
                {
                    return VaultWrite.Lacks(VaultPart.Field);
                }

                // The real vault's rule, and in its order: emptied and never taken off, compared as
                // the store compares names.
                if (Standard.Any(standard => Comparer<string>.Default.Compare(name, standard) == 0))
                {
                    return VaultWrite.Conflict("a standard field can be emptied and not taken off");
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                entry.Fields.Remove(name);
                entry.Protected.Remove(name);
                return VaultWrite.Done(Left(asking, entry));
            });
        }

        public VaultWrite CreateAttachment(string entryUuid, string name, byte[] content, VaultAsking asking)
        {
            return Change(() =>
            {
                var entry = FindEntry(entryUuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(entry.Describe(), false), out tagging);
                if (refusal != null)
                {
                    return refusal;
                }

                if (name == null || entry.Attachments.ContainsKey(name))
                {
                    return VaultWrite.Conflict("that attachment is already there");
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                entry.Attachments[name] = content ?? Array.Empty<byte>();
                return VaultWrite.Created(name, Left(asking, entry));
            });
        }

        public VaultWrite UpdateAttachment(string entryUuid, string name, byte[] content, VaultAsking asking)
        {
            return Change(() =>
            {
                var entry = FindEntry(entryUuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(entry.Describe(), false), out tagging);
                Saw = tagging != null && Viewed(entry, tagging).ReadsAttachment(name);
                if (refusal != null)
                {
                    return refusal;
                }

                if (!Holds(entry.Attachments.Keys, name))
                {
                    return VaultWrite.Lacks(VaultPart.Attachment);
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                entry.Attachments[name] = content ?? Array.Empty<byte>();
                return VaultWrite.Done(Left(asking, entry));
            });
        }

        public VaultWrite DeleteAttachment(string entryUuid, string name, VaultAsking asking)
        {
            return Change(() =>
            {
                var entry = FindEntry(entryUuid);
                if (entry == null)
                {
                    return VaultWrite.Missing();
                }

                VaultTagging tagging;
                var refusal = Refusal(asking, new VaultFound(entry.Describe(), false), out tagging);
                if (refusal != null)
                {
                    return refusal;
                }

                if (!Holds(entry.Attachments.Keys, name))
                {
                    return VaultWrite.Lacks(VaultPart.Attachment);
                }

                var refused = Refused(tagging, () => Found(entry, tagging));
                if (refused != null)
                {
                    return refused;
                }

                entry.Attachments.Remove(name);
                return VaultWrite.Done(Left(asking, entry));
            });
        }

        /// <summary>The node a group or an entry hands the rules, for a test that writes one.</summary>
        public TestNode NodeOf(string uuid)
        {
            var group = Find(uuid);
            if (group != null)
            {
                return group.Rules;
            }

            var entry = FindEntry(uuid);
            return entry == null ? null : entry.Node;
        }

        /// <summary>
        /// Asks the questions every change has about its caller once it has found its node. As in
        /// the real vault, they are asked inside the change, of the node as it is found there.
        /// </summary>
        /// <remarks>
        /// The answers are the real vault's, so a handler test meets them. A change handed no
        /// questions is refused, as a change the rules refuse is. A string the change may not touch
        /// is a field the entry does not carry, and questions that cannot be answered are `busy`.
        /// </remarks>
        private VaultWrite Refusal(VaultAsking asking, VaultFound found, out VaultTagging tagging)
        {
            tagging = null;

            try
            {
                if (asking == null || !asking.Allows(found))
                {
                    return VaultWrite.Refused();
                }

                if (!asking.AllowsField(found))
                {
                    return VaultWrite.Lacks(VaultPart.Field);
                }

                tagging = asking.Tagging(found);
                Saw = false;
                return null;
            }
            catch (VaultUnsettled error)
            {
                return VaultWrite.Busy(error.Message);
            }
        }

        /// <summary>The same question for a change that deals in no tag, which a create is.</summary>
        private VaultWrite Refusal(VaultAsking asking, VaultFound found)
        {
            VaultTagging tagging;
            return Refusal(asking, found, out tagging);
        }

        /// <summary>
        /// The refusals every change makes once the node is found and its content-independent
        /// refusals are made, in the real vault's order: a dialog on the node, then the condition.
        /// </summary>
        /// <remarks>
        /// That order is RFC 9110 section 13.2.1's, and the real vault's, so this keeps it: a fake
        /// answering `503` where the vault answers `412`, or the other way round, would let a
        /// handler test pass on an order nothing has. A change that turns out to change nothing is
        /// asked the condition as well, since the real vault asks it before it compares anything.
        /// </remarks>
        private VaultWrite Refused(VaultTagging tagging, Func<string> tag)
        {
            if (tagging == null)
            {
                throw new ArgumentNullException(nameof(tagging));
            }

            if (Busy != null)
            {
                return VaultWrite.Busy(Busy);
            }

            return VaultPrecondition.Fails(tagging.Precondition, tag)
                ? VaultWrite.PreconditionFailed(tagging.Precondition)
                : null;
        }

        /// <summary>
        /// The tag a change left, when its answer is to carry one: asked of the node as the
        /// change left it, as the real vault asks.
        /// </summary>
        private string Left(VaultAsking asking, Kept entry)
        {
            // Of the view the caller has of the entry the change left, as the real vault takes
            // the tag in an answer.
            var described = entry.Placed();
            var tagging = Tagging(asking, new VaultFound(described, false));

            return tagging != null && tagging.Answers ? Seen(entry, described, tagging.Sight).Tag : null;
        }

        private string Left(VaultAsking asking, Node group)
        {
            var tagging = Tagging(asking, new VaultFound(group.Describe()));
            return tagging != null && tagging.Answers ? group.Tag() : null;
        }

        /// <summary>
        /// Asks what the change does about the tag of the node it left. Null when the read that
        /// confirms it cannot be made.
        /// </summary>
        /// <remarks>
        /// The real vault reads the node again once the change is made, to ask whether the caller
        /// may still be handed its tag, and that read is a lookup here: counted, and a moment
        /// <see cref="After"/> can land at, so that a test can have KeePass's thread fail to be
        /// held after the change has landed. A question that cannot be answered leaves the tag out
        /// and the change in, as in the real vault.
        /// </remarks>
        private VaultTagging Tagging(VaultAsking asking, VaultFound left)
        {
            try
            {
                Looking();
                return asking.Tagging(left);
            }
            catch (VaultUnsettled)
            {
                return null;
            }
        }

        private VaultWrite Change(Func<VaultWrite> change)
        {
            // A change has KeePass's thread for the whole of its turn, so nothing it looks up is
            // looked up with nothing held, and no other change runs beside it.
            lock (_turn)
            {
                _changing++;
                try
                {
                    Looking();

                    // Not `Busy`, which each change answers itself: a create first of all, and any
                    // other once it has found the node, so that a node gone or a name taken is
                    // answered before a dialog on the node, as the real vault answers them.
                    return Blocked != null ? VaultWrite.Failed(Blocked) : change();
                }
                finally
                {
                    _changing--;
                }
            }
        }

        /// <summary>
        /// Whether a group or an entry carries the identifier, in either case, whether or not any
        /// route reaches it, as the real vault asks it of the whole tree.
        /// </summary>
        private bool Taken(string uuid)
        {
            return _groups.Keys.Concat(_entries.Keys).Any(
                held => string.Equals(held, uuid, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Counts one lookup or change, and runs what <see cref="After"/> left once it is due.</summary>
        /// <remarks>
        /// Before whatever it counts, so the event lands between the last answer that was due and
        /// this one, unless a hold keeps it waiting. Cleared before it runs, because what it runs
        /// may well be a change of its own.
        /// </remarks>
        private void Looking()
        {
            Asked();

            if (_then == null)
            {
                return;
            }

            if (_lookupsBefore > 0)
            {
                _lookupsBefore--;
                return;
            }

            var then = _then;
            _then = null;

            if (_held > 0 && !Lapses)
            {
                _waiting = then;
                return;
            }

            then();
        }

        /// <summary>Counts the vault asked with nothing held, <see cref="LooseLookups"/>.</summary>
        private void Asked()
        {
            if (_held == 0 && _changing == 0)
            {
                LooseLookups++;
            }
        }

        private Node Find(string uuid)
        {
            if (uuid == null || !_open)
            {
                return null;
            }

            if (string.Equals(uuid, RootAlias, StringComparison.Ordinal))
            {
                return _root;
            }

            Node group;
            return _groups.TryGetValue(uuid, out group) ? group : null;
        }

        private Kept FindEntry(string uuid)
        {
            Kept entry;
            return uuid != null && _open && _entries.TryGetValue(uuid, out entry) ? entry : null;
        }

        /// <summary>The custom icons, of which the real vault adds to the database's own.</summary>
        public List<VaultIcon> Icons { get; } = new List<VaultIcon>();

        /// <summary>Whether the real database would be a KDBX 4.1 file, which holds names of icons.</summary>
        public bool KeepsIconNames { get; set; }

        /// <summary>
        /// The icon asked for, or null for none, which a caller that asked for one answers as an
        /// icon that is not there. `EntryIconInRealDatabaseTests` tests the real choice.
        /// </summary>
        private VaultIcon Icon(VaultIconAsked asked, out bool? nameStored)
        {
            nameStored = null;

            if (asked == null)
            {
                return null;
            }

            if (asked.BuiltIn.HasValue)
            {
                return VaultIcon.BuiltIn(asked.BuiltIn.Value);
            }

            if (asked.Picture != null)
            {
                nameStored = asked.Name == null ? (bool?)null : KeepsIconNames;
                var added = VaultIcon.Custom(Identifier(), KeepsIconNames ? asked.Name : null, asked.Picture);
                Icons.Add(added);
                return added;
            }

            var found = Icons.Where(icon => asked.Uuid != null ? icon.Id == asked.Uuid : icon.Name == asked.Name).ToList();
            return found.Count == 1 ? found[0] : null;
        }

        private string Identifier()
        {
            _next++;
            return _next.ToString("X32", System.Globalization.CultureInfo.InvariantCulture);
        }

        private sealed class Node
        {
            public Node(string uuid, string name, string notes, string parent, TestNode rules)
            {
                Uuid = uuid;
                Name = name;
                Notes = notes;
                Parent = parent;
                Rules = rules;
            }

            public string Uuid { get; private set; }

            public string Name { get; set; }

            public string Notes { get; set; }

            public string Parent { get; private set; }

            public TestNode Rules { get; private set; }

            public VaultGroup Describe()
            {
                return new VaultGroup(
                    Uuid, Name, Notes, Parent, DateTimeOffset.MinValue, DateTimeOffset.MinValue, Rules);
            }

            /// <summary>
            /// The tag of the group: its content, condensed as the real vault condenses it, less
            /// the two times for the reason the entry's tag gives.
            /// </summary>
            public string Tag()
            {
                return Tags.Of("group", Uuid, Parent, Name, Notes);
            }
        }

        private sealed class Kept
        {
            public Kept(string uuid, string group, TestNode node)
            {
                Uuid = uuid;
                Group = group;
                Node = node;
            }

            public string Uuid { get; private set; }

            public string Group { get; private set; }

            public TestNode Node { get; private set; }

            /// <summary>
            /// KeePass's own shape, which is a sorted dictionary under the default comparer.
            /// </summary>
            /// <remarks>
            /// **Not a choice about tidiness.** The default comparer compares by the current
            /// culture, and that collation gives `U+00AD`, `U+200D`, `U+2060` and `U+FEFF` among
            /// others no weight, reads a composed character and its decomposed spelling as one,
            /// and joins other spellings besides, such as `ß` and `ss`. Keyed byte for byte, as
            /// these were, no case here could express a name the database cannot tell from
            /// another, so the guard cases passed against a store the real one does not resemble
            /// and a fix that only touched the handlers would have looked finished.
            /// </remarks>
            public SortedDictionary<string, string> Fields { get; } =
                new SortedDictionary<string, string>();

            public SortedSet<string> Protected { get; } = new SortedSet<string>();

            public SortedDictionary<string, byte[]> Attachments { get; } =
                new SortedDictionary<string, byte[]>();

            /// <summary>When it expires, or null when it does not, as the real vault describes one.</summary>
            public DateTimeOffset? Expires { get; set; }

            public VaultIcon Icon { get; set; } = VaultIcon.BuiltIn(0);

            /// <summary>The entry as the real vault describes one.</summary>
            public VaultEntry Describe()
            {
                string title;
                string url;

                Fields.TryGetValue("Title", out title);
                Fields.TryGetValue("URL", out url);

                return new VaultEntry(
                    Uuid, Group, title ?? string.Empty, url ?? string.Empty,
                    DateTimeOffset.MinValue, DateTimeOffset.MinValue, Node,
                    Protected.Contains("Title"), Protected.Contains("URL"), Expires);
            }

            /// <summary>
            /// The entry as a view carries it, as the real vault describes one for a view: with
            /// no title and no URL, each of which a view holds as a field or not at all.
            /// </summary>
            public VaultEntry Placed()
            {
                return new VaultEntry(
                    Uuid, Group, (string)null, null,
                    DateTimeOffset.MinValue, DateTimeOffset.MinValue, Node,
                    false, false, Expires, Icon);
            }
        }

        /// <summary>A digest of the parts, each behind its length, as the real vault's tags are made.</summary>
        /// <remarks>
        /// Content rather than a counter, as the real vault's tags are, and with no key, since
        /// nothing here is a secret. With no times among the parts, a change that puts back what
        /// was there gives the tag back here, which the real vault does only within the second the
        /// change touched.
        /// </remarks>
        private static class Tags
        {
            public static string Of(params string[] parts)
            {
                var joined = new System.Text.StringBuilder();
                foreach (var text in parts.Select(part => part ?? string.Empty))
                {
                    joined.Append(text.Length).Append(':').Append(text);
                }

                using (var sha256 = System.Security.Cryptography.SHA256.Create())
                {
                    var digest = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(joined.ToString()));
                    return BitConverter.ToString(digest, 0, 16).Replace("-", string.Empty).ToLowerInvariant();
                }
            }
        }
    }
}
