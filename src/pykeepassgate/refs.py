"""Field references and placeholders, followed as KeePass follows them, under this client's rules.

The gate serves a value as the entry stores it and never compiles it (`openapi.yaml` §512): KeePass
resolves a reference against the whole open database, which knows nothing about the rules. This
compiles one on this side instead, and every entry it reads to do so is a request of its own, which
the rules decide and the audit records like any other. So `resolve` gives what KeePass would give
for a value, or raises: it never hands back text KeePass would have changed, but for two kinds of
text it leaves as they are, `%NAME%` and a placeholder another plugin adds, which KeePass replaces
out of the machine it runs on and out of that plugin. The paragraph on what it leaves names both.

**What it follows.** A reference by identifier, `{REF:<T|U|P|A|N|I>@I:<uuid>}`, and the
placeholders for the entry's own strings, `{TITLE}`, `{USERNAME}`, `{PASSWORD}`, `{URL}`, `{NOTES}`
and `{S:<name>}`, in any case. A value a reference or a placeholder stands for is compiled again in
the context of the entry it came from, as KeePass does, so a reference to a reference is followed
too, as far as KeePass follows it.

**What it refuses, with `Unresolved`.** A reference that searches by anything but a whole
identifier: KeePass takes the first match in the whole database, and a search through the gate would
see only what this client may list, so the two could answer with different secrets. A reference
whose identifier an earlier replacement put there, since a value would then be sent to the gate as
the name of an entry. A reference to an entry this client cannot read, since the gate answers one
that is not there, one in the recycle bin, which the API does not serve though KeePass follows a
reference into it, and one it may not reach alike. Every other placeholder KeePass replaces, from
`{UUID}` to `{CMD:...}`, listed in `REFUSED`, and one of those an earlier replacement made, which
KeePass replaces or leaves as text by where in its own order the placeholder's step falls.
References that go round in a circle or further than KeePass follows, where KeePass gives up at the
deepest level and answers that value as empty, keeping the text around it: this refuses the whole
value rather than give that. And a value that takes more work than `SECONDS` and `CHARACTERS`
allow, which KeePass would go on with. **And what it refuses with `AmbiguousName`**: a placeholder
whose name matches a field only when letters beyond ASCII are compared without their case, which is
a comparison KeePass makes its own way, and a standard string the entry holds under no name spelled
exactly so while it holds a name beyond ASCII or with a null in it, which KeePass's collation may
read as that string. A value it may not read, behind a reference or a placeholder, raises
`Withheld`.

**What it leaves as it is.** Braces that name nothing KeePass knows, which are ordinary in a
generated password, and a reference too malformed for KeePass to read, both as KeePass leaves them.
And `%NAME%`, which KeePass replaces with the environment variable of that name on the machine it
runs on: that is a fact about that machine rather than about the database, so it stays as text here.
A placeholder another plugin installed in KeePass adds is unknown here, and stays as text too.

**Pinned against KeePass's own compiler.** `tests/Shared/ReferenceVectors.json` holds what
`SprEngine` makes of every case, regenerated from KeePass by `ReferenceVectorsTests`, and the
client's tests hold this to the same file. The order things are done in is KeePass's for the same
reason: the entry's strings first, in the order the gate lists them, then the references, at most
twenty to a value, then the checks for what it refuses, after each step, since one replacement can
make a placeholder out of the text around it.
"""

from __future__ import annotations

import string
import time
from dataclasses import dataclass, field
from typing import Protocol

from . import transport
from .errors import AmbiguousName, RouteRefused, Unresolved, Withheld
from .model import (
    NOTES,
    PASSWORD,
    STANDARD,
    TITLE,
    URL,
    USERNAME,
    Entry,
    Fields,
    _collation_may_join,
)

#: How deep KeePass compiles a value before it gives up and answers that value as empty, which is
#: where a cycle ends in KeePass: `SprEngine.MaxRecursionDepth`. Each value a placeholder or a
#: reference stands for is compiled one level below the value it is in.
DEPTH = 12

#: How many references KeePass looks at in one value, the loop in `FillRefPlaceholders`, counting
#: the ones it skips; one after them is left as text there, and so here.
REFERENCES = 20

