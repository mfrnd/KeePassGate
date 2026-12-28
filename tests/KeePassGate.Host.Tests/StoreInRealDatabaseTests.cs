using System;
using System.Linq;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The plugin's store read out of real databases, `STORE.md` §620 and §621: the walk, the
    /// history as KeePass makes it, a save and a reload, and the hold.
    /// </summary>
    [TestFixture]
    public sealed partial class StoreInRealDatabaseTests
    {
        private static readonly byte[] One = StoreComposer.Key("one");
        private static readonly byte[] Two = StoreComposer.Key("two");

        private TemporaryDatabase _database;
        private PwGroup _group;
        private PwGroup _bin;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _group = Group(_database.RootGroup, KeePassGate.Store.StoreFormat.GroupName);
            _bin = Group(_database.RootGroup, "Recycle Bin");
            _database.Database.RecycleBinUuid = _bin.Uuid;
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_record_counts_in_the_plugin_s_group_in_another_group_in_the_bin_and_in_a_group_inside_it()
        {
            var inside = Group(_bin, "Deleted group");
            var revoked = Add(inside, Revoked(One, 'c'));
            Add(Group(_database.RootGroup, "Elsewhere"), Revoked(One, 'd'));
            Add(inside, Authority(One, 'a'));

            var reading = Readings(CurrentThread.Instance).Now();

            Assert.That(reading.Found(One, Two), Is.EqualTo(1), "the key is found in a group inside the bin");
            Assert.That(reading.Holds(revoked.Uuid.UuidBytes), Is.True);
        }

        [Test]
        public void A_key_whose_only_passing_version_is_the_oldest_history_item_is_found()
        {
            var authority = Add(_group, Authority(One, 'a'));
            Edit(authority, "{\"id\":\"edited once\"}");
            Edit(authority, "{\"id\":\"edited twice\"}");

            Assume.That(authority.History.UCount, Is.EqualTo(2u));
            Assert.That(Readings(CurrentThread.Instance).Now().Found(One, Two), Is.EqualTo(1));
        }

        [Test]
        public void A_string_replaced_with_the_entry_s_times_left_is_read_as_changed_at_the_next_reading()
        {
            var authority = Add(_group, Authority(One, 'a'));
            var readings = Readings(CurrentThread.Instance);
            Assume.That(readings.Now().Found(One, Two), Is.EqualTo(1));

            // As pykeepass changes a string: no history item, and the times as they were.
            var modified = authority.LastModificationTime;
            authority.Strings.Set(StoreComposer.Data, new ProtectedString(true, "{\"id\":\"changed\"}"));
            authority.LastModificationTime = modified;

            Assert.That(readings.Now().Found(One, Two), Is.EqualTo(0), "the kept form of the earlier object was not used");
        }

        [Test]
        public void A_second_question_inside_a_hold_walks_nothing_and_two_holds_walk_twice()
        {
            Add(_group, Authority(One, 'a'));
            var hold = new Stamped();
            var readings = Readings(hold);

            var inOne = hold.Hold(() => new[] { readings.Now(), readings.Now() });
            var inAnother = hold.Hold(readings.Now);

            Assert.That(inOne[1], Is.SameAs(inOne[0]), "the second question of a hold is answered from its reading");
            Assert.That(inAnother, Is.Not.SameAs(inOne[0]), "a reading is used by no other hold");
        }

        [Test]
        public void A_reading_on_KeePass_s_own_thread_is_never_kept()
        {
            Add(_group, Authority(One, 'a'));
            var readings = Readings(CurrentThread.Instance);

            Assert.That(readings.Now(), Is.Not.SameAs(readings.Now()));
        }

        [Test]
        public void A_target_let_go_answers_a_database_that_shut()
        {
            Add(_group, Authority(One, 'a'));
            using (var readings = Readings(CurrentThread.Instance))
            {
                readings.Now();

                readings.Dispose();

                Assert.Throws<DatabaseShut>(() => readings.Now());
            }
        }

        [Test]
        public void A_save_and_a_reload_read_the_same_and_use_nothing_kept_from_before()
        {
            Add(_group, Authority(One, 'a'));
            Add(_group, Authority(Two, 'b'));
            var readings = Readings(CurrentThread.Instance);
            Assume.That(readings.Now().Found(One, Two), Is.EqualTo(2));

            _database.LockAndUnlock();

            // The protected content of an authority, as a file loaded hands it over, is read.
            Assert.That(Readings(CurrentThread.Instance).Now().Found(One, Two), Is.EqualTo(2));
            Assert.That(readings.Now().Found(One, Two), Is.EqualTo(2), "read from the objects the reload made");
        }

        [Test]
        public void A_stop_that_lasts_is_logged_once_and_its_end_once()
        {
            var authority = Add(_group, Authority(One, 'a'));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);

            for (var request = 0; request < 10; request++)
            {
                Assert.That(readings.WordFor(Hex('a')), Is.EqualTo("stopped"), "an authority and no summary entry");
            }

            Add(_group, StoreComposer.Record(
                One, "head", "store", StoreComposer.Content(("after", string.Empty), ("height", "1")), 1,
                new[] { StoreComposer.Item(("format", KeePassGate.Store.StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) }));
            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(readings.WordFor(Hex('a')), Is.Null);

            Assert.That(log.Warnings, Has.Count.EqualTo(1));
            Assert.That(log.Warnings[0], Does.Contain("stopped").And.Not.Contain(authority.Strings.ReadSafe(StoreComposer.Data)));
            Assert.That(log.Infos, Has.Count.EqualTo(1));
        }

        [Test]
        public void A_stop_that_ends_with_several_authorities_standing_logs_nothing_as_served()
        {
            // Sealed again with a second authority standing beside the first: nothing is served
            // until the operator keeps an authority, so no line tells of serving.
            Add(_group, Authority(One, 'a'));
            Add(_group, Authority(One, 'b'));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);
            Assume.That(readings.WordFor(Hex('a')), Is.EqualTo("stopped"), "authorities and no summary entry");

            Add(_group, HeadNaming(0));

            Assert.That(readings.WordFor(Hex('a')), Is.EqualTo("undecided"));
            Assert.That(log.Infos, Is.Empty);
        }

        [TestCase(3971, TestName = "A_store_past_half_its_room_with_several_authorities_standing_logs_nothing_as_served")]
        [TestCase(7941, TestName = "A_store_with_no_room_and_several_authorities_standing_answers_undecided")]
        public void A_store_short_of_room_with_several_authorities_standing_answers_undecided(int named)
        {
            Add(_group, Authority(One, 'a'));
            Add(_group, Authority(One, 'b'));
            Add(_group, HeadNaming(named));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);

            Assert.That(readings.WordFor(Hex('a')), Is.EqualTo("undecided"));
            Assert.That(log.Warnings, Has.None.Contains("serving"));
            Assert.That(log.Infos, Is.Empty);
        }

        [Test]
        public void A_store_past_its_share_is_named_in_the_log_once_while_it_stays_there()
        {
            Add(_group, Authority(One, 'a'));
            var head = Add(_group, HeadNaming(3969));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);

            for (var request = 0; request < 10; request++)
            {
                Assert.That(readings.WordFor(Hex('a')), Is.Null, "a store past its share is served");
            }

            Assert.That(log.Warnings, Has.Count.EqualTo(1));
            Assert.That(log.Warnings[0], Does.Contain("50% full, past the 50% at which the next write of the plugin's own compacts it first").And.Contain("3970").And.Contain("262144"));
            Assert.That(log.Infos, Is.Empty);

            // Below the share again, then past it again: named again.
            head.ParentGroup.Entries.Remove(head);
            Add(_group, HeadNaming(0));
            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Add(_group, HeadNaming(3971));
            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(log.Warnings, Has.Count.EqualTo(2));
        }

        [Test]
        public void A_store_past_its_share_in_items_is_named_in_the_log_as_full_in_items_which_compaction_keeps()
        {
            // `STORE.md` §643: no write compacts a store whose names are below the line, so the
            // log names no compaction made first, and states that a compaction keeps the items,
            // none of which is a statement of a certificate taken away.
            Add(_group, Authority(One, 'a'));
            Add(_group, HeadHolding(6300));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);

            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(log.Warnings, Has.Count.EqualTo(1), string.Join(" | ", log.Warnings));
            Assert.That(log.Warnings[0], Does.StartWith("serving a database whose store is 63% full in items; compacting leaves it past 50%: "));
            Assert.That(log.Warnings[0], Does.Not.Contain("compacts"));
            Assert.That(log.Infos, Is.Empty);
        }

        [Test]
        public void A_store_below_its_share_puts_nothing_in_the_log()
        {
            Add(_group, Authority(One, 'a'));
            Add(_group, HeadNaming(3968));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);

            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(log.Warnings, Is.Empty);
            Assert.That(log.Infos, Is.Empty);
        }

        [Test]
        public void A_store_with_no_room_for_its_next_write_is_served_frozen_and_the_log_names_it_once_and_its_room_again()
        {
            Add(_group, Authority(One, 'a'));
            var head = Add(_group, HeadNaming(7941));
            var log = new Lines();
            var readings = new StoreReadings(_database.Database, CurrentThread.Instance, log);

            Assert.That(readings.WordFor(Hex('a')), Is.Null, "a frozen store holds back no connection");
            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(readings.Now().State, Is.EqualTo(KeePassGate.Store.StoreState.Frozen));
            Assert.That(readings.Frozen(), Is.False, "a client's write into it compacts first, `STORE.md` §656, and is not answered frozen");

            var full = log.Warnings.Where(line => line.Contains("store is full")).ToList();
            Assert.That(full, Has.Count.EqualTo(1), string.Join(" | ", log.Warnings));
            Assert.That(full[0], Does.StartWith(
                "serving a database whose store is full; the next write of the plugin's own compacts it first where a compaction gives it room, "
                + "and a write that needs room is answered frozen where a compaction gives it none: ").And.Contain("7942"));
            Assert.That(log.Infos, Is.Empty);

            // Given room, as a compaction merged in from another copy gives it: named once.
            head.ParentGroup.Entries.Remove(head);
            Add(_group, HeadNaming(0));
            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(readings.WordFor(Hex('a')), Is.Null);
            Assert.That(readings.Frozen(), Is.False);
            Assert.That(log.Infos, Has.Count.EqualTo(1), string.Join(" | ", log.Infos));
            Assert.That(log.Infos[0], Does.StartWith("serving a database whose store has room again: "));
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void A_store_written_to_its_ceiling_is_served_frozen_and_a_pairing_compacts_it_first_and_is_kept_by_a_save()
        {
            // `STORE.md` §643 and §656: a store whose next summary entry would name more than a
            // string holds is served, and its pairing's write through the real writer compacts
            // first, is written, is kept by a save, and is written down with the compaction after
            // the pairing's own line.
            using (var database = TemporaryDatabase.New())
            {
                var created = DatabaseAuthority.Of(database.Database, null).Create();
                Assume.That(created.Succeeded, Is.True, created.Message);
                var store = DatabaseAuthority.Store(database.Database);
                StoreSeeds.Revoke(store, new string('c', 64));
                ToTheCeiling(database, store, 0);
                var authority = StoreSeeds.Served(store);
                var log = new Lines();
                var readings = new StoreReadings(database.Database, CurrentThread.Instance, log);

                Assert.That(readings.WordFor(authority), Is.Null, "served");
                Assert.That(readings.Now().State, Is.EqualTo(KeePassGate.Store.StoreState.Frozen), readings.Now().Reason);
                Assert.That(readings.Frozen(), Is.False, "a client's write is not answered frozen");
                Assert.That(log.Warnings, Has.Some.StartsWith("serving a database whose store is full"));

                var writerLog = new Lines();
                var lines = new System.Collections.Generic.List<string>();
                var writer = new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, writerLog)
                {
                    CompactionAudit = (databaseId, made) => lines.Add("compacted " + databaseId + " " + made.Named + " " + made.Automatic),
                };
                using (var certificate = Issue(database))
                {
                    var record = KeePassGate.Authority.AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, new[] { "ops" }, authority);
                    var written = writer.WriteAdmission(database.Database, record, () => lines.Add("paired"));
                    Assert.That(written.Ok, Is.True, written.Reason);
                    Assert.That(lines, Has.Count.EqualTo(2), string.Join(" | ", lines));
                    Assert.That(lines[0], Is.EqualTo("paired"), "the pairing's own line first");
                    Assert.That(lines[1], Does.StartWith("compacted " + authority + " ").And.EndWith(" True"));
                    Assert.That(writerLog.Infos, Has.Some.StartsWith(KeePassGate.Authority.CompactActs.Name + ", made first by a write of the plugin's own"));
                    Assert.That(readings.Frozen(), Is.False);
                    database.SaveCloseAndReopen();
                    Assert.That(new StoredAdmissions(database.Database).Find(record.AdmissionKey), Is.Not.Null, "kept by the save");
                    using (var reading = DatabaseAuthority.Store(database.Database).Read())
                    {
                        Assert.That(reading.State, Is.EqualTo(KeePassGate.Store.StoreState.Whole), reading.Reason);
                        Assert.That(reading.InForce.Taken(KeePassGate.Store.StoreKinds.Revoked), Does.Contain(new string('c', 64)), "nothing a client reaches changed");
                    }
                }
            }
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void A_store_with_no_item_left_answers_a_pairing_frozen_with_nothing_written()
        {
            // `STORE.md` §656: a compaction moves no item here, so the compaction a pairing's write
            // would make first gives the store no room, and the gate answers `frozen` before
            // anything is planned or spent.
            using (var database = TemporaryDatabase.New())
            {
                var created = DatabaseAuthority.Of(database.Database, null).Create();
                Assume.That(created.Succeeded, Is.True, created.Message);
                var store = DatabaseAuthority.Store(database.Database);
                StoreSeeds.Name(store, "ops");
                ToTheCeiling(database, store, KeePassGate.Store.StoreFormat.MaxItems);
                var authority = StoreSeeds.Served(store);
                var readings = new StoreReadings(database.Database, CurrentThread.Instance, new Lines());

                Assert.That(readings.Now().State, Is.EqualTo(KeePassGate.Store.StoreState.Frozen), readings.Now().Reason);
                Assert.That(readings.Frozen(), Is.True, "a client's write is answered frozen");

                var writer = new DatabaseWriter(CurrentThread.Instance, saved => saved.Save(null), null, null, NullGateLog.Instance);
                using (var certificate = Issue(database))
                {
                    var record = KeePassGate.Authority.AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, new[] { "ops" }, authority);
                    var refused = writer.WriteAdmission(database.Database, record);
                    Assert.That(refused.Ok, Is.False);
                    Assert.That(refused.Word, Is.EqualTo("frozen"), refused.Reason);
                    Assert.That(new StoredAdmissions(database.Database).Find(record.AdmissionKey), Is.Null, "nothing written");
                }
            }
        }

        /// <summary>
        /// The store of this database given a summary entry over the one in force that names as
        /// many summary entries as leave its next write no room, where <paramref name="held"/> is
        /// none, and otherwise names what it names and holds retirements of authorities no store
        /// holds up to that many items, `STORE.md` §643, restating what the summary entry in force
        /// restates, and the summary entry it replaces deleted for good.
        /// </summary>
        private static void ToTheCeiling(TemporaryDatabase database, KeePassGate.Store.IGateStore store, int held)
        {
            byte[] key;
            string after;
            int height;
            System.Collections.Generic.List<string> items;
            System.Collections.Generic.List<PwEntry> replaced;
            using (var reading = store.Read())
            {
                key = (byte[])reading.InForce.Key.Bytes.Clone();
                var named = reading.InForce.After.ToList();
                if (held == 0)
                {
                    named.AddRange(Enumerable.Range(0, KeePassGate.Store.StoreFormat.MaxWritten / 33 - named.Count + 1)
                        .Select(index => index.ToString("x32", System.Globalization.CultureInfo.InvariantCulture)));
                }

                after = string.Join(" ", named.OrderBy(id => id, StringComparer.Ordinal));
                height = reading.InForce.Room.Height;
                items = reading.InForce.Restated()
                    .Select(item => StoreComposer.Item(new[] { ("kind", item.Kind) }
                        .Concat(item.Members.Select(member => (member.Key, member.Value)))
                        .OrderBy(member => member.Item1, StringComparer.Ordinal)
                        .ToArray()))
                    .ToList();
                items.AddRange(Enumerable.Range(0, Math.Max(0, held - items.Count))
                    .Select(index => StoreComposer.Item(("authority", index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)), ("kind", "retired"))));
                var heads = new System.Collections.Generic.HashSet<string>(reading.InForce.HeadsInForce.Select(head => head.Hex), StringComparer.Ordinal);
                replaced = database.RootGroup.GetEntries(true).Where(entry => heads.Contains(KeePassGate.Hex.Of(entry.Uuid.UuidBytes))).ToList();
            }

            var group = replaced.First().ParentGroup;
            group.AddEntry(StoreEntries.Of(StoreComposer.Record(
                key, "head", "store", StoreComposer.Content(("after", after), ("height", height.ToString(System.Globalization.CultureInfo.InvariantCulture))), height, items)), true);
            foreach (var entry in replaced)
            {
                entry.ParentGroup.Entries.Remove(entry);
                database.Database.DeletedObjects.Add(new PwDeletedObject(entry.Uuid, DateTime.UtcNow.AddSeconds(1)));
            }

            Array.Clear(key, 0, key.Length);
        }

        private static System.Security.Cryptography.X509Certificates.X509Certificate2 Issue(TemporaryDatabase database)
        {
            using (var reading = DatabaseAuthority.Of(database.Database, null).Read())
            {
                return new KeePassGate.Authority.AuthorityIssuer().IssueClient(reading.Material.AuthorityKey, "agent-fictitious", new[] { "ops" }).Read();
            }
        }

        [Test]
        public void The_kept_key_is_overwritten_when_the_cache_lets_go_and_later_readings_keep_nothing()
        {
            // A connection can hold a target after the cache has let go of it at a lock, a pairing
            // for its whole budget: the key the kept forms hold is overwritten then, and the
            // readings go on under a root already read, keeping nothing.
            Add(_group, Authority(One, 'a'));
            using (var readings = Readings(CurrentThread.Instance))
            {
                readings.Now();
                var keys = KeptKeys(readings);
                Assume.That(keys, Is.Not.Empty);

                readings.Dispose();

                Assert.That(keys.SelectMany(key => key), Is.All.EqualTo(0), "the key kept is overwritten");
                Assert.That(readings.Now(_database.Database, _database.Database.RootGroup).Found(One, Two), Is.EqualTo(1), "the readings go on");
                Assert.That(KeptKeys(readings), Is.Empty, "and keep nothing");
            }
        }

        [Test]
        public void A_reading_in_progress_does_not_hold_up_the_target_being_let_go()
        {
            // At a lock, KeePass's thread lets the target go. That must not wait for a reading a
            // connection thread is still making, for example a reading that goes on after its hold
            // lapsed. Each entry carries the same large content, which the reading parses for each,
            // so it lasts.
            Add(_group, Authority(One, 'a'));
            var large = new ProtectedString(false, "{\"about\":\"" + new string('x', 900000) + "\"}");
            for (var entry = 0; entry < 150; entry++)
            {
                var carrying = new PwEntry(true, true);
                carrying.Strings.Set(StoreComposer.Kind, new ProtectedString(false, "future"));
                carrying.Strings.Set(StoreComposer.Data, large);
                carrying.Strings.Set(StoreComposer.Check, new ProtectedString(false, new string('0', 64)));
                _group.AddEntry(carrying, true);
            }

            using (var readings = Readings(CurrentThread.Instance))
            using (var started = new System.Threading.ManualResetEventSlim())
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var readingEnded = TimeSpan.Zero;
                var reading = new System.Threading.Thread(() =>
                {
                    started.Set();
                    Thrown.By(() => readings.Now());
                    readingEnded = clock.Elapsed;
                });
                reading.Start();
                started.Wait();
                System.Threading.Thread.Sleep(50);

                readings.Dispose();
                var letGo = clock.Elapsed;
                reading.Join();

                TestContext.Out.WriteLine("figure: let go at " + letGo.TotalMilliseconds + " ms, the reading ended at " + readingEnded.TotalMilliseconds + " ms");
                Assert.That(letGo, Is.LessThan(readingEnded), "letting go waited for the reading");
                Assert.Throws<DatabaseShut>(() => readings.Now());
            }
        }

        [Test]
        public void A_change_reads_the_store_once_for_its_turn_however_often_it_is_asked()
        {
            // A change's turn on KeePass's thread, where every question used to read afresh: the
            // lookup of its node, and the client read again inside the rules, `ClientCredentials`,
            // which asks whether the store holds the gate back. A database that names no recycle
            // bin, since a change that leaves a bin no version holds is taken back under a store
            // that holds the gate back, `STORE.md` §619, and what this counts is the turn's readings.
            _database.Database.RecycleBinUuid = PwUuid.Zero;
            var entry = new PwEntry(true, true);
            entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service"));
            _database.RootGroup.AddEntry(entry, true);
            Add(_group, Authority(One, 'a'));

            var hold = new Counted();
            var readings = new StoreReadings(_database.Database, hold, null);
            var vault = new KdbxVault(
                _database.Database,
                new DatabaseWriter(CurrentThread.Instance, database => database.Save(null), null, null, null),
                TestTags.Fixed,
                hold,
                null,
                readings);
            var asking = new KeePassGate.Vault.VaultAsking(
                found =>
                {
                    Assert.That(readings.WordFor(Hex('a')), Is.EqualTo("stopped"));
                    return true;
                },
                null,
                null,
                false);

            var written = vault.UpdateEntry(
                entry.Uuid.ToHexString(),
                new System.Collections.Generic.Dictionary<string, string> { { PwDefs.TitleField, "renamed" } },
                asking);

            Assert.That(written.Ok, Is.True, written.Reason);
            Assert.That(hold.Readings, Is.EqualTo(1), "the store was read once for the turn");
        }

        /// <summary>The bytes of every key the readings keep, read off their kept forms.</summary>
        private static System.Collections.Generic.List<byte[]> KeptKeys(StoreReadings readings)
        {
            const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var kept = typeof(StoreReadings).GetField("_kept", Private).GetValue(readings);
            var forms = (System.Collections.IDictionary)kept.GetType().GetField("_forms", Private).GetValue(kept);
            var keys = new System.Collections.Generic.List<byte[]>();
            foreach (System.Collections.IEnumerable list in forms.Values)
            {
                foreach (KeePassGate.Store.StoreChecked form in list)
                {
                    if (form.StoreKey != null)
                    {
                        keys.Add(form.StoreKey.Bytes);
                    }
                }
            }

            return keys;
        }

        private StoreReadings Readings(IReadHold hold)
        {
            return new StoreReadings(_database.Database, hold, null);
        }

        private static PwEntry Add(PwGroup group, StoreComposer.Composed record)
        {
            var entry = StoreEntries.Of(record);
            group.AddEntry(entry, true);
            return entry;
        }

        /// <summary>An edit of the content in KeePass's entry dialog: the version before into the history.</summary>
        private void Edit(PwEntry entry, string content)
        {
            entry.CreateBackup(_database.Database);
            entry.Strings.Set(StoreComposer.Data, new ProtectedString(true, content));
            entry.Touch(true, false);
        }

        private static StoreComposer.Composed Authority(byte[] key, char id)
        {
            return StoreComposer.Record(
                key, "authority", "authority:" + Hex(id),
                StoreComposer.Content(("id", Hex(id)), ("storeKey", StoreComposer.HexOf(key))));
        }

        /// <summary>
        /// A summary entry of height 1 naming this many summary entries the file does not hold,
        /// so that the next write names one more.
        /// </summary>
        private static StoreComposer.Composed HeadNaming(int count)
        {
            var after = string.Join(
                " ",
                Enumerable.Range(0, count).Select(index => index.ToString("x32", System.Globalization.CultureInfo.InvariantCulture)));
            return StoreComposer.Record(
                One, "head", "store", StoreComposer.Content(("after", after), ("height", "1")), 1,
                new[] { StoreComposer.Item(("format", KeePassGate.Store.StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) });
        }

        /// <summary>A summary entry naming nothing and holding this many items, the retirements of authorities no store holds.</summary>
        private static StoreComposer.Composed HeadHolding(int items)
        {
            var held = new[] { StoreComposer.Item(("format", KeePassGate.Store.StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")) }
                .Concat(Enumerable.Range(1, items - 1).Select(index => StoreComposer.Item(
                    ("authority", index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture)), ("kind", "retired"))));
            return StoreComposer.Record(One, "head", "store", StoreComposer.Content(("after", string.Empty), ("height", "1")), 1, held);
        }

        private static StoreComposer.Composed Revoked(byte[] key, char client)
        {
            return StoreComposer.Record(key, "revoked", "client:" + Hex(client), StoreComposer.Content(("client", Hex(client))));
        }

        private static string Hex(char digit)
        {
            return new string(digit, 64);
        }

        private static PwGroup Group(PwGroup parent, string name)
        {
            var group = new PwGroup(true, true, name, PwIcon.Folder);
            parent.AddGroup(group, true);
            return group;
        }

        private sealed class Lines : KeePassGate.Diagnostics.IGateLog
        {
            public System.Collections.Generic.List<string> Warnings { get; } = new System.Collections.Generic.List<string>();

            public System.Collections.Generic.List<string> Infos { get; } = new System.Collections.Generic.List<string>();

            public void Info(string message)
            {
                Infos.Add(message);
            }

            public void Warn(string message)
            {
                Warnings.Add(message);
            }

            public void Error(string message, Exception error)
            {
                Warnings.Add(message);
            }

            public void Unexpected(string message, Exception error)
            {
                Warnings.Add(message);
            }
        }

        /// <summary>
        /// KeePass's own thread, which every question reads afresh on: counting each time a
        /// reading asks which hold it is in, which is once for each reading made.
        /// </summary>
        private sealed class Counted : IReadHold
        {
            public int Readings { get; private set; }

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
        /// A hold with a stamp of its own for every outermost hold, as a connection's holds have,
        /// run where it is asked.
        /// </summary>
        private sealed class Stamped : IReadHold
        {
            private long _given;

            public long Stamp { get; private set; }

            public T Hold<T>(Func<T> read)
            {
                if (Stamp != 0)
                {
                    return read();
                }

                Stamp = ++_given;
                try
                {
                    return read();
                }
                finally
                {
                    Stamp = 0;
                }
            }
        }
    }
}
