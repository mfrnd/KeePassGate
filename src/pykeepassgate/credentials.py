"""What a paired client keeps, and where it keeps it.

Pairing hands over two secrets, a trust anchor and some text about them, and a renewal hands over
the same again for the certificate it renews into. The authority is a
certificate anybody may see; what has to stay unread is the client's own key and the gate key. This
writes each of the three to a file of its own and the text to a fourth, so that nothing secret is in
the file a person is most likely to open, paste or attach.

**The client's key is on the disk, and that is not the contradiction it looks like.** The plugin
goes to some trouble to keep the *host* key out of the user's profile, because a password manager
holding the database can hold its own key in memory for as long as it runs. A client is a program
that has to still be the same client tomorrow, so its key has to survive it exiting. What the
design concedes throughout, and concedes here as well, is local code execution as the user: nothing
in this file defends against it, and nothing claims to.

**The key can be stored under a password**, `key_password`, and what that protects is a copy of
the directory taken somewhere else: a backup, a disk image, an image of a virtual machine. It
protects nothing against a process running as the same user, which can read the password as the
client is given it, or wait for the client to open the key. The gate key is stored as it was,
because on its own it admits nobody. **How well it protects a copy is the password's to decide**:
the key is PKCS#8 under PBES2, AES-256-CBC keyed by PBKDF2-HMAC-SHA256 at 2048 iterations,
OpenSSL's default and the only work factor PEM PKCS#8 is written with here, which is little work
per guess against a password a person types.

What it does do is refuse to be careless. The files are *created* with owner-only permissions
where the platform has them, rather than created and then narrowed, a file already there is
narrowed before anything is written into it, and the key is written once
rather than through a temporary file that a crash could leave behind. A directory cannot be made
that way, because `mkdir` gives its mode to the last directory alone, so each one this client
makes is narrowed straight after it, and one that was already there keeps the mode it had.
Nothing is written at all until the whole bundle has been read and found to be what it claims.

**The four files are opened before the exchange and written through those handles after it**, so
nothing that could take away the right to write them, a permission or attribute changed or the
file taken by somebody else, can do so between the check and the write. That is all the handles
promise. Nothing reserves space and nothing is written aside and swapped in, which was weighed and
declined to keep this simple: **a disk that fills between the four writes, or a crash part way
through them, still leaves an identity that is part new and part old**, and that is the accepted
cost of writing in place.
"""

from __future__ import annotations

import base64
import contextlib
import errno
import hashlib
import importlib
import json
import os
import re
import stat
import time
from collections.abc import Iterator
from dataclasses import dataclass
from pathlib import Path
from types import TracebackType
from typing import Any, TypeGuard

from cryptography import x509
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.serialization import pkcs12

from . import sni, transport

# The encryption scheme PKCS#5 names for a key under a password, named the way it names it.
# cspell:ignore PBES
from .errors import IdentityInUse, NotPaired, ProtocolError, StorageError

IDENTITY_FILE = "identity.pem"
AUTHORITY_FILE = "authority.pem"
GATE_KEY_FILE = "gate.key"
DETAILS_FILE = "client.json"

#: The four files an identity is, in the order they are written, so that `client.json`, which
#: `load` reads first and refuses without, is the last thing to change. Nothing else in a directory
#: is this client's: a renewal moves these four and leaves anything beside them where it is.
FILES = (IDENTITY_FILE, GATE_KEY_FILE, AUTHORITY_FILE, DETAILS_FILE)

#: The two directories a renewal of `<dir>` keeps beside it, `<dir>.renewing` and `<dir>.retired`.
RENEWING, RETIRED = "renewing", "retired"

#: The byte a lock is taken on where a lock covers bytes rather than a file, which is Windows. Far
#: past the end of every file here, since Windows keeps a locked byte from every other reader.
_LOCKED_BYTE = 1 << 30

#: The longest a short read of an identity and the writing of its four files wait for each other,
#: in seconds. Either takes milliseconds, so what lasts longer is no reason to stop.
_SHORT_WAIT = 10.0

#: The reparse tags of a link on Windows, `IO_REPARSE_TAG_SYMLINK` and
#: `IO_REPARSE_TAG_MOUNT_POINT`, which is a junction. Written out because `stat` names them only on
#: Windows, and a type checker told it runs elsewhere calls the names undefined.
_LINK_TAGS = (0xA000000C, 0xA0000003)

#: Owner read and write, and nothing for anybody else. Meaningless on Windows, where the file's
#: inherited ACL is what actually decides, so it is applied anyway and relied on nowhere.
_OWNER_ONLY = stat.S_IRUSR | stat.S_IWUSR

#: What a profile's name is made of, and nothing else: ASCII letters, digits, hyphens and
#: underscores, which every file system takes as they are and every shell passes without quoting.
_PROFILE = re.compile(r"[A-Za-z0-9_-]+")

#: The names Windows reads as a device rather than a file, whatever their case, refused on every
#: platform so that a name means the same wherever it is used.
_DEVICES = frozenset(
    (
        "CON",
        "PRN",
        "AUX",
        "NUL",
        *(f"COM{digit}" for digit in range(10)),
        *(f"LPT{digit}" for digit in range(10)),
    )
)


def profile_name(name: str) -> str:
    """Refuse a name no profile can have, and hand back one that can be one.

    **A profile is ASCII letters, digits, hyphens and underscores**, and anything else is refused
    with `ValueError` rather than joined. That keeps out everything that made a name other than
    one directory's: a separator or `..` would put the identity beside or above the others, an
    absolute path would replace the place altogether, and `identity` would read it back from
    there as though it were a profile. It keeps out what a file system would change or refuse as
    well, which Windows does to a trailing dot or space, making `work.` and `work` one identity,
    and to `<`, `>`, `"`, `|`, `?`, `*` and the control characters, which would fail only once
    the directory is being made. A path is what a `directory` is for.

    **A dot above all**, because a dot names what this client keeps beside a profile's own
    directory: a renewal of `work` keeps `work.renewing` and `work.retired`, and a profile called
    either would stand where that renewal keeps its own. Every name with a dot is kept for that,
    including whatever a later version keeps there. **Nor is a profile a device name**, `CON`,
    `NUL`, `COM1` and the rest, which Windows reads as the device.
    """
    if _PROFILE.fullmatch(name) is None:
        raise ValueError(
            f"profile {name!r} is not a profile's name, which is ASCII letters, digits, hyphens "
            "and underscores alone: a path is what a directory is for, and a dot names what this "
            "client keeps beside a profile, as a renewal of 'work' keeps 'work.renewing' and "
            "'work.retired'"
        )

    if name.upper() in _DEVICES:
        raise ValueError(
            f"profile {name!r} is a name Windows reads as a device rather than a directory, which "
            "no profile is, on any platform"
        )

    return name


