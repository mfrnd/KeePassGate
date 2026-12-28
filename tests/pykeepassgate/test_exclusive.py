"""One operation at a time on an identity's directory, between programs and within one.

A pairing, a renewal, a revocation and a removal each look at the directory, wait for the gate and
mostly for a person, and then write or remove files there. The other program here is a real one, a
Python of its own, since the lock is the operating system's.
"""

from __future__ import annotations

import contextlib
import errno
import json
import os
import subprocess
import sys
import threading
import time
from collections.abc import Callable, Iterator
from concurrent.futures import ThreadPoolExecutor
from datetime import timedelta
from pathlib import Path
from typing import Any

import pytest
from cryptography import x509
from cryptography.hazmat.primitives import serialization

from pykeepassgate import api, cli, transport
from pykeepassgate import credentials as credentials_module
from pykeepassgate.client import GateClient
from pykeepassgate.errors import IdentityInUse, NotAdmitted, NotPaired, StorageError
from pykeepassgate.testing import Authority, FakeGate, Issued
from test_credentials import directory_link
from test_pairing import INVITATION
from test_renewal import Gate, bundle_for
from timeouts import PEER_TIMEOUT

#: Another program renewing the identity in the directory it is given.
RENEWING = """
import sys
from pathlib import Path
from pykeepassgate import api
api.GateClient.open(Path(sys.argv[1]), connection_timeout=60).renew()
"""


class Waiting(Gate):
    """A gate whose operator answers a renewal only once the test lets them."""

    def __init__(self, renewed: dict[str, Any]) -> None:
        super().__init__(renewed)
        self.asked_for = threading.Event()
        self.answer = threading.Event()

    def __call__(self, path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/renew":
            self.asked_for.set()
            self.answer.wait(PEER_TIMEOUT)
        return super().__call__(path, body, client)


@pytest.fixture
def directory(tmp_path: Path, gate: FakeGate, bundle: dict[str, Any]) -> Path:
    """The directory of an identity paired with the gate."""
    directory = tmp_path / "profiles" / "default"
    credentials_module.save(directory, gate.port, bundle)
    return directory


@pytest.fixture
def waiting(gate: FakeGate, authority: Authority, bundle: dict[str, Any]) -> Iterator[Waiting]:
    """The gate a renewal waits at, answered at the end of the test at the latest."""
    renewed = authority.issue(
        "agent-invented", x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH, "renewed.pem"
    )
    answering = Waiting(
        bundle_for(authority, renewed, "2127-01-02T03:04:05Z", client_key=bundle["clientKey"])
    )
    gate.handler = answering
    yield answering
    answering.answer.set()


@contextlib.contextmanager
def another_program(script: str, directory: Path) -> Iterator[subprocess.Popen[bytes]]:
    """Another program running `script` over the directory, ended with the test."""
    command = subprocess.Popen(  # noqa: S603
        [sys.executable, "-c", script, str(directory)], stderr=subprocess.PIPE
    )
    try:
        yield command
    finally:
        command.kill()
        command.wait()
        if command.stderr is not None:
            command.stderr.close()


def operations(directory: Path, port: int) -> dict[str, Callable[[], object]]:
    """Every operation that changes what an identity's directory holds."""
    client = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)
    return {
        "the pairing": lambda: api.pair(
            INVITATION, "agent-invented", port=port, directory=directory
        ),
        "the renewal": client.renew,
        "the removal": lambda: api.forget(directory),
        "the removal of what a renewal keeps": lambda: api.forget(
            credentials_module.beside(directory, "renewing")
        ),
    }


def test_every_operation_is_refused_while_another_program_renews(
    directory: Path, gate: FakeGate, waiting: Waiting, capsys: pytest.CaptureFixture[str]
) -> None:
    held = {name: (directory / name).read_bytes() for name in credentials_module.FILES}

    with another_program(RENEWING, directory) as renewing:
        assert waiting.asked_for.wait(PEER_TIMEOUT)
        before = len(gate.requests)

        for operation, run in operations(directory, gate.port).items():
            with pytest.raises(IdentityInUse) as refused:
                run()
            assert str(directory) in str(refused.value)
            assert " ".join(operation.split()[:2]) in str(refused.value)

        assert cli.main(["revoke", "--directory", str(directory)]) == cli.FAILED
        printed = capsys.readouterr()
        assert printed.out == ""
        assert f"{directory} is in use" in printed.err
        assert "the revocation did not start" in printed.err

        # Nothing was asked of the gate for any of them, and nothing there changed: what the
        # renewal opened to write into is as it was.
        assert len(gate.requests) == before
        assert {name: (directory / name).read_bytes() for name in credentials_module.FILES} == held

        # An ordinary request waits for nobody.
        requesting = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)
        assert requesting.identity()

        waiting.answer.set()
        _, wrong = renewing.communicate(timeout=PEER_TIMEOUT)
        assert renewing.returncode == 0, wrong.decode()

    assert api.load(directory).expires == "2127-01-02T03:04:05Z", (
        "the other program's renewal landed"
    )
    api.forget(directory)
    assert not directory.exists()


