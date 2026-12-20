"""The pieces of the protocol both halves have to agree on, against the plugin's own output.

**The vectors are the point of this file.** Everything here could pass while the client and the
plugin agreed on something neither document describes, because both halves would be this code. So
the expected values were produced by the plugin itself, from `PairingToken`, `SniName`,
`PairingProof` and `CreateKey`, over inputs written down beside them, and the responder marker
was read off a responder certificate `AuthorityIssuer` issued. These hold the client to them, and
so fail here if the client's construction changes; `ProtocolVectorsTests` holds the plugin to the
same values, so a change to the plugin's fails in its own tier. Neither waits for the first real
pairing.

The inputs are deliberately boring: 0 to 31 for a token, 100 to 115 for a nonce, 200 to 231 for a
challenge, 1 to 32 for a binding, 64 to 95 and 96 to 127 for two client keys, and 128 to 143 in
hexadecimal for a create key. Nothing about them is secret and nothing about them is realistic,
which is what makes them reproducible on the other side.
"""

from __future__ import annotations

import base64
import json
import re
from typing import Any

import pytest

from pykeepassgate import create_key, proofs, sni, transport
from pykeepassgate import token as token_module
from pykeepassgate.errors import MalformedToken
from test_reference import REPOSITORY

TOKEN = bytes(range(32))
NONCE = bytes(range(100, 116))
CHALLENGE = bytes(range(200, 232))
BINDING = bytes(range(1, 33))
ONE_CLIENT = bytes(range(64, 96)).hex()
ANOTHER_CLIENT = bytes(range(96, 128)).hex()
FRESH = bytes(range(128, 144)).hex()

# Produced by the plugin. See the module docstring.
TOKEN_TEXT = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8"
SNI_NAME = "6465666768696a6b6c6d6e6f70717273.82b166a6ea164ce7bde4cb0bbec5b7e5.kpg"
SNI_TAG = "grFmpuoWTOe95MsLvsW35Q=="
PROOF_CLIENT = "OhAiWUjmxuLkeL50QLEoOk12eI9H9ZDV4/ljctZr1b0="
PROOF_SERVER = "bJ23EO4jD3y4swTo2uwdsO1Equ0o3VKTmQqVT0pamME="
PROOF_ASKED = "YWdlbnQtaW52ZW50ZWQKcmVhZGVyLHdyaXRlcgpQMzBE"
PROOF_ASKED_NO_LIFETIME = "YWdlbnQtaW52ZW50ZWQKcmVhZGVyLHdyaXRlcgo="
PROOF_REQUEST = "BdArJ130P+Sjp+VtBYmmfWXD1+lMQV5xsAiNUz6JabY="
BINDING_OF_TEN = "yEjhAT+fBKnWP6Q85/1K8DUVLHxmmkpAS2cQfO5fLk4="
RESPONDER_CLAIM = "kpg://host/responder"
ENTRY_UUID = "A9C669ABDFBABA859215C4416AB40CAA"
ENTRY_UUID_BEYOND_ASCII = "F0D7B1A09DB9E882B131BC6E060D0B4D"
ENTRY_UUID_ANOTHER_CLIENT = "1193A5AB1E08D88390E00AF9A15A64A7"

#: Create keys as the gate's reader judges them, which `ApiTests` holds the gate to as well.
CREATE_KEY_VECTORS = REPOSITORY / "tests" / "Shared" / "CreateKeyVectors.json"


def _create_keys(judged: str) -> list[dict[str, Any]]:
    """The keys the reader refuses or takes, or none where these tests are not in the repository."""
    if not CREATE_KEY_VECTORS.exists():  # pragma: no cover, only outside the repository
        return []

    cases: list[dict[str, Any]] = json.loads(CREATE_KEY_VECTORS.read_text("utf-8"))[judged]
    return cases


def unb64(text: str) -> bytes:
    return base64.b64decode(text)


class TestToken:
    def test_a_token_is_written_the_way_the_plugin_writes_it(self) -> None:
        assert token_module.encode(TOKEN) == TOKEN_TEXT

    def test_what_the_plugin_wrote_reads_back_as_what_it_wrote(self) -> None:
        assert token_module.decode(TOKEN_TEXT) == TOKEN

    def test_a_token_is_forty_three_characters_and_carries_no_padding(self) -> None:
        assert len(TOKEN_TEXT) == token_module.TEXT_LENGTH
        assert "=" not in TOKEN_TEXT

    @pytest.mark.parametrize(
        "text",
        [
            "",
            "too-short",
            TOKEN_TEXT + "x",
            TOKEN_TEXT[:-1] + "+",  # base64, but not the URL alphabet
            TOKEN_TEXT[:-1] + "/",
            TOKEN_TEXT[:-1] + "=",  # padding, which the plugin never writes
        ],
    )
    def test_anything_that_is_not_exactly_a_token_is_refused(self, text: str) -> None:
        # Fail closed, the same way and for the same reason the plugin's own decoder does: a token
        # that almost reads is a token that pairs with the wrong thing.
        with pytest.raises(MalformedToken):
            token_module.decode(text)

    def test_a_token_spelled_with_its_spare_bits_set_is_refused(self) -> None:
        # 43 characters carry 258 bits for a 256 bit token, so the last character has two the
        # token does not use: three other spellings decode to the same bytes, and the plugin
        # writes only one of them. Reading the others back would make one token four.
        alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_"
        spare = TOKEN_TEXT[:-1] + alphabet[alphabet.index(TOKEN_TEXT[-1]) + 1]

        assert base64.urlsafe_b64decode(spare + "==") == TOKEN, "the same bytes, spelled again"

        with pytest.raises(MalformedToken):
            token_module.decode(spare)

    def test_a_token_that_is_not_thirty_two_bytes_cannot_be_written(self) -> None:
        with pytest.raises(MalformedToken):
            token_module.encode(b"short")


