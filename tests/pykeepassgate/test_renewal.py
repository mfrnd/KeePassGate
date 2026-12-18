"""A paired client renewing its certificate against a gate that answers the way the plugin answers.

What these hold the client to is the order the design rests on: the new identity is stored whole
before anything else happens, the old certificate is then given up by presenting it, and a failure
at either end leaves something a person can act on rather than nothing, or two half identities.
"""

from __future__ import annotations

import _thread
import base64
import gc
import hashlib
import json
import os
import re
import socket
import stat
import threading
import time
import weakref
from datetime import UTC, datetime, timedelta
from pathlib import Path
from typing import Any

import pytest
from cryptography import x509
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.serialization import pkcs12

from pykeepassgate import __version__, api, cli, transport
from pykeepassgate import client as client_module
from pykeepassgate import credentials as credentials_module
from pykeepassgate.client import GateClient
from pykeepassgate.errors import (
    AuthorityUndecided,
    DatabaseLocked,
    GateBusy,
    GateUnavailable,
    NotAdmitted,
    ProtocolError,
    RenewalRefused,
    RenewalRefusedForever,
    RenewalRefusedThisSession,
    RenewalTooEarly,
    RenewalUnanswered,
    RouteRefused,
    StorageError,
    TransportError,
)
from pykeepassgate.testing import Authority, FakeGate, Issued
from test_api_routes import disagreements, resolved
from test_credentials import directory_link
from test_reference import operations, routing_table
from timeouts import PEER_TIMEOUT


def bundle_for(authority: Authority, issued: Issued, expires: str) -> dict[str, Any]:
    """What the gate answers a renewal with, for this certificate: pairing's bundle."""
    loaded = serialization.load_pem_private_key(issued.pem.read_bytes(), password=None)
    assert isinstance(loaded, ec.EllipticCurvePrivateKey)

    return {
        "identity": base64.b64encode(
            pkcs12.serialize_key_and_certificates(
                name=b"agent-invented",
                key=loaded,
                cert=issued.certificate,
                cas=None,
                encryption_algorithm=serialization.NoEncryption(),
            )
        ).decode(),
        "authority": base64.b64encode(
            authority.certificate.public_bytes(serialization.Encoding.DER)
        ).decode(),
        "gateKey": base64.b64encode(bytes(range(32))).decode(),
        "subject": "CN=agent-invented",
        "database": "abcdef01",
        "expires": expires,
        "profiles": ["reader"],
    }


class Gate:
    """The plugin's half of a renewal and of a client giving a certificate up."""

    def __init__(self, renewed: dict[str, Any]) -> None:
        self.renewed = renewed
        self.renewal: tuple[int, str] = (200, json.dumps(renewed))
        self.revocation: tuple[int, str] = (200, json.dumps({"ok": True}))
        self.seen: list[tuple[str, str, bytes | None]] = []

    def __call__(self, path: str, body: str, client: bytes | None) -> tuple[int, str]:
        self.seen.append((path, body, client))

        if path == "/gate/renew":
            return self.renewal

        if path == "/gate/certificate":
            return self.revocation

        return 200, json.dumps(
            {"ok": True, "database": "abcdef01", "version": __version__, "revision": "0123abcd"}
        )


@pytest.fixture
def renewed_certificate(authority: Authority) -> Issued:
    """The certificate a renewal hands over: the same name, and a key of its own."""
    return authority.issue(
        "agent-invented", x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH, "renewed.pem"
    )


@pytest.fixture
def paired(tmp_path: Path, bundle: dict[str, Any], gate: FakeGate) -> GateClient:
    """A client that has been through pairing with this gate, kept where a profile would be."""
    stored = credentials_module.save(tmp_path / "profiles" / "default", gate.port, bundle)
    return GateClient(stored, connection_timeout=PEER_TIMEOUT)


@pytest.fixture
def renewing(
    gate: FakeGate, authority: Authority, renewed_certificate: Issued
) -> Gate:
    """A gate that renews into the certificate above, and takes the old one back when asked."""
    answering = Gate(bundle_for(authority, renewed_certificate, "2127-01-02T03:04:05Z"))
    gate.handler = answering
    return answering


def der(issued: Issued) -> bytes:
    return issued.certificate.public_bytes(serialization.Encoding.DER)


def test_a_renewal_stores_the_new_identity_and_gives_the_old_one_up_by_presenting_it(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    renewed_certificate: Issued,
) -> None:
    where = paired.credentials.directory
    first = paired.credentials.client_key

    renewal = paired.renew()

    assert renewal.unrevoked is None
    assert renewal.retired is None
    assert renewal.credentials.directory == where
    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"
    assert api.load(where).expires == "2127-01-02T03:04:05Z", "what load finds is the new one"
    # The same client under a new certificate: the client key is the one it paired with, and the
    # admission key is the new certificate's.
    assert first == hashlib.sha256(der(client_certificate)).hexdigest()
    assert api.load(where).client_key == first, "carried over from the identity renewed"
    assert renewal.credentials.admission_key == hashlib.sha256(der(renewed_certificate)).hexdigest()

    assert [(method, path) for method, path in gate.requests] == [
        ("POST", "/gate/renew"),
        ("DELETE", "/gate/certificate"),
    ]
    assert renewing.seen[0][2] == der(client_certificate), "asked for with the old certificate"
    assert renewing.seen[1][2] == der(client_certificate), "and given up by presenting it"
    assert not where.with_name("default.retired").exists(), "nothing of the old one is left"
    assert not where.with_name("default.renewing").exists()


