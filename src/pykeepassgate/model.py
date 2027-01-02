"""The gate's answers, as objects rather than dictionaries.

**Duck-typed after `pykeepass`, and honest about not being it.** A `PyKeePass` cannot be
synthesized from this side of an API: that class is a decrypted `.kdbx`, and this client has
neither the file nor the master password on purpose. The `spikes/pykeepass-compatibility` branch
measures what that costs, member by member. This module offers the shape a reader expects instead,
so code written against `pykeepass` mostly moves across, under two rules decided before any of it
was built.

**No `save`.** A method that looks like `pykeepass`'s and does something else is worse than no
method. Writes go through named calls on the client that make it plain they are talking to a gate.

**Absent rather than empty.** Where the gate does not serve something, the attribute does not exist,
so `hasattr` is the compatibility test and a missing feature is never an empty list. An `Entry` from
a listing therefore has no `password`: it was not withheld, it was never asked for, and a client
that treats absence as emptiness would report a database of blank passwords.

**Withheld is not empty either.** A protected value the caller's rule does not open arrives as
`null`, and every way of reading one raises `Withheld`, never `None`, an empty string or any other
stand-in, because each of those reads as a value. Its name stays where the gate put it, so the names
still tell the truth about what an entry holds, and `withheld` shows which values are kept back.
"""

from __future__ import annotations

import base64
from collections.abc import Container, Iterable, Iterator, Mapping
from dataclasses import dataclass, field
from datetime import UTC, datetime
from types import MappingProxyType
from typing import Any

from .errors import AmbiguousName, ProtocolError, Withheld

TITLE = "Title"
USERNAME = "UserName"
# The name of a field, not one.
PASSWORD = "Password"  # noqa: S105
URL = "URL"
NOTES = "Notes"

STANDARD = (TITLE, USERNAME, PASSWORD, URL, NOTES)

EXPIRES = "expires"
"""The member an entry's expiry travels under, in a read and in a create or an update."""


def made(body: dict[str, Any]) -> str:
    """The identifier a create answered with, which addresses the group or entry it made."""
    return _text(body, "uuid")


def icon_name_stored(answer: dict[str, Any], sent: Mapping[str, Any]) -> bool | None:
    """Whether the name `sent` with an icon's picture was stored, or `None` where none was sent.

    The gate always tells for a request naming both, so an answer to such a request without the
    member is an answer this client cannot read.
    """
    if not {"iconName", "iconPicture"} <= sent.keys():
        return None

    return _flag(answer, "iconNameStored")


def _tag_of(etag: str | None, what: str, read: bool, how: str) -> str:
    """A tag the gate answered with, or the reason there is none, as `AttributeError`.

    Absent rather than empty: a listing carries no tag, because it answers about a collection, and
    an answer about a node carries none to a client without `read` on that node, which the routes
    listing an entry's fields and attachments do not ask for. The gate hands every client holding
    `read` a tag, taken over what that client may read. Either way there is nothing to hand to
    `if_match`, and an empty string there would ask for something no node holds.
    """
    if etag is None:
        raise AttributeError(
            f"the gate gave no tag for this {what}: it hands a tag to every client holding `read` "
            "on the node, over what that client may read, and sent none with this answer, so a "
            "write from this client cannot be made conditional on a tag"
            if read
            else f"this {what} was listed rather than read, so the gate gave no tag for it. "
            f"Read it with {how} first."
        )

    return etag


def _text(body: dict[str, Any], key: str) -> str:
    """A member the document declares as text, or a refusal to guess at one.

    **Every member an answer is read by goes through one of these**, so that an answer this
    client cannot read is a `ProtocolError`, which `errors.py` promises, rather than whatever the
    standard library raises on the way. `str` around a member is the other thing they are here
    to avoid: it makes a `null` identifier the word "None", which a caller would then address.
    Only a plugin defect or a plugin and a client of different versions reaches any of them.
    """
    value = body.get(key)
    if not isinstance(value, str):
        raise ProtocolError(f"the gate's answer has no {key} this client can read")

    return value


def _nullable(body: dict[str, Any], key: str) -> str | None:
    """Text the gate may answer with `null`, and always answers.

    `None` here is the gate's `null`, a value withheld or the parent of the root group.
    A member that is missing is not that: the document declares it on every answer that carries
    it, so its absence is an answer this client cannot read.
    """
    if key not in body:
        raise ProtocolError(f"the gate's answer has no {key} this client can read")

    value = body[key]
    if value is not None and not isinstance(value, str):
        raise ProtocolError(f"the gate's answer has no {key} this client can read")

    return value


