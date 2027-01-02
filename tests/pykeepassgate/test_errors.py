"""The promise `errors.py` makes: one root, and names that show a caller what to do next."""

from __future__ import annotations

import inspect
import pickle
import re
from datetime import UTC, datetime
from pathlib import Path

import pytest

import pykeepassgate
import pykeepassgate.api as api
import pykeepassgate.errors as errors

#: The root of the repository, if these tests are in one, as `test_reference.py` finds it.
REPOSITORY = Path(__file__).resolve().parents[2]

#: The page that lists what to catch.
PAGE = REPOSITORY / "docs" / "pykeepassgate.md"

#: The standard library's exceptions this client raises, each for a mistake in the calling program
#: rather than anything the gate answered.
STANDARD = {"ValueError", "AttributeError", "KeyError", "TypeError"}


def test_everything_this_library_raises_has_one_root() -> None:
    # The reason a caller can wrap a whole session in `except GateError` and be sure it caught this
    # library rather than the standard library as well.
    raised = [
        value
        for _, value in inspect.getmembers(errors, inspect.isclass)
        if issubclass(value, Exception) and value.__module__ == errors.__name__
    ]

    assert len(raised) > 1
    for kind in raised:
        assert issubclass(kind, errors.GateError)


def test_everything_this_library_raises_is_exported_from_api() -> None:
    # `api` is the one name a program imports, and catching a failure should not mean reaching into
    # `errors` for it. Every class, rather than a list written here, so the next one added is
    # checked without anybody remembering to add it.
    raised = [
        name
        for name, value in inspect.getmembers(errors, inspect.isclass)
        if issubclass(value, Exception) and value.__module__ == errors.__name__
    ]

    assert "StorageError" in raised
    for name in raised:
        assert name in api.__all__
        assert getattr(api, name) is getattr(errors, name)


def test_everything_this_library_raises_is_exported_from_the_package_as_well() -> None:
    # The package root hands out `pair` and `GateClient`, so a program importing nothing else
    # has to be able to catch whatever those two raise without going looking for it.
    raised = [
        name
        for name, value in inspect.getmembers(errors, inspect.isclass)
        if issubclass(value, Exception) and value.__module__ == errors.__name__
    ]

    for name in raised:
        assert name in pykeepassgate.__all__
        assert getattr(pykeepassgate, name) is getattr(errors, name)


def test_the_table_of_what_to_catch_names_everything_this_client_raises() -> None:
    # A row for every class `errors.py` defines but the root, which the text above the table
    # names instead, and one for each of the standard library's that a caller can meet. A class
    # added without a row fails here, and so does a row left behind by a class taken away.
    #
    # Skipped only where these tests are not in the repository, as `test_reference.py` skips. A
    # page missing inside it fails: a skip would turn the one check holding the table to this
    # module into a green skip whenever a page was moved or renamed.
    if not (REPOSITORY / "pyproject.toml").exists():  # pragma: no cover, only outside it
        pytest.skip(f"no repository at {REPOSITORY}, so no page to hold to this module")

    if not PAGE.exists():
        pytest.fail(f"no page at {PAGE} to hold to this module, which is where it is kept")

    section = PAGE.read_text("utf-8").split("## Errors to catch", 1)[1].split("\n## ", 1)[0]
    rows = set(re.findall(r"^\| `(\w+)` \|", section, flags=re.MULTILINE))
    raised = {
        name
        for name, value in inspect.getmembers(errors, inspect.isclass)
        if issubclass(value, Exception) and value.__module__ == errors.__name__
    }

    assert rows == (raised - {"GateError"}) | STANDARD


#: One of every class `errors.py` defines, each made with everything its constructor takes, which
#: is what a copy taken to another process has to be made again from.
PICKLED: dict[type[Exception], Exception] = {
    errors.IncompatibleGate: errors.IncompatibleGate("versions differ", "0.1.0", "0.2.0"),
    errors.RenewalTooEarly: errors.RenewalTooEarly(
        "not before then", datetime(2030, 1, 2, 3, 4, 5, tzinfo=UTC)
    ),
    errors.GateUnavailable: errors.GateUnavailable("not now", "teapot", 2.0),
    errors.GateBusy: errors.GateBusy("busy", 2.0, datetime(2030, 1, 2, 3, 4, 5, tzinfo=UTC)),
    errors.DatabaseLocked: errors.DatabaseLocked("locked", 2.0),
    errors.AuthorityUndecided: errors.AuthorityUndecided("undecided", 2.0),
    errors.Withheld: errors.Withheld("Password", listed=True, through="{REF:P@I:" + "0" * 32 + "}"),
    errors.RouteRefused: errors.RouteRefused(404, "no such route"),
    errors.PreconditionFailed: errors.PreconditionFailed("precondition failed"),
    errors.NoField: errors.NoField(),
    errors.NoAttachment: errors.NoAttachment(),
    errors.NoIcon: errors.NoIcon(),
    errors.CreateUncertain: errors.CreateUncertain("0f1e2d3c" * 4, "A9C6" * 8),
    errors.UuidTaken: errors.UuidTaken("A9C6" * 8),
}


