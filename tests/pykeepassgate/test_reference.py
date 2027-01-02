"""The claim that this is the reference client, made checkable.

`src/pykeepassgate/README.md` calls a route the gate serves and this client does not cover a gap,
and a method here with no route behind it a lie. Until the plugin's routing table was a document,
that was a promise. Now it is a file, so it is a test: this reads the same `openapi.yaml` the plugin
embeds and holds the client to it.

The map below is the whole of the claim. Adding a route to the document fails this until somebody
adds the call, and removing one fails it until somebody removes the call.
"""

from __future__ import annotations

import base64
import inspect
import re
import tomllib
from pathlib import Path
from typing import Any

import pytest
import yaml

from pykeepassgate import __version__, api, create_key
from pykeepassgate import client as client_module
from pykeepassgate import model as model_module
from pykeepassgate import pairing as pairing_module
from pykeepassgate import testing as testing_module
from pykeepassgate.client import GateClient
from pykeepassgate.pairing import Pairing

#: `operationId` to what a caller uses to reach it. Written here rather than in the package because
#: it is an assertion about the package rather than something the package needs.
#:
#: One name appears against two operations twice over. `head()` answers for every `head` the
#: document declares, because a `head` carries no content and so has nothing to shape per route. And
#: `entries()` asks the flat sweep with no group and the group's own listing with one, because they
#: are two questions rather than one narrowed, and a caller chooses between them by naming a group
#: or not.
COVERED = {
    "getStatus": (GateClient, "status"),
    "headStatus": (GateClient, "head"),
    "getIdentity": (GateClient, "identity"),
    "headIdentity": (GateClient, "head"),
    "revokeCertificate": (GateClient, "revoke_certificate"),
    "renewCertificate": (GateClient, "renew"),
    "pairHello": (Pairing, "hello"),
    "pairRequest": (Pairing, "request"),

    "listGroups": (GateClient, "groups"),
    "headGroups": (GateClient, "head"),
    "readGroup": (GateClient, "group"),
    "headGroup": (GateClient, "head"),
    "listSubgroups": (GateClient, "subgroups"),
    "headSubgroups": (GateClient, "head"),
    "createGroup": (GateClient, "create_group"),
    "updateGroup": (GateClient, "update_group"),
    "deleteGroup": (GateClient, "delete_group"),
    "getGroupAccess": (GateClient, "group_access"),
    "headGroupAccess": (GateClient, "head"),

    "listEntries": (GateClient, "entries"),
    "headEntries": (GateClient, "head"),
    "listGroupEntries": (GateClient, "entries"),
    "headGroupEntries": (GateClient, "head"),
    "readEntry": (GateClient, "entry"),
    "headEntry": (GateClient, "head"),
    "createEntry": (GateClient, "create_entry"),
    "updateEntry": (GateClient, "update_entry"),
    "deleteEntry": (GateClient, "delete_entry"),
    "getEntryAccess": (GateClient, "entry_access"),
    "headEntryAccess": (GateClient, "head"),

    "listFields": (GateClient, "fields"),
    "headFields": (GateClient, "head"),
    "readField": (GateClient, "field"),
    "headField": (GateClient, "head"),
    "createField": (GateClient, "create_field"),
    "updateField": (GateClient, "update_field"),
    "stripField": (GateClient, "strip_field"),

    "listAttachments": (GateClient, "attachments"),
    "headAttachments": (GateClient, "head"),
    "readAttachment": (GateClient, "attachment"),
    "headAttachment": (GateClient, "head"),
    "createAttachment": (GateClient, "create_attachment"),
    "updateAttachment": (GateClient, "update_attachment"),
    "stripAttachment": (GateClient, "strip_attachment"),
}

#: The root of the repository, if these tests are in one, which its `pyproject.toml` shows.
REPOSITORY = Path(__file__).resolve().parents[2]

DOCUMENT = REPOSITORY / "src" / "KeePassGate" / "Spec" / "openapi.yaml"


