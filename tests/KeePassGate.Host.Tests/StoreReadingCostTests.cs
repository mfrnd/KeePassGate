using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using KeePassGate.Acl;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Transport;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// What reading the plugin's store holds KeePass's thread for, through the real router and
    /// vault, `STORE.md` §620 and §644, with the admission of a connection read by meaning,
    /// §615 and §648, and the names read beside it, §616, and what a write of the operator's and
    /// a pairing's write into it hold the thread for, §627, recorded in `FINDINGS.md` section 22,
    /// an OK above versions that follow among them, §617 and §643, what the standing answers to
    /// a renewal cost a connection's hold, their write and the store, §618 and §643, what a
    /// ledger of replaced entries costs a hold and a compaction's write holds the thread for, §643,
    /// and what the guard of a client's write into a frozen store holds it for, §656.
    /// </summary>
    /// <remarks>
    /// **A measurement to read, and not a gate to pass**, since a time on a shared machine is no
    /// assertion. Run it in Release, the fixture alone in the filter, since a fixture marked
    /// explicit runs only where the filter names it alone: from the repository's root,
    /// `dotnet test tests\KeePassGate.Host.Tests -c Release` with
    /// `--filter FullyQualifiedName~StoreReadingCostTests`, and read the output, each line of
    /// which names the configuration it was built in. Over 10,000 entries in a hundred groups,
    /// without history and with ten history items each, KeePass's default limit, beside a store
    /// of about as many entries as the growth run left after a thousand writes: each request is a
    /// hold of its own, timed from the moment KeePass's thread is held to the moment it is let go,
    /// the median and the worst of 21 after a first. The first is printed as such only where it is
    /// a hold with nothing kept.
    /// </remarks>
    [TestFixture]
    [Explicit("a measurement to read, not a gate to pass")]
    public sealed partial class StoreReadingCostTests
    {
        private const int Entries = 10000;
        private const int Groups = 100;
        private const int Decisions = 280;
        private const int Runs = 21;
        private const string Profile = "agent";

        /// <summary>The versions a write deletes in the measurement of a write that replaces many.</summary>
        private const int ReplacedVersions = 2000;

        /// <summary>The OKs above versions that follow timed after a first, each renewing every version below.</summary>
        private const int OkRuns = 10;

        /// <summary>The clients of the gate the growth run measured, `STORE.md` §643.</summary>
        private const int GrowthClients = 10;

        /// <summary>The writes timed after a first in the measurement of a store after many renewals.</summary>
        private const int RenewedRuns = 5;

        /// <summary>The answers each client was given in the measurement of clients answered again.</summary>
        private const int AnswersAgain = 10;

        /// <summary>The objects whose versions a stopped store lost, which the seal grants nothing at.</summary>
        private const int LostObjects = 1000;

        /// <summary>The runs of a seal, each a database of its own filled afresh.</summary>
        private const int SealRuns = 5;

        /// <summary>The stores set aside beside the store that stands, in the measurement of a reading after starts.</summary>
        private const int EarlierStores = 3;

        /// <summary>The revocations each earlier store holds, in the same measurement.</summary>
        private const int EarlierRevocations = 1000;

        /// <summary>The moment a refusal until a moment names in the measurements of the answers.</summary>
        private static readonly DateTimeOffset Moment = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

#if DEBUG
        private const string Built = "Debug";
#else
        private const string Built = "Release";
#endif

        /// <summary>The `id` of the authority a composed store serves.</summary>
        private static readonly string Authority = new string('a', 64);

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_request_holds_the_thread_for(int history)
        {
            using (var database = TemporaryDatabase.New())
            {
                var entries = Fill(database.Database, history);
                Store(database.Database);

                var hold = new Timed();
                var store = new StoreReadings(database.Database, hold, null);
                var vault = new KdbxVault(
                    database.Database,
                    new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, null),
                    TestTags.Fixed,
                    hold,
                    null,
                    store);
                var router = GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance));
                var entry = entries[entries.Count / 2].Uuid.ToHexString();

                Report("the store's word, the hold a connection is judged in", hold, () => hold.Hold(() => store.WordFor(Authority)), true);
                Report("a read of an entry", hold, () => Send(router, vault, "/entries/" + entry), false);
                Report("a listing of every entry", hold, () => Send(router, vault, "/entries"), false);

                // A change's turn, on KeePass's own thread, where no stamp is given: its lookup
                // and the client read again inside its rules each ask the store. The save is left
                // out, which is a whole database written and is no reading.
                var keePass = new OnKeePassThread();
                var turnStore = new StoreReadings(database.Database, keePass, null);
                var changing = new KdbxVault(
                    database.Database,
                    new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, null),
                    TestTags.Fixed,
                    keePass,
                    null,
                    turnStore);
                var asking = new KeePassGate.Vault.VaultAsking(
                    found => turnStore.WordFor(Authority) == null, found => KeePassGate.Vault.VaultSight.Least, null, false);
                var times = new List<double>();
                for (var run = 0; run <= Runs; run++)
                {
                    keePass.Readings = 0;
                    var clock = Stopwatch.StartNew();
                    changing.UpdateEntry(entry, new Dictionary<string, string> { { PwDefs.TitleField, "renamed " + run } }, asking);
                    times.Add(clock.Elapsed.TotalMilliseconds);
                }

                var later = times.Skip(1).OrderBy(time => time).ToList();
                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "[{0}] a change's turn: the first change of the series {1:F2} ms, median {2:F2} ms, worst {3:F2} ms, {4} readings of the store a change",
                    Built,
                    times[0],
                    later[later.Count / 2],
                    later[later.Count - 1],
                    keePass.Readings));
            }
        }

        /// <summary>
        /// A listing of every entry for a client whose last profile alone is granted anything, with
        /// this many groups between the root, which holds the rule, and the groups of the entries.
        /// </summary>
        [TestCase(1, 1, false)]
        [TestCase(8, 10, false)]
        [TestCase(32, 20, false)]
        [TestCase(32, 20, true)]
        [TestCase(32, 60, true)]
        public void What_a_listing_costs_a_client_of_many_profiles_in_a_deep_tree(int profiles, int depth, bool protectedTitles)
        {
            using (var database = TemporaryDatabase.New())
            {
                var above = database.RootGroup;
                for (var level = 1; level < depth; level++)
                {
                    var below = new PwGroup(true, true, "Invented level " + level, PwIcon.Folder);
                    above.AddGroup(below, true);
                    above = below;
                }

                Fill(database.Database, 0, above);
                Store(database.Database);
                database.Database.MemoryProtection.ProtectTitle = protectedTitles;

                var hold = new Timed();
                var vault = new KdbxVault(
                    database.Database,
                    new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, null),
                    TestTags.Fixed,
                    hold,
                    null,
                    new StoreReadings(database.Database, hold, null));
                var held = Enumerable.Range(1, profiles - 1).Select(index => "invented-" + index).Concat(new[] { Profile }).ToList();
                var router = GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance));

                Report(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "a listing for {0} profiles, {1} levels deep{2}",
                        profiles,
                        depth,
                        protectedTitles ? ", titles protected" : string.Empty),
                    hold,
                    () => Send(router, vault, "/entries", held),
                    false);
            }
        }

        [Test]
        public void What_a_hold_costs_at_the_plugin_s_ceilings()
        {
            // The same database beside a store near both of the plugin's ceilings: what is in
            // force and the room are worked out at every hold, over every item and every
            // deletion record of the store, `STORE.md` §623 and §627.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, 0);
                AtTheCeilings(database.Database);

                var hold = new Timed();
                var store = new StoreReadings(database.Database, hold, null);
                Assert.That(hold.Hold(() => store.Now()).Room.HasRoom, Is.True);
                Report("the store's word at the plugin's ceilings", hold, () => hold.Hold(() => store.WordFor(Authority)), false);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void What_the_question_of_a_client_s_write_costs_over_a_frozen_store(bool forAnItem)
        {
            // `STORE.md` §656: a store frozen for want of an item beside a summary entry naming
            // nearly as many summary entries as a string the plugin writes holds, which a
            // compaction gives no room; or frozen for want of names beside half as many items as
            // a summary entry has names for, which a compaction gives room. The guard of a
            // client's write, `StoreReadings.Frozen`, asks which in a hold of its own, beside the
            // hold the same store's word is read in.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, 0);
                if (forAnItem)
                {
                    AtTheCeilings(database.Database, StoreFormat.MaxItems - 1);
                }
                else
                {
                    AtTheCeilings(database.Database, StoreFormat.MaxItems / 2, 7950);
                }

                var hold = new Timed();
                var store = new StoreReadings(database.Database, hold, null);
                var reading = hold.Hold(() => store.Now());
                Assert.That(reading.State, Is.EqualTo(StoreState.Frozen), reading.Reason);
                Assert.That(reading.Room.ItemsLeft == 0, Is.EqualTo(forAnItem), "no item left, or no room for names");
                Assert.That(hold.Hold(() => store.Frozen()), Is.EqualTo(forAnItem), "a client's write is answered frozen where a compaction gives no room");
                var what = (forAnItem ? "frozen for want of an item, " : "frozen for want of names, ")
                           + reading.Room.Named + " summary entries named and " + reading.Room.Items + " items";
                Report("the store's word over a store " + what, hold, () => hold.Hold(() => store.WordFor(Authority)), false);
                Report("the guard of a client's write over the same store", hold, () => hold.Hold(() => store.Frozen()), false);
            }
        }

        [TestCase(30000)]
        [TestCase(300000)]
        public void What_a_hold_costs_beside_a_ledger_of_this_many_names(int names)
        {
            // `STORE.md` §611 and §643: a ledger of replaced entries naming this many summary
            // entries, each deleted with a deletion record the ledger answers, beside a summary
            // entry naming nothing and 10,000 entries. The first hold reads the ledger's names
            // from its strings; every later hold finds them kept with the checked form.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, 0);
                WithALedger(database.Database, names);

                var hold = new Timed();
                var store = new StoreReadings(database.Database, hold, null);
                var reading = hold.Hold(() => store.Now());
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.Named(reading.InForce), Is.EqualTo(names));
                Report("the store's word beside a ledger of " + names + " names, each a deletion record it answers", hold, () => hold.Hold(() => store.WordFor(Authority)), true);
            }
        }

        [Test]
        public void What_a_hold_costs_beside_a_ledger_carrying_30000_statements()
        {
            // `STORE.md` §611 and §643: a ledger carrying this many statements of certificates
            // taken away, beside a summary entry holding no item for them and 10,000 entries. The
            // first hold reads the ledger's strings of statements; every later hold finds them kept
            // with the checked form, and unites them with the store's statements.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, 0);
                WithACarryingLedger(database.Database, 30000, 0);

                var hold = new Timed();
                var store = new StoreReadings(database.Database, hold, null);
                var reading = hold.Hold(() => store.Now());
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Taken(StoreKinds.Withdrawn), Has.Count.EqualTo(30000));
                Assert.That(reading.InForce.Room.Items, Is.EqualTo(1), "no item for a statement the ledger carries");
                Report("the store's word beside a ledger carrying 30000 statements", hold, () => hold.Hold(() => store.WordFor(Authority)), true);
            }
        }

        [Test]
        public void What_a_compaction_s_write_carrying_30000_statements_holds_the_thread_for()
        {
            // `STORE.md` §643: a ledger carrying 29,000 statements and a summary entry holding an
            // item for 1,000 more, beside 10,000 entries; the compaction's write, whose ledger
            // carries all 30,000, timed on the thread that makes it. Each run is a database of its
            // own.
            var writes = new List<double>();
            for (var run = 0; run <= SealRuns; run++)
            {
                using (var database = TemporaryDatabase.New())
                {
                    Fill(database.Database, 0);
                    WithACarryingLedger(database.Database, 29000, 1000);
                    var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);

                    var clock = Stopwatch.StartNew();
                    var written = plain.Write(reading =>
                    {
                        string refused;
                        return CompactActs.Compact(reading, out refused);
                    });
                    writes.Add(clock.Elapsed.TotalMilliseconds);
                    Assert.That(written.Taken, Is.True, written.Reason);
                    using (var reading = plain.Read())
                    {
                        Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                        Assert.That(StoreLedgers.InForce(reading.InForce).Single().Form.Carried, Has.Count.EqualTo(30000));
                        Assert.That(reading.InForce.Room.Items, Is.EqualTo(1));
                    }
                }
            }

            Print("the compaction's write carrying 30000 statements", writes);
        }

        [Test]
        public void What_a_compaction_s_write_at_the_most_names_a_summary_entry_holds_holds_the_thread_for()
        {
            // `STORE.md` §643, C11 of the measured code: a summary entry naming as many summary
            // entries as leave the store room for its next write, each deleted with a deletion
            // record, beside 10,000 entries; the compaction's write timed on the thread that makes
            // it: the reading in the writer's turn, the act composed, the plan and the
            // application. Each run is a database of its own.
            var writes = new List<double>();
            var named = 0;
            for (var run = 0; run <= SealRuns; run++)
            {
                using (var database = TemporaryDatabase.New())
                {
                    Fill(database.Database, 0);
                    var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                    named = Fullest(database.Database, plain);

                    var clock = Stopwatch.StartNew();
                    var written = plain.Write(reading =>
                    {
                        string refused;
                        return CompactActs.Compact(reading, out refused);
                    });
                    writes.Add(clock.Elapsed.TotalMilliseconds);
                    Assert.That(written.Taken, Is.True, written.Reason);
                    using (var reading = plain.Read())
                    {
                        Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                        Assert.That(StoreLedgers.Named(reading.InForce), Is.EqualTo(named));
                    }
                }
            }

            Print("the compaction's write naming " + named + " summary entries", writes);
        }

        [TestCase(0, 1)]
        [TestCase(0, GrowthClients)]
        [TestCase(10, 1)]
        [TestCase(10, GrowthClients)]
        public void What_a_connection_s_hold_costs_with_its_admission_read_by_meaning(int history, int clients)
        {
            // The hold a connection is judged in, the product's own target asked for the
            // admission of the certificate on the connection, read by meaning from the reading of
            // that hold, `STORE.md` §615 and §648: beside a composed store, with a
            // single admission and with as many as the gate of the growth run admitted.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                var served = new StoredAdmissions(database.Database);
                var authority = StoreSeeds.Authority(served.Store);
                var key = served.KeyInForce();
                var revoked = new PwGroup(true, true, "Revoked", PwIcon.Folder);
                database.RootGroup.AddGroup(revoked, true);
                served.Restated(Revocations(revoked, key));
                var admitted = Enumerable.Range(0, clients).Select(client => Admit(database.Database, key, authority, null, null, out _)).Last();

                Measured(
                    database.Database,
                    admitted,
                    "the hold a connection is judged in, its admission read by meaning, "
                    + (clients == 1 ? "beside a single admission" : "beside " + clients + " admissions")
                    + (history == 0 ? ", entries without history" : ", entries with " + history + " history items"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void What_a_connection_s_hold_costs_at_the_ceiling_of_statements(bool chained)
        {
            // A summary entry restating as many certificates taken away as leave the store room,
            // beside a pairing's admission; or with each of them renewed from the certificate
            // before it and naming the next, and the admission at the end of that chain, whose
            // judgment follows every statement back to the certificate first paired, `STORE.md`
            // §648 rule 4. Asked of the product's own target, as a connection is judged.
            using (var database = TemporaryDatabase.New())
            {
                // No recycle bin, since Create would make the bin and record it in an item of the
                // summary entry, `STORE.md` §619, taking the item name the statements leave free.
                database.Database.RecycleBinEnabled = false;
                Fill(database.Database, 0);
                var admitted = Statements(database.Database, StoreFormat.MaxItems - 2, chained);

                using (var reading = new StoredAdmissions(database.Database).Store.Read())
                {
                    Assert.That(reading.Room.HasRoom, Is.True, "the store has room");
                }

                Measured(
                    database.Database,
                    admitted,
                    chained
                        ? "the hold a connection is judged in, at the end of a chain as long as the statements"
                        : "the hold a connection is judged in, beside the ceiling of statements");
            }
        }

        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(10, false)]
        [TestCase(10, true)]
        public void What_a_connection_s_hold_costs_with_the_names_it_reads(int history, bool removedOften)
        {
            // The hold a connection is judged in reads the names beside the admission, `STORE.md`
            // §616 and §620: beside a composed store and a pairing's admission, with
            // 32 names on the list; or with a single name removed and added again as often as the
            // room allows, so that its addition names all those removals, each known as an item
            // of the summary entry.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                var served = new StoredAdmissions(database.Database);
                var authority = StoreSeeds.Authority(served.Store);
                var key = served.KeyInForce();
                var revoked = new PwGroup(true, true, "Revoked", PwIcon.Folder);
                database.RootGroup.AddGroup(revoked, true);
                served.Restated(Revocations(revoked, key));
                var admitted = Admit(database.Database, key, authority, null, null, out _);
                var removals = removedOften ? Renamed(database.Database, served, key) : Named(database.Database, key, 32);

                using (var reading = served.Store.Read())
                {
                    Assert.That(reading.Room.HasRoom, Is.True, "the store has room");
                    Assert.That(ProfileNames.Of(reading).Names, Has.Count.EqualTo(removedOften ? 1 : 32), "the names are on the list");
                }

                Measured(
                    database.Database,
                    admitted,
                    "the hold a connection is judged in, "
                    + (removedOften ? "beside a name added again after " + removals + " removals" : "beside 32 names")
                    + (history == 0 ? ", entries without history" : ", entries with " + history + " history items"));
            }
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_pairing_dialog_s_reading_holds_the_thread_for(int history)
        {
            // The reading a pairing's dialog takes on KeePass's thread as it comes up and on each
            // tick of its countdown while it stands, `PAIRING.md` §303: afresh, with the store key,
            // through the real target, beside the store a pairing leaves and 32 names on the list,
            // asked about a name on the list, a name new and a name removed.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                var served = new StoredAdmissions(database.Database);
                StoreSeeds.Authority(served.Store);
                var key = served.KeyInForce();
                Named(database.Database, key, 32);
                StoreSeeds.Name(new KdbxStore(database.Database, GateVersion.Current, null), Profile);
                StoreSeeds.Unname(new KdbxStore(database.Database, GateVersion.Current, null), Profile);

                var hold = new Timed();
                using (var targets = new OpenDatabaseTargets(delegate { return new[] { database.Database }; }, null, hold, null))
                using (var target = targets.Current().Single())
                {
                    var asked = new[] { "named-00", "fresh", Profile };
                    var reading = target.Asked(asked);
                    Assert.That(reading.Served, Is.True, "the store serves");
                    Assert.That(reading.MarkOf(Profile), Is.EqualTo(KeePassGate.Gate.ProfileMark.Removed), "a removed name is among those read");
                    Report(
                        "a pairing dialog's reading beside 32 names"
                        + (history == 0 ? ", entries without history" : ", entries with " + history + " history items"),
                        hold,
                        () => target.Asked(asked),
                        false);
                }
            }
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_pairing_s_write_approving_32_new_names_holds_the_thread_for(int history)
        {
            // A pairing whose approval adds 32 names the list does not hold, each an addition in
            // the admission's own write, `STORE.md` §627, beside the figure of a pairing that adds
            // none: the store's own part with the file hashed back.
            Print(
                "a pairing's write approving 32 new names, the store's own part with the file hashed back",
                Pairings(history, saved => saved.Modified = false, 32));
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_pairing_s_write_holds_the_thread_for(int history)
        {
            // A pairing's write on KeePass's thread once the operator approved it, `STORE.md` §627
            // and `DESIGN.md` §119, each series on a database of its own: the store's own part,
            // which is the reading with every entry, the plan, the entries asked about, the
            // application and the record read back, with a save that writes nothing and the file
            // hashed back; and the whole turn with KeePass's own save.
            Print(
                "a pairing's write, the store's own part with the file hashed back",
                Pairings(history, saved => saved.Modified = false));
            Print("a pairing's write with KeePass's save", Pairings(history, saved => saved.Save(null)));
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_write_of_the_operator_s_holds_the_thread_for(int history)
        {
            // A Recreate as the settings dialog's OK writes it, the store's write timed alone on
            // the thread that makes it: the reading in the writer's turn, the plan, every entry it
            // touches asked about, and the application, `STORE.md` §627. Making the authority the
            // write carries is left out, since the tab makes it at the press and not at the OK.
            // Each Recreate leaves a retirement behind, so the store gains an entry with each write.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                Store(database.Database);

                var store = new TimedStore(new KdbxStore(database.Database, GateVersion.Current, null, entry => null));
                var service = new AuthorityService(store, NullGateLog.Instance);
                for (var run = 0; run <= Runs; run++)
                {
                    Assert.That(service.Recreate().Succeeded, Is.True);
                }

                var later = store.Times.Skip(1).OrderBy(time => time).ToList();
                TestContext.Out.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "[{0}] a Recreate's write: the first write of the series {1:F2} ms, median {2:F2} ms, worst {3:F2} ms",
                    Built,
                    store.Times[0],
                    later[later.Count / 2],
                    later[later.Count - 1]));
            }
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_reading_beside_the_entries_of_three_earlier_stores_holds_the_thread_for(int history)
        {
            // `STORE.md` §632: three stores started again in turn, each holding a thousand
            // revocations before it is set aside, beside 10,000 entries. A reading finds every key,
            // reads the keep records, marks the keys and judges the store under the key that
            // stands; the entries of the stores set aside are each checked under their own key.
            var holds = new List<double>();
            for (var run = 0; run <= SealRuns; run++)
            {
                using (var database = TemporaryDatabase.New())
                {
                    Fill(database.Database, history);
                    var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                    StoreSeeds.Authority(plain);
                    for (var store = 0; store < EarlierStores; store++)
                    {
                        byte[] key;
                        using (var reading = plain.Read())
                        {
                            key = (byte[])reading.InForce.Key.Bytes.Clone();
                        }

                        var revocations = Enumerable.Range(0, EarlierRevocations)
                            .Select(index => StoreRecord.Compose(key, StoreKinds.Revoked, new Dictionary<string, string>
                            {
                                { StoreKinds.ClientMember, (store * EarlierRevocations + index).ToString("x64", System.Globalization.CultureInfo.InvariantCulture) },
                            }))
                            .ToList();
                        Assert.That(plain.Write(new[] { new StoreAct("revocations", key, StoreFormat.KeyName(key), revocations, null) }).Taken, Is.True);
                        Array.Clear(key, 0, key.Length);
                        Assert.That(new AuthorityService(plain, NullGateLog.Instance).StartAgain().Succeeded, Is.True);
                    }

                    var clock = Stopwatch.StartNew();
                    using (var reading = plain.Read())
                    {
                        holds.Add(clock.Elapsed.TotalMilliseconds);
                        Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                        Assert.That(reading.Found, Has.Count.EqualTo(EarlierStores + 1));
                        Assert.That(reading.Standing, Has.Count.EqualTo(1));
                    }
                }
            }

            Print("a reading beside " + EarlierStores + " earlier stores of " + EarlierRevocations + " revocations each, history " + history, holds);
        }

        [TestCase(0)]
        [TestCase(10)]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void What_the_seal_s_dialog_and_its_write_hold_the_thread_for_over_1000_lost_objects(int history)
        {
            // `STORE.md` §625: a store that lost a version at each of a thousand entries, each
            // deleted with its deletion record and with its summary entry, beside 10,000 entries.
            // The dialog's reading is the press of Seal store again on the tab up to the dialog:
            // the reading, the listing of what was lost, its rows with each node's title, and the
            // seal planned and applied in memory to count what it keeps. The page's question is
            // asked at every reading the Certificate Authority page draws a stopped store from. The
            // write is the seal composed over the writer's reading and applied. Each run is a
            // database of its own.
            var dialog = new List<double>();
            var page = new List<double>();
            var sealable = new List<double>();
            var write = new List<double>();
            for (var run = 0; run <= SealRuns; run++)
            {
                using (var database = TemporaryDatabase.New())
                {
                    // No recycle bin, since Create would make the bin and record it, `STORE.md`
                    // §619, and its version, deleted with the others, would be a lost object more.
                    database.Database.RecycleBinEnabled = false;
                    var entries = Fill(database.Database, history);
                    var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                    StoreSeeds.Authority(plain);
                    byte[] key;
                    using (var reading = plain.Read())
                    {
                        key = (byte[])reading.InForce.Key.Bytes.Clone();
                    }

                    var versions = entries.Take(LostObjects)
                        .Select(entry => RenewedShapes.RuleVersionOf(key, "switch:" + Hex.Of(entry.Uuid.UuidBytes), "sw:deny"))
                        .ToList();
                    Assert.That(plain.Write(new[] { new StoreAct("versions", key, StoreFormat.KeyName(key), versions, null) }).Taken, Is.True);
                    var group = database.RootGroup.Groups.Single(found => StoreFormat.IsGroupIdentifier(found.Uuid.UuidBytes));
                    foreach (var entry in group.Entries.Where(found => found.Strings.ReadSafe(StoreComposer.Kind) == StoreKinds.Version || found.Strings.ReadSafe(StoreComposer.Kind) == StoreKinds.Head).ToList())
                    {
                        group.Entries.Remove(entry);
                        database.Database.DeletedObjects.Add(new PwDeletedObject(entry.Uuid, DateTime.UtcNow.AddSeconds(1)));
                    }

                    var writer = new DatabaseWriter(CurrentThread.Instance, saved => { }, null, null, null);
                    var live = new OpenDatabase(database.Database, delegate { }, writer, NullGateLog.Instance);
                    var rows = 0;
                    string kept = null;
                    double shown;
                    using (var panel = new AuthorityPanel(live, null, NullGateLog.Instance))
                    {
                        var clock = Stopwatch.StartNew();
                        shown = 0;
                        panel.AskToSeal = summary =>
                        {
                            shown = clock.Elapsed.TotalMilliseconds;
                            rows = summary.Rows.Count;
                            kept = summary.Kept;
                            return false;
                        };
                        panel.SealAgain();
                    }

                    dialog.Add(shown);
                    Assert.That(rows, Is.EqualTo(LostObjects + 1), "a row for each lost object, and for the summary entry deleted last");
                    Assert.That(kept, Does.StartWith("Kept: 1 authority"));

                    // What the page asks of the stopped store at each reading it draws from:
                    // the reading, and whether the seal's write would be taken and lift the
                    // stop, `SealActs.Unsealable`, which plans the seal, applies it in memory
                    // and reads what it leaves.
                    var readClock = Stopwatch.StartNew();
                    using (var reading = live.Store.Read())
                    {
                        page.Add(readClock.Elapsed.TotalMilliseconds);
                        var sealableClock = Stopwatch.StartNew();
                        var unsealable = SealActs.Unsealable(reading);
                        sealable.Add(sealableClock.Elapsed.TotalMilliseconds);
                        Assert.That(unsealable, Is.Null, "the page offers the seal");
                    }

                    var writeClock = Stopwatch.StartNew();
                    var written = plain.Write(reading =>
                    {
                        string refused;
                        return SealActs.Seal(reading, out refused);
                    });
                    write.Add(writeClock.Elapsed.TotalMilliseconds);
                    Assert.That(written.Taken, Is.True, written.Reason);
                    using (var reading = plain.Read())
                    {
                        Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                    }
                }
            }

            Print("the seal's dialog over " + LostObjects + " lost objects, history " + history, dialog);
            Print("the page's reading of the stopped store, history " + history, page);
            Print("the page's question whether the seal lifts the stop, history " + history, sealable);
            Print("the seal's write over " + LostObjects + " lost objects, history " + history, write);
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_a_write_deleting_2000_replaced_versions_holds_the_thread_for(int history)
        {
            // A write whose version names 2,000 versions of its object, each deleted with a
            // deletion record, `STORE.md` §627 step 3: the store's write timed alone on the thread
            // that makes it, the reading in the writer's turn, the plan, every entry it touches
            // asked about, and the application. Each run is a database of its own, the 2,000
            // versions written by a write before the write timed.
            var times = new List<double>();
            for (var run = 0; run <= Runs; run++)
            {
                using (var database = TemporaryDatabase.New())
                {
                    Fill(database.Database, history);
                    var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                    StoreSeeds.Authority(plain);
                    byte[] key;
                    using (var reading = plain.Read())
                    {
                        key = (byte[])reading.InForce.Key.Bytes.Clone();
                    }

                    var objectName = "switch:" + new string('5', 32);
                    var replaced = Enumerable.Range(0, ReplacedVersions).Select(index => VersionOf(key, objectName, string.Empty)).ToList();
                    Assert.That(plain.Write(new[] { new StoreAct("versions", key, StoreFormat.KeyName(key), replaced, null) }).Taken, Is.True);
                    var naming = VersionOf(
                        key, objectName, string.Join(" ", replaced.Select(record => record.Hex).OrderBy(hex => hex, StringComparer.Ordinal)));

                    var store = new TimedStore(plain);
                    var written = store.Write(new[] { new StoreAct("a version replacing them", key, StoreFormat.KeyName(key), new[] { naming }, null) });
                    Assert.That(written.Taken, Is.True, written.Reason);
                    Assert.That(
                        replaced.Count(record => database.RootGroup.FindEntry(new PwUuid(record.Identifier), true) != null), Is.EqualTo(0),
                        "every version replaced is deleted");
                    times.Add(store.Times[0]);
                }
            }

            Print("a write deleting " + ReplacedVersions + " replaced versions, history " + history, times);
        }

        [TestCase(200, false)]
        [TestCase(2000, false)]
        [TestCase(9000, false)]
        [TestCase(200, true)]
        [TestCase(2000, true)]
        [TestCase(9000, true)]
        public void What_an_OK_above_versions_that_follow_holds_the_thread_for(int following, bool belowTheRoot)
        {
            // An OK at the root group's dialog that widens or narrows a rule for the fixture's
            // profile above as many entries whose rule was taken off and follows it, `STORE.md`
            // §617: the reading in the writer's turn, the composition with every renewal, the
            // plan with every entry it touches asked about, and the application, each timed
            // apart on the thread that makes it, beside 10,000 entries in a hundred groups. Each
            // OK renews every version below, so each leaves a deletion record for each; a hold of
            // the gate is timed after those writes. The tab's opening, which reads the versions
            // below, is timed beside them. Below the root, the same at a group under the root
            // that holds the hundred groups, with a rule at the root as well: there the act walks
            // the group's parent for every mask it records and the tab for what arrives, which an
            // OK at the root, with no parent, never does.
            using (var database = TemporaryDatabase.New())
            {
                var top = database.RootGroup;
                if (belowTheRoot)
                {
                    top = new PwGroup(true, true, "Invented above", PwIcon.Folder);
                    database.RootGroup.AddGroup(top, true);
                }

                var entries = Fill(database.Database, 0, top);
                Counted(database.Database);
                var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                StoreSeeds.Authority(plain);
                var root = Hex.Of(database.RootGroup.Uuid.UuidBytes);
                var node = Hex.Of(top.Uuid.UuidBytes);
                byte[] key;
                using (var reading = plain.Read())
                {
                    key = (byte[])reading.InForce.Key.Bytes.Clone();
                }

                var rows = belowTheRoot ? new[] { root, node } : new[] { root };
                var versions = entries.Take(following)
                    .Select(entry => RenewedShapes.RuleVersionOf(key, StoreComposer.RowObject(Hex.Of(entry.Uuid.UuidBytes), Profile), "off:R"))
                    .Concat(rows.Select(ruled => RenewedShapes.RuleVersionOf(key, StoreComposer.RowObject(ruled, Profile), "row:R")))
                    .ToList();
                Assert.That(plain.Write(new[] { new StoreAct("versions", key, StoreFormat.KeyName(key), versions, null) }).Taken, Is.True);
                var read = "/entries/" + entries[0].Uuid.ToHexString();
                Held(database.Database, "a read of an entry beside those versions, before any OK", read);

                var opening = new List<double>();
                var readings = new List<double>();
                var compositions = new List<double>();
                var plans = new List<double>();
                var applications = new List<double>();
                var totals = new List<double>();
                for (var run = 0; run <= OkRuns; run++)
                {
                    // The tab, as it opens on the group's dialog: the store read, the rules worked
                    // out, what arrives from the group's parent, and the versions below kept.
                    var clock = Stopwatch.StartNew();
                    RuleChanges changes;
                    using (var reading = plain.Read())
                    {
                        var rules = StoredRules.Of(reading);
                        var arriving = AclResolver.Above(belowTheRoot ? KdbxNodes.Of(database.RootGroup, rules) : null);
                        var below = rules.Below(node, new DatabaseNodes(database.Database).Tree(reading, rules, top));
                        changes = new RuleChanges(
                            new[] { new RowChange(RowChangeKind.Set, Profile, Rules.Letters(run % 2 == 0 ? "RU" : "R"), null, rules.At(node), below) },
                            null);
                        Assert.That(arriving.Profiles.Contains(Profile), Is.EqualTo(belowTheRoot), "what arrives from the root's rule");
                    }

                    opening.Add(clock.Elapsed.TotalMilliseconds);

                    clock = Stopwatch.StartNew();
                    using (var reading = plain.ForWrite())
                    {
                        readings.Add(clock.Elapsed.TotalMilliseconds);

                        var part = Stopwatch.StartNew();
                        var act = RuleActs.Of(
                            reading,
                            node,
                            belowTheRoot ? (Func<StoredRules, IAclNode>)(rules => KdbxNodes.Of(database.RootGroup, rules)) : null,
                            rules => new DatabaseNodes(database.Database).Tree(reading, rules, top),
                            changes,
                            out var left);
                        compositions.Add(part.Elapsed.TotalMilliseconds);
                        Assert.That(left, Is.Empty);

                        // Every entry seeded is a node below the root, since no counted identifier
                        // begins with the tag of a kind, `STORE.md` §633, and every version below
                        // that follows is renewed.
                        var renewed = new HashSet<string>(act.Records.Select(record => record.Member(StoreKinds.ObjectMember)), StringComparer.Ordinal);
                        Assert.That(
                            entries.Take(following).Count(entry => renewed.Contains(StoreComposer.RowObject(Hex.Of(entry.Uuid.UuidBytes), Profile))),
                            Is.EqualTo(following));
                        Assert.That(act.Records, Has.Count.EqualTo(following + 1), "a renewal for every version below");

                        try
                        {
                            part = Stopwatch.StartNew();
                            var staged = plain.Stage(reading, new[] { act });
                            plans.Add(part.Elapsed.TotalMilliseconds);
                            Assert.That(staged.Refused ?? staged.Held, Is.Null);

                            part = Stopwatch.StartNew();
                            staged.Apply();
                            applications.Add(part.Elapsed.TotalMilliseconds);
                        }
                        finally
                        {
                            act.Forget();
                        }
                    }

                    totals.Add(clock.Elapsed.TotalMilliseconds);
                }

                var what = (belowTheRoot ? "an OK at a group below the root above " : "an OK above ")
                           + following.ToString(CultureInfo.InvariantCulture) + " versions that follow";
                Print(what + ", the tab's opening", opening);
                Print(what + ", the reading", readings);
                Print(what + ", the composition", compositions);
                Print(what + ", the plan", plans);
                Print(what + ", the application", applications);
                Print(what + ", the whole write", totals);

                Held(database.Database, "a read of an entry after " + OkRuns.ToString(CultureInfo.InvariantCulture) + " more of those writes", read);
                Assert.That(database.Database.DeletedObjects.UCount, Is.GreaterThanOrEqualTo((uint)((OkRuns + 1) * following)), "a deletion record for every version renewed");
            }
        }

        [TestCase(2000, 0)]
        [TestCase(2000, 20000)]
        [TestCase(2000, 100000)]
        [TestCase(2000, 400000)]
        [TestCase(9000, 0)]
        [TestCase(9000, 90000)]
        [TestCase(9000, 360000)]
        public void What_a_hold_and_an_OK_cost_after_this_many_renewals(int standing, int renewals)
        {
            // A store as writes above leave it, composed directly rather than written by as many
            // OKs, `STORE.md` §617 and §643: versions below the root that let the fixture's
            // profile through, each naming in `after` its share of the renewals made before it,
            // each an identifier at its own object's place with a deletion record, which KeePass
            // keeps for good, the deletion records in the order those writes leave them, a version
            // of each object in turn; and a row at the root. Beside 10,000 entries in a hundred
            // groups: a hold of the gate reading an entry; and an OK at the root group's dialog
            // above those versions, the reading in the writer's turn, the composition with every
            // renewal and the plan each timed apart and not applied, and then the same OK applied,
            // timed whole.
            using (var database = TemporaryDatabase.New())
            {
                var entries = Fill(database.Database, 0);
                Counted(database.Database);
                var plain = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                StoreSeeds.Authority(plain);
                var root = Hex.Of(database.RootGroup.Uuid.UuidBytes);
                byte[] key;
                using (var reading = plain.Read())
                {
                    key = (byte[])reading.InForce.Key.Bytes.Clone();
                }

                RenewedShapes.Compose(database.Database, plain, key, entries, standing, renewals, false);
                Assert.That(
                    database.Database.DeletedObjects.UCount, Is.EqualTo((uint)renewals + 1), "a deletion record for every renewal, and for the summary entry replaced");

                var what = "after " + renewals.ToString(CultureInfo.InvariantCulture) + " renewals beside "
                           + standing.ToString(CultureInfo.InvariantCulture) + " versions";
                Held(database.Database, what + ", a read of an entry", "/entries/" + entries[0].Uuid.ToHexString());

                var readings = new List<double>();
                var compositions = new List<double>();
                var plans = new List<double>();
                for (var run = 0; run <= RenewedRuns; run++)
                {
                    RuleChanges changes;
                    using (var reading = plain.Read())
                    {
                        var rules = StoredRules.Of(reading);
                        var below = rules.Below(root, new DatabaseNodes(database.Database).Tree(reading, rules, database.Database.RootGroup));
                        changes = new RuleChanges(
                            new[] { new RowChange(RowChangeKind.Set, Profile, Rules.Letters("RU"), null, rules.At(root), below) }, null);
                    }

                    var whole = Stopwatch.StartNew();
                    using (var reading = plain.ForWrite())
                    {
                        readings.Add(whole.Elapsed.TotalMilliseconds);

                        var part = Stopwatch.StartNew();
                        var act = RuleActs.Of(
                            reading, root, null, rules => new DatabaseNodes(database.Database).Tree(reading, rules, database.Database.RootGroup), changes, out var left);
                        compositions.Add(part.Elapsed.TotalMilliseconds);
                        Assert.That(left, Is.Empty);
                        Assert.That(act.Records, Has.Count.EqualTo(standing + 1), "a renewal for every version below");

                        try
                        {
                            part = Stopwatch.StartNew();
                            var staged = plain.Stage(reading, new[] { act });
                            plans.Add(part.Elapsed.TotalMilliseconds);
                            Assert.That(staged.Refused ?? staged.Held, Is.Null);

                            if (run == RenewedRuns)
                            {
                                part = Stopwatch.StartNew();
                                staged.Apply();
                                var application = part.Elapsed.TotalMilliseconds;
                                TestContext.Out.WriteLine(string.Format(
                                    CultureInfo.InvariantCulture,
                                    "[{0}] {1}, an OK above them applied: the application {2:F2} ms, the whole write {3:F2} ms",
                                    Built,
                                    what,
                                    application,
                                    whole.Elapsed.TotalMilliseconds));
                            }
                        }
                        finally
                        {
                            act.Forget();
                        }
                    }
                }

                Print(what + ", an OK above them, the reading", readings);
                Print(what + ", an OK above them, the composition", compositions);
                Print(what + ", an OK above them, the plan", plans);
                Assert.That(
                    database.Database.DeletedObjects.UCount, Is.GreaterThanOrEqualTo((uint)(renewals + standing)), "the OK applied renewed every version");
            }
        }

        [TestCase(0, 1)]
        [TestCase(100, 1)]
        [TestCase(1000, 1)]
        [TestCase(100, AnswersAgain)]
        [TestCase(1000, AnswersAgain)]
        public void What_a_connection_s_hold_costs_beside_standing_answers(int clients, int answers)
        {
            // The hold a connection is judged in, the product's own target asked for the
            // admission of the certificate on the connection, beside 10,000 entries, a composed
            // store and as many clients that each hold a standing answer to a renewal,
            // `STORE.md` §618 and §643: each answer a version of `renew:` and the client key,
            // refusing forever or until a moment in turn, given once or given again as often, each
            // answer given again naming the versions before it, which left a deletion record each,
            // in the order the writes leave them. The connection's own client is among them, so
            // the hold takes the versions of its answer from the reading; it parses no text.
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, 0);
                var served = new StoredAdmissions(database.Database);
                var authority = StoreSeeds.Authority(served.Store);
                var key = served.KeyInForce();
                var revoked = new PwGroup(true, true, "Revoked", PwIcon.Folder);
                database.RootGroup.AddGroup(revoked, true);
                served.Restated(Revocations(revoked, key));
                string clientKey;
                var admitted = Admit(database.Database, key, authority, null, null, out clientKey);

                var answered = Enumerable.Range(0, clients)
                    .Select(index => index == 0 ? clientKey : "e" + index.ToString("x63", CultureInfo.InvariantCulture))
                    .ToList();
                var named = answered.Select(client => AnsweredBefore(key, client, answers - 1)).ToList();
                for (var round = 0; round < answers - 1; round++)
                {
                    foreach (var identifiers in named)
                    {
                        database.Database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(identifiers[round]), DateTime.UtcNow));
                    }
                }

                if (clients > 0)
                {
                    var versions = answered
                        .Select((client, at) => AnswerOf(key, client, at % 2 == 0 ? RenewalRefusal.Forever() : RenewalRefusal.Until(Moment), named[at]))
                        .ToList();
                    var written = served.Store.Write(new[] { new StoreAct("versions", key, StoreFormat.KeyName(key), versions, null) });
                    Assert.That(written.Taken, Is.True, written.Reason);
                }

                using (var reading = served.Store.Read())
                {
                    Assert.That(reading.Room.HasRoom, Is.True, "the store has room");
                    Assert.That(
                        answered.Count(client => StoredRenewals.Of(reading.InForce, client).Standing.Count == 1), Is.EqualTo(clients),
                        "a version stands for every client answered");
                    Assert.That(answered.Count(client => StoredRenewals.Of(reading.InForce, client).Lost.Count > 0), Is.EqualTo(0), "no answer is lost");
                }

                var hold = new Timed();
                using (var targets = new OpenDatabaseTargets(delegate { return new[] { database.Database }; }, null, hold, null))
                using (var target = targets.Current().Single())
                {
                    var found = target.Admission(admitted);
                    Assert.That(found, Is.Not.Null, "the admission counts");
                    Assert.That(found.Record.ClientKey, Is.EqualTo(clientKey), "the client is the connection's");
                    Assert.That(found.Renewal.Refuses(DateTimeOffset.UtcNow), Is.EqualTo(clients > 0), "the answer read from that hold");
                    Report(
                        "the hold a connection is judged in, beside "
                        + clients.ToString(CultureInfo.InvariantCulture) + " clients each holding a standing answer"
                        + (answers == 1 ? " given once" : " given " + answers.ToString(CultureInfo.InvariantCulture) + " times"),
                        hold,
                        () => target.Admission(admitted),
                        false);
                }
            }
        }

        [TestCase(0)]
        [TestCase(10)]
        public void What_an_answer_s_write_holds_the_thread_for(int history)
        {
            // A refusal forever written once the operator chose it on the renewal dialog, in a
            // turn of the writer on KeePass's thread, `STORE.md` §618 and §627 and `PAIRING.md`
            // §312, each series on a database of its own beside 10,000 entries, each answer about
            // a client of its own: the store's own part, which is the reading with every entry,
            // the act, the plan, the entries asked about and the application, with a save that
            // writes nothing and the file hashed back; and the whole turn with KeePass's own save,
            // which the answer's write makes.
            Print(
                "an answer's write, the store's own part with the file hashed back, history " + history,
                Answers(history, saved => saved.Modified = false));
            Print("an answer's write with KeePass's save, history " + history, Answers(history, saved => saved.Save(null)));
        }

        [Test]
        public void What_an_answer_adds_to_the_store()
        {
            // The bytes a version of each of the three texts takes, as the product writes it,
            // `STORE.md` §618 and §643: each naming a single identifier in `after`, the version
            // before it, read off the entry KeePass holds and the item of the summary entry that
            // restates it.
            using (var database = TemporaryDatabase.New())
            {
                var store = new KdbxStore(database.Database, GateVersion.Current, null);
                StoreSeeds.Authority(store);
                var texts = new (string What, string Client, Action<string> Write)[]
                {
                    ("refuse:forever", new string('1', 64), client => StoreSeeds.Refuse(store, client, RenewalRefusal.Forever())),
                    ("refuse:until:", new string('2', 64), client => StoreSeeds.Refuse(store, client, RenewalRefusal.Until(Moment))),
                    ("ask", new string('3', 64), client => StoreSeeds.Lift(store, client)),
                };

                foreach (var text in texts)
                {
                    StoreSeeds.Refuse(store, text.Client, RenewalRefusal.Until(Moment.AddYears(-10)));
                    text.Write(text.Client);

                    using (var reading = store.Read())
                    {
                        var standing = StoredRenewals.Of(reading.InForce, text.Client).Standing;
                        Assert.That(standing, Has.Count.EqualTo(1), "a single version stands");
                        var version = reading.InForce.VersionsOf(RenewalText.ObjectOf(text.Client)).Single();
                        Assert.That(StoreFormat.Identifiers(version.After), Has.Count.EqualTo(1), "naming a single identifier");
                        Assert.That(version.Members[StoreKinds.Doc], Does.StartWith(text.What));

                        var entry = database.RootGroup.FindEntry(new PwUuid(StoreComposer.BytesOf(version.Id)), true);
                        Assert.That(entry, Is.Not.Null, "the version's entry");
                        var stored = entry.Strings.Where(pair => StoreFormat.IsField(pair.Key)).Sum(pair => Bytes(pair.Key, pair.Value));
                        var whole = entry.Strings.Sum(pair => Bytes(pair.Key, pair.Value));
                        var items = database.RootGroup.GetEntries(true)
                            .SelectMany(holder => holder.Strings)
                            .Where(pair => pair.Key.StartsWith(StoreFormat.ItemPrefix, StringComparison.Ordinal)
                                           && pair.Value.ReadString().Contains("\"" + version.Id + "\""))
                            .ToList();
                        Assert.That(items, Has.Count.EqualTo(1), "a single item restates it");

                        TestContext.Out.WriteLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "[{0}] a version of {1} naming a single identifier: {2} bytes of the store's strings, names and values, {3} with the entry's other strings; its item {4} bytes",
                            Built,
                            text.What,
                            stored,
                            whole,
                            Encoding.UTF8.GetByteCount(items[0].Value.ReadString())));
                    }
                }
            }
        }

        /// <summary>The bytes of a string's name and value.</summary>
        private static int Bytes(string name, ProtectedString value)
        {
            return Encoding.UTF8.GetByteCount(name) + Encoding.UTF8.GetByteCount(value.ReadString());
        }

        /// <summary>
        /// The identifiers of as many versions of the answer about this client that answers given
        /// again replaced, each at the object's own place.
        /// </summary>
        private static List<byte[]> AnsweredBefore(byte[] key, string client, int count)
        {
            var place = StoreComposer.IdentifierOf(key, StoreKinds.Version, RenewalText.ObjectOf(client), 0, new string('0', 64));
            var replaced = new List<byte[]>(count);
            for (var index = 0; index < count; index++)
            {
                var identifier = (byte[])place.Clone();
                identifier[12] = (byte)(index >> 24);
                identifier[13] = (byte)(index >> 16);
                identifier[14] = (byte)(index >> 8);
                identifier[15] = (byte)index;
                replaced.Add(identifier);
            }

            return replaced;
        }

        /// <summary>A version of the answer about this client holding this refusal, naming these identifiers as replaced.</summary>
        private static StoreRecord AnswerOf(byte[] key, string client, RenewalRefusal refusal, IEnumerable<byte[]> replaced)
        {
            return StoreRecord.Compose(key, StoreKinds.Version, new Dictionary<string, string>
            {
                { StoreKinds.After, string.Join(" ", replaced.Select(Hex.Of).OrderBy(hex => hex, StringComparer.Ordinal)) },
                { StoreKinds.Doc, RenewalText.Of(refusal) },
                { StoreKinds.ObjectMember, RenewalText.ObjectOf(client) },
            });
        }

        /// <summary>
        /// Refusals forever written in turn through the real writer on a database of their own
        /// beside the entries given, each about a client of its own, each timed from its call to
        /// its answer.
        /// </summary>
        private static List<double> Answers(int history, Action<PwDatabase> save)
        {
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                StoreSeeds.Authority(new KdbxStore(database.Database, GateVersion.Current, null));
                database.Save();

                var writer = new DatabaseWriter(CurrentThread.Instance, save, null, null, null);
                var times = new List<double>();
                for (var run = 0; run <= Runs; run++)
                {
                    var client = "c" + run.ToString("x63", CultureInfo.InvariantCulture);
                    var clock = Stopwatch.StartNew();
                    var written = writer.AnswerRenewal(database.Database, client, RenewalRefusal.Forever(), Array.Empty<string>());
                    times.Add(clock.Elapsed.TotalMilliseconds);
                    Assert.That(written.Ok, Is.True, written.Reason);
                }

                return times;
            }
        }

        /// <summary>
        /// Every group under the root and every entry given an identifier counted out rather than
        /// drawn: a mark of its own in the first four bytes and its place in the last four, so a
        /// run repeats what the tree holds, and no identifier begins with the tag of a kind but
        /// where a tag meets the mark, which the run asserts against.
        /// </summary>
        private static void Counted(PwDatabase database)
        {
            var groups = database.RootGroup.GetGroups(true).ToList();
            var entries = database.RootGroup.GetEntries(true).ToList();
            for (var index = 0; index < groups.Count; index++)
            {
                groups[index].Uuid = new PwUuid(Counter(0x67, index));
            }

            for (var index = 0; index < entries.Count; index++)
            {
                entries[index].Uuid = new PwUuid(Counter(0x65, index));
            }
        }

        /// <summary>Sixteen bytes: `k`, `p`, `g` and a byte for the kind of node, eight zeros, and the place.</summary>
        private static byte[] Counter(byte kind, int index)
        {
            var bytes = new byte[16];
            bytes[0] = 0x6b;
            bytes[1] = 0x70;
            bytes[2] = 0x67;
            bytes[3] = kind;
            bytes[12] = (byte)(index >> 24);
            bytes[13] = (byte)(index >> 16);
            bytes[14] = (byte)(index >> 8);
            bytes[15] = (byte)index;
            return bytes;
        }

        /// <summary>A request of the gate's timed in its holds, through a vault of its own, the first hold printed apart.</summary>
        private static void Held(PwDatabase database, string what, string path)
        {
            var hold = new Timed();
            var vault = new KdbxVault(
                database,
                new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, null),
                TestTags.Fixed,
                hold,
                null,
                new StoreReadings(database, hold, null));
            var router = GateOperations.Router("9.9.9", null, new AccessCheck(NullGateAudit.Instance));
            Report(what, hold, () => Send(router, vault, path), true);
        }

        /// <summary>A version of this object under this key, naming these identifiers as replaced.</summary>
        private static StoreRecord VersionOf(byte[] key, string objectName, string after)
        {
            return StoreRecord.Compose(key, "version", new Dictionary<string, string>
            {
                { "after", after },
                { "doc", "sw:deny" },
                { "object", objectName },
            });
        }

        /// <summary>A store whose writes are timed, each from its call to its answer.</summary>
        private sealed class TimedStore : IGateStore
        {
            private readonly IGateStore _store;

            public TimedStore(IGateStore store)
            {
                _store = store;
            }

            public int Line
            {
                get { return _store.Line; }
            }

            public List<double> Times { get; } = new List<double>();

            public string Unwritable
            {
                get { return _store.Unwritable; }
            }

            public StoreReading Read()
            {
                return _store.Read();
            }

            public StoreWritten Write(IReadOnlyList<StoreAct> acts)
            {
                var clock = Stopwatch.StartNew();
                var written = _store.Write(acts);
                Times.Add(clock.Elapsed.TotalMilliseconds);
                return written;
            }
        }

        /// <summary>KeePass's own thread: no stamp, every question its own reading, each counted.</summary>
        private sealed class OnKeePassThread : IReadHold
        {
            public int Readings { get; set; }

            public long Stamp
            {
                get
                {
                    Readings++;
                    return 0;
                }
            }

            public T Hold<T>(Func<T> read)
            {
                return read();
            }
        }

        /// <summary>
        /// A request timed over a first and the 21 after it, printed with the configuration the
        /// fixture was built in; the first printed as such only where it is a hold with nothing
        /// kept.
        /// </summary>
        private static void Report(string what, Timed hold, Action request, bool nothingKept)
        {
            hold.Times.Clear();
            request();
            var first = hold.Times.Sum();

            var times = new List<double>();
            for (var run = 0; run < Runs; run++)
            {
                hold.Times.Clear();
                request();
                times.Add(hold.Times.Sum());
            }

            times.Sort();
            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] {1}: {2}median {3:F2} ms, worst {4:F2} ms, {5} holds a request",
                Built,
                what,
                nothingKept ? string.Format(CultureInfo.InvariantCulture, "first {0:F2} ms, ", first) : string.Empty,
                times[times.Count / 2],
                times[times.Count - 1],
                hold.Count));
        }

        private static void Send(SpecRouter router, KdbxVault vault, string path, IReadOnlyList<string> profiles = null)
        {
            using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
            {
                var context = new GateContext(
                    new HttpRequestHead("GET", path, new Dictionary<string, string>(), new Dictionary<string, string>(), 0),
                    null,
                    ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), profiles ?? new[] { Profile }));
                new ServedDatabase(vault).PutOn(context);
                router.Handle(context);
                Assert.That(context.Status, Is.EqualTo(200), context.Document());
                context.Document();
            }
        }

        /// <summary>
        /// The fixture's entries in a hundred groups, each with this many history items, each made
        /// as KeePass's own edit makes one, by `PwEntry.CreateBackup`: a copy of the entry with no
        /// history of its own.
        /// </summary>
        private static List<PwEntry> Fill(PwDatabase database, int history, PwGroup parent = null)
        {
            var groups = Enumerable.Range(0, Groups).Select(index =>
            {
                var group = new PwGroup(true, true, "Invented " + index, PwIcon.Folder);
                (parent ?? database.RootGroup).AddGroup(group, true);
                return group;
            }).ToList();

            var made = new List<PwEntry>(Entries);
            for (var index = 0; index < Entries; index++)
            {
                var entry = new PwEntry(true, true);
                entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service " + index));
                entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, "an invented user"));
                entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "an invented password"));
                for (var edit = 0; edit < history; edit++)
                {
                    entry.CreateBackup(database);
                }

                groups[index % Groups].AddEntry(entry, true);
                made.Add(entry);
            }

            // Every entry and every history item an entry of its own, and no history item with a
            // history: as many as a database of this many entries and items holds.
            Assert.That(
                made.Sum(entry => 1L + entry.History.UCount + entry.History.Sum(item => (long)item.History.UCount)),
                Is.EqualTo((long)Entries * (history + 1)),
                "the entries with their history items");
            return made;
        }

        /// <summary>
        /// An authority, a revocation for each of many clients, a rule granting the fixture's
        /// profile every letter at the root, and the summary entry restating them all, which is
        /// about as many entries as the growth run left after a thousand writes, `STORE.md` §643,
        /// with a smaller summary entry and none of its deletion records.
        /// </summary>
        private static void Store(PwDatabase database)
        {
            var key = StoreComposer.Key("cost");
            var group = new PwGroup(true, true, StoreFormat.GroupName, PwIcon.TerminalEncrypted);
            database.RootGroup.AddGroup(group, true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "authority", "authority:" + Authority,
                StoreComposer.Content(("id", Authority), ("storeKey", StoreComposer.HexOf(key))))), true);

            var rule = StoreComposer.RowObject(Hex.Of(database.RootGroup.Uuid.UuidBytes), Profile);
            var granting = StoreComposer.RuleVersion(key, rule, "row:CRUSDLAP");
            group.AddEntry(StoreEntries.Of(granting), true);

            var items = new List<string>
            {
                StoreComposer.Item(("format", StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")),
                StoreComposer.RuleVersionItem(granting, rule, "row:CRUSDLAP"),
            };
            items.AddRange(Revocations(group, key));
            var after = Enumerable.Range(0, Decisions).Select(index => index.ToString("x32", CultureInfo.InvariantCulture));

            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Join(" ", after)), ("height", "1")),
                1,
                items)), true);
        }

        /// <summary>
        /// A revocation for each of many clients, a record of each in this group under this store
        /// key, answering the items that restate them.
        /// </summary>
        private static List<string> Revocations(PwGroup group, byte[] key)
        {
            var items = new List<string>();
            for (var index = 0; index < Decisions; index++)
            {
                var client = index.ToString("x64", CultureInfo.InvariantCulture);
                var record = StoreComposer.Record(key, "revoked", "client:" + client, StoreComposer.Content(("client", client)));
                group.AddEntry(StoreEntries.Of(record), true);
                items.Add(StoreComposer.Item(("client", client), ("kind", "revoked")));
            }

            return items;
        }

        /// <summary>
        /// An authority made by the product's own Create, an admission, and the summary entry
        /// restated with this many certificates taken away beside what it held, answering the
        /// admission's certificate. Unchained, the admission is a pairing's and each certificate
        /// taken away stands alone. Chained, each certificate taken away was renewed from the
        /// certificate before it and names the next, and the admission is the renewal from the
        /// last of them, under the client key of the first.
        /// </summary>
        private static string Statements(PwDatabase database, int count, bool chained)
        {
            var served = new StoredAdmissions(database);
            var authority = StoreSeeds.Authority(served.Store);
            var key = served.KeyInForce();

            var taken = Enumerable.Range(0, count).Select(index => index.ToString("x64", CultureInfo.InvariantCulture)).ToList();
            var admitted = chained
                ? Admit(database, key, authority, taken[0], taken[count - 1], out _)
                : Admit(database, key, authority, null, null, out _);
            var items = new List<string>();
            for (var index = 0; index < count; index++)
            {
                var id = StoreComposer.HexOf(
                    StoreComposer.IdentifierOf(key, "withdrawn", "certificate:" + taken[index], 0, new string('5', 64)));
                var renewed = !chained ? string.Empty : index + 1 < count ? taken[index + 1] : admitted;
                items.Add(chained && index > 0
                    ? StoreComposer.Item(
                        ("certificate", taken[index]), ("from", taken[index - 1]), ("id", id), ("kind", "withdrawn"), ("renewed", renewed))
                    : StoreComposer.Item(("certificate", taken[index]), ("id", id), ("kind", "withdrawn"), ("renewed", renewed)));
            }

            served.Restated(items);
            return admitted;
        }

        /// <summary>
        /// An admission composed under the store key and naming this issuer, as a pairing writes
        /// it, or as a renewal writes it where a client key and a certificate of origin are given;
        /// answers its certificate's admission key, and its client key in `clientKey`, which at a
        /// pairing is made from that certificate and is never its admission key. It counts
        /// wherever it sits, so it sits in the root group.
        /// </summary>
        private static string Admit(
            PwDatabase database, byte[] key, string issuer, string client, string from, out string clientKey)
        {
            using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
            {
                var admission = AdmissionRecord.For(
                    certificate, DateTimeOffset.UtcNow, new[] { Profile }, issuer, client ?? CertificateDigest.ClientKeyOf(certificate), from);
                database.RootGroup.AddEntry(KeePassGate.Bridge.StoreEntries.Of(StoreRecord.Compose(key, StoreKinds.Client, admission.Members())), true);
                clientKey = admission.ClientKey;
                return admission.AdmissionKey;
            }
        }

        /// <summary>
        /// This many names on the list, each an addition naming no removal, in the root group;
        /// answers the removals the names were added after, none.
        /// </summary>
        private static int Named(PwDatabase database, byte[] key, int count)
        {
            for (var index = 0; index < count; index++)
            {
                var name = "named-" + index.ToString("D2", CultureInfo.InvariantCulture);
                database.RootGroup.AddEntry(KeePassGate.Bridge.StoreEntries.Of(ProfileActs.Addition(key, name, Array.Empty<string>())), true);
            }

            return 0;
        }

        /// <summary>
        /// The fixture's profile removed as often as the room allows, each removal an item of the
        /// summary entry, and added again by an addition naming all those removals; answers how
        /// many removals there are.
        /// </summary>
        /// <remarks>
        /// As many as leave the summary entry an item name beside the revocations it restates, and
        /// as fit the addition's content, which lists each removal's identifier.
        /// </remarks>
        private static int Renamed(PwDatabase database, StoredAdmissions served, byte[] key)
        {
            var listed = StoreComposer.HexOf(StoreComposer.IdentifierOf(key, "removed", "profile:" + Profile, 0, new string('0', 64))).Length + 1;
            var count = Math.Min(StoreFormat.MaxItems - Decisions - 3, (StoreFormat.MaxWritten - 256) / listed);
            var identifiers = new List<string>();
            var items = new List<string>();
            for (var index = 0; index < count; index++)
            {
                var identifier = StoreComposer.HexOf(StoreComposer.IdentifierOf(
                    key, "removed", "profile:" + Profile, 0, index.ToString("x64", CultureInfo.InvariantCulture)));
                identifiers.Add(identifier);
                items.Add(StoreComposer.Item(("id", identifier), ("kind", "removed"), ("name", Profile)));
            }

            served.Restated(items);
            database.RootGroup.AddEntry(KeePassGate.Bridge.StoreEntries.Of(ProfileActs.Addition(key, Profile, identifiers)), true);
            return count;
        }

        /// <summary>
        /// The hold a connection is judged in, timed: the gate's own target for the database asked
        /// for the admission of this certificate, which it reads in a hold of its own.
        /// </summary>
        private static void Measured(PwDatabase database, string admitted, string what)
        {
            var hold = new Timed();
            using (var targets = new OpenDatabaseTargets(delegate { return new[] { database }; }, null, hold, null))
            using (var target = targets.Current().Single())
            {
                Assert.That(target.Admission(admitted), Is.Not.Null, "the admission counts");
                Report(what, hold, () => target.Admission(admitted), false);
            }
        }

        /// <summary>
        /// Pairings written in turn on a database of their own beside the entries given, each
        /// timed from its call to its answer.
        /// </summary>
        private static List<double> Pairings(int history, Action<PwDatabase> save, int newNames = 0)
        {
            using (var database = TemporaryDatabase.New())
            {
                Fill(database.Database, history);
                var served = StoreSeeds.Authority(new KdbxStore(database.Database, GateVersion.Current, null));
                StoreSeeds.Name(new KdbxStore(database.Database, GateVersion.Current, null), Profile);
                database.Save();

                var writer = new DatabaseWriter(CurrentThread.Instance, save, null, null, null);
                var times = new List<double>();
                for (var run = 0; run <= Runs; run++)
                {
                    using (var certificate = Minted.Named("CN=agent-fictitious").SelfSigned().Read())
                    {
                        // Each pairing approves names no pairing before it named, where it is asked
                        // to add names at all.
                        var profiles = newNames == 0
                            ? new[] { Profile }
                            : Enumerable.Range(0, newNames)
                                .Select(index => string.Format(CultureInfo.InvariantCulture, "new-{0:D2}-{1:D2}", run, index))
                                .ToArray();
                        var admission = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, profiles, served);
                        var clock = Stopwatch.StartNew();
                        var written = writer.WriteAdmission(database.Database, admission);
                        times.Add(clock.Elapsed.TotalMilliseconds);
                        Assert.That(written.Ok, Is.True, written.Reason);
                    }
                }

                return times;
            }
        }

        /// <summary>
        /// The first write of a series, and the median and worst of the rest, printed with the
        /// configuration the fixture was built in.
        /// </summary>
        private static void Print(string what, List<double> times)
        {
            var later = times.Skip(1).OrderBy(time => time).ToList();
            TestContext.Out.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "[{0}] {1}: the first write of the series {2:F2} ms, median {3:F2} ms, worst {4:F2} ms",
                Built,
                what,
                times[0],
                later[later.Count / 2],
                later[later.Count - 1]));
        }

        /// <summary>
        /// An authority, and a summary entry that names nearly as many summary entries as a
        /// string the plugin writes holds, each of them deleted with a deletion record, and that
        /// restates nearly as many revocations as a summary entry has item names, a tenth of them
        /// with a deletion record of its own besides, `StoreFormat.MaxWritten` and
        /// `StoreFormat.MaxItems`; or this many revocations and summary entries named.
        /// </summary>
        private static void AtTheCeilings(PwDatabase database, int revoked = 9000, int named = 7900)
        {
            var key = StoreComposer.Key("ceilings");
            var group = new PwGroup(true, true, StoreFormat.GroupName, PwIcon.TerminalEncrypted);
            database.RootGroup.AddGroup(group, true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "authority", "authority:" + new string('a', 64),
                StoreComposer.Content(("id", new string('a', 64)), ("storeKey", StoreComposer.HexOf(key))))), true);

            var after = new List<string>();
            for (var height = 1; height <= named; height++)
            {
                var replaced = StoreComposer.IdentifierOf(key, "head", "store", height, height.ToString("x64", CultureInfo.InvariantCulture));
                database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(replaced), DateTime.UtcNow));
                after.Add(StoreComposer.HexOf(replaced));
            }

            var items = new List<string> { StoreComposer.Item(("format", StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) };
            for (var index = 0; index < revoked; index++)
            {
                var client = index.ToString("x64", CultureInfo.InvariantCulture);
                items.Add(StoreComposer.Item(("client", client), ("kind", "revoked")));
                if (index % 10 == 0)
                {
                    var revocation = StoreComposer.IdentifierOf(key, "revoked", "client:" + client, 0, new string('5', 64));
                    database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(revocation), DateTime.UtcNow));
                }
            }

            after.Sort(StringComparer.Ordinal);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Join(" ", after)), ("height", (named + 1).ToString(CultureInfo.InvariantCulture))),
                named + 1,
                items)), true);
        }

        /// <summary>
        /// An authority, a ledger carrying this many statements of certificates taken away, each
        /// under an identifier of its own with an invented certificate and an empty `renewed`, and
        /// a summary entry holding an item for this many further statements that no ledger
        /// carries, `STORE.md` §611.
        /// </summary>
        private static void WithACarryingLedger(PwDatabase database, int carried, int items)
        {
            var key = StoreComposer.Key("ceilings");
            var group = new PwGroup(true, true, StoreFormat.GroupName, PwIcon.TerminalEncrypted);
            database.RootGroup.AddGroup(group, true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "authority", "authority:" + new string('a', 64),
                StoreComposer.Content(("id", new string('a', 64)), ("storeKey", StoreComposer.HexOf(key))))), true);

            var statements = Enumerable.Range(0, carried)
                .Select(index => new StoreCarried(index.ToString("x32", CultureInfo.InvariantCulture), index.ToString("x64", CultureInfo.InvariantCulture), string.Empty, null))
                .ToList();
            group.AddEntry(KeePassGate.Bridge.StoreEntries.Of(StoreRecord.Compose(key, StoreKinds.Replaced, new Dictionary<string, string>(StringComparer.Ordinal), names: Enumerable.Empty<string>(), statements: statements)), true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Empty), ("height", "2")),
                2,
                new[] { StoreComposer.Item(("format", StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) }
                    .Concat(Enumerable.Range(carried, items).Select(index => StoreComposer.Item(
                        ("certificate", index.ToString("x64", CultureInfo.InvariantCulture)),
                        ("id", index.ToString("x32", CultureInfo.InvariantCulture)),
                        ("kind", "withdrawn"),
                        ("renewed", string.Empty)))))), true);
        }

        /// <summary>
        /// An authority, a ledger of replaced entries naming this many summary entries, each of
        /// them deleted with a deletion record, and a summary entry naming nothing, as a
        /// compaction leaves a store, `STORE.md` §611.
        /// </summary>
        private static void WithALedger(PwDatabase database, int count)
        {
            var key = StoreComposer.Key("ceilings");
            var group = new PwGroup(true, true, StoreFormat.GroupName, PwIcon.TerminalEncrypted);
            database.RootGroup.AddGroup(group, true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "authority", "authority:" + new string('a', 64),
                StoreComposer.Content(("id", new string('a', 64)), ("storeKey", StoreComposer.HexOf(key))))), true);

            var names = new List<string>();
            for (var index = 0; index < count; index++)
            {
                var replaced = StoreComposer.IdentifierOf(key, "head", "store", 1 + (index % (StoreFormat.MaxNumber - 1)), index.ToString("x12", CultureInfo.InvariantCulture));
                database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(replaced), DateTime.UtcNow));
                names.Add(StoreComposer.HexOf(replaced));
            }

            group.AddEntry(StoreEntries.Of(StoreComposer.Record(key, "replaced", "store", StoreComposer.Content(), 0, StoreRecord.Lists(names))), true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Empty), ("height", StoreFormat.MaxNumber.ToString(CultureInfo.InvariantCulture))),
                StoreFormat.MaxNumber,
                new[] { StoreComposer.Item(("format", StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) })), true);
        }

        /// <summary>
        /// An authority, and a summary entry naming as many summary entries as leave the store
        /// room for its next write, each of them deleted with a deletion record, `StoreRoom`;
        /// answers how many identifiers the next summary entry names, which a compaction names.
        /// </summary>
        private static int Fullest(PwDatabase database, IGateStore store)
        {
            var key = StoreComposer.Key("ceilings");
            var group = new PwGroup(true, true, StoreFormat.GroupName, PwIcon.TerminalEncrypted);
            database.RootGroup.AddGroup(group, true);
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "authority", "authority:" + new string('a', 64),
                StoreComposer.Content(("id", new string('a', 64)), ("storeKey", StoreComposer.HexOf(key))))), true);

            // The most the content of the next summary entry holds within the plugin's ceiling
            // for a string, its height and nonce beside the names.
            var named = 7940;
            var after = new List<string>();
            for (var height = 1; height < named; height++)
            {
                var replaced = StoreComposer.IdentifierOf(key, "head", "store", height, height.ToString("x64", CultureInfo.InvariantCulture));
                database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(replaced), DateTime.UtcNow));
                after.Add(StoreComposer.HexOf(replaced));
            }

            after.Sort(StringComparer.Ordinal);
            var head = StoreEntries.Of(StoreComposer.Record(
                key, "head", "store",
                StoreComposer.Content(("after", string.Join(" ", after)), ("height", named.ToString(CultureInfo.InvariantCulture))),
                named,
                new[] { StoreComposer.Item(("format", StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) }));
            group.AddEntry(head, true);
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.Named, Is.EqualTo(named));
            }

            return named;
        }

        /// <summary>A hold with a stamp of its own, timing each outermost hold.</summary>
        private sealed class Timed : IReadHold
        {
            private long _given;

            public List<double> Times { get; } = new List<double>();

            public int Count
            {
                get { return Times.Count; }
            }

            public long Stamp { get; private set; }

            public T Hold<T>(Func<T> read)
            {
                if (Stamp != 0)
                {
                    return read();
                }

                Stamp = ++_given;
                var clock = Stopwatch.StartNew();
                try
                {
                    return read();
                }
                finally
                {
                    Times.Add(clock.Elapsed.TotalMilliseconds);
                    Stamp = 0;
                }
            }
        }
    }
}
