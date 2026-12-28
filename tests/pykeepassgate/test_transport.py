"""One connection, one request, and what happens when any of that fails.

Half of these drive a real TLS 1.3 server, because the parts of this worth doubting are the parts
`ssl` does: whether the rotating name reaches the server as SNI, whether the certificate is readable
before the body is written, and whether loading one authority really is a pin.
"""

from __future__ import annotations

import _thread
import contextlib
import datetime as dt
import functools
import gc
import inspect
import math
import re
import socket
import ssl
import threading
import time
import warnings
from collections.abc import AsyncIterator, Callable, Coroutine, Generator, Iterator, Sequence
from pathlib import Path
from typing import Any, cast
from unittest import mock

import pytest
from cryptography import x509

from pykeepassgate import transport
from pykeepassgate.errors import (
    AuthorityUndecided,
    CreateUncertain,
    DatabaseLocked,
    GateBusy,
    GateUnavailable,
    ProtocolError,
    StorageError,
    TransportError,
)
from pykeepassgate.testing import Authority, FakeGate, Issued
from timeouts import PEER_TIMEOUT

Answers = Callable[[int, "dict[str, Any] | str"], Any]


def _in_chunks(body: bytes, head: str = "Transfer-Encoding: chunked\r\n") -> bytes:
    """An answer whose head names chunks, over a body exactly as a test wrote it."""
    return f"HTTP/1.1 200 OK\r\n{head}\r\n".encode() + body


@contextlib.contextmanager
def _peer(host: Issued, sends: Sequence[bytes], hold: bool = False) -> Iterator[int]:
    """A TLS 1.3 server that answers a single request with these bytes, a send for each piece.

    `FakeGate` frames an answer itself and writes it whole, so a test about the bytes of
    an answer, and about where the sends fall in them, is a peer of its own. Each send is a TLS
    record, and a read hands over what a record carries, so the pieces arrive as they were
    sent. With `hold`, the connection stays open after the last piece until the test is over,
    which is a peer that framed its answer and did not close.
    """
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.load_cert_chain(certfile=str(host.pem))
    context.minimum_version = ssl.TLSVersion.TLSv1_3
    over = threading.Event()

    def answer(listener: socket.socket) -> None:
        # Whatever ends the connection early is the client refusing the answer, which is what
        # the test asserts, or a test that failed for a reason of its own.
        with contextlib.suppress(OSError):
            raw, _ = listener.accept()
            raw.settimeout(PEER_TIMEOUT)
            with raw, context.wrap_socket(raw, server_side=True) as wrapped:
                request = b""
                while not request.endswith(b"\r\n\r\n"):
                    read = wrapped.recv(4096)
                    if not read:
                        return

                    request += read

                for piece in sends:
                    wrapped.sendall(piece)

                if hold:
                    over.wait(PEER_TIMEOUT)

    with socket.create_server((transport.LOOPBACK, 0)) as listener:
        listener.settimeout(PEER_TIMEOUT)
        thread = threading.Thread(target=answer, args=(listener,), daemon=True)
        thread.start()
        try:
            yield listener.getsockname()[1]
        finally:
            over.set()
            thread.join(timeout=PEER_TIMEOUT)


class TestResponse:
    @pytest.mark.parametrize(
        ("body", "refusal"),
        [("not json", "not JSON"), ("[1, 2]", "not an object")],
        ids=[
            "a body that is not json is a refusal rather than a crash",
            "json that is not an object is refused too",
        ],
    )
    def test_a_body_that_is_no_json_object_is_refused(self, body: str, refusal: str) -> None:
        with pytest.raises(ProtocolError, match=refusal):
            transport.Response(200, body).json()

    def test_a_body_nested_past_the_decoder_s_stack_is_refused_as_one_that_will_not_read(
        self,
    ) -> None:
        # `RecursionError` in the decoder, which is no `ValueError`, and which escaped `json` and
        # `error` alike, out of every refusal's handling and past `except GateError`.
        deep = transport.Response(503, "[" * 100_000)

        with pytest.raises(ProtocolError, match="not JSON"):
            deep.json()

        assert deep.error() == ""

    def test_the_word_a_refusal_carries_is_readable(self) -> None:
        assert transport.Response(503, '{"error":"locked"}').error() == "locked"

    def test_a_refusal_with_no_word_reads_as_no_word(self) -> None:
        # The gate always sends one, but a client that assumed so would raise the wrong thing at
        # whatever else answered the socket.
        assert transport.Response(500, "").error() == ""
        assert transport.Response(500, '{"ok":true}').error() == ""


class TestReadingA503:
    """One place reads a `503`'s word, and hands back the class that names it."""

    @staticmethod
    def _read(body: str) -> GateUnavailable:
        return transport.unavailable(
            transport.Response(503, body, retry_after=2.0),
            busy="said busy",
            locked="said locked",
            undecided="said undecided",
        )

    @pytest.mark.parametrize(
        ("word", "kind"),
        [("busy", GateBusy), ("locked", DatabaseLocked), ("undecided", AuthorityUndecided)],
    )
    def test_each_word_the_gate_sends_is_a_class_of_its_own(
        self, word: str, kind: type[GateUnavailable]
    ) -> None:
        refused = self._read('{"error":"' + word + '"}')

        assert type(refused) is kind
        assert (str(refused), refused.error, refused.retry_after) == (f"said {word}", word, 2.0)

    def test_a_word_this_client_does_not_know_is_the_family_itself(self) -> None:
        # The word is kept, because nothing else in such a refusal names the reason.
        refused = self._read('{"error":"teapot"}')

        assert type(refused) is GateUnavailable
        assert (refused.error, refused.retry_after) == ("teapot", 2.0)
        assert "'teapot'" in str(refused)

    def test_a_503_naming_no_word_is_the_family_itself(self) -> None:
        refused = self._read("{}")

        assert type(refused) is GateUnavailable
        assert refused.error == ""


class TestParsing:
    def test_a_status_line_and_a_body_are_all_that_is_read(self) -> None:
        raw = b"HTTP/1.1 200 OK\r\nContent-Length: 9\r\n\r\n{\"ok\":1}\n"
        reply = transport._parse(raw)

        assert reply.status == 200
        assert reply.body == '{"ok":1}\n'

    @pytest.mark.parametrize(
        ("raw", "kind", "refusal"),
        [
            (b"", TransportError, "without an answer"),
            (b"hello there\r\n\r\n", ProtocolError, "status line"),
            (b"HTTP/1.1 fine OK\r\n\r\n", ProtocolError, "not a status"),
            (b"HTTP/1.1 200 OK\r\n", ProtocolError, "header block"),
        ],
        ids=[
            "a connection closed without an answer is refused",
            "something that is not a status line is refused",
            "a status that is not a number is refused",
            "an answer with no header block is refused",
        ],
    )
    def test_an_answer_that_is_no_http_response_is_refused(
        self, raw: bytes, kind: type[Exception], refusal: str
    ) -> None:
        with pytest.raises(kind, match=refusal):
            transport._parse(raw)

    def test_a_body_that_is_not_utf_8_is_refused_rather_than_patched(self) -> None:
        # Decoded leniently, it was a value holding U+FFFD where the byte was, handed over as
        # though it were the value stored.
        raw = b'HTTP/1.1 200 OK\r\nContent-Length: 13\r\n\r\n{"value":"\xff"}'

        with pytest.raises(ProtocolError, match="not UTF-8") as refused:
            transport._parse(raw)

        assert refused.value.__cause__ is None, "the decoding error would carry the whole body"

    @pytest.mark.parametrize("status", ["2_00", "+200", " 200", "20", "2000", "٢٠٠"])
    def test_a_status_is_three_digits_and_nothing_int_reads_besides(self, status: str) -> None:
        # `int` takes an underscore, a sign, white space and digits beyond ASCII, and each was
        # read as the status a peer never wrote. cspell:ignore ٢٠٠
        raw = f"HTTP/1.1 {status} OK\r\nContent-Length: 2\r\n\r\n{{}}".encode()

        with pytest.raises(ProtocolError, match="not a status"):
            transport._parse(raw)

    @pytest.mark.parametrize("length", ["-5", "+2", "1_0", "٢", "9" * 5000])
    def test_a_length_is_digits_and_nothing_int_reads_besides(self, length: str) -> None:
        # A negative length counted as already met, so a short body could never be found short.
        raw = f"HTTP/1.1 200 OK\r\nContent-Length: {length}\r\n\r\n".encode()

        with pytest.raises(ProtocolError, match="not a content length"):
            transport._parse(raw)

    @pytest.mark.parametrize(
        ("head", "refusal"),
        [
            ("Content-Length: 1", "past its own content length"),
            ("Content-Length: 2\r\nContent-Length: 2", "more than once"),
            ("Content-Length : 2", "white space"),
            ("X-Invented: a\r\n Content-Length: 2", "white space"),
            ("Transfer-Encoding : chunked", "white space"),
        ],
        ids=["a longer body", "two lengths", "a spaced name", "a folded line", "a spaced coding"],
    )
    def test_an_answer_two_readers_could_frame_differently_is_refused(
        self, head: str, refusal: str
    ) -> None:
        # The plugin writes none of these. The peer of a pairing is not verified yet, and could.
        with pytest.raises(ProtocolError, match=refusal):
            transport._parse(f"HTTP/1.1 200 OK\r\n{head}\r\n\r\n{{}}".encode())


