using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KeePassGate.Store;

namespace KeePassGate.Authority
{
    /// <summary>
    /// The act that compacts the store, `STORE.md` §643: a ledger of replaced entries naming every
    /// summary entry the next summary entry would name, everything the ledgers in force name,
    /// every ledger present and every version a version in force names in `after`, and carrying
    /// every statement of a certificate taken away in force,
    /// which its write writes before a summary entry that names nothing and holds no item for a
    /// statement the ledger carries, `StoreWrite`.
    /// </summary>
    /// <remarks>
    /// **It changes no answer.** The items its write restates are composed over the store before
    /// the ledger, as every write's are, so a version that only a replaced summary entry restated
    /// stands after the compaction as before, `STORE.md` §611.
    ///
    /// **Composed again over every later reading**, `StoreAct.Again`: a summary entry that lands
    /// under the dialog, from a pairing or from a merge, is named by the ledger written at OK, so
    /// what the press showed decides nothing of what is written.
    ///
    /// **A compaction is refused where there is nothing to do**: where the next summary entry would
    /// name no more than the summary entries in force, at most a single ledger is present, and a
    /// ledger in force carries every statement in force and names everything a version in force
    /// names in `after`, as right after a compaction or a seal. It is refused as well on a store
    /// that is not whole, which only the seal writes into, and where the store it leaves would
    /// still be full, `STORE.md` §643: a compaction takes the names of the summary entry and, of
    /// its items, the statements of certificates taken away, so it gives no room to a store that is
    /// full for want of item names that are none of those.
    /// </remarks>
    internal static class CompactActs
    {
        /// <summary>The log's name for the act.</summary>
        public const string Name = "Compact store";

        /// <summary>
        /// The reason a compaction is refused where it would name nothing that is not named
        /// already.
        /// </summary>
        public const string Nothing = "there is nothing to compact";

        /// <summary>
        /// The reason a compaction is refused where the store it leaves would have no room either.
        /// </summary>
        public const string StillFull = "the items compacting keeps would still fill the store";

        /// <summary>
        /// The act compacting the store this reading holds, or null with why in
        /// <paramref name="refused"/>: a store that is not whole, and a store with nothing to
        /// compact.
        /// </summary>
        public static StoreAct Compact(StoreReading reading, out string refused)
        {
            return Composed(reading, false, out refused);
        }

        /// <summary>
        /// The plan of a write of the plugin's own, `STORE.md` §643: where the store has reached
        /// <paramref name="line"/>, the compaction composed over this very reading and written
        /// first, before these acts, in a single write with a single summary entry; these acts
        /// alone otherwise.
        /// </summary>
        /// <remarks>
        /// **A compaction is due where the write's own reading is whole**, frozen or not, the next
        /// summary entry names <paramref name="line"/> or more summary entries or its items have
        /// reached the share at which the store compacts itself where those a compaction keeps are
        /// below it, `StoreRoom.ItemsDue`, and the compaction has something to do, `Compact`;
        /// **never beside a compaction already among the acts**, which is the
        /// compaction of that write, **nor beside Seal store again or Start store again**, the
        /// first writing a ledger of its own over a stopped store and the second setting aside
        /// the store it would compact. **Beside a keep**, the compaction is of the store under the
        /// key kept, and is written right after the keep, `STORE.md` §649.
        ///
        /// **A write that does not apply compacts nothing**: the acts are planned alone first, and
        /// a write refused for anything but its room, or with nothing left to write, is answered
        /// as it was. **Written with the compaction only where every act the write takes alone is
        /// taken beside it**, and the compaction is left out otherwise and the acts planned alone,
        /// a compaction whose write the key or a ceiling refuses among them; so a store full for
        /// want of names, or of items a compaction moves, is given room by a write of the plugin's
        /// own, and a store full for want of an item a compaction keeps refuses as before.
        /// </remarks>
        /// <param name="plugin">The plugin's own version, as <see cref="StoreWrite.Plan"/> takes it.</param>
        /// <param name="line">
        /// The number of summary entries the next summary entry has to name for a write to compact
        /// first: <see cref="StoreRoom.Line"/> wherever the plugin writes.
        /// </param>
        /// <param name="kept">
        /// For a keep, the store under the key it keeps read as if that key were kept, which the
        /// caller holds and lets go, and which the compaction due and every plan here are made
        /// over, `StoreWrite.Plan`; null for a reading of their own, and for any other write.
        /// </param>
        public static StoreWrite Planned(StoreReading reading, IReadOnlyList<StoreAct> acts, string plugin, int line, StoreReading kept = null)
        {
            var compaction = Due(reading, acts, line, kept);
            if (compaction == null)
            {
                return StoreWrite.Plan(reading, acts, plugin, kept);
            }

            try
            {
                var alone = StoreWrite.Plan(reading, acts, plugin, kept);
                if ((alone.Refused != null && !alone.NoRoom) || alone.Empty)
                {
                    return alone;
                }

                // Right after a keep, which is the first act of its write, and first otherwise.
                var first = StoreWrite.Plan(
                    reading,
                    acts[0].Keeps ? new[] { acts[0], compaction }.Concat(acts.Skip(1)).ToList() : new[] { compaction }.Concat(acts).ToList(),
                    plugin,
                    kept);
                var taken = alone.Refused == null ? alone.Taken.Count : acts.Count - alone.LeftOut.Count;
                return first.Refused == null && first.Compacted != null && first.Taken.Count == taken + 1 ? first : alone;
            }
            finally
            {
                compaction.Forget();
            }
        }

