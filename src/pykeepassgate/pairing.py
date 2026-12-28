"""Pairing a stranger as a client: the two connections, and the order that makes it revocable.

The exchange spans two connections because the gate serves one request per connection. The challenge
carries it across: the server issues one against the binding and the nonce of the hello, holds it in
memory, and spends it when the request takes it. So a request has to name a hello that really
happened, on a connection served with the same certificate.

**The client speaks first, and checks second.** Its proof goes out before the server has done
anything, so a captured name replayed at the gate gets no further than a refusal. Only then is the
server's own proof checked, and that check is what tells a client with no anchor yet that it
reached the KeePass whose operator holds the token, rather than whatever accepted the connection.
If it does not recompute, this stops: there is nothing else to go on.

**Nothing here spends the invitation.** A wrong proof, a refused dialog, an unanswered one: the
gate decides what each costs, and this reports it rather than guessing. A refusal spends the
invitation; a timeout does not.
"""

from __future__ import annotations

import base64
import json
from collections.abc import Iterable
from dataclasses import dataclass
from datetime import timedelta
from typing import Any

from . import compatibility, proofs, sni, transport
from . import token as token_text
from .errors import (
    DatabaseLocked,
    GateUnavailable,
    PairingError,
    PairingRefused,
    PairingUnanswered,
    ProofRefused,
    ProtocolError,
    RouteRefused,
)

HELLO_PATH = "/pair/hello"
REQUEST_PATH = "/pair/request"

#: The characters `AuthorityIssuer.IsUsableSubjectName` allows in the name of a client, and
#: `IsUsableProfileName` in the name of a profile: 1 to 64 of them, and for a subject no leading or
#: trailing space. Mirrored here rather than discovered by asking: the gate checks both names before
#: it takes the challenge, so a name it refuses costs only a round trip, and refusing here saves
#: that and names the broken rule. The rule also makes `proofs.asked` unambiguous: neither of its
#: separators can appear inside a part.
SUBJECT_CHARACTERS = frozenset("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._ -")
PROFILE_CHARACTERS = frozenset("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-")
NAME_LENGTH = 64

#: The most profiles one pairing may ask for: the routing document's `maxItems` on `profiles`,
#: which the gate holds a pairing's body to before it takes the challenge, as it does the names.
MAX_PROFILES = 32

#: The shortest and the longest a certificate may be asked to last: `Lifetime.ShortestDays` and
#: `Lifetime.LongestDays` on the plugin's side, in whole days. Mirrored as the name rules are and
#: for the same reason: the gate refuses anything else as `400 malformed` before it takes the
#: challenge, so refusing here saves the round trip and names the rule that was broken.
SHORTEST_LIFETIME = timedelta(days=1)
LONGEST_LIFETIME = timedelta(days=365)

_DAY = timedelta(days=1)


@dataclass(frozen=True)
class Exchange:
    """The part of a hello that the request following it needs.

    The binding and the nonce are the hello's, not the request's: the challenge was issued against
    those, and the gate compares them. A request that carried a binding and a nonce of its own would
    fail to follow its hello.
    """

    challenge: bytes
    binding: bytes
    nonce: bytes