class TestParsingChunks:
    """A body in chunks is what its chunks hold, and nothing short of the grammar is read."""

    def test_a_body_in_a_single_chunk_is_what_the_chunk_holds(self) -> None:
        # The rest of the head is read as it is under a length.
        head = 'ETag: "abc"\r\nTransfer-Encoding: chunked\r\n'
        reply = transport._parse(_in_chunks(b'8\r\n{"ok":1}\r\n0\r\n\r\n', head))

        assert (reply.status, reply.body, reply.etag) == (200, '{"ok":1}', '"abc"')

    def test_a_body_in_several_chunks_is_joined_in_order(self) -> None:
        raw = _in_chunks(b'2\r\n{"\r\n3\r\nok"\r\n3\r\n:1}\r\n0\r\n\r\n')

        assert transport._parse(raw).body == '{"ok":1}'

    @pytest.mark.parametrize(
        ("size", "count"),
        [
            ("a", 10),
            ("A", 10),
            ("1a", 26),
            ("1A", 26),
            ("fF", 255),
            ("0010", 16),
            ("000000000000001b", 27),
        ],
    )
    def test_a_size_is_hex_digits_in_either_case(self, size: str, count: int) -> None:
        body = "x" * count
        raw = _in_chunks(f"{size}\r\n{body}\r\n0\r\n\r\n".encode())

        assert transport._parse(raw).body == body

    @pytest.mark.parametrize("last", ["0", "000", "0000000000000000"])
    def test_a_body_of_the_last_chunk_alone_is_empty(self, last: str) -> None:
        assert transport._parse(_in_chunks(f"{last}\r\n\r\n".encode())).body == ""

    def test_a_character_split_across_chunks_decodes(self) -> None:
        # Decoded a chunk at a time, each half is a byte that is no UTF-8 by itself.
        first, second = "é".encode()
        raw = _in_chunks(
            b"1\r\n" + bytes([first]) + b"\r\n1\r\n" + bytes([second]) + b"\r\n0\r\n\r\n"
        )

        assert transport._parse(raw).body == "é"

    def test_a_body_that_is_not_utf_8_is_refused_in_chunks_as_under_a_length(self) -> None:
        with pytest.raises(ProtocolError, match="not UTF-8"):
            transport._parse(_in_chunks(b"1\r\n\xff\r\n0\r\n\r\n"))

    @pytest.mark.parametrize(
        "field",
        [
            "Transfer-Encoding: Chunked",
            "transfer-encoding:CHUNKED",
            "Transfer-Encoding: \t chunked \t ",
        ],
    )
    def test_the_encoding_is_named_without_case_and_with_spaces_around_it(
        self, field: str
    ) -> None:
        raw = _in_chunks(b"2\r\n{}\r\n0\r\n\r\n", f"{field}\r\n")

        assert transport._parse(raw).body == "{}"

    @pytest.mark.parametrize(
        "size",
        [
            pytest.param("+7", id="a plus sign"),
            pytest.param("-7", id="a minus sign"),
            pytest.param("0x7", id="a prefix"),
            pytest.param("0_7", id="an underscore"),
            pytest.param(" 7", id="a space before"),
            pytest.param("7 ", id="a space after"),
            pytest.param("", id="no digit"),
            pytest.param("0" * 16 + "7", id="more digits than a size is read from"),
            pytest.param("٢", id="a digit beyond ASCII"),
            pytest.param("7;name=value", id="an extension"),
        ],
    )
    def test_a_size_is_hex_digits_and_nothing_int_reads_besides(self, size: str) -> None:
        # `int` with a base of sixteen takes a sign, a prefix, an underscore, white space and
        # digits beyond ASCII, and each is a size a peer never wrote.
        raw = _in_chunks(f"{size}\r\n1234567\r\n0\r\n\r\n".encode())

        with pytest.raises(ProtocolError, match="not a chunk size"):
            transport._parse(raw)

    @pytest.mark.parametrize(
        "body",
        [
            pytest.param(b"7;", id="an extension begun"),
            pytest.param(b"0" * 17, id="more digits than a size is read from"),
            pytest.param(b"7\rx", id="a carriage return and no line feed"),
        ],
    )
    def test_a_size_line_is_refused_at_the_byte_that_breaks_it(self, body: bytes) -> None:
        # Not as an answer cut short, which is what waiting for the rest of the line would make
        # of it: asking again reads the same line.
        with pytest.raises(ProtocolError, match="not a chunk size"):
            transport._parse(_in_chunks(body))

    @pytest.mark.parametrize(
        ("body", "refusal"),
        [
            pytest.param(b"7\n1234567\n0\n\n", "not a chunk size", id="bare line feeds"),
            pytest.param(
                b"7\r\n1234567890\r\n0\r\n\r\n",
                "not followed by the line end that closes the chunk",
                id="more bytes than the size",
            ),
            pytest.param(
                b"7\r\n1234567\n0\r\n\r\n",
                "not followed by the line end that closes the chunk",
                id="a chunk closed by a bare line feed",
            ),
            pytest.param(
                b"7\r\n1234567\r0\r\n\r\n",
                "not followed by the line end that closes the chunk",
                id="a chunk closed by a carriage return alone",
            ),
            pytest.param(b"0\r\nExpires: never\r\n\r\n", "reads no trailer", id="a trailer"),
            pytest.param(
                b"0\r\n\n", "reads no trailer", id="a last chunk ended by a bare line feed"
            ),
            pytest.param(
                b"0\r\n\r\r\n",
                "reads no trailer",
                id="a carriage return where the last line feed belongs",
            ),
            pytest.param(
                b"2\r\n{}\r\n0\r\n\r\n\r\n",
                "goes on after the chunk that ends it",
                id="bytes after the last line end",
            ),
            pytest.param(
                b"0\r\n\r\n0\r\n\r\n", "goes on after the chunk that ends it", id="a second end"
            ),
        ],
    )
    def test_a_body_the_grammar_does_not_allow_is_refused(self, body: bytes, refusal: str) -> None:
        with pytest.raises(ProtocolError, match=refusal):
            transport._parse(_in_chunks(body))

    @pytest.mark.parametrize(
        ("head", "refusal"),
        [
            pytest.param(
                "Content-Length: 13\r\nTransfer-Encoding: chunked\r\n",
                "a Transfer-Encoding beside a Content-Length",
                id="a length ahead of it",
            ),
            pytest.param(
                "Transfer-Encoding: chunked\r\nContent-Length: 13\r\n",
                "a Transfer-Encoding beside a Content-Length",
                id="a length after it",
            ),
            pytest.param(
                "Transfer-Encoding: chunked\r\ntransfer-encoding: chunked\r\n",
                "a Transfer-Encoding more than once",
                id="named twice",
            ),
            pytest.param(
                "Transfer-Encoding: gzip, chunked\r\n",
                "not a transfer encoding this client reads: 'gzip, chunked'",
                id="a coding ahead of it",
            ),
            pytest.param(
                "Transfer-Encoding: chunked, chunked\r\n",
                "not a transfer encoding this client reads",
                id="chunked twice over",
            ),
            pytest.param(
                "Transfer-Encoding: identity\r\n",
                "not a transfer encoding this client reads: 'identity'",
                id="identity",
            ),
            pytest.param(
                "Transfer-Encoding:\r\n", "not a transfer encoding this client reads", id="no value"
            ),
        ],
    )
    def test_a_head_that_frames_an_answer_some_other_way_is_refused(
        self, head: str, refusal: str
    ) -> None:
        # The body reads under either framing the head names, so the head alone is what is
        # refused.
        with pytest.raises(ProtocolError, match=refusal):
            transport._parse(_in_chunks(b"2\r\n{}\r\n0\r\n\r\n", head))

    @pytest.mark.parametrize(
        ("body", "stopped"),
        [
            pytest.param(b"1", "inside the size line of a chunk", id="inside a size"),
            pytest.param(
                b"7\r", "inside the size line of a chunk", id="inside the line end of a size"
            ),
            pytest.param(
                b"7\r\n1234", "3 bytes short of a chunk of 7", id="inside the bytes of a chunk"
            ),
            pytest.param(
                b"7\r\n1234567",
                "before the line end that closes a chunk",
                id="after the bytes of a chunk",
            ),
            pytest.param(
                b"7\r\n1234567\r",
                "before the line end that closes a chunk",
                id="inside the line end of a chunk",
            ),
            pytest.param(b"", "before its last chunk", id="before any chunk"),
            pytest.param(b"7\r\n1234567\r\n", "before its last chunk", id="before the last chunk"),
            pytest.param(
                b"7\r\n1234567\r\n0",
                "inside the size line of a chunk",
                id="inside the size of the last chunk",
            ),
            pytest.param(
                b"7\r\n1234567\r\n0\r\n",
                "before the line end that closes its last chunk",
                id="after the size line of the last chunk",
            ),
            pytest.param(
                b"0\r\n\r",
                "before the line end that closes its last chunk",
                id="inside the last line end",
            ),
        ],
    )
    def test_a_body_cut_short_is_told_from_a_whole_body(self, body: bytes, stopped: str) -> None:
        # Read to the close, each of these is a complete answer holding less than was sent.
        with pytest.raises(TransportError, match=f"the answer stopped {stopped}$"):
            transport._parse(_in_chunks(body))

    def test_a_walk_goes_on_from_where_it_stopped_however_the_answer_is_split(self) -> None:
        # The test does what a read does with the walker, at every place a read could end. The
        # second walk is handed the bytes the first walk examined overwritten, which a read never
        # does, so that a walker going back over them is refused by what it finds there.
        answer = _in_chunks(b'1a\r\n{"name": "something long"}\r\n0\r\n\r\n')
        body_at = answer.index(b"\r\n\r\n") + 4

        for cut in range(body_at, len(answer)):
            data = bytearray()
            chunks = transport._ChunkedBody(body_at, data)

            assert not chunks.walk(answer[:cut])
            assert chunks.walk(b"!" * cut + answer[cut:])
            assert data == b'{"name": "something long"}'


class TestConnecting:
    def test_nothing_listening_is_a_transport_error_rather_than_an_os_error(self) -> None:
        context = transport.unpaired_context()

        # Port 1 on loopback, which nothing this test could be racing has any reason to hold.
        with pytest.raises(TransportError, match="nothing is listening"), transport.connect(
            1, context, "x.y.kpg", connection_timeout=2.0
        ):
            pass  # pragma: no cover, the connect is what raises

    def test_the_name_this_client_chose_is_what_the_gate_sees(
        self, gate: FakeGate, answers: Answers
    ) -> None:
        gate.handler = answers(200, {"ok": True})
        context = transport.unpaired_context()

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            connection.send("GET", "/gate/whoami")

        assert gate.names == ["abc.def.kpg"]

    def test_the_certificate_is_readable_before_the_body_is_written(
        self, gate: FakeGate, host: Issued, answers: Answers
    ) -> None:
        # The whole reason this is not `http.client`: the pairing body is a proof over these bytes.
        gate.handler = answers(200, {"ok": True})
        context = transport.unpaired_context()

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            assert connection.server_certificate == host.der

    def test_a_request_and_its_answer_survive_the_round_trip(
        self, gate: FakeGate, answers: Answers
    ) -> None:
        gate.handler = answers(201, {"read": "it"})
        context = transport.unpaired_context()

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            reply = connection.send("POST", "/pair/hello", '{"proof":"x"}')

        assert (reply.status, reply.json()) == (201, {"read": "it"})
        assert gate.requests == [("POST", "/pair/hello")]

    def test_nothing_older_than_tls_13_is_offered(self, gate: FakeGate, answers: Answers) -> None:
        gate.handler = answers(200, {"ok": True})
        context = transport.unpaired_context()

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            assert connection._socket.version() == "TLSv1.3"


