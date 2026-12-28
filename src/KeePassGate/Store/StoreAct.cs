using System;
using System.Collections.Generic;
using System.Linq;

namespace KeePassGate.Store
{
    /// <summary>
    /// One act on the store, composed when it is asked for: the records it writes, the key they are
    /// under, the name the log gives the act, and its ground, `STORE.md` §627.
    /// </summary>
    /// <remarks>
    /// **Composed when it is asked for, and held to its ground at the write.** The tab buffers an
    /// act until its dialog's OK, and the store can change meanwhile: an act whose ground went is
    /// left out and named, as a Recreate of an authority that no longer stands. An act on a client,
    /// on a certificate or about a profile name holds what is to be done, <see cref="Again"/>: it
    /// is composed again over the store as it stands at each read of the buffer and at OK, and has
    /// no ground: a revocation is always written, a certificate taken away is written unless
    /// nothing of it is left to end by then, and a name is written where the store still calls
    /// for it.
    /// </remarks>
    public sealed class StoreAct
    {
        private readonly byte[] _key;
        private readonly Func<StoreGround, string> _ground;

        /// <summary>An act of these records under this key, held to this ground.</summary>
        /// <param name="name">The name the log gives the act.</param>
        /// <param name="key">The store key its records are composed under; the act keeps a copy.</param>
        /// <param name="against">
        /// The name of the store key that stood where the act was composed, which is the key its
        /// records are under; null where none stood and the act brings a new key.
        /// </param>
        /// <param name="records">Its records, in the order they are written.</param>
        /// <param name="ground">
        /// Answers the reason the act no longer applies to a store as it stands, or null where it
        /// applies. Null for an act with no ground.
        /// </param>
        /// <param name="again">
        /// The act composed again against a reading that holds a store key, or null where nothing
        /// is left of it to write there; null for an act composed once, at its press.
        /// </param>
        /// <param name="seals">
        /// Whether the act seals a stopped store again, `STORE.md` §625: written first in its
        /// write, which deletes every entry that is damage, and the only act that may hold no
        /// record, since its write's summary entry is what it writes.
        /// </param>
        /// <param name="leftOut">
        /// The parts left out as the act was composed, each with its reason, for the log. Null for
        /// none.
        /// </param>
        /// <param name="starts">
        /// Whether the act starts the store again under its key, `STORE.md` §632: its records are
        /// a stop under each key found, then the authority holding its key and a keep record for
        /// each key found, and its write reads nothing of the store but the keys found.
        /// </param>
        /// <param name="admitted">
        /// For an act that starts the store again, how many clients a reading of the store admits,
        /// asked of the store its write is planned over, for what the write tells of itself; null
        /// for every other act.
        /// </param>
        /// <param name="compacts">
        /// Whether the act compacts the store, `STORE.md` §643: its record is a ledger of replaced
        /// entries, written first in its write over a store that is whole.
        /// </param>
        /// <param name="automatic">
        /// Whether the act is a compaction a write of the plugin's own made first because the
        /// store reached its line, `STORE.md` §643, rather than a compaction pressed.
        /// </param>
        /// <param name="keeps">
        /// Whether the act keeps the store under its key among several keys found, `STORE.md`
        /// §649: its records are a stop under each other key found, then a keep record naming
        /// each, and its write is planned over the store under its key read as if that key stood
        /// alone. For such an act <paramref name="admitted"/> counts the clients the stores it
        /// sets aside admit.
        /// </param>
        internal StoreAct(
            string name,
            byte[] key,
            string against,
            IReadOnlyList<StoreRecord> records,
            Func<StoreGround, string> ground,
            Func<StoreReading, StoreAct> again = null,
            bool seals = false,
            IReadOnlyList<string> leftOut = null,
            bool starts = false,
            Func<StoreReading, int> admitted = null,
            bool compacts = false,
            bool automatic = false,
            bool keeps = false)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            if (records == null || (records.Count == 0 && !seals))
            {
                throw new ArgumentException("An act writes a record at least.", nameof(records));
            }

