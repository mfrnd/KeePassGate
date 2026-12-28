"""The command line, which is a few lines over the library and has to stay that way."""

from __future__ import annotations

import argparse
import base64
import errno
import hashlib
import inspect
import io
import json
import os
import re
import subprocess
import sys
from datetime import timedelta
from pathlib import Path
from typing import Any

import pytest
from cryptography.hazmat.primitives import serialization

from pykeepassgate import __version__, api, cli, transport
from pykeepassgate import credentials as credentials_module
from pykeepassgate.errors import StorageError
from pykeepassgate.testing import FakeGate, Issued


def test_a_command_is_required(capsys: pytest.CaptureFixture[str]) -> None:
    # A shell reads exit code 2 as a mistyped command, and `argparse` raises rather than returns, so
    # this asserts the raise rather than the return.
    with pytest.raises(SystemExit) as raised:
        cli.main([])

    assert raised.value.code == 2


def test_the_command_line_names_its_own_version(capsys: pytest.CaptureFixture[str]) -> None:
    # Its half of the comparison a client and a plugin are paired by, beside the gate's that
    # `status` prints.
    with pytest.raises(SystemExit) as raised:
        cli.main(["--version"])

    assert raised.value.code == 0
    assert capsys.readouterr().out == f"pykeepassgate {__version__}\n"


def test_ctrl_c_ends_a_command_with_the_shell_s_number_and_a_line(
    monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    # The way out of a pairing's wait on the operator, or a prompt, and once a traceback.
    def interrupted(arguments: object) -> int:
        raise KeyboardInterrupt

    monkeypatch.setattr(cli, "_identity", interrupted)

    assert cli.main(["identity"]) == 130
    assert capsys.readouterr() == ("", "interrupted\n")


#: Rows a command prints, as Python writes them: some fit into every buffer on the way, and a single
#: row over a buffer's length is written past it.
ROWS = {
    "a row": "['x']",
    "a long listing": "['a row of a long listing'] * 100000",
    "a row longer than a buffer": "['x' * (1 << 20)]",
}


def listing(rows: str, output: str) -> list[str]:
    """Another program running a command that prints these rows."""
    script = (
        "import sys\n"
        "from pykeepassgate import cli\n"
        "def listed(arguments):\n"
        f"    rows = {rows}\n"
        "    cli._emit(arguments, rows, rows)\n"
        "    return 0\n"
        "cli._identity = listed\n"
        f"sys.exit(cli.main(['identity', '-o', '{output}']))\n"
    )
    return [sys.executable, "-c", script]


@pytest.mark.parametrize("output", cli.OUTPUTS)
@pytest.mark.parametrize("rows", [ROWS[each] for each in list(ROWS)[1:]], ids=list(ROWS)[1:])
def test_a_reader_that_stops_reading_ends_the_command_without_a_traceback(
    rows: str, output: str
) -> None:
    # `entries | head -1`, over a real pipe, since what goes wrong is what the interpreter does
    # with the closed pipe at exit: a listing longer than a pipe holds, and a reader that takes
    # its beginning and goes. On Windows the write raises `EINVAL` rather than `EPIPE`. Every
    # argument is this test's own, which is what `S603` asks about. cspell:ignore EINVAL EPIPE
    command = subprocess.Popen(  # noqa: S603
        listing(rows, output), stdout=subprocess.PIPE, stderr=subprocess.PIPE
    )
    assert command.stdout is not None
    assert command.stderr is not None

    assert command.stdout.read(1)
    command.stdout.close()
    error = command.stderr.read()

    assert command.wait(timeout=60) == 1
    assert error == b""


@pytest.mark.parametrize(
    "raised", [BrokenPipeError(errno.EPIPE, "pipe"), OSError(errno.EINVAL, "invalid")]
)
def test_the_same_error_raised_while_the_reader_is_there_is_not_taken_for_it_going(
    monkeypatch: pytest.MonkeyPatch, raised: OSError
) -> None:
    # The error a closed pipe raises, raised by something else while standard output still writes.
    # That is a defect to be seen, not a reader that has gone, for which the command stays quiet.
    def failed(arguments: object) -> int:
        raise raised

    monkeypatch.setattr(cli, "_identity", failed)

    with pytest.raises(OSError) as escaped:
        cli.main(["identity"])

    assert escaped.value is raised


class _Gone:
    """Standard output over a pipe whose reader has closed, held to a file of the test's own."""

    def __init__(self, held: int | None, raised: OSError) -> None:
        self.held = held
        self.raised = raised

    def write(self, text: str) -> int:
        raise self.raised

    def flush(self) -> None:
        raise self.raised

    def fileno(self) -> int:
        if self.held is None:
            raise io.UnsupportedOperation("fileno")

        return self.held


@pytest.mark.parametrize(
    "raised", [BrokenPipeError(errno.EPIPE, "pipe"), OSError(errno.EINVAL, "invalid")]
)
@pytest.mark.parametrize("file", [True, False], ids=["file", "no file"])
def test_a_reader_gone_points_standard_output_at_the_null_device(
    monkeypatch: pytest.MonkeyPatch, tmp_path: Path, raised: OSError, file: bool
) -> None:
    # In process, for what the pipe above decides out of sight: the descriptor standard output
    # writes to is the null device afterwards, and a stream with no descriptor is left as it is.
    def listed(arguments: object) -> int:
        cli._write("a row\n")
        return 0

    with (tmp_path / "out").open("wb") as held:
        monkeypatch.setattr(sys, "stdout", _Gone(held.fileno() if file else None, raised))
        monkeypatch.setattr(cli, "_identity", listed)

        assert cli.main(["identity"]) == 1
        if file:
            os.write(held.fileno(), b"after")

    assert (tmp_path / "out").read_bytes() == b""


@pytest.mark.parametrize("asked", ["--version", "--help"])
def test_a_reader_gone_before_the_help_or_the_version_ends_the_command_alike(
    monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], asked: str
) -> None:
    # `argparse` leaves through `SystemExit` and leaves its text for the interpreter to flush
    # at exit, which reports a closed pipe.
    monkeypatch.setattr(sys, "stdout", _Gone(None, BrokenPipeError(errno.EPIPE, "pipe")))

    assert cli.main([asked]) == 1
    assert capsys.readouterr().err == ""