def test_every_file_a_renewal_writes_is_on_the_disk_before_anything_is_taken_away(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Taken away are the staging copy and, once the gate took the old certificate back, the
    # retired copy: a file still only in the system's cache then, and a power loss, left the
    # identity's own files empty with neither copy left and the old certificate revoked.
    # The directories as well, since the copies' names are their directories' data on POSIX.
    # cspell:ignore fstat
    events: list[str] = []
    fsync, flush, forget = os.fsync, credentials_module._flush, credentials_module.forget

    def flushed(descriptor: int) -> None:
        # A directory is counted by the name `_flush` was given, below, on every platform.
        if not stat.S_ISDIR(os.fstat(descriptor).st_mode):
            events.append("flushed")
        fsync(descriptor)

    def listed(directory: Path) -> None:
        events.append(f"flushed {directory.name}")
        flush(directory)

    def forgotten(directory: Path) -> None:
        events.append(f"forgot {directory.name}")
        forget(directory)

    monkeypatch.setattr(os, "fsync", flushed)
    monkeypatch.setattr(credentials_module, "_flush", listed)
    monkeypatch.setattr(credentials_module, "forget", forgotten)
    parent = paired.credentials.directory.parent.name

    paired.renew()

    # The staging and retired copies made beside the identity, flushed into the directory above
    # it, then four files into each copy and into the identity's own directory, each directory
    # flushed once its files are.
    assert events == [
        f"flushed {parent}",
        f"flushed {parent}",
        *["flushed"] * 4,
        "flushed default.renewing",
        *["flushed"] * 4,
        "flushed default.retired",
        *["flushed"] * 4,
        "flushed default",
        "forgot default.renewing",
        "forgot default.retired",
    ]


@pytest.mark.parametrize("opened", [".", ".."], ids=["the directory itself", "the directory above"])
def test_an_identity_opened_by_a_relative_path_renews_beside_its_own_directory(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    opened: str,
) -> None:
    # `pair --directory .` is accepted, and every later renewal of it raised `with_name`'s bare
    # `ValueError`, while `..` kept its two directories in the working directory, inside the
    # identity's own rather than beside it.
    kept = tmp_path / "kept"
    credentials_module.save(kept, gate.port, bundle)
    (kept / "below").mkdir()
    monkeypatch.chdir(kept if opened == "." else kept / "below")
    beside: list[Path] = []
    prepare = credentials_module.prepare

    def recorded(where: Path, *arguments: Any, **named: Any) -> Any:
        beside.append(Path(os.path.normpath(where.absolute())))
        return prepare(where, *arguments, **named)

    monkeypatch.setattr(credentials_module, "prepare", recorded)

    renewal = GateClient.open(directory=Path(opened), connection_timeout=PEER_TIMEOUT).renew()

    assert renewal.retired is None
    assert api.load(kept).expires == "2127-01-02T03:04:05Z"
    assert beside[:2] == [tmp_path / "kept.renewing", tmp_path / "kept.retired"]


def test_an_identity_at_a_root_is_refused_a_renewal_with_what_to_do_instead() -> None:
    with pytest.raises(StorageError, match="is a root"):
        client_module._beside(Path(Path.cwd().anchor), "renewing")


def test_the_client_carries_on_as_the_new_identity(
    gate: FakeGate, paired: GateClient, renewing: Gate, renewed_certificate: Issued
) -> None:
    paired.renew()
    paired.get("/gate/whoami")

    assert renewing.seen[-1][2] == der(renewed_certificate)
    assert paired.credentials.expires == "2127-01-02T03:04:05Z"


def test_a_client_built_to_read_a_kilobyte_still_renews_and_gives_the_old_certificate_up(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate
) -> None:
    # A renewal's answer carries a certificate, its key and the profiles approved, which is
    # over the smallest limit a read can be given, and the gate has written and saved the new
    # record by the time it is read: under the client's own limit the approval would be lost.
    # Neither the renewal nor the revocation after it is read under that limit.
    renewing.revocation = (200, json.dumps({"ok": True, "pad": "x" * 2048}))
    stored = credentials_module.save(tmp_path / "profiles" / "default", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, max_response_kilobytes=1)

    renewal = client.renew()

    assert len(renewing.renewal[1]) > 1024
    assert renewal.unrevoked is None, "the old certificate was given up, its answer read too"
    assert renewal.retired is None
    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"

    # And the client it became keeps the limit it was built with, for the reads under it.
    gate.handler = lambda path, body, presented: (200, json.dumps({"groups": ["x" * 4096]}))
    with pytest.raises(ProtocolError, match="over 1 kilobyte"):
        client.groups()


@pytest.mark.parametrize(
    ("lifetime", "sent"), [(None, {}), (timedelta(days=30), {"lifetime": "P30D"})]
)
def test_a_renewal_asks_for_the_lifetime_it_was_given(
    paired: GateClient, renewing: Gate, lifetime: timedelta | None, sent: dict[str, str]
) -> None:
    paired.renew(lifetime=lifetime)

    assert json.loads(renewing.seen[0][1]) == sent


def test_what_a_renewal_sends_is_what_the_document_declares(
    paired: GateClient, renewing: Gate
) -> None:
    # The route's own case of `test_api_routes`, kept here because a renewal is an exchange: the
    # request this checks is followed by a second one that gives the old certificate up.
    declaration = operations(routing_table())["renewCertificate"]
    schema = declaration["requestBody"]["content"]["application/json"]["schema"]

    paired.renew(lifetime=timedelta(days=30))

    sent = json.loads(renewing.seen[0][1])
    assert declaration["path"] == client_module.RENEW_PATH
    assert disagreements(sent, schema, routing_table(), "renewCertificate") == []
    assert set(sent) == set(resolved(schema, routing_table()).get("properties", {})), (
        "every member the gate accepts is one the client sends, given every argument"
    )


def test_a_lifetime_nobody_can_have_is_refused_before_anything_is_sent(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    with pytest.raises(ValueError, match="lifetime"):
        paired.renew(lifetime=timedelta(hours=36))

    assert gate.requests == []


def test_a_revocation_that_did_not_happen_is_reported_and_the_old_identity_kept(
    paired: GateClient, renewing: Gate, client_certificate: Issued
) -> None:
    # The renewal worked and this client is the new identity, so it is reported on what comes
    # back rather than raised. The old identity is kept, because giving it up takes presenting it.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = paired.credentials.directory

    renewal = paired.renew()

    assert isinstance(renewal.unrevoked, RouteRefused)
    assert renewal.retired == where.with_name("default.retired")
    assert api.load(renewal.retired).expires == "2126-08-15T09:00:00Z", "the old one, whole"
    assert api.load(where).expires == "2127-01-02T03:04:05Z"


def test_a_later_renewal_will_not_start_while_an_old_identity_waits_to_be_given_up(
    gate: FakeGate, paired: GateClient, renewing: Gate, client_certificate: Issued
) -> None:
    # It tries to give the kept one up first, presenting it, and asks for nothing while the gate
    # still admits it and will not take it back.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    paired.renew()
    asked = len(gate.requests)

    with pytest.raises(StorageError, match="Revoke it first"):
        paired.renew()

    assert gate.requests[asked:] == [("DELETE", "/gate/certificate")]
    assert renewing.seen[-1][2] == der(client_certificate)
    assert api.load(paired.credentials.directory.with_name("default.retired"))


@pytest.mark.parametrize(
    ("status", "body"), [(200, {"ok": True}), (401, {"error": "unpaired"})]
)
def test_a_later_renewal_gives_up_what_the_last_one_kept_and_goes_on(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    status: int,
    body: dict[str, Any],
) -> None:
    # Taken back now, or already refused: the operator revoked it on the Clients page, or an
    # earlier `not verified` left it refused. Either way nothing can use it, so it is forgotten.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    paired.renew()
    retired = paired.credentials.directory.with_name("default.retired")
    asked = len(gate.requests)
    renewing.revocation = (status, json.dumps(body))

    renewal = paired.renew()

    assert renewal.retired is None
    assert not retired.exists()
    assert gate.requests[asked:] == [
        ("DELETE", "/gate/certificate"),
        ("POST", "/gate/renew"),
        ("DELETE", "/gate/certificate"),
    ]
    assert renewing.seen[-3][2] == der(client_certificate), "the kept one, presented"


def test_a_kept_identity_that_has_expired_is_forgotten_without_asking(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate
) -> None:
    # Nothing could revoke it, and the gate prunes its record on its next write anyway.
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    retired = tmp_path / "kept.retired"
    credentials_module.save(retired, gate.port, {**bundle, "expires": "2001-02-03T04:05:06Z"})

    GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert not retired.exists()
    assert [path for _, path in gate.requests] == ["/gate/renew", "/gate/certificate"]


def test_what_a_renewal_kept_is_given_up_by_the_command_it_names(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The remedy `renew` prints, followed, after the operator revoked the old row on the Clients
    # page: the gate refuses the kept certificate, which counts as given up, and a renewal starts.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)
    assert cli.main(["renew", "--directory", str(where)]) == cli.FAILED
    retired = where.with_name("kept.retired")
    renewing.revocation = (401, json.dumps({"error": "unpaired"}))

    assert cli.main(["revoke", "--directory", str(retired)]) == 0

    assert not retired.exists()
    assert "the gate already refuses" in capsys.readouterr().out
    renewing.revocation = (200, json.dumps({"ok": True}))
    assert cli.main(["renew", "--directory", str(where)]) == 0


def test_an_old_certificate_already_refused_counts_as_given_up(
    paired: GateClient, renewing: Gate
) -> None:
    renewing.revocation = (401, json.dumps({"error": "unpaired"}))

    renewal = paired.renew()

    assert renewal.unrevoked is None
    assert renewal.retired is None


def test_a_renewal_moves_the_four_files_and_leaves_everything_else_where_it_is(
    paired: GateClient, renewing: Gate
) -> None:
    # A directory given with --directory may hold a program's own files beside the identity.
    where = paired.credentials.directory
    (where / "agent.log").write_text("kept by the program", encoding="utf-8")

    renewal = paired.renew()

    assert renewal.retired is None
    assert (where / "agent.log").read_text(encoding="utf-8") == "kept by the program"
    assert api.load(where).expires == "2127-01-02T03:04:05Z"
    assert not where.with_name("default.retired").exists()
    assert not where.with_name("default.renewing").exists()


def failing(
    monkeypatch: pytest.MonkeyPatch, directory: Path, times: int, raised: BaseException
) -> None:
    """Make writing an identity into `directory` fail, the first `times` times it is asked."""
    write = credentials_module.Prepared.write
    left = [times]

    def wrapped(self: credentials_module.Prepared, contents: dict[str, bytes]) -> None:
        if self.directory == directory and left[0] > 0:
            left[0] -= 1
            raise raised
        write(self, contents)

    monkeypatch.setattr(credentials_module.Prepared, "write", wrapped)


def test_a_copy_of_the_old_identity_that_cannot_be_made_leaves_it_in_place(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    failing(monkeypatch, where.with_name("default.retired"), 1, OSError("disk full"))

    with pytest.raises(StorageError) as refused:
        paired.renew()

    said = str(refused.value)
    assert f"whole in {staging} and the gate admits it" in said
    assert f"still in {where} and still admitted" in said
    assert f"pykeepassgate revoke --directory {staging}" in said
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"
    assert not where.with_name("default.retired").exists()


def test_an_identity_that_cannot_be_written_over_is_put_back(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    failing(monkeypatch, where, 1, OSError("disk full"))

    with pytest.raises(StorageError, match=f"back in {re.escape(str(where))}"):
        paired.renew()

    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"
    assert not where.with_name("default.retired").exists(), (
        "a copy of what is in place is no kept identity, and would be given up as one"
    )
    with pytest.raises(StorageError, match="Finish that renewal"):
        paired.renew()


def test_an_identity_that_cannot_be_put_back_either_says_where_each_one_is(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    failing(monkeypatch, where, 2, OSError("disk full"))

    with pytest.raises(StorageError) as refused:
        paired.renew()

    said = str(refused.value)
    assert f"{where} holds part of each" in said
    assert f"whole in {retired} and still admitted" in said
    assert f"whole in {staging}" in said
    assert api.load(retired).expires == "2126-08-15T09:00:00Z"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"


def test_an_interruption_while_the_identity_is_written_over_puts_it_back(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    where = paired.credentials.directory
    failing(monkeypatch, where, 1, KeyboardInterrupt())

    with pytest.raises(KeyboardInterrupt):
        paired.renew()

    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(where.with_name("default.renewing")).expires == "2127-01-02T03:04:05Z"


@pytest.mark.parametrize("beside", ["default.renewing", "default.retired"])
def test_a_copy_of_the_identity_in_place_is_forgotten_rather_than_given_up(
    gate: FakeGate, paired: GateClient, renewing: Gate, bundle: dict[str, Any], beside: str
) -> None:
    # What a renewal that put the old identity back, or could not take its staging copy away,
    # leaves: presenting it would revoke this client, and refusing would block it for nothing.
    copy = paired.credentials.directory.with_name(beside)
    credentials_module.save(copy, gate.port, bundle)

    renewal = paired.renew()

    assert renewal.retired is None
    assert not copy.exists()
    assert [path for _, path in gate.requests] == ["/gate/renew", "/gate/certificate"]


@pytest.mark.parametrize("beside", ["default.renewing", "default.retired"])
@pytest.mark.parametrize("dangling", [False, True], ids=["to an identity", "to nothing"])
def test_a_link_beside_the_identity_is_refused_rather_than_followed(
    tmp_path: Path,
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    bundle: dict[str, Any],
    beside: str,
    dangling: bool,
) -> None:
    # Planted by whoever can write the parent. Followed, one at `.renewing` would have the renewed
    # identity written over another of this user's, and one at `.retired` would have that other
    # identity revoked and its files removed; one naming nothing passed the old check and spent the
    # renewal before the swap failed.
    other = tmp_path / "other"
    credentials_module.save(other, gate.port, bundle)
    held = (other / credentials_module.IDENTITY_FILE).read_bytes()
    target = other if not dangling else tmp_path / "gone"
    if dangling:
        target.mkdir()
    directory_link(paired.credentials.directory.with_name(beside), target)
    if dangling:
        target.rmdir()

    with pytest.raises(StorageError, match="is a link"):
        paired.renew()

    assert gate.requests == []
    assert (other / credentials_module.IDENTITY_FILE).read_bytes() == held
    assert api.load(paired.credentials.directory).expires == "2126-08-15T09:00:00Z"


def test_a_renewed_identity_an_earlier_renewal_left_is_never_written_over(
    gate: FakeGate, paired: GateClient, renewing: Gate, renewed_certificate: Issued
) -> None:
    # It is admitted and its key is the only one: writing over it would ask the operator to approve
    # the same program again and leave a record nobody holds the key to.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    credentials_module.save(
        staging, gate.port, renewing.renewed, client_key=paired.credentials.client_key
    )

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        paired.renew()

    assert f"pykeepassgate revoke --directory {staging}" in str(refused.value)
    assert gate.requests == []
    assert api.load(staging).expires == "2127-01-02T03:04:05Z", "left exactly as it was"
    assert api.load(where).expires == "2126-08-15T09:00:00Z"


@pytest.mark.parametrize("purpose", ["renewing", "retired"])
def test_another_clients_identity_beside_this_one_stops_a_renewal_untouched(
    gate: FakeGate, paired: GateClient, renewing: Gate, purpose: str
) -> None:
    # Paired there with a directory naming that path: taken for this client's own, an identity
    # at `.retired` was revoked on the gate and its files removed, and an identity at `.renewing`
    # turned every renewal of this client away with advice to copy it over this client's files.
    where = paired.credentials.directory
    beside = where.with_name(f"default.{purpose}")
    other = credentials_module.save(beside, gate.port, renewing.renewed)
    assert other.client_key != paired.credentials.client_key
    held = {name: (beside / name).read_bytes() for name in credentials_module.FILES}

    with pytest.raises(StorageError, match="another client's identity") as refused:
        paired.renew()

    assert str(beside) in str(refused.value)
    assert other.client_key in str(refused.value)
    assert gate.requests == []
    assert {name: (beside / name).read_bytes() for name in credentials_module.FILES} == held
    assert api.load(where).expires == "2126-08-15T09:00:00Z"


def test_a_kept_identity_under_a_password_is_opened_with_the_one_this_client_was_given(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # This client's own key is not encrypted, so it never asked for a password, and the kept
    # identity beside it was opened with none: refused for having none, and reported as an
    # identity the gate still admits though the gate was asked nothing.
    retired = paired.credentials.directory.with_name("default.retired")
    credentials_module.save(
        retired,
        gate.port,
        renewing.renewed,
        key_password="an invented password",
        client_key=paired.credentials.client_key,
    )
    client = GateClient(
        paired.credentials, connection_timeout=PEER_TIMEOUT, key_password="an invented password"
    )

    client.renew()

    assert [method for method, _ in gate.requests][:1] == ["DELETE"], "given up first"
    assert not retired.exists()


def test_a_kept_identity_that_will_not_load_is_not_called_admitted(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # Refused while the client that would present it was built, so nothing was asked.
    retired = paired.credentials.directory.with_name("default.retired")
    kept = credentials_module.save(
        retired, gate.port, renewing.renewed, client_key=paired.credentials.client_key
    )
    kept.identity.write_bytes(b"not a certificate or a key")

    with pytest.raises(StorageError, match="could not be presented to give it up") as refused:
        paired.renew()

    assert "still admits" not in str(refused.value)
    assert gate.requests == []


def test_what_a_renewal_that_stopped_before_its_answer_left_is_written_over(
    paired: GateClient, renewing: Gate
) -> None:
    # Files opened and never written, which is all a renewal stopped while the operator read
    # leaves: no identity, so nothing admitted is lost by writing over them.
    staging = paired.credentials.directory.with_name("default.renewing")
    staging.mkdir()
    (staging / "client.json").write_bytes(b"")

    renewal = paired.renew()

    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"
    assert not staging.exists()


def test_a_directory_that_cannot_hold_the_renewed_identity_is_refused_before_the_gate_is_asked(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # The counterpart of pairing's: once the gate has answered, the record is saved, so a
    # directory found unusable afterwards loses an identity that was approved.
    where = paired.credentials.directory
    where.with_name("default.renewing").write_bytes(b"in the way")

    with pytest.raises(StorageError, match="cannot hold credentials"):
        paired.renew()

    assert gate.requests == []
    assert api.load(where).expires == "2126-08-15T09:00:00Z"


@pytest.mark.parametrize(
    ("status", "body", "raised"),
    [
        (403, {"error": "refused"}, RenewalRefused),
        (409, {"error": "this session"}, RenewalRefusedThisSession),
        (409, {"error": "forever"}, RenewalRefusedForever),
        (409, {"error": "too early", "notBefore": "2026-10-09T22:00:00Z"}, RenewalTooEarly),
        (504, {"error": "unanswered"}, RenewalUnanswered),
    ],
)
def test_a_renewal_that_did_not_happen_changes_nothing_stored(
    paired: GateClient,
    renewing: Gate,
    status: int,
    body: dict[str, str],
    raised: type[Exception],
) -> None:
    renewing.renewal = (status, json.dumps(body))
    where = paired.credentials.directory

    with pytest.raises(raised):
        paired.renew()

    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert not where.with_name("default.renewing").exists(), "nothing half made is left beside it"
    assert [path for path, _, _ in renewing.seen] == ["/gate/renew"], "nothing was given up"


@pytest.mark.parametrize(
    ("word", "raised"),
    [
        ("busy", GateBusy),
        ("locked", DatabaseLocked),
        ("undecided", AuthorityUndecided),
        ("teapot", GateUnavailable),
    ],
)
def test_a_renewal_refused_for_now_is_read_as_every_route_reads_a_503(
    paired: GateClient, renewing: Gate, word: str, raised: type[GateUnavailable]
) -> None:
    # A renewal's own words are its `403`, `409` and `504`. Its `503`s are the gate's, answered
    # before anybody is asked, so they are the classes every route raises and nothing is stored.
    renewing.renewal = (503, json.dumps({"error": word}))
    where = paired.credentials.directory

    with pytest.raises(raised) as refused:
        paired.renew()

    assert type(refused.value) is raised
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert not where.with_name("default.renewing").exists()


def test_a_busy_renewal_is_described_by_what_the_gate_asks_about(
    paired: GateClient, renewing: Gate
) -> None:
    # The renewal's causes are the pairing's, the screen among them, which an ordinary route's
    # message does not name.
    renewing.renewal = (503, json.dumps({"error": "busy"}))

    with pytest.raises(GateBusy) as refused:
        paired.renew()

    said = str(refused.value)
    assert said == (
        "the gate cannot put this renewal to the operator or write it right now: KeePass is in "
        "the middle of something of its own (an operation, a save that would stop to ask the "
        "operator something, its TAN wizard, or an entry dialog holding an entry the write "
        "touches), another pairing or renewal is in front of the operator, or there is no screen "
        "to ask on. An operation and another request end by themselves. Nothing changed, and the "
        "certificate this client holds still works"
    )
    assert "Database Maintenance" not in said, "the gate asks nothing about that window"
    assert "each of which ends by itself" not in said, "a dialog the operator keeps open does not"
    assert "list of profiles" not in said, "the gate asks nothing about the list here"


def test_a_renewal_waits_out_two_authorities_on_the_budget_given_for_them(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    answers = [(503, json.dumps({"error": "undecided"})), renewing.renewal]

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/renew":
            return answers.pop(0)
        return renewing(path, body, client)

    gate.handler = answer
    gate.retry_after = "2"
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    renewal = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_undecided_timeout=30.0
    ).renew()

    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"
    assert waited == [2.0]


def test_an_approval_the_gate_holds_is_asked_for_again_until_it_is_written(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Without any busy budget: the operator has approved, and only asking again before
    # `heldUntil` turns that approval into a certificate.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    until = (datetime.now(UTC) + timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
    held = (503, json.dumps({"error": "busy", "heldUntil": until}))
    answers = [held, held, renewing.renewal]

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/renew":
            return answers.pop(0)
        return renewing(path, body, client)

    gate.handler = answer
    gate.retry_after = "2"
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    renewal = GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"
    assert waited == [2.0, 2.0]


class GaveUp(Exception):
    """What a program's own `on_wait` raises to stop waiting, which is nothing of this client's."""


def giving_up(error: GateUnavailable, delay: float) -> None:
    """An `on_wait` that stops at the first wait."""
    raise GaveUp


def test_each_wait_on_an_approval_the_gate_holds_is_announced(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Made with no budget given, so a program that gave none still hears of the wait.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    until = (datetime.now(UTC) + timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
    held = (503, json.dumps({"error": "busy", "heldUntil": until}))
    answers = [held, held, renewing.renewal]

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/renew":
            return answers.pop(0)
        return renewing(path, body, client)

    gate.handler = answer
    gate.retry_after = "2"
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    told: list[tuple[bool, float, int]] = []

    def telling(error: GateUnavailable, delay: float) -> None:
        assert isinstance(error, GateBusy)
        told.append((error.held_until is not None, delay, len(waited)))

    renewal = GateClient(stored, connection_timeout=PEER_TIMEOUT, on_wait=telling).renew()

    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"
    assert told == [(True, 2.0, 0), (True, 2.0, 1)]
    assert waited == [2.0, 2.0]


def test_a_callback_that_raises_while_an_approval_is_held_leaves_the_identity_as_it_was(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    until = (datetime.now(UTC) + timedelta(minutes=5)).strftime("%Y-%m-%dT%H:%M:%SZ")
    renewing.renewal = (503, json.dumps({"error": "busy", "heldUntil": until}))
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, on_wait=giving_up)

    with pytest.raises(GaveUp):
        client.renew()

    assert [path for path, _, _ in renewing.seen] == ["/gate/renew"]
    assert waited == []
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert client.credentials.expires == "2126-08-15T09:00:00Z"
    assert not where.with_name("kept.renewing").exists()
    assert not where.with_name("kept.retired").exists()


def test_giving_the_old_certificate_up_after_a_renewal_announces_its_waits(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The revocation is made by a client of the old identity, which carries the callback over.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    revocations = [(503, json.dumps({"error": "busy"})), renewing.revocation]

    def answer(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/certificate":
            return revocations.pop(0)
        return renewing(path, body, client)

    gate.handler = answer
    gate.retry_after = "2"
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    told: list[tuple[type[GateUnavailable], float]] = []

    renewal = GateClient(
        stored,
        connection_timeout=PEER_TIMEOUT,
        retry_busy_timeout=30.0,
        on_wait=lambda error, delay: told.append((type(error), delay)),
    ).renew()

    assert (renewal.unrevoked, renewal.retired) == (None, None)
    assert told == [(GateBusy, 2.0)]
    assert waited == [2.0]
    assert revocations == []


def raising_the_refusal(error: GateUnavailable, delay: float) -> None:
    """An `on_wait` that stops at the first wait with the refusal it was handed, a `GateError`."""
    raise error


def raising_not_admitted(error: GateUnavailable, delay: float) -> None:
    """An `on_wait` that stops with the refusal a certificate already given up meets."""
    raise NotAdmitted("this program's own, at the first wait")


# Python's name for what an `on_wait` must not hand back: cspell:ignore coroutine


async def waiting_later(error: GateUnavailable, delay: float) -> None:
    """An `on_wait` written for an event loop, which a client calling it would never await."""
    raise GaveUp


def handing_back_a_coroutine(error: GateUnavailable, delay: float) -> object:
    """A plain function handing back a coroutine, which the client refuses with a `TypeError`."""
    return waiting_later(error, delay)


@pytest.mark.parametrize(
    ("stopping", "raised"),
    [
        (giving_up, GaveUp),
        (raising_the_refusal, GateBusy),
        (raising_not_admitted, NotAdmitted),
        (handing_back_a_coroutine, TypeError),
    ],
    ids=["its own", "the refusal", "not admitted", "a coroutine handed back"],
)
def test_a_callback_that_raises_while_the_old_certificate_is_given_up_is_noted_on_the_renewal(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch, stopping: transport.OnWait, raised: type[Exception],
) -> None:
    # The renewal is done by then, so it comes back as after any revocation that did not happen:
    # the client the new identity, and the old identity kept beside it for the next renewal to give
    # up first. What stopped it is noted apart from the refusal, so a `GateError` the callback
    # raised reads as neither a revocation the gate turned down nor, for `NotAdmitted`, a
    # certificate given up already.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    renewing.revocation = (503, json.dumps({"error": "busy"}))
    gate.retry_after = "2"
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    client = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=stopping
    )

    renewal = client.renew()

    assert isinstance(renewal.stopped_by, raised)
    assert isinstance(renewal.unrevoked, GateBusy)
    # The refusal the callback was handed: what it raised, or the context of what was raised.
    told = renewal.stopped_by if raised is GateBusy else renewal.stopped_by.__context__
    assert told is renewal.unrevoked
    assert renewal.retired == where.with_name("kept.retired")
    assert renewal.credentials.expires == "2127-01-02T03:04:05Z"
    assert waited == []
    assert [path for path, _, _ in renewing.seen] == ["/gate/renew", "/gate/certificate"]
    assert client.credentials.expires == "2127-01-02T03:04:05Z"
    assert api.load(where).expires == "2127-01-02T03:04:05Z"
    assert api.load(where.with_name("kept.retired")).expires == "2126-08-15T09:00:00Z"


@pytest.mark.parametrize(
    ("revocation", "on_wait", "noted"),
    [
        ((503, {"error": "busy"}), giving_up, 2),
        ((500, {"error": "not saved"}), None, 1),
    ],
    ids=["stopped by the callback", "refused by the gate"],
)
def test_what_a_renewal_notes_about_the_old_certificate_is_let_go_with_it(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch, revocation: tuple[int, dict[str, str]],
    on_wait: transport.OnWait | None, noted: int,
) -> None:
    # Each traceback holds the frames that gave the old certificate up, and through their callers
    # the renewal's own, so nothing any of them keeps may hold either exception in turn: with the
    # cyclic collector off, dropping the renewal is all it takes. The refusal alone, with no
    # callback, is the same.
    monkeypatch.setattr(transport, "pause", lambda delay: None)
    status, body = revocation
    renewing.revocation = (status, json.dumps(body))
    gate.retry_after = "2"
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=on_wait
    )
    gc.collect()
    gc.disable()
    try:
        renewal = client.renew()
        assert renewal.unrevoked is not None
        held: list[weakref.ref[Exception]] = [weakref.ref(renewal.unrevoked)]
        if renewal.stopped_by is not None:
            held.append(weakref.ref(renewal.stopped_by))
        assert len(held) == noted
        del renewal
        assert [each() for each in held] == [None] * noted
    finally:
        gc.enable()


def interrupting(error: GateUnavailable, delay: float) -> None:
    """An `on_wait` that stops the way a press of Ctrl+C does."""
    raise KeyboardInterrupt


def exiting(error: GateUnavailable, delay: float) -> None:
    """An `on_wait` that stops by ending the program."""
    raise SystemExit(75)


@pytest.mark.parametrize(
    ("stopping", "raised"),
    [(interrupting, KeyboardInterrupt), (exiting, SystemExit)],
    ids=["an interrupt", "an exit"],
)
def test_what_is_no_exception_still_leaves_the_renewal_while_the_old_certificate_is_given_up(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch, stopping: transport.OnWait, raised: type[BaseException],
) -> None:
    # Only an `Exception` is noted on the renewal: an interrupt or an exit is the program
    # stopping, not a refusal to report. The renewal is made all the same.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    renewing.revocation = (503, json.dumps({"error": "busy"}))
    gate.retry_after = "2"
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    client = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=stopping
    )

    with pytest.raises(raised) as stopped:
        client.renew()

    assert isinstance(stopped.value.__context__, GateBusy)
    assert waited == []
    assert [path for path, _, _ in renewing.seen] == ["/gate/renew", "/gate/certificate"]
    assert client.credentials.expires == "2127-01-02T03:04:05Z"
    assert api.load(where).expires == "2127-01-02T03:04:05Z"
    assert api.load(where.with_name("kept.retired")).expires == "2126-08-15T09:00:00Z"


@pytest.mark.parametrize(
    ("stopping", "raised"),
    [
        (giving_up, GaveUp),
        (raising_the_refusal, GateBusy),
        (raising_not_admitted, NotAdmitted),
        (handing_back_a_coroutine, TypeError),
    ],
    ids=["its own", "the refusal", "not admitted", "a coroutine handed back"],
)
def test_a_callback_that_raises_while_a_later_renewal_presents_what_was_kept_ends_it_there(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    client_certificate: Issued, monkeypatch: pytest.MonkeyPatch,
    stopping: transport.OnWait, raised: type[Exception],
) -> None:
    # What it raised, in place of whatever giving it up would have ended in, and before the
    # renewal is asked for: the program asked to stop, and what was kept stays for the next
    # renewal to give up first. So does the `TypeError` for a coroutine handed back.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    client = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=stopping
    )
    client.renew()
    asked = len(renewing.seen)
    renewing.revocation = (503, json.dumps({"error": "busy"}))
    gate.retry_after = "2"

    with pytest.raises(raised):
        client.renew()

    assert waited == []
    assert [path for path, _, _ in renewing.seen[asked:]] == ["/gate/certificate"]
    assert renewing.seen[-1][2] == der(client_certificate), "the kept identity, presented"
    assert client.credentials.expires == "2127-01-02T03:04:05Z"
    assert api.load(where.with_name("kept.retired")).expires == "2126-08-15T09:00:00Z"


def test_a_shared_directory_beside_the_identity_is_refused_with_what_mends_it(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Pretended rather than arranged, as `stranger` pretends it in the credentials tests, so that
    # it runs on Windows as well. The flag waives the identity's own directory and never the two
    # beside it, so the refusal names removing the directory rather than the flag.
    monkeypatch.setattr(os, "geteuid", lambda: 4242, raising=False)

    with pytest.raises(StorageError, match=r"default\.renewing cannot hold") as refused:
        paired.renew(allow_shared_directory=True)

    assert "remove it or make it this account's alone" in str(refused.value)
    assert [path for path, _, _ in renewing.seen] == [], "nothing was asked"


def test_a_certificate_that_has_expired_is_not_offered_for_renewal(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate
) -> None:
    # The gate renews only a certificate it still admits, so asking with an expired one would be
    # refused as a stranger; nothing is asked, and the way back is named.
    stored = credentials_module.save(
        tmp_path / "kept", gate.port, {**bundle, "expires": "2001-02-03T04:05:06Z"}
    )

    with pytest.raises(NotAdmitted, match="pair again"):
        GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert gate.requests == []
    assert not (tmp_path / "kept.renewing").exists()


def test_a_renewal_dials_the_way_its_client_does(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate
) -> None:
    # Every request: the comparison of the gate's version with this client's, the renewal, and
    # giving the old certificate up, which is made by a client built for the old identity and
    # has to reach the same KeePass the same way. That client compares nothing again, since the
    # gate it reaches is the gate the renewal was just answered by.
    asked: list[str] = []

    def dial(host: str, port: int, timeout: float) -> socket.socket:
        asked.append(host)
        return socket.create_connection(("127.0.0.1", gate.port), timeout=timeout)

    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    GateClient(stored, connection_timeout=PEER_TIMEOUT, host="relay", dial=dial).renew()

    assert asked == ["relay", "relay", "relay"]
    assert [path for path, _, _ in renewing.seen] == ["/gate/renew", "/gate/certificate"]


@pytest.mark.parametrize(
    ("given", "waited"),
    [
        (
            None,
            [
                transport.DEFAULT_CONNECTION_TIMEOUT,
                transport.PAIRING_CONNECTION_TIMEOUT,
                transport.DEFAULT_CONNECTION_TIMEOUT,
            ],
        ),
        (PEER_TIMEOUT, [PEER_TIMEOUT, transport.PAIRING_CONNECTION_TIMEOUT, PEER_TIMEOUT]),
        (600.0, [600.0, 600.0, 600.0]),
    ],
)
def test_a_renewal_waits_as_long_as_a_pairing_and_gives_up_on_the_ordinary_timeout(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    given: float | None,
    waited: list[float],
) -> None:
    # The renewal waits on a person, and the gate gives it the six minutes a pairing gets, since
    # its own worst case before the save begins is the same 307 seconds: the screen, the dialog
    # and its grace, KeePass settling once the operator has approved, and the writer's lock and
    # turn. A client that hangs up first leaves an approval saved for a certificate nobody holds.
    # Giving the old certificate up asks nobody, so it waits the usual time, and so does the
    # comparison of the gate's version that comes before both.
    timeouts: list[float] = []
    connect = transport.connect

    def recorded(*arguments: Any, **named: Any) -> Any:
        timeouts.append(named["connection_timeout"])
        return connect(*arguments, **named)

    monkeypatch.setattr(transport, "connect", recorded)
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    client = (
        GateClient(stored) if given is None else GateClient(stored, connection_timeout=given)
    )
    client.renew()

    assert timeouts == waited
    assert timeouts[1] > 120.0 + 120.0 + 15.0 + 20.0 + 30.0


def test_a_renewal_nobody_answered_is_read_after_the_ordinary_timeout_would_have_ended(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The gate sends `504 unanswered` once its dialog's two minutes are up, which is always later
    # than the ordinary timeout after the request: scaled down, so the test does not wait minutes.
    monkeypatch.setattr(transport, "PAIRING_CONNECTION_TIMEOUT", 5.0)

    def late(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/renew":
            time.sleep(1.0)
            return 504, json.dumps({"error": "unanswered"})
        return renewing(path, body, client)

    gate.handler = late
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    with pytest.raises(RenewalUnanswered):
        GateClient(stored, connection_timeout=0.5).renew()


def test_a_renewal_whose_answer_outlasts_its_wait_keeps_the_old_identity(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    monkeypatch.setattr(transport, "PAIRING_CONNECTION_TIMEOUT", 0.5)

    def never(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        time.sleep(1.5)
        return renewing(path, body, client)

    gate.handler = never
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)

    with pytest.raises(TransportError):
        GateClient(stored, connection_timeout=0.25).renew()

    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert not (tmp_path / "kept.renewing").exists()


def test_an_interrupt_while_the_operator_reads_ends_the_renewal_with_the_identity_unchanged(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # Ctrl+C while the renewal dialog stands, made the way Windows makes it: noted, with nothing
    # woken. Taken only once the operator had answered, it threw the renewed identity away, and
    # the gate held a second record for the client under a key nobody kept.
    released = threading.Event()
    approved = threading.Event()

    def reading(path: str, body: str, client: bytes | None) -> tuple[int, str]:
        if path == "/gate/renew":
            time.sleep(0.3)
            _thread.interrupt_main()
            released.wait(5.0)
            approved.set()

        return renewing(path, body, client)

    gate.handler = reading
    where = paired.credentials.directory

    try:
        with pytest.raises(KeyboardInterrupt):
            paired.renew()
        approved_first = approved.is_set()
    finally:
        released.set()

    assert not approved_first, "the interrupt was taken only once the operator had answered"
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert not where.with_name("default.renewing").exists()
    assert not where.with_name("default.retired").exists()


def test_too_early_says_from_when_to_ask_again(paired: GateClient, renewing: Gate) -> None:
    refused = {"error": "too early", "notBefore": "2026-10-09T22:00:00Z"}
    renewing.renewal = (409, json.dumps(refused))

    with pytest.raises(RenewalTooEarly) as caught:
        paired.renew()

    assert caught.value.not_before == datetime(2026, 10, 9, 22, 0, 0, tzinfo=UTC)
    assert "2026-10-09T22:00:00Z" in str(caught.value)


def test_the_command_line_renews_and_says_what_it_stored(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
) -> None:
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["renew", "--directory", str(where), "--lifetime", "30"])

    printed = capsys.readouterr().out
    assert code == 0
    assert "renewed CN=agent-invented" in printed
    assert "expires: 2127-01-02T03:04:05Z" in printed
    assert json.loads(renewing.seen[0][1]) == {"lifetime": "P30D"}


def test_the_command_line_names_the_key_the_new_certificate_is_known_by(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    renewed_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The new one, which the audit's line for the renewal names as issued, and not the one it
    # renewed from.
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    assert cli.main(["renew", "--directory", str(where)]) == 0

    renewed = hashlib.sha256(der(renewed_certificate)).hexdigest()
    assert f"admission key: {renewed}" in capsys.readouterr().out.splitlines()


def test_renewing_passes_the_shared_directory_choice_to_the_library(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # It is about the identity's own directory, which a pairing may have put somewhere shared.
    asked: list[bool] = []

    def renew(
        self: GateClient, lifetime: timedelta | None = None, allow_shared_directory: bool = False
    ) -> Any:
        asked.append(allow_shared_directory)
        raise StorageError("stop here")

    monkeypatch.setattr(GateClient, "renew", renew)
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    cli.main(["renew", "--directory", str(where)])
    cli.main(["renew", "--directory", str(where), "--allow-shared-directory"])

    assert asked == [False, True]


def test_the_command_line_says_how_to_give_up_what_it_could_not(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
) -> None:
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["renew", "--directory", str(where)])

    captured = capsys.readouterr()
    assert code == cli.FAILED
    assert "renewed CN=agent-invented" in captured.out, "the renewal itself worked"
    assert "pykeepassgate revoke --directory" in captured.err
    assert str(where.with_name("kept.retired")) in captured.err


@pytest.mark.parametrize(
    ("revocation", "code", "kept"),
    [((200, {"ok": True}), 0, False), ((500, {"error": "not saved"}), 1, True)],
    ids=["given up", "kept"],
)
def test_renew_prints_one_document_naming_what_it_kept(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    renewed_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
    revocation: tuple[int, dict[str, Any]],
    code: int,
    kept: bool,
) -> None:
    # `retired` is the member a program reads to find the old identity kept beside the new, and
    # the document is printed whichever way giving the old certificate up went.
    status, answer = revocation
    renewing.revocation = (status, json.dumps(answer))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    assert cli.main(["renew", "--directory", str(where), "-o", "json"]) == code

    shown = json.loads(capsys.readouterr().out)
    assert shown["subject"] == "CN=agent-invented"
    assert shown["admissionKey"] == hashlib.sha256(der(renewed_certificate)).hexdigest()
    assert shown["directory"] == str(where)
    assert shown["retired"] == (str(where.with_name("kept.retired")) if kept else None)


def test_what_was_kept_for_a_revoked_certificate_and_could_not_be_removed_is_named(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # Revoked, so nothing presents it again, and what is left is files: the library says where,
    # and the command line says to remove them, with the failure's exit code.
    forget = credentials_module.forget

    def stuck(directory: Path) -> None:
        if directory.name.endswith(".retired"):
            raise StorageError(f"{directory} could not be emptied")
        forget(directory)

    monkeypatch.setattr(credentials_module, "forget", stuck)
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)

    renewal = GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert renewal.unrevoked is None
    assert renewal.retired == where.with_name("kept.retired")

    credentials_module.save(where.with_name("other"), gate.port, bundle)
    assert cli.main(["renew", "--directory", str(where.with_name("other"))]) == cli.FAILED
    said = capsys.readouterr().err
    assert "is revoked, and what was stored for it could not be removed from" in said
    assert "remove that directory" in said


def test_the_command_line_does_not_call_a_certificate_the_gate_refuses_admitted(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # `not verified` is a revocation KeePass holds in memory: the certificate is refused already,
    # and only whether the file keeps that is open, which is the operator's to settle.
    renewing.revocation = (500, json.dumps({"error": "not verified"}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["renew", "--directory", str(where)])

    said = capsys.readouterr().err
    assert code == cli.FAILED
    assert "is refused, and KeePass may not have that in its file" in said
    assert "still admitted" not in said
    assert f"pykeepassgate revoke --directory {where.with_name('kept.retired')}" in said


def test_the_command_line_does_not_call_a_certificate_it_could_not_present_admitted(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # A refusal building the client that would give it up asked the gate nothing.
    def unpresentable(
        self: GateClient, old: Any, *, carry: bool
    ) -> tuple[StorageError, None]:
        return (
            StorageError("identity.pem will not load as this client's certificate and key"),
            None,
        )

    monkeypatch.setattr(GateClient, "_give_up", unpresentable)
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["renew", "--directory", str(where)])

    said = capsys.readouterr().err
    assert code == cli.FAILED
    assert "could not be presented to give it up" in said
    assert "still admitted" not in said


@pytest.mark.parametrize(
    ("status", "body", "said"),
    [
        (403, {"error": "refused"}, "RenewalRefused: the operator refused this renewal, and may"),
        (409, {"error": "this session"}, "after KeePass has been restarted"),
        (409, {"error": "forever"}, "allowed renewal again on the KPG tab's clients page"),
        (409, {"error": "too early", "notBefore": "2026-10-09T22:00:00Z"}, "2026-10-09T22:00:00Z"),
        (504, {"error": "unanswered"}, "ask again"),
    ],
)
def test_the_command_line_says_what_a_refusal_means(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
    status: int,
    body: dict[str, str],
    said: str,
) -> None:
    renewing.renewal = (status, json.dumps(body))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    code = cli.main(["renew", "--directory", str(where)])

    assert code == cli.FAILED
    assert said in capsys.readouterr().err