#: The seconds of this thread's processor time one resolution may take, every string of an
#: entry together. Strings that name each other in wide layers inside `DEPTH` are compiled once for
#: every path through them, and every compilation looks for every name its entry holds, so a few
#: hundred characters can take hours. Past this, `Unresolved`, which KeePass would not raise.
#: Processor time, since a wait for the gate or for the operator is no work of this client's.
SECONDS = 5.0

#: The characters the values of one resolution may come to, counted as each is compiled, so a
#: string named by another counts again there: a note of 1 MiB named twenty times. This is what
#: bounds the memory a resolution takes. Past it, `Unresolved` as well.
CHARACTERS = 4 * 1024 * 1024

#: What each letter of a reference asks for, which `I`, the entry's identifier, completes.
WANTED = {"T": TITLE, "U": USERNAME, "P": PASSWORD, "A": URL, "N": NOTES}

# KeePass's own placeholders below, named the way KeePass names them.
# cspell:ignore APPDIR DIRSEP DOCDIR GOOGLECHROME GROUPPATH HMACOTP INTERNETEXPLORER PICKCHARS
# cspell:ignore PICKPASSWORDCHARS RMVSCM SELPATH TIMEOTP USERINFO

#: Every placeholder KeePass 2.61.1 replaces that this does not follow, read off `SprEngine`,
#: `EntryUtil` and `AppLocator`, and the start of each one that takes parameters. Some answer out
#: of what this client cannot see: the machine KeePass runs on, its clock, its clipboard, the group
#: selected in its window. Some act rather than answer: running a command, generating a password,
#: showing a dialog, setting the clipboard. And the rest, an entry's identifier, the parts of its
#: URL, its group, a comment or a text transformation, are outside what this was given to follow.
#: Each is refused rather than left as text KeePass would have changed.
REFUSED = (
    "{C:",
    "{CMD:",
    "{T-CONV:",
    "{T-REPLACE-RX:",
    "{CLIPBOARD-SET:",
    "{CLIPBOARD}",
    "{INTERNETEXPLORER}",
    "{FIREFOX}",
    "{OPERA}",
    "{GOOGLECHROME}",
    "{SAFARI}",
    "{EDGE}",
    "{PICKPASSWORDCHARS",
    "{PICKCHARS",
    "{PICKFIELD}",
    "{URL:RMVSCM}",
    "{URL:SCM}",
    "{URL:HOST}",
    "{URL:PORT}",
    "{URL:PATH}",
    "{URL:QUERY}",
    "{URL:USERINFO}",
    "{URL:USERNAME}",
    "{URL:PASSWORD}",
    "{UUID}",
    "{PASSWORD_ENC}",
    "{GROUP}",
    "{GROUP_PATH}",
    "{GROUPPATH}",
    "{GROUP_NOTES}",
    "{GROUP_SEL}",
    "{GROUP_SEL_PATH}",
    "{GROUP_SELPATH}",
    "{GROUP_SEL_NOTES}",
    "{APPDIR}",
    "{ENV_DIRSEP}",
    "{ENV_PROGRAMFILES_X86}",
    "{DOCDIR}",
    "{DB_PATH}",
    "{DB_DIR}",
    "{DB_NAME}",
    "{DB_BASENAME}",
    "{DB_EXT}",
    "{CLEARFIELD}",
    "{DT_SIMPLE}",
    "{DT_YEAR}",
    "{DT_MONTH}",
    "{DT_DAY}",
    "{DT_HOUR}",
    "{DT_MINUTE}",
    "{DT_SECOND}",
    "{DT_UTC_SIMPLE}",
    "{DT_UTC_YEAR}",
    "{DT_UTC_MONTH}",
    "{DT_UTC_DAY}",
    "{DT_UTC_HOUR}",
    "{DT_UTC_MINUTE}",
    "{DT_UTC_SECOND}",
    "{BASE}",
    "{BASE:RMVSCM}",
    "{BASE:SCM}",
    "{BASE:HOST}",
    "{BASE:PORT}",
    "{BASE:PATH}",
    "{BASE:QUERY}",
    "{BASE:USERINFO}",
    "{BASE:USERNAME}",
    "{BASE:PASSWORD}",
    "{NEWPASSWORD",
    "{HMACOTP}",
    "{TIMEOTP}",
)

