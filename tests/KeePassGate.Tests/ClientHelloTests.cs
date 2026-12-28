using System;
using System.IO;
using System.Linq;
using System.Text;
using KeePassGate.Gate;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The parser that faces unauthenticated bytes. Almost every test here is about refusing
    /// something, because that is what this code is for: it must be total, and it must never be
    /// the reason a password manager falls over.
    /// </summary>
    [TestFixture]
    public sealed class ClientHelloTests
    {
        private const string Name = "abc123.def456.kpg";

        [Test]
        public void The_name_comes_back_out_of_a_well_formed_hello()
        {
            var hello = ClientHelloBuilder.WithName(Name);

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.EqualTo(Name));
        }

        [Test]
        public void It_reads_past_other_extensions_to_find_it()
        {
            var builder = new ClientHelloBuilder();
            builder.AddExtension(0x002b, new byte[] { 0x02, 0x03, 0x04 });   // supported_versions
            builder.AddServerName(Name);
            builder.AddExtension(0x000a, new byte[] { 0x00, 0x02, 0x00, 0x17 });
            var hello = builder.Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.EqualTo(Name));
        }

        [Test]
        public void A_hello_with_no_server_name_has_no_name()
        {
            var hello = new ClientHelloBuilder().AddExtension(0x002b, new byte[] { 0x02, 0x03, 0x04 }).Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.Null);
        }

        [Test]
        public void A_hello_with_no_extensions_at_all_has_no_name()
        {
            var hello = new ClientHelloBuilder().Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.Null);
        }

        [TestCase(0x17, 0x01, null, null, TestName = "Anything_that_is_not_a_handshake_record_is_refused")]
        [TestCase(0x16, 0x02, null, null, TestName = "Anything_that_is_not_a_client_hello_is_refused")]
        [TestCase(0x16, 0x01, 4096, null, TestName = "A_record_length_that_claims_more_than_is_there_is_refused")]
        [TestCase(0x16, 0x01, null, 4096, TestName = "A_message_length_that_claims_more_than_is_there_is_refused")]
        public void A_hello_framed_as_something_else_is_refused(
            byte contentType, byte messageType, int? recordLength, int? messageLength)
        {
            var hello = new ClientHelloBuilder
            {
                ContentType = contentType,
                MessageType = messageType,
                RecordLengthOverride = recordLength,
                MessageLengthOverride = messageLength,
            }.AddServerName(Name).Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.Null);
        }

        [Test]
        public void Every_truncation_of_a_valid_hello_is_refused_and_none_of_them_throws()
        {
            // The cheapest way to be sure a parser is total: give it every prefix of something
            // real, one byte at a time.
            var hello = ClientHelloBuilder.WithName(Name);

            for (var length = 0; length < hello.Length; length++)
            {
                var truncated = hello.Take(length).ToArray();

                string name = null;
                Assert.DoesNotThrow(() => name = ClientHello.ReadServerName(truncated, 0, truncated.Length),
                    "threw on a " + length + " byte prefix");
                Assert.That(name, Is.Null, "read a name out of a " + length + " byte prefix");

                // With the lengths in front made to fit, or the record's own length refuses every
                // prefix and nothing behind it is read.
                if (length >= RecordHeader)
                {
                    Lengthen(truncated, 3, 2, length - RecordHeader);
                    Assert.DoesNotThrow(() => name = ClientHello.ReadServerName(truncated, 0, truncated.Length),
                        "threw on a record of " + length + " bytes");
                    Assert.That(name, Is.Null);
                }

                if (length >= RecordHeader + MessageHeader)
                {
                    Lengthen(truncated, RecordHeader + 1, 3, length - RecordHeader - MessageHeader);
                    Assert.DoesNotThrow(() => name = ClientHello.ReadServerName(truncated, 0, truncated.Length),
                        "threw on a message of " + length + " bytes");
                    Assert.That(name, Is.Null);
                }
            }
        }

        private const int RecordHeader = 5;
        private const int MessageHeader = 4;

        /// <summary>Writes a length into the bytes from an offset, the highest first.</summary>
        private static void Lengthen(byte[] hello, int offset, int bytes, int length)
        {
            for (var i = bytes - 1; i >= 0; i--, length >>= 8)
            {
                hello[offset + i] = (byte)length;
            }
        }

        [Test]
        public void Every_single_byte_corruption_is_either_refused_or_read_without_throwing()
        {
            var hello = ClientHelloBuilder.WithName(Name);

            for (var i = 0; i < hello.Length; i++)
            {
                var corrupted = (byte[])hello.Clone();
                corrupted[i] ^= 0xFF;

                Assert.DoesNotThrow(() => ClientHello.ReadServerName(corrupted, 0, corrupted.Length),
                    "threw on a hello with byte " + i + " flipped");
            }
        }

        // Nothing downstream, including a log line, should ever be handed arbitrary bytes.
        [TestCase("evil\r\nname.kpg", TestName = "A_name_carrying_bytes_a_host_name_cannot_have_is_refused")]
        [TestCase("abc\0def.kpg", TestName = "A_name_with_a_null_byte_in_it_is_refused")]
        [TestCase("", TestName = "An_empty_name_is_refused")]
        public void A_name_holding_what_a_host_name_cannot_is_refused(string name)
        {
            var hostile = Encoding.ASCII.GetBytes(name);
            var hello = new ClientHelloBuilder().AddServerNameBytes(hostile, 0x00).Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.Null);
        }

        [Test]
        public void A_name_longer_than_a_host_name_can_be_is_refused()
        {
            var tooLong = Encoding.ASCII.GetBytes(new string('a', ClientHello.MaxNameLength + 1));
            var hello = new ClientHelloBuilder().AddServerNameBytes(tooLong, 0x00).Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.Null);
        }

        [Test]
        public void An_entry_that_is_not_a_host_name_is_not_read_as_one()
        {
            var hello = new ClientHelloBuilder().AddServerNameBytes(Encoding.ASCII.GetBytes(Name), 0x02).Build();

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length), Is.Null);
        }

        [Test]
        public void Nothing_at_all_is_refused()
        {
            Assert.That(ClientHello.ReadServerName(null, 0, 0), Is.Null);
            Assert.That(ClientHello.ReadServerName(Array.Empty<byte>(), 0, 0), Is.Null);
        }

        [Test]
        public void A_range_outside_the_buffer_is_refused_rather_than_read()
        {
            var hello = ClientHelloBuilder.WithName(Name);

            Assert.That(ClientHello.ReadServerName(hello, 0, hello.Length + 1), Is.Null);
            Assert.That(ClientHello.ReadServerName(hello, -1, 4), Is.Null);
            Assert.That(ClientHello.ReadServerName(hello, 4, -1), Is.Null);
        }
    }

    [TestFixture]
    public sealed class ClientHelloReaderTests
    {
        private const string Name = "abc123.def456.kpg";

        [Test]
        public void It_reads_one_record_and_keeps_every_byte_of_it()
        {
            var hello = ClientHelloBuilder.WithName(Name);
            using (var stream = new MemoryStream(hello.Concat(new byte[] { 0xFF, 0xFE }).ToArray()))
            {
                var peek = ClientHelloReader.Read(stream);

                Assert.That(peek, Is.Not.Null);
                Assert.That(peek.ServerName, Is.EqualTo(Name));
                Assert.That(peek.Bytes, Is.EqualTo(hello), "the bytes have to be replayable into the handshake");
                Assert.That(stream.Position, Is.EqualTo(hello.Length), "and nothing beyond the record is taken");
            }
        }

        [Test]
        public void A_record_that_stops_early_is_refused()
        {
            var hello = ClientHelloBuilder.WithName(Name);
            using (var stream = new MemoryStream(hello.Take(hello.Length - 5).ToArray()))
            {
                Assert.That(ClientHelloReader.Read(stream), Is.Null);
            }
        }

        [Test]
        public void A_connection_that_sends_nothing_is_refused()
        {
            using (var stream = new MemoryStream(Array.Empty<byte>()))
            {
                Assert.That(ClientHelloReader.Read(stream), Is.Null);
            }
        }

        [Test]
        public void Something_that_is_not_TLS_is_refused_after_five_bytes()
        {
            using (var stream = new MemoryStream(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n\r\n")))
            {
                Assert.That(ClientHelloReader.Read(stream), Is.Null);
                Assert.That(stream.Position, Is.EqualTo(ClientHelloReader.HeaderLength),
                    "A connection that is not TLS costs five bytes and no more.");
            }
        }

        [Test]
        public void A_record_claiming_to_be_larger_than_TLS_allows_is_refused_before_allocating()
        {
            // The whole body is on the stream, because with only the header there the record is
            // refused for ending early whether or not anything holds it to TLS's length.
            var record = new byte[ClientHelloReader.HeaderLength + 0xFFFF];
            new byte[] { 0x16, 0x03, 0x01, 0xFF, 0xFF }.CopyTo(record, 0);
            using (var stream = new MemoryStream(record))
            {
                Assert.That(ClientHelloReader.Read(stream), Is.Null);
                Assert.That(stream.Position, Is.EqualTo(ClientHelloReader.HeaderLength),
                    "Nothing past the header is read for a record TLS never sends.");
            }
        }

        [Test]
        public void A_record_as_large_as_TLS_allows_is_read_and_one_byte_larger_is_not()
        {
            var largest = HelloWithBodyOf(ClientHelloReader.MaxRecordLength);
            var larger = HelloWithBodyOf(ClientHelloReader.MaxRecordLength + 1);

            using (var stream = new MemoryStream(largest))
            {
                var peek = ClientHelloReader.Read(stream);

                Assert.That(peek, Is.Not.Null);
                Assert.That(peek.ServerName, Is.EqualTo(Name));
                Assert.That(peek.Bytes, Is.EqualTo(largest));
            }

            using (var stream = new MemoryStream(larger))
            {
                Assert.That(ClientHelloReader.Read(stream), Is.Null);
                Assert.That(stream.Position, Is.EqualTo(ClientHelloReader.HeaderLength));
            }
        }

        [Test]
        public void A_record_of_no_length_is_refused()
        {
            using (var stream = new MemoryStream(new byte[] { 0x16, 0x03, 0x01, 0x00, 0x00 }))
            {
                Assert.That(ClientHelloReader.Read(stream), Is.Null);
            }
        }

        [Test]
        public void A_valid_record_with_no_name_still_comes_back_with_its_bytes()
        {
            var hello = new ClientHelloBuilder().Build();

            using (var stream = new MemoryStream(hello))
            {
                var peek = ClientHelloReader.Read(stream);

                Assert.That(peek, Is.Not.Null);
                Assert.That(peek.ServerName, Is.Null);
                Assert.That(peek.Bytes, Is.EqualTo(hello));
            }
        }

        [Test]
        public void A_stream_that_dribbles_is_read_to_the_end_of_the_record()
        {
            var hello = ClientHelloBuilder.WithName(Name);

            var peek = ClientHelloReader.Read(new DribblingStream(hello));

            Assert.That(peek, Is.Not.Null);
            Assert.That(peek.ServerName, Is.EqualTo(Name));
        }

        /// <summary>
        /// A hello naming <see cref="Name"/>, filled out with the padding extension until its
        /// record's body is exactly as long as asked.
        /// </summary>
        private static byte[] HelloWithBodyOf(int bodyLength)
        {
            const int Padding = 0x0015;
            var bare = new ClientHelloBuilder()
                .AddServerName(Name).AddExtension(Padding, Array.Empty<byte>()).Build();
            var fill = bodyLength - (bare.Length - ClientHelloReader.HeaderLength);

            return new ClientHelloBuilder().AddServerName(Name).AddExtension(Padding, new byte[fill]).Build();
        }

        /// <summary>Hands back one byte at a time, as a socket under load may.</summary>
        private sealed class DribblingStream : Stream
        {
            private readonly byte[] _bytes;
            private int _position;

            public DribblingStream(byte[] bytes)
            {
                _bytes = bytes;
            }

            public override bool CanRead
            {
                get { return true; }
            }

            public override bool CanSeek
            {
                get { return false; }
            }

            public override bool CanWrite
            {
                get { return false; }
            }

            public override long Length
            {
                get { throw new NotSupportedException(); }
            }

            public override long Position
            {
                get { throw new NotSupportedException(); }
                set { throw new NotSupportedException(); }
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_position >= _bytes.Length || count == 0)
                {
                    return 0;
                }

                buffer[offset] = _bytes[_position++];
                return 1;
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }
        }
    }
}
