using System;
using System.Collections.Generic;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// A locked database: what it still answers with, and what it can no longer do.
    /// </summary>
    /// <remarks>
    /// `PAIRING.md` §308 as tests. The table there is the specification and the assertions
    /// below are one row each: the responder and the gate key stay, the authority key and the
    /// records go, and nothing may be written.
    /// </remarks>
    [TestFixture]
    public sealed class LockedTargetTests
    {
        private TestAuthority _authority;
        private LockedTarget _locked;
        private byte[] _gateKey;

        [SetUp]
        public void SetUp()
        {
            _authority = TestAuthority.New();
            _gateKey = _authority.GateKey;
            _locked = new LockedTarget(_authority.DatabaseId, _gateKey, _authority.Host);
        }

        [TearDown]
        public void TearDown()
        {
            _locked.Dispose();
            _authority.Dispose();
        }

        [Test]
        public void It_is_still_the_same_database_and_still_answers_to_its_name()
        {
            Assert.That(_locked.DatabaseId, Is.EqualTo(_authority.DatabaseId));
            Assert.That(SniName.Matches(SniName.For(_locked.GateKey), _gateKey), Is.True,
                "the gate resolves a name before any TLS work, so dropping the gate key would " +
                "leave the responder sitting unused");
        }

        [Test]
        public void It_has_something_to_complete_a_handshake_with()
        {
            Assert.That(_locked.Host, Is.Not.Null,
                "without a host certificate, a client gets a bare connection failure that it cannot " +
                "distinguish from an attack");
        }

        [Test]
        public void One_caller_giving_it_back_does_not_destroy_it_for_the_next()
        {
            // `Current` hands the same locked target to every connection. It used to be handed out
            // bare, with a one-way dispose behind it, so the first connection to finish zeroed the
            // gate key: every later connection matched its name against 32 zero bytes, resolved
            // nothing, and was dropped without a response. A second database made it worse, because
            // one request to the other database was enough to destroy this one before it answered.
            _locked.Retain();
            _locked.Dispose();

            Assert.That(SniName.Matches(SniName.For(_locked.GateKey), _gateKey), Is.True,
                "the target one caller gave back must still answer for the next");
        }

        [Test]
        public void The_gate_key_goes_when_the_last_caller_gives_it_back()
        {
            _locked.Retain();
            _locked.Dispose();
            _locked.Dispose();

            // The constructor keeps a copy, so the fixture's own array is not the one wiped. The
            // wipe shows in the target instead: it stops answering to the name it was resolving by.
            Assert.That(SniName.Matches(SniName.For(_locked.GateKey), _gateKey), Is.False,
                "the key is what a locked database still holds, so the last release has to wipe it");
        }

        [Test]
        public void It_has_no_authority_at_all()
        {
            // The privilege drop, and the reason every caller is a stranger by construction rather
            // than by a check somebody has to remember to write.
            Assert.That(_locked.Authority, Is.Null);
            Assert.That(_locked.AuthorityKey, Is.Null, "nothing can be issued while there is no authority");
        }

        [Test]
        public void Nobody_is_admitted_while_it_is_locked()
        {
            using (var certificate = _authority.IssueClient("agent-fictitious"))
            {
                _authority.Admit(certificate, "ops");

                Assert.That(_locked.Admission(CertificateDigest.Of(certificate)), Is.Null);
            }
        }

        [Test]
        public void Nothing_may_be_written_to_it()
        {
            using (var certificate = _authority.IssueClient("agent-fictitious"))
            {
                var write = _locked.Admit(AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, _authority.DatabaseId), null, null);

                Assert.That(write.Ok, Is.False);
                Assert.That(write.IsBusy, Is.True, "unlocking is all it takes, so it is worth trying again");
                Assert.That(_locked.AdmissionBlocked, Is.Not.Null);
            }
        }

        [Test]
        public void It_is_a_locked_target()
        {
            Assert.That(_locked, Is.InstanceOf<LockedTarget>());
        }

        [Test]
        public void A_client_certificate_that_would_be_admitted_is_not_even_looked_at()
        {
            using (var certificate = _authority.IssueClient("agent-fictitious"))
            {
                _authority.Admit(certificate, "ops");

                var identity = ClientCredentials.For(certificate, _locked, null);

                Assert.That(identity.IsPaired, Is.False);
                Assert.That(identity.IsLocked, Is.True, "a locked database is not the same as an unknown client");
                Assert.That(identity.Profiles, Is.Empty);
            }
        }

        [Test]
        public void Disposing_it_takes_the_gate_key_with_it()
        {
            var before = _locked.GateKey;
            _locked.Dispose();

            Assert.That(_locked.GateKey, Is.Not.EqualTo(before));
        }

        [Test]
        public void It_is_never_built_without_the_three_things_it_needs()
        {
            Assert.Throws<ArgumentException>(() => new LockedTarget(null, _gateKey, _authority.Host));
            Assert.Throws<ArgumentNullException>(() => new LockedTarget("db", null, _authority.Host));
            Assert.Throws<ArgumentNullException>(() => new LockedTarget("db", _gateKey, null));
        }
    }

    /// <summary>
    /// The transitions themselves: what is dropped, what is kept, and what happens to the
    /// connections that were already being served.
    /// </summary>
    [TestFixture]
    public sealed class LockWatchTests
    {
        private FakeDatabaseEvents _events;
        private List<string> _order;
        private RecordingTargets _targets;
        private RecordingConnections _connections;
        private RecordingScreen _screen;
        private RecordingGateLog _log;
        private GateIncidents _incidents;
        private LockWatch _watch;

        [SetUp]
        public void SetUp()
        {
            _events = new FakeDatabaseEvents();
            _order = new List<string>();
            _targets = new RecordingTargets(_order);
            _connections = new RecordingConnections(_order);
            _screen = new RecordingScreen(_order);
            _log = new RecordingGateLog();
            _incidents = new GateIncidents(_log);
            _watch = new LockWatch(_events, _targets, () => _connections, _log, _incidents, _screen);

            _watch.Start();
        }

        [TearDown]
        public void TearDown()
        {
            _watch.Dispose();
        }

        [Test]
        public void Locking_drops_what_is_privileged_and_closes_every_connection()
        {
            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_targets.Locked, Is.EqualTo(new[] { "C:\\invented\\one.kdbx" }));
            Assert.That(_connections.Closed, Is.EqualTo(1));
        }

        [Test]
        public void A_lock_whose_question_could_not_be_taken_away_still_lets_go_of_the_database()
        {
            // In one step with the question, a failure there skipped letting go of the database: a
            // locked KeePass kept its host key and authority in memory and its connections open, and
            // went on putting pairing requests in front of the operator.
            _screen.Refusal = new NullReferenceException("a defect taking the question away");

            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_targets.Locked, Is.EqualTo(new[] { "C:\\invented\\one.kdbx" }));
            Assert.That(_connections.Closed, Is.EqualTo(1));
            Assert.That(_incidents.Recent, Has.Exactly(1).Contains(nameof(NullReferenceException)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_question_that_could_not_be_taken_away_keeps_no_other_screen_from_being_told(bool locked)
        {
            // The screens are the approval dialog, the approvals held for a retry and the chooser.
            // An approval left held across a lock is written by a retry after the unlock without
            // its dialog.
            var others = new[] { new RecordingScreen(_order), new RecordingScreen(_order) };
            _screen.Refusal = new NullReferenceException("a defect taking the question away");
            IApprovalScreen screens = new ApprovalScreens(_screen, others[0], others[1]);

            Assert.Throws<NullReferenceException>(
                () =>
                {
                    if (locked)
                    {
                        screens.Locked();
                    }
                    else
                    {
                        screens.Closed(new[] { "an authority" });
                    }
                },
                "the exception reaches the lock watch, which counts it");

            foreach (var other in others)
            {
                Assert.That(other.Locked, Is.EqualTo(locked ? 1 : 0));
                Assert.That(other.ClosedFor, Has.Count.EqualTo(locked ? 0 : 1));
            }
        }

        [Test]
        public void A_close_whose_question_could_not_be_taken_away_still_closes_its_connections()
        {
            _screen.Refusal = new NullReferenceException("a defect taking the question away");

            _events.RaiseClosed("C:\\invented\\one.kdbx", false);

            Assert.That(_targets.Forgotten, Is.EqualTo(new[] { "C:\\invented\\one.kdbx" }));
            Assert.That(_connections.ClosedFor, Is.EqualTo(new[] { RecordingTargets.IdOf("C:\\invented\\one.kdbx") }));
            Assert.That(_incidents.Recent, Has.Exactly(1).Contains(nameof(NullReferenceException)));
        }

        [Test]
        public void A_close_that_cannot_name_its_database_lets_every_approval_go()
        {
            // Forgetting it is what answers which authorities went, so when that fails nothing can
            // tell the closed database's approvals from the others, and every approval goes, as a
            // close used to let them all go: an approval held across a close could be written into
            // whatever is opened under that authority next.
            _targets.Throws = new InvalidOperationException("the targets fell over");

            Assert.DoesNotThrow(() => _events.RaiseClosed("C:\\invented\\one.kdbx", false));

            Assert.That(_screen.ClosedFor, Is.EqualTo(new IReadOnlyCollection<string>[] { null }));
            Assert.That(_connections.Closed, Is.Zero, "and nothing names a connection to close");
            Assert.That(_incidents.Count, Is.EqualTo(1));
        }

        [Test]
        public void A_close_of_a_database_nothing_served_closes_nothing()
        {
            _targets.HeldSomething = false;

            _events.RaiseClosed("C:\\invented\\one.kdbx", false);

            Assert.That(_connections.Closed, Is.Zero);
            Assert.That(_screen.ClosedFor.Single(), Is.Empty, "no approval was held for it either");
        }

        [Test]
        public void The_material_goes_before_the_connections_do()
        {
            // Not because a connection could find the material otherwise: a connection in flight
            // holds its own reference whichever runs first, and a connection arriving later finds
            // the database KeePass has already shut. The connections are closed only when the lock
            // let go of something, which only the lock can answer, so it runs first.
            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_order, Is.EqualTo(new[] { "screen", "lock", "close" }));
        }

        [Test]
        public void A_lock_takes_the_question_away_first_and_spares_the_connections_waiting_on_it()
        {
            // A pairing or renewal dialog holds no lock off. Closing its connection left it
            // offering an Approve over a locked database while the client was told nothing; the
            // dialog goes instead, and the connection answers `503 locked` itself.
            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_screen.Locked, Is.EqualTo(1));
            Assert.That(_connections.Spared, Is.EqualTo(1), "those waiting on the operator are spared");
            Assert.That(_connections.Closed, Is.EqualTo(1), "and every other one is closed");
        }

        [Test]
        public void A_lock_of_a_database_nothing_served_still_takes_the_question_away()
        {
            // KeePass locks every open database at once, so a lock of any one is a lock of the
            // database a dialog is about.
            _targets.HeldSomething = false;

            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_screen.Locked, Is.EqualTo(1));
            Assert.That(_connections.Closed, Is.Zero);
        }

        [Test]
        public void An_unlock_and_a_close_end_only_their_own_database_and_lock_nothing()
        {
            // The operator's ruling R1. Both used to close every connection and the close every
            // approval, so unlocking or closing a second database reset the first database's
            // requests, a pairing waiting on its dialog among them, and told an approval held for
            // it that its database was locked.
            _targets.LiftsALock = true;

            _events.RaiseOpened("C:\\invented\\one.kdbx");
            Assert.That(_screen.ClosedFor, Is.Empty, "an unlock lets go of no approval");
            Assert.That(_connections.Spared, Is.Zero, "and spares none of the connections it ends");

            _events.RaiseClosed("C:\\invented\\two.kdbx", false);

            Assert.That(_connections.ClosedFor, Is.EqualTo(new[]
            {
                RecordingTargets.IdOf("C:\\invented\\one.kdbx"), RecordingTargets.IdOf("C:\\invented\\two.kdbx")
            }));
            Assert.That(_connections.Spared, Is.EqualTo(1),
                "a close spares the connections waiting on its operator, the operator's ruling of 2026-11-08");
            Assert.That(_screen.Locked, Is.Zero);
            Assert.That(_screen.ClosedFor.Single(), Is.EqualTo(new[] { RecordingTargets.IdOf("C:\\invented\\two.kdbx") }),
                "a close lets go of its own database's approvals");
        }

        [Test]
        public void A_database_merely_being_opened_closes_nothing()
        {
            // KeePass announces an open and an unlock the same way. A database that was never
            // locked had no responder answering for it, so none of its connections was being told
            // it is locked, and there is no reason to drop somebody's connection.
            //
            // Found by the end to end tier: a KeePass starting with a database on its command line
            // raised this while a client was already connecting, and killed its handshake.
            _targets.LiftsALock = false;

            _events.RaiseOpened("C:\\invented\\one.kdbx");

            Assert.That(_targets.Unlocked, Is.Not.Empty, "it is still served in full");
            Assert.That(_connections.Closed, Is.Zero);
        }

        [Test]
        public void And_the_same_at_an_unlock()
        {
            _targets.LiftsALock = true;

            _events.RaiseOpened("C:\\invented\\one.kdbx");

            Assert.That(_order, Is.EqualTo(new[] { "unlock", "close" }));
        }

        [Test]
        public void Unlocking_serves_it_again_and_closes_its_connections()
        {
            // The ones its responder was answering, so that a client part way through a handshake
            // with the responder connects again rather than being told it is locked.
            _targets.LiftsALock = true;

            _events.RaiseOpened("C:\\invented\\one.kdbx");

            Assert.That(_targets.Unlocked, Is.EqualTo(new[] { "C:\\invented\\one.kdbx" }));
            Assert.That(_connections.ClosedFor, Is.EqualTo(new[] { RecordingTargets.IdOf("C:\\invented\\one.kdbx") }));
        }

        [Test]
        public void Closing_for_real_forgets_it_entirely()
        {
            _events.RaiseClosed("C:\\invented\\one.kdbx", false);

            Assert.That(_targets.Forgotten, Is.EqualTo(new[] { "C:\\invented\\one.kdbx" }));
            Assert.That(_targets.Locked, Is.Empty, "a closed database is not a locked one");
            Assert.That(_connections.ClosedFor, Is.EqualTo(new[] { RecordingTargets.IdOf("C:\\invented\\one.kdbx") }));
        }

        [Test]
        public void A_database_about_to_close_is_read_again_and_nothing_else_happens()
        {
            // The last moment a database can be read, and the lock after it answers out of what
            // was read. A Save As, or an authority created or deleted on the tab, with no
            // connection since, was otherwise invisible to that lock.
            _events.RaiseClosing();

            Assert.That(_targets.Refreshed, Is.EqualTo(1));
            Assert.That(_targets.Locked, Is.Empty, "the close may yet be canceled, so nothing is dropped");
            Assert.That(_connections.Closed, Is.Zero, "and nobody's connection is closed for it");
        }

        [Test]
        public void The_read_before_a_lock_comes_before_the_lock()
        {
            _events.RaiseClosing();
            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_order, Is.EqualTo(new[] { "refresh", "screen", "lock", "close" }));
        }

        [Test]
        public void Nothing_happens_after_the_watch_is_released()
        {
            _watch.Dispose();

            _events.RaiseClosing();
            _events.RaiseClosed("C:\\invented\\one.kdbx", true);
            _events.RaiseOpened("C:\\invented\\one.kdbx");

            Assert.That(_targets.Refreshed, Is.Zero);
            Assert.That(_targets.Locked, Is.Empty);
            Assert.That(_targets.Unlocked, Is.Empty);
        }

        // This runs on KeePass's own thread, from KeePass's own event.
        [TestCase("closed", TestName = "A_target_that_throws_never_reaches_KeePass")]
        [TestCase("closing", TestName = "A_read_before_a_close_that_throws_is_counted_the_same_way")]
        // The other half of the same rule. Both handlers run on KeePass's thread, so both catch
        // everything, and a count nobody can see is not a report.
        [TestCase("opened", TestName = "An_unlock_that_throws_is_counted_the_same_way")]
        public void A_target_that_throws_at_any_event_is_counted_and_never_reaches_KeePass(string raised)
        {
            _targets.Throws = new InvalidOperationException("the targets fell over");
            Action raise;
            switch (raised)
            {
                case "closing":
                    raise = () => _events.RaiseClosing();
                    break;
                case "closed":
                    raise = () => _events.RaiseClosed("C:\\invented\\one.kdbx", true);
                    break;
                default:
                    raise = () => _events.RaiseOpened("C:\\invented\\one.kdbx");
                    break;
            }

            Assert.DoesNotThrow(() => raise());
            Assert.That(_incidents.Count, Is.EqualTo(1), "a catch-all, so it is counted rather than only logged");
            Assert.That(_log.Surprises, Is.Not.Empty);
        }

        [Test]
        public void A_gate_that_cannot_close_its_connections_still_drops_the_material()
        {
            _connections.Throws = new System.IO.IOException("the socket is beyond help");

            Assert.DoesNotThrow(() => _events.RaiseClosed("C:\\invented\\one.kdbx", true));

            Assert.That(_targets.Locked, Is.Not.Empty, "the privileged half is what matters most");
            Assert.That(_log.Errors, Is.Not.Empty, "expected, so an error rather than an incident");
        }

        [Test]
        public void A_plugin_with_no_listener_still_locks()
        {
            using (var watch = new LockWatch(_events, _targets, connections: null, _log))
            {
                watch.Start();
                _events.RaiseClosed("C:\\invented\\two.kdbx", true);

                Assert.That(_targets.Locked, Does.Contain("C:\\invented\\two.kdbx"));
            }
        }

        [Test]
        public void Starting_twice_watches_once()
        {
            _watch.Start();

            _events.RaiseClosed("C:\\invented\\one.kdbx", true);

            Assert.That(_targets.Locked.Count, Is.EqualTo(1));
        }

        [Test]
        public void It_is_never_built_without_what_it_drives()
        {
            Assert.Throws<ArgumentNullException>(() => new LockWatch(null, _targets, _connections, _log));
            Assert.Throws<ArgumentNullException>(() => new LockWatch(_events, null, _connections, _log));
        }

        private sealed class FakeDatabaseEvents : IDatabaseEvents
        {
            public event EventHandler<GateDatabaseEventArgs> Opened;

            public event EventHandler Closing;

            public event EventHandler<GateDatabaseEventArgs> Closed;

            /// <summary>Never raised: the lock watch has nothing to do with a save.</summary>
            public event EventHandler<GateDatabaseEventArgs> Saved
            {
                add { }
                remove { }
            }

            public void RaiseClosing()
            {
                var handler = Closing;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }

            public void RaiseOpened(string path)
            {
                var handler = Opened;
                if (handler != null)
                {
                    handler(this, new GateDatabaseEventArgs(path, false));
                }
            }

            public void RaiseClosed(string path, bool locking)
            {
                var handler = Closed;
                if (handler != null)
                {
                    handler(this, new GateDatabaseEventArgs(path, locking));
                }
            }
        }

        private sealed class RecordingTargets : ILockableTargets
        {
            private readonly List<string> _locked = new List<string>();
            private readonly List<string> _unlocked = new List<string>();
            private readonly List<string> _forgotten = new List<string>();
            private readonly List<string> _order;

            public RecordingTargets(List<string> order)
            {
                _order = order;
            }

            public IReadOnlyList<string> Locked
            {
                get { return _locked; }
            }

            public IReadOnlyList<string> Unlocked
            {
                get { return _unlocked; }
            }

            public IReadOnlyList<string> Forgotten
            {
                get { return _forgotten; }
            }

            public Exception Throws { get; set; }

            public bool Lock(string path)
            {
                _order.Add("lock");
                if (Throws != null)
                {
                    throw Throws;
                }

                _locked.Add(path);
                return HeldSomething;
            }

            /// <summary>Whether the database locking was being served, which is what a test decides here.</summary>
            public bool HeldSomething { get; set; } = true;

            /// <summary>True when a lock was really lifted, which is what a test decides here.</summary>
            public bool LiftsALock { get; set; }

            /// <summary>The authority a test's database at this path is served under.</summary>
            public static string IdOf(string path)
            {
                return "the authority of " + path;
            }

            public IReadOnlyCollection<string> Unlock(string path)
            {
                _order.Add("unlock");
                if (Throws != null)
                {
                    throw Throws;
                }

                _unlocked.Add(path);
                return LiftsALock ? new[] { IdOf(path) } : Array.Empty<string>();
            }

            public IReadOnlyCollection<string> Forget(string path)
            {
                _order.Add("forget");
                if (Throws != null)
                {
                    throw Throws;
                }

                _forgotten.Add(path);
                return HeldSomething ? new[] { IdOf(path) } : Array.Empty<string>();
            }

            public int Refreshed { get; private set; }

            public void Refresh()
            {
                _order.Add("refresh");
                if (Throws != null)
                {
                    throw Throws;
                }

                Refreshed++;
            }
        }

        private sealed class RecordingConnections : IConnections
        {
            private readonly List<string> _order;

            public RecordingConnections(List<string> order)
            {
                _order = order;
            }

            public int Closed { get; private set; }

            public Exception Throws { get; set; }

            /// <summary>
            /// The number of closes that spared the connections waiting on the operator.
            /// </summary>
            public int Spared { get; private set; }

            /// <summary>Every authority a close by authority was for, in order.</summary>
            public List<string> ClosedFor { get; } = new List<string>();

            public int Close(IReadOnlyCollection<string> databaseIds, string why)
            {
                ClosedFor.AddRange(databaseIds);
                return Closing();
            }

            public int CloseButAwaiting(IReadOnlyCollection<string> databaseIds, string why)
            {
                Spared++;
                ClosedFor.AddRange(databaseIds);
                return Closing();
            }

            public int CloseAllButAwaiting(string why)
            {
                Spared++;
                return Closing();
            }

            private int Closing()
            {
                Closed++;
                _order.Add("close");

                if (Throws != null)
                {
                    throw Throws;
                }

                return 0;
            }
        }

        private sealed class RecordingScreen : IApprovalScreen
        {
            private readonly List<string> _order;

            public RecordingScreen(List<string> order)
            {
                _order = order;
            }

            public int Locked { get; private set; }

            /// <summary>
            /// The databases each close let go of, null for a close that named no database.
            /// </summary>
            public List<IReadOnlyCollection<string>> ClosedFor { get; } = new List<IReadOnlyCollection<string>>();

            /// <summary>
            /// The exception thrown when the question is taken away, or null when that succeeds.
            /// </summary>
            public Exception Refusal { get; set; }

            void IApprovalScreen.Locked()
            {
                Locked++;
                _order.Add("screen");
                if (Refusal != null)
                {
                    throw Refusal;
                }
            }

            void IApprovalScreen.Closed(IReadOnlyCollection<string> databaseIds)
            {
                ClosedFor.Add(databaseIds);
                _order.Add("screen closed");
                if (Refusal != null)
                {
                    throw Refusal;
                }
            }
        }
    }
}
