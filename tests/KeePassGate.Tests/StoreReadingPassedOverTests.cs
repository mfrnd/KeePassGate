using System.Linq;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The entries the reading passes over, `STORE.md` §621 and §649, which the Store page lists:
    /// every candidate that is no record and no damage under the key that stands, an entry under a
    /// key set aside among them, in the order the entries were walked, and nothing of what the
    /// reading decides changed by asking.
    /// </summary>
    [TestFixture]
    public sealed class StoreReadingPassedOverTests
    {
        [Test]
        public void An_entry_that_fails_and_is_not_the_store_s_and_a_copy_of_a_record_are_passed_over_in_the_order_walked()
        {
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var stranger = Identifier(0xee);
            store.Put(stranger, Strings(("KPG.Kind", "note"), ("KPG.Data", "{}")));
            var revoked = StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c'))));
            store.Put(revoked);
            var copy = Identifier(0xdd);
            store.Put(copy, revoked.Strings);
            store.Put(Head(One, 1, string.Empty, StoreComposer.Item(("client", Hex('c')), ("kind", "revoked"))));

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.PassedOver.Select(candidate => candidate.Hex), Is.EqualTo(new[] { KeePassGate.Hex.Of(stranger), KeePassGate.Hex.Of(copy) }));
                Assert.That(reading.Passed, Is.EqualTo(2), "the count the log names is as it was");
                Assert.That(reading.InForce.Taken("revoked"), Is.EquivalentTo(new[] { Hex('c') }), "the copy takes nothing away beside the record");
            }
        }

        [Test]
        public void A_whole_copy_is_passed_over_and_an_edited_copy_is_damage_where_its_identifier_begins_with_a_tag(
            [Values("revoked", "version", "head", "authority")] string met, [Values] bool edited)
        {
            // An import with Create new IDs draws a random identifier for each copy, and three
            // bytes meet the tag of a kind by chance, `STORE.md` §621. The content tells the copy
            // from damage where it is whole.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var revoked = StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c'))));
            store.Put(revoked);
            var copy = Identifier(0xdd);
            StoreComposer.Tag(One, met).CopyTo(copy, 0);
            store.Put(copy, revoked.Strings.ToDictionary(pair => pair.Key, pair => edited && pair.Key == "KPG.Data" ? pair.Value + " " : pair.Value));
            store.Put(Head(One, 1, string.Empty, StoreComposer.Item(("client", Hex('c')), ("kind", "revoked"))));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(edited ? StoreState.Stopped : StoreState.Whole), reading.Reason);
                Assert.That(reading.Damage, Is.EqualTo(edited ? 1 : 0));
                Assert.That(reading.PassedOver.Select(candidate => candidate.Hex), Is.EqualTo(edited ? Enumerable.Empty<string>() : new[] { KeePassGate.Hex.Of(copy) }));
                Assert.That(reading.InForce.Taken("revoked"), Is.EquivalentTo(new[] { Hex('c') }), "the copy takes nothing away beside the record");
            }
        }

        [Test]
        public void A_copy_edited_after_it_was_made_is_passed_over_with_the_whole_version_in_its_history()
        {
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var whole = StoreComposer.Record(One, "revoked", "client:" + Hex('c'), StoreComposer.Content(("client", Hex('c'))));
            store.Put(whole);
            var copy = Identifier(0xdd);
            StoreComposer.Tag(One, "revoked").CopyTo(copy, 0);
            store.Put(copy, whole.Strings.ToDictionary(pair => pair.Key, pair => pair.Key == "KPG.Data" ? pair.Value + " " : pair.Value), whole.Strings);
            store.Put(Head(One, 1, string.Empty, StoreComposer.Item(("client", Hex('c')), ("kind", "revoked"))));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.PassedOver.Single().Hex, Is.EqualTo(KeePassGate.Hex.Of(copy)));
            }
        }

        [Test]
        public void A_whole_copy_of_a_record_under_either_key_is_passed_over_beside_a_key_set_aside([Values] bool aside)
        {
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            store.Put(StoreRecords.Authority(Two, 'b'));
            var kept = StoreComposer.Record(
                One, "kept", "key:" + StoreComposer.KeyName(Two),
                StoreComposer.Content(("after", string.Empty), ("key", StoreComposer.KeyName(Two))));
            store.Put(kept);
            var copy = Identifier(0xdd);
            StoreComposer.Tag(One, "revoked").CopyTo(copy, 0);
            store.Put(copy, StoreComposer.Record(aside ? Two : One, "revoked", "client:" + Hex('d'), StoreComposer.Content(("client", Hex('d')))).Strings);
            store.Put(Head(One, 1, string.Empty, KeptItem(kept, Two)));

            using (var reading = store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Damage, Is.Zero);
                Assert.That(reading.PassedOver.Select(candidate => candidate.Hex), Does.Contain(KeePassGate.Hex.Of(copy)));
                Assert.That(reading.InForce.Taken("revoked"), Is.Empty, "the copy takes nothing away");
            }
        }

        [Test]
        public void Damage_under_the_store_key_is_no_entry_passed_over()
        {
            var store = new ComposedStore(One);
            var revoked = store.Revoked('c');
            store.Replace(revoked, "{\"client\":\"edited\"}");

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Stopped));
                Assume.That(reading.Damage, Is.EqualTo(1));
                Assert.That(reading.PassedOver, Is.Empty);
            }
        }

        [Test]
        public void Every_entry_under_a_key_set_aside_is_passed_over_and_the_count_the_log_names_is_as_it_was()
        {
            // `STORE.md` §649: an entry that passes under a key not kept is passed over and shown,
            // and so is an entry tagged under that key alone, which is no damage of the store. Its
            // content is edited, since a whole content under another identifier is a copy.
            var store = new MemoryStore();
            store.Put(StoreRecords.Authority(One, 'a'));
            var aside = StoreRecords.Authority(Two, 'b');
            store.Put(aside);
            var kept = StoreComposer.Record(
                One, "kept", "key:" + StoreComposer.KeyName(Two),
                StoreComposer.Content(("after", string.Empty), ("key", StoreComposer.KeyName(Two))));
            store.Put(kept);
            var revokedAside = StoreComposer.Record(Two, "revoked", "client:" + Hex('d'), StoreComposer.Content(("client", Hex('d'))));
            store.Put(revokedAside);
            var damagedAside = StoreComposer.Record(Two, "revoked", "client:" + Hex('e'), StoreComposer.Content(("client", Hex('e'))));
            var moved = (byte[])damagedAside.Identifier.Clone();
            moved[10] ^= 0x01;
            store.Put(moved, damagedAside.Strings.ToDictionary(pair => pair.Key, pair => pair.Key == "KPG.Data" ? pair.Value + " " : pair.Value));
            store.Put(Head(One, 1, string.Empty, KeptItem(kept, Two)));

            using (var reading = store.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assume.That(reading.Standing, Has.Count.EqualTo(1));
                Assert.That(
                    reading.PassedOver.Select(candidate => candidate.Hex),
                    Is.EqualTo(new[] { aside.Hex, revokedAside.Hex, KeePassGate.Hex.Of(moved) }));
                Assert.That(reading.Passed, Is.EqualTo(0), "the measured count takes an entry under any key found as no entry passed over");
                Assert.That(reading.Damage, Is.EqualTo(0));
            }
        }

        [Test]
        public void Every_entry_is_passed_over_when_no_key_is_found_and_none_when_several_keys_stand()
        {
            var none = new MemoryStore();
            none.Put(Identifier(0xee), Strings(("KPG.Kind", "note")));
            using (var reading = none.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.None));
                Assert.That(reading.PassedOver, Has.Count.EqualTo(1));
            }

            var split = new ComposedStore(One);
            split.Add(StoreRecords.Authority(Two, 'b'));
            using (var reading = split.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Split));
                Assert.That(reading.PassedOver, Is.Empty, "no single store to pass anything over beside");
            }
        }

        private static byte[] Identifier(byte fill)
        {
            return Enumerable.Repeat(fill, 16).ToArray();
        }

        private static System.Collections.Generic.IReadOnlyDictionary<string, string> Strings(params (string Name, string Value)[] strings)
        {
            return strings.ToDictionary(pair => pair.Name, pair => pair.Value);
        }
    }
}