            Name = name;
            _key = (byte[])key.Clone();
            KeyName = StoreFormat.KeyName(_key);
            if (against != null && !string.Equals(against, KeyName, StringComparison.Ordinal))
            {
                throw new ArgumentException("An act composed against a store key has its records under that key.", nameof(against));
            }

            Against = against;
            Records = records.ToList();
            _ground = ground;
            Again = again;
            Seals = seals;
            Starts = starts;
            Keeps = keeps;
            Compacts = compacts;
            Automatic = compacts && automatic;
            Admitted = admitted;
            LeftOut = (leftOut ?? Array.Empty<string>()).ToList();
        }

        /// <summary>
        /// Whether the act seals a stopped store again, `STORE.md` §625: the only act a write takes
        /// over a stopped store, and only as its first.
        /// </summary>
        internal bool Seals { get; private set; }

        /// <summary>
        /// Whether the act starts the store again under a new key, `STORE.md` §632: taken over a
        /// store in which keys are found and judged, whatever its state, and setting every key
        /// found aside.
        /// </summary>
        internal bool Starts { get; private set; }

        /// <summary>
        /// Whether the act keeps the store under its key among several keys found, `STORE.md`
        /// §649: taken only as the first act of its write, over a reading whose keys are found and
        /// judged, and setting every other key found aside.
        /// </summary>
        internal bool Keeps { get; private set; }

        /// <summary>
        /// Whether the act compacts the store, `STORE.md` §643: taken over a store that is whole,
        /// and only as the first act of its write, or the second, right after a keep.
        /// </summary>
        internal bool Compacts { get; private set; }

        /// <summary>
        /// Whether the act is a compaction a write of the plugin's own made first, at the store's
        /// line, `STORE.md` §643: never held, never pressed, and written with the acts of the
        /// write it was made for.
        /// </summary>
        internal bool Automatic { get; private set; }

        /// <summary>
        /// Counts the clients a reading admits: those of the store for an act that starts the store
        /// again, and those of the stores set aside for a keep. The act's composer supplies it,
        /// since who is admitted is the composer's question. It is asked of the store the write is
        /// planned over. Null for every other act.
        /// </summary>
        internal Func<StoreReading, int> Admitted { get; private set; }

        /// <summary>
        /// The parts left out as the act was composed, each with its reason, as the log names them.
        /// </summary>
        internal IReadOnlyList<string> LeftOut { get; private set; }

        /// <summary>The name the log gives the act.</summary>
        internal string Name { get; private set; }

        /// <summary>The records the act writes.</summary>
        internal IReadOnlyList<StoreRecord> Records { get; private set; }

        /// <summary>The name of the key its records are under, `StoreFormat.KeyName`.</summary>
        internal string KeyName { get; private set; }

        /// <summary>
        /// The name of the store key that stood where the act was composed, or null where none
        /// stood and the act brings a new key.
        /// </summary>
        internal string Against { get; private set; }

        /// <summary>
        /// Composes the act again as a reading that holds a store key calls for it, under that key,
        /// and answers null where nothing is left of it to write there. The property itself is null
        /// for an act composed once, at its press, as an act of the authority's is.
        /// </summary>
        /// <remarks>
        /// The act's composer gives it, so that whoever holds an act composes it again without
        /// knowing the family it comes from. A reading that holds no store key is not asked: an act
        /// held there stays as it was pressed, and the write leaves it out for its key.
        /// </remarks>
        internal Func<StoreReading, StoreAct> Again { get; private set; }

        /// <summary>A copy of the key its records are under, for a write that starts a store with it.</summary>
        internal byte[] Key()
        {
            return (byte[])_key.Clone();
        }