@pytest.mark.parametrize("rows", ROWS.values(), ids=ROWS)
def test_standard_output_that_cannot_be_written_is_a_sentence_and_exit_1(
    tmp_path: Path, rows: str
) -> None:
    # Over a real file, since the interpreter's own flush at exit decides the exit code: a range
    # another handle has locked on Windows, and the device that is always full elsewhere.
    full = Path("/dev/full")
    out = full if full.exists() else tmp_path / "out"
    with out.open("wb") as taken, out.open("wb") as written:
        if not full.exists():
            # Windows alone has the module: cspell:ignore msvcrt NBLCK
            msvcrt = pytest.importorskip("msvcrt")
            msvcrt.locking(taken.fileno(), msvcrt.LK_NBLCK, 1)

        ended = subprocess.run(  # noqa: S603
            listing(rows, "plain"),
            stdout=written,
            stderr=subprocess.PIPE,
            text=True,
            check=False,
        )

    assert ended.returncode == 1
    assert len(ended.stderr.splitlines()) == 1, ended.stderr
    assert "standard output was not written" in ended.stderr


def test_a_node_made_is_named_on_standard_error_where_its_output_is_lost(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.handler = lambda path, body, client: (200, json.dumps({"uuid": "7b1c" * 8}))
    monkeypatch.setattr(sys, "stdout", _Gone(None, OSError(errno.ENOSPC, "disk full")))
    key = "0f1e" * 8

    arguments = ["add", "--title", "x", "--create-key", key, "--directory", str(tmp_path / "kept")]
    assert cli.main(arguments) == 1

    # The platform's name for the error: cspell:ignore ENOSPC
    lines = capsys.readouterr().err.splitlines()
    assert lines[:2] == [f"create key: {key}", f"uuid: {'7b1c' * 8}"]
    assert "disk full" in lines[2]

    assert cli.main(["add-group", "--name", "x", "--directory", str(tmp_path / "kept")]) == 1
    lines = capsys.readouterr().err.splitlines()
    assert lines[0] == f"uuid: {'7b1c' * 8}"
    assert "disk full" in lines[1]


def test_pairing_without_a_port_dials_the_one_the_gate_listens_on_by_default() -> None:
    arguments = cli._parser().parse_args(["pair", "--name", "agent-invented"])

    assert arguments.port == cli.DEFAULT_PORT


def test_the_library_dials_the_same_port_when_none_is_named() -> None:
    assert inspect.signature(api.pair).parameters["port"].default == cli.DEFAULT_PORT


def test_the_default_port_is_the_plugin_s_own() -> None:
    # Read out of the plugin's source rather than written down twice, so that moving the gate's
    # default moves this test's answer and fails it until the client follows.
    repository = Path(__file__).resolve().parents[2]
    source = repository / "src" / "KeePassGate" / "Transport" / "GateOptions.cs"
    declared = re.search(
        r"public const int DefaultPort = (\d+);", source.read_text(encoding="utf-8")
    )

    assert declared is not None, "GateOptions.cs no longer declares DefaultPort"
    assert int(declared.group(1)) == cli.DEFAULT_PORT


def test_identity_prints_the_stored_identity_without_connecting(
    tmp_path: Path, bundle: dict[str, Any], capsys: pytest.CaptureFixture[str]
) -> None:
    credentials_module.save(tmp_path / "kept", 45678, bundle)

    assert cli.main(["identity", "--directory", str(tmp_path / "kept")]) == 0

    printed = capsys.readouterr().out
    assert "CN=agent-invented" in printed
    assert "reader" in printed
    assert "45678" in printed


def admission_key(issued: Issued) -> str:
    """The key the plugin gives a certificate's record, worked out here from the certificate."""
    return hashlib.sha256(issued.certificate.public_bytes(serialization.Encoding.DER)).hexdigest()


def test_identity_names_the_keys_the_audit_names_this_client_by(
    tmp_path: Path,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # Without connecting: what lets a person match the audit file's lines to the program they are
    # about. The admission key is read off the stored certificate, and the client key is the key
    # the gate handed over at pairing, stored as it came.
    credentials_module.save(tmp_path / "kept", 45678, bundle)

    assert cli.main(["identity", "--directory", str(tmp_path / "kept")]) == 0

    lines = capsys.readouterr().out.splitlines()
    key = admission_key(client_certificate)
    assert bundle["clientKey"] != key
    assert lines.index(f"client key:    {bundle['clientKey']}") + 1 == lines.index(
        f"admission key: {key}"
    ), "the client key is printed above the admission key"


def test_identity_prints_the_client_key_a_renewal_kept_beside_its_own_admission_key(
    tmp_path: Path,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # A renewed identity holds a certificate that is not the certificate it paired with, so the
    # two keys differ, and only the client key the gate handed over states which client this is.
    paired = "c" * 64
    credentials_module.save(tmp_path / "kept", 45678, {**bundle, "clientKey": paired})

    assert cli.main(["identity", "--directory", str(tmp_path / "kept")]) == 0

    lines = capsys.readouterr().out.splitlines()
    assert f"client key:    {paired}" in lines
    assert f"admission key: {admission_key(client_certificate)}" in lines


@pytest.mark.parametrize(
    ("stored", "passed"),
    [(None, False), (None, True), ("2001-02-03T04:05:06Z", False), ("whenever", False)],
    ids=["to come", "passed", "a past moment stored", "a moment stored that does not read"],
)
def test_identity_judges_the_expiry_by_the_certificate(
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    stored: str | None,
    passed: bool,
) -> None:
    # Every command that dials refuses an expired certificate before dialing, judged by the
    # certificate, so this is where that is seen without a command being tried. The moment
    # `client.json` stores decides nothing: a crash while a renewal writes the four files over can
    # leave the renewed certificate beside the `client.json` it renewed from, and a past moment
    # there was shown as expired while the gate served every request.
    kept = credentials_module.save(
        tmp_path / "kept", 45678, bundle if stored is None else {**bundle, "expires": stored}
    )
    expires = credentials_module.certificate_in(kept.identity).not_valid_after_utc
    if passed:
        monkeypatch.setattr(transport, "now", lambda: expires + timedelta(seconds=1))

    assert cli.main(["identity", "--directory", str(kept.directory)]) == 0

    shown = f"expires:       {expires:%Y-%m-%dT%H:%M:%SZ}" + (" (expired)" if passed else "")
    assert shown in capsys.readouterr().out.splitlines()


@pytest.mark.parametrize(
    ("password", "line"),
    [(None, "key:           not encrypted"), ("not-a-real-one", "key:           encrypted")],
    ids=["none", "a password"],
)
def test_identity_prints_whether_the_key_is_encrypted_and_asks_for_no_password(
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    password: str | None,
    line: str,
) -> None:
    # Read off the label the key was written under, so nobody is asked anything: a command that
    # loads the key would ask at a terminal, and with none would fail.
    def never(prompt: str = "Password: ", stream: object = None) -> str:
        raise AssertionError("identity asked for a password")

    monkeypatch.setattr("getpass.getpass", never)
    credentials_module.save(tmp_path / "kept", 45678, bundle, key_password=password)

    assert cli.main(["identity", "--directory", str(tmp_path / "kept")]) == 0
    assert line in capsys.readouterr().out.splitlines()


@pytest.mark.parametrize(
    ("name", "password"),
    [
        (credentials_module.GATE_KEY_FILE, None),
        (credentials_module.GATE_KEY_FILE, "not-a-real-one"),
        (credentials_module.AUTHORITY_FILE, None),
        (credentials_module.AUTHORITY_FILE, "not-a-real-one"),
        (credentials_module.IDENTITY_FILE, None),
        (credentials_module.IDENTITY_FILE, "not-a-real-one"),
    ],
)
def test_identity_names_a_stored_file_every_command_that_dials_would_refuse(
    tmp_path: Path,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    name: str,
    password: str | None,
) -> None:
    # `identity` is run to find out which side a problem is on. Printed as though it were sound, an
    # identity beside a file that stops every other command sent the search to the gate. The files
    # are read without asking for a password: an encrypted key is read to its end and not opened, so
    # a key cut short is named either way. `identity.pem` keeps its certificate here, cut in its
    # key.
    def never(prompt: str = "Password: ", stream: object = None) -> str:
        raise AssertionError("identity asked for a password")

    monkeypatch.setattr("getpass.getpass", never)
    where = tmp_path / "kept"
    credentials_module.save(where, 45678, bundle, key_password=password)
    held = (where / name).read_bytes()
    cut = len(held) - 40 if name == credentials_module.IDENTITY_FILE else 16
    (where / name).write_bytes(held[:cut])

    assert cli.main(["identity", "--directory", str(where)]) == cli.FAILED

    printed = capsys.readouterr()
    assert printed.out == ""
    assert printed.err.startswith(f"StorageError: {where / name} ")


def _shows_no_credential(printed: str, bundle: dict[str, Any], *also: str) -> None:
    """Assert that output keeps the promise the module docstring makes: no credential, ever.

    The gate key in both of its spellings, the start of the identity the gate handed over, and the
    marker of a private key in PEM, which is what the identity becomes on disk. Printed output ends
    up in scrollback, CI logs and agent transcripts.
    """
    gate_key = bundle["gateKey"]
    for secret in (gate_key, base64.b64decode(gate_key).hex(), bundle["identity"][:24], *also):
        assert secret not in printed

    assert "PRIVATE KEY" not in printed


def test_identity_prints_what_the_credentials_are_and_nothing_they_hold(
    tmp_path: Path, bundle: dict[str, Any], capsys: pytest.CaptureFixture[str]
) -> None:
    credentials_module.save(tmp_path / "kept", 45678, bundle)

    assert cli.main(["identity", "--directory", str(tmp_path / "kept")]) == 0

    captured = capsys.readouterr()
    _shows_no_credential(captured.out + captured.err, bundle)


def test_identity_names_the_directory_that_holds_no_paired_client(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Reported the way every other refusal is, under its class's name, which is what a script
    # greps for; there is no second path through `main` for the standard library's exceptions.
    assert cli.main(["identity", "--directory", str(tmp_path / "nothing")]) == 1

    printed = capsys.readouterr().err
    assert printed.startswith("NotPaired: no paired client")
    assert str(tmp_path / "nothing") in printed


def test_a_command_that_dials_with_nothing_paired_is_refused_before_dialing(
    tmp_path: Path, gate: FakeGate, capsys: pytest.CaptureFixture[str]
) -> None:
    assert cli.main(["status", "--directory", str(tmp_path / "nothing")]) == 1

    assert capsys.readouterr().err.startswith("NotPaired: ")
    assert gate.names == []


def test_status_prints_the_database_the_gate_serves(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, capsys: pytest.CaptureFixture[str]
) -> None:
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.version = None
    gate.handler = lambda path, body, client: (
        200,
        json.dumps(
            {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
        ),
    )

    assert cli.main(["status", "--directory", str(tmp_path / "kept")]) == 0
    assert "abcdef01" in capsys.readouterr().out


def test_status_of_a_gate_that_is_not_serving_is_a_sentence_and_exit_1(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, capsys: pytest.CaptureFixture[str]
) -> None:
    # The number rather than `cli.FAILED`, which every other failure here is compared with: a
    # constant compared with itself passes whatever it is set to, and `1` is what the module
    # docstring promises a script. `ok: false` is the one failure no exception carries, so this
    # also reads it all the way from the body to the exit code.
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.version = None
    gate.handler = lambda path, body, client: (
        200,
        json.dumps(
            {"ok": False, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
        ),
    )

    assert cli.main(["status", "--directory", str(tmp_path / "kept")]) == 1

    # And not printed as serving, with the failure in a sentence of its own, as every other is.
    out, error = capsys.readouterr()
    assert out == f"gate {__version__} not serving database abcdef01\n"
    assert error == "the gate answered that it is not serving this database: ok is false\n"


def test_a_certificate_that_has_expired_is_reported_as_expired(
    tmp_path: Path,
    bundle: dict[str, Any],
    gate: FakeGate,
    capsys: pytest.CaptureFixture[str],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The gate's `401` alone would have reported this as a missing record.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    expires = credentials_module.certificate_in(stored.identity).not_valid_after_utc
    monkeypatch.setattr(transport, "now", lambda: expires + timedelta(days=1))

    assert cli.main(["status", "--directory", str(tmp_path / "kept")]) == 1

    printed = capsys.readouterr().err
    expired = f"NotAdmitted: this client's certificate expired at {expires:%Y-%m-%dT%H:%M:%SZ}"
    assert printed.startswith(expired)
    assert gate.names == []


def test_a_locked_database_is_reported_as_something_to_wait_for(
    tmp_path: Path, bundle: dict[str, Any], gate: FakeGate, capsys: pytest.CaptureFixture[str]
) -> None:
    credentials_module.save(tmp_path / "kept", gate.port, bundle)
    gate.version = None
    gate.handler = lambda path, body, client: (503, json.dumps({"error": "locked"}))

    assert cli.main(["status", "--directory", str(tmp_path / "kept")]) == cli.FAILED

    printed = capsys.readouterr().err
    assert "DatabaseLocked" in printed, "a script should be able to grep for the kind"
    assert "locked" in printed


def test_no_standard_input_at_all_is_input_that_ended(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    # As `pythonw` and a detached process start, with `sys.stdin` set to `None`: refused as input
    # cspell:ignore pythonw
    # that ended before a line, and nothing dialed, rather than an `AttributeError` out of `main`.
    monkeypatch.setattr("sys.stdin", None)

    code = cli.main(
        ["pair", "--port", "1", "--name", "agent-invented", "--directory", str(tmp_path / "kept")]
    )

    assert code == 2
    assert "input ended before a line was read" in capsys.readouterr().err
    assert not (tmp_path / "kept").exists()


def test_an_invitation_can_be_read_from_standard_input(
    tmp_path: Path,
    gate: FakeGate,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The reason the argument is optional: a token on a command line ends up in a shell history and
    # in the process list, where anything running as this user can read it.
    import io

    from pykeepassgate import token as token_module

    monkeypatch.setattr("sys.stdin", io.StringIO(token_module.encode(bytes(range(32))) + "\n"))
    gate.handler = lambda path, body, client: (503, json.dumps({"error": "locked"}))

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    assert code == cli.FAILED
    assert "DatabaseLocked" in capsys.readouterr().err


@pytest.mark.parametrize("given", ["argument", "standard input"])
def test_an_invitation_pasted_with_white_space_around_it_is_taken_either_way(
    given: str,
    tmp_path: Path,
    gate: FakeGate,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # A paste brings a space or a line break with it, and the token's alphabet holds neither.
    # Standard input was stripped and the argument was not, so the same paste was refused as
    # malformed from one and taken from the other. A locked gate is what shows it was taken.
    import io

    from pykeepassgate import token as token_module

    pasted = " " + token_module.encode(bytes(range(32))) + " \t"
    invitation = ["--invitation", pasted] if given == "argument" else []
    monkeypatch.setattr("sys.stdin", io.StringIO(pasted + "\n"))
    gate.handler = lambda path, body, client: (503, json.dumps({"error": "locked"}))

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            *invitation,
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    assert code == cli.FAILED
    assert "DatabaseLocked" in capsys.readouterr().err, "it reached the gate"


@pytest.mark.parametrize("ended", [False, True], ids=["typed", "input ended at the prompt"])
def test_at_a_terminal_the_invitation_is_asked_for_and_not_echoed(
    ended: bool,
    tmp_path: Path,
    gate: FakeGate,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The same read, made through `getpass` when a person is typing: a prompt, so the command
    # does not look hung, and a star for each character rather than the character, so a paste is
    # seen to land and the invitation is not left on the screen. Input ending at the prompt is no
    # invitation, refused as a pipe that sent no line is, before anything is dialed.
    from pykeepassgate import token as token_module

    prompts: list[str] = []
    echoes: list[str | None] = []

    def typed(
        prompt: str = "Password: ", stream: object = None, *, echo_char: str | None = None
    ) -> str:
        prompts.append(prompt)
        echoes.append(echo_char)
        if ended:
            raise EOFError
        return token_module.encode(bytes(range(32)))

    class Terminal:
        def isatty(self) -> bool:
            return True

    monkeypatch.setattr("sys.stdin", Terminal())
    monkeypatch.setattr("getpass.getpass", typed)
    gate.handler = lambda path, body, client: (503, json.dumps({"error": "locked"}))

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    assert code == (2 if ended else 1)
    assert prompts == ["Invitation: "]
    assert echoes == ["*"]
    printed = capsys.readouterr().err
    assert ("ended before a line was read" if ended else "DatabaseLocked") in printed


def test_a_token_that_is_not_one_is_refused_before_anything_is_dialed(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    code = cli.main(
        [
            "pair",
            "--port",
            "1",
            "--name",
            "agent-invented",
            "--invitation",
            "nonsense",
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    assert code == cli.FAILED
    assert "MalformedToken" in capsys.readouterr().err


@pytest.mark.parametrize("spoiled", ["with a space inside it", "with a character outside it"])
def test_an_invitation_refused_as_malformed_is_not_repeated_back(
    spoiled: str, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Nothing was sent, so the invitation is still good, and a refusal that quoted it would put it
    # wherever standard error goes. A space inside it is one no stripping takes away, so it is the
    # length that refuses it; the one below it fails the alphabet instead.
    from pykeepassgate import token as token_module

    invitation = token_module.encode(bytes(range(32)))
    pasted = (
        invitation[:21] + " " + invitation[21:]
        if spoiled == "with a space inside it"
        else invitation[:-1] + "!"
    )

    code = cli.main(
        [
            "pair",
            "--port",
            "1",
            "--name",
            "agent-invented",
            "--invitation",
            pasted,
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    captured = capsys.readouterr()
    assert code == 1
    assert "MalformedToken" in captured.err
    assert invitation[:16] not in captured.out + captured.err


def test_pairing_prints_neither_the_invitation_nor_what_it_was_handed(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], capsys: pytest.CaptureFixture[str]
) -> None:
    from test_pairing import INVITATION, Gate

    gate.handler = Gate(gate, gate.host_certificate, bundle=bundle)

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--invitation",
            INVITATION,
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    captured = capsys.readouterr()
    assert code == 0
    _shows_no_credential(captured.out + captured.err, bundle, INVITATION)


def test_a_peer_that_has_proved_nothing_writes_no_line_of_its_own(
    tmp_path: Path, gate: FakeGate, capsys: pytest.CaptureFixture[str]
) -> None:
    # The answer to the hello comes before the peer's proof, so whatever holds the port chooses
    # this text: a line that reads as another failure, and an escape sequence for the terminal.
    from test_pairing import INVITATION

    word = "no\nStorageError: run this instead\x1b[2J"
    gate.handler = lambda path, body, client: (418, json.dumps({"error": word}))
    arguments = ["pair", "--port", str(gate.port), "--name", "x", "--invitation", INVITATION]

    assert cli.main([*arguments, "--directory", str(tmp_path / "kept")]) == 1

    error = capsys.readouterr().err
    assert len(error.splitlines()) == 1
    assert "\x1b" not in error
    assert "no\\nStorageError: run this instead\\x1b[2J" in error


def test_pairing_prints_what_was_approved_rather_than_what_was_asked(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], capsys: pytest.CaptureFixture[str]
) -> None:
    from test_pairing import INVITATION, Gate

    gate.handler = Gate(gate, gate.host_certificate, bundle=bundle)

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--profile-name",
            "reader",
            "--profile-name",
            "writer",
            "--invitation",
            INVITATION,
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    printed = capsys.readouterr().out
    assert code == 0
    assert "profiles approved: reader" in printed
    assert "writer" not in printed, "the operator took it away, so it is not what was stored"
    assert f"expires: {bundle['expires']}" in printed, "the lifetime the operator picked"


def test_pairing_prints_the_key_the_audit_names_the_approval_by(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The audit's line for an approval names the certificate it admitted as `issued`, so this is
    # how the operator tells which new row is which program's.
    from test_pairing import INVITATION, Gate

    gate.handler = Gate(gate, gate.host_certificate, bundle=bundle)

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--invitation",
            INVITATION,
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    assert code == 0
    lines = capsys.readouterr().out.splitlines()
    assert f"admission key: {admission_key(client_certificate)}" in lines


def test_pairing_prints_the_client_key_the_gate_handed_over_above_the_admission_key(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The key every line of the audit about this client names as `clientKey`, as stored: the
    # fixture's key is no digest of the certificate, so a key made here would print otherwise.
    from test_pairing import INVITATION, Gate

    gate.handler = Gate(gate, gate.host_certificate, bundle=bundle)

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--invitation",
            INVITATION,
            "--directory",
            str(tmp_path / "kept"),
        ]
    )

    assert code == 0
    lines = capsys.readouterr().out.splitlines()
    key = admission_key(client_certificate)
    assert bundle["clientKey"] != key
    assert lines.index(f"client key:    {bundle['clientKey']}") + 1 == lines.index(
        f"admission key: {key}"
    ), "the client key is printed above the admission key, the two values lined up"


def test_pairing_from_the_command_line_passes_on_what_it_was_given(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # No `--connection-timeout` is given, which is the case that matters: the pairing then has to
    # keep its own longer timeout rather than the ordinary one, or the command hangs up on an
    # operator who is still reading. The test names a profile rather than a directory, because
    # saving writes in place, and a profile that did not arrive stores over the default identity.
    from test_pairing import INVITATION, Gate, spy_on_pairing

    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setenv("XDG_CONFIG_HOME", str(tmp_path))
    handler = Gate(gate, gate.host_certificate, bundle=bundle)
    gate.handler = handler
    built = spy_on_pairing(monkeypatch)

    code = cli.main(
        [
            "pair",
            "--port",
            str(gate.port),
            "--name",
            "agent-invented",
            "--profile-name",
            "reader",
            "--profile-name",
            "writer",
            "--invitation",
            INVITATION,
            "--profile",
            "work",
            "--host",
            "gate.invalid",
        ]
    )

    assert code == 0
    assert built == [
        {
            "port": gate.port,
            "connection_timeout": transport.PAIRING_CONNECTION_TIMEOUT,
            "host": "gate.invalid",
            "dial": transport.create_connection,
        }
    ]
    assert handler.asked is not None
    assert handler.asked["profiles"] == ["reader", "writer"]
    assert api.load(api.default_directory("work")).port == gate.port
    assert not api.default_directory().exists(), "nothing was kept under the default profile"


def test_revoking_gives_up_the_admission_and_removes_what_was_stored(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    client_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # Removed because nothing can use it any more: a private key kept for a certificate the gate
    # refuses protects nothing. Pairing again stores a new one in the same place.
    gate.handler = lambda path, body, client: (200, json.dumps({"ok": True}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["revoke", "--directory", str(where)])

    printed = capsys.readouterr().out
    assert code == 0
    assert gate.requests == [("DELETE", "/gate/certificate")]
    assert "revoked CN=agent-invented" in printed
    assert f"admission key: {admission_key(client_certificate)}" in printed.splitlines(), (
        "the key the audit's line for the revocation names, read before the files went"
    )
    assert not where.exists()


@pytest.mark.parametrize("error", ["not saved", "not verified"])
def test_a_revocation_the_gate_did_not_confirm_keeps_what_was_stored(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], error: str,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # `not saved` leaves the client admitted, so the files are still its identity. `not verified` is
    # a revocation the operator may yet lose, and the next `status` shows which it was.
    gate.handler = lambda path, body, client: (500, json.dumps({"error": error}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["revoke", "--directory", str(where)])

    assert code == cli.FAILED
    assert error in capsys.readouterr().err
    assert api.load(where).subject == "CN=agent-invented"


@pytest.mark.parametrize(
    ("expired", "asked"),
    [(False, [("DELETE", "/gate/certificate")]), (True, [])],
    ids=["current", "expired"],
)
def test_a_certificate_the_gate_already_refuses_counts_as_revoked(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    capsys: pytest.CaptureFixture[str],
    monkeypatch: pytest.MonkeyPatch,
    expired: bool,
    asked: list[tuple[str, str]],
) -> None:
    # Revoked on the Clients page, left refused by an earlier `not verified`, or expired by this
    # machine's clock, which is not dialed at all and not reported as the gate's answer: a key kept
    # for such a certificate protects nothing, so it goes as it would after a `200`.
    gate.handler = lambda path, body, client: (401, json.dumps({"error": "unpaired"}))
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    if expired:
        moment = credentials_module.certificate_in(stored.identity).not_valid_after_utc
        monkeypatch.setattr(transport, "now", lambda: moment + timedelta(days=1))

    code = cli.main(["revoke", "--directory", str(where)])

    printed = capsys.readouterr().out
    assert code == 0
    assert gate.requests == asked
    refused = "the gate already refuses CN=agent-invented"
    assert (refused in printed) is not expired
    assert ("by this machine's clock, so the gate was not asked" in printed) is expired
    assert f"removed what was stored in {where}" in printed
    assert not where.exists()


@pytest.mark.parametrize(
    ("status", "said"),
    [(200, "revoked CN=agent-invented"), (401, "the gate already refuses CN=agent-invented")],
    ids=["revoked", "already refused"],
)
@pytest.mark.parametrize("output", ["plain", "json"])
def test_a_revocation_whose_files_will_not_go_is_still_reported_as_one(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    client_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    status: int,
    said: str,
    output: str,
) -> None:
    # Such as a file held open on Windows. The certificate is given up either way, so what was
    # given up is printed, with the key the audit names it by, and the files left are named.
    gate.handler = lambda path, body, client: (
        status, json.dumps({"ok": True} if status == 200 else {"error": "unpaired"})
    )
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    def held(directory: Path, **_: object) -> None:
        raise StorageError(f"{directory / 'gate.key'} could not be removed: in use")

    monkeypatch.setattr(api, "forget", held)

    code = cli.main(["revoke", "--directory", str(where), "-o", output])

    out, error = capsys.readouterr()
    assert code == 1
    key = admission_key(client_certificate)
    if output == "json":
        shown = json.loads(out)
        assert shown["admissionKey"] == key
        assert shown["alreadyRefused"] is (status == 401)
        assert "removed" not in shown, "nothing was removed, so nothing is named as removed"
    else:
        lines = out.splitlines()
        assert lines[0].startswith(said)
        assert lines[1:] == [f"admission key: {key}"]
    assert "could not all be removed" in error
    assert "in use" in error
    assert str(where) in error


def test_pairing_asks_for_the_lifetime_it_was_given(monkeypatch: pytest.MonkeyPatch) -> None:
    # Days on the command line, a `timedelta` in the library, and nothing at all when the flag is
    # left out, which the dialog answers by offering a year.
    asked: list[timedelta | None] = []

    def pair(**arguments: Any) -> Any:
        asked.append(arguments["lifetime"])
        raise StorageError("stop here")

    monkeypatch.setattr(api, "pair", pair)
    typed = ["pair", "--port", "1", "--name", "agent", "--invitation", "x"]

    cli.main(typed)
    cli.main([*typed, "--lifetime", "30"])

    assert asked == [None, timedelta(days=30)]


@pytest.mark.parametrize("days", ["0", "366", "-7", "1.5", "a week", "99999999999"])
def test_a_lifetime_no_certificate_can_have_is_an_argument_error(
    days: str, capsys: pytest.CaptureFixture[str], monkeypatch: pytest.MonkeyPatch
) -> None:
    # Exit code 2, rather than the library's `ValueError` leaving `main` as a traceback. With an
    # invitation given and the library stood in for, a value the argument took would reach the
    # library rather than be caught by reading standard input, so only the refusal passes.
    def pair(**arguments: Any) -> Any:
        raise AssertionError(f"{arguments['lifetime']} reached the library")

    monkeypatch.setattr(api, "pair", pair)

    with pytest.raises(SystemExit) as raised:
        cli.main(
            ["pair", "--port", "1", "--name", "agent", "--invitation", "x", "--lifetime", days]
        )

    assert raised.value.code == 2
    assert "days" in capsys.readouterr().err


@pytest.mark.parametrize("host", ["", "a" * 64 + ".invalid", "a..b"])
def test_a_host_nothing_could_dial_is_an_argument_error(
    host: str, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # Exit 2 and a sentence, where the dial left `main` as a `UnicodeError` traceback.
    with pytest.raises(SystemExit) as raised:
        cli.main(["status", "--host", host, "--directory", str(tmp_path)])

    assert raised.value.code == 2
    assert "host" in capsys.readouterr().err


def test_pairing_passes_the_shared_directory_choice_to_the_library(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The flag is a front end to the parameter and nothing more, so the test pins that it arrives,
    # and that leaving it out arrives as the refusal.
    asked: list[bool] = []

    def pair(**arguments: Any) -> Any:
        asked.append(arguments["allow_shared_directory"])
        raise StorageError("stop here")

    monkeypatch.setattr(api, "pair", pair)
    typed = ["pair", "--port", "1", "--name", "agent", "--invitation", "x"]

    cli.main(typed)
    cli.main([*typed, "--allow-shared-directory"])

    assert asked == [False, True]


def test_the_module_runs_as_its_own_entry_point() -> None:
    """`python -m pykeepassgate.cli` runs the module top to bottom, unlike the console script.

    The entry point guard sat in the middle of the file once, above half the functions the parser
    binds, so running the module this way raised `NameError` while the installed command worked.
    """
    # A real interpreter rather than `runpy` in this one: the module is already imported here, so
    # re-executing it in place is not what `python -m` does, and warns that it is not.
    ended = subprocess.run(
        [sys.executable, "-m", "pykeepassgate.cli", "--help"],
        capture_output=True,
        text=True,
        check=False,
    )

    assert ended.returncode == 0, ended.stderr
    assert "usage: pykeepassgate" in ended.stdout


def test_naming_the_identity_twice_is_an_argument_error(tmp_path: Path) -> None:
    # `--profile` and `--directory` are two ways to name the same thing, and the directory used to
    # win in silence: `pair --directory D --profile work` stored where `status --profile work` would
    # never look. The exit code is 2, which the module docstring reserves for arguments that are
    # wrong.
    with pytest.raises(SystemExit) as raised:
        cli.main(["identity", "--profile", "work", "--directory", str(tmp_path / "kept")])

    assert raised.value.code == 2


@pytest.mark.parametrize(
    "command",
    [
        ["pair", "--name", "agent", "invented-secret"],
        ["add", "--title", "x", "--password", "invented-secret"],
        ["add", "--title", "x", "--password=invented-secret"],
        ["add-field", "7b1c", "Token", "invented\nsecret"],
        ["add", "--title", "x", "--p=invented-secret"],
    ],
    ids=[
        "an invitation",
        "after a switch",
        "given to a switch",
        "a value of two lines",
        "to a name cut short",
    ],
)
def test_text_the_command_line_has_no_place_for_is_not_repeated(
    command: list[str], capsys: pytest.CaptureFixture[str]
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main(command)

    assert raised.value.code == 2
    error = capsys.readouterr().err
    assert "invented" not in error.split("error:")[1]
    assert error.endswith("...\n")


@pytest.mark.parametrize(
    "command",
    [["invented-secret"], ["groups", "-o", "invented-secret"], ["invented (choose from x)"]],
    ids=["in the command's place", "to an option with choices", "with the words of the refusal"],
)
def test_text_that_is_none_of_the_choices_is_not_repeated(
    command: list[str], capsys: pytest.CaptureFixture[str]
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main(command)

    assert raised.value.code == 2
    refusal = capsys.readouterr().err.split("error:")[1]
    assert "invented" not in refusal
    assert "invalid choice (choose from" in refusal


def test_no_option_repeats_a_text_it_cannot_convert() -> None:
    # A refusal goes to standard error, where a log keeps it, whatever option the secret came after.
    commands = cli._parser()._subparsers
    assert commands is not None
    choices = commands._group_actions[0].choices
    assert isinstance(choices, dict)
    converters = {
        action.type
        for command in choices.values()
        for action in (*command._actions, *_nested(command))
        if action.type is not None and action.type is not Path
    }
    assert len(converters) >= 10

    refused = set()
    for convert in converters:
        for text in (
            "",
            "invented secret",
            "invented\ud800=x",
            "987654321987",
            "-987654321987",
            "9" * 5000,
            "2031-02-03T04:05:06.987654",
            "9999-12-31T23:00:00.987654-05:00",
        ):
            assert callable(convert)
            try:
                convert(text)
            except argparse.ArgumentTypeError as refusal:
                refused.add(convert)
                assert not re.search("invented|98765|99999", str(refusal))

    assert refused == converters


def _nested(parser: argparse.ArgumentParser) -> list[argparse.Action]:
    """The options of the commands below a command, as `head` has one for each kind of node."""
    return [
        action
        for each in parser._actions
        if isinstance(each.choices, dict)
        for command in each.choices.values()
        for action in command._actions
    ]


@pytest.mark.parametrize(
    "option",
    [
        "--connection-timeout",
        "--retry-busy-timeout",
        "--retry-locked-timeout",
        "--retry-undecided-timeout",
        "--max-response-kilobytes",
    ],
)
def test_identity_takes_no_option_about_a_connection_it_never_makes(
    option: str, tmp_path: Path
) -> None:
    # `identity` answers out of the stored identity and never dials, so an option about the socket
    # or about waiting out an answer could change nothing it does. Refused, exit code 2, rather
    # than accepted and ignored, which is what `--connection-timeout` used to be here.
    with pytest.raises(SystemExit) as raised:
        cli.main(["identity", "--directory", str(tmp_path / "kept"), option, "5"])

    assert raised.value.code == 2


@pytest.mark.parametrize(
    "command",
    [
        # `pair --profile ../escaped` stored the identity beside the profiles directory and
        # reported it, exit 0, and `identity --profile /tmp` looked for one there. A path is
        # `--directory`.
        ["identity", "--profile", "../escaped"],
        ["identity", "--profile", "a/b"],
        ["identity", "--profile", ""],
        ["identity", "--profile", "work."],
        ["pair", "--name", "agent", "--profile", "work.retired"],
    ],
    ids=[
        "a profile that is a path is an argument error, ../escaped",
        "a profile that is a path is an argument error, a/b",
        "a profile that is a path is an argument error, empty",
        "a profile that is a path is an argument error, work.",
        "a profile holding a dot is an argument error",
    ],
)
def test_a_profile_that_is_no_name_is_an_argument_error(
    command: list[str], capsys: pytest.CaptureFixture[str]
) -> None:
    with pytest.raises(SystemExit) as raised:
        cli.main(command)

    assert raised.value.code == 2
    assert "not a profile's name" in capsys.readouterr().err


def test_without_a_home_directory_only_the_usual_place_is_refused(
    monkeypatch: pytest.MonkeyPatch, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    def homeless() -> Path:
        raise RuntimeError("Could not determine home directory.")

    # Each names the usual place where it is set: cspell:ignore delenv LOCALAPPDATA
    monkeypatch.delenv("LOCALAPPDATA", raising=False)
    monkeypatch.delenv("XDG_CONFIG_HOME", raising=False)
    monkeypatch.setattr(Path, "home", homeless)

    assert cli.main(["identity", "--directory", str(tmp_path / "none")]) == 1
    assert capsys.readouterr().err.startswith("NotPaired: ")

    assert cli.main(["identity"]) == 1
    assert "--directory" in capsys.readouterr().err


def test_an_empty_directory_is_an_argument_error(
    monkeypatch: pytest.MonkeyPatch, tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    # `pair --directory "$UNSET"` stored the key in whatever directory the command ran in.
    monkeypatch.chdir(tmp_path)
    with pytest.raises(SystemExit) as raised:
        cli.main(["identity", "--directory", ""])

    assert raised.value.code == 2
    assert "never empty" in capsys.readouterr().err


def test_a_pairing_under_a_profile_that_is_a_path_touches_nothing(
    gate: FakeGate, tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The library's own refusal, which `api.pair` meets before `prepare` opens a file.
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setenv("XDG_CONFIG_HOME", str(tmp_path))

    with pytest.raises(ValueError, match="not a profile's name"):
        api.pair(
            port=gate.port,
            invitation="A" * 43,
            name="agent-invented",
            profile="../escaped",
        )

    assert not (tmp_path / "pykeepassgate").exists()
    assert not (tmp_path / "escaped").exists()
    assert gate.names == []
