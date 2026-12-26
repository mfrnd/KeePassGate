using System;
using System.Collections.Generic;
using System.Linq;

namespace KeePassGate.Store
{
    /// <summary>
    /// The store as a database holds it at one moment, read whole, `STORE.md` §620 to §624.
    /// </summary>
    /// <remarks>
    /// **A function of what the database holds and of nothing else**: its candidates, the
    /// identifiers its deletion records name, and the checked forms kept from the reading before,
    /// which are a cache of the same text and change no answer. Nothing is read of a time, a place
    /// or which group is the recycle bin.
    ///
    /// **Total.** No content of a file makes this throw: a version that does not read a single way
    /// fails, a version that is not a record is passed over or is damage, and everything else is
    /// a state.
    ///
    /// **It keeps no key.** The keys found are the checked forms' own, held by the forms that
    /// gave them; what it answers with are the tags they give and the entries that pass under
    /// them, which is what the API's guard asks, `STORE.md` §633, the records it found, each
    /// with the form that passes, and the keys found, for a write that starts the store again
    /// under a new key: every key is the forms' own and is overwritten when the forms kept are
    /// let go.
    ///
    /// **Its work is bounded in the keys found**, by `StoreFormat.MaxKeys`: each version is asked
    /// about its own key while keys are found, and past the ceiling about no other, so a file that
    /// brings a key for each of its entries costs a reading no more than a version each.
    ///
    /// **It asks for the tree only where a deletion record of a rule's version is left** that no
    /// node the objects of the file name explains, `STORE.md` §620, and only while it is made: the
    /// identifiers of the groups and entries are handed over as a walk that the reading calls at
    /// most once, `StoreInForce`, and that only a reading made afresh keeps, for a reading of the
    /// same tree under a single key, <see cref="AsIf"/>.
    ///
    /// **A reading made afresh owns its forms, and whoever asked for it lets it go**, which
    /// overwrites every key they hold, `CA.md` §208: <see cref="Afresh"/>, what the plugin's own
    /// screens and writer read. A gate's reading does not, since the readings it keeps for a
    /// database let go of their forms themselves, and letting go of such a reading does nothing. A
    /// reading made from another, <see cref="AsIf"/> and <see cref="AsApplied"/>, takes the forms
    /// of the other and overwrites the keys of the forms it made alone, and is let go first.
    /// </remarks>
    public sealed partial class StoreReading : IDisposable
    {
        private readonly ISet<int> _tags;
        private readonly ISet<string> _passing;
        private readonly Func<string, string, bool> _retires;
        private readonly Func<IReadOnlyList<StoreCandidate>> _passedOverOf;
        private IReadOnlyList<StoreCandidate> _passedOver;
        private StoreKept _owned;

        /// <summary>
        /// The forms of the reading this was made from, <see cref="AsIf"/> and
        /// <see cref="AsApplied"/>, whose forms this takes and lets go of none of; null for a
        /// reading made of nothing but its candidates.
        /// </summary>
        private StoreKept _lender;

        private StoreReading(
            ISet<int> tags,
            ISet<string> passing,
            IReadOnlyList<FoundKey> keys,
            Judgment judged,
            IReadOnlyList<StoreCandidate> candidates,
            IReadOnlyList<byte[]> deletions)
        {
            _tags = tags;
            _found = keys;
            Standing = judged.Standing;
            KeptRead = judged.KeptRead;
            Candidates = candidates;
            Deletions = deletions;
            _passing = passing;
            State = judged.State;
            Reason = judged.Reason;
            Later = judged.Later;
            Damaged = judged.Damage;
            Passed = judged.Passed;
            _passedOverOf = judged.PassedOver;
            ByHistory = judged.ByHistory;
            Judged = judged.Judged;
            _inForce = judged.InForce;
            _answering = judged.Answering;
            _retires = judged.Retires;
        }

        /// <summary>
        /// Whether the store was judged, and the counts beside its state mean anything: past
        /// `StoreFormat.MaxKeys` it is not.
        /// </summary>
        public bool Judged { get; private set; }

        /// <summary>
        /// Every key found, in the order the candidates gave them, `STORE.md` §621: what a store
        /// started again writes a stop under, `STORE.md` §632. Each is held by the form that gave
        /// it, and overwritten when the forms are let go.
        /// </summary>
        internal IReadOnlyList<FoundKey> Found
        {
            get { return Answerable(_found); }
        }

