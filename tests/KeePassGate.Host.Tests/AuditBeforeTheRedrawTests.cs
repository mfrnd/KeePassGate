using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassLib;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The audit lines of the writer's own writes, over a store that compacts itself at each of
    /// them: the line of the write, then the line of the compaction, and only then the listeners
    /// and the redraw of KeePass's window, either of which another plugin can make fail.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    public sealed class AuditBeforeTheRedrawTests
    {
        private static readonly string Client = new string('a', 64);

        private TemporaryDatabase _database;
        private IGateStore _store;
        private List<string> _lines;
        private DatabaseWriter _writer;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _store = new KdbxStore(_database.Database, GateVersion.Current, NullGateLog.Instance);
            _lines = new List<string>();
            _writer = new DatabaseWriter(
                CurrentThread.Instance,
                database => database.Save(null),
                (database, lists) => { throw new NullReferenceException("a UIStateUpdated handler's defect"); },
                null,
                NullGateLog.Instance)
            {
                AuthorityKeptAudit = id => _lines.Add("authority " + id),
                KeptAudit = (id, kept) => _lines.Add("store " + kept.Key),
                CompactionAudit = (id, compacted) => _lines.Add("compacted"),
            };
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_certificate_given_up()
        {
            var authority = StoreSeeds.Authority(_store);
            string admitted;
            using (var read = DatabaseAuthority.Of(_database.Database, null).Read())
            using (var certificate = new AuthorityIssuer().IssueClient(read.Material.AuthorityKey, "agent-fictitious", new[] { "ops" }).Read())
            {
                admitted = StoreSeeds.Admit(_store, certificate, DateTimeOffset.UtcNow, "ops").AdmissionKey;
            }

            PastTheLine();

            Assert.Throws<NullReferenceException>(
                () => _writer.GiveUp(_database.Database, admitted, authority, () => _lines.Add("revoked")));

            Assert.That(_lines, Is.EqualTo(new[] { "revoked", "compacted" }));
        }

        [Test]
        public void A_standing_answer_to_a_renewal()
        {
            StoreSeeds.Authority(_store);
            PastTheLine();

            Assert.Throws<NullReferenceException>(() => _writer.AnswerRenewal(
                _database.Database, Client, RenewalRefusal.Forever(), Array.Empty<string>(), () => _lines.Add("refused")));

            Assert.That(_lines, Is.EqualTo(new[] { "refused", "compacted" }));
        }

        [Test]
        public void An_authority_kept()
        {
            var offered = StoreSeeds.Undecided(_store);
            PastTheLine();

            Assert.Throws<NullReferenceException>(() => _writer.Keep(_database.Database, offered[0], offered));

            Assert.That(_lines, Is.EqualTo(new[] { "authority " + offered[0], "compacted" }));
            TheNextWriteIsLetThrough();
        }

        [Test]
        public void A_store_kept()
        {
            StoreSeeds.Authority(_store);
            PastTheLine();
            string own;
            using (var reading = _store.Read())
            {
                own = reading.Standing.Single();
            }

            var foreign = StoreComposer.Key("from outside");
            AuthorityChooserInRealDatabaseTests.Foreign(_database.Database, foreign);

            Assert.Throws<NullReferenceException>(() => _writer.KeepStore(
                _database.Database, own, new[] { own, StoreComposer.KeyName(foreign) }));

            Assert.That(_lines, Is.EqualTo(new[] { "store " + own, "compacted" }));
            TheNextWriteIsLetThrough();
        }

        /// <summary>A summary entry naming more than the line, so that the next write compacts first.</summary>
        private void PastTheLine()
        {
            Live.LiveCompactTests.PastHalf(_database.Database, Live.LiveCompactTests.Seeded);
            _database.Save();
        }

        /// <summary>Asked from another thread, since the writer's lock lets its own thread in again.</summary>
        private void TheNextWriteIsLetThrough()
        {
            Assert.That(Task.Run(() => _writer.Quiet(TimeSpan.Zero)).Result, Is.True, "the writer is still held");
        }
    }
}
