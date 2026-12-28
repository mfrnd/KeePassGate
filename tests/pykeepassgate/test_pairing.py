"""The exchange, driven against a gate that answers the way the plugin answers.

These tests prove the half that vectors cannot: that the client speaks first, that it checks the
answer before it commits to anything, that the request carries the hello's binding and nonce rather
than its own, and that each refusal becomes the exception a caller can act on.

The gate here computes with this package's own `proofs`, so a construction that was wrong in both
halves would still pass. `test_protocol.py` closes that gap by pinning every construction against
output the plugin produced.
"""

from __future__ import annotations

import _thread
import base64
import datetime as dt
import gc
import inspect
import json
import math
import os
import secrets
import socket
import threading
import time
import weakref
from datetime import timedelta
from pathlib import Path
from typing import Any, cast

import pytest
from cryptography.x509.oid import ExtendedKeyUsageOID

from pykeepassgate import __version__, api, proofs, sni, transport
from pykeepassgate import credentials as credentials_module
from pykeepassgate import pairing as pairing_module
from pykeepassgate import token as token_module
from pykeepassgate.errors import (
    AuthorityUndecided,
    CreateUncertain,
    DatabaseLocked,
    GateBusy,
    GateError,
    GateUnavailable,
    MalformedToken,
    PairingError,
    PairingRefused,
    PairingUnanswered,
    ProofRefused,
    ProtocolError,
    RouteRefused,
    StorageError,
    StoreFrozen,
    StoreLost,
    StoreOutdated,
    StoreSplit,
    StoreStopped,
)
from pykeepassgate.pairing import Pairing, lifetime_text
from pykeepassgate.testing import Authority, FakeGate, Issued
from test_api_routes import disagreements, resolved
from test_reference import operations, routing_table
from test_renewal import bundle_for
from timeouts import PEER_TIMEOUT

TOKEN = bytes(range(32))
INVITATION = token_module.encode(TOKEN)


class Gate:
    """The plugin's half of pairing, near enough to drive a client through it."""

    def __init__(
        self,
        served: FakeGate,
        host: Issued,
        token: bytes = TOKEN,
        bundle: dict[str, Any] | None = None,
    ) -> None:
        self.served = served
        self.host = host
        self.bundle = bundle
        self.token = token
        self.binding = proofs.binding(host.der)
        self.challenge: bytes | None = None
        self.nonce: bytes | None = None
        self.asked: dict[str, Any] | None = None

        #: The operator's decision. Set to a status to refuse instead of approving.
        self.refuse_with: tuple[int, str] | None = None

        #: Refusals to hand out before the real answer, one per attempt, so a test can be a gate
        #: that is busy for a while and then is not. Kept per route, because which of the two may
        #: be asked again is the whole question a retry budget raises here.
        self.hello_refusals: list[tuple[int, str | dict[str, str]]] = []
        self.request_refusals: list[tuple[int, str | dict[str, str]]] = []

        #: Swapped for something else to play an impostor that cannot prove the token.
        self.server_proof: bytes | None = None

        #: The version the hello answers with beside its proof, this client's own unless a test
        #: plays a gate it does not work with, or a gate answering what is not text. `None` leaves
        #: the member out.
        self.version: object = __version__

    def __call__(self, path: str, body: str, client: bytes | None) -> tuple[int, str]:
        parsed = json.loads(body)

        if path == "/pair/hello":
            return self._hello(parsed)

        if path == "/pair/request":
            return self._request(parsed)

        return 404, json.dumps({"error": "no such route"})

    def _hello(self, body: dict[str, Any]) -> tuple[int, str]:
        if self.hello_refusals:
            status, error = self.hello_refusals.pop(0)
            return status, json.dumps(error if isinstance(error, dict) else {"error": error})

        offered = base64.b64decode(body["proof"])

        # The client speaks first, so this is the first thing that can refuse, and it refuses
        # before anything is spent and before an operator is disturbed.
        nonce = self._nonce_from_name()
        if not proofs.matches(proofs.client(self.token, self.binding, nonce), offered):
            return 401, json.dumps({"error": "proof"})

        self.challenge = secrets.token_bytes(32)
        self.nonce = nonce
        proof = self.server_proof or proofs.server(
            self.token, self.binding, nonce, self.challenge
        )

        answer: dict[str, object] = {
            "challenge": base64.b64encode(self.challenge).decode(),
            "proof": base64.b64encode(proof).decode(),
            "expires": "2026-08-15T09:02:00Z",
        }
        if self.version is not None:
            answer["version"] = self.version

        return 200, json.dumps(answer)

    def _request(self, body: dict[str, Any]) -> tuple[int, str]:
        if self.challenge is None or self.nonce is None:
            return 409, json.dumps({"error": "no exchange"})

        expected = proofs.request(
            self.token,
            self.binding,
            self.nonce,
            self.challenge,
            proofs.asked(body["name"], body["profiles"], body.get("lifetime")),
        )

        if not proofs.matches(expected, base64.b64decode(body["proof"])):
            return 401, json.dumps({"error": "proof"})

        self.asked = body

        # After the proof, which is where `PairingHandler.Approve` puts every `503` it sends: the
        # challenge is spent by then and the invitation is not.
        if self.request_refusals:
            status, error = self.request_refusals.pop(0)
            return status, json.dumps(error if isinstance(error, dict) else {"error": error})

        if self.refuse_with:
            status, error = self.refuse_with
            return status, json.dumps({"error": error})

        if self.bundle is not None:
            return 200, json.dumps(self.bundle)

        return 200, json.dumps(
            {
                # Not a PKCS#12 and never parsed: these tests stop at the exchange, and the
                # ones that go on to store what came back are handed a real bundle.
                "identity": base64.b64encode(b"not a real pkcs12 and never read as one").decode(),
                "authority": base64.b64encode(self.host.der).decode(),
                "gateKey": base64.b64encode(bytes(32)).decode(),
                "subject": "CN=agent-invented",
                "clientKey": "c1" * 32,
                "database": "abcdef01",
                "expires": "2027-08-15T09:00:00Z",
                # The profiles the operator approved, here one fewer than was asked for.
                "profiles": ["reader"],
            }
        )

    def _nonce_from_name(self) -> bytes:
        # The gate resolves the invitation from the name the connection arrived on, so the nonce
        # the proof is over is the one in that name rather than anything in the body.
        return bytes.fromhex(self.served.named().split(".")[0])


@pytest.fixture
def pairing_gate(gate: FakeGate, host: Issued) -> Gate:
    """A gate that speaks pairing, and a handler wired to it."""
    handler = Gate(gate, host)
    gate.handler = handler
    return handler