class TestSni:
    def test_the_name_is_the_one_the_gate_would_resolve(self) -> None:
        assert sni.name_for(TOKEN, NONCE) == SNI_NAME

    def test_the_tag_is_the_truncated_hmac_the_gate_recomputes(self) -> None:
        assert sni.tag(TOKEN, NONCE) == unb64(SNI_TAG)

    def test_the_tag_is_sixteen_bytes_because_a_dns_label_is_sixty_three_characters(self) -> None:
        assert len(sni.tag(TOKEN, NONCE)) == sni.TAG_LENGTH
        for label in SNI_NAME.split("."):
            assert len(label) <= 63

    def test_a_fresh_name_is_a_different_name(self) -> None:
        first, one = sni.new_name(TOKEN)
        second, other = sni.new_name(TOKEN)

        assert first != second, "a passive observer would see the same name twice"
        assert one != other

    def test_a_fresh_name_is_the_name_for_the_nonce_it_hands_back(self) -> None:
        # The nonce is returned because the proofs are computed over it. If it were not the one the
        # name was built from, every proof after it would be over something the gate never saw.
        name, nonce = sni.new_name(TOKEN)
        assert name == sni.name_for(TOKEN, nonce)

    def test_a_nonce_of_the_wrong_length_is_refused_rather_than_padded(self) -> None:
        with pytest.raises(ValueError, match="nonce"):
            sni.name_for(TOKEN, b"short")


class TestProofs:
    def test_the_binding_is_sha256_over_the_certificate(self) -> None:
        assert proofs.binding(bytes(range(1, 11))) == unb64(BINDING_OF_TEN)

    def test_the_client_proof_is_what_the_gate_expects_to_receive(self) -> None:
        assert proofs.client(TOKEN, BINDING, NONCE) == unb64(PROOF_CLIENT)

    def test_the_server_proof_is_what_the_gate_answers_with(self) -> None:
        assert proofs.server(TOKEN, BINDING, NONCE, CHALLENGE) == unb64(PROOF_SERVER)

    def test_what_a_request_commits_to_is_the_name_the_profiles_and_the_lifetime(self) -> None:
        assert proofs.asked("agent-invented", ["reader", "writer"], "P30D") == unb64(PROOF_ASKED)

    def test_a_request_asking_for_no_lifetime_commits_to_an_empty_line_for_it(self) -> None:
        assert proofs.asked("agent-invented", ["reader", "writer"], None) == unb64(
            PROOF_ASKED_NO_LIFETIME
        )

    def test_the_request_proof_covers_the_whole_exchange(self) -> None:
        asked = proofs.asked("agent-invented", ["reader", "writer"], "P30D")
        assert proofs.request(TOKEN, BINDING, NONCE, CHALLENGE, asked) == unb64(PROOF_REQUEST)

    def test_a_lifetime_added_taken_off_or_changed_is_a_different_request(self) -> None:
        asked = proofs.asked("agent-invented", ["reader"], "P30D")

        assert asked != proofs.asked("agent-invented", ["reader"], None)
        assert asked != proofs.asked("agent-invented", ["reader"], "P31D")

    def test_no_proof_can_be_replayed_as_another(self) -> None:
        # Three labels exist for exactly this: the same inputs under a different label are a
        # different value, so a captured hello proof is not a request proof.
        client = proofs.client(TOKEN, BINDING, NONCE)
        server = proofs.server(TOKEN, BINDING, NONCE, CHALLENGE)
        request = proofs.request(TOKEN, BINDING, NONCE, CHALLENGE, b"")

        assert len({client, server, request}) == 3

    def test_the_parts_cannot_be_shuffled_across_the_boundary_between_them(self) -> None:
        # `_compute` length prefixes every part, which is the whole of why this holds: the same
        # bytes divided differently between two parts do not produce the same proof.
        one = proofs.request(TOKEN, BINDING, NONCE, b"abc", b"de")
        other = proofs.request(TOKEN, BINDING, NONCE, b"ab", b"cde")

        assert one != other

    def test_the_commitment_is_unambiguous_only_inside_the_names_the_gate_allows(self) -> None:
        # `asked` prefixes nothing: the name is separated from the profiles by a newline and the
        # profiles from each other by commas, so outside the charset it is ambiguous. Each of
        # these builds one commitment out of two different requests.
        assert proofs.asked("agent", ["a\nb"], None) == proofs.asked("agent\na", ["b"], None)
        assert proofs.asked("agent", ["a,b"], None) == proofs.asked("agent", ["a", "b"], None)
        assert proofs.asked("agent", [], None) == proofs.asked("agent", [""], None)

        # None of them can arrive. `AuthorityIssuer.IsUsableSubjectName` allows a name only out of
        # `[A-Za-z0-9._ -]` and `IsUsableProfileName` a profile only out of `[A-Za-z0-9_-]`, with
        # no empty one, so the gate answers `400 name` or `400 profile` before it computes a proof
        # at all. `PairingProofTests` pins the same two refusals on the other side.

    def test_every_proof_is_a_full_hmac(self) -> None:
        assert len(proofs.client(TOKEN, BINDING, NONCE)) == proofs.LENGTH

    def test_comparing_proofs_does_not_depend_on_where_they_differ(self) -> None:
        one = proofs.client(TOKEN, BINDING, NONCE)
        assert proofs.matches(one, one)
        assert not proofs.matches(one, bytes(proofs.LENGTH))