def _flag(body: dict[str, Any], key: str) -> bool:
    """A member the document declares as true or false."""
    value = body.get(key)
    if not isinstance(value, bool):
        raise ProtocolError(f"the gate's answer has no true or false value for {key!r}")

    return value


def _size(body: dict[str, Any], key: str) -> int:
    """A count of bytes, which is a whole number and never a negative one."""
    value = body.get(key)
    if isinstance(value, bool) or not isinstance(value, int) or value < 0:
        raise ProtocolError(f"the gate's answer has no {key} this client can read")

    return value


def _objects(body: dict[str, Any], key: str) -> list[dict[str, Any]]:
    """The items of a listing, each an object with members of its own."""
    value = body.get(key)
    if not isinstance(value, list) or not all(isinstance(item, dict) for item in value):
        raise ProtocolError(f"the gate's answer has no list of {key} this client can read")

    return value


def _strings(body: dict[str, Any], key: str) -> dict[str, str | None]:
    """An entry's strings by name, each text, or `null` where the rule does not reach it."""
    value = body.get(key)
    if not isinstance(value, dict) or not all(
        text is None or isinstance(text, str) for text in value.values()
    ):
        raise ProtocolError(f"the gate's answer has no {key} this client can read")

    return value


def _names(body: dict[str, Any], key: str) -> tuple[str, ...]:
    """A list of names, which is every one of them text."""
    value = body.get(key)
    if not isinstance(value, list) or not all(isinstance(name, str) for name in value):
        raise ProtocolError(f"the gate's answer has no list of {key} this client can read")

    return tuple(value)


def _content(value: object) -> bytes:
    """An attachment's bytes, or a refusal to guess at them.

    `str` around this would turn a `null` into the word "None", which is valid base64 and
    decodes to three bytes of something. Wrong data is worse than an error, so this is an error,
    and so is text that is not base64: decoded leniently, a character outside the alphabet is
    dropped and the rest decodes to bytes the gate never sent.
    """
    if not isinstance(value, str):
        raise ProtocolError("the gate sent an attachment with no content")

    try:
        return base64.b64decode(value, validate=True)
    except ValueError as error:
        raise ProtocolError("the gate sent an attachment whose content is not base64") from error


def _moment(value: object) -> datetime | None:
    """A time in RFC 3339 as the gate writes it, or None when it is missing or malformed."""
    if not isinstance(value, str) or not value:
        return None

    try:
        return datetime.strptime(value, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=UTC)
    except ValueError:
        return None


@dataclass(frozen=True)
class _Expiry:
    """The expiry a read gave for an entry: a moment, or `None` for never."""

    when: datetime | None


def _expiry(body: dict[str, Any]) -> _Expiry:
    """The expiry a read carries for the entry.

    `null` is an entry that does not expire, so a value this cannot read is refused rather than
    read as one: that would report a credential the operator retired as a live one, which is the
    one direction a reader of this must not be wrong in. `_moment` answers `None` for a time it
    cannot read, which is right for `created` and wrong here. **A read always carries it**, as
    the document requires, so a read without it is an answer this client cannot read, as
    `_nullable` holds of every member declared on every answer, rather than a gate that answered
    nothing about the expiry.
    """
    if EXPIRES not in body:
        raise ProtocolError("the gate's answer has no expiry this client can read")

    said = body[EXPIRES]
    if said is None:
        return _Expiry(None)

    when = _moment(said)
    if when is None:
        raise ProtocolError(
            "the gate sent the expiry of an entry in a form this client cannot read"
        )

    return _Expiry(when)


@dataclass(frozen=True)
class _Icon:
    """The icon a read gave for an entry, with the name and the digest of a custom icon."""

    icon: str
    name: str | None
    sha256: str | None