def routing_table() -> dict[str, Any]:
    """The routing table the plugin embeds, or a failure that names where it was looked for.

    Skipped only where these tests are not in the repository, which leaves nothing to hold the
    client to. Inside it, a document that is not at its path fails rather than skips: the plugin
    embeds it by path, so moving it is one edit on that side, and a skip here would turn the
    check that this client covers every route the gate serves into a row of green skips.
    """
    if not (REPOSITORY / "pyproject.toml").exists():  # pragma: no cover, only outside it
        pytest.skip(f"no repository at {REPOSITORY}, so no routing table to hold the client to")

    if not DOCUMENT.exists():
        pytest.fail(f"no routing table at {DOCUMENT}, which is where the plugin embeds it from")

    parsed: dict[str, Any] = yaml.safe_load(DOCUMENT.read_text("utf-8"))
    return parsed


def listing_of(kind: str, *listed: dict[str, Any]) -> dict[str, Any]:
    """The answer to a listing of `groups` or `entries`, with every member the document requires.

    Each group and entry is given as the test needs it, and gets the moments the gate answers it
    with beside that.
    """
    moments = {"created": "2026-01-02T03:04:05Z", "modified": "2026-02-03T04:05:06Z"}
    return {kind: [{**moments, **each} for each in listed], "count": len(listed)}


#: The members of an entry's read about its icon, for an entry with the built-in icon `0`.
BUILT_IN_ICON: dict[str, Any] = {"icon": "0", "iconName": None, "iconSha256": None}


@pytest.fixture(scope="module")
def document() -> dict[str, Any]:
    """The routing table the plugin embeds, read from the same file it embeds."""
    return routing_table()


#: The keys under a path item that are operations. OpenAPI 3.0.3 also allows `summary`,
#: `description`, `parameters`, `servers` and `$ref` there, and the plugin's reader ignores them.
#: Reading every key as a method would make this file report a `TypeError` out of a helper whose
#: whole job is to report that the document and this client disagree.
METHODS = frozenset(
    {"get", "put", "post", "delete", "options", "head", "patch", "trace"}
)


def operations(document: dict[str, Any]) -> dict[str, dict[str, Any]]:
    """Every declared operation, by name."""
    found: dict[str, dict[str, Any]] = {}
    for path, methods in document["paths"].items():
        for method, operation in methods.items():
            if method not in METHODS:
                continue

            found[operation["operationId"]] = {"path": path, "method": method, **operation}

    return found


def test_this_client_is_installed_as_the_version_the_repository_holds() -> None:
    """One version for the plugin, this client and the document, written once.

    The build writes `Version` from `Directory.Build.props` into the document as it embeds it, so
    the document needs holding to nothing here. That leaves the install: hatchling reads the same
    line for the package, and an install made before the number moved keeps the version it was made
    with. The test reads that line as hatchling does, by the path and the pattern `pyproject.toml`
    gives it.
    """
    if not (REPOSITORY / "pyproject.toml").exists():  # pragma: no cover, only outside it
        pytest.skip(f"no repository at {REPOSITORY}, so no version to hold the client to")

    project = tomllib.loads((REPOSITORY / "pyproject.toml").read_text("utf-8"))
    source = project["tool"]["hatch"]["version"]
    written = re.search(source["pattern"], (REPOSITORY / source["path"]).read_text("utf-8"))

    assert written is not None, f"{source['path']} holds no version hatchling can read"
    assert __version__ == written.group("version")


def test_every_operation_the_gate_declares_has_a_call_here(document: dict[str, Any]) -> None:
    declared = set(operations(document))

    assert declared == set(COVERED), (
        "the operations of the document and of this client differ: "
        f"only in the document {sorted(declared - set(COVERED))}, "
        f"only here {sorted(set(COVERED) - declared)}"
    )


def test_each_call_exists_and_is_callable(document: dict[str, Any]) -> None:
    for name, (owner, method) in COVERED.items():
        missing = f"{name} maps to {owner.__name__}.{method}, which is not there"
        assert hasattr(owner, method), missing
        assert callable(getattr(owner, method))


