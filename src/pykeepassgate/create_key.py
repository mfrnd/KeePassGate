"""The create key, and the identifier an entry made under it gets, computed by the client.

**A create key is a random value made fresh for a single create**, and exists only so that the
create can be sent again until it is answered: a key made once, sent with every try of that
create, and never used for another. It is not a name, and not something to reuse.

The identifier is derived from the key and from this client's client key, so `entry_uuid` gives it
before the first try: SHA-256 over the label `kpg-entry-uuid`, the client key as its 32 bytes and
the create key as UTF-8, of which the first 16 bytes are taken, marked as a version 8 identifier of
the RFC 9562 variant, and written in upper case hexadecimal, as the gate writes every identifier.
`CreateKey` in the plugin is the other half, and `test_protocol.py` holds this half to values the
plugin produced.
https://www.rfc-editor.org/rfc/rfc9562#section-5.8
"""

from __future__ import annotations

from hashlib import sha256

from .credentials import _is_key

#: What the digest is taken over first, which keeps it apart from every other digest of a client
#: key, the plugin's `CreateKey.Label`.
LABEL = b"kpg-entry-uuid"


def entry_uuid(client_key: str, create_key: str) -> str:
    """The identifier this create key gives for this client key, as the plugin derives it.

    `client_key` is a client's own, `Credentials.client_key`, which is kept across renewals, so a
    try sent after a renewal is a try of the same create. `create_key` is a random value made fresh
    for one create and used for no other. What cannot be hashed as the plugin hashes it is refused
    with `ValueError`: a client key that is not 64 characters of lower case hex, a create key that
    is not text, and a create key holding a lone surrogate, which UTF-8 cannot encode.
    """
    if not _is_key(client_key):
        raise ValueError("a client key is 64 characters of lower case hex")

    if not isinstance(create_key, str):
        raise ValueError("a create key is text")

    try:
        text = create_key.encode("utf-8")
    except UnicodeEncodeError:
        raise ValueError("a create key holds half a character, which UTF-8 cannot encode") from None

    digest = bytearray(sha256(LABEL + bytes.fromhex(client_key) + text).digest()[:16])
    # Bytes 7 and 8 in the order the plugin keeps an identifier's bytes, `Guid.ToByteArray`'s,
    # which is the order KeePass writes them in: the version in the high half of the first and
    # the variant in the top two bits of the second.
    digest[7] = (digest[7] & 0x0F) | 0x80
    digest[8] = (digest[8] & 0x3F) | 0x80
    return digest.hex().upper()