#: What is looked for again after each replacement, since a replacement can make a placeholder out
#: of the text around it: every placeholder in `REFUSED`, which KeePass replaces or leaves as text
#: by where in its own order that placeholder's step falls, and `{URL}`, which KeePass compiles
#: again after the entry's strings, so that a `{URL}` a replacement made is replaced there too.
LATE = (*REFUSED, "{URL}")


class Entries(Protocol):
    """What the resolver reads other entries through, which `GateClient` is."""

    def entry(
        self, uuid: str, *, max_response_kilobytes: int | transport.Keep = transport.KEEP
    ) -> Entry:
        """One entry, read, by its identifier, taking that much of the answer."""


def resolve(
    client: Entries,
    entry: Entry,
    value: str,
    *,
    max_response_kilobytes: int | transport.Keep = transport.KEEP,
) -> str:
    """What KeePass would give for this value of this entry, or a refusal saying why not.

    `entry` is the entry the value came from, read rather than listed, since the placeholders for
    its own strings are answered out of it: a listed one raises `AttributeError`, as asking it for
    a string does. `client` reads every entry a reference names, with `GateClient.entry`, but for
    `entry` itself, which a reference to it is answered out of rather than read again.

    `max_response_kilobytes` is how much of its answer each of those reads takes, handed to
    `GateClient.entry` as given, and `KEEP` is the client's own: an entry a reference names can
    be as large as any other, and the caller that raised the limit to read `entry` has the same
    reason to raise it here. A limit that could not work is refused with `ValueError` before
    anything is resolved, whether or not the value names another entry.

    A value with nothing in it KeePass could replace comes back as it is, and nothing is asked.

    **The result can hold a password of any entry `client` may read**, chosen by whoever may
    change `entry`. `resolve_entry` marks such a string `protected`, which this cannot.
    """
    _limit(max_response_kilobytes)
    _fields(entry)
    if not _might_change(value):
        return value

    return _Resolution(client, entry, max_response_kilobytes).resolved(value, entry)[0]


@dataclass(frozen=True)
class Resolved:
    """One of an entry's strings as KeePass would give it, and whether it holds a protected value.

    `protected` is about what went into the value as well as where it is stored: a URL holding
    `{REF:P@I:<uuid>}` comes out holding a password, and is protected here though the database
    does not protect the URL. So is a string the database protects, whatever it names. Printed
    without its value, as everything this client hands back is.
    """

    value: str = field(repr=False)
    protected: bool


def resolve_entry(
    client: Entries,
    entry: Entry,
    *,
    max_response_kilobytes: int | transport.Keep = transport.KEEP,
) -> dict[str, Resolved]:
    """Every string of a read entry as KeePass would give it, in one resolution, by its name.

    One moment, as KeePass compiles every string out of the one database it holds: each entry a
    reference names is read once for all of them, and `entry` never again, so no two strings, and
    no string and a reference to its own entry, answer out of two versions of one entry. Each
    string keeps a reference cache of its own, as KeePass gives each value a context of its own, and
    all of them share `SECONDS` and `CHARACTERS`. A string the rule withholds is left out, as
    `withheld` names it, and the first string that cannot be given raises, naming that string, with
    nothing given. `max_response_kilobytes` is `resolve`'s, for every entry read on the way.
    """
    _limit(max_response_kilobytes)
    fields = _fields(entry)
    resolution = _Resolution(client, entry, max_response_kilobytes)
    given: dict[str, Resolved] = {}
    for name in fields:
        if name in entry.withheld:
            continue

        stored = fields[name]
        try:
            value, borrowed = (
                resolution.resolved(stored, entry) if _might_change(stored) else (stored, False)
            )
        except (AmbiguousName, Unresolved, Withheld) as refused:
            refused.args = (f"{name!r} cannot be given: {refused}",)
            raise

        given[name] = Resolved(value, borrowed or name in entry.protected)

    return given