class Fields(Mapping[str, str]):
    """An entry's strings by name, none of them a stand-in for a value this client may not read.

    **Its keys are every string the entry holds**, withheld ones included, so `in`, `len` and the
    names tell the truth about what is there. **Reading a withheld value raises `Withheld`** by
    every path a mapping has, `[]`, `get`, `values()`, `items()` and `dict()` over it, so nothing
    looked up or iterated ever hands back `None` or an empty string where a secret is. A name the
    entry does not hold is a `KeyError`, as in any mapping, and `get` answers its default for that
    and for nothing else.

    `withheld` names the values kept back, for a caller that would rather ask than catch, so every
    value this client may read is `{name: fields[name] for name in fields if name not in
    fields.withheld}`.

    Read only. Compared and hashed by what it holds without reading a withheld value, which is
    what lets two entries holding one be compared at all, and printed with its names and no value.
    """

    def __init__(
        self, strings: Mapping[str, str | None] | None = None, listed: bool = False
    ) -> None:
        """Take what the gate answered, with `None` for each `null` it withheld a value with.

        `listed` is whether these came from a listing, which decides nothing but whose rule the
        message of a `Withheld` names.
        """
        given = dict(strings or {})
        self._names = tuple(given)
        self._values = {name: value for name, value in given.items() if value is not None}
        self._withheld = tuple(name for name, value in given.items() if value is None)
        self._listed = listed

    @property
    def withheld(self) -> tuple[str, ...]:
        """The names whose values the gate withheld, in the order it gave them."""
        return self._withheld

    # codeql[py/unexpected-raise-in-special-method] withheld is not missing, so it is no `KeyError`
    def __getitem__(self, name: str) -> str:
        """The value of the string by this name, or `Withheld` when the gate kept it back."""
        if name in self._values:
            return self._values[name]

        if name in self._withheld:
            raise Withheld(name, self._listed)

        raise KeyError(name)

    def __iter__(self) -> Iterator[str]:
        """Every name, withheld ones included, in the order the gate gave them."""
        return iter(self._names)

    def __len__(self) -> int:
        """The number of strings the entry holds, withheld ones included."""
        return len(self._names)

    def __contains__(self, name: object) -> bool:
        """Whether the entry holds a string by this name, which reads no value."""
        return name in self._values or name in self._withheld

    def __eq__(self, other: object) -> bool:
        """Whether both hold the same names and values, compared without reading a withheld one.

        A plain mapping can hold no withheld value, so it is equal to one only when none is.
        """
        if isinstance(other, Fields):
            return self._values == other._values and set(self._withheld) == set(other._withheld)

        if isinstance(other, Mapping):
            return not self._withheld and self._values == dict(other)

        return NotImplemented

    def __hash__(self) -> int:
        """A hash over what equality compares."""
        return hash((frozenset(self._values.items()), frozenset(self._withheld)))

    def __repr__(self) -> str:
        """The names, and which of them are withheld, and no value: a repr is what gets logged."""
        return f"Fields(names={self._names!r}, withheld={self._withheld!r})"

    def _but(self, names: Container[str]) -> Fields:
        """The same strings less the ones by these names, as `Entry.custom` hands them out."""
        kept = {name: self._values.get(name) for name in self._names if name not in names}
        return Fields(kept, self._listed)


@dataclass(frozen=True)
class Group:
    """A group, as the gate describes one.

    A listing fills in where it is and what it is called. Reading one fills in the notes as well,
    and only then does `notes` exist: they are free text, which the gate hands out for `read` and
    not for `list`, so a listed group raises `AttributeError` rather than answering `None`. The
    same goes for `etag`, which only a read carries.

    **The tag takes no part in comparing two of these**, here or on any read model: it names the
    version of the node a write may be made against, and two reads of a node that has not changed
    describe the same group whether or not the gate tagged both.
    """

    uuid: str
    name: str
    parent: str | None
    created: datetime | None = None
    modified: datetime | None = None
    read_notes: str | None = field(default=None, repr=False)
    read_etag: str | None = field(default=None, repr=False, compare=False)

    @property
    def etag(self) -> str:
        """The tag the gate read this group with, for `if_match`, once it has been read.

        Opaque, kept exactly as the gate sent it, quotes and all: a write handed it is refused
        with `PreconditionFailed` when the group has changed since, its name, its notes or where
        it is.
        """
        return _tag_of(self.read_etag, "group", self.is_read, "GateClient.group()")

    @property
    def is_root(self) -> bool:
        """The one group with nothing above it, which is how a client finds the top."""
        return self.parent is None

    @property
    def is_read(self) -> bool:
        """Whether this came from reading a group rather than from listing one."""
        return self.read_notes is not None

    @property
    def notes(self) -> str:
        """The notes, when this group has been read."""
        if self.read_notes is None:
            raise AttributeError(
                "this group was listed rather than read, so it has no notes. "
                "Read it with GateClient.group() first."
            )

        return self.read_notes

    @classmethod
    def read(cls, body: dict[str, Any], etag: str | None = None) -> Group:
        """One out of a read, notes and all, with the tag that answer carried, if it carried one.

        **The notes are required**, as the document requires them on every read: told apart by
        whether they were there, a read without them came back as a group that was listed, with
        its tag dropped, and asking it for the notes raised `AttributeError` advising the very
        call that made it, where an answer this client cannot read is a `ProtocolError`.
        """
        return cls(
            uuid=_text(body, "uuid"),
            name=_text(body, "name"),
            parent=_nullable(body, "parent"),
            created=_moment(body.get("created")),
            modified=_moment(body.get("modified")),
            read_notes=_text(body, "notes"),
            read_etag=etag,
        )

    @classmethod
    def listed(cls, body: dict[str, Any]) -> Group:
        """One out of a listing, which carries no notes and no tag, whatever else it holds."""
        return cls(
            uuid=_text(body, "uuid"),
            name=_text(body, "name"),
            parent=_nullable(body, "parent"),
            created=_moment(body.get("created")),
            modified=_moment(body.get("modified")),
        )

    @classmethod
    def listing(cls, body: dict[str, Any]) -> list[Group]:
        """Every group a listing answered with."""
        return [cls.listed(item) for item in _objects(body, "groups")]


