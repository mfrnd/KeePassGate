"""The command line, which does nothing the library cannot.

Every command here is a few lines over `pykeepassgate.api`, deliberately: if the command line could
do something a program could not, the library would be the wrong shape. So this parses arguments,
calls one function, and prints what came back.

**It never prints a credential.** The invitation is read from an argument or from standard
input, and what is printed afterwards is what the credentials are, not what they hold. A
protected field is a different thing: `show` and `field` print one when the gate answers with
it, which is when the rule granted `P`. When it did not, `show` prints `(withheld)` and `field`
fails, since what `field` prints is taken by a script for the value.

Exit codes are the point of a command line: `0` worked; `2` nothing was sent, because the parser
refused an argument or a command could not read the input it was given; `1` failed after that, which
is the gate refusing or out of reach and is also whatever the library refuses before it dials,
nothing paired, a key that will not open, an invitation that will not read and a name the gate would
refuse among them; `3` from `add` alone, its create left uncertain, so whether the entry was made
is not known, with the create key and the identifier on standard error after the sentence, as
`create key: KEY` and `uuid: UUID`, and the same `add` given that key as `--create-key` settles
it; `4` from `add` alone, `UuidTaken`, the identifier its key gives taken already, with
`uuid: UUID` after the sentence; and `130` Ctrl+C, as a shell has it, with the line
`interrupted` rather than a traceback, and the same two lines as `3` after it where `add` was
sending its create. A reader that stops reading, as `head` does, ends a command with `1` and nothing
more. A script can branch on that without reading English.

**The format of the output is chosen with `-o`/`--output`**, on every command: `plain`, lines for a
person, and `json`, one document for a program such as `jq`. A choice rather than a `--json` switch,
so that another format is one more choice. Both print the same things under the same rules: a value
the rule withholds is named as withheld and never printed as empty, and what the gate did not send
is left out rather than printed as nothing. Only what a command found is formatted; a failure is a
sentence on standard error and an exit code either way, and is printed beside what was found only
where something was: `renew` that kept the certificate before, `revoke` whose files would not all
go, and `status` answered that the gate is not serving.

**A file or a pipe is UTF-8**, whatever the code page, as Python 3.15 makes them by default: a
listing written to a file or a pipe on Windows was encoded as cp1252 and died part way through
at the first name beyond it, and a value piped in was decoded as cp1252 and stored as other text.
**Or what `PYTHONIOENCODING` names**, as Python reads that variable, which is how output is matched
to a reader that decodes it with another code page. Plain output on its way to such a reader, as
PowerShell is in a console left at its default, is warned about with `OutputEncodingWarning`.
"""

from __future__ import annotations

import argparse
import codecs
import contextlib
import ctypes
import errno
import getpass
import importlib
import io
import json
import os
import re
import sys
import unicodedata
import warnings
from collections.abc import Callable, Iterable
from datetime import UTC, datetime, timedelta
from pathlib import Path
from typing import Any, Literal, NoReturn, TextIO, TypedDict

from . import api, compatibility, pairing, refs, transport
from .client import (
    CLOCK_LEEWAY,
    ICON,
    IDENTITY_PATH,
    LARGEST_ICON_PICTURE,
    STATUS_PATH,
    _Encrypted,
    _naming_renewal,
    _segment,
    _unasked,
    advised,
    quoted,
)
from .credentials import (
    IDENTITY_FILE,
    RENEWING,
    RETIRED,
    admission_key_of,
    beside,
    certificate_in,
    profile_name,
    resolved,
    stored_key,
    unwritten,
    write_owner_only,
)
from .errors import CreateUncertain, GateError, ProtocolError, StorageError, UuidTaken
from .model import TITLE, URL

#: Everything went wrong that this program knows how to be wrong about.
FAILED = 1

#: The exit code of `add` when the answer to its create was lost and the repeats `create_entry`
#: makes ran out, so that whether the entry was made is not known: `CreateUncertain`.
UNCERTAIN = 3

#: The exit code of `add` when the identifier its create key gives is taken already, `UuidTaken`,
#: with or without `--create-key`. Nothing beyond that is claimed: the script that chose the key
#: knows whether it used it before, and so whether this is its own earlier try having landed.
TAKEN = 4

#: The exit code a shell reports for a program ended by Ctrl+C: 128 and the number of SIGINT.
INTERRUPTED = 130

#: The port `pair` dials without `--port`: the library's own default, so the two cannot differ.
DEFAULT_PORT = api.DEFAULT_PORT

#: The formats `-o`/`--output` chooses between, the default first: lines for a person, as every
#: command has always printed, and one JSON document for a program.
OUTPUTS = ("plain", "json")


class OutputEncodingWarning(UserWarning):
    """Plain output is going to a reader that decodes it with another encoding.

    Given once a line holding a character the two encodings write differently is printed, on
    Windows, while standard output is a file or a pipe and the console the command runs in decodes
    another code page. Windows PowerShell and PowerShell decode a program's output with that code
    page, so a value captured into a variable arrives as other text and nothing fails. A
    redirection the shell passes through unchanged cannot be told from a capture, so it is warned
    about too. Making the two agree ends it: the console set to UTF-8, or `PYTHONIOENCODING` set to
    the console's code page, which writes a character the code page lacks as its escape.
    """


def main(argv: list[str] | None = None) -> int:
    """Run one command and return what the shell should see."""
    # A process may have no standard output or error, as under `pythonw`, and Python then holds
    # `None` for it. The null device stands in: `print` given `None` writes to standard output,
    # so a failure's sentence would reach a script as the value it asked for.
    with (
        Path(os.devnull).open("w", encoding="utf-8") as null,
        contextlib.redirect_stdout(sys.stdout or null),
        contextlib.redirect_stderr(sys.stderr or null),
        warnings.catch_warnings(),
    ):
        _encoded_streams()
        # A warning is shown as a failure is, its class and its sentence on standard error, rather
        # than with the file and line Python names by default, which are about this program and not
        # about anything the person running it can change. Python's own display is back afterwards.
        warnings.showwarning = _warned
        return _command(argv)


def _command(argv: list[str] | None) -> int:
    """Parse and run one command, answering every failure it knows with its exit code."""
    try:
        arguments = _parser().parse_args(argv)
        return int(arguments.run(arguments))
    except KeyboardInterrupt as interrupt:
        # Ctrl+C, which is the way out of the minutes a pairing or a renewal waits on the operator,
        # and of a prompt: a line and the shell's number for an interrupt, 128 and SIGINT's 2,
        # rather than a traceback. Whatever the library was doing has run its own cleanup by now.
        _report("interrupted")
        if isinstance(interrupt, _Unsettled):
            # An `add` stopped while it sent its create, which may have landed: what settling it
            # takes, as a create left uncertain prints it.
            _report(f"create key: {interrupt.create_key}")
            _report(f"uuid: {interrupt.uuid}")

        return INTERRUPTED
    except _Refused as refusal:
        # Found inside a reader a command calls, where returning 2 is not possible, and the same
        # answer a command gives an argument it cannot use: nothing has been sent.
        _report(refusal)
        return 2
    except CreateUncertain as uncertain:
        # A code of its own, because a script has a create to settle rather than a failure to
        # report, and a line each for what settling it takes, so that it reads them by name.
        # The sentence is the command line's, since the library's names its own arguments.
        _report(f"{type(uncertain).__name__}: {_uncertain(uncertain)}")
        _report(f"create key: {uncertain.create_key}")
        _report(f"uuid: {uncertain.uuid}")
        return UNCERTAIN
    except UuidTaken as taken:
        # A code of its own as well, so that a script settling a create tells its earlier try
        # having landed from a refusal, and the identifier on a line of its own to read.
        _report(f"{type(taken).__name__}: {_taken(taken)}")
        _report(f"uuid: {taken.uuid}")
        return TAKEN
    except GateError as error:
        # The exceptions already describe what happened in a sentence a person can act on, so the
        # command line adds nothing to it beyond the class name for anybody grepping. That covers a
        # profile nothing has paired under, which is `NotPaired`.
        _report(f"{type(error).__name__}: {error}")
        return FAILED
    except _Unwritten as lost:
        # The rest goes to the null device, as Python's documentation on SIGPIPE has it, because
        # the interpreter flushes standard output again at exit and would meet the same error.
        # A reader that stopped reading, `entries | head -1`, is no failure to report: a broken
        # pipe, or on Windows an invalid argument, measured on Python 3.14.
        # The platform's names for signals and errors: cspell:ignore SIGPIPE EINVAL
        _silenced()
        cause = lost.error
        if not isinstance(cause, BrokenPipeError) and cause.errno != errno.EINVAL:
            _report(f"{type(cause).__name__}: standard output was not written: {cause}")

        return FAILED


def _report(failure: object) -> None:
    """A line on standard error about what did not work.

    Through `_printable`, since a failure can repeat text the gate sent, and while pairing nothing
    has been proved yet about the peer that sent it.
    """
    print(_printable(str(failure)), file=sys.stderr)


def _uncertain(uncertain: CreateUncertain) -> str:
    """A create left uncertain, in the words of this command line rather than the library's."""
    return (
        f"the create was not confirmed: {uncertain.__cause__}. Whether it made the entry is not "
        f"known. If it did, the entry is {uncertain.uuid}: read it with show, or run the same add "
        f"again with --create-key {quoted(uncertain.create_key)}, which makes the entry if nothing "
        f"did and exits with {TAKEN} if a try did"
    )


def _taken(taken: UuidTaken) -> str:
    """An identifier taken, in the words of this command line rather than the library's."""
    return (
        f"the identifier {taken.uuid} that the create key gives is taken already, so nothing "
        "was made. If the key settles a create left uncertain, that create made the entry; "
        "otherwise run add again without --create-key, which makes a new key"
    )


class _Unsettled(KeyboardInterrupt):
    """Ctrl+C while `add` sent its create, carrying the key and the identifier to settle it with.

    A `KeyboardInterrupt` still, so that it ends the command as any Ctrl+C does.
    """

    def __init__(self, create_key: str, uuid: str) -> None:
        """Keep what settling the create takes."""
        super().__init__()
        self.create_key = create_key
        self.uuid = uuid


class _Unwritten(Exception):
    """Output that standard output refused, with the error it refused it with."""

    def __init__(self, error: OSError) -> None:
        """Keep the error, which tells a reader that has gone from a disk that is full."""
        super().__init__(str(error))
        self.error = error


def _write(text: str = "") -> None:
    """Write to standard output, the one place that does, and flush it.

    Flushed at once, so that a refusal is met here whatever the length of the text, rather than at
    exit, where the interpreter reports it. An error raised by anything else is not taken for it.
    """
    try:
        sys.stdout.write(text)
        sys.stdout.flush()
    except OSError as error:
        raise _Unwritten(error) from error


def _silenced() -> None:
    """Point standard output at the null device, for output that can no longer be written."""
    try:
        descriptor = sys.stdout.fileno()
    except (OSError, ValueError):
        # A stream that is no file, as a test's capture is, has no descriptor to point elsewhere,
        # and nothing at exit flushes it into a pipe.
        return

    null = os.open(os.devnull, os.O_WRONLY)
    try:
        os.dup2(null, descriptor)
    finally:
        os.close(null)


class _Refused(Exception):
    """A command that cannot be done as given, found where it cannot return exit code 2 itself."""


#: The sentence each help text that reads standard input ends on: `_secret` reads to
#: the end of input, since what comes after the line is refused rather than left unread, so a
#: producer that sends its line and holds the pipe open holds the command with it.
_PIPED = (
    "piped in, it is one line and is read to the end of input, so whatever sends it must "
    "close the pipe"
)

#: The message `_secret` refuses input with when it ended before a line.
_NO_LINE = (
    "input ended before a line was read, so there is no value to send: an empty value is an "
    "empty line"
)

#: The refusal of a value of several lines, piped or pasted.
_MORE_LINES = (
    "the input holds more than a line, and a value read from it is a line: only the first would "
    "be sent, so nothing was"
)