class Pairing:
    """One invitation, used once.

    **A lost invitation is not a refusal.** An expired or already-spent one makes the
    name resolve to nothing, and the gate drops that connection without answering at
    all, so it reaches a caller as `TransportError` rather than as anything in the
    pairing family. `PAIRING.md` asks the client library to name that possibility,
    because it is otherwise indistinguishable from nothing listening.

    **Every refusal of the request itself comes after the challenge is taken, or
    names the invitation as gone**, and a `503` answered before the request is
    judged spends nothing. The gate checks the name and the profiles before it takes
    the challenge, and `_usable` refuses those here first. So recovery from a
    refusal that spares the invitation is a fresh `hello`, never a second `request`.

    **Only `hello` waits out a `503`, and the retry budgets mean nothing more than
    that here.** Phase 3 spends nothing and carries nothing forward, so repeating
    it is the same as starting it; phase 4 carries a challenge the gate spends
    when it reads it, and is the message that puts a pairing in front of a person.
    After a refused `request`, the request cannot be repeated but the whole
    exchange can, which is what `api.pair` does.
    """

    def __init__(
        self,
        port: int,
        invitation: str,
        *,
        connection_timeout: float = transport.PAIRING_CONNECTION_TIMEOUT,
        host: str = transport.LOOPBACK,
        dial: transport.Dial = transport.create_connection,
        retry_busy_timeout: float | None = transport.DEFAULT_RETRY_BUSY_TIMEOUT,
        retry_locked_timeout: float | None = transport.DEFAULT_RETRY_LOCKED_TIMEOUT,
        retry_undecided_timeout: float | None = transport.DEFAULT_RETRY_UNDECIDED_TIMEOUT,
        on_wait: transport.OnWait | None = None,
    ) -> None:
        """Take the port the operator gave, the token from the tab, and where to dial.

        Both connections of the exchange go to the same host, and through the same `dial`,
        because they are two halves of one conversation with one KeePass. The proofs are over the
        certificate the gate serves and the token the operator handed out, so nothing about them
        depends on the address or on what made the connection.

        The three retry budgets are spent by `hello` and nowhere else, for the reason on the
        class. There is no per-call override here as there is on `GateClient`: one `Pairing` is
        one invitation used once, so there is no second call for a different number to apply to.
        `on_wait` is called before each wait `hello` makes, as `GateClient` calls it, and what it
        raises ends the hello in place of the wait.

        The port, the socket timeout, the three budgets and `on_wait` are refused as `GateClient`
        refuses them, here and before any hello. The limit on the size of an answer is no setting
        here: each answer has a bounded shape, a challenge and a proof and then the bundle, so each
        is read under `transport.BOUNDED_RESPONSE_KILOBYTES`, and nothing a caller lowers for its
        reads can lose a bundle the gate has already spent the invitation on.
        """
        self._port = transport.port_number(port)
        # Stripped here rather than in `token.decode`, which refuses anything that is not exactly a
        # token as the plugin's decoder does. The invitation is pasted text, which brings a line
        # break or a space with it as often as not, and a program handed the same paste as the
        # command line is not refused what the command line accepts.
        self._token = token_text.decode(invitation.strip())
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
        self._on_wait = transport.on_wait_limit(on_wait)

    def hello(self) -> Exchange:
        """Phase 3: prove the token, then check that the answer proves it too.

        **This phase is safe to repeat, which is why it is the one that waits out a `503`.**
        A hello spends nothing on either side: `PAIRING.md` §306 burns the token on an approval
        or a refusal and on nothing else, and the gate's own answer here reaches no dialog, no
        issuance and no write. Each attempt mints a fresh nonce and a fresh name and takes a
        fresh challenge, so a retry is a new phase 3 rather than the same one sent twice: there
        is no message being replayed and nothing carried over from the attempt that was refused.

        **A gate this client does not work with ends the pairing here**, with `IncompatibleGate`
        naming both versions, before the request that puts it in front of the operator: the
        answer carries the gate's version beside its proof, `API.md` §411. Read once the proof
        verifies, since until then nothing shows the answer came from the gate at all.
        """
        retry = transport.Retry(
            busy=self._retry_busy_timeout,
            locked=self._retry_locked_timeout,
            undecided=self._retry_undecided_timeout,
            on_wait=self._on_wait,
        )

        while True:
            try:
                bound, nonce, reply = self._hello_once()
                _refuse(reply)
            except GateUnavailable as refusal:
                if retry.waited(refusal):
                    continue

                raise

            body = reply.json()
            challenge = _bytes(body, "challenge")
            answered = _bytes(body, "proof")

            expected = proofs.server(self._token, bound, nonce, challenge)
            if not proofs.matches(expected, answered):
                # Whatever answered is not holding this token. A client with no anchor has nothing
                # else to check, so this is where it stops rather than where it warns.
                raise ProofRefused(
                    "the gate's proof did not verify, so this is not the right KeePass"
                )

            version = body.get("version")
            if not isinstance(version, str):
                raise ProtocolError("the gate answered the hello without its version as text")

            compatibility.refuse_incompatible(version)
            return Exchange(challenge=challenge, binding=bound, nonce=nonce)

    def _hello_once(self) -> tuple[bytes, bytes, transport.Response]:
        """One attempt at phase 3, and the binding and nonce it was made under.

        Those two come back with the answer because they are what the challenge was issued
        against. A retry makes new ones, so reading them off anything but the attempt that was
        answered is the mistake that makes a request fail to follow its own hello.
        """
        name, nonce = sni.new_name(self._token)
        context = transport.unpaired_context()

        with transport.connect(
            self._port, context, name, host=self._host,
            connection_timeout=self._connection_timeout,
            dial=self._dial,
        ) as connection:
            bound = proofs.binding(connection.server_certificate)
            offered = proofs.client(self._token, bound, nonce)
            reply = connection.send(
                "POST", HELLO_PATH, _json({"proof": _b64(offered)})
            )

        return bound, nonce, reply

    def request(
        self,
        exchange: Exchange,
        name: str,
        profiles: list[str],
        lifetime: timedelta | None = None,
    ) -> dict[str, Any]:
        """Phases 4 and 5: ask, wait for the operator, and take the bundle if there is one.

        The profiles asked for are a ceiling rather than a grant. The operator can take any of them
        away in the dialog, and the bundle names the profiles that were approved, which are not
        always the profiles asked for.

        **The lifetime is a proposal.** The dialog offers it preselected among its presets, and a
        year when none is asked for, and the operator picks; the bundle's `expires` is what was
        picked. A `timedelta` of whole days from `SHORTEST_LIFETIME` to `LONGEST_LIFETIME`, and
        anything else is a `ValueError` here, before anything is sent.

        **Nothing here is ever sent twice, whatever budget the caller gave.** Two separate reasons,
        and either one alone would be enough. The challenge is spent by the gate as it reads this,
        so a second send earns `409 no exchange` and has told the operator nothing. And this is the
        message that can end with an invitation spent: everything after the dialog still happens
        even if this client hangs up, so a client that resent it could not know whether what it was
        repeating had already issued a certificate and written a record. A refusal here is reported
        rather than retried, and what may be tried again is the whole exchange, which is `api.pair`.
        """
        written = None if lifetime is None else lifetime_text(lifetime)
        _usable(name, profiles)

        server_name, _ = sni.new_name(self._token)
        context = transport.unpaired_context()

        proof = proofs.request(
            self._token,
            exchange.binding,
            exchange.nonce,
            exchange.challenge,
            proofs.asked(name, profiles, written),
        )

        asking: dict[str, Any] = {"name": name, "profiles": profiles, "proof": _b64(proof)}
        if written is not None:
            asking["lifetime"] = written

        body = _json(asking)

        # At least `transport.PAIRING_CONNECTION_TIMEOUT`, whatever `connection_timeout` holds, as
        # a renewal waits: this request waits on the operator, and a client that hung up sooner
        # would lose an approval the gate goes on to write with the invitation spent, leaving a
        # record for a key nobody holds. A longer timeout is kept, and the hello keeps the
        # timeout given.
        with transport.connect(
            self._port, context, server_name, host=self._host,
            connection_timeout=max(self._connection_timeout, transport.PAIRING_CONNECTION_TIMEOUT),
            dial=self._dial,
        ) as connection:
            # The hello's proof was over the certificate the *hello* was served with,
            # and this is a different connection: an unpaired client has no anchor, so
            # without this it would take its own key, its trust anchor and the gate
            # key from whatever is answering the port now. The gate makes the mirror
            # comparison and answers `409 no exchange` (`PairingHandler.Request`);
            # this is the half that protects the client, which is the party being
            # handed something to trust.
            #
            # The responder is told apart first, because it too is a certificate the
            # hello never proved, and what it means is a database locked since the
            # hello rather than something else on the port: a lock to wait out, as
            # `send` reports one, not a reason to stop. Nothing is sent either way.
            if connection.responder:
                raise DatabaseLocked(
                    "the database locked after the hello, so the request was served with the "
                    "responder identity and nothing was sent over it"
                )

            if not proofs.matches(
                proofs.binding(connection.server_certificate), exchange.binding
            ):
                raise ProofRefused(
                    "the request reached a different certificate from its own hello"
                )

            reply = connection.send("POST", REQUEST_PATH, body)

        _refuse(reply)
        return reply.json()


