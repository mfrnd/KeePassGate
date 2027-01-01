"""Nothing this client prints of what it read carries a value it read.

A repr is what a log line, a traceback, a debugger and an agent's transcript carry, so every model
object, every response and every exception prints what it is and none of what it holds. Names are
printed, because they show what an object is; the values behind them are not, and neither are an
attachment's bytes or the body of an answer, which is where all of those arrive.
"""

from __future__ import annotations

import base64
import json
import traceback
from pathlib import Path
from typing import Any

import pytest

from pykeepassgate import credentials as credentials_module
from pykeepassgate import refs, transport
from pykeepassgate.client import GateClient, NewField
from pykeepassgate.errors import (
    AmbiguousName,
    GateError,
    GateUnavailable,
    ProtocolError,
    RouteRefused,
    TransportError,
    Unresolved,
    Withheld,
)
from pykeepassgate.model import Entry
from pykeepassgate.testing import Authority, FakeGate, Issued
from test_reference import BUILT_IN_ICON
from timeouts import PEER_TIMEOUT

#: A secret nobody would choose, put wherever a value can be and looked for in everything printed.
SENTINEL = "not-a-real-secret-sentinel"

UUID = "7b1c" * 8


@pytest.fixture
def paired(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> GateClient:
    """A client that has been through pairing with this gate."""
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    return GateClient(stored, connection_timeout=PEER_TIMEOUT)


def answering(gate: FakeGate, body: dict[str, Any] | str, status: int = 200) -> None:
    """Answer every request with this, whatever it asks for."""
    text = body if isinstance(body, str) else json.dumps(body)
    gate.handler = lambda path, sent, client: (status, text)


def refusal(call: Any) -> GateError:
    """The error a call raised, which is printed as everything else here is."""
    with pytest.raises(GateError) as raised:
        call()

    return raised.value


def test_no_object_this_client_reads_or_raises_prints_a_value(
    gate: FakeGate, paired: GateClient, authority: Authority, client_certificate: Issued
) -> None:
    printed: list[object] = []

    # A read entry holding the secret in every string it can, standard and custom, beside a value
    # that is withheld, and the parts of it a caller can ask for on their own.
    answering(
        gate,
        {
            "uuid": UUID,
            "group": UUID,
            "fields": {
                "Title": SENTINEL,
                "UserName": SENTINEL,
                "Password": SENTINEL,
                "URL": SENTINEL,
                "Notes": SENTINEL,
                "Invented": SENTINEL,
                "Deploy key": None,
            },
            "protected": ["Password", "Deploy key"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )
    entry = paired.entry(UUID)
    printed += [entry, entry.fields, entry.custom()]
    printed.append(refusal(lambda: entry.custom()["Deploy key"]))

    # A listed entry, whose title and URL are values as much as a read entry's are.
    answering(gate, {"entries": [{"uuid": UUID, "group": UUID, "title": SENTINEL, "url": None}]})
    listed = paired.entries()[0]
    printed += [listed, refusal(lambda: listed.url)]

    # A field read on its own route, and one withheld there.
    answering(gate, {"name": "Password", "protected": True, "value": SENTINEL})
    printed.append(paired.field(UUID, "Password"))
    answering(gate, {"name": "Password", "protected": True, "value": None})
    withheld = paired.field(UUID, "Password")
    printed += [withheld, refusal(lambda: withheld.value)]

    # An attachment, whose bytes are the secret, and a group, whose notes are.
    content = b"invented key material: " + SENTINEL.encode()
    answering(
        gate,
        {"name": "key.pem", "size": len(content), "content": base64.b64encode(content).decode()},
    )
    printed.append(paired.attachment(UUID, "key.pem"))
    answering(gate, {"uuid": UUID, "name": "Invented", "parent": None, "notes": SENTINEL})
    printed.append(paired.group(UUID))

    # Every answer arrives as a response first, over a real connection and parsed from bytes.
    answering(gate, {"value": SENTINEL})
    context = transport.paired_context(authority.pem, client_certificate.pem)
    with transport.connect(
        gate.port, context, "abc.def.kpg", connection_timeout=PEER_TIMEOUT
    ) as opened:
        printed.append(opened.send("GET", "/entries/x/fields/Password"))
    body = json.dumps({"value": SENTINEL}).encode()
    printed.append(
        transport._parse(b"HTTP/1.1 200 OK\r\nContent-Length: %d\r\n\r\n%s" % (len(body), body))
    )

    # Refusals whose answers carry the secret beside the word: a route refused, a `503` with a
    # word nobody knows, an answer that will not read, and one cut short of its own length.
    answering(gate, {"error": "conflict", "value": SENTINEL}, status=409)
    printed.append(refusal(lambda: paired.field(UUID, "Password")))
    answering(gate, {"error": "teapot", "value": SENTINEL}, status=503)
    printed.append(refusal(lambda: paired.field(UUID, "Password")))
    answering(
        gate,
        {
            "uuid": UUID,
            "group": UUID,
            "fields": {"Password": SENTINEL},
            "protected": [],
            "expires": SENTINEL,
            **BUILT_IN_ICON,
        },
    )
    printed.append(refusal(lambda: paired.entry(UUID)))
    printed.append(refusal(lambda: transport.Response(200, f"[{SENTINEL!r}]").json()))
    printed.append(
        refusal(lambda: transport._parse(b"HTTP/1.1 200 OK\r\nContent-Length: 99\r\n\r\n" + body))
    )

    # The resolver's refusals of a value holding the secret beside a reference it will not follow,
    # and beside a placeholder naming a field only in another case beyond ASCII.
    # cspell:ignore Übung übung
    searching = f"{SENTINEL}{{REF:P@T:{SENTINEL}}}"
    printed.append(refusal(lambda: refs.resolve(paired, entry, searching)))
    beyond = Entry.read(
        {
            "uuid": UUID,
            "group": UUID,
            "fields": {"Übung": SENTINEL},
            "protected": [],
            "expires": None,
            **BUILT_IN_ICON,
        }
    )
    printed.append(refusal(lambda: refs.resolve(paired, beyond, f"{SENTINEL}{{S:übung}}")))

    # A field a program is about to make with its entry, protected and not: what it holds is a
    # value as much as anything read is.
    printed += [NewField(SENTINEL, protected=True), NewField(SENTINEL)]

    kinds = {type(each) for each in printed}
    assert {
        Withheld,
        RouteRefused,
        GateUnavailable,
        ProtocolError,
        TransportError,
        Unresolved,
        AmbiguousName,
    } <= kinds
    assert transport.Response in kinds, "the responses themselves were printed"

    for each in printed:
        shown = [repr(each), str(each)]
        if isinstance(each, BaseException):
            # A traceback prints each exception's cause and context as well, and a `raise ... from`
            # over an error quoting what it could not read would carry it there.
            shown.append("".join(traceback.format_exception(each)))

        for text in shown:
            assert SENTINEL not in text, f"a {type(each).__name__} printed a value: {text}"


def test_a_resolved_string_prints_whether_it_is_protected_and_not_its_value() -> None:
    entry = Entry.read(
        {
            "uuid": UUID,
            "group": UUID,
            "fields": {"Password": SENTINEL, "URL": "https://u:{PASSWORD}@host.example"},
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
        }
    )

    class Nothing:
        """No entry is read, since the strings name none."""

        def entry(self, uuid: str, **limit: Any) -> Entry:
            raise AssertionError(uuid)

    resolved = refs.resolve_entry(Nothing(), entry)

    assert SENTINEL in resolved["URL"].value
    for printed in (repr(resolved), str(resolved["URL"]), f"{resolved['Password']}"):
        assert "protected=True" in printed
        assert SENTINEL not in printed
