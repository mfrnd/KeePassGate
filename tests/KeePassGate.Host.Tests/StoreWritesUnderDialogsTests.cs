using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.Plugins;
using KeePass.UI;
using KeePassLib;
using KeePassLib.Collections;
using KeePassLib.Security;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// The KeePass windows a write into the plugin's store meets, `STORE.md` §626 and §644 item 14,
    /// against the windows `DESIGN.md` §124 lists, and the refusal the measurement asks for.
    /// </summary>
    /// <remarks>
    /// Measured as `SnapshotHazardTests` measures the group dialog, in two halves, since that
    /// dialog throws when it is shown outside a running KeePass. The mechanism is read off the real
    /// types: which watched window's own code puts an entry's strings, history or attachments
    /// back, and which removes from an entry's lists. The behavior is reproduced with KeePass's own
    /// types for the window that puts back: the entry dialog's copy put back over a write of the
    /// plugin's own.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class StoreWritesUnderDialogsTests
    {
        /// <summary>The dialog behind Tools, Database Tools, Database Maintenance, which nothing watches.</summary>
        private const string MaintenanceFormTypeName = "KeePass.Forms.DatabaseOperationsForm";

        private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
                                              | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private TemporaryDatabase _database;
        private GlobalWindowManagerWindows _windows;
        private GroupDialogs _dialogs;
        private DatabaseWriter _writer;
        private ImageList _icons;

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _windows = new GlobalWindowManagerWindows();
            _dialogs = new GroupDialogs(_windows, NullGateLog.Instance);
            Assert.That(_dialogs.Start(), Is.True);
            _writer = new DatabaseWriter(CurrentThread.Instance, database => { }, null, _dialogs, NullGateLog.Instance);

            // The entry dialog refuses a null image list, and what the list holds is never looked at.
            _icons = new ImageList();
        }

        [TearDown]
        public void TearDown()
        {
            _icons.Dispose();
            _dialogs.Dispose();
            _windows.Dispose();
            _database.Dispose();
        }

        [TestCase(KeePassContract.GroupFormTypeName, "", "")]
        [TestCase(
            KeePassContract.EntryFormTypeName,
            "PwEntry.CreateBackup PwEntry.set_Binaries PwEntry.set_History PwEntry.set_Strings",
            "PwObjectList<PwEntry>.Clear PwObjectList<PwEntry>.Remove PwObjectList<PwEntry>.RemoveAt")]
        [TestCase(MaintenanceFormTypeName, "", "PwObjectList<PwDeletedObject>.Clear PwObjectList<PwEntry>.Remove")]
        [TestCase(KeePassContract.DatabaseSettingsFormTypeName, "", "")]
        [TestCase(KeePassContract.TanWizardFormTypeName, "", "")]
        [TestCase(KeePassContract.StatusProgressFormTypeName, "", "")]
        [TestCase(KeePassContract.DataEditorFormTypeName, "", "")]
        [TestCase(KeePassContract.XmlReplaceFormTypeName, "", "")]
        [TestCase(KeePassContract.OtpGeneratorFormTypeName, "", "")]
        [TestCase(KeePassContract.EntropyFormTypeName, "", "")]
        public void Each_watched_window_and_Database_Maintenance_put_back_and_remove_only_what_is_listed(string window, string puts, string removes)
        {
            // The entry dialog alone puts an entry's strings, history and attachments back, which
            // are a record's content and the versions it counts by; it removes from the entry's
            // history at the operator's presses and as it saves. Database Maintenance, which is
            // not watched, removes history items from entries and clears the database's deletion
            // records, each at the press of a button, and puts no copy of an entry back over a
            // write: pressed where a record counts by its history, the removal is the loss
            // `STORE.md` §622 describes, and no refusal of a write prevents it. No watched window
            // but the entry dialog calls any of these. Each call is named by the type that
            // declares it, a list by what it holds, and read in every type nested in the window's,
            // the compiler's own classes for anonymous methods among them.
            var type = typeof(Plugin).Assembly.GetType(window, false);
            Assert.That(type, Is.Not.Null, window + " is gone from this KeePass.");

            var calls = CallsIn(type).ToList();
            var putting = new[] { "set_Strings", "set_History", "set_Binaries", "AssignProperties", "CreateBackup" };
            var removing = new[] { "Clear", "Remove", "RemoveAt" };
            Assert.That(
                Names(calls.Where(call => call.DeclaringType == typeof(PwEntry) && putting.Contains(call.Name))),
                Is.EqualTo(Words(puts)),
                "the calls that put content back into an entry");
            Assert.That(
                Names(calls.Where(call => IsList(call.DeclaringType) && removing.Contains(call.Name))),
                Is.EqualTo(Words(removes)),
                "the calls that remove from KeePass's lists");
        }

        [Test]
        public void No_method_of_KeePass_but_those_listed_puts_anything_into_an_entry()
        {
            // The windows' own code is not all of it: `MainForm.OnEntryBinaryClick` and
            // `MainForm.OnEntryOtpGenSettings` each take a copy before a window opens and put it
            // back once the window has closed, and `GroupDialogs` watches both windows, so that no
            // write lands in the entry meanwhile. So this is every method of KeePass outside the
            // importers, which make new entries, and the library. A name that is new here has to
            // be read for a copy it puts back over a write of the plugin's own.
            var known = new[]
            {
                "Forms.DuplicationForm.ApplyTo",
                "Forms.EditAutoTypeItemForm.ColorizeKeySeq",
                "Forms.EditStringForm.OnBtnOK",
                "Forms.MainForm.AddOrRemoveTagsToFromSelectedEntries",
                "Forms.MainForm.OnEntryBinaryClick",
                "Forms.MainForm.OnEntryMassSetIcon",
                "Forms.MainForm.OnEntryOtpGenSettings",
                "Forms.MainForm.OnToolsGeneratePasswordList",
                "Forms.MainForm.OnToolsPwGenerator",
                "Forms.MainForm.SetSelectedEntryColor",
                "Forms.MainForm.SetSelectedEntryExpiry",
                "Forms.OtpGeneratorForm.SaveSettings",
                "Forms.PwEntryForm.BinImportFiles",
                "Forms.PwEntryForm.OnBinAfterLabelEdit",
                "Forms.PwEntryForm.OnBtnBinDelete",
                "Forms.PwEntryForm.OnBtnHistoryRestore",
                "Forms.PwEntryForm.OnBtnStrDelete",
                "Forms.PwEntryForm.OnCtxBinNew",
                "Forms.PwEntryForm.OpenSelBin",
                "Forms.PwEntryForm.PerformStrMove",
                "Forms.PwEntryForm.SaveEntry",
                "Forms.PwEntryForm.UpdateEntryStrings",
                "Forms.PwEntryForm.UpdateHistoryList",
                "Util.EntryUtil.ImportOtpAuth",
                "Util.EntryUtil.RemoveOtpSecrets",
                "Util.EntryUtil.ReplaceHmacOtpPlaceholder",
                "Util.EntryUtil.ReplaceNewPasswordPlaceholder",
                "Util.MultipleValues.MultipleValuesEntryContext.EnsureStandardStrings",
                "Util.MultipleValues.MultipleValuesEntryContext.MultiApplyStrings",
                "Util.MultipleValues.MultipleValuesEntryContext.MultiInitStrings",
                "Util.MultipleValues.MultipleValuesEntryContext.PrepareMod",
                "Util.PwGeneratorUtil.GenerateAuto",
                "Util.XmlUtil.EnsureStandardFieldsExist",
                "Util.XmlUtil.PrepareModDbForMerge",
            };

            var callers = typeof(Plugin).Assembly.GetTypes()
                .Where(type => type.FullName.StartsWith("KeePass.", StringComparison.Ordinal)
                               && !type.FullName.StartsWith("KeePass.DataExchange.", StringComparison.Ordinal))
                .SelectMany(type => type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
                .Where(method => method.GetMethodBody() != null && CallsOf(method).Any(PutsIntoAnEntry))
                .Select(Written)
                .Distinct();

            Assert.That(callers, Is.EquivalentTo(known));
        }

        /// <summary>A method by its type and name, one the compiler made of an anonymous method by the method that holds it.</summary>
        private static string Written(MethodBase method)
        {
            var type = method.DeclaringType;
            while (type.DeclaringType != null && type.Name.StartsWith("<", StringComparison.Ordinal))
            {
                type = type.DeclaringType;
            }

            var end = method.Name.IndexOf('>');
            var name = method.Name.StartsWith("<", StringComparison.Ordinal) && end > 0 ? method.Name.Substring(1, end - 1) : method.Name;
            return type.FullName.Substring("KeePass.".Length) + "." + name;
        }

        /// <summary>Whether a method changes an entry's strings, history or attachments, or a dictionary of either.</summary>
        private static bool PutsIntoAnEntry(MethodBase method)
        {
            var type = method.DeclaringType;
            var ofEntry = new[] { "set_Strings", "set_History", "set_Binaries", "AssignProperties", "CreateBackup", "RestoreFromBackup" };
            var ofDictionary = new[] { "Set", "Remove", "Clear", "EnableProtection" };
            if (type == typeof(PwEntry))
            {
                return ofEntry.Contains(method.Name);
            }

            var dictionary = type == typeof(ProtectedStringDictionary) || type == typeof(ProtectedBinaryDictionary);
            return dictionary && ofDictionary.Contains(method.Name);
        }

        [Test]
        public void The_entry_dialog_s_copy_put_back_over_a_write_takes_off_the_protection_the_write_put_back()
        {
            // The behavior, reproduced: the dialog copies the entry's strings as it opens, and its
            // OK assigns the copy, so content the plugin protected again while it was open is
            // unprotected again, `STORE.md` §628 (S18).
            StoreSeeds.Authority(Store());
            var authority = Entry("authority");
            var content = authority.Strings.Get(StoreFormat.DataField);
            authority.CreateBackup(_database.Database);
            authority.Strings.Set(StoreFormat.DataField, content.WithProtection(false));

            using (var form = new PwEntryForm())
            {
                form.InitEx(authority, PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                var copy = typeof(PwEntryForm).GetField("m_vStrings", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.That(copy, Is.Not.Null, "the dialog holds no copy of the strings under this name");

                Assert.That(NameWritten(Store()), Is.True);
                Assert.That(authority.Strings.Get(StoreFormat.DataField).IsProtected, Is.True, "the write protected it again");

                authority.Strings = ((ProtectedStringDictionary)copy.GetValue(form)).CloneDeep();
            }

            Assert.That(authority.Strings.Get(StoreFormat.DataField).IsProtected, Is.False, "and the dialog's OK took that back");
        }

        [Test]
        public void A_write_asks_about_every_entry_it_deletes_sets_back_or_protects_and_about_nothing_it_adds()
        {
            // Every write deletes the summary entry it finds, `STORE.md` §627 step 4, so that entry
            // is asked about each time, and nothing the write only adds.
            StoreSeeds.Authority(Store());
            var asked = new List<PwEntry>();
            var store = new KdbxStore(_database.Database, GateVersion.Current, NullGateLog.Instance, entry =>
            {
                asked.Add(entry);
                return null;
            });

            var head = Entry(StoreKinds.Head);
            Assert.That(NameWritten(store), Is.True);
            Assert.That(asked, Is.EqualTo(new[] { head }), "the summary entry it deletes, and nothing it adds");

            asked.Clear();
            head = Entry(StoreKinds.Head);
            var authority = Entry("authority");
            var content = authority.Strings.Get(StoreFormat.DataField);
            authority.Strings.Set(StoreFormat.DataField, content.WithProtection(false));
            Assert.That(NameWritten(store), Is.True);
            Assert.That(asked, Is.EqualTo(new[] { head, authority }), "and the content it protects again");

            asked.Clear();
            head = Entry(StoreKinds.Head);
            authority.CreateBackup(_database.Database);
            authority.Strings.Set(StoreFormat.DataField, new ProtectedString(true, content.ReadString() + " "));
            Assert.That(NameWritten(store), Is.True);
            Assert.That(asked, Is.EqualTo(new[] { head, authority }), "and the record it sets back");
            Assert.That(authority.Strings.ReadSafe(StoreFormat.DataField), Is.EqualTo(content.ReadString()));

            asked.Clear();
            Assert.That(new AuthorityService(store, NullGateLog.Instance).Recreate().Succeeded, Is.True);
            Assert.That(asked, Does.Contain(authority), "the authority it deletes");
            Assert.That(asked.All(entry => _database.RootGroup.FindEntry(entry.Uuid, true) == null), Is.True,
                "and nothing it keeps");
        }

        [Test]
        public void A_write_that_deletes_an_entry_an_entry_dialog_holds_is_refused_for_that_dialog()
        {
            // `STORE.md` §626: once the plan exists, every entry it deletes, sets back or protects
            // is asked about. Recreate deletes the authority's entry.
            var first = StoreSeeds.Authority(Store());

            using (var form = EntryDialog(Entry("authority")))
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    var recreated = Service().Recreate();

                    Assert.That(recreated.Succeeded, Is.False);
                    Assert.That(recreated.Message, Does.Contain("an entry dialog is open on the entry this would be written to"));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            Assert.That(StoreAuthorities.Served(Store().Read()), Is.EqualTo(first), "nothing was written");
            Assert.That(Service().Recreate().Succeeded, Is.True, "and the same write goes through once the dialog closes");
        }

        [Test]
        public void A_keep_that_retires_an_entry_an_entry_dialog_holds_is_refused_and_another_entry_s_dialog_lets_it_through()
        {
            var both = StoreSeeds.Undecided(Store());

            using (var form = EntryDialog(EntryOf(both[1])))
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    var kept = _writer.Keep(_database.Database, both[0], both);
                    Assert.That(kept.Succeeded, Is.False);
                    Assert.That(kept.Message, Does.Contain("entry dialog"));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            using (var form = EntryDialog(EntryOf(both[0])))
            {
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(_writer.Keep(_database.Database, both[0], both).Succeeded, Is.True,
                        "a dialog on the authority kept holds nothing the keep deletes, sets back or protects");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [Test]
        public void A_keep_and_the_tab_s_OK_are_written_under_Database_Maintenance()
        {
            // `STORE.md` §626: Database Maintenance puts no copy of an entry back, so neither a
            // keep nor the store write of the settings dialog's OK is refused under it. Neither
            // window can stand beside the settings dialog, each being modal, so the writer is
            // asked directly here.
            var both = StoreSeeds.Undecided(Store());

            using (var form = new DatabaseOperationsForm())
            {
                form.InitEx(_database.Database);
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(_writer.Keep(_database.Database, both[0], both).Succeeded, Is.True);
                    Assert.That(StoreAuthorities.Served(Store().Read()), Is.EqualTo(both[0]));

                    var recreated = Service().Recreate();
                    Assert.That(recreated.Succeeded, Is.True, recreated.Message);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            var served = StoreAuthorities.Served(Store().Read());
            Assert.That(served, Is.Not.Null, "an authority is served");
            Assert.That(both, Has.No.Member(served), "the authority recreated");
        }

        [Test]
        public void The_OK_of_a_node_dialog_s_tab_is_written_under_Database_Maintenance()
        {
            // `STORE.md` §629: the write at a node dialog's close goes through the writer's guard
            // as the settings dialog's OK does, and Database Maintenance refuses neither.
            StoreSeeds.Authority(Store());
            var group = new PwGroup(true, true, "Fictitious", PwIcon.Folder);
            _database.RootGroup.AddGroup(group, true);
            var node = Hex.Of(group.Uuid.UuidBytes);

            using (var dialog = new GroupForm())
            using (var form = new DatabaseOperationsForm())
            {
                dialog.InitEx(group, false, null, _database.Database);
                var tab = new NodeDialogs(NullGateLog.Instance, _writer).TabFor(dialog);
                Assert.That(tab.Sheet.Set("reader", ".R......"), Is.Null);

                form.InitEx(_database.Database);
                GlobalWindowManager.AddWindow(form);
                try
                {
                    Assert.That(tab.Rules.Write(tab.Sheet.Changes), Is.Null);
                    Assert.That(Rows(node), Is.EqualTo(new[] { "reader" }));
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }
        }

        [TestCase("seal")]
        [TestCase("start")]
        [TestCase("compaction")]
        public void A_seal_a_start_and_a_compaction_are_written_under_Database_Maintenance(string write)
        {
            // `STORE.md` §626: Database Maintenance puts no copy of an entry back, so none of the
            // writes of the settings dialog's OK is refused under it. Neither window can stand
            // beside the other, each being modal, so the writer is asked directly here.
            StoreSeeds.Authority(Store());
            StoreSeeds.Revoke(Store(), new string('c', 64));
            string earlier = null;
            if (write == "seal")
            {
                var damaged = Entry("revoked");
                damaged.Strings.Set("KPG.Data", new ProtectedString(false, "{\"client\":\"edited\"}"));
                Assume.That(StateNow(), Is.EqualTo(StoreState.Stopped));
            }
            else
            {
                earlier = KeyNow();
            }

            using (var form = new DatabaseOperationsForm())
            {
                form.InitEx(_database.Database);
                GlobalWindowManager.AddWindow(form);
                try
                {
                    var written = write == "seal"
                        ? Service().Seal()
                        : write == "start" ? Service().StartAgain() : Service().Compact();
                    Assert.That(written.Succeeded, Is.True, written.Message);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            using (var reading = Store().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                if (write == "start")
                {
                    Assert.That(reading.InForce.Key.Name, Is.Not.EqualTo(earlier), "a new key stands");
                }
                else if (write == "compaction")
                {
                    Assert.That(StoreLedgers.InForce(reading.InForce), Has.Count.EqualTo(1), "the ledger names the summary entry replaced");
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Keeping_an_authority_or_a_store_is_written_while_the_TAN_wizard_is_open(bool store)
        {
            // `STORE.md` §626: a keep saves nothing, so the wizard, which fills its group when it
            // closes with OK, stands in the way of nothing.
            string[] both = null;
            string kept = null;
            if (store)
            {
                StoreSeeds.Authority(Store());
                using (var reading = Store().Read())
                {
                    kept = reading.Found.Single().Name;
                }

                _database.RootGroup.AddEntry(StoreEntries.Of(StoreRecordOfAnotherKey()), true);
                Assert.That(StateNow(), Is.EqualTo(StoreState.Split));
            }
            else
            {
                both = StoreSeeds.Undecided(Store());
            }

            using (var wizard = new TanWizardForm())
            {
                wizard.InitEx(_database.Database, _database.RootGroup);
                GlobalWindowManager.AddWindow(wizard);
                try
                {
                    var written = store
                        ? _writer.KeepStore(_database.Database, kept, FoundNow())
                        : _writer.Keep(_database.Database, both[0], both);
                    Assert.That(written.Succeeded, Is.True, written.Message);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(wizard);
                }
            }

            Assert.That(StateNow(), Is.EqualTo(StoreState.Whole));
        }

        private static StoreComposer.Composed StoreRecordOfAnotherKey()
        {
            var key = StoreComposer.Key("two");
            var id = new string('b', 64);
            return StoreComposer.Record(key, "authority", "authority:" + id, StoreComposer.Content(("id", id), ("storeKey", StoreComposer.HexOf(key))));
        }

        private string[] FoundNow()
        {
            using (var reading = Store().Read())
            {
                return reading.Found.Select(key => key.Name).ToArray();
            }
        }

        [TestCase("damaged entry")]
        [TestCase("summary entry")]
        [TestCase("tan wizard")]
        public void The_seal_is_refused_whole_under_a_window_that_would_take_it_back_and_written_once_it_has_gone(string window)
        {
            // `STORE.md` §625 and §626: the seal deletes every damaged entry and the summary entry
            // in force, and goes through the writer's guard as every other write of the
            // settings dialog's OK does, so a window that puts either back refuses the seal whole,
            // and so does the TAN wizard open on the database, which that guard asks about as a
            // write that ends in a save asks, though the seal saves nothing.
            StoreSeeds.Authority(Store());
            StoreSeeds.Revoke(Store(), new string('c', 64));
            var damaged = Entry("revoked");
            damaged.CreateBackup(_database.Database);
            damaged.Strings.Set("KPG.Data", new ProtectedString(false, "{\"client\":\"edited\"}"));
            for (var edit = 2; edit <= 11; edit++)
            {
                damaged.CreateBackup(_database.Database);
                damaged.Expires = !damaged.Expires;
            }

            Assume.That(StateNow(), Is.EqualTo(StoreState.Stopped));

            using (var entryDialog = new PwEntryForm())
            using (var wizard = new TanWizardForm())
            {
                Form form;
                string refused;
                switch (window)
                {
                    case "damaged entry":
                        entryDialog.InitEx(damaged, PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                        form = entryDialog;
                        refused = "an entry dialog is open on the entry this would be written to";
                        break;
                    case "summary entry":
                        entryDialog.InitEx(Entry("head"), PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                        form = entryDialog;
                        refused = "an entry dialog is open on the entry this would be written to";
                        break;
                    default:
                        wizard.InitEx(_database.Database, _database.RootGroup);
                        form = wizard;
                        refused = "the TAN wizard dialog is open on this database";
                        break;
                }

                GlobalWindowManager.AddWindow(form);
                try
                {
                    var sealedNow = Service().Seal();
                    Assert.That(sealedNow.Succeeded, Is.False);
                    Assert.That(sealedNow.Message, Does.Contain(refused));
                    Assert.That(StateNow(), Is.EqualTo(StoreState.Stopped), "nothing was written");
                    Assert.That(_database.RootGroup.FindEntry(damaged.Uuid, true), Is.SameAs(damaged), "the damaged entry stands");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            var sealedAfter = Service().Seal();
            Assert.That(sealedAfter.Succeeded, Is.True, sealedAfter.Message);
            Assert.That(StateNow(), Is.EqualTo(StoreState.Whole), "and the same seal goes through once the window has gone");
        }

        [Test]
        public void A_start_is_refused_under_the_TAN_wizard_and_written_once_it_has_gone()
        {
            // `STORE.md` §632 and §626: a store started again goes through the writer's guard as
            // every other write of the settings dialog's OK does, so the TAN wizard open on the
            // database, which that guard asks about as a write that ends in a save asks, refuses
            // the start whole, though the start saves nothing.
            StoreSeeds.Authority(Store());
            var earlier = KeyNow();

            using (var wizard = new TanWizardForm())
            {
                wizard.InitEx(_database.Database, _database.RootGroup);
                GlobalWindowManager.AddWindow(wizard);
                try
                {
                    var started = Service().StartAgain();
                    Assert.That(started.Succeeded, Is.False);
                    Assert.That(started.Message, Does.Contain("the TAN wizard dialog is open on this database"));
                    Assert.That(KeyNow(), Is.EqualTo(earlier), "nothing was written");
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(wizard);
                }
            }

            var startedAfter = Service().StartAgain();
            Assert.That(startedAfter.Succeeded, Is.True, startedAfter.Message);
            Assert.That(KeyNow(), Is.Not.EqualTo(earlier), "and the same start goes through once the window has gone");
        }

        [TestCase("summary entry")]
        [TestCase("tan wizard")]
        public void A_compaction_is_refused_whole_under_a_window_that_would_take_it_back_and_written_once_it_has_gone(string window)
        {
            // `STORE.md` §643 and §626: the compaction deletes the summary entry in force, and goes
            // through the writer's guard as every other write of the settings dialog's OK does, so
            // an entry dialog holding that summary entry, which would put it back, refuses it
            // whole, and so does the TAN wizard open on the database, which that guard asks about
            // as a write that ends in a save asks, though the compaction saves nothing.
            StoreSeeds.Authority(Store());
            StoreSeeds.Revoke(Store(), new string('c', 64));
            Assume.That(StateNow(), Is.EqualTo(StoreState.Whole));

            using (var entryDialog = new PwEntryForm())
            using (var wizard = new TanWizardForm())
            {
                Form form;
                string refused;
                switch (window)
                {
                    case "summary entry":
                        entryDialog.InitEx(Entry("head"), PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                        form = entryDialog;
                        refused = "an entry dialog is open on the entry this would be written to";
                        break;
                    default:
                        wizard.InitEx(_database.Database, _database.RootGroup);
                        form = wizard;
                        refused = "the TAN wizard dialog is open on this database";
                        break;
                }

                GlobalWindowManager.AddWindow(form);
                try
                {
                    var compacted = Service().Compact();
                    Assert.That(compacted.Succeeded, Is.False);
                    Assert.That(compacted.Message, Does.Contain(refused));
                    using (var reading = Store().Read())
                    {
                        Assert.That(reading.InForce.Ledger.Present, Is.Empty, "nothing was written");
                    }
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(form);
                }
            }

            var compactedAfter = Service().Compact();
            Assert.That(compactedAfter.Succeeded, Is.True, compactedAfter.Message);
            using (var reading = Store().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.InForce(reading.InForce), Has.Count.EqualTo(1), "and the same compaction goes through once the window has gone");
            }
        }

        [Test]
        public void A_start_touches_no_entry_so_an_entry_dialog_on_the_earlier_authority_does_not_refuse_it()
        {
            // `STORE.md` §632: the start deletes nothing, sets nothing back and protects nothing of
            // the store it sets aside, so no entry dialog holds an entry it writes; what that
            // dialog's OK puts back is an entry of the store set aside, which counts for nothing.
            StoreSeeds.Authority(Store());
            var earlier = KeyNow();

            using (var entryDialog = new PwEntryForm())
            {
                entryDialog.InitEx(Entry("authority"), PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
                GlobalWindowManager.AddWindow(entryDialog);
                try
                {
                    var started = Service().StartAgain();
                    Assert.That(started.Succeeded, Is.True, started.Message);
                }
                finally
                {
                    GlobalWindowManager.RemoveWindow(entryDialog);
                }
            }

            Assert.That(KeyNow(), Is.Not.EqualTo(earlier));
            using (var reading = Store().Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(reading.Found.Select(key => key.Name), Does.Contain(earlier), "the earlier key set aside");
            }
        }

        /// <summary>The name of the store key that stands, as a fresh reading reads it.</summary>
        private string KeyNow()
        {
            using (var reading = Store().Read())
            {
                return reading.InForce.Key.Name;
            }
        }

        /// <summary>The store's state as a fresh reading reads it.</summary>
        private StoreState StateNow()
        {
            using (var reading = Store().Read())
            {
                return reading.State;
            }
        }

        /// <summary>The profiles the store holds a row for at a node, as a reading made now reads them.</summary>
        private IReadOnlyList<string> Rows(string node)
        {
            using (var reading = Store().Read())
            {
                return KeePassGate.Acl.StoredRules.Of(reading).At(node).Profiles;
            }
        }

        /// <summary>
        /// Every method a type's own code calls, its nested types' included, the classes the
        /// compiler makes for anonymous methods among them, read off the IL as
        /// `KeePassContractTests.Calls` reads it.
        /// </summary>
        private static IEnumerable<MethodBase> CallsIn(Type type)
        {
            var methods = type.GetMethods(Declared).Cast<MethodBase>()
                .Concat(type.GetConstructors(Declared))
                .Where(method => method.GetMethodBody() != null);
            return methods.SelectMany(CallsOf)
                .Concat(type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).SelectMany(CallsIn));
        }

        /// <summary>The methods a method's body calls, each resolved with its declaring type.</summary>
        private static IEnumerable<MethodBase> CallsOf(MethodBase caller)
        {
            var body = caller.GetMethodBody().GetILAsByteArray();
            var typeArguments = caller.DeclaringType.IsGenericType ? caller.DeclaringType.GetGenericArguments() : null;
            var methodArguments = caller.IsGenericMethod ? caller.GetGenericArguments() : null;
            for (var i = 0; i + 4 < body.Length; i++)
            {
                if (body[i] != 0x28 && body[i] != 0x6F && body[i] != 0x73)
                {
                    continue;
                }

                MethodBase called = null;
                try
                {
                    called = caller.Module.ResolveMethod(BitConverter.ToInt32(body, i + 1), typeArguments, methodArguments);
                }
                catch (ArgumentException)
                {
                    // Not a method token, which the byte by byte scan meets in operands.
                }
                catch (BadImageFormatException)
                {
                    // The same, for a token that names no row.
                }

                if (called != null && called.DeclaringType != null)
                {
                    yield return called;
                }
            }
        }

        /// <summary>Whether a type is a list of KeePass's own, whatever it holds.</summary>
        private static bool IsList(Type type)
        {
            return type != null && type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PwObjectList<>);
        }

        /// <summary>A method by its declaring type and its name, a list by what it holds.</summary>
        private static string Named(MethodBase method)
        {
            var type = method.DeclaringType;
            var name = type.IsGenericType
                ? type.Name.Substring(0, type.Name.IndexOf('`')) + "<" + string.Join(",", type.GetGenericArguments().Select(argument => argument.Name)) + ">"
                : type.Name;
            return name + "." + method.Name;
        }

        private static IReadOnlyList<string> Names(IEnumerable<MethodBase> methods)
        {
            return methods.Select(Named).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToList();
        }

        private static IReadOnlyList<string> Words(string names)
        {
            return names.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>The store written through the writer, as the settings dialog's OK writes it.</summary>
        private AuthorityService Service()
        {
            return new AuthorityService(
                new OpenDatabase(_database.Database, delegate { }, _writer, NullGateLog.Instance).Store, NullGateLog.Instance);
        }

        private KdbxStore Store()
        {
            return new KdbxStore(_database.Database, GateVersion.Current, NullGateLog.Instance);
        }

        private PwEntry Entry(string kind)
        {
            return _database.RootGroup.GetEntries(true).Single(entry => entry.Strings.ReadSafe("KPG.Kind") == kind);
        }

        private PwEntry EntryOf(string authority)
        {
            return _database.RootGroup.GetEntries(true).Single(entry =>
                entry.Strings.ReadSafe("KPG.Kind") == "authority" && entry.Strings.ReadSafe("KPG.Data").Contains(authority));
        }

        private PwEntryForm EntryDialog(PwEntry entry)
        {
            var form = new PwEntryForm();
            form.InitEx(entry, PwEditMode.EditExistingEntry, _database.Database, _icons, false, false);
            return form;
        }

        /// <summary>A write of the plugin's own that touches no authority, a profile name.</summary>
        private static bool NameWritten(KdbxStore store)
        {
            byte[] key;
            using (var reading = store.Read())
            {
                key = (byte[])reading.InForce.Key.Bytes.Clone();
            }

            var name = StoreRecord.Compose(key, "profile", new Dictionary<string, string> { { "after", string.Empty }, { "name", "reader" } });
            return store.Write(new[] { new StoreAct("a name", key, StoreFormat.KeyName(key), new[] { name }, null) }).Taken;
        }
    }
}
