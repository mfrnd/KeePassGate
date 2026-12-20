using System;
using System.Linq;
using KeePassGate.Authority;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Testing;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The values `tests/pykeepassgate/test_protocol.py` holds the client to, held to the plugin
    /// here over the same inputs.
    /// </summary>
    /// <remarks>
    /// The client's copy pins its own code against output this plugin produced once, which catches
    /// the client drifting and nothing else. A change to how the plugin writes a token, builds a
    /// name, computes a proof, marks a responder or derives an entry's identifier from a create
    /// key passes every property test beside these and would first fail at a real pairing, a
    /// real lock or a real create sent again, where it would look like a fault in the client.
    /// These are the other half.
    /// A value that has to change changes in both files, and is taken from the plugin.
    ///
    /// The inputs are the Python file's and deliberately boring: 0 to 31 for a token, 100 to 115
    /// for a nonce, 200 to 231 for a challenge, 1 to 32 for a binding, 1 to 10 for a certificate
    /// to bind to, 64 to 95 and 96 to 127 for two client keys, and 128 to 143 in hexadecimal for
    /// a create key, which is how a client would write the random bytes it makes a key of.
    /// </remarks>
    [TestFixture]
    public sealed class ProtocolVectorsTests
    {
        private static readonly byte[] Token = Run(0, 32);

        private static readonly byte[] Nonce = Run(100, 16);

        private static readonly byte[] Challenge = Run(200, 32);

        private static readonly byte[] Binding = Run(1, 32);

        private static readonly string OneClient = KeePassGate.Hex.Of(Run(64, 32));

        private static readonly string AnotherClient = KeePassGate.Hex.Of(Run(96, 32));

        private static readonly string Fresh = KeePassGate.Hex.Of(Run(128, 16));

        [Test]
        public void A_token_is_written_the_way_the_client_reads_it()
        {
            Assert.That(PairingToken.Encode(Token), Is.EqualTo("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8"));
        }

        [Test]
        public void The_name_is_the_one_the_client_builds()
        {
            Assert.That(
                SniName.For(Token, Nonce),
                Is.EqualTo("6465666768696a6b6c6d6e6f70717273.82b166a6ea164ce7bde4cb0bbec5b7e5.kpg"));
        }

        [Test]
        public void The_tag_is_the_one_the_client_computes()
        {
            Assert.That(SniName.Tag(Token, Nonce), Is.EqualTo(Convert.FromBase64String("grFmpuoWTOe95MsLvsW35Q==")));
        }

        [Test]
        public void The_binding_is_the_one_the_client_computes()
        {
            Assert.That(
                PairingProof.Binding(Run(1, 10)),
                Is.EqualTo(Convert.FromBase64String("yEjhAT+fBKnWP6Q85/1K8DUVLHxmmkpAS2cQfO5fLk4=")));
        }

        [Test]
        public void The_client_proof_is_the_one_the_client_sends()
        {
            Assert.That(
                PairingProof.Client(Token, Binding, Nonce),
                Is.EqualTo(Convert.FromBase64String("OhAiWUjmxuLkeL50QLEoOk12eI9H9ZDV4/ljctZr1b0=")));
        }

        [Test]
        public void The_server_proof_is_the_one_the_client_expects()
        {
            Assert.That(
                PairingProof.Server(Token, Binding, Nonce, Challenge),
                Is.EqualTo(Convert.FromBase64String("bJ23EO4jD3y4swTo2uwdsO1Equ0o3VKTmQqVT0pamME=")));
        }

        [Test]
        public void What_a_request_commits_to_is_what_the_client_commits_to()
        {
            Assert.That(
                PairingProof.Asked("agent-invented", new[] { "reader", "writer" }, "P30D"),
                Is.EqualTo(Convert.FromBase64String("YWdlbnQtaW52ZW50ZWQKcmVhZGVyLHdyaXRlcgpQMzBE")));
        }

        [Test]
        public void A_request_asking_for_no_lifetime_commits_to_what_the_client_commits_to()
        {
            Assert.That(
                PairingProof.Asked("agent-invented", new[] { "reader", "writer" }, null),
                Is.EqualTo(Convert.FromBase64String("YWdlbnQtaW52ZW50ZWQKcmVhZGVyLHdyaXRlcgo=")));
        }

        [Test]
        public void The_request_proof_is_the_one_the_client_sends()
        {
            var asked = PairingProof.Asked("agent-invented", new[] { "reader", "writer" }, "P30D");

            Assert.That(
                PairingProof.Request(Token, Binding, Nonce, Challenge, asked),
                Is.EqualTo(Convert.FromBase64String("BdArJ130P+Sjp+VtBYmmfWXD1+lMQV5xsAiNUz6JabY=")));
        }

        [Test]
        public void A_responder_carries_the_marker_the_client_looks_for()
        {
            // Read off a responder the plugin issued and compared with the string written down,
            // rather than with `AuthorityIssuer.ResponderClaim`, which a test would follow wherever
            // it went. A client reading another string finds no marker, takes every responder for
            // a host, and sends it the request a locked database is there to refuse, `CA.md` §208.
            var issuer = new AuthorityIssuer();
            using (var responder = issuer.IssueResponder(issuer.CreateAuthority()).Read())
            {
                Assert.That(CertificateUris.Of(responder), Is.EqualTo(new[] { "kpg://host/responder" }));
            }
        }

        [Test]
        public void An_identifier_a_create_key_gives_is_what_the_client_computes()
        {
            Assert.That(CreateKey.Uuid(OneClient, Fresh), Is.EqualTo("A9C669ABDFBABA859215C4416AB40CAA"));
        }

        [Test]
        public void A_create_key_beyond_ASCII_is_hashed_as_the_client_encodes_it()
        {
            // Not what a client makes, and what the wire takes, so the two halves have to agree
            // on the encoding as well.
            Assert.That(CreateKey.Uuid(OneClient, Fresh + "\u00fc"), Is.EqualTo("F0D7B1A09DB9E882B131BC6E060D0B4D"));
        }

        [Test]
        public void Another_client_s_identifier_for_the_same_create_key_is_what_the_client_computes()
        {
            Assert.That(CreateKey.Uuid(AnotherClient, Fresh), Is.EqualTo("1193A5AB1E08D88390E00AF9A15A64A7"));
        }

        private static byte[] Run(int first, int count)
        {
            return Enumerable.Range(first, count).Select(i => (byte)i).ToArray();
        }
    }
}