def lifetime_text(lifetime: timedelta) -> str:
    """A lifetime as the wire carries it: an ISO 8601 duration in whole days, such as `P30D`.

    Refused with `ValueError` unless it is a `timedelta` of whole days from `SHORTEST_LIFETIME` to
    `LONGEST_LIFETIME`, which is what the document's pattern allows. A part of a day is refused
    rather than rounded either way, because the certificate it would ask for is not the one meant.
    """
    if (
        not isinstance(lifetime, timedelta)
        or lifetime % _DAY
        or not SHORTEST_LIFETIME <= lifetime <= LONGEST_LIFETIME
    ):
        raise ValueError(
            f"lifetime is a whole number of days from {SHORTEST_LIFETIME.days} to "
            f"{LONGEST_LIFETIME.days}, not {lifetime!r}"
        )

    return f"P{lifetime.days}D"


def refuse_unusable(invitation: str, name: str, profiles: Iterable[str]) -> None:
    """Refuse an invitation that is not one, and a name or profiles the gate would refuse.

    Everything about a pairing that can be refused without the gate, asked before a person is
    asked for a key password: one typed and then thrown away for a malformed invitation is a
    person's answer wasted.
    """
    token_text.decode(invitation.strip())
    _usable(name, profiles)


def _usable(name: str, profiles: Iterable[str]) -> None:
    """Refuse what the gate would refuse, without spending a connection to be told.

    `PairingHandler.Request` checks the name and the profiles before it takes the challenge, and the
    gate holds the body to the document's ceiling on how many profiles before that, so `400 name`
    and `400 profile` cost nothing on the gate's side: the exchange survives, and the same hello can
    be followed by a corrected request. Checking here saves the round trip, and the message names
    the rule that was broken rather than the field it was broken in.
    """
    if not 0 < len(name) <= NAME_LENGTH or not SUBJECT_CHARACTERS.issuperset(name):
        raise PairingError(f"that is not a name this database will issue to: {name!r}")

    if name.startswith(" ") or name.endswith(" "):
        # The plugin writes a space at either end as it is given, and Windows renders such a
        # common name in quotes, so the gate could not read the name back for a renewal. Before
        # Bouncy Castle wrote these names, `X500DistinguishedName` stripped the space instead, and
        # two names that differ only there became one identity. The plugin refuses such a name,
        # as this does.
        raise PairingError("a name cannot begin or end with a space")

    asked = list(profiles)
    if len(asked) > MAX_PROFILES:
        raise PairingError(
            f"at most {MAX_PROFILES} profiles can be asked for at once, not {len(asked)}"
        )

    for profile in asked:
        if not 0 < len(profile) <= NAME_LENGTH or not PROFILE_CHARACTERS.issuperset(profile):
            raise PairingError(f"that is not a profile name: {profile!r}")

        if profile.lower() == "default":
            raise PairingError("`default` is reserved and cannot be a profile's name")


