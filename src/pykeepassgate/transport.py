"""One TLS connection, one request, then closed. The client half of what the gate serves.

The gate answers one request per connection and never offers keep-alive, so this does not pretend
otherwise: a connection is opened, a request is written, an answer is read to the end, and the
socket is closed. That is also why the name is rebuilt every time.

**The HTTP is written out here rather than handed to a library.** The name in the ClientHello
rotates per connection and is not a host name anybody resolves, so the connection has to be made to
an address and the name given separately. `http.client` derives the name it sends from the host it
dials, which is exactly the coupling this protocol breaks. A status line, a header block and the
framing of a body are left to write.

**The server certificate is exposed before the body is written.** During pairing the request body
carries a proof over ``tls-server-end-point``, which is a hash of the certificate the server is
serving with. So the handshake has to have happened, and its certificate has to be readable, while
the body is still being built.

**One identity is refused before a request reaches it.** A locked database answers with a responder
certificate, and `CA.md` §208 marks that certificate so a client can refuse to send real requests
over it. Refusing has to happen before the write rather than after the answer, because a request
body carries whatever it was going to store.
"""

from __future__ import annotations

import contextlib
import enum
import functools
import inspect
import json
import math
import socket
import ssl
import string
import time
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from dataclasses import dataclass, field
from datetime import UTC, datetime
from pathlib import Path
from typing import Any

from cryptography import x509

from .errors import (
    AuthorityUndecided,
    CreateUncertain,
    DatabaseLocked,
    GateBusy,
    GateUnavailable,
    ProtocolError,
    StorageError,
    StoreFrozen,
    StoreLost,
    StoreOutdated,
    StoreSplit,
    StoreStopped,
    TransportError,
)

#: The address the gate binds to, and therefore the address a client dials unless it is told
#: otherwise. Reaching a gate from another machine is a tunnel's job, and a tunnel puts its own end
#: somewhere: that is the only reason `connect` takes a host at all, and the reason the default is
#: this one.
LOOPBACK = "127.0.0.1"

#: The most a read takes of its answer before giving up on it, in kilobytes of 1024 bytes, unless
#: `max_response_kilobytes` sets another limit, on the read itself or on the client for every read
#: it makes. Without a limit, an answer could make this client hold any amount of memory. An answer
#: that grows with what a database holds can outgrow it. That is a listing of groups or of entries,
#: served whole however large the database (`API.md` §407), and the read of an entry or of a single
#: field and the listing of an entry's fields, held to no size (`API.md` §412): a write through the
#: gate is held to 65536 characters in a value but to no number of values, and KeePass itself is
#: held to neither. The read of an attachment can outgrow it as well. The gate hands out an
#: attachment at any size (`API.md` §412). A write through it takes at most 512 KiB of an attachment
#: (`VaultHandlers.MaxAttachmentBytes`), and KeePass itself is held to no such size. An attachment
#: arrives as base64 inside a JSON answer, four thirds of its size, so an attachment of 3 MiB or
#: more is past the default. An answer that outgrows the limit fails whole rather than being
#: truncated, and this client holds a whole answer in memory, an attachment's included. So a caller
#: whose database is large enough gets a setting to raise, for the read that needs it, rather than a
#: number to patch.
MAX_RESPONSE_KILOBYTES = 4096

#: The most that is taken of an answer whose shape bounds it, in the same kilobytes, whatever any
#: setting holds: a pairing's and a renewal's, the status, the identity, what a client may do at a
#: node, the answer to a write and to a revocation. None of them grows with what the database holds,
#: so no caller has a reason to raise the limit for them, and a setting lowered for a read must not
#: be what stops a client pairing or renewing: a renewal's answer carries a certificate, a key and a
#: name for every profile approved, which is over the smallest limit a read can be given. Held to a
#: limit all the same, because during pairing this client has no anchor yet and whatever answers the
#: port chooses how much to send. Each of them is asked through the method for it: what
#: `GateClient.get` and `GateClient.send` ask is under the caller's setting whichever route it is,
#: since neither can know what a route answers with.
BOUNDED_RESPONSE_KILOBYTES = 4096

#: The claim that marks the certificate a locked database answers with, and the only thing that
#: tells such a certificate apart: `AuthorityIssuer.ResponderClaim` on the plugin's side, written
#: into the subject alternative name as a URI. A responder is minted at unlock and again at the lock
#: it answers, and held only in memory, and it can answer nothing but that the database is locked,
#: so a request is never sent over one.
RESPONDER_CLAIM = "kpg://host/responder"

#: The longest any one wait on the socket may last, in seconds: the dial, the handshake, and each
#: read of the answer, each on its own. A pairing and a renewal's request have the next constant
#: instead. So this one ends a wait on a peer that has stopped sending, and not a connection to a
#: peer that goes on sending, however slowly; a caller that needs a bound on a whole call bounds the
#: call itself. Waiting out a refusal is no part of it: the three budgets below are for that.
DEFAULT_CONNECTION_TIMEOUT = 120.0

#: The timeout the socket gets instead for the two exchanges that wait on a person, a pairing and a
#: renewal, and the least a renewal waits whatever the client was given. It has to outlast the
#: plugin's own budget, `GateOptions.PairingBudget`, six minutes for both, which runs until the
#: record is handed to the gate's writer: the gate gives a dialog that comes up late, behind another
#: pairing or renewal or a busy KeePass, only what is left of those six minutes once
#: `PairingOptions.AfterTheDialog` is set aside, the writer's lock and turn among it, so everything
#: ahead of the save ends inside them. This is the same six. The gate drops its deadline where the
#: record is handed to its writer and holds the connection through a save that no number bounds, so
#: a client that expects a slow save, of a large database or a database on slow storage, is given a
#: longer `connection_timeout`, which is kept. Hanging up early cancels nothing: the record is
#: written and saved regardless, an invitation spent with it, and only the answer is lost, leaving a
#: record for a certificate nobody holds.
PAIRING_CONNECTION_TIMEOUT = 360.0

#: The longest a read or a handshake waits on the socket at a stretch, in seconds, so that a Ctrl+C
#: is acted on within that long. Windows wakes no wait on a socket for a console's Ctrl+C: Python
#: notes the interrupt and acts on it once the wait returns, and the wait `pair` and `renew` spend
#: on the operator returned only with the operator's answer, which the interrupt then threw away
#: along with the identity the gate had just admitted. So each waits out its timeout in stretches
#: of this length, and anything arriving ends the stretch it arrives in.
_LONGEST_UNINTERRUPTED = 0.5

#: The budget for waiting out a `503 busy`, in seconds, or `None` for not waiting at all, which is
#: what a client does unless it is told otherwise: the refusal is raised, and the caller decides
#: what to do about it. There is one budget for each refusal this client waits out, because the
#: three end differently and an agent willing to wait out one is not necessarily willing to wait out
#: another, which one number could not express. Busy is KeePass in the middle of something of its
#: own: an operation ends by itself, while a dialog holding what the write touches ends when the
#: operator closes it.
DEFAULT_RETRY_BUSY_TIMEOUT: float | None = None

#: The same for a `503 locked`. A locked KeePass waits for a person to come back to their desk, and
#: a lock can arrive on its own from an idle timeout, a minimize, a Windows lock or a suspend, so it
#: can last an hour as easily as a minute.
DEFAULT_RETRY_LOCKED_TIMEOUT: float | None = None

#: The same for a `503 undecided`: a database holding two authorities that nobody has chosen
#: between yet. It is rare, it lasts until somebody chooses at KeePass, and it can end with the
#: authority this client belongs to not kept, which no amount of waiting mends. Any other `503` is
#: waited out by none of the three.
DEFAULT_RETRY_UNDECIDED_TIMEOUT: float | None = None

#: The time during which `create_entry` sends a create again whose answer was lost, in seconds from
#: the first failure that may have reached the gate, or `None` for not sending it again at all.
#: **Read off a clock, unlike the three above**, because what it bounds is how long a caller is left
#: not knowing: no try starts once it has passed and no wait runs past it, a try's own `503` waits
#: included. A try already under way when it runs out is bounded by its connection timeouts alone,
#: so the most the call spends after that first failure is this budget and the connection timeouts
#: of a single try. **The one budget that waits unless told otherwise**, and the reasons are the
#: reverse of theirs. A `503` is the gate having done nothing, so raising it at once leaves a caller
#: knowing where it stands; a create whose connection failed once its request may have reached the
#: gate leaves the caller not knowing whether the entry was made, which is the worst of the answers
#: to hand back. Sending the create again is safe, which no other write is: every try carries the
#: same create key, so the entry is made once whichever try lands, and a try after a try that landed
#: is told so. A fault that breaks an answer and then mends by itself mends within seconds to tens
#: of seconds: a tunnel that reconnects, a gate already serving as many connections as it takes, a
#: save that outlasted the socket's timeout and still holds the database's turn. Thirty seconds at
#: the two seconds between tries covers fifteen after the first where each fails at once, and a
#: KeePass that exits or a database that stays locked costs that and no more before
#: `CreateUncertain` explains how to settle the create.
DEFAULT_RETRY_CREATE_TIMEOUT: float | None = 30.0

#: The seconds to wait when the gate refused without giving a time to come back. The gate sends
#: `Retry-After: 2` on every `503`, so what is left is a refusal that reached no response at all (a
#: responder certificate is refused before a request is sent), or a header in the date form, which
#: this does not read because a date carries a clock the two sides have to agree about. Not retrying
#: in those cases would make a budget silently do nothing, which is the failure a caller cannot see;
#: waiting the two seconds the gate asks for everywhere else does what they asked for.
FALLBACK_RETRY_AFTER = 2.0


