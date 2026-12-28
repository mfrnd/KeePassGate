using System;
using System.Globalization;
using KeePassGate.Transport;

namespace KeePassGate.Store
{
    /// <summary>
    /// The room a store has for its next write, `STORE.md` §627 and §643: the summary entry a
    /// write that adds nothing would write, held to the plugin's own ceilings.
    /// </summary>
    /// <remarks>
    /// **Room is measured for a single further item beside what is in force**, and for no summary
    /// entry named that a write adding nothing would not name, so a store with room takes every
    /// write that adds a single item, and a store without it is frozen, `STORE.md` §643 and §656.
    /// A certificate given up whose admissions hold more origins than that room leaves needs more
    /// items than that, and is refused by the ceilings.
    ///
    /// **The string held to the ceiling is the summary entry's content**, which holds its `after`
    /// beside its height and its nonce, and not the `after` alone: a store whose `after` fitted
    /// and whose content did not would be served while every write into it was refused.
    /// </remarks>
    internal sealed class StoreRoom
    {
        /// <summary>
        /// The characters an identifier takes in a list, its separating space among them,
        /// `STORE.md` §607.
        /// </summary>
        private const int Listed = ((StoreFormat.TagLength + StoreFormat.SubjectLength + StoreFormat.HeightLength + StoreFormat.CheckLength) * 2) + 1;

        /// <summary>
        /// The share of the room for names, in percent, at which a write of the plugin's own
        /// compacts the store first, `STORE.md` §643: the share every text that names it reads.
        /// </summary>
        public const int CompactsAt = 50;

        /// <summary>
        /// The line of that share in names: how many summary entries the next summary entry names
        /// where its content first reaches <see cref="CompactsAt"/> percent of the longest string
        /// the plugin writes, 3,970, which a write of the plugin's own reaching compacts first.
        /// </summary>
        /// <remarks>
        /// **The measure that fits twice**: two copies that each write apart up to just below this
        /// line meet with room for their next write, however far apart they wrote, since a summary
        /// entry names at most 7,941 and still fits. Measured on the `after` alone, the line is
        /// 3,972, and two copies at it meet two names over the ceiling, frozen
        /// (`measured-auto-compaction` 5 and 9). <see cref="NamesFull"/> reaches
        /// <see cref="CompactsAt"/> at this line.
        /// </remarks>
        public static readonly int Line = LineAt(CompactsAt);

        /// <summary>The room of a next summary entry naming and holding this many.</summary>
        /// <param name="movable">
        /// The number of those items that are statements a compaction moves into its ledger,
        /// `STORE.md` §611: none where every statement in force is carried already.
        /// </param>
        public StoreRoom(int named, int height, int items, int movable = 0)
        {
            Named = named;
            Height = height;
            Items = items;
            Movable = movable;
            Content = (named == 0 ? 0 : (named * Listed) - 1) + Beside(height);
        }

        /// <summary>
        /// The number of items of the next summary entry that a compaction gives back, `STORE.md`
        /// §611 and §643: the statements of certificates taken away that no ledger in force carries
        /// and a compaction's ledger would.
        /// </summary>
        public int Movable { get; private set; }

        /// <summary>
        /// The number of further items the summary entry after a compaction has names for at the least,
        /// `STORE.md` §643: a compaction moves the statements into its ledger. It can drop items of
        /// replaced versions as well, which are not counted here.
        /// </summary>
        public int ItemsLeftCompacted
        {
            get { return Math.Max(0, StoreFormat.MaxItems - (Items - Movable)); }
        }

        /// <summary>
        /// Whether the room for items calls for the next write of the plugin's own to compact
        /// first, `STORE.md` §643: it has reached <see cref="CompactsAt"/> where the items a
        /// compaction keeps are below that share, which the compaction brings the items back
        /// under; or it has no item name left and a compaction moves a statement out of it, which
        /// gives the write room, `STORE.md` §656.
        /// </summary>
        /// <remarks>
        /// **Not at every statement over items kept past the share**: there a compaction leaves
        /// the items past it, and a trigger on the share alone would compact at each certificate
        /// taken away, writing the whole ledger again each time. So the items call for a
        /// compaction again only once statements written after the last cross the share, or once
        /// the store has no item left for the write.
        /// </remarks>
        public bool ItemsDue
        {
            get
            {
                return Movable > 0
                       && (Items >= StoreFormat.MaxItems
                           || (ItemsFull >= CompactsAt && (long)(Items - Movable) * 100 / StoreFormat.MaxItems < CompactsAt));
            }
        }

        /// <summary>
        /// The number of summary entries the next summary entry names in its `after`.
        /// </summary>
        public int Named { get; private set; }

        /// <summary>The height of the next summary entry, `STORE.md` §611.</summary>
        public int Height { get; private set; }

        /// <summary>The characters of the next summary entry's content, which holds its `after`.</summary>
        public int Content { get; private set; }

        /// <summary>
        /// The number of items the next summary entry holds, its item `format` among them.
        /// </summary>
        public int Items { get; private set; }

        /// <summary>
        /// Whether the next summary entry fits the plugin's ceiling for a string and leaves an item
        /// name for a further item.
        /// </summary>
        public bool HasRoom
        {
            get { return Content <= StoreFormat.MaxWritten && Items < StoreFormat.MaxItems; }
        }

