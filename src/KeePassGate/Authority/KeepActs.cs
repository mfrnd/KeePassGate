using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Store;

namespace KeePassGate.Authority
{
    /// <summary>
    /// The act that keeps the store under a single key among several keys found, `STORE.md` §649:
    /// under each other key found a stop, a keep record naming the key kept that no summary entry
    /// restates; then, under the key kept, a keep record naming each other key found, each naming
    /// in `after` every keep record the reading read under any key found and every stop of the
    /// same write. Its write restates every keep record under the key kept, a stop a store started
    /// again or kept wrote there among them, records every former recycle bin the stores set aside
    /// hold out of reach, and deletes nothing under any other key, `StoreWrite`.
    /// </summary>
    /// <remarks>
    /// **Every other key found, standing or set aside**, never the standing keys alone: a key set
    /// aside by a key the keep sets aside would stand again beside the key kept, its rules and
    /// clients with it (`measured-kept-store` K13).
    ///
    /// **The stop under each key set aside** is the stop a store started again writes, `STORE.md`
    /// §632: while the key kept is found, the keep records under it name the stop in `after`, so
    /// it counts for nothing; once that key is lost by hand, each store set aside stands alone and
    /// is stopped by its stop, rather than served (`measured-kept-store` 15).
    ///
    /// **Composed once, at the press**, as every command on the authority is, and held at the
    /// write to the keys found then: a key found that it names nothing for leaves it out,
    /// `StoreWrite`, since that key would stand beside the key kept.
    ///
    /// **A store is kept only where the plugin may write it**, judged over the planned write and
    /// not over the store under the key alone (`measured-kept-store` 11): whole and of the
    /// plugin's format after the write, a store stopped by a stop alone among them, which the
    /// keep restates, and a store past the line compacted first in the same write.
    /// </remarks>
    internal static class KeepActs
    {
        /// <summary>The log's name for the act.</summary>
        public const string Name = "Keep store";

        /// <summary>
        /// The act keeping the store under the key named, composed over this reading, or null with
        /// why in <paramref name="refused"/>: a reading that judges no key, a key found nowhere, and
        /// a single key found, or the key named already the only key that stands.
        /// </summary>
        /// <remarks>
        /// **It counts the clients the stores it sets aside admitted only when asked**,
        /// `StoreAct.Admitted`, which the store that takes its write asks once the write is taken,
        /// for the audit's line, `StoreWrite.CountKept`: a keep is planned for every row of the
        /// choice of a store, and again at the press and at the write, and none of those plans
        /// counts.
        /// </remarks>
        public static StoreAct Keep(StoreReading reading, string keyName, out string refused)
        {
            refused = StoreWrite.KeepRefused(reading, keyName);
            if (refused != null)
            {
                return null;
            }

            var kept = reading.Found.First(found => found.Name == keyName);
            var others = reading.Found.Where(found => found.Name != keyName).ToList();
            var key = (byte[])kept.Bytes.Clone();
            try
            {
                var stops = others
                    .Select(found => StoreRecord.Compose(found.Bytes, StoreKinds.Kept, new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        { StoreKinds.Key, keyName },
                        { StoreKinds.After, string.Empty },
                    }))
                    .ToList();
                var after = string.Join(" ", reading.KeptRead.Concat(stops.Select(stop => stop.Hex))
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal));
                var records = new List<StoreRecord>(stops);
                records.AddRange(others.Select(found => StoreRecord.Compose(key, StoreKinds.Kept, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { StoreKinds.Key, found.Name },
                    { StoreKinds.After, after },
                })));
                var setAside = others.Select(found => found.Name).ToList();
                return new StoreAct(Name, key, keyName, records, null, admitted: read => Admitted(read, setAside), keeps: true);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        /// <summary>
        /// The reason the store under the key named cannot be kept, or null where its keep's write
        /// would be taken and leave exactly that key standing over a store that is whole. The keep
        /// is composed and planned over the reading as the write plans it, at the store's line, and
        /// the store it leaves is read in memory. A row of the choice states this reason, and a
        /// keep is refused for it before anything is held or written.
        /// </summary>
        /// <param name="line">The line of the store the write goes into, `IGateStore.Line`.</param>
        /// <param name="kept">
        /// The store under the key read as if that key were kept, `StoreReading.AsIf`, which the
        /// caller holds and lets go; null for a reading of its own made here.
        /// </param>
        public static KeepRefusal Unkeepable(StoreReading reading, string keyName, int line, StoreReading kept)
        {
            string refused;
            var act = Keep(reading, keyName, out refused);
            if (act == null)
            {
                return new KeepRefusal(KeepRefusal.Refused, refused);
            }

            try
            {
                return Unkept(reading, act, line, kept);
            }
            finally
            {
                act.Forget();
            }
        }

