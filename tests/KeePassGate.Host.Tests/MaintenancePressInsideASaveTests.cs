using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using KeePass.DataExchange;
using KeePass.Forms;
using KeePass.UI;
using KeePassLib;
using KeePassLib.Cryptography.KeyDerivation;
using KeePassLib.Interfaces;
using KeePassLib.Keys;
using KeePassLib.Security;
using KeePassGate.Authority;
using KeePassGate.Bridge;
using KeePassGate.Diagnostics;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Ui;
using KeePassGate.Vault;
using NUnit.Framework;

namespace KeePassGate.Host.Tests
{
    /// <summary>
    /// A press of a Database Maintenance button handled inside a save of the plugin's own, for
    /// each write of the plugin's own that ends in a save: a pairing, a renewal, a certificate
    /// given up and a standing answer to a renewal, each written while that window is open,
    /// `STORE.md` §626.
    /// </summary>
    /// <remarks>
    /// **The places where a press can be handled are read off KeePass's own types**: the window's
    /// handlers pump nothing, so no turn of the writer starts inside a press, and the writer's save
    /// pumps at every step, `MainForm.SaveDatabase` through `UIBlockInteraction` and the status bar
    /// logger through `ContinueWork` while the key is derived and `SetProgress` after each entry it
    /// writes. `LiveMaintenanceInsideASaveTests` sees the presses handled there in a real KeePass.
    ///
    /// **These tests hold what a press there does**, with the real window's own handlers, run at
    /// each of those points of a real save of a real file through the real writer: before the
    /// write, as the save begins, inside the key derivation, after the first entry and after the
    /// last entry are written, and once the file is written. The window is registered as its own
    /// load registers it, so the dialog watch sees it open as it sees it in KeePass, and every
    /// write lands under it.
    /// </remarks>
    [TestFixture]
    [Category(Batches.Third)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed class MaintenancePressInsideASaveTests
    {
        /// <summary>A key of another plugin's in the database's custom data, which the Plugin Data page deletes.</summary>
        private const string OtherPluginKey = "Invented.OtherPlugin.Setting";

        /// <summary>A key of another plugin's that stays, so that the page is never emptied.</summary>
        private const string OtherPluginKeptKey = "Invented.OtherPlugin.Kept";

        private const BindingFlags Every = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private TemporaryDatabase _database;
        private GlobalWindowManagerWindows _windows;
        private GroupDialogs _dialogs;
        private DatabaseWriter _writer;
        private Armed _armed;
        private int _saves;

        public enum Write
        {
            Pairing,
            Renewal,
            GiveUp,
            StandingAnswer,
        }

        public enum Press
        {
            /// <summary>"Delete history entries older than (days)", at no days.</summary>
            History,

            /// <summary>Delete under "Deleted objects information".</summary>
            DeletedObjects,

            /// <summary>
            /// A key deleted on the Plugin Data page as the window opens, and the window's close,
            /// which puts its copy of the custom data back, at the moment.
            /// </summary>
            /// <remarks>
            /// More than a real KeePass does inside a save: there the press of Close only sets the
            /// window's answer, and the window's own loop, which the save runs inside, closes it
            /// once the save has returned, as `LiveMaintenanceInsideASaveTests` sees. Run here at
            /// every point all the same, as the case a later KeePass could make of it.
            /// </remarks>
            PluginData,
        }

        public enum Moment
        {
            BeforeTheWrite,
            AsTheSaveBegins,
            InTheKeyDerivation,
            AfterTheFirstEntry,
            AfterTheLastEntry,
            AfterTheFile,
        }

        [SetUp]
        public void SetUp()
        {
            _database = TemporaryDatabase.New();
            _windows = new GlobalWindowManagerWindows();
            _dialogs = new GroupDialogs(_windows, NullGateLog.Instance);
            Assert.That(_dialogs.Start(), Is.True);
            _writer = new DatabaseWriter(CurrentThread.Instance, Save, null, _dialogs, NullGateLog.Instance);
            _armed = null;
            _saves = 0;

            var created = DatabaseAuthority.Of(_database.Database, null).Create();
            Assume.That(created.Succeeded, Is.True, created.Message);
        }

        [TearDown]
        public void TearDown()
        {
            _dialogs.Dispose();
            _windows.Dispose();
            _database.Dispose();
        }

        [Test]
        public void The_window_pumps_nothing_and_marks_the_database_only_once_it_has_closed()
        {
            // No handler of the window, nor anything nested in it, pumps or saves, so a press is
            // handled whole wherever it is handled, and a turn of the writer never starts inside
            // a press. The window clears no flag and sets none: KeePass marks the database after the
            // window has closed, from the window's own account of what it changed.
            var window = typeof(DatabaseOperationsForm);
            var pumps = new MethodBase[]
            {
                typeof(Application).GetMethod(nameof(Application.DoEvents)),
                Pump(),
                typeof(Form).GetMethod(nameof(Form.ShowDialog), Type.EmptyTypes),
                typeof(MainForm).GetMethod(nameof(MainForm.SaveDatabase)),
                typeof(PwDatabase).GetProperty(nameof(PwDatabase.Modified)).GetSetMethod(),
            };
            foreach (var method in MethodsIn(window))
            {
                foreach (var pump in pumps)
                {
                    Assert.That(KeePassContractTests.Calls(method, pump), Is.False,
                        window.Name + "." + method.Name + " calls " + pump.DeclaringType.Name + "." + pump.Name);
                }
            }

            var opens = typeof(MainForm).GetMethod("OnToolsDbMaintenance", Every);
            Assert.That(opens, Is.Not.Null, "the menu command that opens the window is gone");
            Assert.That(KeePassContractTests.Calls(opens, window.GetProperty(nameof(DatabaseOperationsForm.HasModifiedDatabase)).GetGetMethod()),
                Is.True, "KeePass does not ask the window what it changed");
            Assert.That(typeof(MainForm).GetMethods(Every).Where(method => method.Name == "UpdateUI").Any(update => KeePassContractTests.Calls(opens, update)),
                Is.True, "nor marks the database from the answer");

            var closing = Handler("OnFormClosing");
            Assert.That(KeePassContractTests.Calls(closing, typeof(PwDatabase).GetProperty(nameof(PwDatabase.CustomData)).GetSetMethod(true)),
                Is.True, "the window's close does not put its copy of the custom data back");
        }

        [Test]
        public void The_save_a_write_ends_in_pumps_as_it_begins_while_the_key_is_derived_and_after_each_entry()
        {
            var block = typeof(MainForm).GetMethod("UIBlockInteraction", Every);
            var pump = Pump();
            Assert.That(KeePassContractTests.Calls(typeof(MainForm).GetMethod(nameof(MainForm.SaveDatabase)), block), Is.True);
            Assert.That(KeePassContractTests.Calls(block, pump), Is.True, "blocking KeePass's interaction pumps");
            Assert.That(KeePassContractTests.Calls(typeof(StatusBarLogger).GetMethod(nameof(StatusBarLogger.ContinueWork)), pump), Is.True);
            Assert.That(KeePassContractTests.Calls(typeof(StatusBarLogger).GetMethod(nameof(StatusBarLogger.SetProgress)), pump), Is.True);
            var derive = typeof(CompositeKey).GetMethod("GenerateKey32Ex", Every);
            Assert.That(derive, Is.Not.Null, "the key is not derived with a logger");
            Assert.That(KeePassContractTests.Calls(derive, typeof(IStatusLogger).GetMethod(nameof(IStatusLogger.ContinueWork))), Is.True,
                "the key is derived on a thread of its own while the logger is asked to go on");
        }

        [Test]
        public void A_merge_an_export_and_XML_Replace_pump_through_DoEvents_too()
        {
            // The start of the gate's work on `Application.Idle` rests on it, `DESIGN.md` §119:
            // `DoEvents` runs the messages of KeePass's own work without an idle turn.
            var events = typeof(Application).GetMethod(nameof(Application.DoEvents));
            var pump = Pump();
            Assert.That(KeePassContractTests.Calls(pump, events), Is.True, "KeePass's pump is another");

            foreach (var method in new[]
            {
                typeof(UIBlockerStatusLogger).GetMethod(nameof(UIBlockerStatusLogger.SetText)),
                typeof(StatusProgressForm).GetMethod(nameof(StatusProgressForm.ContinueWork)),
                typeof(StatusProgressForm).GetMethod("SetProgressGlobal", Every),
                typeof(ExportUtil).GetMethod(nameof(ExportUtil.Export), new[] { typeof(PwExportInfo), typeof(IStatusLogger) }),
            })
            {
                Assert.That(method, Is.Not.Null);
                Assert.That(KeePassContractTests.Calls(method, pump) || KeePassContractTests.Calls(method, events), Is.True,
                    method.DeclaringType.Name + "." + method.Name + " pumps nothing");
            }
        }

        /// <summary>KeePass's own pump, `Application.DoEvents` at most every 50 milliseconds unless forced.</summary>
        private static MethodInfo Pump()
        {
            var pump = typeof(UIUtil).GetMethod("DoEventsByTime", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(pump, Is.Not.Null, "KeePass's pump is gone");
            return pump;
        }

        [Test]
        [Combinatorial]
        public void A_press_inside_the_save_leaves_the_write_landed_whole_and_in_the_file(
            [Values] Write write,
            [Values] Press press,
            [Values] Moment moment)
        {
            var subject = Seed(write);
            SeedWhatThePressesDelete();
            _database.Save();
            _database.Database.Modified = false;

            // A key derivation long enough for the logger to be asked to go on while it runs,
            // which it is first asked after 25 milliseconds.
            _database.Database.KdfParameters = new AesKdf().GetBestParameters(200);

            using (var open = Window(press))
            {
                var window = open.Window;
                var arm = new Armed(moment, () => PressIn(window, press));
                if (moment == Moment.BeforeTheWrite)
                {
                    arm.Fire("before the write");
                }
                else
                {
                    _armed = arm;
                }

                var result = subject.Perform();
                _armed = null;

                Assert.That(arm.Fired, Is.Not.Null, "the press was never made, the moment never came: " + arm.Seen);

                var memory = Read(_database.Database, subject);
                var file = _database.ReadTheFile(database => Read(database, subject));
                var modified = _database.Database.Modified;
                var marks = window.HasModifiedDatabase;

                // KeePass does this once the window has closed, in `MainForm.OnToolsDbMaintenance`
                // after `ShowDialog` returns: the window's close where the press was not the close,
                // then the database marked from what the window changed.
                if (press != Press.PluginData)
                {
                    PressIn(window, Press.PluginData);
                }

                if (window.HasModifiedDatabase)
                {
                    _database.Database.Modified = true;
                }

                var closed = _database.Database.Modified;
                _database.Save();
                var saved = _database.ReadTheFile(database => Read(database, subject));

                TestContext.Out.WriteLine(string.Join(
                    "\t",
                    write,
                    press,
                    moment,
                    result,
                    "pressed " + arm.Fired + " (" + arm.Seen + ")",
                    "memory " + memory,
                    "file " + file,
                    "modified after the write " + modified,
                    "the window changed something " + marks,
                    "marked once it closed " + closed,
                    "after the next save " + saved));

                Assert.That(result, Is.EqualTo("landed"), "the client is told what landed");
                Assert.That(memory.Effect && file.Effect && saved.Effect, Is.True,
                    "the write in memory, in the file its save left and after the next save");
                Assert.That(new[] { memory.State, file.State, saved.State }, Has.All.EqualTo(StoreState.Whole),
                    "the store is whole in memory, in the file its save left and after the next save");
                Assert.That(modified, Is.False, "the writer's save leaves nothing marked");
                Assert.That(saved.SameAs(memory), Is.True, "the next save writes what memory holds: " + saved + " against " + memory);
                Assert.That(!file.SameAs(memory) && !closed, Is.False,
                    "the file the write's save left differs from memory and nothing marks it: " + file + " against " + memory);

                Expect(press, moment, memory, file);
            }
        }

        [TestCase(Write.Pairing)]
        [TestCase(Write.Renewal)]
        [TestCase(Write.GiveUp)]
        [TestCase(Write.StandingAnswer)]
        public void A_write_writes_back_the_deletion_records_of_the_store_s_entries_a_press_cleared(Write write)
        {
            // `STORE.md` §627 step 3: a write adds a deletion record for every identifier a
            // version in force names that the tree does not hold, and for a replaced record this
            // copy does not hold. So the deletion records of the store's own entries that a press
            // cleared, before the write or inside the save of an earlier write, come back with the
            // next write of the plugin's own.
            var subject = Seed(write);
            using (var earlier = Issue("agent-earlier"))
            {
                Admit(earlier);
            }

            SeedWhatThePressesDelete();
            _database.Save();
            var before = Deleted(_database.Database);
            Assume.That(before, Is.Not.Empty, "the writes so far left deletion records");

            using (var open = Window(Press.DeletedObjects))
            {
                PressIn(open.Window, Press.DeletedObjects);
            }

            Assume.That(_database.Database.DeletedObjects.UCount, Is.Zero, "the press cleared them");
            Assert.That(subject.Perform(), Is.EqualTo("landed"));

            var after = Deleted(_database.Database);
            TestContext.Out.WriteLine(write + ": " + before.Count + " deletion records before the press, " + after.Count + " after the next write");
            Assert.That(after, Is.SupersetOf(before), "every deletion record the press cleared is back");
            Assert.That(_database.ReadTheFile(Deleted), Is.EquivalentTo(after), "and in the file the write's save left");
        }

        private static IReadOnlyList<string> Deleted(PwDatabase database)
        {
            return database.DeletedObjects.Select(deleted => deleted.Uuid.ToHexString()).ToList();
        }

        [Test]
        public void A_record_that_counts_by_its_history_is_set_back_before_any_press_inside_the_save([Values] Moment moment)
        {
            // `STORE.md` §622 and §628: a record whose content was edited counts by the version
            // in its history, and every write sets such a record back before it saves. Pressed
            // before the write, the press takes that version away and the store stops, which is
            // the loss §622 describes and which a refusal of the write would not have prevented:
            // the press stops the store whether the write is refused or not. Pressed anywhere
            // inside the save, the record has been set back already.
            var subject = Seed(Write.GiveUp);
            using (var other = Issue("agent-edited"))
            {
                var edited = Admit(other);
                var entry = _database.RootGroup.GetEntries(true).Single(candidate =>
                    candidate.Strings.ReadSafe("KPG.Kind") == "client" && candidate.Strings.ReadSafe("KPG.Data").Contains(edited.AdmissionKey));
                entry.CreateBackup(_database.Database);
                entry.Strings.Set("KPG.Data", new ProtectedString(true, entry.Strings.ReadSafe("KPG.Data") + " "));
            }

            _database.Save();
            _database.Database.Modified = false;
            _database.Database.KdfParameters = new AesKdf().GetBestParameters(200);
            Assume.That(Read(_database.Database, null).State, Is.EqualTo(StoreState.Whole), "the edited record counts by its history");

            using (var open = Window(Press.History))
            {
                var arm = new Armed(moment, () => PressIn(open.Window, Press.History));
                if (moment == Moment.BeforeTheWrite)
                {
                    arm.Fire("before the write");
                }
                else
                {
                    _armed = arm;
                }

                var result = subject.Perform();
                _armed = null;
                Assert.That(arm.Fired, Is.Not.Null, "the press was never made: " + arm.Seen);

                var memory = Read(_database.Database, subject);
                var file = _database.ReadTheFile(database => Read(database, subject));
                TestContext.Out.WriteLine(string.Join("\t", moment, result, "memory " + memory, "file " + file));

                if (moment == Moment.BeforeTheWrite)
                {
                    Assert.That(result, Does.StartWith("not landed"), "the write is refused for the store the press stopped");
                    Assert.That(memory.State, Is.Not.EqualTo(StoreState.Whole), "the press stopped the store");
                    Assert.That(file.State, Is.EqualTo(StoreState.Whole), "and the file is as it was");
                }
                else
                {
                    Assert.That(result, Is.EqualTo("landed"));
                    Assert.That(new[] { memory.State, file.State }, Has.All.EqualTo(StoreState.Whole));
                    Assert.That(memory.Effect && file.Effect, Is.True);
                    Assert.That(memory.History, Is.Zero, "the press took every history item, the set back record's among them");
                }
            }
        }

        /// <summary>
        /// Asserts what each press leaves in memory and in the file the write's save left, by when
        /// it was handled, as read off the order in which the save writes.
        /// </summary>
        private static void Expect(Press press, Moment moment, Seen memory, Seen file)
        {
            // The meta data, the custom data among it, is written before the first entry, and the
            // deletion records after the last; the key is derived before either.
            var beforeTheTree = moment == Moment.BeforeTheWrite || moment == Moment.AsTheSaveBegins || moment == Moment.InTheKeyDerivation;
            switch (press)
            {
                case Press.History:
                    Assert.That(memory.History, Is.Zero, "every history item is gone from memory");
                    if (beforeTheTree)
                    {
                        Assert.That(file.History, Is.Zero, "and from the file");
                    }
                    else if (moment != Moment.AfterTheFirstEntry)
                    {
                        Assert.That(file.History, Is.GreaterThan(0), "and stays in the file the save had written");
                    }

                    break;
                case Press.DeletedObjects:
                    if (moment == Moment.BeforeTheWrite)
                    {
                        Assert.That(memory.Deleted, Is.GreaterThan(0), "the write after the press makes deletion records of its own");
                        Assert.That(file.Deleted, Is.EqualTo(memory.Deleted), "and the file holds those");
                        break;
                    }

                    Assert.That(memory.Deleted, Is.Zero, "every deletion record is gone from memory, the write's own among them");
                    Assert.That(file.Deleted, moment == Moment.AfterTheFile ? Is.GreaterThan(0) : Is.Zero,
                        "and from the file, unless the save had written them");
                    break;
                default:
                    Assert.That(memory.OtherKey, Is.False, "the key is gone from memory");
                    Assert.That(file.OtherKey, Is.EqualTo(!beforeTheTree), "and from the file where the save had not written it yet");
                    break;
            }
        }

        /// <summary>Puts in place what the write needs, and answers with the write and what it is seen by.</summary>
        private Subject Seed(Write write)
        {
            switch (write)
            {
                case Write.Pairing:
                {
                    using (var certificate = Issue("agent-pairing"))
                    {
                        var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, new[] { "ops" }, Served());
                        return new Subject(
                            () => Told(_writer.WriteAdmission(_database.Database, record)),
                            database => new StoredAdmissions(database).Find(record.AdmissionKey) != null);
                    }
                }

                case Write.Renewal:
                {
                    using (var old = Issue("agent-renewing"))
                    using (var renewed = Issue("agent-renewing"))
                    {
                        var first = Admit(old);
                        var renewal = AdmissionRecord.For(
                            renewed, DateTimeOffset.UtcNow, new[] { "ops" }, Served(), first.ClientKey, first.AdmissionKey);
                        return new Subject(
                            () => Told(_writer.WriteAdmission(_database.Database, renewal)),
                            database => new StoredAdmissions(database).Find(renewal.AdmissionKey) != null);
                    }
                }

                case Write.GiveUp:
                {
                    using (var certificate = Issue("agent-giving-up"))
                    {
                        var key = Admit(certificate).AdmissionKey;
                        var authority = Served();
                        return new Subject(
                            () => Told(_writer.GiveUp(_database.Database, key, authority)),
                            database =>
                            {
                                var admissions = new StoredAdmissions(database);
                                return admissions.Find(key) == null && admissions.Holds("withdrawn", key);
                            });
                    }
                }

                default:
                {
                    using (var certificate = Issue("agent-refused"))
                    {
                        var client = Admit(certificate).ClientKey;
                        return new Subject(
                            () => Told(_writer.AnswerRenewal(_database.Database, client, RenewalRefusal.Forever(), Array.Empty<string>())),
                            database =>
                            {
                                var standing = new StoredAdmissions(database).Answer(client);
                                return standing != null && standing.IsForever;
                            });
                    }
                }
            }
        }

        /// <summary>
        /// Entries of the operator's beside the store, a history item on every entry there is, the
        /// plugin's own among them, and the other plugin's keys.
        /// </summary>
        /// <remarks>
        /// A history item the same as the entry it belongs to, so that nothing of the store counts
        /// by its history and a press that takes the items away takes away nothing that counts:
        /// a record that does, pressed before a write, is the loss `STORE.md` §622 describes, which
        /// no refusal of the write prevents.
        /// </remarks>
        private void SeedWhatThePressesDelete()
        {
            var vault = new PwGroup(true, true, "Invented Vault", PwIcon.Folder);
            _database.RootGroup.AddGroup(vault, true);
            for (var number = 1; number <= 4; number++)
            {
                var entry = new PwEntry(true, true);
                entry.Strings.Set(PwDefs.TitleField, new ProtectedString(false, "Invented " + number.ToString(CultureInfo.InvariantCulture)));
                vault.AddEntry(entry, true);
            }

            foreach (var entry in _database.RootGroup.GetEntries(true))
            {
                entry.CreateBackup(_database.Database);
            }

            _database.Database.CustomData.Set(OtherPluginKey, "invented");
            _database.Database.CustomData.Set(OtherPluginKeptKey, "invented");
            Assume.That(Read(_database.Database, null).State, Is.EqualTo(StoreState.Whole));
        }

        /// <summary>
        /// The window as KeePass builds it for this database: its copy of the custom data taken as
        /// it loads, without loading it, and registered as its load registers it, so that the
        /// dialog watch sees it open until it is let go.
        /// </summary>
        private Open Window(Press press)
        {
            var window = new DatabaseOperationsForm();
            window.InitEx(_database.Database);

            var copy = _database.Database.CustomData.CloneDeep();
            if (press == Press.PluginData)
            {
                // The Delete on the Plugin Data page, which deletes from the copy and nothing else.
                Assume.That(copy.Remove(OtherPluginKey), Is.True);
            }

            Field("m_sdCustomData").SetValue(window, copy);

            // History at no days, every item there is; and the database's own number where the
            // close is pressed instead, which the close writes back.
            var days = (NumericUpDown)Field("m_numHistoryDays").GetValue(window);
            days.Value = press == Press.History ? 0 : _database.Database.MaintenanceHistoryDays;
            return new Open(window);
        }

        /// <summary>The window registered with KeePass's window manager, and let go of with it.</summary>
        private sealed class Open : IDisposable
        {
            public Open(DatabaseOperationsForm window)
            {
                Window = window;
                GlobalWindowManager.AddWindow(window);
            }

            public DatabaseOperationsForm Window { get; }

            public void Dispose()
            {
                GlobalWindowManager.RemoveWindow(Window);
                Window.Dispose();
            }
        }

        /// <summary>A press of the window's button, through the window's own handler of it.</summary>
        private static void PressIn(DatabaseOperationsForm window, Press press)
        {
            switch (press)
            {
                case Press.History:
                    Handler("OnBtnDelete").Invoke(window, new object[] { null, EventArgs.Empty });
                    break;
                case Press.DeletedObjects:
                    Handler("OnBtnRemoveDelObjInfo").Invoke(window, new object[] { null, EventArgs.Empty });
                    break;
                default:
                    Handler("OnFormClosing").Invoke(window, new object[] { null, new FormClosingEventArgs(CloseReason.UserClosing, false) });
                    break;
            }
        }

        private static MethodInfo Handler(string name)
        {
            // Declared only: `Form` has an `OnFormClosing` of its own.
            var handler = typeof(DatabaseOperationsForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            Assert.That(handler, Is.Not.Null, "the window has no " + name);
            return handler;
        }

        private static FieldInfo Field(string name)
        {
            var field = typeof(DatabaseOperationsForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "the window has no " + name);
            return field;
        }

        private static IEnumerable<MethodBase> MethodsIn(Type type)
        {
            var declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            return type.GetMethods(declared).Cast<MethodBase>()
                .Concat(type.GetConstructors(declared))
                .Where(method => method.GetMethodBody() != null)
                .Concat(type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).SelectMany(MethodsIn));
        }

        private static Seen Read(PwDatabase database, Subject subject)
        {
            StoreState state;
            using (var reading = new KdbxStore(database, GateVersion.Current, NullGateLog.Instance).Read())
            {
                state = reading.State;
            }

            return new Seen
            {
                State = state,
                Effect = subject != null && state == StoreState.Whole && subject.Landed(database),
                History = database.RootGroup.GetEntries(true).Sum(entry => (int)entry.History.UCount),
                Deleted = (int)database.DeletedObjects.UCount,
                OtherKey = database.CustomData.Get(OtherPluginKey) != null,
            };
        }

        private AdmissionRecord Admit(X509Certificate2 certificate)
        {
            var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, new[] { "ops" }, Served());
            var written = _writer.WriteAdmission(_database.Database, record);
            Assume.That(written.Ok, Is.True, written.Reason);
            return record;
        }

        private static string Told(AdmissionWrite written)
        {
            return written.Ok ? "landed" : "not landed: " + written.Reason;
        }

        private static string Told(VaultWrite written)
        {
            return written.Ok ? "landed" : "not landed: " + written.Reason;
        }

        private X509Certificate2 Issue(string name)
        {
            using (var reading = DatabaseAuthority.Of(_database.Database, null).Read())
            {
                return new AuthorityIssuer().IssueClient(reading.Material.AuthorityKey, name, new[] { "ops" }).Read();
            }
        }

        private string Served()
        {
            return StoreSeeds.Served(new StoredAdmissions(_database.Database).Store);
        }

        /// <summary>The writer's save, with the press armed for the moment it waits for.</summary>
        private void Save(PwDatabase database)
        {
            _saves++;
            var armed = _armed;
            _armed = null;
            if (armed == null)
            {
                database.Save(null);
                return;
            }

            // `MainForm.SaveDatabase` delivers this press as it blocks KeePass's interaction,
            // before `PwDatabase.Save` is called.
            if (armed.Moment == Moment.AsTheSaveBegins)
            {
                armed.Fire("as the save began");
            }

            database.Save(armed);

            // And it delivers this press as it lifts that block again, after the file is written.
            if (armed.Moment == Moment.AfterTheFile)
            {
                armed.Fire("once the file was written");
            }
        }

        /// <summary>A write, and what a database holding it holds.</summary>
        private sealed class Subject
        {
            private readonly Func<string> _perform;

            public Subject(Func<string> perform, Func<PwDatabase, bool> landed)
            {
                _perform = perform;
                Landed = landed;
            }

            public Func<PwDatabase, bool> Landed { get; }

            public string Perform()
            {
                return _perform();
            }
        }

        /// <summary>The parts of a database that a press or the write changes.</summary>
        private sealed class Seen
        {
            public StoreState State { get; set; }

            public bool Effect { get; set; }

            public int History { get; set; }

            public int Deleted { get; set; }

            public bool OtherKey { get; set; }

            public bool SameAs(Seen other)
            {
                return History == other.History && Deleted == other.Deleted && OtherKey == other.OtherKey;
            }

            public override string ToString()
            {
                return State + (Effect ? " with the write" : " without the write") + ", " + History + " history items, " +
                       Deleted + " deletion records, the other plugin's key " + (OtherKey ? "present" : "absent");
            }
        }

        /// <summary>
        /// The save's status logger, which presses at the moment it is armed for: the first time it
        /// is asked to go on while the key is derived, after the first entry is written, or after
        /// the last.
        /// </summary>
        private sealed class Armed : IStatusLogger
        {
            private readonly Action _press;
            private readonly List<string> _seen = new List<string>();

            public Armed(Moment moment, Action press)
            {
                Moment = moment;
                _press = press;
            }

            public Moment Moment { get; }

            public string Fired { get; private set; }

            public string Seen
            {
                get { return string.Join(", ", _seen); }
            }

            public void Fire(string when)
            {
                if (Fired != null)
                {
                    return;
                }

                _press();
                Fired = when;
                _seen.Add("pressed");
            }

            public void StartLogging(string strOperation, bool bWriteOperationToLog)
            {
            }

            public void EndLogging()
            {
            }

            public bool SetProgress(uint uPercent)
            {
                if (_seen.Count == 0 || _seen[_seen.Count - 1] != "progress")
                {
                    _seen.Add("progress");
                }

                if (Moment == Moment.AfterTheFirstEntry)
                {
                    Fire("after the first entry, at " + uPercent.ToString(CultureInfo.InvariantCulture) + " percent");
                }
                else if (Moment == Moment.AfterTheLastEntry && uPercent >= 100)
                {
                    Fire("after the last entry");
                }

                return true;
            }

            public bool SetText(string strNewText, LogStatusType lsType)
            {
                return true;
            }

            public bool ContinueWork()
            {
                if (_seen.Count == 0 || _seen[_seen.Count - 1] != "deriving")
                {
                    _seen.Add("deriving");
                }

                if (Moment == Moment.InTheKeyDerivation)
                {
                    Fire("while the key was derived");
                }

                return true;
            }
        }
    }
}