def _standard(strings: Fields, name: str) -> str:
    """A standard string as KeePass reads it, or refused where that is unsure.

    **Not held is empty**, as KeePass reads it: its own `ReadSafe` answers "" and its dialog shows
    a blank, so this is "" rather than absent, and absence is kept for what this client never
    read. A string the rule withheld is neither, and `Fields` raises `Withheld` for it.

    **But not held is a question KeePass answers with its own comparison**, which `refs.resolve`
    refuses to guess at, and so does this. KeePass reads the five out of a dictionary ordered by
    the culture's collation, under which a name holding a character the collation ignores, a soft
    hyphen in `Pass­word` among them, is the same name as `Password`, and a file another
    program wrote can hold such a name. So an entry that holds the string under no name spelled
    exactly so, while it holds a name beyond ASCII or with a null in it, which `_collation_may_join`
    asks, raises `AmbiguousName`: "" could stand where
    KeePass shows a value, or where the gate withheld a value, and a withheld value is never
    empty here.
    """
    if name in strings:
        return strings[name]

    if _collation_may_join(strings):
        raise AmbiguousName(
            f"this entry holds no string named exactly {name!r}, and it holds a name beyond "
            f"ASCII or holding a null that KeePass's own comparison may read as {name!r}, which "
            "this will not guess at"
        )

    return ""


def _collation_may_join(names: Iterable[str]) -> bool:
    """Whether a name here could be another to KeePass's collation: beyond ASCII, or with a null.

    .NET Framework's collation gives some characters no weight, so a name holding such a
    character is the same name as the name without it. Beyond ASCII that is a soft hyphen among
    others, and within it the null alone, measured over every ASCII character at every place in
    the five standard names under eight cultures: `Password` with a null inside it is `Password`
    to KeePass's string dictionary.
    """
    return any(not held.isascii() or "\0" in held for held in names)


