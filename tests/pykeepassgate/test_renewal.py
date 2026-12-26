"""A paired client renewing its certificate against a gate that answers the way the plugin answers.

What these hold the client to is the order the design rests on: the new identity and a copy of
the old identity are stored whole before the identity in place is written over, the copy first
only where the gate's answer corrects the client key, the old certificate is then given up by
presenting it, and a failure at either end leaves something a person can act on rather than
nothing, or two half identities.
"""

from __future__ import annotations

import _thread
import base64
import errno
import gc
import hashlib
import json
import os
import re
import shlex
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
    CreateUncertain,
    DatabaseLocked,
    GateBusy,
    GateError,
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
from test_credentials import directory_link, held_open
from test_reference import REPOSITORY, operations, routing_table
from timeouts import PEER_TIMEOUT


def bundle_for(
    authority: Authority, issued: Issued, expires: str, *, client_key: str
) -> dict[str, Any]:
    """What the gate answers a renewal with, for this certificate: pairing's bundle.

    `client_key` is the key the gate copied into the new record from the record that asked, which
    is the key the client paired under.
    """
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
        "clientKey": client_key,
        "database": "abcdef01",
        "expires": expires,
        "profiles": ["reader"],
    }


class Gate:
    """The plugin's half of a renewal, of a client giving a certificate up, and of who it is."""

    def __init__(self, renewed: dict[str, Any]) -> None:
        self.renewed = renewed
        self.renewal: tuple[int, str] = (200, json.dumps(renewed))
        self.revocation: tuple[int, str] = (200, json.dumps({"ok": True}))
        self.seen: list[tuple[str, str, bytes | None]] = []
        #: Certificates refused as the gate refuses a stranger, on every route, by their DER.
        self.refused: set[bytes] = set()
        #: What `GET /gate/whoami` answers in place of who the certificate is, where set.
        self.asked: tuple[int, str] | None = None

    def __call__(self, path: str, body: str, client: bytes | None) -> tuple[int, str]:
        self.seen.append((path, body, client))

        if client in self.refused:
            return 401, json.dumps({"error": "unpaired"})

        if path == "/gate/renew":
            return self.renewal

        if path == "/gate/certificate":
            return self.revocation

        if path == "/gate/whoami":
            if self.asked is not None:
                return self.asked

            return 200, json.dumps(
                {
                    "subject": "CN=agent-invented",
                    "clientKey": self.renewed["clientKey"],
                    "admissionKey": hashlib.sha256(client or b"").hexdigest(),
                    "expires": "2127-01-02T03:04:05Z",
                    "profiles": ["reader"],
                    "removedProfiles": [],
                }
            )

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
    gate: FakeGate, authority: Authority, renewed_certificate: Issued, bundle: dict[str, Any]
) -> Gate:
    """A gate that renews into the certificate above, and takes the old certificate back when asked.

    Under the client key the pairing handed over, which the gate copies into every record it
    renews.
    """
    answering = Gate(
        bundle_for(
            authority, renewed_certificate, "2127-01-02T03:04:05Z", client_key=bundle["clientKey"]
        )
    )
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
    # The same client under a new certificate: the client key is the key the gate handed over,
    # which it copied from the record that asked and so is the key the client paired under, and
    # the admission key is the new certificate's.
    assert api.load(where).client_key == renewing.renewed["clientKey"] == first
    assert renewal.credentials.admission_key == hashlib.sha256(der(renewed_certificate)).hexdigest()

    assert [(method, path) for method, path in gate.requests] == [
        ("POST", "/gate/renew"),
        ("DELETE", "/gate/certificate"),
    ]
    assert renewing.seen[0][2] == der(client_certificate), "asked for with the old certificate"
    assert renewing.seen[1][2] == der(client_certificate), "and given up by presenting it"
    assert not where.with_name("default.retired").exists(), "nothing of the old one is left"
    assert not where.with_name("default.renewing").exists()


def test_a_renewal_stores_the_client_key_the_gate_sent_rather_than_the_key_it_held(
    paired: GateClient, renewing: Gate
) -> None:
    # The record is what names the client, and the renewal has landed by the time it is answered,
    # so the key the gate sent is stored as it came and never compared with the key this client
    # held. The two differ here, as they do for an identity a 0.4 client paired at a 0.5 gate,
    # whose record carries a key the client never stored, so that a client carrying its own key
    # forward would store the wrong value.
    sent = "d2" * 32
    assert sent != paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))

    renewal = paired.renew()

    assert renewal.credentials.client_key == sent
    assert api.load(paired.credentials.directory).client_key == sent