        private readonly IReadOnlyList<FoundKey> _found;

        /// <summary>
        /// The names of the keys that stand, `STORE.md` §649: the store key alone in a store
        /// judged under a single key, several in a split store, none where no key is found or
        /// past `StoreFormat.MaxKeys`, where none is judged.
        /// </summary>
        internal IReadOnlyList<string> Standing { get; private set; }

        /// <summary>
        /// The identifier of every keep record read under any key found, as a record, as an item of
        /// a summary entry present and as a deletion record that tells of a keep record, ascending:
        /// what a store started again names in `after`, `STORE.md` §632 and §649.
        /// </summary>
        internal IReadOnlyList<string> KeptRead { get; private set; }

        /// <summary>Whether the gate may serve the database, and if not why, `STORE.md` §656.</summary>
        public StoreState State { get; private set; }

        /// <summary>
        /// The database's recycle bin as the reading found it, `STORE.md` §619, which every write
        /// planned over this reading records, or null where the reading was made of entries alone
        /// and no write records a bin.
        /// </summary>
        internal StoreRecycleBin RecycleBin { get; set; }

        /// <summary>
        /// Whether the store is whole, `STORE.md` §624, with room for its next write or frozen for
        /// want of it, §643: what is in force is read, served and written into alike, and a write
        /// that does not fit is refused by the ceilings, `StoreWrite`.
        /// </summary>
        public bool IsWhole
        {
            get { return State == StoreState.Whole || State == StoreState.Frozen; }
        }

        /// <summary>
        /// Why the store is in its state, for the log: entries named by the first eight characters
        /// of their identifiers, and nothing of any content. Null for a store that is whole.
        /// </summary>
        public string Reason { get; private set; }

        /// <summary>
        /// Whether a later release wrote what holds the store back, `STORE.md` §652: a format above
        /// the plugin's own, or a record of a kind the plugin does not know. An update reads it.
        /// </summary>
        public bool Later { get; private set; }

        /// <summary>How many entries are damage under the store key, `STORE.md` §621.</summary>
        public int Damage
        {
            get { return Damaged.Count; }
        }

        /// <summary>
        /// Every entry that is damage under the store key that stands, `STORE.md` §621, with the
        /// kind its tag names: none where no single key stands.
        /// </summary>
        internal IReadOnlyList<StoreDamage> Damaged { get; private set; }

        /// <summary>
        /// How many candidates are no record and no damage under any key found, as the measured
        /// reading counted them: what the log names beside a state.
        /// </summary>
        public int Passed { get; private set; }

        /// <summary>
        /// Every entry the reading passes over, in the order the entries were walked, `STORE.md`
        /// §621 and §649: under the single key that stands, every candidate that is no record and
        /// no damage under it, an entry under a key set aside among them; every candidate where no
        /// key is found; and none where no single key stands. What the Store page lists, worked
        /// out the first time it is asked for and never by a connection.
        /// </summary>
        internal IReadOnlyList<StoreCandidate> PassedOver
        {
            get { return _passedOver ?? (_passedOver = _passedOverOf()); }
        }

        /// <summary>How many records count by a version from their history, `STORE.md` §622.</summary>
        public int ByHistory { get; private set; }

        /// <summary>
        /// What is in force under the store key, `STORE.md` §623, for a store that is whole, frozen
        /// or stopped: null for a database with no store key, a store under several keys, and a
        /// store of a form the plugin does not read.
        /// </summary>
        internal StoreInForce InForce
        {
            get { return Answerable(_inForce); }
        }

        private readonly StoreInForce _inForce;

        /// <summary>
        /// The authorities a word is answered under, `STORE.md` §656: each that stands under each
        /// key that stands, in force and retired by nothing under its own key, whatever the
        /// store's state; none for a database with no store key, and none past
        /// `StoreFormat.MaxKeys`, where no key is judged.
        /// </summary>
        internal IReadOnlyList<FoundRecord> Answering
        {
            get { return Answerable(_answering); }
        }

        private readonly IReadOnlyList<FoundRecord> _answering;

        /// <summary>
        /// Whether a retirement under a key that stands names this authority, by record, by an
        /// item of a summary entry or by a deletion record of its tag, whatever the store's state:
        /// never where no key is found, and never past `StoreFormat.MaxKeys`, where no key is
        /// judged, `STORE.md` §656.
        /// </summary>
        /// <param name="id">The authority's `id`.</param>
        /// <param name="entry">
        /// The identifier of the authority's entry as text, whose subject hash the deletion records
        /// of retirements are held to: a deletion record tells only under the key the authority was
        /// written under.
        /// </param>
        internal bool Retires(string id, string entry)
        {
            return id != null && Answerable(_retires)(id, entry);
        }