def _refuse(reply: transport.Response) -> None:
    """Turn the gate's answer into an exception a caller can act on.

    Each answer asks for a different next step, which is why they are different exceptions: wait and
    retry, ask the operator to look at the screen, or stop and get a new invitation.
    """
    if reply.status == 200:
        return

    if reply.status == 503:
        # The invitation survives, and that is a property of the gate rather than a hope.
        # `PairingHandler` answers `503` only before the invitation is burned:
        #
        # - The blocked check, before the dialog or again after it, found KeePass busy.
        # - The reading the dialog is built from found a store that no longer serves the authority.
        #   That is answered as the write would answer it, with the store's word, `undecided` or
        #   `locked`.
        # - The dialog could not be shown, or it never reached the screen.
        # - The write found KeePass busy before it spent anything, which it does under the writer's
        #   lock.
        #
        # After the burn it answers `500` instead, in as many words, because a client told to come
        # back would be turned away at the name. So a `503` from this route means no certificate was
        # issued and no record was written, and every word but `frozen` can be answered before the
        # request is read as well. A `busy` after the operator approved carries `heldUntil`: the
        # approval is held until then for exactly this request, which `api.pair` asks for again by
        # itself.
        #
        # The causes the message for `busy` names are the ones the gate asks about, in three places:
        #
        # - The writer's `Blocked` finds KeePass in an operation of its own, the TAN wizard or XML
        #   Replace open on this database, or a save that would stop to ask the operator something.
        #   It looks at no group dialog and not at Database Maintenance.
        # - The screen cannot take the dialog, because another pairing or renewal is in front of the
        #   operator or because there is no screen.
        # - The write is refused for the same reasons as in `Blocked`, and also while the OTP
        #   Generator Settings dialog is open on this database or an entry dialog holds an entry the
        #   write touches.
        #
        # So the message does not guess at a dialog the gate never asked about, and it promises an
        # end only for the causes that end by themselves.
        #
        # The challenge does not survive, so retrying this half alone earns `409 no exchange`. The
        # whole pairing can be tried again, with `api.pair`.
        raise transport.unavailable(
            reply,
            locked="the database is locked, so pairing has nothing to issue from",
            busy=(
                "the gate cannot put this pairing to the operator or write it right now: KeePass "
                "is in the middle of something of its own (an operation, a save that would stop "
                "to ask the operator something, its TAN wizard, XML Replace or OTP Generator "
                "Settings dialog, or an entry dialog holding an entry the write touches), another "
                "pairing or renewal is in front of the operator, or there is no screen to ask on. "
                "An operation and another request end by themselves. The invitation is still good, "
                "but this exchange is not: start again from a hello"
            ),
            undecided=(
                "the database holds more than one certificate authority and the operator has "
                "not yet kept any of them, so there is nothing to issue from until they do. The "
                "invitation is still good"
            ),
        )

    error = reply.error()

    if reply.status == 504:
        raise PairingUnanswered("nobody answered the dialog, and the invitation is not spent")

    if reply.status == 403:
        raise PairingRefused("the operator refused, and the invitation is spent")

    if reply.status == 401 and error == "proof":
        raise ProofRefused("the gate refused the proof, so that is not the token it is holding")

    if reply.status == 409 and error == "no exchange":
        # The challenge is what is gone, not the invitation: it ran out, a second hello took it
        # away, or this request reached a different certificate from its hello. The gate answers
        # this having spent nothing but the challenge, so the same invitation starts again.
        raise PairingError(
            "the gate holds no exchange for this request, but the invitation is not spent: "
            "start again from a hello"
        )

    if reply.status == 409 and error == "no invitation":
        raise PairingError(
            "the invitation is gone: it expired, it was spent, or the database no longer serves "
            "the authority it was made under"
        )

    raise RouteRefused(reply.status, error)


def _bytes(body: dict[str, Any], key: str) -> bytes:
    value = body.get(key)
    if not isinstance(value, str):
        raise ProtocolError(f"the gate's answer is missing {key}")

    try:
        return base64.b64decode(value, validate=True)
    except ValueError as error:
        raise ProtocolError(f"the gate's {key} is not base64") from error


def _b64(value: bytes) -> str:
    return base64.b64encode(value).decode("ascii")


def _json(body: dict[str, Any]) -> str:
    return json.dumps(body, separators=(",", ":"))