def test_a_program_killed_while_it_holds_the_directory_leaves_it_free(
    directory: Path, waiting: Waiting
) -> None:
    # The lock is the open file's, so the file left behind means nothing.
    with another_program(RENEWING, directory) as renewing:
        assert waiting.asked_for.wait(PEER_TIMEOUT)
        renewing.kill()
        renewing.wait()

    waiting.answer.set()
    assert directory.with_name("default.lock").exists()
    client = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)
    # The Python of a virtual environment on Windows runs another, which ends a moment after it.
    until = time.monotonic() + PEER_TIMEOUT
    while True:
        try:
            renewal = client.renew()
            break
        except IdentityInUse:
            assert time.monotonic() < until, "still held"
            time.sleep(0.05)

    assert renewal.retired is None
    assert directory.with_name("default.lock").exists(), "and is never removed"


def test_two_threads_of_one_program_exclude_each_other(
    directory: Path, gate: FakeGate, waiting: Waiting
) -> None:
    # A POSIX record lock belongs to the process, which would let both through.
    client = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)
    with ThreadPoolExecutor(1) as another:
        renewing = another.submit(client.renew)
        assert waiting.asked_for.wait(PEER_TIMEOUT)

        for run in (*operations(directory, gate.port).values(), client.renew):
            with pytest.raises(IdentityInUse):
                run()

        waiting.answer.set()
        assert renewing.result().retired is None


def test_a_removal_after_a_revocation_is_held_as_one_operation(
    directory: Path, waiting: Waiting
) -> None:
    # Held over both, so that another removal waits for neither, and the thread that holds it
    # removes the files as a step of its own.
    with ThreadPoolExecutor(1) as another, api.exclusive(directory, "giving it up"):
        GateClient.open(directory, connection_timeout=PEER_TIMEOUT).revoke_certificate()
        with pytest.raises(IdentityInUse):
            another.submit(api.forget, directory).result()
        api.forget(directory, held=True)

    assert not directory.exists()


def test_a_second_renewal_started_inside_the_first_is_refused(
    directory: Path, gate: FakeGate, waiting: Waiting
) -> None:
    # On the thread that holds the directory, by an `on_wait`, which wrote one renewed identity
    # over the other and lost its key.
    waiting.answer.set()
    waiting.renewal = (503, json.dumps({"error": "busy"}))
    again: list[pytest.ExceptionInfo[IdentityInUse]] = []

    def renewing(*_: object) -> None:
        with pytest.raises(IdentityInUse) as refused:
            GateClient.open(directory, connection_timeout=PEER_TIMEOUT).renew()
        again.append(refused)
        waiting.renewal = (200, json.dumps(waiting.renewed))

    client = GateClient.open(
        directory, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30, on_wait=renewing
    )

    assert client.renew().retired is None
    assert len(again) == 1
    assert api.load(directory).expires == "2127-01-02T03:04:05Z"


def linked(directory: Path) -> Path:
    """Another name for the directory: a junction on Windows, which any account may make."""
    link = directory.with_name("another name")
    directory_link(link, directory)
    try:
        link.stat()
    except OSError as error:
        # Windows can forbid a process to follow a junction an account without rights made.
        pytest.skip(f"no link can be followed here: {error}")

    return link


@pytest.mark.parametrize("name", ["a link", "renewing", "retired"])
def test_every_name_of_an_identity_is_held_by_the_same_lock(directory: Path, name: str) -> None:
    # Through a link, a revocation removed the files under a renewal that then wrote the only copy
    # of the new key into them.
    if name == "a link":
        other = linked(directory)
    else:
        other = credentials_module.beside(directory, name)
        other.mkdir()

    with api.exclusive(directory, "the test"), pytest.raises(IdentityInUse):
        api.forget(other)

    assert api.load(directory)