def _limit(given: int | transport.Keep) -> None:
    """Refuse a limit no read could take, where it is given rather than at the first reference.

    The client refuses it as well, at the read it is handed to, which a value naming no other
    entry never reaches: refused there alone, a limit that could not work would pass or fail by
    what the value happens to hold.
    """
    if not isinstance(given, transport.Keep):
        transport.response_limit(given)


def _fields(entry: Entry) -> Fields:
    """An entry's strings, which only a read entry carries."""
    if entry.fields is None:
        raise AttributeError(
            "this entry was listed rather than read, so the placeholders for its strings cannot "
            "be answered: read it with GateClient.entry() first"
        )

    return entry.fields


def _might_change(value: str) -> bool:
    """Whether KeePass would compile this at all: a brace before a later one, or two percent signs.

    `SprEngine.MightChange`, which is how KeePass decides not to start.
    """
    opened = value.find("{")
    percent = value.find("%")
    return (0 <= opened < value.rfind("}")) or (0 <= percent < value.rfind("%"))


#: ASCII's lower case letters to their upper case, which is all `_fold` changes. A table, so that
#: folding is the interpreter's work rather than a step of Python's for every character: a value is
#: folded again at every step of its compilation.
_ASCII_UPPER = str.maketrans(string.ascii_lowercase, string.ascii_uppercase)


def _fold(text: str) -> str:
    """Text as KeePass compares it without case, for the letters this can be sure of: ASCII's."""
    return text.translate(_ASCII_UPPER)


class _WideLetters(dict[int, int]):
    """What `_wide` makes of each character, worked out the first time the character is folded.

    Each letter is folded through its upper case where that is one letter, and otherwise through
    its lower case: a Greek letter with an iota subscript has an upper case of two letters, and
    .NET Framework still joins it with its title case form, which shares its lower case. So two
    letters KeePass reads as one always fold to one here, measured over every character .NET
    Framework's `char.ToUpperInvariant` changes; this joins some it keeps apart as well, which only
    ever refuses more. A letter beyond ASCII never becomes one inside it here: KeePass does not
    read an i with no dot as an `I` or a long s as an `S`, which `ReferenceVectors.json` shows, so
    neither may this.
    """

    def __missing__(self, code: int) -> int:
        letter = chr(code)
        folded = code
        for cased in (letter.upper(), letter.lower()):
            if len(cased) == 1 and (letter.isascii() or not cased.isascii()):
                folded = ord(cased)
                break

        self[code] = folded
        return folded


_WIDE = _WideLetters()


def _wide(text: str) -> str:
    """Text with the case taken off every letter that has a case, beyond ASCII: `_WideLetters`."""
    return text.translate(_WIDE)


def _present(folded: str, wide: str, placeholder: str) -> list[int]:
    """Where the placeholder is in a text, compared without case as KeePass compares.

    `folded` and `wide` are the text as `_fold` and `_wide` make it, which the caller keeps from
    one placeholder to the next rather than this making them again for each. For ASCII the answer
    is certain. Beyond it, `_wide` finds every spelling a comparison without case could take for
    the placeholder, and one that `_fold` does not also find is a spelling whose fate is KeePass's
    own comparison to decide, which this will not guess at. **Where they are found is compared,
    not how many**: a placeholder that begins with what it ends with can be found at different
    places the same number of times, and KeePass replaces the first it finds.
    """
    found = _found(folded, _fold(placeholder))
    if _found(wide, _wide(placeholder)) != found:
        raise AmbiguousName(
            f"{placeholder} is spelled here in a case other than the field's, in letters beyond "
            "ASCII, and whether KeePass reads the two as one name is its own comparison to make"
        )

    return found


def _found(text: str, wanted: str) -> list[int]:
    """Where `_splice` replaces, left to right and each past the last: KeePass's order."""
    found: list[int] = []
    position = text.find(wanted)
    while position >= 0:
        found.append(position)
        position = text.find(wanted, position + len(wanted))

    return found