        /// <summary>
        /// The reason this keep, composed over this reading, would not keep its store, or null
        /// where its write would be taken and leave the key kept standing alone over a store that
        /// is whole with room for its next write, `STORE.md` §649. The keep is planned as the write
        /// plans it, a compaction first past the line, and the store is read as the write leaves
        /// it. A keep that would take the last item is refused as full by the write itself
        /// (`measured-kept-store` K10).
        /// </summary>
        /// <remarks>
        /// **A single reading as if the key were kept, and a single reading of what the write
        /// leaves**: the plan and the compaction due beside it are made over the reading given, or
        /// made here, and the plan reads what its write leaves once, to tell whether that store has
        /// room, and hands that reading's answers on, `StoreWrite.Left`. **Each of those readings
        /// takes the checked forms of the reading it is made from**, `StoreReading.AsIf` and
        /// `StoreReading.AsApplied`: a version that reading checked under every key found is not
        /// checked again, and what each checks afresh is the keep's own records and a version of
        /// an entry's history that reading did not check under every key. Read again for each,
        /// the question over thirty-two keys beside ten thousand entries held KeePass's thread for
        /// 4.9 seconds, read once for 2.2, and with the forms taken for 0.71 to 0.78 in series
        /// where it took 2.55 without them, measured in Release (`FINDINGS.md` section 22).
        /// </remarks>
        /// <param name="kept">
        /// The store under the key the act keeps read as if that key were kept, which the caller
        /// holds and lets go; null for a reading of its own made here.
        /// </param>
        public static KeepRefusal Unkept(StoreReading reading, StoreAct act, int line, StoreReading kept)
        {
            using (var made = kept == null && reading != null ? reading.AsIf(act.KeyName) : null)
            {
                var asIf = kept ?? made;
                var write = CompactActs.Planned(reading, new[] { act }, GateVersion.Current, line, asIf);
                if (write.Refused != null)
                {
                    return new KeepRefusal(write.NoRoom ? KeepRefusal.Full : KindOf(asIf), write.Refused);
                }

                // A write of nothing leaves the store as it stands, where the key kept is not the
                // only key that stands, or the keep would have been refused before it was planned.
                var left = write.Left;
                if (left == null || left.Standing.Count != 1 || left.Standing[0] != act.KeyName)
                {
                    return new KeepRefusal(KeepRefusal.NotAlone, "the key kept would not stand alone after the keep");
                }

                return left.IsWhole
                    ? null
                    : new KeepRefusal(KindOf(left.State), "the store kept would be " + (StoreWords.Of(left.State) ?? StoreWords.Stopped) + ": " + left.Reason);
            }
        }

        /// <summary>
        /// The kind of a refusal of the write itself that is not for want of room: the state of the
        /// store under the key read as if it were kept, where that state is what the write refuses.
        /// </summary>
        private static string KindOf(StoreReading asIf)
        {
            if (asIf == null || asIf.IsWhole || StoreWrite.StoppedByKeepsAlone(asIf))
            {
                return KeepRefusal.Refused;
            }

            return KindOf(asIf.State);
        }

        private static string KindOf(StoreState state)
        {
            switch (state)
            {
                case StoreState.Outdated:
                    return KeepRefusal.Outdated;
                case StoreState.Frozen:
                    return KeepRefusal.Full;
                default:
                    return KeepRefusal.Stopped;
            }
        }

        /// <summary>
        /// The number of clients the stores under the keys a keep sets aside admit, each read as if
        /// its key were kept, `ClientReaches.Admitted`. The audit records this count for a store
        /// kept. Each reading takes the checked forms of the writer's, `StoreReading.AsIf`, so each
        /// store costs a read of its authority, and no version is checked again.
        /// </summary>
        private static int Admitted(StoreReading reading, IReadOnlyList<string> setAside)
        {
            var now = DateTimeOffset.UtcNow;
            var clients = 0;
            foreach (var name in setAside)
            {
                using (var alone = reading.AsIf(name))
                {
                    clients += Ui.ClientReaches.Admitted(alone, now);
                }
            }

            return clients;
        }
    }

    /// <summary>
    /// A refusal to keep a store, `STORE.md` §649: its kind, which is the word a row of the choice
    /// of a store shows in its state column, and its reason, shown in the row's tooltip and in the
    /// line under the list.
    /// </summary>
    internal sealed class KeepRefusal
    {
        /// <summary>The store kept would have no room for its next write, or the write has none.</summary>
        public const string Full = "full";

        /// <summary>The store under the key is, or would be, outdated.</summary>
        public const string Outdated = "outdated";

        /// <summary>The store under the key is, or would be, stopped for anything but a stop.</summary>
        public const string Stopped = "stopped";

        /// <summary>The key kept would not stand alone after the keep.</summary>
        public const string NotAlone = "not alone";

        /// <summary>The keep or its write is refused for anything else.</summary>
        public const string Refused = "refused";

        public KeepRefusal(string kind, string reason)
        {
            Kind = kind;
            Reason = reason;
        }

        /// <summary>The word of the refusal, a constant of this class.</summary>
        public string Kind { get; private set; }

        /// <summary>
        /// The reason the store cannot be kept, a phrase with no period at its end.
        /// </summary>
        public string Reason { get; private set; }
    }
}
