using System;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The writes each command for the authority makes into the plugin's store, `STORE.md` §614 and
    /// §632: the key a Create starts and a Recreate and a Delete keep, and the retirements of
    /// keeping an authority, each holding the key (S11).
    /// </summary>
    [TestFixture]
    public sealed class AuthorityCommandsInStoreTests
    {
        [Test]
        public void Create_where_no_key_stands_starts_a_store_with_its_version_record()
        {
            var store = new MemoryStore();

            Assert.That(Service(store).Create().Succeeded, Is.True);

            var reading = store.Read();
            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(reading.InForce.Records.Count(record => record.Is("format")), Is.EqualTo(1));
            Assert.That(reading.InForce.Plugin, Is.EqualTo(store.Plugin));
            Assert.That(reading.InForce.Authorities.Single().Form.StoreKey, Is.Not.Null, "the authority holds the key");
        }

        [TestCase("written")]
        [TestCase("refused")]
        [TestCase("thrown")]
        public void An_act_handed_to_a_store_that_writes_it_has_its_key_overwritten_whatever_came_of_it(string outcome)
        {
            // `CA.md` §208: the store key's bytes are overwritten as each holder is done with them,
            // the act a command composes among them, once the write was planned and applied,
            // refused or thrown.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            store.Offered.Clear();
            if (outcome == "refused")
            {
                store.RefuseWrites = "a write the writer refuses";
            }
            else if (outcome == "thrown")
            {
                store.ThrowOnWrite = new InvalidOperationException("a database that went");
            }

            try
            {
                Service(store).Delete();
            }
            catch (InvalidOperationException) when (outcome == "thrown")
            {
                // The exception of a database that went away reaches the caller as it was raised.
            }

            Assert.That(store.Offered.Single().Key(), Is.All.EqualTo((byte)0));
        }

        [Test]
        public void Recreate_retires_the_authority_deletes_its_entry_and_carries_the_key()
        {
            var store = new MemoryStore();
            var first = StoreSeeds.Authority(store);
            var key = store.Read().InForce.Key.Name;

            Assert.That(Service(store).Recreate().Succeeded, Is.True);

            var reading = store.Read();
            Assert.That(reading.InForce.Key.Name, Is.EqualTo(key), "the same store key");
            Assert.That(reading.InForce.Taken("retired"), Is.EquivalentTo(new[] { first }));
            Assert.That(reading.InForce.Records.Count(record => record.Is("authority")), Is.EqualTo(1), "the retired authority's entry is deleted");
            Assert.That(StoreAuthorities.Served(reading), Is.Not.EqualTo(first));
        }

        [Test]
        public void Delete_writes_a_retirement_holding_the_key_and_a_Create_after_it_keeps_that_key()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            var key = store.Read().InForce.Key.Name;

            Assert.That(Service(store).Delete().Succeeded, Is.True);
            var deleted = store.Read();
            Assert.That(deleted.State, Is.EqualTo(StoreState.Whole), deleted.Reason);
            Assert.That(deleted.InForce.Key.Name, Is.EqualTo(key), "the retirement holds the key");
            Assert.That(deleted.InForce.Authorities, Is.Empty);

            Assert.That(Service(store).Create().Succeeded, Is.True);
            Assert.That(store.Read().InForce.Key.Name, Is.EqualTo(key), "Create takes the key the retirement holds");
        }

        [Test]
        public void Keeping_an_authority_retires_each_of_the_others_each_retirement_holding_the_key()
        {
            var store = new MemoryStore();
            var ids = StoreSeeds.Undecided(store);

            var kept = Service(store).Keep(ids[0], ids);

            Assert.That(kept.Succeeded, Is.True, kept.Message);
            var reading = store.Read();
            Assert.That(StoreAuthorities.Served(reading), Is.EqualTo(ids[0]));
            var retirement = reading.InForce.Records.Single(record => record.Is("retired"));
            Assert.That(retirement.Form.Member("authority"), Is.EqualTo(ids[1]));
            Assert.That(retirement.Form.StoreKey, Is.Not.Null, "the retirement holds the key");
        }

        [Test]
        public void Keeping_an_authority_among_a_set_that_changed_is_overtaken_and_writes_nothing()
        {
            var store = new MemoryStore();
            var ids = StoreSeeds.Undecided(store);
            StoreSeeds.Beside(store);
            var before = store.Writes;

            var kept = Service(store).Keep(ids[0], ids);

            Assert.That(kept.IsOvertaken, Is.True);
            Assert.That(store.Writes, Is.EqualTo(before));
        }

        [Test]
        public void Create_on_a_stopped_store_is_refused_and_writes_nothing()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            Assert.That(Service(store).Delete().Succeeded, Is.True);
            var head = store.Read().InForce.Heads.Single().Hex;
            store.Drop(head);
            Assume.That(store.Read().State, Is.EqualTo(StoreState.Stopped));
            var before = store.Writes;

            var created = Service(store).Create();

            Assert.That(created.Succeeded, Is.False);
            Assert.That(created.Message, Does.Contain("stopped"));
            Assert.That(store.Writes, Is.EqualTo(before));
        }

        [Test]
        public void Seal_again_lifts_a_stopped_store_and_Create_is_taken_after_it_under_the_key_held()
        {
            // `STORE.md` §624 and §625: Create stays refused on the stopped store alone, and the
            // seal is the way out.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            Assert.That(Service(store).Delete().Succeeded, Is.True);
            var key = store.Read().InForce.Key.Name;
            store.Drop(store.Read().InForce.Heads.Single().Hex);
            Assume.That(store.Read().State, Is.EqualTo(StoreState.Stopped));
            Assume.That(Service(store).Create().Succeeded, Is.False);

            var sealedAgain = Service(store).Seal();

            Assert.That(sealedAgain.Succeeded, Is.True, sealedAgain.Message);
            Assert.That(store.Read().State, Is.EqualTo(StoreState.Whole), store.Read().Reason);
            var created = Service(store).Create();
            Assert.That(created.Succeeded, Is.True, created.Message);
            using (var reading = store.Read())
            {
                Assert.That(reading.InForce.Key.Name, Is.EqualTo(key), "under the key the retirement held");
                Assert.That(reading.InForce.Authorities, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void Seal_again_is_refused_on_a_store_that_is_not_stopped_and_writes_nothing()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            var before = store.Writes;

            var whole = Service(store).Seal();
            Assert.That(whole.Succeeded, Is.False);
            Assert.That(whole.Message, Does.Contain("not stopped"));

            var none = Service(new MemoryStore()).Seal();
            Assert.That(none.Succeeded, Is.False);
            Assert.That(store.Writes, Is.EqualTo(before));
        }

        [Test]
        public void Seal_again_over_as_many_summary_entries_told_of_as_a_string_holds_leaves_the_store_whole_with_room()
        {
            // `STORE.md` §625 and §643: no summary entry, and deletion records of as many summary
            // entries as a summary entry can name. The seal's ledger names them, its summary entry
            // names nothing, and the write after it has room.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            using (var reading = store.Read())
            {
                var key = reading.InForce.Key.Bytes;
                store.Drop(reading.InForce.Heads.Single().Hex);
                for (var at = 0; at < 7941; at++)
                {
                    store.Delete(StoreComposer.IdentifierOf(key, "head", "store", 2, at.ToString("x12", System.Globalization.CultureInfo.InvariantCulture) + new string('0', 52)));
                }
            }

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Stopped));
                Assume.That(reading.InForce.Room.HasRoom, Is.True, reading.InForce.Room.Reason);
            }

            var sealedAgain = Service(store).Seal();

            Assert.That(sealedAgain.Succeeded, Is.True, sealedAgain.Message);
            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.Room.Named, Is.EqualTo(1), "the seal's summary entry alone");
            }
        }

        [TestCase("Recreate")]
        [TestCase("Delete")]
        public void A_command_that_retires_the_authority_deletes_the_records_of_kind_client_it_issued_and_no_other(string command)
        {
            // `STORE.md` §627 step 3, the write's own retirement counting as present.
            var store = new MemoryStore();
            var first = StoreSeeds.Authority(store);
            var key = (byte[])store.Read().InForce.Key.Bytes.Clone();
            var issued = Client(key, 'c', first);
            var other = Client(key, 'e', new string('9', 64));
            store.Put(issued);
            store.Put(other);

            var service = Service(store);
            Assert.That((command == "Recreate" ? service.Recreate() : service.Delete()).Succeeded, Is.True);

            var reading = store.Read();
            Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
            Assert.That(store.Candidates.Select(candidate => candidate.Hex), Does.Not.Contain(issued.Hex));
            Assert.That(store.Deletions.Select(KeePassGate.Hex.Of), Does.Contain(issued.Hex), "deleted with a deletion record");
            Assert.That(store.Candidates.Select(candidate => candidate.Hex), Does.Contain(other.Hex));
        }

        /// <summary>
        /// A record of kind `client` under a store key, of a certificate this authority issued,
        /// whose admission key is apart from the client key.
        /// </summary>
        private static StoreComposer.Composed Client(byte[] key, char client, string issuer)
        {
            var clientKey = new string(client, 64);
            var certificate = new string('f', 32) + new string(client, 32);
            return StoreComposer.Record(
                key, "client", "client:" + clientKey,
                StoreComposer.Content(("certificate", certificate), ("client", clientKey), ("issuer", issuer)));
        }

        [Test]
        public void A_record_written_twice_is_in_the_file_once()
        {
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            var key = (byte[])store.Read().InForce.Key.Bytes.Clone();
            var name = StoreRecord.Compose(key, "profile", new System.Collections.Generic.Dictionary<string, string>
            {
                { "after", string.Empty },
                { "name", "reader" },
                { "nonce", new string('0', 2 * StoreFormat.NonceLength) },
            });
            var act = new StoreAct("a name", key, StoreFormat.KeyName(key), new[] { name }, null);

            Assert.That(store.Write(new[] { act, act }).Taken, Is.True);
            store.Write(new[] { act });

            Assert.That(store.Candidates.Count(candidate => candidate.Hex == name.Hex), Is.EqualTo(1));
        }

        private static AuthorityService Service(MemoryStore store)
        {
            return new AuthorityService(store, NullGateLog.Instance);
        }
    }
}
