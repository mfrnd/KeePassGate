"""A paired client against a gate, and what every refusal means to whoever called it."""

from __future__ import annotations

import dataclasses
import gc
import inspect
import json
import math
import re
import socket
import ssl
import weakref
from collections.abc import Callable
from datetime import datetime, timedelta
from pathlib import Path
from typing import Any, cast

import pytest

from pykeepassgate import __version__, api, create_key, sni, transport
from pykeepassgate import client as client_module
from pykeepassgate import credentials as credentials_module
from pykeepassgate.client import GateClient
from pykeepassgate.errors import (
    AuthorityUndecided,
    CreateUncertain,
    DatabaseLocked,
    GateBusy,
    GateError,
    GateUnavailable,
    NoAttachment,
    NoField,
    NoIcon,
    NotAdmitted,
    PreconditionFailed,
    ProtocolError,
    RouteRefused,
    StorageError,
    StoreFrozen,
    StoreLost,
    StoreOutdated,
    StoreSplit,
    StoreStopped,
    TransportError,
    UuidTaken,
)
from pykeepassgate.pairing import Pairing
from pykeepassgate.testing import FakeGate, Issued, already_created, no_icon, written
from test_pairing import INVITATION
from test_reference import BUILT_IN_ICON
from timeouts import PEER_TIMEOUT