def test_the_paths_this_client_sends_are_the_paths_the_document_declares(
    document: dict[str, Any],
) -> None:
    # The paths the client keeps as constants. Every other path is held to the document by the
    # request it is sent in, in `test_api_routes`.
    declared = operations(document)

    assert declared["getStatus"]["path"] == client_module.STATUS_PATH
    assert declared["getIdentity"]["path"] == client_module.IDENTITY_PATH
    assert declared["revokeCertificate"]["path"] == client_module.CERTIFICATE_PATH
    assert declared["renewCertificate"]["path"] == client_module.RENEW_PATH
    assert declared["pairHello"]["path"] == pairing_module.HELLO_PATH
    assert declared["pairRequest"]["path"] == pairing_module.REQUEST_PATH


def test_a_listing_the_tests_script_holds_what_the_document_requires(
    document: dict[str, Any],
) -> None:
    group = {"uuid": "", "name": "", "parent": None}
    entry = {"uuid": "", "group": "", "title": "", "url": ""}
    for kind, each, summary, whole in (
        ("groups", group, "GroupSummary", "GroupList"),
        ("entries", entry, "EntrySummary", "EntryList"),
    ):
        schemas = document["components"]["schemas"]
        answer = listing_of(kind, each)
        assert set(answer) == set(schemas[whole]["required"])
        assert set(answer[kind][0]) == set(schemas[summary]["required"])


def test_every_get_declares_the_head_that_answers_for_it(document: dict[str, Any]) -> None:
    """RFC 9110 section 9.3.2: a `head` is what its `get` answers, without the content.

    They are two declarations sharing one handler, so the plugin refuses to load a `get`
    with no `head`. This is the same rule read from the other side, so a document that
    grew a `get` without one fails here before anybody starts KeePass.
    """
    for path, methods in document["paths"].items():
        if "get" in methods:
            assert "head" in methods, f"{path} declares a get and no head"


def test_the_stand_in_gate_answers_in_chunks_where_the_document_declares_it(
    document: dict[str, Any],
) -> None:
    """The stand-in's own list of paths, held to the `Transfer-Encoding` the document declares.

    The plugin's tests hold its answers to the same declarations, so the two cannot come to frame
    one route differently.
    """
    declared, listed = set(), set()
    for path, methods in document["paths"].items():
        if "get" in methods:
            if "Transfer-Encoding" in methods["get"]["responses"]["200"].get("headers", {}):
                declared.add(path)
            if testing_module._SENT_IN_CHUNKS.fullmatch(path):
                listed.add(path)
            head = methods["head"]["responses"]["200"].get("headers", {})
            assert "Transfer-Encoding" not in head, f"a head names no framing: {path}"

    assert declared, "the document declares no answer in chunks"
    assert listed == declared


def test_a_head_is_governed_exactly_as_its_own_get_is(document: dict[str, Any]) -> None:
    """A `head` is governed by whatever its own `get` is governed by.

    One carrying a different verb would answer whether a node is there to a caller its `get`
    would have refused, which is an oracle rather than a route. The same goes for everything else
    that decides who may ask and what is reached, and the plugin refuses to load a pair that
    differs in any of it: whether it reaches attachments, whether it needs a certificate, and
    whether it carries a body.
    """
    for path, methods in document["paths"].items():
        if "get" in methods and "head" in methods:
            head, get = methods["head"], methods["get"]
            for rule in ("x-kpg-verb", "x-kpg-attachments", "x-kpg-unauthenticated"):
                assert head.get(rule) == get.get(rule), (
                    f"{path} declares a head whose {rule} is not its own get's"
                )

            assert ("requestBody" in head) == ("requestBody" in get), (
                f"{path} declares a body on one of its head and its get and not on the other"
            )


def test_both_pairing_routes_declare_what_a_caller_that_may_not_pair_gets(
    document: dict[str, Any],
) -> None:
    """Neither of them answers one thing to everybody, so the document declares both.

    A connection that may not pair gets `401` when the database does not admit it and `404` when it
    does. Declaring only one would leave a client reading this ready for half of the gate's answers.
    The `404` was the one declared, which is the half a stranger never sees.
    """
    for name in ("pairHello", "pairRequest"):
        declared = set(operations(document)[name]["responses"])
        assert {"401", "404"} <= declared, (
            f"{name} answers 401 and 404, and declares {sorted(declared)}"
        )