        /// <summary>
        /// The reason the act no longer applies to the store as the ground has it, or null where it
        /// applies.
        /// </summary>
        internal string RefusalOn(StoreGround ground)
        {
            return _ground == null ? null : _ground(ground);
        }

        /// <summary>Overwrites the key the act holds, once it is dropped.</summary>
        internal void Forget()
        {
            Array.Clear(_key, 0, _key.Length);
        }
    }

    /// <summary>
    /// The ground an act is held to: the store key and the authorities that stand once the acts
    /// before it in the same write are taken, `STORE.md` §627.
    /// </summary>
    internal sealed class StoreGround
    {
        public StoreGround(string keyName, IEnumerable<string> standing)
        {
            KeyName = keyName;
            Standing = new HashSet<string>(standing ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        }

        /// <summary>The name of the store key that stands, or null where no key stands.</summary>
        public string KeyName { get; private set; }

        /// <summary>The `id` of every authority that stands.</summary>
        public ISet<string> Standing { get; private set; }

        /// <summary>The same ground with an act taken: what it adds stands, and what it retires does not.</summary>
        public StoreGround With(StoreAct act)
        {
            var standing = new HashSet<string>(Standing, StringComparer.Ordinal);
            foreach (var record in act.Records)
            {
                if (record.Kind == StoreKinds.Authority)
                {
                    standing.Add(record.Member(StoreKinds.Id));
                }
                else if (record.Kind == StoreKinds.Retired)
                {
                    standing.Remove(record.Member(StoreKinds.AuthorityMember));
                }
            }

            return new StoreGround(KeyName ?? act.KeyName, standing);
        }
    }

    /// <summary>
    /// The result of a write that sealed a stopped store again, `STORE.md` §625, worked out from
    /// the store it was planned over: why that store was stopped, the damaged entries the write
    /// deleted, and the objects their deletion records leave refusing.
    /// </summary>
    public sealed class StoreSealed
    {
        internal StoreSealed(string stopped, IReadOnlyList<string> deleted, IReadOnlyList<string> refusing)
        {
            Stopped = stopped;
            Deleted = deleted;
            Refusing = refusing;
        }

        /// <summary>The reason for the stop, in the store the write was planned over.</summary>
        public string Stopped { get; private set; }

        /// <summary>The identifiers of the damaged entries the write deleted, each with a deletion record.</summary>
        public IReadOnlyList<string> Deleted { get; private set; }

        /// <summary>The objects a damaged version's deletion record leaves refusing until set again.</summary>
        public IReadOnlyList<string> Refusing { get; private set; }
    }

    /// <summary>
    /// The result of a write that started the store again, `STORE.md` §632, worked out from the
    /// store it was planned over: the name of the new key, the name of every key set aside, and how
    /// many clients that store admitted, none of whom the new store admits.
    /// </summary>
    public sealed class StoreStarted
    {
        internal StoreStarted(string key, IReadOnlyList<string> setAside, int clients)
        {
            Key = key;
            SetAside = setAside;
            Clients = clients;
        }

        /// <summary>The name of the key the store was started again under.</summary>
        public string Key { get; private set; }

        /// <summary>The name of every key the start set aside, as the keys were found.</summary>
        public IReadOnlyList<string> SetAside { get; private set; }

        /// <summary>
        /// The number of clients admitted by the store the write was planned over, as the act's
        /// composer counts them, `StoreAct.Admitted`: 0 where nothing was in force, as under
        /// several keys.
        /// </summary>
        public int Clients { get; private set; }
    }

    /// <summary>
    /// The result of a write that kept a store among several, `STORE.md` §649, worked out from the
    /// store it was planned over: the name of the key kept, the name of every other key found, and
    /// how many clients the stores under those keys admitted, none of whom the kept store admits.
    /// </summary>
    public sealed class StoreKeptStore
    {
        internal StoreKeptStore(string key, IReadOnlyList<string> setAside, int clients)
        {
            Key = key;
            SetAside = setAside;
            Clients = clients;
        }

        /// <summary>The name of the key kept.</summary>
        public string Key { get; private set; }

        /// <summary>The name of every key the keep set aside, as the keys were found.</summary>
        public IReadOnlyList<string> SetAside { get; private set; }

        /// <summary>
        /// The number of clients admitted by the stores under the keys set aside, each read as if
        /// its key were kept, as the act's composer counts them, `StoreAct.Admitted`.
        /// </summary>
        public int Clients { get; private set; }
    }

    /// <summary>
    /// The result of a write that compacted the store, `STORE.md` §643, worked out from the store
    /// it was planned over: how many identifiers its ledger of replaced entries names, and how many
    /// of those are summary entries replaced; how many statements of certificates taken away the
    /// ledger carries, and how many of those the write took out of the summary entry; and the
    /// ledgers it folded.
    /// </summary>
    public sealed class StoreCompacted
    {
        internal StoreCompacted(int named, int replaced, int carried, int moved, IReadOnlyList<string> folded, bool automatic)
        {
            Named = named;
            Replaced = replaced;
            Carried = carried;
            Moved = moved;
            Folded = folded;
            Automatic = automatic;
        }

        /// <summary>
        /// The number of statements of certificates taken away in the ledger the write added,
        /// `STORE.md` §611: every statement in force, those the folded ledgers carried among them.
        /// </summary>
        public int Carried { get; private set; }

        /// <summary>
        /// The number of statements in <see cref="Carried"/> that no ledger in force carried before
        /// the write, `StoreRoom.Movable`: the items the write took out of the summary entry, which
        /// the dialog of Compact store counts.
        /// </summary>
        public int Moved { get; private set; }

        /// <summary>
        /// Whether the write compacted first because the store reached its line, `STORE.md` §643,
        /// rather than because the compaction was pressed.
        /// </summary>
        public bool Automatic { get; private set; }

        /// <summary>The number of identifiers named in the ledger the write added.</summary>
        public int Named { get; private set; }

        /// <summary>
        /// The number of replaced summary entries named in the ledger the write added,
        /// `StoreInForce.HeadsReplaced`: the count shown on the Store page and in the dialog of
        /// Compact store.
        /// </summary>
        public int Replaced { get; private set; }

        /// <summary>The identifiers of the ledgers present that the write deleted and its ledger names.</summary>
        public IReadOnlyList<string> Folded { get; private set; }
    }

    /// <summary>
    /// The outcome of a write into the store: taken, or refused and why, and the acts left out.
    /// </summary>
    public sealed class StoreWritten
    {
        private StoreWritten(
            bool taken,
            string reason,
            IReadOnlyList<StoreAct> acts,
            IReadOnlyList<string> leftOut,
            bool wrote,
            bool waits,
            StoreSealed sealedAgain = null,
            StoreStarted started = null,
            StoreCompacted compacted = null,
            StoreKeptStore kept = null)
        {
            Taken = taken;
            Reason = reason;
            Acts = acts ?? Array.Empty<StoreAct>();
            LeftOut = leftOut ?? Array.Empty<string>();
            Wrote = wrote;
            Waits = waits;
            Sealed = sealedAgain;
            Started = started;
            Compacted = compacted;
            Kept = kept;
        }

        /// <summary>
        /// The result of keeping a store among several, where the write did that and was made, or
        /// null. It comes from the write itself, not from a reading before it.
        /// </summary>
        public StoreKeptStore Kept { get; private set; }

        /// <summary>
        /// The result of compacting the store, where the write did that and was made, or null. It
        /// comes from the write itself, not from a reading before it.
        /// </summary>
        public StoreCompacted Compacted { get; private set; }

        /// <summary>
        /// The result of starting the store again, where the write did that and was made, or null.
        /// It comes from the write itself, not from a reading before it.
        /// </summary>
        public StoreStarted Started { get; private set; }

        /// <summary>
        /// The result of sealing a stopped store again, where the write did that and was made, or
        /// null. It comes from the write itself, not from a reading before it.
        /// </summary>
        public StoreSealed Sealed { get; private set; }

        /// <summary>Whether the write was made, with every act it took.</summary>
        public bool Taken { get; private set; }

        /// <summary>The reason nothing was written, or null where the write was made.</summary>
        public string Reason { get; private set; }

        /// <summary>
        /// The message for the operator about a write refused for want of room, `STORE.md` §643:
        /// that the store is full, and what makes room. Null for any other write, and where whoever
        /// made the write does not supply it, as the KPG tab's buffer, whose <see cref="Reason"/>
        /// gives it.
        /// </summary>
        public string Full { get; private set; }

        /// <summary>Each act left out, by its name and why its ground went.</summary>
        public IReadOnlyList<string> LeftOut { get; private set; }

        /// <summary>The acts taken, in the order they were given; none where the write was refused.</summary>
        /// <remarks>
        /// The audit of the KPG tab's OK is written from these, since an act left out wrote
        /// nothing.
        /// </remarks>
        public IReadOnlyList<StoreAct> Acts { get; private set; }

        /// <summary>
        /// Whether anything was written into the database: false where the acts taken cancel out,
        /// as an authority made and retired again does, and where they are held for a dialog's OK.
        /// </summary>
        public bool Wrote { get; private set; }

        /// <summary>
        /// Whether the acts taken are held for a dialog's OK rather than written: what comes of
        /// them is decided there.
        /// </summary>
        public bool Waits { get; private set; }

        internal static StoreWritten Done(
            IReadOnlyList<StoreAct> taken,
            IReadOnlyList<string> leftOut,
            bool wrote,
            StoreSealed sealedAgain = null,
            StoreStarted started = null,
            StoreCompacted compacted = null,
            StoreKeptStore kept = null)
        {
            return new StoreWritten(true, null, taken, leftOut, wrote, false, sealedAgain, started, compacted, kept);
        }

        internal static StoreWritten Waiting(IReadOnlyList<StoreAct> taken, IReadOnlyList<string> leftOut)
        {
            return new StoreWritten(true, null, taken, leftOut, false, true);
        }

        internal static StoreWritten Refused(string reason, IReadOnlyList<string> leftOut = null)
        {
            return new StoreWritten(false, reason, null, leftOut, false, false);
        }

        /// <summary>A write refused for want of room, with why and what the operator is told.</summary>
        internal static StoreWritten NoRoom(string reason, string full, IReadOnlyList<string> leftOut)
        {
            return new StoreWritten(false, reason, null, leftOut, false, false) { Full = full };
        }
    }

    /// <summary>
    /// A database's store as the plugin's own screens and writer reach it: read as it stands, and
    /// written by acts, `STORE.md` §627.
    /// </summary>
    public interface IGateStore
    {
        /// <summary>
        /// The store as it stands, read now, for the caller to let go once it is done with it,
        /// which overwrites the keys the reading found.
        /// </summary>
        StoreReading Read();

        /// <summary>
        /// Writes these acts in a single write, each held to its ground, or nothing, and answers
        /// what came of it.
        /// </summary>
        StoreWritten Write(IReadOnlyList<StoreAct> acts);

        /// <summary>
        /// The reason no write of the operator's is made into this store in this session, whatever
        /// it holds: the dialogs that would take a write back are not watched. The KPG tab then
        /// offers no command on the store. Null where a write may be made.
        /// </summary>
        string Unwritable { get; }

        /// <summary>
        /// The line at which a write into this store compacts it first, `CompactActs.Planned`,
        /// `STORE.md` §643, counted in summary entries that the next summary entry names. Every
        /// plan of a write into the store is judged at this line, the tab's and the authority's
        /// among them. `StoreRoom.Line` for a database's store.
        /// </summary>
        int Line { get; }
    }
}
