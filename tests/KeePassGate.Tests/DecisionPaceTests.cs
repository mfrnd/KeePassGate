using System;
using System.Collections.Generic;
using KeePassGate.Acl;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Pipeline;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// How fast one client's decisions are written down, which is how fast it can roll the audit.
    /// </summary>
    /// <remarks>
    /// Driven by a clock and a wait of the test's own, so nothing here sleeps: a wait is recorded
    /// and the clock is moved by it, which is what a real one would have done.
    /// </remarks>
    [TestFixture]
    public sealed class DecisionPaceTests
    {
        private TimeSpan _now;
        private List<TimeSpan> _waits;
        private DecisionPace _pace;

        [SetUp]
        public void SetUp()
        {
            _now = TimeSpan.FromMinutes(1);
            _waits = new List<TimeSpan>();
            _pace = new DecisionPace(() => _now, owed =>
            {
                _waits.Add(owed);
                _now += owed;
            });
        }

        [Test]
        public void A_burst_is_written_down_without_waiting()
        {
            Take("a client", DecisionPace.Burst);

            Assert.That(_waits, Is.Empty);
        }

        [Test]
        public void Past_the_burst_a_client_is_held_to_the_rate()
        {
            Take("a client", DecisionPace.Burst + 50);

            Assert.That(_waits, Has.Count.EqualTo(50));
            Assert.That(_now - TimeSpan.FromMinutes(1),
                Is.EqualTo(TimeSpan.FromSeconds(50.0 / DecisionPace.PerSecond)).Within(TimeSpan.FromMilliseconds(1)),
                "fifty decisions past the burst cost what fifty turns at the rate cost");
        }

        [Test]
        public void One_client_spending_its_allowance_leaves_another_alone()
        {
            Take("a flood", DecisionPace.Burst + 50);
            _waits.Clear();

            Take("somebody else", 10);

            Assert.That(_waits, Is.Empty);
        }

        [Test]
        public void An_allowance_comes_back_with_time()
        {
            Take("a client", DecisionPace.Burst);
            _now += TimeSpan.FromSeconds(10);

            Take("a client", 10 * DecisionPace.PerSecond);

            Assert.That(_waits, Is.Empty);
        }

        [Test]
        public void Every_decision_the_access_check_writes_down_is_paced()
        {
            var audit = new RecordingAudit();
            var check = new AccessCheck(audit, null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");
            var client = Client("reader");

            for (var i = 0; i < DecisionPace.Burst + 3; i++)
            {
                check.Decide(client, "readEntry", AclVerb.Read, AclReach.Fields, i % 2 == 0 ? entry : null);
            }

            Assert.That(_waits, Has.Count.EqualTo(3), "a permitted read and an absent node alike");
            Assert.That(audit.Entries, Has.Count.EqualTo(DecisionPace.Burst + 3), "and none is dropped");
        }

        [Test]
        public void A_paced_line_is_stamped_when_it_was_decided_rather_than_when_its_wait_ended()
        {
            // `at` is when the rules answered. Read after the wait, a paced client's lines were
            // stamped up to seconds late, and a paced client is the client they are read about.
            var audit = new RecordingAudit();
            var started = new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);
            var check = new AccessCheck(audit, () => started + _now, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");

            // A client that has renewed, so that its certificate's key and its client key differ
            // and the refused renewal waits only if it is counted by the client.
            var client = Renewed("reader");
            Assume.That(client.AdmissionKey, Is.Not.EqualTo(client.ClientKey), "two keys");

            for (var i = 0; i < DecisionPace.Burst; i++)
            {
                check.Decide(client, "readEntry", AclVerb.Read, AclReach.Fields, entry);
            }

            var decided = started + _now;
            check.Decide(client, "readEntry", AclVerb.Read, AclReach.Fields, entry);
            Assume.That(_waits, Has.Count.EqualTo(1), "the decision past the burst waited");

            var refused = started + _now;
            check.Admissions.RenewalRefusedWithoutAsking(
                "d1e2f3", client.AdmissionKey, client.ClientKey, RenewalRefusal.Forever());
            Assert.That(_waits, Has.Count.EqualTo(2), "and so did the refused renewal, on the client's allowance");

            var lines = audit.Entries;
            Assert.That(lines[lines.Count - 2].At, Is.EqualTo(decided));
            Assert.That(lines[lines.Count - 1].At, Is.EqualTo(refused));
        }

        [Test]
        public void Nothing_is_paced_for_an_audit_that_keeps_nothing()
        {
            // The pace keeps a client from rolling a bounded file away, and a machine where no
            // audit file could be named has none: a client held to it there is slowed for nothing.
            var check = new AccessCheck(new JsonLinesAudit(null, null), null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");
            var client = Client("reader");

            for (var i = 0; i < DecisionPace.Burst + 3; i++)
            {
                check.Decide(client, "readEntry", AclVerb.Read, AclReach.Fields, entry);
            }

            check.Admissions.RenewalRefusedWithoutAsking(
                "d1e2f3", client.AdmissionKey, client.ClientKey, RenewalRefusal.Forever());
            check.Admissions.TakeTurn(client.ClientKey);

            Assert.That(_waits, Is.Empty);
        }

        [Test]
        public void A_charge_takes_the_turn_a_refusal_takes_and_writes_nothing()
        {
            // For a case answered as a refusal is, where only the refusal writes a line: the
            // turn is the same and the file holds only what was decided.
            var audit = new RecordingAudit();
            var check = new AccessCheck(audit, null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");
            var client = Client("reader");
            Take(client.ClientKey, DecisionPace.Burst);

            var paced = new DecisionLines();
            Assert.That(check.Reaches(client, "readField", AclVerb.Read, AclReach.Protected, entry, null, paced, false), Is.False);
            check.Write(paced);
            Assert.That(_waits, Has.Count.EqualTo(1), "the turn the refusal's line takes");
            Assert.That(audit.Entries, Is.Empty, "and no line for a refusal that was never made");

            var written = new DecisionLines();
            Assert.That(check.Reaches(client, "readField", AclVerb.Read, AclReach.Protected, entry, null, written, true), Is.False);
            check.Write(written);
            Assert.That(_waits, Has.Count.EqualTo(2), "the refusal itself takes the same turn");
            Assert.That(audit.Entries, Has.Count.EqualTo(1));
        }

        [Test]
        public void A_charge_where_the_rules_reach_takes_no_turn()
        {
            var audit = new RecordingAudit();
            var check = new AccessCheck(audit, null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read, AclVerb.Protected).Child("an entry");
            var client = Client("reader");
            var lines = new DecisionLines();
            Take(client.ClientKey, DecisionPace.Burst);

            Assert.That(check.Reaches(client, "readField", AclVerb.Read, AclReach.Protected, entry, null, lines, false), Is.True);
            check.Write(lines);
            Assert.That(_waits, Is.Empty);
            Assert.That(audit.Entries, Is.Empty);
        }

        [Test]
        public void A_kept_charge_is_paid_where_the_kept_lines_are_written()
        {
            // Kept beside the request's decision, as a refusal's line is kept, and paid only once
            // the lines are written on the caller's own connection, in the place the refusal's
            // line would have had.
            var audit = new RecordingAudit();
            var check = new AccessCheck(audit, null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");
            var client = Client("reader");
            var lines = new DecisionLines();
            Take(client.ClientKey, DecisionPace.Burst);

            check.Decide(client, "readEntry", AclVerb.Read, AclReach.Fields, entry, null, lines);
            Assert.That(check.Reaches(client, "readEntry", AclVerb.Read, AclReach.Protected, entry, null, lines, false), Is.False);
            Assert.That(_waits, Is.Empty, "nothing is paid where the request is decided");

            check.Write(lines);

            Assert.That(_waits, Has.Count.EqualTo(2), "the decision's turn and the charged turn");
            Assert.That(audit.Entries, Has.Count.EqualTo(1), "and only the decision is written");
            Assert.That(audit.Entries[0].Permitted, Is.True);
        }

        [Test]
        public void A_charge_for_an_audit_that_keeps_nothing_takes_no_turn()
        {
            var check = new AccessCheck(new JsonLinesAudit(null, null), null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");
            var client = Client("reader");
            var lines = new DecisionLines();
            Take(client.ClientKey, DecisionPace.Burst);

            Assert.That(check.Reaches(client, "readField", AclVerb.Read, AclReach.Protected, entry, null, lines, false), Is.False);
            check.Write(lines);
            Assert.That(_waits, Is.Empty);
        }

        [Test]
        public void A_charge_with_no_lines_to_keep_it_in_is_a_defect()
        {
            // Paid only where kept lines are written, so a charge with nowhere to be kept would
            // go unpaid, and the two cases would no longer be paced alike.
            var check = new AccessCheck(new RecordingAudit(), null, _pace);
            var entry = TestNode.Root("root").Granting("reader", AclVerb.Read).Child("an entry");

            Assert.Throws<ArgumentNullException>(() =>
                check.Reaches(Client("reader"), "readField", AclVerb.Read, AclReach.Protected, entry, null, null, false));
        }

        [Test]
        public void A_decision_with_no_key_is_not_paced()
        {
            Take(null, DecisionPace.Burst + 5);

            Assert.That(_waits, Is.Empty);
        }

        private void Take(string clientKey, int times)
        {
            for (var i = 0; i < times; i++)
            {
                _pace.Take(clientKey);
            }
        }

        private static ClientIdentity Client(params string[] profiles)
        {
            using (var authority = TestAuthority.New())
            using (var certificate = authority.IssueClient("agent-fictitious"))
            {
                return ClientIdentity.Paired("d1e2f3", certificate, CertificateDigest.ClientKeyOf(certificate), profiles);
            }
        }

        /// <summary>
        /// A certificate a client renewed into, on a record carrying the client key of the
        /// certificate it paired with.
        /// </summary>
        private static ClientIdentity Renewed(params string[] profiles)
        {
            var paired = Client(profiles);

            using (var authority = TestAuthority.New())
            using (var certificate = authority.IssueClient("agent-fictitious"))
            {
                return ClientIdentity.Paired("d1e2f3", certificate, paired.ClientKey, profiles);
            }
        }
    }
}