def default_directory(name: str = "default") -> Path:
    """The usual place for a profile's credentials on this platform.

    Per profile rather than one place, because a client that has paired with two databases holds
    two identities and they are not interchangeable.

    A name that is no profile's is refused with `ValueError`, as `profile_name` has it, and a
    platform account with no home directory, where the usual place is under it, with `StorageError`.
    """
    profile_name(name)

    # `os.name` rather than `sys.platform`, which a type checker narrows to whichever platform it
    # happens to be running on and then calls the other branch unreachable.
    if os.name == "nt":
        # Local rather than roaming. What goes in here is an unencrypted private key and
        # a gate key, and `%APPDATA%` is copied to a domain file server at logoff on a
        # machine with a roaming profile or folder redirection, which are the ordinary
        # enterprise settings. A credential that identifies this client should not
        # follow the person to every machine they sign into.
        local = os.environ.get("LOCALAPPDATA")
        base = Path(local) if local else _home() / "AppData" / "Local"
    else:
        # A relative value is ignored, as the XDG Base Directory specification says it is to be:
        # it would name another directory from every working directory, so a `pair` run in one
        # would store what an `identity` run in another could not find.
        config = os.environ.get("XDG_CONFIG_HOME")
        base = Path(config) if config and Path(config).is_absolute() else _home() / ".config"

    return base / "pykeepassgate" / name


def _home() -> Path:
    """The home directory, or a refusal that names the way to go on without one."""
    try:
        return Path.home()
    except RuntimeError:
        raise StorageError(
            "no home directory was found for this account, so there is no usual place for an "
            "identity: name a directory for it, which is --directory on the command line"
        ) from None


@dataclass(frozen=True)
class Credentials:
    """One paired identity: where it is stored, and what it is for."""

    directory: Path
    port: int
    subject: str
    database: str
    profiles: tuple[str, ...]
    expires: str
    #: The key the operator knows this client by, which the gate assigns when the client pairs,
    #: writes into the admission record and hands over with the identity, and which every renewal
    #: keeps while `admission_key` changes. Stored as the gate sent it, since the record is what
    #: names the client: the gate answers the same key at `GET /gate/whoami`, and every line of
    #: its audit names it. A program compares it and never computes it.
    client_key: str

    @property
    def identity(self) -> Path:
        """The client's own certificate and key, which `ssl` loads as one file.

        The key is encrypted when it was stored under a `key_password`, and the file says so: its
        key is then an `ENCRYPTED PRIVATE KEY`.
        """
        return self.directory / IDENTITY_FILE

    @property
    def authority(self) -> Path:
        """The one certificate this client trusts to have issued a host certificate."""
        return self.directory / AUTHORITY_FILE

    @property
    def gate_key(self) -> bytes:
        """The key every connection after pairing is named from, at the one length it can be.

        **A key of any other length is damage, named by its file**, as `save` refuses it: HMAC
        takes a key of any length, so a `gate.key` a re-pair cut short, written second of four
        beside a whole `client.json`, named every connection under the wrong key, and the gate
        dropped each as an EOF that reads as a database not open or an authority recreated.
        """
        path = self.directory / GATE_KEY_FILE
        try:
            key = path.read_bytes()
        except OSError as error:
            # Every one of them, a file that has gone among them, which is damage here rather
            # than a client that never paired: `load` found `client.json` beside it. Left
            # alone they reach the caller mid request as a bare `OSError`: a file locked by a
            # backup agent, a directory locked down after this client opened.
            raise StorageError(f"the gate key in {self.directory} will not read") from error

        if len(key) != sni.KEY_LENGTH:
            raise StorageError(
                f"{path} holds {len(key)} bytes where a gate key is {sni.KEY_LENGTH}, so it is "
                "damaged, as a pairing or a renewal stopped part way leaves it: pair again"
            )

        return key

    @property
    def key_encrypted(self) -> bool:
        """Whether the key in `identity.pem` is stored under a password.

        Read off the label the key was written under, so nothing is decrypted and nobody is asked
        for anything to tell it, `encrypts_key`. A file holding no key is a `StorageError` rather
        than an answer either way.
        """
        try:
            held = self.identity.read_bytes()
        except OSError as error:
            raise StorageError(f"{self.identity} will not read: {error}") from error

        if encrypts_key(held):
            return True

        if b"PRIVATE KEY-----" in held:
            return False

        raise StorageError(f"{self.identity} holds no key this client can read")

    @property
    def admission_key(self) -> str:
        """SHA-256 over this client's certificate, in lower case hex: what the gate knows it by.

        The plugin keys this client's admission record on the same digest, and its audit file
        names this certificate by it on every line, as `admissionKey`, so a person holding both can
        tell which lines are this certificate's. A renewal changes it, and `client_key` does not.
        Read off the certificate in `identity.pem` rather than stored beside it, so it cannot
        disagree with the certificate this client presents, `certificate_in`.
        """
        return admission_key_of(certificate_in(self.identity))


def certificate_in(identity: Path) -> x509.Certificate:
    """The certificate the `identity.pem` at `identity` holds, read off the file.

    What the admission key is taken over and what holds the moment the certificate expires, which
    `client.json` stores beside it only as the gate wrote it. Nothing about the key is read, so an
    encrypted key needs no password here. A `StorageError` naming the file where it holds no
    certificate this client can read.
    """
    try:
        return x509.load_pem_x509_certificate(identity.read_bytes())
    except (OSError, ValueError) as error:
        raise StorageError(f"{identity} holds no certificate this client can read") from error


def admission_key_of(certificate: x509.Certificate) -> str:
    """SHA-256 over a certificate's DER in lower case hex, which is the plugin's admission key.

    The only digest this client takes of a certificate: `Credentials.admission_key` reads it off
    the certificate on the disk, and a renewal names by it a certificate it holds in memory or
    finds beside the identity, for the operator to find on the clients page, whose tooltips show
    it whole.
    """
    return hashlib.sha256(certificate.public_bytes(serialization.Encoding.DER)).hexdigest()


def anchors(authority: bytes) -> list[bytes]:
    """The certificates the bytes of an `authority.pem` hold, each as DER, in the order written.

    What trusting that file means, compared as certificates rather than byte for byte, so that a
    file missing only its last line break, which `ssl` reads as it reads the whole file, trusts
    what the whole file trusts. Raises `ValueError` where the file holds no certificate that
    reads.
    """
    return [
        certificate.public_bytes(serialization.Encoding.DER)
        for certificate in x509.load_pem_x509_certificates(authority)
    ]


def stored_key(directory: Path) -> str | None:
    """The admission key of the certificate a directory holds, or `None` where it holds none."""
    try:
        return admission_key_of(certificate_in(directory / IDENTITY_FILE))
    except StorageError:
        return None