def response_limit(max_response_kilobytes: int) -> int:
    """Refuse a limit on an answer that no answer fits under, and hand back a limit that will do.

    In kilobytes of 1024 bytes, and at least 1, which is room for every refusal the gate sends:
    the largest was measured at 270 bytes on the wire, `FINDINGS.md` section 16, and the
    plugin's `HttpResponseTests` holds the largest of each kind to this kilobyte, so that a read
    given the smallest limit still reads a `503` as what it is and waits it out. Refused where
    it is given rather than where it is first used, so a client built with nothing to read into,
    or a read given nothing to read into, is refused before anything is dialed.
    """
    # A whole number, as the command line takes one: NaN compares false with every length, so a
    # limit of NaN would bound nothing, and `True` is a limit of 1 kilobyte nobody meant.
    if (
        isinstance(max_response_kilobytes, bool)
        or not isinstance(max_response_kilobytes, int)
        or max_response_kilobytes < 1
    ):
        raise ValueError(
            "max_response_kilobytes is a whole number of kilobytes, 1 or more, not "
            f"{max_response_kilobytes!r}"
        )

    return max_response_kilobytes


def port_number(port: int) -> int:
    """Refuse a port TCP does not have, and hand back one it does.

    Refused where it is given, as a limit is, rather than by `socket`, which raises `OverflowError`
    for it from inside a call: not a `GateError`, so a caller promised one root misses it, and the
    command line would print a traceback where it documents an exit code.
    """
    if isinstance(port, bool) or not isinstance(port, int) or not 0 < port <= 65535:
        raise ValueError(f"port is a whole number from 1 to 65535, not {port!r}")

    return port


#: The longest socket timeout every platform takes, in whole seconds, close to 25 days: a socket
#: holds it as a 32 bit count of milliseconds.
LONGEST_CONNECTION_TIMEOUT = 2147483


def connection_limit(connection_timeout: float) -> float:
    """Refuse a socket timeout that cannot bound a wait, and hand back one that can.

    Zero makes the socket non-blocking, so the dial fails at once and reads as nothing listening,
    and a negative number, NaN, infinity or a number over the longest leaves `socket` as
    `ValueError` or `OverflowError`, from deep inside a call rather than where it was given.
    """
    if not _finite(connection_timeout) or not 0 < connection_timeout <= LONGEST_CONNECTION_TIMEOUT:
        raise ValueError(
            "connection_timeout is a number of seconds above zero and at most "
            f"{LONGEST_CONNECTION_TIMEOUT}, not {connection_timeout!r}"
        )

    return connection_timeout


def retry_limit(name: str, seconds: float | None) -> float | None:
    """Refuse a retry budget that cannot be spent, and hand back one that can.

    `None` is no retry at all, and zero is a budget that waits for nothing. NaN compares false
    with every delay, so a budget of NaN is never spent and a refusal is asked again forever, and
    a negative one or infinity reads as a decision it is not.
    """
    if seconds is not None and (not _finite(seconds) or seconds < 0):
        raise ValueError(
            f"{name} is None or a finite number of seconds from zero, not {seconds!r}"
        )

    return seconds


def _finite(value: object) -> bool:
    """Whether this is a number of seconds at all: finite, and not `True` or `False`."""
    return isinstance(value, int | float) and not isinstance(value, bool) and math.isfinite(value)


#: The forms a password for this client's key may be given in: the password, as text or as bytes, or
#: something that returns one when it is needed, which is only when the key stored turns out to be
#: encrypted. Text is encoded as UTF-8, which is what `ssl` does with a text password too.
KeyPassword = str | bytes | Callable[[], str | bytes]

#: The longest password a key can be stored and opened under, in bytes, text counted as UTF-8:
#: `cryptography` refuses a longer one when it encrypts the key, and the password callback of
#: `ssl` reads one no longer than this when it opens it. Refused where it is given, so a pairing
#: whose key could never be stored is refused before its invitation is spent.
LONGEST_KEY_PASSWORD = 1023


class _NoKeyPassword(LookupError):
    """A key that needs a password, and nobody gave one: `paired_context` names the file."""


def key_password_limit(key_password: KeyPassword | None) -> KeyPassword | None:
    """Refuse a key password that could not be one, and hand back one that could.

    Refused where it is given, as every other setting is. A callable is not called here: it is
    asked only once a key turns out to need it, and what it returns is held to the same rule then.
    The value itself is never put in the message, because it is a password.
    """
    if key_password is None or callable(key_password):
        return key_password

    if isinstance(key_password, str | bytes) and key_password:
        _encoded(key_password)
        return key_password

    kind = type(key_password).__name__
    given = (
        f"an empty {kind}"
        if isinstance(key_password, str | bytes)
        else f"an object of type {kind}"
    )
    raise ValueError(
        f"key_password is a password, as text or bytes, or a callable returning one, not {given}"
    )


def key_secret(key_password: KeyPassword | None) -> bytes:
    """The password itself, asked of a callable if that is what was given, as bytes.

    A password a callable returns is held to the same rules as a password given directly, and
    refused the same way, without the value in the message.
    """
    if key_password is None:
        raise _NoKeyPassword

    given = key_password() if callable(key_password) else key_password
    if not isinstance(given, str | bytes) or not given:
        raise ValueError("key_password gave no password: it is text or bytes, and not empty")

    return _encoded(given)


def _encoded(password: str | bytes) -> bytes:
    """A password as the bytes a key is encrypted under, or a refusal that does not repeat it.

    Text that UTF-8 cannot encode, such as the lone surrogate Python leaves in text decoded from a
    file name or an environment variable that was not UTF-8, is refused here rather than by
    `str.encode`, whose message quotes the character and where it is.
    """
    try:
        encoded = password.encode("utf-8") if isinstance(password, str) else password
    except UnicodeEncodeError:
        raise ValueError("key_password is text that UTF-8 cannot encode") from None

    if len(encoded) > LONGEST_KEY_PASSWORD:
        raise ValueError(
            f"key_password is at most {LONGEST_KEY_PASSWORD} bytes, text counted as UTF-8, "
            f"and the one given is {len(encoded)}"
        )

    return encoded


def pause(seconds: float) -> None:
    """Wait between a refusal and the attempt that follows it."""
    time.sleep(seconds)


def now() -> datetime:
    """The moment, in UTC, that a `heldUntil` and a certificate's expiry are compared with.

    This machine's clock, read here for every comparison of either, so that a test can set it
    ahead of the gate's.
    """
    return datetime.now(UTC)


def clock() -> float:
    """Seconds on a clock that only goes forward, which a create's deadline is read off."""
    return time.monotonic()


#: The callable that makes the connection a request goes over: given the host, the port and the
#: timeout, it returns a connected socket, over which TLS and everything else is layered unchanged.
#: A program that reaches a gate through something of its own gives one: a relay bridging a socket
#: pair to its standard input and output, a socket the process that started it handed over, a proxy.
Dial = Callable[[str, int, float], socket.socket]


def create_connection(host: str, port: int, timeout: float) -> socket.socket:
    """The `dial` a client has unless it is given another: TCP, as `socket` connects."""
    return socket.create_connection((host, port), timeout=timeout)


def pinned_context(context: ssl.SSLContext) -> ssl.SSLContext:
    """Refuse a context offering anything but TLS 1.3, and hand back one that offers only that.

    Every context this client makes is pinned so already. This is what keeps one made some other way
    from reaching the socket, where it would offer a version the gate never speaks to whatever
    answers on the port.
    """
    if (
        context.minimum_version != ssl.TLSVersion.TLSv1_3
        or context.maximum_version != ssl.TLSVersion.TLSv1_3
    ):
        raise ValueError(
            "context offers TLS 1.3 alone, as the gate speaks no other version, and this "
            f"one offers {context.minimum_version.name} to {context.maximum_version.name}"
        )

    return context


def dial_limit(dial: Dial) -> Dial:
    """Refuse a `dial` that could not be called, where it is given, and hand back one that could."""
    if not callable(dial):
        raise ValueError(
            "dial is a callable taking the host, the port and the timeout and returning a "
            f"connected socket, not an object of type {type(dial).__name__}"
        )

    return dial


# Python's names for what an `on_wait` must not hand back, and the `inspect` calls and states
# that tell them apart: cspell:ignore aclose awaitable coroutine CORO getcoroutinestate
# cspell:ignore getgeneratorstate isasyncgen isasyncgenfunction isawaitable iscoroutine
# cspell:ignore iscoroutinefunction isgenerator isgeneratorfunction qualname

