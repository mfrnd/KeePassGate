using System;
using System.Collections.Generic;
using System.Linq;

namespace KeePassGate.Pipeline
{
    /// <summary>What a text a client writes is to KeePass, which decides what the text may hold.</summary>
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
    /// What a text a client writes may hold, so that the operator's KeePass shows it and types it
    /// as it was written, `DESIGN.md` §146.
    /// </summary>
    /// <remarks>
    /// Joiners, selectors and direction marks are kept, in one line as in several, since some
    /// scripts and many emoji are written with them. The handlers hold the name of a field or an
    /// attachment to more than this.
    /// </remarks>
    internal static class WrittenText
    {
        /// <summary>The word a `400` carries for a character the text may not hold, `openapi.yaml` §516.</summary>
        public const string ControlCharacterError = "control character";

        /// <summary>
        /// The names KeePass gives the strings of an entry its own dialog shows in a box of one
        /// line.
        /// </summary>
        private static readonly string[] OneLine = { "Title", "UserName", "Password", "URL" };

        /// <summary>What the string of an entry under this name is.</summary>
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
        public static string Refusal(string text, WrittenTextKind kind)
        {
            return text == null || text.All(kind == WrittenTextKind.Lines ? (Func<char, bool>)FitsLines : FitsALine)
                ? null
                : ControlCharacterError;
        }

        /// <summary>Whether a character may stand in a text over several lines.</summary>
        private static bool FitsLines(char character)
        {
            return !char.IsControl(character) || character == '\n' || character == '\r' || character == '\t';
        }

        /// <summary>Whether a character may stand in a text of one line.</summary>
        /// <remarks>
        /// Beside every control character, the line and the paragraph separator, which end a line
        /// where a program honors them, and the characters that embed or isolate a direction or
        /// override it, with which an address is drawn as another address.
        /// </remarks>
        private static bool FitsALine(char character)
        {
            return !char.IsControl(character)
                   && character != '\u2028' && character != '\u2029'
                   && (character < '\u202A' || character > '\u202E')
                   && (character < '\u2066' || character > '\u2069');
        }
    }
}