def encrypts_key(identity: bytes) -> bool:
    """Whether the bytes of an `identity.pem` hold a key stored under a password, by its label.

    `save` writes a key it was given a password for as an `ENCRYPTED PRIVATE KEY`, so nothing is
    decrypted to tell. `openssl ec`, which a person may put a password on the key with, writes an
    `EC PRIVATE KEY` with the password's use on a line of its own, and `ssl` opens either.
    """
    # cspell:ignore Proc
    return (
        b"-----BEGIN ENCRYPTED PRIVATE KEY-----" in identity
        or b"Proc-Type: 4,ENCRYPTED" in identity
    )


def holds_key(identity: bytes) -> bool:
    """Whether the bytes of an `identity.pem` hold a certificate and the whole of the key after it.

    What a renewal keeps beside an identity is worth keeping only for that key, and a file holding
    less, cut short or edited by hand, leaves no key that anything could present. **The key is read
    up to its end and not opened**, so an encrypted key needs no password here: `cryptography`
    asks for the password only of a key block it has read whole, and refuses a block cut short as
    it refuses no block at all.
    """
    try:
        x509.load_pem_x509_certificate(identity)
    except ValueError:
        return False

    try:
        serialization.load_pem_private_key(identity, password=None)
    except TypeError:
        # Encrypted, and read whole.
        return True
    except ValueError:
        return False

    return True


def _is_key(value: object) -> TypeGuard[str]:
    """Whether a value is a key in the shape the gate writes: 64 characters of lower case hex.

    The shape of an admission key as `admission_key_of` makes it, and of a client key as the gate
    hands it over and `save` stores it.
    """
    return (
        isinstance(value, str)
        and len(value) == 64
        and all(character in "0123456789abcdef" for character in value)
    )


def beside(directory: Path, purpose: str) -> Path:
    """A name next to this directory, for what a renewal keeps there and for the lock file.

    Named from the directory as a whole path, `..` taken lexically, because an identity is opened
    by whatever path a caller gave: `.` has no name to put a suffix on, which `with_name`
    refused with a bare `ValueError`, and `..` named `...renewing` in the working directory,
    inside the identity's directory rather than beside it. A root has nothing beside it at all,
    which is a `StorageError` naming what to do instead.
    """
    whole = Path(os.path.normpath(directory.absolute()))
    if not whole.name:
        raise StorageError(
            f"{directory} is a root, and this client keeps a lock file beside an identity's "
            "directory and a renewal two directories, which a root has nowhere to put: keep the "
            "identity in a directory of its own"
        )

    return whole.with_name(f"{whole.name}.{purpose}")


def resolved(directory: Path) -> Path:
    """The directory a path leads to, past every link, of which Windows forbids some."""
    try:
        return directory.resolve()
    except OSError as error:
        raise StorageError(f"{directory} could not be followed: {error}") from error


@contextlib.contextmanager
def exclusive(directory: Path, operation: str, *, writing: bool = False) -> Iterator[None]:
    """Hold an identity's directory for one operation, or refuse with `IdentityInUse` at once.

    A pairing, a renewal, a revocation and a removal each decide by what the directory holds, wait
    for the gate and mostly for a person, and then write or remove files there. Two of them at once
    lose the only key of a certificate the gate admits, so each holds the directory from its first
    look to its last write. `operation` is what the refusal calls the operation it stopped.
    `writing` is a pairing's or a renewal's, which stores a key there.

    **The hold is a lock of the operating system's on `<dir>.lock`**, a file beside the
    directory, so a crash frees it and the file on its own means nothing. The file is never
    removed: a program waiting to lock a removed file and a program making a new file would each
    hold a lock of its own. `<dir>.renewing` and `<dir>.retired` belong to the same identity and
    are held by the same file.

    **It excludes two threads and two clients in one process as well**, since the lock belongs to
    the file opened here: `flock` and not `lockf`, which a process takes twice. So a second
    operation started inside the first is refused too, and a step of the first is given
    `held=True`, as `forget` takes it.

    **An identity can be given up where no lock file can be made**, in a directory this account may
    not write to. No pairing and no renewal starts there, since `writing` needs the lock, and so a
    revocation and a removal have no operation to exclude and go on without it.

    **Opening an identity does not take it**, so no request waits for another program's renewal,
    `unwritten`. A directory that is not there is `NotPaired`, with no lock file made.
    """
    if _absent(directory):
        raise _unpaired(directory)

    path = _lock_file(directory)
    descriptor = None
    try:
        descriptor = os.open(path, _OPENING | os.O_CREAT, _OWNER_ONLY)
    except OSError as error:
        if writing or os.path.lexists(path):
            raise StorageError(f"{path} could not be opened: {error}") from error

    if descriptor is None:
        yield
        return

    try:
        try:
            free = _lock(descriptor)
        except OSError as error:
            raise StorageError(f"{path} could not be locked: {error}") from error

        if not free:
            raise IdentityInUse(
                f"{directory} is in use by another pairing, renewal, revocation or removal, so "
                f"{operation} did not start. Nothing was asked of the gate and nothing was "
                "changed: try again once the other operation has ended"
            )

        try:
            yield
        finally:
            _unlock(descriptor)
    finally:
        os.close(descriptor)


def _lock_file(directory: Path) -> Path:
    """The lock file of the identity a directory belongs to, as a renewal's two directories do.

    Named from the directory a path leads to, since an identity can be reached through a link as
    well, and a lock file for each name would let two operations into one directory.
    """
    path = beside(resolved(directory), "lock")
    owner = path.with_suffix("")
    if owner.suffix in (f".{RENEWING}", f".{RETIRED}"):
        return owner.with_suffix(".lock")

    return path


@contextlib.contextmanager
def unwritten(directory: Path) -> Iterator[None]:
    """Keep the four files from being written over during a short read of them.

    `Prepared.write` holds the same lock, on `identity.pem` itself, for as long as it writes and no
    longer, so an identity is opened as it was or as it became, and never as part of each. The
    read is what names a file that will not open, so nothing is raised for one here.
    """
    try:
        descriptor = os.open(
            directory / IDENTITY_FILE, os.O_RDONLY | getattr(os, "O_NONBLOCK", 0)
        )
    except OSError:
        yield
        return

    try:
        with _briefly(descriptor):
            yield
    finally:
        os.close(descriptor)


@contextlib.contextmanager
def _briefly(descriptor: int) -> Iterator[None]:
    """Hold an open file's lock, waiting for it no longer than `_SHORT_WAIT`.

    Going on without it after that, and on a file system that has no locks: a writer holds an
    approved identity that exists nowhere else, and a reader reads what is there.
    """
    until = time.monotonic() + _SHORT_WAIT
    held = False
    with contextlib.suppress(OSError):
        while not (held := _lock(descriptor)) and time.monotonic() < until:
            time.sleep(0.01)

    try:
        yield
    finally:
        if held:
            _unlock(descriptor)


