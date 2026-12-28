using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using KeePassGate.Transport;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The request parser, which is written here rather than taken as a dependency and therefore
    /// has to earn it. Almost every test is a refusal: guessing is where request smuggling lives.
    /// </summary>
    [TestFixture]
    public sealed class HttpRequestReaderTests
    {
        private GateOptions _options;

        [SetUp]
        public void SetUp()
        {
            _options = new GateOptions();
        }

        [Test]
        public void A_plain_request_is_read()
        {
            var result = Read("GET /gate/status HTTP/1.1\r\nHost: x.kpg\r\n\r\n");

            Assert.That(result.Ok, Is.True, result.Reason);
            Assert.That(result.Head.Method, Is.EqualTo("GET"));
            Assert.That(result.Head.Path, Is.EqualTo("/gate/status"));
            Assert.That(result.Head.ContentLength, Is.Zero);
        }

        [TestCase("GET /gate/status HTTP/1.1\r\n\r\n")]
        [TestCase("GET /gate/status HTTP/1.1\r\nX-Host: x.kpg\r\n\r\n")]
        [TestCase("POST /gate/status HTTP/1.1\r\nContent-Length: 2\r\n\r\n{}")]
        public void A_request_without_a_host_is_refused(string request)
        {
            // RFC 9112 section 3.2: a `400` for any HTTP/1.1 request that lacks the header. Nothing
            // here reads it, since the gate routes by the name the TLS was made under, and serving
            // a request every other server refuses is a client working against this gate alone.
            var result = Read(request);

            Assert.That(result.Ok, Is.False, request);
            Assert.That(result.Status, Is.EqualTo(400));
            Assert.That(result.Reason, Does.Contain("host"));
        }

        [Test]
        public void Headers_are_read_without_regard_to_case()
        {
            var result = Read("GET / HTTP/1.1\r\nHost: gate\r\nX-Thing: value\r\n\r\n");

            Assert.That(result.Head.GetHeader("x-thing"), Is.EqualTo("value"));
            Assert.That(result.Head.GetHeader("X-THING"), Is.EqualTo("value"));
            Assert.That(result.Head.GetHeader("absent"), Is.Null);
        }

        [Test]
        public void A_query_is_split_off_and_decoded()
        {
            var result = Read("GET /thing?first=one&second=two%20three HTTP/1.1\r\nHost: gate\r\n\r\n");

            Assert.That(result.Head.Path, Is.EqualTo("/thing"));
            Assert.That(result.Head.Query["first"], Is.EqualTo("one"));
            Assert.That(result.Head.Query["second"], Is.EqualTo("two three"));
        }

        [Test]
        public void A_body_is_read_to_the_length_that_was_declared()
        {
            var stream = Stream("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\n\r\nhello and then some");
            var head = HttpRequestReader.ReadHead(stream, _options);

            string refusal;
            Assert.That(HttpRequestReader.ReadBody(stream, head.Head, out refusal), Is.EqualTo("hello"));
            Assert.That(refusal, Is.Null);
        }

        [Test]
        public void A_body_that_stops_early_is_refused_rather_than_padded()
        {
            var stream = Stream("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: 50\r\n\r\nshort");
            var head = HttpRequestReader.ReadHead(stream, _options);

            string refusal;
            Assert.That(HttpRequestReader.ReadBody(stream, head.Head, out refusal), Is.Null);
            Assert.That(refusal, Is.EqualTo(HttpRequestReader.EndedEarly));
        }

        [Test]
        public void A_body_is_read_as_utf8()
        {
            var body = "{\"name\":\"naïve\"}";
            var bytes = Encoding.UTF8.GetBytes(body);
            var request = "POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: " + bytes.Length + "\r\n\r\n";

            var all = new byte[Encoding.ASCII.GetByteCount(request) + bytes.Length];
            Buffer.BlockCopy(Encoding.ASCII.GetBytes(request), 0, all, 0, Encoding.ASCII.GetByteCount(request));
            Buffer.BlockCopy(bytes, 0, all, Encoding.ASCII.GetByteCount(request), bytes.Length);
            using (var stream = new MemoryStream(all))
            {
                var head = HttpRequestReader.ReadHead(stream, _options);

                string refusal;
                Assert.That(HttpRequestReader.ReadBody(stream, head.Head, out refusal), Is.EqualTo(body));
                Assert.That(refusal, Is.Null);
            }
        }

        [Test]
        public void A_body_that_is_not_utf8_is_refused_for_its_encoding_and_not_for_a_short_read()
        {
            // Every declared byte arrives, so nothing about the socket or the length is wrong. A
            // refusal naming the length sends whoever reads it looking at the one thing that is in
            // order, and the answer is the same 400 either way, so the sentence is all there is.
            var request = "POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: 2\r\n\r\n";
            var all = new byte[Encoding.ASCII.GetByteCount(request) + 2];
            Buffer.BlockCopy(Encoding.ASCII.GetBytes(request), 0, all, 0, all.Length - 2);

            // A lead byte announcing a two byte sequence, followed by something that cannot
            // continue one.
            all[all.Length - 2] = 0xC3;
            all[all.Length - 1] = 0x28;

            using (var stream = new MemoryStream(all))
            {
                var head = HttpRequestReader.ReadHead(stream, _options);

                string refusal;
                Assert.That(HttpRequestReader.ReadBody(stream, head.Head, out refusal), Is.Null);
                Assert.That(refusal, Is.EqualTo(HttpRequestReader.NotUtf8));
            }
        }

        // Not implemented rather than parsed. Two parsers that disagree about framing is the whole
        // of request smuggling.
        [TestCase("POST /thing HTTP/1.1\r\nHost: gate\r\nTransfer-Encoding: chunked\r\n\r\n", 501,
            TestName = "A_transfer_encoding_is_refused_outright")]
        [TestCase("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\nContent-Length: 6\r\n\r\n", 400,
            TestName = "Two_content_lengths_are_refused")]
        [TestCase("GET / HTTP/1.1\r\nHost: gate\r\nX-Thing: one\r\n  two\r\n\r\n", 400,
            TestName = "A_folded_header_is_refused")]
        [TestCase("POST /thing HTTP/1.1\r\nHost: gate\r\n\r\n", 411,
            TestName = "A_bodied_method_without_a_length_is_refused")]
        // Nothing maps a path to a file, and nothing ever will, but a path that can climb is a
        // liability the moment somebody forgets that.
        [TestCase("GET /../../secrets HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_path_that_climbs_is_refused({0})")]
        [TestCase("GET /a/%2e%2e/b HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_path_that_climbs_is_refused({0})")]
        // A parser that accepts %0A is a parser that puts a line break into a log.
        [TestCase("GET /thing%0A/other HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_percent_escape_that_would_produce_a_control_character_is_refused({0})")]
        [TestCase("GET /thing%00 HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_percent_escape_that_would_produce_a_control_character_is_refused({0})")]
        // RFC 9112 section 3: a request line the grammar makes invalid is answered with 400 rather
        // than processed.
        [TestCase("GET /entries/x/fields/a|b HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_target_carrying_a_character_it_should_have_escaped_is_refused({0})")]
        [TestCase("GET /entries/x/fields/a#b HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_target_carrying_a_character_it_should_have_escaped_is_refused({0})")]
        [TestCase("GET /thing?a={b} HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_target_carrying_a_character_it_should_have_escaped_is_refused({0})")]
        // Keeping the last of two is a guess, and an intermediary in front of this would have to
        // make the same guess to agree with it.
        [TestCase("GET /a HTTP/1.1\r\nHost: gate\r\nExpect: 100-continue\r\nExpect: other\r\n\r\n", 400,
            TestName = "A_repeated_header_is_refused_rather_than_resolved({0})")]
        [TestCase("GET /a HTTP/1.1\r\nHost: a\r\nhost: b\r\n\r\n", 400,
            TestName = "A_repeated_header_is_refused_rather_than_resolved({0})")]
        // The same guess about a query, and waiting for the first operation that declares one: a
        // limit sent twice would be served as whichever came last. Names are compared once
        // decoded, so two spellings of one name are one name sent twice.
        [TestCase("GET /a?limit=10&limit=100000 HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_repeated_query_name_is_refused_rather_than_resolved({0})")]
        [TestCase("GET /a?group=a&group=a HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_repeated_query_name_is_refused_rather_than_resolved({0})")]
        [TestCase("GET /a?x=1&x HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_repeated_query_name_is_refused_rather_than_resolved({0})")]
        [TestCase("GET /a?x+y=1&x%20y=2 HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_repeated_query_name_is_refused_rather_than_resolved({0})")]
        [TestCase("GET /a?title=%C3 HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "An_escape_that_is_not_utf8_is_refused_rather_than_repaired({0})")]
        [TestCase("GET /a?title=%FF%FE HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "An_escape_that_is_not_utf8_is_refused_rather_than_repaired({0})")]
        // RFC 9110 section 5.5. A bare CR or LF is not a line ending here, so either can sit
        // inside a value, and a value that trims into a match, like `Expect: 100-continue`
        // with a line feed, is exactly the guess this reader does not make.
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: a\rb\r\n\r\n", 400,
            TestName = "A_header_value_holding_a_control_character_is_refused(\"X-Thing: a\\rb\")")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: a\nb\r\n\r\n", 400,
            TestName = "A_header_value_holding_a_control_character_is_refused(\"X-Thing: a\\nb\")")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: a\0b\r\n\r\n", 400,
            TestName = "A_header_value_holding_a_control_character_is_refused(\"X-Thing: a\\0b\")")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: a\u001Bb\r\n\r\n", 400,
            TestName = "A_header_value_holding_a_control_character_is_refused(\"X-Thing: a\u001Bb\")")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: a\u007Fb\r\n\r\n", 400,
            TestName = "A_header_value_holding_a_control_character_is_refused(\"X-Thing: a\u007Fb\")")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nExpect: 100-continue\n\r\n\r\n", 400,
            TestName = "A_header_value_holding_a_control_character_is_refused(\"Expect: 100-continue\\n\")")]
        [TestCase("GET /thing%2 HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_malformed_percent_escape_is_refused_rather_than_repaired({0})")]
        [TestCase("GET /thing% HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_malformed_percent_escape_is_refused_rather_than_repaired({0})")]
        [TestCase("GET /thing%zz HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "A_malformed_percent_escape_is_refused_rather_than_repaired({0})")]
        [TestCase("GET /thing HTTP/2.0\r\n\r\n", 505,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing HTTP/1.0\r\n\r\n", 505,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing http/1.1\r\n\r\n", 505,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET http://example.com/thing HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET  HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing HTTP/1.1 extra\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GE T /thing HTTP/1.1\r\nHost: gate\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nBadHeader\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\n: value\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: many\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        [TestCase("GET /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: -1\r\n\r\n", 400,
            TestName = "Malformed_requests_are_refused_with_a_status{a}")]
        public void A_request_is_refused_with_the_status_of_its_fault(string request, int status)
        {
            var result = Read(request);

            Assert.That(result.Ok, Is.False,
                request + " was read as " + (result.Head == null ? "nothing" : result.Head.Path));
            Assert.That(result.Status, Is.EqualTo(status), request);
        }

        [Test]
        public void A_tab_inside_a_header_value_is_kept()
        {
            var result = Read("GET /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: a\tb\r\n\r\n");

            Assert.That(result.Ok, Is.True, result.Reason);
            Assert.That(result.Head.GetHeader("X-Thing"), Is.EqualTo("a\tb"));
        }

        [Test]
        public void A_body_larger_than_the_cap_is_refused_before_it_is_read()
        {
            foreach (var length in new[] { 1UL + (ulong)_options.MaxBodyBytes, ulong.MaxValue })
            {
                var result = Read("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: " + length + "\r\n\r\n");

                Assert.That(result.Ok, Is.False);
                Assert.That(result.Status, Is.EqualTo(413));
                Assert.That(result.Announced, Is.GreaterThan(_options.MaxBodyBytes));
            }
        }

        [Test]
        public void A_head_larger_than_the_cap_is_refused()
        {
            var padding = new string('a', _options.MaxHeadBytes);
            var result = Read("GET / HTTP/1.1\r\nHost: gate\r\nX-Thing: " + padding + "\r\n\r\n");

            Assert.That(result.Ok, Is.False);
            Assert.That(result.Status, Is.EqualTo(431));
        }

        [Test]
        public void A_target_longer_than_anything_reasonable_is_refused()
        {
            var result = Read("GET /" + new string('a', 3000) + " HTTP/1.1\r\nHost: gate\r\n\r\n");

            Assert.That(result.Ok, Is.False);
            Assert.That(result.Status, Is.EqualTo(414));
        }

        [Test]
        public void A_byte_that_is_not_ascii_is_refused_rather_than_replaced()
        {
            // `Encoding.ASCII` substitutes a question mark for every byte above 0x7F, and a
            // question mark is what the target is split on. Left to it, the bytes below arrive as
            // the path `/gate/status` with a query, and the request answered is not the one sent.
            var request = new List<byte>();
            request.AddRange(Encoding.ASCII.GetBytes("GET /gate/status"));
            request.Add(0x80);
            request.AddRange(Encoding.ASCII.GetBytes("xy HTTP/1.1\r\nHost: gate\r\n\r\n"));

            using (var stream = new MemoryStream(request.ToArray()))
            {
                var result = HttpRequestReader.ReadHead(stream, _options);

                Assert.That(result.Ok, Is.False,
                    "was read as " + (result.Head == null ? "nothing" : result.Head.Path));
                Assert.That(result.Status, Is.EqualTo(400));
            }
        }

        [TestCase("caf%C3%A9")]
        [TestCase("caf%c3%a9")]
        public void An_escape_is_read_as_utf8_rather_than_one_character_per_byte(string escaped)
        {
            var result = Read("GET /a?title=" + escaped + " HTTP/1.1\r\nHost: gate\r\n\r\n");

            Assert.That(result.Ok, Is.True, result.Reason);
            Assert.That(result.Head.Query["title"], Is.EqualTo("café"));
        }

        [Test]
        public void A_head_that_stops_half_way_is_answered_rather_than_ignored()
        {
            // Somebody is there: they sent something first. Silence is what a port with nothing
            // behind it looks like, and it is not this.
            var result = Read("GET /gate/status HTTP/1.1\r\nHost: gate\r\nHo");

            Assert.That(result.Ok, Is.False);
            Assert.That(result.Silent, Is.False, "bytes arrived, so there is somebody to answer");
            Assert.That(result.Status, Is.EqualTo(400));
        }

        [Test]
        public void A_body_costs_nothing_until_it_arrives()
        {
            // The length is the caller's number, and a caller that has proved nothing chooses it.
            var head = Read("POST /a HTTP/1.1\r\nHost: gate\r\nContent-Length: 1048576\r\n\r\n");

            Assert.That(head.Ok, Is.True, head.Reason);
            string refusal;
            Assert.That(HttpRequestReader.ReadBody(Stream("short"), head.Head, out refusal), Is.Null);
            Assert.That(refusal, Is.EqualTo(HttpRequestReader.EndedEarly));
        }

        [Test]
        public void A_body_over_the_limit_is_refused_with_its_announced_length()
        {
            // The length the refusal has to take off the wire before the connection ends. Without
            // it the answer is written into a socket that is then closed over the peer's unread
            // bytes, and the reset that follows discards it.
            var result = Read("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: " + (_options.MaxBodyBytes + 1) + "\r\n\r\n");

            Assert.That(result.Status, Is.EqualTo(413));
            Assert.That(result.Announced, Is.EqualTo(_options.MaxBodyBytes + 1L));
        }

        [Test]
        public void A_refusal_to_a_client_that_asked_first_announces_nothing()
        {
            // It is waiting to be invited, so nothing is on its way and reading would leave both
            // sides waiting for the other.
            var result = Read(
                "POST /thing HTTP/1.1\r\nHost: gate\r\nExpect: 100-continue\r\nContent-Length: " +
                (_options.MaxBodyBytes + 1) + "\r\n\r\n");

            Assert.That(result.Status, Is.EqualTo(413));
            Assert.That(result.Announced, Is.Zero);
        }

        [Test]
        public void An_HTTP_1_0_request_that_asked_first_is_refused_with_its_body_still_announced()
        {
            // Only HTTP/1.1 is served, and RFC 9110 section 10.1.1 has a server ignore an
            // expectation in an HTTP/1.0 request, so such a client sends its body without being
            // invited: the 505 is read only if that body is taken off the wire.
            var result = Read("POST /thing HTTP/1.0\r\nExpect: 100-continue\r\nContent-Length: 5\r\n\r\n");

            Assert.That(result.Status, Is.EqualTo(505), result.Reason);
            Assert.That(result.Announced, Is.EqualTo(5));
        }

        [TestCase("BOGUS-VERSION /thing HTTP/9.9\r\nContent-Length: 5\r\n\r\n", 505)]
        [TestCase("POST /thing|x HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\n\r\n", 400)]
        [TestCase("POST thing HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\n\r\n", 400)]
        [TestCase("POST /thing HTTP/1.1\r\nHost: gate\r\nBad Name: x\r\nContent-Length: 5\r\n\r\n", 400)]
        [TestCase("POST /thing HTTP/1.1\r\nHost: gate\r\n folded\r\nContent-Length: 5\r\n\r\n", 400)]
        [TestCase("POST /thing HTTP/1.1\r\nHost: gate\r\nTransfer-Encoding: chunked\r\nContent-Length: 5\r\n\r\n", 501)]
        public void A_refusal_decided_before_the_length_was_parsed_announces_it_all_the_same(
            string request, int status)
        {
            // The whole head is in hand by the time anything in it is judged, the length line
            // among it, so a refusal on the request line or on a header ahead of the length still
            // takes the body off the wire. It announced nothing, and the reset that closing over
            // the body brought discarded the answer.
            var result = Read(request + "hello");

            Assert.That(result.Status, Is.EqualTo(status), result.Reason);
            Assert.That(result.Announced, Is.EqualTo(5));
        }

        [Test]
        public void A_refusal_for_a_byte_that_is_not_ascii_announces_the_length_too()
        {
            var request = new List<byte>();
            request.AddRange(Encoding.ASCII.GetBytes("POST /thing HTTP/1.1\r\nHost: gate\r\nX-Note: "));
            request.Add(0x80);
            request.AddRange(Encoding.ASCII.GetBytes("\r\nContent-Length: 5\r\n\r\nhello"));

            using (var stream = new MemoryStream(request.ToArray()))
            {
                var result = HttpRequestReader.ReadHead(stream, _options);

                Assert.That(result.Status, Is.EqualTo(400), result.Reason);
                Assert.That(result.Announced, Is.EqualTo(5));
            }
        }

        [TestCase("9", "5")]
        [TestCase("5", "9")]
        public void A_length_given_twice_announces_the_larger(string first, string second)
        {
            // Refused for being repeated, and all that is left to decide is how much to take off
            // the wire before closing. Taking more than arrives costs the wait for a peer that has
            // finished to hang up, and taking less is the reset.
            var result = Read("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: " + first +
                              "\r\nContent-Length: " + second + "\r\n\r\n");

            Assert.That(result.Status, Is.EqualTo(400));
            Assert.That(result.Announced, Is.EqualTo(9));
        }

        [TestCase("Expect: 100-continue\r\n")]
        [TestCase("Expect: 100-continue\r\nExpect:\r\n")]
        public void An_expect_after_the_refused_line_still_announces_nothing(string asked)
        {
            // A client that asked first is waiting wherever in the head it asked.
            var result = Read("POST /thing|x HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\n" + asked + "\r\n");

            Assert.That(result.Status, Is.EqualTo(400));
            Assert.That(result.Announced, Is.Zero);
        }

        [Test]
        public void A_head_over_the_cap_is_read_on_to_its_end_for_the_length_it_announces()
        {
            // The answer is read only if what follows the cap is taken off the wire as well, and
            // its body with it. The body is left on the stream for the drain that follows.
            var padding = new string('a', _options.MaxHeadBytes);
            var stream = Stream("POST /thing HTTP/1.1\r\nHost: gate\r\nX-Thing: " + padding + "\r\nContent-Length: 5\r\n\r\nhello");

            var result = HttpRequestReader.ReadHead(stream, _options);

            Assert.That(result.Status, Is.EqualTo(431));
            Assert.That(result.Announced, Is.EqualTo(5));
            Assert.That(Encoding.ASCII.GetString(Remaining(stream)), Is.EqualTo("hello"));
        }

        [Test]
        public void A_head_within_the_cap_is_never_read_past()
        {
            // The body is the drain's to take, or the handler's, and never this reader's.
            var stream = Stream("POST /thing|x HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\n\r\nhello");

            HttpRequestReader.ReadHead(stream, _options);

            Assert.That(Encoding.ASCII.GetString(Remaining(stream)), Is.EqualTo("hello"));
        }

        [Test]
        public void A_head_over_the_cap_that_never_ends_is_read_until_the_connection_stops()
        {
            // The connection's deadline ends a head that goes on for ever: the socket is closed
            // under the read, and the refusal is still the 431.
            var padding = new string('a', 2 * _options.MaxHeadBytes);
            var result = Read("POST /thing HTTP/1.1\r\nHost: gate\r\nContent-Length: 5\r\nX-Thing: " + padding);

            Assert.That(result.Status, Is.EqualTo(431));
        }

        [Test]
        public void An_empty_line_ahead_of_the_request_line_is_refused()
        {
            Assert.That(Read("\r\nGET /thing HTTP/1.1\r\nHost: gate\r\n\r\n").Status, Is.EqualTo(400));
        }

        [TestCase("HEAD /entries/7b1c/fields/My Field HTTP/1.1\r\nHost: gate\r\n\r\n", "the request line is not three parts")]
        [TestCase("HEAD /entries/7b1c HTTP/1.1\r\nHost: ga", "the head ended early")]
        public void A_refused_HEAD_is_known_as_a_HEAD_so_that_its_answer_carries_no_content(string request, string reason)
        {
            var result = Read(request);

            Assert.That(result.Status, Is.EqualTo(400));
            Assert.That(result.Reason, Is.EqualTo(reason));
            Assert.That(result.Method, Is.EqualTo("HEAD"));
        }

        [Test]
        public void A_target_of_exactly_the_most_characters_is_read()
        {
            Assert.That(Read("GET /" + new string('a', 2047) + " HTTP/1.1\r\nHost: gate\r\n\r\n").Status, Is.Zero);
            Assert.That(Read("GET /" + new string('a', 2048) + " HTTP/1.1\r\nHost: gate\r\n\r\n").Status, Is.EqualTo(414));
        }

        [Test]
        public void A_query_parameter_with_no_name_is_refused()
        {
            Assert.That(Read("GET /thing?=x HTTP/1.1\r\nHost: gate\r\n\r\n").Status, Is.EqualTo(400));
        }

        [Test]
        public void A_PATCH_with_no_length_is_told_that_one_is_required()
        {
            Assert.That(Read("PATCH /thing HTTP/1.1\r\nHost: gate\r\n\r\n").Status, Is.EqualTo(411));
        }

        [Test]
        public void A_carriage_return_ahead_of_the_blank_line_still_lets_the_head_end()
        {
            var stream = Stream("GET /thing HTTP/1.1\r\nHost: gate\r\r\n\r\nthe body");

            HttpRequestReader.ReadHead(stream, _options);

            Assert.That(Encoding.ASCII.GetString(Remaining(stream)), Is.EqualTo("the body"));
        }

        [Test]
        public void Discarding_drops_the_announced_bytes_and_leaves_the_rest()
        {
            var stream = Stream("0123456789");

            HttpRequestReader.Discard(stream, 6);

            Assert.That(Encoding.ASCII.GetString(Remaining(stream)), Is.EqualTo("6789"));
        }

        [Test]
        public void Discarding_more_than_arrives_ends_with_the_connection()
        {
            // The count is the peer's own number and bounds nothing on its own. A stream that stops
            // giving is the end of it, exactly as it is for a body that is being read.
            var stream = Stream("short");

            Assert.DoesNotThrow(() => HttpRequestReader.Discard(stream, 1024 * 1024));
            Assert.That(Remaining(stream), Is.Empty);
        }

        [Test]
        public void A_connection_that_sends_nothing_is_read_as_silent()
        {
            using (var stream = new MemoryStream(Array.Empty<byte>()))
            {
                var result = HttpRequestReader.ReadHead(stream, _options);

                Assert.That(result.Ok, Is.False);
                Assert.That(result.Silent, Is.True, "there is nobody to answer");
            }
        }

        [Test]
        public void A_head_is_read_and_no_more_than_the_head()
        {
            var stream = Stream("GET / HTTP/1.1\r\nHost: gate\r\nContent-Length: 4\r\n\r\nbody");
            HttpRequestReader.ReadHead(stream, _options);

            Assert.That(Encoding.ASCII.GetString(Remaining(stream)), Is.EqualTo("body"));
        }

        private HttpReadResult Read(string request)
        {
            return HttpRequestReader.ReadHead(Stream(request), _options);
        }

        private static MemoryStream Stream(string request)
        {
            return new MemoryStream(Encoding.ASCII.GetBytes(request));
        }

        private static byte[] Remaining(MemoryStream stream)
        {
            var left = new byte[stream.Length - stream.Position];
            stream.Read(left, 0, left.Length);
            return left;
        }
    }
}
