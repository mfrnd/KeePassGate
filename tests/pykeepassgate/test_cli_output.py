"""The choices of `-o`/`--output`, held to the rules the plain lines already keep.

`plain` is what every command printed before there was a choice, and the tests beside this one still
hold it to that. The tests here hold `json`: one document a program can read, with the content of
the plain lines, under the same two rules. A value the rule withholds is named as withheld and never
printed as empty, and what the gate did not send is left out rather than printed as nothing.
"""

from __future__ import annotations

import argparse
import base64
import contextlib
import hashlib
import io
import json
import os
import subprocess
import sys
import types
import warnings
from datetime import timedelta
from pathlib import Path
from typing import Any

import pytest
from cryptography.hazmat.primitives import serialization

from pykeepassgate import __version__, cli, transport
from pykeepassgate import credentials as credentials_module
from pykeepassgate.testing import FakeGate, Issued
from test_reference import BUILT_IN_ICON

UUID = "7b1c" * 8
GROUP = "40ac" * 8


@pytest.fixture
def kept(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> Path:
    """A paired identity on disk, pointed at this gate."""
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    return tmp_path / "kept"


def answering(gate: FakeGate, body: dict[str, Any]) -> None:
    """Answer every request with this."""
    gate.handler = lambda path, sent, client: (200, json.dumps(body))


def printed(capsys: pytest.CaptureFixture[str]) -> Any:
    """Read what a command printed as the one JSON document it has to be."""
    return json.loads(capsys.readouterr().out)


def commands() -> dict[str, argparse.ArgumentParser]:
    """Every command the parser has, by name, a command made of others by each of those.

    `head` is made of one command for each kind of node, so it is `head entry` and the rest that
    are commands here, and `head` on its own is not a command here.
    """

    def chosen(parser: argparse.ArgumentParser) -> dict[str, argparse.ArgumentParser]:
        found: dict[str, argparse.ArgumentParser] = next(
            action for action in parser._actions if isinstance(action, argparse._SubParsersAction)
        ).choices
        return found

    every: dict[str, argparse.ArgumentParser] = {}
    for name, command in chosen(cli._parser()).items():
        if any(isinstance(action, argparse._SubParsersAction) for action in command._actions):
            every |= {f"{name} {kind}": each for kind, each in chosen(command).items()}
        else:
            every[name] = command

    return every


def test_every_command_prints_plain_unless_asked_for_another_format() -> None:
    for name, command in commands().items():
        output = next(
            (action for action in command._actions if action.dest == "output"), None
        )

        assert output is not None, f"{name} offers no -o/--output"
        assert output.option_strings == ["-o", "--output"], name
        assert output.default == "plain", name
        assert tuple(output.choices or ()) == cli.OUTPUTS, name


def test_a_format_nobody_offers_is_refused_as_an_argument(kept: Path, gate: FakeGate) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main(["groups", "--directory", str(kept), "-o", "yaml"])

    assert raised.value.code == 2
    assert gate.requests == []


def test_a_listing_is_one_array_of_the_objects_the_gate_sent(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(
        gate,
        {
            "groups": [
                {"uuid": GROUP, "name": "Root", "parent": None, "created": "2026-01-02T03:04:05Z"},
                {"uuid": UUID, "name": "Line\nbreak", "parent": GROUP},
            ]
        },
    )

    assert cli.main(["groups", "--directory", str(kept), "--output", "json"]) == 0

    # The name is printed as it is, where the plain lines escape it, and `created` is left out where
    # the gate sent none.
    assert printed(capsys) == [
        {"uuid": GROUP, "name": "Root", "parent": None, "created": "2026-01-02T03:04:05Z"},
        {"uuid": UUID, "name": "Line\nbreak", "parent": GROUP},
    ]


#: Two times of a node, different so that neither can stand for the other.
TIMES = {"created": "2026-01-02T03:04:05Z", "modified": "2026-02-03T04:05:06Z"}


def test_a_listed_entry_names_a_withheld_title_rather_than_printing_it_empty(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(
        gate,
        {
            "entries": [
                {"uuid": UUID, "group": GROUP, "title": None, "url": "https://invented.invalid"},
                {"uuid": GROUP, "group": GROUP, "title": "Invented", "url": "", **TIMES},
            ]
        },
    )

    assert cli.main(["entries", "--directory", str(kept), "-o", "json"]) == 0

    assert printed(capsys) == [
        {"uuid": UUID, "group": GROUP, "url": "https://invented.invalid", "withheld": ["Title"]},
        {"uuid": GROUP, "group": GROUP, "title": "Invented", "url": "", **TIMES, "withheld": []},
    ]


def test_show_prints_the_values_it_may_and_names_the_rest(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(
        gate,
        {
            "uuid": UUID,
            "group": GROUP,
            "fields": {
                "Title": "Invented Service",
                "Notes": "first\nsecond",
                "Password": None,
            },
            "protected": ["Password"],
            "expires": None,
            **BUILT_IN_ICON,
            **TIMES,
        },
    )

    assert cli.main(["show", UUID, "--directory", str(kept), "-o", "json"]) == 0

    assert printed(capsys) == {
        "uuid": UUID,
        "group": GROUP,
        **TIMES,
        "expires": None,
        "expired": False,
        **BUILT_IN_ICON,
        "fields": {"Notes": "first\nsecond", "Title": "Invented Service"},
        "protected": ["Password"],
        "withheld": ["Password"],
    }


def test_show_prints_no_document_for_an_entry_read_without_its_expiry(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A failure is never a document, and this client cannot read the answer.
    read = {"uuid": UUID, "group": GROUP, "fields": {"Title": "Invented"}, "protected": []}
    answering(gate, {**read, **BUILT_IN_ICON})

    assert cli.main(["show", UUID, "--directory", str(kept), "-o", "json"]) == cli.FAILED
    assert capsys.readouterr().out == ""


def test_show_prints_an_expiry_as_the_gate_writes_one(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(
        gate,
        {
            "uuid": UUID,
            "group": GROUP,
            "fields": {},
            "protected": [],
            "expires": "2001-02-03T04:05:06Z",
            **BUILT_IN_ICON,
        },
    )

    assert cli.main(["show", UUID, "--directory", str(kept), "-o", "json"]) == 0

    shown = printed(capsys)
    assert shown["expires"] == "2001-02-03T04:05:06Z"
    assert shown["expired"] is True


def test_show_prints_a_custom_icon_under_the_names_the_route_documents(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    icon = {"icon": "a9c6" * 8, "iconName": "invented icon", "iconSha256": "5f" * 32}
    read: dict[str, Any] = {
        "uuid": UUID, "group": GROUP, "fields": {}, "protected": [], "expires": None,
    }
    answering(gate, {**read, **icon})

    assert cli.main(["show", UUID, "--directory", str(kept), "-o", "json"]) == 0

    shown = printed(capsys)
    assert {name: shown[name] for name in icon} == icon


@pytest.mark.parametrize("stored", [True, False])
def test_a_document_tells_whether_the_icon_s_name_was_stored(
    gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str], stored: bool
) -> None:
    # Exit 0 either way: the entry has the picture, and the name is what the database could hold.
    source = tmp_path / "icon.png"
    source.write_bytes(b"invented")
    given = ["--icon-picture", str(source), "--icon-name", "invented icon"]
    given += ["--directory", str(kept), "-o", "json"]
    answering(gate, {"uuid": UUID, "iconNameStored": stored})

    for command in (["add"], ["update", UUID]):
        assert cli.main([*command, *given]) == 0

        captured = capsys.readouterr()
        assert json.loads(captured.out) == {"uuid": UUID, "iconNameStored": stored}
        assert captured.err == ""


def test_whoami_answers_under_the_names_the_route_documents(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    body = {
        "subject": "CN=agent-invented",
        "clientKey": "3a" * 32,
        "admissionKey": "5f" * 32,
        "expires": "2027-02-03T04:05:06Z",
        "profiles": ["reader"],
        "removedProfiles": ["writer"],
    }
    answering(gate, body)

    assert cli.main(["whoami", "--directory", str(kept), "-o", "json"]) == 0

    assert printed(capsys) == body


@pytest.mark.parametrize("sealed", [True, False], ids=["sealed", "not sealed"])
def test_access_prints_the_grants_by_profile_and_the_seal(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], sealed: bool
) -> None:
    # Under the names and the types the gate answers with, so a program reading this reads what
    # the route documents.
    body = {"grants": {"reader": ".R...L.P"}, "sealed": sealed}
    answering(gate, body)

    assert cli.main(["access", "--group", "root", "--directory", str(kept), "-o", "json"]) == 0

    found = printed(capsys)
    assert found == body
    assert found["sealed"] is sealed, "a JSON boolean, and not a number or a word"


def test_status_prints_the_answer_of_a_gate_not_serving_and_exits_with_1(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    gate.version = None
    body = {"ok": False, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
    answering(gate, body)

    assert cli.main(["status", "--directory", str(kept), "-o", "json"]) == 1

    # Standard output holds the gate's answer, and standard error the sentence about the failure.
    out, error = capsys.readouterr()
    assert json.loads(out) == body
    assert error == "the gate answered that it is not serving this database: ok is false\n"


def admission_key(issued: Issued) -> str:
    """The key the plugin gives a certificate's record, worked out here from the certificate."""
    der = issued.certificate.public_bytes(serialization.Encoding.DER)
    return hashlib.sha256(der).hexdigest()


def test_identity_prints_the_details_of_the_stored_identity_and_nothing_else(
    kept: Path,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    assert cli.main(["identity", "--directory", str(kept), "-o", "json"]) == 0

    shown = printed(capsys)
    assert shown["subject"] == "CN=agent-invented"
    # Each key under its own name, which a program reads by name: the fixture's two differ, so
    # a document that swapped them would fail here.
    assert shown["clientKey"] == bundle["clientKey"]
    assert shown["admissionKey"] == admission_key(client_certificate)
    assert shown["clientKey"] != shown["admissionKey"]
    assert shown["profiles"] == ["reader"]
    # The certificate's own expiry, which the fixture stores apart from the moment `client.json`
    # holds, so a document read off `client.json` would fail here.
    expires = client_certificate.certificate.not_valid_after_utc
    assert shown["expires"] == f"{expires:%Y-%m-%dT%H:%M:%SZ}"
    assert shown["expires"] != bundle["expires"]
    assert shown["keyEncrypted"] is False
    assert shown["directory"] == str(kept)
    assert set(shown) == {
        "subject",
        "clientKey",
        "admissionKey",
        "database",
        "profiles",
        "expires",
        "expired",
        "keyEncrypted",
        "port",
        "directory",
    }


def test_identity_reads_the_expiry_off_the_certificate_whatever_client_json_stores(
    kept: Path, client_certificate: Issued, capsys: pytest.CaptureFixture[str]
) -> None:
    # A moment `client.json` holds that does not read was answered with `null`, left to the gate,
    # which judges by the certificate, and so does this now.
    stored = kept / "client.json"
    contents = json.loads(stored.read_text("utf-8"))
    stored.write_text(json.dumps(contents | {"expires": "whenever"}), "utf-8")

    assert cli.main(["identity", "--directory", str(kept), "-o", "json"]) == 0

    shown = printed(capsys)
    expires = client_certificate.certificate.not_valid_after_utc
    assert (shown["expires"], shown["expired"]) == (f"{expires:%Y-%m-%dT%H:%M:%SZ}", False)


def test_pairing_prints_the_approved_identity_its_directory_and_no_invitation(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    from test_pairing import INVITATION, Gate

    gate.handler = Gate(gate, gate.host_certificate, bundle=bundle)
    where = tmp_path / "kept"

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--profile-name",
            "reader",
            "--invitation",
            INVITATION,
            "--directory",
            str(where),
            "-o",
            "json",
        ]
    )

    assert code == 0
    shown = printed(capsys)
    assert shown["subject"] == "CN=agent-invented"
    assert shown["profiles"] == ["reader"]
    assert shown["expires"] == bundle["expires"]
    assert shown["directory"] == str(where)
    assert shown["clientKey"] == bundle["clientKey"]
    assert shown["admissionKey"] == admission_key(client_certificate)
    assert shown["clientKey"] != shown["admissionKey"]
    assert INVITATION not in json.dumps(shown)


def test_pairing_names_the_certificate_of_the_identity_it_replaced(
    kept: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    capsys: pytest.CaptureFixture[str],
) -> None:
    # Its only key goes, and nothing named the certificate the gate went on admitting.
    from test_pairing import INVITATION, Gate

    before = credentials_module.load(kept).admission_key
    gate.handler = Gate(gate, gate.host_certificate, bundle=bundle)
    pairing = ["pair", "--port", str(gate.port), "--name", "agent-invented"]
    pairing += ["--invitation", INVITATION, "--directory", str(kept)]

    assert cli.main(pairing) == 0
    assert f"admission key {before}, which the gate may still admit" in capsys.readouterr().out

    assert cli.main([*pairing, "-o", "json"]) == 0
    assert printed(capsys)["replaced"] == credentials_module.load(kept).admission_key


def test_revoke_names_the_subject_and_removed_directory(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(gate, {"ok": True})

    assert cli.main(["revoke", "--directory", str(kept), "-o", "json"]) == 0

    shown = printed(capsys)
    assert shown["subject"] == "CN=agent-invented"
    assert shown["alreadyRefused"] is False
    assert shown["removed"] == str(kept)
    assert not kept.exists()


def test_revoke_reports_a_certificate_the_gate_already_refused(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    gate.handler = lambda path, sent, client: (401, json.dumps({"error": "unpaired"}))

    assert cli.main(["revoke", "--directory", str(kept), "-o", "json"]) == 0

    assert printed(capsys)["alreadyRefused"] is True


def test_revoke_does_not_answer_for_the_gate_about_a_certificate_only_this_clock_calls_expired(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    # A clock running ahead of the gate's makes a certificate the gate admits look expired, and
    # the gate, which was never asked, was reported as refusing it.
    answering(gate, {"ok": True})
    expires = credentials_module.certificate_in(kept / "identity.pem").not_valid_after_utc
    monkeypatch.setattr(transport, "now", lambda: expires + timedelta(minutes=6))

    assert cli.main(["revoke", "--directory", str(kept), "-o", "json"]) == 0

    shown = printed(capsys)
    assert shown["alreadyRefused"] is False
    assert shown["expired"] is True
    assert gate.requests == []
    assert not kept.exists()


@pytest.mark.parametrize(
    ("arguments", "answer"),
    [
        (["add", "--title", "Invented"], {"uuid": UUID}),
        (["update", UUID, "--title", "Invented"], {}),
        (["remove", UUID], {}),
        (["add-group", "--name", "Invented"], {"uuid": UUID}),
    ],
    ids=["add", "update", "remove", "add-group"],
)
def test_a_write_names_what_it_wrote(
    gate: FakeGate,
    kept: Path,
    capsys: pytest.CaptureFixture[str],
    arguments: list[str],
    answer: dict[str, Any],
) -> None:
    answering(gate, answer)

    assert cli.main([*arguments, "--directory", str(kept), "-o", "json"]) == 0

    assert printed(capsys) == {"uuid": UUID}


def test_plain_output_written_through_a_code_page_is_utf8_and_whole(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A file or a pipe on Windows is a stream in the code page, cp1252 here: the first name
    # beyond it raised `UnicodeEncodeError` part way through the listing, after the rows before
    # it were written, and the command ended in a traceback.
    answering(gate, {"attachments": [{"name": "a.pem", "size": 1}, {"name": "Ω.pem", "size": 2}]})
    written = io.BytesIO()
    monkeypatch.setattr("sys.stdout", io.TextIOWrapper(written, encoding="cp1252"))

    assert cli.main(["attachments", UUID, "--directory", str(kept)]) == 0

    sys.stdout.flush()
    lines = written.getvalue().decode("utf-8").splitlines()
    assert [line.split()[-1] for line in lines] == ["a.pem", "Ω.pem"]


def test_plain_output_is_written_in_the_encoding_pythonioencoding_names(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # For a reader that decodes with another code page. A character the code page lacks is written
    # as its escape, as UTF-8 writes a lone surrogate, rather than ending the listing part way
    # through. The stream is as Python hands it over with the variable set.
    monkeypatch.setenv("PYTHONIOENCODING", "cp437")
    answering(gate, {"attachments": [{"name": "ä.pem", "size": 1}, {"name": "€.pem", "size": 2}]})
    written = io.BytesIO()
    monkeypatch.setattr("sys.stdout", io.TextIOWrapper(written, encoding="cp437"))

    assert cli.main(["attachments", UUID, "--directory", str(kept)]) == 0

    sys.stdout.flush()
    lines = written.getvalue().decode("cp437").splitlines()
    assert [line.split()[-1] for line in lines] == ["ä.pem", "\\u20ac.pem"]


def test_the_error_handler_pythonioencoding_names_is_kept_for_input_and_output(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Standard error keeps its escapes whatever the variable names, as Python's own reading of it
    # has it, so a sentence about a failure never fails to be written.
    monkeypatch.setenv("PYTHONIOENCODING", ":replace")
    for name in ("stdin", "stdout", "stderr"):
        monkeypatch.setattr(f"sys.{name}", io.TextIOWrapper(io.BytesIO(), encoding="cp1252"))

    cli._encoded_streams()

    assert (sys.stdin.encoding, sys.stdin.errors) == ("utf-8", "replace")
    assert (sys.stdout.encoding, sys.stdout.errors) == ("utf-8", "replace")
    # Python's own name for the handler: cspell:ignore backslashreplace
    assert (sys.stderr.encoding, sys.stderr.errors) == ("utf-8", "backslashreplace")


class _Terminal(io.TextIOWrapper):
    """A stream over a terminal, which is a text wrapper as a stream over a file is."""

    def isatty(self) -> bool:
        return True


@pytest.mark.parametrize("named", [None, "cp437"], ids=["nothing named", "a code page named"])
@pytest.mark.parametrize(
    "encoding", ["utf-8", "cp850"], ids=["console", "console in Python's legacy mode"]
)
def test_a_terminal_keeps_the_encoding_python_gave_it(
    monkeypatch: pytest.MonkeyPatch, named: str | None, encoding: str
) -> None:
    # A Windows console takes UTF-8 whatever `PYTHONIOENCODING` names, and the code page in
    # Python's legacy mode: anything else written to it shows as other text.
    if named is not None:
        monkeypatch.setenv("PYTHONIOENCODING", named)

    monkeypatch.setattr("sys.stdout", _Terminal(io.BytesIO(), encoding=encoding))

    cli._encoded_streams()

    assert (sys.stdout.encoding, sys.stdout.errors) == (encoding, "backslashreplace")


def test_input_read_before_the_command_line_is_called_is_left_as_it_is(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A program that read its own input and then calls `main`, which raised
    # `io.UnsupportedOperation` whatever the command: a stream read from takes no other encoding.
    answering(gate, {"attachments": []})
    monkeypatch.setattr("sys.stdin", io.TextIOWrapper(io.BytesIO(b"own\nrest\n"), encoding="ascii"))
    assert sys.stdin.readline() == "own\n"

    assert cli.main(["attachments", UUID, "--directory", str(kept)]) == 0
    assert sys.stdin.readline() == "rest\n"


@pytest.mark.parametrize(
    ("flags", "encoding"), [([], "cp437"), (["-I"], "utf-8")], ids=["read", "ignored"]
)
def test_pythonioencoding_is_read_as_python_reads_it(flags: list[str], encoding: str) -> None:
    # Ignored under `-E` and `-I`, which tell the interpreter to ignore the environment, and then
    # it decides nothing here either. In an interpreter of its own, since the flag is read as the
    # interpreter starts.
    script = (
        "import sys\n"
        "from pykeepassgate import cli\n"
        "cli._encoded_streams()\n"
        "print(sys.stdout.encoding, file=sys.stderr)\n"
    )
    environment = {**os.environ, "PYTHONIOENCODING": "cp437"}

    ended = subprocess.run(  # noqa: S603
        [sys.executable, *flags, "-c", script],
        env=environment,
        capture_output=True,
        text=True,
        check=False,
    )

    assert ended.stderr.strip() == encoding, ended.stderr


def test_pythonioencoding_names_nothing_to_an_interpreter_ignoring_the_environment(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The same as the interpreter of its own above, read here as well so that this process runs the
    # path too: the flags are replaced for this question alone.
    monkeypatch.setenv("PYTHONIOENCODING", "cp437:replace")
    monkeypatch.setattr("sys.flags", types.SimpleNamespace(ignore_environment=1))

    assert cli._io_encoding() == (None, None)


def test_plain_output_for_a_console_that_decodes_otherwise_is_warned_about_once(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # PowerShell decodes a program's output with the console's code page, so a name beyond ASCII
    # captured into a variable arrives as other text and nothing fails. The output is printed all
    # the same, and the warning names both ways of making the two agree.
    monkeypatch.setattr(cli, "_other_reader", lambda: "cp437")
    answering(gate, {"attachments": [{"name": "ä.pem", "size": 1}, {"name": "Ω.pem", "size": 2}]})

    assert cli.main(["attachments", UUID, "--directory", str(kept)]) == 0

    out, err = capsys.readouterr()
    assert [line.split()[-1] for line in out.splitlines()] == ["ä.pem", "Ω.pem"]
    assert err.count("OutputEncodingWarning: ") == 1
    assert "this console decodes cp437" in err
    assert "[Console]::OutputEncoding" in err
    assert "PYTHONIOENCODING=cp437" in err


@pytest.mark.parametrize(
    ("output", "name"), [("plain", "key.pem"), ("json", "ä.pem")], ids=["ascii", "json"]
)
def test_output_every_code_page_reads_alike_is_not_warned_about(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    output: str,
    name: str,
) -> None:
    # `json` is only ASCII, whatever the names in it.
    monkeypatch.setattr(cli, "_other_reader", lambda: "cp437")
    answering(gate, {"attachments": [{"name": name, "size": 1}]})

    assert cli.main(["attachments", UUID, "--directory", str(kept), "-o", output]) == 0

    assert "OutputEncodingWarning" not in capsys.readouterr().err


def test_the_warning_is_pythons_own_and_a_filter_silences_it(
    gate: FakeGate,
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # Raised through `warnings`, so a program running the command line with its own filters, or
    # `-W`, decides whether it is shown.
    monkeypatch.setattr(cli, "_other_reader", lambda: "cp437")
    with pytest.warns(cli.OutputEncodingWarning, match="cp437"):
        cli._misread(["key.pem", "ä.pem"])

    answering(gate, {"attachments": [{"name": "ä.pem", "size": 1}]})
    with warnings.catch_warnings():
        warnings.simplefilter("ignore", cli.OutputEncodingWarning)
        assert cli.main(["attachments", UUID, "--directory", str(kept)]) == 0

    assert "OutputEncodingWarning" not in capsys.readouterr().err


def test_a_warning_is_shown_as_a_failure_is_and_never_fails_itself() -> None:
    shown = io.StringIO()
    cli._warned("decodes otherwise", cli.OutputEncodingWarning, "cli.py", 1, shown)
    assert shown.getvalue() == "OutputEncodingWarning: decodes otherwise\n"

    class Gone(io.StringIO):
        def write(self, text: str) -> int:
            raise BrokenPipeError

    cli._warned("cannot be written", UserWarning, "cli.py", 1, Gone())


# A process started with no console has neither stream: cspell:ignore pythonw
@pytest.mark.parametrize("output", ["plain", "json"])
def test_a_command_that_worked_with_no_standard_output_exits_with_0(
    gate: FakeGate, kept: Path, monkeypatch: pytest.MonkeyPatch, output: str
) -> None:
    # As under `pythonw`. The entry is made by then, and a failure would have a script make it
    # again.
    answering(gate, {"uuid": UUID})
    monkeypatch.setattr("sys.stdout", None)

    assert cli.main(["add", "--title", "x", "--directory", str(kept), "-o", output]) == 0
    assert sys.stdout is None


@pytest.mark.parametrize(
    "arguments", [["field", UUID, "Password"], ["field"]], ids=["a refusal", "a wrong argument"]
)
def test_a_failure_with_no_standard_error_leaves_standard_output_empty(
    kept: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    arguments: list[str],
) -> None:
    # `$(pykeepassgate field ... 2>&-)`, where a script takes standard output for the value.
    monkeypatch.setattr("sys.stderr", None)

    with contextlib.suppress(SystemExit):
        assert cli.main([*arguments, "--directory", str(kept)]) == 1

    assert capsys.readouterr().out == ""


@pytest.mark.skipif(os.name != "nt", reason="a console decodes with a code page on Windows")
@pytest.mark.parametrize(
    ("page", "expected"),
    [(437, "cp437"), (65001, None), (0, None), (99999, None)],
    ids=["another", "utf-8", "no console", "no codec"],
)
def test_a_file_is_read_with_the_consoles_code_page_where_it_differs(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, page: int, expected: str | None
) -> None:
    monkeypatch.setattr(cli, "_console_code_page", lambda: page)
    with (tmp_path / "out.txt").open("w", encoding="utf-8") as file:
        monkeypatch.setattr("sys.stdout", file)
        assert cli._other_reader() == expected


@pytest.mark.skipif(os.name != "nt", reason="a console decodes with a code page on Windows")
def test_a_stream_nobody_reads_through_the_console_has_no_reader(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The null device is read by nobody, and a stream with no descriptor, or a stream that is no
    # text wrapper at all, as a capture may be, is no file or pipe.
    monkeypatch.setattr(cli, "_console_code_page", lambda: 437)
    with Path(os.devnull).open("w", encoding="utf-8") as null:
        monkeypatch.setattr("sys.stdout", null)
        assert cli._other_reader() is None

    monkeypatch.setattr("sys.stdout", io.TextIOWrapper(io.BytesIO(), encoding="utf-8"))
    assert cli._other_reader() is None

    monkeypatch.setattr("sys.stdout", io.StringIO())
    assert cli._other_reader() is None


@pytest.mark.skipif(os.name != "nt", reason="a console decodes with a code page on Windows")
def test_the_consoles_code_page_is_asked_of_windows() -> None:
    # Whatever runs the tests may have a console or none, so only the answer's form is known.
    assert cli._console_code_page() >= 0


@pytest.mark.skipif(os.name == "nt", reason="elsewhere no console decodes with a code page")
def test_elsewhere_no_reader_is_warned_about(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    with (tmp_path / "out.txt").open("w", encoding="utf-8") as file:
        monkeypatch.setattr("sys.stdout", file)
        assert cli._other_reader() is None


def test_attachments_are_listed_by_name_and_size(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    answering(gate, {"attachments": [{"name": "key.pem", "size": 451}]})

    assert cli.main(["attachments", UUID, "--directory", str(kept), "-o", "json"]) == 0

    assert printed(capsys) == [{"name": "key.pem", "size": 451}]


def test_fetch_prints_the_path_and_the_size_and_never_the_content(
    gate: FakeGate, kept: Path, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    content = b"not a real key"
    answering(
        gate,
        {
            "name": "key.pem",
            "size": len(content),
            "content": base64.b64encode(content).decode("ascii"),
        },
    )
    to = tmp_path / "key.pem"

    code = cli.main(
        ["fetch", UUID, "key.pem", "--to", str(to), "--directory", str(kept), "-o", "json"]
    )

    assert code == 0
    assert printed(capsys) == {"uuid": UUID, "name": "key.pem", "size": 14, "path": str(to)}
    assert to.read_bytes() == content


def test_a_failure_is_a_sentence_on_standard_error_whichever_format_was_asked_for(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    gate.handler = lambda path, sent, client: (404, json.dumps({"error": "not found"}))

    assert cli.main(["show", UUID, "--directory", str(kept), "-o", "json"]) == 1

    captured = capsys.readouterr()
    assert captured.out == ""
    assert captured.err.startswith("RouteRefused: ")


def test_a_document_is_ascii_whatever_the_database_holds(
    gate: FakeGate, kept: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # A console whose code page holds less than the database does still prints it, and `jq`
    # reads the escape back as the letter.
    answering(gate, {"groups": [{"uuid": GROUP, "name": "Café", "parent": None}]})

    assert cli.main(["groups", "--directory", str(kept), "-o", "json"]) == 0

    out = capsys.readouterr().out
    assert out.isascii()
    assert json.loads(out)[0]["name"] == "Café"
