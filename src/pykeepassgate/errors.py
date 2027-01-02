"""The exceptions this client raises, and nothing else.

One base class, so a caller can catch everything this library does without also catching what the
standard library does. The tree mirrors where a failure happened rather than what it felt like: the
transport, the pairing exchange, or a request the gate refused. A caller deciding whether to retry,
to wait, or to give up needs that distinction, and a single exception type would take it away.

Nothing here carries a token, a key or a certificate. An exception is the value most likely to be
logged, printed, and pasted into an issue.
"""

from __future__ import annotations

from datetime import datetime
from typing import ClassVar


class GateError(Exception):
    """Anything this library refuses or cannot do."""


class MalformedToken(GateError):
    """The text handed over is not a pairing token."""


class TransportError(GateError):
    """The connection failed, or was closed before an answer arrived.

    A handshake that failed carries the reason the TLS library gave, because the reasons want
    different things done: a certificate that does not chain to the authority pinned at pairing,
    a certificate that has expired, a connection the gate dropped because no open database
    answers to this client, and a connection it reset because it already serves as many as it
    takes at once, which clears as they end, are four of them.
    """


class CreateUncertain(TransportError):
    """A create the gate did not confirm, so whether it made the entry is not known.

    `create_entry` sends a create again with the same create key when the connection fails after
    the request may have reached the gate, and this is what is left once those repeats have spent
    `retry_create_timeout`, or met an answer that asking again cannot change. `create_key` is the
    key every try carried, and `uuid` the identifier the entry is under if a try made it.
    `__cause__` is how the last try failed: a lost answer, or an answer that leaves it open.

    **Settled in either of two ways**: read `uuid`, where this client's rules let it read the
    entry, or call `create_entry` again with `create_key=` this key and the same values, which
    makes the entry if no try did and raises `UuidTaken` if a try did. The second holds only under
    the pairing that sent the create, since after pairing again the key gives another identifier. It
    carries the key and the identifier and none of the entry's values, so nothing the entry holds
    travels in it or in its message. A `TransportError`, so a caller that catches that already
    catches this.
    """

    def __init__(self, create_key: str, uuid: str) -> None:
        """Keep the key every try carried and the identifier it gives, and tell how to settle it."""
        super().__init__(
            f"a create was not confirmed, and whether it made the entry is not known. If it "
            f"did, the entry is {uuid}: read it, or create again with create_key {create_key}, "
            f"which makes the entry if nothing did and raises UuidTaken if a try did"
        )
        self.create_key = create_key
        self.uuid = uuid

    def __reduce__(self) -> tuple[type[CreateUncertain], tuple[object, ...]]:
        """Pickled by what it was made of, as `RouteRefused` is."""
        return type(self), (self.create_key, self.uuid)


class ProtocolError(GateError):
    """Something on this wire is not what the protocol allows.

    Either direction: an answer this client cannot read, or a request it will not send. An answer
    longer than the limit it was read under is refused whole, and it is here rather than under
    `TransportError` because the connection worked: asking again reads the same answer to the
    same limit. For a read under `max_response_kilobytes`, what changes it is raising that
    limit, on the read or on the client, which the message names. An answer of a bounded shape,
    a pairing's, a renewal's, the status or a write's among them, is read under
    `transport.BOUNDED_RESPONSE_KILOBYTES`, which no setting raises, and the message names none.
    """


class IncompatibleGate(GateError):
    """This client does not work with the gate's version, so nothing more is asked of the gate.

    A client works with a gate of its own major version whose major and minor it does not lead:
    patches are released on each side on their own, so they are not compared, and a gate ahead of
    its client is a working pair. `API.md` holds that as part of the API's contract. This client
    asks before anything else is sent, in the pairing hello and before a paired client's first
    request, and raises this with both versions, which the message names as well.
    """

    def __init__(self, message: str, client: str, gate: str) -> None:
        """Keep this client's version and the version the gate reported, exactly as reported."""
        super().__init__(message)
        self.client = client
        self.gate = gate

    def __reduce__(self) -> tuple[type[IncompatibleGate], tuple[object, ...]]:
        """Pickled by what it was made of, as `RouteRefused` is, which `Exception` would not do."""
        return type(self), (self.args[0], self.client, self.gate)


class StorageError(GateError):
    """The files stored for a paired client could not be written, read or protected.

    Separate from `ProtocolError`, which is about the wire. This is about the four files: one that
    will not parse, a port that is not a number, a key the platform would not narrow. All of them
    are ordinary states, reached by a partial write, a full disk or an edit by hand. Every one of
    them would otherwise leave the standard library's own exception where a caller is promised
    this hierarchy.
    """


