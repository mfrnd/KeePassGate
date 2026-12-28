using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using KeePass.Forms;
using KeePass.UI;
using KeePass.Util.Spr;
using KeePassGate.Bridge;
using KeePassGate.Pipeline;
using KeePassGate.Testing;
using KeePassLib;
using KeePassLib.Delegates;
using KeePassLib.Security;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    // A key of KeePass's own, named the way KeePass names it.
    // cspell:ignore VKEY

    /// <summary>
    /// The plugin's check held to KeePass itself: a text the plugin lets through is a text KeePass
    /// leaves alone.
    /// </summary>
    /// <remarks>
    /// **Only texts the plugin lets through are evaluated.** What it refuses can start a program or
    /// change a password, and neither belongs in a test.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class PlaceholdersAgainstKeePassTests
    {
        /// <summary>
        /// Texts after which the box KeePass's pane is made of takes some characters of the East
        /// Asian scripts for the two bytes a code page has for them, and shows those.
        /// </summary>
        private static readonly string[] Turning =
        {
            "\u061Cb\u9184\u2014", "\u5748\u067A\u051B\u8FF9\u7E08", "\u063F \u30A4\u201D",
        };

        private TemporaryDatabase _database;
        private PwEntry _entry;
        private KdbxVault _vault;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _entry = new PwEntry(true, true);
            foreach (var field in PwDefs.GetStandardFields())
            {
                _entry.Strings.Set(field, new ProtectedString(field == PwDefs.PasswordField, "invented " + field));
            }

            _database.RootGroup.AddEntry(_entry, true);
            _vault = new KdbxVault(_database.Database, null, TestTags.Fixed, null);
        }

        [TearDown]
        public void TearDown()
        {
            _database.Dispose();
        }

        [Test]
        public void A_text_the_plugin_lets_through_comes_out_of_KeePass_as_it_went_in()
        {
            // Random mixtures of KeePass's placeholders and pieces of them, each in the four ways
            // KeePass evaluates a field: as it copies or opens it, as it prints it, as it shows it
            // beside the list, and as it types it. The variables have a test of their own below.
            var pieces = Known()
                .Concat(new[] { "{TAB}", "{DELAY 50}", "{VKEY 13}", "{", "}", ":", "/", "@", "x", " ", "}}", "{{", "~", "+(", ")" })
                .ToArray();
            var random = new Random(20261223);
            var refused = 0;

            for (var kept = 0; kept < 20000; kept++)
            {
                Leaves(LetThrough(random, pieces, WrittenTextKind.Line, ref refused));
            }

            Assert.That(refused, Is.GreaterThan(5000), "a mixture that is hardly ever refused comes nowhere near the border");
        }

        [Test]
        public void Texts_KeePass_joins_make_no_placeholder_together()
        {
            // KeePass evaluates the text of the cell an entry is dragged by, which for two columns
            // of its list is made of several names: those of the entry's attachments and those of
            // the groups above it. And the URLs of several entries copied together are one text,
            // which it evaluates with no entry at all. Two texts the plugin lets through, joined
            // each way.
            var outer = new PwGroup(true, true);
            var inner = new PwGroup(true, true);
            _database.RootGroup.AddGroup(outer, true);
            outer.AddGroup(inner, true);

            var pieces = Known()
                .Concat(new[] { "{REF:P@", "I:x}", "}", "{", "x", ", ", "PASSWORD}", ":" })
                .ToArray();
            var random = new Random(20261224);
            var refused = 0;

            for (var kept = 0; kept < 5000; kept++)
            {
                var texts = new[]
                {
                    LetThrough(random, pieces, WrittenTextKind.Line, ref refused),
                    LetThrough(random, pieces, WrittenTextKind.Line, ref refused),
                };

                _entry.Binaries.Clear();
                foreach (var text in texts)
                {
                    _entry.Binaries.Set(text, new ProtectedBinary(false, new byte[] { 1 }));
                }

                outer.Name = texts[0];
                inner.Name = texts[1];

                Leaves(_entry.Binaries.KeysToString(), _entry);
                Leaves(inner.GetFullPath(" \u2192 ", false), _entry);
                Leaves(string.Join(Environment.NewLine, texts), null);
            }

            Assert.That(refused, Is.GreaterThan(5000), "a mixture that is hardly ever refused comes nowhere near the border");
        }

        [Test]
        [NonParallelizable]
        public void KeePass_replaces_a_name_the_plugin_lets_through_only_behind_an_encoded_character_it_completes()
        {
            // Every text of up to six of these pieces, two of which spell an i with an acute accent
            // in an address. KeePass is asked while the process has a variable for each name of
            // three characters and more in them, as some other computer may.
            var pieces = new[] { string.Empty, "%", "C3", "AD", "MIN", "_" };
            var texts = new List<string> { string.Empty };
            for (var n = 0; n < 6; n++)
            {
                texts = texts.SelectMany(text => pieces.Select(piece => text + piece)).Distinct().ToList();
            }

            var names = texts.Where(text => text.Length > 2 && text.Length < 9 && text.IndexOf('%') < 0).ToList();
            var stored = texts.Where(text => !Refuses(text, WrittenTextKind.Line)).ToList();
            var replaced = new List<string>();
            foreach (var name in names)
            {
                Environment.SetEnvironmentVariable(name, "invented");
            }

            try
            {
                foreach (var text in stored)
                {
                    var context = new SprContext(_entry, _database.Database, SprCompileFlags.All);
                    if (SprEngine.Compile(text, context) != text)
                    {
                        replaced.Add(text);
                    }
                }
            }
            finally
            {
                foreach (var name in names)
                {
                    Environment.SetEnvironmentVariable(name, null);
                }
            }

            Assert.That(replaced, Is.Not.Empty.And.All.Match("%C3%AD[^%]+%"), "`DESIGN.md` §146 accepts these");
            Assert.That(texts.Count - stored.Count, Is.GreaterThan(1000), "texts that are hardly ever refused come nowhere near the border");
        }

        [Test]
        public void The_pane_makes_no_placeholder_of_texts_the_plugin_lets_through()
        {
            // A click on a link in the pane under KeePass's entry list evaluates the link as the
            // pane shows it, and a link can run from one field into the next. So everything the
            // pane shows is handed to KeePass as one text here, for entries and groups made of
            // mixtures the plugin lets through: pieces of placeholders and of a name between
            // percent signs, with format tags and characters between them that the pane leaves out
            // or shows as others. The names of a field and an attachment are made of the pieces the
            // gate takes in a name.
            var pieces = new[]
                {
                    "{TITLE}", "{TIT", "LE}", "TITLE}", "{REF:N@I:", "REF:N@", "I:0}", "{S:", "S:Invented}", "{C:", "C:", "{", "}",
                    "%INVENTED%", "%IN", "VENTED%", "%", "x", " ", ", ", "https://service.invalid/?",
                    "<b>", "</b>", "<i></i>", "<u>", "\uFFFD", "\uF07B", "\uF07D", "\u5007", "\u30DC", "\u53FB",
                }
                .Concat(Turning)
                .ToArray();
            var names = pieces.Where(piece => piece.IndexOfAny(new[] { '{', '}', '\u061C' }) < 0).ToArray();
            var name = "Invented";
            var random = new Random(20261225);
            var refused = 0;

            using (var pane = new Pane())
            {
                for (var n = 0; n < 500; n++)
                {
                    _entry.Strings.Remove(name);
                    name = LetThrough(random, names, WrittenTextKind.Line, ref refused);
                    _entry.Binaries.Clear();
                    _entry.Binaries.Set(LetThrough(random, names, WrittenTextKind.Line, ref refused), new ProtectedBinary(false, new byte[] { 1 }));
                    foreach (var field in new[] { PwDefs.TitleField, PwDefs.UserNameField, PwDefs.UrlField, PwDefs.NotesField, name })
                    {
                        _entry.Strings.Set(
                            field, new ProtectedString(false, LetThrough(random, pieces, WrittenText.KindOf(field), ref refused)));
                    }

                    _database.RootGroup.Name = LetThrough(random, pieces, WrittenTextKind.Line, ref refused);
                    _database.RootGroup.Notes = LetThrough(random, pieces, WrittenTextKind.Lines, ref refused);

                    foreach (var shown in new[] { pane.Of(_entry), pane.Of(_database.RootGroup) })
                    {
                        Assert.That(Placeholders.In(shown, _vault.AnnouncedPlaceholders), Is.False, shown);
                        Leaves(shown, _entry);
                    }
                }
            }

            Assert.That(refused, Is.GreaterThan(1000), "a mixture that is hardly ever refused comes nowhere near the border");
        }

        [Test]
        public void No_character_makes_a_placeholder_in_the_pane_that_the_plugin_does_not_see()
        {
            // Every character of the first plane that may be stored: inside a placeholder, and
            // ahead of the rest of a placeholder after a text that makes the box the pane is made
            // of show some characters as two. The two separators are left out, since they are shown
            // as the line breaks that tell the texts apart here.
            var characters = Enumerable.Range(0x80, 0xFFFE - 0x80)
                .Select(code => (char)code)
                .Where(character => !char.IsSurrogate(character) && character != '\u2028' && character != '\u2029')
                .Where(character => !Refuses("a" + character, WrittenTextKind.Lines))
                .ToList();

            using (var pane = new Pane())
            {
                for (var at = 0; at < characters.Count; at += 256)
                {
                    var texts = characters.Skip(at).Take(256)
                        .SelectMany(character => new[] { "{TIT" + character + "LE}", Turning[0] + character + "TITLE}" })
                        .ToArray();
                    var shown = pane.Of(string.Join("\n", texts)).Split('\n');

                    Assert.That(shown, Has.Length.EqualTo(texts.Length));
                    Assert.That(
                        texts.Where((text, n) => Placeholders.In(shown[n], _vault.AnnouncedPlaceholders) && !Refuses(text, WrittenTextKind.Lines)),
                        Is.Empty);
                }
            }
        }

        [Test]
        public void The_pane_leaves_out_no_tag_the_plugin_keeps()
        {
            using (var pane = new Pane())
            {
                foreach (var letter in Enumerable.Range('a', 26).Concat(Enumerable.Range('A', 26)).Select(code => (char)code))
                {
                    foreach (var tag in new[] { "<" + letter + ">", "</" + letter + ">" })
                    {
                        var text = "{TIT" + tag + "LE}";
                        _entry.Strings.Set(PwDefs.NotesField, new ProtectedString(false, text));

                        Assert.That(pane.Of(_entry).Contains("{TITLE}"), Is.EqualTo(Refuses(text, WrittenTextKind.Lines)), tag);
                    }
                }
            }
        }

        [Test]
        public void The_placeholders_KeePass_announces_are_read_at_each_write()
        {
            // The names of the five fields, and the list KeePass asks plugins to put their
            // placeholders into.
            var fields = new[] { "{Title}", "{UserName}", "{Password}", "{URL}", "{Notes}" };
            Assert.That(_vault.AnnouncedPlaceholders, Is.EqualTo(fields.Concat(SprEngine.FilterPlaceholderHints)));

            SprEngine.FilterPlaceholderHints.Add("{INVENTED}");
            try
            {
                Assert.That(Refuses("an {invented}", WrittenTextKind.Line), Is.True);
            }
            finally
            {
                SprEngine.FilterPlaceholderHints.Remove("{INVENTED}");
            }

            Assert.That(Refuses("an {invented}", WrittenTextKind.Line), Is.False);
        }

        [Test]
        public void A_plugin_changing_the_list_meanwhile_disturbs_no_write()
        {
            // KeePass's list is changed on its own thread as plugins load and go, and read on a
            // connection's.
            var changes = 0;
            using (var stop = new ManualResetEventSlim())
            {
                var changing = new Thread(() =>
                {
                    while (!stop.IsSet)
                    {
                        SprEngine.FilterPlaceholderHints.Add("{INVENTED}");
                        SprEngine.FilterPlaceholderHints.Remove("{INVENTED}");
                        Interlocked.Increment(ref changes);
                    }
                });
                changing.Start();
                try
                {
                    // Until the list has changed often enough as well, or the reads could all have
                    // gone by before the thread that changes it ran.
                    for (var n = 0; n < 200000 || Volatile.Read(ref changes) < 10000; n++)
                    {
                        Assert.That(_vault.AnnouncedPlaceholders, Has.Count.GreaterThanOrEqualTo(5));
                    }
                }
                finally
                {
                    stop.Set();
                    changing.Join();
                }
            }

            Assert.That(_vault.AnnouncedPlaceholders, Has.None.EqualTo("{INVENTED}"));
        }

        /// <summary>Every string the plugin searches a text for.</summary>
        private IEnumerable<string> Known()
        {
            return Placeholders.Known.Concat(_vault.AnnouncedPlaceholders);
        }

        private bool Refuses(string text, WrittenTextKind kind)
        {
            return WrittenText.Refusal(text, kind, _vault.AnnouncedPlaceholders) != null;
        }

        /// <summary>A mixture of these pieces that the plugin lets a client write.</summary>
        private string LetThrough(Random random, string[] pieces, WrittenTextKind kind, ref int refused)
        {
            for (; ; refused++)
            {
                var text = Mixture(random, pieces);
                if (!Refuses(text, kind))
                {
                    return text;
                }
            }
        }

        /// <summary>
        /// Holds KeePass to making nothing of a joined text, as it copies, drags or opens it for
        /// this entry, or for none.
        /// </summary>
        private void Leaves(string text, PwEntry entry)
        {
            var context = new SprContext(entry, entry == null ? null : _database.Database, SprCompileFlags.All);
            Assert.That(SprEngine.Compile(text, context), Is.EqualTo(text));
            Assert.That(_entry.Strings.ReadSafe(PwDefs.PasswordField), Is.EqualTo("invented Password"), text);
        }

        /// <summary>Holds KeePass to making nothing of a text, in each way it evaluates a field.</summary>
        private void Leaves(string text)
        {
            _entry.Strings.Set(PwDefs.UserNameField, new ProtectedString(false, text));

            foreach (var flags in new[] { SprCompileFlags.All, SprCompileFlags.NonActive, SprCompileFlags.Deref })
            {
                Assert.That(
                    SprEngine.Compile(text, new SprContext(_entry, _database.Database, flags)), Is.EqualTo(text), flags.ToString());
            }

            var typed = SprEngine.Compile(
                PwDefs.DefaultAutoTypeSequence, new SprContext(_entry, _database.Database, SprCompileFlags.All, true, false));
            Assert.That(typed, Is.EqualTo(Escaped(text) + "{TAB}invented Password{ENTER}"), text);
            Assert.That(_entry.Strings.ReadSafe(PwDefs.PasswordField), Is.EqualTo("invented Password"), text);
        }

        /// <summary>A text as a sequence spells it, the characters a sequence gives a meaning to in braces.</summary>
        private static string Escaped(string text)
        {
            return string.Concat(text.Select(
                character => "{}[]()+^%~".IndexOf(character) >= 0 ? "{" + character + "}" : character.ToString()));
        }

        /// <summary>Up to five of these pieces after one another, a third of them whole and the others cut.</summary>
        private static string Mixture(Random random, string[] pieces)
        {
            var text = new StringBuilder();
            for (var part = random.Next(1, 6); part > 0; part--)
            {
                var piece = pieces[random.Next(pieces.Length)];
                var from = random.Next(2) == 0 ? 0 : random.Next(piece.Length);
                text.Append(piece, from, from == 0 && random.Next(3) > 0 ? piece.Length : random.Next(1, piece.Length - from + 1));
            }

            return text.ToString();
        }

        /// <summary>The pane under KeePass's entry list, filled by KeePass's own code.</summary>
        private sealed class Pane : IDisposable
        {
            private readonly MainForm _form = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));

            private readonly CustomRichTextBoxEx _box =
                new CustomRichTextBoxEx { DetectUrls = false, HideSelection = true, Size = new Size(654, 83) };

            public Pane()
            {
                // KeePass's main window without its constructor, which would open a window: what
                // fills the pane asks it only for the open databases.
                typeof(MainForm).GetField("m_docMgr", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_form, new DocumentManagerEx());
                _box.CreateControl();
            }

            public void Dispose()
            {
                _box.Dispose();
            }

            /// <summary>The pane's text while this entry is selected.</summary>
            public string Of(PwEntry entry)
            {
                GAction<string, string> link = (before, text) => { };
                return Of("BuildEntryDetails", entry, ". ", ".", link);
            }

            /// <summary>
            /// The pane's text for a group while none of its entries is selected.
            /// </summary>
            public string Of(PwGroup group)
            {
                return Of("BuildGroupDetails", group, ". ", ".");
            }

            /// <summary>The pane's text for a text on its own.</summary>
            public string Of(string text)
            {
                var builder = Builder();
                builder.Append(text);
                builder.Build(_box);
                return _box.Text;
            }

            private string Of(string method, params object[] arguments)
            {
                var fill = typeof(MainForm).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.That(fill, Is.Not.Null, "KeePass fills the pane some other way");

                var builder = Builder();
                fill.Invoke(_form, new object[] { builder }.Concat(arguments).ToArray());
                builder.Build(_box);
                return _box.Text;
            }

            private static RichTextBuilder Builder()
            {
                return new RichTextBuilder { DefaultFont = SystemFonts.DefaultFont };
            }
        }
    }
}
