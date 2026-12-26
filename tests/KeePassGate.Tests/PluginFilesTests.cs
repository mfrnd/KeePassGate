using System;
using System.IO;
using System.Security.AccessControl;
using System.Text;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The file the audit or the log appends to, as two KeePass processes of one account write it
    /// and set it aside, and what `PluginFiles.EndsInsideLine` answers about it, which decides
    /// whether a pass begins with a line break.
    /// </summary>
    [TestFixture]
    public sealed class PluginFilesTests
    {
        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_directory, true);
        }

        [Test]
        public void Two_that_append_at_the_same_time_each_write_at_the_end()
        {
            // Both opened before either writes. A handle with every write right would write at the
            // end it found as it was opened, over the other's line, and a handle that shares the
            // file for reading alone would keep the other out.
            var path = Paths.Join(_directory, "audit.jsonl");
            using (var one = PluginFiles.Appending(path))
            using (var other = PluginFiles.Appending(path))
            {
                Write(one, "the first of one\n");
                Write(other, "of the other\n");
                Write(one, "the second of one\n");
            }

            Assert.That(File.ReadAllText(path), Is.EqualTo("the first of one\nof the other\nthe second of one\n"));
        }

        [Test]
        public void A_file_set_aside_under_an_append_keeps_what_the_append_writes()
        {
            var path = Paths.Join(_directory, "audit.jsonl");
            File.WriteAllText(path + ".1", "of long ago\n");
            using (var open = PluginFiles.Appending(path))
            {
                Write(open, "before\n");
                PluginFiles.SetAside(path, 1);
                Write(open, "after\n");
                PluginFiles.Append(path, Encoding.ASCII.GetBytes("new\n"));
            }

            Assert.That(File.ReadAllText(path + ".1"), Is.EqualTo("before\nafter\n"));
            Assert.That(File.ReadAllText(path), Is.EqualTo("new\n"));
        }

        [Test]
        public void A_file_below_its_bound_is_left_where_it_is()
        {
            var path = Paths.Join(_directory, "audit.jsonl");
            Assert.That(() => PluginFiles.SetAside(path, 4), Throws.Nothing, "and so is a file that is not there");

            File.WriteAllText(path, "new");
            PluginFiles.SetAside(path, 4);
            Assert.That(File.Exists(path + ".1"), Is.False);

            PluginFiles.SetAside(path, 3);
            Assert.That(File.Exists(path), Is.False);
            Assert.That(File.ReadAllText(path + ".1"), Is.EqualTo("new"));
        }

        [Test]
        public void A_file_another_process_began_since_the_look_is_not_set_aside()
        {
            var path = Paths.Join(_directory, "audit.jsonl");
            File.WriteAllText(path + ".1", "set aside by the other process\n");
            File.WriteAllText(path, "new");

            PluginFiles.Rename(path, 4);

            Assert.That(File.ReadAllText(path), Is.EqualTo("new"));
            Assert.That(File.ReadAllText(path + ".1"), Is.EqualTo("set aside by the other process\n"));
        }

        private static void Write(FileStream stream, string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        [TestCase("", false, TestName = "An empty file ends no line partway")]
        [TestCase("a whole line\n", false, TestName = "A file ending with a line feed ends no line partway")]
        [TestCase("a whole line\r\n", false, TestName = "A file ending with a return and a line feed ends no line partway")]
        [TestCase("a line cut sho", true, TestName = "A file ending with text ends a line partway")]
        [TestCase("a line cut at its return\r", true, TestName = "A file ending with a return alone ends a line partway")]
        public void A_file_that_can_be_read_is_answered_by_its_last_byte(string text, bool inside)
        {
            var path = Paths.Join(_directory, "audit.jsonl");
            File.WriteAllText(path, text);

            Assert.That(PluginFiles.EndsInsideLine(path, true), Is.EqualTo(inside));
            Assert.That(PluginFiles.EndsInsideLine(path, false), Is.EqualTo(inside),
                "whatever a file that cannot be read would be answered as");
        }

        [Test]
        public void A_file_that_is_not_there_ends_no_line_partway()
        {
            Assert.That(PluginFiles.EndsInsideLine(Paths.Join(_directory, "audit.jsonl"), true), Is.False,
                "in a directory that is there");
            Assert.That(PluginFiles.EndsInsideLine(Paths.Join(_directory, "gone", "audit.jsonl"), true), Is.False,
                "in a directory that is not");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_file_that_cannot_be_read_is_answered_as_its_caller_asks(bool unread)
        {
            // Under an append-only ACL, with what the file holds pointing the other way, so that
            // only the caller's answer gives the result asserted.
            var path = Paths.Join(_directory, "audit.jsonl");
            File.WriteAllText(path, unread ? "a whole line\n" : "a line cut sho");
            FileAcls.Allow(path, FileAcls.AppendOnly);

            try
            {
                Assert.That(PluginFiles.EndsInsideLine(path, unread), Is.EqualTo(unread));
            }
            finally
            {
                FileAcls.Allow(path, FileSystemRights.FullControl);
            }
        }
    }
}
