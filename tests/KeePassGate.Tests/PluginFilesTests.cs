using System;
using System.IO;
using System.Security.AccessControl;
using KeePassGate.Diagnostics;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// What `PluginFiles.EndsInsideLine` answers about the file the audit or the log appends to,
    /// which decides whether a pass begins with a line break.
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
