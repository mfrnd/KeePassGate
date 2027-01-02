"""The tag a read hands back, and the condition a write can be made under.

Against the stand-in gate, which knows no node and holds no tag: each test scripts the gate's
answer, as the plugin would give it, and asserts what the client sends and makes of it. The plugin
decides what a tag is, when one matches and which client is handed one, and its own tiers hold it to
that.
"""

from __future__ import annotations

import json
from collections.abc import Callable
from pathlib import Path
from typing import Any

import pytest

from pykeepassgate import credentials as credentials_module
from pykeepassgate.client import GateClient
from pykeepassgate.errors import PreconditionFailed, ProtocolError, RouteRefused
from pykeepassgate.model import Entry, Group
from pykeepassgate.testing import FakeGate
from tagged import NEXT, TAG, UUID, tagging
from test_reference import BUILT_IN_ICON
from timeouts import PEER_TIMEOUT

GROUP: dict[str, Any] = {
    "uuid": UUID,
    "name": "Invented",
    "parent": None,
    "created": "2026-01-02T03:04:05Z",
    "modified": "2026-01-02T03:04:05Z",
    "notes": "",
}

ENTRY: dict[str, Any] = {
    "uuid": UUID,
    "group": "9f86" * 8,
    "created": "2026-01-02T03:04:05Z",
    "modified": "2026-01-02T03:04:05Z",
    "expires": None,
    **BUILT_IN_ICON,
    "fields": {"Title": "an invented service"},
    "protected": [],
}