@pytest.mark.parametrize(
    "kind",
    [
        value
        for _, value in inspect.getmembers(errors, inspect.isclass)
        if issubclass(value, Exception) and value.__module__ == errors.__name__
    ],
    ids=lambda kind: kind.__name__,
)
def test_every_exception_survives_being_pickled_as_what_it_was(kind: type[Exception]) -> None:
    # A process pool pickles an exception raised in a worker. A class whose constructor takes more
    # than a message cannot be made again from the message `Exception` keeps: two of them could not
    # be copied at all, and `Withheld` came back as a sentence built around itself.
    made = PICKLED.get(kind) or kind("a message")
    copied = pickle.loads(pickle.dumps(made))  # noqa: S301, its own bytes

    assert type(copied) is kind
    assert str(copied) == str(made)
    assert vars(copied) == vars(made)


def test_the_pairing_failures_are_one_family() -> None:
    # A caller that only wants to know whether pairing worked can catch one class, and a caller that
    # wants to know whether to try again can catch the two that tell it.
    for kind in (errors.ProofRefused, errors.PairingRefused, errors.PairingUnanswered):
        assert issubclass(kind, errors.PairingError)


def test_a_refusal_keeps_the_status_and_the_word_it_came_with() -> None:
    refused = errors.RouteRefused(404, "no such route")

    assert refused.status == 404
    assert refused.error == "no such route"
    assert "404" in str(refused)


def test_a_refusal_with_no_word_ends_at_its_status() -> None:
    # An answer with no body names no word, and a message ending in a colon reads as though
    # something that was there got cut off. The word, when there is one, still follows it.
    refused = errors.RouteRefused(413, "")

    assert str(refused) == "the gate answered 413"
    assert refused.error == ""
    assert str(errors.RouteRefused(404, "no such route")) == "the gate answered 404: no such route"


def test_nothing_is_told_apart_only_by_its_message() -> None:
    # Two failures a caller has to act on differently are two classes. This is the check that stops
    # a later one being added as a string in an existing message instead: an unanswered dialog does
    # not spend the invitation and a refused one does, so catching both together loses the answer.
    assert not issubclass(errors.PairingUnanswered, errors.PairingRefused)
    assert not issubclass(errors.PairingRefused, errors.PairingUnanswered)


def test_every_error_with_a_remedy_of_its_own_is_directly_under_gate_error() -> None:
    # Each of these is its own row in the tables a caller acts on, and each calls for something
    # different to do next. A class moved under another is caught by the wrong handler: a revoked
    # client under `TransportError` would be retried by code that retries a connection that failed,
    # and a refused route under `GateUnavailable` would be waited out as a `503`.
    separate = (
        errors.GateUnavailable,
        errors.NotAdmitted,
        errors.Withheld,
        errors.RouteRefused,
        errors.PairingError,
        errors.MalformedToken,
        errors.ProtocolError,
        errors.StorageError,
        errors.TransportError,
        errors.Unresolved,
        errors.AmbiguousName,
        errors.UuidTaken,
    )

    for kind in separate:
        assert kind.__bases__ == (errors.GateError,), f"{kind.__name__} is under something else"


def test_every_503_is_one_family_with_one_class_per_word() -> None:
    # A caller that waits out any `503` catches the base; one that waits out a lock and not a
    # busy KeePass catches the one it means. None of them sits under another, or a lock
    # caught as `GateBusy` would spend the budget for a busy KeePass.
    for kind, word in (
        (errors.GateBusy, "busy"),
        (errors.DatabaseLocked, "locked"),
        (errors.AuthorityUndecided, "undecided"),
        (errors.StoreLost, "lost"),
        (errors.StoreSplit, "split"),
        (errors.StoreOutdated, "outdated"),
        (errors.StoreStopped, "stopped"),
        (errors.StoreFrozen, "frozen"),
    ):
        assert kind.__bases__ == (errors.GateUnavailable,), f"{kind.__name__} is elsewhere"
        assert kind.word == word

        refused = kind("not now", 2.0)
        assert (refused.error, refused.retry_after) == (word, 2.0)