def test_every_route_naming_a_part_declares_the_word_this_client_raises_for_it(
    document: dict[str, Any],
) -> None:
    """The `404` of each route about one field or one attachment, and the word it names.

    The class is chosen by the word, so a route declaring another `404`, or a response naming
    another word, is a refusal this client would raise as a plain `RouteRefused`. Every route
    with `{name}` after a field or an attachment in its path is held, so a route added later is
    held as well.
    """
    for kind, response in ((api.NoField, "NoField"), (api.NoAttachment, "NoAttachment")):
        described = document["components"]["responses"][response]["description"]
        assert f"`{kind.word}`" in described, f"{response} names no `{kind.word}`"

    held = {
        "/fields/{name}": "#/components/responses/NoField",
        "/attachments/{name}": "#/components/responses/NoAttachment",
    }
    named = 0
    for name, operation in operations(document).items():
        for ending, declared in held.items():
            if operation["path"].endswith(ending):
                named += 1
                assert operation["responses"]["404"] == {"$ref": declared}, name

    assert named, "no route names a field or an attachment, so nothing here was held"


def test_the_two_pairing_routes_are_the_only_ones_reachable_without_a_certificate(
    document: dict[str, Any],
) -> None:
    # `api.pair` relies on this. It has no certificate to offer, so if anything else ever became
    # reachable without one, this client would be the wrong shape for it.
    open_routes = {
        name for name, operation in operations(document).items()
        if operation.get("x-kpg-unauthenticated") is True
    }

    assert open_routes == {"pairHello", "pairRequest"}
    assert callable(api.pair)


def followed(declared: dict[str, Any], document: dict[str, Any]) -> dict[str, Any]:
    """A declaration with its `$ref` followed, which is how the document declares a parameter."""
    while "$ref" in declared:
        target: Any = document
        for part in declared["$ref"].removeprefix("#/").split("/"):
            target = target[part]
        declared = target
    return declared


def test_every_query_parameter_the_gate_reads_is_one_this_client_sends(
    document: dict[str, Any],
) -> None:
    """A query name the gate reads and this client never sends is a gap, as a route would be.

    The flag that leaves expired entries out of the entry listings, which
    `entries(include_expired=False)` sends under the name `client.INCLUDE_EXPIRED` spells, is
    the only query name the document declares. Declared on the path item or on the operation,
    since OpenAPI allows either.
    """
    declared: dict[str, set[str]] = {}
    for methods in document["paths"].values():
        for method, operation in methods.items():
            if method not in METHODS:
                continue

            for given in methods.get("parameters", []) + operation.get("parameters", []):
                parameter = followed(given, document)
                if parameter["in"] == "query":
                    declared.setdefault(parameter["name"], set()).add(operation["operationId"])

    assert declared == {
        client_module.INCLUDE_EXPIRED: {
            "listEntries", "headEntries", "listGroupEntries", "headGroupEntries",
        },
    }
    assert "include_expired" in inspect.signature(GateClient.entries).parameters
    assert list(inspect.signature(GateClient.fields).parameters) == list(
        inspect.signature(GateClient.attachments).parameters
    ), "a listing of an entry's fields takes what a listing of its attachments takes"


def test_every_operation_the_gate_holds_to_a_tag_can_be_sent_one_from_here(
    document: dict[str, Any],
) -> None:
    """A condition the gate reads and this client cannot send is a gap, as a query name would be.

    `If-Match` is declared on the paths whose target has a tag. Every write on them takes
    `if_match`, and every read is reached with one through `get` and `head`, which take it too,
    since a read made under a condition hands back nothing a plain read does not.
    """
    conditional = set()
    for methods in document["paths"].values():
        for method, operation in methods.items():
            if method not in METHODS:
                continue

            for given in methods.get("parameters", []) + operation.get("parameters", []):
                parameter = followed(given, document)
                if parameter["in"] == "header" and parameter["name"] == "If-Match":
                    conditional.add((method, operation["operationId"]))

    assert conditional, "the document declares no condition at all"

    for method, name in sorted(conditional):
        owner, call = COVERED[name]
        if method in ("get", "head"):
            owner, call = GateClient, method

        assert "if_match" in inspect.signature(getattr(owner, call)).parameters, (
            f"{name} takes If-Match and {owner.__name__}.{call} cannot send one"
        )