def _encoded_streams() -> None:
    """Read and write UTF-8 on the standard streams that would otherwise take the code page.

    On Windows a file or a pipe takes the code page, cp1252 here, so plain output raised
    `UnicodeEncodeError` part way through a listing at the first name it cannot encode, after the
    rows before it were written, and a value piped in was decoded as cp1252: `ä` sent as UTF-8
    arrived as two other letters, and was stored so. Python 3.15 makes UTF-8 the default, PEP 686,
    and this makes the same choice now.

    **Everything else keeps the encoding Python gave it**: a terminal, and every stream where
    `PYTHONIOENCODING` names an encoding, which Python applied as it started, to a file and a pipe
    and not to a Windows console. That is the way to write for a reader that decodes with another
    code page, which `OutputEncodingWarning` names. A stream that is not a text wrapper over a
    file, as a test's capture may be, is left as it is, and so is input a program calling `main`
    has read from already, whose encoding can no longer change.

    **Input is strict**, so a value piped in that is not UTF-8 is refused by `_secret` rather than
    stored as something else. **Output never fails**: a character the encoding lacks, which for
    UTF-8 only a lone surrogate is, is written as its escape. An error handler `PYTHONIOENCODING`
    names is kept for both, standard error keeping its escapes as Python's own does.
    """
    named, errors = _io_encoding()
    # Python's own name for the handler: cspell:ignore backslashreplace
    for stream, handler in (
        (sys.stdin, errors or "strict"),
        (sys.stdout, errors or "backslashreplace"),
        (sys.stderr, "backslashreplace"),
    ):
        if isinstance(stream, io.TextIOWrapper):
            # `None` keeps the encoding the stream has.
            encoding = None if named or stream.isatty() else "utf-8"
            with contextlib.suppress(io.UnsupportedOperation):
                stream.reconfigure(encoding=encoding, errors=handler)


def _io_encoding() -> tuple[str | None, str | None]:
    """The encoding and the error handler `PYTHONIOENCODING` names, each `None` where it names none.

    Read as Python reads it as it starts, `encoding:errors` with either part left out, and not at
    all when the interpreter was told to ignore the environment, by `-E` or `-I`.
    """
    if sys.flags.ignore_environment:
        return None, None

    encoding, _, errors = os.environ.get("PYTHONIOENCODING", "").partition(":")
    return encoding or None, errors or None


def _warned(
    message: Warning | str,
    category: type[Warning],
    filename: str,
    lineno: int,
    file: TextIO | None = None,
    line: str | None = None,
) -> None:
    """Show a warning as the command line shows a failure: its class and its sentence.

    Written where Python's own display writes, and failing as quietly: with a standard error that
    cannot be written, nothing is shown.
    """
    # Python's display is handed where the warning was raised, which is this program's business.
    del filename, lineno, line
    try:
        (file or sys.stderr).write(f"{category.__name__}: {message}\n")
    except OSError:
        return


class _Parser(argparse.ArgumentParser):
    """A parser that repeats no text it was given, but the names of options.

    `--password hunter2` is a secret given to a switch, and `argparse` quotes the text it could
    not place on standard error, where a log keeps it. The converters of the options below refuse
    a text in the same way, by the form it lacks. An option is named in full, since a shortened
    name `argparse` cannot tell from another is quoted with its value.
    """

    def __init__(self, **options: Any) -> None:
        """Take what `argparse` takes, for the parser of each command as well."""
        super().__init__(**options, allow_abbrev=False)

    def error(self, message: str) -> NoReturn:
        """Refuse the command line, exit 2, with `...` for each word that names no option."""
        message = re.sub(r"(?s)invalid choice: .*\(choose", "invalid choice (choose", message)
        kind = re.match(r".*?(unrecognized arguments:|ignored explicit argument)", message)
        if kind is not None:
            words = message[kind.end() :].split()
            shown = [word if re.fullmatch(r"--[a-z-]+", word) else "..." for word in words]
            message = " ".join([kind[0], *shown])

        super().error(message)

    def exit(self, status: int = 0, message: str | None = None) -> NoReturn:
        """Leave as `argparse` does, once the text it printed is written, `_write`."""
        _write()
        super().exit(status, message)


