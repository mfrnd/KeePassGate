"""Every route the client covers, against a gate that answers as the document describes.

The reference test holds the client to the routing table; this holds it to what the answers mean.
Two things are worth the trouble of asserting here rather than in the plugin: which path and method
each call sends, because that is the client's own decision, and what a listed entry does when
somebody asks it for a password it never fetched.
"""

from __future__ import annotations

import base64
import json
import re
from collections.abc import Callable
from datetime import UTC, datetime, timedelta, timezone
from pathlib import Path
from typing import Any, TypedDict
from urllib.parse import quote

import pytest

from pykeepassgate import __version__
from pykeepassgate import credentials as credentials_module
from pykeepassgate.client import ROOT, GateClient, NewField
from pykeepassgate.errors import ProtocolError, RouteRefused, Withheld
from pykeepassgate.model import Access, Attachment, Entry, Field, Fields, Group, Identity
from pykeepassgate.testing import FakeGate, identified
from test_reference import BUILT_IN_ICON, listing_of, operations, routing_table
from timeouts import PEER_TIMEOUT

UUID = "7b1c" * 8
OTHER = "9f86" * 8


@pytest.fixture
def paired(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> GateClient:
    """A client that has been through pairing with this gate."""
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    return GateClient(stored, connection_timeout=PEER_TIMEOUT)


def keyless(body: str) -> dict[str, Any]:
    """A request body as sent, less the create key a create carries, which is held to its shape.

    Every create of an entry carries a key, made fresh for it unless the caller gave a key, so a
    test of what else the body holds takes the key out first.
    """
    sent: dict[str, Any] = json.loads(body)
    if "createKey" in sent:
        key = sent.pop("createKey")
        assert re.fullmatch("[0-9a-f]{32}", key), "a key made fresh"

    return sent


def answering(gate: FakeGate, body: dict[str, Any], status: int = 200) -> None:
    """Answer every request with this, whatever it asks for."""
    gate.handler = lambda path, sent, client: (status, json.dumps(body))


#: The answer to `getIdentity`: every member the document requires and nothing else.
IDENTITY: dict[str, Any] = {
    "subject": "CN=agent-invented",
    "clientKey": "3a" * 32,
    "admissionKey": "5f" * 32,
    "expires": "2027-02-03T04:05:06Z",
    "profiles": ["reader"],
    "removedProfiles": ["retired"],
}


def test_identity_reads_every_member_the_gate_answers_to_whoami(
    gate: FakeGate, paired: GateClient, document: dict[str, Any]
) -> None:
    answering(gate, IDENTITY)

    found = paired.identity()

    assert gate.requests == [("GET", "/gate/whoami")]
    assert found == Identity(
        subject="CN=agent-invented",
        client_key="3a" * 32,
        admission_key="5f" * 32,
        expires=datetime(2027, 2, 3, 4, 5, 6, tzinfo=UTC),
        profiles=("reader",),
        removed_profiles=("retired",),
    )

    declared = document["components"]["schemas"]["Identity"]
    assert set(IDENTITY) == set(declared["required"]) == set(declared["properties"]), (
        "every member the gate answers is one this client reads"
    )


def test_the_stand_in_answers_who_this_client_is_as_the_plugin_does(
    gate: FakeGate, paired: GateClient
) -> None:
    gate.handler = lambda path, sent, client: identified(
        "CN=agent-invented",
        "5f" * 32,
        datetime(2027, 2, 3, 4, 5, 6, tzinfo=UTC),
        ["reader"],
        ["retired"],
        client_key="3a" * 32,
    )

    found = paired.identity()

    assert (found.profiles, found.removed_profiles) == (("reader",), ("retired",))
    assert found.client_key == "3a" * 32


@pytest.mark.parametrize(
    "call",
    [
        lambda c: c.entries(""),
        lambda c: c.subgroups(""),
        lambda c: c.entry(""),
        lambda c: c.field(UUID, ""),
        lambda c: c.field(UUID, "caf\udce9"),
        lambda c: c.attachment("\udcff", "key.pem"),
    ],
    ids=[
        "an empty group",
        "an empty group to walk",
        "an empty entry",
        "an empty field name",
        "a field name UTF-8 cannot encode",
        "an entry UTF-8 cannot encode",
    ],
)
def test_a_segment_that_names_nothing_is_refused_before_anything_is_dialed(
    gate: FakeGate, paired: GateClient, call: Callable[[GateClient], object]
) -> None:
    # An empty group asked for `/groups//entries`, and a lone surrogate left `quote` as
    # `UnicodeEncodeError`, a `ValueError` past `except GateError`.
    with pytest.raises(ProtocolError):
        call(paired)

    assert gate.names == [], "nothing was dialed"


def test_a_node_s_access_carries_a_mask_for_each_profile_and_its_seal(
    gate: FakeGate, paired: GateClient, document: dict[str, Any]
) -> None:
    # The example in `openapi.yaml` §511: one mask per profile, as the KPG tab shows a rule, at a
    # node whose own rules refuse every profile they do not name.
    answering(gate, {"grants": {"reader": ".R...L.P", "uploader": "C.....A."}, "sealed": True})

    found = paired.group_access()

    assert gate.requests == [("GET", f"/groups/{ROOT}/access")]
    assert dict(found.grants) == {"reader": ".R...L.P", "uploader": "C.....A."}
    assert found.sealed is True

    answering(gate, {"grants": {"reader": ".R...L.P"}, "sealed": False})
    assert paired.entry_access(UUID).sealed is False
    assert gate.requests[-1] == ("GET", f"/entries/{UUID}/access")

    declared = document["components"]["schemas"]["Access"]
    assert set(declared["required"]) == set(declared["properties"]) == {"grants", "sealed"}
    assert declared["properties"]["sealed"]["type"] == "boolean"


@pytest.mark.parametrize(
    ("grants", "letters", "allowed"),
    [
        ({"reader": ".R...L.P"}, "RP", True),
        ({"reader": ".R......", "lister": ".....L.P"}, "RP", False),
        ({"reader": ".R......", "lister": ".....L.P"}, "PL", True),
        ({"uploader": "C.....A."}, "CA", True),
        ({"uploader": "C.....A."}, "C", True),
        ({"reader": ".R...L.P"}, "C", False),
        ({"nobody": "........"}, "R", False),
        ({}, "L", False),
        ({"cleaner": "...S...."}, "SA", True),
        ({"cleaner": "....D..."}, "DP", True),
        ({"reader": ".R....A."}, "SA", False),
        ({"reader": ".R.S...."}, "RSP", False),
    ],
    ids=[
        "one mask holds both",
        "two masks hold one each",
        "in any order",
        "an attachment added",
        "a verb alone",
        "a verb no mask holds",
        "a profile granted nothing",
        "no profile at all",
        "a switch beside a strip",
        "a switch beside a delete",
        "a switch another verb carries",
        "a switch beside a removal and a verb it qualifies",
    ],
)
def test_a_question_about_a_verb_and_a_switch_is_asked_of_one_mask_at_a_time(
    grants: dict[str, str], letters: str, allowed: bool
) -> None:
    # One profile's `R` and another's `P` are not `R` with `P`, which is why the gate
    # answers a mask per profile rather than one made of all of them. Read as an answer is, so a
    # mask in the table that the gate would never write fails here rather than answering no.
    assert Access.of({"grants": grants, "sealed": False}).allows(letters) is allowed


@pytest.mark.parametrize("letters", ["", "P", "AP", "X", "rp", "R P"])
def test_a_question_naming_no_verb_or_a_letter_no_mask_has_is_refused(letters: str) -> None:
    # A switch on its own grants nothing, so a question about one alone is answered by nothing the
    # gate does; and a letter the notation does not have is a mistake in the calling program.
    with pytest.raises(ValueError, match=repr(letters)):
        Access.of({"grants": {"reader": "CRUSDLAP"}, "sealed": False}).allows(letters)


def test_an_access_prints_and_compares_by_its_masks_and_its_seal() -> None:
    found = Access(grants={"reader": ".R...L.P"}, sealed=True)

    assert repr(found) == "Access(grants={'reader': '.R...L.P'}, sealed=True)"
    assert hash(found) == hash(Access(grants={"reader": ".R...L.P"}, sealed=True))
    assert found != Access(grants={"reader": ".R...L.P"}, sealed=False), "the seal is part of it"


def test_an_access_made_by_hand_is_not_sealed_unless_told() -> None:
    # The side a program checking for the seal is safe on: an answer it built itself, as a test
    # of its own might, does not pass for a node that refuses what it does not name.
    assert Access(grants={"reader": ".R......"}).sealed is False


def test_groups_are_listed_read_and_walked(gate: FakeGate, paired: GateClient) -> None:
    answering(gate, listing_of("groups", {"uuid": UUID, "name": "Fictitious", "parent": None}))

    listed = paired.groups()

    assert [group.uuid for group in listed] == [UUID]
    assert listed[0].is_root, "the root is the one group with nothing above it"
    assert gate.requests == [("GET", "/groups")]

    paired.subgroups(UUID)
    assert gate.requests[-1] == ("GET", f"/groups/{UUID}/groups")

    answering(gate, {"uuid": UUID, "name": "Fictitious", "parent": None, "notes": "invented"})
    read = paired.group(UUID)
    assert read.notes == "invented"
    assert read.is_read


def test_a_listed_group_has_no_notes_rather_than_empty_ones(
    gate: FakeGate, paired: GateClient
) -> None:
    # A listing is what `list` gives, and the notes need `read`: absent, so that no caller
    # takes a group it only listed for one whose notes are blank.
    answering(gate, listing_of("groups", {"uuid": UUID, "name": "Fictitious", "parent": None}))

    listed = paired.groups()[0]

    assert not listed.is_read
    with pytest.raises(AttributeError, match="listed rather than read"):
        _ = listed.notes


def test_a_group_defaults_to_the_root_by_name(gate: FakeGate, paired: GateClient) -> None:
    # The default is what lets a client granted only `create` put something somewhere.
    answering(gate, {"uuid": UUID, "name": "Invented", "parent": None, "notes": ""})

    paired.group()

    assert gate.requests == [("GET", f"/groups/{ROOT}")]


def test_a_group_is_made_changed_and_removed(gate: FakeGate, paired: GateClient) -> None:
    answering(gate, {"uuid": OTHER})

    assert paired.create_group("Invented") == OTHER
    assert gate.requests[-1] == ("POST", f"/groups/{ROOT}/groups")

    answering(gate, {"ok": True})

    paired.update_group(OTHER, name="Renamed")
    assert gate.requests[-1] == ("PUT", f"/groups/{OTHER}")

    paired.delete_group(OTHER)
    assert gate.requests[-1] == ("DELETE", f"/groups/{OTHER}")


def test_entries_are_swept_or_asked_of_one_group(gate: FakeGate, paired: GateClient) -> None:
    answering(gate, listing_of("entries"))

    paired.entries()
    assert gate.requests[-1] == ("GET", "/entries")

    paired.entries(group=UUID)
    assert gate.requests[-1] == ("GET", f"/groups/{UUID}/entries")


def test_a_listed_entry_has_no_password_because_it_was_never_asked_for(
    gate: FakeGate, paired: GateClient
) -> None:
    # Absent rather than empty, which is the rule the read model was given before any of this was
    # built. A client that read a blank string here would report a database of blank passwords.
    answering(
        gate,
        listing_of(
            "entries",
            {"uuid": UUID, "group": OTHER, "title": "an invented service", "url": "https://invented"},
        ),
    )

    listed = paired.entries()[0]

    assert listed.title == "an invented service"
    assert not listed.is_read

    with pytest.raises(AttributeError, match="listed rather than read"):
        _ = listed.password


def test_a_read_entry_carries_its_fields_and_names_the_protected_fields(
    gate: FakeGate, paired: GateClient
) -> None:
    answering(
        gate,
        {
            "uuid": UUID,
            "group": OTHER,
            "created": "2026-03-04T05:06:07Z",
            "modified": "2026-03-04T05:06:07Z",
            "fields": {
                "Title": "an invented service",
                "UserName": "agent-fictitious",
                "Password": "not-a-real-password",
                "Notes": "invented notes",
                "Invented": "a custom one",
            },
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    entry = paired.entry(UUID)

    assert entry.is_read
    assert entry.username == "agent-fictitious"
    assert entry.password == "not-a-real-password"
    assert entry.notes == "invented notes"
    assert entry.withheld == ()
    assert entry.custom() == {"Invented": "a custom one"}
    assert entry.protected == ("Password",)
    assert entry.created is not None and entry.created.year == 2026


def test_a_withheld_protected_value_stays_withheld(
    gate: FakeGate, paired: GateClient
) -> None:
    """A `null` is not the word "None", and asking for one is not answered with a stand-in."""
    answering(
        gate,
        {
            "uuid": UUID,
            "group": OTHER,
            "fields": {
                "Title": "an invented service",
                "UserName": "agent-fictitious",
                "Password": None,
            },
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    entry = paired.entry(UUID)

    assert entry.username == "agent-fictitious"
    assert entry.withheld == ("Password",)

    # The message names the field and what would open it: the operator adding `P` to the rule that
    # already lets this client read the entry, rather than a new pairing.
    with pytest.raises(Withheld, match=r"'Password' is withheld.*rule that lets this client read"):
        _ = entry.password


#: A read answer holding a withheld value among each kind of string: a standard one, a custom
#: one, and readable ones of both kinds beside them.
WITHHOLDING = {
    "uuid": UUID,
    "group": OTHER,
    "fields": {
        "Title": "an invented service",
        "UserName": "agent-fictitious",
        "Password": None,
        "Invented": "a custom one",
        "Deploy key": None,
    },
    "protected": ["Password", "Deploy key"],
    "expires": None,
    **BUILT_IN_ICON,
}

#: Every path a caller has to a withheld value, each of which has to raise rather than hand back
#: anything at all. `getattr` with a default and `hasattr` are here because they swallow an
#: `AttributeError`, which is why `Withheld` is not one.
WITHHELD_PATHS: list[tuple[str, Callable[[Entry], object]]] = [
    ("the attribute", lambda entry: entry.password),
    ("getattr with a default", lambda entry: getattr(entry, "password", "")),
    ("hasattr", lambda entry: hasattr(entry, "password")),
    ("by name", lambda entry: entry.fields["Password"] if entry.fields is not None else None),
    ("get", lambda entry: entry.fields.get("Password") if entry.fields is not None else None),
    (
        "get with a default",
        lambda entry: entry.fields.get("Password", "") if entry.fields is not None else None,
    ),
    ("values", lambda entry: list(entry.fields.values()) if entry.fields is not None else None),
    ("items", lambda entry: list(entry.fields.items()) if entry.fields is not None else None),
    ("dict", lambda entry: dict(entry.fields) if entry.fields is not None else None),
    ("a custom one by name", lambda entry: entry.custom()["Deploy key"]),
    ("a custom one by get", lambda entry: entry.custom().get("Deploy key", "")),
    ("the custom values", lambda entry: list(entry.custom().values())),
]


class TestAWithheldValueIsNeverAValue:
    """`Withheld` from every way of reading one, and the names still told truthfully."""

    @pytest.fixture
    def entry(self, gate: FakeGate, paired: GateClient) -> Entry:
        answering(gate, WITHHOLDING)
        return paired.entry(UUID)

    @pytest.mark.parametrize(
        "read", [case[1] for case in WITHHELD_PATHS], ids=[case[0] for case in WITHHELD_PATHS]
    )
    def test_every_way_of_reading_one_raises(
        self, entry: Entry, read: Callable[[Entry], object]
    ) -> None:
        with pytest.raises(Withheld):
            read(entry)

    def test_the_names_of_an_entry_s_fields_include_the_withheld_fields(self, entry: Entry) -> None:
        assert entry.fields is not None
        assert list(entry.fields) == ["Title", "UserName", "Password", "Invented", "Deploy key"]
        assert len(entry.fields) == 5
        assert "Password" in entry.fields
        assert "Absent" not in entry.fields
        assert entry.fields.withheld == ("Password", "Deploy key")
        assert entry.withheld == ("Password", "Deploy key")
        assert list(entry.custom()) == ["Invented", "Deploy key"]
        assert entry.custom().withheld == ("Deploy key",)

    def test_every_value_this_client_may_read_is_read_by_asking_first(self, entry: Entry) -> None:
        # As the documentation shows it: ask rather than catch, and nothing withheld is touched.
        assert entry.fields is not None
        readable = {name: entry.fields[name] for name in entry.fields if name not in entry.withheld}

        assert readable == {
            "Title": "an invented service",
            "UserName": "agent-fictitious",
            "Invented": "a custom one",
        }

    def test_a_name_the_entry_does_not_hold_is_a_key_error_as_in_any_mapping(
        self, entry: Entry
    ) -> None:
        assert entry.fields is not None
        assert entry.fields.get("Absent") is None
        assert entry.fields.get("Absent", "fallback") == "fallback"

        with pytest.raises(KeyError):
            _ = entry.fields["Absent"]

    def test_entries_holding_a_withheld_value_compare_and_hash_without_reading_it(
        self, entry: Entry
    ) -> None:
        # A mapping compares by reading its items, which here would raise out of `==`.
        again = Entry.read(WITHHOLDING)

        assert entry == again
        assert hash(entry.fields) == hash(again.fields)
        assert entry.fields != {"Title": "an invented service"}, "a dict holds no withheld value"

    def test_with_nothing_withheld_the_strings_compare_to_a_plain_mapping(self) -> None:
        assert Fields({"Title": "x", "URL": ""}) == {"URL": "", "Title": "x"}
        assert Fields({"Title": "x"}) != {"Title": "y"}
        assert Fields({"Title": "x"}) != "x", "and to nothing that is not a mapping"

    def test_strings_that_differ_in_a_value_or_in_a_withheld_name_are_not_equal(self) -> None:
        assert Fields({"Title": "x"}) != Fields({"Title": "y"})
        assert Fields({"Title": "x", "Password": None}) != Fields({"Title": "x", "Token": None})
        assert Fields({"Title": "x", "Password": None}) != Fields({"Title": "x"})

    def test_the_strings_print_their_names_and_no_value(self, entry: Entry) -> None:
        # A repr is what a log line or a traceback carries, so it names what is there and which
        # of it is withheld, and shows none of what is readable either.
        printed = repr(entry.fields)

        assert "'Password'" in printed and "'Invented'" in printed
        assert "a custom one" not in printed
        assert "agent-fictitious" not in printed

    def test_a_withheld_value_is_withheld_on_its_own_route_too(
        self, gate: FakeGate, paired: GateClient
    ) -> None:
        answering(gate, {"name": "Password", "protected": True, "value": None})

        read = paired.field(UUID, "Password")

        assert read.withheld
        assert read.is_read, "it was read, and refused"
        with pytest.raises(Withheld, match="'Password' is withheld") as refused:
            _ = read.value
        assert refused.value.name == "Password"

    def test_a_listed_field_has_no_value_rather_than_a_withheld_one(
        self, gate: FakeGate, paired: GateClient
    ) -> None:
        # Never asked for, which is absence, `AttributeError`, as for a listed entry's password.
        answering(gate, {"fields": [{"name": "Password", "protected": True}]})

        listed = paired.fields(UUID)[0]

        assert not listed.withheld
        assert not listed.is_read
        with pytest.raises(AttributeError, match="listed rather than read"):
            _ = listed.value


def test_an_entry_is_made_changed_and_removed(gate: FakeGate, paired: GateClient) -> None:
    sent: list[dict[str, Any]] = []
    # A create answers `201` and everything after it `200`, which is what the document declares.
    # Answering `200` throughout is what let the client accept only that and nobody notice.
    answers = [201]

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if body:
            sent.append(keyless(body))
        return answers[0], json.dumps({"uuid": UUID})

    gate.handler = answer

    assert paired.create_entry(title="an invented service", password="not-a-real-password") == UUID
    answers[0] = 200
    assert gate.requests[-1] == ("POST", f"/groups/{ROOT}/entries")
    assert sent[-1] == {"Title": "an invented service", "Password": "not-a-real-password"}

    paired.update_entry(UUID, username="agent-fictitious")
    assert gate.requests[-1] == ("PUT", f"/entries/{UUID}")
    assert sent[-1] == {"UserName": "agent-fictitious"}, "only what was named is written"

    paired.delete_entry(UUID)
    assert gate.requests[-1] == ("DELETE", f"/entries/{UUID}")


def test_an_entry_and_its_custom_fields_are_one_request(
    gate: FakeGate, paired: GateClient
) -> None:
    """The fields go with the entry, so nothing is left to send once the entry is made.

    A field left unmarked sends no marker, as `create_field` sends none, and an empty mapping
    sends no `fields` at all.
    """
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(keyless(body))
        return 201, json.dumps({"uuid": UUID})

    gate.handler = answer

    assert paired.create_entry(title="an invented service", fields=FIELDS) == UUID
    assert gate.requests == [("POST", f"/groups/{ROOT}/entries")]
    assert sent == [{"Title": "an invented service", "fields": FIELDS_SENT}]

    paired.create_entry(title="an invented service", fields={})
    assert sent[-1] == {"Title": "an invented service"}

    paired.create_entry(fields={"left open": NewField("", protected=False)})
    assert sent[-1] == {"fields": {"left open": {"value": ""}}}


def test_every_create_carries_a_create_key_and_a_key_given_is_sent_as_given(
    gate: FakeGate, paired: GateClient
) -> None:
    """`createKey` goes with every create: the caller's when given, and a fresh key otherwise.

    A fresh key is a different key on every call, so two creates of the same values are two
    creates rather than two tries of a single create.
    """
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 201, json.dumps({"uuid": UUID})

    gate.handler = answer

    assert paired.create_entry(title="an invented service", create_key="0f1e2d3c") == UUID
    assert sent[-1] == {"Title": "an invented service", "createKey": "0f1e2d3c"}

    paired.create_entry(title="an invented service")
    paired.create_entry(title="an invented service")
    made = [body.pop("createKey") for body in sent[-2:]]

    assert all(re.fullmatch("[0-9a-f]{32}", key) for key in made)
    assert made[0] != made[1], "a key made fresh for each create"
    assert sent[-2:] == [{"Title": "an invented service"}] * 2


def test_every_create_takes_the_201_the_document_declares(
    gate: FakeGate, paired: GateClient
) -> None:
    """`createGroup`, `createEntry`, `createField` and `createAttachment` all answer `201`."""
    gate.handler = lambda path, body, client: (201, json.dumps({"uuid": UUID}))

    assert paired.create_entry(title="an invented service") == UUID
    assert paired.create_group("an invented group") == UUID

    # These two answer nothing a caller keeps, so the assertion is that they do not raise.
    paired.create_field(UUID, "Invented", "a value")
    paired.create_attachment(UUID, "invented.txt", b"nothing real")


@pytest.mark.parametrize(
    ("status", "word"),
    [(400, "malformed"), (404, "no such route")],
    ids=["a name of the store", "a node out of reach"],
)
def test_a_name_of_the_store_is_one_refusal_from_both_creates(
    gate: FakeGate, paired: GateClient, status: int, word: str
) -> None:
    """Both creates raise one class, status and word for an answer the gate gives both alike.

    The gate answers a name beginning `KPG.` `400 malformed` on both routes, and a node this client
    may not reach `404 no such route` on both, so a program catching either catches it from both.
    """
    answering(gate, {"error": word}, status=status)

    with pytest.raises(RouteRefused) as field:
        paired.create_field(UUID, "KPG.invented", "a value")
    with pytest.raises(RouteRefused) as entry:
        paired.create_entry(fields={"KPG.invented": NewField("a value")})

    assert type(field.value) is RouteRefused
    assert type(entry.value) is RouteRefused
    assert (entry.value.status, entry.value.error) == (field.value.status, field.value.error)
    assert (field.value.status, field.value.error) == (status, word)
    assert gate.requests == [
        ("POST", f"/entries/{UUID}/fields"),
        ("POST", f"/groups/{ROOT}/entries"),
    ]


def test_a_title_a_listing_withholds_raises_rather_than_reading_as_none(
    gate: FakeGate, paired: GateClient
) -> None:
    """A listing withholds a protected title, and reading it raises rather than answering `None`."""
    # The message names the rule that let this client list the entry, which is the one a
    # listing answers to.
    answering(
        gate,
        listing_of(
            "entries",
            {
                "uuid": UUID,
                "group": OTHER,
                "title": None,
                "url": None,
                "created": "2026-03-04T05:06:07Z",
                "modified": "2026-03-04T05:06:07Z",
            },
        ),
    )

    listed = paired.entries()[0]

    assert listed.withheld == ("Title", "URL")
    with pytest.raises(Withheld, match="rule that lets this client list the entry"):
        _ = listed.title
    with pytest.raises(Withheld, match="'URL' is withheld"):
        _ = listed.url


@pytest.mark.parametrize("member", ["title", "url"])
def test_a_listed_entry_without_its_title_or_its_url_is_a_protocol_error(
    gate: FakeGate, paired: GateClient, member: str
) -> None:
    # The document requires both on every listed entry, `null` when withheld. One that is missing
    # is not withheld and not empty either: it is an answer this client cannot read.
    summary = {"uuid": UUID, "group": OTHER, "title": "x", "url": ""}
    del summary[member]
    answering(gate, {"entries": [summary], "count": 1})

    with pytest.raises(ProtocolError, match=member):
        paired.entries()


def test_a_withheld_field_value_is_withheld_rather_than_none(
    gate: FakeGate, paired: GateClient
) -> None:
    """Reading one protected field without the switch answers `null`, not the word "None"."""
    answering(gate, {"name": "Password", "protected": True, "value": None})

    read = paired.field(UUID, "Password")

    assert read.withheld
    with pytest.raises(Withheld):
        _ = read.value


def test_fields_are_listed_read_added_changed_and_removed(
    gate: FakeGate, paired: GateClient
) -> None:
    answering(gate, {"fields": [{"name": "Password", "protected": True}]})

    listed = paired.fields(UUID)

    assert (listed[0].name, listed[0].protected, listed[0].is_read) == ("Password", True, False)
    assert gate.requests[-1] == ("GET", f"/entries/{UUID}/fields")

    answering(gate, {"name": "Invented", "value": "a value", "protected": False})

    read = paired.field(UUID, "Invented")
    assert (read.value, read.is_read) == ("a value", True)
    assert gate.requests[-1] == ("GET", f"/entries/{UUID}/fields/Invented")

    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 200, json.dumps({"uuid": "Invented"})

    gate.handler = answer

    # The marker is the whole of what makes a custom name protected. Without it the gate stores
    # the value under whatever the database protects by that name, which for this one is nothing,
    # and answers 201: a secret in clear, and nothing on this side would notice.
    paired.create_field(UUID, "Invented", "a value", protected=True)
    assert gate.requests[-1] == ("POST", f"/entries/{UUID}/fields")
    assert sent[-1] == {"name": "Invented", "value": "a value", "protected": "true"}

    paired.create_field(UUID, "Invented", "a value")
    assert sent[-1] == {"name": "Invented", "value": "a value"}, "the database decides, not false"

    answering(gate, {"ok": True})
    paired.update_field(UUID, "Invented", "another")
    assert gate.requests[-1] == ("PUT", f"/entries/{UUID}/fields/Invented")

    paired.strip_field(UUID, "Invented")
    assert gate.requests[-1] == ("DELETE", f"/entries/{UUID}/fields/Invented")


def test_a_field_name_that_needs_escaping_gets_it(gate: FakeGate, paired: GateClient) -> None:
    answering(gate, {"name": "a/b", "value": "x", "protected": False})

    paired.field(UUID, "a/b")

    assert gate.requests[-1] == ("GET", f"/entries/{UUID}/fields/a%2Fb"), (
        "the separator is escaped, which is why the gate splits a path before decoding it"
    )


#: The route that lists the names of the invented entry's strings.
LISTING = f"/entries/{UUID}/fields"


def named(*names: str) -> list[dict[str, Any]]:
    """Fields as a listing names them, none of them protected."""
    return [{"name": name, "protected": False} for name in names]


def test_a_field_listing_is_a_single_request_answered_with_every_name_in_order(
    gate: FakeGate, paired: GateClient
) -> None:
    answering(gate, {"fields": named("Title", "Account", "Environment", "Region", "Tier")})

    listed = paired.fields(UUID)

    assert [field.name for field in listed] == ["Title", "Account", "Environment", "Region", "Tier"]
    assert gate.requests == [("GET", LISTING)], "asked for once, with no query"
    assert gate.failures == []


def test_a_field_listing_of_two_thousand_names_is_returned_whole(
    gate: FakeGate, paired: GateClient
) -> None:
    # Far more than a chunk holds, so the stand-in writes the answer in several chunks, as the
    # plugin writes a listing of that length, and the client reads them as a single answer.
    names = [f"An invented field, number {number:04}" for number in range(2000)]
    answering(gate, {"fields": named(*names)})

    listed = paired.fields(UUID)

    assert [field.name for field in listed] == names
    assert gate.requests == [("GET", LISTING)]


def test_attachments_are_listed_read_added_changed_and_removed(
    gate: FakeGate, paired: GateClient
) -> None:
    content = b"an invented attachment"
    encoded = base64.b64encode(content).decode("ascii")

    answering(gate, {"attachments": [{"name": "notes.txt", "size": len(content)}]})

    listed = paired.attachments(UUID)

    assert (listed[0].name, listed[0].size, listed[0].is_read) == ("notes.txt", len(content), False)

    answering(gate, {"name": "notes.txt", "size": len(content), "content": encoded})

    read = paired.attachment(UUID, "notes.txt")
    assert read.content == content
    assert read.is_read

    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if body:
            sent.append(json.loads(body))
        return 200, json.dumps({"uuid": "notes.txt"})

    gate.handler = answer

    paired.create_attachment(UUID, "notes.txt", content)
    assert sent[-1] == {"name": "notes.txt", "content": encoded}

    paired.update_attachment(UUID, "notes.txt", b"replaced")
    assert gate.requests[-1] == ("PUT", f"/entries/{UUID}/attachments/notes.txt")

    paired.strip_attachment(UUID, "notes.txt")
    assert gate.requests[-1] == ("DELETE", f"/entries/{UUID}/attachments/notes.txt")


def attached(gate: FakeGate, name: str, content: bytes) -> None:
    """Answer every request with an attachment of this name holding these bytes."""
    encoded = base64.b64encode(content).decode("ascii")
    answering(gate, {"name": name, "size": len(content), "content": encoded})


def test_an_attachment_larger_than_a_write_takes_is_read_whole(
    gate: FakeGate, paired: GateClient
) -> None:
    # The gate hands out an attachment at any size, written in chunks as it is sent, where a
    # write takes at most 512 KiB: 2 MiB here, as a file attached in KeePass can be. Base64 makes
    # the answer four thirds of that, which is under the 4096 kilobytes a read takes unless told
    # otherwise, so nothing has to be raised.
    content = bytes(range(256)) * 8192
    attached(gate, "disk.img", content)

    read = paired.attachment(UUID, "disk.img")

    assert len(content) == 2 * 1024 * 1024
    assert (read.name, read.size) == ("disk.img", len(content))
    assert read.content == content
    assert gate.requests == [("GET", f"/entries/{UUID}/attachments/disk.img")]


def test_an_attachment_whose_answer_is_over_the_limit_fails_whole_and_names_the_setting(
    gate: FakeGate, paired: GateClient
) -> None:
    # 3 MiB is 4 MiB as base64, so its answer is past the 4096 kilobytes a read takes unless
    # told otherwise. The gate refuses no read for its size, so the limit is what a caller meets,
    # and the message names what raises it: no bytes of half an attachment are handed over.
    content = bytes(range(256)) * 12288
    attached(gate, "disk.img", content)

    with pytest.raises(ProtocolError, match=r"over 4096 kilobytes.*max_response_kilobytes"):
        paired.attachment(UUID, "disk.img")


def test_a_limit_raised_for_the_read_of_an_attachment_reads_it_whole(
    gate: FakeGate, paired: GateClient
) -> None:
    # Raised for the read that needs it, on a client left at its default for every other read.
    content = bytes(range(256)) * 12288
    attached(gate, "disk.img", content)

    read = paired.attachment(UUID, "disk.img", max_response_kilobytes=8192)

    assert len(content) == 3 * 1024 * 1024
    assert read.content == content
    with pytest.raises(ProtocolError, match="over 4096 kilobytes"):
        paired.attachment(UUID, "disk.img")


def test_a_limit_raised_on_the_client_reads_an_attachment_whole(
    gate: FakeGate, paired: GateClient
) -> None:
    content = bytes(range(256)) * 12288
    attached(gate, "disk.img", content)
    raised = GateClient(
        paired.credentials, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=8192
    )

    assert raised.attachment(UUID, "disk.img").content == content


@pytest.mark.parametrize(
    "created",
    [
        "not a time",
        # A time the gate did not write is `None`, as one it wrote wrongly already was. A number
        # used to reach `strptime` and leave as a `TypeError`.
        20260304,
    ],
    ids=[
        "a moment the gate did not write is absent rather than wrong",
        "a moment that is not text is absent rather than a crash",
    ],
)
def test_a_moment_that_will_not_read_is_absent(
    gate: FakeGate, paired: GateClient, created: object
) -> None:
    answering(
        gate,
        {
            "uuid": UUID,
            "group": OTHER,
            "fields": {},
            "protected": [],
            "created": created,
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    entry = paired.entry(UUID)

    assert entry.created is None


#: A value no path can carry as it stands: the transport refuses the space before anything is
#: sent, and an unescaped slash routes somewhere else. One for what addresses a node and one for
#: a name inside it, so that each is seen to be escaped on its own.
AWKWARD = "an invented/node"
AWKWARD_NAME = "an invented/name"


class _Standard(TypedDict):
    """The five standard strings as keyword arguments, typed so that nothing else is passed."""

    title: str
    username: str
    password: str
    url: str
    notes: str


#: The five standard strings, every one given, so the body shows every key the client can write.
STANDARD: _Standard = {
    "title": "an invented service",
    "username": "agent-fictitious",
    "password": "not-a-real-password",
    "url": "https://invented.example",
    "notes": "invented notes",
}
STANDARD_SENT = {
    "Title": "an invented service",
    "UserName": "agent-fictitious",
    "Password": "not-a-real-password",
    "URL": "https://invented.example",
    "Notes": "invented notes",
}

#: Custom fields an entry is made with, the first protected, and what goes on the wire for them.
FIELDS = {
    "api key": NewField("not-a-real-key", protected=True),
    "region": NewField("invented-region"),
}
FIELDS_SENT = {
    "api key": {"value": "not-a-real-key", "protected": "true"},
    "region": {"value": "invented-region"},
}

ATTACHED = base64.b64encode(b"an invented attachment").decode("ascii")
REPLACED = base64.b64encode(b"replaced").decode("ascii")

#: A picture as the client sees one, which is bytes: whether they are a PNG is the gate's to judge.
PICTURE = b"\x89PNG\r\n\x1a\n and nothing a decoder would take"
PICTURE_SENT = base64.b64encode(PICTURE).decode("ascii")

#: The identifier of a custom icon.
CUSTOM = "a9c6" * 8

#: A moment with nothing below the second, which is all a `.kdbx` keeps of one.
MOMENT = datetime(2031, 2, 3, 4, 5, 6, tzinfo=UTC)

#: Every call that puts a caller's value into a path or a body: the operation it is meant to be,
#: the call, what fills the path's parameters, and the body it has to send, or None for none.
#: Every optional argument is given, so a body missing a member the client can write is wrong, but
#: for `icon`, which no body holds beside the other two members about an icon.
WIRE: list[tuple[str, Callable[[GateClient], object], dict[str, str], dict[str, Any] | None]] = [
    ("readGroup", lambda c: c.group(AWKWARD), {"uuid": AWKWARD}, None),
    ("listSubgroups", lambda c: c.subgroups(AWKWARD), {"uuid": AWKWARD}, None),
    (
        "createGroup",
        lambda c: c.create_group("Invented", parent=AWKWARD, notes="invented notes"),
        {"uuid": AWKWARD},
        {"Name": "Invented", "Notes": "invented notes"},
    ),
    (
        "updateGroup",
        lambda c: c.update_group(AWKWARD, name="Renamed", notes="invented notes"),
        {"uuid": AWKWARD},
        {"Name": "Renamed", "Notes": "invented notes"},
    ),
    ("deleteGroup", lambda c: c.delete_group(AWKWARD), {"uuid": AWKWARD}, None),
    ("getGroupAccess", lambda c: c.group_access(AWKWARD), {"uuid": AWKWARD}, None),
    ("listGroupEntries", lambda c: c.entries(group=AWKWARD), {"uuid": AWKWARD}, None),
    ("readEntry", lambda c: c.entry(AWKWARD), {"uuid": AWKWARD}, None),
    (
        "createEntry",
        lambda c: c.create_entry(
            AWKWARD,
            **STANDARD,
            expires="auto",
            fields=FIELDS,
            create_key="0f1e2d3c" * 4,
            icon_name="invented icon",
            icon_picture=PICTURE,
        ),
        {"uuid": AWKWARD},
        {
            **STANDARD_SENT,
            "expires": "auto",
            "fields": FIELDS_SENT,
            "createKey": "0f1e2d3c" * 4,
            "iconName": "invented icon",
            "iconPicture": PICTURE_SENT,
        },
    ),
    (
        "updateEntry",
        lambda c: c.update_entry(
            AWKWARD,
            **STANDARD,
            expires=MOMENT,
            icon_name="invented icon",
            icon_picture=PICTURE,
        ),
        {"uuid": AWKWARD},
        {
            **STANDARD_SENT,
            "expires": "2031-02-03T04:05:06Z",
            "iconName": "invented icon",
            "iconPicture": PICTURE_SENT,
        },
    ),
    ("deleteEntry", lambda c: c.delete_entry(AWKWARD), {"uuid": AWKWARD}, None),
    ("getEntryAccess", lambda c: c.entry_access(AWKWARD), {"uuid": AWKWARD}, None),
    ("listFields", lambda c: c.fields(AWKWARD), {"uuid": AWKWARD}, None),
    (
        "readField",
        lambda c: c.field(AWKWARD, AWKWARD_NAME),
        {"uuid": AWKWARD, "name": AWKWARD_NAME},
        None,
    ),
    (
        "createField",
        lambda c: c.create_field(AWKWARD, AWKWARD_NAME, "a value", protected=True),
        {"uuid": AWKWARD},
        {"name": AWKWARD_NAME, "value": "a value", "protected": "true"},
    ),
    (
        "updateField",
        lambda c: c.update_field(AWKWARD, AWKWARD_NAME, "another"),
        {"uuid": AWKWARD, "name": AWKWARD_NAME},
        {"value": "another"},
    ),
    (
        "stripField",
        lambda c: c.strip_field(AWKWARD, AWKWARD_NAME),
        {"uuid": AWKWARD, "name": AWKWARD_NAME},
        None,
    ),
    ("listAttachments", lambda c: c.attachments(AWKWARD), {"uuid": AWKWARD}, None),
    (
        "readAttachment",
        lambda c: c.attachment(AWKWARD, AWKWARD_NAME),
        {"uuid": AWKWARD, "name": AWKWARD_NAME},
        None,
    ),
    (
        "createAttachment",
        lambda c: c.create_attachment(AWKWARD, AWKWARD_NAME, b"an invented attachment"),
        {"uuid": AWKWARD},
        {"name": AWKWARD_NAME, "content": ATTACHED},
    ),
    (
        "updateAttachment",
        lambda c: c.update_attachment(AWKWARD, AWKWARD_NAME, b"replaced"),
        {"uuid": AWKWARD, "name": AWKWARD_NAME},
        {"content": REPLACED},
    ),
    (
        "stripAttachment",
        lambda c: c.strip_attachment(AWKWARD, AWKWARD_NAME),
        {"uuid": AWKWARD, "name": AWKWARD_NAME},
        None,
    ),
]

#: The two reads whose answer shares a member's name with another's and not its type: a field
#: listing's `fields` is a list where an entry's is an object, and a field's `protected` is a flag
#: where an entry's is a list of names. Each is answered as the gate answers it.
OWN_ANSWER: dict[str, dict[str, Any]] = {
    "listFields": {"fields": []},
    "readField": {"name": "an invented name", "value": "x", "protected": False},
}

#: One answer every other reader above can take, since what is asserted here is the question.
ANY_ANSWER: dict[str, Any] = {
    "uuid": UUID,
    "name": "an invented name",
    "parent": None,
    "notes": "",
    "expires": None,
    **BUILT_IN_ICON,
    "iconNameStored": True,
    "group": OTHER,
    "fields": {},
    "protected": [],
    "value": "x",
    "content": "",
    "size": 0,
    "groups": [],
    "entries": [],
    "attachments": [],
    "count": 0,
    "grants": {},
    "sealed": False,
}


@pytest.fixture(scope="module")
def document() -> dict[str, Any]:
    """The routing table the plugin embeds, read from the same file it embeds."""
    return routing_table()


def resolved(schema: dict[str, Any], document: dict[str, Any]) -> dict[str, Any]:
    """A schema with its `$ref` followed, which is the one indirection the document uses."""
    while "$ref" in schema:
        target: Any = document
        for part in schema["$ref"].removeprefix("#/").split("/"):
            target = target[part]
        schema = target
    return schema


def disagreements(
    value: Any, schema: dict[str, Any], document: dict[str, Any], where: str
) -> list[str]:
    """List what the gate's own body check would refuse about this value, as far as this wire goes.

    The subset `BodyCheck` implements: objects with required and undeclared members, a map with
    the schema of its members and how many it holds, arrays with how many items they hold, and
    strings with their lengths and their pattern. A schema using anything else fails here rather
    than being waved through, for the reason the plugin refuses such a schema at startup.
    """
    schema = resolved(schema, document)
    kind = schema.get("type")

    if kind == "object":
        if not isinstance(value, dict):
            return [f"{where} is not an object"]
        members: dict[str, Any] = schema.get("properties", {})
        required: list[str] = schema.get("required", [])
        found = [f"{where} lacks {name}" for name in required if name not in value]
        each = schema.get("additionalProperties")
        if each is False:
            found += [f"{where} carries {name}" for name in value if name not in members]
        if isinstance(each, dict):
            if len(value) > schema.get("maxProperties", len(value)):
                found.append(f"{where} holds more members than declared")
            for name, member in value.items():
                found += disagreements(member, each, document, f"{where}.{name}")
        for name, member in value.items():
            if name in members:
                found += disagreements(member, members[name], document, f"{where}.{name}")
        return found

    if kind == "string":
        if not isinstance(value, str):
            return [f"{where} is not a string"]
        if not schema.get("minLength", 0) <= len(value) <= schema.get("maxLength", len(value)):
            return [f"{where} is outside the lengths declared"]
        if not re.search(schema.get("pattern", ""), value):
            return [f"{where} is outside the pattern declared"]
        return []

    if kind == "array":
        if not isinstance(value, list):
            return [f"{where} is not an array"]
        found = [f"{where} holds more items than declared"] * (
            len(value) > schema.get("maxItems", len(value))
        )
        for at, item in enumerate(value):
            found += disagreements(item, schema["items"], document, f"{where}[{at}]")
        return found

    return [f"{where} is declared as {kind!r}, which this check does not know"]


@pytest.mark.parametrize(
    ("operation", "call", "parameters", "body"), WIRE, ids=[case[0] for case in WIRE]
)
def test_every_call_sends_what_its_operation_declares(
    gate: FakeGate,
    paired: GateClient,
    document: dict[str, Any],
    operation: str,
    call: Callable[[GateClient], object],
    parameters: dict[str, str],
    body: dict[str, Any] | None,
) -> None:
    """Method, path and body, each held to the routing table rather than to this file.

    The tests above name the path they expect, which is the client agreeing with itself. This
    reads the operation out of the document the plugin serves, fills its path with values that
    have to be escaped, and holds the body to the schema the gate's own check applies.
    """
    declaration = operations(document)[operation]

    bodies: list[Any] = []

    def answer(path: str, sent: str, client: bytes | None) -> tuple[int, str]:
        bodies.append(json.loads(sent) if sent else None)
        return 200, json.dumps(OWN_ANSWER.get(operation, ANY_ANSWER))

    gate.handler = answer

    call(paired)

    path = declaration["path"]
    for name, value in parameters.items():
        path = path.replace("{" + name + "}", quote(value, safe=""))

    assert "{" not in path, f"{operation} has a parameter this case does not fill"
    assert gate.requests[-1] == (declaration["method"].upper(), path)
    assert bodies[-1] == body

    request = declaration.get("requestBody")
    if request is None:
        assert body is None, f"{operation} declares no body and the client sends one"
        return

    schema = request["content"]["application/json"]["schema"]
    assert disagreements(bodies[-1], schema, document, operation) == []
    members = set(bodies[-1]) | ({"icon"} if "iconName" in bodies[-1] else set())
    assert members == set(resolved(schema, document).get("properties", {})), (
        "every member the gate accepts is one the client sends, given every argument"
    )


def test_every_call_that_carries_a_value_is_held_to_the_document(
    document: dict[str, Any],
) -> None:
    """A route with a path parameter or a body cannot arrive without a case above.

    Pairing and renewal are held to the document in their own files, because each is an exchange
    rather than one request: a renewal stores what it is answered with and then gives a
    certificate up, which is a second request after the one this checks.
    """
    carrying = {
        name
        for name, operation in operations(document).items()
        if operation["method"] != "head"
        and not operation["path"].startswith("/pair/")
        and name != "renewCertificate"
        and ("{" in operation["path"] or "requestBody" in operation)
    }

    assert carrying == {case[0] for case in WIRE}


@pytest.mark.parametrize(
    ("operation", "call", "answer"),
    [
        ("getStatus", lambda client: client.status(), {}),
        ("getIdentity", lambda client: client.identity(), IDENTITY),
        ("revokeCertificate", lambda client: client.revoke_certificate(), {}),
    ],
    ids=["status", "identity", "revocation"],
)
def test_a_route_about_the_gate_or_the_caller_is_asked_as_the_document_declares_it(
    gate: FakeGate,
    paired: GateClient,
    document: dict[str, Any],
    operation: str,
    call: Callable[[GateClient], object],
    answer: dict[str, Any],
) -> None:
    # The status route goes to the script too, so that it is recorded, and a client asks it before
    # its first request: each answer holds what that route answers with.
    gate.version = None
    status = {"ok": True, "database": "abcdef01", "version": __version__, "revision": ""}
    answering(gate, {**status, **answer})
    declaration = operations(document)[operation]

    call(paired)

    assert gate.requests[-1] == (declaration["method"].upper(), declaration["path"])


def test_a_read_entry_carries_its_expiry_or_none(gate: FakeGate, paired: GateClient) -> None:
    """`None` is an entry that does not expire, and a moment is when one does."""
    answering(
        gate,
        {
            "uuid": UUID,
            "group": OTHER,
            "fields": {},
            "protected": [],
            "expires": "2001-02-03T04:05:06Z",
            **BUILT_IN_ICON,
        },
    )

    retired = paired.entry(UUID)

    assert retired.expires == datetime(2001, 2, 3, 4, 5, 6, tzinfo=UTC)
    assert retired.expired, "a moment in the past is an entry KeePass strikes through"

    answering(
        gate,
        {
            "uuid": UUID, "group": OTHER, "fields": {}, "protected": [], "expires": None,
            **BUILT_IN_ICON,
        },
    )

    live = paired.entry(UUID)

    assert live.expires is None
    assert not live.expired


def test_an_entry_expiring_later_has_not_expired(gate: FakeGate, paired: GateClient) -> None:
    later = datetime.now(UTC) + timedelta(days=1)
    answering(
        gate,
        {
            "uuid": UUID,
            "group": OTHER,
            "fields": {},
            "protected": [],
            "expires": later.strftime("%Y-%m-%dT%H:%M:%SZ"),
            **BUILT_IN_ICON,
        },
    )

    assert not paired.entry(UUID).expired


def test_a_listed_entry_has_no_expiry_rather_than_none(
    gate: FakeGate, paired: GateClient
) -> None:
    """Absent rather than never: a listing does not carry it, so a listed entry has none."""
    listing = listing_of("entries", {"uuid": UUID, "group": OTHER, "title": "x", "url": ""})
    answering(gate, listing)

    listed = paired.entries()[0]

    assert not hasattr(listed, "expires")
    with pytest.raises(AttributeError, match="listed rather than read"):
        _ = listed.expired


def test_a_listed_entry_has_no_protected_names_rather_than_none(
    gate: FakeGate, paired: GateClient
) -> None:
    """Absent rather than none: a listing names no protected strings, though it may withhold some.

    A listed entry that answered `()` named nothing protected beside a `withheld` title, which
    contradicts itself, and `'Password' in entry.protected` answered `False` for every entry.
    """
    listing = listing_of("entries", {"uuid": UUID, "group": OTHER, "title": None, "url": ""})
    answering(gate, listing)

    listed = paired.entries()[0]

    assert listed.withheld == ("Title",)
    assert not hasattr(listed, "protected")
    with pytest.raises(AttributeError, match="listed rather than read"):
        _ = listed.protected


def test_a_listed_attachment_has_no_content_rather_than_none(
    gate: FakeGate, paired: GateClient
) -> None:
    """A listing carries no bytes, so asking for them is asking for something never fetched."""
    answering(gate, {"attachments": [{"name": "key.pem", "size": 451}]})

    listed = paired.attachments(UUID)[0]

    assert not listed.is_read
    assert not hasattr(listed, "content")
    with pytest.raises(AttributeError, match="listed rather than read"):
        _ = listed.content


def test_a_read_without_its_expiry_is_an_answer_this_client_cannot_read(
    gate: FakeGate, paired: GateClient
) -> None:
    """Not never, which is what `None` means here, and not a gate that served no expiry.

    The document requires the member on every read, as it requires the title or a field's value,
    and an absent one of those is a `ProtocolError` too.
    """
    answering(
        gate, {"uuid": UUID, "group": OTHER, "fields": {}, "protected": [], **BUILT_IN_ICON}
    )

    with pytest.raises(ProtocolError, match="no expiry"):
        paired.entry(UUID)


@pytest.mark.parametrize("said", ["not a time", "", 20310203, "2031-02-03T04:05:06+01:00"])
def test_an_expiry_this_client_cannot_read_is_refused_rather_than_read_as_never(
    gate: FakeGate, paired: GateClient, said: object
) -> None:
    """Read as never, it would report a credential the operator retired as a live one."""
    answering(
        gate,
        {
            "uuid": UUID, "group": OTHER, "fields": {}, "protected": [], "expires": said,
            **BUILT_IN_ICON,
        },
    )

    with pytest.raises(ProtocolError):
        paired.entry(UUID)


def test_a_listing_can_leave_expired_entries_out(gate: FakeGate, paired: GateClient) -> None:
    """Kept unless asked, and asked in the one word the gate reads."""
    answering(gate, listing_of("entries"))

    paired.entries()
    assert gate.requests[-1] == ("GET", "/entries"), "the default sends no query"

    paired.entries(include_expired=False)
    assert gate.requests[-1] == ("GET", "/entries?includeExpired=false")

    paired.entries(group=UUID, include_expired=False)
    assert gate.requests[-1] == ("GET", f"/groups/{UUID}/entries?includeExpired=false")


def test_an_entry_is_made_to_expire_or_not(gate: FakeGate, paired: GateClient) -> None:
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(keyless(body))
        return 201, json.dumps({"uuid": UUID})

    gate.handler = answer

    paired.create_entry(title="x")
    assert sent[-1] == {"Title": "x"}, "no expiry is sent when none is given"

    paired.create_entry(title="x", expires="auto")
    assert sent[-1] == {"Title": "x", "expires": "auto"}

    paired.create_entry(title="x", expires=False)
    assert sent[-1] == {"Title": "x", "expires": ""}

    # In UTC, whatever zone the moment was given in, and to the second.
    ahead = timezone(timedelta(hours=2))
    paired.create_entry(title="x", expires=datetime(2031, 2, 3, 6, 5, 6, 789000, tzinfo=ahead))
    assert sent[-1] == {"Title": "x", "expires": "2031-02-03T04:05:06Z"}


def test_an_update_moves_an_expiry_or_takes_it_off(gate: FakeGate, paired: GateClient) -> None:
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 200, json.dumps({"ok": True})

    gate.handler = answer

    paired.update_entry(UUID, expires=MOMENT)
    assert sent[-1] == {"expires": "2031-02-03T04:05:06Z"}

    paired.update_entry(UUID, password="a-fresh-invented-one", expires=False)
    assert sent[-1] == {"Password": "a-fresh-invented-one", "expires": ""}

    paired.update_entry(UUID, username="agent-fictitious")
    assert sent[-1] == {"UserName": "agent-fictitious"}, "left out, the expiry stays as it is"


@pytest.mark.parametrize(
    "call",
    [
        lambda c: c.create_entry(title="x", expires=datetime(2031, 2, 3, 4, 5, 6)),
        lambda c: c.update_entry(UUID, expires=datetime(2031, 2, 3, 4, 5, 6)),
        lambda c: c.update_entry(UUID, expires="auto"),
        lambda c: c.create_entry(title="x", expires=True),
        lambda c: c.create_entry(title="x", expires="Auto"),
    ],
    ids=["a create with no zone", "an update with no zone", "auto on an update", "true", "Auto"],
)
def test_an_expiry_the_gate_would_refuse_is_never_sent(
    gate: FakeGate, paired: GateClient, call: Callable[[GateClient], object]
) -> None:
    """A moment with no time zone names no instant, and the rest the gate answers `400`."""
    answering(gate, {"uuid": UUID})

    with pytest.raises(ValueError, match="expiry"):
        call(paired)

    assert gate.requests == [], "refused before anything was dialed"


def test_a_read_entry_carries_its_icon_with_the_name_and_the_digest_of_a_custom_icon(
    gate: FakeGate, paired: GateClient
) -> None:
    read: dict[str, Any] = {
        "uuid": UUID, "group": OTHER, "fields": {}, "protected": [], "expires": None,
    }
    answering(gate, {**read, **BUILT_IN_ICON})

    built_in = paired.entry(UUID)

    assert (built_in.icon, built_in.icon_name, built_in.icon_sha256) == ("0", None, None)

    answering(
        gate, {**read, "icon": CUSTOM, "iconName": "invented icon", "iconSha256": "5f" * 32}
    )

    custom = paired.entry(UUID)

    assert (custom.icon, custom.icon_name) == (CUSTOM, "invented icon")
    assert custom.icon_sha256 == "5f" * 32
    assert custom != built_in, "another icon is another entry, as another expiry is"


@pytest.mark.parametrize("member", ["icon", "icon_name", "icon_sha256"])
def test_a_listed_entry_has_no_icon_rather_than_the_built_in_icon(
    gate: FakeGate, paired: GateClient, member: str
) -> None:
    listing = listing_of("entries", {"uuid": UUID, "group": OTHER, "title": "x", "url": ""})
    answering(gate, listing)

    listed = paired.entries()[0]

    assert not hasattr(listed, member)
    with pytest.raises(AttributeError, match="listed rather than read"):
        getattr(listed, member)


@pytest.mark.parametrize(
    ("given", "sent"),
    [
        ({"icon": 0}, {"icon": "0"}),
        ({"icon": 68}, {"icon": "68"}),
        ({"icon": "12"}, {"icon": "12"}),
        ({"icon": CUSTOM}, {"icon": CUSTOM}),
        ({"icon": CUSTOM.lower()}, {"icon": CUSTOM.lower()}),
        ({"icon": "1" * 32}, {"icon": "1" * 32}),
        ({"icon_name": "invented icon"}, {"iconName": "invented icon"}),
        ({"icon_picture": PICTURE}, {"iconPicture": PICTURE_SENT}),
        (
            {"icon_name": "invented icon", "icon_picture": PICTURE},
            {"iconName": "invented icon", "iconPicture": PICTURE_SENT},
        ),
        ({}, {}),
    ],
    ids=[
        "0", "68", "text", "custom", "custom in lower case", "custom of digits alone", "a name",
        "a picture", "a picture and a name", "none",
    ],
)
def test_an_icon_is_sent_as_the_document_declares_it(
    gate: FakeGate,
    paired: GateClient,
    document: dict[str, Any],
    given: dict[str, Any],
    sent: dict[str, str],
) -> None:
    bodies: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        bodies.append(keyless(body))
        return 200, json.dumps(ANY_ANSWER)

    gate.handler = answer

    paired.create_entry(title="x", **given)
    paired.update_entry(UUID, **given)

    assert bodies == [{"Title": "x", **sent}, sent]
    schemas = document["components"]["schemas"]
    for body, schema in zip(bodies, ("NewEntry", "EntryFields"), strict=True):
        assert disagreements(body, schemas[schema], document, schema) == []


@pytest.mark.parametrize(
    "given",
    [
        {"icon": "0", "icon_name": "invented icon"},
        {"icon": 0, "icon_picture": PICTURE},
        {"icon": -1},
        {"icon": 69},
        {"icon": True},
        {"icon": ""},
        {"icon_name": ""},
        {"icon_name": "", "icon_picture": PICTURE},
        {"icon": "69"},
        {"icon": "-1"},
        {"icon": "07"},
        {"icon": " 5"},
        {"icon": 5.0},
        {"icon": "key"},
        {"icon": CUSTOM[1:]},
        {"icon_picture": b""},
        {"icon_picture": bytes(524289)},
    ],
    ids=[
        "an icon and a name", "an icon and a picture", "a number below", "a number above", "true",
        "no identifier", "an empty name", "an empty name for a picture",
        "a number above as text", "a number below as text", "a leading zero",
        "a space", "a fraction", "a word", "an identifier cut short", "an empty picture",
        "a picture over the limit",
    ],
)
def test_an_icon_the_gate_would_refuse_is_never_sent(
    gate: FakeGate, paired: GateClient, given: dict[str, Any]
) -> None:
    answering(gate, ANY_ANSWER)

    with pytest.raises(ValueError, match="icon"):
        paired.create_entry(title="x", **given)
    with pytest.raises(ValueError, match="icon"):
        paired.update_entry(UUID, **given)

    assert gate.requests == [], "refused before anything was dialed"


def test_a_picture_of_exactly_the_limit_is_sent(
    gate: FakeGate, paired: GateClient, document: dict[str, Any]
) -> None:
    bodies: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        bodies.append(json.loads(body))
        return 200, json.dumps({"ok": True})

    gate.handler = answer

    paired.update_entry(UUID, icon_picture=bytes(524288))

    schema = document["components"]["schemas"]["EntryFields"]
    assert disagreements(bodies[-1], schema, document, "EntryFields") == []


@pytest.mark.parametrize("stored", [True, False])
def test_an_update_tells_whether_the_icon_s_name_was_stored_and_returns_its_tag(
    gate: FakeGate, paired: GateClient, stored: bool
) -> None:
    answering(gate, {"ok": True, "etag": '"0a1b"', "iconNameStored": stored})
    told: list[bool] = []

    tag = paired.update_entry(
        UUID, icon_name="invented icon", icon_picture=PICTURE, on_icon_name=told.append
    )

    assert (tag, told) == ('"0a1b"', [stored])


def test_an_update_without_a_name_to_store_tells_nothing(
    gate: FakeGate, paired: GateClient
) -> None:
    answering(gate, {"ok": True})
    told: list[bool] = []

    paired.update_entry(UUID, icon_name="invented icon", on_icon_name=told.append)
    paired.update_entry(UUID, icon_picture=PICTURE, on_icon_name=told.append)

    assert told == []


def test_an_exception_from_on_icon_name_leaves_an_update_as_it_is(
    gate: FakeGate, paired: GateClient
) -> None:
    answering(gate, {"ok": True, "iconNameStored": False})

    def refusing(stored: bool) -> None:
        raise LookupError("raised by the program")

    with pytest.raises(LookupError, match="raised by the program"):
        paired.update_entry(
            UUID, icon_name="invented icon", icon_picture=PICTURE, on_icon_name=refusing
        )

    assert len(gate.requests) == 1


#: An entry's read, for the answers below that hold one member about its icon wrongly.
ICON_READ = {
    "uuid": UUID, "group": OTHER, "fields": {}, "protected": [], "expires": None, **BUILT_IN_ICON
}


#: Answers the gate never gives, one member missing or of the wrong type each, and the call that
#: reads it. Only a plugin defect or a plugin and a client of different versions sends one.
#: A create's answer is not among them: the write may have landed, so a `201` that will not read
#: is `CreateUncertain` rather than a `ProtocolError`, which `test_client.py` holds.
UNREADABLE: list[tuple[str, dict[str, Any], Callable[[GateClient], object]]] = [
    # Read as a listed group, with its tag dropped, whose notes then advised reading it.
    ("a group read with no notes", {"uuid": UUID, "name": "x", "parent": None},
     lambda c: c.group(UUID)),
    ("a null uuid", {"uuid": None}, lambda c: c.create_group("x")),
    ("a uuid that is a number", {"uuid": 7}, lambda c: c.create_group("x")),
    ("names rather than groups", {"groups": ["root"]}, lambda c: c.groups()),
    ("groups that are no list", {"groups": {}}, lambda c: c.groups()),
    ("protected that is no list",
     {
         "uuid": UUID, "group": OTHER, "fields": {}, "protected": {}, "expires": None,
         **BUILT_IN_ICON,
     },
     lambda c: c.entry(UUID)),
    ("a group with no parent", listing_of("groups", {"uuid": UUID, "name": "x"}),
     lambda c: c.groups()),
    ("a group with no name", listing_of("groups", {"uuid": UUID, "parent": None}),
     lambda c: c.subgroups()),
    ("an entry with no group", listing_of("entries", {"uuid": UUID, "title": "x"}),
     lambda c: c.entries()),
    (
        "fields that are a list",
        {
            "uuid": UUID, "group": OTHER, "fields": ["Title"], "protected": [], "expires": None,
            **BUILT_IN_ICON,
        },
        lambda c: c.entry(UUID),
    ),
    (
        "a value that is a number",
        {
            "uuid": UUID, "group": OTHER, "fields": {"Title": 7}, "protected": [], "expires": None,
            **BUILT_IN_ICON,
        },
        lambda c: c.entry(UUID),
    ),
    ("an icon that is a number", {**ICON_READ, "icon": 0}, lambda c: c.entry(UUID)),
    ("an icon that is null", {**ICON_READ, "icon": None}, lambda c: c.entry(UUID)),
    ("an icon's name that is a flag", {**ICON_READ, "iconName": False}, lambda c: c.entry(UUID)),
    ("an icon's digest that is a number", {**ICON_READ, "iconSha256": 7},
     lambda c: c.entry(UUID)),
    *(
        (
            f"a read with no {missing}",
            {name: value for name, value in ICON_READ.items() if name != missing},
            lambda c: c.entry(UUID),
        )
        for missing in BUILT_IN_ICON
    ),
    ("an update with no word on the icon's name", {"ok": True},
     lambda c: c.update_entry(UUID, icon_name="x", icon_picture=PICTURE)),
    ("a word on the icon's name that is text", {"ok": True, "iconNameStored": "true"},
     lambda c: c.update_entry(UUID, icon_name="x", icon_picture=PICTURE)),
    ("a listed field with no protected flag", {"fields": [{"name": "x"}]},
     lambda c: c.fields(UUID)),
    ("a field whose value is a number", {"name": "x", "value": 7, "protected": False},
     lambda c: c.field(UUID, "x")),
    ("a field read with no value at all", {"name": "x", "protected": False},
     lambda c: c.field(UUID, "x")),
    (
        "a listed title that is a number",
        listing_of("entries", {"uuid": UUID, "group": OTHER, "title": 7, "url": ""}),
        lambda c: c.entries(),
    ),
    ("a size that is a word", {"attachments": [{"name": "a.txt", "size": "big"}]},
     lambda c: c.attachments(UUID)),
    ("content cut short", {"name": "a.txt", "size": 3, "content": "abc"},
     lambda c: c.attachment(UUID, "a.txt")),
    ("content outside the alphabet", {"name": "a.txt", "size": 3, "content": "YW!Jj"},
     lambda c: c.attachment(UUID, "a.txt")),
    ("no content", {"name": "a.txt", "size": 3, "content": None},
     lambda c: c.attachment(UUID, "a.txt")),
    ("an identity with no admission key",
     {name: value for name, value in IDENTITY.items() if name != "admissionKey"},
     lambda c: c.identity()),
    ("an identity with no client key",
     {name: value for name, value in IDENTITY.items() if name != "clientKey"},
     lambda c: c.identity()),
    ("an identity expiring at no readable moment", {**IDENTITY, "expires": "next year"},
     lambda c: c.identity()),
    ("an identity whose profiles are a word", {**IDENTITY, "profiles": "reader"},
     lambda c: c.identity()),
    ("an identity with no subject",
     {name: value for name, value in IDENTITY.items() if name != "subject"},
     lambda c: c.identity()),
    ("an identity with no removed profiles",
     {name: value for name, value in IDENTITY.items() if name != "removedProfiles"},
     lambda c: c.identity()),
    ("grants that are a list", {"grants": ["reader"], "sealed": False}, lambda c: c.group_access()),
    ("a mask out of its order", {"grants": {"reader": "RC......"}, "sealed": False},
     lambda c: c.group_access()),
    ("a mask cut short", {"grants": {"reader": ".R..."}, "sealed": False},
     lambda c: c.entry_access(UUID)),
    ("a mask that is a number", {"grants": {"reader": 7}, "sealed": False},
     lambda c: c.entry_access(UUID)),
    # Not read as a node that is not sealed: a gate this client works with always sends it.
    ("an access answer with no seal", {"grants": {"reader": ".R......"}},
     lambda c: c.group_access()),
    ("a seal that is a word", {"grants": {"reader": ".R......"}, "sealed": "true"},
     lambda c: c.entry_access(UUID)),
    ("a seal that is a number", {"grants": {"reader": ".R......"}, "sealed": 1},
     lambda c: c.group_access()),
    ("a seal that is null", {"grants": {"reader": ".R......"}, "sealed": None},
     lambda c: c.group_access()),
]


@pytest.mark.parametrize(
    ("answer", "call"),
    [case[1:] for case in UNREADABLE],
    ids=[case[0] for case in UNREADABLE],
)
def test_an_answer_this_client_cannot_read_is_a_protocol_error(
    gate: FakeGate,
    paired: GateClient,
    answer: dict[str, Any],
    call: Callable[[GateClient], object],
) -> None:
    """An answer the client cannot read raises the error `errors.py` promises.

    Each of these used to leave as a `KeyError`, a `ValueError` or a `binascii.Error`, outside the
    one root a caller catches, and end the command line in a traceback. A `null` uuid came back as
    the word "None", addressed as a group, and base64 read leniently dropped a character outside its
    alphabet and answered with bytes the gate never sent.
    """
    answering(gate, answer)

    with pytest.raises(ProtocolError):
        call(paired)


@pytest.mark.parametrize("kind", [Entry, Group, Field, Attachment, GateClient])
def test_nothing_here_has_a_save(kind: type) -> None:
    # The first of the read model's two rules. `pykeepass` saves the file it opened, and a method
    # that looks like that and does something else is worse than no method: a write here is one of
    # the client's named calls, which makes clear that it talks to a gate.
    assert not hasattr(kind, "save")


def test_a_listed_entry_holds_no_custom_fields_rather_than_none(
    gate: FakeGate, paired: GateClient
) -> None:
    # The second rule: absent rather than empty. An empty dictionary here would report every
    # entry a listing returned as having no custom fields, which nobody asked.
    answering(gate, listing_of("entries", {"uuid": UUID, "group": OTHER, "title": "x", "url": ""}))

    with pytest.raises(AttributeError, match="listed rather than read"):
        paired.entries()[0].custom()


def test_a_field_on_its_own_route_is_protected_whether_or_not_it_is_withheld(
    gate: FakeGate, paired: GateClient
) -> None:
    # Withheld and protected are two answers, and both arrive as the gate gave them: a protected
    # value the rule opens is protected and not withheld.
    answering(gate, {"name": "Password", "protected": True, "value": None})

    read = paired.field(UUID, "Password")

    assert (read.protected, read.withheld) == (True, True)

    answering(gate, {"name": "Password", "protected": True, "value": "not-a-real-password"})

    opened = paired.field(UUID, "Password")

    assert (opened.protected, opened.withheld, opened.value) == (
        True, False, "not-a-real-password"
    )


def test_a_title_a_read_withholds_raises_and_one_it_does_not_carry_is_empty(
    gate: FakeGate, paired: GateClient
) -> None:
    # A read carries every string the entry holds, so a title it does not carry is one the entry
    # does not have: empty, as KeePass shows it and as a listing of the same entry gives it. A title
    # it carries as `null` is withheld, which is never empty.
    answering(
        gate,
        {
            "uuid": UUID,
            "group": OTHER,
            "created": "2026-03-04T05:06:07Z",
            "fields": {"Title": None, "URL": None},
            "protected": ["Title", "URL"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    withheld = paired.entry(UUID)

    assert withheld.withheld == ("Title", "URL")
    with pytest.raises(Withheld, match="rule that lets this client read the entry"):
        _ = withheld.title
    with pytest.raises(Withheld):
        _ = withheld.url
    assert withheld.created == datetime(2026, 3, 4, 5, 6, 7, tzinfo=UTC), "in UTC, and aware"

    answering(
        gate,
        {
            "uuid": UUID, "group": OTHER, "fields": {}, "protected": [], "expires": None,
            **BUILT_IN_ICON,
        },
    )

    bare = paired.entry(UUID)

    assert (bare.title, bare.url, bare.withheld) == ("", "", ())


@pytest.mark.parametrize(
    "made",
    [
        lambda times: Group.read(
            {"uuid": UUID, "name": "x", "parent": None, "notes": "", **times}
        ),
        lambda times: Group.listed({"uuid": UUID, "name": "x", "parent": None, **times}),
        lambda times: Entry.listed(
            {"uuid": UUID, "group": UUID, "title": "x", "url": "", **times}
        ),
        lambda times: Entry.read(
            {
                "uuid": UUID, "group": UUID, "fields": {}, "protected": [], "expires": None,
                **BUILT_IN_ICON,
                **times,
            }
        ),
    ],
    ids=["a read group", "a listed group", "a listed entry", "a read entry"],
)
def test_each_time_an_answer_carries_is_read_as_its_own(
    made: Callable[[dict[str, str]], Group | Entry],
) -> None:
    node = made({"created": "2026-03-04T05:06:07Z", "modified": "2026-04-05T06:07:08Z"})

    assert node.created == datetime(2026, 3, 4, 5, 6, 7, tzinfo=UTC)
    assert node.modified == datetime(2026, 4, 5, 6, 7, 8, tzinfo=UTC)
