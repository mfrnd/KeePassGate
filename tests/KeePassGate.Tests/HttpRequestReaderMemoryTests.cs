using System;
using System.IO;
using System.Text;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>The memory a head past the cap holds while it is read on to its end.</summary>
    /// <remarks>
    /// Apart from `HttpRequestReaderTests` and with nothing beside it, since the memory in use is
    /// counted for the whole process.
    /// </remarks>
    [TestFixture]
    [NonParallelizable]
    public sealed class HttpRequestReaderMemoryTests
    {
        [Test]
        public void A_line_that_never_ends_past_the_cap_is_read_and_not_kept()
        {
            const int Line = 16 * 1024 * 1024;
            var start = Encoding.ASCII.GetBytes("POST /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: ");
            using (var stream = new LongLine(start, Line))
            {
                var before = GC.GetTotalMemory(true);

                Assert.That(HttpRequestReader.ReadHead(stream, new GateOptions()).Status, Is.EqualTo(431));

                Assert.That(stream.Sent, Is.EqualTo(start.Length + Line), "the line is read to its end");
                Assert.That(stream.HeldAtTheEnd - before, Is.LessThan(Line / 4), "and none of it past the cap is held");
            }
        }

        /// <summary>A request's start and then a line of this many characters, made as it is read.</summary>
        private sealed class LongLine : MemoryStream
        {
            private readonly byte[] _start;
            private readonly long _length;

            public LongLine(byte[] start, int line)
            {
                _start = start;
                _length = start.Length + (long)line;
            }

            public long Sent { get; private set; }

            /// <summary>The memory in use as the line ended, with the reader still inside the head.</summary>
            public long HeldAtTheEnd { get; private set; }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (Sent == _length)
                {
                    HeldAtTheEnd = GC.GetTotalMemory(true);
                    return 0;
                }

                var given = 0;
                while (given < count && Sent < _length)
                {
                    buffer[offset + given++] = Sent < _start.Length ? _start[Sent] : (byte)'a';
                    Sent++;
                }

                return given;
            }
        }
    }
}