        /// <summary>
        /// The compaction a write of these acts over this reading makes first, `Planned`, or null
        /// where none is due.
        /// </summary>
        private static StoreAct Due(StoreReading reading, IReadOnlyList<StoreAct> acts, int line, StoreReading kept)
        {
            if (reading == null || acts == null || acts.Count == 0 || acts.Any(act => act.Compacts || act.Seals || act.Starts))
            {
                return null;
            }

            // A keep's write goes into the store under the key kept, read as if that key stood
            // alone, `STORE.md` §649: the compaction due is that store's.
            if (acts[0].Keeps)
            {
                if (kept != null)
                {
                    return DueOver(kept, line);
                }

                using (var made = reading.AsIf(acts[0].KeyName))
                {
                    return made == null ? null : DueOver(made, line);
                }
            }

            return DueOver(reading, line);
        }

        /// <summary>The compaction due over this reading, the store a write goes into, or null.</summary>
        private static StoreAct DueOver(StoreReading reading, int line)
        {
            if (!reading.IsWhole || reading.InForce == null || (reading.InForce.Room.Named < line && !reading.InForce.Room.ItemsDue))
            {
                return null;
            }

            string refused;
            return Composed(reading, true, out refused);
        }

        /// <summary>
        /// The log's account of a compaction that landed, from the write itself: how many summary
        /// entries replaced its ledger took the names of, how many names its ledger took in all,
        /// each ledger it folded by the first characters of its identifier, and how many statements
        /// of certificates taken away its ledger carries and took out of the summary entry,
        /// `STORE.md` §643.
        /// </summary>
        public static string Told(StoreCompacted compacted)
        {
            var folded = compacted.Folded.Select(CertificateDigest.Shorten).ToList();
            return Name + (compacted.Automatic
                       ? ", made first by a write of the plugin's own, since the store reached " + StoreRoom.CompactsAt.ToString(CultureInfo.InvariantCulture) + "% of its room"
                       : string.Empty)
                   + ": the names of " + compacted.Replaced.ToString(CultureInfo.InvariantCulture)
                   + " summary entries replaced moved into the ledger of replaced entries, which names "
                   + compacted.Named.ToString(CultureInfo.InvariantCulture)
                   + " identifiers; ledgers folded " + (folded.Count == 0 ? "none" : string.Join(", ", folded))
                   + "; the statements of certificates taken away it carries " + compacted.Carried.ToString(CultureInfo.InvariantCulture)
                   + ", of them moved out of the summary entry " + compacted.Moved.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The act compacting the store, pressed or made first by a write, or null with why.</summary>
        private static StoreAct Composed(StoreReading reading, bool automatic, out string refused)
        {
            refused = Refusal(reading);
            if (refused != null)
            {
                return null;
            }

            var inForce = reading.InForce;
            var names = Names(inForce);
            var key = (byte[])inForce.Key.Bytes.Clone();
            try
            {
                var ledger = StoreRecord.Compose(key, StoreKinds.Replaced, new Dictionary<string, string>(StringComparer.Ordinal), names: names, statements: inForce.Carrying);
                return new StoreAct(Name, key, inForce.Key.Name, new[] { ledger }, null, automatic ? null : (Func<StoreReading, StoreAct>)Again, compacts: true, automatic: automatic);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        /// <summary>
        /// The reason no compaction is composed over this reading, or null where one is composed.
        /// It is refused where the store is not whole, and where there is nothing to compact: the
        /// next summary entry would name no more than the summary entries in force, at most a
        /// single ledger is present, and a ledger in force carries every statement in force and
        /// names everything a version in force names in `after`, `STORE.md` §617. While a version
        /// names what no ledger names, a compaction moves it.
        /// </summary>
        private static string Refusal(StoreReading reading)
        {
            if (reading == null || !reading.IsWhole || reading.InForce == null)
            {
                return reading == null || reading.InForce == null
                    ? "the database holds no store to compact"
                    : "the store is " + (StoreWords.Of(reading.State) ?? StoreWords.Stopped) + ", and only Seal store again writes into a store that is not whole";
            }

            return NothingLeft(reading.InForce) ? Nothing : null;
        }

        /// <summary>
        /// Whether a compaction of this store would name nothing it does not name already, as
        /// <see cref="Refusal"/> asks it of a whole store: what a version in force names in
        /// `after`, which walks every name of every version in force, asked last.
        /// </summary>
        private static bool NothingLeft(StoreInForce inForce)
        {
            var heads = new HashSet<string>(inForce.HeadsInForce.Select(head => head.Hex), StringComparer.Ordinal);
            return inForce.After.All(heads.Contains)
                   && inForce.Ledger.Present.Count <= 1
                   && inForce.Room.Movable == 0
                   && inForce.VersionNames().All(inForce.Ledger.Replaced);
        }

        /// <summary>
        /// The identifiers a ledger written over this store names, `STORE.md` §611 and §617: what
        /// the next summary entry would name, everything the ledgers in force name, every ledger
        /// present, and everything a version in force names in `after`, each once.
        /// </summary>
        internal static IReadOnlyCollection<string> Names(StoreInForce inForce)
        {
            var names = new HashSet<string>(inForce.After, StringComparer.Ordinal);
            names.UnionWith(inForce.Ledger.Names().Select(identifier => identifier.ToString()));
            names.UnionWith(inForce.Ledger.Present.Select(ledger => ledger.Hex));
            names.UnionWith(inForce.VersionNames().Select(identifier => identifier.ToString()));
            return names;
        }

        /// <summary>
        /// The store as this compaction's write would leave it, read in memory, for the caller to
        /// let go; or null with why in <paramref name="refused"/> where the write would not be
        /// taken or would not leave the store whole: what the dialog shows, asked before it opens,
        /// so that no dialog is shown over a compaction OK could not write.
        /// </summary>
        public static StoreReading Compacted(StoreReading reading, StoreAct act, out string refused)
        {
            refused = null;
            var write = StoreWrite.Plan(reading, new[] { act }, GateVersion.Current);
            if (write.Refused != null)
            {
                refused = write.Refused;
                return null;
            }

            var applied = write.Applied(reading.Candidates, reading.Deletions);
            var compacted = StoreReading.Afresh(applied.Key, applied.Value);
            if (compacted.State == StoreState.Whole)
            {
                return compacted;
            }

            refused = compacted.State == StoreState.Frozen
                ? StillFull
                : "the compacted store would be " + (StoreWords.Of(compacted.State) ?? "without a store key") + ": " + compacted.Reason;
            compacted.Dispose();
            return null;
        }

        /// <summary>
        /// Whether a client's write into the store this reading holds is answered `frozen`,
        /// `STORE.md` §656: the store has no room for its next write, and the compaction a write of
        /// the plugin's own makes first, `Planned`, gives it none, as for a store with no item left
        /// once the statements are moved, <see cref="LeftWithoutRoom"/>. A store full for want of
        /// the names of its summary entry, or of items a compaction moves, is past every line, so
        /// the client's write compacts first and is taken.
        /// </summary>
        /// <remarks>
        /// **Answered as <see cref="LeftWithoutRoom"/> answers, with the room asked first**: a
        /// frozen store is whole, and its compaction leaves it without room where it leaves no
        /// entry holding the key or no item, whatever is left to compact, so the names of every
        /// version in force are walked only for a store whose compaction would leave it both,
        /// where whether anything is left to compact decides. A store frozen right after a
        /// compaction that gave it no room is answered by its items alone, at every hold of a
        /// client's write. *Held by* `CompactActsTests`, against <see cref="LeftWithoutRoom"/>.
        /// </remarks>
        public static bool Frozen(StoreReading reading)
        {
            if (reading == null || reading.State != StoreState.Frozen)
            {
                return false;
            }

            return reading.InForce == null || Kept(reading.InForce) != null || NothingLeft(reading.InForce);
        }

        /// <summary>
        /// The reason the compaction of the store this reading holds would leave it with no room
        /// for its next write, or null where it would leave room, `STORE.md` §643. The answer is
        /// the one <see cref="Withheld"/> gives for a frozen store, without composing, planning or
        /// applying anything.
        /// </summary>
        /// <remarks>
        /// **Asked in every hold of a client's write**, the guard's, the pairing dialog's and the
        /// write's own turn, so it reads only what the reading counts: planning a compaction over a
        /// store frozen for want of an item held KeePass's thread for most of a second
        /// (`FINDINGS.md` section 22). **A compaction frees every name of the summary entry and, of
        /// its items, the statements its ledger carries**, `StoreRoom.Movable`, so the store it
        /// leaves has room where an item is left once those are moved. Items of replaced versions
        /// that it drops as well are not counted, so at the ceiling of items a store can be judged
        /// frozen that a pressed compaction gives room. Of the
        /// entries that hold the store key, its write deletes only an authority a retirement
        /// names and an entry its ledger or a ledger in force names, `StoreWrite.Plan` step 4, so
        /// the key guard is asked of the entries holding the key less those. *Held by*
        /// `CompactActsTests`, against <see cref="Withheld"/> over frozen stores of each kind.
        /// </remarks>
        internal static string LeftWithoutRoom(StoreReading reading)
        {
            var refused = Refusal(reading);
            if (refused != null)
            {
                return refused;
            }

            return Kept(reading.InForce);
        }

        /// <summary>
        /// The reason the compaction of this store would leave it with no room for its next write,
        /// judged by what it keeps, or null where it would leave room: no entry holding the store
        /// key, or no item left once the statements are moved.
        /// </summary>
        private static string Kept(StoreInForce inForce)
        {
            if (!KeyStays(inForce))
            {
                return StoreWrite.LeavesNoKey;
            }

            return inForce.Room.ItemsLeftCompacted == 0 ? StillFull : null;
        }

        /// <summary>
        /// Whether an entry holding the store key stays where a compaction's write is made over
        /// this store, `STORE.md` §632: an entry holding it that the write does not delete.
        /// </summary>
        private static bool KeyStays(StoreInForce inForce)
        {
            var named = new HashSet<string>(inForce.After, StringComparer.Ordinal);
            named.UnionWith(inForce.Ledger.Present.Select(ledger => ledger.Hex));
            var retired = inForce.Taken(StoreKinds.Retired);
            return inForce.Records.Any(record => record.Form.StoreKey != null
                                                 && record.Form.StoreKey.Name == inForce.Key.Name
                                                 && !record.Is(StoreKinds.Head)
                                                 && !(record.Is(StoreKinds.Authority) && retired.Contains(record.Form.Member(StoreKinds.Id)))
                                                 && !named.Contains(record.Hex)
                                                 && !inForce.Ledger.Replaced(record.Hex));
        }

        /// <summary>
        /// The reason the store this reading holds is not compacted, or null where a compaction's
        /// write would be taken and leave the store whole. The Store page withholds the press for
        /// this reason.
        /// </summary>
        public static string Withheld(StoreReading reading)
        {
            string refused;
            var act = Compact(reading, out refused);
            if (act == null)
            {
                return refused;
            }

            try
            {
                using (Compacted(reading, act, out refused))
                {
                    return refused;
                }
            }
            finally
            {
                act.Forget();
            }
        }

        /// <summary>The act composed again over a later reading, or null where nothing is left to compact there.</summary>
        private static StoreAct Again(StoreReading reading)
        {
            string refused;
            return Compact(reading, out refused);
        }
    }
}