        /// <summary>
        /// The entries this was read from, with their versions: what a write that has not yet
        /// reached the database is read beside, `PendingRecords`.
        /// </summary>
        internal IReadOnlyList<StoreCandidate> Candidates { get; private set; }

        /// <summary>The identifiers the database's deletion records name, as this was read with them.</summary>
        internal IReadOnlyList<byte[]> Deletions { get; private set; }

        /// <summary>
        /// The identifier of every entry in the tree this was read from, records or not; the
        /// candidates' where it was read from candidates alone: made the first time a write planned
        /// against this reading asks, with no text made of any of them.
        /// </summary>
        internal ISet<StoreId> Present
        {
            get { return _present ?? (_present = Identifiers(_presentEntries ?? Candidates.Select(candidate => candidate.Identifier))); }
        }

        private ISet<StoreId> _present;

        /// <summary>The identifier of every entry in the tree this was read from, where it was read from a tree.</summary>
        private IReadOnlyList<byte[]> _presentEntries;

        /// <summary>
        /// The walk of the tree a reading made afresh was read beside, for a reading of the same
        /// tree under a single key, <see cref="AsIf"/>; null for a gate's reading and where there
        /// is no tree.
        /// </summary>
        private Func<IEnumerable<byte[]>> _nodes;

        /// <summary>
        /// The identifiers the database's deletion records name, each once: made the first time a
        /// write planned against this reading asks, with no text made of any of them.
        /// </summary>
        internal ISet<StoreId> Deleted
        {
            get { return _deleted ?? (_deleted = Identifiers(Deletions)); }
        }

        private ISet<StoreId> _deleted;

        private static ISet<StoreId> Identifiers(IEnumerable<byte[]> identifiers)
        {
            var read = new HashSet<StoreId>();
            foreach (var bytes in identifiers)
            {
                StoreId identifier;
                if (StoreId.TryOf(bytes, out identifier))
                {
                    read.Add(identifier);
                }
            }

            return read;
        }

        /// <summary>
        /// The room the store has for its next write, `STORE.md` §627, or null where nothing is in
        /// force: a store whole but for its room reads as frozen.
        /// </summary>
        internal StoreRoom Room
        {
            get { return InForce == null ? null : InForce.Room; }
        }

        /// <summary>
        /// Reads the store from these candidates afresh, into forms of its own that
        /// <see cref="Dispose"/> lets go of, with no tree: a deletion record of a rule's version
        /// is told of only at a node that an object the file names names, `StoreInForce`.
        /// </summary>
        /// <param name="deletions">The identifiers the database's deletion records name.</param>
        /// <param name="present">
        /// The identifier of every entry in the tree, records or not, where the reading has a tree;
        /// null where the candidates are all there is.
        /// </param>
        internal static StoreReading Afresh(
            IReadOnlyList<StoreCandidate> candidates, IReadOnlyList<byte[]> deletions, IEnumerable<byte[]> present = null)
        {
            return AfreshInTree(candidates, deletions, present, null);
        }

        /// <summary>
        /// Reads the store from these candidates afresh, as <see cref="Afresh"/> does, asking for
        /// the identifier of every group and entry of the tree only where a deletion record is left
        /// that no object the file names explains.
        /// </summary>
        /// <param name="deletions">The identifiers the database's deletion records name.</param>
        /// <param name="present">
        /// The identifier of every entry in the tree, records or not, where the reading has a tree;
        /// null where the candidates are all there is.
        /// </param>
        /// <param name="nodes">
        /// The identifier of every group and entry of the tree, walked only when called, while
        /// this reading is made and while a reading of it under a single key is made,
        /// <see cref="AsIf"/>; null where the reading has no tree.
        /// </param>
        internal static StoreReading AfreshInTree(
            IReadOnlyList<StoreCandidate> candidates, IReadOnlyList<byte[]> deletions, IEnumerable<byte[]> present, Func<IEnumerable<byte[]>> nodes)
        {
            return Owned(candidates, deletions, present == null ? null : present.ToList(), nodes, null);
        }

