using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Acl;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The whole plugin except the two classes that cannot exist without KeePass: real host, real
    /// injector, real panel, with only the window notifications faked. This is the closest a
    /// hermetic test gets to what a user sees, and it fails if any of the pieces stop fitting.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class GateWiringTests
    {
        /// <summary>
        /// The authority the client certificates here are issued by, made once for the fixture,
        /// since a test reads only the certificates it issues: the database's own authority is
        /// the authority each test creates.
        /// </summary>
        private TestAuthority _issuer;

        [OneTimeSetUp]
        public void MintTheAuthority()
        {
            _issuer = TestAuthority.New();
        }

        [OneTimeTearDown]
        public void LetTheAuthorityGo()
        {
            _issuer.Dispose();
        }

        private FakeWindowEventSource _windows;
        private RecordingGateLog _log;
        private TabPageInjector _injector;
        private FakeGateDatabase _database;
        private GateHost _host;

        [SetUp]
        public void SetUp()
        {
            _windows = new FakeWindowEventSource();
            _log = new RecordingGateLog();
            _database = new FakeGateDatabase();
            _injector = new TabPageInjector(
                new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database),
                    new FakePrompt(false),
                    _log,
                    null,
                    null,
                    null,
                    new AdmissionAudit(NullGateAudit.Instance),
                    new SessionRefusals(),
                    new ApprovalBook()),
                _log);
            _host = new GateHost(_windows, new TypeNameFormMatcher(typeof(TestDialogForm).FullName), _injector, _log);
        }

        [TearDown]
        public void TearDown()
        {
            _host.Dispose();
        }

        [Test]
        public void A_settings_dialog_opening_gains_a_KPG_tab_showing_the_authority()
        {
            _host.Start();

            using (var form = Dialogs.WithNestedTabControl("General", "Security"))
            {
                _windows.RaiseWindowAdded(form);

                var page = ControlTree.FindByName<TabPage>(form, GateTab.PageControlName);
                Assert.That(page, Is.Not.Null);
                Assert.That(page.Text, Is.EqualTo(GateTab.Text));

                var status = ControlTree.FindByName<Label>(form, GateTab.StatusLabelName);
                Assert.That(status.Text, Is.EqualTo(AuthorityDescription.AbsentHeadline));
            }
        }

        [Test]
        public void The_dialog_closing_takes_the_tab_with_it()
        {
            _host.Start();

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _windows.RaiseWindowAdded(form);
                _windows.RaiseWindowRemoved(form);

                Assert.That(ControlTree.FindByName<TabPage>(form, GateTab.PageControlName), Is.Null);
                Assert.That(Dialogs.TabsOf(form).TabPages.Cast<TabPage>().Select(p => p.Text),
                    Is.EqualTo(new[] { "General" }));
            }
        }

        [Test]
        public void Stopping_with_a_dialog_still_open_takes_the_tab_back()
        {
            _host.Start();

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _windows.RaiseWindowAdded(form);

                _host.Stop();

                Assert.That(ControlTree.FindByName<TabPage>(form, GateTab.PageControlName), Is.Null);
                Assert.That(_injector.AttachedCount, Is.Zero);
            }
        }

        [Test]
        public void Nothing_in_the_whole_run_was_reported_as_a_failure()
        {
            _host.Start();

            using (var form = Dialogs.WithNestedTabControl("General"))
            {
                _windows.RaiseWindowAdded(form);
                _windows.RaiseWindowRemoved(form);
            }

            _host.Stop();

            Assert.That(_log.Errors, Is.Empty);
            Assert.That(_log.Warnings, Is.Empty);
        }

        [Test]
        public void A_failure_applying_the_tab_on_OK_is_counted_where_the_Tools_window_reads_it()
        {
            // H042: the handler applying what the tab held is one of KeePass's window event
            // handlers that catch everything, and it logged at the level that means a defect
            // without counting one, so the Tools window's incidents never showed it.
            var incidents = new GateIncidents(_log);
            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                new AdmissionAudit(NullGateAudit.Instance), new SessionRefusals(), new ApprovalBook());

            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var panel = (AuthorityPanel)factory.CreatePanel(form))
            {
                panel.CreateAuthority();
                _database.MarkThrows = new InvalidOperationException("invented for the test");

                form.DialogResult = DialogResult.OK;
                form.RaiseClosed();

                Assert.That(incidents.Count, Is.EqualTo(1), "the failure was not counted");
                Assert.That(incidents.Recent.Single(), Does.Contain("did not run to its end"));
            }
        }

        [Test]
        public void A_store_write_the_writer_refuses_at_OK_is_logged_and_counts_no_incident()
        {
            // As the writer's guard refuses a write where KeePass is part way through something of
            // its own: an answer and no defect, so no incident, and the log names what was not
            // written.
            var incidents = new GateIncidents(_log);
            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                new AdmissionAudit(NullGateAudit.Instance), new SessionRefusals(), new ApprovalBook());

            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var panel = (AuthorityPanel)factory.CreatePanel(form))
            {
                panel.CreateAuthority();
                _database.Records.RefuseWrites = "KeePass is part way through a save";

                form.DialogResult = DialogResult.OK;
                form.RaiseClosed();
            }

            Assert.That(incidents.Count, Is.EqualTo(0));
            Assert.That(
                _log.Warnings.Select(entry => entry.Message),
                Has.Some.Matches<string>(message => message.Contains("Create") && message.Contains("part way through a save")));
            Assert.That(StoreAuthorities.Served(_database.Store.Read()), Is.Null);
        }

        [Test]
        public void A_defect_naming_the_clients_at_OK_keeps_no_revocation_from_landing()
        {
            // The clients' certificates are named for the audit's lines before OK's write deletes
            // their admissions, and a failure there, in the same step as applying what the tab
            // held, dropped every revocation the clients page had already shown gone.
            var incidents = new GateIncidents(_log);
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var admission = Admit(client);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                    new AdmissionAudit(NullGateAudit.Instance), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.Revoke(admission.ClientKey), Is.Null);

                    _database.Records.NextReadThrows = new NullReferenceException("a defect naming the clients");
                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(admission.AdmissionKey), Is.Null, "the revocation never landed");
                Assert.That(incidents.Recent, Has.Exactly(1).Contains(nameof(NullReferenceException)));
            }
        }

        [Test]
        public void A_store_kept_on_the_Store_page_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // `STORE.md` §649 and `docs/audit.md`: the line names the key kept, every key set aside
            // and how many clients those stores admitted.
            var audit = new RecordingAudit();
            StoreChooserTests.OwnAndForeign(_database.Records, out var own, out var foreign);
            using (var reading = _database.Store.Read())
            {
                Assume.That(new AuthorityService(_database.Store, _log).KeepStore(own, reading.Found.Select(key => key.Name).ToList(), true).Succeeded, Is.True);
            }

            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());
            foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    panel.AskToKeepStore = (choice, name) => foreign;
                    panel.ChooseStore();
                    form.DialogResult = answer;
                    form.RaiseClosed();
                }

                if (answer == DialogResult.Cancel)
                {
                    Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                }
            }

            var line = audit.Entries.Single();
            Assert.That(line.Decision, Is.EqualTo(AuditEntry.Kept));
            Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.KeptReason));
            Assert.That(line.StoreKey, Is.EqualTo(CertificateDigest.Shorten(foreign)));
            Assert.That(line.SetAside, Is.EqualTo(new[] { CertificateDigest.Shorten(own) }));
            Assert.That(line.Clients, Is.EqualTo(1), "the client the store set aside admitted");
            Assert.That(line.DatabaseId, Is.Null, "the store kept serves no authority");
        }

        [TestCase("start", TestName = "Start store again lets go of the approvals held for the authority it sets aside at OK and never on Cancel")]
        [TestCase("recreate", TestName = "Recreate lets go of the approvals held for the authority it sets aside at OK and never on Cancel")]
        [TestCase("delete", TestName = "Delete lets go of the approvals held for the authority it sets aside at OK and never on Cancel")]
        public void An_authority_set_aside_at_OK_lets_go_of_the_approvals_held_for_it(string how)
        {
            // `PAIRING.md` §311: an approval held for a retry under an authority that a start of
            // the store, a Recreate or a Delete sets aside can never be written, and the dialog's
            // OK lets go of it, a pairing's and a renewal's alike. An approval held for another
            // database's authority stays held, and a Cancel lets go of nothing.
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);
            string served;
            using (var reading = _database.Store.Read())
            {
                served = StoreAuthorities.Served(reading);
            }

            var approvals = new ApprovalBook();
            var until = PairingClock.Default.Read().After(TimeSpan.FromMinutes(6));
            var pairing = approvals.Hold("pairing", served, new[] { "ops" }, TimeSpan.FromDays(30), AskedProfiles.Unreadable(), until, approvals.Mark());
            var renewal = approvals.HoldRenewal(
                "renewal", served, new[] { "ops" }, TimeSpan.FromDays(30), new[] { "ops" }, "entry", "client", until, approvals.Mark(), null);
            var elsewhere = approvals.Hold("elsewhere", "another authority", new[] { "ops" }, TimeSpan.FromDays(30), AskedProfiles.Unreadable(), until, approvals.Mark());

            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null,
                new AdmissionAudit(NullGateAudit.Instance), new SessionRefusals(), approvals);

            foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    switch (how)
                    {
                        case "start":
                            panel.StartStoreAgain();
                            break;
                        case "recreate":
                            panel.RecreateAuthority();
                            break;
                        default:
                            panel.DeleteAuthority();
                            break;
                    }

                    form.DialogResult = answer;
                    form.RaiseClosed();
                }

                if (answer == DialogResult.Cancel)
                {
                    Assert.That(approvals.Count, Is.EqualTo(3), "a Cancel lets go of nothing");
                }
            }

            using (var reading = _database.Store.Read())
            {
                Assume.That(StoreAuthorities.Served(reading), Is.Not.EqualTo(served), "the authority was set aside");
            }

            Assert.That(approvals.Holds(pairing), Is.False, "a pairing's approval goes");
            Assert.That(approvals.Holds(renewal), Is.False, "a renewal's approval goes");
            Assert.That(pairing.SetAside && renewal.SetAside, Is.True, "each is marked with why it went");
            Assert.That(approvals.Holds(elsewhere), Is.True, "another authority's stays");
        }

        [Test]
        public void A_store_started_again_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // `STORE.md` §632 and `docs/audit.md`: the line names the new authority, the new key,
            // every key set aside and how many clients stopped being admitted.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);
            string earlier;
            using (var reading = _database.Store.Read())
            {
                earlier = reading.InForce.Key.Name;
            }

            // A client of the authority served, which gets in, as the clients page counts it.
            using (var client = new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(_database.Store, StoreSeeds.Served(_database.Store)), "agent-fictitious", new[] { "ops" }).Read())
            {
                StoreSeeds.Admit(_database.Store, client, DateTimeOffset.UtcNow, "ops");
            }

            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

            foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    panel.StartStoreAgain();
                    form.DialogResult = answer;
                    form.RaiseClosed();
                }

                if (answer == DialogResult.Cancel)
                {
                    Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                    Assert.That(_database.Store.Read().InForce.Key.Name, Is.EqualTo(earlier));
                }
            }

            var line = audit.Entries.Single();
            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.InForce.Key.Name, Is.Not.EqualTo(earlier));
                Assert.That(line.DatabaseId, Is.EqualTo(StoreAuthorities.Served(reading)), "named by the new authority");
                Assert.That(line.StoreKey, Is.EqualTo(CertificateDigest.Shorten(reading.InForce.Key.Name)));
            }

            Assert.That(line.Decision, Is.EqualTo(AuditEntry.Started));
            Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.StartedReason));
            Assert.That(line.SetAside, Is.EqualTo(new[] { CertificateDigest.Shorten(earlier) }));
            Assert.That(line.Clients, Is.EqualTo(1));
            Assert.That(line.Line(), Does.Contain("\"decision\":\"started\"").And.Contain("\"setAside\":[").And.Contain("\"clients\":1"));
        }

        [Test]
        public void A_seal_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // `STORE.md` §625 and `docs/audit.md`: the line names the database the sealed store
            // serves, why the store was stopped, and what the seal wrote and deleted.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);
            string databaseId;
            using (var reading = _database.Store.Read())
            {
                databaseId = StoreAuthorities.Served(reading);
                _database.Records.Drop(reading.InForce.Heads.Single().Hex);
            }

            var reason = _database.Store.Read().Reason;
            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

            foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    panel.AskToSeal = summary => true;
                    panel.SealAgain();
                    form.DialogResult = answer;
                    form.RaiseClosed();
                }

                if (answer == DialogResult.Cancel)
                {
                    Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                    Assert.That(_database.Store.Read().State, Is.EqualTo(StoreState.Stopped));
                }
            }

            var line = audit.Entries.Single();
            Assert.That(_database.Store.Read().State, Is.EqualTo(StoreState.Whole));
            Assert.That(line.Decision, Is.EqualTo(AuditEntry.Sealed));
            Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.SealedReason));
            Assert.That(line.Stopped, Is.EqualTo(reason));
            Assert.That(line.DatabaseId, Is.EqualTo(databaseId));
            Assert.That(line.Written, Is.Empty, "no version was lost");
            Assert.That(line.Deleted, Is.Empty, "and nothing was damage");
            Assert.That(line.Line(), Does.Contain("\"decision\":\"sealed\"").And.Contain("\"stopped\":").And.Contain("\"written\":[]"));
            Assert.That(
                _log.Entries.Select(entry => entry.Message),
                Has.Some.StartsWith(SealActs.Name + ": the store was stopped: " + reason));
        }

        [Test]
        public void A_compaction_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // `STORE.md` §643 and `docs/audit.md`: the line names the database the store serves,
            // how many identifiers the ledger of replaced entries names and how many statements of
            // certificates taken away it carries and moved, and the log names the act with its
            // counts.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);
            StoreSeeds.Name(_database.Store, "pf");
            StoreSeeds.Name(_database.Store, "pg");
            StoreSeeds.TakeAway(_database.Store, new string('c', 64));
            string databaseId;
            int named;
            int replaced;
            using (var reading = _database.Store.Read())
            {
                databaseId = StoreAuthorities.Served(reading);
                named = CompactActs.Names(reading.InForce).Count;
                Assume.That(named, Is.GreaterThan(1));
                Assume.That(reading.InForce.HeadsInForce, Has.Count.EqualTo(1));
                replaced = reading.InForce.After.Count - 1;
            }

            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

            foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    panel.AskToCompact = (before, after, moved, versions, statements) => true;
                    panel.CompactStore();
                    form.DialogResult = answer;
                    form.RaiseClosed();
                }

                if (answer == DialogResult.Cancel)
                {
                    Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                    Assert.That(_database.Store.Read().InForce.Ledger.Present, Is.Empty);
                }
            }

            var line = audit.Entries.Single();
            using (var reading = _database.Store.Read())
            {
                Assert.That(reading.State, Is.EqualTo(StoreState.Whole), reading.Reason);
                Assert.That(StoreLedgers.InForce(reading.InForce), Has.Count.EqualTo(1));
                Assert.That(StoreLedgers.Named(reading.InForce), Is.EqualTo(named));
            }

            Assert.That(line.Decision, Is.EqualTo(AuditEntry.Compacted));
            Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.CompactedReason));
            Assert.That(line.DatabaseId, Is.EqualTo(databaseId));
            Assert.That(line.Named, Is.EqualTo(named));
            Assert.That(line.AdmissionKey, Is.Null);
            Assert.That(line.ClientKey, Is.Null);
            Assert.That(line.Automatic, Is.False, "pressed");
            Assert.That(line.Carried, Is.EqualTo(1), "the statement of the certificate taken away");
            Assert.That(line.Moved, Is.EqualTo(1), "taken out of the summary entry");
            Assert.That(line.Line(), Does.Contain("\"decision\":\"compacted\"").And.Contain("\"reason\":\"store compacted\"").And.Contain("\"named\":" + named)
                .And.Contain("\"carried\":1").And.Contain("\"moved\":1").And.Contain("\"automatic\":false"));
            Assert.That(
                _log.Entries.Select(entry => entry.Message),
                Has.Some.EqualTo(CompactActs.Name + ": the names of " + replaced + " summary entries replaced moved into the ledger of replaced entries, which names "
                                 + named + " identifiers; ledgers folded none; the statements of certificates taken away it carries 1, of them moved out of the summary entry 1"));
        }

        [Test]
        public void An_authority_kept_on_the_authority_page_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // `STORE.md` §614 and `docs/audit.md`: Choose on the KPG tab keeps an authority as the
            // question over KeePass's main window does, and the line is the same, about the
            // authority kept, once the dialog's OK has written it.
            var audit = new RecordingAudit();
            var candidates = StoreSeeds.Undecided(_database.Store);
            var factory = new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());
            foreach (var answer in new[] { DialogResult.Cancel, DialogResult.OK })
            {
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    panel.AskToKeepAuthority = (choice, name) => candidates[1];
                    panel.ChooseAuthority();
                    form.DialogResult = answer;
                    form.RaiseClosed();
                }

                if (answer == DialogResult.Cancel)
                {
                    Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                }
            }

            var line = audit.Entries.Single();
            Assert.That(line.Decision, Is.EqualTo(AuditEntry.AuthorityKept));
            Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.AuthorityKeptReason));
            Assert.That(line.DatabaseId, Is.EqualTo(candidates[1]), "the authority kept");
        }

        [Test]
        public void The_factory_the_plugin_builds_cannot_be_given_no_audit()
        {
            // A factory given no audit wrote nothing down and gave no sign of it, so whether the
            // operator's revocations reached the file depended on one argument in the wiring that
            // nothing read. The plugin's own load builds it with this constructor, so a null there
            // stops the load.
            Assert.Throws<ArgumentNullException>(() => new AuthorityPanelFactory(
                new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, null, new SessionRefusals(), new ApprovalBook()));
        }

        [Test]
        public void A_revocation_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // The moment it takes effect, which is OK: until then it waits in the dialog's buffer
            // with everything else on the tab, and Cancel takes it away with nothing written.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            string databaseId;
            using (var reading = new AuthorityService(_database.Store, _log).Read())
            {
                databaseId = reading.Material.AuthorityDigest;
            }

            using (var paired = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                // A client that renewed: each line names a certificate and the client the
                // revocation ended, whose key is neither certificate's own.
                var pairedWith = Admit(paired);
                var key = Admit(client, pairedWith).AdmissionKey;
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                RevokeAndClose(factory, pairedWith.ClientKey, DialogResult.Cancel);

                Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                Assert.That(Admitted(key), Is.Not.Null);

                RevokeAndClose(factory, pairedWith.ClientKey, DialogResult.OK);

                Assert.That(
                    audit.Entries.Select(entry => entry.AdmissionKey),
                    Is.EquivalentTo(new[] { pairedWith.AdmissionKey, key }));
                var line = audit.Entries.Single(entry => entry.AdmissionKey == key);
                Assert.That(line.AdmissionKey, Is.EqualTo(key), "read before OK's write deleted the admission");
                Assert.That(line.ClientKey, Is.EqualTo(pairedWith.ClientKey));
                Assert.That(audit.Entries.Select(entry => entry.ClientKey), Has.No.Member(pairedWith.AdmissionKey));
                Assert.That(Admitted(key), Is.Null, "and the client is revoked all the same");
                Assert.That(line.OperationId, Is.Null, "no route asked for it");
                Assert.That(line.Decision, Is.EqualTo(AuditEntry.Revoked));
                Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.RevokedByOperatorReason));
                Assert.That(line.DatabaseId, Is.EqualTo(databaseId), "named as the gate names the database");
                Assert.That(line.Line(), Does.Not.Contain("reader"), "never a profile");
            }
        }

        [Test]
        public void A_revocation_writes_a_line_for_each_certificate_of_the_client_and_the_client_key_alone_where_the_copy_holds_none()
        {
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            // The first past its dates: a line is owed for each certificate, whatever its dates.
            var past = DateTimeOffset.UtcNow.AddDays(-2);
            using (var first = Minted.Named("CN=agent-fictitious").Lasting(past, past.AddDays(1)).SelfSigned().Read())
            using (var renewed = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var pairing = Admit(first);
                var client = pairing.ClientKey;
                var second = Admit(renewed, pairing).AdmissionKey;
                var elsewhere = new string('e', 64);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.Revoke(client), Is.Null);
                    Assert.That(panel.Revoke(elsewhere), Is.Null, "a client this copy holds no certificate of");

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(
                    audit.Entries.Select(line => (line.AdmissionKey, line.ClientKey)),
                    Is.EquivalentTo(new[] { (pairing.AdmissionKey, client), (second, client), (null, elsewhere) }));
            }
        }

        [Test]
        public void A_client_renewed_between_its_revocation_and_the_OK_is_revoked_with_the_certificate_it_got()
        {
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var first = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var renewed = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var pairing = Admit(first);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                string second;
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.Revoke(pairing.ClientKey), Is.Null);
                    second = Admit(renewed, pairing).AdmissionKey;

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(pairing.AdmissionKey), Is.Null);
                Assert.That(Admitted(second), Is.Null);
                Assert.That(audit.Entries.Select(line => line.AdmissionKey), Is.EquivalentTo(new[] { pairing.AdmissionKey, second }));
            }
        }

        [Test]
        public void A_revocation_writes_lines_only_for_the_certificates_this_copy_admitted()
        {
            // The client holds a certificate that admits, a certificate under an authority that is
            // not served, and a certificate a second client's admission names as well. Only the
            // first admitted anybody before the OK, so only the first was ended by it.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var admitted = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var elsewhere = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var twice = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var admission = Admit(admitted);
                var client = admission.ClientKey;
                StoreSeeds.Client(_database.Store, AdmissionRecord.For(
                    elsewhere, DateTimeOffset.UtcNow, new[] { "reader" }, new string('b', 64), client, admission.AdmissionKey).Members());
                var served = StoreSeeds.Served(_database.Store);
                StoreSeeds.Client(_database.Store, AdmissionRecord.For(
                    twice, DateTimeOffset.UtcNow, new[] { "reader" }, served, client, admission.AdmissionKey).Members());
                StoreSeeds.Client(_database.Store, AdmissionRecord.For(
                    twice, DateTimeOffset.UtcNow, new[] { "reader" }, served, new string('d', 64), null).Members());
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                RevokeAndClose(factory, client, DialogResult.OK);

                Assert.That(
                    audit.Entries.Select(line => (line.AdmissionKey, line.ClientKey)),
                    Is.EqualTo(new[] { (admission.AdmissionKey, client) }));
            }
        }

        [Test]
        public void A_store_that_reads_no_more_after_the_OK_loses_no_line_of_a_revocation()
        {
            // An OK that lets a client renew again reads the store once more for a warning, and a
            // reading that throws there must not take the line of a revocation on the same OK along.
            var audit = new RecordingAudit();
            var incidents = new GateIncidents(_log);
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var revoked = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var allowed = _issuer.IssueClientToRead("agent-invented", "reader"))
            {
                var client = Admit(revoked).ClientKey;
                StoreSeeds.Refuse(_database.Store, Admit(allowed).ClientKey, RenewalRefusal.Forever());
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                    new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                    Assert.That(list.AllowRenewal(Enumerable.Range(0, 2).Single(index => list.StandingAt(index) != null)), Is.Null);
                    Assert.That(panel.Revoke(client), Is.Null);

                    _database.Records.AfterWrite = () => _database.Records.ThrowOnRead = new InvalidOperationException("a store that will not read");
                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                    _database.Records.ThrowOnRead = null;
                }

                Assert.That(incidents.Recent, Has.Exactly(1).Contains(nameof(InvalidOperationException)), "the reading for the warning threw");
                Assert.That(audit.Entries.Select(line => line.ClientKey), Is.EqualTo(new[] { client }));
            }
        }

        [Test]
        public void A_defect_writing_a_revocation_s_lines_loses_nothing_else_of_the_OK()
        {
            // The lines are written once the store holds the revocation, and a defect in writing
            // them reaches the dialog close's catch-all once the buffer is let go: a profile added
            // on the same OK, in the same write, is on the list all the same.
            var incidents = new GateIncidents(_log);
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var admission = Admit(certificate);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                    new AdmissionAudit(new ThrowingAudit()), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    var profiles = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                    profiles.Add("deploy");
                    Assume.That(profiles.Shown, Has.Member("deploy"), "the profile waits for OK");
                    Assert.That(panel.Revoke(admission.ClientKey), Is.Null);

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(admission.AdmissionKey), Is.Null, "the revocation is in the store");
                Assert.That(Named("deploy"), Is.True, "and the profile added on the same OK is on the list");
                Assert.That(incidents.Recent, Has.Exactly(1).Contains(nameof(NullReferenceException)), "the defect reached the catch-all");
                Assert.That(incidents.Recent.Single(), Does.StartWith("the OK of the " + GateName.Product + " tab did not run to its end"),
                    "true of an OK whose store's part was written");
                Assert.That(
                    _log.Entries.Where(entry => entry.Level == GateLogFormat.InfoLevel).Select(entry => entry.Message),
                    Has.Some.Contains("the plugin's store holds what the " + GateName.Product + " tab held").And.Contains(CertificateDigest.Shorten(admission.ClientKey)),
                    "and a line telling what landed is written before the lines that threw");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_client_whose_renewals_are_allowed_and_that_is_then_revoked_is_revoked_alone(bool stored)
        {
            var session = new SessionRefusals();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var admission = Admit(client);
                if (stored)
                {
                    StoreSeeds.Refuse(_database.Store, admission.ClientKey, RenewalRefusal.Forever());
                }
                else
                {
                    session.Refuse(admission.ClientKey);
                }

                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null,
                    new AdmissionAudit(NullGateAudit.Instance), session, new ApprovalBook());
                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.AllowRenewal(admission.ClientKey), Is.Null);
                    Assert.That(panel.Revoke(admission.ClientKey), Is.Null);
                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(admission.AdmissionKey), Is.Null, "the revocation is in the store");
                Assert.That(_log.Entries.Select(entry => entry.Message), Has.None.Contains("are asked about again"));
                Assert.That(_log.Entries.Select(entry => entry.Message), Has.None.Contains(RenewalActs.LiftName));
            }
        }

        [Test]
        public void A_defect_writing_a_revocation_s_lines_keeps_no_answer_lifted_for_the_session_standing()
        {
            // The steps after the database's half run whatever the lines came to, as that half
            // does: an answer lifted for this session on the same OK is lifted, and its line is in
            // the log, and the defect reaches the dialog close's catch-all once they have run.
            var incidents = new GateIncidents(_log);
            var session = new SessionRefusals();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var revoked = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var refused = _issuer.IssueClientToRead("agent-invented", "reader"))
            {
                var admission = Admit(revoked);
                var other = Admit(refused).ClientKey;
                session.Refuse(other);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                    new AdmissionAudit(new ThrowingAudit()), session, new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.AllowRenewal(other), Is.Null);
                    Assert.That(panel.Revoke(admission.ClientKey), Is.Null);

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(admission.AdmissionKey), Is.Null, "the revocation is in the store");
                Assert.That(session.Refuses(other), Is.False, "the answer for this session is lifted");
                Assert.That(
                    _log.Entries.Select(entry => entry.Message),
                    Has.Some.Contains("renewals of the client " + CertificateDigest.Shorten(other)).And.Contains("for this session"));
                Assert.That(incidents.Recent, Has.Exactly(1).Contains(nameof(NullReferenceException)), "the defect reached the catch-all");
            }
        }

        [Test]
        public void A_certificate_taken_away_is_written_down_when_the_dialogs_OK_lands_it_and_never_on_Cancel()
        {
            // The line of a certificate the operator took away: the certificate, the client its
            // admission named, and the operator's revocation as the reason.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            string databaseId;
            using (var reading = new AuthorityService(_database.Store, _log).Read())
            {
                databaseId = reading.Material.AuthorityDigest;
            }

            using (var paired = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var renewed = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var first = Admit(paired);
                var second = Admit(renewed, first);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                TakeAwayAndClose(factory, first.AdmissionKey, DialogResult.Cancel);

                Assert.That(audit.Entries, Is.Empty, "a Cancel took it away again");
                Assert.That(Admitted(first.AdmissionKey), Is.Not.Null);

                TakeAwayAndClose(factory, first.AdmissionKey, DialogResult.OK);

                var line = audit.Entries.Single();
                Assert.That(line.AdmissionKey, Is.EqualTo(first.AdmissionKey));
                Assert.That(line.ClientKey, Is.EqualTo(first.ClientKey));
                Assert.That(line.Decision, Is.EqualTo(AuditEntry.Revoked));
                Assert.That(line.Reason, Is.EqualTo(AdmissionAudit.RevokedByOperatorReason));
                Assert.That(line.DatabaseId, Is.EqualTo(databaseId));
                Assert.That(Admitted(first.AdmissionKey), Is.Null, "the certificate is taken away");
                Assert.That(Admitted(second.AdmissionKey), Is.Not.Null, "and the client is not revoked");
            }
        }

        [Test]
        public void A_defect_writing_a_taken_certificate_s_line_loses_nothing_else_of_the_OK()
        {
            var incidents = new GateIncidents(_log);
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var key = Admit(certificate).AdmissionKey;
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, incidents,
                    new AdmissionAudit(new ThrowingAudit()), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName).Add("deploy");
                    Assert.That(panel.TakeAway(key), Is.Null);

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(key), Is.Null, "the certificate is taken away");
                Assert.That(Named("deploy"), Is.True, "and the profile added on the same OK is on the list");
                Assert.That(incidents.Recent, Has.Exactly(1).Contains(nameof(NullReferenceException)));
            }
        }

        [Test]
        public void A_certificate_taken_away_and_its_client_revoked_on_one_OK_is_written_down_once()
        {
            // The revocation ends the certificate as well and writes its line; the certificate
            // taken away beside it writes no second line.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var paired = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            using (var renewed = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var first = Admit(paired);
                var second = Admit(renewed, first);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.TakeAway(first.AdmissionKey), Is.Null);
                    Assert.That(panel.Revoke(first.ClientKey), Is.Null);

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(
                    audit.Entries.Select(line => line.AdmissionKey),
                    Is.EquivalentTo(new[] { first.AdmissionKey, second.AdmissionKey }));
                Assert.That(audit.Entries.Select(line => line.ClientKey), Is.All.EqualTo(first.ClientKey));
            }
        }

        [TestCase("listed twice")]
        [TestCase("not read")]
        public void A_certificate_that_admitted_nobody_before_OK_is_written_down_once_with_no_client(string how)
        {
            // The operator's act is on record, and no client is named as having held what
            // admitted nobody.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var key = CertificateDigest.Of(certificate);
                var members = AdmissionRecord.For(
                        certificate, DateTimeOffset.UtcNow, new[] { "reader" }, Served(), CertificateDigest.ClientKeyOf(certificate), null)
                    .Members().ToDictionary(member => member.Key, member => member.Value);
                if (how == "listed twice")
                {
                    Admit(certificate);
                    members["client"] = new string('e', 64);
                }
                else
                {
                    members["der"] = "not base64";
                }

                StoreSeeds.Client(_database.Store, members);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                TakeAwayAndClose(factory, key, DialogResult.OK);

                var line = audit.Entries.Single();
                Assert.That(line.AdmissionKey, Is.EqualTo(key));
                Assert.That(line.ClientKey, Is.Null);
            }
        }

        [Test]
        public void A_certificate_its_client_gave_up_before_OK_writes_nothing_at_OK_and_no_line()
        {
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var key = Admit(certificate).AdmissionKey;
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.TakeAway(key), Is.Null);
                    StoreSeeds.TakeAway(_database.Store, key);

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(audit.Entries, Is.Empty);
                using (var reading = _database.Store.Read())
                {
                    Assert.That(reading.InForce.StatementsOf(key), Has.Count.EqualTo(1), "the statement its client wrote, and none of the OK's");
                }

                Assert.That(
                    _log.Entries.Where(entry => entry.Level == GateLogFormat.InfoLevel).Select(entry => entry.Message),
                    Has.Some.Contains(CertificateDigest.Shorten(key)).And.Contains("nothing was left to write"),
                    "the press that came to nothing is in the log");
            }
        }

        [Test]
        public void A_certificate_taken_away_with_the_store_unreadable_before_OK_is_written_down_with_no_client()
        {
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var key = Admit(certificate).AdmissionKey;
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    Assert.That(panel.TakeAway(key), Is.Null);
                    _database.Records.NextReadThrows = new InvalidOperationException("a store that will not read");

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Admitted(key), Is.Null, "taken away all the same");
                var line = audit.Entries.Single();
                Assert.That(line.AdmissionKey, Is.EqualTo(key));
                Assert.That(line.ClientKey, Is.Null);
            }
        }

        /// <summary>The authority the database serves now.</summary>
        private string Served()
        {
            using (var reading = _database.Store.Read())
            {
                return StoreAuthorities.Served(reading);
            }
        }

        [Test]
        public void A_revocation_in_a_database_serving_no_authority_names_no_database()
        {
            // The line names the authority served once OK is through, and where two copies each
            // made an authority there is none. Nothing was admitted under no authority, so the
            // line names the client key alone.
            var audit = new RecordingAudit();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var admission = Admit(client);
                StoreSeeds.Beside(_database.Store);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null, new AdmissionAudit(audit), new SessionRefusals(), new ApprovalBook());

                RevokeAndClose(factory, admission.ClientKey, DialogResult.OK);

                var line = audit.Entries.Single();
                Assert.That(line.AdmissionKey, Is.Null);
                Assert.That(line.ClientKey, Is.EqualTo(admission.ClientKey), "the client the revocation ended");
                Assert.That(line.DatabaseId, Is.Null);
            }
        }

        /// <summary>
        /// Takes a certificate away on a fresh tab and closes its dialog with the answer given.
        /// </summary>
        private static void TakeAwayAndClose(AuthorityPanelFactory factory, string admissionKey, DialogResult result)
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var panel = (AuthorityPanel)factory.CreatePanel(form))
            {
                Assert.That(panel.TakeAway(admissionKey), Is.Null);

                form.DialogResult = result;
                form.RaiseClosed();
            }
        }

        /// <summary>
        /// Presses revoke on a fresh tab and closes its dialog with the answer given.
        /// </summary>
        private static void RevokeAndClose(AuthorityPanelFactory factory, string clientKey, DialogResult result)
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var panel = (AuthorityPanel)factory.CreatePanel(form))
            {
                Assert.That(panel.Revoke(clientKey), Is.Null);

                form.DialogResult = result;
                form.RaiseClosed();
            }
        }

        /// <summary>
        /// Admits a certificate under the authority the database serves, as a pairing does, or as
        /// a renewal of the admission given does; answers the record written, which carries the
        /// certificate's admission key and the client key that names its client.
        /// </summary>
        private AdmissionRecord Admit(
            System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, AdmissionRecord renewing = null)
        {
            string served;
            using (var reading = _database.Store.Read())
            {
                served = StoreAuthorities.Served(reading);
            }

            var record = AdmissionRecord.For(
                certificate, DateTimeOffset.UtcNow, new[] { "reader" }, served,
                renewing == null ? CertificateDigest.ClientKeyOf(certificate) : renewing.ClientKey,
                renewing?.AdmissionKey);
            StoreSeeds.Admit(_database.Store, record);
            return record;
        }

        /// <summary>Whether a profile name is on the list of the database's store now.</summary>
        private bool Named(string profile)
        {
            using (var reading = _database.Records.Read())
            {
                return ProfileNames.Of(reading).Holds(profile);
            }
        }

        /// <summary>The admission of a certificate as the gate reads it now.</summary>
        private AdmissionRecord Admitted(string key)
        {
            using (var reading = _database.Store.Read())
            {
                return StoreAdmissions.Admitted(reading, key);
            }
        }

        [TestCase("forever")]
        [TestCase("until")]
        [TestCase("this session")]
        [TestCase("this session, over a store that takes no write")]
        public void Allow_renewal_lifts_each_kind_of_answer_on_OK_and_leaves_it_on_Cancel(string kind)
        {
            // M001: Allow renewal on the clients page lifts whichever answer stands, and waits for
            // the dialog's OK as a revocation does. The stored two are versions of the plugin's
            // store, `STORE.md` §618, this session's is the plugin's memory, and the gate reads
            // both, by the client.
            var session = new SessionRefusals();
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var admission = Admit(client);
                var key = admission.ClientKey;

                switch (kind)
                {
                    case "forever":
                        StoreSeeds.Refuse(_database.Store, key, RenewalRefusal.Forever());
                        break;
                    case "until":
                        StoreSeeds.Refuse(_database.Store, key, RenewalRefusal.Until(DateTimeOffset.UtcNow.AddDays(7)));
                        break;
                    case "this session":
                        session.Refuse(key);
                        break;
                    default:
                        session.Refuse(key);
                        _database.Records.Unwritable = "the dialogs were not watched";
                        break;
                }

                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null,
                    new AdmissionAudit(NullGateAudit.Instance), session, new ApprovalBook());

                AllowAndClose(factory, key, DialogResult.Cancel);
                Assert.That(Stands(session, key), Is.True, "Cancel took the press away");

                AllowAndClose(factory, key, DialogResult.OK);
                Assert.That(Stands(session, key), Is.False, "OK lifted it");
                Assert.That(Admitted(admission.AdmissionKey), Is.Not.Null, "and the client is still admitted");
                Assert.That(
                    _log.Entries.Where(entry => entry.Level == GateLogFormat.InfoLevel).Select(entry => entry.Message),
                    Has.Some.StartsWith("renewals of the client " + CertificateDigest.Shorten(key) + " are asked about again"),
                    "and the log tells the lift at OK");
            }
        }

        [Test]
        public void Allow_renewal_takes_the_red_off_a_client_whose_answer_ran_out_under_the_page()
        {
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var key = Admit(client).ClientKey;
                var sessions = new SessionRefusals();
                sessions.Refuse(key);
                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null,
                    new AdmissionAudit(NullGateAudit.Instance), sessions, new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                    Assume.That(list.StandingAt(0), Is.Not.Null, "the page shows the answer");
                    sessions.Lift(key);

                    Assert.That(list.AllowRenewal(0), Is.Null);
                    Assert.That(list.StandingAt(0), Is.Null);
                }
            }
        }

        [Test]
        public void An_answer_the_store_takes_no_write_for_is_not_lifted_and_the_page_gives_the_reason()
        {
            // `STORE.md` §636: where the store takes no write in the session, Allow renewal is
            // still offered, lifts nothing of the store and states why under the list.
            Assume.That(new AuthorityService(_database.Store, _log).Create().Succeeded, Is.True);

            using (var client = _issuer.IssueClientToRead("agent-fictitious", "reader"))
            {
                var key = Admit(client).ClientKey;
                StoreSeeds.Refuse(_database.Store, key, RenewalRefusal.Forever());
                _database.Records.Unwritable = "the dialogs were not watched";

                var factory = new AuthorityPanelFactory(
                    new FakeDatabaseSource(_database), new FakePrompt(true), _log, null, null, null,
                    new AdmissionAudit(NullGateAudit.Instance), new SessionRefusals(), new ApprovalBook());

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = (AuthorityPanel)factory.CreatePanel(form))
                {
                    var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                    Assert.That(list.StandingAt(0), Is.Not.Null, "the page shows the answer");

                    Assert.That(list.AllowRenewal(0), Does.StartWith(ClientList.StaysRefusedText + "the dialogs were not watched"));
                    Assert.That(list.StandingAt(0), Is.Not.Null, "and the red stays");

                    form.DialogResult = DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Stands(new SessionRefusals(), key), Is.True, "nothing was lifted");
            }
        }

        /// <summary>Presses Allow renewal on a fresh tab and closes its dialog with the answer given.</summary>
        private static void AllowAndClose(AuthorityPanelFactory factory, string key, DialogResult result)
        {
            using (var form = Dialogs.WithNestedTabControl("General"))
            using (var panel = (AuthorityPanel)factory.CreatePanel(form))
            {
                var list = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                Assert.That(list.StandingAt(0), Is.Not.Null, "the page shows the answer");

                Assert.That(panel.AllowRenewal(key), Is.Null);
                panel.Describe();
                Assert.That(list.StandingAt(0), Is.Null, "and stops showing it at once");

                form.DialogResult = result;
                form.RaiseClosed();
            }
        }

        private bool Stands(SessionRefusals session, string key)
        {
            using (var reading = _database.Store.Read())
            {
                return StoredRenewals.AnswerOf(reading.InForce, key) != null || session.Refuses(key);
            }
        }

        /// <summary>An audit with a defect: every line it is given throws.</summary>
        private sealed class ThrowingAudit : IGateAudit
        {
            public bool Keeps
            {
                get { return true; }
            }

            public void Record(AuditEntry entry)
            {
                throw new NullReferenceException("a defect writing an audit line");
            }

            public void WaitForRoom()
            {
            }
        }
    }
}