#: The callback a client calls before each wait it makes on a refusal, as `on_wait(error, delay)`.
#: `error` is the refusal, a `GateBusy`, a `DatabaseLocked` or an `AuthorityUndecided`: raised by a
#: `503`, or, for a `DatabaseLocked`, read before anything is sent off the certificate only a locked
#: database answers the handshake with. **Or, before `create_entry` sends a create again, the
#: `CreateUncertain` it would raise if it stopped there**, carrying the create key and the
#: identifier, with the failure that lost the answer as its cause. `delay` is the seconds it is
#: about to wait. **Every wait, and only a wait**: a refusal no budget allows is raised without a
#: call, so a program that logs here logs what the client does rather than what the gate answered.
#: **It should return promptly**: the time it takes counts toward no budget but a create's deadline,
#: which is read off a clock, and an approval the gate holds can run out while it runs. Its result
#: is not used, so a callable returning something else is taken as well, **unless it hands back a
#: coroutine, a generator, an async generator or another awaitable**: that is a `TypeError` in place
#: of the wait, with the refusal as its `__context__`, since the client neither awaits nor iterates
#: it. **It may make no request on the client it was given to**, which would call it again before
#: anything is charged or slept. **An exception it raises ends the waiting**: the exception reaches
#: the caller in place of the wait, nothing is slept and nothing more is asked, which is how a
#: program turns "about to wait" into a timeout or an exit code of its own. An exception it raises
#: directly has the refusal as its `__context__`, unless it is the refusal itself; an exception
#: raised inside an `except` of the callback's own has the exception that `except` caught instead,
#: with the refusal further down the chain. The refusal raised again keeps the traceback it came
#: with, without the callback's frame or the frames between the callback and the wait, which each
#: hold it and would otherwise stay alive with it until the cyclic collector ran, and a traceback
#: the callback gives it, as `error.with_traceback(tb)` does, is not kept either. **Inside a create
#: that may have reached the gate**, what it raises ends the call too, and is never taken for a
#: failure of the gate's and sent again, and a `CreateUncertain` carrying the create key and the
#: identifier is in its chain all the same: the refusal it was handed, where that is the
#: `CreateUncertain`, and otherwise in the refusal's place, with the refusal as its `__cause__`. A
#: callback that raises the refusal it was handed ends such a call with that `CreateUncertain`. Only
#: an `Exception` is treated so: Ctrl+C and `sys.exit` go through as they are.
OnWait = Callable[[GateUnavailable | CreateUncertain, float], object]


def _kind(function: object) -> str | None:
    """The kind of function this is, where calling it runs none of its body, or `None`."""
    if inspect.iscoroutinefunction(function):
        return "a coroutine function"
    if inspect.isasyncgenfunction(function):
        return "an async generator function"
    if inspect.isgeneratorfunction(function):
        return "a generator function"
    return None


def _deferred(on_wait: object) -> str | None:
    """The kind of callable this is, if a call runs nothing until its result is awaited or iterated.

    Looked through a `functools.partial` to what it calls, and at that and at its class's
    `__call__`, which is what calling an object runs: read off the class as it is written, so a
    `staticmethod` or a `classmethod` is looked through to the function inside, as `inspect`
    looks through a bound method. `None` for anything else, whatever calling it does.
    """
    called = _inside(on_wait)
    declared = inspect.getattr_static(type(called), "__call__", None)
    if isinstance(declared, staticmethod | classmethod):
        declared = declared.__func__

    kind = _kind(called)
    if kind is None:
        inside = _kind(declared)
        kind = None if inside is None else f"an object with {inside} as its __call__"
    if kind is not None and called is not on_wait:
        kind = f"a functools.partial of {kind}"
    return kind


def _inside(on_wait: object) -> object:
    """The callable under every `functools.partial` around it, or `on_wait` itself."""
    called = on_wait
    while isinstance(called, functools.partial):
        called = called.func
    return called


def _named(on_wait: object) -> str:
    """The name a refusal gives the callback it was handed: its qualified name, or its type's.

    A `functools.partial` has no name of its own, so it is named by what it calls.
    """
    called = _inside(on_wait)
    name = getattr(called, "__qualname__", None)
    if called is on_wait:
        return name if isinstance(name, str) else f"of type {type(on_wait).__qualname__}"

    inside = name if isinstance(name, str) else f"an object of type {type(called).__qualname__}"
    return f"partial of {inside}"


def on_wait_limit(on_wait: OnWait | None) -> OnWait | None:
    """Refuse an `on_wait` that could not be called, where it is given, or hand it back.

    `None` is no callback at all, which is what every client and every pairing has unless given a
    callback: the waits are made exactly as they were before there was anything to call.

    **A callable whose body runs only once what it hands back is awaited or iterated is refused as
    well**, though `OnWait` admits it, since what it returns is not used: a coroutine function, a
    generator function or an async generator function, a `functools.partial` or a bound method of
    any of them, and an object whose class defines `__call__` as any of them, a `staticmethod` or a
    `classmethod` among them. Called and never awaited or iterated, its body would never run, so it
    would log nothing and could stop nothing, and the waits would go on as though no callback had
    been given. **A callback that cannot be recognized here is found at the call**: a lambda or a
    plain function handing back a coroutine looks like any other function until it is called, so
    `Retry` refuses what it hands back, a coroutine, a generator, an async generator or another
    awaitable, with a `TypeError` in place of the wait.
    """
    if on_wait is None:
        return None

    if not callable(on_wait):
        raise ValueError(
            "on_wait is None or a callable taking the refusal and the seconds about to be "
            f"waited, not an object of type {type(on_wait).__name__}"
        )

    kind = _deferred(on_wait)
    if kind is not None:
        raise ValueError(
            f"on_wait {_named(on_wait)} is {kind}, which this client would call and never await "
            "or iterate, so its body would never run: on_wait must be a callable that does its "
            "work when called"
        )

    return on_wait


def refuse_deferred(result: object) -> None:
    """Refuse a coroutine, a generator, an async generator or another awaitable an `on_wait` gave.

    **Closed first only where nothing of it has run**: a coroutine or a generator that has not
    started, so that no coroutine is left to warn that it was never awaited and neither can be
    started later by whoever holds it, and closing it runs nothing. A coroutine or a generator
    that has started is left as it is, since closing it would run its `finally` in the middle of
    a wait, and what that raised would take the place of the refusal. So is an async generator,
    whose own `aclose` hands back another awaitable, and any other awaitable, a task or a future,
    whose `close`, if it has a `close` at all, could mean anything.
    """
    if inspect.iscoroutine(result):
        if inspect.getcoroutinestate(result) == inspect.CORO_CREATED:
            result.close()
    elif inspect.isgenerator(result):
        if inspect.getgeneratorstate(result) == inspect.GEN_CREATED:
            result.close()
    elif not (inspect.isawaitable(result) or inspect.isasyncgen(result)):
        return

    raise TypeError(
        f"on_wait handed back an object of type {type(result).__name__}, which this client "
        "neither awaits nor iterates: on_wait does its work when called and hands back nothing "
        "to await or iterate"
    )


def host_limit(host: str, dial: Dial = create_connection) -> str:
    """Refuse a host nothing could dial, where it is given, and hand back a host that could be.

    Text and not nothing, whichever `dial` reads it. **For the `dial` a client has unless given
    another, a name `socket` can resolve as well**: it encodes a name as IDNA before it asks for
    an address, which refuses a label over 63 characters, an empty label and a lone surrogate
    with `UnicodeError`, a `ValueError` that is no `GateError` and named nothing, out of the first
    call rather than where the host was given. Whether a name that encodes is a name that resolves
    is the network's answer, a `TransportError` when it is not. A `dial` of the caller's own reads
    the host however it likes, so nothing more is asked of a host given to it.
    """
    if not isinstance(host, str) or not host:
        given = (
            "an empty host" if isinstance(host, str) else f"an object of type {type(host).__name__}"
        )
        raise ValueError(f"host is the name or the address to dial, as text, not {given}")

    if dial is create_connection:
        try:
            host.encode("idna")
        except UnicodeError as error:
            raise ValueError(f"host {host!r} is no name this client can dial: {error}") from None

    return host


class Budget:
    """The time one kind of `503` is worth waiting out, and the part of it that is left.

    **Counted in the delays it spends, not off a clock.** The budget bounds the waiting, which is
    what the caller was asked about; what the attempts themselves take is bounded separately, one
    wait on the socket at a time, by `connection_timeout`. Measuring elapsed time instead would
    mix the two into one number that answers for neither. **A refusal is not always quick**: a
    pairing's or a renewal's `503 busy` comes after the gate waited up to two and a quarter minutes
    for the screen and for KeePass to put the dialog up, both together, and a write's after up to
    fifty seconds for its turn at the database, so a busy budget of ten seconds can hold a pairing
    for six attempts of up to two and a quarter minutes each, the first and five more, with the
    gate's two seconds between each. The budget bounds the pauses between attempts, and the call is
    the caller's to bound.

    A budget of `None` is no retry at all, which is the default for every `503`: the refusal is
    raised exactly as it was before any of this existed. **A create's deadline is the one bound
    read off a clock**, `DEFAULT_RETRY_CREATE_TIMEOUT`, and it bounds these as well, through
    the `until` a wait is given.
    """

    def __init__(self, seconds: float | None = None, name: str = "a retry budget") -> None:
        """Take what a caller is prepared to spend waiting, or `None` for none of it.

        One that could not be spent is refused here, by the name it was given under.
        """
        self._remaining = retry_limit(name, seconds)

    def wait(
        self,
        retry_after: float | None,
        before: Callable[[float], object] | None = None,
        until: float | None = None,
    ) -> bool:
        """Wait out one refusal, and return whether the budget allowed it.

        A delay longer than what is left is not waited out at all: sleeping for less than the gate
        asked for and asking again is a request it has already called too early, so the refusal is
        raised now rather than a shorter wait later. **Nor is a delay that would end past `until`**,
        a moment on `clock`, which is how a create's deadline holds every wait inside its tries,
        and a wait that ends past it all the same, `before` having taken the time, answers
        `False` once it is over, so that nothing is sent after the moment.

        `before` is called with the delay once the budget allows it, and before anything is spent
        or slept, so a `before` that raises leaves the budget as it was and waits nothing.
        """
        if self._remaining is None:
            return False

        # A gate that asks a client to come back immediately has given it nothing to act on: doing
        # so would be a loop at whatever rate the network allows, against something that has just
        # answered that it is busy. The same for a header that is absent, a date, or not a number.
        delay = retry_after if retry_after is not None and retry_after > 0 else FALLBACK_RETRY_AFTER
        if delay > self._remaining or (until is not None and clock() + delay > until):
            return False

        if before is not None:
            before(delay)

        self._remaining -= delay
        pause(delay)
        return until is None or clock() <= until


