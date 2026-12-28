"""The identity a paired client keeps, where it keeps it, and what it refuses to keep."""

from __future__ import annotations

import base64
import errno
import hashlib
import importlib
import json
import os
import stat
import sys
import threading
from pathlib import Path
from typing import Any

import pytest
from cryptography import x509
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.serialization import Encoding

from pykeepassgate import credentials, transport
from pykeepassgate.client import GateClient
from pykeepassgate.errors import NotPaired, ProtocolError, StorageError
from pykeepassgate.testing import Issued


def test_a_saved_bundle_is_written_as_the_pem_files_ssl_reads(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)

    # `ssl` reads a certificate and its key from one PEM file and nothing else, which is why the
    # PKCS#12 is converted once here rather than at every connection.
    identity = stored.identity.read_text("utf-8")
    assert "BEGIN CERTIFICATE" in identity
    assert "BEGIN PRIVATE KEY" in identity
    assert "BEGIN CERTIFICATE" in stored.authority.read_text("utf-8")


def test_the_details_a_person_reads_carry_nothing_secret(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # The file most likely to be opened, pasted or attached. The key and the gate key are in their
    # own files precisely so that this one can be shown to somebody.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    written = json.loads((stored.directory / credentials.DETAILS_FILE).read_text("utf-8"))

    assert set(written) == {"port", "subject", "database", "expires", "profiles", "clientKey"}
    assert bundle["gateKey"] not in json.dumps(written)
    assert bundle["identity"] not in json.dumps(written)


def test_the_gate_key_survives_the_round_trip(tmp_path: Path, bundle: dict[str, Any]) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    assert stored.gate_key == bytes(range(32))


def test_whether_the_key_is_under_a_password_is_read_off_its_label(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    plain = credentials.save(tmp_path / "plain", 45678, bundle)
    kept = credentials.save(tmp_path / "kept", 45678, bundle, key_password="not-a-real-one")

    assert plain.key_encrypted is False
    assert kept.key_encrypted is True


@pytest.mark.parametrize("password", [None, b"not-a-real-one"])
def test_a_key_openssl_wrote_in_its_older_form_is_read_as_every_request_reads_it(
    tmp_path: Path, bundle: dict[str, Any], password: bytes | None
) -> None:
    # `openssl ec` puts a password on a key in this form, and `ssl` opens it, so `identity` called
    # a key unreadable that every other command worked with.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    held = stored.identity.read_bytes()
    key = serialization.load_pem_private_key(held, password=None)
    stored.identity.write_bytes(
        held[: held.index(b"-----BEGIN PRIVATE KEY-----")]
        + key.private_bytes(
            serialization.Encoding.PEM,
            serialization.PrivateFormat.TraditionalOpenSSL,
            serialization.NoEncryption()
            if password is None
            else serialization.BestAvailableEncryption(password),
        )
    )

    assert stored.key_encrypted is (password is not None)
    assert credentials.holds_key(stored.identity.read_bytes())
    transport.paired_context(stored.authority, stored.identity, lambda: password or b"")


def test_an_identity_holding_no_key_is_neither_encrypted_nor_not(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # A file cut short after its certificate holds no key at all, and reporting that as
    # "not encrypted" would send whoever reads it looking in the wrong place.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    held = stored.identity.read_text("utf-8")
    stored.identity.write_text(held[: held.index("-----BEGIN PRIVATE KEY-----")], "utf-8")

    with pytest.raises(StorageError, match=credentials.IDENTITY_FILE):
        _ = stored.key_encrypted


def test_key_encrypted_of_an_identity_that_has_gone_is_a_storage_error(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    stored.identity.unlink()

    with pytest.raises(StorageError, match="will not read"):
        _ = stored.key_encrypted


def test_the_admission_key_is_the_digest_the_plugin_keys_the_record_on(
    tmp_path: Path, bundle: dict[str, Any], client_certificate: Issued
) -> None:
    # `CertificateDigest` on the plugin's side: SHA-256 over the certificate's DER, sixty-four
    # characters of lower case hex, which is what every line of the audit file names a
    # certificate by.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    der = client_certificate.certificate.public_bytes(Encoding.DER)

    assert stored.admission_key == hashlib.sha256(der).hexdigest()
    assert stored.admission_key == stored.admission_key.lower()
    assert len(stored.admission_key) == 64


def test_the_client_key_stored_is_the_key_the_gate_sent(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # The gate assigns the key and writes it into the admission record, so what is stored is what
    # it sent. The fixture's key is a written down value that no digest of the certificate is, so
    # a client making a key of its own would store some other value.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)

    assert stored.client_key == bundle["clientKey"]
    assert credentials.load(stored.directory).client_key == bundle["clientKey"]
    written = json.loads((stored.directory / credentials.DETAILS_FILE).read_text("utf-8"))
    assert written["clientKey"] == bundle["clientKey"]


_MISSING = object()


@pytest.mark.parametrize(
    "client_key",
    [_MISSING, None, 42, "C1" * 32, "c1" * 31, "g1" * 32],
    ids=["missing", "null", "a number", "upper case", "too short", "not hex"],
)
def test_a_bundle_without_a_client_key_the_gate_writes_is_refused_and_nothing_is_written(
    tmp_path: Path, bundle: dict[str, Any], client_key: object
) -> None:
    # Refused as a bundle missing a secret is, since nothing else names this client as the
    # operator knows it, and before anything is written: into a directory of its own, which is
    # left empty, and over an identity already there, which is left exactly as it was.
    broken = dict(bundle)
    if client_key is _MISSING:
        del broken["clientKey"]
    else:
        broken["clientKey"] = client_key

    fresh = tmp_path / "fresh"
    with pytest.raises(ProtocolError, match="clientKey"):
        credentials.save(fresh, 45678, broken)

    assert not fresh.exists() or list(fresh.iterdir()) == []

    where = tmp_path / "kept"
    credentials.save(where, 45678, bundle)
    held = {name: (where / name).read_bytes() for name in credentials.FILES}

    with pytest.raises(ProtocolError, match="clientKey"):
        credentials.save(where, 45679, broken)

    assert {name: (where / name).read_bytes() for name in credentials.FILES} == held


def test_the_admission_key_of_a_key_kept_under_a_password_needs_no_password(
    tmp_path: Path, bundle: dict[str, Any], client_certificate: Issued
) -> None:
    # It is read off the certificate, which is never encrypted, so `identity` can print it without
    # asking anybody for anything.
    stored = credentials.save(tmp_path / "kept", 45678, bundle, key_password="not-a-real-one")
    der = client_certificate.certificate.public_bytes(Encoding.DER)

    assert stored.admission_key == hashlib.sha256(der).hexdigest()


def test_an_identity_with_no_certificate_in_it_has_no_admission_key(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    stored.identity.write_text("not a certificate", "utf-8")

    with pytest.raises(StorageError, match=credentials.IDENTITY_FILE):
        _ = stored.admission_key


def test_loading_returns_the_saved_credentials(tmp_path: Path, bundle: dict[str, Any]) -> None:
    saved = credentials.save(tmp_path / "kept", 45678, bundle)
    loaded = credentials.load(tmp_path / "kept")

    assert loaded == saved
    assert loaded.subject == "CN=agent-invented"
    assert loaded.profiles == ("reader",)
    assert loaded.port == 45678


def test_loading_names_the_directory_that_holds_no_paired_client(tmp_path: Path) -> None:
    with pytest.raises(NotPaired, match="no paired client") as refused:
        credentials.load(tmp_path / "nothing")

    assert str(tmp_path / "nothing") in str(refused.value)


def test_a_pairing_killed_while_it_waited_leaves_nothing_paired(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # The four files are made before the gate is asked, and a killed process takes none away. Read
    # as damage, a program that pairs on `NotPaired` never did.
    where = tmp_path / "kept"
    where.mkdir()
    for name in credentials.FILES:
        (where / name).touch()

    with pytest.raises(NotPaired, match="pair first"):
        credentials.load(where)

    credentials.save(where, 45678, bundle)
    (where / credentials.DETAILS_FILE).write_bytes(b"")
    with pytest.raises(StorageError, match="will not read") as damaged:
        credentials.load(where)
    assert not isinstance(damaged.value, NotPaired), "an identity beside it is damage"


def test_a_directory_this_account_may_not_look_into_is_not_called_unpaired(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    status = Path.stat

    def refusing(self: Path, *, follow_symlinks: bool = True) -> os.stat_result:
        if self.parent == stored.directory:
            raise PermissionError(13, "not for this account", str(self))
        return status(self, follow_symlinks=follow_symlinks)

    monkeypatch.setattr(Path, "stat", refusing)

    with pytest.raises(StorageError, match="not for this account") as refused:
        credentials.load(stored.directory)
    assert not isinstance(refused.value, NotPaired)


def test_nothing_stored_is_this_librarys_to_name_and_nobody_elses(tmp_path: Path) -> None:
    # A `StorageError`, so one `except GateError` holds it with everything else this client
    # raises, and not a `FileNotFoundError` as well: a caller written against the standard
    # library's tree would otherwise catch it there and nowhere else.
    with pytest.raises(StorageError) as refused:
        credentials.load(tmp_path / "nothing")

    assert not isinstance(refused.value, FileNotFoundError)
    assert not isinstance(refused.value, OSError)


def test_forgetting_an_identity_takes_its_files_and_its_directory(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)

    credentials.forget(stored.directory)

    assert not stored.directory.exists()
    with pytest.raises(NotPaired):
        credentials.load(stored.directory)


def test_forgetting_an_identity_leaves_whatever_else_shares_its_directory(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Four files are this client's and nothing else is, so somebody's own notes beside them, or a
    # directory given with --directory that holds more, stay exactly where they were.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    (stored.directory / "notes.txt").write_text("somebody's own", "utf-8")

    credentials.forget(stored.directory)

    assert sorted(path.name for path in stored.directory.iterdir()) == ["notes.txt"]


def test_forgetting_what_is_already_gone_is_not_an_error(tmp_path: Path) -> None:
    credentials.forget(tmp_path / "never")
    credentials.forget(tmp_path / "never")


@pytest.mark.parametrize("answer", ["as this platform answers", "as Linux answers"])
def test_forgetting_a_name_that_is_a_file_rather_than_a_directory_is_not_an_error(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, answer: str
) -> None:
    # A file there holds none of the four files. Linux refuses each file under it with
    # `NotADirectoryError`, where Windows answers that the file is not found, and that was refused
    # as four files that could not be removed, on Linux alone. The platform's name for that
    # error: cspell:ignore ENOTDIR
    blocking = tmp_path / "kept"
    blocking.write_bytes(b"in the way")
    if answer == "as Linux answers":
        unlink = Path.unlink

        def refusing(self: Path, missing_ok: bool = False) -> None:
            if self.parent == blocking:
                raise NotADirectoryError(errno.ENOTDIR, "Not a directory", str(self))
            unlink(self, missing_ok=missing_ok)

        monkeypatch.setattr(Path, "unlink", refusing)

    credentials.forget(blocking)

    held = blocking.read_bytes()
    assert held == b"in the way"


def held_open(monkeypatch: pytest.MonkeyPatch, path: Path) -> None:
    """Refuse to remove `path` once, as Windows refuses a file an antivirus scanner holds open.

    Every other file is removed as ever, so `forget` takes away whatever it reaches before it.
    """
    unlink = Path.unlink
    held = [path]

    def refusing(self: Path, missing_ok: bool = False) -> None:
        if self in held:
            held.remove(self)
            raise PermissionError(13, "in use by another process", str(self))
        unlink(self, missing_ok=missing_ok)

    monkeypatch.setattr(Path, "unlink", refusing)


@pytest.mark.parametrize("held", credentials.FILES)
def test_forgetting_goes_on_past_a_file_held_open_and_leaves_that_file_alone(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch, held: str
) -> None:
    # A removal that stopped at the first file held open left every file it had not reached, which
    # was the whole identity where the file held was the first it reached. A certificate given up
    # with `revoke --directory` was left that way too, and a renewal then advised putting it in
    # place. Taken away last, `client.json` stayed beside part of the files it describes, which a
    # renewal read as a renewed identity the gate admits. Now only the file held is left, and `load`
    # reads it as no identity. An `identity.pem` left alone is what a renewal names,
    # `test_renewal.py`.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    held_open(monkeypatch, stored.directory / held)

    with pytest.raises(StorageError, match="could not be removed") as refused:
        credentials.forget(stored.directory)

    assert str(refused.value).startswith(str(stored.directory / held))
    assert [path.name for path in stored.directory.iterdir()] == [held]
    if held != credentials.DETAILS_FILE:
        with pytest.raises(NotPaired):
            credentials.load(stored.directory)


def test_forgetting_takes_the_certificate_first_and_what_describes_it_next(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    # A crash or a power loss between two removals leaves what the removals had not reached. With
    # `identity.pem` first, that is never a certificate: a renewal writes over what is left rather
    # than naming a certificate given up already as a certificate nothing can present.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    unlink = Path.unlink
    taken: list[str] = []

    def recording(self: Path, missing_ok: bool = False) -> None:
        taken.append(self.name)
        unlink(self, missing_ok=missing_ok)

    monkeypatch.setattr(Path, "unlink", recording)
    credentials.forget(stored.directory)

    assert taken[:2] == [credentials.IDENTITY_FILE, credentials.DETAILS_FILE]
    assert sorted(taken) == sorted(credentials.FILES)


@pytest.mark.parametrize("password", [None, "an invented password"], ids=["plain", "encrypted"])
def test_an_identity_holds_a_key_only_where_its_certificate_and_the_whole_key_are_there(
    tmp_path: Path, bundle: dict[str, Any], password: str | None
) -> None:
    # An identity that a renewal keeps beside another is worth keeping for its key alone. The key is
    # read up to its end and not opened, so an encrypted key is whole without its password.
    stored = credentials.save(tmp_path / "kept", 45678, bundle, key_password=password)
    held = stored.identity.read_bytes()
    key = held.index(b"-----BEGIN", 1)

    assert credentials.holds_key(held)
    assert not credentials.holds_key(held[: len(held) - 40]), "the key cut short"
    assert not credentials.holds_key(held[:key]), "the certificate alone"
    assert not credentials.holds_key(held[key:]), "the key alone"


@pytest.mark.skipif(sys.platform == "win32", reason="Windows decides this with an ACL instead")
def test_the_key_is_readable_by_its_owner_and_nobody_else(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    assert stat.S_IMODE(stored.identity.stat().st_mode) == 0o600
    assert stat.S_IMODE(stored.directory.stat().st_mode) == 0o700


def test_only_the_directories_this_created_are_narrowed(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    # The parent of whatever was named used to be narrowed as well, so `--directory ~/agent`
    # changed the mode of a home directory and `--directory /tmp/kept` raised out of `chmod`
    # with the invitation already spent and the record already saved. Asserted on the call
    # rather than on the mode, so that it holds on Windows too, which decides a directory with
    # an ACL and reports every one of them alike. The test below asks the mode itself, where
    # there is one to ask.
    narrowed: list[Path] = []
    chmod = Path.chmod

    def record(self: Path, mode: int, *, follow_symlinks: bool = True) -> None:
        narrowed.append(self)
        chmod(self, mode, follow_symlinks=follow_symlinks)

    monkeypatch.setattr(Path, "chmod", record)
    beside = credentials.save(tmp_path / "kept", 45678, bundle)
    under = credentials.save(tmp_path / "made" / "kept", 45678, bundle)

    assert tmp_path not in narrowed, "the directory the caller pointed at is not this one to change"
    assert beside.directory in narrowed
    assert tmp_path / "made" in narrowed, "a directory nothing else knows about is still this one's"
    assert under.directory in narrowed


@pytest.mark.skipif(sys.platform == "win32", reason="Windows decides this with an ACL instead")
def test_a_parent_that_was_already_there_keeps_the_mode_it_had(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # The same claim where the platform can be asked directly. A parent this process cannot
    # narrow is the same case: nothing is attempted on it, so nothing fails on it either.
    parent = tmp_path / "shared"
    parent.mkdir()
    parent.chmod(0o755)

    credentials.save(parent / "kept", 45678, bundle)

    assert stat.S_IMODE(parent.stat().st_mode) == 0o755


def test_the_names_a_save_creates_are_flushed_with_the_directories_holding_them(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    # On POSIX a name is its directory's data, and flushing only the files left every name a
    # first pairing made to the system's cache, where a power loss could take the identity away.
    # Windows opens no directory to flush, and nothing there is attempted.
    # cspell:ignore fstat
    flushed: list[Any] = []
    fsync = os.fsync

    def record(descriptor: int) -> None:
        status = os.fstat(descriptor)
        flushed.append(
            (status.st_dev, status.st_ino) if stat.S_ISDIR(status.st_mode) else "file"
        )
        fsync(descriptor)

    def node(path: Path) -> tuple[int, int]:
        status = path.stat()
        return status.st_dev, status.st_ino

    monkeypatch.setattr(os, "fsync", record)
    stored = credentials.save(tmp_path / "made" / "kept", 45678, bundle)

    # Each directory made into the one above it while it is prepared, and the identity's own
    # then as well, to learn whether it can be, and once its four files are in it.
    made = [node(tmp_path / "made"), node(tmp_path)]
    kept = node(stored.directory)
    expected = ["file"] * 4 if os.name == "nt" else [*made, kept, *["file"] * 4, kept]
    assert flushed == expected


@pytest.mark.skipif(sys.platform == "win32", reason="Windows flushes no directory")
def test_a_directory_that_cannot_be_flushed_is_refused_in_this_librarys_terms(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    fsync = os.fsync

    def refuse(descriptor: int) -> None:
        if stat.S_ISDIR(os.fstat(descriptor).st_mode):
            raise OSError("refused")
        fsync(descriptor)

    monkeypatch.setattr(os, "fsync", refuse)

    with pytest.raises(StorageError, match="could not be flushed to the disk"):
        credentials.save(tmp_path / "kept", 45678, bundle)


def test_a_directory_already_there_that_cannot_be_flushed_is_refused_before_it_is_opened(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Only a directory made for the pairing was flushed before the gate was asked, so one already
    # there was refused once the invitation was spent and the identity stored whole.
    where = tmp_path / "kept"
    where.mkdir()

    def refusing(directory: Path) -> None:
        raise StorageError(f"{directory} could not be flushed to the disk: refused")

    monkeypatch.setattr(credentials, "_flush", refusing)

    with pytest.raises(StorageError, match="could not be flushed"):
        credentials.prepare(where)
    assert list(where.iterdir()) == []


@pytest.mark.parametrize("existed", [False, True])
def test_a_write_that_fails_leaves_no_part_of_a_secret_in_a_file_it_made(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, existed: bool
) -> None:
    path = tmp_path / "fetched.bin"
    if existed:
        path.write_bytes(b"what was there")
    real = os.write

    def full(descriptor: int, content: bytes) -> int:
        if len(content) < 100:
            raise OSError("no space")
        return real(descriptor, content[:50])

    monkeypatch.setattr(os, "write", full)

    with pytest.raises(StorageError, match="no space"):
        credentials.write_owner_only(path, bytes(100))
    assert path.exists() is existed


#: Marks a member of a damaged bundle as taken out rather than replaced.
ABSENT = object()


@pytest.mark.parametrize(
    ("member", "value", "refusal"),
    [
        ("identity", ABSENT, "identity"),
        ("authority", ABSENT, "authority"),
        ("gateKey", ABSENT, "gateKey"),
        ("identity", "not base64 at all", "not base64"),
        # `CA.md` §204, and `AuthorityMaterial.SniKeyLength` refusing anything else on the other
        # side. A short one names every connection this client makes, and fails much later as a
        # handshake nobody can account for.
        ("gateKey", base64.b64encode(bytes(1)).decode(), "32 bytes, not 1"),
        # `list("reader")` is six profiles, and `identity` would show the operator all six as
        # though somebody had approved them.
        ("profiles", "reader", "not a list of names"),
    ],
    ids=[
        "a bundle missing a secret is refused rather than half written, identity",
        "a bundle missing a secret is refused rather than half written, authority",
        "a bundle missing a secret is refused rather than half written, gateKey",
        "a bundle whose identity is not base64 is refused",
        "a gate key of the wrong length is refused",
        "profiles that are not a list are refused",
    ],
)
def test_a_bundle_with_a_damaged_member_is_refused(
    tmp_path: Path, bundle: dict[str, Any], member: str, value: object, refusal: str
) -> None:
    if value is ABSENT:
        del bundle[member]
    else:
        bundle[member] = value

    with pytest.raises(ProtocolError, match=refusal):
        credentials.save(tmp_path / "kept", 45678, bundle)


def test_credentials_live_somewhere_per_profile(monkeypatch: pytest.MonkeyPatch) -> None:
    # A client paired with two databases holds two identities, and they are not interchangeable.
    one = credentials.default_directory("one")
    other = credentials.default_directory("other")

    assert one != other
    assert one.parent == other.parent


@pytest.mark.parametrize(
    "name",
    [
        "",
        ".",
        "..",
        "...",
        "../escaped",
        "a/b",
        "a\\b",
        "/elsewhere/entirely",
        "C:elsewhere",
        "a\0b",
        "work.",
        "work ",
        "agent one",
        " work",
        "a?b",
        "a*b",
        "a<b>",
        'a"b',
        "a|b",
        "a\tb",
        "a\nb",
        # A letter beyond ASCII: cspell:ignore émile
        "émile",
        "work.retired",
        "work.renewing",
        "build.v2",
        ".hidden",
    ],
)
def test_a_profile_beyond_letters_digits_hyphens_and_underscores_is_refused(name: str) -> None:
    # Joined, `..` or a separator stored the identity beside or above the other profiles, an
    # absolute path replaced the place altogether, and `identity` read it back from there as
    # though it were a profile. Windows stores a name without a trailing dot or space, which
    # makes `...` the directory every profile lives in and `work.` the same identity as `work`,
    # and refuses `?`, `*` and the rest only once the directory is being made. And a dot names
    # what the client keeps beside a profile: a profile called `work.retired` was where a renewal
    # of `work` keeps the identity it renewed from, and that renewal revoked it and removed its
    # files.
    with pytest.raises(ValueError, match="not a profile's name"):
        credentials.default_directory(name)


@pytest.mark.parametrize("name", ["CON", "nul", "Aux", "PRN", "COM1", "lpt9", "COM0"])
def test_a_profile_that_windows_reads_as_a_device_is_refused_everywhere(name: str) -> None:
    with pytest.raises(ValueError, match="as a device"):
        credentials.default_directory(name)


def test_every_name_of_letters_digits_hyphens_and_underscores_is_a_profile() -> None:
    named = ("default", "work", "agent-one", "build_v2", "_hidden", "A-1_b", "CONSOLE", "COM10")
    for name in named:
        assert credentials.default_directory(name).name == name


def test_an_authority_that_is_not_a_certificate_leaves_the_old_identity_alone(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Everything is read before anything is written, because a bundle refused halfway destroys a
    # working identity and the invitation that produced it is spent either way.
    where = tmp_path / "kept"
    first = credentials.save(where, 45678, bundle)
    before = first.identity.read_bytes()

    broken = dict(bundle)
    broken["authority"] = base64.b64encode(b"not a certificate at all").decode()

    with pytest.raises(ProtocolError, match="not a certificate"):
        credentials.save(where, 45678, broken)

    assert first.identity.read_bytes() == before
    assert credentials.load(where).subject == first.subject


def test_a_gate_key_that_is_not_base64_leaves_the_old_identity_alone(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # The second and narrower window: `gateKey` used to be validated by the very call that wrote
    # it, one line after the identity had already been replaced.
    where = tmp_path / "kept"
    before = credentials.save(where, 45678, bundle).identity.read_bytes()

    broken = dict(bundle)
    broken["gateKey"] = "not base64 at all"

    with pytest.raises(ProtocolError, match="not base64"):
        credentials.save(where, 45678, broken)

    assert (where / credentials.IDENTITY_FILE).read_bytes() == before


def test_a_first_pairing_that_is_refused_leaves_no_orphaned_key(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Nothing would ever clean this up: `load` refuses a directory with no `client.json`, and the
    # invitation is spent.
    where = tmp_path / "fresh"
    broken = dict(bundle)
    broken["authority"] = base64.b64encode(b"not a certificate at all").decode()

    with pytest.raises(ProtocolError):
        credentials.save(where, 45678, broken)

    assert not where.exists() or list(where.iterdir()) == []


@pytest.mark.parametrize(
    ("member", "empty"),
    [("subject", None), ("database", None), ("expires", None), ("profiles", None), ("expires", "")],
)
def test_a_bundle_that_leaves_a_required_member_empty_is_refused(
    tmp_path: Path, bundle: dict[str, Any], member: str, empty: str | None
) -> None:
    bundle[member] = empty

    with pytest.raises(ProtocolError, match=member):
        credentials.save(tmp_path / "kept", 45678, bundle)


def test_the_authority_is_written_as_the_certificate_it_parsed(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Rather than as base64 wrapped in PEM markers, which stores whatever arrived and fails at the
    # next handshake as an `SSLError`. That is an `OSError`, and so outside this library's
    # hierarchy.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)

    written = x509.load_pem_x509_certificate(stored.authority.read_bytes())
    assert written.public_bytes(Encoding.DER) == base64.b64decode(bundle["authority"])


#: The details `save` writes, for a case below to spoil one member of.
WRITTEN = {
    "port": 45678,
    "subject": "CN=agent-invented",
    "database": "abcdef01",
    "expires": "2027-08-15T09:00:00Z",
    "profiles": ["reader"],
    "clientKey": "3a" * 32,
}


@pytest.mark.parametrize(
    ("written", "because"),
    [
        ("{not json at all", "will not read"),
        # Nested deeper than the decoder's stack allows, which is `RecursionError` there.
        ("[" * 100_000, "will not read"),
        ("[]", "not what this client wrote"),
        ('{"subject": "x"}', "names no port"),
        ('{"port": "not a number"}', "names no port"),
        # A port TCP does not have, and three that `int` would have taken for one.
        (json.dumps({**WRITTEN, "port": 0}), "names no port"),
        (json.dumps({**WRITTEN, "port": 65536}), "names no port"),
        (json.dumps({**WRITTEN, "port": "45678"}), "names no port"),
        (json.dumps({**WRITTEN, "port": 45678.5}), "names no port"),
        (json.dumps({**WRITTEN, "port": True}), "names no port"),
        # `tuple` over a string is one profile per letter, and a list of anything else is a
        # `TypeError` out of `identity`: the two cases `save` refuses on the way in.
        (json.dumps({**WRITTEN, "profiles": "reader"}), "profiles"),
        (json.dumps({**WRITTEN, "profiles": ["reader", 7]}), "profiles"),
        # `str` makes a `null` the four letters `None`.
        (json.dumps({**WRITTEN, "subject": None}), "no subject"),
        (json.dumps({key: value for key, value in WRITTEN.items() if key != "expires"}), "expires"),
        # Required like the rest, with no older file to read without it, and held to a digest:
        # upper case or a short one is not what `save` writes.
        (
            json.dumps({key: value for key, value in WRITTEN.items() if key != "clientKey"}),
            "no client key",
        ),
        (json.dumps({**WRITTEN, "clientKey": None}), "no client key"),
        (json.dumps({**WRITTEN, "clientKey": "3A" * 32}), "no client key"),
        (json.dumps({**WRITTEN, "clientKey": "3a" * 31}), "no client key"),
    ],
)
def test_a_client_file_that_will_not_read_is_refused_in_this_librarys_terms(
    tmp_path: Path, bundle: dict[str, Any], written: str, because: str
) -> None:
    # A partial write, a full disk, an edit by hand. Left alone these arrive as `JSONDecodeError`,
    # `TypeError`, `KeyError` and `ValueError`: four ways past a caller promised one root.
    where = tmp_path / "kept"
    credentials.save(where, 45678, bundle)
    (where / credentials.DETAILS_FILE).write_text(written, encoding="utf-8")

    with pytest.raises(StorageError, match=because):
        credentials.load(where)


def test_a_gate_key_that_will_not_read_is_refused_the_same_way(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # Read on every request rather than snapshotted, so an `OSError` here reaches a caller in the
    # middle of a session rather than at `load`.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    (stored.directory / credentials.GATE_KEY_FILE).unlink()

    with pytest.raises(StorageError, match="will not read"):
        _ = stored.gate_key


@pytest.mark.parametrize("length", [0, 5, 33])
def test_a_gate_key_of_the_wrong_length_on_the_disk_is_damage_named_by_its_file(
    tmp_path: Path, bundle: dict[str, Any], length: int
) -> None:
    # A re-pair cut short at its second file leaves such a key beside a whole `client.json`, and
    # HMAC takes a key of any length, so every name was built under the wrong key and every
    # connection was an EOF nothing on this side explained as a damaged file.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    (stored.directory / credentials.GATE_KEY_FILE).write_bytes(bytes(length))

    with pytest.raises(StorageError, match=rf"gate\.key holds {length} bytes"):
        _ = stored.gate_key
    with pytest.raises(StorageError, match="damaged"):
        GateClient(stored)


@pytest.mark.skipif(os.name != "nt", reason="the roaming distinction is a Windows one")
def test_the_secrets_do_not_follow_a_roaming_profile(monkeypatch: pytest.MonkeyPatch) -> None:
    # An unencrypted private key and a gate key live here, and `%APPDATA%` is copied to a domain
    # file server at logoff wherever a roaming profile or folder redirection is configured.
    monkeypatch.setenv("LOCALAPPDATA", str(Path("C:/local")))
    monkeypatch.setenv("APPDATA", str(Path("C:/roaming")))

    assert credentials.default_directory("one").is_relative_to(Path("C:/local"))


@pytest.mark.skipif(os.name == "nt", reason="XDG_CONFIG_HOME is read where LOCALAPPDATA is not")
def test_a_relative_config_home_is_ignored_and_an_absolute_path_is_used(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # A relative value names another directory from every working directory, so a pairing made
    # from one was not found by `identity` run from another.
    monkeypatch.setenv("HOME", str(tmp_path))

    monkeypatch.setenv("XDG_CONFIG_HOME", "relative/xdg")
    assert credentials.default_directory("one") == tmp_path / ".config" / "pykeepassgate" / "one"

    monkeypatch.setenv("XDG_CONFIG_HOME", str(tmp_path / "xdg"))
    assert credentials.default_directory("one") == tmp_path / "xdg" / "pykeepassgate" / "one"


def test_a_file_that_cannot_be_written_is_refused_in_this_librarys_terms(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    # A full disk, or anything else `prepare` could not see coming. Left alone this is an
    # `OSError` out of `save`, which is not a `GateError`, and the command line would end in a
    # traceback rather than an exit code.
    where = tmp_path / "kept"

    def full(descriptor: int, content: Any) -> int:
        raise OSError(28, "No space left on device")

    monkeypatch.setattr(os, "write", full)

    with pytest.raises(StorageError, match="could not be written"):
        credentials.save(where, 45678, bundle)
    assert list(where.iterdir()) == [], "the files created before the failure are removed"


def test_a_directory_that_is_a_file_is_refused_in_this_librarys_terms(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # `mkdir(exist_ok=True)` still raises `FileExistsError` when the name is taken by a file,
    # and a parent this user cannot create under raises `PermissionError`: two ways past a
    # caller who was promised one root to catch.
    where = tmp_path / "taken"
    where.write_text("x")

    with pytest.raises(StorageError, match="cannot hold credentials"):
        credentials.prepare(where)
    with pytest.raises(StorageError, match="cannot hold credentials"):
        credentials.save(where, 45678, bundle)


def test_preparing_makes_the_directory_and_writes_nothing_into_it(tmp_path: Path) -> None:
    where = tmp_path / "made" / "kept"

    with credentials.prepare(where):
        assert where.is_dir()
        assert all((where / name).read_bytes() == b"" for name in credentials.FILES)

    assert list(where.iterdir()) == [], "a file opening created goes if nothing was written"


def test_preparing_leaves_an_identity_already_there_as_it_was(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    before = {path.name: path.read_bytes() for path in stored.directory.iterdir()}

    # Opened for writing and held, and still not truncated: the pairing may yet be refused.
    with credentials.prepare(stored.directory):
        assert {path.name: path.read_bytes() for path in stored.directory.iterdir()} == before

    assert {path.name: path.read_bytes() for path in stored.directory.iterdir()} == before


def test_a_directory_that_refuses_a_file_is_refused_before_anything_is_spent(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The check opens the files rather than calling `os.access`, which on Windows reads only the
    # read-only attribute and allows a directory whose ACL refuses.
    where = tmp_path / "kept"
    opening = os.open

    def refuse(path: Any, flags: int, *rest: Any) -> int:
        if Path(path).name == credentials.AUTHORITY_FILE:
            raise PermissionError("denied")
        return opening(path, flags, *rest)

    monkeypatch.setattr(os, "open", refuse)

    with pytest.raises(StorageError, match="denied"):
        credentials.prepare(where)
    assert list(where.iterdir()) == [], "the two it did open are taken away again"


def test_a_file_already_there_is_left_where_one_beside_it_is_refused(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    kept = stored.identity.read_bytes()
    stored.authority.unlink()
    opening = os.open

    def refuse(path: Any, flags: int, *rest: Any) -> int:
        if Path(path).name == credentials.DETAILS_FILE:
            raise PermissionError("denied")
        return opening(path, flags, *rest)

    monkeypatch.setattr(os, "open", refuse)

    with pytest.raises(StorageError, match="denied"):
        credentials.prepare(stored.directory)
    assert stored.identity.read_bytes() == kept
    assert not stored.authority.exists(), "created by opening, so taken away again"


def test_a_name_that_is_not_a_file_is_refused_before_anything_is_spent(tmp_path: Path) -> None:
    where = tmp_path / "kept"
    (where / credentials.AUTHORITY_FILE).mkdir(parents=True)

    with pytest.raises(StorageError, match="not a file this client can replace"):
        credentials.prepare(where)


def test_a_file_that_will_not_be_replaced_is_refused_before_anything_is_spent(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    stored.authority.chmod(stat.S_IRUSR)

    try:
        with pytest.raises(StorageError, match="not a file this client can replace"):
            credentials.prepare(stored.directory)
    finally:
        stored.authority.chmod(stat.S_IRUSR | stat.S_IWUSR)


def test_a_directory_another_account_could_write_into_is_not_this_clients() -> None:
    # Pure, so that the refusal is pinned on Windows as well, where `geteuid` does not exist and
    # the check itself is never asked; the test below asks it where the platform has modes.
    assert credentials._shared(stat.S_IFDIR | 0o700, 1000, 1000) == ""
    assert credentials._shared(stat.S_IFDIR | 0o755, 1000, 1000) == ""
    assert "another account" in credentials._shared(stat.S_IFDIR | 0o700, 0, 1000)
    assert "mode 770" in credentials._shared(stat.S_IFDIR | 0o770, 1000, 1000)
    assert "mode 777" in credentials._shared(stat.S_IFDIR | 0o777, 1000, 1000)


@pytest.mark.skipif(sys.platform == "win32", reason="Windows decides this with an ACL instead")
def test_a_shared_directory_is_refused_by_its_mode_without_the_flag(tmp_path: Path) -> None:
    where = tmp_path / "shared"
    where.mkdir()
    where.chmod(0o777)

    with pytest.raises(StorageError, match="other accounts may write to it"):
        credentials.prepare(where)


@pytest.fixture
def stranger(monkeypatch: pytest.MonkeyPatch) -> None:
    """Every directory belongs to another account, which is the one refusal the flag waives.

    Pretended rather than arranged, so that it runs on Windows as well, where `geteuid` does not
    exist and the check is never asked: what this pins is the parameter's plumbing, and the
    tests marked for POSIX pin the check itself.
    """
    monkeypatch.setattr(os, "geteuid", lambda: 4242, raising=False)


def test_the_shared_directory_refusal_names_the_way_past_it(tmp_path: Path, stranger: None) -> None:
    with pytest.raises(StorageError, match="another account") as refused:
        credentials.prepare(tmp_path)

    assert "allow_shared_directory" in str(refused.value)
    assert "--allow-shared-directory on pair or renew" in str(refused.value)


def test_a_directory_a_renewal_keeps_beside_names_what_mends_it_and_no_flag(
    tmp_path: Path, stranger: None
) -> None:
    # The flag never waives one of these, so naming it sent a person round in a circle.
    for waived in (False, True):
        with pytest.raises(StorageError, match="another account") as refused:
            credentials.prepare(tmp_path, allow_shared_directory=waived, beside=True)

        assert "remove it or make it this account's alone" in str(refused.value)
        assert "allow" not in str(refused.value)


def test_the_shared_directory_flag_allows_a_directory_of_another_account(
    tmp_path: Path, bundle: dict[str, Any], stranger: None
) -> None:
    where = tmp_path / "kept"
    where.mkdir()

    with credentials.prepare(where, allow_shared_directory=True):
        pass
    with pytest.raises(StorageError, match="another account"):
        credentials.save(where, 45678, bundle)

    stored = credentials.save(where, 45678, bundle, allow_shared_directory=True)
    assert stored.identity.is_file()


def test_the_shared_directory_flag_waives_no_other_refusal(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, stranger: None
) -> None:
    taken = tmp_path / "taken"
    taken.write_text("x")
    with pytest.raises(StorageError, match="cannot hold credentials"):
        credentials.prepare(taken, allow_shared_directory=True)

    where = tmp_path / "kept"
    (where / credentials.AUTHORITY_FILE).mkdir(parents=True)
    with pytest.raises(StorageError, match="not a file this client can replace"):
        credentials.prepare(where, allow_shared_directory=True)

    def refuse(path: Any, flags: int, mode: int = 0o777) -> int:
        raise PermissionError("denied")

    monkeypatch.setattr(os, "open", refuse)
    with pytest.raises(StorageError, match="denied"):
        credentials.prepare(tmp_path / "elsewhere", allow_shared_directory=True)


@pytest.mark.skipif(sys.platform == "win32", reason="Windows decides this with an ACL instead")
def test_a_shared_directory_the_flag_allows_keeps_its_mode_and_the_key_is_private(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    where = tmp_path / "shared"
    where.mkdir()
    where.chmod(0o777)

    stored = credentials.save(where, 45678, bundle, allow_shared_directory=True)

    assert stat.S_IMODE(stored.identity.stat().st_mode) == 0o600
    assert stat.S_IMODE(where.stat().st_mode) == 0o777, "a directory it did not make is left alone"


def linked(name: Path, target: Path) -> None:
    """Make `name` a symbolic link to `target`, or skip where this account may not make one.

    Windows grants it in Developer Mode and to an elevated process, and refuses it otherwise.
    """
    try:
        name.symlink_to(target)
    except OSError as error:  # pragma: no cover, only where links take a privilege
        pytest.skip(f"this account cannot make a symbolic link here: {error}")


def directory_link(name: Path, target: Path) -> None:
    """Make `name` a link to the directory `target`: a junction on Windows, which needs no right."""
    # cspell:ignore winapi
    if sys.platform == "win32":
        importlib.import_module("_winapi").CreateJunction(str(target), str(name))
    else:
        name.symlink_to(target, target_is_directory=True)


@pytest.mark.parametrize("save", [False, True], ids=["prepare", "save"])
def test_a_link_where_the_directory_goes_is_refused_rather_than_followed(
    tmp_path: Path, bundle: dict[str, Any], save: bool
) -> None:
    # Every other check would follow it, and the identity would land in whichever directory of
    # this user's it named, over whatever identity was there.
    victim = tmp_path / "victim"
    credentials.save(victim, 45678, bundle)
    held = (victim / credentials.IDENTITY_FILE).read_bytes()
    where = tmp_path / "kept"
    directory_link(where, victim)

    with pytest.raises(StorageError, match="is a link"):
        if save:
            credentials.save(where, 45679, bundle)
        else:
            credentials.prepare(where)

    assert (victim / credentials.IDENTITY_FILE).read_bytes() == held
    assert credentials.load(victim).port == 45678


def test_a_link_planted_once_the_directory_is_made_is_refused_too(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    victim = tmp_path / "victim"
    victim.mkdir()
    where = tmp_path / "kept"
    make = credentials._make

    def planted(directory: Path) -> None:
        make(directory)
        directory.rmdir()
        directory_link(directory, victim)

    monkeypatch.setattr(credentials, "_make", planted)

    with pytest.raises(StorageError, match="is a link"):
        credentials.prepare(where)

    assert list(victim.iterdir()) == []


def test_a_link_in_a_shared_directory_is_refused_despite_the_flag(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    where = tmp_path / "shared"
    where.mkdir()
    where.chmod(0o777)
    victim = tmp_path / "victim"
    victim.write_text("old contents")
    linked(where / credentials.IDENTITY_FILE, victim)

    with pytest.raises(StorageError, match="not a file this client can replace"):
        credentials.prepare(where, allow_shared_directory=True)

    # And for a link planted after `prepare` looked, which is opening's own refusal.
    monkeypatch.setattr(credentials, "_replaceable", lambda path: None)
    with pytest.raises(StorageError, match="could not be opened for writing"):
        credentials.save(where, 45678, bundle, allow_shared_directory=True)
    assert victim.read_text() == "old contents"


def test_a_link_where_the_key_goes_is_refused_rather_than_followed(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    where = tmp_path / "kept"
    where.mkdir(mode=0o700)
    victim = tmp_path / "victim"
    victim.write_text("old contents")
    linked(where / credentials.IDENTITY_FILE, victim)

    with pytest.raises(StorageError, match="not a file this client can replace"):
        credentials.prepare(where)

    # And for a link planted after `prepare` looked, which is opening's own refusal.
    monkeypatch.setattr(credentials, "_replaceable", lambda path: None)
    with pytest.raises(StorageError, match="could not be opened for writing"):
        credentials.save(where, 45678, bundle)
    assert victim.read_text() == "old contents"


def test_a_hard_link_where_the_key_goes_is_refused_rather_than_written_through(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # It shares the device and the inode, so holding the file opened to the file at the name
    # passed it, and the key went into the file it names. Any account may make a hard link, on
    # Windows as well, where `os.link` takes no privilege on Microsoft's file system.
    where = tmp_path / "kept"
    where.mkdir(mode=0o700)
    victim = tmp_path / "victim"
    victim.write_text("old contents")
    os.link(victim, where / credentials.IDENTITY_FILE)

    with pytest.raises(StorageError, match="it is a link"):
        credentials.save(where, 45678, bundle)

    assert victim.read_text() == "old contents"


def test_a_file_another_account_owns_is_refused_before_the_key_goes_in(
    tmp_path: Path, bundle: dict[str, Any], stranger: None
) -> None:
    # In a directory shared on purpose: the account owning the file reads it whatever its mode,
    # and narrowing it was refused only once the key was in it.
    stored = credentials.save(tmp_path / "kept", 45678, bundle, allow_shared_directory=True)
    held = stored.identity.read_bytes()

    with pytest.raises(StorageError, match="belongs to another account"):
        credentials.save(stored.directory, 45679, bundle, allow_shared_directory=True)

    assert stored.identity.read_bytes() == held


@pytest.mark.skipif(sys.platform == "win32", reason="Windows decides this with an ACL instead")
def test_a_file_already_there_is_narrowed_and_its_key_with_it(
    tmp_path: Path, bundle: dict[str, Any]
) -> None:
    # A file created here is owner-only from the start whatever `_write` does, so only a file
    # that was already there, as a re-pair writes over, shows the narrowing at all, each of the
    # four.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    for name in credentials.FILES:
        (stored.directory / name).chmod(0o644)

    credentials.save(stored.directory, 45679, bundle)

    for name in credentials.FILES:
        assert stat.S_IMODE((stored.directory / name).stat().st_mode) == 0o600, name


@pytest.mark.skipif(sys.platform == "win32", reason="Windows decides this with an ACL instead")
def test_a_file_that_will_not_narrow_is_refused_before_the_key_goes_in(
    tmp_path: Path, bundle: dict[str, Any], monkeypatch: pytest.MonkeyPatch
) -> None:
    # Narrowed after the write, a refusal came with the key already sitting at the old mode.
    stored = credentials.save(tmp_path / "kept", 45678, bundle)
    held = stored.identity.read_bytes()
    chmod = os.chmod

    def refusing(path: Any, mode: int, **named: Any) -> None:
        if isinstance(path, int):
            raise PermissionError("not this account's to narrow")
        chmod(path, mode, **named)

    monkeypatch.setattr(os, "chmod", refusing)

    with pytest.raises(StorageError, match="could not be made owner-only"):
        credentials.save(stored.directory, 45679, bundle)

    assert stored.identity.read_bytes() == held


@pytest.mark.skipif(not hasattr(os, "mkfifo"), reason="a FIFO in the file system is POSIX's")
def test_a_fifo_swapped_in_after_the_look_is_refused_rather_than_waited_on(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Opened for writing alone, a FIFO with no reader blocks until a reader appears, so `prepare`
    # in a directory another account may write to hung rather than refusing.
    where = tmp_path / "kept"
    where.mkdir(mode=0o700)
    # Looked up rather than named, as `geteuid` is: a type checker told it runs on Windows calls
    # the name undefined there. cspell:ignore mkfifo
    os.__dict__["mkfifo"](where / credentials.DETAILS_FILE)
    monkeypatch.setattr(credentials, "_replaceable", lambda path: None)
    raised: list[BaseException] = []

    def preparing() -> None:
        try:
            credentials.prepare(where)
        except StorageError as error:
            raised.append(error)

    thread = threading.Thread(target=preparing, daemon=True)
    thread.start()
    thread.join(timeout=10)

    assert not thread.is_alive(), "prepare is still waiting on the FIFO"
    assert len(raised) == 1