def _lock(descriptor: int) -> bool:
    """Take the lock on an open file without waiting, and hand back whether it was free.

    Looked up rather than imported, since each platform has one of the two modules and a type
    checker reads both branches. `flock` belongs to the opening of the file, as the lock Windows
    gives does, where `lockf` belongs to the process.
    """
    # cspell:ignore EACCES lockf EAGAIN EDEADLK NBLCK UNLCK
    try:
        if os.name == "nt":
            msvcrt = importlib.import_module("msvcrt")
            os.lseek(descriptor, _LOCKED_BYTE, os.SEEK_SET)
            msvcrt.locking(descriptor, msvcrt.LK_NBLCK, 1)
        else:
            fcntl = importlib.import_module("fcntl")
            fcntl.flock(descriptor, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except OSError as error:
        if error.errno in (errno.EACCES, errno.EAGAIN, errno.EDEADLK):
            return False
        raise

    return True


def _unlock(descriptor: int) -> None:
    """Let go of a lock at once, which Windows leaves for later where the file is only closed."""
    with contextlib.suppress(OSError):
        if os.name == "nt":
            msvcrt = importlib.import_module("msvcrt")
            os.lseek(descriptor, _LOCKED_BYTE, os.SEEK_SET)
            msvcrt.locking(descriptor, msvcrt.LK_UNLCK, 1)
        else:
            fcntl = importlib.import_module("fcntl")
            fcntl.flock(descriptor, fcntl.LOCK_UN)


def forget(directory: Path, *, held: bool = False) -> None:
    """Take away what pairing or a renewal stored in a directory, and the directory if emptied.

    For an identity nothing can use any more, which is one whose certificate has been revoked: a
    private key kept for a certificate the gate refuses protects nothing and is one more copy of a
    key to look after. Only the four files this client writes are touched, so a directory holding
    anything else is left holding it, and a file already gone is not an error, nor is a name that
    is a file rather than a directory, which holds none of the four: Linux refuses each file under
    it with `NotADirectoryError`, where Windows answers that the file is not found.

    **`identity.pem` goes first and `client.json` next, and every file that will go goes.** A
    crash or a power loss between two of them leaves no certificate, which nothing reads as an
    identity, and a renewal writes over what is left. A file another program holds open, an
    antivirus scanner on Windows among them, stays, and the files after it are taken away all the
    same: any other file held stays without a certificate beside it, and so is no identity either,
    while an `identity.pem` held stays alone, a certificate and its key with nothing naming whose
    they are. A renewal then names that certificate rather than write over it, since nothing tells
    it from the only key of a certificate the gate admits, and the person removes the directory
    once the file goes, which is all there is to do for a certificate given up already. Taken away
    last, `client.json` stayed beside part of the files it describes, and a renewal took the copy
    it keeps in `<dir>.renewing`, which it could not take away whole, for a renewed identity the
    gate admits; and a removal that stopped at the first file held left the whole of an identity
    given up, which a renewal then advised putting in place. A file that would not go is a
    `StorageError` naming it, after the others are gone.

    **The directory is held while the files go**, `exclusive`, so a removal while a pairing or a
    renewal waits for the operator is refused with `IdentityInUse`. A program that revokes first
    holds it over both, as the command line's `revoke` does, and passes `held=True` here.
    """
    if _absent(directory):
        return

    with contextlib.nullcontext() if held else exclusive(directory, "the removal"):
        _forget(directory)


def _forget(directory: Path) -> None:
    """Remove the four files of a directory `forget` holds, and the directory if that empties it."""
    unremoved: list[tuple[Path, OSError]] = []
    first = (IDENTITY_FILE, DETAILS_FILE)
    for name in (*first, *(each for each in FILES if each not in first)):
        path = directory / name
        try:
            path.unlink()
        except (FileNotFoundError, NotADirectoryError):
            continue
        except OSError as error:
            unremoved.append((path, error))

    try:
        if unremoved:
            raise StorageError(
                "; ".join(f"{path} could not be removed: {error}" for path, error in unremoved)
            ) from unremoved[0][1]
    finally:
        # What refused each removal carries a traceback holding this frame, so the list would keep
        # it, this frame and every caller's frame alive until the cyclic collector ran, a
        # renewal's among them with the keys it holds.
        unremoved.clear()

    # Only an empty one, which `rmdir` refuses to be anything else about.
    with contextlib.suppress(OSError):
        directory.rmdir()


def save(
    directory: Path,
    port: int,
    bundle: dict[str, Any],
    allow_shared_directory: bool = False,
    key_password: transport.KeyPassword | None = None,
) -> Credentials:
    """Write what pairing or a renewal handed over, and hand back what a client needs to use it.

    The PKCS#12 the gate sends is converted to PEM here rather than at every connection, because
    `ssl` reads PEM from a path and nothing else, and because converting once means the key is
    handled once.

    **Everything is read before anything is written.** A bundle refused halfway destroys a
    working identity: the key and the gate key would already be the new ones while the anchor
    and the details still described the old, so `load` would report a subject that does not
    belong to the key beside it. On a first pairing it would leave a key with no `client.json`,
    which `load` refuses, so nothing would ever clean it up.

    `allow_shared_directory` is `prepare`'s, and means the same here. `key_password` stores the
    key encrypted under it, and a client then opens it with the same password.

    **The client key is the bundle's**, `clientKey`, stored as the gate sent it: the gate makes it
    and writes it into the admission record, so the record is what names this client, and a
    renewal's bundle carries the key it copied from the record that asked. A bundle without a
    client key in the shape the gate writes is refused as a bundle missing a secret is.
    """
    # Everything is read before anything is written. See the note in the docstring above: a
    # bundle refused halfway is a working identity destroyed, and the invitation that produced
    # it is spent either way, so there is nothing left to try again with.
    written = contents(port, bundle, key_password)

    with prepare(directory, allow_shared_directory=allow_shared_directory) as prepared:
        prepared.write(written)

    return load(directory)


class Prepared:
    """The four files `prepare` opened, held until the write and let go of after it.

    Leaving the `with` closes every handle and, if nothing was written by then, takes away again
    each file that opening created: a pairing that did not complete leaves no empty identity
    behind, and a file that was already there is left exactly as it was. The directory is held for
    as long, `exclusive`, so those files are this pairing's own.
    """

    def __init__(self, directory: Path) -> None:
        """Hold nothing yet: `prepare` opens the files, and closes them again on a refusal."""
        self.directory = directory
        self.held = contextlib.ExitStack()
        self._handles: dict[str, int] = {}
        self._created: list[str] = []
        self._written = False

    def save(
        self,
        port: int,
        bundle: dict[str, Any],
        key_password: transport.KeyPassword | None = None,
    ) -> Credentials:
        """What `save` does, through the handles this already holds."""
        self.write(contents(port, bundle, key_password))
        return load(self.directory)

    def write(self, contents: dict[str, bytes]) -> None:
        """Replace all four files, truncating each only as it is written.

        Not before: the handles are opened while the pairing may yet be refused, and an existing
        identity is the working one until there is another to put in its place. **Held against a
        program opening the identity while they are written**, `unwritten`, which would otherwise
        read a file cut short, or some of each identity.
        """
        with _briefly(self._handles[IDENTITY_FILE]):
            for name in FILES:
                _write(self.directory / name, self._handles[name], contents[name])

        # Written before the directory is flushed, so that a refusal to flush leaves the files
        # where they are rather than taking away an identity the gate has already admitted. Each
        # file is on the disk by then: what a refusal to flush leaves out is the directory's record
        # of their names, on POSIX. A renewal reads `_written` to tell a whole identity from part
        # of an identity, and once set `_written` stays set, whatever a later `write` on the same
        # handles does.
        self._written = True
        _flush(self.directory)

    def __enter__(self) -> Prepared:
        """Hand back the same handles, which `prepare` has already opened."""
        return self

    def __exit__(
        self,
        kind: type[BaseException] | None,
        error: BaseException | None,
        trace: TracebackType | None,
    ) -> None:
        """Close whether the exchange completed or not, which `close` itself tells apart."""
        self.close()

    def close(self) -> None:
        """Let go of every handle, and take away what opening created if nothing was written."""
        for descriptor in self._handles.values():
            with contextlib.suppress(OSError):
                os.close(descriptor)
        self._handles.clear()

        if not self._written:
            for name in self._created:
                with contextlib.suppress(OSError):
                    (self.directory / name).unlink()
        self._created.clear()
        self.held.close()

    def open(self, name: str) -> None:
        """Open one file for writing without truncating it, creating it if it is not there.

        **A link at the file's name is refused rather than followed**, or whoever planted it
        would choose which file receives the key and then has it narrowed to this user's.
        `prepare` refuses one when it looks; `O_NOFOLLOW` is the same answer for the instant
        between looking and opening, where the platform has it. Windows does not, and a link can
        be made there by any account in Developer Mode and by an elevated one, so on every
        platform the file opened is then held to the file at the name, by device and inode,
        before anything is written through it; after that the handle is what is written.
        `_held_to` is that, and the rest of what a file that was already there is held to.
        """
        path = self.directory / name
        try:
            try:
                # codeql[py/file-not-closed] held in `_handles` until `close` closes every one
                descriptor = os.open(path, _OPENING | os.O_CREAT | os.O_EXCL, _OWNER_ONLY)
                self._created.append(name)
                existed = False
            except FileExistsError:
                # codeql[py/file-not-closed] held in `_handles` until `close` closes every one
                descriptor = os.open(path, _OPENING)
                existed = True
        except OSError as error:
            raise StorageError(f"{path} could not be opened for writing: {error}") from error

        self._handles[name] = descriptor
        _held_to(path, descriptor, existed)


def contents(
    port: int,
    bundle: dict[str, Any],
    key_password: transport.KeyPassword | None = None,
) -> dict[str, bytes]:
    """All four files' contents, read out of the bundle before any of them is touched.

    What `save` writes, for a renewal, which writes it through handles of its own.
    """
    # The port as well, which is not the bundle's: one TCP does not have would be written into
    # `client.json`, and `load` would then refuse the identity stored beside it. And the
    # password, which a callable could still refuse to give.
    transport.port_number(port)
    password = (
        None
        if key_password is None
        else transport.key_secret(transport.key_password_limit(key_password))
    )

    return {
        IDENTITY_FILE: _identity(_text(bundle, "identity"), password),
        AUTHORITY_FILE: _anchor(_text(bundle, "authority")),
        GATE_KEY_FILE: _gate_key(_text(bundle, "gateKey")),
        DETAILS_FILE: _details(port, bundle, _client_key(bundle)),
    }


def carrying(held: dict[str, bytes], client_key: str) -> dict[str, bytes]:
    """The four files of an identity as `held`, with `client.json` naming this client key.

    For a renewal, which stores the key its answer names in the copy of the identity it renews
    from, and the key stored before in the renewed identity when that copy cannot be made. The
    other three files are left as they are, and so is a `client.json` that names the key already,
    so that the files are then `held` byte for byte, and a `client.json` that does not read as an
    object, which holds no key to correct: `load` refuses the copy as it refuses the original, and
    a renewal that has its answer by then raises nothing of its own over it.
    """
    try:
        details = json.loads(held[DETAILS_FILE].decode("utf-8"))
    except (ValueError, RecursionError):
        return held

    if not isinstance(details, dict) or details.get("clientKey") == client_key:
        return held

    corrected = json.dumps(details | {"clientKey": client_key}, indent=2).encode("utf-8") + b"\n"
    return held | {DETAILS_FILE: corrected}


def load(directory: Path) -> Credentials:
    """Read back what `save` wrote.

    This is the one place that reads a file somebody could have edited, truncated or filled a
    disk halfway through, so it is the one place that refuses in this library's own terms. Left
    alone, a `client.json` that will not parse arrives as `JSONDecodeError`, one missing its
    port as `KeyError`, one holding a JSON array as `TypeError` and one whose port is not a
    number as `ValueError`. That is four ways past a caller who was promised one root to catch,
    and four tracebacks out of a command line that documents an exit code instead.

    **No `client.json` at all is `NotPaired`**, a `StorageError` rather than a
    `FileNotFoundError`: nothing is stored here, which is a state and not damage, and it is the
    one a caller meets first, so it is this library's to name like every other. So is a directory
    with nothing in any of the four files, as a first pairing leaves it while it waits for the
    operator, and after it was killed there. A directory this account may not look into is a plain
    `StorageError`, since what it holds is not known.

    **Every member is held to what `save` writes**, and the text ones and the profiles are not
    converted into it: `str` makes a `null` the four letters `None`, and `tuple` spells a string
    out one character at a time, which `identity` would then show as that many profiles approved.
    """
    details_path = directory / DETAILS_FILE
    if _absent(details_path) or all(_nothing(directory / name) for name in FILES):
        raise _unpaired(directory)

    # `RecursionError` as well, which a file nested deeper than the decoder's stack allows raises,
    # and which is no `ValueError`.
    try:
        details = json.loads(details_path.read_text("utf-8"))
    except (OSError, ValueError, RecursionError) as error:
        raise StorageError(f"{details_path} will not read: {error}") from error

    if not isinstance(details, dict):
        raise StorageError(f"{details_path} is not what this client wrote")

    # A whole number TCP has, as `save` writes one. `int` would take `"45678"`, `45678.9` and
    # `true`, and a number TCP does not have would be dialed and leave the socket as an
    # `OverflowError`, which is not this library's to raise.
    port = details.get("port")
    if isinstance(port, bool) or not isinstance(port, int) or not 0 < port <= 65535:
        raise StorageError(f"{details_path} names no port this client can use")

    for key in ("subject", "database", "expires"):
        if not isinstance(details.get(key), str):
            raise StorageError(f"{details_path} names no {key} this client wrote")

    profiles = details.get("profiles")
    if not isinstance(profiles, list) or not all(isinstance(name, str) for name in profiles):
        raise StorageError(f"{details_path} names its profiles as something other than names")

    # Required like every other member: nothing was ever distributed, so there is no older
    # `client.json` without it to read.
    client_key = details.get("clientKey")
    if not _is_key(client_key):
        raise StorageError(f"{details_path} names no client key this client wrote")

    return Credentials(
        directory=directory,
        port=port,
        subject=details["subject"],
        database=details["database"],
        profiles=tuple(profiles),
        expires=details["expires"],
        client_key=client_key,
    )


def _absent(path: Path) -> bool:
    """Whether nothing is at a path, and not merely nothing this account may look at."""
    try:
        path.stat()
    except (FileNotFoundError, NotADirectoryError):
        return True
    except OSError as error:
        raise StorageError(f"{path} will not read: {error}") from error

    return False


def _nothing(path: Path) -> bool:
    """Whether a file is not there or holds nothing."""
    return _absent(path) or path.stat().st_size == 0


def _unpaired(directory: Path) -> NotPaired:
    """The refusal for a directory nothing is stored in, with what to do about it."""
    return NotPaired(
        f"no paired client in {directory}: pair first, or name the profile or the directory the "
        "pairing used"
    )


def _identity(value: str, password: bytes | None = None) -> bytes:
    """The PKCS#12 the gate sent, as the PEM `ssl` will read, the key under `password` if given."""
    try:
        key, certificate, _ = pkcs12.load_key_and_certificates(
            _base64(value, "identity"),
            # The gate writes the PKCS#12 with no password: what protects it in the database is
            # the database, and what protects it here is the file, and the key password if the
            # caller gave one.
            password=None,
        )
    except ValueError as error:
        raise ProtocolError("the bundle's identity is not a PKCS#12") from error

    if key is None or certificate is None:
        raise ProtocolError("the bundle's identity carries no certificate and key")

    # PKCS#8 under PBES2, which is what `cryptography` writes for PEM and what `ssl` opens with the
    # same password, encoding a text one as UTF-8, as `key_secret` does. The work factor is
    # OpenSSL's default of 2048 PBKDF2 iterations, which nothing on this path can raise, and which
    # the module docstring says what it is worth.
    encryption: serialization.KeySerializationEncryption = (
        serialization.NoEncryption()
        if password is None
        else serialization.BestAvailableEncryption(password)
    )

    return certificate.public_bytes(serialization.Encoding.PEM) + key.private_bytes(
        encoding=serialization.Encoding.PEM,
        format=serialization.PrivateFormat.PKCS8,
        encryption_algorithm=encryption,
    )


def _anchor(value: str) -> bytes:
    """The trust anchor, parsed rather than wrapped in delimiters.

    Writing the PEM markers around whatever arrived stores a base64 blob that need not be a
    certificate at all, and the refusal then turns up at the next connection out of
    `SSLContext.load_verify_locations` as an `SSLError`, which is an `OSError` and so is not a
    `GateError`. The identity beside it is parsed; this is the same care for the half of the
    bundle that decides who this client will trust from here on.
    """
    try:
        certificate = x509.load_der_x509_certificate(_base64(value, "authority"))
    except ValueError as error:
        raise ProtocolError("the bundle's authority is not a certificate") from error

    return certificate.public_bytes(serialization.Encoding.PEM)


def _gate_key(value: str) -> bytes:
    """The key every name after pairing is built from, at the one length it can be."""
    key = _base64(value, "gateKey")
    if len(key) != sni.KEY_LENGTH:
        raise ProtocolError(f"a gate key is {sni.KEY_LENGTH} bytes, not {len(key)}")

    return key


def _client_key(bundle: dict[str, Any]) -> str:
    """The client key the admission record carries, as the gate sent it, in the shape it writes.

    Required, since nothing else names this client as the operator knows it, and held to the
    shape `load` holds a stored key to: a key in another shape would be written into `client.json`
    and refused by every `load` after it, with the invitation or the approval already spent.
    """
    value = _text(bundle, "clientKey")
    if not _is_key(value):
        raise ProtocolError(
            "the bundle's clientKey is not a client key, which is 64 characters of lower case hex"
        )

    return value


def _details(port: int, bundle: dict[str, Any], client_key: str) -> bytes:
    """The text about the identity, beside the client key `_client_key` read.

    The rest is the part of the bundle nothing else checks.
    """
    profiles = bundle.get("profiles") or []
    if not isinstance(profiles, list) or not all(isinstance(name, str) for name in profiles):
        # `list()` over a string spells it out one character at a time, and the operator is
        # then shown six profiles nobody approved.
        raise ProtocolError("the bundle's profiles are not a list of names")

    details = {
        "port": port,
        "subject": _optional(bundle, "subject"),
        "database": _optional(bundle, "database"),
        "expires": _optional(bundle, "expires"),
        "profiles": list(profiles),
        "clientKey": client_key,
    }

    return json.dumps(details, indent=2).encode("utf-8") + b"\n"


def _optional(bundle: dict[str, Any], key: str) -> str:
    """Text the bundle may leave out, which is not the same as text it set to null.

    `get` with a default fires only on absence, so a JSON `null` travels all the way to `str()`
    and comes back as the four letters `None`.
    """
    value = bundle.get(key)
    return value if isinstance(value, str) else ""


def prepare(
    directory: Path,
    allow_shared_directory: bool = False,
    *,
    beside: bool = False,
    held: bool = False,
) -> Prepared:
    """Make the directory and open the four files, so that `save` can write into them later.

    **Called before the exchange, because afterwards is too late.** Once the gate has answered,
    the admission record is written and saved, and for a pairing the invitation is spent, so a
    directory that turns out to be a file, to sit under a parent this user cannot create in, or to
    refuse writes, leaves a record for a certificate nobody holds: an identity that cannot be asked
    for again after a pairing, and after a renewal an approval the operator gave for nothing and is
    asked for again. None of that needs the bundle to find out, so it is found out first, and a
    refusal here has cost nothing.

    **What comes back holds the four files open**, and is a context manager around the exchange:
    `Prepared.save` writes through it, and leaving it closes them. Opening is the only honest
    answer to whether a file can be created or replaced, since `os.access` asks the mode bits,
    and on Windows only the read-only attribute, so it says yes to a directory whose ACL refuses
    the write that matters. Opening truncates nothing: an identity already there is left exactly
    as it was until the write, and a file that opening created is taken away again if the write
    never comes. `save` called on its own prepares for itself.

    **And it holds the directory**, `exclusive`, from before the first look at what it holds until
    it is closed, the wait for the operator included, so no other pairing, renewal, revocation or
    removal runs there in between. `held` is for a renewal, which holds it already.

    **`allow_shared_directory` waives one question and only one**: whether a directory that
    already existed belongs to another account or may be written by one. It is for a caller who
    keeps credentials somewhere shared on purpose and has said so. A directory that cannot be
    made or written to, and a name taken by a link or by anything but a writable regular file,
    are refused whatever it says, and opening still refuses to follow a link: the flag says
    others can reach this directory, not that nothing should be checked.

    **`beside` is a directory a renewal keeps beside an identity's own**, `<dir>.renewing` or
    `<dir>.retired`, which is this client's alone and is never waived, so its refusal names what
    mends it, removing the directory or making it this account's alone, rather than a flag that
    would not apply.

    **The directory itself is no link either**, a symbolic link or a junction, asked before it is
    made and again after, so one planted between the two is refused as well: every other check
    here would follow it, and the identity would be written into whichever directory it named.
    """
    refuse_link(directory)
    try:
        _make(directory)
    except OSError as error:
        raise StorageError(f"{directory} cannot hold credentials: {error}") from error

    refuse_link(directory)

    # Once for nothing: a file system that refuses this refuses it again after the write, when the
    # invitation is spent and the identity is stored whole.
    _flush(directory)

    prepared = Prepared(directory)
    if not held:
        prepared.held.enter_context(exclusive(directory, "the pairing", writing=True))

    try:
        _open_all(prepared, allow_shared_directory, beside)
    except BaseException:
        prepared.close()
        raise

    return prepared


def _open_all(prepared: Prepared, allow_shared_directory: bool, beside: bool) -> None:
    """Check the directory `prepare` holds, and open the four files in it."""
    directory = prepared.directory

    # Looked up rather than named: Windows has no `geteuid`, and a type checker told which
    # platform it runs on calls a branch on `os.name` unreachable or its call undefined.
    me = getattr(os, "geteuid", None)
    if me is not None and (beside or not allow_shared_directory):
        status = directory.stat()
        reason = _shared(status.st_mode, status.st_uid, me())
        if reason and beside:
            raise StorageError(
                f"{directory} cannot hold credentials: {reason}. It is a directory a renewal "
                "keeps beside the identity's own, which nothing accepts shared: remove it or "
                "make it this account's alone, and renew again"
            )

        if reason:
            raise StorageError(
                f"{directory} cannot hold credentials: {reason}. If that is intended, "
                "allow_shared_directory, or --allow-shared-directory on pair or renew, accepts it"
            )

    for name in FILES:
        _replaceable(directory / name)

    for name in FILES:
        prepared.open(name)


def refuse_link(path: Path) -> None:
    """Refuse a name taken by a symbolic link or a junction, which this client never follows."""
    try:
        status = path.lstat()
    except FileNotFoundError:
        return
    except OSError as error:
        raise StorageError(f"{path} cannot hold credentials: {error}") from error

    if _linked(status):
        raise StorageError(
            f"{path} is a link, and credentials are kept where they are named rather than "
            "wherever a link points"
        )


def write_owner_only(path: Path, content: bytes) -> None:
    """Write a file only its owner may read, as the identity's own files are written.

    For what the command line fetches out of a database, which is as often a key as anything:
    `Path.write_bytes` creates with the process umask, readable by every account under the usual
    umask, follows a link already at the name, and leaves a file already there as open as it was.
    This creates at `0600`, refuses a link at the name rather than following it, by `O_NOFOLLOW`
    where the platform has it and by holding the file opened to the file at the name, as
    `Prepared.open` does, and narrows a file already there through the handle before anything is
    written into it. On Windows the mode means nothing and the file takes its directory's ACL, as
    the identity's files do. A file already there is held to what `_held_to` asks of such a file. A
    failure is a `StorageError` naming the path, and a write that fails takes away again a file
    this made, while the content of a file already there is gone by then.
    """
    try:
        try:
            descriptor = os.open(path, _OPENING | os.O_CREAT | os.O_EXCL, _OWNER_ONLY)
            existed = False
        except FileExistsError:
            descriptor = os.open(path, _OPENING)
            existed = True
    except OSError as error:
        raise StorageError(f"{path} could not be opened for writing: {error}") from error

    try:
        try:
            _held_to(path, descriptor, existed)
            _write(path, descriptor, content)
        finally:
            os.close(descriptor)
    except BaseException:
        if not existed:
            with contextlib.suppress(OSError):
                path.unlink()
        raise


#: How a file this client writes a key into is opened: for writing, never through a symbolic link
#: where the platform can refuse a link, and without waiting on a FIFO swapped in at the name,
#: which an open for writing alone blocks on until something reads it. `O_NONBLOCK` is cleared
#: again by `_held_to` once the file opened is known to be a regular file.
#: cspell:ignore NONBLOCK
_OPENING = (
    os.O_WRONLY
    | getattr(os, "O_NOFOLLOW", 0)
    | getattr(os, "O_BINARY", 0)
    | getattr(os, "O_NONBLOCK", 0)
)


def _held_to(path: Path, descriptor: int, existed: bool) -> None:
    """Refuse a file opened at a name unless it is a regular file this client alone writes there.

    Held to the file at the name by device and inode, so a symbolic link or a junction swapped
    in after the look is refused, and **to one name**: a hard link shares the device and the
    inode, so another account's file linked in at the name passed that, and received the key.
    **A regular file**, since a FIFO with a reader at the other end opens and then fails only at
    the write, after the exchange spent what it spent. **And a file this account owns**, where
    the platform has owners, for a file that was already there: a file another account owns and
    lets this account write is read by that account whatever its mode, and narrowing it fails
    only once the key is in it. Where none of that refuses, the descriptor is made blocking again.
    """
    # cspell:ignore fstat
    try:
        opened, there = os.fstat(descriptor), path.lstat()
    except OSError as error:
        raise StorageError(f"{path} could not be opened for writing: {error}") from error

    if (
        _linked(there)
        or (opened.st_dev, opened.st_ino) != (there.st_dev, there.st_ino)
        or opened.st_nlink != 1
    ):
        raise StorageError(
            f"{path} could not be opened for writing: it is a link, which is not followed"
        )

    if not stat.S_ISREG(opened.st_mode):
        raise StorageError(f"{path} could not be opened for writing: it is not a regular file")

    # Looked up rather than named, as `prepare` looks it up: Windows has no `geteuid`.
    me = getattr(os, "geteuid", None)
    if existed and me is not None and opened.st_uid != me():
        raise StorageError(
            f"{path} could not be opened for writing: it belongs to another account, which can "
            "read whatever is written into it"
        )

    if getattr(os, "O_NONBLOCK", 0):
        try:
            os.set_blocking(descriptor, True)
        except OSError as error:
            raise StorageError(f"{path} could not be opened for writing: {error}") from error


def _linked(status: os.stat_result) -> bool:
    """Whether what `lstat` described is a link: a symbolic one, or a junction on Windows.

    A junction is not a symbolic link to `stat`, and Windows says it is one only through the
    reparse tag, which exists on no other platform. Other reparse points, a file a cloud service
    keeps as a placeholder among them, are no link and are left alone.
    """
    return stat.S_ISLNK(status.st_mode) or getattr(status, "st_reparse_tag", 0) in _LINK_TAGS


def _replaceable(path: Path) -> None:
    """Refuse a name taken by anything but a regular file this client may write, if it is taken."""
    try:
        status = path.lstat()
    except FileNotFoundError:
        return
    except OSError as error:
        raise StorageError(f"{path} cannot be replaced: {error}") from error

    if not stat.S_ISREG(status.st_mode) or not os.access(path, os.W_OK):
        raise StorageError(f"{path} is not a file this client can replace")


def _shared(mode: int, owner: int, me: int) -> str:
    """Why a directory that already existed is not this client's to write a key into, if it is not.

    A directory somebody else owns, or one another account may write to, lets that account put
    a file of its own choosing where the key is about to go, or swap `authority.pem` afterwards
    for an anchor it holds the key to. Local code execution as this user is conceded throughout;
    as some other user it is not. Asked only where the platform has modes: on Windows the ACL
    decides, and nothing here can read it.
    """
    if owner != me:
        return "it belongs to another account"

    if mode & (stat.S_IWGRP | stat.S_IWOTH):
        return f"other accounts may write to it (mode {stat.S_IMODE(mode):o})"

    return ""


def _make(directory: Path) -> None:
    """Create the directory and whatever it needs above it, narrowing only what this created.

    The narrowing has to happen after the fact rather than in the call: `mkdir` applies its
    `mode` to the leaf alone and creates everything above it with the process umask, so a
    `pykeepassgate` directory this call brings into existence would name which profiles exist
    to anybody while the files inside it are not readable at all.

    **What was already there keeps the mode it had**, and that is the whole of what this
    refuses to do. A directory the caller named is the caller's, and its parent is nobody's
    business here: `--directory ~/agent` would otherwise change the mode of a home directory,
    and a parent this process does not own, `/tmp` among them, would refuse the change and
    raise. `prepare` is the only caller and runs this once, before the exchange, so a refusal
    then costs nothing; what is written afterwards goes through the handles `prepare` opened, and
    `save` on its own prepares for itself.

    **Each directory this made is flushed into the directory above it**, for the reason `_flush`
    gives.
    """
    # Collected before the call, because afterwards there is no way to tell what it made.
    fresh = [path for path in (directory, *directory.parents) if not path.exists()]
    directory.mkdir(parents=True, exist_ok=True, mode=stat.S_IRWXU)
    for path in fresh:
        _own(path, stat.S_IRWXU)
        _flush(path.parent)


def _flush(directory: Path) -> None:
    """Put a directory's own entries on the disk, which flushing the files inside it does not.

    On POSIX a file's name is the directory's data rather than the file's, and `fsync(2)` on the
    file leaves the name in the system's cache: a power loss could then take away a new file, or a
    new directory, whose contents were flushed. That would undo a first pairing's identity, and
    the copies a renewal keeps beside the identity's own while the four files are written over.
    **Nothing on Windows**, which cannot open a directory to flush it, and whose file system
    journals a file's name with the rest of the file's metadata.
    """
    if os.name == "nt":
        return

    # cspell:ignore RDONLY
    try:
        descriptor = os.open(directory, os.O_RDONLY | getattr(os, "O_DIRECTORY", 0))
        try:
            os.fsync(descriptor)
        finally:
            os.close(descriptor)
    except OSError as error:
        raise StorageError(f"{directory} could not be flushed to the disk: {error}") from error


def _write(path: Path, descriptor: int, content: bytes) -> None:
    """Replace what the handle `prepare` opened holds, truncating it only now.

    The file was created closed, with the mode in the call, rather than created open and
    narrowed after: `Path.write_bytes` creates with the process umask, which is world-readable
    under the usual one, and the client's key would exist at 0644 until a `chmod` caught up.

    **A file that was already there is narrowed before anything goes into it**, through the
    handle, because the name may be somebody else's link by now. The mode at opening applies
    only where the file is created, so an overwrite keeps whatever the old file had, and a
    re-pair is an overwrite: narrowed afterwards, the new key sat at the old mode until the
    `chmod`, and a narrowing refused was refused with the key already in the file.

    **And it is on the disk before this returns**, flushed rather than left to the system's
    cache, because a renewal takes the other copies of an identity away once it has written this
    copy, and gives the old certificate up on the gate: written and not flushed, a power loss
    straight after a renewal that reported success could leave the identity's files empty with
    neither copy left and the old certificate revoked. That is the file's data: its name is the
    directory's, which `Prepared.write` flushes once all four are written.
    """
    _own(path, _OWNER_ONLY, descriptor)

    try:
        os.ftruncate(descriptor, 0)
        os.lseek(descriptor, 0, os.SEEK_SET)
        view = memoryview(content)
        while view:
            view = view[os.write(descriptor, view) :]
        os.fsync(descriptor)
    except OSError as error:
        raise StorageError(f"{path} could not be written: {error}") from error


def _own(path: Path, mode: int, descriptor: int | None = None) -> None:
    """Narrow what a platform with permissions will honor.

    Suppressed on Windows only, where the inherited ACL is what actually decides and a
    `chmod` means almost nothing either way. Everywhere else a refusal means the key is
    still readable by whoever could read it before, which is the one thing this function
    exists to prevent, so it is reported rather than swallowed.
    """
    if os.name == "nt":
        with contextlib.suppress(OSError):
            path.chmod(mode)
        return

    try:
        if descriptor is None:
            path.chmod(mode)
        else:
            # A descriptor has no `Path` to ask, and the name may be somebody else's link.
            os.chmod(descriptor, mode)  # noqa: PTH101
    except OSError as error:
        raise StorageError(f"{path} could not be made owner-only: {error}") from error


def _text(bundle: dict[str, Any], key: str) -> str:
    value = bundle.get(key)
    if not isinstance(value, str) or not value:
        raise ProtocolError(f"the bundle is missing {key}")

    return value


def _base64(value: str, key: str) -> bytes:
    try:
        return base64.b64decode(value, validate=True)
    except ValueError as error:
        raise ProtocolError(f"the bundle's {key} is not base64") from error