def _parser() -> argparse.ArgumentParser:
    parser = _Parser(
        prog="pykeepassgate",
        description="The reference client for KeePassGate.",
    )
    # A client and a plugin are a pair by their major and minor versions, and `status` names the
    # gate's, so the command line names its own half of the comparison too.
    parser.add_argument(
        "--version", action="version", version=f"pykeepassgate {compatibility.CLIENT_VERSION}"
    )

    commands = parser.add_subparsers(dest="command", required=True)

    pairing = commands.add_parser(
        "pair",
        help="become a client of a database, using an invitation from the KPG tab",
        description=(
            "Pairs with a KeePass over an invitation. The operator has to approve it on screen, "
            "so this waits, and what it stores is what they approved rather than what was asked."
        ),
    )

    pairing.add_argument(
        "--port",
        type=_port,
        default=DEFAULT_PORT,
        help=f"the port the gate is listening on, {DEFAULT_PORT} unless its operator chose another",
    )
    pairing.add_argument("--name", required=True, help="the name of this client")
    pairing.add_argument(
        "--profile-name",
        action="append",
        default=[],
        dest="profiles",
        metavar="PROFILE",
        help="a profile to ask for; repeat for more, and the operator may take any of them away",
    )
    pairing.add_argument(
        "--lifetime",
        type=_days,
        metavar="DAYS",
        help=(
            "the lifetime of the certificate, in whole days from "
            f"{api.SHORTEST_LIFETIME.days} to {api.LONGEST_LIFETIME.days}. The operator picks, "
            "and is offered a year when this is left out."
        ),
    )

    pairing.add_argument(
        "--invitation",
        help=(
            "the invitation from the tab. Omit it and it is read from standard input instead, "
            f"asked for at a terminal, showing a * for each character; {_PIPED}."
        ),
    )
    pairing.add_argument(
        "--allow-shared-directory",
        action="store_true",
        help=(
            "keep the identity in a directory another account owns or may write to, which is "
            "otherwise refused; every other check on the directory still applies"
        ),
    )
    pairing.add_argument(
        "--key-password",
        action="store_true",
        help=(
            "store the key under a password, asked for twice at a terminal without echo before "
            "anything is sent, and asked for at a terminal whenever the key is used after. It "
            "protects copies of the directory, and nothing against a process run as this user."
        ),
    )

    _shared(pairing)
    _dialed(pairing)
    pairing.set_defaults(run=_pair)

    status = commands.add_parser(
        "status",
        help="ask the gate whether it is listening, unlocked, and still admitting this client",
    )

    _shared(status)
    _dialed(status)
    status.set_defaults(run=_status)

    renew = commands.add_parser(
        "renew",
        help="ask the operator for a new certificate in place of this one",
        description=(
            "Asks the operator for a new certificate, which they approve on screen as they did "
            "the pairing, stores it in place of this one, and then gives this one up. Waits while "
            "the operator reads."
        ),
    )
    renew.add_argument(
        "--lifetime",
        type=_days,
        metavar="DAYS",
        help=(
            "the lifetime of the new certificate, in whole days from "
            f"{api.SHORTEST_LIFETIME.days} to {api.LONGEST_LIFETIME.days}. The operator picks, "
            "and is offered a year when this is left out."
        ),
    )
    renew.add_argument(
        "--allow-shared-directory",
        action="store_true",
        help=(
            "accept the identity's own directory where another account may reach it, as pair "
            "did; the directories a renewal makes beside it are never accepted that way"
        ),
    )

    _shared(renew)
    _dialed(renew)
    renew.set_defaults(run=_renew)

    revoke = commands.add_parser(
        "revoke",
        help="give up the certificate this client presents, and remove what is stored for it",
        description=(
            "Revokes the certificate this client presents, so the database refuses it from the "
            "next connection on, then removes the identity stored for it, which nothing can use "
            "any more. A certificate the gate already refuses, revoked or expired, counts as "
            "revoked, and its files are removed as well. Pairing again is the way back."
        ),
    )

    _shared(revoke)
    _dialed(revoke)
    revoke.set_defaults(run=_revoke)

    # Named as the API names what it answers: `whoami` asks `GET /gate/whoami`, and `identity`
    # reads the identity this client stored, without connecting.
    identity = commands.add_parser(
        "identity", help="show the identity stored for this client, without connecting"
    )
    _shared(identity)
    identity.set_defaults(run=_identity)

    who = commands.add_parser(
        "whoami",
        help="ask the gate who this client is, and which of its profiles count now",
        description=(
            "Asks the gate who this client is, as the database admitted it: the subject, the "
            "client key, the admission key, when the certificate expires, the profiles the rules "
            "are asked about now, and any the database no longer names, which grant nothing. "
            "identity shows the stored identity, without connecting."
        ),
    )
    _shared(who)
    _dialed(who)
    who.set_defaults(run=_whoami)

    access = commands.add_parser(
        "access",
        help="ask the gate what this client may do at a group or an entry",
        description=(
            "Prints what the rules grant each profile this client holds there, in the notation "
            "the KPG tab shows a rule in: CRUSDLAP, with a dot for each verb or switch the "
            "profile is not granted there. A switch reaches only the verbs on its own line, and "
            "a switch beside S or D alone is left out, since removing asks none. D is the node's "
            "own rule: removing the node asks the group above it for D as well. The last line is "
            "sealed where the node's own rules refuse every profile they do not name, the KPG "
            "tab's Refuse any profile not named here, and not sealed otherwise. A node this "
            "client may do nothing at is refused as a node that is not there."
        ),
    )
    node = access.add_mutually_exclusive_group(required=True)
    node.add_argument("--group", type=_addressed, help="a group identifier, or root")
    node.add_argument("--entry", type=_addressed, help="an entry identifier")
    _shared(access)
    _dialed(access)
    access.set_defaults(run=_access)

    groups = commands.add_parser(
        "groups",
        help="list the groups this client may see",
        description=(
            "Anchored at the root, so it needs `list` there. Name a group to walk one level "
            "instead, which is a different question and a different grant."
        ),
    )

    groups.add_argument(
        "--under", type=_addressed, help="a group identifier, or root, to list one level below"
    )
    _shared(groups)
    _dialed(groups)
    _limited(groups)
    groups.set_defaults(run=_groups)

    group = commands.add_parser(
        "group",
        help="read one group, its notes included",
        description="Needs `read` on the group, where listing it needs `list` on the one above.",
    )
    group.add_argument("uuid", type=_addressed, help="the group's identifier, or root")
    _read_conditioned(group)
    _shared(group)
    _dialed(group)
    _limited(group)
    group.set_defaults(run=_group_read)

    add_group = commands.add_parser("add-group", help="create a group inside another")
    add_group.add_argument("--name", required=True, help="the name of the new group")
    add_group.add_argument(
        "--parent",
        type=_addressed,
        default=api.ROOT,
        help="the group it goes into, by identifier or root",
    )
    add_group.add_argument("--notes", help="the notes")
    _shared(add_group)
    _dialed(add_group)
    add_group.set_defaults(run=_add_group)

    update_group = commands.add_parser(
        "update-group", help="rename a group, or change its notes"
    )
    update_group.add_argument("uuid", type=_addressed, help="the group's identifier, or root")
    update_group.add_argument("--name", help="the new name")
    update_group.add_argument("--notes", help="the notes")
    _conditioned(update_group)
    _shared(update_group)
    _dialed(update_group)
    update_group.set_defaults(run=_update_group)

    remove_group = commands.add_parser(
        "remove-group",
        help="delete a group, which the gate refuses while it holds anything",
    )
    remove_group.add_argument("uuid", type=_addressed, help="the group's identifier")
    _conditioned(remove_group)
    _shared(remove_group)
    _dialed(remove_group)
    remove_group.set_defaults(run=_remove_group)

    entries = commands.add_parser(
        "entries",
        help="list the entries this client may see",
    )

    entries.add_argument(
        "--group",
        type=_addressed,
        help="a group identifier, or root, for that group's own entries",
    )
    entries.add_argument(
        "--include-expired",
        action=argparse.BooleanOptionalAction,
        default=True,
        help=(
            "list the entries that have expired along with the rest, which is the default; "
            "--no-include-expired leaves them out, judged by the gate as KeePass judges one"
        ),
    )
    _shared(entries)
    _dialed(entries)
    _limited(entries)
    entries.set_defaults(run=_entries)

    show = commands.add_parser(
        "show",
        help="read one entry, secrets included",
        description=(
            "Prints every string the entry holds, one to a line, with a line break inside one "
            "written as \\n. A protected one arrives only when the rule grants `protected`. "
            "Redirect it or read it directly: this and field are the two commands that put a "
            "password on a terminal."
        ),
    )

    show.add_argument("uuid", type=_addressed, help="the entry's identifier")
    show.add_argument(
        "--resolve",
        action="store_true",
        help=(
            "follow field references and placeholders as KeePass would, reading each entry a "
            "reference names under this client's rules, and fail rather than print a value that "
            "cannot be given as KeePass would give it, but for %%NAME%% and a placeholder another "
            "plugin adds, which print as stored. Without it, values print as stored."
        ),
    )
    _read_conditioned(show)
    _shared(show)
    _dialed(show)
    _limited(show)
    show.set_defaults(run=_show)

    add = commands.add_parser("add", help="create an entry in a group")
    add.add_argument(
        "--group",
        type=_addressed,
        default=api.ROOT,
        help="the group it goes into, by identifier or root",
    )
    add.add_argument("--title", help="the title")
    add.add_argument("--username", help="the user name")
    add.add_argument("--url", help="the address")
    add.add_argument("--notes", help="the notes")
    add.add_argument(
        "--expires",
        type=_expiry,
        help=(
            "the expiry: a moment with its time zone, such as 2031-02-03T04:05:06Z, or auto for "
            "the expiry KeePass's options give a new entry. Left off, the entry does not expire."
        ),
    )
    _icon_options(add)
    add.add_argument(
        "--password",
        action="store_true",
        help=(
            "read the password from standard input, so it stays out of the process list; at a "
            f"terminal it is asked for, showing a * for each character; {_PIPED}"
        ),
    )
    add.add_argument(
        "--field",
        action="append",
        type=_named_value,
        default=[],
        metavar="NAME=VALUE",
        help=(
            "a custom field to make the entry with, in the same write, its name ending at the "
            "first =; given again for each"
        ),
    )
    add.add_argument(
        "--protected-field",
        action="append",
        type=_protected_value,
        default=[],
        metavar="NAME[=VALUE]",
        help=(
            "the same, stored protected whatever it is called. NAME=VALUE takes the value from "
            "the command line, which puts it in the process list, and gives several in one "
            "command; NAME alone reads it as --password reads the password. Text with no = is a "
            "name, so a value given without = becomes the field's name, which nothing protects: "
            "check it before running. Without a terminal standard input holds one value, so only "
            "one of --password and a NAME alone may read it"
        ),
    )

    add.add_argument(
        "--create-key",
        metavar="KEY",
        help=(
            "the create key to send: the key an add that exited with 3 printed, to settle it, "
            "which makes the entry if nothing did and exits with 4, UuidTaken, if a try did. "
            "Left off, a random key is made for this add, and never used again"
        ),
    )
    add.add_argument(
        "--retry-create-timeout",
        type=_budget,
        default=None,
        help=(
            "seconds to go on sending the create again when its answer is lost, "
            f"{api.DEFAULT_RETRY_CREATE_TIMEOUT:g} unless this gives another; 0 sends it once. "
            "Once that runs out, add exits with 3"
        ),
    )

    _shared(add)
    _dialed(add)
    add.set_defaults(run=_add)

    update = commands.add_parser(
        "update", help="change an entry's standard fields, its expiry or its icon"
    )
    update.add_argument("uuid", type=_addressed, help="the entry's identifier")
    update.add_argument("--title", help="the new title")
    update.add_argument("--username", help="the user name")
    update.add_argument("--url", help="the address")
    update.add_argument("--notes", help="the notes")
    update.add_argument(
        "--expires",
        type=_changed_expiry,
        help=(
            "the new expiry: a moment with its time zone, such as 2031-02-03T04:05:06Z, or never "
            "to remove the expiry. Left off, the expiry stays as it is."
        ),
    )
    _icon_options(update)
    update.add_argument(
        "--password",
        action="store_true",
        help=(
            "read the new password from standard input, so it stays out of the process list; at "
            f"a terminal it is asked for, showing a * for each character; {_PIPED}"
        ),
    )
    _conditioned(update)
    _shared(update)
    _dialed(update)
    update.set_defaults(run=_update)

    remove = commands.add_parser("remove", help="delete an entry")
    remove.add_argument("uuid", type=_addressed, help="the entry's identifier")
    _conditioned(remove)
    _shared(remove)
    _dialed(remove)
    remove.set_defaults(run=_remove)

    fields = commands.add_parser(
        "fields", help="list the names of an entry's strings, and which are protected"
    )
    fields.add_argument("uuid", type=_addressed, help="the entry's identifier")
    _read_conditioned(fields)
    _shared(fields)
    _dialed(fields)
    _limited(fields)
    fields.set_defaults(run=_fields)

    field = commands.add_parser(
        "field",
        help="print one of an entry's strings, a password among them",
        description=(
            "Prints the value alone, for a script to read, with a line break inside it written "
            "as \\n; -o json gives it exactly. A protected one arrives only when the rule grants "
            "`protected`, and one it withholds fails the command rather than printing anything."
        ),
    )
    field.add_argument("uuid", type=_addressed, help="the entry's identifier")
    field.add_argument("name", type=_addressed, help="the string's name, such as Password")
    _read_conditioned(field)
    _shared(field)
    _dialed(field)
    _limited(field)
    field.set_defaults(run=_field)

    add_field = commands.add_parser("add-field", help="add a string the entry does not have")
    add_field.add_argument("uuid", type=_addressed, help="the entry's identifier")
    add_field.add_argument("name", type=_addressed, help="the name of the new field")
    _valued(add_field)
    add_field.add_argument(
        "--protected",
        action="store_true",
        help=(
            "store it protected whatever its name; left off, the database protects it if it "
            "protects that name"
        ),
    )
    _conditioned(add_field)
    _shared(add_field)
    _dialed(add_field)
    add_field.set_defaults(run=_add_field)

    update_field = commands.add_parser(
        "update-field", help="change a string the entry already has"
    )
    update_field.add_argument("uuid", type=_addressed, help="the entry's identifier")
    update_field.add_argument("name", type=_addressed, help="the string's name")
    _valued(update_field)
    _conditioned(update_field)
    _shared(update_field)
    _dialed(update_field)
    update_field.set_defaults(run=_update_field)

    strip_field = commands.add_parser(
        "strip-field",
        help="take a string off an entry; the five standard ones are emptied with update instead",
    )
    strip_field.add_argument("uuid", type=_addressed, help="the entry's identifier")
    strip_field.add_argument("name", type=_addressed, help="the string's name")
    _conditioned(strip_field)
    _shared(strip_field)
    _dialed(strip_field)
    strip_field.set_defaults(run=_strip_field)

    files = commands.add_parser("attachments", help="list an entry's attachments")
    files.add_argument("uuid", type=_addressed, help="the entry's identifier")
    _read_conditioned(files)
    _shared(files)
    _dialed(files)
    _limited(files)
    files.set_defaults(run=_attachments)

    fetch = commands.add_parser("fetch", help="write one attachment to a file")
    fetch.add_argument("uuid", type=_addressed, help="the entry's identifier")
    fetch.add_argument("name", type=_addressed, help="the attachment's name")
    fetch.add_argument("--to", type=Path, required=True, help="the file to write")
    _read_conditioned(fetch)
    _shared(fetch)
    _dialed(fetch)
    _limited(fetch)
    fetch.set_defaults(run=_fetch)

    # Named as `fetch` is, the entry and the attachment's name first, and the file after.
    add_attachment = commands.add_parser(
        "add-attachment", help="add an attachment the entry does not have, from a file"
    )
    add_attachment.add_argument("uuid", type=_addressed, help="the entry's identifier")
    add_attachment.add_argument("name", type=_addressed, help="the name of the new attachment")
    add_attachment.add_argument(
        "--from", dest="source", type=Path, required=True, help="the file to read it from"
    )
    _conditioned(add_attachment)
    _shared(add_attachment)
    _dialed(add_attachment)
    add_attachment.set_defaults(run=_add_attachment)

    update_attachment = commands.add_parser(
        "update-attachment", help="replace an attachment the entry already has, from a file"
    )
    update_attachment.add_argument("uuid", type=_addressed, help="the entry's identifier")
    update_attachment.add_argument("name", type=_addressed, help="the attachment's name")
    update_attachment.add_argument(
        "--from", dest="source", type=Path, required=True, help="the file to read it from"
    )
    _conditioned(update_attachment)
    _shared(update_attachment)
    _dialed(update_attachment)
    update_attachment.set_defaults(run=_update_attachment)

    strip_attachment = commands.add_parser(
        "strip-attachment", help="take an attachment off an entry"
    )
    strip_attachment.add_argument("uuid", type=_addressed, help="the entry's identifier")
    strip_attachment.add_argument("name", type=_addressed, help="the attachment's name")
    _conditioned(strip_attachment)
    _shared(strip_attachment)
    _dialed(strip_attachment)
    strip_attachment.set_defaults(run=_strip_attachment)

    # One command for every `head` the document declares, as one library method covers them: a
    # kind of node to ask about, with the read command's arguments but those about a body alone.
    head = commands.add_parser(
        "head",
        help="ask whether a route answers, and print the tag it answers with, reading nothing",
        description=(
            "Asks the route a read command asks, with HEAD, so nothing is read. Prints the tag "
            "of the group or entry the route is about, as -o json prints it from a read, or "
            "nothing where the gate gives none. With --if-match it asks whether that tag is "
            "still current: refused with exit 1 when it is not."
        ),
    )
    kinds = head.add_subparsers(dest="kind", required=True)
    for kind, summary in HEADS.items():
        asked = kinds.add_parser(kind, help=summary)
        if kind in ("group", "entry", "fields", "field", "attachments", "attachment"):
            asked.add_argument("uuid", type=_addressed, help="the node's identifier")
            if kind in ("field", "attachment"):
                asked.add_argument("name", type=_addressed, help="the string's or the file's name")
            _read_conditioned(asked)
        elif kind == "groups":
            asked.add_argument("--under", type=_addressed, help="a group, to ask one level below")
        elif kind == "entries":
            asked.add_argument("--group", type=_addressed, help="a group, for its own entries")
        elif kind == "access":
            node = asked.add_mutually_exclusive_group(required=True)
            node.add_argument("--group", type=_addressed, help="a group identifier, or root")
            node.add_argument("--entry", type=_addressed, help="an entry identifier")
        _shared(asked)
        _dialed(asked)
        _formatted(asked)
        asked.set_defaults(run=_head)

    # Every command, by construction rather than by remembering it on each, so a command added
    # later cannot be the one a program has no way to read. `head` is the command made of others,
    # each of which carries the option itself: on both, the default of the command asked would
    # overwrite what was given to the command around it.
    for command in commands.choices.values():
        if command is not head:
            _formatted(command)

    return parser


#: The resource `head` asks about, by the read command each kind is named after.
HEADS = {
    "status": "the status route",
    "whoami": "the identity the gate admits this client under",
    "groups": "the groups listing, or one level under a group",
    "group": "one group",
    "entries": "the entries listing, or a group's own entries",
    "entry": "one entry",
    "fields": "the names of an entry's strings",
    "field": "one of an entry's strings",
    "attachments": "the names of an entry's attachments",
    "attachment": "one of an entry's attachments",
    "access": "the rights of this client at a group or an entry",
}


def _formatted(parser: argparse.ArgumentParser) -> None:
    """The format a command prints what it found in, which `_emit` reads."""
    parser.add_argument(
        "-o",
        "--output",
        choices=OUTPUTS,
        default=OUTPUTS[0],
        help=(
            "the format to print: plain, lines for a person, which is the default, or json, one "
            "document for a program such as jq"
        ),
    )


def _emit(arguments: argparse.Namespace, document: object, lines: Iterable[str]) -> None:
    """Print what a command found, in the format `--output` chose.

    `lines` is the plain form, each through `_printable` here, so that no caller has to remember
    which of its values another writer could have chosen: a name, an identifier, a subject or a
    directory alike, from the gate, from a file or from the command line. Every caller's own text
    holds nothing it escapes, so a line is printed as written unless a value in it needed it.
    `document` is the JSON form, which needs no such care: the encoder escapes every character
    that would break a line, and `ensure_ascii` keeps the document readable on a console whose
    code page holds less than the database does.
    """
    if arguments.output == "json":
        _write(json.dumps(document, indent=2) + "\n")
        return

    printable = [_printable(line) for line in lines]
    _misread(printable)
    _write("".join(f"{line}\n" for line in printable))


def _misread(lines: Iterable[str]) -> None:
    """Warn, once, when a line is printed for a reader that would decode it as other text.

    Asked of plain output alone: `json` is only ASCII, which every code page reads alike. Each line
    is compared as both encodings would write it, so ASCII, which the two write alike, is never
    warned about, and the output is printed as it would have been either way.
    """
    console = _other_reader()
    if console is None:
        return

    written = sys.stdout.encoding
    for line in lines:
        if line.encode(written, "backslashreplace") != line.encode(console, "backslashreplace"):
            warnings.warn(
                f"standard output is written as {written} and this console decodes {console}, "
                "so whatever captures it, as PowerShell does, reads characters beyond ASCII as "
                "other text: [Console]::OutputEncoding = [Text.UTF8Encoding]::new() sets the "
                f"console to UTF-8, or PYTHONIOENCODING={console} writes what it decodes",
                OutputEncodingWarning,
                stacklevel=2,
            )
            return