@dataclass(frozen=True)
class Entry:
    """An entry, with as much of it as the gate was asked for.

    A listing fills in what a listing gives: the identifier, the group, the title, the URL and
    the two times. Reading one fills in `fields`, and only then do `username`, `password`,
    `notes` and `protected` exist at all. Asking for one that was never read raises
    `AttributeError`, which is the point: absence is not emptiness, and a listed entry that
    answered `protected` with nothing would name nothing protected beside a `withheld` title.
    `expires` and `expired` are the same: a listing does not carry an entry's expiry, so a listed
    entry has neither, rather than an expiry that reads as never. `icon`, `icon_name` and
    `icon_sha256` are as well, rather than an icon that reads as KeePass's built-in icon `0`.

    **A value the rule withholds raises `Withheld`** from every one of them, the title and the URL
    of a listed entry as much as the password of a read one, and `withheld` names which. That is
    a protected value whose rule does not grant `P`, and it is never `None` or empty, from an
    attribute, from `fields` or from `custom()`.
    """

    uuid: str
    group: str
    created: datetime | None = None
    modified: datetime | None = None
    fields: Fields | None = None
    #: The names of the strings the database protects, which only a read carries.
    protected_names: tuple[str, ...] | None = None
    #: The title and the URL a listing carried, which is all a listing carries of an entry's
    #: strings. Empty on a read entry, which holds both in `fields` with the rest.
    summary: Fields = field(default_factory=Fields, repr=False)
    expiry: _Expiry | None = field(default=None, repr=False)
    read_icon: _Icon | None = field(default=None, repr=False)
    read_etag: str | None = field(default=None, repr=False, compare=False)

    @property
    def etag(self) -> str:
        """The tag the gate read this entry with, for `if_match`, once it has been read.

        One tag for the entry and everything in it, so a write to one of its fields or attachments
        handed it is refused with `PreconditionFailed` when anything this client may read in the
        entry changed since, not only that field. Opaque, and kept exactly as the gate sent it.
        """
        return _tag_of(self.read_etag, "entry", self.is_read, "GateClient.entry()")

    @property
    def title(self) -> str:
        """The title, listed or read: empty for an entry that holds none."""
        return self._shown(TITLE)

    @property
    def url(self) -> str:
        """The URL, listed or read: empty for an entry that holds none."""
        return self._shown(URL)

    @property
    def withheld(self) -> tuple[str, ...]:
        """The names of the values the gate withheld, so a caller can ask rather than catch."""
        return self._strings.withheld

    @property
    def expires(self) -> datetime | None:
        """When the entry expires, in UTC, or `None` when it does not, once it has been read."""
        if self.expiry is None:
            raise AttributeError(
                "this entry was listed rather than read, so its expiry is not known. "
                "Read it with GateClient.entry() first."
            )

        return self.expiry.when

    @property
    def expired(self) -> bool:
        """Whether the entry has expired, on this machine's clock, once it has been read.

        As KeePass judges one, and as `pykeepass` answers the same question: it expires, and its
        moment is now or earlier. A listing asked to leave expired entries out is judged by the
        gate on its own clock, which is this machine's too unless something is tunneling.
        """
        when = self.expires
        return when is not None and when <= datetime.now(UTC)

    @property
    def icon(self) -> str:
        """The icon, once read: `0` to `68` for a built-in icon, or a custom icon's identifier.

        Text, as `pykeepass` answers a built-in icon, and `create_entry` and `update_entry` take
        it back as their `icon`. Beside a custom icon, `pykeepass` answers the built-in icon stored
        with it. An identifier is in upper case here, and the gate takes either case, so it is
        compared without case.
        """
        return self._icon.icon

    @property
    def icon_name(self) -> str | None:
        """The name of the custom icon, once read, or `None` for an icon without a name."""
        return self._icon.name

    @property
    def icon_sha256(self) -> str | None:
        """The SHA-256 of the custom icon's picture in hex, once read, or `None` if built in.

        The gate does not serve the picture itself. KeePass encodes an icon added in its own
        dialogs again, so the digest of such an icon is not that of the file it was made from.
        """
        return self._icon.sha256

    @property
    def protected(self) -> tuple[str, ...]:
        """The names of the strings the database protects, once this entry has been read."""
        if self.protected_names is None:
            raise AttributeError(
                "this entry was listed rather than read, so which of its strings are protected is "
                "not known here. Read it with GateClient.entry() first."
            )

        return self.protected_names

    @property
    def username(self) -> str:
        """The user name, when this entry has been read."""
        return self._field(USERNAME)

    @property
    def password(self) -> str:
        """The password, when this entry has been read."""
        return self._field(PASSWORD)

    @property
    def notes(self) -> str:
        """The notes, when this entry has been read."""
        return self._field(NOTES)

    @property
    def is_read(self) -> bool:
        """Whether this came from reading an entry rather than from listing one."""
        return self.fields is not None

    def custom(self) -> Fields:
        """Every string but the five standard ones, withheld ones kept as `fields` keeps them."""
        if self.fields is None:
            raise AttributeError("this entry was listed rather than read, so it holds no fields")

        return self.fields._but(STANDARD)

    @property
    def _strings(self) -> Fields:
        """The strings the gate sent for this entry: every one when read, two when listed."""
        return self.summary if self.fields is None else self.fields

    @property
    def _icon(self) -> _Icon:
        """The icon as a read carried it, which a listing does not."""
        if self.read_icon is None:
            raise AttributeError(
                "this entry was listed rather than read, so its icon is not known. "
                "Read it with GateClient.entry() first."
            )

        return self.read_icon

    def _shown(self, name: str) -> str:
        """A string a listing carries as well as a read, from whichever this came from."""
        # A listing always carries both, so only a read can lack either, and that is read as
        # `_field` reads the other three.
        return _standard(self._strings, name)

    def _field(self, name: str) -> str:
        if self.fields is None:
            raise AttributeError(
                f"this entry was listed rather than read, so it has no {name}. "
                "Read it with GateClient.entry() first."
            )

        return _standard(self.fields, name)

    @classmethod
    def listing(cls, body: dict[str, Any]) -> list[Entry]:
        """Every entry a listing answered with."""
        return [cls.listed(item) for item in _objects(body, "entries")]

    @classmethod
    def listed(cls, body: dict[str, Any]) -> Entry:
        """One out of a listing, which carries no values beyond a title and a URL."""
        # A protected title or URL comes back as `null` when no rule this client holds on the
        # entry carries `P` beside `list` or `read`, which `Fields` keeps as a name whose value
        # is withheld rather than as the word "None" or as nothing.
        summary = {TITLE: _nullable(body, "title"), URL: _nullable(body, "url")}

        return cls(
            uuid=_text(body, "uuid"),
            group=_text(body, "group"),
            created=_moment(body.get("created")),
            modified=_moment(body.get("modified")),
            summary=Fields(summary, listed=True),
        )

    @classmethod
    def read(cls, body: dict[str, Any], etag: str | None = None) -> Entry:
        """One out of a read, which carries every string the entry holds, by name, and its tag."""
        # A `null` is a protected value this client may not read, which `Fields` keeps as a name
        # with no value behind it: never the word "None", and never an empty string.
        return cls(
            uuid=_text(body, "uuid"),
            group=_text(body, "group"),
            created=_moment(body.get("created")),
            modified=_moment(body.get("modified")),
            fields=Fields(_strings(body, "fields")),
            protected_names=_names(body, "protected"),
            expiry=_expiry(body),
            read_icon=_Icon(
                icon=_text(body, "icon"),
                name=_nullable(body, "iconName"),
                sha256=_nullable(body, "iconSha256"),
            ),
            read_etag=etag,
        )


