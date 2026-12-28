using System;
using System.Linq;
using KeePassGate.Pipeline;
using KeePassGate.Tests.Fakes;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    // Placeholders of KeePass's own and pieces of them.
    // cspell:ignore NEWPASSWORD

    /// <summary>
    /// The check that tells a text holding a string KeePass searches for, or the name of a
    /// variable, from an ordinary text.
    /// </summary>
    /// <remarks>
    /// These tests run without KeePass. `PlaceholdersAgainstKeePassTests` covers what KeePass
    /// itself makes of a text that passes.
    /// </remarks>
    [TestFixture]
    public sealed class PlaceholdersTests
    {
        private static bool In(string text)
        {
            return Placeholders.In(text, new FakeVault().AnnouncedPlaceholders);
        }

        [Test]
        public void Each_string_is_found_wherever_it_stands_and_in_any_case()
        {
            foreach (var known in Placeholders.Known.Concat(new FakeVault().AnnouncedPlaceholders))
            {
                foreach (var text in new[] { known, known.ToLowerInvariant(), "before " + known + " after", "{" + known })
                {
                    Assert.That(In(text), Is.True, text);
                }
            }
        }

        [TestCase("")]
        [TestCase("p{a}%w+(o)^r~d[!] {")]
        [TestCase("{}")]
        [TestCase("{{name}}")]
        [TestCase("${HOME}/bin")]
        [TestCase("/users/{id}/keys")]
        [TestCase("{url: 'x'}")]
        [TestCase("{0} of {1}")]
        [TestCase("{\"user\": \"alice\", \"roles\": [\"a\"]}")]
        [TestCase("{6B29FC40-CA47-1067-B31D-00DD010662DA}")]
        [TestCase("{ TITLE }")]
        [TestCase("{TITLES}")]
        [TestCase("{TITLE")]
        [TestCase("{T\u0131TLE}")]
        [TestCase("{NEWPASSWORD")]
        [TestCase("{URL:HOSTS}")]
        [TestCase("{REF:P@I;x}")]
        [TestCase("{ENTER}")]
        [TestCase("%")]
        [TestCase("100% of 50%")]
        [TestCase("% INVENTED%")]
        [TestCase("%ab%")]
        [TestCase("%Y-%m-%d %H%M%S")]
        [TestCase("%20%20%")]
        [TestCase("https://service.invalid/?q=a%20and%20b")]
        [TestCase("https://service.invalid/%C3%A4nderung%20x")]
        [TestCase("https://service.invalid/%E4%B8%ADabc%20x")]
        [TestCase("https://service.invalid/%C3%A9lan_(b)%20x")]
        [TestCase("https://service.invalid/%f0%90%8c%b0abc%20x")]
        [TestCase("50%\u306ECPU\u306860%")]
        public void No_placeholder_is_found_in_ordinary_text(string text)
        {
            Assert.That(In(text), Is.False);
        }

        [TestCase("%INVENTED_TOKEN%")]
        [TestCase("%invented-token%")]
        [TestCase("%_a1%")]
        [TestCase("%ProgramFiles(x86)%")]
        [TestCase("https://service.invalid/?a=%20b&k=%INVENTED%&c=%20d")]
        [TestCase("%41%ADMIN%")]
        [TestCase("%C3%A4%ADMIN%")]
        [TestCase("%E4%ADMIN%")]
        [TestCase("%ADMIN%C3%A4")]
        public void A_name_between_two_percent_signs_is_refused_for_its_look(string text)
        {
            Assert.That(In(text), Is.True);
        }

        [Test]
        public void No_address_encoded_in_UTF_8_is_taken_for_the_name_of_a_variable()
        {
            // Words of several scripts mixed with ASCII letters, encoded as a browser encodes them
            // and in lower case, as .NET Framework does, so that ASCII letters follow a last octet
            // of every kind and stand before the next.
            var scripts = new[]
            {
                new[] { 0xC0, 0x17F }, new[] { 0x391, 0x3C9 }, new[] { 0x410, 0x44F }, new[] { 0x5D0, 0x5EA },
                new[] { 0x620, 0x64A }, new[] { 0x3041, 0x30F6 }, new[] { 0x4E00, 0x9FA5 }, new[] { 0xAC00, 0xD7A3 },
                new[] { 0x10330, 0x1034A }, new[] { 0x20000, 0x2A6D6 },
            };
            const string letters = "ABCDEF" + "abcdef" + "xyz_- ";
            var random = new Random(20261224);
            for (var n = 0; n < 20000; n++)
            {
                var text = string.Concat(Enumerable.Range(0, random.Next(1, 20)).Select(character =>
                {
                    var script = scripts[random.Next(scripts.Length)];
                    return random.Next(3) == 0
                        ? char.ConvertFromUtf32(random.Next(script[0], script[1] + 1))
                        : letters[random.Next(letters.Length)].ToString();
                }));

                var address = Uri.EscapeDataString(text);
                Assert.That(In(address) || In(address.ToLowerInvariant()), Is.False, address);
            }
        }

        [Test]
        public void An_announced_placeholder_is_searched_for_as_far_as_its_end_or_its_parameters()
        {
            // Placeholders of other plugins, and what a plugin could put into that list by mistake,
            // which refuses nothing.
            var announced = new[] { "{INVENTED}", "{Other:Path}", "{OPEN", null, string.Empty, ":", "{", "{}", "{:}", "INVENTED", "%" };

            foreach (var text in new[] { "an {invented}", "{INVENTED}", "{OTHER:", "{other:x}", "{OPEN}" })
            {
                Assert.That(Placeholders.In(text, announced), Is.True, text);
                Assert.That(In(text), Is.False, text + " where nothing is announced");
            }

            foreach (var text in new[] { "{INVENTED", "INVENTED}", "{INVENTED2}", "{OTHERS:x}", "{", "{}", "{:}", "{\"a\": \"50%\"}" })
            {
                Assert.That(Placeholders.In(text, announced), Is.False, text);
            }
        }
    }
}
