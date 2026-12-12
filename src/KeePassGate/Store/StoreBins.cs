using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KeePassGate.Store
{
    /// <summary>
    /// The recycle bins the store records, `STORE.md` §619: a version of the object `bin:` and the
    /// group's identifier for each group that was the database's recycle bin, which holds the
    /// group out of the API's reach, with everything in it, wherever it sits, until the operator
    /// releases it.
    /// </summary>
    /// <remarks>
    /// **Total, because the store holds texts nobody of the plugin wrote.** An object that holds
    /// anything but an identifier, 32 lowercase hexadecimal characters, is the object of nothing,
    /// and a text other than the two below holds its group out of reach, which is the narrower.
    ///
    /// **Fail closed at every step**: a group a lost version is of stays out of reach until a
    /// release settles it, and a version holding it and a release that neither named the other
    /// meet as out of reach, since a single standing text holding the group is enough.
    /// </remarks>
    internal static class StoreBins
    {
        /// <summary>The text of a version that holds its group out of reach.</summary>
        public const string Held = "bin";

        /// <summary>The text of a release: the group is served again, as every other group is.</summary>
        public const string Released = "released";

        private static readonly string ObjectStart = StoreKinds.BinType + StoreKinds.ObjectTypeEnd;

        /// <summary>The object of the versions of a group's bin, the group named by its identifier as text.</summary>
        public static string ObjectOf(string group)
        {
            return ObjectStart + group;
        }

        /// <summary>
        /// The identifier a bin's object names, 32 lowercase hexadecimal characters, or null for
        /// an object of another type or out of form.
        /// </summary>
        public static string GroupOf(string objectText)
        {
            if (objectText == null || !objectText.StartsWith(ObjectStart, StringComparison.Ordinal))
            {
                return null;
            }

            var group = objectText.Substring(ObjectStart.Length);
            return StoreChecked.InForm(group, StoreForm.Identifier) ? group : null;
        }

        /// <summary>Whether a version holding this text holds its group out of reach: every text but a release.</summary>
        public static bool Holds(string doc)
        {
            return !string.Equals(doc, Released, StringComparison.Ordinal);
        }

        /// <summary>
        /// The identifier of every group the store holds out of reach, `STORE.md` §619: a group a
        /// lost version is of, and a group a standing version holds.
        /// </summary>
        public static ISet<string> OutOfReach(StoreInForce inForce)
        {
            return new HashSet<string>(Recorded(inForce).Where(bin => bin.OutOfReach).Select(bin => bin.Group), StringComparer.Ordinal);
        }

        /// <summary>Whether a version in force holds this group out of reach, the group named as text.</summary>
        public static bool HoldsOutOfReach(StoreInForce inForce, string group)
        {
            return inForce != null && group != null && Holding(inForce, ObjectOf(group));
        }

        /// <summary>
        /// Every group the store has a standing or a lost version of, each once, ordered by its
        /// identifier, with whether the store holds it out of reach and the versions a release
        /// would name.
        /// </summary>
        public static IReadOnlyList<StoreBin> Recorded(StoreInForce inForce)
        {
            if (inForce == null)
            {
                return Array.Empty<StoreBin>();
            }

            return inForce.Objects
                .Select(objectText => new { Object = objectText, Group = GroupOf(objectText) })
                .Where(found => found.Group != null)
                .OrderBy(found => found.Group, StringComparer.Ordinal)
                .Select(found => new StoreBin(
                    found.Group,
                    Holding(inForce, found.Object),
                    inForce.VersionsOf(found.Object).Select(version => version.Id).ToList(),
                    inForce.LostOf(found.Object)))
                .ToList();
        }

        /// <summary>
        /// A version of a group's bin under this key, its text <paramref name="doc"/>: naming in
        /// `after` every version in force of the object that <paramref name="replacing"/> holds and
        /// what each names, and in `lost` every lost version of the object
        /// <paramref name="settling"/> holds that is still lost, with what the versions it replaces
        /// settle.
        /// </summary>
        /// <remarks>
        /// **Named as an answer to a renewal names**, `STORE.md` §618: what `after` and `lost` hold
        /// is held to the object's own versions, by the version in force where the store carries
        /// it and by the object's place otherwise, and a ledger in force names for good what it
        /// names, so the version names it no more; `lost` is never cut so.
        ///
        /// **Composed whatever its length**: a version longer than the plugin writes is refused
        /// with the write that holds it, by the ceilings of its plan, `STORE.md` §643, as a write
        /// that does not fit is refused.
        /// </remarks>
        /// <param name="inForce">The store written into, or null for a store a start makes, where nothing is named.</param>
        public static StoreRecord Compose(
            byte[] key, StoreInForce inForce, string group, string doc, IEnumerable<string> replacing, IEnumerable<string> settling)
        {
            var objectText = ObjectOf(group);
            var after = (IReadOnlyList<string>)Array.Empty<string>();
            var lost = (IReadOnlyList<string>)Array.Empty<string>();
            if (inForce != null)
            {
                var shown = new HashSet<string>(replacing ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
                var replaced = inForce.VersionsOf(objectText).Where(version => shown.Contains(version.Id)).ToList();
                var place = Place(key, objectText);
                after = OfObject(inForce, objectText, place, replaced.SelectMany(version => new[] { version.Id }.Concat(Listed(version.After))));
                var lostNow = new HashSet<string>(inForce.LostOf(objectText), StringComparer.Ordinal);
                var replacingNow = new HashSet<string>(after, StringComparer.Ordinal);
                lost = OfObject(
                    inForce,
                    objectText,
                    place,
                    (settling ?? Enumerable.Empty<string>()).Where(lostNow.Contains)
                        .Concat(replaced.SelectMany(version => Listed(version.Lost)))
                        .Where(id => !replacingNow.Contains(id)));
                var ledger = inForce.Ledger;
                if (ledger.Naming)
                {
                    after = after.Where(id => !ledger.Replaced(id)).ToList();
                }
            }

            var members = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { StoreKinds.ObjectMember, objectText },
                { StoreKinds.After, string.Join(" ", after) },
                { StoreKinds.Doc, doc },
            };
            if (lost.Count > 0)
            {
                members[StoreKinds.Lost] = string.Join(" ", lost);
            }

            return StoreRecord.Compose(key, StoreKinds.Version, members);
        }

        /// <summary>
        /// Whether a version of this object stands holding its group, or a version of it is lost,
        /// `STORE.md` §619.
        /// </summary>
        private static bool Holding(StoreInForce inForce, string objectText)
        {
            return inForce.LostOf(objectText).Count > 0 || inForce.VersionsOf(objectText).Any(version => Holds(DocOf(version)));
        }

        private static string DocOf(StoreNaming version)
        {
            string doc = null;
            if (version.Members != null)
            {
                version.Members.TryGetValue(StoreKinds.Doc, out doc);
            }

            return doc;
        }

        /// <summary>
        /// Of these identifiers, each once and in order, those of this object's versions: a
        /// version the store carries where it is of this object, and an identifier the store
        /// carries as nothing else where it lies at the object's place.
        /// </summary>
        private static IReadOnlyList<string> OfObject(StoreInForce inForce, string objectText, string place, IEnumerable<string> identifiers)
        {
            return identifiers
                .Where(id => id != null && id.Length == StoreId.TextLength)
                .Distinct(StringComparer.Ordinal)
                .Where(id =>
                {
                    StoreNaming carried;
                    if (inForce.Versions.TryGetValue(id, out carried))
                    {
                        return string.Equals(carried.Object, objectText, StringComparison.Ordinal);
                    }

                    return !inForce.Others.Contains(id) && id.StartsWith(place, StringComparison.Ordinal);
                })
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// The first twenty characters of the identifier of every version of this object: its tag,
        /// its subject hash, and 0 in bytes 9 and 10, `STORE.md` §609, the whole object its subject.
        /// </summary>
        private static string Place(byte[] key, string objectText)
        {
            return Hex.Of(StoreFormat.Tag(key, StoreKinds.Version))
                   + Hex.Of(StoreFormat.Subject(key, objectText))
                   + 0.ToString("x4", CultureInfo.InvariantCulture);
        }


        private static IEnumerable<string> Listed(string list)
        {
            return string.IsNullOrEmpty(list) ? Enumerable.Empty<string>() : list.Split(' ');
        }
    }

    /// <summary>A group the store has a version of as a bin, `STORE.md` §619.</summary>
    internal sealed class StoreBin
    {
        public StoreBin(string group, bool outOfReach, IReadOnlyList<string> standing, IReadOnlyList<string> lost)
        {
            Group = group;
            OutOfReach = outOfReach;
            Standing = standing;
            Lost = lost;
        }

        /// <summary>The group's identifier, 32 lowercase hexadecimal characters.</summary>
        public string Group { get; private set; }

        /// <summary>Whether the store holds the group out of reach.</summary>
        public bool OutOfReach { get; private set; }

        /// <summary>The identifiers of the standing versions of the group's object.</summary>
        public IReadOnlyList<string> Standing { get; private set; }

        /// <summary>The identifiers of the lost versions of the group's object.</summary>
        public IReadOnlyList<string> Lost { get; private set; }
    }
}