class TestResponder:
    def test_the_marker_is_the_one_the_plugin_writes(self) -> None:
        # A client reading another string finds no marker, takes every responder for a host, and
        # sends it the request a locked database is there to refuse, `CA.md` §208.
        assert transport.RESPONDER_CLAIM == RESPONDER_CLAIM


class TestCreateKey:
    def test_the_identifier_is_what_the_plugin_derives(self) -> None:
        assert create_key.entry_uuid(ONE_CLIENT, FRESH) == ENTRY_UUID

    def test_a_create_key_beyond_ascii_is_hashed_as_the_gate_encodes_it(self) -> None:
        assert create_key.entry_uuid(ONE_CLIENT, FRESH + "ü") == ENTRY_UUID_BEYOND_ASCII

    def test_another_client_s_identifier_for_the_same_key_is_another_identifier(self) -> None:
        assert create_key.entry_uuid(ANOTHER_CLIENT, FRESH) == ENTRY_UUID_ANOTHER_CLIENT

    def test_every_identifier_is_a_version_8_identifier_of_the_rfc_variant(self) -> None:
        # In the order KeePass keeps an identifier's bytes, where its own carry version 4.
        for n in range(1000):
            made = bytes.fromhex(create_key.entry_uuid(ONE_CLIENT, str(n)))

            assert made[7] >> 4 == 8
            assert made[8] >> 6 == 2

    def test_the_longest_key_the_gate_takes_is_counted_in_code_points(self) -> None:
        assert create_key.entry_uuid(ONE_CLIENT, "\U0001f511" * create_key.LONGEST)

    @pytest.mark.parametrize(
        ("client_key", "key"),
        [
            (ONE_CLIENT.upper(), FRESH),
            (ONE_CLIENT[2:], FRESH),
            ("", FRESH),
            (ONE_CLIENT, ""),
            (ONE_CLIENT, "x" * (create_key.LONGEST + 1)),
            (ONE_CLIENT, "a\ud800"),
        ],
    )
    def test_anything_the_gate_would_not_derive_from_is_refused(
        self, client_key: str, key: str
    ) -> None:
        with pytest.raises(ValueError):
            create_key.entry_uuid(client_key, key)

    @pytest.mark.parametrize("case", _create_keys("refused"), ids=lambda case: case["why"])
    def test_a_key_the_gate_s_reader_refuses_is_refused_here(self, case: dict[str, Any]) -> None:
        with pytest.raises(ValueError, match="refuses in any string"):
            create_key.entry_uuid(ONE_CLIENT, case["key"])

    @pytest.mark.parametrize("case", _create_keys("taken"), ids=lambda case: case["why"])
    def test_a_key_the_gate_s_reader_takes_is_derived_from(self, case: dict[str, Any]) -> None:
        assert len(create_key.entry_uuid(ONE_CLIENT, case["key"])) == 32

    def test_the_shared_keys_are_where_both_halves_read_them(self) -> None:
        # Inside the repository a file that is not there fails rather than leaving the two tests
        # above with nothing to run, as the reference vectors do.
        if not (REPOSITORY / "pyproject.toml").exists():  # pragma: no cover, only outside it
            pytest.skip("no repository, so no shared keys")

        assert _create_keys("refused") and _create_keys("taken")

    def test_a_new_create_key_is_random_and_a_key_the_gate_takes(self) -> None:
        # Sixteen bytes from `secrets`, as lowercase hex, so two never meet by chance and every
        # key made is a key the identifier can be derived from.
        made = {create_key.new_create_key() for _ in range(100)}

        assert len(made) == 100
        assert all(re.fullmatch("[0-9a-f]{32}", key) for key in made)
        assert all(len(create_key.entry_uuid(ONE_CLIENT, key)) == 32 for key in made)
