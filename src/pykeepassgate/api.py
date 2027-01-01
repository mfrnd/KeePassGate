"""The library, gathered into one name so that a program imports one thing.

Everything a caller needs is re-exported here: pairing, the paired client, the credentials on disk,
and the exceptions, which tell a caller what to do next. The modules underneath stay importable,
because the pieces of the protocol are worth reading on their own, but nothing outside this package
has to know which module a name lives in.

Two names are added here rather than re-exported: `pair`, the whole exchange as one call, and
`DEFAULT_PORT`, the port it dials unless told another. `pair` exists because the two-connection
shape is the protocol's business rather than the caller's, and a reference implementation that made
every caller drive both halves by hand would be teaching the wrong lesson.
"""

from __future__ import annotations

import contextlib
from datetime import timedelta
from pathlib import Path

from cryptography import x509

from .client import ROOT, GateClient, NewField, Renewal, Status
from .create_key import entry_uuid, new_create_key
from .credentials import (
    FILES,
    IDENTITY_FILE,
    Credentials,
    Prepared,
    admission_key_of,
    contents,
    default_directory,
    exclusive,
    forget,
    load,
    prepare,
    save,
    stored_key,
)
from .errors import (
    AmbiguousName,
    AuthorityUndecided,
    CreateUncertain,
    DatabaseLocked,
    GateBusy,
    GateError,
    GateUnavailable,
    IdentityInUse,
    IncompatibleGate,
    MalformedToken,
    NoAttachment,
    NoField,
    NoIcon,
    NotAdmitted,
    NotPaired,
    PairingError,
    PairingRefused,
    PairingUnanswered,
    PreconditionFailed,
    ProofRefused,
    ProtocolError,
    RenewalError,
    RenewalRefused,
    RenewalRefusedForever,
    RenewalRefusedThisSession,
    RenewalTooEarly,
    RenewalUnanswered,
    RouteRefused,
    StorageError,
    StoreFrozen,
    StoreLost,
    StoreOutdated,
    StoreSplit,
    StoreStopped,
    TransportError,
    Unresolved,
    UuidTaken,
    Withheld,
)
from .model import Access, Attachment, Entry, Field, Fields, Group, Identity
from .pairing import (
    LONGEST_LIFETIME,
    SHORTEST_LIFETIME,
    Exchange,
    Pairing,
    lifetime_text,
    refuse_unusable,
)
from .transport import (
    BOUNDED_RESPONSE_KILOBYTES,
    DEFAULT_CONNECTION_TIMEOUT,
    DEFAULT_RETRY_BUSY_TIMEOUT,
    DEFAULT_RETRY_CREATE_TIMEOUT,
    DEFAULT_RETRY_LOCKED_TIMEOUT,
    DEFAULT_RETRY_UNDECIDED_TIMEOUT,
    KEEP,
    LOOPBACK,
    MAX_RESPONSE_KILOBYTES,
    PAIRING_CONNECTION_TIMEOUT,
    Dial,
    Given,
    Keep,
    KeyPassword,
    OnWait,
    Retry,
    connection_limit,
    create_connection,
    dial_limit,
    host_limit,
    key_password_limit,
    key_secret,
    port_number,
)

__all__ = [
    "BOUNDED_RESPONSE_KILOBYTES",
    "DEFAULT_CONNECTION_TIMEOUT",
    "DEFAULT_PORT",
    "DEFAULT_RETRY_BUSY_TIMEOUT",
    "DEFAULT_RETRY_CREATE_TIMEOUT",
    "DEFAULT_RETRY_LOCKED_TIMEOUT",
    "DEFAULT_RETRY_UNDECIDED_TIMEOUT",
    "KEEP",
    "LONGEST_LIFETIME",
    "LOOPBACK",
    "MAX_RESPONSE_KILOBYTES",
    "PAIRING_CONNECTION_TIMEOUT",
    "ROOT",
    "SHORTEST_LIFETIME",
    "Access",
    "AmbiguousName",
    "Attachment",
    "AuthorityUndecided",
    "CreateUncertain",
    "Credentials",
    "DatabaseLocked",
    "Dial",
    "Entry",
    "Exchange",
    "Field",
    "Fields",
    "GateBusy",
    "GateClient",
    "GateError",
    "GateUnavailable",
    "Given",
    "Group",
    "Identity",
    "IdentityInUse",
    "IncompatibleGate",
    "Keep",
    "KeyPassword",
    "MalformedToken",
    "NewField",
    "NoAttachment",
    "NoField",
    "NoIcon",
    "NotAdmitted",
    "NotPaired",
    "OnWait",
    "Pairing",
    "PairingError",
    "PairingRefused",
    "PairingUnanswered",
    "PreconditionFailed",
    "Prepared",
    "ProofRefused",
    "ProtocolError",
    "Renewal",
    "RenewalError",
    "RenewalRefused",
    "RenewalRefusedForever",
    "RenewalRefusedThisSession",
    "RenewalTooEarly",
    "RenewalUnanswered",
    "RouteRefused",
    "Status",
    "StorageError",
    "StoreFrozen",
    "StoreLost",
    "StoreOutdated",
    "StoreSplit",
    "StoreStopped",
    "TransportError",
    "Unresolved",
    "UuidTaken",
    "Withheld",
    "default_directory",
    "entry_uuid",
    "exclusive",
    "forget",
    "load",
    "new_create_key",
    "pair",
    "prepare",
    "save",
]

