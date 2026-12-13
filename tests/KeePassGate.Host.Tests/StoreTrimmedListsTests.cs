using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Acl;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The versions' lists trimmed by a ledger of replaced entries naming versions, as
    /// `papers/ground/measured-trimmed-lists.md` on `spikes/storage-survival` measured the design:
    /// a deletion record of a version a ledger in force names is answered, a version a ledger in
    /// force names is out of force, and a write counts a ledger's names as named. Over real
    /// databases, the shapes `StoreReadingCostTests` times, trimmed and untrimmed.
    /// </summary>
    [TestFixture]
    public sealed class StoreTrimmedListsTests
    {
        private const int Entries = 24;
        private const int Standing = 20;
        private const int Renewals = 200;

        [Test]
        public void The_shapes_read_the_same_objects_and_answers_trimmed_and_untrimmed()
        {
            using (var untrimmed = TemporaryDatabase.New())
            using (var trimmed = TemporaryDatabase.New())
            {
                var plain = Shaped(untrimmed.Database, false);
                var cut = Shaped(trimmed.Database, true);
                Assert.That(trimmed.Database.DeletedObjects.UCount, Is.EqualTo(untrimmed.Database.DeletedObjects.UCount), "the same deletion records");

                Alike(untrimmed.Database, plain, trimmed.Database, cut, 1, Renewals / Standing);

                // An OK at the root above every version, in both, renewing each.
                Ok(untrimmed.Database, plain, "RU");
                Ok(trimmed.Database, cut, "RU");
                Alike(untrimmed.Database, plain, trimmed.Database, cut, 2, (Renewals / Standing) + 1);
                Assert.That(Permits(trimmed.Database, Entry(trimmed.Database, 0), AclVerb.Update), Is.True, "the OK widened what arrives");
            }
        }

        [Test]
        public void A_deletion_record_neither_a_list_nor_the_ledger_names_refuses_its_object_in_both()
        {
            using (var untrimmed = TemporaryDatabase.New())
            using (var trimmed = TemporaryDatabase.New())
            {
                var plain = Shaped(untrimmed.Database, false);
                var cut = Shaped(trimmed.Database, true);
                foreach (var pair in new[] { (untrimmed.Database, plain), (trimmed.Database, cut) })
                {
                    var database = pair.Item1;
                    byte[] key;
                    using (var reading = pair.Item2.Read())
                    {
                        key = (byte[])reading.InForce.Key.Bytes.Clone();
                    }

                    var objectText = ObjectOf(Entry(database, 0));
                    var stray = RenewedShapes.At(RenewedShapes.Replaced(key, objectText, 1)[0], int.MaxValue);
                    database.DeletedObjects.Add(new PwDeletedObject(new PwUuid(stray), DateTime.UtcNow));
                    using (var reading = pair.Item2.Read())
                    {
                        Assert.That(reading.InForce.LostOf(objectText), Is.EqualTo(new[] { Hex.Of(stray) }), "the object refuses for it");
                    }

                    Assert.That(Permits(database, Entry(database, 0), AclVerb.Read), Is.False, "nothing arrives where the object refuses");
                    Assert.That(Permits(database, Entry(database, 1), AclVerb.Read), Is.True, "and every other object answers");
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_version_brought_back_that_the_newest_version_or_a_ledger_names_is_out_of_force(bool trimmed)
        {
            // A wider version of an object, replaced by a narrower version, comes back with no
            // deletion record, as a merge from a copy that held it brings it: named by the newest
            // version's `after` untrimmed, and by a ledger alone trimmed.
            using (var database = TemporaryDatabase.New())
            {
                var entries = Filled(database.Database);
                var store = new KdbxStore(database.Database, GateVersion.Current, null, entry => null);
                StoreSeeds.Authority(store);
                byte[] key;
                using (var reading = store.Read())
                {
                    key = (byte[])reading.InForce.Key.Bytes.Clone();
                }

                var root = Hex.Of(database.Database.RootGroup.Uuid.UuidBytes);
                var objectText = ObjectOf(entries[0]);
                var wider = RenewedShapes.RuleVersionOf(key, objectText, "row:CRUSDLAP");
                Written(store, key, wider, RenewedShapes.RuleVersionOf(key, StoreComposer.RowObject(root, RenewedShapes.Profile), "row:R"));

                var narrower = StoreRecord.Compose(key, "version", new Dictionary<string, string>
                {
                    { "after", trimmed ? string.Empty : wider.Hex },
                    { "doc", "off:R" },
                    { "object", objectText },
                });
                if (trimmed)
                {
                    Written(store, key, narrower, StoreRecord.Compose(
                        key, StoreKinds.Replaced, new Dictionary<string, string>(StringComparer.Ordinal), names: new[] { wider.Hex }));
                }
                else
                {
                    Written(store, key, narrower);
                }

                var group = database.Database.RootGroup.FindEntry(new PwUuid(StoreComposer.BytesOf(narrower.Hex)), true).ParentGroup;
                Assert.That(database.Database.RootGroup.FindEntry(new PwUuid(StoreComposer.BytesOf(wider.Hex)), true), Is.Null, "the write deleted the wider version");
                foreach (var deleted in database.Database.DeletedObjects.Where(deleted => deleted.Uuid.ToHexString().Equals(wider.Hex, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    database.Database.DeletedObjects.Remove(deleted);
                }

                group.AddEntry(KeePassGate.Bridge.StoreEntries.Of(wider), true);

                using (var reading = store.Read())
                {
                    Assert.That(reading.IsWhole, Is.True, reading.Reason);
                    Assert.That(reading.InForce.VersionsOf(objectText).Select(version => version.Id), Is.EqualTo(new[] { narrower.Hex }), "the narrower version stands alone");
                    Assert.That(reading.InForce.LostOf(objectText), Is.Empty);
                }

                Assert.That(Permits(database.Database, entries[0], AclVerb.Read), Is.True);
                Assert.That(Permits(database.Database, entries[0], AclVerb.Update), Is.False, "nothing of the wider version arrives");
            }
        }

        /// <summary>The database filled and the shape composed into its store, trimmed or not.</summary>
        private static KdbxStore Shaped(PwDatabase database, bool trimmed)
        {
            var entries = Filled(database);
            var store = new KdbxStore(database, GateVersion.Current, null, entry => null);
            StoreSeeds.Authority(store);
            byte[] key;
            using (var reading = store.Read())
            {
                key = (byte[])reading.InForce.Key.Bytes.Clone();
            }

            RenewedShapes.Compose(database, store, key, entries, Standing, Renewals, trimmed);
            return store;
        }

        /// <summary>Entries under the root, the root and each entry given an identifier counted out, the same in every database.</summary>
        private static List<PwEntry> Filled(PwDatabase database)
        {
            // No recycle bin, which the store's Create would make under an identifier of its own
            // drawing, `STORE.md` §619.
            database.RecycleBinEnabled = false;
            var root = new byte[16];
            root[0] = 0x6b;
            root[1] = 0x70;
            root[2] = 0x67;
            root[3] = 0x67;
            database.RootGroup.Uuid = new PwUuid(root);

            var made = new List<PwEntry>();
            for (var index = 0; index < Entries; index++)
            {
                var entry = new PwEntry(true, true);
                var identifier = new byte[16];
                identifier[0] = 0x6b;
                identifier[1] = 0x70;
                identifier[2] = 0x67;
                identifier[3] = 0x65;
                identifier[15] = (byte)index;
                entry.Uuid = new PwUuid(identifier);
                entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "an invented service " + index));
                database.RootGroup.AddEntry(entry, true);
                made.Add(entry);
            }

            return made;
        }

        private static PwEntry Entry(PwDatabase database, int index)
        {
            return database.RootGroup.Entries.Where(entry => entry.Strings.ReadSafe(PwDefs.TitleField) == "an invented service " + index).Single();
        }

        private static string ObjectOf(PwEntry entry)
        {
            return StoreComposer.RowObject(Hex.Of(entry.Uuid.UuidBytes), RenewedShapes.Profile);
        }

        /// <summary>
        /// Both stores whole, holding the same objects, each with a single standing version of the
        /// same text and nothing lost, and every entry answered alike; the newest version of each
        /// object trimmed naming at most so many, and untrimmed so many.
        /// </summary>
        private static void Alike(PwDatabase untrimmed, KdbxStore plain, PwDatabase trimmed, KdbxStore cut, int trimmedNames, int untrimmedNames)
        {
            using (var first = plain.Read())
            using (var second = cut.Read())
            {
                Assert.That(first.IsWhole, Is.True, first.Reason);
                Assert.That(second.IsWhole, Is.True, second.Reason);
                Assert.That(second.InForce.Objects, Is.EquivalentTo(first.InForce.Objects), "the same objects");
                foreach (var objectText in first.InForce.Objects)
                {
                    var standing = first.InForce.VersionsOf(objectText);
                    var trimmedStanding = second.InForce.VersionsOf(objectText);
                    Assert.That(standing, Has.Count.EqualTo(1), objectText);
                    Assert.That(trimmedStanding, Has.Count.EqualTo(1), objectText);
                    Assert.That(trimmedStanding[0].Members["doc"], Is.EqualTo(standing[0].Members["doc"]), objectText);
                    Assert.That(first.InForce.LostOf(objectText), Is.Empty, objectText);
                    Assert.That(second.InForce.LostOf(objectText), Is.Empty, objectText);
                    if (objectText.StartsWith("rule:" + Hex.Of(untrimmed.RootGroup.Uuid.UuidBytes), StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Assert.That(trimmedStanding[0].Named.Count, Is.LessThanOrEqualTo(trimmedNames), objectText);
                    Assert.That(standing[0].Named.Count, Is.EqualTo(untrimmedNames), objectText);
                }
            }

            for (var index = 0; index < Entries; index++)
            {
                foreach (var verb in new[] { AclVerb.Read, AclVerb.Update })
                {
                    Assert.That(
                        Permits(trimmed, Entry(trimmed, index), verb),
                        Is.EqualTo(Permits(untrimmed, Entry(untrimmed, index), verb)),
                        "entry " + index + ", " + AclVerbs.Write(verb));
                }
            }

            Assert.That(Permits(trimmed, Entry(trimmed, 0), AclVerb.Read), Is.True, "the versions let the root's rule through");
        }

        /// <summary>An OK at the root group's dialog setting the profile's row to these letters, applied.</summary>
        private static void Ok(PwDatabase database, KdbxStore store, string letters)
        {
            var root = Hex.Of(database.RootGroup.Uuid.UuidBytes);
            RuleChanges changes;
            using (var reading = store.Read())
            {
                var rules = StoredRules.Of(reading);
                var below = rules.Below(root, new DatabaseNodes(database).Tree(reading, rules, database.RootGroup));
                changes = new RuleChanges(
                    new[] { new RowChange(RowChangeKind.Set, RenewedShapes.Profile, Rules.Letters(letters), null, rules.At(root), below) }, null);
            }

            using (var reading = store.ForWrite())
            {
                var act = RuleActs.Of(reading, root, null, rules => new DatabaseNodes(database).Tree(reading, rules, database.RootGroup), changes, out var left);
                Assert.That(left, Is.Empty);
                try
                {
                    var staged = store.Stage(reading, new[] { act });
                    Assert.That(staged.Refused ?? staged.Held, Is.Null);
                    staged.Apply();
                }
                finally
                {
                    act.Forget();
                }
            }
        }

        private static void Written(KdbxStore store, byte[] key, params StoreRecord[] records)
        {
            var written = store.Write(new[] { new StoreAct("versions", key, StoreFormat.KeyName(key), records, null) });
            Assert.That(written.Taken, Is.True, written.Reason);
        }

        private static bool Permits(PwDatabase database, PwEntry entry, AclVerb verb)
        {
            using (var readings = new StoreReadings(database, CurrentThread.Instance, null))
            {
                return AclResolver.Permits(
                    KdbxNodes.Of(entry, CurrentThread.Instance, () => readings.Rules(database, database.RootGroup)), new[] { RenewedShapes.Profile }, verb);
            }
        }
    }
}
