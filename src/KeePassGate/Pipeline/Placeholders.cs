using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KeePassGate.Pipeline
{
    // Placeholders of KeePass's own, named the way KeePass names them, and the letters a field
    // reference names a field by.
    // cspell:ignore APPDIR CONV DIRSEP DOCDIR GOOGLECHROME GROUPPATH HMACOTP INTERNETEXPLORER
    // cspell:ignore NEWPASSWORD PICKCHARS PICKPASSWORDCHARS RMVSCM SELPATH TIMEOTP USERINFO
    // cspell:ignore TUPANI TUPANOI

    /// <summary>
    /// Whether KeePass would replace something in a text or act on it: a placeholder, a reference
    /// to another entry, a comment or an environment variable.
    /// </summary>
    /// <remarks>
    /// The search KeePass makes, made before the text is stored, `DESIGN.md` §146. `TESTING.md` has
    /// what to compare when KeePass moves.
    /// </remarks>
    internal static class Placeholders
    {
        /// <summary>
        /// The strings KeePass searches a text for, ignoring case, except those it hands out
        /// itself. `{S:` is a field by its name, `{C:` a comment, and a reference stands here in
        /// each of its forms, as far as `{REF:P@I:`.
        /// </summary>
        /// <remarks>
        /// A placeholder that takes parameters stands here without the brace that closes it. Some
        /// take effect without it, and for the others it may stand in another text, since KeePass
        /// joins some texts before it searches them.
        /// </remarks>
        internal static readonly string[] Known = new[]
        {
            "{UUID}", "{PASSWORD_ENC}",
            "{GROUP}", "{GROUP_PATH}", "{GROUPPATH}", "{GROUP_NOTES}",
            "{GROUP_SEL}", "{GROUP_SEL_PATH}", "{GROUP_SELPATH}", "{GROUP_SEL_NOTES}",
            "{DB_PATH}", "{DB_DIR}", "{DB_NAME}", "{DB_BASENAME}", "{DB_EXT}", "{DOCDIR}",
            "{APPDIR}", "{ENV_DIRSEP}", "{ENV_PROGRAMFILES_X86}",
            "{INTERNETEXPLORER}", "{FIREFOX}", "{OPERA}", "{GOOGLECHROME}", "{SAFARI}", "{EDGE}",
            "{DT_SIMPLE}", "{DT_YEAR}", "{DT_MONTH}", "{DT_DAY}", "{DT_HOUR}", "{DT_MINUTE}", "{DT_SECOND}",
            "{DT_UTC_SIMPLE}", "{DT_UTC_YEAR}", "{DT_UTC_MONTH}", "{DT_UTC_DAY}", "{DT_UTC_HOUR}",
            "{DT_UTC_MINUTE}", "{DT_UTC_SECOND}",
            "{URL:RMVSCM}", "{URL:SCM}", "{URL:HOST}", "{URL:PORT}", "{URL:PATH}", "{URL:QUERY}",
            "{URL:USERINFO}", "{URL:USERNAME}", "{URL:PASSWORD}",
            "{BASE}", "{BASE:RMVSCM}", "{BASE:SCM}", "{BASE:HOST}", "{BASE:PORT}", "{BASE:PATH}", "{BASE:QUERY}",
            "{BASE:USERINFO}", "{BASE:USERNAME}", "{BASE:PASSWORD}",
            "{CLIPBOARD}", "{CLEARFIELD}", "{NEWPASSWORD}", "{HMACOTP}", "{TIMEOTP}", "{PICKFIELD}",
            "{S:", "{C:", "{CMD:", "{T-CONV:", "{T-REPLACE-RX:", "{CLIPBOARD-SET:", "{NEWPASSWORD:",
            "{PICKCHARS", "{PICKPASSWORDCHARS",
        }
        .Concat("TUPANI".SelectMany(wanted => "TUPANOI".Select(found => "{REF:" + wanted + "@" + found + ":")))
        .ToArray();

        /// <summary>A placeholder KeePass hands out, up to its closing brace or its first colon.</summary>
        private static readonly Regex Announced = new Regex(@"^\{[A-Za-z][^:}]*[:}]?", RegexOptions.CultureInvariant);

        /// <summary>
        /// A whole character of an address encoded in UTF-8, such as `%20` or `%C3%A4`, `H`
        /// standing for a hexadecimal digit.
        /// </summary>
        private static readonly Regex Encoded = new Regex(
            "%(?:[0-7]H|[CDcd]H%[89ABab]H|[Ee]H(?:%[89ABab]H){2}|[Ff][0-7](?:%[89ABab]H){3})".Replace("H", "[0-9A-Fa-f]"),
            RegexOptions.CultureInvariant);

        /// <summary>A name between two percent signs that looks like an environment variable's.</summary>
        /// <remarks>
        /// Parentheses are Windows' own, in `ProgramFiles(x86)`. A name of one or two characters is
        /// left to formats such as `%Y%m%d`.
        /// </remarks>
        private static readonly Regex Variable = new Regex("%[A-Za-z_][A-Za-z0-9_()-]{2,}%", RegexOptions.CultureInvariant);

        /// <summary>Whether the text holds one of the strings, or a name between two percent signs.</summary>
        /// <param name="announced">The placeholders KeePass hands out itself, `IVault.AnnouncedPlaceholders`.</param>
        /// <remarks>
        /// An encoded character is taken for a percent sign and a space, so that it ends a name
        /// before it and begins none.
        /// </remarks>
        public static bool In(string text, IReadOnlyCollection<string> announced)
        {
            return (text.IndexOf('{') >= 0
                    && Known.Concat(Searched(announced)).Any(known => text.IndexOf(known, StringComparison.OrdinalIgnoreCase) >= 0))
                   || Variable.IsMatch(Encoded.Replace(text, "% "));
        }

        /// <summary>
        /// The strings to search a text for, taken from the placeholders KeePass hands out.
        /// </summary>
        /// <remarks>
        /// A placeholder that does not begin with a brace and a letter is left out, because other
        /// plugins write into that list and KeePass holds them to nothing: a colon alone, put there
        /// by mistake, would refuse all JSON.
        /// </remarks>
        private static IEnumerable<string> Searched(IReadOnlyCollection<string> announced)
        {
            return announced
                .Select(placeholder => Announced.Match(placeholder ?? string.Empty).Value)
                .Where(placeholder => placeholder.Length > 0);
        }
    }
}
