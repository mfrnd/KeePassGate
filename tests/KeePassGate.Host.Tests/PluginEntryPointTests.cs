using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using KeePass.Plugins;
using KeePass.UI;
using KeePassGate.Audit;
using KeePassGate.Diagnostics;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// What KeePass itself requires of a plugin, asserted against the compiled assembly rather
    /// than against the source. KeePass finds the entry point by name, so a rename that a
    /// compiler accepts happily produces a plugin that silently does nothing.
    /// </summary>
    [TestFixture]
    public sealed class PluginNamingTests
    {
        private static readonly Assembly Plugin = typeof(KeePassGateExt).Assembly;

        [Test]
        public void The_assembly_is_called_KeePassGate()
        {
            Assert.That(Plugin.GetName().Name, Is.EqualTo("KeePassGate"));
            Assert.That(Path.GetFileName(Plugin.Location), Is.EqualTo("KeePassGate.dll"));
        }

        [Test]
        public void It_holds_exactly_one_plugin_entry_point_and_it_is_named_for_the_file()
        {
            var entryPoints = Plugin.GetTypes()
                .Where(t => typeof(KeePass.Plugins.Plugin).IsAssignableFrom(t) && !t.IsAbstract)
                .ToList();

            Assert.That(entryPoints, Has.Count.EqualTo(1));

            // KeePass builds the type name from the file name as "<base>.<base>Ext", so the
            // namespace has to match the file as well as the class does.
            var baseName = Path.GetFileNameWithoutExtension(Plugin.Location);
            Assert.That(entryPoints[0].FullName, Is.EqualTo(baseName + "." + baseName + "Ext"));
            Assert.That(entryPoints[0].IsPublic, Is.True);
            Assert.That(entryPoints[0].GetConstructor(Type.EmptyTypes), Is.Not.Null,
                "KeePass instantiates the entry point with Activator.CreateInstance.");
        }

        [Test]
        public void KeePass_itself_can_find_and_construct_the_entry_point()
        {
            var manager = typeof(KeePass.Plugins.Plugin).Assembly.GetType("KeePass.Plugins.PluginManager", false);
            var create = manager == null
                ? null
                : manager.GetMethod("CreatePluginInstance",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            // Failed rather than ignored when it is gone: the KeePass this runs against is the release
            // the repository pins, which a machine cannot lack, so a release that renamed the call
            // KeePass makes for every plugin is a pin move this test has to stop.
            if (create == null)
            {
                Assert.Fail("The pinned KeePass no longer has PluginManager.CreatePluginInstance, which made every plugin.");
                return;
            }

            var baseName = Path.GetFileNameWithoutExtension(Plugin.Location);
            var instance = create.Invoke(null, new object[] { Plugin.Location, baseName });

            Assert.That(instance, Is.InstanceOf<KeePassGateExt>());
        }

        [Test]
        public void It_declares_the_product_name_KeePass_screens_on()
        {
            // KeePass reads the file's ProductName with FileVersionInfo before it opens the
            // assembly, and skips the file entirely if it does not match, without a message, an
            // error or an entry in its plugin list. This assertion is the difference between that
            // failure taking a minute and taking an evening.
            var product = (AssemblyProductAttribute)Attribute.GetCustomAttribute(
                Plugin, typeof(AssemblyProductAttribute));

            Assert.That(product, Is.Not.Null);
            Assert.That(product.Product, Is.EqualTo(RequiredProductName()));

            var onDisk = FileVersionInfo.GetVersionInfo(Plugin.Location);
            Assert.That(onDisk.ProductName, Is.EqualTo(RequiredProductName()),
                "The compiled file is what KeePass screens, not the attribute.");
        }

        /// <summary>
        /// Taken from the KeePass under test rather than written down here, so that a KeePass which
        /// ever changes the string fails this test rather than shipping a plugin that never loads.
        /// </summary>
        /// <remarks>
        /// And a KeePass that moves the string fails it too. It was ignored when the field was
        /// gone, so a pin move renaming it and changing the value left this tier green over a
        /// plugin KeePass would skip, and only the end to end tier would have caught it.
        /// </remarks>
        private static string RequiredProductName()
        {
            var appDefs = typeof(KeePass.Plugins.Plugin).Assembly.GetType("KeePass.App.AppDefs", false);
            var field = appDefs == null
                ? null
                : appDefs.GetField("PluginProductName", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            if (field == null)
            {
                Assert.Fail("The pinned KeePass no longer has AppDefs.PluginProductName, which it screens plugins on.");
                return null;
            }

            return (string)field.GetValue(null);
        }

        [Test]
        public void It_targets_the_framework_KeePass_runs_on()
        {
            var target = (System.Runtime.Versioning.TargetFrameworkAttribute)Attribute.GetCustomAttribute(
                Plugin, typeof(System.Runtime.Versioning.TargetFrameworkAttribute));

            Assert.That(target, Is.Not.Null);
            Assert.That(target.FrameworkName, Does.StartWith(".NETFramework,Version=v4."));
        }

        [Test]
        public void It_carries_a_version_KeePass_can_show_in_its_plugin_list()
        {
            Assert.That(Plugin.GetName().Version, Is.Not.EqualTo(new Version(0, 0, 0, 0)));
            Assert.That(GateVersion.Current, Does.Match(@"^\d+\.\d+\.\d+"));
        }

        [Test]
        public void It_names_the_commit_it_was_built_from_apart_from_its_version()
        {
            // The SDK appends the commit to the informational version after a plus sign, and the
            // status route answers the two as members of their own, so neither may carry the
            // other. None at all is a build from a tree that is not a repository.
            Assert.That(GateVersion.Current, Does.Not.Contain("+"));
            Assert.That(GateVersion.Revision, Does.Match("^([0-9a-f]{40})?$"), "a commit in full, or none");
        }
    }

    /// <summary>
    /// The entry point driven the way KeePass drives it: initialize, let a dialog open and close
    /// through the real window manager, terminate, and check that nothing of ours is left behind.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class PluginLifecycleTests
    {
        private KeePassGateExt _plugin;
        private string _logDirectory;
        private string _logWas;
        private string _auditWas;

        /// <summary>
        /// Points the plugin's log and audit at files of this fixture's own: every `Initialize`
        /// here writes to the log, and with nothing named that is the log of whoever runs the
        /// tests. The audit is named before anything here records to it, which only the test of
        /// its writer at the unload does.
        /// </summary>
        [OneTimeSetUp]
        public void KeepTheLogOutOfTheAccountsOwn()
        {
            _logWas = Environment.GetEnvironmentVariable(TraceGateLog.LogFileVariable);
            _auditWas = Environment.GetEnvironmentVariable(JsonLinesAudit.AuditFileVariable);
            _logDirectory = Paths.Join(Path.GetTempPath(), "KeePassGateTests", Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(
                TraceGateLog.LogFileVariable, Paths.Join(_logDirectory, TraceGateLog.DefaultFileName));
            Environment.SetEnvironmentVariable(
                JsonLinesAudit.AuditFileVariable, Paths.Join(_logDirectory, JsonLinesAudit.DefaultFileName));
        }

        [OneTimeTearDown]
        public void PutTheLogBack()
        {
            Environment.SetEnvironmentVariable(TraceGateLog.LogFileVariable, _logWas);
            Environment.SetEnvironmentVariable(JsonLinesAudit.AuditFileVariable, _auditWas);

            try
            {
                if (Directory.Exists(_logDirectory))
                {
                    Directory.Delete(_logDirectory, true);
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                // A temporary directory, and nothing reads it afterwards.
            }
        }

        [SetUp]
        public void SetUp()
        {
            _plugin = new KeePassGateExt();
        }

        [TearDown]
        public void TearDown()
        {
            _plugin.Terminate();
        }

        /// <summary>
        /// Whether the log comes to hold this text within a few seconds.
        /// </summary>
        /// <remarks>
        /// A few seconds, because every line goes to the log's own writer rather than straight to
        /// the file. Read sharing writing, so that the writer is not refused the file meanwhile.
        /// </remarks>
        private bool Logged(string text)
        {
            var path = Paths.Join(_logDirectory, TraceGateLog.DefaultFileName);
            return SpinWait.SpinUntil(() => Holds(path, text), TimeSpan.FromSeconds(10));
        }

        private static bool Holds(string path, string text)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd().Contains(text);
                }
            }
            catch (IOException)
            {
                return false;
            }
        }

        [Test]
        public void Without_a_host_it_refuses_to_start()
        {
            Assert.That(_plugin.Initialize(null), Is.False);
        }

        [Test]
        public void A_start_that_fails_part_way_is_undone_and_handed_to_KeePass()
        {
            // KeePass catches what `Initialize` throws and warns that the plugin cannot be loaded,
            // with the exception's message, so the exception has to arrive as it was thrown.
            // KeePass undoes nothing, though, and never calls `Terminate` for a plugin that
            // did not load, so what the start subscribed to its window manager has to be gone by
            // then. The host lets its main window be read once, which is as the start begins, and
            // refuses the second read, which comes once the window events are being watched.
            var thrown = new InvalidOperationException("the main window could not be read");
            var watching = WindowManagerHandlers();

            var arrived = Assert.Throws<InvalidOperationException>(
                () => _plugin.Initialize(new FakePluginHost(1, thrown)));

            Assert.That(arrived, Is.SameAs(thrown));
            Assert.That(WindowManagerHandlers(), Is.EqualTo(watching),
                "the failed start left a handler on KeePass's window manager");
            Assert.That(Logged("initialization failed"), Is.True);
        }

        [Test]
        public void After_a_start_that_fails_part_way_the_log_still_writes()
        {
            // KeePass carries on after a load it was refused, for as long as it runs, and whatever
            // a teardown that failed part way left behind still reports to the log it was given.
            // `Terminate` waits for the log's writer and does not end it, so what is logged then
            // is still in the file. The log is taken as the second read of the main window is
            // refused, which is the start failing.
            var thrown = new InvalidOperationException("the main window could not be read");
            var host = new FakePluginHost(1, thrown);
            IGateLog log = null;
            host.Refusing = () => log = Log();

            Assert.Throws<InvalidOperationException>(() => _plugin.Initialize(host));
            Assert.That(log, Is.Not.Null, "the start had made its log by the time it failed");

            var line = "logged after the refused load " + Guid.NewGuid().ToString("N");
            log.Warn(line);
            Assert.That(Logged(line), Is.True, "the log's writer outlived the refused load");
        }

        [Test]
        public void After_terminating_the_log_still_writes()
        {
            // The unload waits for the log's writer, at normal priority, and leaves it running, so
            // that a line logged after it, as the audit's statement of a decision it could not
            // record is, still reaches the file while the process lives.
            Assert.That(_plugin.Initialize(new FakePluginHost()), Is.True);
            var log = Log();
            _plugin.Terminate();

            var line = "logged after the unload " + Guid.NewGuid().ToString("N");
            log.Info(line);
            Assert.That(Logged(line), Is.True, "the log's writer outlived the unload");
        }

        [Test]
        public void A_defect_in_a_window_that_outlives_the_unload_is_recorded_and_ends_nothing()
        {
            // A dialog of the plugin's can still stand as KeePass unloads it, and what a handler of
            // it throws would otherwise reach WinForms, which shows a dialog of its own.
            Assert.That(_plugin.Initialize(new FakePluginHost()), Is.True);
            _plugin.Terminate();

            var defect = "a handler's defect after the unload " + Guid.NewGuid().ToString("N");
            Assert.DoesNotThrow(() => WindowHandlers.Run(defect, () => { throw new InvalidOperationException(); }));

            Assert.That(Logged(defect), Is.True);
        }

        /// <summary>The plugin's log, as it holds it now.</summary>
        private IGateLog Log()
        {
            return (IGateLog)typeof(KeePassGateExt)
                .GetField("_log", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(_plugin);
        }

        [Test]
        public void A_start_that_fails_at_its_first_step_is_written_to_the_log()
        {
            // The main window is the first thing the start reads, before it borrows KeePass's
            // icons. The log has to exist by then, or the reason the plugin did not load is in
            // KeePass's warning and nowhere of the plugin's own.
            var thrown = new InvalidOperationException("the main window was refused " + Guid.NewGuid().ToString("N"));

            Assert.Throws<InvalidOperationException>(() => _plugin.Initialize(new FakePluginHost(0, thrown)));

            Assert.That(File.ReadAllText(Paths.Join(_logDirectory, TraceGateLog.DefaultFileName)),
                Does.Contain(thrown.Message));
        }

        [Test]
        public void A_menu_item_that_cannot_be_made_is_left_out_rather_than_stopping_KeePass_loading()
        {
            // KeePass asks for the item from inside its main window's load, with nothing around the
            // call, so what escapes here stops that load before any database is opened. The host
            // refuses to hand over its main window with a defect's exception, which no filter
            // around the icon names.
            var host = new FakePluginHost();
            Assert.That(_plugin.Initialize(host), Is.True);
            host.RefuseFromNowOn(new NullReferenceException("a defect while the item was made"));

            ToolStripMenuItem item = null;
            Assert.DoesNotThrow(() => item = _plugin.GetMenuItem(PluginMenuType.Main));

            Assert.That(item, Is.Null, "KeePass leaves out an item it is not given");
            Assert.That(Logged("the Tools menu item could not be made"), Is.True);
        }

        [Test]
        public void Terminating_a_plugin_that_never_started_is_harmless()
        {
            Assert.DoesNotThrow(() => _plugin.Terminate());
            Assert.DoesNotThrow(() => _plugin.Terminate());
        }

        [Test]
        public void It_publishes_no_update_url_while_there_is_nowhere_to_check()
        {
            Assert.That(_plugin.UpdateUrl, Is.Empty);
        }

        [Test]
        public void A_settings_dialog_opened_by_KeePass_gains_the_tab_and_loses_it_again()
        {
            Assert.That(_plugin.Initialize(new FakePluginHost()), Is.True);

            using (var form = KeePassDialogs.NewDatabaseSettingsForm())
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(GateTabOf(form), Is.Not.Null, "the plugin did not decorate the dialog");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }

                Assert.That(GateTabOf(form), Is.Null, "the plugin left its tab behind on a closed dialog");
            }
        }

        [Test]
        public void Another_dialog_is_left_alone()
        {
            _plugin.Initialize(new FakePluginHost());

            using (var form = new Form())
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(GateTabOf(form), Is.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void Terminating_takes_the_tab_off_a_dialog_that_is_still_open()
        {
            _plugin.Initialize(new FakePluginHost());

            using (var form = KeePassDialogs.NewDatabaseSettingsForm())
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assume.That(GateTabOf(form), Is.Not.Null);

                    _plugin.Terminate();

                    Assert.That(GateTabOf(form), Is.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void After_terminating_it_stops_listening()
        {
            _plugin.Initialize(new FakePluginHost());
            _plugin.Terminate();

            using (var form = KeePassDialogs.NewDatabaseSettingsForm())
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(GateTabOf(form), Is.Null,
                        "a terminated plugin is still subscribed to the window manager");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void It_can_be_initialized_again_after_being_terminated()
        {
            _plugin.Initialize(new FakePluginHost());
            _plugin.Terminate();

            Assert.That(_plugin.Initialize(new FakePluginHost()), Is.True);

            using (var form = KeePassDialogs.NewDatabaseSettingsForm())
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(GateTabOf(form), Is.Not.Null);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void Terminating_writes_what_the_audit_was_handed_and_ends_its_writer()
        {
            // The unload, at KeePass's exit and at a load refused part way, after which KeePass
            // carries on: the audit's writer lives as long as the audit, so `Terminate` tells it
            // to end and waits for it, for `PluginFiles.ExitWait` at most. A line handed over
            // before the unload is in the file afterwards, and a line handed over after it has no
            // writer left to go to and is counted as lost.
            Assert.That(_plugin.Initialize(new FakePluginHost()), Is.True);
            var audit = (JsonLinesAudit)typeof(KeePassGateExt)
                .GetField("_audit", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(_plugin);
            Assert.That(audit, Is.Not.Null, "the plugin opened an audit");

            audit.Record(Entry("readEntry"));
            _plugin.Terminate();

            // Past `PluginFiles.ExitWait`, on a loaded host, the writer can still be ending, and a
            // line handed over before it has ended is still written: waited for here, so that the
            // line after it finds the writer gone.
            Assert.That(audit.Drain(TimeSpan.FromMinutes(1)), Is.True, "the writer ended");
            Assert.That(Holds(audit.Path, "\"operation\":\"readEntry\""), Is.True,
                "the line handed over before the unload is in the file");

            audit.Record(Entry("deleteEntry"));

            Assert.That(audit.Lost, Is.EqualTo(1), "a line handed over after the unload has no writer to go to");
            Assert.That(Holds(audit.Path, "\"operation\":\"deleteEntry\""), Is.False);
            Assert.That(Logged("was closed as the plugin stopped, so no decision"), Is.True,
                "and the log, whose writer the unload left running, states it");
        }

        private static AuditEntry Entry(string operationId)
        {
            return new AuditEntry(
                DateTimeOffset.UtcNow, "d1e2f3", "9f86d081", "c0ffee11", operationId, "7b1c", "3a9f", true, "why");
        }

        private static TabPage GateTabOf(Form form)
        {
            return ControlTree.FindByName<TabPage>(form, GateTab.PageControlName);
        }

        /// <summary>How many handlers KeePass's window manager calls when a window opens.</summary>
        private static int WindowManagerHandlers()
        {
            var field = typeof(GlobalWindowManager).GetField(
                    "WindowAdded", BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new InvalidOperationException(
                    "KeePass's window manager no longer keeps the handlers of WindowAdded in a field of that name");
            var handlers = (Delegate)field.GetValue(null);
            return handlers == null ? 0 : handlers.GetInvocationList().Length;
        }
    }
}