def _other_reader() -> str | None:
    """The encoding the console decodes standard output with, where that differs from its own.

    Only on Windows, and only while standard output is a file or a pipe: a console is written in
    UTF-16 whatever its code page, and another character device, the null device among them, is
    read by nobody. The code page is the console's own, which Windows PowerShell and PowerShell
    decode a program's output with. A command running in no console has no such reader, and a code
    page Python has no codec for cannot be compared, so neither is warned about.
    """
    if os.name != "nt" or not isinstance(sys.stdout, io.TextIOWrapper):
        return None

    try:
        descriptor = sys.stdout.fileno()
    except (OSError, ValueError):
        return None

    page = _console_code_page()
    if page == 0 or os.isatty(descriptor):
        return None

    try:
        console = codecs.lookup(f"cp{page}").name
    except LookupError:
        return None

    return None if console == codecs.lookup(sys.stdout.encoding).name else console


def _console_code_page() -> int:
    """The code page of the console this process runs in, `0` where it runs in none.

    `GetConsoleOutputCP`, looked up for the reason `_windows_console` looks its names up.
    """
    return int(ctypes.__dict__["windll"].kernel32.GetConsoleOutputCP())


def _moment(when: datetime) -> str:
    """A moment as the gate writes one, RFC 3339 in UTC to the second."""
    return f"{when:%Y-%m-%dT%H:%M:%SZ}"


def _set_moment(document: dict[str, object], key: str, when: datetime | None) -> None:
    """Set a moment only when the gate gave it: absent is not empty."""
    if when is not None:
        document[key] = _moment(when)


def _stored(credentials: api.Credentials) -> dict[str, object]:
    """The identity a pairing or a renewal stored, as `-o json` prints it, without its secrets."""
    return {
        "subject": credentials.subject,
        "clientKey": credentials.client_key,
        "admissionKey": credentials.admission_key,
        "database": credentials.database,
        "profiles": list(credentials.profiles),
        "expires": credentials.expires,
        "directory": str(credentials.directory),
    }


def _valued(parser: argparse.ArgumentParser) -> None:
    """The source of a field's value: an argument, or standard input when there is none."""
    parser.add_argument(
        "--value",
        help=(
            "the value. Left off, it is read from standard input, which keeps it out of the "
            "process list and is the way to give a secret; at a terminal it is asked for, "
            f"showing a * for each character; {_PIPED}"
        ),
    )


def _icon_options(parser: argparse.ArgumentParser) -> None:
    """The three ways an entry's icon is chosen, which `_icon_picture` holds to each other."""
    parser.add_argument(
        "--icon",
        metavar="ID",
        type=_icon_given,
        help=(
            "the icon, as show prints it: 0 to 68 for a built-in icon, or the identifier of a "
            "custom icon. Given without the two options below"
        ),
    )
    parser.add_argument(
        "--icon-name",
        metavar="NAME",
        type=_addressed,
        help=(
            "the custom icon with exactly this name. With --icon-picture, the name to store the "
            "picture under, which the gate keeps only in a database KeePass saves as KDBX 4.1"
        ),
    )
    parser.add_argument(
        "--icon-picture",
        metavar="FILE",
        type=Path,
        help=(
            "a picture to use as the icon: a PNG or an ICO such as a favicon, at most "
            f"{LARGEST_ICON_PICTURE} bytes and 1024 by 1024 pixels"
        ),
    )


def _icon_picture(arguments: argparse.Namespace) -> bytes | None:
    """The picture `--icon-picture` names, or `None` without one, read before anything is dialed.

    With `_icon_given`, every choice of an icon the library refuses with `ValueError` is refused
    before that, with exit 2. One byte over the limit is enough to refuse a file by, so no more is
    read of it.
    """
    named = arguments.icon_name is not None or arguments.icon_picture is not None
    if arguments.icon is not None and named:
        raise _Refused("--icon is given alone, without --icon-name or --icon-picture")

    if arguments.icon_picture is None:
        return None

    try:
        with arguments.icon_picture.open("rb") as file:
            picture: bytes = file.read(LARGEST_ICON_PICTURE + 1)
    except OSError as error:
        raise _Refused(str(error)) from error

    if not 0 < len(picture) <= LARGEST_ICON_PICTURE:
        raise _Refused(f"--icon-picture takes a picture of 1 to {LARGEST_ICON_PICTURE} bytes")

    return picture


def _name_stored(document: dict[str, object], stored: list[bool]) -> list[str]:
    """Add to a document whether the icon's name was stored, and answer with the line for it.

    `stored` holds what `on_icon_name` was called with, and nothing where the gate told nothing.
    """
    if not stored:
        return []

    document["iconNameStored"] = stored[0]
    if stored[0]:
        return ["icon name: stored"]

    return ["icon name: not stored, since KeePass saves this database as KDBX 4.0"]


def _conditioned(parser: argparse.ArgumentParser) -> None:
    """The tag a write is made under, which `-o json` printed from a read as `etag`."""
    parser.add_argument(
        "--if-match",
        metavar="ETAG",
        type=_condition,
        help=(
            "write only while this tag is still the current tag of the node, as -o json printed "
            "it from a read, quotes and all; refused with exit 1, and nothing changed, when "
            "somebody changed something this client may read of it since, or when the gate "
            "gives this client no tags, which it gives every client holding read, and with "
            "exit 2 before anything is sent when it is no tag the gate could match, without its "
            "quotes or weak. Left off, the write goes ahead whatever changed"
        ),
    )


def _read_conditioned(parser: argparse.ArgumentParser) -> None:
    """The tag a read is made under, sent as the library sends it, as `If-Match`."""
    parser.add_argument(
        "--if-match",
        metavar="ETAG",
        type=_condition,
        help=(
            "read only while the node still holds what this tag names, as -o json printed it, "
            "quotes and all; refused with exit 1, and nothing read, when somebody changed "
            "something this client may read of it since, or when the gate gives this client no "
            "tags, which it gives every client holding read"
        ),
    )


def _condition(text: str) -> str:
    """A tag a write can be made under, refused here as an argument rather than after dialing."""
    try:
        transport.check_condition(text)
    except ProtocolError:
        raise argparse.ArgumentTypeError(
            "a tag is given as -o json printed it, quotes and all, several with commas between, "
            "or as *, and a weak tag never matches"
        ) from None

    return text


def _left(document: dict[str, object], etag: str | None) -> dict[str, object]:
    """A document with the tag the gate gave, set only when it gave one: absent is not empty."""
    if etag is not None:
        document["etag"] = etag

    return document


def _shared(parser: argparse.ArgumentParser) -> None:
    # One slot, so giving both is an error rather than a silent precedence. Both name the directory
    # an identity lives in. `--profile` chooses the usual place for a name and `--directory` gives
    # one outright, and `pair --directory D --profile work` used to store where
    # `status --profile work` would not look. Exit code 2, which the module docstring already
    # reserves for arguments that are wrong.
    where = parser.add_mutually_exclusive_group()
    where.add_argument(
        "--profile",
        type=_profile,
        default="default",
        help=(
            "the stored identity to use, by a name of ASCII letters, digits, hyphens and "
            "underscores, since a client can pair with more than one database; a path is "
            "--directory"
        ),
    )

    where.add_argument(
        "--directory",
        type=_directory,
        help="the directory of the identity, if not the usual place for this platform",
    )


def _dialed(parser: argparse.ArgumentParser) -> None:
    """The options for the socket, for the commands that open one.

    Not on `identity`, which answers out of the stored identity and never connects: an option that
    cannot change what a command does is an option that misleads whoever reads `--help`.
    """
    parser.add_argument(
        "--host",
        type=_host,
        default=api.LOOPBACK,
        help=(
            "the host to dial, if the gate is not reachable on loopback. It binds to loopback, so "
            "anything else is the local end of a tunnel somebody put in front of it."
        ),
    )

    # The socket's own timeout, and the three budgets for waiting out a refusal, all belong to a
    # command that opens a socket and asks for an answer, which `identity` does not. The same rule
    # as `--host` above them.
    parser.add_argument(
        "--connection-timeout",
        type=_seconds,
        default=None,
        help=(
            "seconds any one wait on the socket may last, the dial, the handshake or a read, if "
            "not the default for what is being done. The request of pair and of renew waits on "
            "the operator for six minutes or this, whichever is longer"
        ),
    )

    parser.add_argument(
        "--retry-busy-timeout",
        type=_budget,
        default=None,
        help=(
            "seconds to go on waiting out a KeePass that is busy, asking again for as long as "
            "that allows. Without it a refusal is reported at once, which is the default."
        ),
    )

    parser.add_argument(
        "--retry-locked-timeout",
        type=_budget,
        default=None,
        help=(
            "the same for a locked database. Separate, because a lock waits for a person to come "
            "back and being busy does not."
        ),
    )

    parser.add_argument(
        "--retry-undecided-timeout",
        type=_budget,
        default=None,
        help=(
            "the same for a database holding two authorities, until the operator keeps one at "
            "KeePass. Separate again, because that waits for a person to choose, and the one "
            "kept may not be this client's."
        ),
    )


def _limited(parser: argparse.ArgumentParser) -> None:
    """The limit on an answer's size, for the commands that read what grows with the database.

    The plugin serves every listing whole and an entry or an attachment at any size, so those
    answers have no bound of their own and the option is theirs. Not on a command whose answer
    has a bounded shape, pairing, a renewal, the status or a write among them: the library reads
    those under `transport.BOUNDED_RESPONSE_KILOBYTES` whatever it is given, so the option could
    change nothing such a command does, which is `_dialed`'s rule about `identity`.
    """
    parser.add_argument(
        "--max-response-kilobytes",
        type=_kilobytes,
        default=api.MAX_RESPONSE_KILOBYTES,
        metavar="KILOBYTES",
        help=(
            "the most of the answer to take, in kilobytes of 1024 bytes, "
            f"{api.MAX_RESPONSE_KILOBYTES} unless this gives another. The gate serves every "
            "listing whole and an entry or an attachment at any size, so a very large "
            "database, entry or attachment may need it raised, an attachment at four thirds "
            "of its size; an answer over it fails whole rather than arriving cut short."
        ),
    )


def _addressed(text: str) -> str:
    """A node's identifier, or a field's or an attachment's name, refused here if it names none.

    Empty is no identifier: `groups --under ""`, from a variable that was not set, listed the
    whole database, and `entries --group ""` asked for `/groups//entries`. Nor is text UTF-8
    cannot encode, which argv that was not UTF-8 brings on POSIX as a lone surrogate, and which
    left `main` as a traceback. Both are arguments that cannot work, exit 2 before anything is
    dialed, as the library refuses them with `ProtocolError`.
    """
    if not text:
        raise argparse.ArgumentTypeError("an identifier or a name is never empty")

    try:
        text.encode("utf-8")
    except UnicodeEncodeError:
        raise argparse.ArgumentTypeError(
            "text UTF-8 cannot encode names nothing the gate holds"
        ) from None

    return text


def _icon_given(text: str) -> str:
    """An icon by its number or its identifier, refused here as the library would refuse it."""
    if not ICON.fullmatch(text):
        raise argparse.ArgumentTypeError(
            "an icon is a number from 0 to 68 or the 32 hexadecimal digits of an identifier"
        )

    return text


def _named_value(text: str) -> tuple[str, str]:
    """A custom field as `add` takes it, `NAME=VALUE`, the name ending at the first `=`.

    The name is held to what `_addressed` holds a name to, so an empty name is exit 2 before
    anything is dialed. A name holding `=` is made with `add-field`, which takes the name alone.
    **A refusal names the form and never the text**, which argparse prefixes with the option:
    text given to `--field` with no `=` may be a value given by mistake, and stderr is where a log
    keeps it. `--protected-field` takes such text as a name, `_protected_value`, and never asks
    this about it.
    """
    name, separator, value = text.partition("=")
    if not separator:
        raise argparse.ArgumentTypeError("a custom field is NAME=VALUE, and this holds no =")

    return _addressed(name), value


def _protected_value(text: str) -> tuple[str, str | None]:
    """A protected field as `add` takes it: `NAME=VALUE`, or `NAME` alone, its value then read.

    `None` is the value to read, as `--password` reads the password, which `_add` does once the
    credentials are loaded and before anything is sent. A name is held as `_named_value` holds
    it, and text with no `=` is a name whatever it holds, a value given by mistake among them.
    """
    if "=" in text:
        return _named_value(text)

    return _addressed(text), None