class NotPaired(StorageError):
    """Nothing is stored for a paired client where this looked.

    The one state of the four files that is not damage: this client has not paired there yet, or
    gave its identity up, or was told to look in the wrong place. A `StorageError` and nothing
    else, not a `FileNotFoundError` as well, so `except GateError` catches it with everything
    else this client raises and nothing outside this hierarchy is ever needed to catch it.
    """


class IdentityInUse(StorageError):
    """Another operation holds the identity directory this one was about to change.

    A pairing, a renewal, a revocation or a removal, in another program or on another thread of
    this one. Raised at once, before anything is asked of the gate and with nothing changed, so
    the same call can be made again once the other operation has ended.
    """


class PairingError(GateError):
    """The pairing exchange did not reach a certificate."""


class ProofRefused(PairingError):
    """A proof did not verify.

    On the client's own proof this means the token is wrong. On the server's, it means whatever
    answered is not the KeePass whose operator holds the token, and the exchange stops here: a
    client with no anchor yet has nothing else to go on.
    """


class PairingRefused(PairingError):
    """The operator said no, and the invitation is spent."""


class PairingUnanswered(PairingError):
    """Nobody answered the dialog. The invitation is not spent, so this can be tried again."""


class RenewalError(GateError):
    """A renewal did not reach a new certificate, and the one this client holds is unchanged.

    Its own branch rather than pairing's: nothing about an invitation applies, and what to do
    next is a question about the certificate this client already holds, which still works until
    it expires whatever the reason here was.
    """


class RenewalRefused(RenewalError):
    """The operator refused this renewal.

    The three below are the operator answering more than this one request, and each is answered from
    then on without anybody being asked. **On the dialog's own turn the gate answers all four
    alike**, so this may be the operator refusing in this session, until a date or forever as well
    as only this once. If only this request was refused, asking again raises the dialog again.
    Otherwise asking again is answered at once, with the subclass that names the refusal.
    """


class RenewalRefusedThisSession(RenewalRefused):
    """The operator refused every renewal by this client until KeePass exits.

    The gate holds that answer in memory and not in the database, so asking again after KeePass
    has been restarted raises the dialog again, and so does asking once the operator has allowed
    renewal again on the KPG tab's clients page. Until then pairing again is the other way to a new
    certificate, and the one this client holds still works until it expires.
    """


class RenewalTooEarly(RenewalRefused):
    """The operator refused the renewals of this client until `not_before`, which has not come.

    Asking again before then gets this again without a dialog, unless the operator has allowed
    renewal again on the KPG tab's clients page; from then on the operator is asked again, unless a
    refusal in this session also stands, which is then what the gate answers.
    """

    def __init__(self, message: str, not_before: datetime) -> None:
        """Keep the moment the gate gave, from which renewals are asked about again, in UTC."""
        super().__init__(message)
        self.not_before = not_before

    def __reduce__(self) -> tuple[type[RenewalTooEarly], tuple[object, ...]]:
        """Pickled by what it was made of, as `RouteRefused` is.

        `Exception` keeps the message alone, and this constructor called with the message alone is
        a `TypeError`, so a copy taken to another process could not be made at all.
        """
        return type(self), (self.args[0], self.not_before)


class RenewalRefusedForever(RenewalRefused):
    """The operator refused every renewal by this client, by any of its certificates.

    Short of the operator allowing renewal again on the KPG tab's clients page, pairing again is
    the way to a new one, with an invitation from the operator, and the sooner the better: the
    certificate this client holds still works only until it expires.
    """


class RenewalUnanswered(RenewalError):
    """Nobody answered the dialog. Nothing changed, so this can be asked again."""


class GateUnavailable(GateError):
    """The gate answered `503`: not now, and nothing was done.

    The gate refuses with a `503` before it acts, every time, so nothing was done, and a `503` is
    the only refusal this client will wait out. Its reason is the gate's word, kept as
    `error`, and each word the gate is known to send has a class of its own below, because each
    ends differently and a caller willing to wait out one is not necessarily willing to wait out
    another. A word this client does not know, or none at all, is this class itself, and it is
    never waited out: nothing here knows what ends it.
    """

    def __init__(self, message: str, error: str = "", retry_after: float | None = None) -> None:
        """Keep the gate's word, and the delay the gate answered with, where it gave one.

        Both are on the exception rather than only on the response, because the response is gone by
        the time a caller sees this, and a retry loop without the delay would have to invent one.
        `retry_after` is `None` when the refusal gave no readable delay, and `error` is empty when
        it named no word.
        """
        super().__init__(message)
        self.error = error
        self.retry_after = retry_after