class Retry:
    """The three budgets, one for each refusal waited out, spent by one exchange only.

    A renewal makes several exchanges, and each has the whole of every budget.

    **And a fourth, for an approval the gate is holding**, which only `pair` and `renew` give.
    A `503 busy` carrying `heldUntil` is an operator's approval KeePass was too busy to write,
    kept for exactly the request that was approved until that moment, so asking again before then
    issues the certificate without the dialog, and not asking loses it. That one is waited out on
    its own budget, the six minutes the gate gave the request, and only while the moment has not
    passed, rather than on the busy budget, which a caller sets for KeePass being busy and which is
    `None` unless they set it.

    **`on_wait` is called before every wait any of the four makes**, the held approval's among them,
    with the refusal and the delay, and before anything is spent or slept. A coroutine, a generator,
    an async generator or another awaitable that it hands back is a `TypeError` in place of the
    wait.

    **`until` is a moment on `clock` that no wait of the four may run past**, `None` for none,
    which `create_entry` sets once a try of a create may have reached the gate, so that its
    deadline holds the waits inside every try after. A wait that `on_wait` carried past it
    answers as a wait its budget refused, so that no request follows it.
    """

    def __init__(
        self,
        busy: float | None = None,
        locked: float | None = None,
        undecided: float | None = None,
        held: float | None = None,
        on_wait: OnWait | None = None,
    ) -> None:
        """Take what each kind of refusal is worth waiting out, and what to call before a wait."""
        self.busy = Budget(busy, "retry_busy_timeout")
        self.locked = Budget(locked, "retry_locked_timeout")
        self.undecided = Budget(undecided, "retry_undecided_timeout")
        self.held = Budget(held, "held")
        self._on_wait = on_wait_limit(on_wait)
        self.until: float | None = None

    def before(
        self, refusal: GateUnavailable | CreateUncertain
    ) -> Callable[[float], object] | None:
        """The function a budget calls with its delay before it waits this refusal out, if any.

        **The result of `on_wait` is looked at**, though otherwise ignored: a coroutine, a
        generator, an async generator or another awaitable is a `TypeError` here, before the budget
        is spent and before anything is slept. Every loop asks while it handles the refusal, so the
        refusal is the `TypeError`'s `__context__`. Asked by `create_entry` as well, with the
        `CreateUncertain` a create would end with, before it sends the create again under its
        deadline.
        """
        on_wait = self._on_wait
        if on_wait is None:
            return None

        def before(delay: float) -> None:
            nonlocal refusal
            came = refusal.__traceback__
            try:
                refuse_deferred(on_wait(refusal, delay))
            except (GateUnavailable, CreateUncertain) as raised:
                if raised is not refusal:
                    raise

                # Handed back, it is raised again with the traceback it came with, which leaves
                # out the frames it was raised through, the callback's own among them. Each holds
                # it, so kept in its traceback they would keep it alive until the cyclic collector
                # ran, and every frame it leads back to with it, a client and what it was sending
                # among them. Emptied here as well, since the waits that called this function stay
                # in that traceback, and hold the function.
                del refusal
                raised.__traceback__ = came
                raise

        return before

    def waited(self, refusal: GateUnavailable) -> bool:
        """Wait this refusal out, if the budget for its word still allows it.

        **The budget is picked by the refusal's class**, so the word is read in one place,
        `unavailable`, and a renewal or a pairing that met a `503` is waited out exactly as a
        read is. A refusal whose word this client does not know has no budget and is never waited
        out: nothing here knows what ends it, and a caller who gave thirty seconds for a busy
        KeePass gave them for that and nothing else.

        The refusal carries the delay the gate asked for, so nothing here has to invent a delay or
        reach for a response that is no longer in hand.
        """
        before = self.before(refusal)
        try:
            if isinstance(refusal, GateBusy) and refusal.held_until is not None:
                delay = (
                    refusal.retry_after
                    if refusal.retry_after is not None and refusal.retry_after > 0
                    else FALLBACK_RETRY_AFTER
                )
                if (refusal.held_until - now()).total_seconds() >= delay and self.held.wait(
                    refusal.retry_after, before, self.until
                ):
                    return True

                budget = self.busy
            elif isinstance(refusal, GateBusy):
                budget = self.busy
            elif isinstance(refusal, DatabaseLocked):
                budget = self.locked
            elif isinstance(refusal, AuthorityUndecided):
                budget = self.undecided
            else:
                return False

            return budget.wait(refusal.retry_after, before, self.until)
        finally:
            # A refusal `on_wait` hands back keeps this frame in its traceback as it leaves, so held
            # here as well, it would keep this frame alive until the cyclic collector ran.
            # codeql[py/unnecessary-delete] a refusal handed back keeps this frame in its traceback
            del refusal


class Keep(enum.Enum):
    """The one value meaning "whatever this client was built with".

    A retry budget of `None` is a decision, do not retry, so "not given" cannot also be `None`.
    An enum member rather than a bare `object()` because it is a type a signature can name and a
    checker can narrow.
    """

    TOKEN = enum.auto()


KEEP = Keep.TOKEN

#: The values a per-call retry budget takes: seconds, `None` for no retry, or `KEEP` for the
#: client's own.
Given = float | None | Keep


def given(value: Given, fallback: float | None) -> float | None:
    """The budget a call asked for, or for `KEEP` the budget of the client it was made on."""
    return fallback if isinstance(value, Keep) else value


@dataclass(frozen=True)
class Response:
    """The answer to one request.

    Printed with its status and its delay and without its body, which is the entry, the field or
    the attachment that was asked for: a repr is what a log line or a traceback carries.
    """

    status: int
    body: str = field(repr=False)

    #: The delay the gate asked for before another try, in seconds, if it gave one. Only a `503`
    #: carries it.
    retry_after: float | None = None

    #: The word a `503` names in `KPG-Unavailable` as well as in its body, or `None` when it named
    #: none there, which is all the answer to a HEAD, having no body, names its refusal by.
    unavailable_word: str | None = None

    #: The `ETag` the gate answered with, quotes and all, or `None` when it sent none. A read about
    #: one group or one entry carries one, to a client holding `read` on it, over what that client
    #: may read, and nothing else does: a write hands back the tag it left in its body, as `etag`.
    etag: str | None = None

    def json(self) -> dict[str, Any]:
        """The body as an object, or a refusal if it is not one.

        A body nested deeper than the decoder's stack allows raises `RecursionError` there, which
        is no `ValueError`, and a hundred thousand bytes of `[` is far under the limit a read takes
        unless given another; it is refused as any other body that will not read, so
        `except GateError` still catches it.
        """
        try:
            parsed = json.loads(self.body)
        except (ValueError, RecursionError) as error:
            raise ProtocolError(
                f"the gate answered {self.status} with something that is not JSON"
            ) from error

        if not isinstance(parsed, dict):
            raise ProtocolError(f"the gate answered {self.status} with JSON that is not an object")

        return parsed

    def error(self) -> str:
        """The one word the gate refuses with, or an empty string if it did not give one."""
        try:
            named = self.json().get("error")
        except ProtocolError:
            return ""

        return named if isinstance(named, str) else ""


def unavailable(reply: Response, *, busy: str, locked: str, undecided: str) -> GateUnavailable:
    """The exception for a `503`, by the gate's word, with the caller's message where it gave one.

    **The word is read here and nowhere else**, for every route, for pairing and for renewal
    alike, so a word the gate learns is one class and one line here rather than a branch on every
    path, and `Retry` picks a budget by the class this hands back. The messages are the caller's,
    because what to do next differs: a busy pairing starts again from a hello, where a busy write
    is asked again as it was.

    **The body's word, or the field's where the body names none**, which is the answer to a
    HEAD: it carries no body, and the gate names the word in `KPG-Unavailable` as well, so a HEAD
    is waited out on the same budgets as its GET. The gate writes both from the one word, so the
    two never disagree, and the body is read first because every answer but a HEAD's has a
    body.

    A word this client does not know, or a `503` that names none, is `GateUnavailable` itself,
    which no budget waits out.
    """
    word = reply.error() or reply.unavailable_word or ""

    if word == DatabaseLocked.word:
        return DatabaseLocked(locked, reply.retry_after)

    if word == GateBusy.word:
        return GateBusy(busy, reply.retry_after, held_until(reply))

    if word == AuthorityUndecided.word:
        return AuthorityUndecided(undecided, reply.retry_after)

    # Each of these ends by an act of the operator's at KeePass, of no length anything here
    # knows, so none has a budget and the message is the class's own wherever it is met.
    for held_back in (StoreLost, StoreSplit, StoreOutdated, StoreStopped, StoreFrozen):
        if word == held_back.word:
            return held_back(retry_after=reply.retry_after)

    said = f"with {word!r}, a word this client does not know" if word else "and named no word"
    return GateUnavailable(
        f"the gate cannot serve this right now: it answered 503 {said}, so nothing here knows "
        "what ends it, and nothing waits it out",
        word,
        reply.retry_after,
    )