def _host(text: str) -> str:
    """The host to dial, refused here as an argument rather than as a traceback out of the dial.

    A label over 63 characters or a label holding a lone surrogate, which argv from a name that was
    not UTF-8 brings on POSIX, left the dial as `UnicodeError`, which is no `GateError`.
    """
    try:
        return transport.host_limit(text)
    except ValueError:
        raise argparse.ArgumentTypeError(
            "a host is a name or an address that can be dialed"
        ) from None


def _kilobytes(text: str) -> int:
    """A limit on an answer, refused here as an argument rather than later as a failed call."""
    try:
        return transport.response_limit(int(text))
    except ValueError:
        raise argparse.ArgumentTypeError(
            "a limit is a whole number of kilobytes, 1 or more"
        ) from None


def _port(text: str) -> int:
    """A TCP port, refused here as an argument rather than reported later as nothing listening.

    Passed on, a number outside what TCP has would reach the socket and come back as a
    connection that failed, exit code 1, which a script cannot tell from a gate that is not there.
    """
    try:
        return transport.port_number(int(text))
    except ValueError:
        raise argparse.ArgumentTypeError(
            "a port is a whole number from 1 to 65535"
        ) from None


def _seconds(text: str) -> float:
    """The socket's own timeout, refused here as an argument where the library refuses it."""
    try:
        return transport.connection_limit(float(text))
    except ValueError:
        raise argparse.ArgumentTypeError(
            "a timeout is a number of seconds above zero and at most "
            f"{transport.LONGEST_CONNECTION_TIMEOUT}"
        ) from None


def _budget(text: str) -> float:
    """The seconds a refusal may be waited out, a finite number of them, where zero waits none."""
    try:
        return transport.retry_limit("a budget", float(text)) or 0.0
    except ValueError:
        raise argparse.ArgumentTypeError(
            "a budget is a finite number of seconds, zero or more"
        ) from None


def _days(text: str) -> timedelta:
    """The lifetime to ask for, refused here as an argument rather than by the library.

    The library refuses a lifetime it will not ask for with a `ValueError`, which is not a
    `GateError` and would leave `main` as a traceback. The bounds are the library's, read rather
    than copied.
    """
    shortest, longest = api.SHORTEST_LIFETIME, api.LONGEST_LIFETIME
    with contextlib.suppress(ValueError, OverflowError):
        lifetime = timedelta(days=int(text))
        if shortest <= lifetime <= longest:
            return lifetime

    raise argparse.ArgumentTypeError(
        f"a certificate lasts a whole number of days from {shortest.days} to {longest.days}"
    )


def _profile(text: str) -> str:
    """A stored identity's name, refused here as an argument rather than joined as a path.

    The library decides what a profile's name is, and this asks it rather than keeping a copy of
    the rule: a separator or `..` stored the identity beside the others, and an absolute path
    somewhere else altogether, where `identity` read it back as though it were a profile.
    """
    try:
        return profile_name(text)
    except ValueError:
        raise argparse.ArgumentTypeError(
            "not a profile's name, which is ASCII letters, digits, hyphens and underscores alone, "
            "and no name Windows keeps for a device: a path goes to --directory"
        ) from None


def _directory(text: str) -> Path:
    """A directory for an identity, refused when empty, as a variable that was not set leaves it.

    Python reads an empty path as the working directory, so a pairing stored its key there.
    """
    if not text:
        raise argparse.ArgumentTypeError("a directory is never empty, and . is the working one")

    return Path(text)


def _expiry(text: str) -> datetime | Literal["auto"]:
    """When a new entry expires, refused here as an argument rather than later as a failed call.

    A moment with no time zone is refused rather than taken for local time or for UTC, because
    which instant it names would be a guess, and an expiry a guess moved by an hour is wrong.
    """
    if text == "auto":
        return "auto"

    try:
        when = datetime.fromisoformat(text)
    except ValueError:
        raise argparse.ArgumentTypeError(
            "an expiry is a moment such as 2031-02-03T04:05:06Z, or a word --help names"
        ) from None

    if when.utcoffset() is None:
        raise argparse.ArgumentTypeError("the moment names no time zone; end it with Z for UTC")

    # Moved to UTC here as well as in the library, whose `ValueError` would otherwise leave `main`
    # as a traceback: `9999-12-31T23:00:00-05:00` is a moment in the year 10000 there.
    try:
        when.astimezone(UTC)
    except OverflowError:
        raise argparse.ArgumentTypeError(
            "the moment falls outside the years 1 to 9999 in UTC, which is where it is sent"
        ) from None

    return when


def _changed_expiry(text: str) -> datetime | Literal[False]:
    """When an entry expires from now on, or `False` for never, refused here as an argument.

    `never` is the word `show` prints for an entry that does not expire. `auto` is a new entry's
    alone, so it is refused here as the library refuses it on an update.
    """
    if text == "never":
        return False

    when = _expiry(text)
    if when == "auto":
        raise argparse.ArgumentTypeError(
            "auto is for a new entry; an update takes a moment or never"
        )

    return when


def _shown(when: datetime | None, expired: bool) -> str:
    """An expiry as `show` prints it: the moment in UTC, and whether it has passed."""
    if when is None:
        return "never"

    return f"{when:%Y-%m-%dT%H:%M:%SZ}" + (" (expired)" if expired else "")


#: The characters that end a line, or move back along one, wherever they are printed: every control
#: character, and the separators Unicode keeps for lines and paragraphs, which `str.splitlines`
#: breaks on.
_LINE_BREAKING = frozenset(("Cc", "Zl", "Zp"))


def _printable(text: str) -> str:
    """A name or a value somebody chose, kept on the one line it is printed on.

    The gate accepts a line feed, a carriage return, a tab and every C1 control in a name, and a
    read hands back whatever any writer put in the file. Printed as they are, a line feed makes a
    listing show a row that is not there and a carriage return hides one, and people and scripts
    both read this output a line at a time. So each is written as its escape, the way Python
    writes it in a literal; text holding none of them is printed exactly as it is.
    """
    return "".join(
        character.encode("unicode_escape").decode("ascii")
        if unicodedata.category(character) in _LINE_BREAKING
        else character
        for character in text
    )


class _Dialing(TypedDict, total=False):
    """The settings a command that dials may pass on, each only when the command line gave it."""

    connection_timeout: float
    retry_busy_timeout: float
    retry_locked_timeout: float
    retry_undecided_timeout: float


def _dialing(arguments: argparse.Namespace) -> _Dialing:
    """The settings the command line gave for a connection, and nothing for those it did not give.

    Passing nothing lets each caller keep its own default: a pairing and a renewal wait on a person
    and get `transport.PAIRING_CONNECTION_TIMEOUT`, and everything else gets the ordinary one.
    Passing `None` through would flatten both into whatever this file decided, and for the three
    retry budgets `None` is a decision in its own right: do not retry.

    Only the commands that connect are asked, which is every command `_dialed` reaches.
    """
    given = _Dialing()
    if arguments.connection_timeout is not None:
        given["connection_timeout"] = arguments.connection_timeout
    if arguments.retry_busy_timeout is not None:
        given["retry_busy_timeout"] = arguments.retry_busy_timeout
    if arguments.retry_locked_timeout is not None:
        given["retry_locked_timeout"] = arguments.retry_locked_timeout
    if arguments.retry_undecided_timeout is not None:
        given["retry_undecided_timeout"] = arguments.retry_undecided_timeout

    return given


def _identity_directory(arguments: argparse.Namespace) -> Path:
    """The directory of the identity a command is about: `--directory`, or the profile's own."""
    directory: Path | None = arguments.directory
    return directory or api.default_directory(arguments.profile)


def _open(arguments: argparse.Namespace) -> api.GateClient:
    """The client a command asks through, under every option `_dialed` and `_limited` give it.

    The limit on an answer is the client's own setting for this invocation, so every read the
    command makes is under it, the entries `show --resolve` follows among them.
    """
    return api.GateClient.open(
        _identity_directory(arguments),
        host=arguments.host,
        key_password=_key_password(arguments),
        max_response_kilobytes=getattr(
            arguments, "max_response_kilobytes", api.MAX_RESPONSE_KILOBYTES
        ),
        **_dialing(arguments),
    )


def _secret(prompt: str) -> str:
    """One line of standard input, asked for with a `*` per character when a person is typing it.

    Piped in, it is the line as it was sent, less its line ending, a line feed or a carriage return
    and a line feed alike. Python reads standard input with universal newlines on Windows alone,
    so elsewhere a line a Windows program wrote kept its carriage return, and was stored with it.
    At a terminal a bare read would print nothing, so the command would look hung, and would echo
    what was typed onto the screen, into scrollback and into any recording of the session, which
    is what reading it rather than taking it as an argument is meant to avoid. `getpass` asks on
    the terminal itself, so the prompt reaches neither of the two streams a script reads.

    A `*` stands in for each character because a value is pasted as often as typed, and a prompt
    that stays blank after a paste looks as if the paste did not land. The price is that the length
    of the value shows. The password a client's own key is kept under is the exception, and is asked
    for through `_typed` with nothing shown.

    **Input that ends before a line is no value**, and is refused rather than sent as an empty
    value: a producer that printed nothing, a closed standard input and `< /dev/null` end so, and
    so does the end of input typed at the prompt. An empty value is an empty line, which a pipe
    sends as a line break and a person as Enter on its own.

    **And input holding more than a line is refused**, rather than cut to its first line: a key
    in PEM piped in was stored as its `BEGIN` line, reported done, and found useless only when
    something tried it. A value over several lines is a program's to send. Asked by reading a
    character past the line, so a producer that never stops is refused at once rather than read
    for good. At a prompt only Windows can tell: elsewhere `getpass` discards the input past the
    line as it hands the terminal back. So the length of the line is reported before anything is
    sent, on every platform.
    """
    if _console():
        try:
            line = _prompted(prompt, "*")
        except EOFError:
            raise _Refused(_NO_LINE) from None

        if os.name == "nt":
            _held_to_a_line(line)

        _report(f"read a line of {len(line)} characters")
        return line

    if sys.stdin is None:
        # A process started with no standard input at all, as `pythonw` and a detached process
        # are, which is input that ended before it began.
        raise _Refused(_NO_LINE)

    try:
        # Less the byte order mark Windows PowerShell puts before what it sends as UTF-8.
        line = sys.stdin.readline().removeprefix("\N{BYTE ORDER MARK}")
        more = sys.stdin.read(1) if line.endswith("\n") else ""
    except UnicodeDecodeError:
        encoding = sys.stdin.encoding.upper()
        raise _Refused(
            f"standard input is not {encoding}, so what it holds would be stored as other text; "
            f"send it as {encoding}"
        ) from None

    if not line:
        raise _Refused(_NO_LINE)

    if more:
        raise _Refused(_MORE_LINES)

    return line.removesuffix("\n").removesuffix("\r")


def _held_to_a_line(line: str) -> None:
    """Refuse a value typed at a Windows console that is not what the person meant to give.

    The rest of a paste of several lines waits in the console for its next reader. It is read off,
    since that reader is the shell, which would run each line. A line break alone is no more input.

    An arrow or an editing key reaches `getpass` as two characters, `à` and a capital letter, and
    both land in the value. A paste brings the same two for the letters themselves, so the pair is
    refused and a value that does hold it is piped in.
    """
    # Looked up for the reason `_windows_console` looks its names up: cspell:ignore kbhit getwch
    msvcrt = importlib.import_module("msvcrt")
    rest = ""
    while msvcrt.kbhit():
        rest += msvcrt.getwch()

    if rest.strip("\r\n"):
        raise _Refused(_MORE_LINES)

    # The second character of each: Home, up, page up, left, right, end, down, page down, insert
    # and delete, as the C runtime numbers them: cspell:ignore GHIKMOPQRS
    if re.search("à[GHIKMOPQRS]", line):
        raise _Refused(
            "the value holds two characters that an arrow or an editing key leaves at this "
            "prompt, so nothing was sent: type it again, or pipe in a value that does hold "
            "à before a capital letter"
        )


def _prompted(prompt: str, echo_char: str | None = None) -> str:
    """`getpass`, with each character it reads in halves on Windows made whole.

    A character beyond the first 65536, an emoji for one, arrives there as two surrogates, which
    UTF-8 cannot encode, so a key password holding one opened nothing.
    """
    # Python's own name for the handler: cspell:ignore surrogatepass
    try:
        typed = getpass.getpass(prompt, echo_char=echo_char)
    except KeyboardInterrupt:
        # The cursor still stands behind the prompt, and `interrupted` is a line of its own.
        if sys.stderr.isatty():
            print(file=sys.stderr)

        raise

    return typed.encode("utf-16", "surrogatepass").decode("utf-16", "surrogatepass")


