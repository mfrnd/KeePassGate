"""A paired client, and every route the gate serves it.

**This is the reference implementation, so what is here is what exists.** Every operation the
routing table declares has a method, and the absence of a method reads as the absence of a route
rather than as something nobody got round to. `tests/pykeepassgate/test_reference.py` holds this to
the document itself, so a route added to the plugin and not to this fails there.

Every request is its own connection, named freshly from the gate key. That is not a cost worth
optimizing away: it is what makes a passive observer see a different name each time.

**`root` is a group identifier.** Every method taking a group takes it, so a client granted only
`create` can put something somewhere without first being granted `list` to find out where.
"""

from __future__ import annotations

import base64
import contextlib
import json
import re
import ssl
from collections.abc import Callable, Iterator, Mapping
from dataclasses import dataclass, field
from datetime import UTC, datetime, timedelta
from pathlib import Path
from typing import Any, Literal, NoReturn
from urllib.parse import quote

from cryptography import x509
from cryptography.exceptions import UnsupportedAlgorithm

from . import compatibility, sni, transport
from . import credentials as credentials_module
from .create_key import entry_uuid, new_create_key
from .errors import (
    CreateUncertain,
    GateError,
    GateUnavailable,
    NoAttachment,
    NoField,
    NoIcon,
    NotAdmitted,
    PreconditionFailed,
    ProtocolError,
    RenewalRefused,
    RenewalRefusedForever,
    RenewalRefusedThisSession,
    RenewalTooEarly,
    RenewalUnanswered,
    RouteRefused,
    StorageError,
    TransportError,
    UuidTaken,
)
from .model import (
    EXPIRES,
    Access,
    Attachment,
    Entry,
    Field,
    Group,
    Identity,
    icon_name_stored,
    made,
)
from .pairing import lifetime_text

STATUS_PATH = "/gate/status"

IDENTITY_PATH = "/gate/whoami"

CERTIFICATE_PATH = "/gate/certificate"

RENEW_PATH = "/gate/renew"

CLOCK_LEEWAY = timedelta(minutes=5)
"""The time an expired certificate is still offered, since the gate's clock decides.

The five minutes the plugin's authority backdates a certificate by, `AuthorityIssuer.Backdate`, for
a client clock behind the gate's, granted here the other way, to a clock ahead of it.
"""

ROOT = "root"
"""The root group's identifier, accepted in place of a UUID wherever a group is named."""

INCLUDE_EXPIRED = "includeExpired"
"""The query parameter that leaves expired entries out of a listing when it is `false`."""

AUTO = "auto"
"""The `expires` of a create that asks for the expiry KeePass's options give every new entry."""

ICON = re.compile("[0-9]|[1-5][0-9]|6[0-8]|[0-9A-Fa-f]{32}")
"""An icon as the gate takes it: the number of a built-in icon, or a custom icon's identifier."""

LARGEST_ICON_PICTURE = 524288
"""The most bytes the gate takes as the picture of an icon."""


def _segment(text: str) -> str:
    """One path segment, escaped, or a refusal of text that addresses nothing.

    Nothing is left unescaped, the separator least of all: the gate splits a path before it decodes
    it, so an attachment called `a/b` is addressable exactly because its slash arrives escaped.

    **Refused rather than sent**, as `transport._check` refuses a path it will not send: an empty
    segment, which made `/groups//entries` of a group given as `""`, and text UTF-8 cannot encode,
    a lone surrogate such as a name taken from argv that was not UTF-8 brings on POSIX, which left
    `quote` as `UnicodeEncodeError`, a `ValueError` and no `GateError`.
    """
    if not text:
        raise ProtocolError("an identifier or a name in a path is never empty, and this is empty")

    try:
        return quote(text, safe="", errors="strict")
    except UnicodeEncodeError:
        raise ProtocolError(
            f"{text!r} is text UTF-8 cannot encode, so it names nothing the gate holds"
        ) from None


@dataclass(frozen=True)
class Status:
    """The status route's answer about the gate and the database this client reached.

    `version` is the plugin's release, which is the version of the API's contract: this client
    works with it when the two have the same major version and this client's major and minor do
    not lead it, `API.md` §411. `revision` is the commit the plugin was built from, in full, or
    empty for a build that carries none: every build between two releases carries the same
    version, and this tells them apart.
    """

    ok: bool
    database: str
    version: str
    revision: str


@dataclass(frozen=True)
class NewField:
    """A custom field `create_entry` makes with its entry, under its name in `fields`.

    `value` and `protected` are `create_field`'s: `protected=True` stores the value protected
    whatever the field is called, and leaving it `False` sends no marker, so the database
    protects the value only where it protects that name. Its repr leaves the value out, as every
    repr here leaves out what it holds.
    """

    value: str = field(repr=False)
    protected: bool = False


@dataclass(frozen=True)
class Renewal:
    """The result of a renewal: the client's new identity, and what became of the old identity.

    `unrevoked` and `retired` are both `None` when everything went: the old certificate is revoked
    and the files stored for it are gone. Otherwise `retired` is where the old identity is still
    kept, because revoking a certificate takes presenting it, and `unrevoked` is the refusal giving
    it up met. A `RouteRefused` whose `error` is `not verified` is a certificate the gate already
    refuses, whose file the operator settles. A `GateUnavailable` and a `RouteRefused` whose `error`
    is `not saved` leave it admitted, and after anything else, a lost answer among it, the gate may
    have taken it away already. Beside a `retired`, `unrevoked` is `None` when the gate took the
    certificate back and only removing the files stored for it failed.

    `stopped_by` is the exception with which a callable of the program's own stopped the revocation
    of the old certificate, and `None` when none did. From `on_wait`, it is the exception raised
    before a wait on a refusal, or the `TypeError` for what `on_wait` handed back. `unrevoked` is
    then that refusal, a `GateBusy`, a `DatabaseLocked` or an `AuthorityUndecided`, which leaves the
    old certificate admitted. From `dial`, it is the exception raised, or the `TypeError` for what
    `dial` handed back, and `unrevoked` is a `TransportError`. `retired` is where the old identity
    is kept, as after any other refusal.

    **`unrevoked` and `stopped_by` carry their tracebacks**, which lead back through the frames
    that gave the old certificate up to the frame of `renew`, which holds the files of both
    identities, keys and all, and on to the frame that called it. A program that keeps either, in
    a log record for instance, keeps those files and the client that presented the old certificate
    alive for as long as it does. And a program done with them drops them, and the `Renewal`,
    before the frame that called `renew` ends: held there as it ends, they keep that frame alive
    until the cyclic collector runs, and the files and the client with it.
    """

    credentials: credentials_module.Credentials
    unrevoked: GateError | None
    retired: Path | None
    stopped_by: Exception | None = None


# Python's names for what an `on_wait` must not hand back: cspell:ignore awaitable coroutine
class _Encrypted(Exception):
    """An encrypted key reached by a reader that asks nobody for its password."""


def _unasked() -> bytes:
    """A key password that is never given: a key that needs it raises `_Encrypted`."""
    raise _Encrypted