@pytest.fixture
def paired(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> GateClient:
    """A client that has been through pairing with this gate."""
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    return GateClient(stored, connection_timeout=PEER_TIMEOUT)


@pytest.mark.parametrize(
    ("read", "body"),
    [
        (lambda client: client.group(UUID), GROUP),
        (lambda client: client.entry(UUID), ENTRY),
        (
            lambda client: client.field(UUID, "Title"),
            {"name": "Title", "value": "x", "protected": False},
        ),
        (
            lambda client: client.attachment(UUID, "notes.txt"),
            {"name": "notes.txt", "size": 1, "content": "eA=="},
        ),
    ],
    ids=["group", "entry", "field", "attachment"],
)
def test_a_read_keeps_the_tag_it_was_answered_with_exactly(
    gate: FakeGate,
    paired: GateClient,
    read: Callable[[GateClient], Any],
    body: dict[str, Any],
) -> None:
    conditions = tagging(gate, body, TAG)

    found = read(paired)

    assert found.etag == TAG, "quotes and all, since it goes back as it came"
    assert conditions == [None], "and a read sends no condition by default"


@pytest.mark.parametrize(
    ("listing", "body"),
    [
        (
            lambda client: client.fields(UUID),
            {"fields": [{"name": "Title", "protected": False}, {"name": "PIN", "protected": True}]},
        ),
        (
            lambda client: client.attachments(UUID),
            {"attachments": [{"name": "a.txt", "size": 1}, {"name": "b.txt", "size": 2}]},
        ),
    ],
    ids=["fields", "attachments"],
)
def test_an_entry_s_listings_hand_out_its_tag_with_each_name(
    gate: FakeGate,
    paired: GateClient,
    listing: Callable[[GateClient], list[Any]],
    body: dict[str, Any],
) -> None:
    # Both are about one entry, so the gate tags them, and a client that may list and strip takes
    # a name off under that tag without reading the value first.
    tagging(gate, body, TAG)

    listed = listing(paired)

    assert [item.etag for item in listed] == [TAG, TAG]


@pytest.mark.parametrize(
    ("listing", "body"),
    [
        (
            lambda client: client.fields(UUID),
            {"fields": [{"name": "Title", "protected": False}]},
        ),
        (
            lambda client: client.attachments(UUID),
            {"attachments": [{"name": "a.txt", "size": 1}]},
        ),
    ],
    ids=["fields", "attachments"],
)
def test_a_listing_the_gate_gave_no_tag_for_has_none_and_explains_the_absence(
    gate: FakeGate,
    paired: GateClient,
    listing: Callable[[GateClient], list[Any]],
    body: dict[str, Any],
) -> None:
    # A client holding `list` without `read` meets this: the listings of an entry's fields and
    # attachments are the answers about an entry that the gate gives without a tag. Reading an entry
    # or a group takes `read`, and every client holding `read` is handed a tag.
    tagging(gate, body, None)

    (listed,) = listing(paired)

    assert not hasattr(listed, "etag")
    with pytest.raises(AttributeError, match=r"gave no tag.*every client holding `read`"):
        _ = listed.etag


@pytest.mark.parametrize("given", [None, "*", TAG], ids=["no condition", "any", "the tag"])
def test_a_field_listing_is_a_single_request_under_the_condition_given_and_no_other(
    gate: FakeGate, paired: GateClient, given: str | None
) -> None:
    # A single answer about the entry at a single moment, so the tag it came with is every
    # field's, and the only condition asked of it is the caller's own.
    conditions = tagging(
        gate,
        {"fields": [{"name": "Title", "protected": False}, {"name": "PIN", "protected": True}]},
        TAG,
    )

    listed = paired.fields(UUID, if_match=given)

    assert conditions == [given]
    assert [(field.name, field.etag) for field in listed] == [("Title", TAG), ("PIN", TAG)]


def test_a_field_listing_whose_condition_does_not_hold_is_refused_and_not_asked_for_again(
    gate: FakeGate, paired: GateClient
) -> None:
    tagging(gate, {"error": "precondition failed"}, None, status=412)

    with pytest.raises(PreconditionFailed):
        paired.fields(UUID, if_match=TAG)

    assert len(gate.requests) == 1


def test_a_read_that_withholds_a_value_is_tagged_all_the_same(
    gate: FakeGate, paired: GateClient
) -> None:
    # A client holding `read` without `protected`: the value comes back withheld, and the tag
    # is of what this client may read, handed out as to any reader.
    withheld = dict(ENTRY, fields={"Title": "an invented service", "Password": None})
    withheld["protected"] = ["Password"]
    tagging(gate, withheld, TAG)

    entry = paired.entry(UUID)

    assert entry.etag == TAG


def test_a_listed_node_has_no_tag_and_names_the_call_that_returns_one(
    gate: FakeGate, paired: GateClient
) -> None:
    # A listing answers about a collection, and the gate tags none.
    tagging(gate, {"entries": [{"uuid": UUID, "group": "9f86" * 8, "title": "x", "url": ""}]}, None)

    (listed,) = paired.entries()

    with pytest.raises(AttributeError, match=r"GateClient\.entry"):
        _ = listed.etag


def test_two_reads_of_one_node_are_equal_whatever_tag_each_came_with() -> None:
    # A tag names the version a write may be made against, and is no part of the node.
    assert Group.read(GROUP, TAG) == Group.read(GROUP, None)
    assert Entry.read(ENTRY, TAG) == Entry.read(ENTRY, NEXT)
    assert hash(Group.read(GROUP, TAG)) == hash(Group.read(GROUP, NEXT))


@pytest.mark.parametrize(
    ("write", "returns"),
    [
        (lambda client, tag: client.update_group(UUID, name="x", if_match=tag), True),
        (lambda client, tag: client.delete_group(UUID, if_match=tag), False),
        (lambda client, tag: client.update_entry(UUID, title="x", if_match=tag), True),
        (lambda client, tag: client.delete_entry(UUID, if_match=tag), False),
        (lambda client, tag: client.create_field(UUID, "Account", "x", if_match=tag), True),
        (lambda client, tag: client.update_field(UUID, "Account", "x", if_match=tag), True),
        (lambda client, tag: client.strip_field(UUID, "Account", if_match=tag), True),
        (lambda client, tag: client.create_attachment(UUID, "a.txt", b"x", if_match=tag), True),
        (lambda client, tag: client.update_attachment(UUID, "a.txt", b"x", if_match=tag), True),
        (lambda client, tag: client.strip_attachment(UUID, "a.txt", if_match=tag), True),
    ],
    ids=[
        "update_group", "delete_group", "update_entry", "delete_entry", "create_field",
        "update_field", "strip_field", "create_attachment", "update_attachment",
        "strip_attachment",
    ],
)
def test_a_write_sends_its_condition_as_given_and_hands_back_the_tag_it_left(
    gate: FakeGate,
    paired: GateClient,
    write: Callable[[GateClient, str | None], str | None],
    returns: bool,
) -> None:
    # A group or an entry removed leaves nothing to tag; a field or an attachment taken off
    # leaves the entry, whose tag comes back.
    conditions = tagging(gate, {"ok": True}, NEXT if returns else None)

    left = write(paired, TAG)
    write(paired, None)

    assert conditions == [TAG, None], "exactly as given, and nothing when not"
    assert left == (NEXT if returns else None)


def test_a_write_s_tag_is_read_from_its_body_and_never_from_a_header(
    gate: FakeGate, paired: GateClient
) -> None:
    # The plugin puts it in the body, since an `ETag` on the answer to a `PUT` would mean that the
    # body sent was stored as sent. A header here comes from something else, and is not taken for
    # the tag.
    def answer(path: str, sent: str, client: bytes | None) -> tuple[int, str]:
        gate.tag(TAG)
        return 200, '{"ok":true}'

    gate.handler = answer

    assert paired.update_entry(UUID, title="x") is None


def test_a_write_answered_with_a_tag_that_is_not_text_is_refused(
    gate: FakeGate, paired: GateClient
) -> None:
    gate.handler = lambda path, sent, client: (200, json.dumps({"ok": True, "etag": 7}))

    with pytest.raises(ProtocolError, match="not text"):
        paired.update_entry(UUID, title="x")


def test_a_condition_that_does_not_hold_is_its_own_refusal_and_is_not_asked_again(
    gate: FakeGate, paired: GateClient
) -> None:
    tagging(gate, {"error": "precondition failed"}, None, status=412)

    with pytest.raises(PreconditionFailed) as raised:
        paired.update_entry(UUID, title="x", if_match=TAG)

    assert isinstance(raised.value, RouteRefused), "so a caller catching every refusal still does"
    assert raised.value.status == 412
    assert raised.value.error == "precondition failed"
    assert len(gate.requests) == 1


def test_the_generic_calls_carry_a_condition_too(gate: FakeGate, paired: GateClient) -> None:
    conditions = tagging(gate, GROUP, TAG)

    paired.get(f"/groups/{UUID}", if_match="*")
    assert paired.head(f"/groups/{UUID}", if_match=TAG) == TAG, "a head answers with the tag"
    paired.send("PUT", f"/groups/{UUID}", {"Notes": "x"}, if_match=f"{TAG},\t{NEXT}")

    assert conditions == ["*", TAG, f"{TAG},\t{NEXT}"], "a tab between tags is a list's own space"


def test_a_head_whose_condition_does_not_hold_is_refused_with_no_word(
    gate: FakeGate, paired: GateClient
) -> None:
    # A head carries no body, so the refusal is the status alone.
    tagging(gate, {"error": "precondition failed"}, None, status=412)

    with pytest.raises(PreconditionFailed) as raised:
        paired.head(f"/entries/{UUID}", if_match=TAG)

    assert raised.value.error == ""


@pytest.mark.parametrize("tag", ["", "  ", "\t", '"a"\r\nX-Invented: 1', '"\x00"', '"é"'])
def test_a_condition_that_could_not_be_one_header_line_is_refused_before_anything_is_dialed(
    gate: FakeGate, paired: GateClient, tag: str
) -> None:
    # A tag is whatever came back from somewhere, and a line break in it would be a second
    # header, or the whole head, written by whoever chose the tag. Refused before a connection
    # is made, which the gate would see as a name in its handshake.
    tagging(gate, {"ok": True}, None)

    with pytest.raises(ProtocolError, match="not a tag"):
        paired.update_entry(UUID, title="x", if_match=tag)

    assert gate.names == [], "nothing was dialed"
    assert gate.requests == []


@pytest.mark.parametrize(
    "tag",
    [
        TAG.strip('"'),
        f"W/{TAG}",
        f"W/{TAG}, W/{NEXT}",
        f"{TAG} {NEXT}",
        f"{TAG}x",
        '"a"b"',
        '"a',
        '"a b"',
        ",",
        "W/",
    ],
    ids=[
        "no quotes",
        "weak",
        "weak alone",
        "no comma",
        "after the quote",
        "a quote inside",
        "no closing quote",
        "a space inside",
        "only a comma",
        "only the mark of a weak tag",
    ],
)
def test_a_condition_the_gate_could_not_match_is_refused_before_anything_is_dialed(
    gate: FakeGate, paired: GateClient, tag: str
) -> None:
    # The gate answers each with the `412` a node that changed gets, so a tag pasted without its
    # quotes was refused as a node that moved on, read again, and sent again the same way.
    tagging(gate, {"ok": True}, None)

    with pytest.raises(ProtocolError, match="in quotes"):
        paired.update_entry(UUID, title="x", if_match=tag)

    assert gate.names == [], "nothing was dialed"


@pytest.mark.parametrize(
    "tag",
    ['"a,b"', f" , {TAG} ,", f"W/{TAG}, {NEXT}", '"!"', " * "],
    ids=["a comma inside", "empty elements", "weak beside strong", "one character", "any"],
)
def test_a_condition_the_gate_can_read_is_sent_as_given(
    gate: FakeGate, paired: GateClient, tag: str
) -> None:
    conditions = tagging(gate, {"ok": True}, None)

    paired.update_entry(UUID, title="x", if_match=tag)

    assert conditions == [tag.strip(" \t")], "sent exactly, as the gate trims what it reads"
