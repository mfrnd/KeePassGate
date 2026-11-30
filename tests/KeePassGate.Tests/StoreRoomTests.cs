using System;
using System.Globalization;
using System.Linq;
using KeePassGate.Store;
using KeePassGate.Testing;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Whether a store has room for its next write, `STORE.md` §627 and §643: the summary entry
    /// a write that adds nothing would write, held to the plugin's own ceilings.
    /// </summary>
    /// <remarks>
    /// **The figures are of a summary entry's content**, which holds its `after`, its `height` and
    /// its `nonce`: the `after` holds 33 characters for each summary entry it names but the last,
    /// which holds 32, and the rest of the content 67 characters, a nonce of 32 among them, and
    /// the height's digits. A store
    /// whose summary entry of height 1 names the identifiers given is about to write a summary
    /// entry of height 2, naming the same and the summary entry itself. So a summary entry naming
    /// 7,941 holds an `after` of 262,052 characters and a content of 262,120, and a summary entry
    /// naming 7,942 a content of 262,153, past the 262,144 the plugin writes a string of the store
    /// with.
    /// </remarks>
    [TestFixture]
    public sealed class StoreRoomTests
    {
        [Test]
        public void A_store_at_the_ceiling_of_a_string_has_no_room_and_the_same_store_a_summary_entry_short_of_it_has_room()
        {
            var fits = Naming(7941);
            Assert.That(fits.State, Is.EqualTo(StoreState.Whole), fits.Reason);
            Assert.That(fits.Room.Named, Is.EqualTo(7941));
            Assert.That(fits.Room.HasRoom, Is.True);

            var over = Naming(7942);
            Assert.That(over.Room.Named, Is.EqualTo(7942));
            Assert.That(over.Room.HasRoom, Is.False);
            Assert.That(over.State, Is.EqualTo(StoreState.Frozen), "a store whole but for its room is frozen");
            Assert.That(over.IsWhole, Is.True, "and whole by every condition of the stop");
            Assert.That(over.Reason, Does.Contain("no room").And.Contain("7942").And.Contain("262144"));
            Assert.That(StoreWords.Of(over.State), Is.Null, "a frozen store holds back no request but a write into it");
            Assert.That(StoreWords.Answered(over.State), Is.Null);
        }

        [Test]
        public void A_store_at_the_ceiling_of_items_has_no_room_and_the_same_store_an_item_short_of_it_has_room()
        {
            // The item `format` and an item for each revocation.
            var fits = Holding(9998);
            Assert.That(fits.State, Is.EqualTo(StoreState.Whole), fits.Reason);
            Assert.That(fits.Room.Items, Is.EqualTo(9998));
            Assert.That(fits.Room.HasRoom, Is.True);

            var over = Holding(9999);
            Assert.That(over.Room.Items, Is.EqualTo(9999));
            Assert.That(over.Room.HasRoom, Is.False, "no item name is left for a further item");
            Assert.That(over.State, Is.EqualTo(StoreState.Frozen));
            Assert.That(over.Reason, Does.Contain("no room").And.Contain("9999"));
        }

        [Test]
        public void Two_stores_that_each_have_room_synchronized_are_judged_by_what_the_next_write_would_name()
        {
            var first = Head(One, 1, Identifiers(0, 3999));
            var second = Head(One, 1, Identifiers(100000, 3999));

            var alone = new ComposedStore(One);
            alone.Drop(alone.Head);
            alone.Add(first);
            Assert.That(alone.Read().Room.HasRoom, Is.True);

            var other = new ComposedStore(One);
            other.Drop(other.Head);
            other.Add(second);
            Assert.That(other.Read().Room.HasRoom, Is.True);

            // Both summary entries in force after the merge, and the next write names both, and
            // everything each names.
            var merged = new ComposedStore(One);
            merged.Drop(merged.Head);
            merged.Add(first);
            merged.Add(second);
            var reading = merged.Read();
            Assert.That(reading.Room.Named, Is.EqualTo(8000));
            Assert.That(reading.Room.HasRoom, Is.False);
            Assert.That(reading.State, Is.EqualTo(StoreState.Frozen));
        }

        [Test]
        public void A_frozen_store_is_in_force_and_served_as_a_store_with_room_is()
        {
            // `STORE.md` §624 and §643: every condition of the stop holds, so what is in force is
            // what a store with room would hold, and the authority standing alone is served.
            var reading = Naming(7942);

            Assert.That(reading.State, Is.EqualTo(StoreState.Frozen));
            Assert.That(reading.InForce, Is.Not.Null);
            Assert.That(reading.Answering, Has.Count.EqualTo(1));
            Assert.That(KeePassGate.Authority.StoreAuthorities.Served(reading), Is.Not.Null, "the authority standing alone is served");
            Assert.That(StoreLosses.Of(reading), Is.Null, "nothing was lost");
        }

        [Test]
        public void What_the_next_summary_entry_names_counts_each_summary_entry_once_however_many_name_it()
        {
            // A summary entry replaced, beside its deletion record, and named by the summary
            // entry in force: named once.
            var store = new ComposedStore(One);
            store.Restate();
            store.Restate();

            Assert.That(store.Read().Room.Named, Is.EqualTo(3));
        }

        [Test]
        public void Every_value_taken_away_is_an_item_of_the_next_summary_entry_wherever_it_is_carried()
        {
            var store = new ComposedStore(One);
            store.Revoked('c');
            store.Add(StoreComposer.Record(One, "client", "client:" + Hex('e'), StoreComposer.Content(("client", Hex('e')))));
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "revoked", "client:" + Hex('e'), 0, new string('5', 64)));

            // The item `format`, the revocation restated, and the revocation a deletion record
            // tells of.
            Assert.That(store.Read().Room.Items, Is.EqualTo(3));
        }

        [Test]
        public void Each_record_that_took_a_certificate_away_counts_an_item_of_its_own()
        {
            // `STORE.md` §627 and §648: two records that took the same certificate away and differ
            // in what they hold are two items, so this store is at the ceiling.
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            var first = store.Add(StoreComposer.Record(
                One, "withdrawn", "certificate:" + Hex('d'), StoreComposer.Content(("certificate", Hex('d')), ("renewed", Hex('1')))));
            var second = store.Add(StoreComposer.Record(
                One, "withdrawn", "certificate:" + Hex('d'), StoreComposer.Content(("certificate", Hex('d')), ("renewed", string.Empty))));
            store.Add(Head(
                One, 1, string.Empty,
                Enumerable.Range(0, StoreFormat.MaxItems - 3)
                    .Select(index => StoreComposer.Item(("client", index.ToString("x64", CultureInfo.InvariantCulture)), ("kind", "revoked")))
                    .Concat(new[]
                    {
                        StoreComposer.Item(("certificate", Hex('d')), ("id", first.Hex), ("kind", "withdrawn"), ("renewed", Hex('1'))),
                        StoreComposer.Item(("certificate", Hex('d')), ("id", second.Hex), ("kind", "withdrawn"), ("renewed", string.Empty)),
                    })
                    .ToArray()));

            var reading = store.Read();

            Assert.That(reading.InForce, Is.Not.Null, reading.Reason);
            Assert.That(reading.InForce.Room.Items, Is.EqualTo(StoreFormat.MaxItems));
            Assert.That(reading.InForce.Room.HasRoom, Is.False);
        }

        [Test]
        public void A_store_with_no_room_and_any_other_reason_to_stop_is_stopped_for_the_other()
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 1, Identifiers(0, 7941)));
            var revoked = store.Add(StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c')))));
            store.Replace(revoked, "{\"client\":\"edited\"}");

            var reading = store.Read();

            Assert.That(reading.Room.HasRoom, Is.False);
            Assert.That(reading.State, Is.EqualTo(StoreState.Stopped));
            Assert.That(reading.Reason, Does.Not.Contain("no room"), "damage is named first");
        }

        [Test]
        public void From_the_share_of_either_ceiling_the_store_is_past_its_share()
        {
            // The content measure of the line: 3,969 names fall short of half of 262,144 in the
            // content of the next summary entry, and 3,970 reach it, `StoreRoom.Line`.
            Assert.That(Naming(3969).Room.NamesFull, Is.EqualTo(49));
            Assert.That(Naming(3969).Room.PastShare, Is.False);
            Assert.That(Naming(3970).Room.NamesFull, Is.EqualTo(50));
            Assert.That(Naming(3970).Room.PastShare, Is.True);
            Assert.That(Holding(4999).Room.ItemsFull, Is.EqualTo(49));
            Assert.That(Holding(5000).Room.ItemsFull, Is.EqualTo(50));

            Assert.That(Holding(4999).Room.PastShare, Is.False);
            Assert.That(Holding(5000).Room.PastShare, Is.True);
        }

        [Test]
        public void The_line_a_write_compacts_at_is_where_the_content_first_reaches_half_the_longest_string()
        {
            // `STORE.md` §643, `measured-auto-compaction` 9: the content against the longest
            // string, 3,970 names, the measure at which two copies that each wrote up to just
            // below the line meet with room; the `after` alone would put it at 3,972.
            Assert.That(StoreRoom.CompactsAt, Is.EqualTo(50));
            Assert.That(StoreRoom.Line, Is.EqualTo(3970));
            Assert.That(Naming(3970).Room.Content * 2, Is.GreaterThanOrEqualTo(StoreFormat.MaxWritten));
            Assert.That(Naming(3969).Room.Content * 2, Is.LessThan(StoreFormat.MaxWritten));
            Assert.That(2 * (StoreRoom.Line - 1) + 1, Is.LessThanOrEqualTo(7941), "two copies at the line meet within the most a summary entry names and still fits");
            Assert.That(Naming(2 * (StoreRoom.Line - 1) + 1).Room.HasRoom, Is.True);
        }

        [TestCase(1)]
        [TestCase(9)]
        [TestCase(3970)]
        [TestCase(65535)]
        public void The_room_for_names_reaches_the_share_where_the_next_write_compacts_first_whatever_the_height(int height)
        {
            // `STORE.md` §643: what the pages and the log state of the room for names, how full it
            // is, and what the trigger asks, how many it names, agree at every height a summary
            // entry can have, since the height takes the content a few characters at the most.
            foreach (var named in new[] { StoreRoom.Line - 1, StoreRoom.Line })
            {
                var room = new StoreRoom(named, height, 10);
                Assert.That(room.CompactsFirst, Is.EqualTo(named >= StoreRoom.Line), named + " named at height " + height);
                Assert.That(room.NamesFull >= StoreRoom.CompactsAt, Is.EqualTo(room.CompactsFirst), named + " named at height " + height);
            }

            Assert.That(new StoreRoom(StoreRoom.Line, height, 7000).ItemsPast, Is.True, "the items the fuller");
            Assert.That(new StoreRoom(StoreRoom.Line + 1000, height, 5500).ItemsPast, Is.False, "the names the fuller");
            Assert.That(new StoreRoom(1, height, 4999).ItemsPast, Is.False, "below the share");
        }

        [Test]
        public void The_items_compact_the_store_first_only_where_those_a_compaction_keeps_are_below_the_share_or_no_item_is_left()
        {
            // `STORE.md` §643: a compaction moves the statements and keeps every other item, so the
            // items call for a compaction only where it brings them back under the share, or where
            // no item is left and it gives the write room.
            Assert.That(new StoreRoom(1, 1, 6000, 1001).ItemsDue, Is.True, "a compaction leaves 49%");
            Assert.That(new StoreRoom(1, 1, 6000, 1001).CompactsFirst, Is.True);
            Assert.That(new StoreRoom(1, 1, 6000, 1000).ItemsDue, Is.False, "a compaction leaves 50%");
            Assert.That(new StoreRoom(1, 1, 6000, 1).ItemsDue, Is.False, "a single statement over the items kept");
            Assert.That(new StoreRoom(1, 1, 6000, 1).CompactsFirst, Is.False);
            Assert.That(new StoreRoom(1, 1, 4999, 4000).ItemsDue, Is.False, "below the share");
            Assert.That(new StoreRoom(1, 1, StoreFormat.MaxItems, 1).ItemsDue, Is.True, "no item left, and a statement that moves");
            Assert.That(new StoreRoom(1, 1, StoreFormat.MaxItems, 0).ItemsDue, Is.False, "no item left, and nothing that moves");

            Assert.That(new StoreRoom(1, 1, 6000, 1).ItemsPast, Is.True, "the items kept past the share, which the line states");
            Assert.That(new StoreRoom(1, 1, 6000, 1001).ItemsPast, Is.False);
        }

        [Test]
        public void A_store_states_how_many_writes_and_items_still_fit()
        {
            var fresh = new ComposedStore(One).Read().Room;
            Assert.That(fresh.Named, Is.EqualTo(1));
            Assert.That(fresh.Items, Is.EqualTo(1));
            Assert.That(fresh.Writes, Is.EqualTo(7941), "a write names a summary entry more than the write before it");
            Assert.That(fresh.ItemsLeft, Is.EqualTo(9998));

            Assert.That(Naming(7941).Room.Writes, Is.EqualTo(1));
            Assert.That(Naming(7942).Room.Writes, Is.EqualTo(0));
            Assert.That(Holding(9999).Room.ItemsLeft, Is.EqualTo(0));
        }

        [Test]
        public void How_far_a_store_has_grown_is_stated_by_its_counts_and_its_ceilings()
        {
            var room = Naming(3972).Room;

            Assert.That(
                room.Grown,
                Does.Contain("3972").And.Contain("131075").And.Contain("262144").And.Contain("9999")
                    .And.Contain(room.Writes.ToString(CultureInfo.InvariantCulture)));
        }

        [TestCase("version")]
        [TestCase("kept")]
        [TestCase("removed")]
        [TestCase("retired")]
        [TestCase("withdrawn")]
        public void Each_kind_of_item_counts_toward_the_ceiling_of_items_alone(string kind)
        {
            // `STORE.md` §627: the item `format` and an item for each of these, so a store holding
            // 9,997 of them has room and a store holding 9,998 has none.
            var fits = Carrying(kind, StoreFormat.MaxItems - 2);
            Assert.That(fits.Room.Items, Is.EqualTo(StoreFormat.MaxItems - 1), fits.Reason);
            Assert.That(fits.Room.HasRoom, Is.True);

            var over = Carrying(kind, StoreFormat.MaxItems - 1);
            Assert.That(over.Room.Items, Is.EqualTo(StoreFormat.MaxItems));
            Assert.That(over.Room.HasRoom, Is.False);
        }

        [Test]
        public void Removals_of_a_single_name_count_an_item_for_each_identifier()
        {
            // `STORE.md` §611: a removal is restated by its name and its identifier both.
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(
                One, 1, string.Empty,
                StoreComposer.Item(("id", new string('1', 32)), ("kind", "removed"), ("name", "reader")),
                StoreComposer.Item(("id", new string('2', 32)), ("kind", "removed"), ("name", "reader"))));

            Assert.That(store.Read().InForce.Room.Items, Is.EqualTo(3));
        }

        [Test]
        public void A_version_a_version_in_force_replaces_is_not_counted_whichever_carries_it()
        {
            // `STORE.md` §611 restates a standing version, and §623 step 3: a version that a
            // version in force of the same object names in `after` does not stand. Two summary
            // entries in force, made apart, the second carrying a version that replaces the
            // first's.
            var first = new string('1', 32);
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 1, string.Empty, VersionItemOf(first, string.Empty)));
            store.Add(Head(One, 1, string.Empty, VersionItemOf(new string('2', 32), first, "rule:" + first)));

            var reading = store.Read();

            Assert.That(reading.InForce.HeadsInForce, Has.Count.EqualTo(2));
            Assert.That(reading.InForce.Room.Items, Is.EqualTo(2), "the item format and the standing version");
            Assert.That(reading.InForce.Restated().Count(item => item.Kind == "version"), Is.EqualTo(1));
        }

        [Test]
        public void A_standing_answer_to_a_renewal_counts_an_item_and_an_answer_it_replaces_none()
        {
            // `STORE.md` §618 and §643: a standing answer is restated by the summary entry for good,
            // an item for each client ever answered; an answer replaced by the next answer about
            // the client is no standing version and counts nothing, and an answer of an object of
            // nothing is a record, restated and counted as any.
            var client = new string('3', 64);
            var store = new ComposedStore(One);
            var first = StoreComposer.RuleVersion(One, "renew:" + client, "refuse:forever");
            var lift = store.Add(StoreComposer.RuleVersion(One, "renew:" + client, "ask", first.Hex));
            var other = store.Add(StoreComposer.RuleVersion(One, "renew:" + new string('4', 64), "refuse:until:2026-12-14T23:00:00Z"));
            var nothing = store.Add(StoreComposer.RuleVersion(One, "renew:" + new string('C', 64), "refuse:forever"));
            store.RestateAll(new[] { lift, other, nothing }.Select(version =>
            {
                var content = Newtonsoft.Json.Linq.JObject.Parse(version.Strings[StoreComposer.Data]);
                var after = (string)content["after"];
                return StoreComposer.RuleVersionItem(
                    version, (string)content["object"], (string)content["doc"], string.IsNullOrEmpty(after) ? System.Array.Empty<string>() : after.Split(' '));
            }));
            store.Add(first);
            store.Delete(first);

            var reading = store.Read();

            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(reading.InForce.Room.Items, Is.EqualTo(4), "the item format and the three standing answers");
            Assert.That(
                reading.InForce.Restated().Where(item => item.Kind == "version").Select(item => item.Member("id")),
                Is.EquivalentTo(new[] { lift.Hex, other.Hex, nothing.Hex }));
        }

        [Test]
        public void The_next_height_stops_at_its_ceiling_and_a_fifth_digit_takes_a_character()
        {
            Assert.That(Heading(StoreFormat.MaxNumber).Room.Height, Is.EqualTo(StoreFormat.MaxNumber));
            Assert.That(Heading(StoreFormat.MaxNumber - 1).Room.Height, Is.EqualTo(StoreFormat.MaxNumber));
            Assert.That(
                Heading(9999).Room.Content - Heading(9998).Room.Content,
                Is.EqualTo(1),
                "the next height of 10,000 is a digit longer than 9,999");
            Assert.That(
                Heading(StoreFormat.MaxNumber).Room.Content,
                Is.EqualTo(Heading(StoreFormat.MaxNumber - 1).Room.Content),
                "at the ceiling the next height is the same");
        }

        [Test]
        public void A_deletion_record_of_a_summary_entry_raises_the_next_height_and_is_named_where_no_after_names_it()
        {
            // `STORE.md` §611: the next summary entry is higher than any summary entry present or
            // told of, and names every summary entry a deletion record tells of.
            var store = new ComposedStore(One);
            var told = StoreComposer.IdentifierOf(One, "head", "store", 7, new string('5', 64));
            store.Deleted.Add(told);

            var room = store.Read().InForce.Room;

            Assert.That(room.Height, Is.EqualTo(8));
            Assert.That(store.Read().InForce.After, Does.Contain(KeePassGate.Hex.Of(told)));
            Assert.That(room.Named, Is.EqualTo(2), "the summary entry present and the summary entry told of");
        }

        [Test]
        public void The_seal_s_write_is_held_to_the_room_as_every_write_is()
        {
            // `STORE.md` §625 and §643: a store stopped by a summary entry deleted that nothing
            // replaces, whose next summary entry names as many as a string holds, is sealed; a
            // summary entry more, and it has no room, which the seal lifts, its ledger taking every
            // name its summary entry would have named; and a store with no item left is not
            // sealed.
            var fits = Stopped(7941);
            Assert.That(fits.State, Is.EqualTo(StoreState.Stopped));
            Assert.That(fits.Room.Named, Is.EqualTo(7941));
            string refused;
            var seal = KeePassGate.Authority.SealActs.Seal(fits, out refused);
            Assert.That(seal, Is.Not.Null, refused);
            var write = StoreWrite.Plan(fits, new[] { seal }, "0.3.0");
            Assert.That(write.Refused, Is.Null);
            Assert.That(write.Add[write.Add.Count - 1].Content.Length, Is.LessThanOrEqualTo(StoreFormat.MaxWritten));

            var over = Stopped(7942);
            Assert.That(over.Room.HasRoom, Is.False);
            var lifting = KeePassGate.Authority.SealActs.Seal(over, out refused);
            Assert.That(lifting, Is.Not.Null, refused);
            var lifted = StoreWrite.Plan(over, new[] { lifting }, "0.3.0");
            Assert.That(lifted.Refused, Is.Null);
            Assert.That(lifted.Add[lifted.Add.Count - 1].Member("after"), Is.Empty, "the seal's summary entry names nothing");
            Assert.That(lifted.Add.Single(record => record.Kind == "replaced").Strings.Values.Max(value => value.Length), Is.LessThanOrEqualTo(StoreFormat.MaxWritten));
            seal.Forget();
            lifting.Forget();

            var frozen = Carrying(StoreKinds.Revoked, StoreFormat.MaxItems - 1);
            Assume.That(frozen.Room.HasRoom, Is.False);
            Assert.That(frozen.State, Is.EqualTo(StoreState.Frozen));
            Assert.That(KeePassGate.Authority.SealActs.Seal(frozen, out refused), Is.Null, "a frozen store is not stopped");

            var full = StoppedCarrying(StoreKinds.Retired, StoreFormat.MaxItems - 1);
            Assume.That(full.State, Is.EqualTo(StoreState.Stopped), full.Reason);
            Assume.That(full.Room.ItemsLeft, Is.EqualTo(0));
            Assert.That(KeePassGate.Authority.SealActs.Seal(full, out refused), Is.Null, "no item left");
            Assert.That(refused, Does.Contain("no room for the seal's write"));

            // A store whose items are statements of certificates taken away is sealed, its ledger
            // carrying them, `STORE.md` §611 and §625.
            var statements = StoppedCarrying(StoreKinds.Withdrawn, StoreFormat.MaxItems - 1);
            Assume.That(statements.State, Is.EqualTo(StoreState.Stopped), statements.Reason);
            Assume.That(statements.Room.ItemsLeft, Is.EqualTo(0));
            var carrying = KeePassGate.Authority.SealActs.Seal(statements, out refused);
            Assert.That(carrying, Is.Not.Null, refused);
            var carried = StoreWrite.Plan(statements, new[] { carrying }, "0.3.0");
            Assert.That(carried.Refused, Is.Null);
            Assert.That(carried.Add.Single(record => record.Kind == "replaced").Carried, Has.Count.EqualTo(StoreFormat.MaxItems - 1), "the seal's ledger carries every statement");
            Assert.That(carried.Add[carried.Add.Count - 1].Strings.Keys.Count(name => name.StartsWith(StoreFormat.ItemPrefix, StringComparison.Ordinal)), Is.EqualTo(1), "its summary entry holds the item format alone");
            carrying.Forget();
        }

        [Test]
        public void A_frozen_store_that_is_also_stopped_is_stopped()
        {
            // `STORE.md` §656: `frozen` is asked only of a store that is otherwise served.
            var reading = StoppedCarrying(StoreKinds.Revoked, StoreFormat.MaxItems - 1);

            Assert.That(reading.Room.HasRoom, Is.False);
            Assert.That(reading.State, Is.EqualTo(StoreState.Stopped));
            Assert.That(reading.IsWhole, Is.False);
            Assert.That(StoreWords.Of(reading.State), Is.EqualTo("stopped"));
            Assert.That(StoreLosses.Of(reading).Stops, Is.EqualTo(new[] { StoreStop.SummaryEntryDeleted }), "the room is no condition of the stop");
        }

        /// <summary>
        /// A store stopped by a summary entry deleted that nothing replaces, whose next summary
        /// entry names this many summary entries.
        /// </summary>
        private static StoreReading Stopped(int named)
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 1, Identifiers(0, named - 2)));
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 2, new string('5', 64)));
            return store.Read();
        }

        /// <summary>
        /// The same store stopped by a summary entry deleted that nothing replaces.
        /// </summary>
        private static StoreReading StoppedCarrying(string kind, int count)
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 1, string.Empty, Enumerable.Range(0, count).Select(index => ItemOf(kind, index)).ToArray()));
            store.Deleted.Add(StoreComposer.IdentifierOf(One, "head", "store", 2, new string('5', 64)));
            return store.Read();
        }

        /// <summary>A whole store whose summary entry carries this many items of a kind, beside the item format.</summary>
        private static StoreReading Carrying(string kind, int count)
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 1, string.Empty, Enumerable.Range(0, count).Select(index => ItemOf(kind, index)).ToArray()));
            return store.Read();
        }

        private static string ItemOf(string kind, int index)
        {
            var id = index.ToString("x32", CultureInfo.InvariantCulture);
            var value = index.ToString("x64", CultureInfo.InvariantCulture);
            switch (kind)
            {
                case "version":
                    return VersionItemOf(id, string.Empty);
                case "kept":
                    return StoreComposer.Item(("after", string.Empty), ("id", id), ("key", StoreComposer.KeyName(Three)), ("kind", "kept"));
                case "removed":
                    return StoreComposer.Item(("id", id), ("kind", "removed"), ("name", "reader"));
                case "retired":
                    return StoreComposer.Item(("authority", value), ("kind", "retired"));
                default:
                    return StoreComposer.Item(("certificate", value), ("id", id), ("kind", "withdrawn"), ("renewed", string.Empty));
            }
        }

        /// <summary>The item of a version under this identifier, of its own object unless another is given.</summary>
        private static string VersionItemOf(string id, string after, string objectName = null)
        {
            return StoreComposer.Item(
                ("after", after), ("doc", "a rule"), ("id", id), ("kind", "version"), ("object", objectName ?? "rule:" + id));
        }

        /// <summary>A whole store whose summary entry stands at this height.</summary>
        private static StoreReading Heading(int height)
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, height, string.Empty));
            return store.Read();
        }

        /// <summary>A whole store whose next summary entry names this many summary entries.</summary>
        private static StoreReading Naming(int named)
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(One, 1, Identifiers(0, named - 1)));
            return store.Read();
        }

        /// <summary>A whole store whose next summary entry holds this many items.</summary>
        private static StoreReading Holding(int items)
        {
            var store = new ComposedStore(One);
            store.Drop(store.Head);
            store.Add(Head(
                One, 1, string.Empty,
                Enumerable.Range(0, items - 1)
                    .Select(index => StoreComposer.Item(("client", index.ToString("x64", CultureInfo.InvariantCulture)), ("kind", "revoked")))
                    .ToArray()));
            return store.Read();
        }

        /// <summary>Identifiers of summary entries the file does not hold, as an `after` names them.</summary>
        private static string Identifiers(int from, int count)
        {
            return string.Join(" ", Enumerable.Range(from, count).Select(index => index.ToString("x32", CultureInfo.InvariantCulture)));
        }
    }
}
