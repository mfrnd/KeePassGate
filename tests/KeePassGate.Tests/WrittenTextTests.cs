using System.Linq;
using KeePassGate.Pipeline;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>The limits on a text a client writes, by what the text is to KeePass.</summary>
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
            var symbols = Enumerable.Range(0xF020, 0xE0);

            var characters = Enumerable.Range(0, 0x10000).Where(code => code < 0xD800 || code > 0xDFFF).ToList();
            foreach (var kind in new[] { WrittenTextKind.Line, WrittenTextKind.Lines })
            {
                var refused = characters.Where(code => Refusal("a" + (char)code + "b", kind) == WrittenText.ControlCharacterError);
                var expected = kind == WrittenTextKind.Lines ? controls.Except(lines) : controls.Concat(separators).Concat(directions);

                Assert.That(refused, Is.EquivalentTo(expected.Concat(symbols)), kind.ToString());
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

        [TestCase("{TIT<b></b>LE}", TestName = "A placeholder with format tags in it is refused")]
        [TestCase("{TIT\uFFFDLE}", TestName = "So is a placeholder with a character in it that is not shown")]
        [TestCase("%INVENTED<b>_</b>TOKEN%", TestName = "So is a name between percent signs with format tags in it")]
        [TestCase("\u30DCREF:N@I:0}", TestName = "So is a character of Japanese that may be shown as a brace")]
        [TestCase("\u5007TITLE}", TestName = "So is a character of simplified Chinese")]
        [TestCase("\u53FBTITLE}", TestName = "So is a character of traditional Chinese")]
        [TestCase("\u811A\u672CC:\\Invented", TestName = "So is a drive directly behind such a character")]
        public void A_text_KeePass_may_show_as_a_placeholder_is_refused(string text)
        {
            Assert.That(Placeholders.In(text, Announced), Is.False, "it holds none as it is");
            Assert.That(Refusal(text, WrittenTextKind.Lines), Is.EqualTo(WrittenText.PlaceholderError));
        }

        [TestCase("\u811A\u672C C:\\Invented", TestName = "A drive with a space ahead of it is kept")]
        [TestCase("\u5907\u4EFD\u5230C:\\Invented", TestName = "So is a drive behind another character of Chinese")]
        [TestCase("{TIT\u00E9LE}", TestName = "So is a name with a letter beyond ASCII in it")]
        [TestCase("<b>Title</b>: {invented}", TestName = "So is a note with bold text in it")]
        public void An_ordinary_text_stays_ordinary_however_KeePass_shows_it(string text)
        {
            Assert.That(Refusal(text, WrittenTextKind.Lines), Is.Null);
        }

        [Test]
        public void A_text_that_is_absent_is_refused_for_nothing()
        {
            Assert.That(Refusal(null, WrittenTextKind.Line), Is.Null);
        }

        [Test]
        public void The_kind_of_an_entry_s_string_follows_from_its_name()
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
