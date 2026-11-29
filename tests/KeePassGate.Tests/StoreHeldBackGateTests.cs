using System.Linq;
using KeePassGate.Audit;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// A database whose store holds the gate back, over a real socket and a real handshake,
    /// `STORE.md` §656.
    /// </summary>
    /// <remarks>
    /// Answered with the served authority's own host certificate, before a route is chosen and
    /// with nothing of the request read, in the body's `error` and in `KPG-Unavailable`, as
    /// `undecided` is.
    /// </remarks>
    [TestFixture]
    public sealed class StoreHeldBackGateTests
    {
        private TestAuthority _authority;
        private RecordingGateLog _log;
        private GateListener _listener;
        private CountingHandler _handler;

        [SetUp]
        public void SetUp()
        {
            _authority = TestAuthority.New();
            _log = new RecordingGateLog();
            _handler = new CountingHandler();
            _listener = new GateListener(
                new GateOptions { Port = 0 },
                new GateResolver(new FakeGateTargets(_authority), _log),
                _handler,
                _log);

            Assert.That(_listener.Start(), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            _listener.Dispose();
            _authority.Dispose();
        }

        [TestCase("stopped", "GET")]
        [TestCase("stopped", "HEAD")]
        [TestCase("split", "GET")]
        [TestCase("outdated", "HEAD")]
        [TestCase("lost", "GET")]
        [TestCase("lost", "HEAD")]
        public void A_request_is_answered_the_store_s_word_before_a_route_is_chosen(string word, string method)
        {
            _authority.Unavailable = word;

            using (var certificate = _authority.IssueAdmittedClient("reader"))
            {
                var reply = GateClient.Send(
                    _listener.Port,
                    _authority.NewName(),
                    certificate,
                    method + " /entries HTTP/1.1\r\nHost: gate\r\n\r\n");

                Assert.That(reply.Status, Is.EqualTo(503), reply.Failure);
                Assert.That(reply.Raw, Does.Contain(HttpResponse.UnavailableField + ": " + word + "\r\n"));
                if (method == "GET")
                {
                    Assert.That(reply.Body, Does.Contain("\"" + word + "\""));
                }

                Assert.That(_handler.Calls, Is.Zero, "no route was chosen and nothing of the request was read");
            }
        }

        [TestCase("DELETE", "/gate/certificate", "", 503)]
        [TestCase("POST", "/gate/renew", "{}", 503)]
        [TestCase("GET", "/gate/whoami", "", 200)]
        [TestCase("HEAD", "/gate/whoami", "", 200)]
        public void A_frozen_store_answers_a_client_s_write_into_it_frozen_and_serves_the_rest(string method, string path, string body, int status)
        {
            // `STORE.md` §656: a frozen store holds no connection back, and the router answers
            // `frozen` to an operation through which a client writes into the store, under the
            // served authority's own host certificate, in the body's `error` and in
            // `KPG-Unavailable`.
            _authority.IsFrozen = true;
            var renewal = new RenewalHandler(FakeRenewalApproval.Approving(), new SessionRefusals(), null, _log);
            using (var listener = new GateListener(
                       new GateOptions { Port = 0 },
                       new GateResolver(new FakeGateTargets(_authority), _log),
                       GateOperations.Router("9.9.9", null, renewal, new AccessCheck(NullGateAudit.Instance)),
                       _log))
            using (var certificate = _authority.IssueAdmittedClient("reader"))
            {
                Assert.That(listener.Start(), Is.True);

                var headers = body.Length == 0
                    ? string.Empty
                    : "Content-Type: application/json\r\nContent-Length: " + body.Length + "\r\n";
                var reply = GateClient.Send(
                    listener.Port,
                    _authority.NewName(),
                    certificate,
                    method + " " + path + " HTTP/1.1\r\nHost: gate\r\n" + headers + "\r\n" + body);

                Assert.That(reply.Status, Is.EqualTo(status), reply.Failure ?? reply.Body);
                if (status == 503)
                {
                    Assert.That(reply.Raw, Does.Contain(HttpResponse.UnavailableField + ": frozen\r\n"));
                    Assert.That(reply.Body, Does.Contain("\"frozen\""));
                    Assert.That(
                        _log.Entries.Select(entry => entry.Message),
                        Has.Some.EndsWith(" was answered frozen, since the store has no room for its next write and a compaction gives it none"),
                        "the log names what frozen means");
                }
                else
                {
                    Assert.That(reply.Raw, Does.Not.Contain(HttpResponse.UnavailableField));
                }
            }
        }

        private sealed class CountingHandler : IGateHandler
        {
            public int Calls { get; private set; }

            public void Handle(IGateContext context)
            {
                Calls++;
                context.Respond(200, "{}");
            }
        }
    }
}