def held_until(reply: Response) -> datetime | None:
    """The moment until which the gate holds an approval, from a `503 busy`, in UTC, or `None`.

    The gate writes it as RFC 3339 in UTC to the second, and only on `pairRequest` and
    `renewCertificate`. Anything else in its place is read as no approval held, which is what
    waiting on the busy budget alone assumes: the dialog comes up again on the next try.
    """
    try:
        value = reply.json().get("heldUntil")
    except ProtocolError:
        return None

    if not isinstance(value, str):
        return None

    try:
        return datetime.strptime(value, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=UTC)
    except ValueError:
        return None


def unpaired_context() -> ssl.SSLContext:
    """The context for a client that has no anchor yet, which is every client while it pairs.

    Nothing is verified here and nothing can be: the authority is what pairing is for. The server's
    proof over the certificate in use is what decides, and it is checked after the handshake rather
    than during it. Refusing the certificate here instead would refuse every honest server too.
    """
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    context.check_hostname = False
    context.verify_mode = ssl.CERT_NONE
    return _pin_to_tls13(context)


def paired_context(
    authority: Path, identity: Path, key_password: KeyPassword | None = None
) -> ssl.SSLContext:
    """The context for a client that has been through pairing.

    The authority handed over at pairing is the only anchor loaded, so a certificate that does not
    chain to it fails the handshake rather than being reported afterwards. The plugin asks the same
    question of a client's certificate itself, with no chain engine, `AnchorPin`, `CA.md` §214;
    here OpenSSL asks it, and the trust store holds one certificate and nothing else.

    Host name checking is off because the name rotates by design and is not a name anybody resolves.
    The anchor replaces it: only the authority that issued this client's own certificate can produce
    a host certificate this will accept.

    **Two of the checks `PAIRING.md` §304 lists are OpenSSL's rather than code here.** A context
    built for a client verifies the peer for the purpose of a TLS server, so a certificate of this
    authority's that lacks `serverAuth`, which is what a client of the same authority holds, fails
    the handshake as `CA.md` §215 needs it to; and it holds the certificate to its validity
    dates, which are the one bound on how long a leaked host or responder key is accepted,
    `CA.md` §208. `TestPinning` pins both, since nothing written here would notice either going.

    **A file that will not load is a `StorageError` naming it**, as a `client.json` that will not
    read is. These two are read here and nowhere before, so one cut short by a disk that filled
    during a re-pair, edited, or missing its key reaches `ssl` as an `SSLError`, and a missing one
    as a `FileNotFoundError`: both `OSError`, neither this library's, and a traceback out of every
    command that dials.

    **A key stored under a password is opened with `key_password`**, which `ssl` asks for only
    when the key is encrypted, so a callable is never asked about one that is not. It is always
    handed a callable, because given none it would fall back on OpenSSL's own prompt, which reads
    a terminal from inside a library call: an encrypted key with no `key_password` is a
    `StorageError` naming the file instead, and so is one the password given does not open.
    Whatever the callable raises comes out unchanged, a refusal of its own among it.
    """
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    context.check_hostname = False
    context.verify_mode = ssl.CERT_REQUIRED

    try:
        context.load_verify_locations(cafile=str(authority))
    except OSError as error:
        raise StorageError(
            f"{authority} will not load as the authority this client trusts: {error}"
        ) from error

    asked: list[bool] = []

    def password() -> bytes:
        asked.append(True)
        return key_secret(key_password)

    try:
        context.load_cert_chain(certfile=str(identity), password=password)
    except _NoKeyPassword:
        raise StorageError(
            f"{identity} holds an encrypted key, and no key_password was given to open it"
        ) from None
    except OSError as error:
        if asked:
            raise StorageError(
                f"{identity} holds an encrypted key that the key_password given does not open: "
                f"{error}"
            ) from error

        raise StorageError(
            f"{identity} will not load as this client's certificate and key: {error}"
        ) from error

    return _pin_to_tls13(context)


class Connection:
    """One open connection. Not reusable, because the gate does not reuse them either."""

    def __init__(
        self, wrapped: ssl.SSLSocket, *, max_response_kilobytes: int | None = None
    ) -> None:
        """Take a socket that has already shaken hands, and the limit on the answer read from it.

        Keeps the certificate it was served with, which the proofs are computed over, and reads off
        it whether the identity that answered is a locked database's. The limit on the answer is in
        kilobytes, and a number is the limit of a request under a caller's setting: a read whose
        answer grows with what the database holds, or whatever `GateClient.get` and
        `GateClient.send` ask. `None` is every other exchange, read under
        `BOUNDED_RESPONSE_KILOBYTES`. The connection remembers which of the two it has, because an
        answer over the limit is refused in different words: a setting raises a read's limit, and
        none raises the bounded limit. By keyword only, so a number written for another unit cannot
        arrive by position.
        """
        self._socket = wrapped
        self._bounded = max_response_kilobytes is None
        self._max_response_kilobytes = (
            BOUNDED_RESPONSE_KILOBYTES
            if max_response_kilobytes is None
            else response_limit(max_response_kilobytes)
        )
        der = wrapped.getpeercert(binary_form=True)
        if not der:
            raise TransportError("the server sent no certificate")

        #: Whether a request has begun to be written, after which the gate may have it whole
        #: whatever fails next: a socket's `sendall` that fails part way leaves no account of
        #: how much the peer received. `create_entry` reads it to tell a create that cannot have
        #: been made from a create whose answer was lost.
        self.written = False

        self.server_certificate = der
        self.responder = _responder(der)

    def send(
        self, method: str, path: str, body: str = "", if_match: str | None = None
    ) -> Response:
        """Write one request and read the whole answer, unless a responder answered the handshake.

        Nothing is written to a responder. A locked database answers `503 locked` on every path and
        method, decided before it reads anything, so no request this could carry would be answered;
        and an impostor that came by the responder key while the database was locked reads nothing
        but could answer with a fabricated secret. A client that waited for the answer before
        deciding would already have handed over the request, which on a write is the value being
        stored.

        `if_match` is sent as `If-Match` exactly as given, which is a tag as `etag` holds one,
        several of them with commas between, or `*`.
        """
        if self.responder:
            # No delay is passed on, because there is no response to read it off. A caller waits
            # `FALLBACK_RETRY_AFTER` instead, the number the gate would have sent.
            raise DatabaseLocked(
                "the connection was served with the responder identity, which only a locked "
                "database has, so no request was sent over it"
            )

        _check(method, path)
        check_condition(if_match)
        payload = body.encode("utf-8")
        head = (
            f"{method} {path} HTTP/1.1\r\n"
            # The name this connection was made under, which is what the gate resolved it by. It is
            # sent because HTTP/1.1 requires a `Host`, not because the gate reads it.
            f"Host: {self._socket.server_hostname}\r\n"
            "Content-Type: application/json\r\n"
            + (f"If-Match: {if_match}\r\n" if if_match is not None else "")
            + f"Content-Length: {len(payload)}\r\n"
            "\r\n"
        )

        self.written = True
        try:
            self._socket.sendall(head.encode("ascii") + payload)
            raw = self._read_all()
        except (OSError, ssl.SSLError) as error:
            raise TransportError(f"the connection failed: {error}") from error

        return _parse(raw, bodiless=method == "HEAD")

    def close(self) -> None:
        """Close the socket, whatever state it is in."""
        # Suppressed: a socket that is already broken is what this method is for.
        with contextlib.suppress(OSError):
            self._socket.close()

    def _read_all(self) -> bytes:
        """Read until the answer is whole by its own framing, whenever the peer closes.

        An answer is framed by a `Content-Length` or in chunks, and this takes either: it returns
        once the length is met or the last chunk is complete. Reading to the close instead gives
        the right answer only for an answer that completed. An answer cut short reads as a
        complete answer, and a peer that frames correctly and does not close costs the whole
        timeout and then has its answer thrown away. Neither peer has to be the gate, because
        during pairing this client has no anchor and verifies nothing.

        **A body in chunks is walked as it arrives**, by the walker `_parse` decodes it with, so
        the read and the parse cannot disagree about where an answer ends. The walker remembers
        where it stopped, so each byte of the body is examined once however the reads fall, and
        a body that breaks the grammar is refused at the byte that breaks it rather than read on
        to the limit or to the timeout.
        """
        buffer = bytearray()
        most = self._max_response_kilobytes * 1024
        declared: int | None = None
        chunks: _ChunkedBody | None = None
        body_at = -1

        while True:
            received = self._receive()
            if not received:
                # Nothing framed the answer, or the peer stopped early. `_parse` tells which.
                return bytes(buffer)

            buffer += received

            # Checked after the append rather than before it. Before, the loop enters `recv` with
            # the buffer already at the limit, so a peer feeding it gets one whole read past the
            # number this is here to enforce.
            #
            # A `ProtocolError` rather than a `TransportError`, which reports a connection that
            # failed and invites asking again: this connection worked, and asking again would
            # read the same answer to the same limit, each time costing the gate another listing.
            if len(buffer) > most:
                limit = self._max_response_kilobytes
                unit = "kilobyte" if limit == 1 else "kilobytes"
                if self._bounded:
                    # No setting is named, because none reaches this limit: naming the reads'
                    # setting here would send a caller to an option a pairing does not take.
                    raise ProtocolError(
                        f"the answer is over {limit} {unit}, the limit an answer of its shape "
                        "is held to. No setting raises that limit: this request has an answer "
                        "that does not grow with what the database holds"
                    )

                raise ProtocolError(
                    f"the answer is over {limit} {unit}, the most this client was told to "
                    "take of it. A read takes more when max_response_kilobytes, on the call or "
                    "on the client, or --max-response-kilobytes raises it"
                )

            if body_at < 0:
                blank = buffer.find(b"\r\n\r\n")
                if blank < 0:
                    continue

                body_at = blank + 4
                head = bytes(buffer[:blank]).decode("ascii", "replace")
                if _chunked(head):
                    chunks = _ChunkedBody(body_at)
                else:
                    declared = _declared_length(head)

            if chunks is not None:
                if chunks.walk(buffer):
                    return bytes(buffer)
            elif declared is not None and len(buffer) - body_at >= declared:
                return bytes(buffer)

    def _receive(self) -> bytes:
        """One read of the socket, waited for as `_in_stretches` waits."""
        return _in_stretches(self._socket, lambda: self._socket.recv(65536))


