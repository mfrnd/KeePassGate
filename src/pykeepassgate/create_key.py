"""The create key, and the identifier an entry made under it gets, computed by the client.

**A create key is a random value made fresh for a single create**, and exists only so that the
create can be sent again until it is answered: a key made once, sent with every try of that
create, and never used for another. It is not a name, and not something to reuse.
`new_create_key` makes a key, and `GateClient.create_entry` makes a key for every create it is
not given a key for.

The gate makes the entry under an identifier derived from the key and from this client's client
key, so `entry_uuid` gives the identifier before the first try: SHA-256 over the label
`kpg-entry-uuid`, the client key as its 32 bytes and the create key as UTF-8, of which the first
16 bytes are taken, marked as a version 8 identifier of the RFC 9562 variant, and written in upper
case hexadecimal, as the gate writes every identifier. `CreateKey` in the plugin is the other half,
and `test_protocol.py` holds this half to values the plugin produced.
https://www.rfc-editor.org/rfc/rfc9562#section-5.8

A `409` whose word is `already created` is the gate finding that identifier taken: on a try after
the first, an earlier try landed and the entry is under the identifier `entry_uuid` gives; on the
first try, the identifier is taken and nothing more is known, and a new random key makes the
entry. `API.md` §413 has the argument.
"""

from __future__ import annotations

import secrets
from hashlib import sha256

from .credentials import _is_key

#: The label the digest is taken over first, the plugin's `CreateKey.Label`. It keeps this digest
#: apart from every other digest of a client key.
LABEL = b"kpg-entry-uuid"

#: The longest create key the gate takes, in characters as the routing document counts them, which
#: are code points, so a character beyond the Basic Multilingual Plane counts once.
LONGEST = 512

#: The four characters XML counts as whitespace, which a create key may hold beside others and
#: not alone, as the plugin's reader has it.
WHITESPACE = frozenset(" \t\n\r")

#: The number of random bytes `new_create_key` takes: 128 bits, as many as a random identifier of
#: KeePass's own carries and more than the 122 the derived identifier keeps of its digest.
RANDOM_BYTES = 16


def new_create_key() -> str:
    """A create key made fresh: sixteen bytes from `secrets`, in lower case hexadecimal.

    `create_entry` makes such a key when it is given none. **A program that has to survive its own
    crash** between a try and its answer makes the key here, stores it beside what it is about to
    create, and passes it as `create_key`, so that after a restart it can settle the create by
    sending it again with the stored key. Used for one create and no other.
    """
    return secrets.token_hex(RANDOM_BYTES)


def entry_uuid(client_key: str, create_key: str) -> str:
    """The identifier the gate makes an entry under for this client key and this create key.

    `client_key` is a client's own, `Credentials.client_key`, which is kept across renewals, so a
    try sent after a renewal is a try of the same create; `GateClient.entry_uuid` gives it for
    the client's own. `create_key` is a random value made fresh for one create and used for no
    other, at most 512 characters. Anything else is refused with `ValueError` rather than
    hashed: a client key that is not 64 characters of lower case hex, an empty key, a key longer
    than the gate takes, a key the gate's reader refuses in any string, and a key holding a lone
    surrogate, which UTF-8 cannot encode and the gate would never be sent. The reader,
    `JsonBody.IsUsable` in the plugin, refuses a character below U+0020 other than a tab and the two
    line breaks, `U+FFFE` and `U+FFFF`, and whitespace alone, since a `.kdbx` would not give
    any of them back; `tests/Shared/CreateKeyVectors.json` holds both halves to the same keys.
    """
    if not _is_key(client_key):
        raise ValueError("a client key is 64 characters of lower case hex")

    if not isinstance(create_key, str) or not create_key:
        raise ValueError("a create key is text of at least one character")

    if len(create_key) > LONGEST:
        raise ValueError(f"a create key is at most {LONGEST} characters")

    if not _usable(create_key):
        raise ValueError(
            "a create key holds what the gate refuses in any string: a character below U+0020 "
            "other than a tab or a line break, U+FFFE or U+FFFF, or whitespace and nothing else"
        )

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


def _usable(text: str) -> bool:
    """Whether the plugin's reader takes this text, which `JsonBody.IsUsable` decides there.

    Half a character is not asked about here, since UTF-8 cannot encode it: `entry_uuid`
    refuses it by encoding, and the reader never meets it.
    """
    if all(character in WHITESPACE for character in text):
        return False

    return not any(
        character in "\ufffe\uffff" or (character < " " and character not in WHITESPACE)
        for character in text
    )