@pytest.mark.parametrize(
    "client_key", [None, "D2" * 32, "d2" * 31, "g2" * 32], ids=["none", "upper", "short", "not hex"]
)
def test_a_renewal_answered_without_a_client_key_the_gate_writes_keeps_the_identity_it_had(
    gate: FakeGate, paired: GateClient, renewing: Gate, client_key: str | None
) -> None:
    # Refused as a bundle missing its identity would be, before anything is written: the old
    # identity is still the identity in place, and nothing was given up, since a certificate the
    # renewal could not store replaces nothing.
    where = paired.credentials.directory
    held = {name: (where / name).read_bytes() for name in credentials_module.FILES}
    answered = dict(renewing.renewed)
    if client_key is None:
        del answered["clientKey"]
    else:
        answered["clientKey"] = client_key
    renewing.renewal = (200, json.dumps(answered))

    with pytest.raises(ProtocolError, match="clientKey"):
        paired.renew()

    assert [method for method, _ in gate.requests] == ["POST"], "nothing was given up"
    assert {name: (where / name).read_bytes() for name in credentials_module.FILES} == held
    assert not where.with_name("default.renewing").exists()
    assert not where.with_name("default.retired").exists()


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_every_file_a_renewal_writes_is_on_the_disk_before_anything_is_taken_away(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch, corrected: bool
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

    def forgotten(directory: Path, **options: Any) -> None:
        events.append(f"forgot {directory.name}")
        forget(directory, **options)

    monkeypatch.setattr(os, "fsync", flushed)
    monkeypatch.setattr(credentials_module, "_flush", listed)
    monkeypatch.setattr(credentials_module, "forget", forgotten)
    parent = paired.credentials.directory.parent.name
    if corrected:
        renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": "d2" * 32}))

    paired.renew()

    # The staging and retired copies made beside the identity, flushed into the directory above
    # it, then four files into the staging copy and into the retired copy, the retired copy first
    # where the answer corrected the key, and into the identity's own directory, each directory
    # flushed as it is prepared and again once its files are.
    first, second = ("retired", "renewing") if corrected else ("renewing", "retired")
    assert events == [
        f"flushed {parent}",
        "flushed default.renewing",
        f"flushed {parent}",
        "flushed default.retired",
        "flushed default",
        *["flushed"] * 4,
        f"flushed default.{first}",
        *["flushed"] * 4,
        f"flushed default.{second}",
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
        credentials_module.beside(Path(Path.cwd().anchor), "renewing")


def test_the_client_carries_on_as_the_new_identity(
    gate: FakeGate, paired: GateClient, renewing: Gate, renewed_certificate: Issued
) -> None:
    paired.renew()
    paired.get("/gate/whoami")

    assert renewing.seen[-1][2] == der(renewed_certificate)
    assert paired.credentials.expires == "2127-01-02T03:04:05Z"


def test_a_client_that_renewed_goes_by_the_expiry_of_the_new_certificate(
    tmp_path: Path,
    gate: FakeGate,
    authority: Authority,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Judged by the old certificate, it would refuse its own requests before dialing once that
    # certificate expired, and advise pairing again.
    old = authority.issue(
        "agent-invented",
        x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH,
        "short.pem",
        valid=(timedelta(days=-1), timedelta(minutes=10)),
    )
    client = GateClient(
        credentials_module.save(
            tmp_path / "kept",
            gate.port,
            bundle_for(
                authority, old, "2126-08-15T09:00:00Z", client_key=bundle["clientKey"]
            ),
        ),
        connection_timeout=PEER_TIMEOUT,
    )
    client.renew()
    passed = old.certificate.not_valid_after_utc + timedelta(minutes=30)
    monkeypatch.setattr(transport, "now", lambda: passed)

    client.get("/gate/whoami")
    assert gate.requests[-1] == ("GET", "/gate/whoami")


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

    with pytest.raises(StorageError, match="Give it up first, with `pykeepassgate revoke"):
        paired.renew()

    assert gate.requests[asked:] == [("GET", "/gate/whoami"), ("DELETE", "/gate/certificate")]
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
    renewed_certificate: Issued,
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
        ("GET", "/gate/whoami"),
        ("DELETE", "/gate/certificate"),
        ("POST", "/gate/renew"),
        ("DELETE", "/gate/certificate"),
    ]
    assert renewing.seen[-4][2] == der(renewed_certificate), "this client, asked about first"
    assert renewing.seen[-3][2] == der(client_certificate), "the kept one, presented"


def expired(authority: Authority, bundle: dict[str, Any]) -> dict[str, Any]:
    """A renewal's answer for a certificate of this client's that expired an hour ago.

    Stored as expiring in 2127, so that what decides is the certificate itself.
    """
    issued = authority.issue(
        "agent-invented",
        x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH,
        "expired.pem",
        valid=(timedelta(days=-2), timedelta(hours=-1)),
    )
    return bundle_for(authority, issued, "2127-01-02T03:04:05Z", client_key=bundle["clientKey"])


@pytest.mark.parametrize("beside", ["kept.renewing", "kept.retired"])
def test_a_kept_identity_that_has_expired_is_forgotten_once_this_client_is_admitted(
    tmp_path: Path,
    gate: FakeGate,
    authority: Authority,
    bundle: dict[str, Any],
    renewing: Gate,
    beside: str,
) -> None:
    # Nothing could revoke it, and the gate refuses it anyway. Judged by the certificate, which is
    # what the gate judges by, rather than by the expiry stored with it, and only once the gate
    # admits this client, which the test below holds.
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    kept = tmp_path / beside
    credentials_module.save(kept, gate.port, expired(authority, bundle))

    GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert not kept.exists()
    assert [path for _, path in gate.requests] == [
        "/gate/whoami",
        "/gate/renew",
        "/gate/certificate",
    ]


@pytest.mark.parametrize("why", ["refused", "a clock ahead"])
@pytest.mark.parametrize(
    ("beside", "what"),
    [
        ("kept.renewing", "a renewed identity an earlier renewal was given and left there"),
        ("kept.retired", "the identity an earlier renewal renewed from"),
    ],
    ids=["kept.renewing", "kept.retired"],
)
def test_a_kept_identity_that_looks_expired_is_kept_while_this_client_is_not_admitted(
    tmp_path: Path,
    gate: FakeGate,
    authority: Authority,
    bundle: dict[str, Any],
    renewing: Gate,
    client_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    why: str,
    beside: str,
    what: str,
) -> None:
    # This machine's clock alone decided, so a clock far ahead of the gate's forgot a renewed
    # identity the gate admits with nothing asked, and where the certificate it renewed from was
    # given up already, that was the only identity of this client the gate admits. Kept now, and
    # named, while the gate refuses this client, and while this client's own certificate looks
    # expired by the same clock, which is refused before anything is dialed.
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    kept = tmp_path / beside
    if why == "refused":
        credentials_module.save(kept, gate.port, expired(authority, bundle))
        renewing.refused.add(der(client_certificate))
        refusing = (
            "the gate does not admit the certificate this client presents, whose admission key "
            f"is {stored.admission_key}"
        )
        asked = [("GET", "/gate/whoami")]
    else:
        credentials_module.save(kept, gate.port, renewing.renewed)
        ahead = datetime.now(UTC) + timedelta(days=1)
        monkeypatch.setattr(transport, "now", lambda: ahead)
        own = credentials_module.certificate_in(stored.identity).not_valid_after_utc
        refusing = (
            f"this client's certificate, whose admission key is {stored.admission_key}, expired "
            f"at {own:%Y-%m-%dT%H:%M:%SZ} by this machine's clock"
        )
        asked = []
    before = {each: (kept / each).read_bytes() for each in credentials_module.FILES}
    expiry = credentials_module.certificate_in(kept / "identity.pem").not_valid_after_utc

    with pytest.raises(NotAdmitted) as refused:
        GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert str(refused.value) == (
        f"{refusing}, so {what}, kept in {kept}, whose certificate expired at "
        f"{expiry:%Y-%m-%dT%H:%M:%SZ} by this machine's clock, was not forgotten: it may be the "
        "identity of this client the gate admits, which "
        f"`pykeepassgate whoami --directory {kept}` asks the gate. Nothing there was touched"
    )
    assert gate.requests == asked
    assert {each: (kept / each).read_bytes() for each in credentials_module.FILES} == before


def test_a_renewed_identity_expiring_while_it_is_asked_about_is_judged_as_expired(
    tmp_path: Path,
    gate: FakeGate,
    authority: Authority,
    bundle: dict[str, Any],
    renewing: Gate,
    client_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Current when the renewal looked at it and expired by the time it was presented, so that it
    # was refused before anything was dialed, which read as the gate's refusal: a renewed identity
    # the gate admits was forgotten with nothing asked, where the certificate it renewed from may
    # be given up already. Let go now as an expired identity is, once the gate admits this client,
    # which the gate refuses here.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    kept = tmp_path / "kept.renewing"
    issued = authority.issue(
        "agent-invented",
        x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH,
        "expiring.pem",
        valid=(timedelta(days=-1), timedelta(minutes=10)),
    )
    answer = bundle_for(authority, issued, "2127-01-02T03:04:05Z", client_key=bundle["clientKey"])
    credentials_module.save(kept, gate.port, answer)
    renewing.refused.add(der(client_certificate))
    expiry = credentials_module.certificate_in(kept / "identity.pem").not_valid_after_utc
    later = expiry + client_module.CLOCK_LEEWAY + timedelta(seconds=1)
    moved: list[bool] = []
    clock = transport.now
    monkeypatch.setattr(transport, "now", lambda: later if moved else clock())
    presenting = GateClient._present

    def present(self: GateClient, *arguments: Any) -> GateClient:
        asking = presenting(self, *arguments)
        moved.append(True)
        return asking

    monkeypatch.setattr(GateClient, "_present", present)
    before = {each: (kept / each).read_bytes() for each in credentials_module.FILES}

    with pytest.raises(NotAdmitted) as refused:
        GateClient(stored, connection_timeout=PEER_TIMEOUT).renew()

    assert str(refused.value).startswith(
        "the gate does not admit the certificate this client presents, whose admission key is "
        f"{stored.admission_key}, so a renewed identity an earlier renewal was given and left "
        f"there, kept in {kept}, whose certificate expired at {expiry:%Y-%m-%dT%H:%M:%SZ} by this "
        "machine's clock, was not forgotten"
    )
    assert gate.requests == [("GET", "/gate/whoami")]
    assert renewing.seen[-1][2] == der(client_certificate), "this client, asked about"
    assert {each: (kept / each).read_bytes() for each in credentials_module.FILES} == before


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


def finished_without_a_copy(where: Path, staging: Path, former: str, renewed: str) -> str:
    """How a refusal finishes a renewal that kept no copy of the identity it renewed from.

    The certificate it renewed from is given up first, by its admission key `former`, since the
    revocation takes the identity's own files away, and the renewed identity is copied in after
    that; or the renewed identity is given up instead.
    """
    return (
        "first give up the certificate it renewed from, since no copy of its identity is kept "
        f"for a later renewal to give up: with `pykeepassgate revoke --directory {where}`, which "
        f"takes the four files in {where} away, or by having the operator take it away alone. "
        f"{taken_away_alone(former)}. Then copy the four files in {staging} into {where}, which "
        f"the copy makes again where the revocation took it away, and remove {staging}, keeping "
        f"the renewed certificate, whose admission key is {renewed}. Or, instead of both, give "
        f"the renewed identity up with `pykeepassgate revoke --directory {staging}`, which leaves "
        f"{where} as it is"
    )


def finished_with_a_copy(where: Path, staging: Path, retired: Path) -> str:
    """How a refusal finishes a renewal that kept a copy of the identity it renewed from.

    The identity in place is the identity it renewed from, whole, so giving the renewed identity
    up instead is offered as well.
    """
    return (
        f"copy the four files in {staging} over the files in {where} and remove {staging}, or "
        f"give the renewed identity up with `pykeepassgate revoke --directory {staging}`. A copy "
        f"of the identity it renewed from is whole in {retired}: leave it there. A later renewal "
        "gives that identity up once the renewed identity is in place, or forgets the copy once "
        "the renewed identity is given up instead"
    )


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
    old = paired.credentials
    where = old.directory
    staging = where.with_name("default.renewing")
    failing(monkeypatch, where.with_name("default.retired"), 1, OSError("disk full"))

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert f"whole in {staging} and the gate admits it" in message
    assert f"still in {where} and still admitted" in message
    # With no copy for a later renewal to give up, the old certificate is given up first, or
    # taken away alone by its admission key, and only then is the renewed identity copied in,
    # since the revocation takes the identity's own files away: read in the other order, the
    # person copied first and then revoked the renewed identity they had just put in place.
    renewed = api.load(staging).admission_key
    assert message.endswith(
        "To finish, " + finished_without_a_copy(where, staging, old.admission_key, renewed)
    )
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"
    assert not where.with_name("default.retired").exists()


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_a_renewed_identity_that_cannot_be_stored_leaves_the_old_identity_alone(
    paired: GateClient,
    renewing: Gate,
    renewed_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    corrected: bool,
) -> None:
    # Under a corrected key the copy is written by then, and is a copy of what is still in place,
    # so it is no kept identity, and is taken away as a later renewal would take it away. Under
    # the key stored, the renewed identity is stored first, and nothing is copied.
    if corrected:
        renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": "d2" * 32}))
    where = paired.credentials.directory
    failing(monkeypatch, where.with_name("default.renewing"), 1, OSError("disk full"))

    with pytest.raises(StorageError, match="could not be stored") as refused:
        paired.renew()

    message = str(refused.value)
    renewed = hashlib.sha256(der(renewed_certificate)).hexdigest()
    assert taken_away_alone(renewed, OWN_ROW) in message, "admitted, nobody holds it"
    assert f"still in {where} and still admitted" in message
    assert isinstance(refused.value.__cause__, OSError)
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert not where.with_name("default.renewing").exists()
    assert not where.with_name("default.retired").exists()


@pytest.mark.parametrize("held", [False, True])
def test_a_renewed_key_stored_part_way_over_files_already_there_is_removed_or_named(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch, held: bool
) -> None:
    # Files a renewal killed while it waited had left empty were not this renewal's to take away,
    # so the renewed key stayed in one of them under a message that nothing here held it.
    staging = paired.credentials.directory.with_name("default.renewing")
    staging.mkdir()
    for name in credentials_module.FILES:
        (staging / name).touch()
    write = credentials_module._write

    def full(path: Path, descriptor: int, content: bytes) -> None:
        if path == staging / credentials_module.GATE_KEY_FILE:
            raise StorageError(f"{path} could not be written: no space")
        write(path, descriptor, content)

    monkeypatch.setattr(credentials_module, "_write", full)
    if held:
        held_open(monkeypatch, staging / credentials_module.IDENTITY_FILE)

    with pytest.raises(StorageError, match="could not be stored") as refused:
        paired.renew()

    assert ("Nothing here holds its key" in str(refused.value)) is not held
    assert (f"could not be removed again: {staging}" in str(refused.value)) is held
    assert staging.exists() is held


def test_a_copy_and_a_renewed_identity_that_both_cannot_be_stored_name_what_was_lost(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Under a corrected key the copy goes first, and the renewed identity is stored all the same
    # when the copy cannot be made: when that write fails too, the certificate is lost, and what
    # is raised names it rather than the file that would not write.
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": "d2" * 32}))
    where = paired.credentials.directory
    failing(monkeypatch, where.with_name("default.retired"), 1, OSError("read-only file system"))
    failing(monkeypatch, where.with_name("default.renewing"), 1, OSError("disk full"))

    with pytest.raises(StorageError, match="could not be stored") as refused:
        paired.renew()

    message = str(refused.value)
    assert "Take certificate away" in message
    assert "the gate admits it all the same: disk full." in message
    assert "could not be made either: read-only file system." in message
    assert isinstance(refused.value.__cause__, OSError)
    assert str(refused.value.__cause__) == "disk full"
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert not where.with_name("default.renewing").exists()
    assert not where.with_name("default.retired").exists()


def test_an_identity_that_cannot_be_written_over_is_put_back(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    failing(monkeypatch, where, 1, OSError("disk full"))

    with pytest.raises(StorageError, match=f"back in {re.escape(str(where))}") as refused:
        paired.renew()

    # The copy stays, as a renewal stopped before the write over leaves it. Taken away, the steps
    # had to give up the identity in place by hand before copying the renewed identity over it.
    retired = where.with_name("default.retired")
    assert str(refused.value).endswith(
        f"To finish, {finished_with_a_copy(where, staging, retired)}"
    )
    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"
    assert api.load(retired).expires == "2126-08-15T09:00:00Z"
    with pytest.raises(StorageError, match="Finish that renewal") as again:
        paired.renew()

    assert str(again.value).endswith(finished_with_a_copy(where, staging, retired))


def test_an_identity_written_back_under_a_corrected_key_is_what_this_client_goes_on_as(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Written back over a failed write, the old identity carries the answer's key, as the renewed
    # identity left in staging does, and this client carries on under it. Under the key stored
    # before, this client took that renewed identity for another client's.
    sent = "d2" * 32
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    failing(monkeypatch, where, 1, OSError("disk full"))

    with pytest.raises(StorageError, match=f"back in {re.escape(str(where))}"):
        paired.renew()

    assert api.load(where).client_key == sent
    assert api.load(where).expires == "2126-08-15T09:00:00Z", "the old identity, written back"
    assert paired.credentials.client_key == sent
    for client in (paired, GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)):
        with pytest.raises(StorageError, match="Finish that renewal"):
            client.renew()


def failing_at(
    monkeypatch: pytest.MonkeyPatch, directory: Path, names: list[str], raised: BaseException
) -> None:
    """Make writing the named files into `directory` fail, each name once, in the order given."""
    write = credentials_module._write
    left = list(names)

    def wrapped(path: Path, descriptor: int, content: bytes) -> None:
        if left and path == directory / left[0]:
            left.pop(0)
            raise raised
        write(path, descriptor, content)

    monkeypatch.setattr(credentials_module, "_write", wrapped)


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_an_identity_that_cannot_be_put_back_either_says_where_each_one_is(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    corrected: bool,
) -> None:
    # The write over stops after the certificate, and the write back stops at the certificate,
    # the first file it writes: the identity's own directory holds the new certificate beside the
    # rest of the old identity. Taken for a copy of it, since it holds the same certificate, the
    # renewed identity was forgotten by this client's next renewal. Offered to give the renewed
    # identity up as well, a person revoked the certificate that directory presents.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    failing_at(monkeypatch, where, ["gate.key", "identity.pem"], OSError("disk full"))

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert f"{where} holds part of each" in message
    assert f"whole in {retired}: leave it there" in message
    assert f"whole in {staging}" in message
    assert "revoke --directory" not in message, "giving it up would revoke what is in place"
    assert api.load(retired).expires == "2126-08-15T09:00:00Z"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"

    # This client goes on presenting the certificate it renewed from, which the identity in place
    # no longer holds, so its renewal refuses before it looks beside the identity. Opened again,
    # the identity presents the renewed certificate, whose renewal is the renewal to finish.
    with pytest.raises(StorageError, match=f"open {re.escape(str(where))} again"):
        paired.renew()

    reopened = GateClient.open(where, connection_timeout=PEER_TIMEOUT)
    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        reopened.renew()

    message = str(refused.value)
    assert ", and this client presents it. Finish that renewal" in message
    assert "revoke --directory" not in message
    assert f"whole in {retired}: leave it there" in message
    assert api.load(staging).expires == "2127-01-02T03:04:05Z", "not forgotten as a copy"
    assert gate.requests == [("POST", "/gate/renew")], "nothing asked since"


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def stopped_after_three_files(
    monkeypatch: pytest.MonkeyPatch, client: GateClient
) -> tuple[Path, Path, Path]:
    """Stop a renewal as a crash after the first three of the four files leaves it.

    The write over stops at `client.json` and the write back at the certificate, the first file
    it writes, so that neither changes a byte more, and Ctrl+C takes the write back's message
    away: the new certificate in place beside the `client.json` it renewed from, under the key
    and expiry stored before, the renewed identity whole in staging and the old identity whole in
    the copy. Answers the identity's directory, staging and the copy.
    """
    where = client.credentials.directory
    failing_at(monkeypatch, where, ["client.json", "identity.pem"], KeyboardInterrupt())

    with pytest.raises(KeyboardInterrupt):
        client.renew()

    return where, where.with_name("default.renewing"), where.with_name("default.retired")


def test_a_renewed_certificate_beside_the_details_it_renewed_from_is_judged_by_its_own_expiry(
    paired: GateClient,
    renewing: Gate,
    renewed_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # What a crash or a power loss after the first three of the four files leaves: the renewed
    # certificate in place beside the `client.json` it renewed from. Judged by the expiry stored
    # there, every command refused the renewed certificate as expired once the old expiry passed,
    # while the gate admitted it, and `revoke` forgot its only key. The old expiry is moved into
    # the past here, rather than the clock moved past it, so that an expiry read off `client.json`
    # refuses by whichever clock the client reads.
    where, _, _ = stopped_after_three_files(monkeypatch, paired)
    details = where / credentials_module.DETAILS_FILE
    passed = f"{datetime.now(UTC) - timedelta(hours=1):%Y-%m-%dT%H:%M:%SZ}"
    details.write_text(json.dumps({**json.loads(details.read_text()), "expires": passed}))

    who = GateClient.open(where, connection_timeout=PEER_TIMEOUT).identity()

    assert who.admission_key == hashlib.sha256(der(renewed_certificate)).hexdigest()
    assert api.load(where).expires == passed, "the details renewed from"
    assert renewing.seen[-1][0] == "/gate/whoami"


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_a_renewal_stopped_part_way_through_the_four_files_is_still_the_renewal_to_finish(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    renewed_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    corrected: bool,
) -> None:
    # Taken for a copy of what is in place, since it holds the same certificate, the renewed
    # identity was forgotten, and under a corrected key the copy of the old identity was then
    # taken for another client's, so that the old certificate was never given up. Offered to give
    # the renewed identity up as well, a person revoked the certificate the identity's own
    # directory presents, and the renewal after that gave the old certificate up through the
    # copy, leaving this client nothing admitted.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where, staging, retired = stopped_after_three_files(monkeypatch, paired)

    stopped = GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)
    assert stopped.credentials.admission_key == api.load(staging).admission_key
    assert stopped.credentials.expires == "2126-08-15T09:00:00Z", "the old client.json"
    assert api.load(retired).expires == "2126-08-15T09:00:00Z", "the old identity, whole"

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        stopped.renew()

    message = str(refused.value)
    assert "revoke --directory" not in message, "giving it up would revoke what is in place"
    assert f"whole in {retired}: leave it there" in message
    assert api.load(staging).client_key == sent, "not forgotten as a copy"
    assert gate.requests == [("POST", "/gate/renew")], "the second asked nothing"

    # Finished as the refusal advises, the renewal after it gives the old certificate up.
    for name in credentials_module.FILES:
        (where / name).write_bytes((staging / name).read_bytes())
    credentials_module.forget(staging)
    finished = GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)

    assert finished.renew().retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(client_certificate), "the old certificate, given up"
    assert renewing.seen[3][2] == der(renewed_certificate), "renewed from the renewed certificate"


def test_a_renewed_certificate_in_place_with_no_copy_beside_it_is_left_to_the_operator(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    renewed_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The renewed identity is then the only way on, and nothing here holds the old certificate's
    # key to give it up with.
    where, staging, retired = stopped_after_three_files(monkeypatch, paired)
    credentials_module.forget(retired)

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        GateClient(api.load(where), connection_timeout=PEER_TIMEOUT).renew()

    message = str(refused.value)
    assert f"copy the four files in {staging} over the files in {where}" in message
    assert "revoke --directory" not in message
    renewed = hashlib.sha256(der(renewed_certificate)).hexdigest()
    assert message.endswith(kept_alone(renewed))
    assert gate.requests == [("POST", "/gate/renew")], "the second asked nothing"


@pytest.mark.parametrize("damage", ["cut short", "gone"])
def test_a_renewed_identity_beside_a_damaged_identity_is_never_offered_up(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    damage: str,
) -> None:
    # Offered to give the renewed identity up beside a directory holding no whole identity, a
    # person left this client nothing to present. This client goes on presenting the certificate
    # it opened with, which the identity in place no longer holds whole, so its renewal refuses
    # before it looks beside the identity. Opened again, a certificate a crash cut short names
    # the renewal to finish, and a certificate gone names nothing, since a crash takes no file
    # away.
    where, staging, retired = stopped_after_three_files(monkeypatch, paired)
    certificate = where / credentials_module.IDENTITY_FILE
    if damage == "gone":
        certificate.unlink()
    else:
        certificate.write_bytes(certificate.read_bytes()[:40])

    with pytest.raises(StorageError) as refused:
        paired.renew()

    assert str(refused.value).startswith(
        f"{where} no longer holds the whole of the identity this client presents"
    )
    assert gate.requests == [("POST", "/gate/renew")], "the second asked nothing"

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    message = str(refused.value)
    assert "revoke --directory" not in message
    if damage == "gone":
        assert str(staging) not in message
        return

    assert message.startswith(f"{staging} holds a renewed identity, CN=agent-invented, which")
    assert f"whole in {retired}: leave it there" in message

    finish_as_advised(where, staging)

    renewal = GateClient.open(where, connection_timeout=PEER_TIMEOUT).renew()
    assert renewal.retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(client_certificate), "the old certificate, given up"


class Killed(BaseException):
    """The process ending where it stands, which no handler outlives: nothing is written after."""


#: How far a write a crash or a power loss stopped can have gone. `_write` truncates a file before
#: it writes it, so most often nothing at all is there.
CUTS = ("empty", "half", "all but the last byte")


def cut_short(content: bytes, cut: str) -> bytes:
    """What a write of `content` stopped at `cut` leaves on the disk."""
    if cut == "empty":
        return b""
    if cut == "half":
        return content[: len(content) // 2]
    return content[:-1]


def opens_cut_short(name: str, cut: str) -> bool:
    """Whether the identity still opens with `name` cut at `cut`, which `ssl` and `json` decide.

    Each reads a file past a missing last line break, and `gate.key` is only ever its own length,
    so a file missing no more than its last byte opens unless it is `gate.key`. Held here rather
    than measured by the test, so that a platform reading these files otherwise fails it.
    """
    return cut == "all but the last byte" and name != credentials_module.GATE_KEY_FILE


#: Every cut of every file the identity does not open with, and every cut it opens with.
UNOPENED = [
    (name, cut)
    for name in credentials_module.FILES
    for cut in CUTS
    if not opens_cut_short(name, cut)
]
OPENED = [name for name in credentials_module.FILES if opens_cut_short(name, CUTS[-1])]


def killed_writing(client: GateClient, name: str, cut: str = "half") -> tuple[Path, Path, Path]:
    """Stop a renewal as a crash or a power loss while it writes `name` over leaves it.

    The file in the identity's own directory is cut short at `cut`, and every write after it
    fails, and so does every `forget`, as none happens once the process has gone, so that whatever
    runs on the way out changes nothing. Answers the identity's directory, staging and the copy,
    with writing and forgetting as before once the renewal has ended.
    """
    where = client.credentials.directory
    write, forget = credentials_module._write, credentials_module.forget
    dead: list[bool] = []

    def writing(path: Path, descriptor: int, content: bytes) -> None:
        if dead:
            raise Killed
        if path == where / name:
            dead.append(True)
            write(path, descriptor, cut_short(content, cut))
            raise Killed
        write(path, descriptor, content)

    def forgetting(directory: Path, **options: Any) -> None:
        if dead:
            raise Killed
        forget(directory, **options)

    with pytest.MonkeyPatch.context() as patched:
        patched.setattr(credentials_module, "_write", writing)
        patched.setattr(credentials_module, "forget", forgetting)
        with pytest.raises(Killed):
            client.renew()

    return where, where.with_name("default.renewing"), where.with_name("default.retired")


def finish_as_advised(where: Path, staging: Path) -> None:
    """Copy the renewed identity's four files over the identity's and remove them, as advised."""
    for each in credentials_module.FILES:
        (where / each).write_bytes((staging / each).read_bytes())
    credentials_module.forget(staging)


@pytest.mark.parametrize(("name", "cut"), UNOPENED)
@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_an_identity_a_crash_cut_short_while_it_was_renewed_names_the_renewal_to_finish(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    name: str,
    cut: str,
    corrected: bool,
) -> None:
    # Nothing opens an identity with a file cut short, a renewal included, so the refusal that
    # names the renewed identity was never reached: opening named the file alone, and a `gate.key`
    # cut short was damage to pair again over, while the renewed identity was whole beside it and
    # the gate admitted it. The renewal to finish comes first, so that nobody stops at that.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where, staging, retired = killed_writing(paired, name, cut)

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    message = str(refused.value)
    assert message.startswith(f"{staging} holds a renewed identity, CN=agent-invented, which")
    assert f"given and left there, while {where} holds parts of it" in message
    assert (
        f"Unless it was given up since, which `pykeepassgate whoami --directory {staging}` asks "
        "the gate, put it in place rather than pairing again"
    ) in message
    assert f"copy the four files in {staging} over the files in {where}" in message
    assert f"whole in {retired}: leave it there" in message
    assert message.endswith(str(refused.value.__cause__))
    assert f". Until then {where} does not open: {where / name} " in message
    assert "revoke --directory" not in message
    assert api.load(staging).client_key == sent
    assert api.load(retired).client_key == sent

    # Finished as the refusal advises, the renewal after it gives the old certificate up.
    finish_as_advised(where, staging)

    renewal = GateClient.open(where, connection_timeout=PEER_TIMEOUT).renew()
    assert renewal.retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(client_certificate), "the old certificate, given up"


@pytest.mark.parametrize("name", OPENED)
@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_an_identity_missing_only_the_last_byte_of_a_file_opens_and_the_renewal_waits(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    name: str,
    corrected: bool,
) -> None:
    # Read past the missing line break, the identity opens, presenting the renewed certificate
    # wherever `identity.pem` was written, so nothing names the renewal to finish when it opens:
    # the next renewal refuses to start over the renewed identity beside it, asking nothing, and
    # states how to finish it. Compared byte for byte, an `authority.pem` missing that line break
    # was another authority, and the renewed identity another client's, to be moved away.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where, staging, retired = killed_writing(paired, name, CUTS[-1])
    opened = GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    with pytest.raises(StorageError) as refused:
        opened.renew()

    message = str(refused.value)
    assert message.startswith(f"{staging} holds a renewed identity, CN=agent-invented, which")
    assert "Finish that renewal rather than asking for another" in message
    assert "another client's identity" not in message
    assert [method for method, _ in gate.requests] == ["POST"], "nothing asked since the crash"

    finish_as_advised(where, staging)

    renewal = GateClient.open(where, connection_timeout=PEER_TIMEOUT).renew()
    assert renewal.retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(client_certificate), "the old certificate, given up"


@pytest.mark.parametrize("name", credentials_module.FILES)
def test_a_renewed_identity_with_no_copy_beside_it_is_not_named(
    paired: GateClient, renewing: Gate, name: str
) -> None:
    # The copy is there until the renewal is finished, so no copy is a copy given up by hand since,
    # and without it nothing ties the files in place to the renewed identity: `gate.key` and
    # `authority.pem` are the same for every identity of a database, and a certificate cut short
    # can begin any certificate the authority issues, so another client's identity, kept there by
    # a `directory` naming that path, could be named to be written over. What will not open is
    # raised as it came.
    where, staging, retired = killed_writing(paired, name)
    credentials_module.forget(retired)

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    assert str(refused.value).startswith(str(where / name))
    assert str(staging) not in str(refused.value)


@pytest.mark.parametrize("cut", [False, True], ids=["whole", "a file cut short"])
def test_an_identity_paired_again_beside_a_stopped_renewal_is_never_named_to_be_written_over(
    gate: FakeGate, authority: Authority, paired: GateClient, renewing: Gate, cut: bool
) -> None:
    # Pairing again leaves the directories beside the identity alone, so the renewed identity and
    # the copy a crash left stay beside an identity whose key nothing else holds. A password that
    # does not open that key is no reason to advise copying the renewed identity over it, which
    # would destroy the key for an identity that may have been taken away since. Nor is a file of
    # the new pairing that is cut short, which alone looks as a stopped renewal leaves one.
    where, staging, retired = killed_writing(paired, credentials_module.DETAILS_FILE)
    again = authority.issue(
        "agent-invented", x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH, "paired-again.pem"
    )
    credentials_module.save(
        where,
        gate.port,
        bundle_for(authority, again, "2126-06-07T08:09:10Z", client_key="e3" * 32),
        key_password="an invented password",
    )
    gate_key = where / credentials_module.GATE_KEY_FILE
    if cut:
        gate_key.write_bytes(gate_key.read_bytes()[:16])

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT, key_password="not that password")

    identity = where / credentials_module.IDENTITY_FILE
    assert str(refused.value).startswith(f"{identity} holds an encrypted key that the key_password")
    assert str(staging) not in str(refused.value)
    assert staging.exists()
    assert retired.exists()


def test_an_identity_whole_beside_a_stopped_renewal_is_not_written_over_for_a_file_held(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The renewed identity and the copy whole, written before the identity in place is, which is
    # still whole: a renewal stopped there leaves that. A file of it that a backup agent holds for
    # a moment will not read, and nothing can compare what will not read, so the file alone is
    # named, rather than the renewal to finish by copying the renewed identity over the old.
    where = paired.credentials.directory
    staging, retired = where.with_name("default.renewing"), where.with_name("default.retired")
    credentials_module.save(staging, gate.port, renewing.renewed)
    retired.mkdir()
    for each in credentials_module.FILES:
        (retired / each).write_bytes((where / each).read_bytes())

    locked = where / credentials_module.GATE_KEY_FILE
    reading = Path.read_bytes

    def read_bytes(self: Path) -> bytes:
        if self == locked:
            raise PermissionError(13, "in use by another process", str(self))
        return reading(self)

    monkeypatch.setattr(Path, "read_bytes", read_bytes)

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    assert str(refused.value) == f"the gate key in {where} will not read"


@pytest.mark.parametrize("beside", ["default.renewing", "default.retired"])
def test_a_file_beside_a_stopped_renewal_that_will_not_read_names_nothing(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch, beside: str
) -> None:
    # What will not read beside the identity is refused by a renewal, since it may hold the only
    # key there is, and cannot be compared either: the file that would not open is named alone,
    # rather than that refusal or the renewal to finish.
    where, staging, _ = killed_writing(paired, credentials_module.GATE_KEY_FILE)
    locked = where.with_name(beside) / credentials_module.IDENTITY_FILE
    reading = Path.read_bytes

    def read_bytes(self: Path) -> bytes:
        if self == locked:
            raise PermissionError(13, "in use by another process", str(self))
        return reading(self)

    monkeypatch.setattr(Path, "read_bytes", read_bytes)

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    message = str(refused.value)
    assert message.startswith(f"{where / credentials_module.GATE_KEY_FILE} holds 16 bytes")
    assert str(staging) not in message
    assert str(locked) not in message


@pytest.mark.parametrize("given", [None, "not the password"], ids=["none", "another"])
def test_four_whole_files_of_both_identities_name_no_renewal_for_a_password(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate, given: str | None
) -> None:
    # A renewal stopped after `identity.pem` and before `gate.key` leaves four whole files, the
    # renewed certificate beside the rest of the identity it renewed from, which open with the
    # password its key is stored under, and a renewal then refuses to start, stating how to
    # finish. Opened without that password they fail for the password, which finishing would not
    # mend, and the renewal to finish was named all the same.
    password = "an invented password"
    stored = credentials_module.save(
        tmp_path / "profiles" / "default", gate.port, bundle, key_password=password
    )
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, key_password=password)
    where, staging, _ = killed_writing(client, credentials_module.GATE_KEY_FILE)
    key = credentials_module.GATE_KEY_FILE
    (where / key).write_bytes((staging / key).read_bytes())

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT, key_password=given)

    assert str(staging) not in str(refused.value)
    assert str(where / credentials_module.IDENTITY_FILE) in str(refused.value)

    opened = GateClient.open(where, connection_timeout=PEER_TIMEOUT, key_password=password)
    with pytest.raises(StorageError, match="Finish that renewal rather than asking for another"):
        opened.renew()


def test_an_identity_a_write_back_left_part_of_each_names_the_renewal_to_finish(
    gate: FakeGate, paired: GateClient, renewing: Gate, client_certificate: Issued
) -> None:
    # The write over fails part way through `client.json`, the last of the four, and the write
    # back of the identity it renewed from part way through `identity.pem`, the first: the
    # identity's directory holds part of each identity, a file of each cut short, and nothing
    # opens it.
    where = paired.credentials.directory
    staging, retired = where.with_name("default.renewing"), where.with_name("default.retired")
    write = credentials_module._write
    left = [where / credentials_module.DETAILS_FILE, where / credentials_module.IDENTITY_FILE]

    def writing(path: Path, descriptor: int, content: bytes) -> None:
        if left and path == left[0]:
            left.pop(0)
            write(path, descriptor, cut_short(content, "half"))
            raise OSError(28, "No space left on device", str(path))
        write(path, descriptor, content)

    with pytest.MonkeyPatch.context() as patched:
        patched.setattr(credentials_module, "_write", writing)
        with pytest.raises(StorageError, match="holds part of each"):
            paired.renew()

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    message = str(refused.value)
    assert message.startswith(f"{staging} holds a renewed identity, CN=agent-invented, which")
    assert f"whole in {retired}: leave it there" in message
    assert f". Until then {where} does not open: " in message

    finish_as_advised(where, staging)

    renewal = GateClient.open(where, connection_timeout=PEER_TIMEOUT).renew()
    assert renewal.retired is None
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(client_certificate), "the old certificate, given up"


def test_a_renewed_identity_that_has_expired_is_not_named_to_put_in_place(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Put in place, it would be refused as expired before anything is dialed, and nothing here can
    # ask the gate about it, since nothing opens: what will not open is raised as it came.
    where, staging, _ = killed_writing(paired, credentials_module.DETAILS_FILE)
    renewed = credentials_module.certificate_in(staging / credentials_module.IDENTITY_FILE)
    monkeypatch.setattr(transport, "now", lambda: renewed.not_valid_after_utc + timedelta(days=1))

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    assert str(refused.value).startswith(str(where / credentials_module.DETAILS_FILE))
    assert str(staging) not in str(refused.value)


def test_a_renewing_directory_that_cannot_be_looked_at_leaves_what_failed_as_it_came(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Refused a look at the directory beside an identity that will not open, as Windows refuses a
    # directory whose permissions deny this account: what would not open is raised as it came,
    # rather than replaced by the error of that look, or led by a renewal to finish named without
    # it.
    where, staging, _ = killed_writing(paired, credentials_module.GATE_KEY_FILE)
    looking = Path.lstat

    def lstat(self: Path) -> os.stat_result:
        if self == staging:
            raise PermissionError(13, "access is denied", str(self))
        return looking(self)

    monkeypatch.setattr(Path, "lstat", lstat)

    with pytest.raises(StorageError) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT)

    message = str(refused.value)
    assert message.startswith(f"{where / credentials_module.GATE_KEY_FILE} holds 16 bytes")
    assert str(staging) not in message


def test_a_refusal_a_key_password_callable_raises_comes_out_as_raised_beside_a_stopped_renewal(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate
) -> None:
    # A program's own subclass of `StorageError`, raised by its password callable to decline.
    # Asked before `gate.key` is read, so the `gate.key` a crash cut short is not reached, and led
    # with the renewal to finish, it would come out as this library's `StorageError` instead, and
    # the program would no longer catch what it raised.
    class Declined(StorageError):
        pass

    def declining() -> str:
        raise Declined("the person at the keyboard declined")

    password = "an invented password"
    stored = credentials_module.save(
        tmp_path / "profiles" / "default", gate.port, bundle, key_password=password
    )
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT, key_password=password)
    where, staging, _ = killed_writing(client, credentials_module.GATE_KEY_FILE)

    with pytest.raises(Declined) as refused:
        GateClient.open(where, connection_timeout=PEER_TIMEOUT, key_password=declining)

    assert type(refused.value) is Declined
    assert str(refused.value) == "the person at the keyboard declined"
    assert str(staging) not in str(refused.value)


@pytest.mark.parametrize("name", credentials_module.FILES)
def test_identity_names_the_renewal_a_crash_stopped_while_it_wrote_the_identity_over(
    paired: GateClient, renewing: Gate, capsys: pytest.CaptureFixture[str], name: str
) -> None:
    # What is run to find out which side a problem is on, and it reads the stored files without
    # opening a client, so the renewal to finish is named there as opening names it, whichever of
    # the four files the crash cut short.
    where, staging, retired = killed_writing(paired, name)

    assert cli.main(["identity", "--directory", str(where)]) == cli.FAILED

    printed = capsys.readouterr().err
    assert printed.startswith(f"StorageError: {staging} holds a renewed identity")
    assert f"copy the four files in {staging} over the files in {where}" in printed
    assert f"whole in {retired}: leave it there" in printed
    assert f". Until then {where} does not open: {where / name} " in printed


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_an_identity_whose_directory_will_not_flush_after_its_four_files_is_in_place(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    corrected: bool,
) -> None:
    # Four names that were there already, each file written over and flushed: a directory that
    # would not flush after them leaves the renewed identity in place. Written back over it, the
    # old identity undid a renewal that had landed.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    flush_refused(monkeypatch, where)

    renewal = paired.renew()

    assert renewal.retired is None
    assert api.load(where).expires == "2127-01-02T03:04:05Z"
    assert api.load(where).client_key == sent
    assert paired.credentials.expires == "2127-01-02T03:04:05Z"
    assert not where.with_name("default.renewing").exists()
    assert not where.with_name("default.retired").exists()
    assert [method for method, _ in gate.requests] == ["POST", "DELETE"]


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_an_interruption_once_the_renewed_identity_is_in_place_leaves_this_client_it(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    renewed_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    corrected: bool,
) -> None:
    # Ctrl+C at the flush after the four files leaves the renewed identity in place. Carrying on
    # as the identity it renewed from, a second renewal in the same process gave up the
    # certificate it then presented, or under a corrected key took the copy beside it for another
    # client's.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    retired = where.with_name("default.retired")
    flush_refused(monkeypatch, where, KeyboardInterrupt())

    with pytest.raises(KeyboardInterrupt):
        paired.renew()

    assert paired.credentials.expires == "2127-01-02T03:04:05Z"
    assert paired.credentials.client_key == sent
    assert api.load(retired).expires == "2126-08-15T09:00:00Z", "not given up yet"

    assert paired.renew().retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests] == ["POST", "GET", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(client_certificate), "the old certificate, given up"
    assert renewing.seen[3][2] == der(renewed_certificate), "renewed as the renewed identity"


def test_an_identity_written_back_whose_directory_will_not_flush_is_back_in_place(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Judged by what the directory holds: the write back failed only at its flush, so the old
    # identity is whole in its own directory, and the message names it there rather than calling
    # the directory part of each.
    where = paired.credentials.directory
    failing(monkeypatch, where, 1, OSError("disk full"))
    flush_refused(monkeypatch, where)

    with pytest.raises(StorageError, match=f"back in {re.escape(str(where))}"):
        paired.renew()

    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(where.with_name("default.renewing")).expires == "2127-01-02T03:04:05Z"
    assert api.load(where.with_name("default.retired")).expires == "2126-08-15T09:00:00Z"


def test_an_interruption_while_the_identity_is_written_over_puts_it_back(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    where = paired.credentials.directory
    failing(monkeypatch, where, 1, KeyboardInterrupt())

    with pytest.raises(KeyboardInterrupt):
        paired.renew()

    assert api.load(where).expires == "2126-08-15T09:00:00Z"
    assert api.load(where.with_name("default.renewing")).expires == "2127-01-02T03:04:05Z"
    assert api.load(where.with_name("default.retired")).expires == "2126-08-15T09:00:00Z"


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


@pytest.mark.parametrize(
    ("beside", "kind"),
    [
        ("default.renewing", "a copy of the identity in place"),
        ("default.renewing", "expired"),
        ("default.renewing", "refused"),
        ("default.retired", "a copy of the identity in place"),
        ("default.retired", "expired"),
    ],
)
def test_a_key_nothing_can_use_is_forgotten_though_the_renewal_is_refused(
    gate: FakeGate,
    authority: Authority,
    paired: GateClient,
    renewing: Gate,
    bundle: dict[str, Any],
    renewed_certificate: Issued,
    beside: str,
    kind: str,
) -> None:
    # A renewal that succeeds clears both directories in any case, so only a renewal that fails
    # shows that the key went before the operator was asked.
    left = {"expired": expired(authority, bundle), "refused": renewing.renewed}.get(kind, bundle)
    if kind == "refused":
        renewing.refused.add(der(renewed_certificate))
    kept = paired.credentials.directory.with_name(beside)
    credentials_module.save(kept, gate.port, left)
    renewing.renewal = (403, json.dumps({"error": "refused"}))

    with pytest.raises(RenewalRefused):
        paired.renew()

    assert not kept.exists()


@pytest.mark.parametrize("held", credentials_module.FILES)
def test_a_staging_copy_that_could_not_all_be_taken_away_is_written_over_by_the_next_renewal(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    renewed_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
    held: str,
) -> None:
    # A file of the copy held open once the renewed identity is in place, by an antivirus scanner
    # on Windows. Taken away with `client.json` last, what was left read as a renewed identity the
    # gate admits: the next renewal refused to start, offering among its steps to give up the
    # identity in place, and `revoke --directory` on the copy could not open it. An `identity.pem`
    # left alone holds the certificate this client presents, and is forgotten; any other file
    # holds no certificate, and is written over.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    held_open(monkeypatch, staging / held)

    renewal = paired.renew()
    assert renewal.retired is None
    assert [path.name for path in staging.iterdir()] == [held], "the file held open, alone"

    renewal = paired.renew()

    assert renewal.retired is None
    assert not staging.exists()
    assert [method for method, _ in gate.requests] == ["POST", "DELETE", "POST", "DELETE"]
    assert renewing.seen[2][2] == der(renewed_certificate), "renewed as the renewed identity"


def test_a_staging_copy_without_its_certificate_is_written_over_by_a_renewal(
    gate: FakeGate, paired: GateClient, renewing: Gate, bundle: dict[str, Any]
) -> None:
    # What an earlier release left of a copy it could not take away whole, since it stopped at the
    # first file held open and took `client.json` last. The certificate's key went with it, so
    # nothing is there to keep: taken for a renewed identity the gate admits, it stopped every
    # renewal, and the steps offered began with giving up the identity in place.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    credentials_module.save(staging, gate.port, bundle)
    (staging / credentials_module.IDENTITY_FILE).unlink()

    renewal = paired.renew()

    assert renewal.retired is None
    assert not staging.exists()
    assert [method for method, _ in gate.requests] == ["POST", "DELETE"]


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
    # Planted by whoever can write the parent. Followed, a link at `.renewing` would have the
    # renewed identity written over another of this user's, and a link at `.retired` would have
    # that other identity revoked and its files removed; a link naming nothing passed the old check
    # and spent the renewal before the swap failed.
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
    # It is admitted and its key is the only key of its certificate: writing over it would ask the
    # operator to approve the same program again and leave a record nobody holds the key to.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    credentials_module.save(staging, gate.port, renewing.renewed)

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        paired.renew()

    message = str(refused.value)
    assert ", and the gate admits it. Finish that renewal" in message
    assert f"pykeepassgate revoke --directory {staging}" in message
    assert gate.requests == [("GET", "/gate/whoami")]
    assert renewing.seen[-1][2] == der(renewed_certificate), "the renewed identity, asked about"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z", "left exactly as it was"
    assert api.load(where).expires == "2126-08-15T09:00:00Z"


def test_a_renewal_stopped_before_the_copy_has_the_old_certificate_given_up_first(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Under the key stored the renewed identity is stored first: stopped before the copy, nothing
    # is left for a later renewal to give up, and a person putting the renewed identity in place
    # by hand left the old certificate admitted with nobody holding its key.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    failing(monkeypatch, where.with_name("default.retired"), 1, KeyboardInterrupt())

    with pytest.raises(KeyboardInterrupt):
        paired.renew()

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        paired.renew()

    message = str(refused.value)
    old, renewed = paired.credentials, api.load(staging).admission_key
    assert message.endswith(finished_without_a_copy(where, staging, old.admission_key, renewed))


def test_another_clients_identity_where_the_copy_goes_is_not_named_as_the_copy(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # Only a copy under the renewed identity's key is the copy a renewal left: an identity of
    # another client's there is not to be left for a later renewal to give up.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    credentials_module.save(staging, gate.port, renewing.renewed)
    credentials_module.save(retired, gate.port, {**renewing.renewed, "clientKey": "e3" * 32})

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        paired.renew()

    message = str(refused.value)
    assert f"whole in {retired}" not in message
    assert "since no copy of its identity is kept for a later renewal to give up" in message
    assert gate.requests == [("GET", "/gate/whoami")]


@pytest.mark.parametrize("purpose", ["renewing", "retired"])
def test_another_clients_identity_beside_this_one_stops_a_renewal_untouched(
    gate: FakeGate, paired: GateClient, renewing: Gate, purpose: str
) -> None:
    # Paired there with a directory naming that path: taken for this client's own, an identity
    # at `.retired` was revoked on the gate and its files removed, and an identity at `.renewing`
    # turned every renewal of this client away with advice to copy it over this client's files.
    where = paired.credentials.directory
    beside = where.with_name(f"default.{purpose}")
    other = credentials_module.save(beside, gate.port, {**renewing.renewed, "clientKey": "e3" * 32})
    assert other.client_key != paired.credentials.client_key
    held = {name: (beside / name).read_bytes() for name in credentials_module.FILES}

    with pytest.raises(StorageError, match="another client's identity") as refused:
        paired.renew()

    assert str(beside) in str(refused.value)
    assert other.client_key in str(refused.value)
    assert gate.requests == []
    assert {name: (beside / name).read_bytes() for name in credentials_module.FILES} == held
    assert api.load(where).expires == "2126-08-15T09:00:00Z"


@pytest.mark.parametrize("purpose", ["renewing", "retired"])
@pytest.mark.parametrize("trusted", ["another", "this and another after it", "nothing that reads"])
def test_an_identity_beside_this_one_under_another_authority_stops_a_renewal_untouched(
    tmp_path: Path,
    gate: FakeGate,
    authority: Authority,
    paired: GateClient,
    renewing: Gate,
    purpose: str,
    trusted: str,
) -> None:
    # Under this client's own key, which is no proof of whose it is: anybody can write a key into
    # a `client.json`. A renewal never changes the authority, since the gate hands over the
    # authority it serves, so an identity trusting another was never this client's, and taken
    # for it, it would be presented to that authority's gate and revoked there, or copied over
    # this client's files on the refusal's advice.
    other = Authority(tmp_path / "other")
    issued = other.issue("agent-invented", x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH, "other.pem")
    where = paired.credentials.directory
    beside = where.with_name(f"default.{purpose}")
    credentials_module.save(
        beside,
        gate.port,
        bundle_for(
            other, issued, "2127-01-02T03:04:05Z", client_key=paired.credentials.client_key
        ),
    )
    # Compared as the certificates the file holds: a second written after this authority's is
    # another authority too, and a file holding none that reads trusts nothing to compare.
    ours, theirs = (
        each.certificate.public_bytes(serialization.Encoding.PEM) for each in (authority, other)
    )
    anchor = beside / credentials_module.AUTHORITY_FILE
    if trusted == "this and another after it":
        anchor.write_bytes(ours + theirs)
    elif trusted == "nothing that reads":
        anchor.write_bytes(b"not a certificate\n")
    held = {name: (beside / name).read_bytes() for name in credentials_module.FILES}

    # An `authority.pem` that does not read tells nothing, as a crash leaves it, and leaves an
    # identity nothing can present.
    refusal = (
        "whose certificate reads and which this client cannot open"
        if trusted == "nothing that reads"
        else "trusting an authority other than"
    )
    with pytest.raises(StorageError, match=refusal) as refused:
        paired.renew()

    assert str(beside) in str(refused.value)
    assert gate.requests == []
    assert {name: (beside / name).read_bytes() for name in credentials_module.FILES} == held
    assert api.load(where).expires == "2126-08-15T09:00:00Z"


def test_a_key_the_answer_corrects_is_carried_by_the_identity_kept_for_giving_up(
    gate: FakeGate, paired: GateClient, renewing: Gate, client_certificate: Issued
) -> None:
    # Kept under the key stored before, the old identity was taken for another client's by the
    # next renewal, whose advice to move it away left a certificate admitted with nothing to give
    # it up. Under the answer's key, as every identity this client keeps from the answer on, the
    # next renewal presents it and gives it up as it gives up any other.
    sent = "d2" * 32
    assert sent != paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    retired = paired.credentials.directory.with_name("default.retired")

    first = paired.renew()

    assert first.retired == retired
    assert api.load(retired).client_key == sent, "the copy of the old identity carries it"
    assert api.load(retired).expires == "2126-08-15T09:00:00Z", "and is the old identity"
    assert api.load(paired.credentials.directory).client_key == sent
    asked = len(gate.requests)
    renewing.revocation = (200, json.dumps({"ok": True}))

    second = paired.renew()

    assert second.retired is None
    assert not retired.exists()
    assert gate.requests[asked:] == [
        ("GET", "/gate/whoami"),
        ("DELETE", "/gate/certificate"),
        ("POST", "/gate/renew"),
        ("DELETE", "/gate/certificate"),
    ]
    assert renewing.seen[-3][2] == der(client_certificate), "the kept certificate, presented"


def test_a_renewal_stopped_under_a_corrected_key_is_still_the_renewal_to_finish(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Stopped once the copy and the renewed identity are stored and before the identity in place
    # is written over, which is what a power loss there leaves: the renewed identity under the
    # answer's key beside an identity still under the key stored before. Taken for another
    # client's, the advice was to move it away, which strands a certificate the gate admits; the
    # copy of the old identity under the answer's key is what marks it as this client's.
    sent = "d2" * 32
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    failing(monkeypatch, where, 2, KeyboardInterrupt())

    with pytest.raises(KeyboardInterrupt):
        paired.renew()

    assert api.load(where).client_key == paired.credentials.client_key, "nothing written over"
    assert api.load(staging).client_key == sent
    assert api.load(retired).client_key == sent

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        paired.renew()

    assert f"pykeepassgate revoke --directory {staging}" in str(refused.value)
    assert gate.requests == [("POST", "/gate/renew"), ("GET", "/gate/whoami")], (
        "the second asked about the renewed identity alone"
    )

    # Finished as the refusal advises, the renewal after it gives the old certificate up.
    for name in credentials_module.FILES:
        (where / name).write_bytes((staging / name).read_bytes())
    credentials_module.forget(staging)
    finished = GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)

    assert finished.renew().retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[2:]] == ["GET", "DELETE", "POST", "DELETE"]


def test_an_identity_neither_written_over_nor_back_is_named_under_the_key_stored_before(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Under a corrected key the old identity written back carries the answer's key, so a
    # directory that neither write changed is not what the write back would have left, and was
    # called part of each, with no word of the identity whole in it.
    sent = "d2" * 32
    stored = paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    failing(monkeypatch, where, 2, OSError("disk full"))

    with pytest.raises(StorageError, match="could not be put in place") as refused:
        paired.renew()

    message = str(refused.value)
    assert f"still in {where}, under the key stored before, and still admitted" in message
    assert "part of each" not in message
    assert f"or give the renewed identity up with `pykeepassgate revoke --directory {staging}`" in (
        message
    )
    assert f"whole in {retired}: leave it there" in message
    assert api.load(where).client_key == stored
    assert api.load(retired).client_key == sent, "the copy that marks the renewed identity, kept"
    assert paired.credentials.client_key == stored, "the identity in place carries it"

    with pytest.raises(StorageError, match="Finish that renewal") as refused:
        paired.renew()

    assert f"or give the renewed identity up with `pykeepassgate revoke --directory {staging}`" in (
        str(refused.value)
    )
    assert gate.requests == [("POST", "/gate/renew"), ("GET", "/gate/whoami")], (
        "the second asked about the renewed identity alone"
    )


def flush_refused(
    monkeypatch: pytest.MonkeyPatch, directory: Path, raised: BaseException | None = None
) -> None:
    """Make flushing `directory` refuse once, after a write has put its four files there.

    The flush before it, while the directory is prepared, goes through.

    With the `StorageError` a refusal to flush raises, or with `raised` where it is given.
    """
    flush = credentials_module._flush
    asked: list[Path] = []

    def refusing(where: Path) -> None:
        asked.append(where)
        if where == directory and asked.count(where) == 2:
            if raised is not None:
                raise raised
            raise StorageError(f"{where} could not be flushed to the disk: input/output error")
        flush(where)

    monkeypatch.setattr(credentials_module, "_flush", refusing)


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_a_renewed_identity_whose_directory_will_not_flush_is_the_renewal_to_finish(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    corrected: bool,
) -> None:
    # Its four files are written before the directory is flushed, so a refusal to flush leaves it
    # whole in staging, and the gate admits it. When that refusal was taken for a write that did
    # not happen, staging stayed whole while the copy that marks it as this client's under a
    # corrected key was taken away, and the next renewal took it for another client's, to be moved
    # away.
    sent = "d2" * 32 if corrected else paired.credentials.client_key
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    flush_refused(monkeypatch, staging)

    with pytest.raises(StorageError, match=f"whole in {re.escape(str(staging))}") as refused:
        paired.renew()

    assert api.load(staging).client_key == sent
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"
    assert api.load(where).expires == "2126-08-15T09:00:00Z", "nothing written over"
    named = f"A copy of the identity it renewed from is whole in {retired}: leave it there"
    if corrected:
        assert api.load(retired).client_key == sent, "the copy that marks it, kept"
        assert named in str(refused.value)
    else:
        assert not retired.exists(), "nothing copied, since the key in place ties the two"
        assert named not in str(refused.value)

    with pytest.raises(StorageError, match="Finish that renewal"):
        paired.renew()

    assert gate.requests == [("POST", "/gate/renew"), ("GET", "/gate/whoami")], (
        "the second asked about the renewed identity alone"
    )


def test_a_copy_whose_directory_will_not_flush_marks_the_renewed_identity_as_this_client_s(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # The copy's four files are written before its directory is flushed, so a refusal to flush
    # leaves it whole under the answer's key, and the renewed identity is stored under that key
    # beside it. Stored under the key in place instead, the identity finished by hand carried a
    # key the copy did not, and the next renewal took the copy for another client's, leaving the
    # old certificate admitted with nothing to give it up.
    sent = "d2" * 32
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    flush_refused(monkeypatch, retired)

    with pytest.raises(StorageError, match=f"whole in {re.escape(str(staging))}") as refused:
        paired.renew()

    assert f"whole in {retired}: leave it there" in str(refused.value)
    assert api.load(staging).client_key == sent
    assert api.load(retired).client_key == sent
    assert api.load(retired).expires == "2126-08-15T09:00:00Z", "the old identity"

    # Finished as the refusal advises, the renewal after it gives the old certificate up.
    for name in credentials_module.FILES:
        (where / name).write_bytes((staging / name).read_bytes())
    credentials_module.forget(staging)
    finished = GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)

    assert finished.renew().retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]


def test_a_copy_whose_directory_will_not_flush_is_named_and_given_up_once_finished(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Under the key stored the renewed identity goes first, and the copy after it: a copy whose
    # directory will not flush is whole all the same, and named, so that a person finishing the
    # renewal leaves it where the next renewal gives the old certificate up.
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    retired = where.with_name("default.retired")
    flush_refused(monkeypatch, retired)

    with pytest.raises(StorageError, match=f"whole in {re.escape(str(staging))}") as refused:
        paired.renew()

    assert f"whole in {retired}: leave it there" in str(refused.value)
    assert api.load(retired).expires == "2126-08-15T09:00:00Z", "the old identity"
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"

    for name in credentials_module.FILES:
        (where / name).write_bytes((staging / name).read_bytes())
    credentials_module.forget(staging)
    finished = GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)

    assert finished.renew().retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests[1:]] == ["GET", "DELETE", "POST", "DELETE"]


def test_a_copy_that_cannot_be_made_stores_the_renewed_identity_under_the_key_in_place(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # With no copy to show whose it is, a renewed identity under the answer's key would be taken
    # for another client's by the next renewal. Under the key the identity in place carries, it
    # is the renewal to finish, and the renewal after that corrects the key again.
    sent = "d2" * 32
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = paired.credentials.directory
    staging = where.with_name("default.renewing")
    failing(monkeypatch, where.with_name("default.retired"), 1, OSError("disk full"))

    with pytest.raises(StorageError, match="could not be put in place"):
        paired.renew()

    assert api.load(staging).client_key == paired.credentials.client_key
    assert api.load(staging).expires == "2127-01-02T03:04:05Z"
    with pytest.raises(StorageError, match="Finish that renewal"):
        paired.renew()


@pytest.mark.parametrize("corrected", [False, True], ids=["kept", "corrected"])
def test_renew_prints_the_client_key_only_when_the_answer_corrected_it(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    renewed_certificate: Issued,
    capsys: pytest.CaptureFixture[str],
    corrected: bool,
) -> None:
    # A key that stayed is the key `pair` printed. A key the answer corrected is not, so it is
    # printed on a line of its own, above the admission key and lined up with it.
    sent = "d2" * 32 if corrected else bundle["clientKey"]
    renewing.renewal = (200, json.dumps({**renewing.renewed, "clientKey": sent}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    assert cli.main(["renew", "--directory", str(where)]) == 0

    lines = capsys.readouterr().out.splitlines()
    renewed = hashlib.sha256(der(renewed_certificate)).hexdigest()
    keys = [line for line in lines if line.startswith("client key")]
    assert keys == ([f"client key:    {sent}"] if corrected else [])
    if corrected:
        assert lines.index(keys[0]) + 1 == lines.index(f"admission key: {renewed}")


def test_a_kept_identity_under_a_password_is_opened_with_the_one_this_client_was_given(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # This client's own key is not encrypted, so it never asked for a password, and the kept
    # identity beside it was opened with none: refused for having none, and reported as an
    # identity the gate still admits though the gate was asked nothing. A hand edit, not a crash:
    # a renewal copies the identity in place out byte for byte, so its copy is encrypted only
    # where this client's own key is.
    retired = paired.credentials.directory.with_name("default.retired")
    credentials_module.save(
        retired, gate.port, renewing.renewed, key_password="an invented password"
    )
    client = GateClient(
        paired.credentials, connection_timeout=PEER_TIMEOUT, key_password="an invented password"
    )

    client.renew()

    assert [method for method, _ in gate.requests][:2] == ["GET", "DELETE"], "given up first"
    assert not retired.exists()


def test_a_kept_identity_that_will_not_load_is_not_called_admitted(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # A certificate and its key beside a `gate.key` cut short, which nothing can name a connection
    # with: refused before anything is dialed, so nothing was asked. A file holding no certificate
    # holds nothing to present at all, and is written over, as the tests below have it. The
    # operator was sent to revoke it on the clients page, where Revoke and the X revoke the client
    # with every certificate it holds, the certificate in place among them: the certificate is
    # named by its admission key, with the command that takes it away alone. Damage, not a crash:
    # the four files are written in order, each flushed before the next, so no crash leaves a
    # whole `client.json` beside a `gate.key` cut short.
    retired = paired.credentials.directory.with_name("default.retired")
    kept = credentials_module.save(retired, gate.port, renewing.renewed)
    key = retired / credentials_module.GATE_KEY_FILE
    key.write_bytes(key.read_bytes()[:16])

    with pytest.raises(StorageError, match="so nothing can present it to ask the gate") as refused:
        paired.renew()

    message = str(refused.value)
    assert "still admits" not in message
    assert "revoke it on" not in message
    assert (
        "have the operator take that certificate away where the clients page still lists it, "
        f"and then remove {retired}, which lets the renewal go on"
    ) in message
    assert message.endswith(unusable_ending(retired, kept.admission_key))
    assert gate.requests == []


class Declining(StorageError):
    """A program's own refusal, which its `key_password` callable raises to decline."""


def declining() -> str:
    """A `key_password` callable that declines."""
    raise Declining("the person at the keyboard declined")


@pytest.mark.parametrize("given", ["no password", "another password", "a callable's refusal"])
def test_a_kept_key_a_password_does_not_open_is_refused_as_it_came(
    gate: FakeGate, paired: GateClient, renewing: Gate, given: str
) -> None:
    # No password, or a password that does not open the key, is no damage, and nothing tells it from
    # damage inside the encryption: named as a certificate nothing can present, the operator was
    # sent to take away a certificate whose key may be whole. What building the client raised
    # comes out as it came, a program's own refusal among it, with nothing asked and nothing there
    # touched. A hand edit, as the test above has it.
    retired = paired.credentials.directory.with_name("default.retired")
    credentials_module.save(
        retired, gate.port, renewing.renewed, key_password="an invented password"
    )
    before = {each: (retired / each).read_bytes() for each in credentials_module.FILES}
    passwords: dict[str, transport.KeyPassword | None] = {
        "no password": None,
        "another password": "not that password",
        "a callable's refusal": declining,
    }
    client = GateClient(
        paired.credentials, connection_timeout=PEER_TIMEOUT, key_password=passwords[given]
    )

    with pytest.raises(StorageError) as refused:
        client.renew()

    expected = {
        "no password": "holds an encrypted key, and no key_password was given to open it",
        "another password": "holds an encrypted key that the key_password given does not open",
        "a callable's refusal": "the person at the keyboard declined",
    }
    assert expected[given] in str(refused.value)
    assert "nothing can present it" not in str(refused.value)
    assert (type(refused.value) is Declining) == (given == "a callable's refusal")
    assert gate.requests == []
    assert {each: (retired / each).read_bytes() for each in credentials_module.FILES} == before


def test_an_identity_left_alone_by_a_removal_names_what_was_given_up(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    client_certificate: Issued,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # Given up, the copy is taken away, and `identity.pem` held open stays alone: a certificate
    # and its key, with nothing naming whose. Nothing tells it from the only key of a certificate
    # the gate admits, so the next renewal names it rather than write over it, and what it then
    # names fits a certificate given up already: removing the directory is all there is to do.
    retired = paired.credentials.directory.with_name("default.retired")
    held_open(monkeypatch, retired / credentials_module.IDENTITY_FILE)

    renewal = paired.renew()
    assert renewal.retired == retired
    assert [path.name for path in retired.iterdir()] == [credentials_module.IDENTITY_FILE]
    asked = len(gate.requests)

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert message.startswith(
        f"{retired} holds the identity an earlier renewal renewed from, CN=agent-invented, whose "
        "certificate reads and whose key stands alone, with no file beside it, as a removal that "
        "could not take `identity.pem` away leaves an identity given up, so nothing can present it"
    )
    old = hashlib.sha256(der(client_certificate)).hexdigest()
    assert message.endswith(unusable_ending(retired, old))
    assert len(gate.requests) == asked, "nothing asked"

    credentials_module.forget(retired)

    renewal = paired.renew()
    assert renewal.retired is None


@pytest.mark.parametrize("held", credentials_module.FILES[1:])
def test_a_kept_identity_without_its_certificate_is_written_over_by_a_renewal(
    gate: FakeGate, paired: GateClient, renewing: Gate, held: str
) -> None:
    # What a removal that took `client.json` last left of a kept identity given up already, where a
    # file of it was held open: no certificate, so nothing to present, and the renewal refused to
    # start, sending the operator after a certificate taken away already, or, without the
    # authority, calling it another client's identity.
    where = paired.credentials.directory
    retired = where.with_name("default.retired")
    credentials_module.save(retired, gate.port, renewing.renewed)
    for name in credentials_module.FILES[: credentials_module.FILES.index(held)]:
        (retired / name).unlink()

    renewal = paired.renew()

    assert renewal.retired is None
    assert not retired.exists()
    assert [method for method, _ in gate.requests] == ["POST", "DELETE"]


@pytest.mark.parametrize("password", [None, "an invented password"], ids=["plain", "encrypted"])
@pytest.mark.parametrize("left", ["key cut short", "whole but for its details"])
def test_a_renewed_certificate_nothing_can_present_stops_a_renewal_until_it_is_removed(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    renewed_certificate: Issued,
    password: str | None,
    left: str,
) -> None:
    # A crash while a renewal stored its answer leaves the certificate with part of its key and
    # the other three files as they were opened, empty, or with the whole of it before
    # `client.json` is written: the only key of a certificate the gate admits may be there, and
    # nothing can present it to ask. Taken for what a renewal that stopped before its answer
    # leaves, it was written over by the next renewal, with nothing left to name the certificate.
    # Refused with nothing asked, as a copy in `.retired` is, and named for the operator to take
    # away alone; removing the directory lets the renewal go on. The key is read up to its end and
    # not opened, so an encrypted key needs no password for that.
    staging = paired.credentials.directory.with_name("default.renewing")
    kept = credentials_module.save(staging, gate.port, renewing.renewed, key_password=password)
    if left == "key cut short":
        held = kept.identity.read_bytes()
        kept.identity.write_bytes(held[: len(held) - 40])
        for name in credentials_module.FILES[1:]:
            (staging / name).write_bytes(b"")
        lacking = "whose key is not there whole"
    else:
        (staging / credentials_module.DETAILS_FILE).write_bytes(b"")
        lacking = (
            "beside files that do not load as an identity, as a write or a removal stopped part "
            "way leaves them"
        )
    before = {each: (staging / each).read_bytes() for each in credentials_module.FILES}
    expiry = renewed_certificate.certificate.not_valid_after_utc

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert message.startswith(
        f"{staging} holds a renewed identity an earlier renewal was given and left there, "
        f"CN=agent-invented, whose certificate reads and {lacking}, so nothing can present it"
    )
    assert f"the gate may admit it until it expires at {expiry:%Y-%m-%dT%H:%M:%SZ}" in message
    assert f"and then remove {staging}, which lets the renewal go on. " in message
    assert message.endswith(unusable_ending(staging, kept.admission_key, OWN_ROW))
    assert gate.requests == []
    assert {each: (staging / each).read_bytes() for each in credentials_module.FILES} == before

    credentials_module.forget(staging)

    renewal = paired.renew()
    assert renewal.retired is None
    assert [method for method, _ in gate.requests] == ["POST", "DELETE"]


def test_a_renewed_identity_the_gate_refuses_is_forgotten_and_the_renewal_goes_on(
    gate: FakeGate, paired: GateClient, renewing: Gate, renewed_certificate: Issued
) -> None:
    # Given up since, by `revoke --directory`, by the operator, or by a renewal of another process:
    # the gate is asked before anything is stated about it, and an identity it refuses holds nothing
    # worth keeping. Taken at its word, the renewal refused to start and advised finishing a
    # renewal whose certificate nothing admits.
    staging = paired.credentials.directory.with_name("default.renewing")
    credentials_module.save(staging, gate.port, renewing.renewed)
    renewing.refused.add(der(renewed_certificate))

    renewal = paired.renew()

    assert renewal.retired is None
    assert [method for method, _ in gate.requests] == ["GET", "POST", "DELETE"]
    assert renewing.seen[0][2] == der(renewed_certificate), "the renewed identity, asked about"
    assert api.load(paired.credentials.directory).expires == "2127-01-02T03:04:05Z"
    assert not staging.exists()


@pytest.mark.parametrize(
    ("answer", "raised"),
    [("locked", DatabaseLocked), ("busy", GateBusy), ("unreachable", TransportError)],
)
def test_a_renewed_identity_left_is_kept_while_the_gate_answers_nothing_about_it(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    answer: str,
    raised: type[Exception],
) -> None:
    # Only the gate's refusal of it lets it go: a database locked or busy, or a gate nothing
    # reaches, answers nothing about it, and it may hold the only key of a certificate the gate
    # admits. Raised as it came, with nothing there touched.
    monkeypatch.setattr(transport, "pause", lambda delay: None)
    staging = tmp_path / "kept.renewing"
    credentials_module.save(staging, gate.port, renewing.renewed)
    before = {each: (staging / each).read_bytes() for each in credentials_module.FILES}
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)

    def refused(host: str, port: int, timeout: float) -> socket.socket:
        raise ConnectionRefusedError(111, "Connection refused")

    if answer == "unreachable":
        client = GateClient(stored, connection_timeout=PEER_TIMEOUT, dial=refused)
    else:
        renewing.asked = (503, json.dumps({"error": answer}))
        client = GateClient(
            stored,
            connection_timeout=PEER_TIMEOUT,
            retry_busy_timeout=0.0,
            retry_locked_timeout=0.0,
        )

    with pytest.raises(raised):
        client.renew()

    asked = [] if answer == "unreachable" else ["/gate/whoami"]
    assert [path for path, _, _ in renewing.seen] == asked
    assert {each: (staging / each).read_bytes() for each in credentials_module.FILES} == before
    assert not (tmp_path / "kept.retired").exists()


#: Where the certificate a renewal renewed from usually is among its client's rows.
EARLIER_ROW = "a row of this client reading earlier certificate"

#: Where the certificate a renewal issued usually is among its client's rows.
OWN_ROW = "this client's own row, the first of its rows, which carries the X"


def found_by(key: str, row: str) -> str:
    """How a refusal names a certificate on the clients page: by its admission key alone.

    The tooltip of its row shows the key whole and the first line of its menu begins with its
    start, and which row it is follows from the gate's clock, so `row` is what it usually is. No
    client key, since the key a renewal stored is not always the key of the gate's record.
    """
    return (
        f"the certificate with the admission key {key} on the KPG tab's clients page: the tooltip "
        f"of its row shows that key, the first line of its menu begins with Certificate "
        f"{key[:8]}, and it is usually {row}"
    )


#: What takes a single certificate of a client away, and what takes the client's every certificate.
TAKE_AWAY = (
    "Take certificate away, in the menu of a row, takes the certificate of that row away alone, "
    "where Revoke and the X revoke the client, with every certificate it holds"
)


def test_what_a_refusal_names_on_the_clients_page_is_what_the_page_shows() -> None:
    # Held to the plugin's source, since a refusal sends the operator to a row of that page by
    # what it shows: the start of an admission key in the first line of a row's menu, the
    # caption of an earlier certificate's row and the menu's command that takes a certificate away
    # alone. And by what each command does: Revoke and the X take the whole client, the client's
    # own row offers Take certificate away as every row holding a certificate does, and the first
    # row is the client's own, which carries the X.
    #
    # Skipped only where these tests are not in the repository, as test_errors.py skips.
    page = REPOSITORY / "src" / "KeePassGate" / "Ui" / "ClientList.cs"
    if not (REPOSITORY / "pyproject.toml").exists():  # pragma: no cover, only outside it
        pytest.skip(f"no repository at {REPOSITORY}, so no clients page to hold the refusals to")
    if not page.exists():
        pytest.fail(f"no clients page at {page} to hold the refusals to")
    source = page.read_text("utf-8")

    shortened = re.search(r"internal const int ShortKeyLength = (\d+);", source)
    assert shortened is not None
    assert int(shortened.group(1)) == client_module._MENU_KEY_LENGTH
    assert 'return "Certificate " + Start(row.Record.AdmissionKey) + ", admitted "' in source
    assert 'lines.Add("Admission key " + record.AdmissionKey);' in source, "in the tooltip, whole"
    earlier = re.search(r'public const string EarlierText = "([^"]+)";', source)
    assert earlier is not None
    assert client_module._EARLIER_ROW.endswith(f"reading {earlier.group(1)}")
    taking = re.search(r'public const string TakeAwayText = "([^"]+)";', source)
    assert taking is not None
    assert client_module._TAKE_AWAY.startswith(taking.group(1).replace("&", ""))

    tip = re.search(r'RevokeTip =\s*Tooltips\.Wrapped\("([^"]+)"\);', source)
    assert tip is not None
    assert tip.group(1).startswith("Revokes this client, with every certificate it holds")
    assert client_module._TAKE_AWAY.endswith(
        "where Revoke and the X revoke the client, with every certificate it holds"
    )
    assert "_revokeItem = new ToolStripMenuItem(RevokeText)" in source
    assert "_revokeItem.Available = listed.Revocable;" in source, "Revoke, where the X is"
    assert "_takeAwayItem.Available = listed.Certificate != null && listed.Writable;" in source, (
        "on every row holding a certificate, the client's own among them"
    )
    assert "get { return Own && ClientKey != null && Writable; }" in source, "the X, its own row's"
    assert "group[0].ClientKey, at == 0, listing.StandingOf(group[at])" in source, (
        "the client's own row is its first"
    )
    assert client_module._OWN_ROW.endswith("the first of its rows, which carries the X")


def taken_away_alone(key: str, row: str = EARLIER_ROW) -> str:
    """How a refusal names a certificate for the operator to take away: its row, and the command."""
    return f"It is {found_by(key, row)}. {TAKE_AWAY}"


def kept_alone(renewed: str) -> str:
    """How a refusal asks the operator to keep the renewed certificate: by its key.

    Where nothing here holds the certificate it renewed from, that certificate is taken away alone
    where the page still lists it, and the renewed certificate is told from it by its admission
    key, since which row it is follows from the gate's clock. The client's other rows are not
    called disposable, since a copy of the identity renewed on another machine leaves such a row.
    """
    return (
        f"Keep the renewed certificate, which is {found_by(renewed, OWN_ROW)}. Have the operator "
        "take away alone the certificate it renewed from, where the clients page still lists it, "
        f"usually {EARLIER_ROW}. A row whose certificate a program elsewhere presents, as a copy "
        "of this identity renewed on another machine leaves it, is that program's, and stays. "
        f"{TAKE_AWAY}"
    )


def unusable_ending(directory: Path, key: str, row: str = EARLIER_ROW) -> str:
    """How a refusal over a certificate nothing can present ends: given up already, or listed.

    A removal stopped part way leaves what nothing can present of a certificate given up already,
    which the page lists no more, so removing the directory is then all there is to do.
    """
    return (
        f"A certificate given up already is listed no more, and removing {directory} is then all "
        f"there is to do. Where it is listed, it is {found_by(key, row)}. {TAKE_AWAY}"
    )


@pytest.mark.parametrize("password", [None, "an invented password"], ids=["plain", "encrypted"])
def test_a_kept_certificate_whose_key_is_cut_short_stops_a_renewal_until_it_is_removed(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    renewed_certificate: Issued,
    password: str | None,
) -> None:
    # Nothing can present it to give it up, and the gate may admit it until it expires, so a
    # renewal writing over it would leave a certificate admitted with nothing left to name it.
    # Refused with nothing asked, and named for the operator to take away alone; removing the
    # copy lets the renewal go on. Damage, not a crash: a copy is cut short only while it is
    # made, of the identity this client presents, which is forgotten unasked, and its other three
    # files are then empty.
    retired = paired.credentials.directory.with_name("default.retired")
    kept = credentials_module.save(retired, gate.port, renewing.renewed, key_password=password)
    held = kept.identity.read_bytes()
    kept.identity.write_bytes(held[: len(held) - 40])
    before = {each: (retired / each).read_bytes() for each in credentials_module.FILES}

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert message.startswith(
        f"{retired} holds the identity an earlier renewal renewed from, CN=agent-invented, whose "
        "certificate reads and whose key is not there whole, so nothing can present it"
    )
    expiry = renewed_certificate.certificate.not_valid_after_utc
    assert f"the gate may admit it until it expires at {expiry:%Y-%m-%dT%H:%M:%SZ}" in message
    assert "Nothing was asked of the gate and nothing there was touched" in message
    assert f"and then remove {retired}, which lets the renewal go on. " in message
    assert message.endswith(unusable_ending(retired, kept.admission_key))
    assert gate.requests == []
    assert {each: (retired / each).read_bytes() for each in credentials_module.FILES} == before

    credentials_module.forget(retired)

    renewal = paired.renew()
    assert renewal.retired is None
    assert [method for method, _ in gate.requests] == ["POST", "DELETE"]


def test_a_kept_certificate_without_its_key_beside_an_identity_presenting_none_is_named_to_nobody(
    gate: FakeGate, paired: GateClient, renewing: Gate, bundle: dict[str, Any]
) -> None:
    # Where the identity in place holds no certificate that reads, a kept certificate named for
    # the operator to take away may be this client's own, as it is here. The renewal refuses
    # before it looks beside the identity, since it copies the identity in place out to give its
    # certificate up, and names the step that goes on.
    where = paired.credentials.directory
    retired = where.with_name("default.retired")
    kept = credentials_module.save(retired, gate.port, bundle)
    held = kept.identity.read_bytes()
    kept.identity.write_bytes(held[: len(held) - 40])
    before = {each: (retired / each).read_bytes() for each in credentials_module.FILES}
    presenting = paired.credentials.admission_key
    paired.credentials.identity.unlink()

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert message == (
        f"{where} no longer holds the whole of the identity this client presents, whose "
        f"certificate has the admission key {presenting}, and a renewal "
        "copies that identity out of it, to give the certificate up by presenting the copy. "
        f"Nothing was asked of the gate and nothing there was touched: open {where} again, and "
        "renew from what it holds then"
    )
    assert gate.requests == []
    assert {each: (retired / each).read_bytes() for each in credentials_module.FILES} == before


@pytest.mark.parametrize("left", ["no certificate", "expired", "this client's own"])
def test_a_kept_identity_without_its_key_is_written_over_where_it_admits_nothing_more(
    gate: FakeGate,
    authority: Authority,
    paired: GateClient,
    renewing: Gate,
    bundle: dict[str, Any],
    left: str,
) -> None:
    # No certificate that reads names nothing the gate admits; a certificate expired past the
    # leeway is refused by the gate as a stranger, and not dialed to give it up either, once the
    # gate admits this client; and a copy of this client's own certificate leaves its key in
    # place. Each leaves nothing to take away.
    retired = paired.credentials.directory.with_name("default.retired")
    answer = {"this client's own": bundle, "expired": expired(authority, bundle)}
    kept = credentials_module.save(retired, gate.port, answer.get(left, renewing.renewed))
    held = kept.identity.read_bytes()
    if left == "no certificate":
        kept.identity.write_bytes(held[: held.index(b"-----BEGIN", 1) // 2])
    else:
        kept.identity.write_bytes(held[: len(held) - 40])

    renewal = paired.renew()

    assert renewal.retired is None
    assert not retired.exists()
    asked = ["GET"] if left == "expired" else []
    assert [method for method, _ in gate.requests] == [*asked, "POST", "DELETE"]


@pytest.mark.parametrize("beside", ["default.renewing", "default.retired"])
@pytest.mark.parametrize(
    "name", [credentials_module.IDENTITY_FILE, credentials_module.DETAILS_FILE]
)
def test_a_file_beside_this_identity_that_will_not_read_stops_a_renewal_untouched(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    beside: str,
    name: str,
) -> None:
    # Held open for a moment by another program, an antivirus scanner on Windows among them, a
    # file there read as no identity, and the renewal wrote over it: a renewed identity not yet in
    # place, or the copy of an identity still to be given up, whose key may be the only key of a
    # certificate the gate admits.
    kept = paired.credentials.directory.with_name(beside)
    credentials_module.save(kept, gate.port, renewing.renewed)
    before = {each: (kept / each).read_bytes() for each in credentials_module.FILES}
    locked = kept / name

    with monkeypatch.context() as patched:
        reads_held(patched, locked)
        with pytest.raises(StorageError) as refused:
            paired.renew()

    message = str(refused.value)
    assert message.startswith(f"{locked} will not read: ")
    assert "nothing was asked of the gate and nothing there was touched" in message
    assert gate.requests == []
    assert {each: (kept / each).read_bytes() for each in credentials_module.FILES} == before


#: A key under an algorithm nobody defined, 1.2.3.4.5.6, as PKCS#8: `cryptography` reads it to
#: its end and raises `UnsupportedAlgorithm` for it, which is no `ValueError`.
UNSUPPORTED_KEY = (
    b"-----BEGIN PRIVATE KEY-----\n"
    + base64.encodebytes(
        bytes.fromhex("3037020100300906052a03040506050004273025020101" + "0420" + "01" * 32)
    )
    + b"-----END PRIVATE KEY-----\n"
)


@pytest.mark.parametrize("beside", ["default.renewing", "default.retired"])
def test_a_key_beside_this_identity_that_this_client_cannot_read_stops_a_renewal_untouched(
    gate: FakeGate, paired: GateClient, renewing: Gate, beside: str
) -> None:
    # `UnsupportedAlgorithm` came out of the renewal, which no caller of `renew` is told to catch.
    # The key is there, whole for all this client can tell, and may be the only key of a
    # certificate the gate admits, so it refuses as a file that will not read refuses.
    kept = credentials_module.save(
        paired.credentials.directory.with_name(beside), gate.port, renewing.renewed
    )
    held = kept.identity.read_bytes()
    kept.identity.write_bytes(held[: held.index(b"-----BEGIN", 1)] + UNSUPPORTED_KEY)
    before = {each: (kept.directory / each).read_bytes() for each in credentials_module.FILES}

    with pytest.raises(StorageError) as refused:
        paired.renew()

    message = str(refused.value)
    assert message.startswith(f"{kept.identity} holds a key in a form this client cannot read")
    assert "nothing was asked of the gate and nothing there was touched" in message
    assert gate.requests == []
    assert {
        each: (kept.directory / each).read_bytes() for each in credentials_module.FILES
    } == before


def reads_held(patched: pytest.MonkeyPatch, locked: Path) -> None:
    """Refuse every read of `locked`, as Windows refuses a file another program holds open."""
    read_bytes, read_text = Path.read_bytes, Path.read_text

    def refusing(path: Path) -> None:
        if path == locked:
            raise PermissionError(13, "in use by another process", str(path))

    def reading_bytes(self: Path) -> bytes:
        refusing(self)
        return read_bytes(self)

    def reading_text(self: Path, *args: Any, **kwargs: Any) -> str:
        refusing(self)
        return read_text(self, *args, **kwargs)

    patched.setattr(Path, "read_bytes", reading_bytes)
    patched.setattr(Path, "read_text", reading_text)


@pytest.mark.parametrize("returned", [False, True], ids=["raises", "hands back no socket"])
def test_a_dial_that_fails_while_the_old_certificate_is_given_up_is_noted_on_the_renewal(
    gate: FakeGate, paired: GateClient, renewing: Gate, returned: bool
) -> None:
    # Raised, it read as a renewal that failed, though the client and the disk held the new one.
    dials: list[str] = []

    def dial(host: str, port: int, timeout: float) -> Any:
        if [path for path, _, _ in renewing.seen] != ["/gate/renew"]:
            return transport.create_connection(host, port, timeout)
        dials.append(host)
        if returned:
            return object()
        raise LookupError("the relay has gone")

    paired._dial = dial
    where = paired.credentials.directory

    renewal = paired.renew()

    assert len(dials) == 1
    assert type(renewal.stopped_by) is (TypeError if returned else LookupError)
    assert isinstance(renewal.unrevoked, TransportError)
    assert str(renewal.stopped_by) in str(renewal.unrevoked)
    assert renewal.retired == where.with_name("default.retired")
    assert api.load(renewal.retired).expires == "2126-08-15T09:00:00Z"
    assert paired.credentials.expires == "2127-01-02T03:04:05Z"


@pytest.mark.parametrize("beside", [False, True])
def test_a_file_held_open_right_after_the_write_is_named_with_the_renewal_that_landed(
    paired: GateClient, renewing: Gate, beside: bool
) -> None:
    # The refusal of the file alone read as a renewal that failed, with the old certificate still
    # admitted and nothing naming its copy.
    where = paired.credentials.directory
    retired = where.with_name("default.retired")
    locked = (retired if beside else where) / credentials_module.DETAILS_FILE
    put = client_module._put_in_place

    def held_after(*args: Any) -> None:
        put(*args)
        reads_held(patched, locked)

    with pytest.MonkeyPatch.context() as patched, pytest.raises(StorageError) as refused:
        patched.setattr(client_module, "_put_in_place", held_after)
        paired.renew()

    message = str(refused.value)
    assert message.startswith(f"the renewal is done and the renewed identity is in {where}")
    assert str(locked) in message
    assert f"is still admitted, and its identity is in {retired}" in message

    renewal = GateClient.open(where, connection_timeout=PEER_TIMEOUT).renew()
    assert renewal.unrevoked is None
    assert not retired.exists()


@pytest.mark.parametrize("damage", ["held", "cut short", "gone"])
def test_a_copy_of_the_identity_in_place_is_not_given_up_while_that_identity_will_not_read(
    gate: FakeGate, paired: GateClient, renewing: Gate, bundle: dict[str, Any], damage: str
) -> None:
    # A copy in `.retired` of this client's own certificate is told by the certificate in place,
    # and a read of it that failed was taken for another certificate: the renewal presented the
    # copy to give it up, which revoked this client, and only then met the same file again. An
    # `identity.pem` gone or cut short tells nothing either, while this client presents the
    # certificate it opened with.
    retired = paired.credentials.directory.with_name("default.retired")
    credentials_module.save(retired, gate.port, bundle)
    locked = paired.credentials.identity

    with pytest.MonkeyPatch.context() as patched:
        if damage == "held":
            reads_held(patched, locked)
        elif damage == "gone":
            locked.unlink()
        else:
            locked.write_bytes(locked.read_bytes()[:40])
        with pytest.raises(StorageError) as refused:
            paired.renew()

    message = str(refused.value)
    where = paired.credentials.directory
    told = (
        f"{locked} will not read: "
        if damage == "held"
        else f"{where} no longer holds the whole of the identity this client presents"
    )
    assert message.startswith(told)
    assert "was asked of the gate and nothing there was touched" in message
    assert gate.requests == []
    assert api.load(retired), "neither given up nor forgotten"


def test_a_renewed_identity_is_not_offered_up_while_the_identity_in_place_will_not_read(
    gate: FakeGate, paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Whether giving the renewed identity up is offered turns on the certificate the identity in
    # place presents, and a read of it that failed was taken for the certificate it renewed
    # from: with the renewed certificate in place, the refusal offered to give that up.
    where, staging, _ = stopped_after_three_files(monkeypatch, paired)
    stopped = GateClient(api.load(where), connection_timeout=PEER_TIMEOUT)
    locked = where / credentials_module.IDENTITY_FILE

    with pytest.MonkeyPatch.context() as patched:
        reads_held(patched, locked)
        with pytest.raises(StorageError) as refused:
            stopped.renew()

    message = str(refused.value)
    assert message.startswith(f"{locked} will not read: ")
    assert "revoke --directory" not in message
    assert gate.requests == [("POST", "/gate/renew")], "the second asked nothing"
    assert api.load(staging), "the renewed identity, still there to finish"


def test_a_renewed_identity_given_up_where_its_removal_was_held_is_written_over_by_a_renewal(
    gate: FakeGate, paired: GateClient, renewing: Gate
) -> None:
    # `revoke --directory` on a renewed identity left in `.renewing` gives its certificate up and
    # then removes its files, and a removal that stopped at `client.json`, the first file, left
    # the whole identity: the next renewal took it for the renewal to finish, and advised copying
    # it over the identity in place, whose certificate is the certificate still admitted.
    staging = paired.credentials.directory.with_name("default.renewing")
    credentials_module.save(staging, gate.port, renewing.renewed)
    GateClient.open(staging, connection_timeout=PEER_TIMEOUT).revoke_certificate()
    with pytest.MonkeyPatch.context() as patched:
        held_open(patched, staging / credentials_module.DETAILS_FILE)
        with pytest.raises(StorageError, match="could not be removed"):
            credentials_module.forget(staging)

    renewal = paired.renew()

    assert renewal.retired is None
    assert not staging.exists()
    assert [method for method, _ in gate.requests] == ["DELETE", "POST", "DELETE"]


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


@pytest.mark.parametrize("beside", ["default.renewing", "default.retired"])
def test_a_file_where_a_directory_beside_the_identity_belongs_holds_no_identity(
    gate: FakeGate,
    paired: GateClient,
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
    beside: str,
) -> None:
    # Linux reads a name under a file with `NotADirectoryError`, where Windows answers that the
    # file is not found, and the renewal refused it as a file that will not read, which may hold
    # the only key of a certificate the gate admits. A file there holds no identity, so the
    # renewal goes on to the refusal above on every platform. Read here as Linux reads it. The
    # platform's name for that error: cspell:ignore ENOTDIR
    where = paired.credentials.directory
    blocking = where.with_name(beside)
    blocking.write_bytes(b"in the way")
    reading = Path.read_bytes

    def read(self: Path) -> bytes:
        if self.parent == blocking:
            raise NotADirectoryError(errno.ENOTDIR, "Not a directory", str(self))
        return reading(self)

    monkeypatch.setattr(Path, "read_bytes", read)

    with pytest.raises(StorageError, match="cannot hold credentials") as refused:
        paired.renew()

    assert str(refused.value).startswith(str(blocking))
    assert gate.requests == []
    held = reading(blocking)
    assert held == b"in the way"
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


def test_an_approval_is_not_waited_for_past_the_moment_it_is_held_until(
    paired: GateClient, gate: FakeGate, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    # Held for thirty seconds more, and to be asked about in sixty: the wait would end after the
    # approval has gone, so the refusal comes out at once.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    until = (datetime.now(UTC) + timedelta(seconds=30)).strftime("%Y-%m-%dT%H:%M:%SZ")
    renewing.renewal = (503, json.dumps({"error": "busy", "heldUntil": until}))
    gate.retry_after = "60"

    with pytest.raises(GateBusy):
        paired.renew()

    assert waited == []


class GaveUp(Exception):
    """What a program's own `on_wait` raises to stop waiting, which is nothing of this client's."""


def giving_up(error: GateUnavailable | CreateUncertain, delay: float) -> None:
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

    def telling(error: GateUnavailable | CreateUncertain, delay: float) -> None:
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
    told: list[tuple[type[GateError], float]] = []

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


def raising_the_refusal(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` that stops at the first wait with the refusal it was handed, a `GateError`."""
    raise error


def raising_not_admitted(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` that stops with the refusal a certificate already given up meets."""
    raise NotAdmitted("this program's own, at the first wait")


# Python's name for what an `on_wait` must not hand back: cspell:ignore coroutine


async def waiting_later(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` written for an event loop, which a client calling it would never await."""
    raise GaveUp


def handing_back_a_coroutine(error: GateUnavailable | CreateUncertain, delay: float) -> object:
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


def recorded(
    monkeypatch: pytest.MonkeyPatch,
) -> tuple[list[weakref.ref[object]], list[weakref.ref[object]]]:
    """Weak references to each refusal of the gate's, and to each client presenting a kept identity.

    Taken as each is made, by `_refuse` and `GateClient._as`, so that a test can tell whether either
    outlives what ends a renewal without holding it itself.
    """
    refusals: list[weakref.ref[object]] = []
    presenting: list[weakref.ref[object]] = []
    refuse, present = client_module._refuse, GateClient._as

    def refusing(reply: transport.Response) -> None:
        try:
            refuse(reply)
        except GateError as refusal:
            refusals.append(weakref.ref(refusal))
            raise

    def presented(
        self: GateClient, found: credentials_module.Credentials, on_wait: transport.OnWait | None
    ) -> GateClient:
        made = present(self, found, on_wait)
        presenting.append(weakref.ref(made))
        return made

    monkeypatch.setattr(client_module, "_refuse", refusing)
    monkeypatch.setattr(GateClient, "_as", presented)
    return refusals, presenting


def test_a_refusal_to_give_up_what_an_earlier_renewal_kept_is_let_go_with_the_error_naming_it(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The refusal carries a traceback whose frames lead back, through their callers, to the frame
    # raising the `StorageError` that names it, so that frame may not hold the refusal in turn:
    # with the cyclic collector off, dropping the error is all it takes to free the refusal, the
    # client that presented the identity kept, and the client renewing.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(stored, connection_timeout=PEER_TIMEOUT)
    client.renew()
    refusals, presenting = recorded(monkeypatch)
    gc.collect()
    gc.disable()
    try:
        try:
            client.renew()
        except StorageError as refused:
            message = str(refused)
            held: list[weakref.ref[object]] = [
                weakref.ref(refused), *refusals, *presenting, weakref.ref(client)
            ]
        del client
        assert "giving it up did not happen now either" in message
        assert len(held) == 4
        assert [each() for each in held] == [None] * 4
    finally:
        gc.enable()


class HeldOpen(PermissionError):
    """Windows refusing to remove a file held open, of a class of the tests' own.

    A built-in exception takes no weak reference, so a test watching whether an exception it
    raises is freed raises a subclass instead.
    """


def test_a_kept_identity_that_would_not_all_go_is_let_go_with_the_error_naming_it(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # What refused a removal carries a traceback holding the frame that removed the files, whose
    # callers are the renewal's frames, so that frame may not hold it in turn: with the cyclic
    # collector off, dropping the error is all it takes to free what refused, the client that gave
    # the identity kept up, and the client renewing.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "kept"
    client = GateClient(
        credentials_module.save(where, gate.port, bundle), connection_timeout=PEER_TIMEOUT
    )
    client.renew()
    renewing.revocation = (200, json.dumps({"ok": True}))
    unlink = Path.unlink
    stuck = where.with_name("kept.retired") / credentials_module.GATE_KEY_FILE

    def refusing(self: Path, missing_ok: bool = False) -> None:
        if self == stuck:
            raise HeldOpen(13, "in use by another process", str(self))
        unlink(self, missing_ok=missing_ok)

    monkeypatch.setattr(Path, "unlink", refusing)
    _, presenting = recorded(monkeypatch)
    gc.collect()
    gc.disable()
    try:
        try:
            client.renew()
        except StorageError as refused:
            assert isinstance(refused.__cause__, HeldOpen)
            message = str(refused)
            held: list[weakref.ref[object]] = [
                weakref.ref(refused), weakref.ref(refused.__cause__), *presenting,
                weakref.ref(client),
            ]
        del client
        assert "could not be removed" in message
        assert len(held) == 4
        assert [each() for each in held] == [None] * 4
    finally:
        gc.enable()


class Interrupted(KeyboardInterrupt):
    """A press of Ctrl+C, of a class of the tests' own for the reason `HeldOpen` is."""


@pytest.mark.parametrize(
    "stopping",
    ["kept.renewing", "kept.retired", "kept"],
    ids=["storing the renewed identity", "copying the old identity", "writing the identity over"],
)
def test_an_interrupt_while_a_renewal_writes_is_let_go_with_the_client_renewing(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    monkeypatch: pytest.MonkeyPatch, stopping: str,
) -> None:
    # What is no `Exception` is raised as it came by the frame it was handed to, and its traceback
    # holds that frame, so that frame may not hold it in turn: with the cyclic collector off,
    # dropping it is all it takes to free it and the client renewing, whose frames hold the files
    # of both identities.
    where = tmp_path / "kept"
    client = GateClient(
        credentials_module.save(where, gate.port, bundle), connection_timeout=PEER_TIMEOUT
    )
    write = credentials_module.Prepared.write
    left = [1]

    def interrupted(self: credentials_module.Prepared, contents: dict[str, bytes]) -> None:
        if self.directory == tmp_path / stopping and left[0] > 0:
            left[0] -= 1
            raise Interrupted
        write(self, contents)

    monkeypatch.setattr(credentials_module.Prepared, "write", interrupted)
    gc.collect()
    gc.disable()
    try:
        try:
            client.renew()
        except Interrupted as stopped:
            held: list[weakref.ref[object]] = [weakref.ref(stopped), weakref.ref(client)]
        del client
        assert left == [0]
        assert [each() for each in held] == [None, None]
    finally:
        gc.enable()


def interrupting(error: GateUnavailable | CreateUncertain, delay: float) -> None:
    """An `on_wait` that stops the way a press of Ctrl+C does."""
    raise KeyboardInterrupt


def exiting(error: GateUnavailable | CreateUncertain, delay: float) -> None:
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
    assert [path for path, _, _ in renewing.seen[asked:]] == ["/gate/whoami", "/gate/certificate"]
    assert renewing.seen[-1][2] == der(client_certificate), "the kept identity, presented"
    assert client.credentials.expires == "2127-01-02T03:04:05Z"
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
def test_a_callback_that_raises_while_a_renewed_identity_left_is_asked_about_ends_it_there(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    renewed_certificate: Issued, monkeypatch: pytest.MonkeyPatch,
    stopping: transport.OnWait, raised: type[Exception],
) -> None:
    # What it raised is never read as the gate's answer about the renewed identity: a callback
    # raising `NotAdmitted` would have the renewed identity forgotten as an identity the gate
    # refuses, with what may be the only key of a certificate the gate admits.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    staging = tmp_path / "kept.renewing"
    credentials_module.save(staging, gate.port, renewing.renewed)
    before = {each: (staging / each).read_bytes() for each in credentials_module.FILES}
    renewing.asked = (503, json.dumps({"error": "busy"}))
    gate.retry_after = "2"
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    client = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=stopping
    )

    with pytest.raises(raised):
        client.renew()

    assert waited == []
    assert [path for path, _, _ in renewing.seen] == ["/gate/whoami"]
    assert renewing.seen[-1][2] == der(renewed_certificate), "the renewed identity, asked about"
    assert {each: (staging / each).read_bytes() for each in credentials_module.FILES} == before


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
def test_a_callback_that_raises_while_the_gate_is_asked_about_this_client_ends_it_there(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    renewed_certificate: Issued, monkeypatch: pytest.MonkeyPatch,
    stopping: transport.OnWait, raised: type[Exception],
) -> None:
    # Asked before what was kept is given up, and what the callback raised is never read as the
    # gate's answer: a callback raising `NotAdmitted` was named as the gate refusing this client,
    # with advice to ask the gate about the identity kept.
    waited: list[float] = []
    monkeypatch.setattr(transport, "pause", waited.append)
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "kept"
    stored = credentials_module.save(where, gate.port, bundle)
    client = GateClient(
        stored, connection_timeout=PEER_TIMEOUT, retry_busy_timeout=30.0, on_wait=stopping
    )
    client.renew()
    retired = where.with_name("kept.retired")
    before = {each: (retired / each).read_bytes() for each in credentials_module.FILES}
    asked = len(renewing.seen)
    renewing.asked = (503, json.dumps({"error": "busy"}))
    gate.retry_after = "2"

    with pytest.raises(raised) as stopped:
        client.renew()

    assert "was not given up" not in str(stopped.value)
    assert waited == []
    assert [path for path, _, _ in renewing.seen[asked:]] == ["/gate/whoami"]
    assert renewing.seen[-1][2] == der(renewed_certificate), "this client, asked about"
    assert {each: (retired / each).read_bytes() for each in credentials_module.FILES} == before


def test_what_a_renewal_kept_is_not_given_up_while_the_gate_refuses_this_client(
    gate: FakeGate, paired: GateClient, renewing: Gate, renewed_certificate: Issued
) -> None:
    # Once the gate refuses the certificate this client presents, the identity kept may be the
    # identity of this client the gate admits, as a renewed identity given up and an old identity
    # copied back into place by hand leave them: presented to give it up, it was revoked, and the
    # renewal then stopped at the gate's refusal of this client all the same.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    paired.renew()
    retired = paired.credentials.directory.with_name("default.retired")
    before = {each: (retired / each).read_bytes() for each in credentials_module.FILES}
    renewing.refused.add(der(renewed_certificate))
    asked = len(gate.requests)

    with pytest.raises(NotAdmitted) as refused:
        paired.renew()

    assert str(refused.value) == (
        "the gate does not admit the certificate this client presents, whose admission key is "
        f"{paired.credentials.admission_key}, so the identity an earlier renewal renewed from, "
        f"kept in {retired}, was not given up: it may be the identity of this client the gate "
        f"admits, which `pykeepassgate whoami --directory {retired}` asks the gate. Nothing "
        "there was touched"
    )
    assert gate.requests[asked:] == [("GET", "/gate/whoami")]
    assert renewing.seen[-1][2] == der(renewed_certificate), "this client, asked about"
    assert {each: (retired / each).read_bytes() for each in credentials_module.FILES} == before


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


def test_the_flag_for_a_shared_directory_reaches_the_identity_s_own_and_no_other(
    paired: GateClient, renewing: Gate, monkeypatch: pytest.MonkeyPatch
) -> None:
    given: dict[str, bool] = {}
    prepare = credentials_module.prepare

    def preparing(directory: Path, **options: Any) -> credentials_module.Prepared:
        given[directory.name] = options["allow_shared_directory"]
        return prepare(directory, **options)

    monkeypatch.setattr(credentials_module, "prepare", preparing)

    paired.renew(allow_shared_directory=True)

    assert given == {"default": True, "default.renewing": False, "default.retired": False}


@pytest.mark.parametrize(("status", "word"), [(500, "not recorded"), (409, "unheard of")])
def test_a_renewal_refused_with_a_word_of_no_sentence_passes_it_on(
    paired: GateClient, renewing: Gate, status: int, word: str
) -> None:
    renewing.renewal = (status, json.dumps({"error": word}))

    with pytest.raises(RouteRefused) as refused:
        paired.renew()

    assert (refused.value.status, refused.value.error) == (status, word)


def test_a_certificate_that_has_expired_is_not_offered_for_renewal(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    # The gate renews only a certificate it still admits, so asking with an expired one would be
    # refused as a stranger; nothing is asked, and the way back is named.
    stored = credentials_module.save(tmp_path / "kept", gate.port, bundle)
    expires = credentials_module.certificate_in(stored.identity).not_valid_after_utc
    monkeypatch.setattr(transport, "now", lambda: expires + timedelta(days=1))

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
    # Each key under its own name, which a program reads by name.
    assert shown["clientKey"] == bundle["clientKey"]
    assert shown["admissionKey"] == hashlib.sha256(der(renewed_certificate)).hexdigest()
    assert shown["clientKey"] != shown["admissionKey"]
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

    def stuck(directory: Path, **options: Any) -> None:
        if directory.name.endswith(".retired"):
            raise StorageError(f"{directory} could not be emptied")
        forget(directory, **options)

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


def test_revoke_names_the_identity_a_renewal_kept_beside_the_one_given_up(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # The next renewal gives it up, and there is none once the identity is gone.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "kept"
    retired = where.with_name("kept.retired")
    credentials_module.save(where, gate.port, bundle)
    assert cli.main(["renew", "--directory", str(where)]) == cli.FAILED
    renewing.revocation = (200, json.dumps({"ok": True}))
    capsys.readouterr()

    assert cli.main(["revoke", "--directory", str(where)]) == 0
    assert f"`pykeepassgate revoke --directory {retired}`" in capsys.readouterr().out

    assert cli.main(["revoke", "--directory", str(retired), "-o", "json"]) == 0
    assert json.loads(capsys.readouterr().out)["kept"] == []


@pytest.mark.usefixtures("renewing")
def test_revoke_names_no_directory_a_renewal_left_empty(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], capsys: pytest.CaptureFixture[str]
) -> None:
    # As a renewal killed while it waited for the operator leaves its two directories: the command
    # named for such a directory found nothing to give up.
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)
    for name in ("renewing", "retired"):
        left = where.with_name(f"kept.{name}")
        left.mkdir()
        for file in credentials_module.FILES:
            (left / file).touch()

    assert cli.main(["revoke", "--directory", str(where), "-o", "json"]) == 0
    assert json.loads(capsys.readouterr().out)["kept"] == []


def test_a_command_a_message_advises_runs_as_it_is_pasted(
    tmp_path: Path,
    gate: FakeGate,
    bundle: dict[str, Any],
    renewing: Gate,
    capsys: pytest.CaptureFixture[str],
) -> None:
    # A space in the path, as every default path has where the account's name has one, split it
    # into two arguments, and nothing was given up.
    renewing.revocation = (500, json.dumps({"error": "not saved"}))
    where = tmp_path / "an account" / "kept"
    credentials_module.save(where, gate.port, bundle)
    assert cli.main(["renew", "--directory", str(where)]) == cli.FAILED

    advised = re.search(r"`(pykeepassgate revoke [^`]*)`", capsys.readouterr().err)
    assert advised is not None
    renewing.revocation = (200, json.dumps({"ok": True}))
    # Read as a shell reads it: the quotes go, and the backslashes of a path stay.
    arguments = shlex.split(advised[1].replace("\\", "\\\\"))[1:]

    assert cli.main(arguments) == 0
    assert not where.with_name("kept.retired").exists()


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


@pytest.mark.parametrize(
    ("status", "word", "admitted"),
    [(500, "not saved", "is"), (503, "busy", "is"), (500, "internal error", "may be")],
)
def test_the_command_line_calls_a_certificate_admitted_only_where_the_gate_did_nothing(
    tmp_path: Path, gate: FakeGate, bundle: dict[str, Any], renewing: Gate,
    capsys: pytest.CaptureFixture[str], status: int, word: str, admitted: str,
) -> None:
    # `internal error` can follow a revocation that was saved, so whether the certificate is still
    # admitted is not known then.
    renewing.revocation = (status, json.dumps({"error": word}))
    where = tmp_path / "kept"
    credentials_module.save(where, gate.port, bundle)

    assert cli.main(["renew", "--directory", str(where)]) == cli.FAILED
    assert f"renewed from {admitted} still admitted: " in capsys.readouterr().err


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