#: The port the gate listens on unless its operator chose another, the plugin's own
#: `GateOptions.DefaultPort`, so that pairing with a KeePass nobody reconfigured names none.
DEFAULT_PORT = 51776


# Python's names for what an `on_wait` must not hand back: cspell:ignore awaitable coroutine
def pair(
    invitation: str,
    name: str,
    *,
    port: int = DEFAULT_PORT,
    profiles: list[str] | None = None,
    directory: Path | None = None,
    profile: str = "default",
    # Not `DEFAULT_CONNECTION_TIMEOUT`. This is one of the two exchanges that wait on a person, and
    # the gate keeps everything before its save begins inside its own six minutes, by shortening a
    # dialog that comes up late; the save itself is waited for with no deadline on the gate's side,
    # which a longer timeout here covers. Hanging up first cancels
    # nothing: the invitation is spent and the record is written and saved anyway, and only the
    # answer is lost.
    connection_timeout: float = PAIRING_CONNECTION_TIMEOUT,
    host: str = LOOPBACK,
    dial: Dial = create_connection,
    retry_busy_timeout: float | None = DEFAULT_RETRY_BUSY_TIMEOUT,
    retry_locked_timeout: float | None = DEFAULT_RETRY_LOCKED_TIMEOUT,
    retry_undecided_timeout: float | None = DEFAULT_RETRY_UNDECIDED_TIMEOUT,
    allow_shared_directory: bool = False,
    lifetime: timedelta | None = None,
    key_password: KeyPassword | None = None,
    on_wait: OnWait | None = None,
) -> Credentials:
    """Pair with a KeePass and keep what it hands over.

    Blocks while the operator reads the dialog, which is the slow half and is meant to be. The
    credentials returned name the profiles that were actually approved, which are not always those
    asked for: the dialog can take any of them away.

    **`lifetime` is how long the certificate is asked to last**, a `timedelta` of whole days from
    `SHORTEST_LIFETIME` to `LONGEST_LIFETIME`, and the operator picks the lifetime it gets:
    `expires` on the credentials returned shows it. Leaving it out asks for nothing, and the dialog
    offers a year.

    **An approval the gate holds is asked for again by itself.** When the operator approves and
    KeePass is too busy to write it, the gate keeps the approval and answers `GateBusy` with
    `held_until`, and this starts the exchange again, every `Retry-After`, until the approval is
    written, that moment passes or KeePass locks, without spending the busy budget and within the
    six minutes the gate gives a pairing. The same name, profiles and lifetime are what make it the
    same request.

    **`on_wait` is called before each wait the pairing makes**, as `on_wait(error, delay)`, with
    `error`, the refusal, and `delay`, the seconds about to be waited: every exchange started
    again on a budget, and every wait on an approval the gate holds. A callback that returns
    changes nothing about the wait, unless it hands back a coroutine, a generator, an async
    generator or another awaitable. A callback that raises ends the pairing, and what it raised
    reaches the caller in place of the wait, with nothing kept, as after any pairing that does
    not complete: a `503` is answered before the invitation is spent, so the invitation is still
    good. A callback that raises while the gate holds an approval stops this call from asking for
    it, and the approval is not lost by that: the gate keeps it until `held_until` or until KeePass
    locks, and the same request asked again before then is written without the dialog. `None`, the
    default, calls nothing. An `on_wait` that cannot be called is a `ValueError`, before anything is
    asked or prepared, and so is a coroutine function, a generator function, an async generator
    function, or an object with any of those as its `__call__`, which the pairing would call and
    never await or iterate. A callable handing back a coroutine, a generator, an async generator or
    another awaitable all the same is a `TypeError` at the wait it was called for, in place of
    that wait, with the refusal as its `__context__`.

    **The exchange is the unit that is retried, not either half of it.** A `503` from the gate on
    this path means the invitation was not spent: `PAIRING.md` §303 refuses before the operator is
    disturbed, and `PairingHandler` answers `500` rather than `503` everywhere after the burn. So
    the whole thing can be started again, which is what "the invitee can simply ask again" in
    §303 means, and what this loop does. It does not send either message twice: a new exchange is a
    new hello, a new nonce and a new challenge.

    **The directory for the identity is settled before anything is asked.** The gate spends the
    invitation and saves the admission record before it answers, so a directory that turns out to be
    a file or to refuse writes, found only then, loses an identity that cannot be asked for again.
    `prepare` finds it out first, when a refusal has cost nothing, and holds the four files open
    across every attempt, so the write goes through handles already granted; a pairing that does not
    complete takes away again whatever files opening created. `allow_shared_directory` is passed to
    it, and accepts a directory other accounts can reach; see `prepare`. The directory is held for
    the whole pairing, so another operation on it raises `IdentityInUse`, `exclusive`. A write that
    fails all the same is a `StorageError` naming the certificate the gate admits, and an identity
    there before is written back, or named as well where that fails too. An interrupt in the middle
    of the write is raised as it came, once the identity there before is written back.

    **An identity already there is written over once the operator approves**, and with it the only
    key of its certificate, which the gate may still admit. `load` tells whether there is one, and
    its `admission_key` is what the operator finds that certificate by.

    **`key_password` stores the client's key encrypted under it**: the password, as text or
    bytes, or a callable returning it, which is asked once and before the hello, since a password
    that cannot be had after the invitation is spent loses an identity nobody can ask for again.
    It protects a copy of the directory taken elsewhere, a backup or a disk image, and does nothing
    against a process running as the same user.

    `dial` makes each connection, as on `GateClient`, both halves of every exchange alike.
    """
    # Refused before `prepare`, which opens files, and before anything is asked of the gate: a
    # setting that could not work, a profile that is not one directory's name, each budget and
    # `on_wait`, which `Retry` holds to the same rule, and a key password that is none.
    port_number(port)
    connection_limit(connection_timeout)
    dial_limit(dial)
    host_limit(host, dial)
    if lifetime is not None:
        lifetime_text(lifetime)
    where = directory or default_directory(profile)
    # An approval the gate holds is asked for again until it stops being held, whatever the busy
    # budget is, within the six minutes the gate gave the request: not asking loses it.
    retry = Retry(
        busy=retry_busy_timeout,
        locked=retry_locked_timeout,
        undecided=retry_undecided_timeout,
        held=PAIRING_CONNECTION_TIMEOUT,
        on_wait=on_wait,
    )
    refuse_unusable(invitation, name, profiles or [])
    key_password_limit(key_password)

    with prepare(where, allow_shared_directory=allow_shared_directory) as prepared:
        replaced, before = stored_key(where), _whole(where)
        # Last, once nothing else can be refused before the hello, the directory among them,
        # because a callable may be asking a person.
        password = None if key_password is None else key_secret(key_password)

        while True:
            # Built without the budgets, deliberately. `hello` would otherwise wait one out on its
            # own and this loop would wait the same one out again, so a caller's thirty seconds
            # would buy some multiple of thirty seconds that nothing here could name. Without
            # `on_wait` as well, since a `hello` given no budget makes no wait to call it before:
            # `retry` calls it before each wait this loop makes.
            exchange = Pairing(
                port,
                invitation,
                connection_timeout=connection_timeout,
                host=host,
                dial=dial,
            )

            try:
                started = exchange.hello()
                bundle = exchange.request(started, name, profiles or [], lifetime)
            except GateUnavailable as refusal:
                if retry.waited(refusal):
                    continue

                raise

            fresh = contents(port, bundle, password)
            try:
                prepared.write(fresh)
                return load(where)
            except BaseException as error:
                # Ctrl+C between two of the files among them, which is raised as it came.
                whole = prepared._written
                back = False
                if before is not None and not whole:
                    with contextlib.suppress(StorageError):
                        prepared.write(before)
                    back = _whole(where) == before

                if not isinstance(error, StorageError):
                    raise

                raise _unstored(where, fresh, error, replaced, whole=whole, back=back) from error