@dataclass(frozen=True)
class Field:
    """One of an entry's strings, named, with its value once it has been read on its own route.

    A listing of an entry's fields names them and shows which are protected, and nothing more, so a
    listed field has no `value` at all: asking raises `AttributeError`, as asking a listed entry for
    its password does. A field read on its own route has one, unless the rule withholds it, and then
    `withheld` is true and `value` raises `Withheld`, never `None` or an empty string.
    """

    name: str
    protected: bool
    #: Whether the gate withheld the value: the database protects it and the rule that let this
    #: client read the entry does not grant `P`. Asked without a `try`, where `value` raises.
    withheld: bool = False
    _value: str | None = field(default=None, repr=False)
    read_etag: str | None = field(default=None, repr=False, compare=False)

    @property
    def etag(self) -> str:
        """The tag of the entry holding this field, as its read or its listing carried it.

        The entry's rather than the field's own, because a field is not a node: the entry answers
        for it, as the rules do. Both routes a field comes from are about one entry, so the gate
        tags either, and one that came without a tag came to a client the gate hands none to.
        """
        return _tag_of(self.read_etag, "field", True, "GateClient.field()")

    @property
    def value(self) -> str:
        """The value, once read, unless the rule withheld it."""
        if self.withheld:
            raise Withheld(self.name)

        if self._value is None:
            raise AttributeError(
                f"the field {self.name!r} was listed rather than read, so it has no value. "
                "Read it with GateClient.field() first."
            )

        return self._value

    @property
    def is_read(self) -> bool:
        """Whether this came from reading the field on its own route rather than from a listing.

        A withheld value was read and refused, so it counts as read, and `withheld` marks that its
        value is not here. `protected` does not tell the two apart: a protected value this client
        may read and one it may not are both protected.
        """
        return self.withheld or self._value is not None

    @classmethod
    def listing(cls, body: dict[str, Any], etag: str | None = None) -> list[Field]:
        """The names a listing answered with, which carries no values.

        With the tag of the entry the listing was answered with, when it carried one: the entry
        answers for its fields, so a client that may list them and take one off names that tag in
        its `if_match` without reading any of them. The answer names every field the entry holds.
        """
        return [
            cls(name=_text(item, "name"), protected=_flag(item, "protected"), read_etag=etag)
            for item in _objects(body, "fields")
        ]

    @classmethod
    def read(cls, body: dict[str, Any], etag: str | None = None) -> Field:
        """One string's value, read on its own, with the tag of the entry holding it."""
        # The gate answers a protected value this client may not read with `null`, which is
        # `withheld` here rather than a value of `None` or the word "None".
        value = _nullable(body, "value")

        return cls(
            name=_text(body, "name"),
            protected=_flag(body, "protected"),
            withheld=value is None,
            _value=value,
            read_etag=etag,
        )