def _console() -> bool:
    """Whether standard input is a terminal a person can type at, which `getpass` then asks on.

    `isatty` alone proves too little on Windows, where it is true for every character device, NUL
    among them: a program that runs a command with its input from NUL, as automation does, would get
    past every refusal for having no terminal into `getpass`, which reads the console rather than
    standard input and so waits for good, or spins with no console at all. So there the descriptor
    is asked whether it is a console. A stream with no descriptor of its own is taken at its word,
    as every stream is elsewhere, and no standard input at all is no terminal.
    """
    if sys.stdin is None or not sys.stdin.isatty():
        return False

    if os.name != "nt":
        return True

    try:
        descriptor = sys.stdin.fileno()
    except (AttributeError, OSError, ValueError):
        return True

    return _windows_console(descriptor)


def _terminal() -> bool:
    """Whether `getpass` has a terminal a person can type at, whatever standard input is.

    `getpass` does not read standard input: on POSIX it opens `/dev/tty`, the terminal the process
    belongs to, and on Windows it reads the console. So a value piped into a command can sit beside
    a key password typed at the terminal, and asking standard input refused the key password
    whenever the value was piped, though a person was there to type it. So this asks whether the
    terminal `getpass` uses is there.

    **Input from the null device is no terminal**, whatever is there: automation points a
    command's input at it, and `getpass` would then wait for good on a console nobody is at. A
    stream with no descriptor of its own is taken at its word, as `_console` takes it.
    """
    stdin = sys.stdin
    if stdin is not None:
        try:
            descriptor = stdin.fileno()
        except (AttributeError, OSError, ValueError):
            return bool(stdin.isatty())

        if _null_device(descriptor):
            return False

    return _getpass_terminal()


def _null_device(descriptor: int) -> bool:
    """Whether a descriptor is the null device, or on Windows any character device but a console.

    On Windows `isatty` is true for every character device, NUL among them, and only a console
    answers `GetConsoleMode`. Elsewhere the device is compared with `os.devnull` itself.
    """
    if os.name == "nt":
        return os.isatty(descriptor) and not _windows_console(descriptor)

    try:
        return os.path.samestat(os.fstat(descriptor), Path(os.devnull).stat())
    except OSError:
        return False


def _getpass_terminal() -> bool:
    """Whether the terminal `getpass` asks on opens: `/dev/tty`, or on Windows a console."""
    # The platforms' own names: cspell:ignore pythonw fstat CONIN RDWR NOCTTY
    windows = os.name == "nt"
    if windows:
        name, flags = "CONIN$", os.O_RDWR
    else:
        # Looked up for the reason `_windows_console` looks its names up: Windows has no
        # `O_NOCTTY`, and a type checker told it runs there calls the name undefined.
        name, flags = "/dev/tty", os.O_RDWR | os.__dict__["O_NOCTTY"]

    try:
        descriptor = os.open(name, flags)
    except OSError:
        return False

    try:
        return not windows or _windows_console(descriptor)
    finally:
        os.close(descriptor)


def _windows_console(descriptor: int) -> bool:
    """Whether a descriptor is a console on Windows, which `GetConsoleMode` answers and NUL fails.

    Looked up rather than imported, as `os.geteuid` is in `credentials`: neither `msvcrt` nor
    `ctypes.windll` exists elsewhere, and a type checker told which platform it runs on calls the
    other one's branch unreachable or its names undefined.
    """
    # cspell:ignore osfhandle
    try:
        handle = importlib.import_module("msvcrt").get_osfhandle(descriptor)
    except OSError:
        return False

    mode = ctypes.c_ulong()
    kernel32 = ctypes.__dict__["windll"].kernel32
    return bool(kernel32.GetConsoleMode(handle, ctypes.byref(mode)))


def _typed(prompt: str) -> str:
    """A key password typed at the terminal, with nothing echoed, or nothing if input ended."""
    try:
        return _prompted(prompt)
    except EOFError:
        # Input ended at the prompt with nothing typed: an empty key password, which opens no
        # key and protects none, and every prompt asking through this refuses an empty key
        # password.
        return ""


def _new_key_password() -> str | None:
    """A password for a key about to be stored, typed twice, or `None` with the reason printed.

    Twice, because a typing mistake here is a key nobody can open again, and nothing sent can be
    taken back once the gate has answered. Neither answer is ever printed.
    """
    first = _typed("Key password: ")
    if not first:
        _report("an empty key password protects nothing, so none was taken")
        return None

    if _typed("The same again: ") != first:
        _report("the two key passwords differ, so neither was taken")
        return None

    try:
        transport.key_password_limit(first)
    except ValueError as refused:
        _report(f"{refused}, so it was not taken")
        return None

    return first


def _key_password(arguments: argparse.Namespace) -> Callable[[], str]:
    """A callable that asks at a terminal for the password of a stored key that is encrypted.

    Handed to every command that loads the key, and called only when the key turns out to be
    encrypted, so an identity stored without a password is never asked about. There is no other
    way to give it to the command line, deliberately: never as an argument, which the process
    list shows, and not from standard input, which may be carrying something else, a value piped
    in for the command among them, since `getpass` asks the terminal and not standard input. A
    program passes `key_password=` instead.
    """
    where = _identity_directory(arguments)
    identity = where / IDENTITY_FILE

    def ask() -> str:
        if not _terminal():
            raise StorageError(
                f"{identity} holds an encrypted key, and its password is asked for only at a "
                "terminal: a program passes key_password= instead"
            )

        typed = _typed("Key password: ")
        if not typed:
            raise StorageError(f"{identity} holds an encrypted key, and no password was typed")

        try:
            transport.key_password_limit(typed)
        except ValueError as refused:
            raise StorageError(f"{identity} holds an encrypted key: {refused}") from None

        return typed

    return ask


def _pair(arguments: argparse.Namespace) -> int:
    # Before anything is read or sent: the password is asked for at a terminal and nowhere else, so
    # without one this pairing could not store the key under a password, and it is refused as an
    # argument that cannot be done as given, with nothing spent. The terminal, not standard input,
    # which may be bringing the invitation.
    if arguments.key_password and not _terminal():
        _report(
            "--key-password asks for the password at a terminal, and there is none here: a "
            "program passes key_password= to api.pair instead",
        )
        return 2

    # Stripped whichever way it arrives. A paste brings a space or a line break with it as often
    # as not, and the token's alphabet holds neither, so taking them off loses nothing and the
    # argument accepts what standard input does. One of nothing but white space is no invitation,
    # and is asked for as an empty one is.
    invitation = (arguments.invitation or "").strip()
    if not invitation:
        # Read rather than argued, so the token does not end up in a shell history or in the
        # process list, where anything running as this user can read it.
        invitation = _secret("Invitation: ").strip()

    key_password = None
    if arguments.key_password:
        # Everything the gate is not needed for is refused before a person is asked for a
        # password twice: an invitation that is not one, a name or profiles it would refuse.
        pairing.refuse_unusable(invitation, arguments.name, list(arguments.profiles))
        key_password = _new_key_password()
        if key_password is None:
            return 2

    # Read before the identity there is written over, since only its key names the row of the
    # clients page afterwards.
    replaced = stored_key(_identity_directory(arguments))

    credentials = api.pair(
        port=arguments.port,
        invitation=invitation,
        name=arguments.name,
        profiles=list(arguments.profiles),
        directory=arguments.directory,
        profile=arguments.profile,
        host=arguments.host,
        allow_shared_directory=arguments.allow_shared_directory,
        lifetime=arguments.lifetime,
        key_password=key_password,
        **_dialing(arguments),
    )

    _emit(
        arguments,
        _stored(credentials) | {"replaced": replaced},
        [
            f"paired as {credentials.subject} with database {credentials.database}",
            # The key the record names this client by, as the gate handed it over and as it is
            # stored: what the KPG tab knows it by, what every line of the audit file about it
            # names as `clientKey` from the approval onwards, and what every renewal keeps. Padded
            # so that the two values line up, as `identity` prints them.
            f"client key:    {credentials.client_key}",
            # The certificate this identity holds, which the approval's line in the audit file
            # names as `issued` and every request after it as `admissionKey`, until a renewal
            # changes it. Together the two keys let both ends name the same client.
            f"admission key: {credentials.admission_key}",
            f"profiles approved: {', '.join(credentials.profiles) or 'none'}",
            # The expiry of the lifetime the operator picked, which is not always the lifetime that
            # was asked for.
            f"expires: {credentials.expires}",
            f"stored in {credentials.directory}",
            *(
                []
                if replaced is None
                else [
                    f"replaced the identity there, admission key {replaced}, which the gate may "
                    "still admit: the operator takes its certificate away on the clients page"
                ]
            ),
        ],
    )
    return 0