def test_a_part_an_entry_does_not_carry_is_a_refused_route_with_a_class_per_word() -> None:
    # Under `RouteRefused`, so a caller that caught every `404` before these words existed still
    # catches them, and neither under the other, so a caller acting on a missing attachment is not
    # handed a missing field.
    for kind, word in ((errors.NoField, "no field"), (errors.NoAttachment, "no attachment")):
        assert kind.__bases__ == (errors.RouteRefused,), f"{kind.__name__} is elsewhere"
        assert kind.word == word

        refused = kind()
        assert (refused.status, refused.error) == (404, word)
        assert str(refused) == f"the gate answered 404: {word}"


def test_an_icon_the_database_does_not_hold_is_a_refused_route_with_a_class_of_its_own() -> None:
    # Under `RouteRefused`, so a caller that catches every `409` catches it, and told from the
    # `conflict` of a taken name, which another icon does not settle.
    refused = errors.NoIcon()

    assert errors.NoIcon.__bases__ == (errors.RouteRefused,)
    assert (refused.status, refused.error) == (409, "no icon")
    assert str(refused) == "the gate answered 409: no icon"


def test_a_create_left_unsettled_is_a_transport_error_and_carries_how_to_settle_it() -> None:
    # Under `TransportError`, so a handler written for a connection that failed still catches a
    # create whose answer was lost, and with the key and the identifier and nothing the entry
    # holds, since an exception is what is logged.
    uncertain = errors.CreateUncertain("0f1e2d3c" * 4, "A9C6" * 8)

    assert errors.CreateUncertain.__bases__ == (errors.TransportError,)
    assert (uncertain.create_key, uncertain.uuid) == ("0f1e2d3c" * 4, "A9C6" * 8)
    assert "0f1e2d3c" * 4 in str(uncertain)
    assert "A9C6" * 8 in str(uncertain)
    assert "UuidTaken" in str(uncertain)


def test_an_identifier_taken_is_neither_a_refused_route_nor_a_failed_connection() -> None:
    # Its own class under the root: a caller catching every `409` as a refusal would read it as a
    # name in the body that is taken, and a caller catching `TransportError` would send it again.
    taken = errors.UuidTaken("A9C6" * 8)

    assert not issubclass(errors.UuidTaken, errors.RouteRefused | errors.TransportError)
    assert taken.uuid == "A9C6" * 8
    assert "A9C6" * 8 in str(taken)


def test_nothing_paired_is_a_storage_error_and_only_that() -> None:
    # The command line used to catch the standard library's `FileNotFoundError` by name for it.
    # Under `StorageError` it is caught with the rest, and by nothing outside this tree.
    assert errors.NotPaired.__bases__ == (errors.StorageError,)
    assert not issubclass(errors.NotPaired, OSError)


def test_a_withheld_value_is_not_an_attribute_error() -> None:
    # `getattr(entry, "password", "")` and `hasattr` catch `AttributeError`, so a withheld secret
    # raised as one would become a default without a word. That is kept for what was never read.
    assert not issubclass(errors.Withheld, AttributeError)


def test_a_withheld_value_names_the_field_and_what_would_open_it() -> None:
    refused = errors.Withheld("Password")

    assert refused.name == "Password"
    assert "'Password'" in str(refused)
    assert "the rule that lets this client read the entry does not grant `P`" in str(refused)
    assert "operator can add" in str(refused)
    assert "list the entry" in str(errors.Withheld("Title", listed=True))


def test_a_withheld_value_reached_through_a_reference_names_the_reference() -> None:
    # The value asked for was another one, so the message names the reference that stood for this
    # value.
    refused = errors.Withheld("Password", through="{REF:P@I:" + "A1" * 16 + "}")

    assert refused.name == "Password"
    assert str(refused).startswith("'Password', which {REF:P@I:A1")
    assert "read the entry holding it does not grant `P`" in str(refused)


def test_a_503_with_a_word_nobody_knows_keeps_it() -> None:
    refused = errors.GateUnavailable("not now", "teapot", 2.0)

    assert (refused.error, refused.retry_after) == ("teapot", 2.0)
    assert errors.GateUnavailable("not now").error == ""