def _splice(text: str, found: list[int], length: int, value: str) -> str:
    """The text with `value` in place of `length` characters at each place `_found` found.

    Every occurrence of a placeholder, in any case, replaced: `StrUtil.ReplaceCaseInsensitive`.
    Left to right, and the search goes on after what was put in, so a value is never searched for
    the placeholder it replaced. So every occurrence is found in the text as it was, folded, since
    `_fold` and `_wide` keep each character where it is, which is also why splicing the folded
    text gives what folding the spliced text would: each placeholder is found in a folded copy
    kept beside the text rather than in the text folded again, which took a pass over the whole
    text for every name an entry holds. **Refused with `Unresolved`** once the text would come to
    more than `CHARACTERS`, before it is made.
    """
    pieces: list[str] = []
    made = 0
    position = 0
    for at in found:
        made += at - position + len(value)
        if made > CHARACTERS:
            raise Unresolved(_TOO_LONG)

        pieces += (text[position:at], value)
        position = at + length

    pieces.append(text[position:])
    return "".join(pieces)


#: The reason `Unresolved` gives for a resolution that goes through more than `CHARACTERS`.
_TOO_LONG = (
    f"working this out goes through more than {CHARACTERS} characters, counting a string again "
    "each time another one names it, which KeePass would go on with and this client will not"
)


