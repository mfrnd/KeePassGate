using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using KeePassGate.Bridge;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A write to a database opened from a URL, over KeePass's own web client and a server on the
    /// loopback interface: verified by what the server hands back, as a local file is.
    /// </summary>
    [TestFixture]
    public sealed class DatabaseWriterOverUrlTests
    {
        [TestCase("keeps it", TestName = "A write the server keeps lands")]
        [TestCase("refuses reads", TestName = "A write whose file the server then refuses to hand back is not verified")]
        [TestCase("hands back another file", TestName = "A write whose file the server hands back changed is not verified")]
        public void A_write_is_judged_by_what_the_server_hands_back(string server)
        {
            using (var file = new ServedFile())
            using (var database = TemporaryDatabase.New())
            {
                database.Database.IOConnectionInfo.Path = file.Url;
                database.Save();
                var writer = new DatabaseWriter(
                    CurrentThread.Instance,
                    saved =>
                    {
                        saved.Save(null);
                        file.Reads = server;
                    },
                    null,
                    null,
                    null);

                var outcome = writer.Change(database.Database, () => VaultWrite.Created("abcd"));

                Assert.That(outcome.Ok, Is.EqualTo(server == "keeps it"), outcome.Reason);
                Assert.That(outcome.IsUnverified, Is.EqualTo(server != "keeps it"), outcome.Reason);
                Assert.That(database.Database.Modified, Is.EqualTo(server != "keeps it"));
            }
        }

        /// <summary>One file over HTTP, taken by PUT and handed back by GET.</summary>
        private sealed class ServedFile : IDisposable
        {
            private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            private byte[] _content = Array.Empty<byte>();

            public ServedFile()
            {
                _listener.Start();
                new Thread(Serve) { IsBackground = true }.Start();
            }

            public string Url
            {
                get { return "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + "/invented.kdbx"; }
            }

            public string Reads { get; set; }

            public void Dispose()
            {
                _listener.Stop();
            }

            private void Serve()
            {
                try
                {
                    while (true)
                    {
                        using (var client = _listener.AcceptTcpClient())
                        using (var stream = client.GetStream())
                        {
                            Answer(stream);
                        }
                    }
                }
                catch (Exception error) when (
                    error is SocketException || error is IOException || error is InvalidOperationException)
                {
                    // The listener was stopped, or a client went away.
                }
            }

            private void Answer(Stream stream)
            {
                using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    var head = new StringBuilder();
                    while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                    {
                        head.Append((char)reader.ReadByte());
                    }

                    var answer = Array.Empty<byte>();
                    if (head.ToString().StartsWith("PUT ", StringComparison.Ordinal))
                    {
                        Write(stream, "HTTP/1.1 100 Continue\r\n\r\n");
                        var length = head.ToString().Split(new[] { "Content-Length: " }, StringSplitOptions.None)[1];
                        _content = reader.ReadBytes(Convert.ToInt32(length.Split('\r')[0], CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        answer = Reads == "hands back another file" ? new byte[] { 1 } : _content;
                    }

                    Write(stream, "HTTP/1.1 " + (Reads == "refuses reads" ? "500 No" : "200 OK")
                        + "\r\nConnection: close\r\nContent-Length: " + answer.Length + "\r\n\r\n");
                    stream.Write(answer, 0, answer.Length);
                }
            }

            private static void Write(Stream stream, string text)
            {
                stream.Write(Encoding.ASCII.GetBytes(text), 0, text.Length);
            }
        }
    }
}
