using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using KeePassGate.Store;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The cost of a reading in the number of store keys a file brings, and its answer past the
    /// ceiling on them, `StoreFormat.MaxKeys`.
    /// </summary>
    /// <remarks>
    /// Anybody can make a file whose entries each pass under a key of their own, since a key is
    /// found by passing under itself, `STORE.md` §621, and an operator can be handed one to
    /// synchronize. Such a file has to cost a reading what any file of its size costs.
    ///
    /// The bound of each gated test is on the processor time of the thread that reads, and not on
    /// the clock. On a busy machine the clock also counts the time other programs had the
    /// processor: a reading of a quarter of a second once took 1.2 seconds by the clock and failed
    /// its bound of one. A reading waits for nothing and starts no thread, so its processor time
    /// is all of its cost. A wait added to it would not count here. The explicit test compares two
    /// readings by the clock, since both are too short for the steps of the processor time.
    /// </remarks>
    [TestFixture]
    public sealed class StoreReadingBoundTests
    {
        private const string Nonce = "00112233445566778899aabbccddeeff";

        [Test]
        public void A_file_that_brings_a_key_for_each_of_its_entries_is_read_in_bounded_time()
        {
            // Entries each an authority under a key of its own. The first reading is the hold that
            // meets the file, and the second every hold after it, answered by what the checked
            // forms keep. With every key asked of every version the first took 10 to 15 seconds
            // for a thousand keys, past the five a hold may run, and it takes under a tenth of a
            // second here.
            const int count = 1000;
            var versions = new StoreVersions();
            var candidates = Enumerable.Range(0, count).Select(index => versions.Candidate(Authority(index))).ToList();

            var first = new StoreKept();
            var (reading, firstTime) = Timed(
                "the first reading of " + count.ToString(CultureInfo.InvariantCulture) + " keys",
                () => StoreReading.Of(candidates, Array.Empty<byte[]>(), new StoreKept(), first));
            var (again, secondTime) = Timed(
                "the second reading", () => StoreReading.Of(candidates, Array.Empty<byte[]>(), first, new StoreKept()));

            Assert.That(reading.State, Is.EqualTo(StoreState.Split));
            Assert.That(again.State, Is.EqualTo(StoreState.Split));
            Assert.That(firstTime, Is.LessThan(TimeSpan.FromSeconds(3)));
            Assert.That(secondTime, Is.LessThan(TimeSpan.FromSeconds(1)));
        }

        [Test]
        public void The_tags_of_a_key_are_made_once_and_kept_with_its_form()
        {
            // `STORE.md` §649: a hold past the ceiling takes no digest. Two readings that share
            // the checked forms share each key's tags, by the very object.
            var versions = new StoreVersions();
            var candidates = Enumerable.Range(0, StoreFormat.MaxKeys + 1).Select(index => versions.Candidate(Authority(index))).ToList();
            var kept = new StoreKept();
            var reading = StoreReading.Of(candidates, Array.Empty<byte[]>(), null, kept);
            var tags = reading.Found.Select(key => key.Tags).ToList();

            var again = StoreReading.Of(candidates, Array.Empty<byte[]>(), kept, new StoreKept());

            Assert.That(again.Found, Has.Count.EqualTo(tags.Count));
            for (var index = 0; index < tags.Count; index++)
            {
                Assert.That(again.Found[index].Tags, Is.SameAs(tags[index]));
            }
        }

        [Test]
        public void A_file_of_many_ledgers_and_deletion_records_is_read_in_bounded_time()
        {
            // A store under a key of its own that somebody made: thousands of ledgers, each naming
            // a single identifier, and tens of thousands of deletion records under the tag of a
            // version. It reads as any store does, and KeePass's thread is held for it. With each
            // ledger asked about each identifier it took 7 seconds, and with a single list of
            // their names a quarter of a second.
            var key = KeyOf(0);
            var versions = new StoreVersions();
            var tag = StoreComposer.Tag(key, "version");
            var deletions = Enumerable.Range(0, 80000).Select(index => tag.Concat(Unplaced(index).Take(13)).ToArray()).ToList();
            var candidates = new[] { versions.Candidate(Authority(0)) }
                .Concat(Enumerable.Range(0, 8000).Select(index => versions.Candidate(
                    StoreComposer.Ledger(key, new[] { Hex.Of(deletions[index]) }, Array.Empty<(string, string, string, string)>()))))
                .ToList();

            var (reading, time) = Timed("the reading", () => StoreReading.Of(candidates, deletions, new StoreKept(), new StoreKept()));

            Assert.That(reading.InForce.Ledger.Present, Has.Count.EqualTo(8000));
            Assert.That(time, Is.LessThan(TimeSpan.FromSeconds(3)));
        }

        [Test]
        public void A_file_of_many_statements_under_a_single_identifier_is_read_in_bounded_time()
        {
            // A summary entry somebody made: 9,000 items of certificates taken away, each under the
            // same identifier and naming a renewal of its own. Compared by their identifier alone
            // they took every hold after the first 3.3 seconds, and by every text 40 milliseconds.
            var key = KeyOf(0);
            var versions = new StoreVersions();
            var certificate = new string('c', 64);
            var items = Enumerable.Range(0, 9000)
                .Select(index => StoreComposer.Item(
                    ("certificate", certificate), ("id", new string('7', 32)), ("kind", "withdrawn"), ("renewed", index.ToString("x64", CultureInfo.InvariantCulture))))
                .ToArray();
            var candidates = new[] { versions.Candidate(Authority(0)), versions.Candidate(StoreRecords.Head(key, 1, string.Empty, items)) };
            var first = new StoreKept();
            StoreReading.Of(candidates, Array.Empty<byte[]>(), new StoreKept(), first);

            var (reading, time) = Timed("the reading", () => StoreReading.Of(candidates, Array.Empty<byte[]>(), first, new StoreKept()));

            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(reading.InForce.StatementsOf(certificate), Has.Count.EqualTo(9000));
            Assert.That(time, Is.LessThan(TimeSpan.FromSeconds(1)));
        }

        [Test]
        public void A_file_of_many_deletion_records_about_a_single_name_is_read_in_bounded_time()
        {
            // The first ten bytes of a removal tell the name it is about, and anybody who has
            // opened the database can put them before any other six. 20,000 such deletion records
            // compared pair by pair took 45 seconds, and once each 20 milliseconds.
            var key = KeyOf(0);
            var versions = new StoreVersions();
            var removal = StoreComposer.Record(key, "removed", "profile:reader", StoreComposer.Content(("name", "reader")));
            var deletions = Enumerable.Range(0, 20000)
                .Select(index => removal.Identifier.Take(10).Concat(StoreComposer.BytesOf(index.ToString("x12", CultureInfo.InvariantCulture))).ToArray())
                .ToList();
            var candidates = new[] { versions.Candidate(Authority(0)), versions.Candidate(removal), versions.Candidate(StoreRecords.Head(key, 1, string.Empty)) };

            var (reading, time) = Timed("the reading", () => StoreReading.Of(candidates, deletions, new StoreKept(), new StoreKept()));

            Assert.That(reading.InForce.RemovalsByDeletion, Has.Count.EqualTo(20000));
            Assert.That(time, Is.LessThan(TimeSpan.FromSeconds(3)));
        }

        [TestCase(false, TestName = "A_file_of_many_versions_of_a_row_beside_deletion_records_of_others_is_read_in_bounded_time")]
        [TestCase(true, TestName = "A_file_of_many_versions_of_a_row_beside_deleted_records_of_the_row_is_read_in_bounded_time")]
        public void Versions_of_a_row_beside_many_deletion_records(bool own)
        {
            // 9,000 versions of a single row, each settling a lost version of its own, against
            // 20,000 deletion records at the row's place, or against 3,000 further versions each
            // present beside its own deletion record. The list of every version was searched for
            // each of them, 3.2 seconds for the 20,000.
            var key = KeyOf(0);
            var versions = new StoreVersions();
            var row = StoreComposer.RowObject(new string('1', 32), "pf");
            var place = StoreComposer.RuleVersion(key, row, "row:R").Hex.Substring(0, 20);
            Func<string, int, string> at = (block, index) => place + block + index.ToString("x8", CultureInfo.InvariantCulture);
            var items = Enumerable.Range(0, 9000)
                .Select(index => StoreComposer.Item(
                    ("after", string.Empty), ("doc", "row:R"), ("id", at("0000", index)), ("kind", "version"), ("lost", at("ffff", index)), ("object", row)))
                .ToArray();
            var deleted = Enumerable.Range(0, own ? 3000 : 0).Select(index => StoreComposer.RuleVersion(key, row, "row:R", new[] { at("eeee", index) })).ToList();
            var candidates = new[] { Authority(0), StoreRecords.Head(key, 1, string.Empty, items) }.Concat(deleted).Select(record => versions.Candidate(record)).ToList();
            var deletions = own
                ? deleted.Select(record => record.Identifier).ToList()
                : Enumerable.Range(0, 20000).Select(index => StoreComposer.BytesOf(at("aaaa", index))).ToList();
            var first = new StoreKept();
            StoreReading.Of(candidates, deletions, new StoreKept(), first);

            var (reading, time) = Timed("the reading", () => StoreReading.Of(candidates, deletions, first, new StoreKept()));

            Assert.That(reading.InForce, Is.Not.Null, reading.Reason);
            Assert.That(reading.InForce.VersionsOf(row), Has.Count.EqualTo(9000));
            Assert.That(reading.InForce.LostOf(row), Has.Count.EqualTo(deletions.Count));
            Assert.That(time, Is.LessThan(TimeSpan.FromSeconds(1)));
        }

        [Test]
        [Explicit("a measurement to read, with a bound set from it")]
        public void Past_the_ceiling_a_second_reading_costs_what_the_same_entries_giving_no_key_cost()
        {
            // Twenty thousand entries, each an authority under a key of its own, against twenty
            // thousand of the same shape that give no key, their identifiers not the ones their
            // contents give: what the second costs is the reading of that many versions and
            // nothing under any key, so the first may cost it a constant more and nothing that
            // grows with the keys found. Run with `dotnet test --filter` and this name, in Release.
            var versions = new StoreVersions();
            var keyed = Enumerable.Range(0, 20000).Select(index => versions.Candidate(Authority(index))).ToList();
            var keyless = Enumerable.Range(0, 20000)
                .Select(index => versions.Candidate(Unplaced(index), Authority(index).Strings))
                .ToList();

            var keyedTime = SecondReading(keyed);
            var keylessTime = SecondReading(keyless);

            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "figure: 20000 keys, second reading {0:F0} ms, the same entries giving no key {1:F0} ms",
                keyedTime.TotalMilliseconds,
                keylessTime.TotalMilliseconds));

            Assert.That(keyedTime, Is.LessThan(TimeSpan.FromTicks((keylessTime.Ticks * 2) + TimeSpan.FromMilliseconds(50).Ticks)));
        }

        [Test]
        public void At_the_ceiling_every_key_is_judged_and_past_it_none_is_and_the_store_is_split()
        {
            var at = Keyed(StoreFormat.MaxKeys);
            var reading = StoreReading.Of(at.Candidates, Array.Empty<byte[]>(), null, new StoreKept());

            Assert.That(reading.State, Is.EqualTo(StoreState.Split));
            Assert.That(reading.Reason, Does.StartWith("records under " + StoreFormat.MaxKeys));
            Assert.That(reading.Holds(at.Stranger), Is.True, "a stranger's entry carries a string of the store");

            var past = Keyed(StoreFormat.MaxKeys + 1);
            var beyond = StoreReading.Of(past.Candidates, Array.Empty<byte[]>(), null, new StoreKept());

            Assert.That(beyond.State, Is.EqualTo(StoreState.Split));
            Assert.That(beyond.Judged, Is.False, "nothing of the store is judged, so it counts nothing");
            Assert.That(
                beyond.Reason,
                Does.Contain((StoreFormat.MaxKeys + 1).ToString(CultureInfo.InvariantCulture) + " store keys")
                    .And.Contain("all " + past.Candidates.Count.ToString(CultureInfo.InvariantCulture) + " entries")
                    .And.Contain("have to be deleted before the store is judged again"),
                "the line names the keys, what is hidden, and what the operator does");
            Assert.That(reading.Judged, Is.True);
        }

        [Test]
        public void Past_the_ceiling_the_guard_hides_every_entry_carrying_a_string_of_the_store_and_no_other()
        {
            var past = Keyed(StoreFormat.MaxKeys + 1);
            var beyond = StoreReading.Of(past.Candidates, Array.Empty<byte[]>(), null, new StoreKept());

            foreach (var candidate in past.Candidates)
            {
                Assert.That(beyond.Holds(candidate.Identifier), Is.True, candidate.Hex);
            }

            Assert.That(beyond.Holds(past.Stranger), Is.True, "a stranger's entry carries a string of the store");
            Assert.That(beyond.Holds(past.Stripped), Is.False, "a record stripped of its strings carries nothing of the store");
            Assert.That(beyond.Holds(new byte[16]), Is.False, "an entry of the operator's is served");
        }

        [Test]
        public void Past_the_ceiling_a_key_found_again_is_held_by_the_form_the_next_reading_keeps()
        {
            // Past the ceiling a second carrier of a key found already is never asked about it,
            // so a reading after the first carrier went reads that carrier's form again from its
            // strings: the key the reading finds is the form read again, which the forms kept
            // next hold, and not the form it replaces, whose key is overwritten as the forms kept
            // before are let go.
            var versions = new StoreVersions();
            var first = versions.Candidate(Authority(0));
            var again = versions.Candidate(Authority(0, new string('f', 64)));
            var candidates = new[] { first, again }
                .Concat(Enumerable.Range(1, StoreFormat.MaxKeys).Select(index => versions.Candidate(Authority(index))))
                .ToList();

            var kept = new StoreKept();
            Assert.That(StoreReading.Of(candidates, Array.Empty<byte[]>(), null, kept).Judged, Is.False, "past the ceiling");

            var next = new StoreKept();
            var reading = StoreReading.Of(candidates.Skip(1).ToList(), Array.Empty<byte[]>(), kept, next);
            kept.Leave(next);

            Assert.That(reading.Judged, Is.False, "past the ceiling still");
            Assert.That(
                reading.Found.Select(found => Hex.Of(found.Bytes)),
                Is.EqualTo(Enumerable.Range(0, StoreFormat.MaxKeys + 1).Select(index => Hex.Of(KeyOf(index)))),
                "every key found whole once the forms kept before are let go");
            next.Clear();
        }

        internal static (List<StoreCandidate> Candidates, byte[] Stranger, byte[] Stripped) Keyed(int keys)
        {
            var versions = new StoreVersions();
            var candidates = Enumerable.Range(0, keys).Select(index => versions.Candidate(Authority(index))).ToList();

            var stranger = Enumerable.Repeat((byte)0x55, 16).ToArray();
            candidates.Add(versions.Candidate(
                stranger,
                new Dictionary<string, string> { { "KPG.Kind", "revoked" }, { "KPG.Data", "{}" }, { "KPG.Mac", "00" } }));

            // A record of the first key, every string of the store taken off it, so no candidate.
            var stripped = StoreComposer.Tag(KeyOf(0), "revoked").Concat(new byte[13]).ToArray();
            return (candidates, stranger, stripped);
        }

        /// <summary>
        /// The reading, and the processor time this thread spent on it, with that time and the
        /// clock's written to the output.
        /// </summary>
        /// <remarks>
        /// Windows counts the processor time of a thread in steps of about 16 ms, which is enough
        /// for a bound of a second and not for a figure of a few milliseconds.
        /// </remarks>
        private static (StoreReading Reading, TimeSpan Worked) Timed(string name, Func<StoreReading> read)
        {
            using (var process = Process.GetCurrentProcess())
            {
                var id = (int)TestNativeMethods.GetCurrentThreadId();
                var thread = process.Threads.Cast<ProcessThread>().Single(candidate => candidate.Id == id);
                var before = thread.TotalProcessorTime;
                var clock = Stopwatch.StartNew();
                var reading = read();
                var elapsed = clock.Elapsed;
                var worked = thread.TotalProcessorTime - before;

                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "figure: {0}, {1:F0} ms by the clock, {2:F0} ms of processor time",
                    name,
                    elapsed.TotalMilliseconds,
                    worked.TotalMilliseconds));
                return (reading, worked);
            }
        }

        private static TimeSpan SecondReading(IReadOnlyList<StoreCandidate> candidates)
        {
            var kept = new StoreKept();
            StoreReading.Of(candidates, Array.Empty<byte[]>(), new StoreKept(), kept);
            var clock = Stopwatch.StartNew();
            StoreReading.Of(candidates, Array.Empty<byte[]>(), kept, new StoreKept());
            return clock.Elapsed;
        }

        /// <summary>An identifier no content gives, so the version under it gives no key.</summary>
        private static byte[] Unplaced(int index)
        {
            var identifier = new byte[16];
            BitConverter.GetBytes(index).CopyTo(identifier, 0);
            identifier[15] = 0xee;
            return identifier;
        }

        private static StoreComposer.Composed Authority(int index)
        {
            return Authority(index, index.ToString("x64", CultureInfo.InvariantCulture));
        }

        /// <summary>An authority under the key of this place, with this `id`.</summary>
        private static StoreComposer.Composed Authority(int index, string id)
        {
            var key = KeyOf(index);
            return StoreComposer.Record(
                key, "authority", "authority:" + id,
                StoreComposer.Content(("id", id), ("nonce", Nonce), ("storeKey", StoreComposer.HexOf(key))));
        }

        private static byte[] KeyOf(int index)
        {
            return StoreComposer.Key("bound/" + index.ToString(CultureInfo.InvariantCulture));
        }
    }
}