def _in_stretches[T](wrapped: ssl.SSLSocket, step: Callable[[], T]) -> T:
    """One step on the socket, waited for in stretches that a Ctrl+C can end between.

    The timeout is still the step's own, the whole of what the socket was given, so a stretch
    running out is not the step running out. A read or a handshake that ran out of time is taken
    up where it stopped: OpenSSL leaves it wanting more bytes, and a step wanting more is repeated
    rather than abandoned. The socket is left with the timeout it was given.
    """
    whole = wrapped.gettimeout()
    left = math.inf if whole is None else whole
    deadline = time.monotonic() + left
    try:
        while True:
            wrapped.settimeout(min(left, _LONGEST_UNINTERRUPTED))
            try:
                return step()
            except TimeoutError:
                left = deadline - time.monotonic()
                if left <= 0:
                    raise
    finally:
        wrapped.settimeout(whole)


@contextmanager
def connect(
    port: int,
    context: ssl.SSLContext,
    server_name: str,
    host: str = LOOPBACK,
    connection_timeout: float = DEFAULT_CONNECTION_TIMEOUT,
    *,
    max_response_kilobytes: int | None = None,
    dial: Dial = create_connection,
) -> Iterator[Connection]:
    """Open one connection, hand it over, and close it however this ends.

    The socket is whatever `dial` hands back for the host and the port, and every wait on it is
    then bounded by `connection_timeout` whatever made it, so a `dial` that returns a blocking
    socket cannot take away the bound on the handshake and the reads.

    `max_response_kilobytes` is how much of the answer is taken over this connection, given by
    a request under a caller's setting: a read whose answer grows with what the database holds,
    or whatever `GateClient.get` and `GateClient.send` ask. `None` is every other exchange, read
    under `BOUNDED_RESPONSE_KILOBYTES`, which no setting reaches. It and `dial` are given by
    keyword only, so a call that hands a number by position, written for another unit, is
    refused rather than read in kilobytes.
    """
    if max_response_kilobytes is not None:
        response_limit(max_response_kilobytes)

    port_number(port)
    connection_limit(connection_timeout)
    dial_limit(dial)
    host_limit(host, dial)
    pinned_context(context)

    try:
        # Read as anything at all, because a caller's `dial` can hand back anything at all.
        made: object = dial(host, port, connection_timeout)
    except OSError as error:
        raise TransportError(f"nothing is listening on {host}:{port}: {error}") from error

    if not isinstance(made, socket.socket) or made.type != socket.SOCK_STREAM:
        # Closed before it goes, as every failure here closes what it holds: what a `dial` hands
        # back by mistake is likely a wrapper from some other library that owns a descriptor.
        # Anything its own `close` raises is that library's, and the mistake reported is this.
        # A socket that is not a stream socket is the same mistake: TLS refuses a datagram socket
        # with `NotImplementedError`, which is no `GateError` and closes nothing.
        close = getattr(made, "close", None)
        if callable(close):
            with contextlib.suppress(Exception):
                close()

        kind = (
            f"a {made.type.name} socket"
            if isinstance(made, socket.socket)
            else f"an object of type {type(made).__name__}"
        )
        raise TypeError(f"dial returned {kind} rather than a connected stream socket")

    raw = made

    try:
        # A refusal of its own, because a socket a caller's `dial` handed back can already be
        # closed, and setting its timeout then raises a bare `OSError` before any handshake. A
        # socket never connected, or whose peer is already gone, is asked for its peer for the
        # same reason: TLS wraps it without a word, and the certificate is then read off a
        # connection that is not there, as an `OSError` with the socket left open.
        raw.settimeout(connection_timeout)
        raw.getpeername()
    except OSError as error:
        raw.close()
        raise TransportError(f"the socket dial handed back could not be used: {error}") from error

    held = raw
    try:
        # The handshake is a step of its own, so that a Ctrl+C can end the wait for it as well.
        held = wrapped = context.wrap_socket(
            raw, server_hostname=server_name, do_handshake_on_connect=False
        )
        _in_stretches(wrapped, wrapped.do_handshake)
    except BaseException as error:
        held.close()
        if not isinstance(error, OSError):
            raise

        # The reason is the TLS library's, and it stays in the message because the causes want
        # different things done. Against a paired context: a certificate that does not chain to
        # the authority pinned at pairing, which is something other than the gate on the port,
        # since the gate answers a client only under the authority it paired with; one that has
        # expired, which is the certificate a locked database answers with once the lock has
        # outlasted its ninety days, and unlocking mends; or a peer that will not speak TLS 1.3.
        #
        # The gate also drops a connection before any TLS when nothing it serves answers to the
        # name it carries, and that ends the handshake here as an EOF. The client's page
        # lists the causes beside `TransportError`, and what mends each.
        #
        # And it closes a connection it has no room for, while it already serves the 32 it takes
        # at once, `GateOptions.MaxConnections`, which ends the handshake here as a reset:
        # `[WinError 10054]` or `[WinError 10053]` on Windows, and `ECONNRESET` elsewhere. That
        # clears as those connections end, so asking again shortly mends it, and the plugin's log
        # has a line for the refusal.
        #
        # The error a reset carries outside Windows, as POSIX names it: cspell:ignore ECONNRESET
        raise TransportError(f"the handshake failed: {error}") from error

    try:
        connection = Connection(wrapped, max_response_kilobytes=max_response_kilobytes)
    except BaseException:
        # A server that sent no certificate, refused there, still holds the socket.
        wrapped.close()
        raise

    try:
        yield connection
    finally:
        connection.close()


def _responder(der: bytes) -> bool:
    """Whether this certificate is the one a locked database answers with.

    Read off the marker rather than off the subject name, because the subject is a convention and
    `CA.md` §208 asks for something a client can decide on. The marker cannot be put on a
    certificate or taken off one either: what the authority signed is what arrives, and a paired
    client accepts nothing the authority did not sign.

    An encoding this cannot read is not a responder, which is the direction that keeps an honest
    connection working: a certificate the authority issued is one this reads, and on a paired
    connection one it did not issue never gets past the pin. While pairing nothing is pinned, and
    the proofs over the certificate in use decide.
    """
    try:
        certificate = x509.load_der_x509_certificate(der)
        names = certificate.extensions.get_extension_for_class(x509.SubjectAlternativeName)
    # Everything reading a certificate can refuse with: bytes that are not one, no subject
    # alternative name at all, two of them, and a name of a kind this library will not decode.
    except (
        ValueError,
        x509.ExtensionNotFound,
        x509.DuplicateExtension,
        x509.UnsupportedGeneralNameType,
    ):
        return False

    return RESPONDER_CLAIM in names.value.get_values_for_type(x509.UniformResourceIdentifier)


def _pin_to_tls13(context: ssl.SSLContext) -> ssl.SSLContext:
    """Nothing older is offered, so nothing older can be negotiated.

    The gate serves TLS 1.3 only. Pinning both ends of the range rather than the minimum means a
    downgrade is a failed handshake here rather than a connection this client did not intend to
    make.

    **The context pinned is handed back**, and each factory returns it from here, which is what
    puts the pin where CodeQL follows a context from where it is made to the handshake. Set on a
    parameter and handed back by nothing, the pin was out of its sight, and it reported the
    handshake as one that may allow TLS 1.0 and 1.1.
    """
    context.minimum_version = ssl.TLSVersion.TLSv1_3
    context.maximum_version = ssl.TLSVersion.TLSv1_3
    return context


#: The characters RFC 3986's `pchar` allows as they stand: the unreserved characters, the
#: sub-delimiters, `:` and `@`, which is what `PercentEncoding.StandsForItself` takes on the gate's
#: side.
_PATH_CHARACTERS = frozenset(string.ascii_letters + string.digits + "-._~!$&'()*+,;=:@")

#: The digits an escape is written in, either case.
_HEX = frozenset(string.hexdigits)