@pytest.mark.usefixtures("waiting")
def test_revoke_through_a_link_names_what_is_kept_beside_the_directory_itself(
    directory: Path, bundle: dict[str, Any], capsys: pytest.CaptureFixture[str]
) -> None:
    retired = credentials_module.beside(directory, "retired")
    credentials_module.save(retired, api.load(directory).port, bundle)

    assert cli.main(["revoke", "--directory", str(linked(directory)), "-o", "json"]) == 0
    assert json.loads(capsys.readouterr().out)["kept"] == [str(retired.resolve())]


def test_a_hold_ends_with_the_operation_though_a_program_it_started_has_the_file_open(
    directory: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A copy of the open file, as a child process inherits on POSIX, keeps a lock that is only
    # closed, and Windows lets go of such a lock some time later.
    lock, copies = credentials_module._lock, []

    def copied(descriptor: int) -> bool:
        copies.append(os.dup(descriptor))
        return lock(descriptor)

    monkeypatch.setattr(credentials_module, "_lock", copied)
    try:
        for _ in range(2):
            with api.exclusive(directory, "the test"):
                pass
    finally:
        for each in copies:
            os.close(each)


@pytest.mark.parametrize("command", ["identity", "a password that is asked for"])
def test_every_way_to_open_an_identity_waits_for_the_four_files_being_written(
    directory: Path, command: str
) -> None:
    def opening() -> object:
        if command == "identity":
            return cli.main(["identity", "--directory", str(directory)])
        return GateClient.open(directory, key_password=lambda: "not used")

    with ThreadPoolExecutor(1) as another:
        with credentials_module.unwritten(directory):
            opened = another.submit(opening)
            time.sleep(0.2)
            assert not opened.done()

        assert opened.result() is not None


def test_a_file_held_for_good_is_read_after_a_while(
    directory: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.setattr(credentials_module, "_SHORT_WAIT", 0.1)

    # Let go of before the other thread is waited for, so that an opening that waits for good ends.
    with ThreadPoolExecutor(1) as another, credentials_module.unwritten(directory):
        opened = another.submit(GateClient.open, directory).result(timeout=5.0)

    assert opened.credentials == api.load(directory)


def test_a_key_password_is_asked_for_once_everything_else_is_found_usable(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any]
) -> None:
    directory = tmp_path / "kept"
    credentials_module.save(directory, gate.port, bundle, key_password="correct horse")
    asked: list[str] = []

    def typing() -> str:
        asked.append("asked")
        return "correct horse"

    with pytest.raises(ValueError, match="connection_timeout"):
        GateClient.open(directory, key_password=typing, connection_timeout=-1)
    assert asked == []

    opened = GateClient.open(directory, key_password=typing)
    assert opened.credentials == api.load(directory)
    assert asked == ["asked"]

    (directory / credentials_module.AUTHORITY_FILE).write_bytes(b"")
    with pytest.raises(StorageError, match=r"authority\.pem"):
        GateClient.open(directory, key_password=typing)
    assert asked == ["asked"]


def test_opening_an_identity_waits_for_the_four_files_another_operation_is_writing(
    directory: Path, gate: FakeGate, waiting: Waiting, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Opened with two of the four written over, the identity was some of each, or a file cut
    # short, and the message was the message for a renewal that crashed.
    half, go_on = threading.Event(), threading.Event()
    write = credentials_module._write
    client = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)

    def pausing(path: Path, descriptor: int, content: bytes) -> None:
        if path == directory / credentials_module.AUTHORITY_FILE:
            os.ftruncate(descriptor, 0)
            half.set()
            go_on.wait(PEER_TIMEOUT)
        write(path, descriptor, content)

    monkeypatch.setattr(credentials_module, "_write", pausing)
    waiting.answer.set()
    with ThreadPoolExecutor(2) as others:
        renewing = others.submit(client.renew)
        assert half.wait(PEER_TIMEOUT)
        opening = others.submit(GateClient.open, directory, connection_timeout=PEER_TIMEOUT)
        time.sleep(0.2)
        assert not opening.done(), "it waits rather than reading half of each"
        go_on.set()

        assert opening.result().credentials.expires == "2127-01-02T03:04:05Z"
        assert renewing.result().retired is None


def test_an_identity_written_while_its_password_is_typed_is_opened_as_it_is_then(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], waiting: Waiting
) -> None:
    # The certificate was loaded once and named from a second read after the prompt, so a client
    # presented one certificate and called another its own.
    directory = tmp_path / "kept"
    credentials_module.save(directory, gate.port, bundle, key_password="correct horse")

    def typing() -> str:
        waiting.answer.set()
        GateClient.open(
            directory, connection_timeout=PEER_TIMEOUT, key_password="correct horse"
        ).renew()
        return "correct horse"

    opened = GateClient.open(directory, connection_timeout=PEER_TIMEOUT, key_password=typing)

    assert opened.credentials == api.load(directory)
    assert opened._presenting == opened.credentials.admission_key
    assert opened.identity().admission_key == opened._presenting, "and it is what it presents"


