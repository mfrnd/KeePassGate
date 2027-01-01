"""The commands that reach a database, which are a few lines over the library and stay that way."""

from __future__ import annotations

import base64
import codecs
import io
import itertools
import json
import os
import re
import stat
import sys
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

import pytest

from pykeepassgate import api, cli, create_key, transport
from pykeepassgate import client as client_module
from pykeepassgate import credentials as credentials_module
from pykeepassgate.testing import (
    FakeGate,
    already_created,
    granted,
    identified,
    no_attachment,
    no_field,
    no_icon,
    written,
)
from test_cli_output import commands
from test_credentials import linked
from test_reference import BUILT_IN_ICON

UUID = "7b1c" * 8


@pytest.fixture
def kept(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> Path:
    """A paired identity on disk, pointed at this gate."""
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    return tmp_path / "kept"


def answering(gate: FakeGate, body: dict[str, Any]) -> None:
    """Answer every request with this."""
    gate.handler = lambda path, sent, client: (200, json.dumps(body))


def given(rest: dict[str, Any]) -> dict[str, Any]:
    """The settings a command passed on that are not the library's own defaults.

    Less the key password every command offers: always a callable, which asks at a terminal only
    if the key is encrypted.
    """
    rest = dict(rest)
    password = rest.pop("key_password")
    assert callable(password), "the key password is offered by every command"
    if rest["max_response_kilobytes"] == api.MAX_RESPONSE_KILOBYTES:
        del rest["max_response_kilobytes"]

    return rest


def test_whoami_prints_every_member_of_the_identity_the_gate_answers(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # The command prints what holds now. If a profile has been removed since, that is not what
    # pairing or the last renewal stored.
    answering(
        gate,
        {
            "subject": "CN=agent-invented",
            "clientKey": "3a" * 32,
            "admissionKey": "5f" * 32,
            "expires": "2027-02-03T04:05:06Z",
            "profiles": ["reader", "writer"],
            "removedProfiles": [],
        },
    )

    assert cli.main(["whoami", "--directory", str(kept)]) == 0

    assert gate.requests == [("GET", "/gate/whoami")]
    assert capsys.readouterr().out.splitlines() == [
        "subject:          CN=agent-invented",
        f"client key:       {'3a' * 32}",
        f"admission key:    {'5f' * 32}",
        "expires:          2027-02-03T04:05:06Z",
        "profiles:         reader, writer",
        "removed profiles: none",
    ]


def test_whoami_names_a_profile_the_database_no_longer_holds(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # As the stand-in gate answers it, which is what the plugin answers.
    gate.handler = lambda path, sent, client: identified(
        "CN=agent-invented",
        "5f" * 32,
        datetime(2027, 2, 3, 4, 5, 6, tzinfo=UTC),
        [],
        ["reader"],
        client_key="3a" * 32,
    )

    assert cli.main(["whoami", "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out.splitlines()
    assert "profiles:         none" in printed
    assert printed[-1] == "removed profiles: reader"


@pytest.mark.parametrize(
    ("node", "path"),
    [
        (["--group", "root"], "/groups/root/access"),
        (["--entry", UUID], f"/entries/{UUID}/access"),
    ],
    ids=["a group", "an entry"],
)
def test_access_prints_a_rule_for_each_profile(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    node: list[str],
    path: str,
) -> None:
    answering(gate, {"grants": {"reader": ".R...L.P", "nobody": "........"}, "sealed": False})

    assert cli.main(["access", *node, "--directory", str(kept)]) == 0

    assert gate.requests == [("GET", path)]
    assert capsys.readouterr().out.splitlines() == [
        ".R...L.P  reader",
        "........  nobody",
        "not sealed",
    ]


def test_access_prints_a_node_that_refuses_what_it_does_not_name_as_sealed(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A line of its own after the masks, since it is the node's and no profile's.
    gate.handler = lambda path, sent, client: granted({"reader": ".R...L.."}, sealed=True)

    assert cli.main(["access", "--group", "root", "--directory", str(kept)]) == 0

    assert capsys.readouterr().out.splitlines() == [".R...L..  reader", "sealed"]


def test_access_asks_about_one_node_and_needs_to_be_told_which(kept: Path, gate: FakeGate) -> None:
    for wrong in ([], ["--group", "root", "--entry", UUID]):
        with pytest.raises(SystemExit) as raised:
            cli.main(["access", *wrong, "--directory", str(kept)])

        assert raised.value.code == 2

    assert gate.requests == []


def test_groups_are_printed_one_to_a_line(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(gate, {"groups": [{"uuid": UUID, "name": "Fictitious", "parent": None}]})

    assert cli.main(["groups", "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out
    assert UUID in printed
    assert "Fictitious" in printed


#: Every command that opens a client, each with the least command line it takes. `FILE` stands for
#: a file that is there.
CONNECTING = {
    "renew": [],
    "revoke": [],
    "status": [],
    "whoami": [],
    "access": ["--group", UUID],
    "groups": [],
    "group": [UUID],
    "add-group": ["--name", "x"],
    "update-group": [UUID, "--name", "x"],
    "remove-group": [UUID],
    "entries": [],
    "show": [UUID],
    "add": [],
    "update": [UUID, "--title", "x"],
    "remove": [UUID],
    "fields": [UUID],
    "field": [UUID, "Title"],
    "add-field": [UUID, "x", "--value", "x"],
    "update-field": [UUID, "x", "--value", "x"],
    "strip-field": [UUID, "x"],
    "attachments": [UUID],
    "fetch": [UUID, "x", "--to", "x"],
    "add-attachment": [UUID, "x", "--from", "FILE"],
    "update-attachment": [UUID, "x", "--from", "FILE"],
    "strip-attachment": [UUID, "x"],
    "head status": [],
    "head whoami": [],
    "head groups": [],
    "head group": [UUID],
    "head entries": [],
    "head entry": [UUID],
    "head fields": [UUID],
    "head field": [UUID, "x"],
    "head attachments": [UUID],
    "head attachment": [UUID, "x"],
    "head access": ["--group", UUID],
}


def test_every_command_that_connects_is_among_them() -> None:
    dialing = {
        name
        for name, command in commands().items()
        if any("--host" in action.option_strings for action in command._actions)
    }

    assert set(CONNECTING) == dialing - {"pair"}


@pytest.mark.parametrize("command", CONNECTING)
def test_the_connection_options_of_every_command_reach_the_client(
    kept: Path, tmp_path: Path, monkeypatch: pytest.MonkeyPatch, command: str
) -> None:
    # An option a command takes and does not hand on parses, and changes nothing without a word.
    # The stand-in ends the command where its client is opened, as a refusal.
    asked: dict[str, Any] = {}

    def watching(directory: Path, **rest: Any) -> Any:
        asked.update(rest, directory=directory)
        raise api.TransportError("nothing is asked of a gate here")

    monkeypatch.setattr(api.GateClient, "open", watching)
    monkeypatch.setattr("sys.stdin", _Line(""))
    (tmp_path / "file").write_bytes(b"x")
    arguments = [str(tmp_path / "file") if one == "FILE" else one for one in CONNECTING[command]]
    options = {
        "--directory": str(kept),
        "--host": "127.0.0.2",
        "--connection-timeout": "7",
        "--retry-busy-timeout": "8",
        "--retry-locked-timeout": "9",
        "--retry-undecided-timeout": "10",
    }

    assert cli.main([*command.split(), *arguments, *itertools.chain(*options.items())]) == 1

    with pytest.raises(api.StorageError, match="only at a terminal"):
        asked.pop("key_password")()
    asked.pop("max_response_kilobytes")
    assert asked == {
        "directory": kept,
        "host": "127.0.0.2",
        "connection_timeout": 7.0,
        "retry_busy_timeout": 8.0,
        "retry_locked_timeout": 9.0,
        "retry_undecided_timeout": 10.0,
    }


@pytest.mark.parametrize(
    "command",
    [
        ["pair"],
        ["access"],
        ["add-group"],
        ["fetch", UUID, "x"],
        ["add-attachment", UUID, "x"],
        ["update-attachment", UUID, "x"],
    ],
    ids=lambda command: str(command[0]),
)
def test_a_command_missing_what_it_needs_is_an_argument_error(
    command: list[str], gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main([*command, "--directory", str(kept)])

    assert raised.value.code == 2
    assert "required" in capsys.readouterr().err
    assert gate.names == []


@pytest.mark.parametrize("profile", ["default", "work"])
def test_an_identity_is_opened_by_its_profile(
    gate: FakeGate, bundle: dict[str, Any], tmp_path: Path, monkeypatch: pytest.MonkeyPatch,
    profile: str,
) -> None:
    # The usual place on each platform: cspell:ignore LOCALAPPDATA
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setenv("XDG_CONFIG_HOME", str(tmp_path))
    where = api.default_directory(profile)
    credentials_module.save(where, gate.port, bundle)
    answering(gate, {"ok": True})
    named = [] if profile == "default" else ["--profile", profile]

    opened = api.GateClient.open() if profile == "default" else api.GateClient.open(profile=profile)
    assert opened.credentials.directory == where
    assert cli.main(["identity", *named]) == 0
    assert cli.main(["remove", UUID, *named]) == 0
    assert cli.main(["revoke", *named]) == 0
    assert not (where / credentials_module.IDENTITY_FILE).exists()


def test_groups_under_one_group_walks_a_level(gate: FakeGate, kept: Path) -> None:
    answering(gate, {"groups": []})

    assert cli.main(["groups", "--under", UUID, "--directory", str(kept)]) == 0
    assert gate.requests[-1] == ("GET", f"/groups/{UUID}/groups")


@pytest.mark.parametrize(
    "command",
    [
        ["groups", "--under", ""],
        ["entries", "--group", ""],
        ["access", "--entry", ""],
        ["show", ""],
        ["field", UUID, ""],
        ["field", UUID, "caf\udce9"],
        ["fetch", "\udcff", "key.pem", "--to", "x"],
    ],
    ids=[
        "an empty group to walk",
        "an empty group to list",
        "an empty entry to ask about",
        "an empty entry to read",
        "an empty field name",
        "a field name that is not UTF-8",
        "an entry that is not UTF-8",
    ],
)
def test_an_argument_that_names_nothing_is_refused_before_anything_is_dialed(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], command: list[str]
) -> None:
    # An empty `--under` from a variable nobody set listed the whole database, which is another
    # question and another grant, and a lone surrogate from argv that was not UTF-8 left `main`
    # as a traceback. Each is an argument that cannot work, exit 2.
    with pytest.raises(SystemExit) as exited:
        cli.main([*command, "--directory", str(kept)])

    refused = capsys.readouterr().err
    assert exited.value.code == 2
    assert "names nothing" in refused or "never empty" in refused
    assert gate.names == [], "nothing was dialed"


def test_entries_are_printed_and_can_be_scoped(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(
        gate,
        {
            "entries": [
                {"uuid": UUID, "group": "g", "title": "an invented service", "url": ""}
            ],
            "count": 1,
        },
    )

    assert cli.main(["entries", "--directory", str(kept)]) == 0
    assert "an invented service" in capsys.readouterr().out
    assert gate.requests[-1] == ("GET", "/entries")

    assert cli.main(["entries", "--group", UUID, "--directory", str(kept)]) == 0
    assert gate.requests[-1] == ("GET", f"/groups/{UUID}/entries")


def test_a_title_the_rule_withholds_is_listed_as_withheld(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A protected title comes back `null` when the rule lacks `P`, and the word "None" in its
    # place would read as a title somebody gave the entry.
    answering(
        gate,
        {"entries": [{"uuid": UUID, "group": "g", "title": None, "url": None}], "count": 1},
    )

    assert cli.main(["entries", "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out
    assert f"{UUID}  (withheld)" in printed
    assert "None" not in printed


def test_show_prints_every_string_and_marks_the_protected_strings(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(
        gate,
        {
            "uuid": UUID,
            "group": "g",
            "fields": {"Title": "an invented service", "Password": "not-a-real-password"},
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    assert cli.main(["show", UUID, "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out
    assert "not-a-real-password (protected)" in printed
    assert "an invented service" in printed


def test_show_marks_a_value_the_rule_withholds_as_withheld(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # The module docstring's promise for a rule without `P`. Printed as it arrives, the `null`
    # would be the word "None" where a password goes, which reads like one chosen badly.
    answering(
        gate,
        {
            "uuid": UUID,
            "group": "g",
            "fields": {"Title": "an invented service", "Password": None},
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    assert cli.main(["show", UUID, "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out
    assert "Password: (withheld) (protected)" in printed
    assert "None" not in printed


#: An entry whose password is another's, by reference, and the other entry, as the gate reads each.
BORROWING = "A1" * 16
LENDING = "B2" * 16
READS: dict[str, dict[str, Any]] = {
    BORROWING: {
        "uuid": BORROWING,
        "group": "g",
        "fields": {
            "Title": "an invented service",
            "Password": "{REF:P@I:" + LENDING + "}",
            "Notes": None,
        },
        "protected": ["Password", "Notes"],
        "expires": None,
        **BUILT_IN_ICON,
    },
    LENDING: {
        "uuid": LENDING,
        "group": "g",
        "fields": {"Title": "an invented vault", "Password": "not-a-real-password"},
        "protected": ["Password"],
        "expires": None,
        **BUILT_IN_ICON,
    },
}


def lending(gate: FakeGate) -> None:
    """Answer a read of either entry above, and `404` for anything else."""

    def answer(path: str, sent: str, client: bytes | None) -> tuple[int, str]:
        found = READS.get(path.rsplit("/", 1)[-1])
        if found is None:
            return 404, json.dumps({"error": "no such route"})

        return 200, json.dumps(found)

    gate.handler = answer


def test_show_prints_a_reference_as_stored_unless_told_to_follow_it(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    lending(gate)

    assert cli.main(["show", BORROWING, "--directory", str(kept)]) == 0
    assert f"Password: {{REF:P@I:{LENDING}}} (protected)" in capsys.readouterr().out.splitlines()
    assert gate.requests == [("GET", f"/entries/{BORROWING}")], "nothing else is read"

    assert cli.main(["show", BORROWING, "--resolve", "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out.splitlines()
    assert "Password: not-a-real-password (protected)" in printed
    assert "Notes: (withheld) (protected)" in printed, "a withheld value is still not a value"
    assert gate.requests[-1] == ("GET", f"/entries/{LENDING}"), "the other entry, by its own read"


@pytest.mark.parametrize("output", ["plain", "json"])
def test_show_marks_a_string_a_protected_value_was_resolved_into_as_protected(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], output: str
) -> None:
    # A password borrowed into a URL is a password still: printed unmarked, and left out of what
    # `-o json` names protected, an operator or a program redacting by that list showed it.
    url = "https://u:{REF:P@I:" + LENDING + "}@host.example"
    fields = {"Title": "{REF:T@I:" + LENDING + "}", "URL": url}
    borrowing = {**READS[BORROWING], "fields": fields, "protected": []}
    reads = {BORROWING: borrowing, LENDING: READS[LENDING]}

    def answer(path: str, sent: str, client: bytes | None) -> tuple[int, str]:
        return 200, json.dumps(reads[path.rsplit("/", 1)[-1]])

    gate.handler = answer

    code = cli.main(["show", BORROWING, "--resolve", "--directory", str(kept), "-o", output])

    assert code == 0
    out = capsys.readouterr().out
    if output == "json":
        shown = json.loads(out)
        assert shown["fields"]["URL"] == "https://u:not-a-real-password@host.example"
        assert shown["protected"] == ["URL"]
    else:
        assert "URL: https://u:not-a-real-password@host.example (protected)" in out.splitlines()
        assert "Title: an invented vault" in out.splitlines(), "a title borrowed is no password"

    # Both strings name the other entry, which is read once for the two of them.
    assert gate.requests == [("GET", f"/entries/{BORROWING}"), ("GET", f"/entries/{LENDING}")]


def test_show_prints_nothing_when_a_value_cannot_be_resolved(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Half an entry would read as a whole one, so a refusal fails the command before a line.
    searching = {**READS[BORROWING], "fields": {"Title": "{REF:T@T:an invented vault}"}}
    gate.handler = lambda path, sent, client: (200, json.dumps(searching))

    assert cli.main(["show", BORROWING, "--resolve", "--directory", str(kept)]) == cli.FAILED

    captured = capsys.readouterr()
    assert captured.out == ""
    assert captured.err.startswith("Unresolved: ")


def test_add_prints_what_addresses_the_new_entry(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(gate, {"uuid": UUID})

    assert cli.main(["add", "--title", "an invented service", "--directory", str(kept)]) == 0

    assert capsys.readouterr().out.strip() == UUID
    assert gate.requests[-1] == ("POST", "/groups/root/entries")


def _making(gate: FakeGate) -> list[str]:
    """Answer a create as the plugin answers a create, keeping each create key sent.

    The first try of a key is the entry made under the identifier it gives, from the client key
    the `bundle` fixture hands over, and every try after is `409 already created`.
    """
    keys: list[str] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        key = json.loads(body)["createKey"]
        if key in keys:
            keys.append(key)
            return already_created()

        keys.append(key)
        return written(uuid=create_key.entry_uuid("c1" * 32, key))

    gate.handler = answer
    return keys


def test_add_sends_the_create_key_it_is_given_and_prints_the_identifier_it_gives(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    keys = _making(gate)

    given = ["--create-key", "0f1e2d3c", "--directory", str(kept)]
    assert cli.main(["add", "--title", "x", *given]) == 0

    assert keys == ["0f1e2d3c"]
    assert capsys.readouterr().out.strip() == create_key.entry_uuid("c1" * 32, "0f1e2d3c")


def test_add_sends_its_create_again_when_the_answer_is_lost(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    # The library's repeats, which the command line takes as they are: one entry, and its
    # identifier printed as a `201` would have it printed.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    keys = _making(gate)
    gate.lose_answers = 1

    assert cli.main(["add", "--title", "x", "--directory", str(kept)]) == 0

    assert len(keys) == 2 and keys[0] == keys[1]
    assert capsys.readouterr().out.strip() == create_key.entry_uuid("c1" * 32, keys[0])
    assert waited == [transport.FALLBACK_RETRY_AFTER]


def test_add_whose_create_is_left_uncertain_exits_3_with_how_to_settle_it(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    # A line each for the key and the identifier, so that a script reads them by name, and no
    # value of the entry anywhere, since standard error is what a log keeps. The same `add`
    # given the key printed settles it, and `UuidTaken`, exit 4 with the identifier, is the
    # earlier try having landed.
    keys = _making(gate)
    gate.lose_answers = 100
    monkeypatch.setattr("sys.stdin", _Line("not-a-real-password\n"))

    given = ["--password", "--retry-create-timeout", "0", "--directory", str(kept)]
    assert cli.main(["add", "--title", "an invented entry", *given]) == cli.UNCERTAIN

    captured = capsys.readouterr()
    uuid = create_key.entry_uuid("c1" * 32, keys[0])
    assert captured.out == ""
    assert captured.err.splitlines()[0].startswith("CreateUncertain: ")
    assert f"run the same add again with --create-key {keys[0]}" in captured.err
    assert "create_key" not in captured.err and "create_entry" not in captured.err
    assert captured.err.splitlines()[1:] == [f"create key: {keys[0]}", f"uuid: {uuid}"]
    assert "not-a-real-password" not in captured.err
    assert "an invented entry" not in captured.err

    gate.lose_answers = 0
    settling = ["--create-key", keys[0], "--directory", str(kept)]
    assert cli.main(["add", "--title", "an invented entry", *settling]) == cli.TAKEN

    captured = capsys.readouterr()
    assert captured.out == ""
    assert captured.err.splitlines()[0].startswith("UuidTaken: ")
    assert "run add again without --create-key" in captured.err
    assert "create_entry" not in captured.err
    assert captured.err.splitlines()[1:] == [f"uuid: {uuid}"]
    assert keys == [keys[0]] * 2


def test_add_finding_its_identifier_taken_exits_4_whether_or_not_it_was_given_a_key(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # The first try answered `already created`: taken, and nothing more is claimed, since only
    # the script knows whether it used the key before.
    sent: list[str] = []

    def taken(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body)["createKey"])
        return already_created()

    gate.handler = taken

    for given in ([], ["--create-key", "0f1e2d3c"]):
        assert cli.main(["add", "--title", "x", *given, "--directory", str(kept)]) == cli.TAKEN

        lines = capsys.readouterr().err.splitlines()
        assert lines[0].startswith("UuidTaken: ")
        assert lines[1:] == [f"uuid: {create_key.entry_uuid('c1' * 32, sent[-1])}"]

    assert sent[1] == "0f1e2d3c" and sent[0] != sent[1]


def test_a_settling_add_whose_answer_is_lost_and_then_finds_it_taken_exits_0(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    # The settle's own first try may have landed, so the repeat finding the identifier taken is
    # that try having made the entry, as the library returns it: the identifier, and exit 0.
    monkeypatch.setattr(transport, "pause", lambda seconds: None)
    keys = _making(gate)
    gate.handler("/groups/root/entries", json.dumps({"createKey": "0f1e2d3c"}), None)
    gate.lose_answers = 1

    given = ["--create-key", "0f1e2d3c", "--directory", str(kept)]
    assert cli.main(["add", "--title", "x", *given]) == 0

    assert capsys.readouterr().out.strip() == create_key.entry_uuid("c1" * 32, "0f1e2d3c")
    assert keys == ["0f1e2d3c"] * 3


def test_ctrl_c_while_add_sends_its_create_prints_how_to_settle_it(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    # Pressed during the wait after a lost answer, when the entry may already be made: the
    # line any Ctrl+C prints, and then the two an uncertain create prints, exit 130.
    def interrupted(seconds: float) -> None:
        raise KeyboardInterrupt

    monkeypatch.setattr(transport, "pause", interrupted)
    keys = _making(gate)
    gate.lose_answers = 1

    assert cli.main(["add", "--title", "x", "--directory", str(kept)]) == cli.INTERRUPTED

    captured = capsys.readouterr()
    uuid = create_key.entry_uuid("c1" * 32, keys[0])
    assert captured.out == ""
    assert captured.err.splitlines() == ["interrupted", f"create key: {keys[0]}", f"uuid: {uuid}"]
    assert keys == [keys[0]]


@pytest.mark.parametrize("given", ["", "a" * 513], ids=["empty", "longer than the gate takes"])
def test_add_given_a_create_key_that_cannot_be_sent_exits_2_with_nothing_sent(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], given: str
) -> None:
    assert cli.main(["add", "--title", "x", "--create-key", given, "--directory", str(kept)]) == 2

    assert gate.requests == []
    assert capsys.readouterr().err.startswith("--create-key: ")


def test_add_makes_the_entry_with_the_custom_fields_it_is_given(
    gate: FakeGate, kept: Path
) -> None:
    # One request, the fields in it: the name ends at the first `=`, so a value may hold an `=`,
    # and nothing after it is an empty value rather than none.
    sent = _created(gate)

    assert (
        cli.main(
            [
                "add",
                "--title",
                "x",
                "--field",
                "region=invented-region",
                "--field",
                "query=a=b",
                "--field",
                "left open=",
                "--protected-field",
                "api key=not-a-real-key",
                "--directory",
                str(kept),
            ]
        )
        == 0
    )

    assert gate.requests == [("POST", "/groups/root/entries")]
    assert sent == [
        {
            "Title": "x",
            "fields": {
                "region": {"value": "invented-region"},
                "query": {"value": "a=b"},
                "left open": {"value": ""},
                "api key": {"value": "not-a-real-key", "protected": "true"},
            },
        }
    ]


@pytest.mark.parametrize(
    ("option", "given"),
    [
        ("--field", "not-a-real-secret"),
        ("--field", "=not-a-real-secret"),
        ("--protected-field", "=not-a-real-secret"),
    ],
    ids=["no equals sign", "no name", "a protected field with no name"],
)
def test_a_custom_field_add_cannot_read_is_refused_as_an_argument(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], option: str, given: str
) -> None:
    # Named by its option and never by its text: text with no `=` may be a value given by
    # mistake, and stderr is what a log keeps.
    with pytest.raises(SystemExit) as raised:
        cli.main(["add", "--title", "x", option, given, "--directory", str(kept)])

    assert raised.value.code == 2
    assert gate.requests == []
    refused = capsys.readouterr().err
    assert f"argument {option}" in refused
    assert "not-a-real-secret" not in refused


@pytest.mark.parametrize(
    "given",
    [
        ["--field", "region=a", "--protected-field", "region=b"],
        ["--field", "region=a", "--field", "region=b"],
    ],
    ids=["protected and not", "twice"],
)
def test_add_refuses_a_custom_field_named_twice_before_anything_is_sent(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], given: list[str]
) -> None:
    # Either value kept would make an entry other than the entry asked for.
    assert cli.main(["add", "--title", "x", *given, "--directory", str(kept)]) == 2

    assert gate.requests == []
    assert "names one field twice" in capsys.readouterr().err


def test_a_protected_field_given_as_its_name_alone_is_read_rather_than_argued(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Piped in, as `--password` is, and beside a protected value given on the command line, which
    # is how several go in one command: the two forms mix.
    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", _Line("  not-a-real-key \n"))

    given = ["--protected-field", "api key", "--protected-field", "token=not-a-real-token"]
    assert cli.main(["add", "--title", "x", *given, "--directory", str(kept)]) == 0

    assert sent == [
        {
            "Title": "x",
            "fields": {
                "token": {"value": "not-a-real-token", "protected": "true"},
                "api key": {"value": "  not-a-real-key ", "protected": "true"},
            },
        }
    ]


def test_at_a_terminal_each_value_to_read_is_asked_for_in_turn(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A terminal holds as many values as a person types, so the password and every protected
    # field given as its name alone are each asked for, the password first.
    sent = _created(gate)
    prompts: list[str] = []

    def typed(
        prompt: str = "Password: ", stream: object = None, *, echo_char: str | None = None
    ) -> str:
        assert echo_char == "*"
        prompts.append(prompt)
        return f"not-a-real-value-{len(prompts)}"

    monkeypatch.setattr("sys.stdin", _Terminal())
    monkeypatch.setattr("getpass.getpass", typed)

    given = ["--password", "--protected-field", "api key", "--protected-field", "token"]
    assert cli.main(["add", "--title", "x", *given, "--directory", str(kept)]) == 0

    assert prompts == [
        "Password for the new entry: ",
        "Value of the protected field api key: ",
        "Value of the protected field token: ",
    ]
    assert sent[-1]["Password"] == "not-a-real-value-1"
    assert sent[-1]["fields"] == {
        "api key": {"value": "not-a-real-value-2", "protected": "true"},
        "token": {"value": "not-a-real-value-3", "protected": "true"},
    }


class _Unread:
    """Standard input that is no terminal and that nothing may read."""

    def isatty(self) -> bool:
        return False

    def readline(self) -> str:
        raise AssertionError("standard input was read for a command refused before anything ran")


@pytest.mark.parametrize(
    "given",
    [
        ["--password", "--protected-field", "api key"],
        ["--protected-field", "api key", "--protected-field", "token"],
    ],
    ids=["the password and a field", "two fields"],
)
def test_without_a_terminal_a_second_value_to_read_is_refused_before_anything_is_sent(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    monkeypatch: pytest.MonkeyPatch,
    given: list[str],
) -> None:
    # Standard input holds one value, so a second could be refused only after the first had been
    # read. Refused by option, with nothing read and nothing dialed.
    monkeypatch.setattr("sys.stdin", _Unread())

    assert cli.main(["add", "--title", "x", *given, "--directory", str(kept)]) == 2

    assert gate.requests == []
    refused = capsys.readouterr().err
    assert "--password" in refused
    assert "--protected-field" in refused


def test_a_name_given_twice_across_the_two_forms_is_refused_before_anything_is_read(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The name is refused before the value a name alone asks for is read, so nothing is taken
    # from standard input for an entry that is never made.
    monkeypatch.setattr("sys.stdin", _Unread())

    given = ["--field", "a=not-a-real-value", "--protected-field", "a"]
    assert cli.main(["add", "--title", "x", *given, "--directory", str(kept)]) == 2

    assert gate.requests == []
    assert "names one field twice" in capsys.readouterr().err


def test_a_password_keeps_the_spaces_around_it(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Read rather than argued, since an argument is in the process list, where anything running as
    # this user can read it. Only the line's own ending is taken off. The invitation is stripped,
    # being one spelling of thirty-two bytes, and a password is whatever was typed, spaces
    # included: trimmed, it is stored as something that no longer matches what the service holds,
    # and nothing explains why.
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 200, json.dumps({"uuid": UUID})

    gate.handler = answer
    monkeypatch.setattr("sys.stdin", _Line("  not a real password \t\n"))

    assert cli.main(["add", "--title", "x", "--password", "--directory", str(kept)]) == 0
    assert sent[-1]["Password"] == "  not a real password \t"


@pytest.mark.parametrize(
    "piped",
    ["äöü\n".encode(), codecs.BOM_UTF8 + "äöü\n".encode()],
    ids=["utf-8", "utf-8 behind the mark Windows PowerShell writes"],
)
def test_a_value_piped_in_is_read_as_utf8_whatever_the_code_page(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch, piped: bytes
) -> None:
    # A pipe on Windows is a stream in the code page, cp1252 here, so each letter sent as UTF-8
    # arrived as two others and was stored so, exit 0.
    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", io.TextIOWrapper(io.BytesIO(piped), encoding="cp1252"))

    assert cli.main(["add", "--title", "x", "--password", "--directory", str(kept)]) == 0
    assert sent[-1]["Password"] == "äöü"


def test_a_value_piped_in_that_is_not_utf8_is_refused_before_anything_is_sent(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    # The byte cp1252 writes for a letter UTF-8 writes in two: stored as it was decoded, it
    # would be some other text, which nothing would show until the password failed somewhere.
    sent = _created(gate)
    stdin = io.TextIOWrapper(io.BytesIO(bytes([0xE4, 0x0A])), encoding="cp1252")
    monkeypatch.setattr("sys.stdin", stdin)

    assert cli.main(["add", "--title", "x", "--password", "--directory", str(kept)]) == 2
    assert "not UTF-8" in capsys.readouterr().err
    assert sent == []


def test_a_value_piped_in_that_the_named_encoding_cannot_read_is_refused_by_that_name(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    # `PYTHONIOENCODING` chose the encoding, so the refusal names that encoding rather than UTF-8.
    monkeypatch.setenv("PYTHONIOENCODING", "ascii")
    sent = _created(gate)
    stdin = io.TextIOWrapper(io.BytesIO("ä\n".encode()), encoding="ascii")
    monkeypatch.setattr("sys.stdin", stdin)

    assert cli.main(["add", "--title", "x", "--password", "--directory", str(kept)]) == 2
    assert "standard input is not ASCII" in capsys.readouterr().err
    assert sent == []


@pytest.mark.parametrize("newline", [None, "\n"], ids=["as on Windows", "as elsewhere"])
@pytest.mark.parametrize(
    "command",
    [
        (["add", "--title", "x", "--password"], "Password"),
        (["update", UUID, "--password"], "Password"),
        (["add-field", UUID, "Token"], "value"),
        (["update-field", UUID, "Token"], "value"),
    ],
    ids=["add", "update", "add-field", "update-field"],
)
def test_a_line_a_windows_program_wrote_is_read_without_its_carriage_return(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    newline: str | None,
    command: tuple[list[str], str],
) -> None:
    # Python reads standard input with universal newlines on Windows alone, so elsewhere a line
    # ending in a carriage return and a line feed kept the carriage return, and was stored with
    # it: every later use of the password failed, and on the same machine nothing looked amiss.
    arguments, member = command
    sent = _created(gate)
    piped = io.TextIOWrapper(io.BytesIO(b"rotated\r\n"), encoding="utf-8", newline=newline)
    monkeypatch.setattr("sys.stdin", piped)

    assert cli.main([*arguments, "--directory", str(kept)]) == 0
    assert sent[-1][member] == "rotated"


@pytest.mark.parametrize(
    "piped",
    [
        "-----BEGIN OPENSSH PRIVATE KEY-----\ninvented\n-----END OPENSSH PRIVATE KEY-----\n",
        "rotated\n\n",
        "rotated\r\nmore",
    ],
    ids=["a key over three lines", "a blank line after it", "more after a carriage return"],
)
def test_input_holding_more_than_a_line_is_refused_rather_than_cut_to_its_first(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    piped: str,
) -> None:
    # A key piped in was stored as its `BEGIN` line, reported done with exit 0, and found useless
    # only when something tried it.
    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", io.StringIO(piped))

    assert cli.main(["add-field", UUID, "Deploy key", "--directory", str(kept)]) == 2
    assert "more than a line" in capsys.readouterr().err
    assert sent == []
    assert gate.requests == []


def test_a_line_with_no_line_ending_is_read_without_waiting_for_more(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Input that ends inside its only line has nothing after it to ask about.
    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", io.StringIO("rotated"))

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 0
    assert sent[-1]["Password"] == "rotated"


@pytest.mark.parametrize(
    "command",
    [
        ["add", "--title", "x", "--password"],
        ["update", UUID, "--password"],
        ["add-field", UUID, "Token"],
        ["update-field", UUID, "Token"],
    ],
    ids=["add", "update", "add-field", "update-field"],
)
def test_input_that_ended_before_a_line_is_refused_rather_than_sent_empty(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    command: list[str],
) -> None:
    # A producer that printed nothing, a closed standard input, `< /dev/null`: each was sent as
    # an empty value and reported done, exit 0, which reads exactly like a password cleared on
    # purpose.
    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", _Line(""))

    assert cli.main([*command, "--directory", str(kept)]) == 2
    assert "ended before a line was read" in capsys.readouterr().err
    assert sent == []
    assert gate.requests == []


def test_an_empty_line_is_the_empty_value_it_was_sent_as(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", _Line("\n"))

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 0
    assert sent[-1]["Password"] == ""


def test_input_that_ended_at_the_prompt_is_refused_rather_than_sent_empty(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    def ended(prompt: str = "", stream: object = None, *, echo_char: str | None = None) -> str:
        raise EOFError

    sent = _created(gate)
    monkeypatch.setattr("sys.stdin", _Terminal())
    monkeypatch.setattr("getpass.getpass", ended)

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 2
    assert "ended before a line was read" in capsys.readouterr().err
    assert sent == []


def test_an_interrupt_at_a_prompt_is_reported_on_a_line_of_its_own(
    kept: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    def interrupted(prompt: str = "", *, echo_char: str | None = None) -> str:
        print(prompt, end="", file=sys.stderr)
        raise KeyboardInterrupt

    monkeypatch.setattr("sys.stdin", _Terminal())
    monkeypatch.setattr(sys.stderr, "isatty", lambda: True)
    monkeypatch.setattr("getpass.getpass", interrupted)

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 130
    assert capsys.readouterr().err.splitlines()[1:] == ["interrupted"]


def _keys(monkeypatch: pytest.MonkeyPatch, line: str, waiting: str = "") -> list[str]:
    """A Windows console at which `line` was typed, with more input waiting behind it.

    Answers with the input still waiting, for a test to look at afterwards.
    """
    # The C runtime's own names: cspell:ignore kbhit getwch
    left = list(waiting)
    monkeypatch.setattr("msvcrt.kbhit", lambda: bool(left))
    monkeypatch.setattr("msvcrt.getwch", lambda: left.pop(0))
    monkeypatch.setattr("sys.stdin", _Terminal())
    monkeypatch.setattr("getpass.getpass", lambda prompt, echo_char: line)
    return left


@pytest.mark.skipif(os.name != "nt", reason="only a Windows console holds the rest of a paste")
@pytest.mark.parametrize(
    ("line", "waiting", "refusal"),
    [
        ("-----BEGIN PRIVATE KEY-----", "MC4CAQ\r-----END\r", "more than a line"),
        ("secret\u00e0K", "", "an arrow or an editing key"),
    ],
    ids=["a paste of several lines", "an arrow key"],
)
def test_a_value_the_person_did_not_mean_is_refused_at_a_windows_prompt(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    line: str,
    waiting: str,
    refusal: str,
) -> None:
    # Stored, each would read as done. The rest of the paste is taken off the console as well,
    # since the shell reads it next and would run it.
    sent = _created(gate)
    left = _keys(monkeypatch, line, waiting)

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 2

    error = capsys.readouterr().err
    assert refusal in error
    assert line not in error
    assert left == []
    assert sent == []


@pytest.mark.skipif(os.name != "nt", reason="only a Windows console hands over halves")
@pytest.mark.parametrize(
    ("line", "waiting", "stored"),
    [("d\u00e0 l\u00e0", "\n", "d\u00e0 l\u00e0"), ("\ud83d\udd11", "", "\U0001f511")],
    ids=["a letter an arrow key begins with", "an emoji in halves"],
)
def test_a_value_typed_at_a_windows_prompt_is_stored_as_meant_and_its_length_reported(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    line: str,
    waiting: str,
    stored: str,
) -> None:
    sent = _created(gate)
    _keys(monkeypatch, line, waiting)

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 0

    assert sent[-1]["Password"] == stored
    assert f"read a line of {len(stored)} characters" in capsys.readouterr().err


def test_remove_prints_the_uuid_of_the_removed_entry(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(gate, {"ok": True})

    assert cli.main(["remove", UUID, "--directory", str(kept)]) == 0
    assert UUID in capsys.readouterr().out
    assert gate.requests[-1] == ("DELETE", f"/entries/{UUID}")


def _created(gate: FakeGate) -> list[dict[str, Any]]:
    """Answer every request as an entry created, keeping each body sent less a create key.

    Every create carries a key, which `add` makes fresh unless `--create-key` is given, so
    the key is held to its shape and taken out, and the rest of the body is what a test compares.
    A request other than a create carries none.
    """
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        made = json.loads(body)
        if path.endswith("/entries"):
            key = made.pop("createKey")
            assert re.fullmatch("[0-9a-f]{32}", key), "a key made fresh"
        sent.append(made)
        return 200, json.dumps({"uuid": UUID})

    gate.handler = answer
    return sent


def _bodies(gate: FakeGate) -> list[dict[str, Any]]:
    """Answer every request as done, keeping each body sent."""
    sent: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 200, json.dumps({"ok": True})

    gate.handler = answer
    return sent


def test_update_writes_what_was_named_and_nothing_else(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    sent = _bodies(gate)

    assert cli.main(["update", UUID, "--title", "renamed", "--directory", str(kept)]) == 0

    assert sent[-1] == {"Title": "renamed"}
    assert gate.requests[-1] == ("PUT", f"/entries/{UUID}")
    assert capsys.readouterr().out.strip() == f"updated {UUID}"


def test_update_reads_a_new_password_rather_than_arguing_it(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    sent = _bodies(gate)
    monkeypatch.setattr("sys.stdin", _Line("  not a real password, rotated\n"))

    assert cli.main(["update", UUID, "--password", "--directory", str(kept)]) == 0

    assert sent[-1] == {"Password": "  not a real password, rotated"}


@pytest.mark.parametrize(
    ("command", "path", "sent"),
    [
        (
            [
                "add", "--group", UUID, "--title", "a", "--username", "b", "--url", "c",
                "--notes", "d",
            ],
            f"/groups/{UUID}/entries",
            {"Title": "a", "UserName": "b", "URL": "c", "Notes": "d"},
        ),
        (
            ["update", UUID, "--username", "b", "--url", "c", "--notes", "d"],
            f"/entries/{UUID}",
            {"UserName": "b", "URL": "c", "Notes": "d"},
        ),
        (["update-group", UUID, "--notes", "d"], f"/groups/{UUID}", {"Notes": "d"}),
    ],
    ids=["add", "update", "update-group"],
)
def test_every_value_a_write_is_given_is_sent(
    gate: FakeGate, kept: Path, command: list[str], path: str, sent: dict[str, str]
) -> None:
    # `add --group` above all: dropped, the entry would be made in the root and reported made.
    bodies = _created(gate)

    assert cli.main([*command, "--directory", str(kept)]) == 0

    body = {name: value for name, value in bodies[-1].items() if name != "createKey"}
    assert (gate.requests[-1][1], body) == (path, sent)


def test_update_takes_an_expiry_off_with_never(gate: FakeGate, kept: Path) -> None:
    sent = _bodies(gate)

    assert cli.main(["update", UUID, "--expires", "never", "--directory", str(kept)]) == 0

    assert sent[-1] == {"expires": ""}


@pytest.mark.parametrize("given", ["auto", "2031-02-03T04:05:06", "tomorrow"])
def test_update_refuses_an_expiry_it_cannot_send_as_an_argument(
    given: str, gate: FakeGate, kept: Path
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main(["update", UUID, "--expires", given, "--directory", str(kept)])

    assert raised.value.code == 2
    assert gate.requests == []


@pytest.mark.parametrize(
    ("given", "sent"),
    [
        (["--icon", "12"], {"icon": "12"}),
        (["--icon-name", "invented icon"], {"iconName": "invented icon"}),
    ],
    ids=["an icon", "a name"],
)
def test_an_icon_or_a_name_alone_is_sent_by_add_and_update(
    gate: FakeGate, kept: Path, given: list[str], sent: dict[str, str]
) -> None:
    bodies = _created(gate)

    assert cli.main(["add", *given, "--directory", str(kept)]) == 0
    assert cli.main(["update", UUID, *given, "--directory", str(kept)]) == 0

    assert bodies == [sent, sent]


@pytest.fixture
def picture(tmp_path: Path) -> Path:
    """A file the command line takes as a picture, whose bytes only the gate would judge."""
    source = tmp_path / "icon.png"
    source.write_bytes(b"an invented picture")
    return source


@pytest.mark.parametrize(
    ("stored", "line"),
    [
        (True, "icon name: stored"),
        (False, "icon name: not stored, since KeePass saves this database as KDBX 4.0"),
    ],
    ids=["stored", "not stored"],
)
def test_a_picture_sent_with_a_name_is_reported_with_whether_the_name_was_stored(
    gate: FakeGate,
    kept: Path,
    picture: Path,
    capsys: pytest.CaptureFixture[str],
    stored: bool,
    line: str,
) -> None:
    # No failure either way, so exit 0. `add` prints it on standard error, since its output is the
    # identifier alone, for a script to read.
    bodies: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        bodies.append(json.loads(body))
        return written(uuid=UUID if path.endswith("/entries") else None, icon_name_stored=stored)

    gate.handler = answer
    given = ["--icon-picture", str(picture), "--icon-name", "invented icon"]
    given += ["--directory", str(kept)]

    assert cli.main(["add", *given]) == 0
    captured = capsys.readouterr()
    assert (captured.out, captured.err) == (f"{UUID}\n", f"{line}\n")

    assert cli.main(["update", UUID, *given]) == 0
    captured = capsys.readouterr()
    assert (captured.out, captured.err) == (f"updated {UUID}\n{line}\n", "")

    for body in bodies:
        assert body["iconName"] == "invented icon"
        assert base64.b64decode(body["iconPicture"]) == picture.read_bytes()


def test_a_picture_sent_without_a_name_reports_nothing_about_one(
    gate: FakeGate, kept: Path, picture: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    bodies = _bodies(gate)

    given = ["--icon-picture", str(picture), "--directory", str(kept)]
    assert cli.main(["update", UUID, *given]) == 0

    assert list(bodies[-1]) == ["iconPicture"]
    assert capsys.readouterr().out == f"updated {UUID}\n"


@pytest.mark.parametrize("command", [["add"], ["update", UUID]], ids=["add", "update"])
@pytest.mark.parametrize("other", ["--icon-name", "--icon-picture"])
def test_an_icon_given_with_another_choice_of_one_is_exit_2_with_nothing_sent(
    gate: FakeGate,
    kept: Path,
    picture: Path,
    capsys: pytest.CaptureFixture[str],
    command: list[str],
    other: str,
) -> None:
    given = ["--icon", "0", other, str(picture), "--directory", str(kept)]

    assert cli.main([*command, *given]) == 2

    assert capsys.readouterr().err.startswith("--icon is given alone")
    assert gate.requests == []


@pytest.mark.parametrize("command", [["add"], ["update", UUID]], ids=["add", "update"])
@pytest.mark.parametrize(
    ("option", "value"),
    [("--icon", value) for value in ("", "69", "-1", "07", "key")] + [("--icon-name", "")],
)
def test_an_icon_or_a_name_that_cannot_be_is_refused_as_an_argument(
    gate: FakeGate, kept: Path, command: list[str], option: str, value: str
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main([*command, option, value, "--directory", str(kept)])

    assert raised.value.code == 2
    assert gate.requests == []


@pytest.mark.parametrize("command", [["add"], ["update", UUID]], ids=["add", "update"])
@pytest.mark.parametrize(
    ("size", "message"),
    [(None, "icon.png"), (0, "1 to 524288 bytes"), (524289, "1 to 524288 bytes")],
    ids=["not there", "empty", "over the limit"],
)
def test_a_picture_that_cannot_be_sent_is_exit_2_with_nothing_sent(
    gate: FakeGate,
    kept: Path,
    tmp_path: Path,
    capsys: pytest.CaptureFixture[str],
    command: list[str],
    size: int | None,
    message: str,
) -> None:
    source = tmp_path / "icon.png"
    if size is not None:
        source.write_bytes(bytes(size))

    given = ["--icon-picture", str(source), "--directory", str(kept)]
    assert cli.main([*command, *given]) == 2

    assert message in capsys.readouterr().err
    assert gate.requests == []


def test_a_picture_of_exactly_the_limit_is_sent_by_the_command(
    gate: FakeGate, kept: Path, picture: Path
) -> None:
    bodies = _bodies(gate)
    picture.write_bytes(bytes(524288))

    given = ["--icon-picture", str(picture), "--directory", str(kept)]
    assert cli.main(["update", UUID, *given]) == 0

    assert len(base64.b64decode(bodies[-1]["iconPicture"])) == 524288


def test_update_with_nothing_to_change_is_refused_before_anything_is_dialed(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A body naming nothing writes nothing, and a command that printed "updated" for it would look
    # to a script exactly like a change that landed.
    assert cli.main(["update", UUID, "--directory", str(kept)]) == 2

    assert "needs something to change" in capsys.readouterr().err
    assert gate.requests == []


def test_attachments_are_listed_with_their_sizes(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(gate, {"attachments": [{"name": "notes.txt", "size": 22}]})

    assert cli.main(["attachments", UUID, "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out
    assert "notes.txt" in printed
    assert "22" in printed


@pytest.mark.parametrize(
    ("command", "answer", "line"),
    [
        (
            ["groups"],
            {"groups": [{"uuid": UUID, "name": "Real\r\x1b[2KForged", "parent": None}]},
            f"{UUID}  Real\\r\\x1b[2KForged",
        ),
        (
            ["entries"],
            {
                "entries": [
                    {"uuid": UUID, "group": "g", "title": "Real\N{LINE SEPARATOR}Forged", "url": ""}
                ],
                "count": 1,
            },
            f"{UUID}  Real\\u2028Forged",
        ),
        (
            ["show", UUID],
            {
                "uuid": UUID,
                "group": "g",
                "fields": {"Real\n\x85Forged": "x"},
                "protected": [],
                "expires": None,
                **BUILT_IN_ICON,
            },
            "Real\\n\\x85Forged: x",
        ),
        (
            ["attachments", UUID],
            {"attachments": [{"name": "a.txt\n      2048  invoice.pdf", "size": 22}]},
            "        22  a.txt\\n      2048  invoice.pdf",
        ),
        (
            ["whoami"],
            {
                "subject": "CN=Real\nForged",
                "clientKey": "3a" * 32,
                "admissionKey": "5f" * 32,
                "expires": "2027-02-03T04:05:06Z",
                "profiles": ["reader"],
                "removedProfiles": [],
            },
            "subject:          CN=Real\\nForged",
        ),
        (
            ["access", "--group", "root"],
            {"grants": {"Real\nForged": ".R......"}, "sealed": False},
            ".R......  Real\\nForged",
        ),
        (
            ["fields", UUID],
            {"fields": [{"name": "Real\nPassword", "protected": True}]},
            "Real\\nPassword (protected)",
        ),
        (
            ["group", UUID],
            {"uuid": UUID, "name": "Real\nForged", "parent": None, "notes": "a\nparent: x"},
            "name:   Real\\nForged",
        ),
        (
            ["group", UUID],
            {"uuid": UUID, "name": "Real", "parent": None, "notes": "a\nparent: x"},
            "notes:  a\\nparent: x",
        ),
        # The plugin answers with an identifier only in hex. The command escapes it all the same,
        # since it prints what was answered, and the model holds an identifier to no form.
        (
            ["groups"],
            {"groups": [{"uuid": "Real\nForged", "name": "Real", "parent": None}]},
            "Real\\nForged  Real",
        ),
        (
            ["show", UUID],
            {
                "uuid": UUID,
                "group": "g\nForged: x",
                "fields": {},
                "protected": [],
                "expires": None,
                **BUILT_IN_ICON,
            },
            "group: g\\nForged: x",
        ),
    ],
    ids=[
        "groups", "entries", "show", "attachments", "whoami", "access", "fields", "group name",
        "group notes", "an identifier", "show's group",
    ],
)
def test_a_name_that_would_break_a_line_is_printed_on_the_one_it_belongs_to(
    command: list[str],
    answer: dict[str, Any],
    line: str,
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # Whoever may create a name chooses it, and that can be another client of the same database.
    # Printed raw, a line feed in an attachment's name lists an attachment that does not exist,
    # and a carriage return followed by an erase hides the real name behind the forged one.
    answering(gate, answer)

    assert cli.main([*command, "--directory", str(kept)]) == 0
    assert line in capsys.readouterr().out.splitlines()


def test_show_keeps_a_value_on_the_line_of_the_field_it_belongs_to(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A client that may change the notes and not the protected password could otherwise put a
    # `Password:` row of its own above the real one, and a script reading the first match would
    # take it. Notes written over several lines print on one, with `\n` where each break was.
    answering(
        gate,
        {
            "uuid": UUID,
            "group": "g",
            "fields": {
                "Notes": "first line\nPassword: planted (protected)",
                "Password": "not-a-real-password",
            },
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
        },
    )

    assert cli.main(["show", UUID, "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out.splitlines()
    assert "Notes: first line\\nPassword: planted (protected)" in printed
    assert [line for line in printed if line.startswith("Password:")] == [
        "Password: not-a-real-password (protected)"
    ]


def test_fetch_writes_the_bytes_to_a_file(
    gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    content = b"an invented attachment"
    answering(
        gate,
        {
            "name": "notes.txt",
            "size": len(content),
            "content": base64.b64encode(content).decode("ascii"),
        },
    )

    where = tmp_path / "fetched.bin"

    assert cli.main(["fetch", UUID, "notes.txt", "--to", str(where), "--directory", str(kept)]) == 0
    assert where.read_bytes() == content
    assert "22 bytes" in capsys.readouterr().out


@pytest.mark.parametrize("where", ["a directory", "in a folder that is not there"])
def test_fetch_to_a_place_that_cannot_be_written_is_a_wrong_argument(
    where: str, gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # One line and exit code 2, rather than a traceback and the exit code a gate failure has:
    # the gate answered, and the place given for the file is what cannot be used.
    content = b"an invented attachment"
    answering(
        gate,
        {
            "name": "notes.txt",
            "size": len(content),
            "content": base64.b64encode(content).decode("ascii"),
        },
    )
    to = tmp_path if where == "a directory" else tmp_path / "missing" / "fetched.bin"

    assert cli.main(["fetch", UUID, "notes.txt", "--to", str(to), "--directory", str(kept)]) == 2
    printed = capsys.readouterr().err
    assert to.name in printed
    assert len(printed.strip().splitlines()) == 1


def _fetched(gate: FakeGate, content: bytes) -> None:
    """Answer every request with an attachment holding this."""
    answering(
        gate,
        {
            "name": "key.pem",
            "size": len(content),
            "content": base64.b64encode(content).decode("ascii"),
        },
    )


def test_fetch_writes_an_attachment_larger_than_a_write_takes(
    gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # 2 MiB, well over the 512 KiB `add-attachment` can send: the gate hands out an attachment at
    # any size, as a file attached in KeePass can be, and its answer is under the default limit.
    content = bytes(range(256)) * 8192
    _fetched(gate, content)
    where = tmp_path / "fetched.bin"

    assert cli.main(["fetch", UUID, "key.pem", "--to", str(where), "--directory", str(kept)]) == 0
    assert where.read_bytes() == content
    assert "wrote 2097152 bytes" in capsys.readouterr().out


def test_fetch_of_an_attachment_over_the_limit_writes_nothing_until_the_limit_is_raised(
    gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # 3 MiB is 4 MiB as base64, so its answer is past the default limit. The gate refuses no
    # read for its size, so what fails is the client's own limit, with the option that raises
    # it named and no file left behind holding part of an attachment.
    content = bytes(range(256)) * 12288
    _fetched(gate, content)
    where = tmp_path / "fetched.bin"
    fetch = ["fetch", UUID, "key.pem", "--to", str(where), "--directory", str(kept)]

    assert cli.main(fetch) == 1

    printed = capsys.readouterr().err
    assert printed.startswith("ProtocolError: ")
    assert "over 4096 kilobytes" in printed
    assert "--max-response-kilobytes" in printed
    assert not where.exists()

    assert cli.main([*fetch, "--max-response-kilobytes", "8192"]) == 0
    assert where.read_bytes() == content


@pytest.mark.skipif(os.name == "nt", reason="the directory's ACL decides there, not a mode")
def test_fetch_writes_a_file_only_its_owner_may_read(
    gate: FakeGate, kept: Path, tmp_path: Path
) -> None:
    # The documented example is a private key, and `write_bytes` created it at 0666 less the
    # umask, 0644 under the usual umask: readable by every account on the machine.
    _fetched(gate, b"not a real key")
    where = tmp_path / "key.pem"

    assert cli.main(["fetch", UUID, "key.pem", "--to", str(where), "--directory", str(kept)]) == 0
    assert stat.S_IMODE(where.stat().st_mode) == 0o600


@pytest.mark.skipif(os.name == "nt", reason="the directory's ACL decides there, not a mode")
def test_fetch_narrows_a_file_already_there_before_writing_into_it(
    gate: FakeGate, kept: Path, tmp_path: Path
) -> None:
    # A mode applies only where a file is created, so writing over a file left the key in a
    # file anybody could read.
    _fetched(gate, b"not a real key")
    where = tmp_path / "key.pem"
    where.write_bytes(b"what was there before, and longer than the key")
    where.chmod(0o644)

    assert cli.main(["fetch", UUID, "key.pem", "--to", str(where), "--directory", str(kept)]) == 0
    assert stat.S_IMODE(where.stat().st_mode) == 0o600
    assert where.read_bytes() == b"not a real key"


def test_fetch_refuses_a_link_where_the_file_goes(
    gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Followed, whoever planted the link chose which file received the key.
    _fetched(gate, b"not a real key")
    elsewhere = tmp_path / "elsewhere.txt"
    elsewhere.write_bytes(b"left alone")
    where = tmp_path / "key.pem"
    linked(where, elsewhere)

    assert cli.main(["fetch", UUID, "key.pem", "--to", str(where), "--directory", str(kept)]) == 2
    assert "link" in capsys.readouterr().err
    assert elsewhere.read_bytes() == b"left alone"


def test_fetch_writes_nothing_for_an_attachment_that_came_without_its_bytes(
    kept: Path, tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    # The library refuses such an answer before it gets here, so this stands in for whatever
    # later path might not. An empty file reported as written would be a successful download of
    # nothing, which is the guess `Attachment.read` refuses.
    def attachment(
        self: api.GateClient, uuid: str, name: str, *, if_match: str | None = None
    ) -> api.Attachment:
        return api.Attachment(name=name, size=22)

    monkeypatch.setattr(api.GateClient, "attachment", attachment)
    where = tmp_path / "fetched.bin"

    assert cli.main(["fetch", UUID, "notes.txt", "--to", str(where), "--directory", str(kept)]) == 1
    assert "ProtocolError" in capsys.readouterr().err
    assert not where.exists()


def test_a_refusal_becomes_an_exit_code_rather_than_a_stack_trace(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    gate.handler = lambda path, body, client: (404, '{"error":"no such route"}')

    assert cli.main(["show", UUID, "--directory", str(kept)]) == cli.FAILED
    assert "RouteRefused" in capsys.readouterr().err


@pytest.mark.parametrize(
    ("argv", "answer", "named"),
    [
        (["field", UUID, "Invented"], no_field(), "NoField: the gate answered 404: no field"),
        (
            ["strip-attachment", UUID, "a.txt"],
            no_attachment(),
            "NoAttachment: the gate answered 404: no attachment",
        ),
        (
            ["update", UUID, "--icon-name", "invented icon"],
            no_icon(),
            "NoIcon: the gate answered 409: no icon",
        ),
    ],
)
def test_a_part_or_an_icon_that_is_not_there_fails_as_any_refusal_does(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    argv: list[str],
    answer: tuple[int, str],
    named: str,
) -> None:
    # The exit code every refusal has, and the class beside it, so a script reading the exit code
    # is handed the code it was handed before these words existed, and a person reads which part
    # it was.
    gate.handler = lambda path, body, client: answer

    assert cli.main([*argv, "--directory", str(kept)]) == cli.FAILED
    assert capsys.readouterr().err.startswith(named)


def test_a_command_whose_dial_fails_names_the_host_it_dialed(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    refused_dials: list[tuple[str, int]],
) -> None:
    # `--host` is the local end of a tunnel, so the address dialed is what shows the option
    # reached the socket rather than being dropped on the way down.
    assert cli.main(["groups", "--host", "127.0.0.2", "--directory", str(kept)]) == cli.FAILED
    assert "127.0.0.2" in capsys.readouterr().err
    assert refused_dials == [("127.0.0.2", gate.port)]


def test_identity_is_not_offered_a_host_because_it_opens_nothing(kept: Path) -> None:
    # An option that cannot change what a command does is an option that misleads whoever reads
    # the help, and this one answers out of the file rather than off a socket.
    with pytest.raises(SystemExit) as raised:
        cli.main(["identity", "--host", "localhost", "--directory", str(kept)])

    assert raised.value.code == 2


class _Line:
    """Standard input with one line in it, piped rather than typed."""

    def __init__(self, text: str) -> None:
        self._text = text

    def isatty(self) -> bool:
        return False

    def readline(self) -> str:
        return self._text

    def read(self, size: int = -1) -> str:
        # Nothing after the line, which is what a pipe that has sent a line and closed holds.
        return ""


class _Terminal:
    """Standard input that is a terminal, which nothing may read a line from."""

    def isatty(self) -> bool:
        return True

    def readline(self) -> str:
        raise AssertionError("a password at a terminal is read through getpass, not readline")


def test_at_a_terminal_the_password_is_asked_for_and_shown_as_stars(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A bare read at a terminal printed no prompt, so the command looked hung, and echoed the
    # password that reading it was meant to keep out of sight. `getpass` does neither, and shows
    # a star for each character so that a paste is seen to land.
    sent: list[dict[str, Any]] = []
    prompts: list[str] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        sent.append(json.loads(body))
        return 200, json.dumps({"uuid": UUID})

    def typed(
        prompt: str = "Password: ", stream: object = None, *, echo_char: str | None = None
    ) -> str:
        assert echo_char == "*"
        prompts.append(prompt)
        return "  not a real password "

    gate.handler = answer
    monkeypatch.setattr("sys.stdin", _Terminal())
    monkeypatch.setattr("getpass.getpass", typed)

    assert cli.main(["add", "--title", "x", "--password", "--directory", str(kept)]) == 0
    assert prompts == ["Password for the new entry: "]
    assert sent[-1]["Password"] == "  not a real password "


def test_the_retry_budgets_reach_the_client_and_nothing_is_passed_for_what_was_not_given(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    """All three options, and the silence that is the default.

    Passing nothing for an option nobody gave is what lets each caller keep its own default, and
    for these three the default is a decision rather than a number: `None` means do not retry.
    """
    answering(gate, {"groups": []})
    asked: list[dict[str, Any]] = []

    opened = api.GateClient.open

    def watching(
        directory: Path | None = None,
        profile: str = "default",
        host: str = transport.LOOPBACK,
        **rest: Any,
    ) -> Any:
        asked.append(given(rest))
        return opened(directory, profile, host=host, **rest)

    monkeypatch.setattr(api.GateClient, "open", watching)

    assert cli.main(["groups", "--directory", str(kept)]) == 0
    assert cli.main(
        [
            "groups",
            "--directory",
            str(kept),
            "--retry-busy-timeout",
            "30",
            "--retry-locked-timeout",
            "60",
            "--retry-undecided-timeout",
            "90",
        ]
    ) == 0

    assert asked == [
        {},
        {
            "retry_busy_timeout": 30.0,
            "retry_locked_timeout": 60.0,
            "retry_undecided_timeout": 90.0,
        },
    ]


def test_pairing_takes_the_retry_budgets_as_well(
    gate: FakeGate, tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Pairing is where a `503 busy` is most likely of all: one pairing is put to the operator at
    # a time, so a second that cannot get the screen is refused with nothing spent.
    asked: dict[str, Any] = {}

    def watching(**rest: Any) -> Any:
        asked.update(rest)
        raise api.PairingRefused("not going any further than this")

    monkeypatch.setattr(api, "pair", watching)

    assert cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--invitation",
            "x",
            "--directory",
            str(tmp_path / "kept"),
            "--retry-busy-timeout",
            "45",
            "--retry-undecided-timeout",
            "600",
        ]
    ) == 1

    assert asked["retry_busy_timeout"] == 45.0
    assert asked["retry_undecided_timeout"] == 600.0
    assert "retry_locked_timeout" not in asked


#: The commands that read an answer growing with what the database holds, which are the
#: commands a limit on the answer can change anything for, each with a command line for it.
READING = {
    "groups": ["groups"],
    "group": ["group", UUID],
    "entries": ["entries"],
    "show": ["show", UUID],
    "fields": ["fields", UUID],
    "field": ["field", UUID, "Title"],
    "attachments": ["attachments", UUID],
    "fetch": ["fetch", UUID, "key.pem", "--to", "fetched.bin"],
}


@pytest.mark.parametrize("command", READING)
def test_the_response_limit_reaches_the_client_and_nothing_is_passed_when_it_was_not_given(
    kept: Path, tmp_path: Path, monkeypatch: pytest.MonkeyPatch, command: str
) -> None:
    # Giving none leaves the library's default, which is the one place that number lives. The
    # stand-in ends the command where its client is opened, as a refusal.
    asked: list[dict[str, Any]] = []

    class Opened(api.GateError):
        """Ends a command once the settings it opened its client with are recorded."""

    def watching(
        directory: Path | None = None,
        profile: str = "default",
        host: str = transport.LOOPBACK,
        **rest: Any,
    ) -> Any:
        asked.append(given(rest))
        raise Opened("nothing is asked of a gate here")

    monkeypatch.setattr(api.GateClient, "open", watching)
    # The file `fetch` writes to, a path named on the command line, would land here.
    working = tmp_path / "working"
    working.mkdir()
    monkeypatch.chdir(working)
    line = [*READING[command], "--directory", str(kept)]

    assert cli.main(line) == 1
    assert cli.main([*line, "--max-response-kilobytes", "16384"]) == 1

    assert asked == [{}, {"max_response_kilobytes": 16384}]
    assert list(working.iterdir()) == [], "and nothing was written"


def test_a_limit_the_client_was_given_is_the_limit_it_reads_under(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # All the way down, rather than stopping at the keyword: the answer is over the limit given.
    answering(gate, {"groups": [{"uuid": UUID, "name": "x" * 4096, "parent": None}]})

    assert cli.main(["groups", "--directory", str(kept), "--max-response-kilobytes", "1"]) == 1

    printed = capsys.readouterr().err
    assert printed.startswith("ProtocolError: ")
    assert "over 1 kilobyte" in printed
    assert "--max-response-kilobytes" in printed, "the message names what raises the limit"

    assert cli.main(["groups", "--directory", str(kept), "--max-response-kilobytes", "8"]) == 0


def test_the_entries_a_resolution_follows_are_read_under_the_limit_the_command_was_given(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # The option is the client's own for the invocation, so a read made on the way to an
    # answer is under it as well: the entry `show --resolve` follows a reference to, here.
    long = {**READS[LENDING], "fields": {"Title": "x" * 4096}, "protected": []}
    fields = {"Title": "{REF:T@I:" + LENDING + "}"}
    borrowing = {**READS[BORROWING], "fields": fields, "protected": []}
    reads = {BORROWING: borrowing, LENDING: long}

    def answer(path: str, sent: str, client: bytes | None) -> tuple[int, str]:
        return 200, json.dumps(reads[path.rsplit("/", 1)[-1]])

    gate.handler = answer
    show = ["show", BORROWING, "--resolve", "--directory", str(kept)]

    assert cli.main([*show, "--max-response-kilobytes", "1"]) == 1
    assert "over 1 kilobyte" in capsys.readouterr().err
    assert gate.requests[-1] == ("GET", f"/entries/{LENDING}"), "the read that was over it"

    assert cli.main([*show, "--max-response-kilobytes", "8"]) == 0
    assert "Title: " + "x" * 4096 in capsys.readouterr().out.splitlines()


def test_only_the_commands_that_read_what_grows_offer_a_response_limit() -> None:
    # Every other command's answer has a bounded shape and is read under a limit no setting
    # reaches, so the option there would be an option that changes nothing: pairing above all,
    # and a renewal, a revocation, the status, the identity, an access question, a write and a
    # `head`. By construction, so a command added later is on one side or the other.
    offering = {
        name
        for name, command in commands().items()
        if any("--max-response-kilobytes" in action.option_strings for action in command._actions)
    }

    assert offering == set(READING)


@pytest.mark.parametrize(
    "command",
    [
        ["pair", "--name", "agent-invented", "--invitation", "x"],
        ["renew"],
        ["revoke"],
        ["status"],
        ["whoami"],
        ["add-group", "--name", "Invented"],
        ["head", "entry", UUID],
    ],
    ids=["pair", "renew", "revoke", "status", "whoami", "add-group", "head entry"],
)
def test_a_command_with_an_answer_of_a_bounded_shape_refuses_a_response_limit(
    command: list[str], gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Exit code 2 and nothing dialed, rather than accepted and ignored: a pairing given a
    # limit would look as though the limit could lose it the bundle.
    with pytest.raises(SystemExit) as raised:
        cli.main([*command, "--directory", str(kept), "--max-response-kilobytes", "65536"])

    assert raised.value.code == 2
    assert "--max-response-kilobytes" in capsys.readouterr().err
    assert gate.names == []


@pytest.mark.parametrize(
    "command",
    [
        ["groups", "--max-response-kilobytes", "4MiB"],
        ["groups", "--max-response-kilobytes", "1.5"],
        ["groups", "--connection-timeout", "soon"],
        ["pair", "--port", "port", "--name", "agent-invented", "--invitation", "x"],
    ],
    ids=[
        "a limit that is no number",
        "a limit that is not a whole number of kilobytes",
        "a timeout that is not a number of seconds",
        "a port tcp does not have",
    ],
)
def test_text_an_option_cannot_convert_is_refused_as_an_argument(
    command: list[str], kept: Path, gate: FakeGate
) -> None:
    # Exit code 2, which the module reserves for arguments that are wrong, and nothing dialed.
    # Each range a number is held to is held at its edges by `REFUSED_BY_BOTH` below, asked of
    # the parser `main` asks first; text a converter cannot convert, a decimal where a whole
    # number goes among it, is what reaches each converter's own refusal of it.
    with pytest.raises(SystemExit) as raised:
        cli.main([*command, "--directory", str(kept)])

    assert raised.value.code == 2
    assert gate.requests == []


def test_the_edges_of_every_numeric_option_are_accepted() -> None:
    # The other side of the refusals above: the checks refuse what cannot work and nothing else.
    # A budget of zero is a decision to wait for nothing, and the smallest positive socket
    # timeout is still a socket timeout.
    parsed = cli._parser().parse_args(
        [
            "pair",
            "--port",
            "65535",
            "--name",
            "agent-invented",
            "--connection-timeout",
            "0.5",
            "--retry-busy-timeout",
            "0",
            "--retry-locked-timeout",
            "3600",
            "--retry-undecided-timeout",
            "86400",
        ]
    )

    assert parsed.port == 65535
    assert parsed.connection_timeout == 0.5
    assert parsed.retry_busy_timeout == 0.0
    assert parsed.retry_locked_timeout == 3600.0
    assert parsed.retry_undecided_timeout == 86400.0
    assert cli._parser().parse_args(["pair", "--port", "1", "--name", "agent"]).port == 1

    # A kilobyte is the smallest limit there is, on a command that reads under it.
    limited = cli._parser().parse_args(["groups", "--max-response-kilobytes", "1"])
    assert limited.max_response_kilobytes == 1


#: Every number the command line refuses as an argument, by the option that refuses it. Passed on,
#: a port TCP does not have was reported as nothing listening there, exit 1, which a script cannot
#: tell from a gate that is not running; a zero socket timeout dialed non-blocking and was reported
#: the same way; a negative, NaN or infinite timeout left `main` as a traceback; and a NaN budget,
#: which no delay is ever larger than, never ran out.
REFUSED_BY_BOTH: list[tuple[str, str]] = [
    ("--port", "0"),
    ("--port", "-1"),
    ("--port", "65536"),
    ("--port", "70000"),
    ("--connection-timeout", "0"),
    ("--connection-timeout", "-1"),
    ("--connection-timeout", "nan"),
    ("--connection-timeout", "inf"),
    ("--connection-timeout", "1e10"),
    ("--retry-busy-timeout", "-1"),
    ("--retry-busy-timeout", "nan"),
    ("--retry-locked-timeout", "inf"),
    ("--retry-undecided-timeout", "-0.5"),
    ("--retry-undecided-timeout", "nan"),
    ("--max-response-kilobytes", "0"),
    ("--max-response-kilobytes", "-5"),
]

#: The library's check of the same setting, given the text converted as the option converts it.
LIBRARY: dict[str, Callable[[str], object]] = {
    "--port": lambda text: transport.port_number(int(text)),
    "--connection-timeout": lambda text: transport.connection_limit(float(text)),
    "--retry-busy-timeout": lambda text: transport.retry_limit("retry_busy_timeout", float(text)),
    "--retry-locked-timeout": lambda text: transport.retry_limit(
        "retry_locked_timeout", float(text)
    ),
    "--retry-undecided-timeout": lambda text: transport.retry_limit(
        "retry_undecided_timeout", float(text)
    ),
    "--max-response-kilobytes": lambda text: transport.response_limit(int(text)),
}


@pytest.mark.parametrize(("option", "given"), REFUSED_BY_BOTH)
def test_the_library_refuses_every_number_the_command_line_refuses(
    option: str, given: str, capsys: pytest.CaptureFixture[str]
) -> None:
    # The command line does nothing the library cannot, and it refuses nothing the library takes
    # either: a program calling `api.pair` or `GateClient` meets each of these as a `ValueError`
    # naming the setting, where the command line exits 2. Asked of a command that takes the
    # option, which for the limit on an answer is a command that reads: the refusal has to be
    # of the number, and a command without the option refuses the option whatever it holds.
    command = (
        ["groups"]
        if option == "--max-response-kilobytes"
        else ["pair", "--port", "1", "--name", "agent"]
    )
    with pytest.raises(SystemExit) as raised:
        cli._parser().parse_args([*command, option, given])

    assert raised.value.code == 2
    assert f"argument {option}" in capsys.readouterr().err

    with pytest.raises(ValueError):
        LIBRARY[option](given)


def test_entries_keep_the_expired_ones_unless_told_to_leave_them_out(
    gate: FakeGate, kept: Path
) -> None:
    answering(gate, {"entries": [], "count": 0})

    assert cli.main(["entries", "--directory", str(kept)]) == 0
    assert gate.requests[-1] == ("GET", "/entries")

    assert cli.main(["entries", "--directory", str(kept), "--no-include-expired"]) == 0
    assert gate.requests[-1] == ("GET", "/entries?includeExpired=false")


@pytest.mark.parametrize(
    ("said", "printed"),
    [
        (None, "expires: never"),
        ("2001-02-03T04:05:06Z", "expires: 2001-02-03T04:05:06Z (expired)"),
        ("2999-02-03T04:05:06Z", "expires: 2999-02-03T04:05:06Z\n"),
    ],
    ids=["never", "expired", "later"],
)
def test_show_prints_the_expiry_and_marks_an_expired_entry(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    said: str | None,
    printed: str,
) -> None:
    answering(
        gate,
        {
            "uuid": UUID, "group": UUID, "fields": {}, "protected": [], "expires": said,
            **BUILT_IN_ICON,
        },
    )

    assert cli.main(["show", UUID, "--directory", str(kept)]) == 0
    assert printed in capsys.readouterr().out


@pytest.mark.parametrize(
    ("icon", "lines"),
    [
        (BUILT_IN_ICON, ["icon: 0"]),
        (
            {"icon": "a9c6" * 8, "iconName": None, "iconSha256": "5f" * 32},
            [f"icon: {'a9c6' * 8}", f"icon sha256: {'5f' * 32}"],
        ),
        (
            {"icon": "a9c6" * 8, "iconName": "first\nsecond", "iconSha256": "5f" * 32},
            [f"icon: {'a9c6' * 8}", "icon name: first\\nsecond", f"icon sha256: {'5f' * 32}"],
        ),
    ],
    ids=["built in", "without a name", "named"],
)
def test_show_prints_the_icon_with_the_name_and_the_digest_it_has(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    icon: dict[str, Any],
    lines: list[str],
) -> None:
    read: dict[str, Any] = {
        "uuid": UUID, "group": UUID, "fields": {}, "protected": [], "expires": None,
    }
    answering(gate, {**read, **icon})

    assert cli.main(["show", UUID, "--directory", str(kept)]) == 0

    printed = capsys.readouterr().out.splitlines()
    assert [line for line in printed if line.startswith("icon")] == lines


def test_show_refuses_an_entry_read_without_its_expiry(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Not "never", which would be this client answering for the gate, and not a line left out
    # either: the document requires the member, so this cannot read an answer without it.
    answering(
        gate, {"uuid": UUID, "group": UUID, "fields": {}, "protected": [], **BUILT_IN_ICON}
    )

    assert cli.main(["show", UUID, "--directory", str(kept)]) == cli.FAILED
    captured = capsys.readouterr()
    assert captured.out == ""
    assert "ProtocolError" in captured.err


@pytest.mark.parametrize(
    ("given", "sent"),
    [("auto", "auto"), ("2031-02-03T06:05:06+02:00", "2031-02-03T04:05:06Z")],
    ids=["auto", "a moment in another zone"],
)
def test_add_gives_the_entry_the_expiry_it_was_given(
    gate: FakeGate, kept: Path, given: str, sent: str
) -> None:
    bodies: list[dict[str, Any]] = []

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        bodies.append(json.loads(body))
        return 201, json.dumps({"uuid": UUID})

    gate.handler = answer

    assert cli.main(["add", "--title", "x", "--expires", given, "--directory", str(kept)]) == 0
    sent_key = bodies[-1].pop("createKey")
    assert sent_key
    assert bodies[-1] == {"Title": "x", "expires": sent}


@pytest.mark.parametrize("given", ["2031-02-03T04:05:06", "tomorrow", "AUTO"])
def test_an_expiry_that_names_no_instant_is_refused_as_an_argument(
    given: str, kept: Path, gate: FakeGate
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main(["add", "--title", "x", "--expires", given, "--directory", str(kept)])

    assert raised.value.code == 2
    assert gate.requests == []


@pytest.mark.parametrize(
    ("command", "given"),
    [("add", "9999-12-31T23:00:00-05:00"), ("update", "0001-01-01T00:00:00+01:00")],
    ids=["past the year 9999", "before the year 1"],
)
def test_an_expiry_outside_the_calendar_in_utc_is_refused_as_an_argument(
    command: str, given: str, kept: Path, gate: FakeGate, capsys: pytest.CaptureFixture[str]
) -> None:
    # Each parsed, and moving it to UTC raised `OverflowError` out of `main` as a traceback.
    named = [UUID] if command == "update" else []
    with pytest.raises(SystemExit) as raised:
        cli.main([command, *named, "--expires", given, "--directory", str(kept)])

    assert raised.value.code == 2
    assert "outside the years 1 to 9999" in capsys.readouterr().err
    assert gate.names == []


def test_the_library_refuses_such_an_expiry_as_the_value_error_it_names() -> None:
    with pytest.raises(ValueError, match="years 1 to 9999"):
        client_module._expiry(datetime.fromisoformat("9999-12-31T23:00:00-05:00"), creating=True)


def test_a_key_that_will_not_load_is_an_exit_code_rather_than_a_stack_trace(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A file cut short by a disk that filled during a re-pair. Every command that dials reads
    # it, and each used to end in an `SSLError` traceback.
    identity = kept / credentials_module.IDENTITY_FILE
    identity.write_bytes(identity.read_bytes()[:300])

    assert cli.main(["status", "--directory", str(kept)]) == 1

    printed = capsys.readouterr().err
    assert printed.startswith("StorageError: ")
    assert credentials_module.IDENTITY_FILE in printed
    assert gate.names == []


def test_an_answer_the_client_cannot_read_is_an_exit_code_rather_than_a_stack_trace(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A create answered without the identifier of what it made used to leave `main` as a
    # `KeyError`, which is no exit code a script can branch on. The entry may be made, so it is
    # a create left uncertain, with what settles it.
    gate.handler = lambda path, body, client: (201, "{}")

    assert cli.main(["add", "--title", "x", "--directory", str(kept)]) == cli.UNCERTAIN
    assert capsys.readouterr().err.startswith("CreateUncertain: the create was not confirmed: ")


def test_a_create_the_gate_answered_names_what_it_answered(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # `not verified` asks for the operator to save the database, and was reported as an answer
    # that was lost.
    gate.handler = lambda path, body, client: (500, json.dumps({"error": "not verified"}))
    given = ["--retry-create-timeout", "0", "--directory", str(kept)]

    assert cli.main(["add", "--title", "x", *given]) == cli.UNCERTAIN

    told = capsys.readouterr().err
    assert "not verified" in told
    assert "lost" not in told