def _check(method: str, path: str) -> None:
    """Refuse anything that could not be a request line, before it reaches the wire.

    The gate reads a head as US-ASCII and refuses a byte that is not, so a path this client cannot
    spell is refused here rather than sent. Two things go wrong otherwise, and neither is the
    caller's fault to discover on the wire. A carriage return or a newline in a path
    replaces the whole head the gate parses, headers and all, with whatever the caller wrote;
    and a character outside ASCII raises `UnicodeEncodeError` out of `encode`, which is a
    `ValueError` and so is not a `GateError` at all.

    `send` is the documented way to reach a route this client has no method for, so its arguments
    are caller data, and in the threat model a caller can be prompt-injected.

    **A path is held to RFC 3986's grammar**, an absolute path and a query after the first `?`,
    which is what RFC 9112 makes a request target, and which the gate's `PercentEncoding` takes a
    character by: `pchar`, which is the unreserved characters, the sub-delimiters, `:`, `@` and an
    escape of two hex digits, with `/` between segments and `/` and `?` in the query as well. A
    control, `"`, `#`, `<`, `{`, a space and the rest were sent, and came back as the gate's `400`.
    A path the grammar allows and the gate refuses all the same, for an escape standing for a
    control or a segment of `..`, is the gate's to answer.
    """
    if not method.isascii() or not method.isalpha():
        raise ProtocolError(f"that is not a method: {method!r}")

    if not path.startswith("/") or not path.isascii():
        raise ProtocolError(f"that is not a path this client will send: {path!r}")

    absolute, _, query = path.partition("?")
    for part, also in ((absolute, "/"), (query, "/?")):
        position = 0
        while position < len(part):
            character = part[position]
            if character == "%":
                escape = part[position + 1 : position + 3]
                if len(escape) != 2 or any(digit not in _HEX for digit in escape):
                    raise ProtocolError(
                        f"that path holds a % that does not begin an escape: {path!r}"
                    )

                position += 3
                continue

            if character not in _PATH_CHARACTERS and character not in also:
                raise ProtocolError(f"that path holds something a request line cannot: {path!r}")

            position += 1


def check_condition(if_match: str | None) -> None:
    """Refuse an `If-Match` that could not be one header line, before it reaches the wire.

    A carriage return or a line feed in it would end the header and start another, which is the head
    the gate parses replaced with whatever the caller wrote, and a tag is caller data: it is
    whatever came back from somewhere, and in the threat model a caller can be prompt-injected. So
    only what a header value can hold goes, visible ASCII, spaces and tabs, which RFC 9110 allows
    between the tags of a list, and not nothing, since an empty one asks for something no node holds
    and is never what a caller meant.

    **And only what the gate can read as an `If-Match`**: `*`, or a list of tags with commas
    between, each in quotes as `etag` holds it, `VaultPrecondition.Read` on the gate's side. The
    gate answers anything else `412`, the refusal a node that changed gets, so a tag pasted
    without its quotes was refused as a node that moved on, and read again, and sent again the
    same way. For the same reason a list must name a tag the gate compares at all: it compares
    strongly, as RFC 9110 section 13.1.1 asks, so a weak tag, `W/` before it, never matches, and
    the gate hands out none.

    Public because the client asks it before anything is dialed, and the command line before it
    asks for anything at a terminal: `send` asks it again, as the last thing between a caller and
    the wire.
    """
    if if_match is None:
        return

    if not if_match.strip(" \t") or any(
        character != "\t" and not " " <= character <= "~" for character in if_match
    ):
        raise ProtocolError(f"that is not a tag this client will send: {if_match!r}")

    if if_match.strip(" \t") == "*":
        return

    if not _strong_tags(if_match):
        raise ProtocolError(
            f"that is not a tag this client will send: {if_match!r}, since the gate reads a tag "
            "only as `etag` holds it, in quotes, and never matches a weak tag: send it quotes "
            "and all, several with commas between, or `*`"
        )


def _strong_tags(if_match: str) -> list[str]:
    """The tags an `If-Match` list names that the gate compares, or none when it will not read.

    RFC 9110 section 13.1.1's list as the gate reads it, a character at a time, since a comma may
    stand inside a tag: elements with commas between and spaces or tabs around them, an empty
    element allowed, each an `entity-tag`, visible ASCII but a quote between two quotes, with `W/`
    before a weak tag. A weak tag reads and is left out, since it never matches.
    """
    tags: list[str] = []
    at = 0
    while True:
        at = _past_spaces(if_match, at)
        if at == len(if_match):
            return tags

        if if_match[at] == ",":
            at += 1
            continue

        weak = if_match.startswith("W/", at)
        if weak:
            at += 2

        end = if_match.find('"', at + 1)
        if at >= len(if_match) or if_match[at] != '"' or end < 0:
            return []

        if any(not "!" <= character <= "~" for character in if_match[at + 1 : end]):
            return []

        if not weak:
            tags.append(if_match[at : end + 1])

        at = _past_spaces(if_match, end + 1)
        if at < len(if_match) and if_match[at] != ",":
            return []


def _past_spaces(text: str, at: int) -> int:
    """The end of the spaces and tabs from `at`, where the next element of a list starts."""
    while at < len(text) and text[at] in " \t":
        at += 1

    return at


def _values(head: str, wanted: str) -> list[str]:
    """Every value of one header in an answer's head, in order, without the spaces around each.

    One reader for every header this client reads, so that what counts as present, and which of
    several values is taken, cannot come to differ between them. A line that begins with white
    space, or has it before the colon, is refused, as RFC 9112 section 5.1 asks: one reader takes
    such a line for a header and another does not.
    """
    values = []
    for line in head.split("\r\n")[1:]:
        name, colon, value = line.partition(":")
        if line[:1].isspace() or name != name.rstrip():
            raise ProtocolError(
                "a header line of the answer begins with white space or has it before the colon"
            )

        if colon and name.lower() == wanted:
            values.append(value.strip(" \t"))

    return values


def _header(head: str, wanted: str) -> str | None:
    """The first value of one header in an answer's head, without the spaces around it, or `None`.

    Read by `_values`, as every header is. The gate writes each header once.
    """
    values = _values(head, wanted)
    return values[0] if values else None


def _digits(value: str) -> int | None:
    """A number in a status or a header as RFC 9110 writes it, `1*DIGIT`, or `None` otherwise.

    Python's `int` reads more than that: a sign, an underscore between digits, white space around
    them and digits beyond ASCII, so `-5`, `+5` and `1_0` were each read as numbers the grammar
    does not allow, and a negative `Content-Length` counted as already met. More digits than `int`
    reads from text is no number a header means either.
    """
    if not value.isascii() or not value.isdigit():
        return None

    try:
        return int(value)
    except ValueError:
        return None


def _declared_length(head: str) -> int | None:
    """The length the answer gives its body, or `None`, refused where it is named twice."""
    values = _values(head, "content-length")
    if not values:
        return None

    if len(values) > 1:
        raise ProtocolError("the answer names a Content-Length more than once")

    length = _digits(values[0])
    if length is None:
        raise ProtocolError(f"that is not a content length: {values[0]!r}")

    return length


def _chunked(head: str) -> bool:
    """Whether the head frames the answer in chunks, refusing a `Transfer-Encoding` it cannot read.

    The value is `chunked` and nothing else, compared without case, and in ASCII, since the head
    was decoded as ASCII and holds no other letter. A coding ahead of it, as in `gzip, chunked`,
    makes a body this client does not decode, and `identity` is no coding RFC 9112 has.

    **A head that frames an answer twice is refused rather than settled.** RFC 9112 section 6.3
    lets a `Transfer-Encoding` override a `Content-Length` beside it, and a reader that applies
    that order and a reader that does not are what come to disagree about where an answer ends.
    A head naming `Transfer-Encoding` more than once is refused for the same reason, where
    `_header` would have read its first value alone.
    """
    codings = _values(head, "transfer-encoding")
    if not codings:
        return False

    if len(codings) > 1:
        raise ProtocolError("the answer names a Transfer-Encoding more than once")

    if codings[0].lower() != "chunked":
        raise ProtocolError(f"that is not a transfer encoding this client reads: {codings[0]!r}")

    if _values(head, "content-length"):
        raise ProtocolError(
            "the answer names a Transfer-Encoding beside a Content-Length, and this client "
            "reads an answer framed by either alone"
        )

    return True


#: The bytes that end a line, as a walk over a body in chunks meets them.
_CR = 0x0D
_LF = 0x0A

#: The most hex digits a chunk's size is read from. The grammar sets no bound on them, so this
#: does: sixteen digits are what a length of 64 bits takes, and a size line that runs past them
#: is refused where it does rather than read on for its line end.
_MOST_SIZE_DIGITS = 16

#: The value of each hex digit of a chunk's size, by its byte, in either case.
_HEX_VALUES = {ord(digit): int(digit, 16) for digit in string.hexdigits}


class _Stage(enum.Enum):
    """The part that comes next in a body in chunks, all that a walk over it has to remember."""

    #: The hex digits of a chunk's size, or the carriage return that ends them.
    SIZE = enum.auto()

    #: The line feed that ends a size line.
    SIZE_LF = enum.auto()

    #: The bytes of a chunk.
    DATA = enum.auto()

    #: The line end that closes a chunk's bytes, a byte of it at a time.
    DATA_CR = enum.auto()
    DATA_LF = enum.auto()

    #: The line end after the size line of the last chunk, where a trailer would begin if this
    #: client read a trailer.
    LAST_CR = enum.auto()
    LAST_LF = enum.auto()

    #: Nothing: the last chunk is complete, and the answer with it.
    WHOLE = enum.auto()


#: The refusals of a body that breaks the grammar, by where it breaks it: at a size line, after the
#: bytes of a chunk, and after the last chunk. None quotes what stood there, and `_ChunkedBody` has
#: the reason.
_NO_SIZE = (
    f"that is not a chunk size: a size is from 1 to {_MOST_SIZE_DIGITS} hex digits and then a "
    "line end, with nothing else on its line"
)