class _Resolution:
    """Values of one entry being resolved: what they have read, and what each is in the middle of.

    KeePass compiles a value inside one context that every value it compiles on the way shares, and
    this is that context. `cache` is KeePass's reference cache, each reference and what it came to,
    which it puts back into every value from then on before it looks for another; it decides how
    many references a value can hold, so it is kept rather than left out. `path` is the fields being
    compiled, outermost first, which is how a circle is seen when KeePass would only run out of
    depth, and `protected` whether a value the database protects went in. Each is the value's own,
    begun again by `resolved`. `ends` and `characters` are the resolution's, which `SECONDS` and
    `CHARACTERS` bound over every value it is asked for. So is `read`, since one resolution is one
    moment: each entry a reference named, and the entry the values came from, from the start, so
    that a reference to it is answered out of the read the caller holds. `limit` is how much of its
    answer each of those reads takes, as the caller gave it.
    """

    def __init__(self, client: Entries, entry: Entry, limit: int | transport.Keep) -> None:
        self._client = client
        self._limit = limit
        self._read: dict[str, Entry] = {entry.uuid.upper(): entry}
        self._cache: list[tuple[str, str]] = []
        self._path: list[tuple[str, str]] = []
        self._ends = time.thread_time() + SECONDS
        self._characters = 0
        self._protected = False

    def resolved(self, value: str, entry: Entry) -> tuple[str, bool]:
        """One value as KeePass would give it, and whether a protected value went into it."""
        self._cache, self._path = [], []
        self._protected = False
        return self.compile(value, entry, 0), self._protected

    def compile(self, text: str, entry: Entry, level: int) -> str:
        """What `SprEngine.CompileInternal` makes of this text, for what this follows."""
        if level >= DEPTH:
            raise Unresolved(
                f"the references and placeholders in this value go {DEPTH} deep, where KeePass "
                "stops following them and answers the deepest as empty, keeping the text around "
                "it, which this will not give as an answer"
            )

        self._within()
        _refuse(text, REFUSED)
        stored = text
        text = self._strings(text, entry, level)
        _refuse(text, LATE, made=True)
        text = self._references(text, stored, level)
        _refuse(text, LATE, made=True)

        self._characters += len(text)
        if self._characters > CHARACTERS:
            raise Unresolved(_TOO_LONG)

        return text

    def _within(self) -> None:
        """Refuse to go on once this resolution has taken `SECONDS`."""
        if time.thread_time() > self._ends:
            raise Unresolved(
                f"working this out takes more than {SECONDS:g} seconds of processor time, which "
                "KeePass would go on with and this client will not: strings that name each other "
                "in wide layers take a step for every path through them"
            )

    def _strings(self, text: str, entry: Entry, level: int) -> str:
        """The placeholders for the entry's own strings: `FillEntryStrings`.

        In the order KeePass keeps the strings, which is the order the gate lists them in, and then
        the standard ones the entry does not hold, whose placeholders stand for nothing. What one
        stands for is worked out only when it is there, as KeePass does, so a string nothing names
        is never read, and one withheld that nothing names raises nothing.
        """
        fields = _fields(entry)
        names = [*fields, *(name for name in STANDARD if name not in fields)]

        folded, wide = _fold(text), _wide(text)
        for name in names:
            self._within()
            placeholder = "{" + name + "}" if name in STANDARD else "{S:" + name + "}"
            found = _present(folded, wide, placeholder)
            if found:
                spelled = text[found[0] : found[0] + len(placeholder)]
                value = self._compiled(entry, name, spelled, level)
                text = _splice(text, found, len(placeholder), value)
                folded = _splice(folded, found, len(placeholder), _fold(value))
                wide = _splice(wide, found, len(placeholder), _wide(value))

        return text

    def _compiled(self, entry: Entry, name: str, through: str, level: int) -> str:
        """One of an entry's strings, compiled in its own entry one level down.

        Read the way KeePass reads one, as empty when the entry does not hold it. One the rule
        withholds is not empty, and raises `Withheld` naming what stood for it.

        **Not held is a question KeePass answers with its own comparison** for the five standard
        strings: it reads them out of a dictionary ordered by the current culture's collation,
        under which a name holding a character that collation ignores, a soft hyphen in
        `Pass­word` for one, is the same name as `Password`. A file another program wrote can
        hold one, and the gate answers it under the name it is stored by. So a standard string the
        entry holds under no name spelled exactly so, while it holds a name beyond ASCII or a name
        with a null in it, the only ways such a spelling can arise, which `_collation_may_join`
        asks, is refused rather than read as empty: empty could stand where KeePass has a value,
        or where the gate withheld one.

        **A string the database protects marks the value protected**, whichever string it goes into,
        since a password put into a URL is a password still.
        """
        fields = _fields(entry)
        if name in entry.withheld:
            raise Withheld(name, through=through)

        if name in STANDARD and name not in fields and _collation_may_join(fields):
            raise AmbiguousName(
                f"{through} stands for {name!r}, which this entry holds under no name spelled "
                "exactly so, and it holds a name beyond ASCII or holding a null that KeePass's own "
                f"comparison may read as {name!r}, which this will not guess at"
            )

        held = fields.get(name, "")
        visiting = (entry.uuid.upper(), name)
        if visiting in self._path:
            raise Unresolved(
                f"{through} leads back to {name!r} of the entry {visiting[0]} while that is being "
                "worked out, which KeePass follows until it gives up and answers the deepest as "
                "empty, keeping the text around it"
            )

        self._path.append(visiting)
        try:
            compiled = self.compile(held, entry, level + 1)
        finally:
            self._path.pop()

        self._protected = self._protected or name in entry.protected
        return compiled

    def _references(self, text: str, stored: str, level: int) -> str:
        """The references: `FillRefPlaceholders`, with its cache, its order and its limit.

        `stored` is the text before anything was replaced in it, which `_follow` compares with.
        """
        offset = 0
        for _ in range(REFERENCES):
            text = self._cached(text)

            start = _fold(text).find("{REF:", offset)
            if start < 0:
                break

            end = text.find("}", start + 1)
            if end < 0:
                break

            reference = text[start : end + 1]
            followed = self._follow(reference, stored, level)
            if followed is None:
                offset = start + 1
                continue

            # Never one the cache holds already: every one it holds was put back into the text
            # before this was looked for, here and in every value compiled on the way here.
            self._cache.append((reference, followed))
            text = self._cached(text)

        return text

    def _cached(self, text: str) -> str:
        """Every reference followed so far put back, in the order they were: `SprRefCache.Fill`."""
        folded = _fold(text)
        for reference, followed in self._cache:
            found = _found(folded, _fold(reference))
            if found:
                text = _splice(text, found, len(reference), followed)
                folded = _splice(folded, found, len(reference), _fold(followed))

        return text

    def _follow(self, reference: str, stored: str, level: int) -> str | None:
        """The text a reference comes to, or `None` for one KeePass leaves as text: `FindRefTarget`.

        **A reference a replacement completed is refused.** Its identifier can be a value, a
        password of 32 hexadecimal digits among them, which the read would hand to the gate's
        audit file and a refusal to a log.
        """
        inner = reference[len("{REF:") : -1]
        if len(inner) <= 4 or inner[1] != "@" or inner[3] != ":":
            return None

        # As `char.ToUpperInvariant` reads them, which never turns a letter beyond ASCII into an
        # ASCII letter, so only an ASCII letter can name what a reference asks for or searches by.
        wanted, scan, search = _upper(inner[0]), _upper(inner[2]), inner[4:]
        if scan not in (*_SEARCHES, "I") or wanted not in (*WANTED, "I"):
            return None

        if scan != "I":
            raise Unresolved(
                f"a reference asking for {wanted} searches by {_SEARCHES[scan]}, which KeePass "
                "answers with the first match in the whole database and the gate only out of what "
                "this client may list: refer by identifier, {REF:" + wanted + "@I:<uuid>}, instead"
            )

        if len(search) != 32 or any(digit not in "0123456789abcdefABCDEF" for digit in search):
            raise Unresolved(
                f"a reference asking for {wanted} names no whole identifier, so KeePass would "
                "search every identifier in the database for it and take the first that matches"
            )

        if reference not in stored:
            raise Unresolved(
                f"a reference asking for {wanted} names an identifier that a placeholder or "
                "another reference put there, and the identifier would be sent to the gate and "
                "recorded, which a value must never be: write the identifier itself"
            )

        target = self._entry(search, reference)
        if wanted == "I":
            return self.compile(target.uuid.upper(), target, level + 1)

        return self._compiled(target, WANTED[wanted], reference, level)

    def _entry(self, uuid: str, reference: str) -> Entry:
        """The entry a reference names, read once, or a refusal for one this client cannot read."""
        key = uuid.upper()
        if key not in self._read:
            try:
                self._read[key] = self._client.entry(uuid, max_response_kilobytes=self._limit)
            except RouteRefused as refused:
                if refused.status != 404:
                    raise

                raise Unresolved(
                    f"{reference} refers to an entry this client cannot read: it is not there, "
                    "it is in the recycle bin, which the API does not serve though KeePass follows "
                    "a reference into it, or the rules do not let "
                    "this client reach it, which the gate answers alike"
                ) from refused

        return self._read[key]