        /// <summary>
        /// The store as this reading would read it were the named key the only key that stands,
        /// every other key found set aside, `STORE.md` §649: the reading the store gives once that
        /// key is kept, before the keep's own write, read afresh from the same candidates, deletion
        /// records and tree, into forms of its own that the caller lets go of. Null where no key is
        /// judged, or the key is not found here.
        /// </summary>
        /// <remarks>
        /// **What it judges is the store under that key alone**: its format, whether it is whole,
        /// its room, what is in force and the authority it serves, as the reading of a store under
        /// a single standing key judges them. **What it keeps of the whole file** is what a write
        /// planned over it names of the other keys: every key found, and every keep record read
        /// under any of them, <see cref="Found"/> and <see cref="KeptRead"/>. Its
        /// <see cref="Standing"/> is the named key alone.
        ///
        /// **A reading of its own for each key asked**, made only where the operator's choice of a
        /// store asks it, never at a connection or in the gate's hold. **It takes the checked forms
        /// of this reading**, <see cref="Owned"/>, so that a version this reading asked about every
        /// key found is not checked again for each key a question reads as if it were kept.
        /// </remarks>
        internal StoreReading AsIf(string keyName)
        {
            if (!Judged || keyName == null || !Found.Any(key => string.Equals(key.Name, keyName, StringComparison.Ordinal)))
            {
                return null;
            }

            var asIf = Owned(Candidates, Deletions, _presentEntries, _nodes, keyName, _owned);
            asIf.RecycleBin = RecycleBin;
            _binsUnder[keyName] = asIf.InForce == null ? Enumerable.Empty<string>() : asIf.InForce.BinsOutOfReach;
            return asIf;
        }