@dataclass(frozen=True)
class Attachment:
    """One of an entry's attachments, named and sized, with its bytes when they were asked for.

    A listing carries no bytes, so a listed attachment has no `content` at all: asking raises
    `AttributeError`, as asking a listed field for its value does, rather than answering `None`.
    """

    name: str
    size: int
    #: Left out of the repr, which prints the name and the size: an attachment is a key or a
    #: recovery file as often as anything, and a repr is what a log line or a traceback carries.
    _content: bytes | None = field(default=None, repr=False)
    read_etag: str | None = field(default=None, repr=False, compare=False)

    @property
    def content(self) -> bytes:
        """The bytes, once this attachment has been read on its own route."""
        if self._content is None:
            raise AttributeError(
                f"the attachment {self.name!r} was listed rather than read, so it has no content. "
                "Read it with GateClient.attachment() first."
            )

        return self._content

    @property
    def etag(self) -> str:
        """The tag of the entry holding this attachment, as its read or its listing carried it.

        Either route is about one entry, as both routes of a field are, `Field.etag`.
        """
        return _tag_of(self.read_etag, "attachment", True, "GateClient.attachment()")

    @property
    def is_read(self) -> bool:
        """Whether the bytes were fetched, as opposed to only the name and the size."""
        return self._content is not None

    @classmethod
    def listing(cls, body: dict[str, Any], etag: str | None = None) -> list[Attachment]:
        """The names and sizes a listing answered with, never the contents.

        With the tag of the entry the listing was answered with, when it carried one, as
        `Field.listing` takes it.
        """
        return [
            cls(name=_text(item, "name"), size=_size(item, "size"), read_etag=etag)
            for item in _objects(body, "attachments")
        ]

    @classmethod
    def read(cls, body: dict[str, Any], etag: str | None = None) -> Attachment:
        """One attachment, contents and all, with the tag of the entry holding it."""
        return cls(
            name=_text(body, "name"),
            size=_size(body, "size"),
            _content=_content(body.get("content")),
            read_etag=etag,
        )


@dataclass(frozen=True)
class Identity:
    """This client's identity, as the database it reached admitted it.

    Everything here was settled when the connection was admitted, out of this client's own
    admission record. `profiles` are the ones the rules are asked about for it now: the ones the
    record holds that the database still names. `removed_profiles` are the rest, which grant
    nothing until the operator names them again. Pairing, or the last renewal, stored what was
    approved at the time, and this is what holds now, which is why the two can differ.
    """

    subject: str
    #: The key the operator knows this client by, in lower case hex: the gate assigns it when the
    #: client pairs, keeps it through every renewal and hands it over in the answers to both, and
    #: answers it here. A program compares it and never computes it. The KPG tab counts and tells
    #: clients apart by it, since a name is the client's own choice and need not be unique.
    client_key: str
    #: SHA-256 over the certificate this connection presented, in lower case hex, which a renewal
    #: changes and the audit names it by.
    admission_key: str
    #: When the certificate stops being admitted, in UTC.
    expires: datetime
    profiles: tuple[str, ...]
    removed_profiles: tuple[str, ...]

    @classmethod
    def of(cls, body: dict[str, Any]) -> Identity:
        """Read one out of an answer, which carries every member or is not one this reads."""
        expires = _moment(body.get("expires"))
        if expires is None:
            raise ProtocolError(
                "the gate sent the expiry of this client's certificate in a form this client "
                "cannot read"
            )

        return cls(
            subject=_text(body, "subject"),
            client_key=_text(body, "clientKey"),
            admission_key=_text(body, "admissionKey"),
            expires=expires,
            profiles=_names(body, "profiles"),
            removed_profiles=_names(body, "removedProfiles"),
        )


#: The notation a rule is shown in on the KPG tab, one letter for each verb and switch in this
#: order, and a dot for each one a rule does not hold.
MASK = "CRUSDLAP"

#: The six letters that are verbs, which come first. `A` and `P` are switches, which set how far the
#: verbs of the same rule reach and grant nothing on their own.
VERBS = MASK[:6]

#: The two verbs that remove, which no switch qualifies: `strip` and `delete`.
_REMOVALS = "SD"


def _mask(value: object) -> bool:
    """Whether this is a mask as the gate writes one: each letter in its place, or a dot."""
    return (
        isinstance(value, str)
        and len(value) == len(MASK)
        and all(said in (letter, ".") for said, letter in zip(value, MASK, strict=True))
    )


