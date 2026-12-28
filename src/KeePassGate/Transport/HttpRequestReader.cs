using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace KeePassGate.Transport
{
    /// <summary>
    /// Reads one HTTP request, and only the parts of HTTP this API has any use for.
    /// </summary>
    /// <remarks>
    /// Written here rather than taken as a dependency, which `DESIGN.md` §104 argues at
    /// length: owning the TLS left only a header parser to buy, and the one that fits the seam is
    /// LGPL-2.1 and unmaintained.
    ///
    /// Owning the parser is paid for in refusals, so this one is deliberately narrow. One request
    /// per connection, no keep-alive, no upgrade, no chunked bodies, no continuations, a bounded
    /// head and a bounded body. Everything it will not do is a refusal with a status rather than a
    /// best guess, because guessing is where request smuggling lives.
    /// </remarks>
    public static class HttpRequestReader
    {
        // The refusals this reader can answer with, all from RFC 9110 section 15 except 431,
        // which is RFC 6585 section 5. https://www.rfc-editor.org/rfc/rfc9110#section-15
        private const int BadRequest = 400;
        private const int LengthRequired = 411;
        private const int PayloadTooLarge = 413;
        private const int UriTooLong = 414;

        /// <summary>Request header fields too large, RFC 6585 section 5.</summary>
        private const int HeadersTooLarge = 431;

        private const int NotImplemented = 501;
        private const int VersionNotSupported = 505;

        /// <summary>
        /// The most bytes of a body asked for at once, so nothing is sized from the wire.
        /// </summary>
        private const int ChunkBytes = 8 * 1024;

        /// <summary>
        /// The longest request target read, in characters, past which a request is refused `414`.
        /// </summary>
        /// <remarks>
        /// Shared with what a route may be asked to make: a field or an attachment whose name would
        /// take the route naming it past this is refused when it would be made, since no request
        /// could name it again.
        /// </remarks>
        public const int MaxTargetCharacters = 2048;

        /// <summary>Refuses bytes that are not UTF-8 rather than rewriting them.</summary>
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <summary>The body stopped, or the connection did, before the declared length arrived.</summary>
        public const string EndedEarly = "the body ended early";

        /// <summary>Every declared byte arrived and they are not text this server will read.</summary>
        public const string NotUtf8 = "the body is not utf-8";

        /// <summary>
        /// The only line ending a head is split on, held once rather than allocated per request.
        /// </summary>
        /// <remarks>
        /// A bare LF is not a line ending here. RFC 9112 section 2.2 allows a recipient to accept
        /// one, and this one does not: two parsers disagreeing about where a line ends is where
        /// request smuggling lives. https://www.rfc-editor.org/rfc/rfc9112#section-2.2
        /// </remarks>
        private static readonly string[] LineBreak = { "\r\n" };

        public static HttpReadResult ReadHead(Stream stream, GateOptions options)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            byte[] head;
            var outcome = ReadUntilBlankLine(stream, options.MaxHeadBytes, out head);
            switch (outcome)
            {
                case HeadOutcome.Silence:
                    return HttpReadResult.Nothing();

                case HeadOutcome.Broken:
                    // Bytes arrived and then the connection failed, so somebody is there to answer
                    // even though what they sent was never a request. Silence is reserved for a
                    // connection that sent nothing at all, because that is the one signal the gate
                    // uses to look like a port with nothing behind it.
                    return HttpReadResult.Refused(BadRequest, "the head ended early", MethodIn(head), 0);
            }

            // Before anything in the head is judged, so that every refusal below carries it: the
            // request line comes before the length, and so may a header that is refused.
            var announced = AnnouncedBy(head, outcome == HeadOutcome.TooLong ? stream : null, options.MaxHeadBytes);

            if (outcome == HeadOutcome.TooLong)
            {
                // With the method, read off what arrived, so that a HEAD is answered without
                // content here as it is everywhere else: RFC 9110 section 9.3.2.
                return HttpReadResult.Refused(
                    HeadersTooLarge, "the head is over " + options.MaxHeadBytes + " bytes", MethodIn(head),
                    announced);
            }

            // Before anything is decoded. `Encoding.ASCII` substitutes a question mark for every
            // byte above 0x7F, which invents the character the target is split on: the bytes
            // `/gate/status\x80xy` would arrive as the path `/gate/status` with a query, and the
            // request this server answered would not be the request that was sent. A head is
            // US-ASCII by RFC 9112 section 2.1, so a byte that is not is refused rather than
            // replaced. https://www.rfc-editor.org/rfc/rfc9112#section-2.1
            foreach (var b in head)
            {
                if (b > 0x7F)
                {
                    // The method too, for the reason above: the request line is in the buffer
                    // whatever the bytes after it are.
                    return HttpReadResult.Refused(BadRequest, "the head is not ascii", MethodIn(head), announced);
                }
            }

            var text = Encoding.ASCII.GetString(head);
            var lines = text.Split(LineBreak, StringSplitOptions.None);

            string method;
            string target;
            var lineResult = ParseRequestLine(lines[0], announced, out method, out target);
            if (lineResult != null)
            {
                return lineResult;
            }

            string path;
            IReadOnlyDictionary<string, string> query;
            if (!TrySplitTarget(target, out path, out query))
            {
                return HttpReadResult.Refused(
                    BadRequest, "the target is not a path this server accepts", method, announced);
            }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (var i = 1; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.Length == 0)
                {
                    break;
                }

                if (line[0] == ' ' || line[0] == '\t')
                {
                    // Obsolete line folding. Refused rather than joined, because two parsers that
                    // disagree about a folded header is exactly how a request gets smuggled.
                    return HttpReadResult.Refused(BadRequest, "folded headers are not accepted", method, announced);
                }

                var colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    return HttpReadResult.Refused(BadRequest, "a header line has no name", method, announced);
                }

                var name = line.Substring(0, colon);
                if (!IsToken(name))
                {
                    return HttpReadResult.Refused(BadRequest, "a header name is not a token", method, announced);
                }

                var value = line.Substring(colon + 1).Trim(' ', '\t');

                // A bare CR or LF is not a line ending here, so either can sit inside a value, and
                // so can NUL and every other control. RFC 9110 section 5.5 requires a recipient of
                // CR, LF or NUL in a value to refuse the message or replace them, and calls the
                // other controls invalid as well; a tab is the one the grammar allows. Refused, as
                // everything else this reader will not guess about, rather than handed to whatever
                // reads the value next. https://www.rfc-editor.org/rfc/rfc9110#section-5.5
                if (!IsFieldValue(value))
                {
                    return HttpReadResult.Refused(
                        BadRequest, "a header value holds a control character", method, announced);
                }

                if (string.Equals(name, "Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    return HttpReadResult.Refused(
                        NotImplemented, "transfer encodings are not accepted", method, announced);
                }

                // Every name, not only `Content-Length`. Keeping the last of a repeated field is a
                // guess, and a guess about which of two values a header has is what an intermediary
                // in front of this would have to make the same way to agree with it.
                if (headers.ContainsKey(name))
                {
                    return HttpReadResult.Refused(BadRequest, "a header is repeated", method, announced);
                }

                headers[name] = value;
            }

            // RFC 9112 section 3.2 requires a `400` for an HTTP/1.1 request without exactly one
            // `Host`, and a second is refused above, as any repeated header is. Nothing reads the
            // value: the gate routes by the name the connection's TLS was made under, so asking for
            // the field is the grammar's rule rather than something routing needs.
            // https://www.rfc-editor.org/rfc/rfc9112#section-3.2
            if (!headers.ContainsKey("Host"))
            {
                return HttpReadResult.Refused(BadRequest, "a request needs a host header", method, announced);
            }

            long length = 0;
            string lengthHeader;
            if (headers.TryGetValue("Content-Length", out lengthHeader))
            {
                if (!TryLength(lengthHeader, out length))
                {
                    return HttpReadResult.Refused(BadRequest, "the content length is not a number", method, announced);
                }

                if (length > options.MaxBodyBytes)
                {
                    return HttpReadResult.Refused(
                        PayloadTooLarge, "the body is over " + options.MaxBodyBytes + " bytes", method, announced);
                }
            }
            else if (TakesABody(method))
            {
                return HttpReadResult.Refused(LengthRequired, "a body needs a content length", method, announced);
            }

            return HttpReadResult.Read(new HttpRequestHead(method, path, query, headers, length), announced);
        }

        /// <summary>
        /// Reads exactly what the head declared. Null when there is no body to hand on, and
        /// <paramref name="refusal"/> then gives the reason, which is one of two.
        /// </summary>
        /// <remarks>
        /// Two failures, and they answered as one until a body that was not UTF-8 was reported as
        /// a body that ended early. That sends whoever reads it to the socket and to the length,
        /// where everything is in order: all the bytes arrived and only their content was wrong.
        /// The refusal is the same 400 either way, so only the sentence separates them, which is
        /// why the sentence has to be the right one.
        /// </remarks>
        public static string ReadBody(Stream stream, HttpRequestHead head, out string refusal)
        {
            refusal = null;

            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (head == null)
            {
                throw new ArgumentNullException(nameof(head));
            }

            if (head.ContentLength == 0)
            {
                return string.Empty;
            }

            // Grown as bytes arrive rather than allocated to what was announced. A caller that has
            // proved nothing yet chooses the number in `Content-Length`, and sizing the buffer from
            // it means a megabyte is spent on a request that never sends one.
            using (var body = new MemoryStream())
            {
                var chunk = new byte[Math.Min(head.ContentLength, ChunkBytes)];
                var read = 0L;

                while (read < head.ContentLength)
                {
                    var wanted = (int)Math.Min(head.ContentLength - read, chunk.Length);

                    int got;
                    try
                    {
                        got = stream.Read(chunk, 0, wanted);
                    }
                    catch (IOException)
                    {
                        refusal = EndedEarly;
                        return null;
                    }
                    catch (ObjectDisposedException)
                    {
                        // A client that hung up mid-body, which is the same thing to this server as one
                        // that stopped sending. Caught here for the reason the head reader catches it:
                        // left to travel, it reaches the connection catch-all and is counted against
                        // the plugin rather than against the client that chose it.
                        refusal = EndedEarly;
                        return null;
                    }

                    if (got <= 0)
                    {
                        refusal = EndedEarly;
                        return null;
                    }

                    body.Write(chunk, 0, got);
                    read += got;
                }

                try
                {
                    // Throwing rather than replacing. The static `Encoding.UTF8` rewrites every byte it
                    // cannot read as U+FFFD, which is repair, in the one module whose whole policy is
                    // that a framing it does not understand is refused rather than guessed at. A body
                    // that is not UTF-8 would otherwise reach a handler as text nobody sent and be
                    // stored that way.
                    return StrictUtf8.GetString(body.GetBuffer(), 0, (int)body.Length);
                }
                catch (DecoderFallbackException)
                {
                    refusal = NotUtf8;
                    return null;
                }
            }
        }

        /// <summary>
        /// Takes up to <paramref name="count"/> bytes off the stream and drops them, stopping early
        /// if the connection stops giving.
        /// </summary>
        /// <remarks>
        /// For a body that was announced and will never be served: over the cap, or behind a head
        /// this reader refused for some other reason. The bytes are unwanted, and taking them is
        /// still what has to happen, because a socket closed while the peer's bytes are unread is
        /// answered by the stack with a reset, and a reset discards the answer already delivered
        /// to the client.
        ///
        /// The count comes from the peer, so it bounds nothing on its own: a head announcing more
        /// than it will ever send is stopped by the socket's read timeout, and one that keeps
        /// sending by `GateOptions.Budget`, which closes the connection whatever it is doing. The
        /// count serves the ordinary case: a client that announced a megabyte is finished with
        /// after a megabyte, and the answer it was sent is read rather than reset.
        ///
        /// Nothing is kept. The body was refused, so holding it is the one thing this must not do.
        /// </remarks>
        public static void Discard(Stream stream, long count)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (count <= 0)
            {
                return;
            }

            var chunk = new byte[(int)Math.Min(count, ChunkBytes)];
            var read = 0L;

            while (read < count)
            {
                int got;
                try
                {
                    got = stream.Read(chunk, 0, (int)Math.Min(count - read, chunk.Length));
                }
                catch (IOException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    // The connection went, which is the end of the body as much as the end of
                    // anything else. There is nothing left to answer and nothing left to read.
                    return;
                }

                if (got <= 0)
                {
                    return;
                }

                read += got;
            }
        }

        /// <summary>
        /// The number of bytes of body the peer is sending without waiting to be asked, read off
        /// every header line of the head, and for a head over the cap off the rest of it as well.
        /// </summary>
        /// <remarks>
        /// One place, so that what a refusal drains and what a served request reads are the same
        /// question answered once. Read off the whole head rather than the headers parsed so far,
        /// because a refusal can be decided before the length is reached, on the request line or
        /// on a header ahead of it, and a refusal that announced nothing left the body unread:
        /// closing over it brings the reset that discards the answer.
        ///
        /// Lenient where the parser is strict, because all this decides is how much to take off
        /// the wire before closing, and taking more than arrives costs only the wait for a peer
        /// that has finished to hang up. So a length given twice counts as the larger, and a line
        /// the parser would refuse still counts if it gives a length. A client that sent `Expect`
        /// announces nothing whatever length it gives, because it has sent nothing and is waiting
        /// to be told to, unless its request line is HTTP/1.0's, whose expectation is ignored.
        ///
        /// A head over the cap is read on from <paramref name="stream"/> to its blank line, with no
        /// line held past the cap, so that its body can be taken too. That read is bounded as
        /// <see cref="Discard"/> is: by the socket's read timeout for a peer that stops, and by
        /// `GateOptions.Budget` for a peer that keeps sending. With no stream the head is all there
        /// is, which is every head that ended within the cap, so a body is never read here.
        /// </remarks>
        private static long AnnouncedBy(byte[] head, Stream stream, int cap)
        {
            var length = 0L;
            var expecting = false;
            var expectIgnored = false;
            var line = new StringBuilder();
            var overlong = false;
            var requestLine = true;
            var carriageReturn = false;
            var position = 0;
            var single = new byte[1];

            while (true)
            {
                int b;
                if (position < head.Length)
                {
                    b = head[position++];
                }
                else
                {
                    b = stream == null ? -1 : ReadByte(stream, single);
                    if (b < 0)
                    {
                        // The head in hand ended, or the connection stopped, before a blank line.
                        break;
                    }
                }

                if (carriageReturn && b == 0x0A)
                {
                    // CR LF, the only line ending a head is split on, as `LineBreak` is.
                    carriageReturn = false;
                    if (line.Length == 0 && !requestLine)
                    {
                        break;
                    }

                    if (!requestLine && !overlong)
                    {
                        Note(line.ToString(), ref length, ref expecting);
                    }
                    else if (requestLine)
                    {
                        // An expectation is ignored in an HTTP/1.0 request, RFC 9110 section
                        // 10.1.1, so such a client sends its body without being asked: refused as
                        // a version this reader does not serve, it still has that body drained.
                        expectIgnored = line.ToString()
                            .EndsWith(" HTTP/1.0", StringComparison.Ordinal);
                    }

                    requestLine = false;
                    overlong = false;
                    line.Clear();
                    continue;
                }

                if (carriageReturn)
                {
                    // A bare CR, which is part of the line here as it is to the parser.
                    overlong = Append(line, 0x0D, cap) || overlong;
                }

                carriageReturn = b == 0x0D;
                if (!carriageReturn)
                {
                    overlong = Append(line, b, cap) || overlong;
                }
            }

            return expecting && !expectIgnored ? 0 : length;
        }

        /// <summary>
        /// A header line's part in <see cref="AnnouncedBy"/>, whose remarks give the reason it is
        /// lenient.
        /// </summary>
        private static void Note(string line, ref long length, ref bool expecting)
        {
            var colon = line.IndexOf(':');
            if (colon <= 0)
            {
                return;
            }

            var name = line.Substring(0, colon);
            var value = line.Substring(colon + 1).Trim(' ', '\t');

            long given;
            if (string.Equals(name, "Expect", StringComparison.OrdinalIgnoreCase))
            {
                expecting = expecting || value.Length > 0;
            }
            else if (string.Equals(name, "Content-Length", StringComparison.OrdinalIgnoreCase) &&
                     TryLength(value, out given))
            {
                length = Math.Max(length, given);
            }
        }

        /// <summary>Reads digits as a length, the largest there is where they are more than a long
        /// holds.</summary>
        private static bool TryLength(string text, out long length)
        {
            if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out length))
            {
                length = long.MaxValue;
                return text.Length > 0 && text.All(digit => digit >= '0' && digit <= '9');
            }

            return true;
        }

        /// <summary>Adds a byte to a line, or reports the line ran past the cap instead.</summary>
        private static bool Append(StringBuilder line, int b, int cap)
        {
            if (line.Length >= cap)
            {
                return true;
            }

            line.Append((char)b);
            return false;
        }

        /// <summary>The next byte, or -1 once the connection has stopped giving.</summary>
        private static int ReadByte(Stream stream, byte[] single)
        {
            try
            {
                return stream.Read(single, 0, 1) <= 0 ? -1 : single[0];
            }
            catch (IOException)
            {
                return -1;
            }
            catch (ObjectDisposedException)
            {
                return -1;
            }
        }

        private static HttpReadResult ParseRequestLine(
            string line, long announced, out string method, out string target)
        {
            method = null;
            target = null;

            var parts = line.Split(' ');
            if (!IsToken(parts[0]))
            {
                return HttpReadResult.Refused(BadRequest, "the method is not a token", null, announced);
            }

            // Settled as soon as it is read rather than once the whole line has been believed, so
            // that every refusal below carries it. A response to HEAD cannot have content whatever
            // else was wrong with the request, and a refusal that lost the method is one the
            // writer measures a body onto.
            method = parts[0];

            if (parts.Length != 3)
            {
                return HttpReadResult.Refused(BadRequest, "the request line is not three parts", method, announced);
            }

            if (parts[1].Length == 0 || parts[1][0] != '/')
            {
                // Only origin form. An absolute URI or an authority is somebody treating this as a
                // proxy, which it is not.
                return HttpReadResult.Refused(BadRequest, "the target is not an absolute path", method, announced);
            }

            if (parts[1].Length > MaxTargetCharacters)
            {
                return HttpReadResult.Refused(
                    UriTooLong, "the target is over " + MaxTargetCharacters + " characters", method, announced);
            }

            // HTTP/1.1 and nothing else, the operator's ruling of 2026-11-08. The version is not
            // kept, so a request of another version would be held to 1.1's rules where they
            // differ, and HTTP/1.0 was: it was read, and sent `100 Continue` for an `Expect` that
            // RFC 9110 section 10.1.1 requires a server to ignore in a 1.0 request.
            // https://www.rfc-editor.org/rfc/rfc9110#section-10.1.1
            if (!string.Equals(parts[2], "HTTP/1.1", StringComparison.Ordinal))
            {
                return HttpReadResult.Refused(
                    VersionNotSupported, "only HTTP/1.1 is accepted", method, announced);
            }

            target = parts[1];
            return null;
        }

        private static bool TrySplitTarget(string target, out string path, out IReadOnlyDictionary<string, string> query)
        {
            path = null;
            query = new Dictionary<string, string>(StringComparer.Ordinal);

            var mark = target.IndexOf('?');
            var rawPath = mark < 0 ? target : target.Substring(0, mark);
            var rawQuery = mark < 0 ? string.Empty : target.Substring(mark + 1);

            if (!IsUsablePath(rawPath))
            {
                return false;
            }

            if (rawQuery.Length > 0)
            {
                var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var pair in rawQuery.Split('&'))
                {
                    if (pair.Length == 0)
                    {
                        continue;
                    }

                    var equals = pair.IndexOf('=');
                    var rawName = equals < 0 ? pair : pair.Substring(0, equals);
                    var rawValue = equals < 0 ? string.Empty : pair.Substring(equals + 1);

                    string name;
                    string value;
                    if (!PercentEncoding.TryDecodeQuery(rawName, out name) ||
                        !PercentEncoding.TryDecodeQuery(rawValue, out value))
                    {
                        return false;
                    }

                    if (name.Length == 0)
                    {
                        return false;
                    }

                    // Refused for the reason a repeated header is. Keeping the last of two is a
                    // guess, and the first operation to declare a query would inherit it: a limit
                    // sent twice served as the larger one, with the caller told nothing.
                    if (pairs.ContainsKey(name))
                    {
                        return false;
                    }

                    pairs[name] = value;
                }

                query = pairs;
            }

            // Kept as it arrived, escapes and all. Decoding belongs to whoever splits it into
            // segments, because a `%2F` decoded too early stops being part of a name and becomes a
            // separator. Whatever matches a path does that, and it is the only thing that
            // needs to.
            path = rawPath;
            return true;
        }

        /// <summary>
        /// Whether a raw path is one this server will carry any further.
        /// </summary>
        /// <remarks>
        /// Every segment has to decode, and no segment may be one that navigates. Checked here so
        /// that a path which cannot mean anything is refused before a body is read, and checked per
        /// segment so that a name containing two dots is not mistaken for one that climbs.
        /// </remarks>
        private static bool IsUsablePath(string rawPath)
        {
            if (rawPath.Length == 0 || rawPath[0] != '/')
            {
                return false;
            }

            foreach (var raw in rawPath.Substring(1).Split('/'))
            {
                string segment;
                if (!PercentEncoding.TryDecodeSegment(raw, out segment))
                {
                    return false;
                }

                if (PercentEncoding.IsTraversal(segment))
                {
                    // Nothing here maps a path to a file, and it never will, but a path that can
                    // climb is a liability the moment somebody forgets that.
                    return false;
                }
            }

            return true;
        }

        private static bool TakesABody(string method)
        {
            return string.Equals(method, "POST", StringComparison.Ordinal)
                   || string.Equals(method, "PUT", StringComparison.Ordinal)
                   || string.Equals(method, "PATCH", StringComparison.Ordinal);
        }

        /// <summary>Whether a header value holds no control character other than a tab.</summary>
        /// <remarks>
        /// The bytes above 0x7F never get this far, because the whole head is refused for one.
        /// </remarks>
        private static bool IsFieldValue(string text)
        {
            foreach (var c in text)
            {
                if ((c < 0x20 && c != '\t') || c == 0x7F)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsToken(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            return text.All(c => Ascii.IsLetterOrDigit(c) || "!#$%&'*+-.^_`|~".IndexOf(c) >= 0);
        }

        /// <summary>
        /// The outcome of reading a head, which is not the same as the answer to give.
        /// </summary>
        private enum HeadOutcome
        {
            /// <summary>A whole head, up to and including the blank line.</summary>
            Read,

            /// <summary>Not one byte arrived, so there is nobody to answer.</summary>
            Silence,

            /// <summary>Bytes arrived and then stopped, which is a request that was never one.</summary>
            Broken,

            /// <summary>The cap was reached before the blank line was.</summary>
            TooLong
        }

        /// <summary>
        /// Reads to the blank line that ends a head, never past it and never past the cap.
        /// </summary>
        private static HeadOutcome ReadUntilBlankLine(Stream stream, int cap, out byte[] head)
        {
            var buffer = new List<byte>(512);
            var matched = 0;
            var single = new byte[1];

            while (true)
            {
                int got;
                try
                {
                    got = stream.Read(single, 0, 1);
                }
                catch (IOException)
                {
                    head = buffer.ToArray();
                    return Ended(buffer);
                }
                catch (ObjectDisposedException)
                {
                    head = buffer.ToArray();
                    return Ended(buffer);
                }

                if (got <= 0)
                {
                    head = buffer.ToArray();
                    return Ended(buffer);
                }

                buffer.Add(single[0]);

                // CR LF CR LF, tracked as it arrives rather than by scanning the buffer again.
                var expected = (matched % 2) == 0 ? (byte)0x0D : (byte)0x0A;
                matched = single[0] == expected ? matched + 1 : (single[0] == 0x0D ? 1 : 0);

                if (matched == 4)
                {
                    head = buffer.ToArray();
                    return HeadOutcome.Read;
                }

                if (buffer.Count >= cap)
                {
                    // The bytes that arrived, kept for the method at their start and nothing else.
                    head = buffer.ToArray();
                    return HeadOutcome.TooLong;
                }
            }
        }

        /// <summary>
        /// The method a head starts with, read off its bytes before anything else is decided about
        /// them, or null when it does not start with one.
        /// </summary>
        /// <remarks>
        /// For a head refused before its request line is parsed, over the cap, cut short or holding a
        /// byte that is not ASCII, so that the refusal of a HEAD carries no content, which RFC 9110
        /// section 9.3.2 requires whatever the answer is. Only the characters a method can be made
        /// of, RFC 9110 section 9.1's token, up to the first space: anything else names no method.
        /// </remarks>
        private static string MethodIn(byte[] head)
        {
            if (head == null)
            {
                return null;
            }

            var method = new StringBuilder();
            foreach (var b in head)
            {
                if (b == 0x20)
                {
                    return method.Length == 0 ? null : method.ToString();
                }

                if (b > 0x7E || b <= 0x20 || "\"(),/:;<=>?@[\\]{}".IndexOf((char)b) >= 0)
                {
                    return null;
                }

                method.Append((char)b);
            }

            return null;
        }

        /// <summary>
        /// Whether a connection that stopped had sent anything first, which is what separates a
        /// port nobody is behind from a request that was cut off.
        /// </summary>
        private static HeadOutcome Ended(List<byte> buffer)
        {
            return buffer.Count == 0 ? HeadOutcome.Silence : HeadOutcome.Broken;
        }
    }
}