class TestDialing:
    """The call that makes the socket, the standard library's unless a caller gives another."""

    def test_the_dial_is_handed_the_host_the_port_and_the_timeout(
        self, gate: FakeGate, answers: Answers
    ) -> None:
        # The host need not be anything this machine resolves: it is the dial's to read. This one
        # reaches the gate whatever it was asked, which is what a relay or a proxy does.
        gate.handler = answers(200, {"ok": True})
        asked: list[tuple[str, int, float]] = []

        def dial(host: str, port: int, timeout: float) -> socket.socket:
            asked.append((host, port, timeout))
            return socket.create_connection((transport.LOOPBACK, gate.port), timeout=timeout)

        with transport.connect(
            gate.port,
            transport.unpaired_context(),
            "abc.def.kpg",
            host="gate.invalid",
            connection_timeout=PEER_TIMEOUT,
            dial=dial,
        ) as connection:
            assert connection.send("GET", "/gate/whoami").status == 200

        assert asked == [("gate.invalid", gate.port, PEER_TIMEOUT)]

    def test_a_socket_dialed_blocking_is_held_to_the_timeout_all_the_same(
        self, gate: FakeGate, answers: Answers
    ) -> None:
        # The timeout bounds the handshake and each read, whatever made the socket, so a dial
        # that hands back a blocking one cannot take that bound away.
        gate.handler = answers(200, {"ok": True})

        def blocking(host: str, port: int, timeout: float) -> socket.socket:
            made = socket.create_connection((host, port))
            made.settimeout(None)
            return made

        with transport.connect(
            gate.port, transport.unpaired_context(), "abc.def.kpg", connection_timeout=PEER_TIMEOUT,
            dial=blocking,
        ) as connection:
            assert connection._socket.gettimeout() == PEER_TIMEOUT

    def test_a_dial_that_fails_is_a_transport_error_naming_the_host_and_the_port(self) -> None:
        def refusing(host: str, port: int, timeout: float) -> socket.socket:
            raise ConnectionRefusedError("refused by an invented relay")

        with pytest.raises(TransportError, match=r"gate\.invalid:45678.*invented relay"), (
            transport.connect(
                45678, transport.unpaired_context(), "x.y.kpg", host="gate.invalid",
                dial=refusing,
            )
        ):
            pass  # pragma: no cover, the dial is what raises

    def test_a_dial_that_hands_back_a_closed_socket_is_a_transport_error(self) -> None:
        # Setting a closed socket's timeout raises a bare `OSError`, measured on Windows as
        # `WinError 10038`, which is no `GateError`. No handshake was tried, so the message names
        # the socket rather than sending the reader to the gate's certificates.
        def closed(host: str, port: int, timeout: float) -> socket.socket:
            made = socket.socket()
            made.close()
            return made

        with pytest.raises(
            TransportError, match="the socket dial handed back could not be used"
        ), transport.connect(45678, transport.unpaired_context(), "x.y.kpg", dial=closed):
            pass  # pragma: no cover, the timeout is what raises

    def test_a_dial_that_hands_back_a_socket_never_connected_is_a_transport_error(self) -> None:
        # TLS wraps such a socket without a word, and reading the certificate off it raised a bare
        # `OSError`, measured on Windows as `WinError 10057`, with the socket left open.
        made: list[socket.socket] = []

        def unconnected(host: str, port: int, timeout: float) -> socket.socket:
            made.append(socket.socket())
            return made[-1]

        with pytest.raises(
            TransportError, match="the socket dial handed back could not be used"
        ), transport.connect(45678, transport.unpaired_context(), "x.y.kpg", dial=unconnected):
            pass  # pragma: no cover, asking for the peer is what raises

        assert made[0].fileno() == -1

    def test_a_dial_that_hands_back_a_datagram_socket_is_a_programming_error(self) -> None:
        # TLS refused such a socket with `NotImplementedError`, leaving it open.
        made: list[socket.socket] = []

        def datagram(host: str, port: int, timeout: float) -> socket.socket:
            made.append(socket.socket(socket.AF_INET, socket.SOCK_DGRAM))
            return made[-1]

        with pytest.raises(TypeError, match="dial returned a SOCK_DGRAM socket rather than"), (
            transport.connect(45678, transport.unpaired_context(), "x.y.kpg", dial=datagram)
        ):
            pass  # pragma: no cover, the dial is what raises

        assert made[0].fileno() == -1

    def test_a_server_that_sends_no_certificate_leaves_nothing_open(
        self, gate: FakeGate, monkeypatch: pytest.MonkeyPatch
    ) -> None:
        # A server cannot do this under TLS 1.3, and something else on the port could still try.
        closed: list[bool] = []
        close = ssl.SSLSocket.close

        def recorded(wrapped: ssl.SSLSocket) -> None:
            # The gate's own sockets close through here too, on threads of their own.
            if not wrapped.server_side:
                closed.append(True)
            close(wrapped)

        monkeypatch.setattr(ssl.SSLSocket, "getpeercert", lambda wrapped, binary_form=False: b"")
        monkeypatch.setattr(ssl.SSLSocket, "close", recorded)

        with pytest.raises(TransportError, match="the server sent no certificate"), (
            transport.connect(gate.port, transport.unpaired_context(), "x.y.kpg")
        ):
            pass  # pragma: no cover, reading the certificate is what raises

        assert closed == [True]

    def test_a_dial_that_hands_back_no_socket_is_a_programming_error(self) -> None:
        def wrong(host: str, port: int, timeout: float) -> socket.socket:
            return cast(socket.socket, "a socket, in a manner of speaking")

        with pytest.raises(TypeError, match="dial returned an object of type str"), (
            transport.connect(45678, transport.unpaired_context(), "x.y.kpg", dial=wrong)
        ):
            pass  # pragma: no cover, the dial is what raises

    def test_an_object_a_dial_hands_back_in_place_of_a_socket_is_closed(self) -> None:
        # Something socket-like from another library, which owns a descriptor of its own.
        closed: list[bool] = []

        class Wrapper:
            def close(self) -> None:
                closed.append(True)

        def wrong(host: str, port: int, timeout: float) -> socket.socket:
            return cast(socket.socket, Wrapper())

        with pytest.raises(TypeError, match="object of type Wrapper"), transport.connect(
            45678, transport.unpaired_context(), "x.y.kpg", dial=wrong
        ):
            pass  # pragma: no cover, the dial is what raises

        assert closed == [True]

    def test_a_dial_that_is_not_callable_is_refused_before_anything(self) -> None:
        with pytest.raises(ValueError, match="dial is a callable"):
            transport.dial_limit(cast(Any, "127.0.0.1"))

        assert transport.dial_limit(transport.create_connection) is transport.create_connection

    def test_a_context_offering_more_than_tls_13_is_refused_before_anything(self) -> None:
        older = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
        older.minimum_version = ssl.TLSVersion.TLSv1_2
        older.maximum_version = ssl.TLSVersion.TLSv1_3

        def dial(host: str, port: int, timeout: float) -> socket.socket:  # pragma: no cover
            raise AssertionError("nothing is dialed for a context that is refused")

        with pytest.raises(ValueError, match="TLSv1_2 to TLSv1_3"), transport.connect(
            45678, older, "x.y.kpg", dial=dial
        ):
            pass  # pragma: no cover, the context is what raises

        unpaired = transport.unpaired_context()
        assert transport.pinned_context(unpaired) is unpaired


