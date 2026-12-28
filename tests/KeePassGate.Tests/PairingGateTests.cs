using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Sockets;
using System.Security.Authentication;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// Pairing over a real socket, with real TLS and a client that holds nothing but a token and a
    /// port number.
    /// </summary>
    /// <remarks>
    /// The one test worth the whole fixture is the one that pairs and then uses what it was given.
    /// Everything else in this suite proves a piece; that one proves the piece fit together, from a
    /// name derived from a token in a ClientHello through to a certificate that opens a route on the
    /// very next connection.
    ///
    /// No KeePass and no desktop. The operator is a stand-in and the database is a fake, because
    /// what is being tested here is the protocol. The end to end tier pairs against the real thing.
    /// </remarks>
    [TestFixture]
    public sealed class PairingGateTests
    {
        private TestAuthority _target;
        private FakeGateTargets _targets;
        private InvitationBook _book;
        private AgreeableOperator _operator;
        private RecordingGateLog _log;
        private GateListener _listener;
        private Invitation _invitation;

        [SetUp]
        public void SetUp()
        {
            _target = TestAuthority.New();
            _targets = new FakeGateTargets(_target);
            _log = new RecordingGateLog();
            _book = new InvitationBook(TimeSpan.FromMinutes(10), null, _log);
            _operator = new AgreeableOperator();

            _listener = new GateListener(
                new GateOptions { Port = 0 },
                new GateResolver(_targets, _book, _log),
                GateOperations.Router("9.9.9", new PairingHandler(_book, _operator, null, _log)),
                _log);

            Assert.That(_listener.Start(), Is.True, "the listener did not start");

            _invitation = _book.Invite(_target.DatabaseId);
        }

        [TearDown]
        public void TearDown()
        {
            _listener.Dispose();
            _book.Dispose();
            _target.Dispose();

            foreach (var entry in _log.Entries)
            {
                TestContext.Out.WriteLine(entry.ToString());
            }
        }

        [Test]
        public void The_server_proves_itself_to_a_client_that_has_no_anchor_yet()
        {
            // The hello reaching the pairing routes at all, with the token and nothing else, is
            // where this starts.
            var reply = NewClient().Hello();

            Assert.That(reply.Answered, Is.True, reply.Failure);
            Assert.That(reply.Status, Is.EqualTo(200), reply.Body);
            Assert.That(reply.ServerProved, Is.True,
                "without this a client would accept whatever certificate arrived");
        }

        [Test]
        public void A_client_pairs_and_the_certificate_it_is_given_works_at_once()
        {
            var client = NewClient();

            Assert.That(
                client.Hello().ServerProved, Is.True, "the gate did not prove the invitation");
            var paired = client.Request("agent-fictitious", "ops");

            Assert.That(paired.Status, Is.EqualTo(200), paired.Failure ?? paired.Body);

            // The name is built from the gate key it was just handed, and the certificate is the
            // one it was just issued. Nothing else was arranged in between.
            var reply = GateClient.Get(
                _listener.Port, SniName.For(client.GateKey), client.Identity, GateOperations.StatusPath);

            Assert.That(reply.Answered, Is.True, reply.Failure);
            Assert.That(reply.Status, Is.EqualTo(200), reply.Body);
            Assert.That(reply.Body, Does.Contain("\"ok\":true"));
        }

        [Test]
        public void An_invitation_reaches_pairing_and_nothing_else()
        {
            byte[] nonce;
            var name = NewClient().NewName(out nonce);

            var reply = GateClient.Get(_listener.Port, name, null, GateOperations.StatusPath);

            Assert.That(reply.Status, Is.EqualTo(401),
                "an invitation is not an identity, so it opens no route that needs one");
        }

        [Test]
        public void A_paired_connection_does_not_find_the_pairing_routes()
        {
            using (var certificate = _target.IssueAdmittedClient())
            {
                var reply = GateClient.Send(
                    _listener.Port,
                    _target.NewName(),
                    certificate,
                    "POST " + GateOperations.PathOf(GateOperations.PairHello) + " HTTP/1.1\r\nHost: x\r\nContent-Length: 2\r\n\r\n{}");

                Assert.That(reply.Status, Is.EqualTo(404));
            }
        }

        [Test]
        public void An_admitted_certificate_on_an_invitation_is_logged_as_the_invitation_it_named()
        {
            // A client can hold both at once, and then it reaches nothing: the router counts it as
            // admitted only while no invitation brought it, and the pairing routes are for clients
            // that are not paired. The operator's log has to show which of the two decided that,
            // and it used to read exactly like an ordinary admitted connection.
            byte[] nonce;
            var name = NewClient().NewName(out nonce);

            using (var certificate = _target.IssueAdmittedClient())
            {
                var reply = GateClient.Get(_listener.Port, name, certificate, GateOperations.StatusPath);

                Assert.That(reply.Status, Is.EqualTo(404),
                    "an admitted certificate on an invitation's name reaches no route at all");
                Assert.That(
                    _log.Entries.Any(e => e.Message.Contains("on invitation " + _invitation.Id)),
                    Is.True, "the connection was logged without the invitation that decided it");
            }
        }

        [Test]
        public void An_invitation_for_a_database_that_is_not_open_is_dropped()
        {
            // Another database is open, so there is something to serve. It is just not this one,
            // and an invitation only ever pairs with the database it was created against.
            using (var elsewhere = TestAuthority.New())
            {
                var client = NewClient();
                _targets.Clear();
                _targets.Add(elsewhere);

                var reply = client.Hello();

                Assert.That(reply.Answered, Is.False);
                Assert.That(_log.Entries.Any(e => e.Message.Contains("named a database that is not open")), Is.True);
            }
        }

        [Test]
        public void A_name_built_from_the_wrong_token_is_dropped()
        {
            var client = new PairingClient(_listener.Port, PairingToken.Encode(PairingToken.New()))
            {
                Timeout = 5000
            };

            Assert.That(client.Hello().Answered, Is.False);
        }

        [Test]
        public void An_operator_who_outlasts_the_ordinary_budget_still_pairs()
        {
            // `PAIRING.md` §303: phase 4 waits on a person rather than on the wire, so the
            // connection is measured against `PairingBudget` from the moment its request is off
            // the wire, which is where phase 4 begins and where every other connection's deadline
            // is dropped. Closing it at the ordinary budget cancels nothing, because the
            // invitation is spent and the record written and saved either way. All that is lost is
            // the answer, which leaves a record on file for a certificate nobody ever received and
            // a client with nothing to try again with.
            //
            // Two seconds is a generous ordinary budget, four times the slowest first handshake and
            // request measured, under half a second in a fresh process with every core busy and
            // coverage collected, and the operator outlasts it by a second.
            var deliberate = FakePairingApproval.Approving("ops");
            deliberate.Thinks = TimeSpan.FromSeconds(3);

            using (var listener = Listening(deliberate, new GateOptions { Port = 0, Budget = TimeSpan.FromSeconds(2) }))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(
                    client.Hello().ServerProved, Is.True, "the gate did not prove the invitation");

                var reply = client.Request("agent-fictitious", "ops");

                Assert.That(reply.Status, Is.EqualTo(200), reply.Failure ?? reply.Body);
                Assert.That(client.Identity, Is.Not.Null,
                    "the certificate is what the connection had to outlive the dialog to hand over");
                Assert.That(deliberate.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_pairing_is_measured_against_the_pairing_budget_once_its_request_is_read()
        {
            // As a renewal is, `RenewalGateTests`, and with that test's numbers: an operator slower
            // than the sum of the waits loses the client its answer.
            var deliberate = FakePairingApproval.Approving("ops");
            deliberate.Thinks = TimeSpan.FromSeconds(3);
            var options = new GateOptions
            {
                Port = 0,
                Budget = TimeSpan.FromSeconds(5),
                PairingBudget = TimeSpan.FromSeconds(1)
            };

            using (var listener = Listening(deliberate, options))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(client.Hello().ServerProved, Is.True);

                var reply = client.Request("agent-fictitious", "ops");

                Assert.That(deliberate.Asked, Is.EqualTo(1));
                Assert.That(reply.Answered, Is.False, reply.ToString());
            }
        }

        [Test]
        public void A_lock_under_the_dialog_leaves_its_connection_to_answer_locked()
        {
            GateListener listener = null;
            var operatorAt = new FakePairingApproval(request =>
            {
                listener.CloseAllButAwaiting("a database was locked");
                return PairingApproval.Locked();
            });

            using (listener = Listening(operatorAt, new GateOptions { Port = 0 }))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(client.Hello().ServerProved, Is.True);

                var reply = client.Request("agent-fictitious", "ops");

                Assert.That(reply.Status, Is.EqualTo(503), reply.ToString());
                Assert.That(reply.Body, Does.Contain("\"" + LockedTarget.Error + "\""));
            }
        }

        [Test]
        public void A_record_whose_save_outlasts_the_pairing_budget_is_still_handed_over()
        {
            // The pairing budget is a sum of waits on a person and on a busy KeePass, and it ends
            // where the record is handed to the writer. A save of the whole database follows. No
            // number bounds it, and the invitation is already spent inside it, so a deadline still
            // running there can only throw away the certificate of a record that lands anyway.
            //
            // The save stands here after the record has landed, which is where the invitation is
            // spent, and outlasts the pairing budget by a second while still answering well
            // inside the thirty the client waits for a read. Ahead of the write the pairing budget
            // covers only a dialog that answers at once and the issuance. The ordinary budget
            // covers the handshakes and is never waited out here, so it is five seconds, ten times
            // the slowest first handshake measured.
            _target.WhenLanded = () => Thread.Sleep(TimeSpan.FromSeconds(2.5));
            var options = new GateOptions
            {
                Port = 0,
                Budget = TimeSpan.FromSeconds(5),
                PairingBudget = TimeSpan.FromSeconds(1.5),
            };

            using (var listener = Listening(FakePairingApproval.Approving("ops"), options))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(
                    client.Hello().ServerProved, Is.True, "the gate did not prove the invitation");

                var reply = client.Request("agent-fictitious", "ops");

                Assert.That(reply.Status, Is.EqualTo(200), reply.Failure ?? reply.Body);
                Assert.That(client.Identity, Is.Not.Null,
                    "the record landed and the invitation is spent, so this was the only copy");
            }
        }

        [Test]
        public void A_connection_stays_open_while_the_operator_answers_a_dialog_shown_again()
        {
            var dialogs = 0;
            var slow = new FakePairingApproval(request =>
            {
                if (Interlocked.Increment(ref dialogs) == 2)
                {
                    Thread.Sleep(TimeSpan.FromSeconds(1));
                }

                return PairingApproval.Approved(request.Profiles);
            });
            _target.BeforeWrite = () =>
            {
                _target.BeforeWrite = null;
                StoreRecords.RemovedApart(_target.Store, "ops");
            };

            using (var listener = Listening(slow, new GateOptions { Port = 0 }))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(client.Hello().ServerProved, Is.True, "the gate did not prove the invitation");

                var reply = client.Request("agent-fictitious", "ops");

                Assert.That(Volatile.Read(ref dialogs), Is.EqualTo(2), "the dialog was shown again");
                Assert.That(reply.Status, Is.EqualTo(200), reply.Failure ?? reply.Body);
                Assert.That(client.Identity, Is.Not.Null);
            }
        }

        [Test]
        public void A_dialog_shown_again_is_bounded_by_the_pairing_budget_as_the_first_dialog_is()
        {
            // The deadline is dropped where the first approval is handed to the writer. That write
            // finds the approval stale, and the dialog the request puts to the operator again takes
            // the deadline up again, to the end of the pairing budget counted from the request, so
            // that the listener bounds it as it bounds the first dialog. Here the dialog shown again
            // stands until the client has its answer, so the connection has to be closed while the
            // operator is still being asked.
            //
            // Judged by what came first and not by the clock, since a machine that stands still for
            // seconds would break a bound on time. With nothing to bound it, the dialog is approved
            // after twenty seconds, inside the thirty the client waits for a read and the ninety of
            // the ordinary budget.
            var dialogs = 0;
            var approved = false;
            var answered = new TaskCompletionSource<bool>();
            var slow = new FakePairingApproval(request =>
            {
                if (Interlocked.Increment(ref dialogs) == 2)
                {
                    Volatile.Write(ref approved, !answered.Task.Wait(TimeSpan.FromSeconds(20)));
                }

                return PairingApproval.Approved(request.Profiles);
            });
            _target.BeforeWrite = () =>
            {
                _target.BeforeWrite = null;
                StoreRecords.RemovedApart(_target.Store, "ops");
            };
            var options = new GateOptions
            {
                Port = 0,
                PairingBudget = TimeSpan.FromSeconds(4),
            };

            using (var listener = Listening(slow, options))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(
                    client.Hello().ServerProved, Is.True, "the gate did not prove the invitation");

                var reply = client.Request("agent-fictitious", "ops");
                answered.SetResult(true);

                Assert.That(() => Volatile.Read(ref dialogs), Is.EqualTo(2).After(5000, 10), "the dialog was shown again");
                Assert.That(reply.Status, Is.Not.EqualTo(200), reply.Body);
                Assert.That(client.Identity, Is.Null);
                Assert.That(Volatile.Read(ref approved), Is.False,
                    "closed at the end of the pairing budget, not once the dialog was answered");
            }
        }

        [Test]
        public void An_invitation_named_and_no_request_made_is_worth_the_ordinary_budget_and_no_more()
        {
            // The longer budget is for a connection that is about to wait on a person, and a
            // connection that has made no request waits on nobody. Granted on the name instead,
            // one invitation buys every connection slot for six minutes each, held by a peer that
            // feeds the gate a byte at a time: the harm the locked case is guarded against,
            // against a database that was open.
            //
            // The ordinary budget is a generous two seconds, because the handshake is inside it:
            // four times the slowest first handshake measured, under half a second in a fresh
            // process with every core busy and coverage collected. The pairing budget is a minute.
            var options = new GateOptions
            {
                Port = 0,
                Budget = TimeSpan.FromSeconds(2),
                PairingBudget = TimeSpan.FromSeconds(60),
            };

            using (var listener = Listening(_operator, options))
            {
                byte[] nonce;
                var name = new PairingClient(listener.Port, _invitation.Text).NewName(out nonce);

                // A real handshake under the invitation's name, so the gate has resolved it and is
                // waiting for a request, and then a head a byte at a time, padded to take a minute.
                // Every read is satisfied well inside the read timeout, so nothing but a deadline
                // can end this, and which deadline it is is what the clock reports.
                var spent = Stopwatch.StartNew();

                using (var tcp = new TcpClient())
                {
                    tcp.Connect("127.0.0.1", listener.Port);
                    tcp.ReceiveTimeout = 60000;

                    using (var tls = new SslStream(
                        tcp.GetStream(), false, delegate { return true; }, delegate { return null; }))
                    {
                        tls.AuthenticateAsClient(name, null, SslProtocols.Tls13, false);

                        var head = Encoding.ASCII.GetBytes(
                            "POST " + GateOperations.PathOf(GateOperations.PairHello) + " HTTP/1.1\r\nHost: x\r\n" +
                            "X-Padding: " + new string('a', 190) + "\r\n\r\n");

                        try
                        {
                            foreach (var b in head)
                            {
                                tls.Write(new[] { b }, 0, 1);
                                tls.Flush();
                                Thread.Sleep(250);
                            }
                        }
                        catch (IOException)
                        {
                            // The write is what fails when the gate gives up on it, which is the
                            // outcome being timed.
                        }
                    }
                }

                spent.Stop();

                Assert.That(spent.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)),
                    "a connection that named an invitation and completed no request kept its slot " +
                    "for the budget that waits on a person");
            }
        }

        [Test]
        public void The_operator_is_told_where_the_request_came_from()
        {
            // The address the dialog shows is the socket's own, which only a test over a real
            // connection can see.
            var operatorAt = FakePairingApproval.Approving("ops");

            using (var listener = Listening(operatorAt))
            {
                var client = new PairingClient(listener.Port, _invitation.Text);
                Assert.That(
                    client.Hello().ServerProved, Is.True, "the gate did not prove the invitation");
                client.Request("agent-fictitious", "ops");

                Assert.That(operatorAt.Asked, Is.EqualTo(1));
                Assert.That(operatorAt.LastRequest.Peer, Does.StartWith("127.0.0.1:"));
            }
        }

        [Test]
        public void Two_exchanges_interleaved_leave_neither_of_them_able_to_finish()
        {
            // An invitation carries one exchange at a time, so a second hello takes the first one's
            // challenge away. Two callers racing therefore get nothing rather than one of them
            // getting something the other proved for.
            var first = NewClient();
            var second = NewClient();

            Assert.That(
                first.Hello().ServerProved, Is.True, "the gate did not prove the invitation");
            Assert.That(
                second.Hello().ServerProved, Is.True, "the gate did not prove the invitation");

            var one = first.Request("agent-one");
            var two = second.Request("agent-two");

            Assert.That(one.Status, Is.Not.EqualTo(200), one.ToString());
            Assert.That(two.Status, Is.Not.EqualTo(200), two.ToString());
            Assert.That(_operator.Asked, Is.Zero, "nothing got as far as the operator");
            Assert.That(_book.Outstanding().Count, Is.EqualTo(1),
                "and nothing was spent, so the invitee can simply try again");

            second.Hello();
            var again = second.Request("agent-two");

            Assert.That(again.Status, Is.EqualTo(200), "and then one of them can start again and pair: " + again);
        }

        private PairingClient NewClient()
        {
            return new PairingClient(_listener.Port, _invitation.Text);
        }

        private GateListener Listening(IPairingApproval approval)
        {
            return Listening(approval, new GateOptions { Port = 0 });
        }

        /// <summary>The same, with limits of a test's own choosing.</summary>
        private GateListener Listening(IPairingApproval approval, GateOptions options)
        {
            var listener = new GateListener(
                options,
                new GateResolver(_targets, _book, _log),
                GateOperations.Router("9.9.9", new PairingHandler(_book, approval, null, _log)),
                _log);

            Assert.That(listener.Start(), Is.True);
            return listener;
        }
    }
}
