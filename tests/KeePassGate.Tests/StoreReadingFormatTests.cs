using System.Globalization;
using System.Linq;
using KeePassGate.Store;
using KeePassGate.Testing;
using NUnit.Framework;
using static KeePassGate.Tests.StoreRecords;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The format, `STORE.md` §650 and §651: the number a store states, read only where it is the
    /// plugin's own, and the kinds the plugin does not know.
    /// </summary>
    [TestFixture]
    public sealed class StoreReadingFormatTests
    {
        [Test]
        public void A_version_record_of_the_plugin_s_own_number_restated_by_a_summary_entry_is_whole()
        {
            var store = new ComposedStore(One);
            store.Add(Format(One, StoreFormat.Number));

            Assert.That(store.Read().State, Is.EqualTo(StoreState.Whole));
        }

        [Test]
        public void A_store_raised_above_the_plugin_is_outdated_by_each_carrier_of_the_number()
        {
            var above = StoreFormat.Number + 1;

            var record = new ComposedStore(One);
            record.Add(Format(One, above));
            var raised = record.Read();
            Assert.That(raised.State, Is.EqualTo(StoreState.Outdated), "a version record");
            Assert.That(raised.Later, Is.True, "an update of the plugin reads it");
            Assert.That(raised.Reason, Does.Contain("written by version "));

            var item = new ComposedStore(One, above);
            Assert.That(item.Read().State, Is.EqualTo(StoreState.Outdated), "the item of a summary entry");

            var deletion = new ComposedStore(One);
            var gone = Format(One, above);
            deletion.Delete(gone);
            Assert.That(deletion.Read().State, Is.EqualTo(StoreState.Outdated), "the deletion record of a version record");
        }

        [Test]
        public void A_store_of_a_format_below_the_plugin_s_is_outdated_by_each_carrier_of_the_number()
        {
            // `STORE.md` §651 and §652: a store written before this plugin's format is read by no
            // plugin of this format, and is started again.
            var below = StoreFormat.Number - 1;

            var item = new ComposedStore(One, below);
            var read = item.Read();
            Assert.That(read.State, Is.EqualTo(StoreState.Outdated), "the item of a summary entry");
            Assert.That(read.Later, Is.False, "no update of the plugin reads it");
            Assert.That(
                read.Reason,
                Is.EqualTo("the store is of format " + below.ToString(CultureInfo.InvariantCulture)
                           + ", written by version 0.3.0, and this plugin, version " + GateVersion.Current + ", reads format " + StoreFormat.Number.ToString(CultureInfo.InvariantCulture)));

            var record = new ComposedStore(One, below);
            record.Add(Format(One, below));
            Assert.That(record.Read().State, Is.EqualTo(StoreState.Outdated), "a version record");
        }

        [Test]
        public void A_version_record_copied_or_under_a_key_set_aside_is_passed_over_and_a_damaged_one_stops_the_store()
        {
            // `STORE.md` §653. A copy under another identifier is passed over, whatever its number.
            var above = Format(One, StoreFormat.Number + 1);
            var copied = new ComposedStore(One);
            copied.Add(new StoreComposer.Composed(StoreComposer.BytesOf(new string('7', 32)), above.Strings));
            Assert.That(copied.Read().State, Is.EqualTo(StoreState.Whole), "a copy");

            // A record with no version that passes is damage, though a summary entry still states
            // the number.
            var damaged = new ComposedStore(One);
            var record = damaged.Add(Format(One, StoreFormat.Number));
            damaged.Replace(record, StoreComposer.Content(("format", "9"), ("plugin", "9.0.0")));
            Assert.That(damaged.Read().State, Is.EqualTo(StoreState.Stopped), "damage");

            // A store raised above the plugin and set aside is passed over with its version record.
            var again = new ComposedStore(One);
            again.Add(StoreRecords.Authority(Two, 'b'));
            again.Add(Format(Two, StoreFormat.Number + 1));
            again.Restate(KeptItem(again.Kept(One, Two), Two));
            Assert.That(again.Read().State, Is.EqualTo(StoreState.Whole), "under a key set aside");
        }

        [Test]
        public void A_deletion_record_with_the_tag_of_a_version_record_and_another_subject_tells_nothing()
        {
            var store = new ComposedStore(One);
            var identifier = StoreComposer.Tag(One, "format")
                .Concat(StoreComposer.BytesOf("0102030405"))
                .Concat(new byte[] { 0, 9 })
                .Concat(new byte[6])
                .ToArray();
            store.Deleted.Add(identifier);

            Assert.That(store.Read().State, Is.EqualTo(StoreState.Whole));
        }

        [Test]
        public void A_record_an_item_or_an_object_of_a_kind_the_plugin_does_not_know_is_outdated()
        {
            var record = new ComposedStore(One);
            record.Add(StoreComposer.Record(One, "future", "x", StoreComposer.Content(("about", "x"))));
            Assert.That(record.Read().State, Is.EqualTo(StoreState.Outdated), "a record");

            var item = new ComposedStore(One);
            item.Restate(StoreComposer.Item(("about", "x"), ("kind", "future")));
            Assert.That(item.Read().State, Is.EqualTo(StoreState.Outdated), "an item");

            var restated = new ComposedStore(One);
            restated.Restate(StoreComposer.Item(("client", new string('c', 64)), ("kind", "client")));
            Assert.That(restated.Read().State, Is.EqualTo(StoreState.Outdated), "an item of a kind no item restates");

            var itemObject = new ComposedStore(One);
            itemObject.Restate(StoreComposer.Item(
                ("after", string.Empty), ("doc", "x"), ("id", new string('0', 32)), ("kind", "version"), ("object", "future:" + new string('0', 32))));
            Assert.That(itemObject.Read().State, Is.EqualTo(StoreState.Outdated), "an item of a version of an object of another type");

            var kindless = new ComposedStore(One);
            kindless.Restate(StoreComposer.Item(("about", "x")));
            Assert.That(kindless.Read().State, Is.EqualTo(StoreState.Stopped), "an item with no kind is damage");

            var objectType = new ComposedStore(One);
            objectType.Add(StoreComposer.Record(
                One, "version", "future:" + new string('0', 32),
                StoreComposer.Content(("after", string.Empty), ("doc", "x"), ("object", "future:" + new string('0', 32)))));
            Assert.That(objectType.Read().State, Is.EqualTo(StoreState.Outdated), "a version of an object of another type");
        }
    }
}
