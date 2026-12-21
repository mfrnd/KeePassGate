using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Spec;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The gate over a real socket, with the plugin's own log on storage that does not answer.
    /// </summary>
    /// <remarks>
    /// By default the log is beside the audit, so storage that stops answering holds both. The
    /// audit holds its requests at its bound and relies on the connections past the ceiling being
    /// refused, which the thread accepting them logs, and each connection logs a line as it is
    /// served: a log that held its callers held both behind its file. Alone, because the trace
    /// the log is held in belongs to the process.
    /// </remarks>
    [TestFixture]
    [NonParallelizable]
    public sealed class StalledLogListenerTests
    {
        private TestAuthority _authority;
        private string _directory;
        private string _path;
        private TraceGateLog _log;

        [OneTimeSetUp]
        public void CreateAuthority()
        {
            _authority = TestAuthority.New();
        }

        [OneTimeTearDown]
        public void DisposeAuthority()
        {
            _authority.Dispose();
        }

        [SetUp]
        public void SetUp()
        {
            _directory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Paths.Join(_directory, TraceGateLog.DefaultFileName);
            _log = new TraceGateLog(_path);
        }

        [TearDown]
        public void TearDown()
        {
            // Released here rather than by `IDisposable`, as every fixture releases what it holds.
            _log.Dispose();
            _log.Drain(TimeSpan.FromSeconds(10));
            try
            {
                Directory.Delete(_directory, true);
            }
            catch (IOException)
            {
                // A file still open somewhere as the test ends, in a directory of this test's own.
            }
        }

        /// <summary>The gate, listening, logging to the log the test holds.</summary>
        private GateListener Listening(GateOptions options)
        {
            var listener = new GateListener(
                options, new GateResolver(new FakeGateTargets(_authority), _log), GateOperations.Router("9.9.9"), _log);
            Assert.That(listener.Start(), Is.True, "the listener did not start");

            // Written before the log is held, so that what the listener logged as it started is
            // not what holds it.
            Assert.That(_log.Drain(TimeSpan.FromSeconds(10)), Is.True, "the log wrote what the start logged");
            return listener;
        }

        [Test]
        public void Connections_past_the_ceiling_are_refused_while_the_log_does_not_answer()
        {
            // The accept thread logs the first connection it refuses at the ceiling, and closes it
            // after that. Held on the log there, it accepted nothing more: every connection past
            // the ceiling waited, unaccepted, and nothing was logged.
            var connected = new List<TcpClient>();
            using (var listener = Listening(new GateOptions { Port = 0, MaxConnections = 1 }))
            using (var held = HeldTrace.Stalled(_log, _path))
            {
                try
                {
                    // Served, and silent: the one slot is taken until its budget runs out.
                    connected.Add(Connected(listener.Port));

                    var refused = new[] { Connected(listener.Port), Connected(listener.Port) };
                    connected.AddRange(refused);

                    foreach (var client in refused)
                    {
                        Assert.That(Closed(client), Is.True,
                            "a connection past the ceiling was left waiting behind the log rather than refused");
                    }
                }
                finally
                {
                    held.Release.Set();
                    foreach (var client in connected)
                    {
                        client.Close();
                    }
                }
            }

            // Nothing else was logged meanwhile, so the queue kept the refusal's line, and the
            // file has it once the storage answers.
            Assert.That(_log.Drain(TimeSpan.FromSeconds(10)), Is.True, "and once it answers, the log is written");
            Assert.That(File.ReadAllText(_path), Does.Contain("KPG WARN refused a connection: 1 are already being served"));
        }

        [Test]
        public void An_admitted_client_is_answered_while_the_log_does_not_answer()
        {
            // A connection logs a line as it is served, before it reads the request, and waited
            // there for the log's file for as long as the storage took.
            using (var listener = Listening(new GateOptions { Port = 0 }))
            using (var held = HeldTrace.Stalled(_log, _path))
            using (var certificate = _authority.IssueAdmittedClient())
            {
                try
                {
                    var reply = GateClient.Get(listener.Port, _authority.NewName(), certificate, GateOperations.StatusPath);

                    Assert.That(reply.Answered, Is.True, reply.Failure);
                    Assert.That(reply.Status, Is.EqualTo(200));
                }
                finally
                {
                    held.Release.Set();
                }
            }

            Assert.That(_log.Drain(TimeSpan.FromSeconds(10)), Is.True, "and once it answers, the log is written");
            Assert.That(File.ReadAllText(_path), Does.Contain("KPG INFO connection to "));
        }

        /// <summary>A connection to the gate, opened and sending nothing.</summary>
        private static TcpClient Connected(int port)
        {
            var client = new TcpClient();
            client.Connect(IPAddress.Loopback, port);
            return client;
        }

        /// <summary>
        /// Whether the gate closes this connection within a few seconds, which a connection it
        /// never accepted is not.
        /// </summary>
        private static bool Closed(TcpClient client)
        {
            client.ReceiveTimeout = 5000;
            try
            {
                return client.GetStream().Read(new byte[1], 0, 1) == 0;
            }
            catch (IOException error) when (error.InnerException is SocketException)
            {
                var code = ((SocketException)error.InnerException).SocketErrorCode;
                return code == SocketError.ConnectionReset || code == SocketError.ConnectionAborted;
            }
        }
    }
}