class TestPinning:
    def test_a_paired_client_reaches_a_gate_serving_under_its_own_authority(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued, answers: Answers
    ) -> None:
        gate.handler = answers(200, {"ok": True})
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            assert connection.send("GET", "/gate/whoami").status == 200

    def test_a_certificate_from_a_foreign_authority_fails_the_handshake(
        self, gate: FakeGate, tmp_path: Path, client_certificate: Issued
    ) -> None:
        # The plugin's side of this checks the anchor's bytes and its signature itself, `AnchorPin`,
        # and answers a foreign client certificate `401` after the handshake. Here the trust store
        # holds one certificate and nothing else, so the handshake is where it ends.
        stranger = Authority(tmp_path / "stranger")
        context = transport.paired_context(stranger.pem, client_certificate.pem)

        with pytest.raises(TransportError, match="handshake failed"), transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ):
            pass  # pragma: no cover, the handshake is what raises

    def test_the_rotating_name_is_not_checked_against_the_certificate(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued, answers: Answers
    ) -> None:
        # The certificate names `CN=host`, and the name the client asks for is another on every
        # connection. A client that checked the name would refuse every honest gate.
        gate.handler = answers(200, {"ok": True})
        context = transport.paired_context(authority.pem, client_certificate.pem)

        assert context.check_hostname is False
        assert context.verify_mode == ssl.CERT_REQUIRED

        with transport.connect(
            gate.port, context, "nothing.like.it.kpg", connection_timeout=PEER_TIMEOUT
        ) as open_:
            assert open_.send("GET", "/gate/whoami").status == 200

    def test_a_client_certificate_of_the_same_authority_is_not_a_host(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # `CA.md` §215: the authority that signs the host signs every client too, so without the
        # `serverAuth` check any client could answer as the gate to every other. The check is
        # OpenSSL's, made for any context built for a client, and this is what would notice it
        # going. Matched on the reason, so that no other failure passes for it.
        gate.serve_with(client_certificate)
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with pytest.raises(TransportError, match=r"handshake failed.*purpose"), transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ):
            pass  # pragma: no cover, the handshake is what raises

    @pytest.mark.parametrize(
        ("valid", "reason"),
        [
            ((dt.timedelta(hours=-3), dt.timedelta(hours=-1)), "expired"),
            ((dt.timedelta(hours=1), dt.timedelta(hours=3)), "not yet valid"),
        ],
        ids=["expired", "not yet valid"],
    )
    def test_a_host_certificate_outside_its_dates_is_refused(
        self,
        valid: tuple[dt.timedelta, dt.timedelta],
        reason: str,
        gate: FakeGate,
        authority: Authority,
        client_certificate: Issued,
    ) -> None:
        # The dates are the one bound on how long a host or responder key that leaked, from an
        # old copy of the database or out of memory, can answer as the gate: the client pins the
        # authority and nothing else, and no host certificate is ever revoked. OpenSSL makes the
        # check, and nothing written here would notice it going, a verification written by hand
        # to tell expiry from a foreign authority least of all.
        dated = authority.issue(
            "host", x509.oid.ExtendedKeyUsageOID.SERVER_AUTH, "dated.pem", valid=valid
        )
        gate.serve_with(dated)
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with pytest.raises(TransportError, match=f"handshake failed.*{reason}"), transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ):
            pass  # pragma: no cover, the handshake is what raises

    def test_an_authority_and_a_host_good_for_a_hundred_years_are_accepted(
        self, tmp_path: Path, answers: Answers
    ) -> None:
        # A hundred years is the end the operator named for an authority and its host if the end
        # of year 9999 could not be read back, and on .NET Framework it cannot:
        # `LongLivedCertificateTests` on the plugin's side. OpenSSL holds the host to its dates
        # here, so this is what would notice it refusing so late a one, and `cryptography` has to
        # read the end exactly, in a zone ahead of UTC as well.
        century = dt.timedelta(days=36524)
        lasting = Authority(tmp_path / "century", lifetime=century)
        host = lasting.issue(
            "host",
            x509.oid.ExtendedKeyUsageOID.SERVER_AUTH,
            "host.pem",
            valid=(dt.timedelta(minutes=-5), century),
        )
        client = lasting.issue(
            "agent-invented", x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH, "client.pem"
        )

        with FakeGate(host, lasting.pem) as gate:
            gate.handler = answers(200, {"ok": True})
            context = transport.paired_context(lasting.pem, client.pem)

            with transport.connect(
                gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
            ) as connection:
                assert connection.send("GET", "/gate/whoami").status == 200

        end = host.certificate.not_valid_after_utc
        assert end.year - dt.datetime.now(dt.UTC).year in (99, 100)
        assert end.astimezone(dt.timezone(dt.timedelta(hours=14))) == end


class TestTheResponder:
    """The identity a locked database answers with, and what this client will do with it."""

    def test_a_marked_certificate_is_recognized(self, responder: Issued) -> None:
        assert transport._responder(responder.der)

    def test_the_certificate_an_open_database_answers_with_is_not(self, host: Issued) -> None:
        # It carries no subject alternative name at all, which is the ordinary case and has to
        # cost nothing: a client that took this for a responder would refuse every honest gate.
        assert not transport._responder(host.der)

    def test_bytes_that_are_not_a_certificate_are_not_one(self) -> None:
        # Unreachable through a handshake, since the peer's certificate parsed to get there.
        # The answer still has to be a `bool` rather than whatever `x509` raises.
        assert not transport._responder(b"not a certificate at all")

    def test_no_request_is_sent_over_a_responder(
        self, gate: FakeGate, responder: Issued, authority: Authority, client_certificate: Issued
    ) -> None:
        # `CA.md` §208: the marker is there so a client can refuse to send real requests over an
        # identity that can only answer that the database is locked. Refusing after the answer would
        # have handed over the request first, and a request body is what it was going to store.
        gate.serve_with(responder)
        gate.handler = lambda path, body, client: (200, '{"password": "fabricated"}')
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(DatabaseLocked, match="responder identity") as refused:
            connection.send("PUT", "/entries/abc/fields/Password", '{"value":"secret"}')

        assert gate.requests == [], "nothing reached the gate at all"
        assert refused.value.error == "locked", "the word a `503 locked` carries, read off nothing"


class TestARequestLineThatCannotBeSent:
    """A path is caller data, and a request line it cannot be is refused here rather than sent."""

    def test_a_path_carrying_a_line_break_is_refused(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued, answers: Answers
    ) -> None:
        # Otherwise the caller writes the whole head the gate parses: its own `Host`,
        # `Content-Type` and `Content-Length` land in the tail and are never read.
        gate.handler = answers(200, {"ok": True})
        context = transport.paired_context(authority.pem, client_certificate.pem)
        smuggled = "/gate/status\r\nX-Injected: yes\r\n\r\nGET /elsewhere HTTP/1.1"

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(ProtocolError, match="request line cannot"):
            connection.send("GET", smuggled)

        assert gate.requests == [], "nothing reached the gate at all"

    def test_a_path_outside_ascii_is_refused_as_a_gate_error(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued, answers: Answers
    ) -> None:
        # `encode("ascii")` would raise `UnicodeEncodeError`, which is a `ValueError`: outside this
        # library's one root, so a caller wrapping a session in `except GateError` would miss it.
        gate.handler = answers(200, {"ok": True})
        context = transport.paired_context(authority.pem, client_certificate.pem)

        # cspell:ignore über
        beyond = "/groups/über"

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(ProtocolError, match="not a path"):
            connection.send("GET", beyond)

    @pytest.mark.parametrize(
        ("path", "refusal"),
        [
            # Each of the first ten was sent and came back as the gate's `400`, which spent a
            # connection to be told.
            ("/a\x01b", "request line cannot"),
            ("/a\x7fb", "request line cannot"),
            ('/a"b', "request line cannot"),
            ("/a#b", "request line cannot"),
            ("/a<b", "request line cannot"),
            ("/a{b", "request line cannot"),
            ("/a|b", "request line cannot"),
            ("/a\\b", "request line cannot"),
            ("/a b", "request line cannot"),
            ("/a?b c", "request line cannot"),
            ("/a%zz", "does not begin an escape"),
            ("/a%2G", "does not begin an escape"),
            ("/a%4", "does not begin an escape"),
            ("/a%", "does not begin an escape"),
        ],
        ids=[
            "a control", "DEL", "a quote", "a hash", "an angle", "a brace", "a bar", "a backslash",
            "a space", "a space in the query",
            "a percent that begins no escape, before no hex digit",
            "a percent that begins no escape, before a hex digit and a letter that is none",
            "a percent that begins no escape, before one hex digit",
            "a percent that begins no escape, at the end",
        ],
    )
    def test_a_path_holding_what_rfc_3986_does_not_allow_is_refused(
        self, path: str, refusal: str
    ) -> None:
        with pytest.raises(ProtocolError, match=refusal):
            transport._check("GET", path)

    @pytest.mark.parametrize(
        "path",
        [
            "/groups/root/entries?includeExpired=false",
            "/entries/0a1b/attachments/a%2Fb%C3%A9",
            "/x/y:z@w!$&'()*+,;=-._~",
            "/x?y=a/b?c",
        ],
    )
    def test_a_path_the_grammar_allows_is_sent(self, path: str) -> None:
        transport._check("GET", path)

    def test_a_method_that_is_not_one_is_refused(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued, answers: Answers
    ) -> None:
        gate.handler = answers(200, {"ok": True})
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(ProtocolError, match="not a method"):
            connection.send("GET /elsewhere HTTP/1.1", "/gate/status")