class GateClient:
    """One paired identity, talking to one gate."""

    def __init__(
        self,
        credentials: credentials_module.Credentials,
        *,
        connection_timeout: float = transport.DEFAULT_CONNECTION_TIMEOUT,
        host: str = transport.LOOPBACK,
        dial: transport.Dial = transport.create_connection,
        retry_busy_timeout: float | None = transport.DEFAULT_RETRY_BUSY_TIMEOUT,
        retry_locked_timeout: float | None = transport.DEFAULT_RETRY_LOCKED_TIMEOUT,
        retry_undecided_timeout: float | None = transport.DEFAULT_RETRY_UNDECIDED_TIMEOUT,
        max_response_kilobytes: int = transport.MAX_RESPONSE_KILOBYTES,
        key_password: transport.KeyPassword | None = None,
        on_wait: transport.OnWait | None = None,
        retry_create_timeout: float | None = transport.DEFAULT_RETRY_CREATE_TIMEOUT,
    ) -> None:
        """Take a paired identity, how long to wait on its socket, and where to dial it.

        The retry budgets are how long this client will go on waiting out a `503`, one for each word
        it knows how to wait out. Each is `None` here: nothing retries unless a caller asks for it,
        and without a budget the refusal is raised unchanged. They are separate because each ends
        differently: a busy KeePass is in the middle of something, a locked one is waiting for a
        person to come back, and an undecided one for a person to choose between two authorities,
        which may not be this client's. A `503` with a word none of them names is never waited out.
        `send`, and every method that reads or writes a group or an entry with its tag, can override
        any of them for one call, and `connection_timeout` with them.

        **`retry_create_timeout` is how long `create_entry` goes on sending a create again whose
        answer was lost**, `transport.DEFAULT_RETRY_CREATE_TIMEOUT` unless given, which gives why
        this one budget waits by default, and `None` for not sending it again at all, and
        `create_entry` takes a budget of its own for a single call. **Read off a clock, unlike
        the others**, from the first failure that may have reached the gate: no try starts once
        it has passed and no wait runs past it, so the call ends within it and the connection
        timeouts of a single try. A try waits out its `503`s on the three budgets above, as any
        request does, and those waits end at it as well.

        **`on_wait(error, delay)` is called before each wait this client makes.** `error` is the
        refusal, raised by a `503` or read off the certificate of a locked database, and `delay` the
        seconds about to be waited. It is called for every request made through this client: the
        status route asked before the first, every method, a renewal's own waits, the held
        approval's among them, and the revocation of the certificate a renewal replaced. **Before
        `create_entry` sends a create again, `error` is the `CreateUncertain` it would raise if it
        stopped there**, carrying the create key and the identifier, so a program that stops the
        repeats there knows how to settle the create. **It may make no request on this client**,
        which would call it again before anything is slept.

        A callback that returns changes nothing about the wait, unless it hands back a coroutine, a
        generator, an async generator or another awaitable. A callback that raises ends the waiting,
        and its exception reaches the caller in place of the wait, with nothing slept and nothing
        more asked. Only a renewal giving up the certificate it replaced differs: `renew` has
        renewed by then, and hands an `Exception` raised there back on the `Renewal`, while a
        `KeyboardInterrupt` or a `SystemExit` leaves `renew` as it came.

        `None`, the default, calls nothing and leaves every wait as it is. An `on_wait` that cannot
        be called is a `ValueError`, and so is a coroutine function, a generator function, an async
        generator function, or an object with any of those as its `__call__`, which this client
        would call and never await or iterate. A callable handing back a coroutine, a generator, an
        async generator or another awaitable all the same, a lambda calling a coroutine function for
        example, is a `TypeError` at the wait it was called for, in place of that wait, with the
        refusal as its `__context__`.

        `max_response_kilobytes` is how much of its answer a read takes, in kilobytes of 1024
        bytes, unless the read is given its own, and an answer over it fails whole with
        `ProtocolError` naming the setting, rather than arriving cut short. The plugin serves
        every listing whole and an entry or an attachment at any size, so those answers grow with
        what the database holds, and they are what the setting bounds: the listings of groups
        and of entries, the reads of a group, an entry, a field and an attachment, the listings
        of an entry's fields and attachments, and whatever `get` and `send` ask. Each takes a
        limit of its own for one call, so a caller raises it for the read that needs it rather
        than for every read. **Every other exchange is read under
        `transport.BOUNDED_RESPONSE_KILOBYTES` whatever this holds**, since its answer has a
        bounded shape: the status, the identity, what this client may do at a node, `head`, the
        answer to a write, a revocation and a renewal. So a limit lowered for the reads cannot
        stop this client renewing its certificate or giving it up.

        **A setting that could not work is refused here**, with a `ValueError` naming it, before
        anything is dialed, and the command line refuses the same: a limit on an answer that is
        not a whole number of kilobytes, 1 or more, a socket timeout that is not a finite
        number of seconds above zero, a budget that is neither `None` nor a finite number of
        seconds from zero, a port in the credentials that TCP does not have, and a host that is
        not text, or for the `dial` a client has unless given another, a name `socket` could not
        encode to resolve.

        `key_password` opens a key that pairing or a renewal stored under one: the password, as text
        or bytes, or a callable returning it, which is asked only if the key turns out to be
        encrypted, and once. A key that is not encrypted is opened without it, and one given for it
        is not used. An encrypted key with no password, or one the password does not open, is a
        `StorageError` naming `identity.pem`.

        The host is where the socket goes and nothing else. It is not part of the identity and is
        not stored with it: the same paired client reaches the same KeePass through a tunnel or
        directly, and which of those is happening is a property of the caller's machine rather than
        of the pairing. So it is given here rather than read back from the credentials, and it
        defaults to loopback, which is where the gate itself binds.

        It does not reach the name in the ClientHello either. That is minted per connection from
        the gate's key and is what the gate resolves this client by; a tunnel changes the address
        the bytes travel to and changes nothing the gate sees.

        `dial` is what makes the connection for the host and the port: a callable taking them and
        the timeout and returning a connected socket, `socket.create_connection` unless given.
        TLS and everything above it is layered over what it returns, and each wait on that socket
        is bounded by `connection_timeout` whatever made it. A renewal dials with it as well, both
        for the renewal and for giving the old certificate up.

        **A renewal waits at least `transport.PAIRING_CONNECTION_TIMEOUT`** for its answer,
        whatever `connection_timeout` is, because it waits on a person as a pairing does and the
        gate gives it the same six minutes: a client that hung up sooner would leave the operator's
        approval written and saved for a certificate nobody holds. A longer `connection_timeout` is
        kept, which is what a client gives when it expects a slow save, since the gate holds the
        connection through a save however long it takes. Giving the old certificate up afterwards
        asks nobody, and waits `connection_timeout`.
        """
        transport.port_number(credentials.port)
        self._credentials = credentials
        self._connection_timeout = transport.connection_limit(connection_timeout)
        self._dial = transport.dial_limit(dial)
        self._host = transport.host_limit(host, dial)
        self._retry_busy_timeout = transport.retry_limit("retry_busy_timeout", retry_busy_timeout)
        self._retry_locked_timeout = transport.retry_limit(
            "retry_locked_timeout", retry_locked_timeout
        )
        self._retry_undecided_timeout = transport.retry_limit(
            "retry_undecided_timeout", retry_undecided_timeout
        )
        self._retry_create_timeout = transport.retry_limit(
            "retry_create_timeout", retry_create_timeout
        )
        self._max_response_kilobytes = transport.response_limit(max_response_kilobytes)
        self._key_password = transport.key_password_limit(key_password)
        self._on_wait = transport.on_wait_limit(on_wait)
        self._opened: bytes | None = None

        # Whether the gate's version has been compared with this client's yet, which `_exchange`
        # does before the first request it sends, by way of `status`.
        self._compatible = False
        self._context = transport.paired_context(
            credentials.authority, credentials.identity, self._unlock
        )

        # Read once, beside the context, because the two are one identity. `gate_key` is a
        # property that reads its file on every access, so leaving it to `send` would let a
        # re-pair under a live client send names built from the new key while presenting the
        # old certificate and pinning the old anchor. A client is one identity, and a
        # re-pair is a new client.
        self._gate_key = credentials.gate_key
        # The certificate this client presents, read beside the context for the same reason, by
        # its admission key, which a renewal tells a copy beside the identity by, and its expiry,
        # which `_once` refuses a request by: the file it was read from can change under this
        # client after this.
        presenting = credentials_module.certificate_in(credentials.identity)
        self._presenting = credentials_module.admission_key_of(presenting)
        self._expires = presenting.not_valid_after_utc

    @classmethod
    def open(
        cls,
        directory: Path | None = None,
        profile: str = "default",
        *,
        host: str = transport.LOOPBACK,
        dial: transport.Dial = transport.create_connection,
        connection_timeout: float = transport.DEFAULT_CONNECTION_TIMEOUT,
        retry_busy_timeout: float | None = transport.DEFAULT_RETRY_BUSY_TIMEOUT,
        retry_locked_timeout: float | None = transport.DEFAULT_RETRY_LOCKED_TIMEOUT,
        retry_undecided_timeout: float | None = transport.DEFAULT_RETRY_UNDECIDED_TIMEOUT,
        max_response_kilobytes: int = transport.MAX_RESPONSE_KILOBYTES,
        key_password: transport.KeyPassword | None = None,
        on_wait: transport.OnWait | None = None,
        retry_create_timeout: float | None = transport.DEFAULT_RETRY_CREATE_TIMEOUT,
    ) -> GateClient:
        """Load a paired identity from where `pair` put it.

        Everything that is not the identity is given here rather than read back with it, and for
        the same reason: where to dial, how long to wait on the socket and how long to wait out a
        refusal are the caller's, not the pairing's. This is the way a caller is meant to build
        one, so a setting it cannot reach is a setting nobody has. The key's password is given
        here as well, for a key stored under a password, since it is not stored beside the key,
        and so is `on_wait`, called before each wait the client opened makes, as the constructor
        takes it.

        **If a renewal stopped while it wrote the identity over, the error names that renewal.** A
        crash or a power loss there can leave a file of the identity's own cut short, and then
        nothing opens it, a renewal included, so no renewal reaches the refusal that states how to
        finish. When every file in the identity's directory is as the renewed identity in
        `<dir>.renewing` or the copy in `<dir>.retired` holds it, whole or cut short, and at least
        one of them is cut short, the `StorageError` raised here leads with the renewed identity and
        how to put it in place, and then names what would not open, `_naming_renewal`. A file a
        power loss left at its full length with zeros in it is not recognized.
        """
        where = directory or credentials_module.default_directory(profile)
        asked = transport.key_password_limit(key_password)

        def opened(password: transport.KeyPassword | None) -> GateClient:
            with credentials_module.unwritten(where):
                return cls(
                    credentials_module.load(where),
                    connection_timeout=connection_timeout,
                    host=host,
                    dial=dial,
                    retry_busy_timeout=retry_busy_timeout,
                    retry_locked_timeout=retry_locked_timeout,
                    retry_undecided_timeout=retry_undecided_timeout,
                    max_response_kilobytes=max_response_kilobytes,
                    key_password=password,
                    on_wait=on_wait,
                    retry_create_timeout=retry_create_timeout,
                )

        with _naming_renewal(where):
            if callable(asked):
                # Asked for with the files let go, since a person may be typing it, and only once
                # everything else about them and the settings is found usable.
                with contextlib.suppress(_Encrypted):
                    client = opened(_unasked)
                    client._key_password = asked
                    return client

                asked = transport.key_secret(asked)

            return opened(asked)

    @property
    def host(self) -> str:
        """The host this client dials, which is loopback unless something is tunneling."""
        return self._host

    @property
    def credentials(self) -> credentials_module.Credentials:
        """This client's paired identity, worth showing a person before the client does anything."""
        return self._credentials

    def entry_uuid(self, create_key: str) -> str:
        """The identifier `create_entry` makes the entry under for this create key, asked of nobody.

        Computed from this client's own client key, which a renewal keeps, so the identifier is
        the same before and after a renewal. `create_key` is a random value made fresh for a
        single create, as `new_create_key` makes it, and is refused with `ValueError` as
        `entry_uuid` in `pykeepassgate.create_key` refuses it.
        """
        return entry_uuid(self._credentials.client_key, create_key)

    def status(self) -> Status:
        """The route that proves a connection and nothing else.

        It reads nothing out of the database on purpose, which is why it is one of the routes
        declaring `x-kpg-verb: none`, beside `identity`, `revoke_certificate`, `renew` and the two
        pairing routes, as the routing document lists them: no grant could allow or refuse it,
        because it reaches nothing a grant is about. It exists to prove a connection rather than
        to be useful.

        A client can use it to answer three questions at once: whether the gate is listening,
        whether this certificate is still admitted, and whether the database is unlocked.

        **And it is how this client knows it works with the gate**, which every other request
        waits for: a gate whose version it does not work with, `API.md` §411, raises
        `IncompatibleGate` here, naming both versions, and so does every request after it.

        Every member this client hands on is read as the document declares it, here and in every
        other answer: `bool` would read the text "false" as true, and `str` a `null` as the word
        "None". The `count` of a listing and the `ok` of a write are not read.
        """
        return self._status(self._exchange("GET", STATUS_PATH, None, _refuse, comparing=False))

    def _status(self, reply: transport.Response) -> Status:
        """Read the status route's answer, and refuse a gate this client does not work with."""
        body = _object(reply)
        ok, database = body.get("ok"), body.get("database")
        version, revision = body.get("version"), body.get("revision")
        if not isinstance(ok, bool) or not (
            isinstance(database, str) and isinstance(version, str) and isinstance(revision, str)
        ):
            raise ProtocolError("the gate answered its status in a form this client cannot read")

        compatibility.refuse_incompatible(version)
        self._compatible = True
        return Status(ok=ok, database=database, version=version, revision=revision)

    def identity(self) -> Identity:
        """This client's identity, as the database it reached admitted it.

        `GET /gate/whoami` declares `x-kpg-verb: none`, as the status route does: everything it
        answers was settled when the connection was admitted, out of this client's own record, so
        no rule is asked and a client the rules let reach nothing may still ask who it is.

        `credentials` holds what the operator approved at pairing or at the last renewal, and
        reading it takes no connection. The answer here is what holds now: `profiles` holds those
        the rules are asked about, without any name the database no longer holds, and
        `removed_profiles` holds the names left out, which grant nothing until the operator names
        them again.
        """
        return Identity.of(self._request("GET", IDENTITY_PATH, None, _refuse))

    def revoke_certificate(self) -> None:
        """Give up the certificate this client presents.

        `DELETE /gate/certificate` takes no body and names nothing, because the certificate on
        the connection is what is given up: a client can give up its own certificate and nobody
        else's. The gate takes that single certificate away by a record of its store, saves, and
        reads the file back before it answers, and from the next connection on every call made
        with that certificate raises `NotAdmitted`. A certificate renewed from it stays
        admitted; revoking the client, which the gate's Clients page does, is another act and
        refuses every certificate the client holds. A write that does not land is taken back
        out.

        **A failure names what it left behind, in the gate's word on the `RouteRefused`.** `not
        saved` kept nothing, so the client is still admitted and asking again is safe. `not
        verified` is a certificate given up that KeePass holds in memory and may not have in the
        file: the certificate is already refused, so asking again raises `NotAdmitted`, and
        whether the file keeps it is the operator's to settle. A `503` is answered before
        anything is written, so it is waited out as on every route.

        The files stored for this client are left as they are, since they are the caller's business:
        `forget` takes them away, and the command line's `revoke` calls it once this has returned.
        """
        self._request("DELETE", CERTIFICATE_PATH, None, _refuse)

    def renew(
        self, lifetime: timedelta | None = None, allow_shared_directory: bool = False
    ) -> Renewal:
        """Ask the operator for a new certificate, keep it in place of this one, give this one up.

        `POST /gate/renew` blocks while the operator reads a dialog, as pairing does, and answers
        with the bundle pairing answers with. **`lifetime` is a proposal**, a `timedelta` of whole
        days from `SHORTEST_LIFETIME` to `LONGEST_LIFETIME`, refused with `ValueError` before
        anything is sent. The operator picks the lifetime, and `expires` on the renewed credentials
        shows it.

        **A refusal raises `RenewalRefused`**, or `RenewalRefusedThisSession`, `RenewalTooEarly` or
        `RenewalRefusedForever` when the operator answered more than this once. Nobody answering
        raises `RenewalUnanswered`. None of them changes anything stored, and this client stays what
        it was. Nor does `500 not recorded`, a `RouteRefused`: the operator approved and the gate
        could not confirm that the file holds the new record, so nothing was handed over.

        **The request waits at least `transport.PAIRING_CONNECTION_TIMEOUT`** on the socket, six
        minutes, or this client's `connection_timeout` when that is longer. The gate answers only
        once the operator has, after waiting for the screen behind any other pairing or renewal. It
        then writes and saves before it answers, and holds the connection through a save however
        long it takes. Hanging up sooner would lose an approval already saved, and a
        `RenewalUnanswered` the gate sends once its dialog's two minutes are up.

        **A `503` is the gate's, answered before anything is written.** It is raised as on every
        route, as the class its word names, or waited out on this client's own budget for that word
        where it has one, since no budget is given per call here. Waiting one out sends the renewal
        again, and a renewal refused busy waits its turn for the screen again: the operator's dialog
        comes up again for it, and a busy answer can take two and a quarter minutes to arrive.

        **The exception is an approval the gate holds.** When the operator approved and KeePass was
        too busy to write it, `GateBusy` carries `held_until`, and this call asks again by itself,
        every `Retry-After`, whatever the busy budget. It asks until the renewal is written without
        the dialog, that moment passes or KeePass locks, within the six minutes the gate gives a
        renewal. This client's `on_wait` is called before each of those waits as before every other,
        and a callback that raises there stops this call from asking again, with nothing stored
        changed. The approval is not lost by that: the gate keeps it until `held_until` or until
        KeePass locks, and the same renewal asked again before then, from the same certificate with
        the same lifetime, is written without the dialog.

        **This client carries on as the new identity**, for every call after this one: it is the
        same client asking for the same things, and the old certificate is about to be refused.
        **The new key is stored as the old key was**: under the password that opened the old key, or
        under none when the old key needed none. Nobody is asked for the password again, since the
        client already holds it.

        **Then the old certificate is given up**, with `revoke_certificate` as the identity it
        belongs to, because the gate leaves the old record in place. So after an answer lost on the
        way the old certificate still works and the renewal can be asked for again, while the
        certificate that answer held is the operator's to take away.

        **A revocation that did not happen is reported on the `Renewal` rather than raised**,
        because the renewal itself succeeded and this client is already the new identity: raising
        would read as the opposite. The old identity is then kept beside the new identity, at
        `retired`, since giving it up later takes presenting it. **An `on_wait` that raises during
        the revocation is reported the same way**, and stops it there. `stopped_by` is the exception
        it raised, and `unrevoked` the refusal it was called to wait out, so a program can tell from
        the `Renewal` alone that the old certificate is still admitted, and why. The `TypeError` for
        an `on_wait` handing back a coroutine, a generator, an async generator or another awaitable
        there is reported the same way. **Only an `Exception` is carried**: a `KeyboardInterrupt`, a
        `SystemExit` or anything else that is no `Exception` leaves `renew` as it came, with the
        renewal made all the same and the old identity kept at `<dir>.retired`.

        **The new identity is stored whole beside the old identity before it is put in place.**
        Three directories are made ready before anything is asked, so that a directory that cannot
        hold an identity costs nothing: `<dir>.renewing`, which receives the new identity,
        `<dir>.retired`, which receives a copy of the old identity, and the identity's own. Once the
        new identity and the copy are both whole, the four files of the identity's own directory are
        written over with the new files, and `<dir>.renewing` is taken away. **Only those four are
        written over**: anything else a program keeps in the directory stays where it is. Every file
        is on the disk, flushed, before a copy of either identity is taken away, and on POSIX so is
        every directory's record of the names in it. `allow_shared_directory` waives `prepare`'s
        ownership check on the identity's own directory, for an identity paired into a directory
        shared on purpose. The two beside it are this client's own and are never waived.

        **Until its certificate is written to `<dir>.renewing`, the new identity is held in memory
        alone.** A crash or a power loss loses it. So does a failure of the write that stores it,
        raised as a `StorageError` naming the lost certificate by its admission key, and so does an
        answer that does not read, raised as `ProtocolError` after the operator approved. The gate
        admits that certificate all the same, and the operator takes it away alone, with **Take
        certificate away** on the KPG tab's clients page. A crash or a power loss once the
        certificate is written and before the rest is leaves it in `<dir>.renewing`, and the next
        renewal refuses to start over it, naming it.

        **From the moment the new identity is stored, each of the two is whole somewhere**, and a
        person can finish an interrupted renewal. A failure while the four files are written over,
        before the last of the four is, puts the old files back, keeps the copy in `<dir>.retired`,
        as a renewal stopped before that write keeps it, and names where each identity is. A failure
        only at the flush after them leaves the new identity in place. **A crash or a power loss
        while the four files are written over puts nothing back**, and can leave a file of the four
        cut short. If the identity then does not open, `open` names the renewed identity and how to
        finish from it, unless the renewed certificate has expired by this machine's clock. If it
        still opens, as it can when a file lacks only its last line break, the next renewal refuses
        to start over the renewed identity.

        **The identity's directory is held for the whole renewal**, `credentials.exclusive`. A
        pairing, a renewal, a revocation or a removal there by anybody else raises `IdentityInUse`
        meanwhile, and so does this call while another of them is under way, before anything is
        asked.

        **The directory has to hold the certificate this client presents, or nothing is asked.** The
        renewal copies the identity out of it, and gives the old certificate up by presenting the
        copy. So if the directory no longer holds that certificate beside the whole of its key and
        the other three files, the renewal refuses to start, with a `StorageError` naming the
        directory and nothing touched. A file is then gone or cut short, or the directory holds
        another certificate, as pairing again or a renewal in another process leaves it. The
        certificate this client presents is the certificate it opened with, or the renewed
        certificate it became. It is read once, beside the context that presents it, so that a copy
        beside the identity is told from it whatever the files hold later.

        **A renewed identity an earlier renewal left in `<dir>.renewing` is asked about first.** The
        gate hands a renewed identity over only once its record is saved, so its key may be the only
        key of a certificate the gate admits. The renewal presents it at `GET /gate/whoami`. If the
        gate admits it, the renewal refuses to start, with a `StorageError` stating how to finish
        the renewal that stopped, which offers to give the renewed identity up only where that
        leaves a whole identity in place. If the gate refuses it, the renewal refuses to start as
        well and keeps its files, since an older copy of the database may have answered: `revoke` or
        `forget` takes them away.

        A renewed identity whose certificate has expired is forgotten, but only once the gate admits
        the certificate this client presents, since this machine's clock may run ahead of the
        gate's. If the gate does not admit that certificate, `NotAdmitted` names the renewed
        identity, with nothing touched. A renewed identity whose certificate this client presents is
        not asked about, and refuses the renewal if the identity in place does not hold all of it.

        **A renewed certificate nothing can present refuses the renewal too**, with nothing asked.
        Its key is cut short, or the files beside it do not load as an identity, as a crash while
        the renewal stored it or a removal stopped part way leaves them. The gate may admit it until
        it expires, the directory may hold its only key, and nothing can ask, so the refusal names
        it by its admission key for the operator to take away alone. Removing that directory lets
        the renewal go on. A file there that will not be read at all, held open by another program,
        refuses the renewal with nothing asked, since it may hold the only key, and so does a key
        there in a form this client cannot read.

        A directory holding no certificate that reads is written over. A renewal that stopped before
        its answer leaves such a directory, and so does a removal, since `forget` takes
        `identity.pem` first and goes on past a file held open. The exception is an `identity.pem`
        held open itself, which then stands alone: it is named as a certificate nothing can present,
        unless it is the certificate this client presents.

        **An old identity an earlier renewal kept in `<dir>.retired` is given up next**, before the
        new certificate is asked for, and only once the gate admits the certificate this client
        presents, which the renewal asks at `GET /gate/whoami`. A refusal there raises `NotAdmitted`
        with nothing given up: the renewal would stop at it in any case, and the identity kept may
        then be the identity of this client the gate admits. Otherwise the renewal presents the kept
        certificate to give it up. A certificate the gate refuses counts as given up, and so does a
        certificate that has expired, which is not presented at all: the gate admits this client by
        a newer certificate, so the identity kept is forgotten and the renewal goes on.

        While the gate does not take the kept certificate back, the renewal refuses to start, with a
        `StorageError` naming the directory, since a second identity kept beside the first would
        have nowhere to go. It also refuses, with nothing asked, over a kept certificate nothing can
        present, a key cut short or files that do not load or open as an identity, until that
        certificate has expired, and names it by its admission key for the operator to take away
        alone. A refusal to open an encrypted key there comes out as it came, since nothing tells a
        password that does not open it from damage.

        **An `on_wait` that raises while the kept certificate is presented ends the renewal there**,
        before the new certificate is asked for. Its exception is raised in place of whatever giving
        the certificate up would have ended in, and the identity kept stays where it was, for the
        next renewal to give up first. An `on_wait` that raises while the gate is asked about this
        client or about a renewed identity left behind ends the renewal too. Its exception is raised
        as it came and never read as the gate's refusal. The `TypeError` for an `on_wait` handing
        back a coroutine, a generator, an async generator or another awaitable there ends it the
        same way.

        **In `<dir>.renewing` and `<dir>.retired`, only an identity of this client's own is acted
        on**: an identity trusting the authority this client trusts, which a renewal never changes,
        and holding the certificate this client presents or carrying this client's key, as
        everything a renewal leaves there does. An `authority.pem` gone or holding no certificate
        that reads, and a `client.json` that does not load, tell nothing either way, as a crash or a
        removal can leave them. Any other identity there is some other client's, kept there by a
        `directory` naming that path. It stops the renewal before anything is asked, with a
        `StorageError` naming it and nothing there touched, since presenting it would revoke it and
        forgetting it would remove it.
        """
        written = None if lifetime is None else lifetime_text(lifetime)
        with credentials_module.exclusive(
            self._credentials.directory, "the renewal", writing=True
        ):
            return self._renew(written, allow_shared_directory)

    def _renew(self, written: str | None, allow_shared_directory: bool) -> Renewal:
        """`renew`, once the identity's directory is held and the lifetime is as the wire has it."""
        directory = self._credentials.directory
        staging = credentials_module.beside(directory, credentials_module.RENEWING)
        retired = credentials_module.beside(directory, credentials_module.RETIRED)

        held = self._in_place()
        self._unfinished(staging, retired, held)
        self._settle(retired, held)

        prepared: list[credentials_module.Prepared] = []
        try:
            for where, shared, beside in (
                (staging, False, True),
                (retired, False, True),
                (directory, allow_shared_directory, False),
            ):
                prepared.append(
                    credentials_module.prepare(
                        where, allow_shared_directory=shared, beside=beside, held=True
                    )
                )

            renewing, keeping, live = prepared
            bundle = self._request(
                "POST", RENEW_PATH, {} if written is None else {"lifetime": written},
                _refuse_renewal,
                connection_timeout=max(
                    self._connection_timeout, transport.PAIRING_CONNECTION_TIMEOUT
                ),
                held=transport.PAIRING_CONNECTION_TIMEOUT,
            )
            # Read whole before anything is written, as `save` reads it, so that an answer refused
            # here leaves everything as it was.
            fresh = credentials_module.contents(
                self._credentials.port, bundle, key_password=self._opened
            )
        except BaseException:
            # Only empty ones: whatever opening created was taken away when it closed.
            for each in prepared:
                each.close()
            for where in (staging, retired):
                with contextlib.suppress(OSError):
                    where.rmdir()
            raise

        try:
            _put_in_place(
                directory,
                staging,
                retired,
                renewing,
                keeping,
                live,
                held,
                fresh,
                self._presenting,
            )
            try:
                old = credentials_module.load(retired)
                renewed = credentials_module.load(directory)
                self._become(renewed)
            except StorageError as error:
                raise StorageError(
                    f"the renewal is done and the renewed identity is in {directory}, but it could "
                    f"not be read back: {error}. Open {directory} again to go on. The certificate "
                    f"it renewed from is still admitted, and its identity is in {retired}, which "
                    "the next renewal gives up"
                ) from error
        except BaseException:
            # This client goes on as the identity then in place. The renewed identity is in place
            # where Ctrl+C at the flush after its four files stopped the renewal: carrying on as the
            # old identity, a later renewal in the same process would give up the certificate it
            # went on presenting.
            with contextlib.suppress(StorageError):
                if _files(directory) == fresh:
                    self._become(credentials_module.load(directory))
            raise

        unrevoked, stopped_by = self._give_up(old, carry=True)
        try:
            if unrevoked is not None:
                return Renewal(
                    credentials=renewed, unrevoked=unrevoked, retired=retired, stopped_by=stopped_by
                )
        finally:
            # Each carries a traceback whose frames lead back to this frame through their callers,
            # so held here as well they would stay alive past the `Renewal` until the cyclic
            # collector ran, and the client that gave the old certificate up with them.
            del unrevoked, stopped_by

        try:
            credentials_module.forget(retired, held=True)
        except StorageError:
            return Renewal(credentials=renewed, unrevoked=None, retired=retired)

        return Renewal(credentials=renewed, unrevoked=None, retired=None)

    def _in_place(self) -> dict[str, bytes]:
        """The four files of the identity in place, which a renewal copies out as the old identity.

        **They hold the certificate this client presents, with the whole of its key**, or the
        renewal refuses to start: it gives that certificate up by presenting the copy, so a copy
        of anything else gives up some other certificate, or none, and the key this client holds
        in memory ends with the process. `_presenting` is the certificate it opened with or became,
        whose admission key it read beside the context it presents it with. A file there that will
        not read refuses, `_unread`, and so does a file that is gone, a key cut short, and another
        certificate, which pairing again or a renewal in another process leaves, with nothing asked
        and nothing touched. Opening the identity again presents what it holds then, and names a
        renewal stopped while it wrote the identity over, `open`.
        """
        directory = self._credentials.directory
        held = _files(directory)
        if len(held) == len(credentials_module.FILES) and _presents(
            held[credentials_module.IDENTITY_FILE], self._presenting
        ):
            return held

        raise StorageError(
            f"{directory} no longer holds the whole of the identity this client presents, whose "
            f"certificate has the admission key {self._presenting}, and a renewal copies that "
            "identity out of it, to give the certificate up by presenting the copy. Nothing was "
            f"asked of the gate and nothing there was touched: open {directory} again, and renew "
            "from what it holds then"
        )

    def _unfinished(self, staging: Path, retired: Path, held: dict[str, bytes]) -> None:
        """Refuse to renew over a renewed identity an earlier renewal was given and left beside.

        The gate hands a renewed identity over only once the record is written and saved, so its
        key may be the only key of a certificate the gate admits: preparing over it would destroy
        that key. **The gate is asked rather than taken at its word**: a renewed identity is
        presented at `GET /gate/whoami` before anything is stated about it, `_admits`, and a
        renewed identity the gate refuses is kept and named: it is newer than the identity in
        place, so an older copy of the database can refuse it and admit this client. A renewed
        identity whose certificate has expired, `_expired`, is forgotten, but only once the
        gate admits the certificate this client presents, `_confirm`: this machine's clock may run
        ahead of the gate's, and where this client's own certificate was given up already, the
        renewed identity is the only identity of it the gate admits. A renewed identity an earlier
        renewal put in place and could not take away afterwards is forgotten as well: four files
        that are those in place, `held`, byte for byte, or the certificate in place with no identity
        whole beside it. A directory holding no certificate that reads is no renewed identity,
        `_kept_in`, and is written over.

        **A renewed certificate nothing can present refuses the renewal**, `_present`: a key cut
        short, or files beside it that do not load as an identity, as a crash while the renewal
        stored it or a removal stopped part way leaves them, since the gate may admit it until it
        expires and nothing can ask. A link there is refused rather than read through, and so is
        an identity of another client's, which no renewal of this client left, `_refuse_another`.

        **The refusal offers to give the renewed identity up only where that leaves an identity in
        place**, never while this client presents the renewed certificate, which giving it up
        would revoke, and names a copy `retired` holds of the identity it renewed from,
        `_copy_beside`: beside an identity in place presenting another certificate, a copy of the
        certificate this client presents, which is the certificate that renewal renewed from.
        """
        kept = _kept_in(staging)
        if kept is None:
            return

        presented = kept.key == self._presenting
        if presented and (kept.files == held or kept.found is None):
            # A copy of what is in place, whole or in part, which holds no key the identity in
            # place does not.
            credentials_module.forget(staging, held=True)
            return

        copy = _copy_beside(retired, kept, of=None if presented else self._presenting)
        if not presented:
            self._refuse_another(kept, held)
            if not _expired(kept):
                stopped: list[tuple[GateError, Exception]] = []
                asking = self._present(kept, _RENEWED, _OWN_ROW, _keeping(self._on_wait, stopped))
                if not _admits(asking, stopped) and not _expired(kept):
                    raise StorageError(
                        f"{staging} holds a renewed identity, {kept.subject}, which the gate "
                        "refuses. Its files were kept, since an older copy of the database may "
                        f"have answered: {advised('revoke', staging)} removes them, and the "
                        "renewal goes on after that"
                    )

            # Looked at again, since it can expire while the gate is asked about it.
            if _expired(kept):
                self._confirm(kept, _RENEWED, expired=True)
                credentials_module.forget(staging, held=True)
                return

        finishing = _finishing(
            self._credentials.directory,
            staging,
            retired,
            renewed=kept.key,
            former=None if presented else self._presenting,
            copied=copy is not None,
        )
        admitted = "this client presents it" if presented else "the gate admits it"
        raise StorageError(
            f"{staging} holds a renewed identity, {kept.subject}, which an earlier renewal was "
            f"given and left there, and {admitted}. Finish that renewal rather than asking for "
            f"another: {finishing}"
        )

    def _settle(self, retired: Path, held: dict[str, bytes]) -> None:
        """Give up what an earlier renewal kept at `retired`, or refuse to renew while it stands.

        Kept because its give-up did not happen then: locked, busy, not saved. **Given up only once
        the gate admits the certificate this client presents**, `_confirm`, since a renewal stops
        at the gate's refusal of that certificate in any case, and the identity kept may then be
        the identity of this client the gate admits, as copying a renewed identity given up
        already into place leaves it. Then presented, and forgotten once the gate takes it back or
        already refuses it, since it is then not the only identity the gate admits. A copy of the
        certificate this client presents is a copy of this client's own identity, which `held` holds
        whole as well, `_in_place`, and is forgotten without asking. A certificate that has expired,
        `_expired`, is forgotten once the gate admits this client, `_confirm`, since this machine's
        clock may run ahead of the gate's. A directory holding no certificate that reads is no kept
        identity, `_kept_in`, and is written over.

        **A certificate there that nothing can present refuses the renewal**, `_present`: a key cut
        short, files beside it that do not load as an identity, or files this client cannot open as
        an identity. It cannot be given up, and once written over it would stay admitted until it
        expires with nothing left to tell which certificate it was, so the renewal stops before
        anything is asked, naming it by its admission key for the operator to take away alone, and
        removing `retired` lets the renewal go on. A link there is refused before anything is read
        through it, and so is an identity of another client's, `_refuse_another`, since presenting
        it would revoke it and forgetting it would remove it.
        """
        kept = _kept_in(retired)
        if kept is None:
            return

        if kept.key == self._presenting:
            # A copy of this client's own identity, which a renewal that put the old identity back
            # left. Presenting it would revoke this client.
            credentials_module.forget(retired, held=True)
            return

        self._refuse_another(kept, held)
        if _expired(kept):
            self._confirm(kept, _RENEWED_FROM, expired=True)
            credentials_module.forget(retired, held=True)
            return

        # Built before anything is asked: what `_present` refuses after a crash or a removal
        # stopped part way is a key cut short or files that do not load as an identity, which
        # nothing can present, so naming it for the operator to take away loses no usable key even
        # where the gate refuses this client and the identity kept is what is left of it. A whole
        # unencrypted key beside a whole `client.json` is refused as well where the `gate.key` or
        # the `authority.pem` beside it will not load, or `ssl` will not load the key with its
        # certificate, which only a hand edit leaves, and an encrypted key's refusal comes out as
        # it came.
        stopped: list[tuple[GateError, Exception]] = []
        giving_up = self._present(
            kept, _RENEWED_FROM, _EARLIER_ROW, _keeping(self._on_wait, stopped)
        )
        self._confirm(kept, _RENEWED_FROM)
        unrevoked, _ = _revoked(giving_up, stopped, carry=False)
        try:
            if unrevoked is not None:
                # Not called admitted: a revocation answered `not verified` is refused already.
                raise StorageError(
                    f"{retired} holds the identity an earlier renewal renewed from, and giving it "
                    f"up was not confirmed now either: {unrevoked}. Give it up first, with "
                    f"{advised('revoke', retired)}"
                )
        finally:
            # Its traceback leads back to this frame through the frames that gave it up, so held
            # here as the `StorageError` leaves, it would keep this frame alive until the cyclic
            # collector ran, and with it the client presenting the identity kept.
            del unrevoked

        credentials_module.forget(retired, held=True)

    def _refuse_another(self, kept: _Kept, held: dict[str, bytes]) -> None:
        """Refuse to touch an identity beside this client's that some other client keeps there.

        Everything a renewal leaves trusts the authority this client trusts, since the gate hands
        over the authority it serves and a renewal never changes it, so an identity trusting
        another is some other client's whatever key it carries, and an `authority.pem` gone or
        holding no certificate that reads tells nothing either way, `_trusts_alike`. The gate copies
        the client key from record to record as well, so a different key is a different client. A
        `client.json` that does not load names no key either way.
        """
        live = self._credentials
        if _trusts_alike(kept.files, held) is False:
            raise StorageError(
                f"{kept.directory} holds {kept.subject}, another client's identity, trusting an "
                f"authority other than the authority {live.directory} trusts, which no renewal "
                "changes. Nothing was asked and nothing there was touched: move that identity "
                "elsewhere and renew again"
            )

        stored = kept.stored
        if stored is None or stored.client_key == live.client_key:
            return

        raise StorageError(
            f"{kept.directory} holds {kept.subject}, another client's identity under a client key "
            f"of its own, {stored.client_key}, where a renewal of {live.directory} keeps its own. "
            "Nothing was asked and nothing there was touched: move that identity elsewhere and "
            "renew again"
        )

    def _present(
        self, kept: _Kept, what: str, row: str, on_wait: transport.OnWait | None
    ) -> GateClient:
        """A client presenting what a renewal kept beside this client's identity, `_as`.

        **Refusing to renew where nothing can present it**, `_unusable`, before anything is dialed:
        a key cut short, an `identity.pem` alone, files beside it that do not load as an identity,
        or an unencrypted key `ssl` will not load with them, which building the client refuses with
        a `StorageError` of this library's own. **Beside an encrypted key, what building the client
        refuses comes out as it came**, and so does a subclass of a caller's own, which a
        `key_password` callable may raise: no `key_password`, or a password that does not open the
        key, is no damage, and nothing here tells a key the password given does not open from a key
        damaged inside its encryption, so nothing names a certificate whose key may be whole for
        taking away. `what` and `row` name it in that refusal.
        """
        found = kept.found
        if found is None:
            if not kept.whole:
                lacking = "whose key is not there whole"
            elif set(kept.files) == {credentials_module.IDENTITY_FILE}:
                lacking = (
                    "whose key stands alone, with no file beside it, as a removal that could not "
                    "take `identity.pem` away leaves an identity given up"
                )
            else:
                lacking = (
                    "beside files that do not load as an identity, as a write or a removal "
                    "stopped part way leaves them"
                )
            raise _unusable(kept, what, row, lacking)

        try:
            return self._as(found, on_wait)
        except StorageError as error:
            if type(error) is not StorageError or credentials_module.encrypts_key(
                kept.files[credentials_module.IDENTITY_FILE]
            ):
                raise
            raise _unusable(kept, what, row, f"which this client cannot open: {error}") from error

    def _as(
        self, found: credentials_module.Credentials, on_wait: transport.OnWait | None
    ) -> GateClient:
        """A client presenting `found`, an identity a renewal keeps beside this client's.

        Dialed as this client dials, and opened with the password that opened this client's own
        key, which is the password the renewal stored the old key under, and with the password
        this client was given where its own key needed none: a kept identity encrypted beside an
        identity that is not was opened with no password at all, and refused for having none. The
        gate this client compared already is not compared again.
        """
        presenting = GateClient(
            found,
            connection_timeout=self._connection_timeout,
            host=self._host,
            dial=self._dial,
            retry_busy_timeout=self._retry_busy_timeout,
            retry_locked_timeout=self._retry_locked_timeout,
            retry_undecided_timeout=self._retry_undecided_timeout,
            key_password=self._key_password if self._opened is None else self._opened,
            on_wait=on_wait,
        )
        presenting._compatible = self._compatible
        return presenting

    def _confirm(self, kept: _Kept, what: str, *, expired: bool = False) -> None:
        """Refuse to let go of what a renewal kept beside the identity while this is not admitted.

        Asked at `GET /gate/whoami`, presenting the certificate this client presents, before `kept`
        is given up, or forgotten as `expired`. **Not admitted, nothing kept is let go**: the
        identity kept may then be what is left of this client the gate admits, as copying a renewed
        identity given up already into place leaves it, and a clock running ahead of the gate's
        makes a certificate the gate admits look expired here, this client's own among them, which
        `_once` refuses before anything is dialed. That is `NotAdmitted` naming the identity kept,
        which `what` calls it, and how to ask the gate about it, with nothing there touched. **An
        exception from this client's `on_wait` is raised as it came**, `_keeping`, and never read as
        that answer, as in `_admits`. `stopped` is emptied on the way out.
        """
        stopped: list[tuple[GateError, Exception]] = []
        retry = transport.Retry(
            busy=self._retry_busy_timeout,
            locked=self._retry_locked_timeout,
            undecided=self._retry_undecided_timeout,
            on_wait=_keeping(self._on_wait, stopped),
        )
        try:
            self._exchange("GET", IDENTITY_PATH, None, _refuse, retry=retry)
        except NotAdmitted as refused:
            if stopped and stopped[-1][1] is refused:
                raise

            refusing = (
                f"this client's certificate, whose admission key is {self._presenting}, expired "
                f"at {self._expires:%Y-%m-%dT%H:%M:%SZ} by this machine's clock"
                if self._expires + CLOCK_LEEWAY < transport.now()
                else "the gate does not admit the certificate this client presents, whose "
                f"admission key is {self._presenting}"
            )
            letting_go = (
                f"whose certificate expired at {kept.expiry:%Y-%m-%dT%H:%M:%SZ} by this "
                "machine's clock, was not forgotten"
                if expired
                else "was not given up"
            )
            raise NotAdmitted(
                f"{refusing}, so {what}, kept in {kept.directory}, {letting_go}: it may be the "
                "identity of this client the gate admits, which "
                f"{advised('whoami', kept.directory)} asks the gate. Nothing there was touched"
            ) from refused
        finally:
            stopped.clear()

    def _give_up(
        self, old: credentials_module.Credentials, *, carry: bool
    ) -> tuple[GateError | None, Exception | None]:
        """Revoke the certificate a renewal replaced, presenting it, and answer with any refusal.

        Presented by `_as`, and given up by `_revoked`. A `StorageError` back from here is a
        refusal to build the client presenting it, before anything was dialed.
        """
        stopped: list[tuple[GateError, Exception]] = []
        try:
            giving_up = self._as(old, _keeping(self._on_wait, stopped))
        except GateError as refused:
            return refused, None

        return _revoked(giving_up, stopped, carry=carry)

    def _become(self, renewed: credentials_module.Credentials) -> None:
        """Carry on as a renewed identity: its certificate, its anchor and its gate key."""
        context = transport.paired_context(renewed.authority, renewed.identity, self._unlock)
        gate_key = renewed.gate_key
        certificate = credentials_module.certificate_in(renewed.identity)
        presenting = credentials_module.admission_key_of(certificate)
        self._credentials = renewed
        self._context = context
        self._gate_key = gate_key
        self._presenting = presenting
        self._expires = certificate.not_valid_after_utc

    def _unlock(self) -> bytes:
        """The password `ssl` asks for when this client's key is encrypted, asked for once.

        Kept once it is known, because a renewal stores the new key under it, opens the new key
        with it, and opens the old one again to give it up: asking a person three times for one
        password is twice too many. A key that is not encrypted never asks, so a password given
        for one is not used, and a renewal stores the next one unencrypted as well.
        """
        if self._opened is None:
            self._opened = transport.key_secret(self._key_password)

        return self._opened

    # Groups

    def groups(
        self, *, max_response_kilobytes: int | transport.Keep = transport.KEEP
    ) -> list[Group]:
        """Every group in the database, root first, but the recycle bin and the plugin's own.

        Anchored at the root, so it needs `list` there. A client granted less asks the group it was
        granted, with `subgroups`.

        `max_response_kilobytes` is how much of this listing's answer is taken, in kilobytes of
        1024 bytes, for this call alone: the listing is served whole however many groups the
        database holds, and `KEEP` is the client's own. A limit that could not work is refused
        as the client's own is, before anything is dialed.
        """
        return Group.listing(self.get("/groups", max_response_kilobytes=max_response_kilobytes))

    def group(
        self,
        uuid: str = ROOT,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> Group:
        """One group's own settings, which needs `read` rather than `list`, and its `etag`.

        `if_match` reads it only while the group still holds what the tag names, and is
        `PreconditionFailed` with nothing read otherwise. `connection_timeout` and the three retry
        budgets are `send`'s, for this read alone, and so is `max_response_kilobytes`, how much
        of this read's answer is taken, as `groups` takes it; `KEEP` is the client's own. Every
        read below of an entry, a field or an attachment, and of an entry's fields and
        attachments, takes them the same way, about the entry the route is about, and so do `get`
        and `send`, about the group or the entry theirs is. A listing of groups or of entries
        takes the limit alone, and `head` takes all but the limit.
        """
        found = self._read_tagged(
            f"/groups/{_segment(uuid)}",
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )
        return Group.read(*found)

    def subgroups(
        self,
        uuid: str = ROOT,
        *,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> list[Group]:
        """The groups directly inside this group, of those `groups` lists, under the same limit."""
        return Group.listing(
            self.get(
                f"/groups/{_segment(uuid)}/groups", max_response_kilobytes=max_response_kilobytes
            )
        )

    def create_group(self, name: str, parent: str = ROOT, notes: str | None = None) -> str:
        """Put a new group inside this one, and answer with what addresses it."""
        body: dict[str, Any] = {"Name": name}
        if notes is not None:
            body["Notes"] = notes

        return made(self._request("POST", f"/groups/{_segment(parent)}/groups", body, _refuse))

    def update_group(
        self,
        uuid: str,
        name: str | None = None,
        notes: str | None = None,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Rename a group, or change its notes. Only what is named is written.

        `if_match` is the `etag` of the group as it was read, and makes the write depend on the
        group still holding exactly that: `PreconditionFailed` when it does not, with nothing
        changed. Left out, the write goes ahead whatever changed since. The call returns the group's
        tag as the change left it, for the next write to name without reading first.
        `connection_timeout` and the three retry budgets are `send`'s, for this write alone, as
        `group` takes them. Every write below takes and answers the same way.

        **Every client holding `read` on the node gets a tag, over what it may read there.** A
        group's tag covers its name and notes. An entry's covers its protected values only where the
        rule holding `read` holds `protected` too, a protected title or URL also where a rule lets
        this client list with `protected`, its attachments only where it holds `attachments`, and
        their names and sizes alone where `attachments` stands beside `list` and not beside `read`.
        So two clients that see different things of an entry hold different tags for it, and a
        client writing a value it may not read does not learn from its tag that the value changed in
        between, unless the change moved the entry's `modified`. A client without `read` is answered
        with no tag, `None` here, and any `if_match` it sends is `PreconditionFailed`, since a tag
        it was never given is not one it can name.
        """
        body: dict[str, Any] = {}
        if name is not None:
            body["Name"] = name
        if notes is not None:
            body["Notes"] = notes

        return self._written(
            "PUT",
            f"/groups/{_segment(uuid)}",
            body,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def delete_group(
        self,
        uuid: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> None:
        """Remove a group, which the gate refuses while it still holds anything."""
        self._written(
            "DELETE",
            f"/groups/{_segment(uuid)}",
            None,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def group_access(self, uuid: str = ROOT) -> Access:
        """The rights the rules grant this client at a group, one mask for each profile it holds.

        The route declares `x-kpg-verb: any`, so the gate puts every verb and switch to the rules
        for each profile, about the group alone, and answers `404` unless some profile is granted
        some verb there, as it answers a group that is not there. So a client learns what the rules
        grant it at a node it can reach, and nothing about a node it cannot. **A mask is what the
        rules grant at the node rather than which operations would succeed**: a switch beside only
        `S` or `D` is left out, since removing takes what a switch qualifies without asking it,
        removing the group itself asks the group above it for `D` as well, and `S` is reported on
        a group though no operation strips a group. `Access.allows` asks the questions a caller
        has, and `Access.sealed` whether the group's own rules refuse every profile they do not
        name, which no mask can show.
        """
        return Access.of(self._request("GET", f"/groups/{_segment(uuid)}/access", None, _refuse))

    # Entries

    def entries(
        self,
        group: str | None = None,
        include_expired: bool = True,
        *,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> list[Entry]:
        """Every entry outside the recycle bin and the plugin's group, or those directly in a group.

        With no group this is the flat sweep, anchored at the root and recursive. With one it is
        that group's own entries, one level: a different question rather than the same one narrowed.

        `include_expired=False` leaves out every entry that has expired, judged by the gate on its
        own clock as KeePass judges one: it expires, at a moment that is now or earlier. The
        default keeps them, as KeePass's own list does, and asks nothing of the query.

        `max_response_kilobytes` is how much of the listing's answer is taken, as `groups` takes
        it: the sweep is served whole however many entries the database holds.
        """
        path = "/entries" if group is None else f"/groups/{_segment(group)}/entries"
        if not include_expired:
            path = f"{path}?{INCLUDE_EXPIRED}=false"

        return Entry.listing(self.get(path, max_response_kilobytes=max_response_kilobytes))

    def entry(
        self,
        uuid: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> Entry:
        """One entry and every string it holds.

        The protected ones arrive only when this client may read them. Its `etag` covers it and
        everything in it that this client may read, which is what a write to it, its fields or
        its attachments can name.
        """
        found = self._read_tagged(
            f"/entries/{_segment(uuid)}",
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )
        return Entry.read(*found)

    def create_entry(
        self,
        group: str = ROOT,
        title: str | None = None,
        username: str | None = None,
        password: str | None = None,
        url: str | None = None,
        notes: str | None = None,
        expires: datetime | Literal["auto", False] | None = None,
        fields: Mapping[str, NewField] | None = None,
        create_key: str | None = None,
        *,
        icon: str | int | None = None,
        icon_name: str | None = None,
        icon_picture: bytes | None = None,
        on_icon_name: Callable[[bool], None] | None = None,
        retry_create_timeout: transport.Given = transport.KEEP,
    ) -> str:
        """Put a new entry in a group, and answer with what addresses it, once however often sent.

        `expires` is when the entry expires: a moment with a time zone; `"auto"`, for whatever
        KeePass's options give every new entry, which is none unless the operator switched that
        on; or `False`, or leaving it out, for an entry that does not expire. Nothing is assumed:
        the options apply only when asked for.

        KeePass does not auto-type the entry until the operator switches that on for it, since it
        picks the entry for a window by the title, which is the caller's here.

        `icon`, `icon_name` and `icon_picture` choose the entry's icon, which is KeePass's built-in
        icon `0` when none is given. `icon` is given alone: `0` to `68` for a built-in icon, as a
        number or as text, or the identifier of a custom icon, as `Entry.icon` holds either.
        `icon_name` alone is the exact name of a custom icon the database holds. `icon_picture` is a
        PNG or an ICO such as a favicon, of at most 524288 bytes and 1024 by 1024 pixels, and
        `icon_name` beside it the name to store it under. The gate stores it as a PNG of at most 128
        by 128 pixels, and uses an icon the database holds with the same picture and name again.
        An identifier or a name that chooses no single icon is `NoIcon`, and no entry is made.

        **The gate stores a name only in a database KeePass saves as KDBX 4.1**, and elsewhere
        stores the picture without it. `on_icon_name` is called once with whether it was stored,
        when the answer has that. It is not called when a repeat finds the entry made by a try
        whose answer was lost, since `409 already created` does not have it: a read entry's
        `icon_name` does. **The entry exists by the time it is called**, so what it raises leaves
        this call as it is and sends nothing again, and only a caller that gave a `create_key`
        then has the identifier, from `entry_uuid`.

        `fields` are the custom fields the entry is made with, by name, each a `NewField`, at most
        32 of them, and the entry is made with all of them or with none, in one write, so a failure
        cannot leave an entry missing a field, as making it and then calling `create_field` for each
        could. That reverses what this method held before, that anything beyond the five standard
        strings is added afterwards, because adding a field is a different verb from making an
        entry; `create_field` is still how a field is added to an entry that exists.

        Each field is held to what `create_field` holds a field to and asks what it asks,
        `protected` beside `create` for a protected value: refused by the rules, the whole entry
        is `RouteRefused` with `404`. A name that is one of the five standard fields, or that the
        database cannot tell from one of them or from another name in `fields`, is `409`, and a
        name `create_field` would refuse as malformed, a name beginning `KPG.` among them, is
        `400`, the answer `create_field` gives it. A text KeePass would evaluate is
        `400 placeholder`, and a line break in a text of one line `400 control character`.

        **Every create carries a create key**, `create_key` or a key made fresh for this call by
        `new_create_key`: a random value made for this one create, sent with every try of it and
        never used for another create. It is not a name and not something to reuse. The gate makes
        the entry under the identifier `entry_uuid` gives for this client and the key, so the
        identifier is known before the first try. A `201` returns the identifier the gate
        answered with, which from a correct gate is that identifier.

        **A create whose answer was lost is sent again**, with the same key, when the connection
        fails once the request may have reached the gate: a connection that broke while the
        request was written or its answer read, or an answer that never came. The tries go on
        for `retry_create_timeout`, the client's unless given for this call, read off a clock
        from that first failure: no try starts once it has passed and no wait runs past it, so
        the call ends within it and the connection timeouts of a single try. `on_wait` is called
        before each wait between tries with the `CreateUncertain` this call would raise there.
        Each try waits out its `503`s on the client's three budgets, as any request does, and
        those waits end at the same moment. A failure before anything was sent, a dial, a
        handshake or nothing listening, is a `TransportError` as from any request, since nothing
        was made. Under TLS 1.3 this client writes the request once it has sent its own
        `Finished`, and the gate refuses no certificate after that, so a handshake that fails
        after the write is a defect, a broken client's signature or a fault in the gate's own
        handshake code, and leaves the create unsettled as any failure after the write does.
        **Once a try may have reached the gate**, whatever ends a later try leaves the
        create unsettled: a broken connection, a dial that fails or a `503` is tried again while
        the budget allows it, and anything else ends the tries, a handshake that TLS refuses
        among it. **An answer that will not read, a `201`'s among them, and a `500` other than
        `not saved`**, the one `500` whose write the gate took back out, leave the create
        unsettled on any try, the first included, since the write may have landed, and end the
        tries at once. The call then raises `CreateUncertain`, carrying the key and the identifier
        and nothing the entry holds. **An exception from `on_wait` ends the call**, inside a try's
        own waits as well, and is never taken for a failure of the gate's, which would send the
        create again: once a try may have reached the gate, the `CreateUncertain` is in its chain,
        as `transport.OnWait` sets out.

        **A try the gate finds that identifier taken for**, `409 already created`, made nothing.
        After a try that may have reached the gate, that try made the entry, and the identifier
        is returned as a `201` would return it. On the first try, the identifier is taken and
        nothing more is known, which is `UuidTaken`: calling again without a key makes a new key,
        and the entry under its identifier. That holds whether this call made the key or was
        given it, since only the caller knows whether the key was used before, so a caller
        settling a `CreateUncertain` with the key it carries reads `UuidTaken` as its own earlier
        try having made the entry. The word is not `conflict`, which is a name in `fields` that
        is taken and is `RouteRefused` with `409` as before.

        A `create_key` that is not text of 1 to 512 characters UTF-8 can encode and the gate's
        reader takes, as `entry_uuid` in `pykeepassgate.create_key` sets out, is a `ValueError`
        before anything is sent, as is a `retry_create_timeout` that is neither `None` nor a
        finite number of seconds from zero.
        """
        body = self._standard(title, username, password, url, notes)
        if expires is not None:
            body[EXPIRES] = _expiry(expires, creating=True)

        body |= _icon(icon, icon_name, icon_picture)
        if fields:
            body["fields"] = {name: _new_field(new) for name, new in fields.items()}

        key = new_create_key() if create_key is None else create_key
        uuid = self.entry_uuid(key)
        body["createKey"] = key
        budget = transport.retry_limit(
            "retry_create_timeout",
            transport.given(retry_create_timeout, self._retry_create_timeout),
        )

        created, stored = self._create(
            f"/groups/{_segment(group)}/entries", body, key, uuid, budget
        )
        # Called out here, past everything that sends a create again.
        if stored is not None and on_icon_name is not None:
            on_icon_name(stored)

        return created

    def update_entry(
        self,
        uuid: str,
        title: str | None = None,
        username: str | None = None,
        password: str | None = None,
        url: str | None = None,
        notes: str | None = None,
        expires: datetime | Literal[False] | None = None,
        *,
        icon: str | int | None = None,
        icon_name: str | None = None,
        icon_picture: bytes | None = None,
        on_icon_name: Callable[[bool], None] | None = None,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Change an entry's standard fields, its expiry or its icon. Only what is named is written.

        `expires` moves the entry's expiry to a moment, and `False` takes it off, which is how a
        program that rotates an expired password leaves it unmarked. Left out, the expiry stays
        as it is. `"auto"` is a new entry's alone and is refused here with `ValueError`.

        `icon`, `icon_name`, `icon_picture` and `on_icon_name` are `create_entry`'s. With none of
        the first three given, the icon stays as it is. The change is saved by the time
        `on_icon_name` is called, and what it raises leaves this call in place of the tag.

        A new title or a new URL switches KeePass's auto-type off for the entry until the operator
        switches it on again. Nothing else here does, a new password least of all.

        `if_match` and what comes back are `update_group`'s, about the entry.
        """
        body = self._standard(title, username, password, url, notes)
        if expires is not None:
            body[EXPIRES] = _expiry(expires, creating=False)

        body |= _icon(icon, icon_name, icon_picture)

        return self._written(
            "PUT",
            f"/entries/{_segment(uuid)}",
            body,
            if_match,
            on_icon_name=on_icon_name,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def delete_entry(
        self,
        uuid: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> None:
        """Remove an entry, to the recycle bin when the database keeps one."""
        self._written(
            "DELETE",
            f"/entries/{_segment(uuid)}",
            None,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def entry_access(self, uuid: str) -> Access:
        """The rights the rules grant this client at an entry, one mask for each profile it holds.

        The same question as `group_access`, asked of an entry, and the answer covers its fields
        and attachments too: neither is a node of its own, so a rule about them is the entry's.
        `Access.sealed` is about the entry's own rules, whatever the groups above it refuse.
        """
        return Access.of(self._request("GET", f"/entries/{_segment(uuid)}/access", None, _refuse))

    # Fields

    def fields(
        self,
        uuid: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> list[Field]:
        """The names of an entry's strings, never their values, each with the entry's `etag`.

        **Every name in a single answer, however many names the entry holds.** The gate writes
        the listing as it is sent, so the names are listed whatever they come to, and what
        bounds the answer is `max_response_kilobytes`, this call's or the client's own. Listing
        needs `list`, and a client holding `read` as well is handed the entry's tag with the
        listing, which every field here then carries.
        """
        path = f"/entries/{_segment(uuid)}/fields"
        found = self._read_tagged(
            path,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )
        return Field.listing(*found)

    def field(
        self,
        uuid: str,
        name: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> Field:
        """One string's value, and the `etag` of the entry holding it.

        A name the entry does not hold is `NoField`, and an entry that is not there, or that this
        client may not read, is `RouteRefused` with `no such route`.
        """
        path = f"/entries/{_segment(uuid)}/fields/{_segment(name)}"
        found = self._read_tagged(
            path,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )
        return Field.read(*found)

    def create_field(
        self,
        uuid: str,
        name: str,
        value: str,
        protected: bool = False,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Add a string this entry does not have. Refused when the name is already taken.

        `protected=True` stores it protected whatever the name. Leaving it out does not mean
        unprotected: the marker is not sent, and the database protects the value if it protects
        that name, as it does `Password`.

        `if_match` is the entry's `etag`, and the call returns the entry's tag afterwards, as
        `update_group` does for a group.

        A name beginning `KPG.` is `RouteRefused` with `400 malformed`, as `create_entry` answers
        it among its `fields`, and a name or a value KeePass would evaluate `400 placeholder`.
        """
        body: dict[str, Any] = {"name": name, "value": value}
        if protected:
            body["protected"] = "true"

        return self._written(
            "POST",
            f"/entries/{_segment(uuid)}/fields",
            body,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def update_field(
        self,
        uuid: str,
        name: str,
        value: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Change a string this entry already has. `NoField` when there is no such name.

        A protected value this client's rules do not let it set is `NoField` as well, since the
        gate answers it as an absence. The write does not change whether the field is protected: the
        operator arranged that, and writing a value is not the moment to decide it differently.
        `if_match` is the entry's `etag`, so the write is refused if anything this client may read
        in the entry changed, not only this field.
        """
        return self._written(
            "PUT",
            f"/entries/{_segment(uuid)}/fields/{_segment(name)}",
            {"value": value},
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def strip_field(
        self,
        uuid: str,
        name: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Take a string off an entry, and answer with the entry's tag as that left it.

        A strip rather than a delete: it removes a part of the entry and leaves the entry. So it
        needs `strip` on the entry, which does not decide whether the entry itself may be removed,
        and the entry left still has a tag for the next write to name. The five standard fields
        every entry has are refused, `RouteRefused` with `409`: empty one with `update_field`
        instead. A name the entry does not hold is `NoField`, and so is a protected value the gate
        keeps from this strip, since a rule of this client's could put an unprotected value in its
        place.
        """
        return self._written(
            "DELETE",
            f"/entries/{_segment(uuid)}/fields/{_segment(name)}",
            None,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    # Attachments

    def attachments(
        self,
        uuid: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> list[Attachment]:
        """The names and sizes of an entry's attachments, never their contents.

        Needs the attachment switch as well as `list`, which is what the seventh letter of a grant
        means: not "may read attachments" but "and the attachments too". Each comes with the
        entry's `etag`, as `fields` hands them out.
        """
        path = f"/entries/{_segment(uuid)}/attachments"
        found = self._read_tagged(
            path,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )
        return Attachment.listing(*found)

    def attachment(
        self,
        uuid: str,
        name: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> Attachment:
        """One attachment, contents and all, and the `etag` of the entry holding it.

        **Whatever the attachment's size.** The gate writes the answer as it is sent, a piece of the
        attachment at a time, and refuses no read for the attachment's size, so an attachment
        added in KeePass is read here at a size `create_attachment` and `update_attachment`
        could not write, which take at most 512 KiB. The read is bounded by
        `max_response_kilobytes`, this call's or the client's own: the whole answer is held in
        memory, the attachment arrives in it as base64, four thirds of its size, and an answer over
        the limit raises `ProtocolError` naming the setting. The gate closes a connection whose
        answer is not read within 90 seconds, which is a `TransportError`. So a limit of 65536
        kilobytes takes an attachment of a little under 48 MiB, and is given for the read that needs
        it.

        A name the entry does not hold is `NoAttachment`, and an entry that is not there, or whose
        attachments this client may not read, is `RouteRefused` with `no such route`.
        """
        path = f"/entries/{_segment(uuid)}/attachments/{_segment(name)}"
        found = self._read_tagged(
            path,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )
        return Attachment.read(*found)

    def create_attachment(
        self,
        uuid: str,
        name: str,
        content: bytes,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Add an attachment this entry does not have. `if_match` is the entry's `etag`."""
        return self._written(
            "POST",
            f"/entries/{_segment(uuid)}/attachments",
            {"name": name, "content": base64.b64encode(content).decode("ascii")},
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def update_attachment(
        self,
        uuid: str,
        name: str,
        content: bytes,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Replace an attachment this entry already has. `if_match` is the entry's `etag`.

        `NoAttachment` when there is no such name.
        """
        return self._written(
            "PUT",
            f"/entries/{_segment(uuid)}/attachments/{_segment(name)}",
            {"content": base64.b64encode(content).decode("ascii")},
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    def strip_attachment(
        self,
        uuid: str,
        name: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Take an attachment off an entry, and answer with the entry's tag as that left it.

        Needs `strip`, and not the attachment switch: removing shows nobody anything. A name the
        entry does not hold is `NoAttachment`.
        """
        return self._written(
            "DELETE",
            f"/entries/{_segment(uuid)}/attachments/{_segment(name)}",
            None,
            if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )

    @staticmethod
    def _standard(
        title: str | None,
        username: str | None,
        password: str | None,
        url: str | None,
        notes: str | None,
    ) -> dict[str, Any]:
        """The five strings, by KeePass's own names, and only the ones that were given."""
        named = {
            "Title": title,
            "UserName": username,
            "Password": password,
            "URL": url,
            "Notes": notes,
        }

        return {name: value for name, value in named.items() if value is not None}

    def head(
        self,
        path: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
    ) -> str | None:
        """Whether a route answers, and whether this client may reach it, without the answer.

        One method for every `head` the document declares, because a `head` is generic in a way
        a `get` is not: it carries no content, so there is nothing to shape per route. It reports
        the status, which is the whole of what was asked, and the `ETag` the answer carried, which
        is the one thing a `head` adds to the status: the tag of the group or entry the route is
        about, or `None` from a route that has none or to a client the gate hands none to.

        A refusal is an exception here as it is everywhere else in this client, so reaching the
        next line is the answer. A refusal here cannot carry the gate's word, since that is written
        in a body and this answer has none: a `RouteRefused` from here holds the status and an empty
        `error`. **A `503` is the exception**, since the gate names its word in a field as well, so
        a `503` here is the class its word names, as it is from any route, and is waited out on the
        budgets this takes as a `get` is. The gate omits `Content-Length` on these, which RFC 9110
        section 9.3.2 permits for a value determined only while generating content, so this method
        reads to the close the gate sends anyway. With `if_match`, a node that has changed since is
        `PreconditionFailed`, which is a way to ask whether a tag is still current without reading
        anything.
        """
        return self._exchange(
            "HEAD",
            path,
            None,
            _refuse,
            if_match=if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        ).etag

    def get(
        self,
        path: str,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> dict[str, Any]:
        """One GET, on its own connection, under a name built for it."""
        return self.send(
            "GET",
            path,
            if_match=if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=max_response_kilobytes,
        )

    def send(
        self,
        method: str,
        path: str,
        body: dict[str, Any] | None = None,
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        max_response_kilobytes: int | transport.Keep = transport.KEEP,
    ) -> dict[str, Any]:
        """One request, on its own connection, retried for as long as a budget allows.

        Public because the gate is a specification-defined API and a client that could only call
        the methods this class happens to name would be a worse reference than one that can reach
        anything the document declares.

        **The connection timeout and the retry budgets are overridden for one call here**, and on
        every method above that reads or writes a group or an entry with its tag, which takes the
        same four: the reads of one group, entry, field or attachment and their listings of fields
        and attachments, `head`, and every update, removal and strip, and every field and
        attachment write. A program that wanted a budget of its own for one of those would
        otherwise make it through this, which hands back no read's tag, since that comes in a
        header, or through a second client built with other budgets. `connection_timeout` bounds
        each wait on the socket of each attempt, as the client's own does. The other methods wait
        with the client's own, as `renew` does, which makes several requests, and `send` is where
        a caller marks a request of theirs in particular as worth waiting for.

        Nothing but a `503` is retried, and a `503` only when its word is one a budget names. A
        refusal a client cannot fix by waiting must not be sent round a loop, and a write that
        failed for any other reason may well have landed. A budget or a connection timeout given
        for one call is refused as the client's own are, before anything is dialed.

        **The limit on the answer is overridden for one call as well**, with
        `max_response_kilobytes`, in kilobytes of 1024 bytes, here, on `get` and on every read above
        whose answer grows with what the database holds: the listings of groups and of entries, the
        reads of a group, an entry, a field and an attachment, and the listings of an entry's fields
        and attachments. `KEEP` is the client's own, and a limit given for one call is refused as
        the client's own is, before anything is dialed. So a program raises the limit for the
        attachment it knows is large and keeps a low limit on everything else. Whatever is asked
        through here is read under that limit, a write as well, since this cannot know what a route
        answers with; the methods above that do not take it are read under
        `transport.BOUNDED_RESPONSE_KILOBYTES` whatever the client holds.

        `if_match` goes as `If-Match`, exactly as given: a tag as `etag` holds one, several with
        commas between, or `*`. The gate reads it on the routes about one group or one entry and
        nowhere else. A tag a read hands back comes in a header this does not return: the read
        methods above keep it on what they answer with, and `head` answers with it.
        """
        return _object(
            self._exchange(
                method,
                path,
                body,
                _refuse,
                if_match=if_match,
                connection_timeout=connection_timeout,
                retry_busy_timeout=retry_busy_timeout,
                retry_locked_timeout=retry_locked_timeout,
                retry_undecided_timeout=retry_undecided_timeout,
                max_response_kilobytes=self._read_limit(max_response_kilobytes),
            )
        )

    def _create(
        self,
        path: str,
        body: dict[str, Any],
        create_key: str,
        uuid: str,
        budget: float | None,
    ) -> tuple[str, bool | None]:
        """A create of an entry, sent again for `budget` seconds while its answer may be lost.

        Answers with the identifier, and with whether the name sent with an icon's picture was
        stored, or `None` where the answer does not have that, `409 already created` among them.

        **`reached` is whether any try so far may have reached the gate**: a try that began
        writing its request and then failed with anything but a refusal of the gate's, since the
        gate may have had the whole request whatever failed next, a `201` that will not read
        among it, or a try the gate answered `500` with any word but `not saved`, the one `500`
        whose write was taken back out. Until then a failure is what it would be from any
        request, because nothing was made. After it, nothing raised is the answer to the create
        any more, so each failure is made the `CreateUncertain` it would end the call with, and
        either tried again, with that `CreateUncertain` handed to `on_wait`, or raised.

        **`budget` runs from the first failure that reached, off `transport.clock`**: no try
        starts once it has passed and no wait runs past it, which `Retry.until` holds a try's own
        `503` waits to. A try under way is bounded by its connection timeouts alone, so the call
        ends within `budget` of that failure and the connection timeouts of a single try.

        **An exception from `on_wait` ends the call**, inside a try's own waits as well as between
        tries: `_keeping` keeps it, so that it is never taken for a failure of the gate's, which
        would send the create again, and once a try may have reached the gate it leaves with a
        `CreateUncertain` in its chain, by `_beneath`. One set of the three budgets for every try,
        since they are this call's to spend, and the comparison with the gate's version asked before
        the first try only, as `_exchange` asks it once for the client.
        """
        refused: list[Exception] = []
        stopped: list[tuple[GateError, Exception]] = []

        def refusing(reply: transport.Response) -> None:
            try:
                _refuse_create(reply)
            except GateError as refusal:
                refused.append(refusal)
                raise

        retry = transport.Retry(
            busy=self._retry_busy_timeout,
            locked=self._retry_locked_timeout,
            undecided=self._retry_undecided_timeout,
            on_wait=_keeping(self._on_wait, stopped),
        )
        reached = False
        deadline: float | None = None
        try:
            while True:
                sent = _Sent()
                try:
                    reply = self._exchange("POST", path, body, refusing, retry=retry, sent=sent)
                    if reply.status != 409:
                        answer = _object(reply)
                        return made(answer), icon_name_stored(answer, body)
                except Exception as failure:
                    if stopped and stopped[-1][1] is failure:
                        # Raised by `on_wait` inside a try's own wait, so it ends the call whatever
                        # it is. It leaves as it came where nothing may have been made. Otherwise it
                        # carries the `CreateUncertain` the call would have raised, or is replaced
                        # by it where the callback raised the refusal it was handed and so has
                        # nothing of its own to keep.
                        refusal = stopped[-1][0]
                        try:
                            if reached and failure is refusal:
                                raise CreateUncertain(create_key, uuid) from refusal

                            if reached:
                                _beneath(failure, refusal, CreateUncertain(create_key, uuid))

                            raise
                        finally:
                            # Its traceback leads back to this frame, as what the lists hold does.
                            del refusal

                    answered = bool(refused) and failure is refused[-1]
                    landed = (sent.written and not answered) or (
                        answered and _may_have_landed(failure)
                    )
                    if landed and not reached:
                        reached = True
                        deadline = None if budget is None else transport.clock() + budget
                        retry.until = deadline

                    if not reached:
                        raise

                    try:
                        raise CreateUncertain(create_key, uuid) from failure
                    except CreateUncertain as uncertain:
                        asked = (
                            failure.retry_after if isinstance(failure, GateUnavailable) else None
                        )
                        delay = (
                            asked
                            if asked is not None and asked > 0
                            else transport.FALLBACK_RETRY_AFTER
                        )
                        if (
                            deadline is None
                            or _lasting(failure)
                            or transport.clock() + delay > deadline
                        ):
                            raise

                        before = retry.before(uncertain)
                        try:
                            if before is not None:
                                before(delay)
                        finally:
                            # It holds `uncertain`, whose traceback holds this frame.
                            del before

                        transport.pause(delay)
                        if transport.clock() > deadline:
                            raise

                    continue

                # The one `409` `_refuse_create` lets through. After a try that may have reached the
                # gate, it is that try having made the entry, under the identifier the key gives;
                # before, it is the identifier taken by something nobody here knows of.
                if reached:
                    return uuid, None

                raise UuidTaken(uuid)
        finally:
            # The exceptions in both lists carry tracebacks whose frames lead back to this frame.
            # Held here as the call ends, however it ends, they would keep this frame alive until
            # the cyclic collector ran, and with it the client and the values the entry was made
            # with, its password among them.
            refused.clear()
            stopped.clear()

    def _request(
        self,
        method: str,
        path: str,
        body: dict[str, Any] | None,
        refuse: Callable[[transport.Response], None],
        *,
        connection_timeout: float | transport.Keep = transport.KEEP,
        held: float | None = None,
    ) -> dict[str, Any]:
        """One request under this client's budgets, its refusals read by the caller's `refuse`.

        **The answer is read under `transport.BOUNDED_RESPONSE_KILOBYTES`, whatever the client was
        built with**, which is why everything with an answer of a bounded shape is asked through
        here or through `_written` rather than through `send`: the identity, what this client may do
        at a node, a create, a revocation and a renewal. The client's own limit is for the reads
        that grow with the database, and a limit lowered for those must not refuse the answer to a
        renewal, which the gate has already written and saved by the time it is read.

        A renewal's refusals mean things no other route's do, and one of them carries a moment in
        its body, so the renewal brings a `refuse` of its own rather than every route learning them.
        Its `503`s are read by `_refuse` as every route's are, so a renewal is waited out exactly as
        a read is. It waits on a person as well, so it gives its own `connection_timeout` too, and
        `KEEP` is this client's. It can also be answered with an approval the gate holds: `held` is
        how long to go on asking for that approval, and with `None` it is not asked for again.
        """
        return _object(
            self._exchange(
                method, path, body, refuse, connection_timeout=connection_timeout, held=held
            )
        )

    def _read_tagged(
        self,
        path: str,
        if_match: str | None,
        *,
        connection_timeout: float | transport.Keep,
        retry_busy_timeout: transport.Given,
        retry_locked_timeout: transport.Given,
        retry_undecided_timeout: transport.Given,
        max_response_kilobytes: int | transport.Keep,
    ) -> tuple[dict[str, Any], str | None]:
        """One read, under `if_match`, the budgets and the limit given, and the tag it came with."""
        reply = self._exchange(
            "GET",
            path,
            None,
            _refuse,
            if_match=if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
            max_response_kilobytes=self._read_limit(max_response_kilobytes),
        )
        return reply.json(), reply.etag

    def _read_limit(self, given: int | transport.Keep) -> int:
        """The limit on a read's answer, in kilobytes: the one given for the call, or the client's.

        A limit given for one call is refused as the client's own is. Every read asks here before it
        sends anything, so the refusal comes before anything is dialed.
        """
        if isinstance(given, transport.Keep):
            return self._max_response_kilobytes

        return transport.response_limit(given)

    def _written(
        self,
        method: str,
        path: str,
        body: dict[str, Any] | None,
        if_match: str | None,
        *,
        on_icon_name: Callable[[bool], None] | None = None,
        connection_timeout: float | transport.Keep,
        retry_busy_timeout: transport.Given,
        retry_locked_timeout: transport.Given,
        retry_undecided_timeout: transport.Given,
    ) -> str | None:
        """One write, under `if_match` and the budgets given, and the tag of what it left.

        Read out of the answer's body, as `etag`, where the gate puts it: under RFC 9110 section
        9.3.4, an `ETag` on the answer to a `PUT` means that the body was stored as sent, and this
        is the tag of what this client may read of the whole node. `None` where the gate gave none:
        a group or an entry removed, which leaves nothing to tag, a create of a group or an entry,
        which is sent to a listing, and every write by a client the gate hands no tag to.

        `on_icon_name` is `update_entry`'s, called once the whole answer has been read.
        """
        reply = self._exchange(
            method,
            path,
            body,
            _refuse,
            if_match=if_match,
            connection_timeout=connection_timeout,
            retry_busy_timeout=retry_busy_timeout,
            retry_locked_timeout=retry_locked_timeout,
            retry_undecided_timeout=retry_undecided_timeout,
        )
        answer = _object(reply)
        left: str | None = answer.get("etag")
        if left is not None and not isinstance(left, str):
            raise ProtocolError("the gate answered a write with a tag that is not text")

        stored = icon_name_stored(answer, body or {})
        if stored is not None and on_icon_name is not None:
            on_icon_name(stored)

        return left

    def _exchange(
        self,
        method: str,
        path: str,
        body: dict[str, Any] | None,
        refuse: Callable[[transport.Response], None],
        *,
        if_match: str | None = None,
        connection_timeout: float | transport.Keep = transport.KEEP,
        retry_busy_timeout: transport.Given = transport.KEEP,
        retry_locked_timeout: transport.Given = transport.KEEP,
        retry_undecided_timeout: transport.Given = transport.KEEP,
        held: float | None = None,
        comparing: bool = True,
        max_response_kilobytes: int | None = None,
        retry: transport.Retry | None = None,
        sent: _Sent | None = None,
    ) -> transport.Response:
        """Send a request as `_request` does, and answer with the whole reply, its tag among it.

        **A condition goes round the retry loop unchanged**, because a `503` means that the gate did
        nothing, so the node is where it was when the condition was written, unless somebody else
        changed it meanwhile, which is exactly what the condition is there to catch. A condition
        that could not be a header line is refused first, before anything is dialed, as a budget is.

        **The first request this client sends is preceded by the status route**, unless it is
        that route asked by `status`, which is the comparison itself: a gate this client does not
        work with is refused, with `IncompatibleGate`, before anything else is sent to it. Under
        the retry budgets of the request it precedes, since a caller willing to wait out a lock for
        a write is willing to wait it out for what the write needs first, and once per client,
        since the gate a client reaches is the gate its credentials name. Its connection timeout
        is the client's own whatever the request was given: a longer timeout is for a request that
        waits on something, a renewal on a person, and the comparison waits on nothing.

        A connection timeout given for one call is refused as the client's own is, before
        anything is dialed, and `KEEP` is the client's.

        **`max_response_kilobytes` arrives settled**, by `_read_limit`, from a read whose answer
        grows with what the database holds and from `send`, and is `None` from everything else,
        which the connection reads under `transport.BOUNDED_RESPONSE_KILOBYTES`. A number and
        `None` are kept apart all the way to the connection, which words an answer over the
        limit for whichever it was: a setting raises the first and nothing raises the second.
        The comparison is read under the bounded limit whatever the request it precedes was
        given: the status is an answer of a bounded shape, and a limit lowered for a read would
        otherwise refuse the request before it was sent.

        **`retry` is budgets already being spent**, which `_create` hands every try of one create
        so that the call spends one set however many tries it makes, and `sent` is told whether
        the request's own last attempt began writing it, the comparison's never.
        """
        transport.check_condition(if_match)
        timeout = (
            self._connection_timeout
            if isinstance(connection_timeout, transport.Keep)
            else transport.connection_limit(connection_timeout)
        )
        if retry is None:
            retry = transport.Retry(
                busy=transport.given(retry_busy_timeout, self._retry_busy_timeout),
                locked=transport.given(retry_locked_timeout, self._retry_locked_timeout),
                undecided=transport.given(retry_undecided_timeout, self._retry_undecided_timeout),
                held=held,
                on_wait=self._on_wait,
            )

        payload = "" if body is None else json.dumps(body, separators=(",", ":"))

        if comparing and not self._compatible:
            self._status(
                self._attempts(
                    "GET",
                    STATUS_PATH,
                    "",
                    _refuse,
                    retry,
                    self._connection_timeout,
                    None,
                    None,
                )
            )

        return self._attempts(
            method, path, payload, refuse, retry, timeout, if_match, max_response_kilobytes, sent
        )

    def _attempts(
        self,
        method: str,
        path: str,
        payload: str,
        refuse: Callable[[transport.Response], None],
        retry: transport.Retry,
        connection_timeout: float,
        if_match: str | None,
        max_response_kilobytes: int | None,
        sent: _Sent | None = None,
    ) -> transport.Response:
        """One request, sent again for as long as `retry` allows, and the reply that ended it.

        Every attempt is read under the same limit, a refusal among them: the largest refusal the
        gate sends is a few hundred bytes, so the smallest limit there is still reads the `503`
        that is being waited out. The plugin's own tests hold the largest refusal of each kind
        to a kilobyte, in `HttpResponseTests`, so that this stays true.
        """
        while True:
            try:
                reply = self._once(
                    method,
                    path,
                    payload,
                    connection_timeout,
                    if_match,
                    max_response_kilobytes,
                    sent,
                )
                refuse(reply)
            except GateUnavailable as refusal:
                # Safe to repeat whichever it was: the gate refuses before it acts, so a `503` is
                # the one refusal that means nothing happened. A `DatabaseLocked` read off the
                # certificate is safer still, since the request was never sent. Whether to repeat it
                # at all is the budget for its word, and a word with none is raised as it came.
                if retry.waited(refusal):
                    continue

                raise

            return reply

    def _once(
        self,
        method: str,
        path: str,
        payload: str,
        connection_timeout: float,
        if_match: str | None,
        max_response_kilobytes: int | None,
        sent: _Sent | None = None,
    ) -> transport.Response:
        """One attempt, on a connection of its own and under a name of its own.

        A retry is a new connection because the gate serves one request per connection, and a new
        name because the name is minted per connection: an observer watching a client wait out a
        busy KeePass sees a different name each time rather than one repeated.

        **A certificate that has expired is refused here, before anything is dialed.** The gate
        refuses an expired certificate as it refuses a stranger, `401` with no reason given, and
        this client would then report the missing record its `401` usually means, when the record is
        there and the certificate is what ran out. The certificate itself holds the moment it
        expires, so this names that moment, and spends no connection learning it. **Judged by the
        certificate this client presents**, as the gate judges, and not by the expiry `client.json`
        stores: a crash or a power loss while a renewal writes the four files over can leave the
        renewed certificate beside the `client.json` it renewed from, and once the old expiry
        passed, every request was refused as expired and `revoke` forgot the only key of a
        certificate the gate admits. **Only once `CLOCK_LEEWAY` has passed as well**, since the gate
        judges by its own clock and this machine's may run ahead of it: until then the gate is
        asked, and still serves, and renews, a certificate it holds current.

        `sent`, where given, is told whether this attempt began writing its request.
        """
        if sent is not None:
            sent.written = False

        if self._expires + CLOCK_LEEWAY < transport.now():
            self._refuse_outdated()
            raise NotAdmitted(
                f"this client's certificate expired at {self._expires:%Y-%m-%dT%H:%M:%SZ}, so the "
                "gate refuses it. To go on reaching the gate, pair again, since a renewal needs a "
                "certificate that has not expired. The files stored for this one protect nothing "
                "now, and `revoke` takes them away"
            )

        name, _ = sni.new_name(self._gate_key)

        with transport.connect(
            self._credentials.port,
            self._context,
            name,
            host=self._host,
            connection_timeout=connection_timeout,
            max_response_kilobytes=max_response_kilobytes,
            dial=self._dial,
        ) as connection:
            try:
                reply = connection.send(method, path, payload, if_match)
            finally:
                if sent is not None:
                    sent.written = connection.written

        if reply.status == 401:
            self._refuse_outdated()

        return reply

    def _refuse_outdated(self) -> None:
        """Refuse a certificate the gate will not take where its directory holds a newer identity.

        A renewal or a pairing by another program since this client was opened leaves that. Opening
        the identity again is all it takes, where the advice for a client on its own, to pair again
        or to remove what is stored, would lose the only key of a certificate the gate admits.
        """
        stored = self._credentials
        with contextlib.suppress(StorageError):
            if stored.admission_key != self._presenting:
                raise NotAdmitted(
                    "the gate does not take the certificate this client presents any more, and "
                    f"{stored.directory} holds another identity by now, as a renewal or a pairing "
                    "by another program leaves it: open the identity again"
                )


def _keeping(
    on_wait: transport.OnWait | None, stopped: list[tuple[GateError, Exception]]
) -> transport.OnWait | None:
    """`on_wait`, keeping in `stopped` what ends a wait it is called for, or `None` for none.

    Kept beside the refusal it was called for: what it raises, and the `TypeError` for what it
    hands back, which is refused here rather than by `Retry` so that it is kept as well. Anything
    that is no `Exception` is not kept, since nothing carries it.
    """
    if on_wait is None:
        return None

    called: transport.OnWait = on_wait

    def kept(error: GateUnavailable | CreateUncertain, delay: float) -> None:
        try:
            transport.refuse_deferred(called(error, delay))
        except Exception as raised:
            stopped.append((error, raised))
            raise

    return kept


@dataclass
class _Sent:
    """Whether the last attempt of one request began writing it, which `_once` keeps."""

    written: bool = False


#: The word of the `409` a create is answered with where the identifier its key gives is taken,
#: the plugin's `VaultHandlers.AlreadyCreatedError`, which is not the `conflict` of a taken name.
ALREADY_CREATED = "already created"


def _refuse_create(reply: transport.Response) -> None:
    """Refuse an answer to a create as `_refuse` does, but let `409 already created` through.

    Let through rather than raised, because its meaning depends on the tries before it, which only
    `_create` knows.
    """
    if reply.status == 409 and reply.error() == ALREADY_CREATED:
        return

    _refuse(reply)


#: The word of the one `500` whose write the gate took back out, `VaultWrite.NotSaved`, so that
#: sending the create again cannot find it made. Every other `500` may leave the write in place.
NOT_SAVED = "not saved"


def _may_have_landed(refusal: Exception) -> bool:
    """Whether a refusal of the gate's leaves the write of a create in place, or may: a `500`.

    Every word but `not saved`, the one `500` whose write was taken back out: `not verified` is
    a write whose file is not as KeePass last read or wrote it, and `internal error` usually a write
    never attempted, but also the answer to a defect once the change is saved, which leaves the
    change in place, as `Internal` in `openapi.yaml` sets out.
    """
    return (
        isinstance(refusal, RouteRefused) and refusal.status == 500 and refusal.error != NOT_SAVED
    )


def _beneath(raised: Exception, refusal: GateError, uncertain: CreateUncertain) -> None:
    """`raised`, from `on_wait` in a try of a create that may have landed, carrying `uncertain`.

    `uncertain` goes into the chain of `raised` where `refusal` was, with `refusal` as its
    `__cause__`, so that what the callback raised reaches the caller as it raised it, and the key
    and the identifier are still found beneath it. If the chain does not hold `refusal`, which a
    callback setting `__context__` itself can cause, `uncertain` goes at its end.
    """
    uncertain.__cause__ = refusal
    link: BaseException = raised
    seen = {id(link)}
    while (
        link.__context__ is not None
        and link.__context__ is not refusal
        and id(link.__context__) not in seen
    ):
        link = link.__context__
        seen.add(id(link))

    link.__context__ = uncertain


def _lasting(failure: Exception) -> bool:
    """Whether trying a create again cannot change what ended this try of it.

    **A `503` and a connection that failed are tried again**: the gate did nothing, or the
    connection broke, and either may be over by the next try. That includes a handshake that ended
    at the transport, a reset or an end of the stream, which is the gate already serving as many
    connections as it takes or closing what no database it serves answers to. **A refusal by TLS
    itself is not tried again**, be it a certificate that does not verify, an alert or a version
    neither side speaks, since the next handshake meets the same certificates. Nor is any other
    answer of the gate's, an answer that will not read among them, or any other failure of this
    client's, since asking again asks the same question.
    """
    if isinstance(failure, GateUnavailable):
        return False

    if not isinstance(failure, TransportError):
        return True

    # Python's own names for a stream that ended: cspell:ignore SSLEOF
    cause = failure.__cause__
    return isinstance(cause, ssl.SSLError) and not isinstance(
        cause, ssl.SSLEOFError | ssl.SSLZeroReturnError | ssl.SSLSyscallError
    )


def _object(reply: transport.Response) -> dict[str, Any]:
    """An answer's body as an object, and an empty one for an answer with no body, as a `head`'s."""
    if not reply.body:
        return {}

    return reply.json()


def _expiry(value: object, *, creating: bool) -> str:
    """The value a caller's `expires` is sent as, or a refusal to send it.

    `False` is an entry that does not expire, which on an update takes an expiry off. A moment is
    sent in UTC to the second, the one form the gate reads and all a `.kdbx` keeps of a moment, so
    anything below the second is dropped. A moment with no time zone is refused, because the instant
    it names would be a guess. `"auto"` is a create's, and the gate answers it `400` on an update,
    so it is refused here before anything is sent.
    """
    if value is False:
        return ""

    if isinstance(value, datetime):
        if value.utcoffset() is None:
            raise ValueError("an expiry needs a time zone, which datetime.now(UTC) has")

        # A moment whose instant in UTC falls outside the years 1 to 9999 cannot be moved there,
        # and `astimezone` raises `OverflowError` for it, which is no `ValueError`.
        try:
            moved = value.astimezone(UTC)
        except OverflowError:
            raise ValueError(
                f"an expiry is a moment whose instant in UTC falls in the years 1 to 9999, "
                f"not {value.isoformat()}"
            ) from None

        return moved.replace(microsecond=0, tzinfo=None).isoformat() + "Z"

    if value == AUTO and creating:
        return AUTO

    allowed = "a moment, 'auto' or False" if creating else "a moment or False"
    raise ValueError(f"an expiry is {allowed}, not {value!r}")


def _icon(
    icon: str | int | None, icon_name: str | None, icon_picture: bytes | None
) -> dict[str, str]:
    """The members a caller's choice of an icon is sent as, or a refusal to send it.

    Only what can be seen without the database or the picture is refused here: the gate judges
    whether an icon is there, and the picture.
    """
    if icon is not None and (icon_name is not None or icon_picture is not None):
        raise ValueError("an icon is given alone, without icon_name or icon_picture")

    if icon is not None and not ICON.fullmatch(str(icon)):
        raise ValueError(f"an icon is a number from 0 to 68 or 32 hexadecimal digits, not {icon!r}")

    if icon_name == "":
        raise ValueError("an icon's name is never empty")

    sent: dict[str, str] = {}
    if icon is not None:
        sent["icon"] = str(icon)

    if icon_name is not None:
        sent["iconName"] = icon_name

    if icon_picture is not None:
        if not 0 < len(icon_picture) <= LARGEST_ICON_PICTURE:
            raise ValueError(
                f"an icon's picture is a file of 1 to {LARGEST_ICON_PICTURE} bytes, "
                f"not {len(icon_picture)}"
            )

        sent["iconPicture"] = base64.b64encode(icon_picture).decode("ascii")

    return sent


def _read(path: Path) -> bytes | None:
    """The bytes of a file a renewal decides by, or `None` where it is not there.

    **Not there takes in a name under a file**, a file where the directory belongs, which Linux
    answers with `NotADirectoryError` and Windows with `FileNotFoundError`: such a file holds no
    identity, and refusing it as a file that will not read named it as what may hold the only key
    of a certificate the gate admits, on Linux alone.

    **A file there that will not read refuses the renewal**, `_unread`: held open for a moment by
    another program, an antivirus scanner on Windows among them, it may hold the only key of a
    certificate the gate admits, the identity in place, a renewed identity not yet in place or the
    copy of an identity still to be given up, and nothing tells which. Every file a renewal decides
    by is read here, before anything is asked of the gate, and `_stranded` names nothing over it.
    """
    try:
        return path.read_bytes()
    except (FileNotFoundError, NotADirectoryError):
        return None
    except OSError as error:
        raise _unread(path, error) from error


def _files(directory: Path) -> dict[str, bytes]:
    """Each of the four files of the identity in a directory that is there, as `_read` reads it."""
    files: dict[str, bytes] = {}
    for name in credentials_module.FILES:
        content = _read(directory / name)
        if content is not None:
            files[name] = content

    return files


def _presents(identity: bytes, presenting: str) -> bool:
    """Whether the bytes of an `identity.pem` hold the certificate `presenting` names, and its key.

    `presenting` is an admission key, and the key after the certificate is whole as
    `credentials.holds_key` reads it, without a password. A key in a form `cryptography` does not
    support is no key this client can tell whole, as `_whole` refuses it beside the identity.
    """
    try:
        certificate = x509.load_pem_x509_certificate(identity)
        return credentials_module.admission_key_of(certificate) == presenting and (
            credentials_module.holds_key(identity)
        )
    except (ValueError, UnsupportedAlgorithm):
        return False


@dataclass(frozen=True)
class _Kept:
    """The files a renewal keeps in a directory beside the identity's own, read once, `_kept_in`."""

    directory: Path
    #: Each of the four files that is there, as it read.
    files: dict[str, bytes]
    #: The admission key of the certificate `identity.pem` holds, which the clients page shows.
    key: str
    #: When that certificate expires, read off the certificate itself.
    expiry: datetime
    #: The subject `client.json` stores, or the certificate's where `client.json` does not load.
    subject: str
    #: The identity `client.json` loads as, or `None`.
    stored: credentials_module.Credentials | None
    #: Whether the whole of the key follows the certificate, `_whole`.
    whole: bool

    @property
    def found(self) -> credentials_module.Credentials | None:
        """The identity there where nothing it needs is missing, so that it can be presented.

        `client.json` loads, the key is whole, and every file of the four is there; `None`
        otherwise.
        """
        if self.whole and len(self.files) == len(credentials_module.FILES):
            return self.stored

        return None


def _kept_in(directory: Path) -> _Kept | None:
    """The files a renewal keeps beside the identity, or `None` where no certificate reads.

    **A certificate that reads in `identity.pem` is kept**, whatever else is there or is not: what
    the file holds may be the only key of a certificate the gate admits, and where the key is cut
    short, the certificate is still what names it to the operator. `None` where no certificate
    reads, which leaves nothing the gate could admit and nothing to name: what a renewal stopped
    before its answer leaves, files opened and never written, and what a removal leaves once it has
    taken `identity.pem`, which `forget` takes first. Everything here is decided on the bytes
    `_files` read, `client.json` aside, which `credentials.load` reads again to load it. A file that
    will not read refuses the renewal, and so does a key in a form this client cannot read,
    `_whole`. A link at the name is refused rather than read through, `credentials.refuse_link`, and
    so is a certificate in a directory another account can change, `credentials.refuse_shared`.
    """
    credentials_module.refuse_link(directory)
    files = _files(directory)
    identity = files.get(credentials_module.IDENTITY_FILE)
    if identity is None:
        return None

    credentials_module.refuse_shared(directory, beside=True)
    try:
        certificate = x509.load_pem_x509_certificate(identity)
    except ValueError:
        return None

    stored: credentials_module.Credentials | None = None
    if credentials_module.DETAILS_FILE in files:
        with contextlib.suppress(StorageError):
            stored = credentials_module.load(directory)

    return _Kept(
        directory=directory,
        files=files,
        key=credentials_module.admission_key_of(certificate),
        expiry=certificate.not_valid_after_utc,
        subject=certificate.subject.rfc4514_string() if stored is None else stored.subject,
        stored=stored,
        whole=_whole(directory / credentials_module.IDENTITY_FILE, identity),
    )


def _expired(kept: _Kept) -> bool:
    """Whether the certificate kept expired more than `CLOCK_LEEWAY` ago by this machine's clock.

    Judged by the certificate itself, which is what the gate judges by, with the leeway a clock
    running ahead of the gate's is owed, as a request allows it before it dials: the gate refuses
    that certificate, so nothing kept for it is worth keeping.
    """
    return kept.expiry + CLOCK_LEEWAY < transport.now()


def _whole(path: Path, identity: bytes) -> bool:
    """Whether the bytes of the `identity.pem` at `path` hold a certificate and the key after it.

    `credentials.holds_key`, and a key in a form `cryptography` reads to its end and does not
    support, `UnsupportedAlgorithm`, is a `StorageError` naming the file: the key is there, whole
    for all this client can tell, so it may be the only key of a certificate the gate admits, and
    writing over it would destroy that key.
    """
    try:
        return credentials_module.holds_key(identity)
    except UnsupportedAlgorithm as error:
        raise StorageError(
            f"{path} holds a key in a form this client cannot read: {error}. It may be the only "
            "key of a certificate the gate admits, so nothing was asked of the gate and nothing "
            "there was touched: move that directory elsewhere, and renew again"
        ) from error


def _unread(path: Path, error: OSError) -> StorageError:
    """The refusal to renew beside a file that will not read, which may hold the only key."""
    return StorageError(
        f"{path} will not read: {error}. It may hold the only key of a certificate the "
        "gate admits, so nothing was asked of the gate and nothing there was touched: renew "
        "again once it reads"
    )


def _trusts_alike(found: dict[str, bytes], other: dict[str, bytes]) -> bool | None:
    """Whether two identities' `authority.pem` trust the same authority, or `None` if nothing tells.

    A renewal never changes it: the gate hands over the authority it serves, never an authority a
    record names, so everything a renewal of a client leaves beside it trusts what the client
    trusts. **Compared as the certificates each file holds**, `credentials.anchors`, rather than
    byte for byte: a crash while a renewal writes the identity's four files over can leave its
    `authority.pem` missing its last line break, which still opens, and which is the same
    authority. A second certificate written after the first is another authority. **`None` where
    either file is gone or holds no certificate that reads**, which a crash while a renewal stored
    an identity, or a removal stopped part way, leaves, and which trusts nothing to compare.
    """
    first = found.get(credentials_module.AUTHORITY_FILE)
    second = other.get(credentials_module.AUTHORITY_FILE)
    if first is None or second is None:
        return None

    try:
        return credentials_module.anchors(first) == credentials_module.anchors(second)
    except ValueError:
        return None


def _copy_beside(retired: Path, renewed: _Kept, *, of: str | None = None) -> _Kept | None:
    """The copy of the identity a renewed identity was renewed from, where `retired` holds it whole.

    It names the client key and trusts the authority the renewed identity does, and holds a
    certificate other than the renewed certificate, with every file of the four there and its key
    whole, `_Kept.found`, as the renewed identity has them. It holds the certificate whose admission
    key is `of`, where given. Anything else there is no copy a refusal can name. A link there is
    refused, as `_settle` refuses it, rather than read through.
    """
    copy = _kept_in(retired)
    if copy is None or copy.found is None or renewed.found is None or copy.key == renewed.key:
        return None

    if of is not None and copy.key != of:
        return None

    if copy.found.client_key != renewed.found.client_key:
        return None

    return copy if _trusts_alike(copy.files, renewed.files) else None


def _unusable(kept: _Kept, what: str, row: str, lacking: str) -> StorageError:
    """The refusal to renew beside a certificate nothing can present, which the gate may admit.

    Nothing can ask the gate about it or give it up, and once written over it would stay admitted
    until it expires with nothing left to name it, so it is named by its admission key for the
    operator to take away alone, `_row`, where the clients page still lists it: a removal stopped
    part way leaves this of a certificate given up already, which the page lists no more, and then
    removing the directory is all there is to do. Removing the directory lets the renewal go on.
    `what` is what the directory keeps, `row` where its certificate usually is among its client's
    rows, and `lacking` what stops anything presenting it.
    """
    return StorageError(
        f"{kept.directory} holds {what}, {kept.subject}, whose certificate reads and {lacking}, "
        "so nothing can present it to ask the gate about it or to give it up, and the gate may "
        f"admit it until it expires at {kept.expiry:%Y-%m-%dT%H:%M:%SZ}. Nothing was asked of "
        "the gate and nothing there was touched: have the operator take that certificate away "
        f"where the clients page still lists it, and then remove {kept.directory}, which lets the "
        "renewal go on. A certificate given up already is listed no more, and removing "
        f"{kept.directory} is then all there is to do. If it is listed, it is "
        f"{_row(kept.key, row)}. {_TAKE_AWAY}"
    )


def _admits(asking: GateClient, stopped: list[tuple[GateError, Exception]]) -> bool:
    """Whether the gate admits the certificate `asking` presents, asked at `GET /gate/whoami`.

    `NotAdmitted` is the gate's answer that it does not, a certificate given up since among it, and
    whatever else asking raises is raised as it came, since nothing is known then. **An exception
    from this client's `on_wait` is raised as it came as well**, `_keeping`, and never read as that
    answer: a callback raising `NotAdmitted` would otherwise have a renewed identity the gate admits
    reported as refused. `stopped` is emptied on the way out, as `_revoked` empties it.
    """
    try:
        asking.identity()
    except NotAdmitted as refused:
        if stopped and stopped[-1][1] is refused:
            raise

        return False
    finally:
        stopped.clear()

    return True


def _revoked(
    giving_up: GateClient, stopped: list[tuple[GateError, Exception]], *, carry: bool
) -> tuple[GateError | None, Exception | None]:
    """Give up the certificate `giving_up` presents, and answer with what stopped it, if anything.

    The first is the refusal giving it up met, and `None` where it was given up. A certificate the
    gate already refuses or that has expired counts as given up. The second is what ended giving it
    up before a wait on a refusal, and `None` when nothing did.

    **An exception this client's `on_wait` raises before a wait stops it there**, and so does the
    `TypeError` for what `on_wait` hands back. `_keeping` keeps the exception in `stopped`. With
    `carry`, it is handed back second, beside the refusal that wait was for, and otherwise it is
    raised as it came. It is never handed back as the refusal giving it up met, whatever its class:
    a `GateError` from a callback, the refusal it was handed among them, would read as the gate's
    answer. A `KeyboardInterrupt` or a `SystemExit`, which is no `Exception`, is raised as it came
    either way.

    **An exception of the program's own `dial` is handed back the same way** with `carry`, beside a
    `TransportError` naming it, since the renewal has landed by then.

    `stopped` is emptied on the way out, whichever way that is, and nothing handed back stays
    bound here, since the refusal is read off the list and `raised` is unbound as its handler
    ends. An exception in the list carries a traceback, and the traceback this frame, so the list,
    the client presenting the old identity and that client's key password would otherwise stay alive
    until the cyclic collector ran.
    """
    try:
        giving_up.revoke_certificate()
    except Exception as raised:
        # An exception from the callback ends the call it was raised in, so only the last exception
        # kept can have reached here.
        if stopped and stopped[-1][1] is raised:
            if not carry:
                raise

            return stopped[-1][0], raised

        if isinstance(raised, NotAdmitted):
            return None, None

        if isinstance(raised, GateError):
            return raised, None

        if not carry:
            raise

        return TransportError(f"giving it up stopped at {type(raised).__name__}: {raised}"), raised
    finally:
        stopped.clear()

    return None, None


def quoted(value: str) -> str:
    """An argument of a command a message advises, in double quotes where a shell would split it.

    cmd, PowerShell and the shells of POSIX all take a path or a key so quoted. A space in a
    Windows account's name puts a space in every default path.
    """
    return value if re.fullmatch(r"[\w\\/:.~-]+", value) else f'"{value}"'


def advised(command: str, directory: Path) -> str:
    """A command over an identity's directory, as a message advises it and a person runs it."""
    return f"`pykeepassgate {command} --directory {quoted(str(directory))}`"


#: The number of characters of an admission key that the first line of a row's menu shows on the
#: clients page, `ClientList.ShortKeyLength`. A test reads that constant off the plugin's source and
#: holds this number to it.
_MENU_KEY_LENGTH = 8

#: The usual row of a certificate a renewal renewed from, among its client's rows.
_EARLIER_ROW = "a row of this client reading earlier certificate"

#: The usual row of the certificate a renewal issued, among its client's rows.
_OWN_ROW = "this client's own row, the first of its rows, which carries the X"

#: The words a refusal uses for the identity a renewal keeps in `<dir>.renewing`.
_RENEWED = "a renewed identity an earlier renewal was given and left there"

#: The words a refusal uses for the identity a renewal keeps in `<dir>.retired`.
_RENEWED_FROM = "the identity an earlier renewal renewed from"

#: The advice on taking a single certificate away on the clients page, `STORE.md` §615 and §648.
_TAKE_AWAY = (
    "Take certificate away, in the menu of a row, takes the certificate of that row away alone, "
    "where Revoke and the X revoke the client, with every certificate it holds"
)


def _row(key: str, row: str) -> str:
    """The certificate whose admission key is `key`, as the operator finds it on the clients page.

    The clients page tells a certificate from another by its admission key, `ClientList.cs`: the
    tooltip of a row shows the whole key, the first line of the row's menu begins with Certificate
    and the start of the key, and no column holds it. A certificate's place among its client's rows
    follows from when the gate admitted each, by the gate's clock, so `row` names the usual place,
    and the key decides.
    """
    return (
        f"the certificate with the admission key {key} on the KPG tab's clients page: the tooltip "
        "of its row shows that key, the first line of its menu begins with Certificate "
        f"{key[:_MENU_KEY_LENGTH]}, and it is usually {row}"
    )


def _taking_away(key: str, *, row: str) -> str:
    """The certificate whose admission key is `key`, and how the operator takes it away alone.

    `_row`, and **Take certificate away takes the certificate of its row away alone**, where Revoke
    and the X revoke the client, with every certificate it holds, `_TAKE_AWAY`.
    """
    return f"It is {_row(key, row)}. {_TAKE_AWAY}"


def _finishing(
    directory: Path,
    staging: Path,
    retired: Path,
    *,
    renewed: str,
    former: str | None,
    copied: bool,
) -> str:
    """The steps for putting a renewed identity left in `staging` in place, or for giving it up.

    `renewed` is the admission key of the renewed certificate, and `former` the admission key of
    the certificate it renewed from where `directory` holds that identity whole, and `None` where
    it does not. **Giving the renewed identity up is offered only with `former`**: never while
    `directory` presents the renewed certificate, which giving it up would revoke, nor while it
    holds no identity whole. **With a copy `copied` into `retired`**, the identity it renewed from
    is left there for a later renewal to give up. **Without a copy**, nothing is left for a later
    renewal to give up, so the certificate it renewed from is given up first, with `revoke
    --directory` while `directory` holds it or by the operator, by its admission key `former`,
    `_taking_away`, and the renewed identity copied in after that, which makes the directory
    again where the revocation took it away. **If `directory` no longer holds it either**, nothing
    here can tell a copy never made from a copy given up, so the operator is asked to keep the
    renewed certificate, by its admission key, and to take away alone the certificate it renewed
    from where the page still lists it. **The client's other rows are not called disposable**: an
    identity copied to another machine and renewed there holds a certificate of the same client,
    which a program there presents. The keys decide which certificate is which, `_row`.
    """
    putting = f"copy the four files in {staging} over the files in {directory} and remove {staging}"
    giving = f"give the renewed identity up with {advised('revoke', staging)}"
    if copied:
        kept = (
            f"A copy of the identity it renewed from is whole in {retired}: leave it there. A "
            "later renewal gives that identity up once the renewed identity is in place"
        )
        if former is None:
            return f"{putting}. {kept}"

        return (
            f"{putting}, or {giving}. {kept}, or forgets the copy once the renewed identity is "
            "given up instead"
        )

    if former is not None:
        return (
            "first give up the certificate it renewed from, since no copy of its identity is kept "
            f"for a later renewal to give up: with {advised('revoke', directory)}, "
            f"which takes the four files in {directory} away, or by having the operator take it "
            f"away alone. {_taking_away(former, row=_EARLIER_ROW)}. Then copy the four files in "
            f"{staging} into {directory}, which the copy makes again where the revocation took it "
            f"away, and remove {staging}, keeping the renewed certificate, whose admission key is "
            f"{renewed}. Or, instead of both, {giving}, which leaves {directory} as it is"
        )

    return (
        f"{putting}. No copy of the identity it renewed from is kept, and nothing here holds its "
        f"key. Keep the renewed certificate, which is {_row(renewed, _OWN_ROW)}. Have the "
        "operator take away alone the certificate it renewed from, where the clients page still "
        f"lists it, usually {_EARLIER_ROW}. A row whose certificate a program elsewhere presents, "
        "as a copy of this identity renewed on another machine leaves it, is that program's, and "
        f"stays. {_TAKE_AWAY}"
    )


@contextlib.contextmanager
def _naming_renewal(directory: Path) -> Iterator[None]:
    """Name a renewal stopped while writing over the identity in `directory`, if reading it fails.

    When `_stranded` finds what such a renewal leaves, a `StorageError` raised inside is raised
    again, led by the renewed identity and how to put it in place. It names what would not open only
    after them, so that the advice of the original error, such as pairing again over a `gate.key`
    cut short, is read after the renewal to finish. Otherwise the error is raised as it came. **This
    library's own `StorageError` alone**: `NotPaired` is no file cut short, since a renewal writes
    the four files over in place, so their names were there already and none goes, and a subclass of
    a caller's own, which a `key_password` callable may raise, comes out as it was raised.
    """
    try:
        yield
    except StorageError as error:
        if type(error) is not StorageError:
            raise
        finishing = _stranded(directory)
        if finishing is None:
            raise
        raise StorageError(f"{finishing}. Until then {directory} does not open: {error}") from error


def _stranded(directory: Path) -> str | None:
    """The steps to finish a renewal stopped while writing over the identity in `directory`, if any.

    **Decided by what `directory` holds.** A renewal writes over the identity's own four files only
    once the renewed identity is whole in `<dir>.renewing` and a copy of the identity it renewed
    from whole in `<dir>.retired`, so what a crash or a power loss while it writes leaves there is
    each file as either of the two has it, whole or cut short, and a file cut short among them,
    `_written_over`. Only then is the renewed identity named, as the identity to put in place: the
    gate hands it over only once its record is saved, and with the copy beside it the next renewal
    gives up the certificate the copy holds. A copy is what `_copy_beside` takes for this renewed
    identity's, and **without a copy nothing is named**: that is a copy given up by hand since,
    and what is left cannot tie the four files to this renewal, since `gate.key` and
    `authority.pem` are the same for every identity of a database and a certificate cut short can
    begin any certificate the authority issues. The renewal that left it either stopped there, or
    put it in place and could not take `<dir>.renewing` away, and a file in place was cut short
    later, so the message calls it a renewed identity an earlier renewal was given and left there,
    which is true either way.
    **Nothing here asks the gate**, since nothing opens, so the renewed identity is put in place
    only unless it was given up since, which the message names the command to ask: `revoke
    --directory` gives a renewed identity up before it removes its files, and a crash between the
    two, or a revocation answered `not verified`, leaves them.

    **Anything else names nothing**: an identity in `directory` that is neither, as pairing again
    leaves it, whose only key copying over it would destroy for an identity that may have been taken
    away by then; four whole files there, whichever identity each is from, which failed to open for
    some other reason, a password among them, that finishing would not mend; a renewed identity
    nothing could present, `_Kept.found`; a renewed certificate that has expired by this machine's
    clock, `_expired`, which nothing here can ask the gate about, since nothing opens; and a file
    there or beside it that will not read, which nothing can compare. A link at either name is
    refused rather than read through, as a renewal refuses it.

    **A failure while it looks names nothing**, and the error being raised is then raised as it
    came: the `StorageError` of a file that will not read or of a link, and an `OSError`, a
    `ValueError` or an `UnsupportedAlgorithm` from whatever else reads the disk or a certificate
    here.
    """
    try:
        staging = credentials_module.beside(directory, credentials_module.RENEWING)
        retired = credentials_module.beside(directory, credentials_module.RETIRED)
        renewed = _kept_in(staging)
        if renewed is None or renewed.found is None or _expired(renewed):
            return None
        copy = _copy_beside(retired, renewed)
        if copy is None:
            return None
        live = _files(directory)
        if len(live) < len(credentials_module.FILES) or not _written_over(
            live, renewed.files, copy.files
        ):
            return None
    except (StorageError, OSError, ValueError, UnsupportedAlgorithm):
        return None

    finishing = _finishing(
        directory, staging, retired, renewed=renewed.key, former=None, copied=True
    )
    return (
        f"{staging} holds a renewed identity, {renewed.subject}, which an earlier renewal was "
        f"given and left there, while {directory} holds parts of it or of the identity it renewed "
        "from, and neither whole. Unless it was given up since, which "
        f"{advised('whoami', staging)} asks the gate, put it in place rather than "
        f"pairing again. To do that, {finishing}"
    )


def _written_over(
    live: dict[str, bytes], fresh: dict[str, bytes], kept: dict[str, bytes]
) -> bool:
    """Whether `live` is what writing `fresh` over an identity can leave part way, and not whole.

    Each file is truncated and then written, so a crash or a power loss leaves each of the four as
    it was, which is as the copy `kept` has it, or as `fresh` has it, whole or cut short, empty
    among it; and a write back of `kept`, which follows a write over that failed, leaves a file cut
    short from `kept` as well. **A file of the four is cut short**, since four whole files open,
    whichever identity each is from, or fail to for some other reason, a password among them, that
    finishing would not mend.

    **This takes in more than a renewal leaves**, four empty files beside both copies among it, and
    a write over and a write back that each cut a different file short. That costs nothing: what
    passes is named for the advice it leads to, to copy `fresh` over `live`, and every byte `live`
    then loses is in `fresh` or in `kept` already.
    """
    if live in (fresh, kept):
        return False

    cut = any(
        len(live[name]) < len(whole[name]) and whole[name].startswith(live[name])
        for name in credentials_module.FILES
        for whole in (fresh, kept)
    )
    return cut and all(
        fresh[name].startswith(live[name]) or kept[name].startswith(live[name])
        for name in credentials_module.FILES
    )


def _put_in_place(
    directory: Path,
    staging: Path,
    retired: Path,
    renewing: credentials_module.Prepared,
    keeping: credentials_module.Prepared,
    live: credentials_module.Prepared,
    held: dict[str, bytes],
    fresh: dict[str, bytes],
    former: str,
) -> None:
    """Store the renewed identity and a copy of the old identity, put it in place, and tidy up.

    **Only the four files.** Writing them over in place, rather than renaming the directory, is what
    leaves anything else a program keeps beside them where it was. Writing in place is not atomic,
    so both identities are kept whole elsewhere first: the renewed identity in `staging` and the old
    identity in `retired`. A write over the four that stops before they are all written writes
    `held` back, the four files as they were, and either way the message names where each identity
    is. A write that fails only at the flush after them has put the renewed identity in place: those
    four names were there already, and each file is flushed as it is written.

    **The renewed identity first**, since it is admitted and nothing else holds its key: until it is
    whole in `staging`, a crash, a power loss or a failure of that write loses it, and the gate
    admits a certificate nobody holds, which the message for a failed write names by its admission
    key.

    **Each of the three writes is judged by whether its four files were written**,
    `Prepared._written`, never by whether the write raised: four files written and a directory that
    could not be flushed after them are a whole identity, and it is kept, while a write that stopped
    at a file, or at the flush of a file, counts as not done. **The write back is judged by whether
    the directory then holds `held`**, byte for byte. A directory that would not flush can still
    lose its four files to a system crash or a power loss before their names reach the disk, and in
    `staging` that loses the renewed identity where it happens before it is in place. No order of
    writes avoids that without a flush that works.

    The messages name the renewed certificate, and the certificate it renewed from, which `held`
    holds, by their admission keys, `former` for the second, as the clients page shows them.
    Every handle is closed before anything is taken away, which Windows needs.
    """
    renewed = credentials_module.admission_key_of(
        x509.load_pem_x509_certificate(fresh[credentials_module.IDENTITY_FILE])
    )

    def close() -> None:
        for each in (renewing, keeping, live):
            each.close()

    def stop(error: BaseException) -> NoReturn:
        # A renewed identity whole in staging is kept and named, with the copy beside it where
        # the copy is whole too. With none, a whole copy is of what is still in place, so no kept
        # identity, and a later renewal that found it would forget it anyway.
        close()
        if renewing._written:
            if not keeping._written:
                with contextlib.suppress(OSError):
                    retired.rmdir()
            if not isinstance(error, Exception):
                try:
                    raise error
                finally:
                    # Its traceback holds this frame, so held here as it leaves, it would keep this
                    # frame alive until the cyclic collector ran, and the renewal's frames with it,
                    # which hold the files of both identities, keys and all.
                    del error
            finishing = _finishing(
                directory,
                staging,
                retired,
                renewed=renewed,
                former=former,
                copied=keeping._written,
            )
            raise StorageError(
                f"the renewed identity is whole in {staging} and the gate admits it, and it could "
                f"not be put in place: {error}. The identity it renewed from is still in "
                f"{directory} and still admitted. To finish, {finishing}"
            ) from error

        # Nothing written of either stays, in a file this renewal made or one an earlier renewal
        # left empty.
        with contextlib.suppress(StorageError):
            credentials_module.forget(retired, held=True)
        holding = "Nothing here holds its key"
        try:
            credentials_module.forget(staging, held=True)
        except StorageError as left:
            holding = f"Part of it could not be removed again: {left}"
        if not isinstance(error, Exception):
            try:
                raise error
            finally:
                # Unbound as it leaves, for the reason above.
                del error
        # Named by its admission key, which the tooltip of its row on the clients page shows.
        raise StorageError(
            "the renewed certificate could not be stored, and the gate admits it all the same: "
            f"{error}. {holding}. Have the operator take it away alone. "
            + _taking_away(renewed, row=_OWN_ROW)
            + f". The identity it renewed from is still in {directory} and still admitted"
        ) from error

    def put_back(error: BaseException) -> NoReturn:
        with contextlib.suppress(BaseException):
            live.write(held)
        close()

        # By what the directory holds, as `renew` judges it: a write back that failed only at its
        # flush has put the old identity back whole, and a write over and a write back that both
        # failed before changing a byte leave it as it was.
        try:
            whole = _files(directory) == held
        except StorageError:
            whole = False
        if not isinstance(error, Exception):
            try:
                raise error
            finally:
                # Unbound as it leaves, as `stop` unbinds it.
                del error

        where = (
            f"The identity it renewed from is back in {directory} and still admitted"
            if whole
            else f"{directory} holds part of each, and the identity it renewed from is still "
            "admitted"
        )
        # The copy stays, put back or not, which is what a renewal stopped before the write over
        # leaves: the next renewal refuses to start over the renewed identity, and forgets the
        # copy without asking once the renewed identity is given up instead.
        finishing = _finishing(
            directory,
            staging,
            retired,
            renewed=renewed,
            former=former if whole else None,
            copied=True,
        )
        raise StorageError(
            f"the renewed identity is whole in {staging} and the gate admits it, and it could not "
            f"be put in place: {error}. {where}. To finish, {finishing}"
        ) from error

    def tidy() -> None:
        close()
        # A copy now, of what is in place. A copy left behind whole, or its `identity.pem` alone,
        # is recognized as a copy and forgotten by the next renewal, and what else a removal
        # stopped part way leaves of it holds no certificate, since `forget` takes `identity.pem`
        # first, and is written over by the next renewal: failing to take it away is no reason to
        # report a renewal as failed.
        with contextlib.suppress(StorageError):
            credentials_module.forget(staging, held=True)

    try:
        renewing.write(fresh)
    # codeql[py/catch-base-exception] `stop` raises, a `KeyboardInterrupt` as it came
    except BaseException as error:
        stop(error)

    try:
        keeping.write(held)
    # codeql[py/catch-base-exception] `stop` raises, a `KeyboardInterrupt` as it came
    except BaseException as error:
        stop(error)

    try:
        live.write(fresh)
    # codeql[py/catch-base-exception] a non-`Exception` is raised again; a failed flush goes on
    except BaseException as error:
        if not live._written:
            put_back(error)
        # In place, since only the flush after the four files failed: writing the old identity
        # back would undo a renewal that landed.
        if not isinstance(error, Exception):
            tidy()
            raise

    tidy()


def _refuse_renewal(reply: transport.Response) -> None:
    """Raise the exception for a refused renewal, with its meaning and what to do next."""
    if reply.status == 403:
        raise RenewalRefused(
            "the operator refused this renewal, and may have refused more than this once, which "
            "the next request is answered with at once. The certificate this client holds still "
            "works until it expires: ask again later, or pair again before then"
        )

    if reply.status == 409 and reply.error() == "this session":
        raise RenewalRefusedThisSession(
            "the operator refused every renewal by this client until KeePass exits. Ask "
            "again after KeePass has been restarted or once the operator has allowed renewal "
            "again on the KPG tab's clients page, or pair again, with an invitation from the "
            "operator, before the one this client holds expires"
        )

    if reply.status == 409 and reply.error() == "forever":
        raise RenewalRefusedForever(
            "the operator refused every renewal by this client. Ask again once the operator "
            "has allowed renewal again on the KPG tab's clients page, or pair again, with an "
            "invitation from the operator, before the one this client holds expires"
        )

    if reply.status == 409 and reply.error() == "too early":
        not_before = _moment(reply.json().get("notBefore"))
        raise RenewalTooEarly(
            "the operator refused every renewal by this client until "
            f"{not_before:%Y-%m-%dT%H:%M:%SZ}: ask again from then. "
            "The certificate this client holds still works until it expires",
            not_before,
        )

    if reply.status == 504:
        raise RenewalUnanswered(
            "nobody answered the renewal dialog, and nothing changed: ask again when somebody is "
            "at the screen"
        )

    if reply.status == 503:
        # A renewal's own causes, which an ordinary route's message does not name: the gate asks
        # what it asks for a pairing, the screen among it, and tells only of the causes that end
        # by themselves that they do.
        raise transport.unavailable(
            reply,
            locked="the database is locked, so a renewal has nothing to issue from",
            busy=(
                "the gate cannot put this renewal to the operator or write it right now: KeePass "
                "is in the middle of something of its own (an operation, a save that would stop "
                "to ask the operator something, its TAN wizard, XML Replace or OTP Generator "
                "Settings dialog, or an entry dialog holding an entry the write touches), another "
                "pairing or renewal is in front of the operator, or there is no screen to ask on. "
                "An operation and another request end by themselves. Nothing changed, and the "
                "certificate this client holds still works"
            ),
            undecided=_UNDECIDED,
        )

    _refuse(reply)


#: The message for a `503 undecided` wherever a paired client meets it, a renewal among them.
_UNDECIDED = (
    "the database holds more than one certificate authority and the operator has not yet kept "
    "any of them, which KeePass asks about on its own screen. If the authority kept is not this "
    "client's, this client reaches nothing afterwards and pairs again"
)


def _moment(value: object) -> datetime:
    """A moment the gate wrote, as RFC 3339 in UTC to the second, or a refusal to guess."""
    if isinstance(value, str):
        with contextlib.suppress(ValueError):
            moment = datetime.strptime(value, "%Y-%m-%dT%H:%M:%SZ")
            return moment.replace(tzinfo=UTC)

    raise ProtocolError("the gate refused a renewal until a moment this client cannot read")


def _new_field(new: NewField) -> dict[str, str]:
    """A custom field as `createEntry` takes it, with its marker sent only when it is `True`.

    `create_field` sends the marker the same way, so `protected=False` means here what it means
    there: whatever the database protects under that name, and never a protection taken away.
    """
    sent = {"value": new.value}
    if new.protected:
        sent["protected"] = "true"

    return sent


def _refuse(reply: transport.Response) -> None:
    """Raise the exception for a refused request, chosen by what the caller does next."""
    # Both of the document's successes, not just the common one. Every create answers `201`,
    # and a client that knows only `200` turns all four of them into refusals.
    if reply.status in (200, 201):
        return

    if reply.status == 412:
        # Its own refusal rather than `RouteRefused` alone, because what a caller does next is
        # different from every other refusal: read the node again and decide again.
        raise PreconditionFailed(reply.error())

    if reply.status == 503:
        raise transport.unavailable(
            reply,
            locked="the database is locked, so every route answers this until it is not",
            busy=(
                "the gate cannot serve this right now: KeePass is busy, with a dialog open on "
                "what this would change, with another write, with something of its own, or "
                "with a save that would stop to ask the operator something, such as a database "
                "file changed on disk, which lasts until the operator saves the database in "
                "KeePass. Nothing was done, so asking again is safe"
            ),
            undecided=_UNDECIDED,
        )

    error = reply.error()

    if reply.status == 401:
        # The record is read from the live database on every connection and never cached, so this
        # is also what revocation looks like: immediate, and from the client's side no different
        # from never having been admitted, which is the point. A certificate that has expired is
        # refused the same way, and is named before dialing when this client knows it has; one
        # whose expiry passed by the gate's clock and not yet by this machine's arrives here.
        raise NotAdmitted(
            "the gate does not admit this certificate: it was never admitted, it was revoked, "
            "given up or taken away, or it has expired. Pair again"
        )

    if reply.status == 404:
        # A class of its own for a part the entry does not carry, under `RouteRefused`, because
        # what a caller does next differs from an entry it cannot reach: the entry is there, so
        # it adds the part, leaves it, or asks the operator to open a protected field, without
        # reading the entry again (`openapi.yaml` §515).
        for lacking in (NoField, NoAttachment):
            if error == lacking.word:
                raise lacking()

    if reply.status == 409 and error == NoIcon.word:
        # A class of its own as well, since the remedy is another icon or the icon's picture, and
        # nothing about the rest of the body.
        raise NoIcon()

    raise RouteRefused(reply.status, error)