def test_a_hello_proves_the_token_and_checks_the_answer(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    exchange = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()

    assert exchange.challenge == pairing_gate.challenge
    assert exchange.binding == pairing_gate.binding
    assert exchange.nonce == pairing_gate.nonce


def test_the_name_the_hello_arrives_on_is_built_from_the_token(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()

    name = gate.names[-1]
    assert name is not None
    nonce = bytes.fromhex(name.split(".")[0])
    assert name == sni.name_for(TOKEN, nonce), "the gate would not have resolved this"


def test_a_hello_to_a_locked_database_spends_nothing(
    gate: FakeGate, pairing_gate: Gate, responder: Issued
) -> None:
    # Pairing needs the authority key and an admission write, and a locked database has
    # neither, so it refuses this as it refuses everything else. Reading that off the
    # certificate keeps the proof over the token off the wire, and the invitation whole.
    gate.serve_with(responder)

    with pytest.raises(DatabaseLocked, match="responder identity"):
        Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()

    assert gate.requests == [], "nothing reached the gate at all"


def test_a_database_locked_between_hello_and_request_is_a_lock_rather_than_an_impostor(
    gate: FakeGate, pairing_gate: Gate, responder: Issued
) -> None:
    # KeePass locks after the hello, and the request's connection is served with the responder,
    # which is not the certificate the hello proved. Reported as `ProofRefused` that would be
    # "stop, this is not the right KeePass"; what it is, is a lock to wait out.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    gate.serve_with(responder)

    with pytest.raises(DatabaseLocked, match="responder identity"):
        pairing.request(exchange, "agent-invented", ["reader"])

    assert [path for _, path in gate.requests] == ["/pair/hello"], "the request was never sent"


def test_a_wrong_token_is_refused_at_the_first_route(gate: FakeGate, pairing_gate: Gate) -> None:
    # Nothing is spent and no dialog is raised: the client speaks first precisely so that a
    # captured name replayed at the gate dies here.
    pairing_gate.token = bytes(32)

    with pytest.raises(ProofRefused, match="not the token"):
        Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()


def test_an_answer_that_cannot_prove_the_token_stops_the_exchange(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    # An unpaired client has no anchor, so this is the only thing standing between it and whatever
    # accepted the connection.
    pairing_gate.server_proof = bytes(32)

    with pytest.raises(ProofRefused, match="not the right KeePass"):
        Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()


def test_a_request_follows_its_own_hello_and_comes_back_with_a_bundle(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    bundle = pairing.request(exchange, "agent-invented", ["reader", "writer"])

    assert pairing_gate.asked == {
        "name": "agent-invented",
        "profiles": ["reader", "writer"],
        "proof": pairing_gate.asked["proof"] if pairing_gate.asked else "",
    }

    assert bundle["subject"] == "CN=agent-invented"
    assert bundle["profiles"] == ["reader"], "the approved profiles, not the requested profiles"


def test_a_lifetime_asked_for_is_sent_and_signed_for(gate: FakeGate, pairing_gate: Gate) -> None:
    # The gate checks the proof over the lifetime the body carries, so this arriving at all is
    # the two halves agreeing on what was signed; `test_protocol.py` pins the bytes.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    pairing.request(exchange, "agent-invented", ["reader"], timedelta(days=30))

    assert pairing_gate.asked is not None
    assert pairing_gate.asked["lifetime"] == "P30D"


@pytest.mark.parametrize(
    "lifetime",
    [
        timedelta(0),
        timedelta(days=-1),
        timedelta(days=366),
        timedelta(hours=36),
        timedelta(days=30, seconds=1),
        timedelta(days=1, microseconds=-1),
        30,
    ],
)
def test_a_lifetime_the_gate_would_refuse_never_reaches_it(
    gate: FakeGate, pairing_gate: Gate, lifetime: Any
) -> None:
    # The gate refuses it as `400 malformed` before it takes the challenge, as it refuses a name, so
    # this saves the round trip and names the rule that was broken. A part of a day is refused
    # rather than rounded, because either way it rounds is a certificate nobody asked for.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    before = len(gate.requests)

    with pytest.raises(ValueError, match="whole number of days from 1 to 365"):
        pairing.request(exchange, "agent-invented", ["reader"], lifetime)

    assert len(gate.requests) == before, "no request followed the hello"


@pytest.mark.parametrize(("days", "written"), [(1, "P1D"), (7, "P7D"), (365, "P365D")])
def test_every_lifetime_the_gate_allows_is_written_as_it_reads_one(days: int, written: str) -> None:
    assert lifetime_text(timedelta(days=days)) == written


def test_a_pairing_sends_the_requests_the_document_declares(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    document = routing_table()
    declared = [operations(document)[name] for name in ("pairHello", "pairRequest")]
    sent: list[dict[str, Any]] = []

    def recording(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return pairing_gate(path, body, client)

    gate.handler = recording
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)

    pairing.request(pairing.hello(), "agent-invented", ["reader"], timedelta(days=30))

    assert gate.requests == [(each["method"].upper(), each["path"]) for each in declared]
    for each, body in zip(declared, sent, strict=True):
        schema = each["requestBody"]["content"]["application/json"]["schema"]
        assert disagreements(body, schema, document, each["path"]) == []
        assert set(body) == set(resolved(schema, document)["properties"]), (
            "every member the gate accepts is one the client sends, given every argument"
        )


def test_the_request_goes_out_on_a_new_connection_with_a_new_name(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    # The gate serves one request per connection, so the exchange spans two, and the challenge is
    # what carries it across.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    pairing.request(pairing.hello(), "agent-invented", [])

    assert len(gate.names) == 2
    assert gate.names[0] != gate.names[1]


def test_both_halves_of_the_exchange_go_through_the_dial_they_were_given(
    gate: FakeGate, pairing_gate: Gate, tmp_path: Path
) -> None:
    # A relay that reaches the gate whatever it is asked, as a program reaching a KeePass
    # through something of its own would hand over: the challenge carries across only if both
    # connections reach the same one, so both have to be made the same way.
    asked: list[str] = []

    def dial(host: str, port: int, timeout: float) -> socket.socket:
        asked.append(host)
        return socket.create_connection((transport.LOOPBACK, gate.port), timeout=timeout)

    pairing = Pairing(
        gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, host="relay", dial=dial
    )

    assert pairing.request(pairing.hello(), "agent-invented", [])
    assert asked == ["relay", "relay"]

    with pytest.raises(ValueError, match="dial"):
        Pairing(gate.port, INVITATION, dial=cast(Any, "relay"))

    with pytest.raises(ValueError, match="dial"):
        api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            directory=tmp_path / "kept",
            dial=cast(Any, "relay"),
        )

    assert not (tmp_path / "kept").exists()


def test_a_request_with_no_hello_behind_it_cannot_be_built(gate: FakeGate) -> None:
    # Not a protocol refusal but a programming one: there is nothing to carry across.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    with pytest.raises(AttributeError):
        pairing.request(None, "agent-invented", [])  # type: ignore[arg-type]


@pytest.mark.parametrize(
    ("status", "error", "expected", "why"),
    [
        (503, "locked", DatabaseLocked, "wait for the operator to unlock it"),
        (503, "busy", GateBusy, "a group dialog is open, so retry"),
        (503, "undecided", AuthorityUndecided, "wait for the operator to keep an authority"),
        (503, "lost", StoreLost, "the operator looks at the store"),
        (503, "split", StoreSplit, "the operator chooses which copy to keep"),
        (503, "outdated", StoreOutdated, "the operator updates the plugin"),
        (503, "stopped", StoreStopped, "the operator starts the store again"),
        (503, "frozen", StoreFrozen, "the operator starts the store again"),
        (503, "teapot", GateUnavailable, "a word nobody knows, which nothing waits out"),
        (504, "unanswered", PairingUnanswered, "nobody answered, and nothing is spent"),
        (403, "refused", PairingRefused, "the operator declined, and the invitation is spent"),
        (409, "no invitation", PairingError, "it expired or somebody else spent it"),
        (409, "no exchange", PairingError, "a fresh hello, and the invitation is still good"),
        (409, "unheard of", RouteRefused, "a word this does not know is passed on as it came"),
        (404, "no such route", RouteRefused, "no pairing route of a gate answers it"),
        (401, "unpaired", RouteRefused, "a 401 about something other than the proof"),
        (400, "proof", RouteRefused, "each word belongs to its status"),
        (400, "no exchange", RouteRefused, "each word belongs to its status"),
        (400, "no invitation", RouteRefused, "each word belongs to its status"),
        (500, "not recorded", RouteRefused, "the record did not land, so nothing was handed over"),
    ],
)
def test_every_refusal_becomes_the_thing_a_caller_has_to_do_about_it(
    gate: FakeGate,
    pairing_gate: Gate,
    status: int,
    error: str,
    expected: type[Exception],
    why: str,
) -> None:
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    pairing_gate.refuse_with = (status, error)

    with pytest.raises(expected) as refused:
        pairing.request(exchange, "agent-invented", []), why

    assert type(refused.value) is expected, "the class that names the word, and no other"


def test_a_busy_gate_is_described_by_what_it_asks_about(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    # On this route, before the dialog and at the write, the gate answers `busy` for work of
    # KeePass's own, a save that would ask, the TAN wizard, the XML Replace and the OTP Generator
    # Settings dialog, an entry dialog holding an entry the write touches, another request in front
    # of the operator, and no screen. A group dialog and Database Maintenance are not among them, so
    # a message guessing at either sends whoever reads it looking for a window that cannot be the
    # cause. The message describes only the causes that end by themselves as doing so, since a
    # dialog the operator keeps open does not.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    pairing_gate.refuse_with = (503, "busy")

    with pytest.raises(GateBusy) as refused:
        pairing.request(exchange, "agent-invented", [])

    said = str(refused.value)
    assert said == (
        "the gate cannot put this pairing to the operator or write it right now: KeePass is in "
        "the middle of something of its own (an operation, a save that would stop to ask the "
        "operator something, its TAN wizard, XML Replace or OTP Generator Settings dialog, or an "
        "entry dialog holding an entry the write touches), another pairing or renewal is in front "
        "of the operator, or there is no screen to ask on. An operation and another request end by "
        "themselves. The invitation is still good, but this exchange is not: start again from a "
        "hello"
    )
    assert "Database Maintenance" not in said
    assert "group dialog" not in said
    assert "each of which ends by itself" not in said, "a dialog the operator keeps open does not"
    assert "list of profiles" not in said, "the list of profiles is no cause of this refusal"


@pytest.mark.parametrize(
    ("error", "says", "never"),
    [("no exchange", "not spent", "gone"), ("no invitation", "gone", "not spent")],
)
def test_each_conflict_reports_the_invitation_as_either_unspent_or_gone(
    gate: FakeGate, pairing_gate: Gate, error: str, says: str, never: str
) -> None:
    # `no exchange` spends the challenge and nothing else, so the same invitation starts again
    # from a hello; `no invitation` leaves nothing to start with. One sentence for both sent a
    # caller holding a good invitation to the operator for another.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    pairing_gate.refuse_with = (409, error)

    with pytest.raises(PairingError) as refused:
        pairing.request(exchange, "agent-invented", [])

    assert says in str(refused.value)
    assert never not in str(refused.value)


def test_an_answer_missing_its_challenge_is_a_protocol_error(
    gate: FakeGate, host: Issued
) -> None:
    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        return 200, json.dumps({"proof": base64.b64encode(bytes(32)).decode()})

    gate.handler = answer

    with pytest.raises(ProtocolError, match="challenge"):
        Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()


def test_something_that_is_not_a_token_never_reaches_the_socket() -> None:
    from pykeepassgate.errors import MalformedToken

    with pytest.raises(MalformedToken):
        Pairing(1, "not a token", connection_timeout=1.0)


def test_the_request_refuses_a_certificate_its_hello_never_proved(
    gate: FakeGate, pairing_gate: Gate, tmp_path: Path
) -> None:
    """The one thing an unpaired client can check, and it was not checking it.

    A pairing client has no trust anchor: `unpaired_context` verifies nothing, on purpose, because
    the anchor is what it is about to be handed. The hello's server proof is therefore the whole of
    what it knows, and it is a proof about *that connection's* certificate. Let the KeePass exit
    between the two connections and anything else take the port, and the request hands over its
    name and its profiles and then writes the stranger's authority and gate key as the ones to
    trust from here on. The gate makes the mirror comparison and answers `409 no exchange`.
    """
    exchange = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()

    impostor = Authority(tmp_path / "impostor")
    gate.serve_with(impostor.issue("host", ExtendedKeyUsageOID.SERVER_AUTH, "impostor.pem"))

    with pytest.raises(ProofRefused, match="different certificate"):
        Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).request(
            exchange, "agent-invented", ["reader"]
        )


def test_a_pairing_waits_longer_than_the_gate_may_take(gate: FakeGate) -> None:
    # Not the ordinary timeout. The plugin gives this one exchange six minutes because its own
    # worst case before the save begins is 307 seconds, and a client that hangs up first throws
    # away the answer to a pairing whose invitation is already spent and whose record is already
    # written.
    assert (
        Pairing(gate.port, INVITATION)._connection_timeout
        == transport.PAIRING_CONNECTION_TIMEOUT
    )


def test_a_shorter_timeout_does_not_hang_up_on_the_operator(
    gate: FakeGate, pairing_gate: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # `pair --connection-timeout 30`, from somebody who wanted a dead port to fail fast, hung up
    # on an operator who took forty seconds, after the invitation was spent and the record
    # written. The hello keeps the timeout given, and the request waits as a renewal's does.
    timeouts: list[float] = []
    connect = transport.connect

    def recorded(*arguments: Any, **named: Any) -> Any:
        timeouts.append(named["connection_timeout"])
        return connect(*arguments, **named)

    monkeypatch.setattr(transport, "connect", recorded)
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)

    pairing.request(pairing.hello(), "agent-invented", ["reader"])

    assert timeouts == [PEER_TIMEOUT, transport.PAIRING_CONNECTION_TIMEOUT]


@pytest.mark.parametrize(
    ("name", "profiles"),
    [
        ("", ["reader"]),
        ("a" * 65, ["reader"]),
        ("agent/one", ["reader"]),
        ("agent\none", ["reader"]),
        (" agent", ["reader"]),
        ("agent ", ["reader"]),
        ("agent", [""]),
        ("agent", ["read,write"]),
        ("agent", ["read\nwrite"]),
        ("agent", ["default"]),
        ("agent", ["Default"]),
        ("agent", ["DEFAULT"]),
        ("agent", ["b" * 65]),
        ("agent", [f"profile-{number}" for number in range(33)]),
    ],
)
def test_a_name_the_gate_would_refuse_never_reaches_it(
    gate: FakeGate, pairing_gate: Gate, name: str, profiles: list[str]
) -> None:
    # `PairingHandler.Request` checks the name and the profiles before it takes the challenge,
    # so a `400 name` costs a round trip and leaves the exchange as it was. Refusing here saves
    # the round trip and names the rule that was broken. It is also what keeps `proofs.asked`
    # unambiguous: with these characters excluded, neither of its separators can appear inside a
    # part.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()
    before = len(gate.requests)

    with pytest.raises(PairingError):
        pairing.request(exchange, name, profiles)

    assert len(gate.requests) == before, "no request followed the hello"


def test_the_profile_ceiling_is_the_routing_document_s() -> None:
    # Mirrored rather than read, as the name rules are, so held to the document here.
    declared = operations(routing_table())["pairRequest"]["requestBody"]["content"][
        "application/json"
    ]["schema"]
    profiles = resolved(declared, routing_table())["properties"]["profiles"]

    assert resolved(profiles, routing_table())["maxItems"] == pairing_module.MAX_PROFILES


@pytest.mark.parametrize("operation", ["pairRequest", "renewCertificate"])
def test_the_bundle_these_tests_store_carries_every_member_the_document_declares(
    bundle: dict[str, Any], operation: str
) -> None:
    # The fixture stands for the gate's answer to both routes, so a member the gate sends that the
    # fixture lacks is a member no test here reads, and a member only the fixture carries is a
    # member no gate sends.
    declared = operations(routing_table())[operation]["responses"]["200"]["content"][
        "application/json"
    ]["schema"]

    assert set(bundle) == set(declared["required"]) == set(declared["properties"])


def test_the_names_the_gate_does_allow_are_sent(gate: FakeGate, pairing_gate: Gate) -> None:
    # The other side of it: everything `AuthorityIssuer` accepts has to get through, or this
    # refuses pairings the gate would have served.
    pairing = Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT)
    exchange = pairing.hello()

    assert pairing.request(exchange, "Agent One_1.2-3", ["read-only", "write_2"])


def spy_on_pairing(monkeypatch: pytest.MonkeyPatch) -> list[dict[str, Any]]:
    """Record what `api.pair` builds its `Pairing` with, and dial the fake gate regardless.

    The host is recorded as asked and then replaced by loopback, which is where the fake gate
    listens, so a test can name a host that is not loopback and still see what reached here.
    """
    built: list[dict[str, Any]] = []

    class Spied(Pairing):
        def __init__(self, port: int, invitation: str, **arguments: Any) -> None:
            built.append({"port": port, **arguments})
            super().__init__(port, invitation, **{**arguments, "host": transport.LOOPBACK})

    monkeypatch.setattr(api, "Pairing", Spied)
    return built


def test_pairing_through_the_library_passes_on_what_it_was_given(
    gate: FakeGate,
    host: Issued,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # `api.pair` is the path the command line takes, so an ordinary timeout here would defeat
    # `Pairing`'s own longer one everywhere it actually matters, and hang up on an operator who
    # is still reading. Observed on the way into `Pairing` rather than read off a signature,
    # because a default that is declared and then not passed on pins nothing. A real bundle, so
    # this goes all the way through storing what came back.
    handler = Gate(gate, host, bundle=bundle)
    gate.handler = handler
    built = spy_on_pairing(monkeypatch)

    stored = api.pair(
        port=gate.port,
        invitation=INVITATION,
        name="agent-invented",
        profiles=["reader", "writer"],
        directory=tmp_path / "kept",
        host="gate.invalid",
        lifetime=timedelta(days=7),
    )

    assert built == [
        {
            "port": gate.port,
            "connection_timeout": transport.PAIRING_CONNECTION_TIMEOUT,
            "host": "gate.invalid",
            "dial": transport.create_connection,
        }
    ]
    assert handler.asked is not None
    assert handler.asked["profiles"] == ["reader", "writer"], "the profiles the caller requested"
    assert handler.asked["lifetime"] == "P7D"
    assert stored.directory == tmp_path / "kept"
    assert api.load(tmp_path / "kept").port == gate.port, "the port stored is the one paired on"


def test_a_pairing_s_answers_are_read_under_the_bounded_limit_and_no_setting(
    gate: FakeGate,
    host: Issued,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # A hello's answer and a bundle have a bounded shape, so no limit a caller keeps for its
    # reads reaches either, and the gate has spent the invitation by the time the bundle is
    # read. Observed on the way into the connection, where a limit would have to arrive to
    # change anything: what arrives is no number, which a connection reads under the bounded
    # limit, as `test_transport.py` holds it to.
    gate.handler = Gate(gate, host, bundle=bundle)
    limits: list[object] = []
    connect = transport.connect

    def recorded(*positional: Any, **named: Any) -> Any:
        limits.append(named.get("max_response_kilobytes"))
        return connect(*positional, **named)

    monkeypatch.setattr(transport, "connect", recorded)

    stored = api.pair(
        port=gate.port,
        invitation=INVITATION,
        name="agent-invented",
        directory=tmp_path / "kept",
        connection_timeout=PEER_TIMEOUT,
    )

    assert limits == [None, None], "the hello and the request, and a limit of its own for neither"
    assert stored.subject == "CN=agent-invented"
    for taking in (api.pair, Pairing):
        assert "max_response_kilobytes" not in inspect.signature(taking).parameters


@pytest.mark.parametrize(
    ("setting", "value"),
    [
        ("port", 0),
        ("port", 70000),
        ("connection_timeout", 0.0),
        ("connection_timeout", math.nan),
        ("retry_busy_timeout", math.nan),
        ("retry_locked_timeout", -1.0),
        ("retry_undecided_timeout", math.inf),
    ],
)
def test_a_pairing_with_a_setting_that_cannot_work_is_refused_before_anything_is_touched(
    setting: str, value: float, gate: FakeGate, tmp_path: Path
) -> None:
    # The command line refuses each of these, exit 2. Taken by the library, a NaN budget waited
    # out a `503` forever, a port TCP does not have left the dial as an `OverflowError`, and
    # either could be met only after `prepare` had opened the four files.
    given: dict[str, Any] = {setting: value}

    with pytest.raises(ValueError, match=setting):
        api.pair(
            **{
                "port": gate.port,
                "invitation": INVITATION,
                "name": "agent-invented",
                "directory": tmp_path / "kept",
                **given,
            }
        )

    with pytest.raises(ValueError, match=setting):
        Pairing(**{"port": gate.port, "invitation": INVITATION, **given})

    assert not (tmp_path / "kept").exists()
    assert gate.names == []


def test_a_pairing_asking_for_a_lifetime_nobody_can_have_is_refused_before_anything_is_touched(
    gate: FakeGate, tmp_path: Path
) -> None:
    # Before `prepare` and before the hello, as every other setting is: the gate would refuse the
    # request as `400 malformed`, and only after the four files had been opened to receive it.
    with pytest.raises(ValueError, match="lifetime"):
        api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            directory=tmp_path / "kept",
            lifetime=timedelta(days=400),
        )

    assert not (tmp_path / "kept").exists()
    assert gate.names == []


def test_an_invitation_pasted_with_white_space_around_it_is_the_invitation(
    gate: FakeGate, pairing_gate: Gate
) -> None:
    # The library strips what the command line strips, so a program handed the same paste is not
    # refused what the command line accepts. `token.decode` itself stays exact, as the plugin's
    # decoder is, and a space inside is still refused.
    pairing = Pairing(gate.port, " " + INVITATION + "\r\n", connection_timeout=PEER_TIMEOUT)

    assert pairing.hello()

    with pytest.raises(MalformedToken):
        Pairing(gate.port, INVITATION[:21] + " " + INVITATION[21:])


def test_a_port_tcp_does_not_have_is_never_stored(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # `load` would refuse the file afterwards, so the identity beside it would be written and
    # never read again.
    with pytest.raises(ValueError, match="port"):
        api.save(tmp_path / "kept", 70000, bundle)

    assert not (tmp_path / "kept").exists()


def test_a_pairing_under_a_profile_is_kept_under_that_profile(
    gate: FakeGate,
    host: Issued,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Saving writes in place, so a profile that did not arrive would store over the identity
    # already paired with another database under the default one.
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setenv("XDG_CONFIG_HOME", str(tmp_path))
    gate.handler = Gate(gate, host, bundle=bundle)

    stored = api.pair(port=gate.port, invitation=INVITATION, name="agent", profile="work")

    assert stored.directory == api.default_directory("work")
    assert api.default_directory("work").parent == tmp_path / "pykeepassgate"
    assert not api.default_directory().exists(), "nothing was kept under the default profile"


def test_a_directory_that_cannot_hold_the_identity_is_refused_before_the_gate_is_asked(
    gate: FakeGate, host: Issued, tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # The gate spends the invitation and saves the admission record before it answers, so a
    # directory found wanting only once the bundle is in hand costs an identity nobody can ask
    # for again, and leaves a record for a certificate nobody holds.
    gate.handler = Gate(gate, host, bundle=bundle)
    taken = tmp_path / "taken"
    taken.write_text("x")

    with pytest.raises(StorageError, match="cannot hold credentials"):
        api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            profiles=["reader"],
            directory=taken,
        )

    assert gate.requests == [], "nothing reached the gate at all"


def test_pairing_hands_the_shared_directory_choice_to_the_check(
    gate: FakeGate,
    host: Issued,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Every directory reads as another account's, so `prepare` before the exchange refuses, and
    # only a flag that reaches it lets the pairing land.
    monkeypatch.setattr(os, "geteuid", lambda: 4242, raising=False)
    gate.handler = Gate(gate, host, bundle=bundle)
    where = tmp_path / "kept"
    where.mkdir()

    with pytest.raises(StorageError, match="allow-shared-directory"):
        api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=where)
    assert gate.requests == []

    stored = api.pair(
        port=gate.port,
        invitation=INVITATION,
        name="agent",
        profiles=["reader"],
        directory=where,
        allow_shared_directory=True,
    )

    assert stored.directory == where


def test_the_type_prepare_returns_is_part_of_the_api(tmp_path: Path) -> None:
    # A caller driving `Pairing` by hand calls `api.prepare` and holds what it returns until the
    # exchange is over, so the type of that is part of the library's surface as much as the
    # function is: annotating a variable with it should not mean reaching into `credentials`.
    assert "Prepared" in api.__all__
    with api.prepare(tmp_path / "held") as prepared:
        assert isinstance(prepared, api.Prepared)


def test_a_refused_pairing_leaves_an_identity_already_there_working(
    gate: FakeGate, host: Issued, tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # `prepare` holds the four files open for writing through the exchange, and opening them
    # must not truncate: until the gate hands over another, the old identity is the working one.
    stored = api.save(tmp_path / "kept", gate.port, bundle)
    before = {path.name: path.read_bytes() for path in stored.directory.iterdir()}
    refusing = Gate(gate, host, bundle=bundle)
    refusing.refuse_with = (403, "refused")
    gate.handler = refusing

    with pytest.raises(PairingRefused):
        api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=stored.directory)

    assert {path.name: path.read_bytes() for path in stored.directory.iterdir()} == before
    assert api.load(stored.directory).subject == stored.subject


def test_a_refused_pairing_leaves_no_empty_identity_behind(
    gate: FakeGate, host: Issued, tmp_path: Path, bundle: dict[str, Any]
) -> None:
    refusing = Gate(gate, host, bundle=bundle)
    refusing.refuse_with = (403, "refused")
    gate.handler = refusing
    where = tmp_path / "kept"

    with pytest.raises(PairingRefused):
        api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=where)

    assert list(where.iterdir()) == [], "the files opening created are taken away again"


@pytest.mark.parametrize("whole", [False, True], ids=["a file", "the flush after them"])
def test_an_approved_identity_that_will_not_store_names_what_the_gate_admits(
    gate: FakeGate,
    host: Issued,
    client_certificate: Issued,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    whole: bool,
) -> None:
    # The refusal of the file alone told nobody that the invitation is spent and that the gate
    # admits a certificate nobody holds.
    gate.handler = Gate(gate, host, bundle=bundle)
    where = tmp_path / "kept"
    name = "_flush" if whole else "_write"
    real = getattr(credentials_module, name)

    def full(path: Path, *rest: Any) -> None:
        if gate.requests:
            raise StorageError(f"{path} could not be written: no space")
        real(path, *rest)

    monkeypatch.setattr(credentials_module, name, full)

    with pytest.raises(StorageError, match="no space") as refused:
        api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=where)

    key = credentials_module.admission_key_of(client_certificate.certificate)
    if whole:
        assert str(refused.value).startswith("the pairing is done")
        assert api.load(where).admission_key == key
    else:
        assert key in str(refused.value)
        assert "the invitation is spent" in str(refused.value)
        assert list(where.iterdir()) == []


@pytest.mark.parametrize("back", [True, False], ids=["written back", "not written back"])
@pytest.mark.parametrize("failing", credentials_module.FILES)
def test_a_pairing_that_will_not_store_keeps_the_identity_there_or_names_it(
    gate: FakeGate,
    host: Issued,
    authority: Authority,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    failing: str,
    back: bool,
) -> None:
    # Its only key went with any file written over, though the pairing gave nothing in its place.
    where = tmp_path / "kept"
    before = credentials_module.save(where, gate.port, bundle).admission_key
    again = authority.issue("agent-again", ExtendedKeyUsageOID.CLIENT_AUTH, "again.pem")
    approved = bundle_for(authority, again, "2127-01-02T03:04:05Z", client_key="0" * 64)
    gate.handler = Gate(gate, host, bundle=approved)
    write = credentials_module._write
    files = {name: (where / name).read_bytes() for name in credentials_module.FILES}
    failures: list[Path] = []

    def full(path: Path, descriptor: int, content: bytes) -> None:
        if path == where / failing and not (back and failures):
            failures.append(path)
            os.ftruncate(descriptor, 0)
            raise StorageError(f"{path} could not be written: no space")
        write(path, descriptor, content)

    monkeypatch.setattr(credentials_module, "_write", full)

    with pytest.raises(StorageError, match="no space") as refused:
        api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=where)

    assert credentials_module.admission_key_of(again.certificate) in str(refused.value)
    assert f"admission key {before}, {'is in place again' if back else 'was written over'}" in str(
        refused.value
    )
    if back:
        assert {name: (where / name).read_bytes() for name in files} == files


@pytest.mark.parametrize("last", credentials_module.FILES[:3])
def test_an_interrupt_between_the_files_of_a_pairing_keeps_the_identity_there(
    gate: FakeGate,
    host: Issued,
    authority: Authority,
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    last: str,
) -> None:
    # Part of each identity stayed, with neither key named.
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)
    again = authority.issue("agent-again", ExtendedKeyUsageOID.CLIENT_AUTH, "again.pem")
    approved = bundle_for(authority, again, "2127-01-02T03:04:05Z", client_key="0" * 64)
    approved["gateKey"] = base64.b64encode(b"another gate key".ljust(32)).decode()
    gate.handler = Gate(gate, host, bundle=approved)
    write = credentials_module._write
    files = {name: (where / name).read_bytes() for name in credentials_module.FILES}
    interrupted: list[Path] = []

    def pressed(path: Path, descriptor: int, content: bytes) -> None:
        write(path, descriptor, content)
        if path == where / last and not interrupted:
            interrupted.append(path)
            raise KeyboardInterrupt

    monkeypatch.setattr(credentials_module, "_write", pressed)

    with pytest.raises(KeyboardInterrupt):
        api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=where)

    assert interrupted
    assert {name: (where / name).read_bytes() for name in files} == files
    assert api.load(where)


def test_an_interrupt_while_the_operator_reads_ends_the_pairing_with_nothing_kept(
    gate: FakeGate, host: Issued, tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Ctrl+C while the dialog stands, made the way Windows makes it: noted, with nothing woken.
    # Taken only once the operator had answered, it threw the approval away with the identity
    # the gate had just admitted, so the database held a record for a key nobody kept.
    released = threading.Event()
    approved = threading.Event()
    approving = Gate(gate, host, bundle=bundle)

    def reading(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == pairing_module.REQUEST_PATH:
            time.sleep(0.3)
            _thread.interrupt_main()
            released.wait(5.0)
            approved.set()

        return approving(path, body, client)

    gate.handler = reading
    where = tmp_path / "kept"

    try:
        with pytest.raises(KeyboardInterrupt):
            api.pair(port=gate.port, invitation=INVITATION, name="agent", directory=where)
        approved_first = approved.is_set()
    finally:
        released.set()

    assert not approved_first, "the interrupt was taken only once the operator had answered"
    assert list(where.iterdir()) == [], "nothing is kept that reads as an identity"


class TestRepeatingAPairing:
    """The phase a retry budget reaches, settled against `PAIRING.md` and pinned here.

    The rule is the brief's: nothing may be re-sent once the invitation could have been spent. Phase
    3 spends nothing and carries nothing, so it may be repeated. Phase 4 carries a challenge the
    gate spends as it reads it, and is the message whose own completion issues a certificate and
    writes a record, so it may not. That leaves the exchange, and `api.pair` repeats that.
    """

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        """Every delay that would have been slept, without sleeping any of them."""
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    @staticmethod
    def _sent(gate: FakeGate, path: str) -> int:
        return len([asked for asked in gate.requests if asked[1] == path])

    def test_a_hello_is_asked_again_because_a_hello_spends_nothing(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        # `PAIRING.md` §306: the token is burned by an approval or a refusal and by nothing else.
        # A hello reaches no dialog, no issuance and no write, so a refused one has cost the
        # invitee nothing and asking again is starting phase 3 rather than sending it twice.
        pairing_gate.hello_refusals = [(503, "busy"), (503, "busy")]
        gate.retry_after = "2"

        exchange = Pairing(
            gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0
        ).hello()

        assert exchange.challenge == pairing_gate.challenge
        assert self._sent(gate, "/pair/hello") == 3
        assert waited == [2.0, 2.0]

    def test_each_hello_is_a_fresh_nonce_rather_than_the_refused_one_sent_again(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        # The fresh nonce is what makes the repetition safe. The name carries the nonce the proof is
        # over, so two attempts under one name would be one message sent twice; these are two
        # different phase 3s, and the challenge that comes back belongs to the second.
        pairing_gate.hello_refusals = [(503, "busy")]

        exchange = Pairing(
            gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0
        ).hello()

        assert len(gate.names) == 2
        assert len(set(gate.names)) == 2
        assert exchange.nonce == pairing_gate.nonce

    def test_a_locked_database_is_waited_out_on_its_own_budget(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        pairing_gate.hello_refusals = [(503, "locked")]
        gate.retry_after = "2"

        assert Pairing(
            gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, retry_locked_timeout=30.0
        ).hello()
        assert waited == [2.0]

    def test_an_undecided_database_is_waited_out_on_its_own_budget(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        # And not on the busy one: several authorities wait for a person to keep one of them.
        pairing_gate.hello_refusals = [(503, "undecided")]
        gate.retry_after = "2"

        with pytest.raises(AuthorityUndecided):
            Pairing(
                gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0
            ).hello()
        assert waited == []

        pairing_gate.hello_refusals = [(503, "undecided")]
        assert Pairing(
            gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, retry_undecided_timeout=30.0
        ).hello()
        assert waited == [2.0]

    def test_a_word_no_budget_names_is_never_waited_out(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, waited: list[float]
    ) -> None:
        pairing_gate.hello_refusals = [(503, "teapot")]

        with pytest.raises(GateUnavailable) as refused:
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=tmp_path / "kept",
                retry_busy_timeout=300.0,
                retry_locked_timeout=300.0,
                retry_undecided_timeout=300.0,
            )

        assert refused.value.error == "teapot"
        assert self._sent(gate, "/pair/hello") == 1
        assert waited == []

    def test_a_hello_with_no_budget_reports_the_refusal_as_it_always_did(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        pairing_gate.hello_refusals = [(503, "busy")]

        with pytest.raises(GateBusy):
            Pairing(gate.port, INVITATION, connection_timeout=PEER_TIMEOUT).hello()

        assert self._sent(gate, "/pair/hello") == 1
        assert waited == []

    def test_a_request_is_never_sent_twice_however_long_the_budget_is(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        """The one that matters. Two reasons, and either alone would be enough.

        The challenge is spent by the gate as it reads this, so a second send earns
        `409 no exchange` and has told the operator nothing. And this is the message that can end
        with an invitation spent: everything after the dialog happens whether or not this client
        is still there, so a client resending it could not know whether what it was repeating had
        already issued a certificate and written a record.
        """
        pairing_gate.request_refusals = [(503, "busy")] * 3
        gate.retry_after = "2"

        pairing = Pairing(
            gate.port,
            INVITATION,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=300.0,
            retry_locked_timeout=300.0,
        )

        exchange = pairing.hello()
        with pytest.raises(GateBusy):
            pairing.request(exchange, "agent-invented", ["reader"])

        assert self._sent(gate, "/pair/request") == 1
        assert waited == []

    def test_a_request_that_met_a_lock_is_not_sent_again_either(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        pairing_gate.request_refusals = [(503, "locked")] * 3

        pairing = Pairing(
            gate.port, INVITATION, connection_timeout=PEER_TIMEOUT, retry_locked_timeout=300.0
        )

        exchange = pairing.hello()
        with pytest.raises(DatabaseLocked):
            pairing.request(exchange, "agent-invented", ["reader"])

        assert self._sent(gate, "/pair/request") == 1
        assert waited == []

    def test_the_whole_exchange_is_what_gets_tried_again(
        self,
        gate: FakeGate,
        host: Issued,
        tmp_path: Path,
        bundle: dict[str, Any],
        waited: list[float],
    ) -> None:
        """`api.pair` repeats the exchange, which is what `PAIRING.md` §303 asks for.

        "Nothing is spent by that, so the invitee can simply ask again." A `503` from
        `/pair/request` is provably before the burn: `PairingHandler.Approve` answers it at the
        blocked check, at a dialog that could not be shown, and at one that never reached the
        screen, and after the burn it answers `500` instead, in as many words. So the invitation
        is still good, and what follows is a new hello with a new nonce and a new challenge
        rather than the refused request sent again.
        """
        answering = Gate(gate, host, bundle=bundle)
        answering.request_refusals = [(503, "busy")]
        gate.handler = answering
        gate.retry_after = "2"

        stored = api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            profiles=["reader"],
            directory=tmp_path / "kept",
            retry_busy_timeout=30.0,
        )

        assert stored.subject
        assert self._sent(gate, "/pair/hello") == 2, "the second try began at phase 3"
        assert self._sent(gate, "/pair/request") == 2
        assert waited == [2.0]

    def test_an_approval_the_gate_holds_is_asked_for_again_without_a_busy_budget(
        self,
        gate: FakeGate,
        host: Issued,
        tmp_path: Path,
        bundle: dict[str, Any],
        waited: list[float],
    ) -> None:
        # The operator approved and KeePass was too busy to write it: the gate holds the approval
        # for exactly this request until `heldUntil`, so not asking again loses it, and a caller
        # that gave no budget for KeePass being busy did not mean to lose an approval.
        until = (dt.datetime.now(dt.UTC) + dt.timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
        answering = Gate(gate, host, bundle=bundle)
        answering.request_refusals = [(503, {"error": "busy", "heldUntil": until})]
        gate.handler = answering
        gate.retry_after = "2"

        stored = api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            profiles=["reader"],
            directory=tmp_path / "kept",
        )

        assert stored.subject
        assert self._sent(gate, "/pair/request") == 2, "the same request, from a fresh hello"
        assert answering.asked is not None and answering.asked["profiles"] == ["reader"]
        assert waited == [2.0]

    def test_an_approval_no_longer_held_is_raised_with_the_moment_it_ran_out(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, waited: list[float]
    ) -> None:
        ran_out = {"error": "busy", "heldUntil": "2001-02-03T04:05:06Z"}
        pairing_gate.request_refusals = [(503, ran_out)]

        with pytest.raises(GateBusy) as refused:
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=tmp_path / "kept",
            )

        assert refused.value.held_until == dt.datetime(2001, 2, 3, 4, 5, 6, tzinfo=dt.UTC)
        assert waited == []

    def test_a_pairing_waits_out_two_authorities_on_the_budget_given_for_them(
        self,
        gate: FakeGate,
        host: Issued,
        tmp_path: Path,
        bundle: dict[str, Any],
        waited: list[float],
    ) -> None:
        answering = Gate(gate, host, bundle=bundle)
        answering.hello_refusals = [(503, "undecided")]
        gate.handler = answering
        gate.retry_after = "2"

        stored = api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            directory=tmp_path / "kept",
            retry_undecided_timeout=30.0,
        )

        assert stored.subject
        assert waited == [2.0]

    def test_the_budget_is_held_in_one_place_rather_than_multiplied_by_two(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, waited: list[float]
    ) -> None:
        # `api.pair` builds its `Pairing` without the budgets, because a refusal waited out by
        # `hello` and then waited out again by the loop around it would spend some multiple of what
        # the caller allowed, and nothing could tell which multiple. Five seconds at two a time is
        # two waits, wherever the refusal was.
        pairing_gate.hello_refusals = [(503, "busy")] * 20
        gate.retry_after = "2"

        with pytest.raises(GateBusy):
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=tmp_path / "kept",
                retry_busy_timeout=5.0,
            )

        assert waited == [2.0, 2.0], "five seconds bought two waits of two, and not four"
        assert self._sent(gate, "/pair/hello") == 3

    @pytest.mark.parametrize(
        ("status", "error", "raises"),
        [
            (504, "unanswered", PairingUnanswered),
            (403, "refused", PairingRefused),
        ],
    )
    def test_an_answer_the_operator_gave_is_never_asked_again(
        self,
        gate: FakeGate,
        pairing_gate: Gate,
        tmp_path: Path,
        waited: list[float],
        status: int,
        error: str,
        raises: type[Exception],
    ) -> None:
        # Neither is a `503`, and neither may be repeated for a reason of its own. A refusal
        # spends the invitation, so there is nothing left to ask with. An unanswered dialog
        # spends nothing, but asking again puts the same question on somebody's screen a second
        # time without them having asked for it, which is the dialog spam phase 1 exists to stop.
        pairing_gate.refuse_with = (status, error)
        gate.retry_after = "2"

        with pytest.raises(raises):
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=tmp_path / "kept",
                retry_busy_timeout=300.0,
                retry_locked_timeout=300.0,
            )

        assert self._sent(gate, "/pair/request") == 1
        assert waited == []


# Python's name for what an `on_wait` must not hand back: cspell:ignore coroutine


class GaveUp(Exception):
    """A program's own error, raised by its `on_wait` to stop waiting, and none of this client's."""


async def waiting_later(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` written for an event loop, which a pairing calling it would never await."""
    raise GaveUp


class TestTheCallbackBeforeAWait:
    """`on_wait`, handed to `pair` or to a `Pairing`, called before each wait a pairing makes."""

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        """Every delay that would have been slept, without sleeping any of them."""
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    @staticmethod
    def _sent(gate: FakeGate, path: str) -> int:
        return len([asked for asked in gate.requests if asked[1] == path])

    def test_pair_announces_each_exchange_it_starts_again_before_it_waits(
        self,
        gate: FakeGate,
        host: Issued,
        tmp_path: Path,
        bundle: dict[str, Any],
        waited: list[float],
    ) -> None:
        # A hello refused busy, then a request refused locked: each is an exchange started again,
        # announced after its refusal arrived and before the wait in front of the next hello.
        answering = Gate(gate, host, bundle=bundle)
        answering.hello_refusals = [(503, "busy")]
        answering.request_refusals = [(503, "locked")]
        gate.handler = answering
        gate.retry_after = "3"
        told: list[tuple[type[GateError], float, int, int]] = []

        def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            told.append((type(error), delay, len(gate.requests), len(waited)))

        stored = api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            directory=tmp_path / "kept",
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=30.0,
            retry_locked_timeout=30.0,
            on_wait=telling,
        )

        assert stored.subject
        assert told == [(GateBusy, 3.0, 1, 0), (DatabaseLocked, 3.0, 3, 1)]
        assert waited == [3.0, 3.0]

    def test_pair_announces_each_wait_on_an_approval_the_gate_holds(
        self,
        gate: FakeGate,
        host: Issued,
        tmp_path: Path,
        bundle: dict[str, Any],
        waited: list[float],
    ) -> None:
        # Made with no budget given, so a program that gave none still hears of the wait.
        until = (dt.datetime.now(dt.UTC) + dt.timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
        answering = Gate(gate, host, bundle=bundle)
        answering.request_refusals = [(503, {"error": "busy", "heldUntil": until})] * 2
        gate.handler = answering
        gate.retry_after = "2"
        told: list[tuple[dt.datetime | None, float]] = []

        def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            assert isinstance(error, GateBusy)
            told.append((error.held_until, delay))

        api.pair(
            port=gate.port,
            invitation=INVITATION,
            name="agent-invented",
            directory=tmp_path / "kept",
            connection_timeout=PEER_TIMEOUT,
            on_wait=telling,
        )

        held = dt.datetime.strptime(until, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=dt.UTC)
        assert told == [(held, 2.0), (held, 2.0)]
        assert waited == [2.0, 2.0]

    def test_an_exception_the_callback_raises_ends_the_pairing_with_nothing_kept(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, waited: list[float]
    ) -> None:
        pairing_gate.hello_refusals = [(503, "busy")] * 5
        stopped = GaveUp("waited long enough")
        where = tmp_path / "kept"

        def giving_up(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise stopped

        with pytest.raises(GaveUp) as raised:
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=where,
                connection_timeout=PEER_TIMEOUT,
                retry_busy_timeout=300.0,
                on_wait=giving_up,
            )

        assert raised.value is stopped, "raised as it was, not wrapped"
        assert isinstance(raised.value.__context__, GateBusy), "the refusal passed to the callback"
        assert self._sent(gate, "/pair/hello") == 1
        assert waited == []
        assert list(where.iterdir()) == [], "the files opening created are taken away again"

    def test_an_exception_the_callback_raises_ends_the_wait_for_a_held_approval(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, waited: list[float]
    ) -> None:
        # The client would otherwise go on asking for as long as the gate holds the approval. A
        # program that stops instead stops this call asking, and the gate keeps the approval for
        # the same request asked again before `heldUntil`.
        until = (dt.datetime.now(dt.UTC) + dt.timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
        pairing_gate.request_refusals = [(503, {"error": "busy", "heldUntil": until})]

        def giving_up(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise GaveUp

        with pytest.raises(GaveUp):
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=tmp_path / "kept",
                connection_timeout=PEER_TIMEOUT,
                on_wait=giving_up,
            )

        assert self._sent(gate, "/pair/request") == 1
        assert waited == []

    def test_a_hello_announces_each_wait_it_makes(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        # The loop a `Pairing` driven by hand runs, which `api.pair` builds without budgets.
        pairing_gate.hello_refusals = [(503, "locked"), (503, "busy")]
        gate.retry_after = "2"
        told: list[tuple[type[GateError], float]] = []

        exchange = Pairing(
            gate.port,
            INVITATION,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=30.0,
            retry_locked_timeout=30.0,
            on_wait=lambda error, delay: told.append((type(error), delay)),
        ).hello()

        assert exchange.challenge == pairing_gate.challenge
        assert told == [(DatabaseLocked, 2.0), (GateBusy, 2.0)]
        assert waited == [2.0, 2.0]

    def test_an_exception_the_callback_raises_ends_a_hello_with_nothing_more_asked(
        self, gate: FakeGate, pairing_gate: Gate, waited: list[float]
    ) -> None:
        pairing_gate.hello_refusals = [(503, "locked")] * 5

        def giving_up(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise GaveUp

        with pytest.raises(GaveUp):
            Pairing(
                gate.port,
                INVITATION,
                connection_timeout=PEER_TIMEOUT,
                retry_locked_timeout=300.0,
                on_wait=giving_up,
            ).hello()

        assert self._sent(gate, "/pair/hello") == 1
        assert waited == []

    @pytest.mark.parametrize("waiting", ["pair", "a hello", "a held approval"])
    def test_a_refusal_the_callback_hands_back_is_let_go_with_what_waited(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, waited: list[float],
        waiting: str,
    ) -> None:
        # The frames that wait a refusal out each hold it, the callback's own among them, so the
        # refusal raised again through them may not keep them in its traceback: with the cyclic
        # collector off, dropping it is all it takes to free it, and the `Pairing` that waited.
        if waiting == "a held approval":
            until = dt.datetime.now(dt.UTC) + dt.timedelta(minutes=5)
            held_until = until.strftime("%Y-%m-%dT%H:%M:%SZ")
            pairing_gate.request_refusals = [(503, {"error": "busy", "heldUntil": held_until})]
        else:
            pairing_gate.hello_refusals = [(503, "busy")] * 5

        def raising(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise error

        exchange = (
            Pairing(
                gate.port,
                INVITATION,
                connection_timeout=PEER_TIMEOUT,
                retry_busy_timeout=300.0,
                on_wait=raising,
            )
            if waiting == "a hello"
            else None
        )
        held: list[weakref.ref[object]] = [] if exchange is None else [weakref.ref(exchange)]
        gc.collect()
        gc.disable()
        try:
            try:
                if exchange is not None:
                    exchange.hello()
                else:
                    api.pair(
                        port=gate.port,
                        invitation=INVITATION,
                        name="agent-invented",
                        directory=tmp_path / "kept",
                        connection_timeout=PEER_TIMEOUT,
                        # The held approval is waited out with no budget given.
                        retry_busy_timeout=300.0 if waiting == "pair" else None,
                        on_wait=raising,
                    )
            except GateBusy as raised:
                held.append(weakref.ref(raised))
            del exchange
            assert len(held) == (2 if waiting == "a hello" else 1)
            assert [each() for each in held] == [None] * len(held)
        finally:
            gc.enable()

    @pytest.mark.parametrize(
        "on_wait",
        ["print", waiting_later],
        ids=["text", "a coroutine function"],
    )
    def test_an_on_wait_that_could_not_work_is_refused_before_anything(
        self, gate: FakeGate, pairing_gate: Gate, tmp_path: Path, on_wait: Any
    ) -> None:
        with pytest.raises(ValueError, match="on_wait"):
            Pairing(gate.port, INVITATION, on_wait=on_wait)

        with pytest.raises(ValueError, match="on_wait"):
            api.pair(
                port=gate.port,
                invitation=INVITATION,
                name="agent-invented",
                directory=tmp_path / "kept",
                on_wait=on_wait,
            )

        assert gate.names == []
        assert not (tmp_path / "kept").exists(), "refused before the directory was prepared"
