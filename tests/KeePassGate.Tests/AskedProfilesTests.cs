using System;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using KeePassGate.Authority;
using KeePassGate.Gate;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The profiles a pairing's approval dialog is built from, read off a single reading of the
    /// plugin's store: the names on the list, and the names off it whose removal the reading knows
    /// of. The fixture also covers what a reading holds instead when it does not serve the
    /// authority asked under.
    /// </summary>
    [TestFixture]
    public sealed class AskedProfilesTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

        [Test]
        public void Removed_holds_each_name_off_the_list_whose_removal_the_reading_holds()
        {
            // `STORE.md` §616 and §623: a removal is known by its record, by an item of a summary
            // entry, or by a deletion record, of a name the file knows otherwise, here by its
            // addition, and with the store key of a name it does not. A name removed and added back
            // is on the list.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "listed");
            StoreSeeds.Name(store, "gone");
            StoreSeeds.Unname(store, "gone");
            StoreSeeds.Name(store, "item");
            StoreSeeds.Unname(store, "item");
            using (var reading = store.Read())
            {
                store.Drop(reading.InForce.Records.Single(record => record.Is(StoreKinds.Removed)
                                                                      && record.Form.Member(StoreKinds.NameMember) == "item").Hex);
            }

            StoreSeeds.Name(store, "back");
            StoreSeeds.Unname(store, "back");
            StoreSeeds.Name(store, "back");
            StoreSeeds.Name(store, "known");
            StoreRecords.RemovedApart(store, "known");
            StoreRecords.RemovedApart(store, "apart");

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.InForce.RemovalsOf("back"), Has.Count.EqualTo(1), "a removal of a name back on the list");
                Assert.That(reading.InForce.RemovalsOf("apart"), Is.Empty, "a name the file does not know");

                var asked = AskedProfiles.Of(
                    reading, new[] { "listed", "gone", "item", "back", "known", "apart", "fresh" }, Now);

                Assert.That(asked.Listed, Is.EqualTo(new[] { "back", "listed" }));
                Assert.That(asked.Removed, Is.EqualTo(new[] { "apart", "gone", "item", "known" }));
            }
        }

        [Test]
        public void A_name_off_the_list_with_no_removal_known_is_marked_removed_where_a_client_holds_it()
        {
            // The addition of the name went without a deletion record, as in a copy it never
            // reached, and the client admitted under it still holds it.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            using (var certificate = Certificate())
            {
                StoreSeeds.Admit(store, certificate, Now, "ops");
                using (var reading = store.Read())
                {
                    store.Drop(reading.InForce.Records.Single(record => record.Is(StoreKinds.Profile)).Hex);
                }

                using (var reading = store.Read())
                {
                    Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                    var asked = AskedProfiles.Of(reading, new[] { "ops", "fresh" }, Now);

                    Assert.That(asked.Removed, Is.Empty);
                    Assert.That(asked.MarkOf("ops"), Is.EqualTo(ProfileMark.Removed));
                    Assert.That(asked.MarkOf("fresh"), Is.EqualTo(ProfileMark.New));
                }
            }
        }

        [Test]
        public void An_admission_that_admits_nobody_regains_nothing()
        {
            // Two admissions of a certificate admit nobody, and a name put back gives its holder
            // nothing.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            using (var certificate = Certificate())
            {
                StoreSeeds.Admit(store, certificate, Now, "ops");
                StoreSeeds.Admit(store, certificate, Now.AddMinutes(1), "ops");
                StoreSeeds.Unname(store, "ops");

                using (var reading = store.Read())
                {
                    Assume.That(StoreAdmissions.Listing(reading).Records, Has.Count.EqualTo(2));

                    Assert.That(AskedProfiles.Of(reading, new[] { "ops" }, Now).Returning, Is.Empty);
                }
            }
        }

        [Test]
        public void A_reading_that_does_not_serve_holds_its_word_and_nothing_to_show()
        {
            // A dialog built from it would mark names on the list as new, or as removed where a
            // client holds them: so it holds nothing but the word the write answers it with, and
            // no word where the authority asked under went.
            var asked = AskedProfiles.Unserved("split");

            Assert.That(asked.Served, Is.False);
            Assert.That(asked.Word, Is.EqualTo("split"));
            Assert.That(asked.Listed, Is.Empty);
            Assert.That(asked.Returning, Is.Empty);
            Assert.That(asked.Removed, Is.Empty);
            Assert.That(AskedProfiles.Unserved(null).Word, Is.Null);
        }

        [Test]
        public void A_reading_that_serves_holds_the_list_and_the_removals_it_tells_of()
        {
            // Seeded so that each of these can fail: a name on the list, and a name off it whose
            // removal the reading holds by its identifier.
            var store = new MemoryStore();
            StoreSeeds.Authority(store);
            StoreSeeds.Name(store, "ops");
            StoreSeeds.Name(store, "gone");
            StoreSeeds.Unname(store, "gone");

            using (var reading = store.Read())
            {
                var removal = reading.InForce.RemovalsOf("gone").Single();
                var asked = AskedProfiles.Of(reading, new[] { "ops", "gone" }, Now);

                Assert.That(asked.Served, Is.True);
                Assert.That(asked.Word, Is.Null);
                Assert.That(asked.Listed, Is.EqualTo(new[] { "ops" }));
                Assert.That(asked.Held("gone", removal), Is.True);
                Assert.That(asked.Held("ops", removal), Is.False,
                    "no removal is held for a name on the list");
            }

            Assert.Throws<ArgumentException>(() => AskedProfiles.Of(null, new[] { "ops" }, Now));
        }

        private static X509Certificate2 Certificate()
        {
            var issuer = new AuthorityIssuer();
            return issuer.IssueClient(issuer.CreateAuthority(), "agent-fictitious", new[] { "ops" }).Read();
        }
    }
}