class GateBusy(GateUnavailable):
    """`503 busy`: KeePass is in the middle of something, and this waits until it is not.

    A dialog open on the group or entry being written is the usual reason: the plugin refuses a
    write that the dialog would take straight back off again when it is accepted, and every write to
    a database while a dialog such as Add Group is open on it. Another client's write ahead of this
    one for longer than 20 seconds, a message box open in KeePass, KeePass still part way through a
    save or an import after the half minute a write waits for it, and a save that would stop to ask
    the operator something are the others, and a read, or a write as it is first asked about, meets
    it when KeePass's own thread could not be held still for it, which is KeePass busy with
    something it does not pause in, or part way through a merge. So does a read that holds that
    thread for more than five seconds, which can meet it again each time it is asked.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "busy"

    def __init__(
        self,
        message: str,
        retry_after: float | None = None,
        held_until: datetime | None = None,
    ) -> None:
        """Keep the delay the gate answered with, and the moment until which it holds an approval.

        `held_until` is set only on `pair` and `renew`, when the operator approved and KeePass
        was too busy to write it: the gate holds the approval until then, in UTC, or until
        KeePass locks, and the same request asked again before then is written without the dialog.
        `None` everywhere else.
        """
        super().__init__(message, self.word, retry_after)
        self.held_until = held_until


class DatabaseLocked(GateUnavailable):
    """`503 locked`: every route answers this while the database is locked, or due to be locked.

    KeePass looks at its lock deadline once a second and never during a save, so the gate answers
    this from the moment that deadline has passed.

    It names the lock and nothing else, deliberately: not which database, not whether the caller
    would have been admitted. A client learns that it should wait, which is the only thing it can
    act on.

    Also raised before anything is sent, when the handshake was answered with the responder
    certificate only a locked database has. It then carries no delay, because there is no response
    to read a delay from. Its word is the same either way.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "locked"

    def __init__(self, message: str, retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave one."""
        super().__init__(message, self.word, retry_after)


class AuthorityUndecided(GateUnavailable):
    """`503 undecided`: the database holds more than one authority, and nobody has kept any.

    Copies of one database that each made an authority of their own meet in a synchronize, and
    the operator is asked at KeePass which authority to keep. Until somebody answers, every
    route answers this, pairing included. It ends only when a person chooses, and it can end
    with the authority this client belongs to not kept, after which this client reaches nothing
    and pairs again.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "undecided"

    def __init__(self, message: str, retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave one."""
        super().__init__(message, self.word, retry_after)


class StoreLost(GateUnavailable):
    """`503 lost`: the database's file holds no store key, so the gate serves nothing from it.

    The entry of the plugin's store that carried the key was deleted for good, in KeePass or by
    a synchronize, while the gate was serving the database. Only that gate answers this, with the
    host certificate it was serving with, and only until the database is locked or closed: after
    that nothing answers at all. It ends when the operator creates an authority again at
    KeePass, after which this client pairs again. Nothing waits it out.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "lost"

    def __init__(self, message: str = "", retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave a delay."""
        super().__init__(
            message
            or "the gate found no store key in this database, and serves nothing until the "
            "operator creates an authority again at KeePass",
            self.word,
            retry_after,
        )


class StoreSplit(GateUnavailable):
    """`503 split`: the database holds the plugin's store under more than one store key.

    A copy that made a store of its own met this one in a synchronize, and the operator is asked
    at KeePass which store to keep. Every route answers this until somebody answers, pairing
    included. It ends when the operator keeps a store or starts the store again. A client of a store
    not kept reaches nothing and pairs again. Nothing waits it out.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "split"

    def __init__(self, message: str = "", retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave one."""
        super().__init__(
            message
            or "the gate holds more than one store for this database, and serves nothing until "
            "the operator keeps one at KeePass",
            self.word,
            retry_after,
        )


class StoreOutdated(GateUnavailable):
    """`503 outdated`: the database's store is of a form the plugin on that machine does not read.

    A later release of the plugin raised the store or wrote a record of a kind this release
    does not know, or the store was written before this release's format. Every route answers
    this until the plugin on that machine is updated, or the operator starts the store again, after
    which this client pairs again. Nothing waits it out: what ends it is an install or a store
    started again.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "outdated"

    def __init__(self, message: str = "", retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave one."""
        super().__init__(
            message
            or "the gate's plugin does not read this database's store, and serves nothing until "
            "it is updated or the operator starts the store again at KeePass",
            self.word,
            retry_after,
        )


class StoreStopped(GateUnavailable):
    """`503 stopped`: the database's store is not whole, and the gate serves nothing from it.

    A record of the plugin's was deleted or edited by hand, or a merge left the store with
    something missing. Every route answers this until the operator at KeePass seals the store again,
    after looking at what it shows, or starts it again, after which this client pairs again. Nothing
    waits it out.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "stopped"

    def __init__(self, message: str = "", retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave one."""
        super().__init__(
            message
            or "the gate found this database's store not whole, and serves nothing until the "
            "operator seals it or starts it again at KeePass",
            self.word,
            retry_after,
        )


class StoreFrozen(GateUnavailable):
    """`503 frozen`: the database's store has no room for its next write, so nothing is written.

    Answered to pairing, to a renewal and to giving a certificate up, and to a change to the
    operator's entries only where the change leaves the database's recycle bin with no record
    and the store has no room for that record, the change taken back: every other route is
    served as before. Sent only where a compaction would give the store no room,
    as where it has no item left for a further record: a store full for want of the names of its
    summary entry is compacted first by the request's own write, which is written. A certificate
    given up meeting it stays admitted, and the certificate a renewal meets it with still works.
    It lasts until the operator gives the store room at KeePass, by starting the store again.
    Nothing waits it out.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "frozen"

    def __init__(self, message: str = "", retry_after: float | None = None) -> None:
        """Keep the delay the gate answered with, where it gave one."""
        super().__init__(
            message
            or "the gate writes nothing into this database's store until the operator gives it "
            "room at KeePass",
            self.word,
            retry_after,
        )


class NotAdmitted(GateError):
    """The gate does not admit this certificate: unknown, revoked, given up or expired.

    Every connection is checked against the record, not against the certificate alone, so this is
    also what a revoked client sees, immediately. A certificate given up, or taken away by the
    operator, is refused the same. A certificate that has expired by the gate's clock
    is refused as one with no record, and this client names it as expired, with the moment, before
    it dials, when this machine's clock is `client.CLOCK_LEEWAY` past its expiry: a
    clock running behind the gate's dials and meets the `401`. Pairing again is the way back from
    all of these for a client that still wants to reach the gate, because a renewal needs a
    certificate that is still admitted and has not expired; for one that does not, what is stored
    protects nothing, and `forget`, or the command line's `revoke`, takes it away.

    **Unless the identity's directory holds another certificate by then**, renewed or paired by
    another program while this client was open: the message asks to open the identity again, which
    is all it takes.
    """


class Withheld(GateError):
    """A protected value this client may not read: the gate answered it with `null`.

    The database protects the value, and the rule that let this client reach the entry does not
    grant `P`. The gate answers `null` rather than leaving the field out, so a withheld value is a
    different answer from a field that is not there. Every way of reading a withheld value raises
    this. Not `None` and not an empty string, because either reads as a value: a caller printing,
    comparing or storing it carries on with something the database does not hold. And not an
    `AttributeError`, because `getattr(entry, "password", "")` and `hasattr` swallow that and turn a
    withheld secret into a default without a word.

    `Entry.withheld` and `Field.withheld` show which values are withheld, for a caller that would
    rather ask than catch.

    `pykeepassgate.refs` raises it too, for a withheld value a reference or a placeholder stands
    for. The message then names the withheld field, since the value asked for was another.
    """

    def __init__(self, name: str, listed: bool = False, through: str = "") -> None:
        """Name the field, and the rule that would have to change for it to be read.

        `through` is the reference or the placeholder the field was reached through, if any. The
        message names it, since the value asked for was another.
        """
        reached = "list" if listed else "read"
        holder = "the entry holding it" if through else "the entry"
        said = f"{name!r}, which {through} stands for," if through else repr(name)
        super().__init__(
            f"{said} is withheld: the database protects it, and the rule that lets this client "
            f"{reached} {holder} does not grant `P`, which the operator can add to that rule"
        )
        self.name = name
        self.listed = listed
        self.through = through

    def __reduce__(self) -> tuple[type[Withheld], tuple[object, ...]]:
        """Pickled by what it was made of, as `RouteRefused` is.

        `Exception` keeps the message alone, which this constructor took for the name, so a copy
        taken to another process was a sentence built around the whole sentence.
        """
        return type(self), (self.name, self.listed, self.through)


class Unresolved(GateError):
    """A value `pykeepassgate.refs` will not give as KeePass would give it, with the reason.

    The resolver follows what it can follow exactly and refuses the rest rather than hand back
    text KeePass would have changed, but for `%NAME%` and a placeholder another plugin adds, which
    it leaves as text since what they come to is the machine's and that plugin's rather than the
    database's. The resolver refuses a reference that searches by anything but a whole identifier,
    which KeePass answers from the whole database and the gate from what this client may see; a
    reference to an entry this client cannot read, absent, in the recycle bin or in a group that was
    the bin, and refused being one answer; a placeholder KeePass replaces and the resolver does not;
    references that go round in a circle, or further than KeePass follows; and a value that takes
    more work to give than `refs.SECONDS` and `refs.CHARACTERS` allow. A name only KeePass can match
    is `AmbiguousName`'s. The message names the reference or the placeholder, and never the value it
    was found in.
    """


class AmbiguousName(GateError):
    """A name only KeePass's own comparison can match, which this client will not guess at.

    KeePass matches names in two ways this client cannot reproduce. It reads the five standard
    strings out of a dictionary ordered by the culture's collation, under which a name holding a
    character the collation ignores, `Password` with a soft hyphen in it among them, is the
    standard name. And it compares placeholders without their case in .NET Framework's terms,
    which beyond ASCII are not Python's. So an entry's `title`, `username`, `password`, `url` and
    `notes`, and a placeholder or a reference standing for such a string, raise this when the
    entry holds the string under no name spelled exactly so beside a name beyond ASCII or with a
    null in it, and `refs.resolve` and `refs.resolve_entry` raise it for a placeholder that names a
    field only when letters beyond ASCII are compared without their case. Empty or another field's
    value could stand where KeePass reads a value, or where the gate withheld a value. The message
    names the string or the placeholder, and never a value.
    """


class RouteRefused(GateError):
    """The gate refused this request, with the status and the reason it gave, if it gave one.

    The reason is read out of the answer's body, so an answer with no body carries none: `error`
    is then empty, and the status is all there is to act on.
    """

    def __init__(self, status: int, error: str) -> None:
        """Keep the status and the reason the gate gave, which may be empty."""
        answered = f"the gate answered {status}"
        super().__init__(f"{answered}: {error}" if error else answered)
        self.status = status
        self.error = error

    def __reduce__(self) -> tuple[type[RouteRefused], tuple[object, ...]]:
        """Pickled by what it was made of, rather than by the message made of that.

        The message is all `Exception` keeps by default, and handed back to this constructor it is
        a status missing and a reason holding the whole sentence, which a copy taken to another
        process then repeats inside itself.
        """
        return type(self), (self.status, self.error)


class PreconditionFailed(RouteRefused):
    """The gate did nothing, because the condition `if_match` gave did not hold: `412`.

    Most often the node has changed since the tag was read: by another client, the operator in
    KeePass, a merge or a plugin. A tag is taken over what this client may read of the node. So a
    change of this client's rules that changes what it sees of the node gets this answer once, and a
    tag another client was handed matches only where both see the same. The remedy is to read the
    node again, which hands back the tag it holds now, and to decide again whether the change still
    makes sense with what it holds.

    The gate gives the same answer to any `if_match` from a client without `read` on the node, since
    it hands such a client no tag and the client cannot know what it would be asking. The remedy
    there is to send no `if_match`. An `if_match` the gate could not read, a tag without its quotes
    or a weak tag among them, would be a third reason, and this client refuses it with
    `ProtocolError` before it is sent.

    Not retried, since asking again asks the same question of the same node. A `RouteRefused`, so a
    caller that catches every refusal already catches this refusal, with `status` `412`.
    """

    def __init__(self, error: str) -> None:
        """Keep the word the gate gave, which is `precondition failed`."""
        super().__init__(412, error)

    def __reduce__(self) -> tuple[type[RouteRefused], tuple[object, ...]]:
        """Pickled by the word it was made of, which is all this constructor takes."""
        return type(self), (self.error,)


class NoField(RouteRefused):
    """`404 no field`: this client reached the entry, and no field of that name is there for it.

    Raised by `field`, `update_field` and `strip_field` for a name the entry does not hold, a
    standard field it lacks among them, and for a name beginning `KPG.`, which the plugin keeps for
    itself. From `update_field` and `strip_field` the field may also be there and protected, where
    this client's rules do not let it set the value or take the field away: the gate answers that as
    an absence, so that the refusal and the absence read alike. So the entry need not be read again
    to learn that the entry is there. If the entry holds no field of that name, which a read of the
    entry shows, `create_field` adds the field, unless the name begins `KPG.`: no client can create
    such a name, and `create_field` refuses it as `create_entry` refuses it among its fields,
    `RouteRefused` with `400 malformed`. A protected field this client may not change is the
    operator's to open, and `create_field` is refused for it. An entry that is not there, or that
    this client may not reach, is still `RouteRefused` with `no such route`, as on every route. A
    `404` from `head` carries no word, so it is a plain `RouteRefused` whichever it was. A
    `RouteRefused`, so a caller that catches every refusal already catches this refusal, with
    `status` `404`.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "no field"

    def __init__(self) -> None:
        """Keep the status and the word, which are all this refusal carries."""
        super().__init__(404, self.word)

    def __reduce__(self) -> tuple[type[RouteRefused], tuple[object, ...]]:
        """Pickled as what it was, since this constructor takes nothing."""
        return type(self), ()


class NoAttachment(RouteRefused):
    """`404 no attachment`: the entry is there and this client reached it, and holds none so named.

    Raised by `attachment`, `update_attachment` and `strip_attachment` for a name the entry does
    not hold, so the entry need not be read again to learn that the attachment is what is
    missing, and `create_attachment` is how the attachment is added. An entry that is not there,
    or that this client may not reach, is still `RouteRefused` with `no such route`. A `404` from
    `head` carries no word, so it is a plain `RouteRefused` whichever it was. A `RouteRefused`, so
    a caller that catches every refusal already catches this refusal, with `status` `404`.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "no attachment"

    def __init__(self) -> None:
        """Keep the status and the word, which are all this refusal carries."""
        super().__init__(404, self.word)

    def __reduce__(self) -> tuple[type[RouteRefused], tuple[object, ...]]:
        """Pickled as what it was, since this constructor takes nothing."""
        return type(self), ()


class NoIcon(RouteRefused):
    """`409 no icon`: the database holds no custom icon a write chose, so nothing was written.

    Raised by `create_entry` and `update_entry` for an `icon` whose identifier no custom icon has,
    and for an `icon_name` given without a picture that no custom icon has or several have, which
    the gate answers alike. Choose an icon the database holds, or send the picture itself as
    `icon_picture`. A `RouteRefused`, so a caller that catches every refusal already catches this
    refusal, with `status` `409`.
    """

    #: The word the gate sends with this refusal.
    word: ClassVar[str] = "no icon"

    def __init__(self) -> None:
        """Keep the status and the word, which are all this refusal carries."""
        super().__init__(409, self.word)

    def __reduce__(self) -> tuple[type[RouteRefused], tuple[object, ...]]:
        """Pickled as what it was, since this constructor takes nothing."""
        return type(self), ()


class UuidTaken(GateError):
    """The first try of a create found the identifier its create key gives already taken.

    The gate's `409 already created`, and nothing was made. All the gate knows is that a node of the
    database carries the identifier, or carried it and was deleted for good, and nothing of where
    that node is or whether this client may reach it is in the answer. `uuid` is the identifier.
    Calling `create_entry` again without a `create_key` makes a new key, and the entry under the
    identifier that key gives. Raised whether `create_entry` made the key or was given it, since
    only the caller knows whether the key was used before: a caller settling a `CreateUncertain`
    with the key it carries reads this as its own earlier try having made the entry, under `uuid`.
    A `409 already created` answered to a try after the first is an earlier try of the same create
    having landed, and `create_entry` returns `uuid` for it instead.
    """

    def __init__(self, uuid: str) -> None:
        """Keep the identifier that is taken, and tell what to do next."""
        super().__init__(
            f"the identifier {uuid} that the create key gives is taken already, so nothing was "
            "made. If the key settles a create whose answer was lost, that create made the "
            "entry; otherwise create again with a new create key, as create_entry does unless "
            "given a key"
        )
        self.uuid = uuid

    def __reduce__(self) -> tuple[type[UuidTaken], tuple[object, ...]]:
        """Pickled by what it was made of, as `RouteRefused` is."""
        return type(self), (self.uuid,)
