"""A gate to talk to, without a KeePass in the room.

The C# side draws the same line: a tier of tests that cannot load KeePass by construction, and a
tier that drives the real thing. This is the first of those. The gate itself is
`pykeepassgate.testing`, which the package ships so that a program built on this client can be
tested the same way: a certificate authority, a host certificate under it, and a TLS 1.3 server
that answers one request per connection and then closes, which is exactly what the plugin's
transport does. What is here are the fixtures that build one for each test.

It is not a second implementation of the protocol. It answers whatever a test tells it to answer,
including nonsense, because most of what a client has to get right is what it does with a refusal.
The one place a test computes something is the pairing exchange, and there it uses this package's
own `proofs`, so what those tests prove is that the client drives the exchange in the right order
with the right values carried across, not that the construction is the one the document describes.
The vectors taken from the plugin are what prove that.
"""

from __future__ import annotations

import base64
import socket
from collections.abc import Callable, Iterator
from pathlib import Path
from typing import Any

import pytest
from cryptography import x509
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.serialization import pkcs12

from pykeepassgate import transport
from pykeepassgate.testing import Authority, FakeGate, Handler, Issued


# pytest's own names: cspell:ignore autouse delenv
@pytest.fixture(autouse=True)
def no_io_encoding(monkeypatch: pytest.MonkeyPatch) -> None:
    """No test inherits an encoding for the standard streams from whoever runs it.

    The command line honors `PYTHONIOENCODING`, so a value set in the shell running the tests would
    change what the tests that hold input and output to UTF-8 read back.
    """
    monkeypatch.delenv("PYTHONIOENCODING", raising=False)


@pytest.fixture
def authority(tmp_path: Path) -> Authority:
    """A database's authority, and the two leaves under it the tests need."""
    return Authority(tmp_path)


@pytest.fixture
def host(authority: Authority) -> Issued:
    """The certificate the gate serves with."""
    return authority.issue("host", x509.oid.ExtendedKeyUsageOID.SERVER_AUTH, "host.pem")


@pytest.fixture
def responder(authority: Authority) -> Issued:
    """What a locked database answers with: the same authority, and the marker that says so."""
    return authority.issue(
        "KeePassGate responder",
        x509.oid.ExtendedKeyUsageOID.SERVER_AUTH,
        "responder.pem",
        uri=transport.RESPONDER_CLAIM,
    )


@pytest.fixture
def client_certificate(authority: Authority) -> Issued:
    """A certificate the gate would have issued at pairing."""
    return authority.issue(
        "agent-invented", x509.oid.ExtendedKeyUsageOID.CLIENT_AUTH, "client.pem"
    )


@pytest.fixture
def gate(host: Issued, authority: Authority) -> Iterator[FakeGate]:
    """A gate that is listening, and stops when the test ends.

    It waits on a quiet peer for the stand-in's own default, as a program's tests meet it, and
    `test_testing.py` holds that default no shorter than the tests' clients wait on it, since both
    ends are threads of this process and are kept off the processor together.
    """
    with FakeGate(host, authority.pem) as running:
        yield running


@pytest.fixture
def refused_dials(gate: FakeGate) -> Iterator[list[tuple[str, int]]]:
    """Every address the standard library is asked to connect to, each refused as nothing there.

    A refused connect costs two seconds on Windows and nothing on Linux; refused here it costs
    nothing anywhere, and the dial a client has unless given another still runs down to the
    `socket.create_connection` it calls. What it was asked for is recorded, so a host dropped on
    the way down is seen rather than passing. Undone before the gate stops, which wakes its own
    accept with a connection of its own.
    """
    asked: list[tuple[str, int]] = []

    def refusing(address: tuple[str, int], *rest: object, **named: object) -> socket.socket:
        asked.append(address)
        raise ConnectionRefusedError(f"nothing is listening on {address[0]}:{address[1]}")

    with pytest.MonkeyPatch.context() as patching:
        patching.setattr(socket, "create_connection", refusing)
        yield asked


@pytest.fixture
def bundle(authority: Authority, client_certificate: Issued, host: Issued) -> dict[str, Any]:
    """What `/pair/request` hands over, with the members the plugin sends.

    The identity is a PKCS#12 with no password, which is what the gate sends: what protects it in
    the database is the database, and what protects it on this side is the file. It is one
    `cryptography` serialized itself with its own defaults, though, not the one Bouncy Castle writes
    for the plugin, `CertifiedKey.ToPkcs12`, with a SHA-1 MAC and both bags under triple DES, which
    `cryptography` cannot write under an empty password. So reading this proves nothing about
    reading the plugin's, and `LiveReferenceClientTests` is where that is held, as `TESTING.md`
    explains.

    Its `clientKey` is no digest of the certificate, by either rule a client key was ever made by,
    so a client that made its own key from the certificate rather than storing the gate's would
    store some other value, and a test reading the stored key would see it.
    """
    loaded = serialization.load_pem_private_key(client_certificate.pem.read_bytes(), password=None)
    # The authority issues P-256 and nothing else, which is what makes this cast safe.
    assert isinstance(loaded, ec.EllipticCurvePrivateKey)

    return {
        "identity": base64.b64encode(
            pkcs12.serialize_key_and_certificates(
                name=b"agent-invented",
                key=loaded,
                cert=client_certificate.certificate,
                cas=None,
                encryption_algorithm=serialization.NoEncryption(),
            )
        ).decode(),
        "authority": base64.b64encode(
            authority.certificate.public_bytes(serialization.Encoding.DER)
        ).decode(),
        "gateKey": base64.b64encode(bytes(range(32))).decode(),
        "subject": "CN=agent-invented",
        "clientKey": "c1" * 32,
        "database": "abcdef01",
        "expires": "2126-08-15T09:00:00Z",
        "profiles": ["reader"],
    }


@pytest.fixture
def answers() -> Callable[[int, dict[str, Any] | str], Handler]:
    """A handler that always answers the same thing, which is most of what a test wants."""
    import json

    def build(status: int, body: dict[str, Any] | str) -> Handler:
        text = body if isinstance(body, str) else json.dumps(body)
        return lambda path, request, client: (status, text)

    return build
