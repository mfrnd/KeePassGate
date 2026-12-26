using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using KeePassGate.Testing;
using KeePassLib;
using KeePassLib.Security;
using KeePassLib.Utility;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// A command chosen from a KeePass menu that was open as a client's write began to save.
    /// </summary>
    /// <remarks>
    /// KeePass disables its window for a save, and an open menu stays open and takes the press.
    /// The command then changes the tree while the save writes it, behind the point the save has
    /// reached, so the file does not hold the change. The title bar has to show that.
    ///
    /// **The file the save writes gives the moment of the press**, and no wait does, so a fast
    /// machine and a slow one press at the same point of the save. The pointer rests on the command
    /// by then. Forty thousand entries leave more than half of the save for the press. KeePass's
    /// question about the deletion is a dialog inside the save, which stands still until it is
    /// answered, so a save seen under way beneath the question is the save the command went into.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class LiveMenuInsideASaveTests
    {
        private const string Target = "Target";
        private const string TargetUuid = "EE000000000000000000000000000100";
        private const string Command = "Delete Entry";

        /// <summary>
        /// The bytes the save has written once it is past the target, which it writes first. KeePass
        /// writes a header of a few hundred bytes and then blocks of 1 MiB, so a file longer
        /// than this holds a whole block, thousands of entries.
        /// </summary>
        private const long PastTheTarget = 64 * 1024;

        private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(45);

        private LiveSession _session;
        private bool _pressedInside;
        private string _timeline;
        private LiveReply _write;
        private string _titleAfter;
        private bool _inTheFile;
        private bool _inTheFileOnceSaved;

        [OneTimeSetUp]
        public void RunTheWholeSession()
        {
            _session = LiveSession.Begin(true);
            var keePass = _session.KeePass;

            keePass.FillWithInventedContent();
            keePass.Grant(("agent", "CRUSDLA"));
            keePass.KeepTemporaryFilesInside();
            keePass.ChangeTheStore(database =>
            {
                LiveRules.AddEntry(database.RootGroup, Target, TargetUuid);

                var bulk = new PwGroup(true, true, "Bulk", PwIcon.Folder);
                database.RootGroup.AddGroup(bulk, true);
                for (var n = 0; n < 40000; n++)
                {
                    var entry = new PwEntry(true, true);
                    entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "Bulk " + n));
                    entry.Strings.Set(PwDefs.PasswordField, new ProtectedString(true, "not-a-real-password-" + n));
                    entry.Strings.Set(PwDefs.NotesField, new ProtectedString(false, new string('x', 200)));
                    bulk.AddEntry(entry, true);
                }
            });

            using (var admitted = keePass.IssueClientCertificate("agent-fictitious"))
            {
                keePass.Admit(admitted, "agent");
                var name = keePass.NewGateName();

                var driver = KeePassDriver.Start(keePass);
                LivePairingTests.WaitUntilServing(keePass, driver);

                Keyboard.Front(driver.MainWindow);
                var list = Uia.WaitFor("the entry list", () => Uia.ById(driver.MainWindow, "m_lvEntries"));
                var row = Uia.WaitFor("the entry", () =>
                    Uia.Descendant(list, ControlType.DataItem, text => text == Target)
                    ?? Uia.Descendant(list, ControlType.ListItem, text => text == Target));

                // Read before the write begins, since reading the menu can take longer than the save.
                Mouse.RightClick(row);
                var command = Uia.WaitFor(Command, () => Item(keePass, Command)).Current.BoundingRectangle;
                TestNativeMethods.SetPhysicalCursorPos(
                    (int)(command.Left + (command.Width / 2)), (int)(command.Top + (command.Height / 2)));

                var clock = Stopwatch.StartNew();
                var write = Task.Run(() => LiveGateClient.Send(
                    keePass.Port, name, admitted, "PUT", "/entries/" + ThrowawayKeePass.BuildAgentUuid,
                    Bodies.Of(("Notes", "Invented"))));

                WaitWhile(() => !LiveSessionLockTests.Saving(keePass) && !write.IsCompleted);
                var began = clock.ElapsedMilliseconds;
                WaitWhile(() => LiveSessionLockTests.Written(keePass) < PastTheTarget && !write.IsCompleted);
                Mouse.Press();
                var pressed = clock.ElapsedMilliseconds;

                var question = Question(keePass);
                _pressedInside = LiveSessionLockTests.Saving(keePass);
                Yes(question);
                var answered = clock.ElapsedMilliseconds;
                WaitWhile(() => LiveSessionLockTests.Saving(keePass));
                _timeline = "from the start of the save, the press came after " + (pressed - began) +
                            " ms, the answer to the question after " + (answered - began) +
                            " ms and the end after " + (clock.ElapsedMilliseconds - began) + " ms";
                TestContext.Progress.WriteLine(_timeline);

                _write = write.Wait(SaveTimeout) ? write.Result : new LiveReply { Failure = "no answer in time" };
                _titleAfter = LiveRules.WaitForTitle(driver, true, TimeSpan.FromSeconds(10));
                _inTheFile = InTheRoot(keePass);

                LiveRules.Save(driver);
                _inTheFileOnceSaved = InTheRoot(keePass);

                driver.ShutDown();
                TestContext.Out.WriteLine(driver.Diagnostics);
            }

            TestContext.Out.WriteLine(keePass.ReadPluginLog());
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            LiveRules.PointerAway();
            if (_session != null)
            {
                _session.Dispose();
            }
        }

        [Test]
        public void The_write_is_answered_as_written_and_the_title_shows_the_other_change_as_unsaved()
        {
            Assume.That(_pressedInside, Is.True, "the command was not chosen while the save ran: " + _timeline);
            Assert.That(_write.Status, Is.EqualTo(200), _write.Failure ?? _write.Body);
            Assert.That(LiveRules.Marked(_titleAfter), Is.True, _titleAfter);
        }

        [Test]
        public void The_operator_s_own_save_brings_the_change_into_the_file()
        {
            Assume.That(_pressedInside, Is.True, "the command was not chosen while the save ran: " + _timeline);
            Assume.That(_inTheFile, Is.True, "the save had not reached the entry yet");
            Assert.That(_inTheFileOnceSaved, Is.False, "the entry deleted during the save is still where it was");
        }

        /// <summary>Whether the file still has the entry outside of the recycle bin.</summary>
        private static bool InTheRoot(ThrowawayKeePass keePass)
        {
            return LiveRules.FromTheFile(keePass.DatabasePath, database => database.RootGroup.Entries.Any(
                entry => entry.Uuid.Equals(new PwUuid(MemUtil.HexStringToByteArray(TargetUuid)))));
        }

        /// <summary>KeePass's question about the deletion.</summary>
        private static AutomationElement Question(ThrowawayKeePass keePass)
        {
            return Uia.WaitFor("the question about the deletion", () => NativeWindows.Visible(keePass.Process)
                .Where(window => !window.Title.StartsWith("throwaway", StringComparison.Ordinal))
                .Select(window => AutomationElement.FromHandle(window.Handle))
                .FirstOrDefault());
        }

        private static void Yes(AutomationElement question)
        {
            var yes = Uia.WaitFor("its Yes", () => Uia.Descendant(question, ControlType.Button, text => text == "Yes"));
            ((InvokePattern)yes.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }

        private static AutomationElement Item(ThrowawayKeePass keePass, string caption)
        {
            var items = AutomationElement.RootElement.FindAll(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ProcessIdProperty, keePass.Process.Id),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem)));
            return items.Cast<AutomationElement>().FirstOrDefault(
                item => item.Current.Name.Replace("&", string.Empty).Trim() == caption && !item.Current.IsOffscreen);
        }

        private static void WaitWhile(Func<bool> condition)
        {
            var until = DateTime.UtcNow + SaveTimeout;
            while (condition() && DateTime.UtcNow < until)
            {
                Thread.Sleep(5);
            }
        }
    }
}
