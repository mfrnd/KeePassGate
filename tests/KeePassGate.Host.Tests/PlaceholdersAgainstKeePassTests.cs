using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using KeePass.Util.Spr;
using KeePassGate.Bridge;
using KeePassGate.Pipeline;
using KeePassGate.Testing;
using KeePassLib;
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
        public void What_KeePass_hands_out_itself_is_read_at_each_write()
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
    }
}