def _status(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    status = client.status()
    serving = "serving" if status.ok else "not serving"
    _emit(
        arguments,
        {
            "ok": status.ok,
            "database": status.database,
            "version": status.version,
            "revision": status.revision,
        },
        [f"gate {status.version} {serving} database {status.database}"],
    )
    if status.ok:
        return 0

    # The gate's answer is printed, since it is what was found, and the failure is the sentence and
    # the exit code beside it, as with every other failure.
    _report("the gate answered that it is not serving this database: ok is false")
    return FAILED


def _renew(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    renewal = client.renew(
        lifetime=arguments.lifetime, allow_shared_directory=arguments.allow_shared_directory
    )

    renewed = renewal.credentials
    # The directory that still keeps the identity it renewed from, if any: the sentence on standard
    # error below gives the reason, and a program reads the directory here.
    document = _stored(renewed) | {
        "retired": None if renewal.retired is None else str(renewal.retired)
    }
    _emit(
        arguments,
        document,
        [
            f"renewed {renewed.subject} with database {renewed.database}",
            # A new certificate is a new key, which the audit's line for this renewal names as
            # issued.
            f"admission key: {renewed.admission_key}",
            f"profiles approved: {', '.join(renewed.profiles) or 'none'}",
            f"expires: {renewed.expires}",
            f"stored in {renewed.directory}",
        ],
    )

    if renewal.retired is None:
        return 0

    # The renewal itself worked, and this client is already the new identity, so this is reported
    # after what was stored rather than instead of it. The exit code is the failure's, because the
    # certificate left behind still has to be dealt with: a later renewal starts only once it has
    # given that certificate up, or somebody has.
    unrevoked = renewal.unrevoked
    giving_up = advised("revoke", renewal.retired)
    if isinstance(unrevoked, api.RouteRefused) and unrevoked.error == "not verified":
        # The gate already refuses it: KeePass holds the revocation in memory, and whether the file
        # keeps it is the operator's to settle. Not "still admitted", which it is not.
        _report(
            f"the certificate this renewed from is refused, and KeePass may not have that in its "
            f"file: {unrevoked}. The operator settles whether the file keeps it. The identity "
            f"stored for it is kept in {renewal.retired}, and {giving_up} removes it, as the next "
            "renewal does by itself",
        )
    elif isinstance(unrevoked, StorageError):
        # Refused while the client that would present it was built, so the gate was asked
        # nothing and whether it still admits the certificate is not known here.
        _report(
            f"the certificate this renewed from could not be presented to give it up: "
            f"{unrevoked}. It is kept in {renewal.retired}, and {giving_up} gives it up and "
            "removes it, as the next renewal tries to by itself",
        )
    elif unrevoked is not None:
        # A `503` and `not saved` did nothing. After any other answer, and after none, the gate may
        # have taken the certificate away before it failed.
        nothing_done = isinstance(unrevoked, api.GateUnavailable) or (
            isinstance(unrevoked, api.RouteRefused) and unrevoked.error == "not saved"
        )
        admitted = "is" if nothing_done else "may be"
        _report(
            f"the certificate this renewed from {admitted} still admitted: {unrevoked}. It is kept "
            f"in {renewal.retired}, and {giving_up} gives it up and removes it, as the next "
            "renewal tries to by itself",
        )
    else:
        _report(
            f"the certificate this renewed from is revoked, and what was stored for it could not "
            f"be removed from {renewal.retired}: remove that directory",
        )

    return FAILED


def _revoke(arguments: argparse.Namespace) -> int:
    # Removed once the gate has answered that the revocation is saved and read back, or once it
    # refuses the certificate already, which is what revoking it was for: revoked on the Clients
    # page, left refused by an earlier `not verified`, or expired, and an expired one is not dialed
    # at all. Nothing can use what is stored for a certificate the gate refuses, and by the gate's
    # own account its `401 unpaired` here means that what was asked for has happened either way. Any
    # other refusal leaves the files where they are: `not saved` leaves the client admitted, so they
    # are still its identity.
    where = _identity_directory(arguments)
    # A renewal keeps its two directories beside the directory a link leads to. Read while there is
    # something for the link to lead to.
    real = resolved(where)
    # Held from before the identity is read until its files are gone, so that the certificate given
    # up is the certificate whose files are removed.
    with api.exclusive(where, "the revocation"):
        client = _open(arguments)
        # Read before anything is removed, since it is read off the certificate stored there. It is
        # the key the audit's line for this revocation names.
        key = client.credentials.admission_key
        named = f"{client.credentials.subject} with database {client.credentials.database}"
        expires = certificate_in(client.credentials.identity).not_valid_after_utc
        expired = expires + CLOCK_LEEWAY < transport.now()
        already = False
        try:
            client.revoke_certificate()
        except api.NotAdmitted:
            if expired:
                # Refused by this client, which asks the gate nothing with such a certificate.
                outcome = (
                    f"the certificate of {named} expired at {_moment(expires)} by this machine's "
                    "clock, so the gate was not asked to take it away"
                )
            else:
                already = True
                outcome = f"the gate already refuses {named}, so there was nothing left to revoke"
        else:
            outcome = f"revoked {named}"

        # The certificate is given up whatever happens to the files, so a file that will not go is
        # reported after the revocation rather than instead of it, as `renew` reports what it kept.
        # A person or a script would otherwise read a revocation that landed as refused.
        left: str | None = None
        try:
            api.forget(where, held=True)
        except StorageError as refused:
            left = str(refused)

        # An identity of its own each, which the next renewal would have given up or named, and
        # there is no next renewal now.
        kept = [
            path
            for path in (beside(real, RENEWING), beside(real, RETIRED))
            if stored_key(path) is not None
        ]

    document: dict[str, object] = {
        "subject": client.credentials.subject,
        "database": client.credentials.database,
        "admissionKey": key,
        "alreadyRefused": already,
        "expired": expired,
        "kept": [str(path) for path in kept],
    }
    lines = [outcome, f"admission key: {key}"]
    if left is None:
        document["removed"] = str(where)
        lines.append(f"removed what was stored in {where}")
    lines.extend(
        f"a renewal kept another identity in {path}, which the gate may still admit: "
        f"{advised('revoke', path)} gives it up"
        for path in kept
    )

    _emit(arguments, document, lines)
    if left is None:
        return 0

    _report(
        f"the certificate is given up, and what was stored for it could not all be removed from "
        f"{where}: {left}. Nothing uses it any more: remove that directory",
    )
    return FAILED


def _openable(credentials: api.Credentials) -> None:
    """Read the stored files as opening a client reads them, without asking for a password.

    The gate key, and the authority, the certificate and the key as `ssl` loads them, so that a
    file that stops every command that dials stops this command too, naming the file. **An
    encrypted key is read up to and not opened**: `ssl` asks for the password only once the key
    reads, so a key cut short or garbled is still named, and what is wrong inside a key that reads
    is found only by the password.
    """
    _ = credentials.gate_key
    with contextlib.suppress(_Encrypted):
        transport.paired_context(credentials.authority, credentials.identity, _unasked)


def _identity(arguments: argparse.Namespace) -> int:
    where = _identity_directory(arguments)
    # Everything read off the stored files is read here, so that a file a renewal stopped while
    # writing it over is named with that renewal, as opening a client names it, and all four are
    # read as opening a client reads them, since this is what is run to find out which side a
    # problem is on: an identity printed as sound beside a file that stops every other command
    # sends the search to the gate.
    with _naming_renewal(where), unwritten(where):
        credentials = api.load(where)
        encrypted = credentials.key_encrypted
        certificate = certificate_in(credentials.identity)
        _openable(credentials)
    admission_key = admission_key_of(certificate)
    # The two things that stop every other command before it dials are shown here as well, since
    # this is what is run to find out which side a problem is on: a certificate that has expired,
    # which no request can use, and a key under a password, which is asked for at a terminal. The
    # expiry is read off the certificate, as every request judges it, and not off the moment
    # `client.json` stores, which a crash while a renewal writes the four files over can leave
    # beside the renewed certificate.
    expires = _moment(certificate.not_valid_after_utc)
    expired = certificate.not_valid_after_utc < transport.now()
    key = "encrypted" if encrypted else "not encrypted"
    document = _stored(credentials) | {
        "admissionKey": admission_key,
        "expires": expires,
        "expired": expired,
        "keyEncrypted": encrypted,
        "port": credentials.port,
    }
    _emit(
        arguments,
        document,
        [
            f"subject:       {credentials.subject}",
            f"client key:    {credentials.client_key}",
            f"admission key: {admission_key}",
            f"database:      {credentials.database}",
            f"profiles:      {', '.join(credentials.profiles) or 'none'}",
            f"expires:       {expires}{' (expired)' if expired else ''}",
            f"key:           {key}",
            f"port:          {credentials.port}",
            f"stored:        {credentials.directory}",
        ],
    )
    return 0


def _whoami(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    found = client.identity()

    # Under the names the gate answers with, so a program reading this reads what the route
    # documents.
    document = {
        "subject": found.subject,
        "clientKey": found.client_key,
        "admissionKey": found.admission_key,
        "expires": _moment(found.expires),
        "profiles": list(found.profiles),
        "removedProfiles": list(found.removed_profiles),
    }
    lines = [
        f"subject:          {found.subject}",
        f"client key:       {found.client_key}",
        f"admission key:    {found.admission_key}",
        f"expires:          {_moment(found.expires)}",
        f"profiles:         {_listed(found.profiles)}",
        f"removed profiles: {_listed(found.removed_profiles)}",
    ]

    _emit(arguments, document, lines)
    return 0


def _listed(names: tuple[str, ...]) -> str:
    """Names on one line, separated by commas, or the word for none."""
    return ", ".join(names) or "none"


def _access(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    found = (
        client.entry_access(arguments.entry)
        if arguments.entry is not None
        else client.group_access(arguments.group)
    )

    # The mask first, since every one is eight characters, so the profiles line up after them.
    # The seal is the node's and no profile's, so it is a line of its own after them, in words
    # no mask can be read as.
    _emit(
        arguments,
        {"grants": dict(found.grants), "sealed": found.sealed},
        [
            *(f"{mask}  {profile}" for profile, mask in found.grants.items()),
            "sealed" if found.sealed else "not sealed",
        ],
    )
    return 0


def _groups(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    found = client.subgroups(arguments.under) if arguments.under is not None else client.groups()

    _emit(
        arguments,
        [_group(group) for group in found],
        [f"{group.uuid}  {group.name}" for group in found],
    )
    return 0


def _group_read(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    found = client.group(arguments.uuid, if_match=arguments.if_match)

    # The root has nothing above it, which is printed as `none` rather than as a blank. The notes
    # are escaped as an entry's are in `show`, so notes over several lines print on one.
    lines = [
        f"uuid:   {found.uuid}",
        f"name:   {found.name}",
        f"parent: {found.parent or 'none'}",
        f"notes:  {found.notes}",
    ]

    _emit(arguments, _group(found), lines)
    return 0


def _add_group(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    uuid = client.create_group(arguments.name, parent=arguments.parent, notes=arguments.notes)

    # The identifier alone, as `add` prints it, so `$(...)` is what addresses the new group.
    try:
        _emit(arguments, {"uuid": uuid}, [uuid])
    except _Unwritten:
        # The group is made, as `add` has it, and has no create key to settle it with.
        _report(f"uuid: {uuid}")
        raise

    return 0


def _update_group(arguments: argparse.Namespace) -> int:
    # Refused before anything is dialed, as `update` refuses it: success for a body naming
    # nothing is one a script cannot tell from a change.
    if arguments.name is None and arguments.notes is None:
        _report("update-group needs something to change: --name or --notes")
        return 2

    client = _open(arguments)
    etag = client.update_group(
        arguments.uuid, name=arguments.name, notes=arguments.notes, if_match=arguments.if_match
    )

    _emit(arguments, _left({"uuid": arguments.uuid}, etag), [f"updated {arguments.uuid}"])
    return 0


def _remove_group(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    client.delete_group(arguments.uuid, if_match=arguments.if_match)

    _emit(arguments, {"uuid": arguments.uuid}, [f"removed {arguments.uuid}"])
    return 0


def _group(group: api.Group) -> dict[str, object]:
    """A group as `-o json` prints it: notes and a tag only when it was read, not listed."""
    document: dict[str, object] = {"uuid": group.uuid, "name": group.name, "parent": group.parent}
    _set_moment(document, "created", group.created)
    _set_moment(document, "modified", group.modified)
    if group.is_read:
        document["notes"] = group.notes

    _left(document, group.read_etag)
    return document


def _entries(arguments: argparse.Namespace) -> int:
    client = _open(arguments)

    found = client.entries(arguments.group, include_expired=arguments.include_expired)

    lines = []
    for entry in found:
        # A withheld title is not a title, and reading one raises. Asked first rather than
        # caught, so one withheld title does not end the listing.
        title = "(withheld)" if TITLE in entry.withheld else entry.title
        lines.append(f"{entry.uuid}  {title}")

    _emit(arguments, [_listed_entry(entry) for entry in found], lines)
    return 0


def _listed_entry(entry: api.Entry) -> dict[str, object]:
    """A listed entry as `-o json` prints it: a withheld title or URL is named, never empty."""
    document: dict[str, object] = {"uuid": entry.uuid, "group": entry.group}
    if TITLE not in entry.withheld:
        document["title"] = entry.title
    if URL not in entry.withheld:
        document["url"] = entry.url

    _set_moment(document, "created", entry.created)
    _set_moment(document, "modified", entry.modified)
    document["withheld"] = list(entry.withheld)
    return document


def _show(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    entry = client.entry(arguments.uuid, if_match=arguments.if_match)
    # `GateClient.entry` never answers without the strings: `Entry.read` refuses such an answer.
    # Narrowed here the same way, as `fetch` narrows an attachment's bytes, because a fallback to
    # none would print an entry holding nothing, which is the guess refused there.
    strings = entry.fields
    if strings is None:
        raise ProtocolError("the gate sent an entry with no strings")

    # A withheld value is not a value, and reading one raises, so it is asked about by name rather
    # than read. Every other one is worked out before anything is printed, so a value `--resolve`
    # cannot give fails the command with nothing printed rather than half an entry. Resolved
    # together, so that every entry they name is read once and the entry itself not again, and
    # protected wherever a protected value went in, a password a URL borrows among them.
    protected = list(entry.protected)
    if arguments.resolve:
        resolved = refs.resolve_entry(client, entry)
        values = {name: found.value for name, found in resolved.items()}
        protected += [
            name for name, found in resolved.items() if found.protected and name not in protected
        ]
    else:
        values = {name: strings[name] for name in strings if name not in entry.withheld}

    lines = [f"uuid:  {entry.uuid}", f"group: {entry.group}"]
    document: dict[str, object] = {"uuid": entry.uuid, "group": entry.group}
    _set_moment(document, "created", entry.created)
    _set_moment(document, "modified", entry.modified)

    # Every read carries the entry's expiry, `None` for never, since `Entry.read` refuses a read
    # without it.
    lines.append(f"expires: {_shown(entry.expires, entry.expired)}")
    document["expires"] = None if entry.expires is None else _moment(entry.expires)
    document["expired"] = entry.expired

    # A built-in icon has neither a name nor a digest, and a custom icon may have no name: `null`
    # in a document, and no line here, where a word for it would read as a name.
    lines.append(f"icon: {entry.icon}")
    if entry.icon_name is not None:
        lines.append(f"icon name: {entry.icon_name}")
    if entry.icon_sha256 is not None:
        lines.append(f"icon sha256: {entry.icon_sha256}")
    document["icon"] = entry.icon
    document["iconName"] = entry.icon_name
    document["iconSha256"] = entry.icon_sha256

    for name in sorted(strings):
        guarded = " (protected)" if name in protected else ""
        # A value is escaped as a name is, since one line per field is what this output promises:
        # a line feed in the notes would otherwise print a `Password:` row of its own, above the
        # real one, written by whoever may change the notes and not the password.
        shown = "(withheld)" if name in entry.withheld else values[name]
        lines.append(f"{name}: {shown}{guarded}")

    # The values as they are, which `json` escapes itself, and a withheld one only by its name.
    document["fields"] = {name: values[name] for name in sorted(values)}
    document["protected"] = protected
    document["withheld"] = list(entry.withheld)
    _left(document, entry.read_etag)

    _emit(arguments, document, lines)
    return 0


def _add(arguments: argparse.Namespace) -> int:
    given = _custom(arguments)
    if given is None:
        # Exit 2, which a shell reads as the arguments having been wrong, before anything is
        # dialed: a name an entry holds once cannot be made twice.
        return 2

    read = [name for name, value, _ in given if value is None]
    if not _console() and int(arguments.password) + len(read) > 1:
        # Standard input holds one value, as `_secret` reads it, so a second would be refused only
        # once the first had been read. Named by option, since what was given is the problem.
        _report(
            "without a terminal, standard input holds one value, so only one of --password and a "
            "--protected-field given as a name alone may read it",
        )
        return 2

    picture = _icon_picture(arguments)

    client = _open(arguments)
    # Made here rather than by the library, so that whatever stops the create, Ctrl+C among it,
    # leaves the key and the identifier to name. Asked before a secret is read, so a key that
    # cannot be sent is exit 2 with no value of the entry typed.
    key = api.new_create_key() if arguments.create_key is None else arguments.create_key
    try:
        uuid = client.entry_uuid(key)
    except ValueError as unusable:
        _report(f"--create-key: {unusable}")
        return 2

    password = None
    if arguments.password:
        # Read rather than argued, for the same reason the invitation is: an argument is in the
        # process list, where anything running as this user can read it.
        password = _secret("Password for the new entry: ")

    fields: dict[str, api.NewField] = {}
    for name, value, protected in given:
        if value is None:
            # The same, for a protected field given as its name alone, each asked for in turn.
            value = _secret(f"Value of the protected field {name}: ")

        fields[name] = api.NewField(value, protected=protected)

    stored: list[bool] = []
    try:
        made = client.create_entry(
            group=arguments.group,
            title=arguments.title,
            username=arguments.username,
            password=password,
            url=arguments.url,
            notes=arguments.notes,
            expires=arguments.expires,
            fields=fields,
            create_key=key,
            icon=arguments.icon,
            icon_name=arguments.icon_name,
            icon_picture=picture,
            on_icon_name=stored.append,
            retry_create_timeout=(
                transport.KEEP
                if arguments.retry_create_timeout is None
                else arguments.retry_create_timeout
            ),
        )
    except KeyboardInterrupt as interrupt:
        # Named whatever the create had reached, since nothing here can tell: settling a create
        # that never left makes the entry, which is what was asked for.
        raise _Unsettled(key, uuid) from interrupt

    document: dict[str, object] = {"uuid": made}
    told = _name_stored(document, stored)

    # The identifier alone, so `$(pykeepassgate add ...)` is what addresses the new entry.
    try:
        _emit(arguments, document, [made])
    except _Unwritten:
        # The entry is made, so a script that cannot read its identifier would make it again.
        _report(f"create key: {key}")
        _report(f"uuid: {made}")
        raise

    if arguments.output == "plain":
        # On standard error, for the same reason.
        for line in told:
            _report(line)

    return 0


def _custom(arguments: argparse.Namespace) -> list[tuple[str, str | None, bool]] | None:
    """The custom fields `add` makes its entry with, or `None` once a name given twice is refused.

    Each is its name, its value or `None` for a value still to read, and whether it is protected.
    Refused rather than the later value kept, because either choice would make an entry other
    than the entry asked for, and a body holds a name once.
    """
    given: list[tuple[str, str | None, bool]] = [
        (name, value, False) for name, value in arguments.field
    ]
    given += [(name, value, True) for name, value in arguments.protected_field]

    names: set[str] = set()
    for name, _, _ in given:
        if name in names:
            _report("add names one field twice, and an entry holds a name once")
            return None

        names.add(name)

    return given


def _update(arguments: argparse.Namespace) -> int:
    # Refused before anything is dialed. The library writes nothing for a body naming nothing,
    # and a command that reports success for that is one a script cannot tell from a change.
    named = (
        arguments.title,
        arguments.username,
        arguments.url,
        arguments.notes,
        arguments.expires,
        arguments.icon,
        arguments.icon_name,
        arguments.icon_picture,
    )
    if all(value is None for value in named) and not arguments.password:
        _report(
            "update needs something to change: --title, --username, --url, --notes, --expires, "
            "--icon, --icon-name, --icon-picture or --password",
        )
        # Exit 2, which a shell reads as the arguments having been wrong.
        return 2

    picture = _icon_picture(arguments)

    client = _open(arguments)

    password = None
    if arguments.password:
        # Read rather than argued, as `add` reads one.
        password = _secret("New password: ")

    stored: list[bool] = []
    etag = client.update_entry(
        arguments.uuid,
        title=arguments.title,
        username=arguments.username,
        password=password,
        url=arguments.url,
        notes=arguments.notes,
        expires=arguments.expires,
        icon=arguments.icon,
        icon_name=arguments.icon_name,
        icon_picture=picture,
        on_icon_name=stored.append,
        if_match=arguments.if_match,
    )

    document = _left({"uuid": arguments.uuid}, etag)
    told = _name_stored(document, stored)
    _emit(arguments, document, [f"updated {arguments.uuid}", *told])
    return 0


def _remove(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    client.delete_entry(arguments.uuid, if_match=arguments.if_match)
    _emit(arguments, {"uuid": arguments.uuid}, [f"removed {arguments.uuid}"])
    return 0


def _fields(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    found = client.fields(arguments.uuid, if_match=arguments.if_match)

    # Each with the entry's tag when the gate gave one, since a field the listing named is taken
    # off under that tag without being read first.
    _emit(
        arguments,
        [
            _left({"name": field.name, "protected": field.protected}, field.read_etag)
            for field in found
        ],
        [
            field.name + (" (protected)" if field.protected else "")
            for field in found
        ],
    )
    return 0


def _field(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    found = client.field(arguments.uuid, arguments.name, if_match=arguments.if_match)

    # Read before anything is printed: a value the rule withholds raises `Withheld`, which leaves
    # through `main` as exit 1. Printing `(withheld)` as `show` does would hand a script that
    # reads one value a word it would take for the value, and set somewhere as a password.
    value = found.value

    document: dict[str, object] = {"name": found.name, "protected": found.protected, "value": value}
    _left(document, found.read_etag)
    _emit(arguments, document, [value])
    return 0


def _value(arguments: argparse.Namespace, prompt: str) -> str:
    """A field's value, as argued, or read from standard input as a password is."""
    if arguments.value is not None:
        return str(arguments.value)

    return _secret(prompt)


def _add_field(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    value = _value(arguments, f"Value of {arguments.name}: ")
    etag = client.create_field(
        arguments.uuid,
        arguments.name,
        value,
        protected=arguments.protected,
        if_match=arguments.if_match,
    )

    _emit(
        arguments,
        _left({"uuid": arguments.uuid, "name": arguments.name}, etag),
        [f"added {arguments.name} to {arguments.uuid}"],
    )
    return 0


def _update_field(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    value = _value(arguments, f"New value of {arguments.name}: ")
    etag = client.update_field(arguments.uuid, arguments.name, value, if_match=arguments.if_match)

    _emit(
        arguments,
        _left({"uuid": arguments.uuid, "name": arguments.name}, etag),
        [f"updated {arguments.name} on {arguments.uuid}"],
    )
    return 0


def _strip_field(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    etag = client.strip_field(arguments.uuid, arguments.name, if_match=arguments.if_match)

    _emit(
        arguments,
        _left({"uuid": arguments.uuid, "name": arguments.name}, etag),
        [f"stripped {arguments.name} from {arguments.uuid}"],
    )
    return 0


def _attachments(arguments: argparse.Namespace) -> int:
    client = _open(arguments)

    found = client.attachments(arguments.uuid, if_match=arguments.if_match)

    _emit(
        arguments,
        [
            _left({"name": attachment.name, "size": attachment.size}, attachment.read_etag)
            for attachment in found
        ],
        [f"{attachment.size:>10}  {attachment.name}" for attachment in found],
    )
    return 0


def _fetch(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    attachment = client.attachment(
        arguments.uuid, arguments.name, if_match=arguments.if_match
    )

    # `GateClient.attachment` never answers without the bytes: `Attachment.read` refuses such an
    # answer rather than guess at one. Refused here the same way, as a `ProtocolError` rather than
    # the `AttributeError` asking a listed attachment for its bytes raises, because a fallback to
    # no bytes would write an empty file and report it written, which is the guess refused there.
    if not attachment.is_read:
        raise ProtocolError("the gate sent an attachment with no content")

    content = attachment.content

    # Owner read and write only, never through a link at the name, and a file already there
    # narrowed before the content goes in, as the identity's own files are written: what a
    # database holds is as often a key as anything, and `write_bytes` left it readable by every
    # account under the usual umask.
    try:
        write_owner_only(arguments.to, content)
    except StorageError as error:
        # The gate has answered by now. The failure is in the place the file was to go: a directory,
        # a file that may not be replaced, a folder that is not there, a link. That is an argument
        # that cannot be done as given, which is what exit code 2 means, while the exception
        # reaching `main` would read as a failure of the gate's. The sentence names the path.
        _report(error)
        return 2

    document: dict[str, object] = {
        "uuid": arguments.uuid,
        "name": arguments.name,
        "size": len(content),
        "path": str(arguments.to),
    }
    _left(document, attachment.read_etag)
    _emit(arguments, document, [f"wrote {len(content)} bytes to {arguments.to}"])
    return 0


def _head(arguments: argparse.Namespace) -> int:
    """Ask a route with HEAD, which reads nothing, and print the tag it answered with."""
    client = _open(arguments)
    tag = client.head(_headed(arguments), if_match=getattr(arguments, "if_match", None))

    # The tag alone, as `field` prints a value alone, for a script to read, and nothing where
    # the gate gave none: absent is not empty, and `-o json` leaves `etag` out the same way.
    _emit(arguments, _left({}, tag), [] if tag is None else [tag])
    return 0


def _headed(arguments: argparse.Namespace) -> str:
    """The path the read command of this kind asks, which `head` asks with HEAD instead."""
    kind = arguments.kind
    if kind == "status":
        return STATUS_PATH
    if kind == "whoami":
        return IDENTITY_PATH
    if kind == "groups":
        under = arguments.under
        return "/groups" if under is None else f"/groups/{_segment(under)}/groups"
    if kind == "entries":
        group = arguments.group
        return "/entries" if group is None else f"/groups/{_segment(group)}/entries"
    if kind == "access":
        if arguments.entry is not None:
            return f"/entries/{_segment(arguments.entry)}/access"
        return f"/groups/{_segment(arguments.group)}/access"
    if kind == "group":
        return f"/groups/{_segment(arguments.uuid)}"

    entry = f"/entries/{_segment(arguments.uuid)}"
    below = {"entry": "", "fields": "/fields", "attachments": "/attachments"}
    if kind in below:
        return entry + below[kind]

    plural = "fields" if kind == "field" else "attachments"
    return f"{entry}/{plural}/{_segment(arguments.name)}"


def _attaching(
    arguments: argparse.Namespace,
    write: Callable[[api.GateClient, bytes], str | None],
    done: str,
) -> int:
    """Read the file an attachment comes from, and only then dial, write it and report the write.

    `done` is the plain line's wording for what was done, as the field commands word it.

    Read first, so a file that is not there or will not read is an argument that cannot be done
    as given, exit 2 with nothing dialed, as a place `fetch` cannot write to is.
    """
    try:
        content = arguments.source.read_bytes()
    except OSError as error:
        _report(error)
        return 2

    client = _open(arguments)
    etag = write(client, content)

    _emit(
        arguments,
        _left({"uuid": arguments.uuid, "name": arguments.name, "size": len(content)}, etag),
        [f"{done}, {len(content)} bytes"],
    )
    return 0


def _add_attachment(arguments: argparse.Namespace) -> int:
    return _attaching(
        arguments,
        lambda client, content: client.create_attachment(
            arguments.uuid, arguments.name, content, if_match=arguments.if_match
        ),
        f"added {arguments.name} to {arguments.uuid}",
    )


def _update_attachment(arguments: argparse.Namespace) -> int:
    return _attaching(
        arguments,
        lambda client, content: client.update_attachment(
            arguments.uuid, arguments.name, content, if_match=arguments.if_match
        ),
        f"updated {arguments.name} on {arguments.uuid}",
    )


def _strip_attachment(arguments: argparse.Namespace) -> int:
    client = _open(arguments)
    etag = client.strip_attachment(arguments.uuid, arguments.name, if_match=arguments.if_match)

    _emit(
        arguments,
        _left({"uuid": arguments.uuid, "name": arguments.name}, etag),
        [f"stripped {arguments.name} from {arguments.uuid}"],
    )
    return 0


if __name__ == "__main__":  # pragma: no cover, the module entry point
    raise SystemExit(main())