        /// <summary>
        /// Every group a keep of this store takes over as a recycle bin held out of reach,
        /// `STORE.md` §619: each group a store under another key found holds so, that store read
        /// as if its key were kept, and that the store kept has no version of. A group it has
        /// released stays released.
        /// </summary>
        /// <param name="kept">The store kept, read as if its key were kept, <see cref="AsIf"/>.</param>
        internal IEnumerable<string> BinsBeside(StoreReading kept)
        {
            var others = Found.Select(key => key.Name).Except(kept.Standing).ToList();
            foreach (var other in others.Where(name => !_binsUnder.ContainsKey(name)))
            {
                AsIf(other).Dispose();
            }

            return others.SelectMany(name => _binsUnder[name])
                .Distinct(StringComparer.Ordinal)
                .Where(group => kept.InForce == null || kept.InForce.VersionsOf(StoreBins.ObjectOf(group)).Count == 0)
                .OrderBy(group => group, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// The groups held out of reach under each key this was read as if kept for, by the key's
        /// name: worked out once for the reading, since the choice of a store plans a keep of each.
        /// </summary>
        private readonly Dictionary<string, IEnumerable<string>> _binsUnder = new Dictionary<string, IEnumerable<string>>(StringComparer.Ordinal);

        /// <summary>
        /// The store read afresh from these candidates and deletion records, with no tree, as
        /// <see cref="Afresh"/> reads them, taking the checked forms of this reading,
        /// <see cref="Owned"/>: the store a write planned over this reading leaves, applied in
        /// memory, `StoreWrite.Applied`, most of whose versions are this reading's own.
        /// </summary>
        internal StoreReading AsApplied(IReadOnlyList<StoreCandidate> candidates, IReadOnlyList<byte[]> deletions)
        {
            var applied = Owned(candidates, deletions, null, null, null, _owned);
            applied.RecycleBin = RecycleBin;
            return applied;
        }

        /// <summary>
        /// The store read afresh from these candidates and deletion records, in this reading's tree
        /// and with its recycle bin, into forms of its own: the store as the KPG tab's buffer holds
        /// it, which outlives the live reading it was planned over.
        /// </summary>
        internal StoreReading AsHeld(IReadOnlyList<StoreCandidate> candidates, IReadOnlyList<byte[]> deletions)
        {
            var held = AfreshInTree(candidates, deletions, null, _nodes);
            held.RecycleBin = RecycleBin;
            return held;
        }

        /// <summary>
        /// A reading made afresh into forms of its own, taking the checked forms the lender holds
        /// where a lender is given.
        /// </summary>
        /// <remarks>
        /// **What a reading made from another takes of it** (<see cref="AsIf"/> and
        /// <see cref="AsApplied"/>): the checked form of each version the other read, found by the
        /// entry and the very objects of the version, `StoreKept`, as a gate's reading takes those
        /// of the reading before it, `STORE.md` §620. A form is taken only once that reading is
        /// over, when nothing changes it, and is read again from its strings where it was not
        /// asked about every key found; a version that reading did not hold is read afresh. **A
        /// cache of the same text, made in the same turn over the same candidates**, so it changes
        /// no answer, and nothing is kept beyond the two readings.
        ///
        /// **It is let go before the reading it was made from**, as each caller holds the two, and
        /// overwrites no key of a form it took: those are the other reading's to overwrite. Asked
        /// once that reading is let go, it refuses to hand out a key, a record or a form holding
        /// a key, <see cref="Answerable"/>, rather than hand out the bytes that reading overwrote.
        /// </remarks>
        /// <param name="lender">
        /// The forms of the reading this is made from, or null for a reading of its own.
        /// </param>
        private static StoreReading Owned(
            IReadOnlyList<StoreCandidate> candidates,
            IReadOnlyList<byte[]> deletions,
            IReadOnlyList<byte[]> present,
            Func<IEnumerable<byte[]>> nodes,
            string only,
            StoreKept lender = null)
        {
            var owned = new StoreKept(lender);
            StoreReading reading = null;
            try
            {
                reading = Of(candidates, deletions, lender, owned, nodes, only);
                reading._owned = owned;
                reading._lender = lender;
                reading._presentEntries = present;
                reading._nodes = nodes;
                return reading;
            }
            finally
            {
                // A reading that never came to own them lets go of the forms here, `Of` having
                // handed every form it made to them whatever it threw.
                if (reading == null)
                {
                    LetGo(owned, lender);
                }
            }
        }

        /// <summary>
        /// Overwrites every key the forms this reading owns hold, and drops the forms: nothing for a
        /// reading that owns none, and nothing of a form taken from the reading it was made from.
        /// </summary>
        public void Dispose()
        {
            var owned = _owned;
            _owned = null;
            if (owned != null)
            {
                LetGo(owned, _lender);
            }

            _lender = null;
        }

        /// <summary>
        /// What this reading answers, or a refusal where it was made from a reading let go since,
        /// <see cref="Owned"/>: that reading overwrote the keys of the forms this took, so a key,
        /// a record or a form holding a key is not handed out, and nothing is composed under bytes
        /// overwritten.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The reading this was made from was let go before this was.
        /// </exception>
        private T Answerable<T>(T answer)
        {
            var lender = _lender;
            if (lender != null && lender.LetGo)
            {
                throw new InvalidOperationException("A reading made from another was asked after that reading was let go, which overwrote the keys of the forms it took.");
            }

            return answer;
        }

        /// <summary>
        /// Overwrites the key of every form held here that the lender does not hold.
        /// </summary>
        private static void LetGo(StoreKept owned, StoreKept lender)
        {
            if (lender == null)
            {
                owned.Clear();
            }
            else
            {
                owned.Leave(lender);
            }
        }

        /// <summary>
        /// Reads the store from these candidates, keeping in <paramref name="next"/> the checked
        /// form of every version it met, taken from <paramref name="kept"/> where the objects are
        /// those kept, and asking for the identifier of every group and entry of the tree only
        /// where a deletion record is left that no object the file names explains.
        /// </summary>
        /// <param name="deletions">The identifiers the database's deletion records name.</param>
        /// <param name="nodes">
        /// The identifier of every group and entry of the tree, walked only when called and only
        /// while this reading is made, as the candidates are; null where the reading has no tree.
        /// </param>
        /// <param name="only">
        /// The name of the key to judge the store under as the only key that stands, every other
        /// key found set aside, <see cref="AsIf"/>; null for the reading of the file as it is.
        /// </param>
        internal static StoreReading Of(
            IReadOnlyList<StoreCandidate> candidates,
            IReadOnlyList<byte[]> deletions,
            StoreKept kept,
            StoreKept next,
            Func<IEnumerable<byte[]>> nodes = null,
            string only = null)
        {
            if (candidates == null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }

            var forms = new List<StoreChecked[]>(candidates.Count);
            var keys = new List<FoundKey>();
            var names = new HashSet<string>(StringComparer.Ordinal);

            try
            {
                foreach (var candidate in candidates)
                {
                    var checkedForms = new StoreChecked[candidate.Versions.Count];
                    for (var index = 0; index < checkedForms.Length; index++)
                    {
                        var version = candidate.Versions[index];
                        var form = kept == null ? null : kept.Find(candidate.Hex, version);
                        checkedForms[index] = form ?? StoreChecked.Read(version);
                    }

                    forms.Add(checkedForms);
                }

                // The keys first, `STORE.md` §621: a version of an authority or a retirement that
                // holds a key and passes under that very key, held by the entry whose identifier
                // its content gives under it. Compared by their names, which are digests of their
                // value. Each version is asked about its own key and no other, so this much is a
                // single check a version however many keys the file holds.
                for (var at = 0; at < candidates.Count; at++)
                {
                    for (var index = 0; index < forms[at].Length; index++)
                    {
                        var key = forms[at][index].StoreKey;
                        if (key == null || names.Contains(key.Name))
                        {
                            continue;
                        }

                        // The key the form holds once ready, which is a form read again from its
                        // strings where the form kept was not asked about it: the forms kept next
                        // hold that form, and the form it replaces is let go, its key overwritten.
                        var form = Ready(forms[at], index, candidates[at], new[] { key });
                        key = form.StoreKey;
                        if (key != null && form.Passes(key, candidates[at].Identifier))
                        {
                            names.Add(key.Name);
                            keys.Add(key);
                        }
                    }
                }

                // The tags each key keeps once they are made, so that a key costs a hold a few
                // numbers added to a set and no digest after the reading that first found it.
                var tags = new HashSet<int>();
                foreach (var key in keys)
                {
                    tags.UnionWith(key.Tags);
                }

                // Past the ceiling nothing is asked of a version under a key not its own, which
                // is what grows with the keys times the versions: the store is split, `STORE.md`
                // §649, and every candidate is the store's to the guard, which leaves out at
                // least what it would have left out under every key, `StoreFormat.MaxKeys`.
                var beyond = keys.Count > StoreFormat.MaxKeys;
                var passing = new HashSet<string>(StringComparer.Ordinal);
                for (var at = 0; at < candidates.Count; at++)
                {
                    if (beyond)
                    {
                        passing.Add(candidates[at].Hex);
                        continue;
                    }

                    for (var index = 0; index < forms[at].Length; index++)
                    {
                        var form = Ready(forms[at], index, candidates[at], keys);
                        if (Checks(form, keys, candidates[at].Identifier))
                        {
                            passing.Add(candidates[at].Hex);
                        }
                    }
                }

                var judged = beyond
                    ? Judgment.Beyond(keys.Count, candidates.Count)
                    : Judgment.Of(candidates, forms, keys, deletions ?? Array.Empty<byte[]>(), nodes, only);
                return new StoreReading(tags, passing, keys, judged, candidates, deletions ?? Array.Empty<byte[]>());
            }
            finally
            {
                // The keys are the forms' own, kept with them and overwritten when they are let
                // go: nothing of a key is copied here. Every form made is handed to `next`, also
                // where something here threw, so that whoever let go of `next` overwrites the
                // keys of every form it does not keep.
                for (var at = 0; at < forms.Count; at++)
                {
                    foreach (var form in forms[at])
                    {
                        form.Done();
                        if (next != null)
                        {
                            next.Keep(candidates[at].Hex, form);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Whether an entry under this identifier is the store's to the API: its first three bytes
        /// are the tag of a kind under a key found, or some version of it passes its check under
        /// a key found, `STORE.md` §633.
        /// </summary>
        public bool Holds(byte[] identifier)
        {
            if (identifier == null)
            {
                return false;
            }

            return _tags.Contains(StoreFormat.TagNumber(identifier)) || _passing.Contains(Hex.Of(identifier));
        }

        /// <summary>
        /// The form of a version, read again from its strings where it was kept from an earlier
        /// reading and has not been asked about every one of these keys, so that no answer is
        /// ever given without the text it is about.
        /// </summary>
        private static StoreChecked Ready(StoreChecked[] forms, int index, StoreCandidate candidate, IReadOnlyList<FoundKey> keys)
        {
            var form = forms[index];
            if (keys == null || form.Readable || form.Asked(keys))
            {
                return form;
            }

            form = StoreChecked.Read(candidate.Versions[index]);
            forms[index] = form;
            return form;
        }

        private static bool Checks(StoreChecked form, IEnumerable<FoundKey> keys, byte[] entry)
        {
            return keys.Any(key => form.Checks(key, entry));
        }
    }
}
