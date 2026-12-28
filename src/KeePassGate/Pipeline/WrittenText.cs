using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace KeePassGate.Pipeline
{
    /// <summary>
    /// Whether KeePass treats a text a client writes as a single line or as several, which decides
    /// what the text may hold.
    /// </summary>
    internal enum WrittenTextKind
    {
        /// <summary>Text over several lines: notes, and the value of a custom field.</summary>
        Lines,

        /// <summary>
        /// A single line: a title, a user name, a password, a URL, and the name of a group, a
        /// custom field or an attachment.
        /// </summary>
        Line,
    }

    /// <summary>
    /// Decides what a text a client writes may hold, so that the operator's KeePass shows, copies,
    /// types, opens and prints it as it was written and does nothing else with it, `DESIGN.md`
    /// §146.
    /// </summary>
    /// <remarks>
    /// Joiners, selectors and direction marks are kept, in one line as in several, since some
    /// scripts and many emoji are written with them. The handlers hold the name of a field or an
    /// attachment to more than this.
    /// </remarks>
    internal static class WrittenText
    {
        /// <summary>The word a `400` carries for a text KeePass would evaluate, `openapi.yaml` §516.</summary>
        public const string PlaceholderError = "placeholder";

        /// <summary>The word a `400` carries for a character the text may not hold.</summary>
        public const string ControlCharacterError = "control character";

        /// <summary>
        /// The names KeePass gives the strings of an entry its own dialog shows in a box of one
        /// line.
        /// </summary>
        private static readonly string[] OneLine = { "Title", "UserName", "Password", "URL" };

        /// <summary>
        /// The parts of a text the pane under KeePass's entry list leaves out: the tags for bold,
        /// italic and underlined text, and U+FFFD.
        /// </summary>
        private static readonly Regex LeftOut = new Regex("</?[biu]>|\uFFFD", RegexOptions.CultureInvariant);

        /// <summary>
        /// The characters that pane may show as a brace, about 300: in the code page of Japanese or
        /// of simplified or traditional Chinese each is two bytes, and the second is the byte of a
        /// brace.
        /// </summary>
        private static readonly HashSet<char> ShownAsABrace = new HashSet<char>(
            new[] { 932, 936, 950 }.Select(page => Encoding.GetEncoding(page)).SelectMany(page =>
                Enumerable.Range(0x80, 0xFFFF - 0x7F).Select(code => (char)code).Where(character =>
                {
                    var bytes = page.GetBytes(new[] { character });
                    return bytes.Length == 2 && bytes[1] == '{';
                })));

        /// <summary>The kind of text that an entry's string of this name holds.</summary>
        /// <remarks>
        /// Asked as KeePass's own dictionary of strings compares names, by the default comparer in
        /// the culture of the thread, which `GateListener` makes KeePass's, so that a spelling
        /// KeePass reads the password out of is held to what the password is held to.
        /// </remarks>
        public static WrittenTextKind KindOf(string field)
        {
            return OneLine.Any(standard => Comparer<string>.Default.Compare(field, standard) == 0)
                ? WrittenTextKind.Line
                : WrittenTextKind.Lines;
        }

        /// <summary>
        /// The word this text is refused with, or null for a text that may be stored and for a
        /// text that is absent.
        /// </summary>
        /// <param name="announced">
        /// The placeholders KeePass hands out itself, as <see cref="Placeholders.In"/> takes them.
        /// </param>
        public static string Refusal(string text, WrittenTextKind kind, IReadOnlyCollection<string> announced)
        {
            if (text == null)
            {
                return null;
            }

            if (!text.All(kind == WrittenTextKind.Lines ? (Func<char, bool>)FitsLines : FitsALine))
            {
                return ControlCharacterError;
            }

            return Placeholders.In(InThePane(text), announced) ? PlaceholderError : null;
        }

        /// <summary>A text as the pane under KeePass's entry list may show it.</summary>
        /// <remarks>
        /// A click on a link there has KeePass evaluate the link as the pane shows it,
        /// `FINDINGS.md` section 27. A character that may be shown as a brace is taken for a brace
        /// wherever it stands, and every other keeps its place, so what KeePass finds in the text
        /// as it is stored is found in this as well, but for what `DESIGN.md` §146 gives up.
        /// </remarks>
        private static string InThePane(string text)
        {
            return new string(LeftOut.Replace(text, string.Empty)
                .Select(character => ShownAsABrace.Contains(character) ? '{' : character)
                .ToArray());
        }

        /// <summary>Whether a character may stand in a text over several lines.</summary>
        /// <remarks>
        /// U+F020 to U+F0FF are where Windows keeps the characters of a symbol font. That pane
        /// shows each as an ASCII or Latin character and changes what follows it, so what it makes
        /// of the text cannot be told.
        /// </remarks>
        private static bool FitsLines(char character)
        {
            return (!char.IsControl(character) || character == '\n' || character == '\r' || character == '\t')
                   && (character < '\uF020' || character > '\uF0FF');
        }

        /// <summary>Whether a character may stand in a text of one line.</summary>
        /// <remarks>
        /// Beside every control character, the line and the paragraph separator, which end a line
        /// where a program honors them, and the characters that embed or isolate a direction or
        /// override it, with which an address is drawn as another address.
        /// </remarks>
        private static bool FitsALine(char character)
        {
            return FitsLines(character)
                   && !char.IsControl(character)
                   && character != '\u2028' && character != '\u2029'
                   && (character < '\u202A' || character > '\u202E')
                   && (character < '\u2066' || character > '\u2069');
        }
    }
}