_NO_CLOSE = "the bytes of a chunk are not followed by the line end that closes the chunk"

_NO_END = (
    "the last chunk is not followed by the line end that ends the answer, and this client "
    "reads no trailer"
)

#: The line ends a walk meets a byte at a time: the byte each stage expects, the stage after it,
#: and what the answer is refused with when some other byte stands there.
_LINE_ENDS = {
    _Stage.DATA_CR: (_CR, _Stage.DATA_LF, _NO_CLOSE),
    _Stage.DATA_LF: (_LF, _Stage.SIZE, _NO_CLOSE),
    _Stage.LAST_CR: (_CR, _Stage.LAST_LF, _NO_END),
    _Stage.LAST_LF: (_LF, _Stage.WHOLE, _NO_END),
}


class _ChunkedBody:
    """A walk over a body framed in chunks, as far as the bytes in hand go.

    RFC 9112 section 7.1, held to less than its grammar allows: a size line of hex digits and
    nothing else, that many bytes, a line end, and after the chunk of no bytes a line end with
    no trailer before it. A chunk extension, a trailer and a bare line feed are each refused,
    and so is what `int` reads besides digits: a sign, a prefix, an underscore, a space around
    them. A reader that takes more than a writer writes is where readers of the same bytes come
    to disagree about where an answer ends, and during pairing the peer is not yet known to be
    the gate.

    **The walker is the same for the read and for the parse.** `_read_all` needs to know when
    the answer is whole and `_parse` needs what the chunks hold, and with a walker each they
    could come to differ on either. It remembers where it stopped and what it expects there, so
    each byte is examined once however the answer is split across reads, and a byte the grammar
    does not allow is refused when it is met rather than once its whole line has arrived.

    **No refusal quotes what it met.** Under a head that names chunks, a body that is not in
    chunks puts its first bytes where a size line belongs, and those bytes are whatever was
    asked for, a password among them. A refusal is what a log line or a traceback carries, so
    it names the rule and leaves the bytes out.
    """

    def __init__(self, at: int, data: bytearray | None = None) -> None:
        """Start where the body starts in the answer, gathering what the chunks hold if asked to.

        `data` is where the bytes of every chunk are appended, in order. Given none, the walk
        only finds where the answer ends, which is all a read needs of it.
        """
        self._at = at
        self._data = data
        self._stage = _Stage.SIZE
        self._digits = 0
        self._size = 0
        self._left = 0

    def walk(self, answer: bytes | bytearray) -> bool:
        """Go on from where the last walk stopped, and tell whether the last chunk is complete.

        `answer` is the answer from its first byte, head and all, as far as it has arrived, and
        the same bytes each time with more after them. A byte after the last chunk is refused
        like any other the grammar does not allow, so a walk that returns true has examined
        everything it was given.
        """
        end = len(answer)
        while self._at < end:
            stage = self._stage
            if stage is _Stage.DATA:
                taken = min(self._left, end - self._at)
                if self._data is not None:
                    self._data += answer[self._at : self._at + taken]

                self._at += taken
                self._left -= taken
                if not self._left:
                    self._stage = _Stage.DATA_CR

                continue

            byte = answer[self._at]
            self._at += 1
            if stage is _Stage.SIZE:
                worth = _HEX_VALUES.get(byte)
                if worth is not None and self._digits < _MOST_SIZE_DIGITS:
                    self._digits += 1
                    self._size = self._size * 16 + worth
                elif byte == _CR and self._digits:
                    self._stage = _Stage.SIZE_LF
                else:
                    raise ProtocolError(_NO_SIZE)
            elif stage is _Stage.SIZE_LF:
                if byte != _LF:
                    raise ProtocolError(_NO_SIZE)

                # A size of zero, however many digits spell it, is the last chunk.
                self._left = self._size
                self._stage = _Stage.DATA if self._size else _Stage.LAST_CR
            elif stage is _Stage.WHOLE:
                raise ProtocolError("the answer goes on after the chunk that ends it")
            else:
                expected, then, refusal = _LINE_ENDS[stage]
                if byte != expected:
                    raise ProtocolError(refusal)

                self._stage = then
                if then is _Stage.SIZE:
                    self._digits = 0
                    self._size = 0

        return self._stage is _Stage.WHOLE

    def stopped(self) -> str:
        """The place where a walk ran out of answer, for the refusal of an answer cut short.

        Worded to follow "the answer stopped", as the refusal of an answer short of its
        `Content-Length` is, and naming how much of a chunk is missing where that is known.
        """
        if self._stage is _Stage.DATA:
            return f"{self._left} bytes short of a chunk of {self._size}"

        if self._stage in {_Stage.DATA_CR, _Stage.DATA_LF}:
            return "before the line end that closes a chunk"

        if self._stage in {_Stage.LAST_CR, _Stage.LAST_LF}:
            return "before the line end that closes its last chunk"

        if self._digits:
            return "inside the size line of a chunk"

        return "before its last chunk"


def _parse(raw: bytes, bodiless: bool = False) -> Response:
    """Read the status line and the body, and nothing else.

    An answer is framed by a `Content-Length` or in chunks, and the body is what follows the
    blank line under either: the bytes as they stand, or what the chunks hold, joined in order
    by the walker `_read_all` found the end of the answer with. The gate writes an answer that
    grows with what the database holds in chunks, as it is sent: each listing, and a read of an
    entry, of a single field or of a single attachment. Every other answer goes out under a
    length.

    **The framing is read rather than assumed.** Believing the close instead makes a truncated
    answer indistinguishable from a complete answer, and an answer whose body never arrived
    would become an empty object. A caller cannot tell that from a gate that answered so.

    **An answer framed by neither is taken for a `HEAD` alone**, `bodiless`: it carries no
    `Content-Length` at all, as RFC 9110 section 9.3.2 permits, and has no body a close could cut
    short. Any other answer states nowhere that it is whole, so it is refused.
    """
    if not raw:
        raise TransportError("the connection was closed without an answer")

    blank = raw.find(b"\r\n\r\n")
    if blank < 0:
        raise ProtocolError("the answer has no header block")

    line = raw[: raw.find(b"\r\n")].decode("ascii", "replace")
    parts = line.split(" ", 2)
    if len(parts) < 2 or not parts[0].startswith("HTTP/"):
        raise ProtocolError(f"that is not a status line: {line!r}")

    # Three digits, RFC 9112 section 4, and nothing `int` would read as a number besides.
    status = _digits(parts[1]) if len(parts[1]) == 3 else None
    if status is None:
        raise ProtocolError(f"that is not a status: {parts[1]!r}")

    head = raw[:blank].decode("ascii", "replace")
    if _chunked(head):
        data = bytearray()
        chunks = _ChunkedBody(blank + 4, data)
        if not chunks.walk(raw):
            raise TransportError(f"the answer stopped {chunks.stopped()}")

        body = bytes(data)
    else:
        body = raw[blank + 4 :]
        declared = _declared_length(head)
        if declared is not None and len(body) < declared:
            raise TransportError(
                f"the answer stopped {declared - len(body)} bytes short of its own content length"
            )

        if declared is None and not bodiless:
            raise ProtocolError("the answer does not state how long it is")

        if declared is not None and len(body) > declared:
            raise ProtocolError("the answer goes on past its own content length")

    # Strictly, because a body decoded leniently hands a value over with U+FFFD where its bytes
    # were, a password among them, as though it were the value stored: wrong data is worse than an
    # error, as `model._content` holds of an attachment. The plugin writes nothing but UTF-8, so
    # only a defect or an unverified peer of a pairing reaches this. Not chained, because what
    # could not be decoded holds the whole body.
    try:
        text = body.decode("utf-8")
    except UnicodeDecodeError:
        raise ProtocolError(f"the gate answered {status} with a body that is not UTF-8") from None

    return Response(
        status=status,
        body=text,
        retry_after=_retry_after(head),
        unavailable_word=_header(head, "kpg-unavailable") or None,
        etag=_etag(head),
    )


def _etag(head: str) -> str | None:
    """The `ETag` the answer carried, or `None` when it carried none.

    Kept as the field value came, quotes and all, because it is opaque and goes back to the gate as
    it is: `If-Match` names a tag the way `ETag` gave it. The spaces around it are dropped. RFC 9110
    section 5.5 makes them no part of a field's value, so nothing of the tag itself is lost. An
    empty value is no tag.
    """
    return _header(head, "etag") or None


def _retry_after(head: str) -> float | None:
    """The delay the gate asked for before another try, if it gave one in seconds.

    RFC 9110 section 10.2.3 allows a date as well, and this reads only the seconds: a date is a
    clock the two sides would have to agree about, which is why the gate sends seconds. A form
    this cannot read is the same as none at all, and `FALLBACK_RETRY_AFTER` answers that, so an
    unreadable header narrows what a client knows rather than stopping it.

    Nothing is trusted beyond the number itself. The wait is bounded by the budget the caller gave,
    so a peer asking for a day gets no more than the caller was prepared to spend. **A number is
    digits and nothing else**, as `_digits` reads a number, and a number of seconds too large for a
    `float` to hold is no delay this reads either: converting such a number raised `OverflowError`,
    which is no `GateError`, from an answer any peer of a pairing could send.
    """
    value = _header(head, "retry-after")
    if value is None:
        return None

    seconds = _digits(value)
    if seconds is None:
        return None

    try:
        return float(seconds)
    except OverflowError:
        return None