def test_the_expiry_this_client_reads_and_writes_is_the_member_the_document_declares(
    document: dict[str, Any],
) -> None:
    """Read off a read, written into a create or an update, under the one name `model` spells."""
    schemas = document["components"]["schemas"]

    assert model_module.EXPIRES in schemas["EntryFields"]["properties"]
    assert model_module.EXPIRES in schemas["Entry"]["required"]
    assert "expires" in inspect.signature(GateClient.create_entry).parameters
    assert "expires" in inspect.signature(GateClient.update_entry).parameters


def test_the_icon_this_client_reads_and_writes_is_what_the_document_declares(
    document: dict[str, Any],
) -> None:
    """The members of a read, the three a write chooses an icon by, and the word it is told."""
    schemas = document["components"]["schemas"]
    responses = document["components"]["responses"]
    largest = schemas["EntryFields"]["properties"]["iconPicture"]["maxLength"]
    chosen = {"icon": "icon", "iconName": "icon_name", "iconPicture": "icon_picture"}

    assert set(BUILT_IN_ICON) <= set(schemas["Entry"]["required"])
    assert largest == len(base64.b64encode(bytes(client_module.LARGEST_ICON_PICTURE)))
    for schema, call, response in (
        ("NewEntry", GateClient.create_entry, "AlreadyCreated"),
        ("EntryFields", GateClient.update_entry, "NoIcon"),
    ):
        assert set(chosen) <= set(schemas[schema]["properties"])
        assert {*chosen.values(), "on_icon_name"} <= set(inspect.signature(call).parameters)
        assert f"`{api.NoIcon.word}`" in responses[response]["description"]

    for answer in ("Made", "Ok"):
        assert "iconNameStored" in schemas[answer]["properties"]
        assert "iconNameStored" not in schemas[answer]["required"]

    updated = document["paths"]["/entries/{uuid}"]["put"]["responses"]["409"]
    assert updated == {"$ref": "#/components/responses/NoIcon"}


def test_a_field_made_with_its_entry_is_the_member_the_document_declares(
    document: dict[str, Any],
) -> None:
    """`NewField` holds what a member of `fields` holds, and `create_entry` takes them."""
    schemas = document["components"]["schemas"]
    mapped = schemas["NewEntry"]["properties"]["fields"]["additionalProperties"]

    assert mapped == {"$ref": "#/components/schemas/NewField"}
    assert set(schemas["NewField"]["properties"]) == set(
        inspect.signature(api.NewField).parameters
    )
    assert "fields" in inspect.signature(GateClient.create_entry).parameters


def test_a_create_key_is_the_member_the_document_declares_and_its_409_has_a_word_of_its_own(
    document: dict[str, Any],
) -> None:
    """`createKey` is a string on `NewEntry`, and the `409` it can bring is told from `conflict`.

    A caller tells an identifier that is taken from a name that is taken by the word alone, so the
    response `createEntry` declares has to name both.
    """
    schemas = document["components"]["schemas"]
    member = schemas["NewEntry"]["properties"]["createKey"]
    declared = document["paths"]["/groups/{uuid}/entries"]["post"]["responses"]["409"]
    described = document["components"]["responses"]["AlreadyCreated"]["description"]

    assert member["type"] == "string"
    assert member["maxLength"] == create_key.LONGEST
    assert declared == {"$ref": "#/components/responses/AlreadyCreated"}
    assert "`already created`" in described
    assert "`conflict`" in described
    assert "create_key" in inspect.signature(GateClient.create_entry).parameters


def test_a_field_listing_declares_its_fields_and_no_other_member(
    document: dict[str, Any],
) -> None:
    """Every member the gate answers a field listing with is the member `Field.listing` reads."""
    listed = document["components"]["schemas"]["FieldList"]

    assert set(listed["required"]) == set(listed["properties"]) == {"fields"}
