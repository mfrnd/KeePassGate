using System.Linq;
using KeePassGate.Pipeline;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>What a text a client writes may hold, by what it is to KeePass.</summary>
    [TestFixture]
    public sealed class WrittenTextTests
    {
        private static readonly string[] Announced = { "{Title}" };

        private static string Refusal(string text, WrittenTextKind kind)
        {
            return WrittenText.Refusal(text, kind, Announced);
        }

        [Test]
        public void Every_character_is_allowed_or_refused_as_the_document_has_it()
        {
            // `openapi.yaml` §516 as two lists, asked of every character of the first plane but the
            // halves of a pair, which are no characters.
            var controls = Enumerable.Range(0, 0x20).Concat(Enumerable.Range(0x7F, 0x21)).ToList();
            var lines = new[] { 0x09, 0x0A, 0x0D };
            var separators = new[] { 0x2028, 0x2029 };
            var directions = Enumerable.Range(0x202A, 5).Concat(Enumerable.Range(0x2066, 4));

            var characters = Enumerable.Range(0, 0x10000).Where(code => code < 0xD800 || code > 0xDFFF).ToList();
            foreach (var kind in new[] { WrittenTextKind.Line, WrittenTextKind.Lines })
            {
                var refused = characters.Where(code => Refusal("a" + (char)code + "b", kind) == WrittenText.ControlCharacterError);
                var expected = kind == WrittenTextKind.Lines ? controls.Except(lines) : controls.Concat(separators).Concat(directions);

                Assert.That(refused, Is.EquivalentTo(expected), kind.ToString());
            }
        }

        [Test]
        public void Characters_beyond_the_first_plane_fit_a_line()
        {
            Assert.That(Refusal("\uD83D\uDC68\u200D\uD83D\uDCBB Work", WrittenTextKind.Line), Is.Null, "two emoji joined");
        }

        [Test]
        public void A_placeholder_is_refused_in_one_line_and_in_several()
        {
            Assert.That(Refusal("{TITLE}", WrittenTextKind.Line), Is.EqualTo(WrittenText.PlaceholderError));
            Assert.That(Refusal("first\n{TITLE}", WrittenTextKind.Lines), Is.EqualTo(WrittenText.PlaceholderError));
        }

        [Test]
        public void A_text_that_is_absent_is_refused_for_nothing()
        {
            Assert.That(Refusal(null, WrittenTextKind.Line), Is.Null);
        }

        [Test]
        public void What_a_string_of_an_entry_is_follows_from_its_name()
        {
            Assert.That(new[] { "Title", "UserName", "Password", "URL" }.Select(WrittenText.KindOf), Is.All.EqualTo(WrittenTextKind.Line));
            Assert.That(
                new[] { "Notes", "Port", "title", "Url", string.Empty, null }.Select(WrittenText.KindOf),
                Is.All.EqualTo(WrittenTextKind.Lines));
            Assert.That(
                WrittenText.KindOf("Pass\u00ADword"), Is.EqualTo(WrittenTextKind.Line), "a spelling the database reads the password out of");
        }
    }
}