@pytest.mark.parametrize("expired", [False, True])
def test_a_client_kept_open_past_another_programs_renewal_is_told_to_open_it_again(
    directory: Path,
    waiting: Waiting,
    client_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    expired: bool,
) -> None:
    # Told to pair again, a person paired over the renewed identity, and told that nothing stored
    # was of any use, they removed it: the only key of a certificate the gate admits either way.
    waiting.answer.set()
    kept_open = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)
    GateClient.open(directory, connection_timeout=PEER_TIMEOUT).renew()
    waiting.refused.add(
        client_certificate.certificate.public_bytes(serialization.Encoding.DER)
    )
    if expired:
        kept_open._expires = transport.now() - timedelta(days=1)

    with pytest.raises(NotAdmitted, match="open the identity again") as refused:
        kept_open.identity()

    assert str(directory) in str(refused.value)
    assert "pair again" not in str(refused.value).lower()
    renewed = GateClient.open(directory, connection_timeout=PEER_TIMEOUT)
    assert renewed.identity()


def test_a_directory_nothing_is_stored_in_gets_no_lock_file(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    directory = tmp_path / "mistyped"

    api.forget(directory)
    assert cli.main(["revoke", "--directory", str(directory)]) == cli.FAILED
    assert "pair first" in capsys.readouterr().err
    with pytest.raises(NotPaired):
        api.exclusive(directory, "anything").__enter__()

    assert list(tmp_path.iterdir()) == []


def test_a_link_that_cannot_be_followed_is_named(
    directory: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    # A junction Windows will not follow is refused before this, by the `stat` that looks for the
    # directory. This is a path which `stat` follows and `resolve` does not.
    def refusing(path: Path) -> Path:
        raise OSError(errno.EACCES, "an untrusted mount point", str(path))

    monkeypatch.setattr(Path, "resolve", refusing)

    assert cli.main(["revoke", "--directory", str(directory)]) == cli.FAILED
    assert "could not be followed: " in capsys.readouterr().err
    with pytest.raises(StorageError, match="could not be followed: "):
        api.forget(directory)
    assert api.load(directory)


def test_a_lock_file_that_cannot_be_opened_is_named(directory: Path) -> None:
    lock = directory.with_name("default.lock")
    lock.unlink()
    lock.mkdir()

    with pytest.raises(StorageError, match=r"default\.lock could not be opened"):
        api.forget(directory)
    assert api.load(directory)


def test_an_identity_is_given_up_where_no_lock_file_can_be_made(
    directory: Path, waiting: Waiting, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A volume mounted under a root nobody may write to: the parent takes no lock file, and no
    # directory of a renewal's either.
    directory.with_name("default.lock").unlink()
    opened = os.open

    def refusing(path: Any, *rest: Any, **options: Any) -> int:
        if str(path).endswith(".lock"):
            raise PermissionError(errno.EACCES, "not here", str(path))
        return opened(path, *rest, **options)

    monkeypatch.setattr(os, "open", refusing)

    for writing in (
        GateClient.open(directory, connection_timeout=PEER_TIMEOUT).renew,
        lambda: api.pair(INVITATION, "agent-invented", port=1, directory=directory),
    ):
        with pytest.raises(StorageError, match=r"default\.lock could not be opened"):
            writing()
    assert not waiting.asked_for.is_set()

    assert cli.main(["revoke", "--directory", str(directory)]) == 0
    assert not directory.exists()


def test_a_file_system_without_locks_is_named_and_still_read_from(
    directory: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # cspell:ignore ENOSYS
    def refusing(descriptor: int) -> bool:
        raise OSError(errno.ENOSYS, "no locks here")

    monkeypatch.setattr(credentials_module, "_lock", refusing)

    with pytest.raises(StorageError, match=r"could not be locked: .*no locks here"):
        api.forget(directory)
    opened = GateClient.open(directory)
    assert opened.credentials == api.load(directory)