class TestTheAnswerIsFramedRatherThanEnded:
    """The gate frames its answers. Believing the close instead cannot tell short from complete."""

    def test_a_body_shorter_than_its_own_length_is_refused(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # A budget expiring mid-write looks like this from here. Read to EOF, this is a complete
        # `200` with an empty body, which `GateClient.send` turns into an empty object.
        gate.truncate = 4
        gate.handler = lambda path, body, client: (200, '{"name": "something long"}')
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(TransportError, match="short of its own content length"):
            connection.send("GET", "/gate/whoami")

    def test_an_answer_that_declares_no_length_is_taken_from_a_head_alone(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # RFC 9110 section 9.3.2 permits the missing length on the answer to a HEAD, which has no
        # body. A GET answered so could be cut short anywhere and read as whole.
        gate.declare = ""
        gate.handler = lambda path, body, client: (200, "")
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            assert connection.send("HEAD", "/gate/whoami").status == 200

        with (
            transport.connect(
                gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
            ) as connection,
            pytest.raises(ProtocolError, match="does not state how long it is"),
        ):
            connection.send("GET", "/gate/whoami")

    def test_a_length_that_is_not_a_number_is_refused(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        gate.declare = "nonsense"
        gate.handler = lambda path, body, client: (200, '{"ok": true}')
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(ProtocolError, match="not a content length"):
            connection.send("GET", "/gate/whoami")

    def test_a_peer_that_frames_and_does_not_close_is_answered_at_once(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # Reading to the close would wait out the whole timeout here and then throw away an answer
        # it already held complete. The frame is what shows that the answer is whole.
        gate.linger = 5.0
        gate.handler = lambda path, body, client: (200, '{"ok": true}')
        context = transport.paired_context(authority.pem, client_certificate.pem)

        started = time.monotonic()
        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            assert connection.send("GET", "/gate/whoami").body == '{"ok": true}'

        assert time.monotonic() - started < 3.0, "it did not wait for a close it did not need"

    def test_an_answer_over_the_limit_it_was_given_fails_whole(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # Refused rather than cut short: a listing missing its tail would read as a complete one.
        gate.handler = lambda path, body, client: (200, '{"pad": "' + "x" * 4096 + '"}')
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port,
            context,
            "abc.def.kpg",
            connection_timeout=PEER_TIMEOUT,
            max_response_kilobytes=1,
        ) as connection, pytest.raises(
            ProtocolError, match=r"over 1 kilobyte.*max_response_kilobytes"
        ):
            connection.send("GET", "/gate/whoami")

    def test_an_answer_under_the_limit_it_was_given_is_read(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        body = '{"pad": "' + "x" * 4096 + '"}'
        gate.handler = lambda path, sent, client: (200, body)
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port,
            context,
            "abc.def.kpg",
            connection_timeout=PEER_TIMEOUT,
            max_response_kilobytes=8,
        ) as connection:
            assert connection.send("GET", "/gate/whoami").body == body

    def test_a_kilobyte_is_1024_bytes_of_what_came_off_the_wire(self, host: Issued) -> None:
        # The head counts, as every byte received does, so each answer here is measured whole,
        # and sent by a peer that writes the bytes it is given, so that the head counted here
        # is the head that arrives. An answer of exactly 1024 bytes is read under a limit of 1,
        # and a byte more is over it: a kilobyte of 1000 bytes refuses the first, and so does a
        # limit that refuses an answer of exactly its size.
        def whole(size: int) -> tuple[bytes, str]:
            # The length is three digits in both answers, which the comparison below holds.
            body = "x" * (size - len(b"HTTP/1.1 200 OK\r\nContent-Length: 000\r\n\r\n"))
            answer = f"HTTP/1.1 200 OK\r\nContent-Length: {len(body)}\r\n\r\n{body}".encode()
            assert len(answer) == size
            return answer, body

        def asked(port: int) -> str:
            with transport.connect(
                port,
                transport.unpaired_context(),
                "abc.def.kpg",
                connection_timeout=PEER_TIMEOUT,
                max_response_kilobytes=1,
            ) as connection:
                return connection.send("GET", "/gate/whoami").body

        at_the_limit, body = whole(1024)
        with _peer(host, [at_the_limit]) as port:
            assert asked(port) == body

        a_byte_over, _ = whole(1025)
        with _peer(host, [a_byte_over]) as port, pytest.raises(
            ProtocolError, match="over 1 kilobyte"
        ):
            asked(port)

    @pytest.mark.parametrize("limit", [0, -1])
    def test_a_limit_nothing_fits_under_is_refused_before_dialing(
        self, limit: int, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with pytest.raises(ValueError, match="kilobytes, 1 or more"), transport.connect(
            gate.port, context, "abc.def.kpg", max_response_kilobytes=limit
        ):
            pass

        assert gate.names == [], "no handshake was begun"

    def test_the_default_limits_are_the_module_s_own(self) -> None:
        # The names a caller compares against, as `DEFAULT_CONNECTION_TIMEOUT` is for the socket:
        # what a read takes unless it is told otherwise, and what everything else is read under.
        assert transport.MAX_RESPONSE_KILOBYTES == 4096
        assert transport.BOUNDED_RESPONSE_KILOBYTES == 4096
        default = transport.MAX_RESPONSE_KILOBYTES
        assert transport.response_limit(default) == default

    def test_a_connection_given_no_limit_reads_under_the_bounded_limit(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # A pairing, a renewal and a write are read under this limit. No setting reaches a
        # connection that was given none, so the refusal names none. A caller sent to the reads'
        # setting from here would raise something a pairing does not take.
        over = transport.BOUNDED_RESPONSE_KILOBYTES * 1024
        gate.handler = lambda path, sent, client: (200, '"' + "x" * over + '"')
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(
            ProtocolError, match=r"over 4096 kilobytes.*No setting raises"
        ) as refused:
            connection.send("GET", "/gate/whoami")

        assert "max_response_kilobytes" not in str(refused.value)

    def test_a_limit_is_given_to_a_connection_by_keyword_alone(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # A number handed by position names no unit, so it is refused rather than read as that
        # many kilobytes: a number of bytes taken so would be a limit 1024 times what was meant.
        context = transport.paired_context(authority.pem, client_certificate.pem)
        by_position: Any = transport.connect

        with pytest.raises(TypeError, match="positional"):
            by_position(gate.port, context, "abc.def.kpg", transport.LOOPBACK, 10.0, 1048576)

        for taking in (transport.connect, transport.Connection.__init__):
            limit = inspect.signature(taking).parameters["max_response_kilobytes"]
            assert limit.kind is inspect.Parameter.KEYWORD_ONLY
            assert limit.default is None

        assert gate.names == [], "nothing was dialed"

    def test_the_pairing_timeout_outlasts_what_the_plugin_may_take(self) -> None:
        # Every wait ahead of the answer that has a number: the screen, the dialog and its
        # grace, KeePass settling once the operator has approved, which `GateOptionsTests` sums
        # against the gate's own 360 seconds, and then the writer's lock and its turn, after which
        # the gate holds the connection through the save. A client that hangs up first loses the
        # answer to a pairing the gate has already spent the invitation and written the record for.
        assert transport.PAIRING_CONNECTION_TIMEOUT > 120.0 + 120.0 + 15.0 + 2.0 + 20.0 + 30.0
        assert transport.PAIRING_CONNECTION_TIMEOUT > transport.DEFAULT_CONNECTION_TIMEOUT


class TestAWaitOnThePeer:
    """A read waits on the peer in short waits, so that Ctrl+C ends it on every platform.

    Windows does not wake a wait on a socket for a console's Ctrl+C: the interrupt is noted, and
    acted on only once the wait returns, which for a pairing or a renewal is once the operator has
    answered. `_thread.interrupt_main` notes an interrupt the same way and wakes nothing, on every
    platform, so the interrupts here are made with it.
    """

    def test_an_interrupt_ends_the_wait_before_the_peer_answers(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # `pair` and `renew` wait here while the operator reads the dialog. Taken only once the
        # answer had arrived, an interrupt threw away an identity the gate had just admitted.
        released = threading.Event()
        answered = threading.Event()

        def holding(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            # Long enough after the request for the client to be waiting on the answer.
            time.sleep(0.3)
            _thread.interrupt_main()
            released.wait(5.0)
            answered.set()
            return 200, '{"ok": true}'

        gate.handler = holding
        context = transport.paired_context(authority.pem, client_certificate.pem)

        try:
            with transport.connect(
                gate.port, context, "abc.def.kpg", connection_timeout=60.0
            ) as connection, pytest.raises(KeyboardInterrupt):
                connection.send("GET", "/gate/whoami")
            answered_first = answered.is_set()
        finally:
            released.set()

        assert not answered_first, "the interrupt was taken only once the peer had answered"

    @pytest.mark.parametrize("interrupted", [True, False])
    def test_a_handshake_never_answered_ends_with_an_interrupt_or_its_timeout(
        self, authority: Authority, client_certificate: Issued, interrupted: bool
    ) -> None:
        # A peer that takes the connection and stays silent held a Ctrl+C for the whole timeout,
        # six minutes of it for a pairing.
        context = transport.paired_context(authority.pem, client_certificate.pem)
        timer = threading.Timer(0.3, _thread.interrupt_main)

        with socket.create_server(("127.0.0.1", 0)) as silent:
            started = time.monotonic()
            if interrupted:
                timer.start()
            with pytest.raises(KeyboardInterrupt if interrupted else TransportError), (
                transport.connect(
                    silent.getsockname()[1],
                    context,
                    "abc.def.kpg",
                    connection_timeout=10.0 if interrupted else 1.5,
                )
            ):
                pass
            waited = time.monotonic() - started

        assert waited < 5.0 if interrupted else waited >= 1.4

    def test_a_read_still_waits_out_its_whole_timeout(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # The timeout is the read's own, however many short waits it takes: a short wait running
        # out is not the read running out.
        released = threading.Event()

        def holding(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            released.wait(10.0)
            return 200, '{"ok": true}'

        gate.handler = holding
        context = transport.paired_context(authority.pem, client_certificate.pem)

        try:
            with transport.connect(
                gate.port, context, "abc.def.kpg", connection_timeout=1.5
            ) as connection:
                started = time.monotonic()
                with pytest.raises(TransportError, match="timed out"):
                    connection.send("GET", "/gate/whoami")
                waited = time.monotonic() - started
        finally:
            released.set()

        assert waited >= 1.5

    def test_an_answer_that_arrives_after_several_short_waits_is_read(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        # A read of TLS that ran out of time is taken up again where it stopped, and the socket is
        # left with the timeout it was given.
        def slow(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            time.sleep(1.2)
            return 200, '{"ok": true}'

        gate.handler = slow
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection:
            assert connection.send("GET", "/gate/whoami").body == '{"ok": true}'
            assert connection._socket.gettimeout() == PEER_TIMEOUT


class TestAnAnswerInChunks:
    """An answer in chunks is whole at its last chunk, wherever the sends fall in it."""

    HEAD = b"HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n"

    @staticmethod
    def _ask(
        port: int, max_response_kilobytes: int = transport.MAX_RESPONSE_KILOBYTES
    ) -> str:
        with transport.connect(
            port,
            transport.unpaired_context(),
            "abc.def.kpg",
            connection_timeout=PEER_TIMEOUT,
            max_response_kilobytes=max_response_kilobytes,
        ) as connection:
            return connection.send("GET", "/gate/whoami").body

    def test_the_answer_is_returned_while_the_peer_holds_the_connection_open(
        self, host: Issued
    ) -> None:
        # Reading to the close would wait out the whole timeout here and then throw away an answer
        # it already held complete. The last chunk is what makes the answer whole.
        started = time.monotonic()
        with _peer(host, [self.HEAD + b'c\r\n{"ok": true}\r\n0\r\n\r\n'], hold=True) as port:
            assert self._ask(port) == '{"ok": true}'
            waited = time.monotonic() - started

        assert waited < 3.0, "it did not wait for a close it did not need"

    def test_chunks_split_across_sends_in_awkward_places_are_read(self, host: Issued) -> None:
        # A size, the line end after it, the bytes of a chunk and the line ends that close the
        # answer, each cut by where a send ended.
        sends = [
            self.HEAD + b"1",
            b"a\r",
            b'\n{"name": "',
            b'something long"}\r',
            b"\n3\r\n12",
            b"3\r\n0",
            b"\r\n\r",
            b"\n",
        ]

        with _peer(host, sends) as port:
            assert self._ask(port) == '{"name": "something long"}123'

    def test_an_answer_sent_a_byte_at_a_time_is_read(self, host: Issued) -> None:
        # Every place a send could end, the head's among them.
        answer = self.HEAD + b'6\r\n{"ok":\r\n6\r\n true}\r\n0\r\n\r\n'

        with _peer(host, [answer[at : at + 1] for at in range(len(answer))]) as port:
            assert self._ask(port) == '{"ok": true}'

    def test_the_limit_counts_the_bytes_received_and_not_what_the_chunks_hold(
        self, host: Issued
    ) -> None:
        # In chunks of a byte each, a body is several times as long on the wire as what it
        # holds, and what this client holds of an answer is what came off the wire.
        answer = self.HEAD + b"1\r\nx\r\n" * 200 + b"0\r\n\r\n"

        with _peer(host, [answer]) as port, pytest.raises(
            ProtocolError, match="over 1 kilobyte"
        ):
            self._ask(port, max_response_kilobytes=1)

        with _peer(host, [answer]) as port:
            assert self._ask(port, max_response_kilobytes=2) == "x" * 200

    def test_an_answer_cut_short_is_a_transport_error(self, host: Issued) -> None:
        # A writer that failed part way leaves this: chunks, and no last chunk. Read to the close,
        # this is a complete answer holding the first bytes of a longer value.
        with _peer(host, [self.HEAD + b"7\r\n1234"]) as port, pytest.raises(
            TransportError, match="the answer stopped 3 bytes short of a chunk of 7"
        ):
            self._ask(port)

    def test_a_size_that_is_not_a_size_is_refused_without_waiting_for_the_peer(
        self, host: Issued
    ) -> None:
        # Refused at the byte that breaks the grammar, with the line it is on not yet ended and
        # the connection still open, rather than once the timeout has run out.
        started = time.monotonic()
        with _peer(host, [self.HEAD + b"7;"], hold=True) as port:
            with pytest.raises(ProtocolError, match="not a chunk size"):
                self._ask(port)

            waited = time.monotonic() - started

        assert waited < 3.0, "it did not wait for the rest of a line it had already refused"


class TestWhenToComeBack:
    """`Retry-After`, which the gate sends on every `503` and on nothing else."""

    @staticmethod
    def _answer(head: str) -> transport.Response:
        raw = f"HTTP/1.1 503 .\r\n{head}Content-Length: 17\r\n\r\n".encode() + b'{"error":"busy"}\n'
        return transport._parse(raw)

    def test_the_seconds_the_gate_asked_for_are_read_off_the_answer(self) -> None:
        assert self._answer("Retry-After: 2\r\n").retry_after == 2.0

    def test_the_field_name_is_read_the_way_every_other_one_is(self) -> None:
        # RFC 9110 section 5.1: a field name is case-insensitive. The gate writes `Retry-After`,
        # and a client that only matched that spelling would be pinning its own gate's spelling.
        assert self._answer("retry-after:   7 \r\n").retry_after == 7.0

    def test_an_answer_without_a_retry_after_carries_no_delay(self) -> None:
        assert self._answer("").retry_after is None

    def test_a_retry_after_in_the_date_form_carries_no_delay(self) -> None:
        # Also allowed by section 10.2.3, and deliberately not read: a date is a clock the two
        # sides would have to agree about. Unreadable narrows what a client knows rather than
        # stopping it, so this falls back rather than refusing the answer.
        assert self._answer("Retry-After: Wed, 23 Sep 2026 22:48:07 GMT\r\n").retry_after is None

    def test_a_retry_after_of_a_word_or_a_negative_number_carries_no_delay(self) -> None:
        assert self._answer("Retry-After: soon\r\n").retry_after is None
        assert self._answer("Retry-After: -5\r\n").retry_after is None

    @pytest.mark.parametrize("delay", ["+1_0", "+10", "1_0"])
    def test_a_delay_is_digits_and_nothing_int_reads_besides(self, delay: str) -> None:
        assert self._answer(f"Retry-After: {delay}\r\n").retry_after is None

    @pytest.mark.parametrize("digits", [400, 5000], ids=["past a float", "past what int reads"])
    def test_a_retry_after_too_long_to_hold_carries_no_delay_rather_than_overflowing(
        self, digits: int
    ) -> None:
        # Four hundred digits raised `OverflowError` out of the parse, which is no `GateError`,
        # from an answer any peer of a pairing could send.
        assert self._answer(f"Retry-After: {'9' * digits}\r\n").retry_after is None

    def test_a_refusal_the_certificate_gave_carries_no_delay(
        self, gate: FakeGate, responder: Issued, authority: Authority, client_certificate: Issued
    ) -> None:
        # There is no answer to have read one off: the request was never sent. The fallback is
        # what covers it, which is the same two seconds the gate would have asked for.
        gate.serve_with(responder)
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ) as connection, pytest.raises(DatabaseLocked) as refused:
            connection.send("GET", "/gate/whoami")

        assert refused.value.retry_after is None


class TestABudget:
    """The time a caller is prepared to spend waiting, and what that buys."""

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        """Every delay that would have been slept, without sleeping any of them."""
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    def test_no_budget_waits_for_nothing(self, waited: list[float]) -> None:
        # The default everywhere, and the whole of what `None` means: the refusal is raised
        # exactly as it was before any of this existed.
        assert transport.Budget(None).wait(2.0) is False
        assert waited == []

    def test_the_delay_the_gate_asked_for_is_waited(self, waited: list[float]) -> None:
        assert transport.Budget(10.0).wait(3.0) is True
        assert waited == [3.0]

    def test_a_budget_is_spent_rather_than_reset_by_each_refusal(self, waited: list[float]) -> None:
        budget = transport.Budget(5.0)

        assert budget.wait(2.0) is True
        assert budget.wait(2.0) is True
        assert budget.wait(2.0) is False, "four of the five are gone and a third two will not fit"
        assert waited == [2.0, 2.0]

    def test_a_delay_exactly_what_is_left_is_waited(self, waited: list[float]) -> None:
        # Only a delay longer than what is left is refused, so a budget of one `Retry-After`
        # is one wait: `retry_busy_timeout=2` against the gate's two seconds retries once.
        assert transport.Budget(2.0).wait(2.0) is True
        assert waited == [2.0]

    def test_a_delay_longer_than_what_is_left_is_not_shortened(self, waited: list[float]) -> None:
        # Waiting less than the gate asked for and asking again is a request it has already
        # called too early. So the refusal is raised now rather than a shorter wait later.
        assert transport.Budget(10.0).wait(30.0) is False
        assert waited == []

    def test_a_refusal_without_a_delay_waits_the_fallback(self, waited: list[float]) -> None:
        assert transport.Budget(10.0).wait(None) is True
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    def test_come_back_now_is_not_something_a_client_can_act_on(self, waited: list[float]) -> None:
        # A zero is a legal delay, and acting on it would be a loop at whatever rate the network
        # allows, against something that has just answered that it is busy. It is read as no delay
        # given.
        assert transport.Budget(10.0).wait(0.0) is True
        assert waited == [transport.FALLBACK_RETRY_AFTER]


class TestTheThreeBudgets:
    """A budget for each refusal, because a lock, a busy KeePass and two authorities end apart."""

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    @pytest.mark.parametrize(
        ("budgets", "asked", "pauses"),
        [
            (
                lambda: transport.Retry(busy=10.0),
                [
                    (GateBusy("busy", 3.0), True),
                    (DatabaseLocked("locked", 3.0), False),
                    (AuthorityUndecided("undecided", 3.0), False),
                ],
                [3.0],
            ),
            (
                lambda: transport.Retry(locked=10.0),
                [
                    (DatabaseLocked("locked", 4.0), True),
                    (GateBusy("busy", 4.0), False),
                    (AuthorityUndecided("undecided", 4.0), False),
                ],
                [4.0],
            ),
            (
                lambda: transport.Retry(undecided=10.0),
                [
                    (AuthorityUndecided("undecided", 5.0), True),
                    (GateBusy("busy", 5.0), False),
                    (DatabaseLocked("locked", 5.0), False),
                ],
                [5.0],
            ),
            (
                transport.Retry,
                [
                    (GateBusy("busy", 1.0), False),
                    (DatabaseLocked("locked", 1.0), False),
                    (AuthorityUndecided("undecided", 1.0), False),
                ],
                [],
            ),
        ],
        ids=[
            "a busy gate spends the busy budget",
            "a locked database spends the locked one",
            "an undecided database spends the undecided one",
            "none is spent by default",
        ],
    )
    def test_each_refusal_spends_its_own_budget(
        self,
        waited: list[float],
        budgets: Callable[[], transport.Retry],
        asked: list[tuple[GateUnavailable, bool]],
        pauses: list[float],
    ) -> None:
        retry = budgets()

        for refusal, spends in asked:
            assert retry.waited(refusal) is spends, refusal
        assert waited == pauses

    def test_a_word_none_of_them_names_spends_nothing(self, waited: list[float]) -> None:
        retry = transport.Retry(busy=10.0, locked=10.0, undecided=10.0)

        assert retry.waited(GateUnavailable("teapot", "teapot", 1.0)) is False
        assert retry.waited(GateUnavailable("no word")) is False
        assert waited == []


# Python's names for what an `on_wait` must not hand back, the `inspect` calls and states that
# tell them apart, and the names a test of them uses: cspell:ignore agen awaitable closable
# cspell:ignore coro coroutine getasyncgenstate getcoroutinestate getgeneratorstate isasyncgen
# cspell:ignore iscoroutine isgenerator qualname unawaited unittest


class GaveUp(Exception):
    """A program's own error, raised by its `on_wait` to stop waiting, and none of this client's."""


async def waiting_later(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` written for an event loop, which a client calling it would never await."""
    raise GaveUp


def waiting_lazily(error: GateUnavailable | CreateUncertain, delay: float) -> Iterator[None]:
    """An `on_wait` written as a generator, whose body would run only once it was iterated."""
    yield
    raise GaveUp


async def waiting_in_turn(
    error: GateUnavailable | CreateUncertain, delay: float
) -> AsyncIterator[None]:
    """An `on_wait` written as an async generator, which only an event loop would iterate."""
    yield
    raise GaveUp


class AwaitedWhenCalled:
    """An object whose `__call__` is a coroutine function, so calling it runs nothing."""

    async def __call__(self, error: GateUnavailable | CreateUncertain, delay: float) -> None:
        raise GaveUp


class IteratedWhenCalled:
    """An object whose `__call__` is a generator function, so calling it runs nothing."""

    def __call__(self, error: GateUnavailable | CreateUncertain, delay: float) -> Iterator[None]:
        yield
        raise GaveUp


class AwaitedWhenCalledStatically:
    """An object whose `__call__` is a coroutine function declared as a `staticmethod`."""

    @staticmethod
    async def __call__(error: GateUnavailable | CreateUncertain, delay: float) -> None:
        raise GaveUp(error, delay)


class AwaitedWhenCalledOnItsClass:
    """An object whose `__call__` is a coroutine function declared as a `classmethod`."""

    @classmethod
    async def __call__(cls, error: GateUnavailable | CreateUncertain, delay: float) -> None:
        raise GaveUp(error, delay)


class Pending:
    """An awaitable that is neither a coroutine nor a generator, as a future is."""

    def __await__(self) -> Generator[None]:
        """Wait once, for an event loop to come back to it."""
        yield


class Closable:
    """A value with a `close` of its own, which nothing that only looks at it should call."""

    def __init__(self) -> None:
        self.closed = False

    def close(self) -> None:
        """Note that it was called."""
        self.closed = True


def finishing_late(ran: list[str]) -> Generator[None]:
    """A generator with a `finally`, which closing it after it has started runs."""
    try:
        yield
    finally:
        ran.append("finally")


async def awaiting_late(ran: list[str]) -> None:
    """A coroutine with a `finally`, which closing it after it has started runs."""
    try:
        await Pending()
    finally:
        ran.append("finally")


#: A generator or a coroutine that a callback hands back already run, up to its first pause.
Started = Generator[None] | Coroutine[Any, Any, None]


def a_started_generator(ran: list[str]) -> Started:
    """A generator iterated once, so that it waits inside its `try`."""
    made = finishing_late(ran)
    next(made)
    return made


def a_started_coroutine(ran: list[str]) -> Started:
    """A coroutine sent to once, so that it waits inside its `try` on what it awaits."""
    made = awaiting_late(ran)
    made.send(None)
    return made


class Told:
    """A plain object to call, whose `__call__` runs when it is called."""

    def __call__(self, error: GateUnavailable | CreateUncertain, delay: float) -> None:
        return None


def state(made: object) -> str | None:
    """The state of a coroutine, a generator or an async generator, or nothing for anything else."""
    if inspect.iscoroutine(made):
        return inspect.getcoroutinestate(made)
    if inspect.isgenerator(made):
        return inspect.getgeneratorstate(made)
    if inspect.isasyncgen(made):
        return inspect.getasyncgenstate(made)
    return None


class TestTheCallbackBeforeAWait:
    """`on_wait`, called before each wait a budget makes, and before nothing else."""

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    def test_each_wait_is_announced_with_its_refusal_and_its_delay_before_it_is_slept(
        self, waited: list[float]
    ) -> None:
        # The count of waits already slept is taken inside the call, so a call made after the
        # pause would count a wait more than this.
        told: list[tuple[GateUnavailable | CreateUncertain, float, int]] = []
        retry = transport.Retry(
            busy=10.0,
            locked=10.0,
            undecided=10.0,
            on_wait=lambda error, delay: told.append((error, delay, len(waited))),
        )
        busy = GateBusy("busy", 3.0)
        locked = DatabaseLocked("locked")
        undecided = AuthorityUndecided("undecided", 0.0)

        assert retry.waited(busy) is True
        assert retry.waited(locked) is True
        assert retry.waited(undecided) is True

        fallback = transport.FALLBACK_RETRY_AFTER
        assert told == [(busy, 3.0, 0), (locked, fallback, 1), (undecided, fallback, 2)]
        assert waited == [3.0, fallback, fallback]

    def test_a_refusal_no_budget_waits_out_is_never_announced(self, waited: list[float]) -> None:
        # A call is a wait about to happen, so a program counting calls counts waits.
        told: list[float] = []
        retry = transport.Retry(busy=3.0, on_wait=lambda error, delay: told.append(delay))

        assert retry.waited(GateBusy("busy", 2.0)) is True
        assert retry.waited(GateBusy("busy", 2.0)) is False, "one second is left, and two is more"
        assert retry.waited(DatabaseLocked("locked", 2.0)) is False
        assert retry.waited(GateUnavailable("teapot", "teapot", 2.0)) is False
        assert told == [2.0]
        assert waited == [2.0]

    def test_an_exception_the_callback_raises_ends_the_wait_and_spends_nothing(
        self, waited: list[float]
    ) -> None:
        calls: list[float] = []

        def giving_up(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            calls.append(delay)
            if len(calls) == 1:
                raise GaveUp

        retry = transport.Retry(busy=2.0, on_wait=giving_up)

        with pytest.raises(GaveUp):
            retry.waited(GateBusy("busy", 2.0))
        assert waited == []

        # The two seconds are still there to spend, so nothing was taken from the budget.
        assert retry.waited(GateBusy("busy", 2.0)) is True
        assert calls == [2.0, 2.0]
        assert waited == [2.0]

    @pytest.mark.parametrize(
        ("made", "untouched"),
        [
            (False, lambda made: made is False),
            ([], lambda made: made == []),
            ("text", lambda made: made == "text"),
            (Closable(), lambda made: not made.closed),
            (mock.MagicMock(), lambda made: made.mock_calls == []),
            (iter([1]), lambda made: next(made) == 1),
        ],
        ids=["a false value", "a list", "text", "a value with a close", "a mock", "an iterator"],
    )
    def test_any_other_value_handed_back_is_left_alone_and_the_wait_goes_on(
        self, waited: list[float], made: object, untouched: Callable[[Any], bool]
    ) -> None:
        # Only a coroutine, a generator, an async generator or another awaitable is refused, so
        # anything else waits as usual, and nothing of it is called, closed or read on the way.
        retry = transport.Retry(busy=10.0, on_wait=lambda error, delay: made)

        assert retry.waited(GateBusy("busy", 2.0)) is True
        assert waited == [2.0]
        assert untouched(made)

    @pytest.mark.parametrize(("left", "waits"), [(2.0, True), (1.9, False)])
    def test_an_approval_is_waited_for_only_while_it_is_held_as_long_as_the_wait(
        self, monkeypatch: pytest.MonkeyPatch, waited: list[float], left: float, waits: bool
    ) -> None:
        # Asked about after its moment, it is gone and the operator is asked again.
        moment = transport.now()
        monkeypatch.setattr(transport, "now", lambda: moment)
        held = GateBusy("busy", 2.0, moment + dt.timedelta(seconds=left))

        assert transport.Retry(held=10.0).waited(held) is waits
        assert waited == ([2.0] if waits else [])

    def test_an_approval_held_is_announced_once_for_each_wait_whichever_budget_spends_it(
        self, waited: list[float]
    ) -> None:
        held = GateBusy("busy", 2.0, transport.now() + dt.timedelta(minutes=5))
        told: list[tuple[GateUnavailable | CreateUncertain, float]] = []

        def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            told.append((error, delay))

        assert transport.Retry(held=10.0, on_wait=telling).waited(held) is True
        # A held budget spent already leaves the busy budget, which makes a single wait and call.
        assert transport.Retry(busy=10.0, held=0.0, on_wait=telling).waited(held) is True
        assert told == [(held, 2.0), (held, 2.0)]
        assert waited == [2.0, 2.0]

    @pytest.mark.parametrize(
        ("make", "left"),
        [
            (waiting_later, inspect.CORO_CLOSED),
            (AwaitedWhenCalled(), inspect.CORO_CLOSED),
            (waiting_lazily, inspect.GEN_CLOSED),
            (waiting_in_turn, inspect.AGEN_CREATED),
            (lambda error, delay: Pending(), None),
        ],
        ids=["a coroutine", "a coroutine from an object's __call__", "a generator",
             "an async generator", "another awaitable"],
    )
    def test_a_coroutine_a_generator_an_async_generator_or_an_awaitable_handed_back_is_refused(
        self,
        waited: list[float],
        make: Callable[[GateUnavailable | CreateUncertain, float], object],
        left: str | None,
    ) -> None:
        # A lambda looks like any other function until it is called, so what it hands back is
        # what tells. A coroutine and a generator are closed, so no coroutine is left to warn
        # that it was never awaited; nothing is slept and the budget is as it was.
        returned: list[object] = []

        def keep(made: object) -> object:
            returned.append(made)
            return made

        retry = transport.Retry(busy=10.0, on_wait=lambda error, delay: keep(make(error, delay)))
        # Whatever other tests left behind is finalized first, and only a warning naming this
        # test's own coroutine counts below.
        gc.collect()

        with warnings.catch_warnings(record=True) as caught:
            warnings.simplefilter("always")
            with pytest.raises(TypeError, match="nothing to await or iterate") as refused:
                retry.waited(GateBusy("busy", 2.0))

            assert [state(made) for made in returned] == [left]
            names = [f"'{made.__qualname__}'" for made in returned if inspect.iscoroutine(made)]
            del refused
            returned.clear()
            gc.collect()

        unawaited = [
            str(each.message)
            for each in caught
            if each.category is RuntimeWarning
            and any(name in str(each.message) for name in names)
        ]
        assert unawaited == []
        assert waited == []
        # The ten seconds are all there, five waits of two.
        assert [retry.busy.wait(2.0) for _ in range(6)] == [True] * 5 + [False]

    @pytest.mark.parametrize(
        ("start", "left"),
        [
            (a_started_generator, inspect.GEN_SUSPENDED),
            (a_started_coroutine, inspect.CORO_SUSPENDED),
        ],
        ids=["a generator", "a coroutine"],
    )
    def test_a_started_generator_or_coroutine_is_refused_and_left_as_it_is(
        self, waited: list[float], start: Callable[[list[str]], Started], left: str
    ) -> None:
        # Closing it would run its `finally` in the middle of the wait, and what that raised
        # would take the place of the refusal, so it is not the client's to close.
        ran: list[str] = []
        made = start(ran)
        retry = transport.Retry(busy=10.0, on_wait=lambda error, delay: made)

        with pytest.raises(TypeError, match="nothing to await or iterate"):
            retry.waited(GateBusy("busy", 2.0))

        assert state(made) == left
        assert ran == []
        assert waited == []

        # Its `finally` is there to run, so the client really did leave it alone.
        made.close()
        assert ran == ["finally"]

    def test_no_callback_waits_as_a_budget_always_has(self, waited: list[float]) -> None:
        retry = transport.Retry(busy=5.0, on_wait=None)

        assert retry.waited(GateBusy("busy", 2.0)) is True
        assert retry.waited(GateBusy("busy", 2.0)) is True
        assert retry.waited(GateBusy("busy", 2.0)) is False
        assert waited == [2.0, 2.0]


class TestASettingThatCannotWork:
    """The library refuses as a `ValueError` what the command line refuses as an argument.

    Each refusal names the setting, and each comes where the setting is given, so that nothing is
    dialed on it and nothing fails later from inside `socket` with an error that is not this
    library's.
    """

    @pytest.mark.parametrize("port", [0, -1, 65536, 70000, True, 45678.0])
    def test_a_port_tcp_does_not_have(self, port: Any) -> None:
        with pytest.raises(ValueError, match="port"):
            transport.port_number(port)

    @pytest.mark.parametrize("seconds", [0, 0.0, -1.0, math.nan, math.inf, -math.inf, True, 1e10])
    def test_a_socket_timeout_that_bounds_no_wait(self, seconds: Any) -> None:
        # Zero dialed non-blocking and read as nothing listening; the rest left `socket` as a
        # `ValueError` or an `OverflowError` from inside the call.
        with pytest.raises(ValueError, match="connection_timeout"):
            transport.connection_limit(seconds)

    def test_the_longest_socket_timeout_is_one_a_socket_takes(self) -> None:
        with socket.socket() as taking:
            taking.settimeout(transport.connection_limit(transport.LONGEST_CONNECTION_TIMEOUT))

    @pytest.mark.parametrize("seconds", [-1.0, math.nan, math.inf, -math.inf, True])
    def test_a_budget_that_cannot_be_spent(self, seconds: Any) -> None:
        # NaN compares false with every delay, so a NaN budget was never spent and a `503` was
        # asked again every two seconds for as long as the gate answered one.
        with pytest.raises(ValueError, match="retry_busy_timeout"):
            transport.Retry(busy=seconds)
        with pytest.raises(ValueError, match="retry_locked_timeout"):
            transport.Retry(locked=seconds)
        with pytest.raises(ValueError, match="retry_undecided_timeout"):
            transport.Retry(undecided=seconds)

    @pytest.mark.parametrize(
        "on_wait",
        [
            "print",
            5,
            True,
            waiting_later,
            functools.partial(waiting_later),
            waiting_lazily,
            waiting_in_turn,
            AwaitedWhenCalled(),
            IteratedWhenCalled(),
            functools.partial(AwaitedWhenCalled()),
            AwaitedWhenCalled().__call__,
            AwaitedWhenCalledStatically(),
            AwaitedWhenCalledOnItsClass(),
        ],
        ids=[
            "text",
            "a number",
            "a flag",
            "a coroutine function",
            "a partial of a coroutine function",
            "a generator function",
            "an async generator function",
            "an object awaited when called",
            "an object iterated when called",
            "a partial of an object awaited when called",
            "a bound coroutine method",
            "an object awaited when called, declared static",
            "an object awaited when called, declared on its class",
        ],
    )
    def test_an_on_wait_that_could_not_work(self, on_wait: Any) -> None:
        # Found where it is given rather than at the first wait, which may be minutes later and
        # would end in a `TypeError` that names nothing. The rest can be called, and what each
        # hands back is never awaited or iterated, so its body would never run and nothing
        # would stop.
        with pytest.raises(ValueError, match="on_wait"):
            transport.on_wait_limit(on_wait)
        with pytest.raises(ValueError, match="on_wait"):
            transport.Retry(busy=10.0, on_wait=on_wait)

    @pytest.mark.parametrize(
        "on_wait",
        [
            None,
            print,
            Told(),
            # codeql[py/unnecessary-lambda] the wrapper is the case: `waiting_later` is refused
            lambda error, delay: waiting_later(error, delay),
            GaveUp,
        ],
        ids=["none", "a builtin", "a plain object", "a lambda", "a class"],
    )
    def test_an_on_wait_that_could_work_is_handed_back(self, on_wait: Any) -> None:
        # A lambda handing back a coroutine looks like any other function here, and is found
        # out at the call instead.
        assert transport.on_wait_limit(on_wait) is on_wait

    @pytest.mark.parametrize(
        ("on_wait", "named"),
        [
            (waiting_later, "on_wait waiting_later is a coroutine function"),
            (waiting_in_turn, "on_wait waiting_in_turn is an async generator function"),
            (
                AwaitedWhenCalled(),
                "on_wait of type AwaitedWhenCalled is an object with a coroutine function as its "
                "__call__",
            ),
            (
                functools.partial(waiting_lazily),
                "on_wait partial of waiting_lazily is a functools.partial of a generator function",
            ),
            (
                functools.partial(functools.partial(AwaitedWhenCalled())),
                "on_wait partial of an object of type AwaitedWhenCalled is a functools.partial of "
                "an object with a coroutine function as its __call__",
            ),
        ],
        ids=[
            "a coroutine function",
            "an async generator function",
            "an object",
            "a partial",
            "a partial of a partial of an object",
        ],
    )
    def test_an_on_wait_that_could_not_work_is_named_with_what_it_is(
        self, on_wait: Any, named: str
    ) -> None:
        # The message names what was given and the kind found, and what is wanted instead.
        with pytest.raises(ValueError, match=re.escape(named)) as refused:
            transport.on_wait_limit(on_wait)

        wanted = "on_wait must be a callable that does its work when called"
        assert str(refused.value).endswith(wanted)

    @pytest.mark.parametrize(
        "host",
        ["", "a" * 64 + ".invalid", "a..b", "\udcff", 5, None],
        ids=["empty", "a long label", "an empty label", "a lone surrogate", "a number", "none"],
    )
    def test_a_host_nothing_could_dial(self, host: Any) -> None:
        # The idna codec refused each from inside `socket` as `UnicodeError`, and a host that was
        # no text as `TypeError`, out of the first call and naming nothing.
        with pytest.raises(ValueError, match="host"):
            transport.host_limit(host)

    def test_a_host_a_dial_of_its_own_reads_is_left_to_it(self) -> None:
        # The host is the dial's to read, so it can name what that dial understands.
        def relay(host: str, port: int, timeout: float) -> socket.socket:  # pragma: no cover
            raise AssertionError("nothing is dialed to check a host")

        assert transport.host_limit("a" * 64 + ".relay", relay) == "a" * 64 + ".relay"
        with pytest.raises(ValueError, match="host"):
            transport.host_limit("", relay)

    @pytest.mark.parametrize("limit", [1.5, math.nan, True, False, "4096", None, 0, -4096])
    def test_a_limit_that_is_not_a_whole_number_of_kilobytes_from_1(self, limit: Any) -> None:
        # A NaN limit compares false with every length, so it bounded nothing at all, `True` is 1
        # to Python and a limit nobody meant, and text from a configuration file is no number
        # until somebody has converted it.
        with pytest.raises(ValueError, match="max_response_kilobytes"):
            transport.response_limit(limit)

    def test_the_edges_of_every_setting_are_taken(self) -> None:
        # The other side of the refusals: the same edges the command line accepts.
        assert transport.port_number(1) == 1
        assert transport.port_number(65535) == 65535
        assert transport.connection_limit(0.5) == 0.5
        assert transport.retry_limit("retry_busy_timeout", None) is None
        assert transport.retry_limit("retry_busy_timeout", 0.0) == 0.0
        assert transport.retry_limit("retry_locked_timeout", 3600.0) == 3600.0
        assert transport.retry_limit("retry_undecided_timeout", 86400.0) == 86400.0
        assert transport.response_limit(1) == 1
        for host in (transport.LOOPBACK, "::1", "fe80::1%12", "localhost", "例え.jp", "b" * 63):
            assert transport.host_limit(host) == host

    def test_nothing_is_dialed_on_a_setting_that_cannot_work(
        self, gate: FakeGate, authority: Authority, client_certificate: Issued
    ) -> None:
        context = transport.paired_context(authority.pem, client_certificate.pem)

        with pytest.raises(ValueError, match="connection_timeout"), transport.connect(
            gate.port, context, "abc.def.kpg", connection_timeout=math.nan
        ):
            pass  # pragma: no cover, the connect is what raises

        with pytest.raises(ValueError, match="port"), transport.connect(
            70000, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
        ):
            pass  # pragma: no cover, the connect is what raises

        assert gate.names == [], "no handshake was begun"


class TestTheFilesAPairedClientLoads:
    """The anchor and the identity, which `ssl` reads, and nothing reads before it."""

    @staticmethod
    def _spoiled(source: Path, how: str, where: Path) -> Path:
        """A copy of a PEM file spoiled one way, or no file at all."""
        written = source.read_bytes()
        end = b"-----END CERTIFICATE-----\n"

        if how == "cut short":
            where.write_bytes(written[:300])
        elif how == "without its key":
            where.write_bytes(written[: written.index(end) + len(end)])
        elif how == "not a PEM":
            where.write_bytes(b"not a certificate at all\n")

        return where

    @pytest.mark.parametrize("how", ["cut short", "without its key", "not a PEM", "missing"])
    def test_an_identity_that_will_not_load_is_a_storage_error_naming_it(
        self, how: str, authority: Authority, client_certificate: Issued, tmp_path: Path
    ) -> None:
        # A re-pair writes in place, so a disk that fills part way through leaves this file cut
        # short, and an `SSLError` out of here is an `OSError` rather than anything a caller
        # holding this library's one root would catch.
        identity = self._spoiled(client_certificate.pem, how, tmp_path / "identity.pem")

        with pytest.raises(StorageError, match=r"identity\.pem"):
            transport.paired_context(authority.pem, identity)

    @pytest.mark.parametrize("how", ["cut short", "not a PEM", "missing"])
    def test_an_authority_that_will_not_load_is_a_storage_error_naming_it(
        self, how: str, authority: Authority, client_certificate: Issued, tmp_path: Path
    ) -> None:
        anchor = self._spoiled(authority.pem, how, tmp_path / "anchor.pem")

        with pytest.raises(StorageError, match=r"anchor\.pem"):
            transport.paired_context(anchor, client_certificate.pem)