def _whole(where: Path) -> dict[str, bytes] | None:
    """The four files in a directory, or `None` where they do not load as an identity."""
    with contextlib.suppress(StorageError, OSError):
        load(where)
        return {name: (where / name).read_bytes() for name in FILES}

    return None


def _unstored(
    where: Path,
    fresh: dict[str, bytes],
    error: StorageError,
    replaced: str | None,
    *,
    whole: bool,
    back: bool,
) -> StorageError:
    """The refusal of an identity that would not store, which the gate admits by then.

    `replaced` is the admission key of the identity that was there, which `back` states is in place
    again. Its only key is gone with any of the four files written over otherwise.
    """
    if replaced is None:
        former = ""
    elif back:
        former = f". The identity there before, admission key {replaced}, is in place again"
    else:
        former = (
            f". The identity there before, admission key {replaced}, was written over, and the "
            "gate may still admit it: the operator takes its certificate away on the clients page"
        )
    if whole:
        return StorageError(
            f"the pairing is done and its identity is stored in {where}, and then: {error}. Open "
            f"it to go on, rather than pairing again{former}"
        )

    key = admission_key_of(x509.load_pem_x509_certificate(fresh[IDENTITY_FILE]))
    return StorageError(
        f"the pairing was approved and its identity could not be stored: {error}. The gate admits "
        "the certificate all the same, and the invitation is spent. Have the operator take the "
        "certificate away on the KPG tab's clients page, where the tooltip of its row shows its "
        f"admission key, {key}, and pair again with another invitation{former}"
    )