@pytest.fixture
def paired(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> GateClient:
    """A client that has been through pairing with this gate."""
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    return GateClient(stored, connection_timeout=PEER_TIMEOUT)


def test_status_returns_every_member_of_the_gate_s_answer(
    gate: FakeGate, paired: GateClient
) -> None:
    gate.version = None
    gate.handler = lambda path, body, client: (
        200,
        json.dumps(
            {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
        ),
    )

    status = paired.status()

    assert (status.ok, status.database, status.version, status.revision) == (
        True, "abcdef01", __version__, "0123abcd"
    )
    assert gate.requests == [("GET", "/gate/status")]


def test_a_build_carrying_no_commit_is_read_as_an_empty_revision(
    gate: FakeGate, paired: GateClient
) -> None:
    # Empty is an answer, and the member is still required: a gate leaving it out is answering in
    # a form the document does not declare.
    gate.version = None
    gate.handler = lambda path, body, client: (
        200,
        json.dumps({"ok": True, "database": "abcdef01", "version": __version__, "revision": ""}),
    )

    assert paired.status().revision == ""


def test_a_client_revokes_itself_with_a_request_that_names_nothing(
    gate: FakeGate, paired: GateClient
) -> None:
    # No body: the certificate on the connection is what is revoked, so there is nothing to name
    # and no way to name somebody else.
    bodies: list[str] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        bodies.append(body)
        return 200, json.dumps({"ok": True})

    gate.handler = answer

    paired.revoke_certificate()

    assert gate.requests == [("DELETE", "/gate/certificate")]
    assert bodies == [""]


@pytest.mark.parametrize(
    ("status", "error", "raised"),
    [
        (401, "unpaired", NotAdmitted),
        (500, "not saved", RouteRefused),
        (500, "not verified", RouteRefused),
        (500, "internal error", RouteRefused),
        (503, "busy", GateBusy),
        (503, "frozen", StoreFrozen),
    ],
)
def test_a_refused_revocation_raises_the_class_and_the_word_of_its_refusal(
    gate: FakeGate, paired: GateClient, status: int, error: str, raised: type[Exception]
) -> None:
    # The word is what tells `not saved`, which kept nothing and may be asked again, from `not
    # verified`, which is already refusing this certificate in KeePass's memory, and `frozen`, a
    # store with no room, which leaves the certificate admitted until the operator gives the
    # store room.
    gate.handler = lambda path, body, client: (status, json.dumps({"error": error}))

    with pytest.raises(raised) as caught:
        paired.revoke_certificate()

    if isinstance(caught.value, RouteRefused):
        assert (caught.value.status, caught.value.error) == (status, error)


def test_a_busy_gate_is_waited_out_before_a_revocation_is_given_up(
    gate: FakeGate, tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # A `503` is answered before anything is written, so asking again cannot revoke twice.
    answers = [(503, json.dumps({"error": "busy"})), (200, json.dumps({"ok": True}))]
    gate.retry_after = "0"
    gate.handler = lambda path, body, client: answers.pop(0)
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=5.0)

    client.revoke_certificate()

    assert gate.requests == [("DELETE", "/gate/certificate")] * 2


def test_every_request_is_named_from_the_gate_key(gate: FakeGate, paired: GateClient) -> None:
    gate.handler = lambda path, body, client: (200, "{}")

    paired.get("/gate/whoami")
    paired.get("/gate/whoami")

    # Three, since the first is the client comparing the gate's version with its own.
    assert len(gate.names) == 3
    assert len(set(gate.names)) == 3, "a passive observer would see the same name twice"

    for name in gate.names:
        assert name is not None
        nonce = bytes.fromhex(name.split(".")[0])
        assert name == sni.name_for(bytes(range(32)), nonce)


def test_the_client_certificate_is_offered_on_every_request(
    gate: FakeGate, paired: GateClient
) -> None:
    seen: list[bytes | None] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        seen.append(client)
        return 200, "{}"

    gate.handler = answer
    paired.get("/gate/whoami")

    assert seen and seen[0], "the gate would have refused this as unpaired"


def test_a_body_is_sent_when_there_is_one(gate: FakeGate, paired: GateClient) -> None:
    seen: list[str] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        seen.append(body)
        return 200, "{}"

    gate.handler = answer
    paired.send("POST", "/somewhere", {"asked": "for"})

    assert json.loads(seen[0]) == {"asked": "for"}


def test_an_empty_answer_is_an_empty_object_rather_than_a_failure(
    gate: FakeGate, paired: GateClient
) -> None:
    gate.handler = lambda path, body, client: (200, "")
    assert paired.get("/gate/whoami") == {}


@pytest.mark.parametrize(
    ("status", "error", "expected"),
    [
        (503, "locked", DatabaseLocked),
        (503, "busy", GateBusy),
        (503, "undecided", AuthorityUndecided),
        (503, "lost", StoreLost),
        (503, "split", StoreSplit),
        (503, "outdated", StoreOutdated),
        (503, "stopped", StoreStopped),
        (503, "frozen", StoreFrozen),
        (503, "teapot", GateUnavailable),
        (401, "unpaired", NotAdmitted),
        (404, "no such route", RouteRefused),
        (404, "no field", NoField),
        (404, "no attachment", NoAttachment),
        (405, "method not allowed", RouteRefused),
        (400, "malformed", RouteRefused),
        (409, "conflict", RouteRefused),
        (409, "no icon", NoIcon),
        (413, "the body is over 1048576 bytes", RouteRefused),
        (500, "internal error", RouteRefused),
    ],
)
def test_every_refusal_becomes_something_a_caller_can_act_on(
    gate: FakeGate,
    paired: GateClient,
    status: int,
    error: str,
    expected: type[Exception],
) -> None:
    # The four at the end are what the client's documentation tells a caller not to wait out:
    # `400` and `409` are about the request, `413` about a body longer than the gate takes, and
    # `500` is the gate failing. A mapping that sent one of them to `GateBusy` would tell a caller
    # to retry.
    gate.version = None
    gate.handler = lambda path, body, client: (status, json.dumps({"error": error}))

    with pytest.raises(expected) as raised:
        paired.status()

    assert type(raised.value) is expected, "the class that names the word, and no other"
    if isinstance(raised.value, RouteRefused):
        assert (raised.value.status, raised.value.error) == (status, error)


#: Each call naming one part of an entry, and the class the gate's word for that part is raised as.
PART_CALLS: dict[str, tuple[Callable[[GateClient], object], type[NoField | NoAttachment]]] = {
    "field": (lambda client: client.field("7b1c" * 8, "Invented"), NoField),
    "update_field": (lambda client: client.update_field("7b1c" * 8, "Invented", "x"), NoField),
    "strip_field": (lambda client: client.strip_field("7b1c" * 8, "Invented"), NoField),
    "attachment": (lambda client: client.attachment("7b1c" * 8, "a.txt"), NoAttachment),
    "update_attachment": (
        lambda client: client.update_attachment("7b1c" * 8, "a.txt", b"x"),
        NoAttachment,
    ),
    "strip_attachment": (
        lambda client: client.strip_attachment("7b1c" * 8, "a.txt"),
        NoAttachment,
    ),
}


@pytest.mark.parametrize("name", PART_CALLS)
def test_a_part_the_entry_does_not_carry_is_told_from_an_entry_out_of_reach(
    gate: FakeGate, paired: GateClient, name: str
) -> None:
    # `openapi.yaml` §515: the word names the part, and the entry's own word is still the
    # `RouteRefused` it always was, so a program that caught every `404` still does.
    call, kind = PART_CALLS[name]

    gate.handler = lambda path, body, client: (404, json.dumps({"error": kind.word}))
    with pytest.raises(kind) as lacking:
        call(paired)

    assert type(lacking.value) is kind
    assert isinstance(lacking.value, RouteRefused)

    gate.handler = lambda path, body, client: (404, json.dumps({"error": "no such route"}))
    with pytest.raises(RouteRefused) as unreachable:
        call(paired)

    assert type(unreachable.value) is RouteRefused
    assert unreachable.value.error == "no such route"


def test_a_part_s_word_on_another_status_is_no_missing_part(
    gate: FakeGate, paired: GateClient
) -> None:
    # The class is the status and the word together: the gate sends neither word with anything
    # but a `404`, and a word met elsewhere is passed on as it came.
    gate.handler = lambda path, body, client: (409, json.dumps({"error": "no field"}))

    with pytest.raises(RouteRefused) as raised:
        paired.field("7b1c" * 8, "Invented")

    assert type(raised.value) is RouteRefused
    assert (raised.value.status, raised.value.error) == (409, "no field")


def test_a_head_naming_a_part_is_refused_by_its_status_alone(
    gate: FakeGate, paired: GateClient
) -> None:
    # A `head` carries no body, so the gate's word never reaches it: a missing field there is the
    # `RouteRefused` with an empty word every `404` to a `head` is.
    gate.handler = lambda path, body, client: (404, json.dumps({"error": "no field"}))

    with pytest.raises(RouteRefused) as raised:
        paired.head("/entries/" + "7b1c" * 8 + "/fields/Invented")

    assert type(raised.value) is RouteRefused
    assert (raised.value.status, raised.value.error) == (404, "")


@pytest.mark.parametrize(
    "error",
    ["locked", "busy", "undecided", "lost", "split", "outdated", "stopped", "frozen", "teapot"],
)
def test_a_503_keeps_the_word_and_the_delay_the_gate_gave(
    gate: FakeGate, paired: GateClient, error: str
) -> None:
    # A caller that catches the base class reads the word. A word this client does not know needs
    # that most of all, because nothing else in that refusal names the reason.
    gate.version = None
    gate.handler = lambda path, body, client: (503, json.dumps({"error": error}))
    gate.retry_after = "2"

    with pytest.raises(GateUnavailable) as raised:
        paired.status()

    assert (raised.value.error, raised.value.retry_after) == (error, 2.0)


@pytest.mark.parametrize("body", ["{}", "", "not json at all"], ids=["no word", "empty", "text"])
def test_a_503_that_names_no_word_is_the_family_itself(
    gate: FakeGate, paired: GateClient, body: str
) -> None:
    gate.version = None
    gate.handler = lambda path, sent, client: (503, body)

    with pytest.raises(GateUnavailable) as raised:
        paired.status()

    assert type(raised.value) is GateUnavailable
    assert raised.value.error == ""
    assert "named no word" in str(raised.value)


def test_nothing_is_asked_of_the_identity_a_locked_database_answers_with(
    gate: FakeGate, paired: GateClient, responder: Issued
) -> None:
    # `CA.md` §208 is what the marker is for. A responder chains to the same authority, so the
    # pin admits it and an impostor holding its key could answer a route with a fabricated
    # password that an agent would then act on. The refusal comes before the request, so this
    # costs the caller a `DatabaseLocked` rather than a secret somebody made up.
    gate.serve_with(responder)
    gate.handler = lambda path, body, client: (
        200,
        json.dumps({"uuid": "abc", "title": "invented", "password": "fabricated"}),
    )

    with pytest.raises(DatabaseLocked, match="responder identity") as refused:
        paired.entry("abc")

    assert gate.requests == [], "nothing reached the gate at all"
    assert refused.value.error == "locked", "the same word a `503 locked` carries"


def test_a_revoked_client_and_one_that_never_paired_look_the_same(
    gate: FakeGate, paired: GateClient
) -> None:
    # The record is read from the live database on every connection and never cached, so revocation
    # is immediate and, from here, indistinguishable from never having been admitted. That is the
    # point rather than an omission.
    gate.version = None
    gate.handler = lambda path, body, client: (401, json.dumps({"error": "unpaired"}))

    with pytest.raises(NotAdmitted, match="never admitted, it was revoked, given up or taken away"):
        paired.status()


@pytest.mark.parametrize(
    ("made", "positional"),
    [
        (GateClient, ["credentials"]),
        (GateClient.open, ["directory", "profile"]),
        (Pairing, ["port", "invitation"]),
        (api.pair, ["invitation", "name"]),
    ],
    ids=["GateClient", "GateClient.open", "Pairing", "api.pair"],
)
def test_every_setting_is_passed_by_name(made: Callable[..., Any], positional: list[str]) -> None:
    # A setting added in the middle once changed what the fourth argument meant, with nothing to
    # warn of it; keyword only, a setting added later cannot. The parameters before the settings are
    # those `docs/pykeepassgate.md` names, and everything after them is held here, not a sample.
    parameters = inspect.signature(made).parameters.values()

    assert [
        parameter.name for parameter in parameters if parameter.kind is not parameter.KEYWORD_ONLY
    ] == positional


def clock_at(monkeypatch: pytest.MonkeyPatch, moment: datetime) -> None:
    """Set this machine's clock, as this client reads it, to `moment`, the gate's left as it is."""
    monkeypatch.setattr(transport, "now", lambda: moment)


def expiry_of(stored: credentials_module.Credentials) -> datetime:
    """When the certificate `stored` presents expires, read off the certificate itself."""
    return credentials_module.certificate_in(stored.identity).not_valid_after_utc


def test_a_certificate_that_has_expired_is_named_as_expired_before_anything_is_dialed(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The gate refuses one as it refuses a stranger, so the `401` would read as a missing record
    # while the record is there. The certificate gives the moment it expires, which names it.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    expires = expiry_of(stored)
    clock_at(monkeypatch, expires + timedelta(days=1))

    expired = rf"expired at {expires:%Y-%m-%dT%H:%M:%SZ}.*pair again"
    with pytest.raises(NotAdmitted, match=expired) as refused:
        GateClient(stored, connection_timeout=PEER_TIMEOUT).status()

    assert gate.names == [], "nothing was dialed to learn it"
    # The same refusal is met whatever was asked, so it explains how to give the identity up as well
    # as how to go on with it.
    assert "`revoke` takes them away" in str(refused.value)


def test_a_certificate_expired_only_by_a_clock_ahead_of_the_gate_s_is_still_offered(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The gate judges by its own clock, and serves, and renews, a certificate it holds current: a
    # minute past by this machine's clock may be a minute before by the gate's.
    gate.version = None
    status = {"ok": True, "database": "abcdef01", "version": __version__, "revision": ""}
    gate.handler = lambda path, body, client: (200, json.dumps(status))
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    clock_at(monkeypatch, expiry_of(stored) + timedelta(minutes=1))

    assert GateClient(stored, connection_timeout=PEER_TIMEOUT).status().ok
    assert gate.names != [], "the gate was asked"


def test_a_host_nothing_could_dial_is_refused_where_it_is_given(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Before anything is dialed, by the name it was given under, as every other setting is.
    stored = credentials_module.save(tmp_path / "kept", 45678, bundle)

    with pytest.raises(ValueError, match="host"):
        GateClient(stored, host="a" * 64 + ".invalid")
    with pytest.raises(ValueError, match="host"):
        Pairing(45678, INVITATION, host="")
    with pytest.raises(ValueError, match="host"):
        api.pair("x", "agent", directory=tmp_path / "paired", host="\udcff")

    assert not (tmp_path / "paired").exists(), "refused before anything was prepared"


def test_the_leeway_is_the_five_minutes_the_documents_promise() -> None:
    # The authority backdates a certificate by five minutes for a clock behind the gate's, and
    # the client grants the same the other way; the pages give the number, so it is held here.
    assert timedelta(minutes=5) == client_module.CLOCK_LEEWAY


@pytest.mark.parametrize(
    ("past", "dialed"),
    [(timedelta(minutes=-1), True), (timedelta(minutes=1), False)],
    ids=["a minute inside it", "a minute beyond it"],
)
def test_a_certificate_is_offered_until_the_leeway_has_passed_and_not_after(
    past: timedelta,
    dialed: bool,
    tmp_path: Path,
    bundle: dict[str, Any],
    gate: FakeGate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Either side of the leeway, rather than a minute past and a quarter of a century: a leeway
    # widened by mistake dials with a certificate the gate refuses as a stranger, and a leeway
    # narrowed refuses a clock a few minutes ahead for nothing.
    gate.version = None
    status = {"ok": True, "database": "abcdef01", "version": __version__, "revision": ""}
    gate.handler = lambda path, body, client: (200, json.dumps(status))
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    clock_at(monkeypatch, expiry_of(stored) + client_module.CLOCK_LEEWAY + past)

    if dialed:
        assert GateClient(stored, connection_timeout=PEER_TIMEOUT).status().ok
        assert gate.names != [], "the gate was asked"
        return

    with pytest.raises(NotAdmitted, match="expired at"):
        GateClient(stored, connection_timeout=PEER_TIMEOUT).status()

    assert gate.names == [], "nothing was dialed to learn it"


@pytest.mark.parametrize(
    "expires",
    ["whenever", "2001-02-03", "2001-02-03T04:05:06Z"],
    ids=["a word", "a day", "a moment past"],
)
def test_the_expiry_client_json_stores_refuses_nothing(
    expires: str, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # Judged by the certificate, as the gate judges it, so what `client.json` stores, read or
    # not, past or not, changes nothing: a crash while a renewal writes the four files over can
    # leave the renewed certificate beside the `client.json` it renewed from, and refusing by that
    # refused a certificate the gate admits.
    stored = credentials_module.save(tmp_path / "kept", gate.port, {**bundle, "expires": expires})
    gate.handler = lambda path, body, client: (200, "{}")

    GateClient(stored, connection_timeout=PEER_TIMEOUT).get("/gate/whoami")

    assert gate.requests == [("GET", "/gate/whoami")]


def test_a_client_is_opened_from_where_pairing_put_it(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient.open(tmp_path / "kept")

    assert client.credentials.subject == "CN=agent-invented"
    assert client.credentials.port == gate.port


def test_a_client_is_one_identity_for_as_long_as_it_lives(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # The TLS context is built once from the anchor and the certificate. `gate_key` used to be
    # read from its file on every request, so a re-pair underneath a live client left it naming
    # connections from the new key while still presenting the old certificate.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    paired_with = stored.gate_key
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT)
    gate.version = None
    gate.handler = lambda path, body, certificate: (
        200,
        json.dumps(
            {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
        ),
    )

    client.status()

    repaired = bytes(range(32, 64))
    (stored.directory / credentials_module.GATE_KEY_FILE).write_bytes(repaired)
    client.status()

    name = gate.names[-1]
    assert name is not None
    nonce = bytes.fromhex(name.split(".")[0])
    assert name == sni.name_for(paired_with, nonce), "still the identity it was built with"
    assert name != sni.name_for(repaired, nonce)


def test_open_hands_the_connection_timeout_to_the_client_it_opens(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # A setting nothing can reach is a setting nobody has: `open` is how a caller is meant to
    # build one, and it used to take the default and offer no way past it.
    credentials_module.save(tmp_path / "kept", gate.port, bundle)

    opened = GateClient.open(tmp_path / "kept", connection_timeout=3.5)

    assert opened._connection_timeout == 3.5


def test_a_client_dials_loopback_unless_it_is_told_otherwise(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    assert GateClient(stored).host == transport.LOOPBACK


def test_a_client_whose_dial_fails_names_the_host_it_dialed(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, refused_dials: list[tuple[str, int]]
) -> None:
    # The gate binds to loopback, so a tunnel is what puts it anywhere else, and the tunnel's own
    # end is an address like any other: the address given is the address dialed, and the
    # address the refusal names.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, host="127.0.0.2")

    with pytest.raises(TransportError, match=re.escape("127.0.0.2")):
        client.status()

    assert refused_dials == [("127.0.0.2", gate.port)]


class Dialing:
    """A dial that reaches this gate whatever host it is asked for, as a relay would."""

    def __init__(self, gate: FakeGate) -> None:
        self.gate = gate
        self.asked: list[tuple[str, int, float]] = []

    def __call__(self, host: str, port: int, timeout: float) -> socket.socket:
        self.asked.append((host, port, timeout))
        return socket.create_connection((transport.LOOPBACK, self.gate.port), timeout=timeout)


def test_a_client_connects_through_the_dial_it_was_given(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # The host is the dial's to read, so it need not be anything this machine resolves.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.handler = lambda path, body, client: (200, "{}")
    dialing = Dialing(gate)

    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, host="gate.invalid", dial=dialing)
    client.get("/gate/whoami")
    GateClient.open(stored.directory, host="gate.invalid", dial=dialing).get("/gate/whoami")

    # Twice each, since each client compares the gate's version with its own first.
    first = ("gate.invalid", gate.port, PEER_TIMEOUT)
    second = ("gate.invalid", gate.port, 120.0)
    assert dialing.asked == [first, first, second, second]
    assert gate.requests == [("GET", "/gate/whoami")] * 2


def test_a_client_dials_with_the_standard_library_unless_told_otherwise(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    assert GateClient(stored)._dial is transport.create_connection
    assert transport.create_connection.__module__ == transport.__name__


def test_a_dial_that_could_not_be_called_is_refused_before_anything_is_dialed(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    given = cast(Any, ("127.0.0.1", gate.port))

    with pytest.raises(ValueError, match="dial"):
        GateClient(stored, dial=given)

    with pytest.raises(ValueError, match="dial"):
        GateClient.open(stored.directory, dial=given)

    assert gate.names == []


def test_a_client_opened_from_disk_takes_a_host_too(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    credentials_module.save(tmp_path / "kept", gate.port, bundle)

    client = GateClient.open(tmp_path / "kept", host="localhost")

    assert client.host == "localhost", "the host the caller gave"


def test_an_answer_over_the_client_s_limit_fails_whole(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # The limit a client was built with is the limit its reads are under, rather than the
    # module's default: the answer here is far under 4096 kilobytes and over the number given.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.handler = lambda path, body, client: (200, json.dumps({"groups": ["x" * 4096]}))

    # Not a connection that failed, which is what `TransportError` reports and what a caller
    # retries: the same answer would meet the same limit. The message names what raises it.
    with pytest.raises(ProtocolError, match=r"over 1 kilobyte.*max_response_kilobytes"):
        GateClient(stored, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1).groups()


def test_a_limit_raised_past_an_answer_takes_it(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # A caller with a database too large for the default raises the limit for every read it makes,
    # since the gate serves a listing of groups or of entries whole.
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.handler = lambda path, body, client: (200, json.dumps({"ok": True, "pad": "x" * 4096}))

    low = GateClient.open(
        tmp_path / "kept", connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1
    )
    with pytest.raises(ProtocolError, match="over 1 kilobyte"):
        low.get("/gate/whoami")

    raised = GateClient.open(
        tmp_path / "kept", connection_timeout=PEER_TIMEOUT, max_response_kilobytes=8
    )
    assert raised.get("/gate/whoami")["ok"] is True


def test_the_smallest_limit_is_a_kilobyte_and_a_client_takes_it(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.handler = lambda path, body, client: (200, json.dumps({"groups": []}))

    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1)
    assert client.groups() == []


def test_a_head_asks_whether_a_route_answers_without_taking_the_answer(
    paired: GateClient, gate: FakeGate
) -> None:
    # The gate omits `Content-Length` on a HEAD rather than sending a wrong one, so this is also
    # the one request this client reads to the close. Reaching the next line is the answer.
    gate.handler = lambda path, body, certificate: (200, json.dumps({"ok": True}))

    paired.head("/gate/status")

    assert gate.requests == [("HEAD", "/gate/status")]


def test_a_refused_head_carries_its_status_and_no_word(paired: GateClient, gate: FakeGate) -> None:
    # The gate writes its word into a body and an answer to a HEAD has none, so what arrives is
    # the status alone. The handler names a word to show that it goes nowhere.
    gate.handler = lambda path, body, certificate: (404, '{"error":"no such route"}')

    with pytest.raises(RouteRefused) as refused:
        paired.head("/gate/status")

    assert refused.value.status == 404
    assert refused.value.error == ""
    assert str(refused.value) == "the gate answered 404"


def test_a_head_this_client_may_not_reach_is_refused_like_any_other(
    paired: GateClient, gate: FakeGate
) -> None:
    gate.handler = lambda path, body, certificate: (401, '{"error":"unpaired"}')

    with pytest.raises(NotAdmitted):
        paired.head("/gate/status")


#: An entry as a read answers it, for the tagged calls the budget tests make.
TAGGED_ENTRY = json.dumps(
    {
        "uuid": "7b1c" * 8, "group": "g", "fields": {}, "protected": [], "expires": None,
        **BUILT_IN_ICON,
    }
)

#: A tagged read and a tagged write, each made with whatever budgets it is handed.
TAGGED: dict[str, Callable[..., object]] = {
    "read": lambda client, **budgets: client.entry("7b1c" * 8, **budgets),
    "write": lambda client, **budgets: client.update_entry(
        "7b1c" * 8, title="Invented", if_match='"0a1b"', **budgets
    ),
}


class TestWaitingOutARefusal:
    """The three retry budgets, which are `None` unless a caller sets them."""

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        """Every delay that would have been slept, without sleeping any of them."""
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    @staticmethod
    def _refusing(
        gate: FakeGate, times: int, error: str = "busy", *, status: bool = True
    ) -> None:
        """Refuse that many requests with that `503`, then answer the next request.

        The status route among them, unless `status` is false, which leaves it to the gate.
        """
        if status:
            gate.version = None

        left = [times]

        def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            if left[0] > 0:
                left[0] -= 1
                return 503, json.dumps({"error": error})

            return 200, json.dumps(
                {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
            )

        gate.handler = answer
        gate.retry_after = "2"

    @staticmethod
    def _client(
        stored: credentials_module.Credentials,
        retry_busy_timeout: float | None = None,
        retry_locked_timeout: float | None = None,
        retry_undecided_timeout: float | None = None,
    ) -> GateClient:
        return GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def test_a_client_with_no_budget_raises_the_refusal_exactly_as_it_always_did(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        self._refusing(gate, 1)

        with pytest.raises(GateBusy):
            paired.status()

        assert len(gate.requests) == 1, "a single request, with no retry"
        assert waited == []

    def test_a_busy_budget_asks_again_until_the_gate_stops_refusing(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 2)

        assert self._client(stored, retry_busy_timeout=30.0).status().ok
        assert len(gate.requests) == 3
        assert waited == [2.0, 2.0], "the delay the gate requested, before each retry"

    @staticmethod
    def _busy_then(gate: FakeGate, times: int, answer: str) -> None:
        """Refuse that many requests with `503 busy`, then answer the rest with this."""
        left = [times]

        def reply(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            if left[0] > 0:
                left[0] -= 1
                return 503, json.dumps({"error": "busy"})

            return 200, answer

        gate.handler = reply
        gate.retry_after = "2"

    @pytest.mark.parametrize("call", TAGGED, ids=TAGGED)
    def test_a_tagged_call_waits_on_a_budget_given_for_it_alone(
        self, gate: FakeGate, paired: GateClient, waited: list[float], call: str
    ) -> None:
        # On a client built with none, so the wait is the call's own: a program no longer needs a
        # second client, or `send` without the tag, to give one call a budget of its own.
        self._busy_then(gate, 2, TAGGED_ENTRY if call == "read" else '{"ok":true}')

        TAGGED[call](paired, retry_busy_timeout=30.0)

        assert [method for method, _ in gate.requests] == [
            "GET" if call == "read" else "PUT"
        ] * 3
        assert waited == [2.0, 2.0]

    @pytest.mark.parametrize("call", TAGGED, ids=TAGGED)
    def test_a_tagged_call_given_no_budget_waits_on_the_client_s(
        self,
        tmp_path: Path,
        bundle: dict[str, Any],
        gate: FakeGate,
        paired: GateClient,
        waited: list[float],
        call: str,
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._busy_then(gate, 1, TAGGED_ENTRY if call == "read" else '{"ok":true}')

        TAGGED[call](self._client(stored, retry_busy_timeout=30.0))

        assert waited == [2.0]

        self._busy_then(gate, 1, TAGGED_ENTRY if call == "read" else '{"ok":true}')
        with pytest.raises(GateBusy):
            TAGGED[call](paired)

    @pytest.mark.parametrize("call", TAGGED, ids=TAGGED)
    def test_a_budget_given_to_a_tagged_call_overrides_the_client_s(
        self,
        tmp_path: Path,
        bundle: dict[str, Any],
        gate: FakeGate,
        waited: list[float],
        call: str,
    ) -> None:
        # `None` for one call is no retry, whatever the client was built with.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._busy_then(gate, 1, TAGGED_ENTRY if call == "read" else '{"ok":true}')

        with pytest.raises(GateBusy):
            TAGGED[call](
                self._client(stored, retry_busy_timeout=30.0), retry_busy_timeout=None
            )

        assert waited == []

    def test_the_delay_is_the_gate_s_rather_than_one_this_client_invented(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 1)
        gate.retry_after = "5"

        assert self._client(stored, retry_busy_timeout=30.0).status().ok
        assert waited == [5.0]

    def test_a_retry_is_a_new_connection_under_a_new_name(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # The gate serves one request per connection, so a retry has to be a new one; the name is
        # minted per connection, so an observer watching a client wait out a busy KeePass sees
        # three different names rather than one repeated.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 2)

        assert self._client(stored, retry_busy_timeout=30.0).status().ok
        assert len(gate.names) == 3
        assert len(set(gate.names)) == 3

    def test_a_busy_budget_does_not_wait_out_a_lock(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # The point of there being two. A lock waits for a person to come back to their desk and
        # can arrive on its own; a busy KeePass is in the middle of something and will finish.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 1, "locked")

        with pytest.raises(DatabaseLocked):
            self._client(stored, retry_busy_timeout=30.0).status()

        assert len(gate.requests) == 1
        assert waited == []

    def test_a_locked_budget_waits_out_a_lock_and_not_a_busy_gate(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 1, "locked")

        assert self._client(stored, retry_locked_timeout=30.0).status().ok
        assert waited == [2.0]

        self._refusing(gate, 1, "busy")
        with pytest.raises(GateBusy):
            self._client(stored, retry_locked_timeout=30.0).status()

    @pytest.mark.parametrize(
        ("word", "refusal"),
        [("busy", GateBusy), ("locked", DatabaseLocked), ("undecided", AuthorityUndecided)],
    )
    def test_a_head_refused_for_now_is_read_and_waited_out_as_its_get_is(
        self,
        tmp_path: Path,
        bundle: dict[str, Any],
        gate: FakeGate,
        waited: list[float],
        word: str,
        refusal: type[GateUnavailable],
    ) -> None:
        # The answer to a HEAD has no body to name its word in, so every `503` to a HEAD was a
        # wordless `GateUnavailable`, and the three budgets `head` takes were never spent. The
        # gate names the word in `KPG-Unavailable` as well.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        client = self._client(stored)
        self._refusing(gate, 1, word, status=False)
        with pytest.raises(refusal):
            client.head("/gate/status")
        assert waited == []

        self._refusing(gate, 1, word, status=False)
        budgets: dict[str, float | None] = {"busy": None, "locked": None, "undecided": None}
        budgets[word] = 30.0
        client.head(
            "/gate/status",
            retry_busy_timeout=budgets["busy"],
            retry_locked_timeout=budgets["locked"],
            retry_undecided_timeout=budgets["undecided"],
        )
        assert waited == [2.0]
        assert [method for method, _ in gate.requests] == ["HEAD"] * 3

    def test_an_undecided_database_is_waited_out_on_its_own_budget(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # Not on the busy one, which used to be spent on it: `undecided` waits for a person to
        # choose between authorities, and may end with this client's not kept.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 1, "undecided")

        with pytest.raises(AuthorityUndecided):
            self._client(stored, retry_busy_timeout=30.0, retry_locked_timeout=30.0).status()
        assert waited == []

        self._refusing(gate, 1, "undecided")
        assert self._client(stored, retry_undecided_timeout=30.0).status().ok
        assert waited == [2.0]

    @pytest.mark.parametrize(
        ("word", "refusal"),
        [
            ("lost", StoreLost),
            ("split", StoreSplit),
            ("outdated", StoreOutdated),
            ("stopped", StoreStopped),
            ("frozen", StoreFrozen),
        ],
    )
    def test_a_store_that_holds_the_gate_back_is_never_waited_out(
        self,
        tmp_path: Path,
        bundle: dict[str, Any],
        gate: FakeGate,
        waited: list[float],
        word: str,
        refusal: type[GateUnavailable],
    ) -> None:
        # Each ends by an act of the operator's at KeePass, of a length nothing here knows, so no
        # budget a caller gave for KeePass being busy, locked or undecided is spent on it, and a
        # HEAD is answered it as its GET is.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        everything = self._client(
            stored,
            retry_busy_timeout=300.0,
            retry_locked_timeout=300.0,
            retry_undecided_timeout=300.0,
        )

        self._refusing(gate, 1, word)
        with pytest.raises(refusal) as refused:
            everything.status()
        assert refused.value.error == word

        self._refusing(gate, 1, word, status=False)
        with pytest.raises(refusal):
            everything.head("/gate/status")

        assert waited == []

    def test_a_word_no_budget_names_is_never_waited_out(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # Nothing here knows what ends it, so no budget a caller gave was given for it.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 1, "teapot")
        everything = self._client(
            stored,
            retry_busy_timeout=300.0,
            retry_locked_timeout=300.0,
            retry_undecided_timeout=300.0,
        )

        with pytest.raises(GateUnavailable) as refused:
            everything.status()

        assert refused.value.error == "teapot"
        assert len(gate.requests) == 1
        assert waited == []

    def test_a_locked_budget_waits_out_the_identity_a_locked_database_answers_with(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, responder: Issued,
        waited: list[float],
    ) -> None:
        # No refusal is safer to repeat: nothing was sent, because a responder is refused before the
        # request. The refusal names no delay either, so the fallback covers it.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        gate.serve_with(responder)

        with pytest.raises(DatabaseLocked):
            self._client(stored, retry_locked_timeout=5.0).status()

        assert waited == [transport.FALLBACK_RETRY_AFTER, transport.FALLBACK_RETRY_AFTER]

    def test_a_refusal_waiting_cannot_fix_is_not_sent_round_a_loop(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        gate.version = None
        gate.handler = lambda path, body, client: (500, json.dumps({"error": "internal error"}))
        gate.retry_after = "2"

        with pytest.raises(RouteRefused):
            self._client(stored, retry_busy_timeout=30.0, retry_locked_timeout=30.0).status()

        assert len(gate.requests) == 1
        assert waited == []

    def test_one_call_can_ask_for_a_budget_the_client_was_not_built_with(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        self._refusing(gate, 1)

        assert paired.get("/gate/status", retry_busy_timeout=30.0)["ok"] is True
        assert waited == [2.0]

    def test_one_call_can_take_away_a_budget_the_client_was_built_with(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # This is the reason "not given" cannot be `None`: `None` is a decision, and a call has to
        # be able to make it against a client that was built to wait.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, 1)
        client = self._client(stored, retry_busy_timeout=30.0)

        with pytest.raises(GateBusy):
            client.get("/gate/status", retry_busy_timeout=None)

        assert waited == []

    def test_a_refusal_waited_out_is_read_under_the_smallest_limit(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # Every attempt is read under the limit the read was given, the `503`s among them: the
        # largest refusal the gate sends is a few hundred bytes, so a kilobyte reads each as the
        # refusal it is, and the read is waited out rather than failed as an answer too long.
        self._busy_then(gate, 2, TAGGED_ENTRY)

        read = paired.entry("7b1c" * 8, retry_busy_timeout=30.0, max_response_kilobytes=1)

        assert read.uuid == "7b1c" * 8
        assert waited == [2.0, 2.0]


#: The status route's answer, for the tests that script it.
STATUS = json.dumps(
    {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
)


# Python's names for what an `on_wait` must not hand back: cspell:ignore awaitable coroutine


class GaveUp(Exception):
    """A program's own error, raised by its `on_wait` to stop waiting, and none of this client's."""


async def waiting_later(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` written for an event loop, which this client calling it would never await."""
    raise GaveUp


class TestTheCallbackBeforeAWait:
    """`on_wait`, handed to the client and called before each wait it makes on a refusal."""

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        """Every delay that would have been slept, without sleeping any of them."""
        recorded: list[float] = []
        monkeypatch.setattr(transport, "pause", recorded.append)
        return recorded

    @staticmethod
    def _refusing(gate: FakeGate, words: list[str], answers: dict[str, str]) -> None:
        """Refuse a request with each word in turn, then answer each path with its own body.

        The status route among them, which the handler answers here rather than the gate.
        """
        gate.version = None
        left = list(words)

        def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            if left:
                return 503, json.dumps({"error": left.pop(0)})

            return 200, answers[path]

        gate.handler = answer
        gate.retry_after = "3"

    def test_each_wait_is_announced_with_the_refusal_and_its_delay_before_it_is_made(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # Each call takes how many requests had arrived and how many waits were slept by then:
        # after the refusal it announces, and before the wait and the request that follow it.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["busy", "locked", "busy"], {"/gate/status": STATUS})
        told: list[tuple[type[GateError], str, float | None, float, int, int]] = []

        def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            assert isinstance(error, GateUnavailable)
            arrived, slept = len(gate.requests), len(waited)
            told.append((type(error), error.error, error.retry_after, delay, arrived, slept))

        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=30.0,
            retry_locked_timeout=30.0,
            on_wait=telling,
        )

        assert client.status().ok
        assert told == [
            (GateBusy, "busy", 3.0, 3.0, 1, 0),
            (DatabaseLocked, "locked", 3.0, 3.0, 2, 1),
            (GateBusy, "busy", 3.0, 3.0, 3, 2),
        ]
        assert waited == [3.0, 3.0, 3.0]
        assert len(gate.requests) == 4

    def test_the_status_asked_before_the_first_request_is_announced_as_well(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # The comparison spends the request's budgets, so its waits are the request's too.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        entry = f"/entries/{'7b1c' * 8}"
        self._refusing(gate, ["locked"], {"/gate/status": STATUS, entry: TAGGED_ENTRY})
        told: list[str] = []
        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            on_wait=lambda error, delay: told.append(gate.requests[-1][1]),
        )

        client.entry("7b1c" * 8, retry_locked_timeout=30.0)

        assert told == ["/gate/status"]
        assert [path for _, path in gate.requests] == ["/gate/status", "/gate/status", entry]

    def test_a_lock_read_off_the_certificate_is_announced_with_the_fallback_delay(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, responder: Issued,
        waited: list[float],
    ) -> None:
        # Nothing was sent and nothing named a delay, so the delay announced is the delay slept.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        gate.serve_with(responder)
        told: list[tuple[type[GateError], float]] = []
        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_locked_timeout=5.0,
            on_wait=lambda error, delay: told.append((type(error), delay)),
        )

        with pytest.raises(DatabaseLocked):
            client.status()

        fallback = transport.FALLBACK_RETRY_AFTER
        assert told == [(DatabaseLocked, fallback), (DatabaseLocked, fallback)]
        assert waited == [fallback, fallback]

    def test_a_callback_handing_back_a_coroutine_is_refused_in_place_of_the_wait(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # A lambda calling a coroutine function looks like any other callable until it is
        # called, so what it hands back is what tells, and the request is not asked again.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["busy"], {"/gate/status": STATUS})
        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=30.0,
            # codeql[py/unnecessary-lambda] the wrapper is the case: `waiting_later` is refused
            on_wait=lambda error, delay: waiting_later(error, delay),
        )

        with pytest.raises(TypeError, match="nothing to await or iterate") as refused:
            client.status()

        assert isinstance(refused.value.__context__, GateBusy), "the refusal passed to the callback"
        assert waited == []
        assert len(gate.requests) == 1

    def test_an_exception_from_the_callback_s_except_chains_the_caught_error_and_the_refusal(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # The chain as the docs give it: what the callback's own `except` caught comes first,
        # and the refusal is the context of that in turn.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["busy"], {"/gate/status": STATUS})

        def reading_a_deadline(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            try:
                float("not a number of seconds")
            except ValueError as unreadable:
                # `from` because bugbear asks for it inside an `except`: `__context__` is the same
                # without it.
                raise GaveUp from unreadable

        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=30.0,
            on_wait=reading_a_deadline,
        )

        with pytest.raises(GaveUp) as raised:
            client.status()

        caught = raised.value.__context__
        assert isinstance(caught, ValueError)
        assert isinstance(caught.__context__, GateBusy)
        assert waited == []

    def test_a_refusal_no_budget_waits_out_is_raised_without_a_call(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        told: list[float] = []
        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=3.0,
            on_wait=lambda error, delay: told.append(delay),
        )

        self._refusing(gate, ["locked"], {"/gate/status": STATUS})
        with pytest.raises(DatabaseLocked):
            client.status()
        assert told == []

        # Three seconds buy one wait of three, and the second refusal is raised as it came.
        self._refusing(gate, ["busy", "busy"], {"/gate/status": STATUS})
        with pytest.raises(GateBusy):
            client.status()
        assert told == [3.0]
        assert waited == [3.0]

    def test_an_exception_the_callback_raises_reaches_the_caller_as_raised_and_ends_the_call(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["busy"] * 5, {"/gate/status": STATUS})
        stopped = GaveUp("waited long enough")

        def giving_up(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise stopped

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=300.0, on_wait=giving_up
        )

        with pytest.raises(GaveUp) as raised:
            client.status()

        assert raised.value is stopped, "raised as it was, not wrapped"
        assert isinstance(raised.value.__context__, GateBusy), "the refusal passed to the callback"
        assert len(gate.requests) == 1
        assert waited == []

    def test_a_refusal_the_callback_raises_is_not_waited_out_in_its_turn(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        # A program may raise the refusal it was handed, which is a `503` the loop would
        # otherwise wait out: raised from the callback, it ends the call all the same.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["busy"] * 5, {"/gate/status": STATUS})

        def raising(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise error

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=300.0, on_wait=raising
        )

        with pytest.raises(GateBusy):
            client.status()

        assert len(gate.requests) == 1
        assert waited == []

    @pytest.mark.parametrize("raising", ["the refusal it was handed", "an exception of its own"])
    def test_an_exception_the_callback_raises_is_let_go_with_the_client_that_waited(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float],
        raising: str,
    ) -> None:
        # The frames that wait a refusal out each hold it, the callback's own among them, so the
        # refusal raised again through them may not keep them in its traceback: with the cyclic
        # collector off, dropping what the call raised is all it takes to free it, the refusal
        # and the client.
        stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["busy"] * 5, {})

        def stopping(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            if raising == "the refusal it was handed":
                raise error

            raise GaveUp("waited long enough")

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=300.0, on_wait=stopping
        )
        gc.collect()
        gc.disable()
        try:
            try:
                client.entry("ab" * 16)
            except GateBusy as raised:
                held: list[weakref.ref[object]] = [weakref.ref(raised), weakref.ref(client)]
            except GaveUp as raised:
                assert isinstance(raised.__context__, GateBusy)
                held = [weakref.ref(raised), weakref.ref(raised.__context__), weakref.ref(client)]
            del client
            assert len(held) == (2 if raising == "the refusal it was handed" else 3)
            assert [each() for each in held] == [None] * len(held)
        finally:
            gc.enable()

    def test_open_hands_the_callback_to_the_client_it_opens(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, waited: list[float]
    ) -> None:
        credentials_module.save(tmp_path / "kept", gate.port, bundle)
        self._refusing(gate, ["locked"], {"/gate/status": STATUS})
        told: list[type[GateError]] = []

        client = GateClient.open(
            tmp_path / "kept",
            connection_timeout=PEER_TIMEOUT,
            retry_locked_timeout=30.0,
            on_wait=lambda error, delay: told.append(type(error)),
        )

        assert client.status().ok
        assert told == [DatabaseLocked]
        assert waited == [3.0]


@pytest.mark.parametrize(
    ("setting", "value"),
    [
        ("connection_timeout", 0.0),
        ("connection_timeout", math.nan),
        ("connection_timeout", -1.0),
        ("retry_busy_timeout", math.nan),
        ("retry_locked_timeout", -1.0),
        ("retry_locked_timeout", math.inf),
        ("retry_undecided_timeout", math.nan),
        ("max_response_kilobytes", 1.5),
        ("max_response_kilobytes", 0),
        # `transport.connect` takes `None` for an exchange no setting reaches, so `None` is the one
        # value a change could let through as a limit nobody set. The rest are `response_limit`'s,
        # and `TestASettingThatCannotWork` holds all of them.
        ("max_response_kilobytes", None),
        ("on_wait", 5),
        ("on_wait", waiting_later),
    ],
)
def test_a_client_given_a_setting_that_cannot_work_is_refused_before_anything_is_dialed(
    setting: str, value: float, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # The command line refuses each of these as an argument, and a program has to meet the same
    # refusal: a NaN budget used to wait out a `503` forever, and a bad socket timeout left the
    # first call as a `ValueError` or an `OverflowError` from inside `socket`.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    given: dict[str, Any] = {setting: value}

    with pytest.raises(ValueError, match=setting):
        GateClient(stored, **given)

    with pytest.raises(ValueError, match=setting):
        GateClient.open(tmp_path / "kept", **given)

    assert gate.names == []


def test_a_budget_given_for_one_call_is_held_to_the_same_rule(
    gate: FakeGate, paired: GateClient
) -> None:
    with pytest.raises(ValueError, match="retry_busy_timeout"):
        paired.get("/gate/status", retry_busy_timeout=math.nan)

    with pytest.raises(ValueError, match="retry_locked_timeout"):
        paired.head("/gate/status", retry_locked_timeout=-1.0)

    with pytest.raises(ValueError, match="retry_undecided_timeout"):
        paired.send("GET", "/gate/status", retry_undecided_timeout=math.inf)

    with pytest.raises(ValueError, match="retry_busy_timeout"):
        paired.entry("7b1c" * 8, retry_busy_timeout=-1.0)

    with pytest.raises(ValueError, match="retry_locked_timeout"):
        paired.strip_attachment("7b1c" * 8, "a.pem", retry_locked_timeout=math.nan)

    with pytest.raises(ValueError, match="connection_timeout"):
        paired.update_field("7b1c" * 8, "Token", "invented", connection_timeout=0.0)

    with pytest.raises(ValueError, match="connection_timeout"):
        paired.send("GET", "/gate/status", connection_timeout=math.inf)

    assert gate.names == []


#: Every method that reads or writes one group or entry with its tag, which takes the budgets
#: `send` takes, since nothing but a second client would otherwise give one of them its own.
TAGGED_METHODS = (
    "group", "entry", "fields", "field", "attachments", "attachment", "head",
    "update_group", "delete_group", "update_entry", "delete_entry", "create_field",
    "update_field", "strip_field", "create_attachment", "update_attachment", "strip_attachment",
)

#: The settings each of them takes for one call, as `send` declares them.
PER_CALL = (
    "connection_timeout", "retry_busy_timeout", "retry_locked_timeout", "retry_undecided_timeout"
)


@pytest.mark.parametrize("method", (*TAGGED_METHODS, "get", "send"))
def test_every_tagged_call_takes_the_budgets_send_takes(method: str) -> None:
    taken = inspect.signature(getattr(GateClient, method)).parameters
    sent = inspect.signature(GateClient.send).parameters

    for budget in PER_CALL:
        assert taken[budget].kind is inspect.Parameter.KEYWORD_ONLY
        assert taken[budget].default is transport.KEEP
        assert taken[budget].annotation == sent[budget].annotation


@pytest.mark.parametrize("call", TAGGED, ids=TAGGED)
def test_a_connection_timeout_given_to_a_tagged_call_is_the_one_it_dials_with(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, call: str
) -> None:
    # The client's own for a call given none, and for the status route a client asks before its
    # first request, which waits on nothing whatever that request was given.
    gate.handler = lambda path, body, client: (
        200, TAGGED_ENTRY if call == "read" else '{"ok":true}'
    )
    dialed: list[float] = []

    def dial(host: str, port: int, timeout: float) -> socket.socket:
        dialed.append(timeout)
        return socket.create_connection((host, port), timeout)

    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, dial=dial)

    # Longer than the client's own rather than shorter, since both are waits on the stand-in.
    given = PEER_TIMEOUT + 3.5
    TAGGED[call](client, connection_timeout=given)
    TAGGED[call](client)

    assert dialed == [PEER_TIMEOUT, given, PEER_TIMEOUT]


def test_a_group_given_notes_alone_is_sent_no_name(gate: FakeGate, paired: GateClient) -> None:
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 200, '{"ok":true}'

    gate.handler = answer
    paired.update_group("7b1c" * 8, notes="invented")

    assert sent == [{"Notes": "invented"}]


def test_a_connection_timeout_given_to_a_head_or_a_get_is_the_one_it_dials_with(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    gate.handler = lambda path, body, client: (200, '{"ok":true}')
    dialed: list[float] = []

    def dial(host: str, port: int, timeout: float) -> socket.socket:
        dialed.append(timeout)
        return socket.create_connection((host, port), timeout)

    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, dial=dial)

    client.head("/groups/" + "7b1c" * 8, connection_timeout=PEER_TIMEOUT + 3.5)
    client.get("/groups", connection_timeout=PEER_TIMEOUT + 4.5)

    assert dialed == [PEER_TIMEOUT, PEER_TIMEOUT + 3.5, PEER_TIMEOUT + 4.5]


@pytest.mark.parametrize("word", ["busy", "locked", "undecided"])
@pytest.mark.parametrize(
    "call",
    [
        *TAGGED.values(),
        lambda client, **budgets: client.get("/groups", **budgets),
        lambda client, **budgets: client.head("/groups/" + "7b1c" * 8, **budgets),
    ],
    ids=[*TAGGED, "get", "head"],
)
def test_each_call_waits_a_refusal_out_under_the_budget_given_for_its_word(
    gate: FakeGate,
    paired: GateClient,
    monkeypatch: pytest.MonkeyPatch,
    call: Callable[..., object],
    word: str,
) -> None:
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    refusals = [word]

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if refusals:
            return 503, json.dumps({"error": refusals.pop()})
        return 200, TAGGED_ENTRY

    gate.handler = answer
    gate.retry_after = "3"

    call(paired, **{f"retry_{word}_timeout": 30.0})

    assert waited == [3.0]


def test_open_hands_the_create_budget_to_the_client_it_opens(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    credentials_module.save(tmp_path / "kept", gate.port, bundle)

    client = GateClient.open(tmp_path / "kept", retry_create_timeout=7.5)

    assert client._retry_create_timeout == 7.5


#: Padding that makes an answer longer than the smallest limit a read can be given, as a member no
#: reader asks for.
PAD = "x" * 2048

#: Every read whose answer grows with what the database holds, each made with whatever it is
#: handed, and an answer of the shape the gate gives it.
GROWING: dict[str, tuple[Callable[..., object], dict[str, Any]]] = {
    "groups": (lambda client, **given: client.groups(**given), {"groups": []}),
    "group": (
        lambda client, **given: client.group("7b1c" * 8, **given),
        {"uuid": "7b1c" * 8, "name": "Invented", "parent": None, "notes": ""},
    ),
    "subgroups": (lambda client, **given: client.subgroups(**given), {"groups": []}),
    "entries": (lambda client, **given: client.entries(**given), {"entries": []}),
    "entry": (
        lambda client, **given: client.entry("7b1c" * 8, **given),
        {
            "uuid": "7b1c" * 8, "group": "g", "fields": {}, "protected": [], "expires": None,
            **BUILT_IN_ICON,
        },
    ),
    "fields": (lambda client, **given: client.fields("7b1c" * 8, **given), {"fields": []}),
    "field": (
        lambda client, **given: client.field("7b1c" * 8, "Token", **given),
        {"name": "Token", "value": "invented", "protected": False},
    ),
    "attachments": (
        lambda client, **given: client.attachments("7b1c" * 8, **given),
        {"attachments": []},
    ),
    "attachment": (
        lambda client, **given: client.attachment("7b1c" * 8, "a.pem", **given),
        {"name": "a.pem", "size": 0, "content": ""},
    ),
    "get": (lambda client, **given: client.get("/entries", **given), {"entries": []}),
    "send": (lambda client, **given: client.send("GET", "/entries", **given), {"entries": []}),
}

#: The answer of the status route, for a test that scripts it.
SERVING = {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}


def _head(client: GateClient) -> None:
    """Ask with HEAD, whose answer `_padded` makes long by its tag, having no body to pad."""
    assert client.head("/groups/" + "7b1c" * 8) == '"' + PAD + '"'


#: The exchanges whose answer has a bounded shape, which no setting reaches, each with its
#: answer. With `GROWING` and `ELSEWHERE` they are every request a client makes, which
#: `test_every_request_a_client_makes_is_held_to_a_limit_by_a_test` holds them to.
BOUNDED: dict[str, tuple[Callable[[GateClient], object], dict[str, Any]]] = {
    "status": (lambda client: client.status(), SERVING),
    "identity": (
        lambda client: client.identity(),
        {
            "subject": "CN=agent-invented",
            "clientKey": "3a" * 32,
            "admissionKey": "5f" * 32,
            "expires": "2027-02-03T04:05:06Z",
            "profiles": ["reader"],
            "removedProfiles": [],
        },
    ),
    "group_access": (lambda client: client.group_access(), {"grants": {}, "sealed": False}),
    "entry_access": (
        lambda client: client.entry_access("7b1c" * 8), {"grants": {}, "sealed": False}
    ),
    "create_group": (lambda client: client.create_group("Invented"), {"uuid": "7b1c" * 8}),
    "update_group": (lambda client: client.update_group("7b1c" * 8, name="Renamed"), {}),
    "delete_group": (lambda client: client.delete_group("7b1c" * 8), {}),
    "create_entry": (lambda client: client.create_entry(title="Invented"), {"uuid": "7b1c" * 8}),
    "update_entry": (lambda client: client.update_entry("7b1c" * 8, title="Renamed"), {}),
    "delete_entry": (lambda client: client.delete_entry("7b1c" * 8), {}),
    "create_field": (lambda client: client.create_field("7b1c" * 8, "Token", "invented"), {}),
    "update_field": (lambda client: client.update_field("7b1c" * 8, "Token", "invented"), {}),
    "strip_field": (lambda client: client.strip_field("7b1c" * 8, "Token"), {}),
    "create_attachment": (
        lambda client: client.create_attachment("7b1c" * 8, "a.pem", b"invented"),
        {},
    ),
    "update_attachment": (
        lambda client: client.update_attachment("7b1c" * 8, "a.pem", b"invented"),
        {},
    ),
    "strip_attachment": (lambda client: client.strip_attachment("7b1c" * 8, "a.pem"), {}),
    "revoke_certificate": (lambda client: client.revoke_certificate(), {"ok": True}),
    "head": (_head, {}),
}

#: The call whose answer is read under the bounded limit and which is tested where its exchange is
#: scripted: a renewal, in `test_renewal.py`, by a client built to read a kilobyte.
ELSEWHERE = {"renew"}

#: The call that sends no request at all, so that no limit has anything to bound: it computes the
#: identifier a create key gives from the client key this client holds.
UNASKED = {"entry_uuid"}


def _padded(gate: FakeGate, answer: dict[str, Any]) -> None:
    """Answer every request with this made longer than a kilobyte, and the status route too.

    The answer to a HEAD has no body to make longer, so it carries a tag of that length.
    """
    gate.version = None

    def handler(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if gate.method() == "HEAD":
            gate.tag('"' + PAD + '"')

        return 200, json.dumps((SERVING if path == "/gate/status" else answer) | {"pad": PAD})

    gate.handler = handler


@pytest.mark.parametrize("read", GROWING)
def test_every_read_that_grows_takes_a_limit_as_send_takes_it(read: str) -> None:
    taken = inspect.signature(getattr(GateClient, read)).parameters["max_response_kilobytes"]
    sent = inspect.signature(GateClient.send).parameters["max_response_kilobytes"]

    assert taken.kind is inspect.Parameter.KEYWORD_ONLY
    assert taken.default is transport.KEEP
    assert taken.annotation == sent.annotation


def test_nothing_but_a_read_that_grows_takes_a_limit() -> None:
    # A limit offered where the answer has a bounded shape would be a setting that changes
    # nothing, or a setting that could stop a renewal. `open` builds a client, with its own.
    limited = {
        name
        for name, member in inspect.getmembers(GateClient, inspect.isfunction)
        if not name.startswith("_")
        and "max_response_kilobytes" in inspect.signature(member).parameters
    }

    assert limited == set(GROWING)
    assert not limited & set(BOUNDED)


def test_every_request_a_client_makes_is_held_to_a_limit_by_a_test() -> None:
    # A method that takes no limit and asks through `get` or `send` is under the client's own
    # setting unseen, and a bounded exchange that hands the client's setting on is stopped by
    # a limit lowered for the reads. Neither shows in a signature, so each method is in a table
    # the tests below make every request of, and a method written later belongs in a table
    # before this passes.
    public = {
        name
        for name, _ in inspect.getmembers(GateClient, inspect.isfunction)
        if not name.startswith("_")
    }

    assert public == set(GROWING) | set(BOUNDED) | ELSEWHERE | UNASKED
    assert not set(GROWING) & set(BOUNDED)
    assert not (ELSEWHERE | UNASKED) & (set(GROWING) | set(BOUNDED))


@pytest.mark.parametrize("read", GROWING)
def test_a_read_given_a_limit_under_its_answer_fails_whole_where_the_client_s_own_takes_it(
    gate: FakeGate, paired: GateClient, read: str
) -> None:
    call, answer = GROWING[read]
    _padded(gate, answer)

    call(paired)
    with pytest.raises(ProtocolError, match=r"over 1 kilobyte.*max_response_kilobytes"):
        call(paired, max_response_kilobytes=1)


@pytest.mark.parametrize("read", GROWING)
def test_a_read_given_a_limit_over_the_client_s_own_takes_what_the_client_s_own_refuses(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, read: str
) -> None:
    # A program does this for the attachment it knows is large: it raises the limit on that read
    # alone, and leaves a low limit on everything else.
    call, answer = GROWING[read]
    _padded(gate, answer)
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1)

    with pytest.raises(ProtocolError, match="over 1 kilobyte"):
        call(client)

    # The comparison that precedes a client's first request is over a kilobyte here as well,
    # and is read under the bounded limit whatever the read was given: what was refused is
    # the read, which was sent, and the refusal names the setting that raises its limit.
    assert gate.requests[0][1] == "/gate/status"
    assert gate.requests[-1][1] != "/gate/status", "the read was refused, not the comparison"

    with pytest.raises(ProtocolError, match=r"over 1 kilobyte.*max_response_kilobytes"):
        call(client, max_response_kilobytes=transport.KEEP)

    call(client, max_response_kilobytes=8)


def test_a_first_request_given_the_smallest_limit_is_still_preceded_by_its_comparison(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # The limit a read is given is the read's alone. The status this client compares before
    # its first request is over a kilobyte here, and it is read under the bounded limit, so
    # the read is sent and is what the limit refuses.
    _padded(gate, GROWING["entry"][1])
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT)

    with pytest.raises(ProtocolError, match="over 1 kilobyte"):
        client.entry("7b1c" * 8, max_response_kilobytes=1)

    assert [path for _, path in gate.requests] == ["/gate/status", "/entries/" + "7b1c" * 8]
    assert client.entry("7b1c" * 8).uuid == "7b1c" * 8
    assert len(gate.requests) == 3, "the comparison is not sent again"


def test_a_write_through_send_is_read_under_the_client_s_own_limit(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # `send` cannot know what a route answers with, so whatever it asks is under the client's
    # setting or the call's, a write as well as a read: the same write through `create_group`
    # is read under the bounded limit, which the table of bounded exchanges holds.
    _padded(gate, {"uuid": "7b1c" * 8})
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1)

    with pytest.raises(ProtocolError, match=r"over 1 kilobyte.*max_response_kilobytes"):
        client.send("POST", "/groups/root/groups", {"Name": "Invented"})

    made = client.send(
        "POST", "/groups/root/groups", {"Name": "Invented"}, max_response_kilobytes=8
    )

    assert made["uuid"] == "7b1c" * 8
    assert [method for method, path in gate.requests if path != "/gate/status"] == ["POST", "POST"]


@pytest.mark.parametrize("read", GROWING)
def test_a_read_given_a_limit_that_cannot_work_is_refused_before_anything_is_dialed(
    gate: FakeGate, paired: GateClient, read: str
) -> None:
    call, _ = GROWING[read]

    with pytest.raises(ValueError, match="max_response_kilobytes"):
        call(paired, max_response_kilobytes=0)

    assert gate.names == [], "not even the comparison that precedes a first request"


def test_a_limit_given_for_one_read_is_held_to_the_client_s_rule(
    gate: FakeGate, paired: GateClient
) -> None:
    # `None` is what a change could mistake for the client's own, which a read is given as `KEEP`.
    # Every other value the rule refuses is `response_limit`'s, which `TestASettingThatCannotWork`
    # holds, and the test above holds every growing read to it.
    with pytest.raises(ValueError, match="max_response_kilobytes"):
        paired.entry("7b1c" * 8, max_response_kilobytes=cast(Any, None))

    assert gate.names == []


@pytest.mark.parametrize("exchange", BOUNDED)
def test_an_answer_of_a_bounded_shape_is_read_whatever_limit_the_client_was_built_with(
    tmp_path: Path,
    bundle: dict[str, Any],
    gate: FakeGate,
    monkeypatch: pytest.MonkeyPatch,
    exchange: str,
) -> None:
    # A limit lowered for the reads must not be what refuses a status, an identity, the answer
    # to a write or a revocation: each is over a kilobyte here, the status that precedes a
    # first request among them, and the client was built to take 1.
    call, answer = BOUNDED[exchange]
    _padded(gate, answer)
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1)
    limits: list[object] = []
    connect = transport.connect

    def recorded(*positional: Any, **named: Any) -> Any:
        limits.append(named.get("max_response_kilobytes"))
        return connect(*positional, **named)

    monkeypatch.setattr(transport, "connect", recorded)

    call(client)

    # No number reaches the connection, the bounded limit's own included: a connection given
    # a number takes it for a setting, and words an answer over it as a setting could raise.
    assert set(limits) == {None}, "the comparison and the exchange"
    assert len(json.dumps(answer | {"pad": PAD})) > 1024
    assert gate.failures == []
    with pytest.raises(ProtocolError, match="over 1 kilobyte"):
        client.get("/gate/whoami")


@pytest.mark.parametrize(
    ("status", "raised"), [(404, RouteRefused), (412, PreconditionFailed), (401, NotAdmitted)]
)
def test_a_refusal_is_read_as_that_refusal_under_the_smallest_limit(
    gate: FakeGate, paired: GateClient, status: int, raised: type[Exception]
) -> None:
    # A refusal is far under a kilobyte, so a read given the smallest limit there is still
    # reads why it was refused rather than failing on the length of the refusal.
    gate.handler = lambda path, body, client: (status, json.dumps({"error": "invented"}))

    with pytest.raises(raised):
        paired.entry("7b1c" * 8, max_response_kilobytes=1)


def test_credentials_naming_a_port_tcp_does_not_have_make_no_client(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # `load` refuses such a file; this is a `Credentials` a program built for itself.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    with pytest.raises(ValueError, match="port"):
        GateClient(dataclasses.replace(stored, port=70000))


def test_an_identity_cut_short_opens_no_client_and_the_error_names_its_file(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
) -> None:
    # `client.json` reads and names its port, so `load` finds nothing wrong: the key beside it is
    # read first by `ssl`, as the client is built, and used to leave as an `SSLError`.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    stored.identity.write_bytes(stored.identity.read_bytes()[:300])

    with pytest.raises(StorageError, match=r"identity\.pem"):
        GateClient.open(tmp_path / "kept")


@pytest.mark.parametrize(
    "answer",
    [
        {"ok": "false", "database": "abcdef01", "version": __version__, "revision": "0123abcd"},
        {"ok": True, "database": None, "version": __version__, "revision": "0123abcd"},
        {"ok": True, "database": "abcdef01", "revision": "0123abcd"},
        {"ok": True, "database": "abcdef01", "version": __version__},
        {"ok": True, "database": "abcdef01", "version": __version__, "revision": None},
    ],
    ids=["ok as text", "a null database", "no version", "no revision", "a null revision"],
)
def test_a_status_this_client_cannot_read_is_a_protocol_error(
    answer: dict[str, Any], gate: FakeGate, paired: GateClient
) -> None:
    # `bool` read the text "false" as true, so a script reading the exit code was told the gate
    # was serving, and `str` made a `null` database the word "None".
    gate.version = None
    gate.handler = lambda path, body, client: (200, json.dumps(answer))

    with pytest.raises(ProtocolError, match="status"):
        paired.status()


#: The client key the `bundle` fixture hands over, which every identifier below is derived from.
CLIENT_KEY = "c1" * 32


def test_the_identifier_a_key_gives_is_known_before_anything_is_sent(
    gate: FakeGate, paired: GateClient
) -> None:
    # From the client key the gate handed over, which a renewal keeps, and with nothing asked.
    key = api.new_create_key()

    assert paired.entry_uuid(key) == create_key.entry_uuid(CLIENT_KEY, key)
    assert gate.requests == []

    for refused in ("", 7):
        with pytest.raises(ValueError, match="at least one character"):
            paired.entry_uuid(refused)  # type: ignore[arg-type]


@pytest.mark.parametrize("given", [None, "0f1e2d3c" * 4], ids=["made here", "given"])
def test_an_identifier_taken_on_the_first_try_is_uuid_taken_and_a_new_key_makes_the_entry(
    gate: FakeGate, paired: GateClient, given: str | None
) -> None:
    # Only the caller knows whether a key it gave was used before, so a key given and a key
    # made here are answered alike. Called again with no key, the call makes another key.
    keys: list[str] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        keys.append(json.loads(body)["createKey"])
        if len(keys) == 1:
            return already_created()

        return written(uuid=create_key.entry_uuid(CLIENT_KEY, keys[-1]))

    gate.handler = answer

    with pytest.raises(UuidTaken) as raised:
        paired.create_entry(title="an invented entry", create_key=given)

    assert raised.value.uuid == paired.entry_uuid(keys[0])
    assert given is None or keys[0] == given
    assert len(gate.requests) == 1, "nothing sent again"

    made = paired.create_entry(title="an invented entry")

    assert keys[1] != keys[0]
    assert made == paired.entry_uuid(keys[1]) != raised.value.uuid


#: A value of the entry made below, which nothing raised for an uncertain create may carry.
SECRET = "not-a-real-password"


class TestSendingACreateAgain:
    """`create_entry` sends a create again, under its key, for as long as its answer may be lost."""

    @pytest.fixture
    def moment(self, monkeypatch: pytest.MonkeyPatch) -> list[float]:
        """The clock a create's deadline is read off, which only `waited` and a test move."""
        now = [0.0]
        monkeypatch.setattr(transport, "clock", lambda: now[0])
        return now

    @pytest.fixture
    def waited(self, monkeypatch: pytest.MonkeyPatch, moment: list[float]) -> list[float]:
        """Every delay that would have been slept, without sleeping any, each moving the clock."""
        recorded: list[float] = []

        def pause(seconds: float) -> None:
            recorded.append(seconds)
            moment[0] += seconds

        monkeypatch.setattr(transport, "pause", pause)
        return recorded

    @pytest.fixture
    def stored(
        self, tmp_path: Path, bundle: dict[str, Any], gate: FakeGate
    ) -> credentials_module.Credentials:
        """The credentials of a pairing with this gate, for a client built with its own settings."""
        return credentials_module.save(tmp_path / "kept", gate.port, bundle)

    @staticmethod
    def _making(gate: FakeGate, *, landing: bool = True) -> tuple[dict[str, str], list[str]]:
        """Answer a create as the plugin answers a create, keeping what was made and each key sent.

        The first try of a key makes the entry under the identifier it gives and the tries after
        are `409 already created`. Not `landing`, a try whose answer `lose_answers` throws away
        made nothing, which is a create whose connection broke before it reached the write.
        """
        made: dict[str, str] = {}
        keys: list[str] = []

        def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            key = json.loads(body)["createKey"]
            keys.append(key)
            if key in made:
                return already_created()

            if landing or gate.lose_answers == 0:
                made[key] = create_key.entry_uuid(CLIENT_KEY, key)

            return written(uuid=create_key.entry_uuid(CLIENT_KEY, key))

        gate.handler = answer
        return made, keys

    @staticmethod
    def _dialing(*refused: int) -> Callable[[str, int, float], socket.socket]:
        """A dial that refuses the dials it is told to, counted from one, and makes the rest.

        The first dial is the status route a paired client asks before its first request.
        """
        dials = [0]

        def dial(host: str, port: int, timeout: float) -> socket.socket:
            dials[0] += 1
            if dials[0] in refused:
                raise ConnectionRefusedError("refused by an invented relay")

            return socket.create_connection((host, port), timeout)

        return dial

    @pytest.mark.parametrize("landing", [True, False], ids=["landed", "never reached"])
    def test_a_lost_answer_is_sent_again_and_the_identifier_of_the_one_entry_comes_back(
        self, gate: FakeGate, paired: GateClient, waited: list[float], landing: bool
    ) -> None:
        # Whether the first try made the entry or not, one entry is made under the identifier the
        # key gives, and the call returns that identifier, as a `201` would.
        made, keys = self._making(gate, landing=landing)
        gate.lose_answers = 1

        uuid = paired.create_entry(title="an invented entry")

        assert list(made.values()) == [uuid]
        assert len(keys) == 2 and keys[0] == keys[1], "the same key on every try"
        assert uuid == paired.entry_uuid(keys[0])
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    def test_a_create_nothing_was_sent_for_is_a_transport_error_and_makes_nothing(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # Nothing reached the gate, so nothing was made, and the failure is what it was before
        # creates were sent again: not a `CreateUncertain`, and not tried again.
        made, _ = self._making(gate)
        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, dial=self._dialing(2))

        with pytest.raises(TransportError, match="invented relay") as raised:
            client.create_entry(title="an invented entry")

        assert not isinstance(raised.value, CreateUncertain)
        assert (made, gate.requests, waited) == ({}, [], [])

    def test_a_dial_that_fails_once_a_try_may_have_landed_is_tried_again(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # The status route, the create whose answer is lost, a refused dial and the try that
        # finds the entry made: once a try may have reached the gate, nothing raised is the
        # answer to the create any more, a dial that fails included.
        made, keys = self._making(gate)
        gate.lose_answers = 1
        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, dial=self._dialing(3))

        uuid = client.create_entry(title="an invented entry")

        assert list(made.values()) == [uuid]
        assert len(keys) == 2
        assert waited == [transport.FALLBACK_RETRY_AFTER] * 2

    def test_a_503_on_a_try_after_a_lost_answer_is_waited_out_under_the_create_budget(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # Unchanged inside a try, where no `503` budget is set, so the `GateBusy` ends that try;
        # the create budget then sends it again after the delay the gate asked for.
        made, keys = self._making(gate)
        making = gate.handler
        answered = [0]

        def busy_once(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            answered[0] += 1
            if answered[0] == 2:
                return 503, json.dumps({"error": "busy"})

            return making(path, body, client)

        gate.handler = busy_once
        gate.retry_after = "3"
        gate.lose_answers = 1

        uuid = paired.create_entry(title="an invented entry")

        assert list(made.values()) == [uuid]
        assert len(keys) == 2
        assert waited == [transport.FALLBACK_RETRY_AFTER, 3.0]

    def test_a_create_whose_answers_are_all_lost_is_uncertain_and_carries_no_value(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # Six seconds is the first try and three more. The error carries what settling the create
        # takes and nothing the entry holds, since an exception is what gets logged.
        made, keys = self._making(gate)
        gate.lose_answers = 100
        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, retry_create_timeout=6)

        with pytest.raises(CreateUncertain) as raised:
            client.create_entry(
                title="an invented entry",
                password=SECRET,
                fields={"api key": api.NewField("not-a-real-key", protected=True)},
            )

        uncertain = raised.value
        assert isinstance(uncertain, TransportError), "caught where a failed connection is"
        assert len(keys) == 4 and set(keys) == {uncertain.create_key}
        assert uncertain.uuid == client.entry_uuid(uncertain.create_key)
        assert list(made.values()) == [uncertain.uuid]
        assert waited == [transport.FALLBACK_RETRY_AFTER] * 3
        assert isinstance(uncertain.__cause__, TransportError)

        told = [str(uncertain), repr(uncertain), repr(vars(uncertain)), repr(uncertain.args)]
        told.append(str(uncertain.__cause__))
        for value in (SECRET, "not-a-real-key", "an invented entry"):
            assert not any(value in text for text in told), f"{value!r} is carried"

    @pytest.mark.parametrize("word", ["busy", "locked", "undecided"])
    def test_a_create_waits_a_refusal_out_under_the_client_s_budget_for_its_word(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        word: str,
    ) -> None:
        self._making(gate)
        making = gate.handler
        refusals = [word]
        gate.handler = lambda path, body, client: (
            (503, json.dumps({"error": refusals.pop()}))
            if refusals
            else making(path, body, client)
        )
        gate.retry_after = "3"
        budget: dict[str, Any] = {f"retry_{word}_timeout": 30.0}

        GateClient(stored, connection_timeout=PEER_TIMEOUT, **budget).create_entry(title="x")

        assert waited == [3.0]

    def test_a_create_refused_as_busy_and_then_lost_is_uncertain(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # Both in one try: the refusal waited out settles nothing about the answer lost after it,
        # and a program told that nothing was made would make a second entry.
        made, _ = self._making(gate)
        making = gate.handler
        refusals = ["busy"]

        def busy_once(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            if refusals:
                return 503, json.dumps({"error": refusals.pop()})
            gate.lose_answers = 1
            return making(path, body, client)

        gate.handler = busy_once
        gate.retry_after = "3"

        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=30.0,
            retry_create_timeout=0,
        )

        with pytest.raises(CreateUncertain) as raised:
            client.create_entry(title="x")

        assert list(made.values()) == [raised.value.uuid]
        assert waited == [3.0]

    def test_a_refusal_the_callback_hands_back_before_anything_was_made_is_that_refusal(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        gate.handler = lambda path, body, client: (503, json.dumps({"error": "busy"}))

        def raising(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise error

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=raising
        )

        with pytest.raises(GateBusy):
            client.create_entry(title="x")

        assert waited == []

    @pytest.mark.parametrize("landing", [True, False], ids=["landed", "never reached"])
    def test_an_uncertain_create_is_settled_by_its_key(
        self, gate: FakeGate, paired: GateClient, waited: list[float], landing: bool
    ) -> None:
        # Sent again with the key it carries: `UuidTaken` where an earlier try made the entry,
        # with the identifier it carried, and the entry made where none did.
        made, _ = self._making(gate, landing=landing)
        gate.lose_answers = 100

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry", retry_create_timeout=None)

        uncertain = raised.value
        gate.lose_answers = 0

        if landing:
            with pytest.raises(UuidTaken) as taken:
                paired.create_entry(title="an invented entry", create_key=uncertain.create_key)

            assert taken.value.uuid == uncertain.uuid
        else:
            settled = paired.create_entry(
                title="an invented entry", create_key=uncertain.create_key
            )
            assert settled == uncertain.uuid

        assert list(made.values()) == [uncertain.uuid]
        assert waited == []

    def test_on_wait_is_told_each_time_a_create_is_sent_again(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        self._making(gate)
        gate.lose_answers = 2
        told: list[tuple[type[GateError], str, str, float]] = []

        def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            assert isinstance(error, CreateUncertain)
            told.append((type(error), error.create_key, error.uuid, delay))

        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, on_wait=telling)

        uuid = client.create_entry(title="an invented entry")

        key = told[0][1]
        assert told == [(CreateUncertain, key, uuid, transport.FALLBACK_RETRY_AFTER)] * 2
        assert waited == [transport.FALLBACK_RETRY_AFTER] * 2

    def test_a_budget_of_none_or_zero_raises_the_first_lost_answer_as_uncertain(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        self._making(gate)
        gate.lose_answers = 100
        unbudgeted = GateClient(stored, connection_timeout=PEER_TIMEOUT, retry_create_timeout=None)

        for client, budget in ((unbudgeted, transport.KEEP), (unbudgeted, 0.0)):
            with pytest.raises(CreateUncertain):
                client.create_entry(title="an invented entry", retry_create_timeout=budget)

        assert len(gate.requests) == 2
        assert waited == []

    def test_a_budget_given_to_the_call_is_spent_in_place_of_the_client_s(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        made, _ = self._making(gate)
        gate.lose_answers = 1
        unbudgeted = GateClient(stored, connection_timeout=PEER_TIMEOUT, retry_create_timeout=None)

        uuid = unbudgeted.create_entry(title="an invented entry", retry_create_timeout=2)

        assert list(made.values()) == [uuid]
        assert waited == [transport.FALLBACK_RETRY_AFTER]

        gate.lose_answers = 1
        with pytest.raises(CreateUncertain):
            GateClient(stored, connection_timeout=PEER_TIMEOUT).create_entry(
                title="an invented entry", retry_create_timeout=None
            )

    @pytest.mark.parametrize("budget", [-1.0, math.nan, math.inf])
    def test_a_budget_that_cannot_be_spent_is_refused_before_anything_is_sent(
        self, gate: FakeGate, stored: credentials_module.Credentials, budget: float
    ) -> None:
        with pytest.raises(ValueError, match="retry_create_timeout"):
            GateClient(stored, retry_create_timeout=budget)

        with pytest.raises(ValueError, match="retry_create_timeout"):
            GateClient(stored).create_entry(title="x", retry_create_timeout=budget)

        assert gate.requests == []

    def test_an_answer_of_the_gate_s_on_a_try_after_a_lost_answer_is_uncertain_at_once(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # Asking again asks the same question, so a `404` ends the call; but an earlier try may
        # have made the entry, so it ends as `CreateUncertain` with the `404` as its cause.
        self._making(gate)
        making = gate.handler

        def gone(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            making(path, body, client)
            return (404, '{"error":"not found"}') if len(gate.requests) > 1 else written()

        gate.handler = gone
        gate.lose_answers = 1

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry")

        assert isinstance(raised.value.__cause__, RouteRefused)
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    def test_a_handshake_tls_refuses_on_a_try_after_a_lost_answer_is_uncertain_at_once(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # Bytes that are no TLS, where the third dial was meant to reach the gate: the next
        # handshake meets the same peer, so the call ends rather than spending its budget.
        self._making(gate)
        gate.lose_answers = 1
        peers: list[socket.socket] = []
        dials = [0]

        def dial(host: str, port: int, timeout: float) -> socket.socket:
            dials[0] += 1
            if dials[0] < 3:
                return socket.create_connection((host, port), timeout)

            # Python's own name for a connected pair: cspell:ignore socketpair
            ours, theirs = socket.socketpair()
            theirs.sendall(b"HTTP/1.1 400 Bad Request\r\nContent-Length: 0\r\n\r\n")
            peers.append(theirs)
            return ours

        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, dial=dial)
        try:
            with pytest.raises(CreateUncertain) as raised:
                client.create_entry(title="an invented entry")
        finally:
            for peer in peers:
                peer.close()

        assert isinstance(raised.value.__cause__, TransportError)
        assert isinstance(raised.value.__cause__.__cause__, ssl.SSLError)
        assert dials[0] == 3
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    @staticmethod
    def _then(gate: FakeGate, *answers: tuple[int, str]) -> list[int]:
        """Answer the creates after the first with `answers` in turn, and as the plugin does after.

        The first create is answered as `_making` answers it, which `lose_answers` can lose, so
        a test plays what the gate answers the tries after a lost answer. Hands back the count of
        creates answered, the status route not among them.
        """
        making = gate.handler
        answered = [0]

        def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            answered[0] += 1
            if 1 < answered[0] <= len(answers) + 1:
                return answers[answered[0] - 2]

            return making(path, body, client)

        gate.handler = answer
        return answered

    @pytest.mark.parametrize("word", ["not verified", "internal error"])
    def test_a_500_that_may_leave_the_write_in_place_is_uncertain_at_once(
        self, gate: FakeGate, paired: GateClient, waited: list[float], word: str
    ) -> None:
        # On the first try, since the write may have landed whatever the gate answered after it,
        # and not sent again, since asking again asks the same question of the same database.
        gate.handler = lambda path, body, client: (500, json.dumps({"error": word}))

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry")

        cause = raised.value.__cause__
        assert isinstance(cause, RouteRefused) and (cause.status, cause.error) == (500, word)
        assert len(gate.requests) == 1
        assert waited == []

    def test_a_500_not_saved_was_taken_back_out_and_is_raised_as_it_came(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        gate.handler = lambda path, body, client: (500, json.dumps({"error": "not saved"}))

        with pytest.raises(RouteRefused) as raised:
            paired.create_entry(title="an invented entry")

        assert type(raised.value) is RouteRefused
        assert (raised.value.status, raised.value.error) == (500, "not saved")
        assert (len(gate.requests), waited) == (1, [])

    @pytest.mark.parametrize("answer", ["{}", "not an object"], ids=["no uuid", "no JSON"])
    def test_a_201_that_will_not_read_is_uncertain_at_once(
        self, gate: FakeGate, paired: GateClient, waited: list[float], answer: str
    ) -> None:
        # The gate made the entry and the answer does not name it, so the key and the
        # identifier it gives are what is left to settle it with.
        gate.handler = lambda path, body, client: (201, answer)

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry")

        assert isinstance(raised.value.__cause__, ProtocolError)
        assert raised.value.uuid == paired.entry_uuid(raised.value.create_key)
        assert (len(gate.requests), waited) == (1, [])

    def test_an_answer_cut_inside_its_head_on_the_first_try_is_uncertain_at_once(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # Cut from the create's own answer only, so that the status route before it reads whole:
        # the request was written, so what will not read after it may follow a write that landed.
        made = '{"uuid":"' + "7B1C" * 8 + '"}'

        def cut(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            gate.truncate = len(made) + 6
            return 201, made

        gate.handler = cut

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry")

        assert isinstance(raised.value.__cause__, ProtocolError)
        assert "header block" in str(raised.value.__cause__)
        assert (len(gate.requests), waited) == (1, [])

    def test_a_409_conflict_on_a_try_after_a_lost_answer_is_uncertain_rather_than_made(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # Only `already created` is an earlier try having landed; `conflict` is a name in the
        # body, and no sign of whether the first try made the entry.
        self._making(gate)
        self._then(gate, (409, json.dumps({"error": "conflict"})))
        gate.lose_answers = 1

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry")

        cause = raised.value.__cause__
        assert isinstance(cause, RouteRefused) and (cause.status, cause.error) == (409, "conflict")
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    def test_no_icon_ends_the_create_as_a_conflict_does(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # The try it answers made nothing, so on the first try it is the refusal itself. After a
        # lost answer it is uncertain, as `conflict` is.
        gate.handler = lambda path, body, client: no_icon()
        with pytest.raises(NoIcon):
            paired.create_entry(title="an invented entry", icon="a9c6" * 8)
        assert (len(gate.requests), waited) == (1, [])

        gate.lose_answers = 1
        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry", icon="a9c6" * 8)

        assert isinstance(raised.value.__cause__, NoIcon)
        assert (len(gate.requests), waited) == (3, [transport.FALLBACK_RETRY_AFTER])

    @pytest.mark.parametrize("stored", [True, False])
    def test_a_create_tells_once_whether_the_icon_s_name_was_stored(
        self, gate: FakeGate, paired: GateClient, waited: list[float], stored: bool
    ) -> None:
        # The first answer is lost and the repeat makes the entry, so the create is sent twice and
        # the callback still called once.
        self._making(gate, landing=False)
        making = gate.handler

        def named(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            status, answered = making(path, body, client)
            return status, json.dumps({**json.loads(answered), "iconNameStored": stored})

        gate.handler = named
        gate.lose_answers = 1
        told: list[bool] = []

        paired.create_entry(
            icon_name="invented icon", icon_picture=b"invented", on_icon_name=told.append
        )

        assert told == [stored]
        assert len(gate.requests) == 2

    def test_a_create_settled_by_its_identifier_being_taken_tells_nothing_of_the_name(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # `409 already created` has no `iconNameStored`, and nothing is made up for it.
        made, _ = self._making(gate)
        gate.lose_answers = 1
        told: list[bool] = []

        uuid = paired.create_entry(
            icon_name="invented icon", icon_picture=b"invented", on_icon_name=told.append
        )

        assert list(made.values()) == [uuid]
        assert told == []

    def test_an_exception_from_on_icon_name_leaves_as_it_is_and_sends_nothing_again(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # A failure a lost connection would have is the one a repeat would be made for, and the
        # entry is made by the time the callback is called.
        raised = TransportError("raised by the program")
        gate.handler = lambda path, body, client: written(uuid="7B1C" * 8, icon_name_stored=True)

        def refusing(stored: bool) -> None:
            raise raised

        with pytest.raises(TransportError) as left:
            paired.create_entry(
                icon_name="invented icon", icon_picture=b"invented", on_icon_name=refusing
            )

        assert left.value is raised
        assert (len(gate.requests), waited) == (1, [])

    @pytest.mark.parametrize(
        "answer",
        [{}, {"iconNameStored": None}, {"iconNameStored": "true"}, {"iconNameStored": 1}],
        ids=["absent", "null", "text", "a number"],
    )
    def test_a_201_without_a_readable_word_on_the_name_is_uncertain(
        self, gate: FakeGate, paired: GateClient, waited: list[float], answer: dict[str, Any]
    ) -> None:
        # Required where the request names a picture and a name, so it is read as the identifier
        # is, whether or not the program asked to be told.
        gate.handler = lambda path, body, client: (201, json.dumps({"uuid": "7B1C" * 8, **answer}))

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(icon_name="invented icon", icon_picture=b"invented")

        assert isinstance(raised.value.__cause__, ProtocolError)
        assert (len(gate.requests), waited) == (1, [])

    # Python's own names for a stream that ended: cspell:ignore SSLEOF
    @pytest.mark.parametrize(
        "cause",
        [ssl.SSLEOFError(8, "EOF"), ssl.SSLZeroReturnError(6, "closed"), ssl.SSLSyscallError(5)],
        ids=["end of the stream", "a close", "a reset"],
    )
    def test_a_handshake_that_ended_at_the_transport_is_tried_again(
        self, cause: ssl.SSLError
    ) -> None:
        failure = TransportError("the handshake failed")
        failure.__cause__ = cause

        assert not client_module._lasting(failure)

    @pytest.mark.parametrize(
        "cause",
        [ssl.SSLCertVerificationError(1, "invented"), ssl.SSLError(1, "an alert")],
        ids=["a certificate", "an alert"],
    )
    def test_a_handshake_tls_itself_refused_is_not_tried_again(self, cause: ssl.SSLError) -> None:
        failure = TransportError("the handshake failed")
        failure.__cause__ = cause

        assert client_module._lasting(failure)

    def test_the_503_budgets_are_spent_once_for_the_whole_create(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # A busy budget of a single wait: spent by the second try, so the third and the fourth
        # meet their `503`s with nothing left of it, and wait under the create's deadline alone.
        self._making(gate)
        busy = (503, json.dumps({"error": "busy"}))
        self._then(gate, busy, busy, busy)
        gate.lose_answers = 1
        told: list[str] = []

        def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            told.append(type(error).__name__)

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=2, on_wait=telling
        )

        client.create_entry(title="an invented entry")

        uncertain, busy_wait = CreateUncertain.__name__, GateBusy.__name__
        assert told == [uncertain, busy_wait, uncertain, uncertain]
        assert waited == [transport.FALLBACK_RETRY_AFTER] * 4

    def test_no_try_starts_once_the_create_budget_has_passed(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        moment: list[float],
    ) -> None:
        # Each try takes five seconds of the clock: the first loses its answer at five, the
        # second starts at seven and loses its answer at twelve, past the eleven the budget of
        # six gives, so no third starts, where counting the waits alone would start two more.
        self._making(gate)
        making = gate.handler

        def slow(path: str, body: str, client: bytes | None) -> tuple[int, str]:
            moment[0] += 5
            return making(path, body, client)

        gate.handler = slow
        gate.lose_answers = 100
        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, retry_create_timeout=6)

        with pytest.raises(CreateUncertain):
            client.create_entry(title="an invented entry")

        assert len(gate.requests) == 2
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    def test_a_try_s_own_503_waits_end_at_the_create_deadline(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # A busy budget of a hundred seconds, held to the six the create has left: the wait
        # before the second try, two waits inside it, and then the deadline.
        self._making(gate)
        self._then(gate, *[(503, json.dumps({"error": "busy"}))] * 100)
        gate.lose_answers = 1
        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=100, retry_create_timeout=6
        )

        with pytest.raises(CreateUncertain) as raised:
            client.create_entry(title="an invented entry")

        assert isinstance(raised.value.__cause__, GateBusy)
        assert waited == [transport.FALLBACK_RETRY_AFTER] * 3

    def test_no_try_follows_a_503_wait_that_on_wait_carried_past_the_deadline(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        moment: list[float],
    ) -> None:
        # The deadline is six, from the first answer lost at none. The second try's `503` asks
        # for two seconds at two, which the deadline allows, and the callback takes ten before
        # them, so the wait is over at fourteen and no third try starts after it.
        self._making(gate)
        answered = self._then(gate, *[(503, json.dumps({"error": "busy"}))] * 100)
        gate.lose_answers = 1

        def slow(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            if isinstance(error, GateBusy):
                moment[0] += 10

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=100,
            retry_create_timeout=6, on_wait=slow,
        )

        with pytest.raises(CreateUncertain) as raised:
            client.create_entry(title="an invented entry")

        assert isinstance(raised.value.__cause__, GateBusy)
        assert answered == [2]
        assert waited == [transport.FALLBACK_RETRY_AFTER] * 2
        assert moment == [14]

    def test_no_try_follows_an_on_wait_between_tries_that_ran_past_the_deadline(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        moment: list[float],
    ) -> None:
        _, keys = self._making(gate)
        gate.lose_answers = 1

        def slow(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            moment[0] += 10

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_create_timeout=6, on_wait=slow
        )

        with pytest.raises(CreateUncertain):
            client.create_entry(title="an invented entry")

        assert len(keys) == 1

    def test_a_try_refused_and_then_never_sent_made_nothing(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # The status route, the create refused as busy, and a dial that fails: the request the
        # gate refused was written, and the request after it was not.
        gate.handler = lambda path, body, client: (503, json.dumps({"error": "busy"}))
        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30, dial=self._dialing(3)
        )

        with pytest.raises(TransportError, match="invented relay") as raised:
            client.create_entry(title="an invented entry")

        assert not isinstance(raised.value, CreateUncertain)
        assert len(gate.requests) == 1

    def test_exceptions_that_name_each_other_still_carry_the_uncertain_create(self) -> None:
        # Python keeps such a circle where a callback made one, and following it would never end.
        raised: Exception = ValueError("the callback's own")
        other: Exception = KeyError("what it was handling")
        raised.__context__, other.__context__ = other, raised
        uncertain = CreateUncertain("0f1e2d3c" * 4, "A9C6" * 8)

        client_module._beneath(raised, GateBusy("busy"), uncertain)

        assert raised.__context__ is other
        assert other.__context__ is uncertain

    def test_a_503_after_a_lost_answer_asking_past_the_deadline_is_uncertain(
        self, gate: FakeGate, paired: GateClient, waited: list[float]
    ) -> None:
        # Four seconds: two are spent before the second try, whose `503` asks for three more.
        self._making(gate)
        self._then(gate, (503, json.dumps({"error": "busy"})))
        gate.retry_after = "3"
        gate.lose_answers = 1

        with pytest.raises(CreateUncertain) as raised:
            paired.create_entry(title="an invented entry", retry_create_timeout=4)

        assert isinstance(raised.value.__cause__, GateBusy)
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    @pytest.mark.parametrize(
        "stop", [RuntimeError("a deadline of the program's"), GateError("a stop of the program's")]
    )
    def test_an_on_wait_raising_between_tries_ends_the_call_above_the_uncertain_create(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        stop: Exception,
    ) -> None:
        self._making(gate)
        gate.lose_answers = 100

        def stopping(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise stop

        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, on_wait=stopping)

        with pytest.raises(type(stop)) as raised:
            client.create_entry(title="an invented entry")

        assert raised.value is stop
        uncertain = stop.__context__
        assert isinstance(uncertain, CreateUncertain)
        assert isinstance(uncertain.__cause__, TransportError)
        assert uncertain.uuid == client.entry_uuid(uncertain.create_key)
        assert (len(gate.requests), waited) == (1, [])

    @pytest.mark.parametrize(
        "stop", [RuntimeError("a deadline of the program's"), GateError("a stop of the program's")]
    )
    def test_an_on_wait_raising_inside_a_second_try_ends_the_call_above_the_uncertain_create(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        stop: Exception,
    ) -> None:
        # The second try's `503` is waited out under the busy budget, and what the callback
        # raises there is never taken for the gate's refusal and sent again: it ends the call,
        # with the create it leaves unsettled beneath it and the `503` beneath that.
        self._making(gate)
        self._then(gate, (503, json.dumps({"error": "busy"})))
        gate.lose_answers = 1

        def stopping(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            if isinstance(error, GateBusy):
                raise stop

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=10, on_wait=stopping
        )

        with pytest.raises(type(stop)) as raised:
            client.create_entry(title="an invented entry")

        assert raised.value is stop
        uncertain = stop.__context__
        assert isinstance(uncertain, CreateUncertain)
        assert isinstance(uncertain.__cause__, GateBusy)
        assert len(gate.requests) == 2
        assert waited == [transport.FALLBACK_RETRY_AFTER]

    def test_an_on_wait_raising_the_refusal_inside_a_try_ends_the_call_as_uncertain(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # The refusal has nothing beneath it to carry the key, so the create ends as what it is.
        self._making(gate)
        self._then(gate, (503, json.dumps({"error": "busy"})))
        gate.lose_answers = 1

        def raising(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            if isinstance(error, GateBusy):
                raise error

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=10, on_wait=raising
        )

        with pytest.raises(CreateUncertain) as raised:
            client.create_entry(title="an invented entry")

        assert isinstance(raised.value.__cause__, GateBusy)
        assert len(gate.requests) == 2

    def test_an_on_wait_raising_inside_a_try_before_anything_landed_is_raised_as_it_came(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float]
    ) -> None:
        # A `503` on the first try made nothing, so there is no create to carry.
        gate.handler = lambda path, body, client: (503, json.dumps({"error": "busy"}))
        stop = RuntimeError("a deadline of the program's")

        def stopping(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            raise stop

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=10, on_wait=stopping
        )

        with pytest.raises(RuntimeError) as raised:
            client.create_entry(title="an invented entry")

        assert raised.value is stop
        assert isinstance(stop.__context__, GateBusy)
        assert len(gate.requests) == 1

    @pytest.mark.parametrize("inside", [False, True], ids=["between tries", "inside a try"])
    def test_ctrl_c_in_on_wait_goes_through_as_it_is(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        inside: bool,
    ) -> None:
        self._making(gate)
        self._then(gate, (503, json.dumps({"error": "busy"})))
        gate.lose_answers = 1
        interrupt = KeyboardInterrupt()

        def interrupting(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            if isinstance(error, GateBusy) == inside:
                raise interrupt

        client = GateClient(
            stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=10, on_wait=interrupting
        )

        with pytest.raises(KeyboardInterrupt) as raised:
            client.create_entry(title="an invented entry")

        assert raised.value is interrupt
        assert len(gate.requests) == (2 if inside else 1)

    @pytest.mark.parametrize(
        ("ending", "outcome"),
        [
            pytest.param(ending, outcome, id=ending)
            for ending, outcome in [
                ("made after a wait", ("made", 1)),
                ("refused as it came", ("RouteRefused", 1)),
                ("uncertain", ("CreateUncertain", 1)),
                ("stopped inside a try", ("GaveUp", 1)),
                ("stopped between tries", ("GaveUp", 0)),
                ("handed back inside a try", ("CreateUncertain", 1)),
                ("handed back between tries", ("CreateUncertain", 0)),
            ]
        ],
    )
    def test_a_create_lets_go_of_its_refusals_and_its_client_however_the_call_ends(
        self, gate: FakeGate, stored: credentials_module.Credentials, waited: list[float],
        monkeypatch: pytest.MonkeyPatch, ending: str, outcome: tuple[str, int],
    ) -> None:
        # Each refusal and each failure a create meets carries a traceback leading back to the
        # frame that sends it again, so nothing that frame keeps across its tries may hold a
        # refusal or a failure in turn, and a refusal the callback hands back may not keep the
        # frames of the wait, which hold it: with the cyclic collector off, dropping what the call
        # raised is all it takes to free it, the gate's refusals, and the client with what the
        # entry was made with.
        self._making(gate)
        gate.lose_answers = 1
        if ending == "refused as it came":
            gate.lose_answers = 0
            gate.handler = lambda path, body, client: (500, json.dumps({"error": "not saved"}))
        elif ending == "uncertain":
            self._then(gate, (404, json.dumps({"error": "not found"})))
        elif ending.endswith("between tries"):
            gate.lose_answers = 100
        else:
            self._then(gate, (503, json.dumps({"error": "busy"})))

        refusals: list[weakref.ref[object]] = []
        refuse = client_module._refuse_create

        def recording(reply: transport.Response) -> None:
            try:
                refuse(reply)
            except GateError as refusal:
                refusals.append(weakref.ref(refusal))
                raise

        def stopping(error: GateUnavailable | CreateUncertain, delay: float) -> None:
            if ending.endswith("inside a try") and not isinstance(error, GateBusy):
                return

            if ending.startswith("stopped"):
                # Made here, since an exception the test held would hold its traceback in turn.
                raise GaveUp("a deadline of the program's")

            if ending.startswith("handed back"):
                raise error

        monkeypatch.setattr(client_module, "_refuse_create", recording)
        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=10 if ending.endswith("inside a try") else None,
            on_wait=stopping,
        )
        gc.collect()
        gc.disable()
        try:
            held: list[weakref.ref[object]] = [weakref.ref(client)]
            try:
                client.create_entry(title="an invented entry", password="an invented password")
            except (RouteRefused, CreateUncertain, GaveUp) as raised:
                ended = type(raised).__name__
                held.append(weakref.ref(raised))
            else:
                ended = "made"
            del client
            assert (ended, len(refusals)) == outcome
            held += refusals
            assert [each() for each in held] == [None] * len(held)
        finally:
            gc.enable()