        /// <summary>
        /// The share of the room for names that is taken, in whole percent rounded down, 100 at
        /// most: the next summary entry's content against the longest string the plugin writes.
        /// <see cref="Line"/> is measured the same way, `STORE.md` §643.
        /// </summary>
        public int NamesFull
        {
            get { return (int)Math.Min(100, (long)Content * 100 / StoreFormat.MaxWritten); }
        }

        /// <summary>
        /// The share of the room for items that is taken, in whole percent rounded down, 100 at
        /// most: the next summary entry's items against the most a summary entry has names for.
        /// </summary>
        public int ItemsFull
        {
            get { return (int)Math.Min(100, (long)Items * 100 / StoreFormat.MaxItems); }
        }

        /// <summary>The fuller of the two measures, which the KPG tab states, `STORE.md` §643.</summary>
        public int Full
        {
            get { return Math.Max(NamesFull, ItemsFull); }
        }

        /// <summary>
        /// Whether either measure has reached <see cref="CompactsAt"/>, from which the operator is
        /// told, `STORE.md` §643: the share at which a write compacts the store first, where the
        /// measure is the room for names, and the same share of the item names.
        /// </summary>
        public bool PastShare
        {
            get { return Full >= CompactsAt; }
        }

        /// <summary>
        /// Whether the next write of the plugin's own compacts the store first, `STORE.md` §643:
        /// its summary entry would name <see cref="Line"/> or more, which is where
        /// <see cref="NamesFull"/> reaches <see cref="CompactsAt"/>, whatever the height; or its
        /// items have reached that share and those a compaction keeps are below it,
        /// <see cref="ItemsDue"/>.
        /// </summary>
        public bool CompactsFirst
        {
            get { return Named >= Line || ItemsDue; }
        }

        /// <summary>
        /// Whether the items are the fuller measure and past <see cref="CompactsAt"/> where the
        /// items a compaction keeps are past it too, so that a compaction leaves the items past it
        /// and what is true of the store is told of them, `STORE.md` §643.
        /// </summary>
        public bool ItemsPast
        {
            get { return ItemsFull > NamesFull && ItemsFull >= CompactsAt && !ItemsDue; }
        }

        /// <summary>
        /// The approximate number of writes that still fit, each naming a summary entry more than
        /// the write before it: 0 where the next does not fit.
        /// </summary>
        public int Writes
        {
            get { return Content > StoreFormat.MaxWritten ? 0 : ((StoreFormat.MaxWritten - Content) / Listed) + 1; }
        }

        /// <summary>The number of further items the next summary entry has names for.</summary>
        public int ItemsLeft
        {
            get { return Math.Max(0, StoreFormat.MaxItems - Items); }
        }

        /// <summary>
        /// The reason the store has no room for its next write, for the log, or null where it has
        /// room.
        /// </summary>
        public string Reason
        {
            get
            {
                if (HasRoom)
                {
                    return null;
                }

                return Content > StoreFormat.MaxWritten
                    ? string.Format(
                        CultureInfo.InvariantCulture,
                        "the store has no room for its next write: its summary entry would name {0} summary entries in a content of {1} characters, and the plugin writes no string of the store longer than {2}",
                        Named,
                        Content,
                        StoreFormat.MaxWritten)
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "the store has no room for its next write: its summary entry would hold {0} items, and a summary entry the plugin writes has names for {1}, so none is left for a further item",
                        Items,
                        StoreFormat.MaxItems);
            }
        }

        /// <summary>
        /// The size the store has grown to and the room it has left, for the log.
        /// </summary>
        public string Grown
        {
            get
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "its next summary entry names {0} summary entries in a content of {1} characters, of the {2} the plugin writes a string of the store with, and holds {3} of the {4} items a summary entry has names for: about {5} more writes fit, and {6} more items",
                    Named,
                    Content,
                    StoreFormat.MaxWritten,
                    Items,
                    StoreFormat.MaxItems,
                    Writes,
                    ItemsLeft);
            }
        }

        /// <summary>
        /// The fewest summary entries named whose next summary entry's content reaches this share
        /// of the longest string the plugin writes, beside the height that many writes reach.
        /// </summary>
        private static int LineAt(int share)
        {
            var reached = ((long)StoreFormat.MaxWritten * share + 99) / 100;
            var named = 1;
            for (var height = 1; ; height = named + 1)
            {
                var next = (int)Math.Max(1, (reached - Beside(height) + 1 + Listed - 1) / Listed);
                if (next == named && height == named + 1)
                {
                    return named;
                }

                named = next;
            }
        }

        /// <summary>
        /// The characters of a summary entry's content beside its `after`: its other members, a
        /// height and a nonce, written as every content is, `STORE.md` §607 and §611.
        /// </summary>
        private static int Beside(int height)
        {
            using (var content = new JsonWriter())
            {
                return content
                    .Text(StoreKinds.After, string.Empty)
                    .Text(StoreKinds.Height, height.ToString(CultureInfo.InvariantCulture))
                    .Text(StoreKinds.Nonce, new string('0', StoreFormat.NonceLength * 2))
                    .Done()
                    .Length;
            }
        }
    }
}
