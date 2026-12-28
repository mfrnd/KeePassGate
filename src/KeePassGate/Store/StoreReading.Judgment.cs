using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KeePassGate.Store
{
    public sealed partial class StoreReading
    {
        /// <summary>
        /// The state of the store, worked out from the checked forms and the deletion records:
        /// which entries are records under each key found, which key stands, whether the store is
        /// of the plugin's format, whether it is whole, and whether it has room for its next
        /// write, `STORE.md` §621 to §624, §627 and §649 to §651, in the order of §656.
        /// </summary>
        /// <remarks>
        /// **No step follows a list.** `after` is read as the identifiers it names and nothing is
        /// looked up through them, so a list that names itself, or a circle of lists, reads.
        ///
        /// **The cost, with K keys found, at most `StoreFormat.MaxKeys`.** The records: a
        /// lookup for each version of each candidate under each key, from the checked forms. The
        /// keys that stand: a name and a tag for each key and a subject hash for each pair, every
        /// keep relation and every deletion record looked at once, and the marking over K by K
        /// marks between keys, whatever number of keep records the file holds. The marking runs
        /// at most K rounds, each settling in at most K passes of K by K and asking each unmarked
        /// key whether a circle leads back to it, a search of K by K: of the order of K to the
        /// fourth, about a million steps at the ceiling of 32, a few milliseconds. The store's
        /// contents in force, whether it is whole and the room it has: every record and every item
        /// once, through sets, `StoreInForce`. So the reading grows with the store's entries and
        /// their history, and with no power of them.
        /// </remarks>
        private sealed class Judgment
        {
            private Judgment(StoreState state, string reason)
            {
                State = state;
                Reason = reason;
            }

            public StoreState State { get; private set; }

            public string Reason { get; private set; }

            /// <summary>
            /// Whether a later release wrote what holds the store back,
            /// <see cref="StoreReading.Later"/>.
            /// </summary>
            public bool Later { get; private set; }

            /// <summary>Every entry that is damage under the key that stands, in the order the entries were walked.</summary>
            public IReadOnlyList<StoreDamage> Damage { get; private set; } = Array.Empty<StoreDamage>();

            public int Passed { get; private set; }

            /// <summary>
            /// The candidates no single store takes as its own, worked out where they are asked
            /// for: none where no store is judged.
            /// </summary>
            public Func<IReadOnlyList<StoreCandidate>> PassedOver { get; private set; } = () => Array.Empty<StoreCandidate>();

            public int ByHistory { get; private set; }

            /// <summary>The names of the keys that stand, in the order they were found: none where no key is judged.</summary>
            public IReadOnlyList<string> Standing { get; private set; } = Array.Empty<string>();

            /// <summary>
            /// The identifier of every keep record read under any key found, as a record, an item
            /// or a deletion record that tells of a keep record, ascending: none where no key is
            /// judged.
            /// </summary>
            public IReadOnlyList<string> KeptRead { get; private set; } = Array.Empty<string>();

            /// <summary>Whether anything was judged, which past the ceiling on keys nothing is.</summary>
            public bool Judged { get; private set; } = true;

            /// <summary>
            /// The store's contents in force, for a store that is whole or stopped.
            /// </summary>
            public StoreInForce InForce { get; private set; }

            /// <summary>The authorities a word is answered under, `STORE.md` §656.</summary>
            public IReadOnlyList<FoundRecord> Answering { get; private set; } = Array.Empty<FoundRecord>();

            /// <summary>
            /// Whether a retirement under a key that stands names an authority, by its `id` and the
            /// identifier of its entry: none where no key is judged. Worked out while the reading
            /// is made, so that asking it later takes no key.
            /// </summary>
            public Func<string, string, bool> Retires { get; private set; } = (id, entry) => false;

            /// <summary>
            /// A store with more keys than the reading works under: split, with no key judged,
            /// `StoreFormat.MaxKeys`.
            /// </summary>
            /// <remarks>
            /// Its reason names what the operator does about it, which is not what ends an ordinary
            /// split: keeping a store judges keys, and past the ceiling none is, so the entries that
            /// brought those keys are deleted first, `STORE.md` §649.
            /// </remarks>
            public static Judgment Beyond(int keys, int hidden)
            {
                return new Judgment(
                    StoreState.Split,
                    "the database holds " + keys.ToString(CultureInfo.InvariantCulture)
                    + " store keys, more than a store holds, so nothing of the store is judged and all "
                    + hidden.ToString(CultureInfo.InvariantCulture)
                    + " entries that carry a string of the store are hidden; the entries that brought those"
                    + " keys have to be deleted before the store is judged again")
                {
                    Judged = false,
                };
            }

            /// <summary>The store as these forms read under the keys found, beside these deletion records.</summary>
            /// <param name="nodes">The identifier of every group and entry of the tree, or null where there is none.</param>
            /// <param name="only">
            /// The name of a key found to judge the store under as the only key that stands, every
            /// other key found set aside, or null for the marking's own answer.
            /// </param>
            public static Judgment Of(
                IReadOnlyList<StoreCandidate> candidates,
                IReadOnlyList<StoreChecked[]> forms,
                IReadOnlyList<FoundKey> keys,
                IReadOnlyList<byte[]> deletions,
                Func<IEnumerable<byte[]>> nodes,
                string only)
            {
                if (keys.Count == 0)
                {
                    return new Judgment(StoreState.None, "the database holds no store key")
                    {
                        Passed = candidates.Count,
                        PassedOver = () => candidates,
                    };
                }

                // The tags of every kind under each key found, which each key keeps once made, each
                // with the kind it is the tag of; of two kinds whose tags meet, the first.
                var known = keys.Select(Kinds).ToList();
                // The deletion records by their tags, once for every key, `STORE.md` §649, and the
                // entries among the candidates they name, in a single pass over them.
                var named = new HashSet<StoreId>();
                var byTag = ByTag(deletions, keys, candidates, named);

                // Each entry's record under each key found: the first version, in order, that
                // passes under it, `STORE.md` §621 and §622.
                var records = new List<FoundRecord>[keys.Count];
                var damage = new List<StoreDamage>[keys.Count];
                var passed = 0;
                for (var key = 0; key < keys.Count; key++)
                {
                    records[key] = new List<FoundRecord>();
                    damage[key] = new List<StoreDamage>();
                }

                for (var at = 0; at < candidates.Count; at++)
                {
                    var candidate = candidates[at];
                    StoreId identifier;
                    var besideDeletion = StoreId.TryOf(candidate.Identifier, out identifier) && named.Contains(identifier);
                    var any = false;
                    for (var key = 0; key < keys.Count; key++)
                    {
                        for (var index = 0; index < forms[at].Length; index++)
                        {
                            if (forms[at][index].Passes(keys[key], candidate.Identifier))
                            {
                                records[key].Add(new FoundRecord(candidate.Hex, forms[at][index], index, besideDeletion));
                                any = true;
                                break;
                            }
                        }
                    }

                    if (any)
                    {
                        continue;
                    }

                    // A copy of a record is no damage, whatever identifier it was given: a random
                    // identifier begins with a tag by chance.
                    var tag = candidate.Hex.Substring(0, StoreFormat.TagLength * 2);
                    var tagged = false;
                    var copied = forms[at].Any(form => keys.Any(form.Copied));
                    for (var key = 0; key < keys.Count && !copied; key++)
                    {
                        string kind;
                        if (known[key].TryGetValue(tag, out kind))
                        {
                            damage[key].Add(new StoreDamage(candidate, kind));
                            tagged = true;
                        }
                    }

                    if (!tagged)
                    {
                        passed++;
                    }
                }

                // The keep records are read under a single key as well, for what a store started
                // again names in `after`, `STORE.md` §632; they mark nothing there.
                var kept = KeptRelations(keys, records).ToList();
                var told = keys.Count == 1 ? new List<Relation>() : DeletedRelations(keys, byTag).ToList();
                var relations = kept.Concat(told).ToList();
                var standing = StandingOf(keys.Count, relations);

                // Read as if a key were kept: the named key alone stands, whatever the marking
                // answers, and every keep record read is still read under every key found, so that
                // a write planned over this reading names them all, `STORE.md` §649.
                if (only != null)
                {
                    var alone = Enumerable.Range(0, keys.Count).Where(key => string.Equals(keys[key].Name, only, StringComparison.Ordinal)).ToList();
                    if (alone.Count != 1)
                    {
                        throw new ArgumentException("A store is read under a single key only where that key is found.", nameof(only));
                    }

                    standing = alone;
                }

                var standingNames = standing.Select(key => keys[key].Name).ToList();
                var keptRead = relations
                    .Select(relation => relation.Id)
                    .Where(id => id != null)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToList();

                if (standing.Count > 1)
                {
                    // A word is answered under each authority that stands under each key that
                    // stands, `STORE.md` §656: the authorities that stand under each key are worked
                    // out for that, and nothing else of what is in force, so no value of a record
                    // under another key is hashed.
                    var retiring = standing.Select(key => StoreInForce.Retired(keys[key], records[key], byTag)).ToList();
                    return new Judgment(
                        StoreState.Split,
                        "records under " + standing.Count.ToString(CultureInfo.InvariantCulture)
                        + " store keys stand, and the operator has kept no store")
                    {
                        Passed = passed,
                        Standing = standingNames,
                        KeptRead = keptRead,
                        Answering = standing
                            .SelectMany(key => StoreInForce.Standing(keys[key], records[key], byTag))
                            .ToList(),
                        Retires = (id, entry) => retiring.Any(retired => retired(id, entry)),
                    };
                }

                var store = standing[0];
                var keptByDeletion = told.Where(relation => relation.Source == store)
                    .Select(relation => new KeyValuePair<string, string>(relation.Id, keys[relation.Target].Name))
                    .ToList();
                var judged = Store(keys[store], records[store], damage[store], byTag, keptByDeletion, nodes);
                judged.Damage = damage[store];
                judged.Standing = standingNames;
                judged.KeptRead = keptRead;
                judged.Passed = passed;
                var recordsUnder = records[store];
                var damageUnder = damage[store];
                judged.PassedOver = () => PassedOverOf(candidates, recordsUnder, damageUnder);
                judged.ByHistory = records[store].Count(record => record.ByHistory);
                judged.Retires = StoreInForce.Retired(keys[store], records[store], byTag);
                return judged;
            }

            /// <summary>
            /// The candidates that are no record and no damage under the key that stands, in the
            /// order the entries were walked, `STORE.md` §621 and §649: an entry that fails and
            /// is not the store's, a copy of a record, and an entry that passes or is tagged under
            /// a key set aside alone.
            /// </summary>
            /// <remarks>
            /// **Asked of the judgment already made, and deciding nothing.** Worked out from the
            /// records and the damage under that key, so it is the complement of what the store
            /// takes as its own, and wider than <see cref="Passed"/>, which counts as the measured
            /// reading counted, an entry under any key found taken as no entry passed over.
            /// </remarks>
            private static IReadOnlyList<StoreCandidate> PassedOverOf(
                IReadOnlyList<StoreCandidate> candidates, IReadOnlyList<FoundRecord> records, IReadOnlyList<StoreDamage> damage)
            {
                var taken = new HashSet<string>(records.Select(record => record.Hex), StringComparer.Ordinal);
                taken.UnionWith(damage.Select(damaged => damaged.Hex));
                return candidates.Where(candidate => !taken.Contains(candidate.Hex)).ToList();
            }

            /// <summary>
            /// The state of the store under the single key that stands: its format, whether it is
            /// whole, and whether it has room, `STORE.md` §651, §623, §624 and §627.
            /// </summary>
            private static Judgment Store(
                FoundKey key,
                IReadOnlyList<FoundRecord> records,
                IReadOnlyList<StoreDamage> damage,
                IReadOnlyDictionary<int, List<StoreId>> byTag,
                IReadOnlyCollection<KeyValuePair<string, string>> keptByDeletion,
                Func<IEnumerable<byte[]>> nodes)
            {
                // A damaged version is told of as the deletion record the seal would leave for it,
                // `STORE.md` §625, apart from the deletion records the file holds.
                var damagedVersions = new List<StoreId>();
                foreach (var damaged in damage.Where(damaged => damaged.Kind == StoreKinds.Version))
                {
                    StoreId identifier;
                    if (StoreId.TryParse(damaged.Hex, out identifier))
                    {
                        damagedVersions.Add(identifier);
                    }
                }

                var inForce = StoreInForce.Of(key, records, byTag, keptByDeletion, nodes, damagedVersions);

                // A record of a kind the plugin does not know, an item of such a kind, or a
                // version of an object of such a type: outdated, with or without a version
                // record, `STORE.md` §621 and §658.
                var unknown = records.FirstOrDefault(record => record.Form.Unknown || record.Form.UnknownItem);
                if (unknown != null)
                {
                    return Outdated(
                        "the store holds a record of a kind this plugin does not know: " + Short(unknown.Hex), true, inForce);
                }

                // A store of another format, above the plugin's or below it: the plugin reads the
                // form of its own format alone, and a store written before it is started again,
                // `STORE.md` §651 and §652. A store that states no format is judged as it is.
                if (inForce.Format > StoreFormat.Number || (inForce.Format > 0 && inForce.Format < StoreFormat.Number))
                {
                    var later = inForce.Format > StoreFormat.Number;
                    return Outdated(
                        "the store is of format " + inForce.Format.ToString(CultureInfo.InvariantCulture)
                        + (inForce.Plugin == null ? string.Empty : ", written by version " + inForce.Plugin)
                        + ", and this plugin, version " + GateVersion.Current
                        + ", reads format " + StoreFormat.Number.ToString(CultureInfo.InvariantCulture),
                        later, inForce);
                }

                if (inForce.HeadsInForce.Count == 0)
                {
                    return Stopped("no summary entry of the store is in force", inForce);
                }

                if (inForce.LostHeads.Count > 0)
                {
                    return Stopped("a summary entry was deleted that nothing in force replaces: " + Short(inForce.LostHeads[0]), inForce);
                }

                if (inForce.LostLedgers.Count > 0)
                {
                    return Stopped("the ledger of replaced entries was deleted: " + Short(inForce.LostLedgers[0]), inForce);
                }

                if (damage.Count > 0)
                {
                    return Stopped(
                        "entries of the store have no version that passes (" + damage.Count.ToString(CultureInfo.InvariantCulture)
                        + "), the first " + Short(damage[0].Hex),
                        inForce);
                }

                var notRestated = inForce.NotRestated();
                if (notRestated.Count > 0)
                {
                    return Stopped("a record no summary entry restates: " + Short(notRestated[0].Hex), inForce);
                }

                // Last, since a store without room is otherwise whole: frozen, served for every
                // request but a client's write into it, `STORE.md` §643 and §656.
                if (!inForce.Room.HasRoom)
                {
                    return new Judgment(StoreState.Frozen, inForce.Room.Reason) { InForce = inForce, Answering = inForce.Authorities };
                }

                return new Judgment(StoreState.Whole, null) { InForce = inForce, Answering = inForce.Authorities };
            }

            /// <summary>
            /// A store of a form the plugin does not read: answered under the authorities that
            /// stand, and nothing of it handed out as in force.
            /// </summary>
            private static Judgment Outdated(string reason, bool later, StoreInForce inForce)
            {
                return new Judgment(StoreState.Outdated, reason) { Later = later, Answering = inForce.Authorities };
            }

            private static Judgment Stopped(string reason, StoreInForce inForce)
            {
                return new Judgment(StoreState.Stopped, reason) { InForce = inForce, Answering = inForce.Authorities };
            }

            /// <summary>
            /// The keys that stand among those found, `STORE.md` §649. The keep records decide it,
            /// with their items and the deletion records that tell of a keep record, less every
            /// keep record that another names in `after`.
            /// </summary>
            /// <remarks>
            /// The result depends only on which key names which. So the relations that count are
            /// first made into K by K marks, however many keep records the file holds, and the
            /// marking runs over those.
            /// </remarks>
            private static IReadOnlyList<int> StandingOf(int keys, IReadOnlyList<Relation> relations)
            {
                if (keys == 1)
                {
                    return new[] { 0 };
                }

                var named = new HashSet<string>(relations.SelectMany(relation => relation.After), StringComparer.Ordinal);
                var names = new bool[keys, keys];
                foreach (var relation in relations.Where(relation => relation.Target >= 0 && !named.Contains(relation.Id)))
                {
                    names[relation.Source, relation.Target] = true;
                }

                var marks = Marked(names);
                return Enumerable.Range(0, keys).Where(key => marks[key] != Mark.Aside).ToList();
            }

            /// <summary>The keep records under each key found, and the items that restate them.</summary>
            private static IEnumerable<Relation> KeptRelations(IReadOnlyList<FoundKey> keys, IReadOnlyList<FoundRecord>[] records)
            {
                var byName = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var key = 0; key < keys.Count; key++)
                {
                    byName[keys[key].Name] = key;
                }

                for (var source = 0; source < keys.Count; source++)
                {
                    foreach (var record in records[source].Where(record => record.Is(StoreKinds.Kept)))
                    {
                        yield return new Relation(
                            source, Target(byName, record.Form.Member(StoreKinds.Key)), record.Hex, After(record.Form.Member(StoreKinds.After)));
                    }

                    foreach (var item in records[source]
                                 .Where(record => record.Is(StoreKinds.Head))
                                 .SelectMany(head => head.Form.Items)
                                 .Where(item => item.Kind == StoreKinds.Kept))
                    {
                        yield return new Relation(
                            source, Target(byName, item.Member(StoreKinds.Key)), item.Member(StoreKinds.Id), After(item.Member(StoreKinds.After)));
                    }
                }
            }

            /// <summary>
            /// The deletion records of keep records, which name nothing in `after`, `STORE.md`
            /// §623: by the first eight bytes of each identifier, the tag under the key it was
            /// under and the subject hash of the key it names, looked up once for each pair.
            /// </summary>
            private static IEnumerable<Relation> DeletedRelations(IReadOnlyList<FoundKey> keys, IReadOnlyDictionary<int, List<StoreId>> byTag)
            {
                var keptKind = StoreKinds.Find(StoreKinds.Kept);
                for (var source = 0; source < keys.Count; source++)
                {
                    List<StoreId> tagged;
                    var bySubject = byTag.TryGetValue(keys[source].TagOf(keptKind), out tagged)
                        ? tagged.ToLookup(identifier => identifier.Subject)
                        : Enumerable.Empty<StoreId>().ToLookup(identifier => identifier.Subject);
                    for (var target = 0; target < keys.Count; target++)
                    {
                        if (target == source)
                        {
                            continue;
                        }

                        var subject = keys[source].SubjectHash(StoreFormat.SubjectOf(keptKind, keys[target].Name, out _));
                        foreach (var identifier in bySubject[subject].Distinct())
                        {
                            yield return new Relation(source, target, identifier.ToString(), Array.Empty<string>());
                        }
                    }
                }
            }

            /// <summary>
            /// The marks of the keys under these relations between them: the two rules until
            /// nothing changes, then every circle among the keys left standing, and again, until
            /// a round marks nothing.
            /// </summary>
            private static Mark[] Marked(bool[,] names)
            {
                var count = names.GetLength(0);
                var marks = new Mark[count];
                while (true)
                {
                    Settle(marks, names);
                    if (!marks.Contains(Mark.None))
                    {
                        return marks;
                    }

                    // Keys whose relations lead back to them among the keys still unmarked: a
                    // circle, in which no key sets another aside, so all of them stand.
                    var circled = Enumerable.Range(0, count)
                        .Where(key => marks[key] == Mark.None && Circles(key, marks, names))
                        .ToList();
                    if (circled.Count == 0)
                    {
                        return marks;
                    }

                    foreach (var key in circled)
                    {
                        marks[key] = Mark.Standing;
                    }
                }
            }

            private static int Target(IReadOnlyDictionary<string, int> byName, string name)
            {
                int target;
                return name != null && byName.TryGetValue(name, out target) ? target : -1;
            }

            /// <summary>
            /// The two rules of `STORE.md` §649 until nothing changes: a key that no relation
            /// names, or that only relations under keys set aside name, stands; a key that a
            /// relation under a standing key names is set aside.
            /// </summary>
            private static void Settle(Mark[] marks, bool[,] names)
            {
                var count = marks.Length;
                var changed = true;
                while (changed)
                {
                    changed = false;
                    for (var key = 0; key < count; key++)
                    {
                        if (marks[key] != Mark.None)
                        {
                            continue;
                        }

                        var aside = false;
                        var standing = true;
                        for (var source = 0; source < count; source++)
                        {
                            if (!names[source, key])
                            {
                                continue;
                            }

                            aside |= marks[source] == Mark.Standing;
                            standing &= marks[source] == Mark.Aside;
                        }

                        if (aside)
                        {
                            marks[key] = Mark.Aside;
                            changed = true;
                        }
                        else if (standing)
                        {
                            marks[key] = Mark.Standing;
                            changed = true;
                        }
                    }
                }
            }

            /// <summary>Whether a chain of relations among unmarked keys leads from this key back to it.</summary>
            private static bool Circles(int key, Mark[] marks, bool[,] names)
            {
                var count = marks.Length;
                var reached = new bool[count];
                var next = new Queue<int>();
                next.Enqueue(key);
                while (next.Count > 0)
                {
                    var from = next.Dequeue();
                    for (var target = 0; target < count; target++)
                    {
                        if (!names[from, target] || marks[target] != Mark.None)
                        {
                            continue;
                        }

                        if (target == key)
                        {
                            return true;
                        }

                        if (!reached[target])
                        {
                            reached[target] = true;
                            next.Enqueue(target);
                        }
                    }
                }

                return false;
            }

            /// <summary>
            /// The identifiers the deletion records name whose first three bytes are a tag of a
            /// kind under a key found, by that tag: every deletion record that can name a record
            /// of the store, since a record's identifier begins with its tag. Sorted once, for
            /// every key the reading judges, and with each candidate a deletion record names put
            /// into <paramref name="named"/>.
            /// </summary>
            /// <remarks>
            /// **A single pass, and no text made of any of them**: each is compared as its bytes,
            /// `StoreId`, since a file keeps a deletion record for every version a write above
            /// renewed, for good. A deletion record a file holds twice is listed twice, which
            /// changes no answer: what is told of by them is worked out into sets, `StoreInForce`.
            /// </remarks>
            private static Dictionary<int, List<StoreId>> ByTag(
                IReadOnlyList<byte[]> deletions, IReadOnlyList<FoundKey> keys, IReadOnlyList<StoreCandidate> candidates, ISet<StoreId> named)
            {
                var byTag = new Dictionary<int, List<StoreId>>();
                foreach (var tag in keys.SelectMany(key => key.Tags))
                {
                    byTag[tag] = new List<StoreId>();
                }

                var present = new HashSet<StoreId>();
                foreach (var candidate in candidates)
                {
                    StoreId held;
                    if (StoreId.TryOf(candidate.Identifier, out held))
                    {
                        present.Add(held);
                    }
                }

                // Most of a file's deletion records share a tag, the tag of `version`, so the
                // list of the record before is asked first.
                var lastTag = -1;
                List<StoreId> last = null;
                foreach (var bytes in deletions)
                {
                    StoreId identifier;
                    if (!StoreId.TryOf(bytes, out identifier))
                    {
                        continue;
                    }

                    var tag = identifier.Tag;
                    if (tag != lastTag)
                    {
                        if (!byTag.TryGetValue(tag, out last))
                        {
                            lastTag = -1;
                            continue;
                        }

                        lastTag = tag;
                    }

                    if (last == null)
                    {
                        continue;
                    }

                    last.Add(identifier);
                    if (present.Contains(identifier))
                    {
                        named.Add(identifier);
                    }
                }

                return byTag;
            }

            /// <summary>The tag of every kind under a key, as hexadecimal, with the first kind of each tag.</summary>
            private static IReadOnlyDictionary<string, string> Kinds(FoundKey key)
            {
                var kinds = new Dictionary<string, string>(StringComparer.Ordinal);
                for (var index = 0; index < StoreKinds.All.Count; index++)
                {
                    var tag = key.Tags[index].ToString("x6", CultureInfo.InvariantCulture);
                    if (!kinds.ContainsKey(tag))
                    {
                        kinds[tag] = StoreKinds.All[index].Name;
                    }
                }

                return kinds;
            }

            private static IReadOnlyList<string> After(string list)
            {
                return StoreFormat.Identifiers(list) ?? Array.Empty<string>();
            }

            private static string Short(string hex)
            {
                return hex == null || hex.Length < 8 ? hex : hex.Substring(0, 8);
            }

            private enum Mark
            {
                None,
                Standing,
                Aside,
            }

            /// <summary>A keep relation: under one key, naming another, `STORE.md` §649.</summary>
            private sealed class Relation
            {
                public Relation(int source, int target, string id, IReadOnlyList<string> after)
                {
                    Source = source;
                    Target = target;
                    Id = id;
                    After = after;
                }

                public int Source { get; private set; }

                /// <summary>The key named, or -1 for a name no key found has.</summary>
                public int Target { get; private set; }

                public string Id { get; private set; }

                public IReadOnlyList<string> After { get; private set; }
            }
        }
    }
}