#: What each search letter of a reference searches, as a refusal names it.
_SEARCHES = {
    "T": "title",
    "U": "user name",
    "P": "password",
    "A": "URL",
    "N": "notes",
    "O": "the other strings",
}


def _upper(letter: str) -> str:
    """One letter of a reference, upper cased where it is ASCII, as `char.ToUpperInvariant` does.

    A letter beyond ASCII is left as it is. `ToUpperInvariant` changes many of them, `ü` to `Ü`
    among them, but never into an ASCII letter, and what this gives is only ever compared with
    ASCII letters, so leaving it alone gives the same answer.
    """
    return letter.upper() if letter.isascii() else letter


def _refuse(text: str, refused: tuple[str, ...], made: bool = False) -> None:
    """Raise for the first placeholder in the text KeePass would replace and this does not.

    `made` is for the checks after a replacement, where a placeholder may have been made by one:
    KeePass handles each placeholder at one step of its order, and replaces one made after that
    step no more, so whether it would is a question of where the step falls, and the refusal says
    so rather than claiming KeePass replaces it.
    """
    folded = _fold(text)
    for placeholder in refused:
        at = folded.find(_fold(placeholder))
        if at >= 0:
            spelled = text[at : at + len(placeholder)]
            named = spelled if spelled.endswith("}") else spelled + "...}"
            if made:
                raise Unresolved(
                    f"{named} is a placeholder this client does not follow, and it is here after "
                    "a replacement, which may have made it: whether KeePass would still replace "
                    "it depends on where in its own order that placeholder is handled, so this "
                    "value cannot be given as KeePass would give it"
                )

            raise Unresolved(
                f"{named} is a placeholder KeePass replaces and this client does not, so this "
                "value cannot be given as KeePass would give it"
            )