@dataclass(frozen=True)
# codeql[py/equals-hash-mismatch] `@dataclass` makes its `__eq__`, over what `__hash__` reads
class Access:
    """The rights the rules grant a client at a group or entry, one mask for each profile it holds.

    A mask is in the notation the KPG tab shows a rule in, `CRUSDLAP` with a dot for each verb or
    switch the profile is not granted there, and eight dots for a profile granted nothing there.
    It is what the rules grant at the node rather than the rule as the tab shows it, or which
    operations would succeed there: a switch beside only `S` or `D` is left out, since removing
    takes what a switch qualifies without asking it, and `D` is the node's own rule, which
    `allows` explains. The profiles are those the rules are asked about for this client, which
    `Identity.profiles` lists.

    **One mask per profile, because a switch belongs to its rule.** One profile's `R` and another's
    `P` do not add up to reading a protected value, so a question about a verb and a switch is a
    question about one mask at a time, which is what `allows` asks. An entry's title and URL are
    the exception: where either is protected, the gate serves it to a client holding `R` in one
    mask and `L` with `P` in another, since a listing shows that client both.

    **Beside the masks, whether the node refuses every profile it does not name**, which is
    `sealed`. A client is told only its own masks, so they cannot show it: a group that lets
    through whatever a rule above comes to grant another profile and a group that refuses it give
    this client the same masks.
    """

    #: Each profile's mask, by the profile's name.
    grants: Mapping[str, str]
    #: Whether the node's own rules refuse every profile they do not name, which is the KPG tab's
    #: **Refuse any profile not named here** on that node, its third mark and a setting whose
    #: record is missing or unreadable counted as ticked. Then a grant made above the node reaches
    #: no profile the node does not name, there or below, though a node below that names such a
    #: profile grants what its own rule grants.
    #: About this node alone: `False` under a group that refuses, unless this node refuses too.
    #: Every answer from the gate carries it; made by hand, an `Access` is not sealed unless told.
    sealed: bool = False

    def allows(self, letters: str) -> bool:
        """Whether some one profile's mask here holds every one of these letters.

        `"RP"` asks whether this client may read the protected values here, `"CA"` whether it may
        add an attachment to this entry, and `"C"` whether it may add to this group. Each mask is
        asked on its own, so a profile granting `R` and another granting `P` answer no: the gate
        refuses that read, because a switch reaches only the verbs of its own rule. It does serve
        a protected title or URL to a client holding `R` in one mask and `L` with `P` in another,
        which a listing shows it as well, so for those `allows("RP") or allows("LP")` beside
        `allows("R")` is the question.

        **A switch has no bearing on a removal**, which shows nobody anything, and a rule that may
        remove an entry already takes everything in it: the gate asks no switch of `S` or `D`, and
        reports none beside them alone. So `"SA"`, which asks whether this client may strip an
        attachment here, is answered by `S`, and a switch named beside only `S` or `D` is not asked.

        **Removing the node itself is a question this cannot answer alone.** `D` here means that the
        rule at this node allows removals. A removal is asked of the group the node would leave as
        well, so it needs a `D` from the same profile in that group's answer too.

        The letters are the mask's own, in any order, and at least one of them a verb: a switch on
        its own grants nothing, so asking about one alone would be answered by nothing the gate
        does. Anything else is a `ValueError`.
        """
        if not letters or any(letter not in MASK for letter in letters):
            raise ValueError(
                f"{letters!r} is not a question about a mask: name letters out of {MASK!r}"
            )

        if not any(letter in VERBS for letter in letters):
            raise ValueError(
                f"{letters!r} names switches alone, which grant nothing: name the verb they "
                f"qualify as well, as in 'RP'"
            )

        verbs = [letter for letter in letters if letter in VERBS]
        if all(verb in _REMOVALS for verb in verbs):
            letters = "".join(verbs)

        return any(all(letter in mask for letter in letters) for mask in self.grants.values())

    @classmethod
    def of(cls, body: dict[str, Any]) -> Access:
        """An `Access` read out of an answer, or a `ProtocolError`.

        `grants` has to be an object holding every mask as the gate writes it, and `sealed` has
        to be true or false, as the document declares them. An answer without `sealed` is an
        answer this client cannot read rather than an answer it reads as not sealed: a gate this
        client works with always sends it.
        """
        grants = body.get("grants")
        if not isinstance(grants, dict) or not all(_mask(mask) for mask in grants.values()):
            raise ProtocolError("the gate's answer has no grants this client can read")

        return cls(grants=MappingProxyType(dict(grants)), sealed=_flag(body, "sealed"))

    def __hash__(self) -> int:
        """A hash over what equality compares."""
        return hash((frozenset(self.grants.items()), self.sealed))

    def __repr__(self) -> str:
        """The masks by profile and the seal: what a client may do there, and no value."""
        return f"Access(grants={dict(self.grants)!r}, sealed={self.sealed!r})"
