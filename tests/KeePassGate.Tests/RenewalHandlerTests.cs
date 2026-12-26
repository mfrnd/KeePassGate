using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Gate;
using KeePassGate.Pairing;
using KeePassGate.Pipeline;
using KeePassGate.Spec;
using KeePassGate.Store;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Transport;
using KeePassGate.Vault;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace KeePassGate.Tests
{
    /// <summary>
    /// `renewCertificate`: an admitted client asking for a new certificate, through the router this
    /// plugin runs, with the operator played by a test.
    /// </summary>
    [TestFixture]
    public sealed class RenewalHandlerTests
    {
        /// <summary>
        /// The keys each test's authority is made over, minted once for the fixture: a test
        /// takes an authority of its own over them, `Afresh`, since tests here write into its
        /// store or set what it answers.
        /// </summary>
        private TestAuthority _minted;

        [OneTimeSetUp]
        public void MintTheAuthority()
        {
            _minted = TestAuthority.New();
        }

        [OneTimeTearDown]
        public void LetTheAuthorityGo()
        {
            _minted.Dispose();
        }

        private const string Peer = "127.0.0.1:60123";

        private TestAuthority _authority;
        private RecordingGateLog _log;
        private DateTimeOffset _now;
        private SessionRefusals _session;
        private RecordingAudit _audit;
        private ApprovalBook _held;
        private PairingOptions _options;
        private GateIncidents _incidents;

        [SetUp]
        public void SetUp()
        {
            _options = new PairingOptions();
            _audit = new RecordingAudit();
            _authority = _minted.Afresh();
            _log = new RecordingGateLog();
            _incidents = new GateIncidents(_log);
            _now = DateTimeOffset.UtcNow;
            _session = new SessionRefusals();
            _held = new ApprovalBook(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            _authority.Dispose();
        }

        [Test]
        public void An_approved_renewal_answers_with_a_new_identity_and_leaves_the_old_one_admitted()
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(200), context.Json);

                var body = JsonBody.Read(context.Json);
                Assert.That(body, Is.Not.Null, context.Json);
                Assert.That(body.Text("subject"), Is.EqualTo("CN=agent-fictitious"), "the same name");

                using (var renewed = Identity(context.Json))
                {
                    Assert.That(CertificateDigest.Of(renewed), Is.Not.EqualTo(CertificateDigest.Of(old)),
                        "a new certificate, with a key of its own");
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)), Is.Not.Null,
                        "admitted before the answer was sent");
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)).Record.Profiles, Is.EqualTo(new[] { "reader" }));
                }

                Assert.That(_authority.Admission(CertificateDigest.Of(old)), Is.Not.Null,
                    "the old record is left as it is: the client revokes it itself");
            }
        }

        [Test]
        public void A_renewal_hands_over_the_client_key_it_copied_rather_than_a_key_of_the_new_certificate()
        {
            // The client is handed the key its records name it by, which the renewal copied from
            // the record that asked: the key it paired under, and no key made from the certificate
            // it renews into.
            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(FakeRenewalApproval.Approving(), old, "{}");
                Assert.That(context.Status, Is.EqualTo(200), context.Json);

                var body = JsonBody.Read(context.Json);
                Assert.That(body, Is.Not.Null, context.Json);
                Assert.That(
                    body.Names, Is.EquivalentTo(PairingHandlerTests.DeclaredAnswer(GateOperations.RenewCertificate)),
                    "every member the document declares, and no other");

                using (var renewed = Identity(context.Json))
                {
                    var handed = body.Text("clientKey");
                    Assert.That(handed, Is.EqualTo(CertificateDigest.ClientKeyOf(old)), "the key it paired under");
                    Assert.That(handed, Is.EqualTo(_authority.Admission(CertificateDigest.Of(renewed)).Record.ClientKey),
                        "the key the new record carries");
                    Assert.That(handed, Is.Not.EqualTo(CertificateDigest.ClientKeyOf(renewed)),
                        "and no key made from the new certificate");
                }
            }
        }

        [Test]
        public void A_record_written_before_the_label_hands_over_the_key_it_carries()
        {
            // A record written before the label carries its first certificate's admission key as
            // its client key. The renewal copies that key into the new record and hands it over,
            // which is the key a client paired before the label stored, and what a client that
            // stores the answer's key in place of its own relies on.
            using (var old = _authority.IssueClientToRead("agent-fictitious", "reader"))
            {
                var carried = CertificateDigest.Of(old);
                StoreSeeds.Admit(
                    _authority.Store,
                    AdmissionRecord.For(old, DateTimeOffset.UtcNow, new[] { "reader" }, _authority.DatabaseId, carried, null));

                var context = Renew(FakeRenewalApproval.Approving(), old, "{}");
                Assert.That(context.Status, Is.EqualTo(200), context.Json);

                using (var renewed = Identity(context.Json))
                {
                    Assert.That(JsonBody.Read(context.Json).Text("clientKey"), Is.EqualTo(carried),
                        "the key the record that asked carries");
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)).Record.ClientKey, Is.EqualTo(carried),
                        "the key the new record carries");
                }
            }
        }

        [Test]
        public void A_renewed_certificate_is_the_same_client_however_often_it_renews()
        {
            // The client key is made from the certificate the client paired with and copied from
            // the record that asked, so a renewal of a renewal is still the client that paired.
            var operatorAt = FakeRenewalApproval.Approving();
            string paired;

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                paired = CertificateDigest.ClientKeyOf(old);
                var first = Renew(operatorAt, old, "{}");
                Assert.That(first.Status, Is.EqualTo(200), first.Json);

                using (var renewed = Identity(first.Json))
                {
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)).Record.ClientKey, Is.EqualTo(paired));

                    var second = Renew(operatorAt, renewed, "{}");
                    Assert.That(second.Status, Is.EqualTo(200), second.Json);
                    Assert.That(JsonBody.Read(second.Json).Text("clientKey"), Is.EqualTo(paired),
                        "and handed over as that key, by a certificate that is not the first");

                    using (var again = Identity(second.Json))
                    {
                        Assert.That(_authority.Admission(CertificateDigest.Of(again)).Record.ClientKey, Is.EqualTo(paired));

                        // Refused in the dialog and then by that standing answer without asking,
                        // so every way a renewal is written down has been, from a certificate two
                        // renewals away from the one the client paired with.
                        var refusing = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever()));
                        Renew(refusing, again, "{}");
                        Renew(refusing, again, "{}");
                    }
                }
            }

            // The audit names the client the same way on every line, whichever certificate asked.
            Assert.That(_audit.Entries, Has.Count.EqualTo(4));
            Assert.That(_audit.Entries.Select(line => line.ClientKey), Is.All.EqualTo(paired),
                string.Join(Environment.NewLine, _audit.Entries.Select(line => line.Line())));
            Assert.That(_audit.Entries.Select(line => line.AdmissionKey).Distinct().Count(), Is.EqualTo(3),
                "while each line names the certificate that asked");
        }

        [TestCase(true, 200, TestName = "An_approved_renewal_takes_the_client_s_turn_for_the_line_the_writer_wrote")]
        [TestCase(false, 503, TestName = "A_renewal_whose_dialog_a_lock_took_away_takes_the_client_s_turn_for_its_line")]
        public void A_renewal_takes_the_client_s_turn_for_the_line_written_on_KeePass_s_thread(bool approved, int status)
        {
            // The writer records an approved renewal's line from KeePass's own thread, which must
            // not wait, so the handler takes the client's turn for it on the client's own
            // connection. Nothing else paces it. The screen records the line of a dialog a lock
            // took away from that thread too, and the turn is taken as it is for an approved
            // renewal's.
            var waits = new List<TimeSpan>();
            var admissions = new AdmissionAudit(_audit, null, new DecisionPace(() => TimeSpan.Zero, waits.Add));
            var handler = new RenewalHandler(
                approved ? FakeRenewalApproval.Approving() : new FakeRenewalApproval(RenewalApproval.Locked()),
                _options, new AuthorityIssuer(), () => _now, _session, admissions, _log, _held);

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var client = Paired(old);
                for (var i = 0; i < DecisionPace.Burst; i++)
                {
                    admissions.TakeTurn(client.ClientKey);
                }

                Assume.That(waits, Is.Empty, "the burst itself is never held back");

                var context = Context(client, "{}");
                Router(handler).Handle(context);

                Assert.That(context.Status, Is.EqualTo(status), context.Json);
                Assert.That(waits, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public void The_operator_is_shown_what_the_record_holds_rather_than_anything_the_client_said()
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader", "ops", "retired"))
            {
                _authority.KnownProfiles = new[] { "reader", "ops" };

                Renew(operatorAt, old, "{\"lifetime\":\"P30D\"}");

                var shown = operatorAt.LastRequest;
                Assert.That(shown.Name, Is.EqualTo("agent-fictitious"));
                Assert.That(shown.Profiles, Is.EqualTo(new[] { "ops", "reader" }));
                Assert.That(shown.Dropped, Is.EqualTo(new[] { "retired" }),
                    "a name the database no longer holds is not offered, and the dialog says so");
                Assert.That(shown.Expires, Is.EqualTo(new DateTimeOffset(old.NotAfter.ToUniversalTime(), TimeSpan.Zero)));
                Assert.That(shown.Lifetime, Is.EqualTo(TimeSpan.FromDays(30)));
                Assert.That(shown.Peer, Is.EqualTo(Peer));
                Assert.That(shown.DatabaseId, Is.EqualTo(_authority.DatabaseId));
                Assert.That(shown.DatabaseName, Is.EqualTo(_authority.DatabaseName).And.Not.Empty);
                Assert.That(shown.Admitted, Is.EqualTo(_authority.Admission(CertificateDigest.Of(old)).Record.Admitted));
            }
        }

        [Test]
        public void The_dialog_is_told_what_is_left_of_the_budget_as_a_pairing_s_is()
        {
            var options = new PairingOptions();
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.KnownProfiles = new[] { "reader" };

                Renew(operatorAt, old, "{}");

                var most = options.ApprovalHeld - options.AfterTheDialog;
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
                Assert.That(operatorAt.LastLeft, Is.LessThanOrEqualTo(most));
                Assert.That(operatorAt.LastLeft, Is.GreaterThan(most - TimeSpan.FromSeconds(5)));
            }
        }

        [Test]
        public void The_new_certificate_is_never_wider_than_what_was_offered()
        {
            // Whatever the screen answered: a name the record did not hold, or one the database
            // no longer names, does not reach the new certificate.
            var operatorAt = new FakeRenewalApproval(
                request => RenewalApproval.Approved(new[] { "reader", "admin", "retired", "reader" }));

            using (var old = _authority.IssueAdmittedClientToRead("reader", "retired"))
            {
                _authority.KnownProfiles = new[] { "reader", "admin" };

                var context = Renew(operatorAt, old, "{}");

                using (var renewed = Identity(context.Json))
                {
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)).Record.Profiles, Is.EqualTo(new[] { "reader" }));
                }
            }
        }

        [Test]
        public void A_profile_taken_off_the_list_while_the_operator_decided_is_asked_about_again()
        {
            // The write adds every name a record holds that the list does not, so carrying it
            // over would put the name back on the list, and with it every rule naming it and every
            // client holding it. The write reads the list again under the writer's lock, finds it
            // is not the list the operator answered, and the operator is asked again with the list
            // as it is.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader", "ops"))
            {
                var before = _authority.Admitted;
                operatorAt.Meanwhile = () => _authority.Forget("ops");

                var stale = Renew(operatorAt, old, "{}");

                Assert.That(stale.Status, Is.EqualTo(503), stale.Json);
                Assert.That(stale.Json, Does.Contain("busy"));
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was written");
                Assert.That(_authority.KnownProfiles, Does.Not.Contain("ops"), "the name stays off the list");

                operatorAt.Meanwhile = null;
                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(200), again.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2));
                Assert.That(operatorAt.LastRequest.Dropped, Is.EqualTo(new[] { "ops" }), "shown as dropped this time");
                using (var renewed = Identity(again.Json))
                {
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)).Record.Profiles, Is.EqualTo(new[] { "reader" }));
                }

                Assert.That(_authority.KnownProfiles, Does.Not.Contain("ops"), "and stays off it");
            }
        }

        [Test]
        public void A_dialog_built_from_fewer_names_than_the_write_reads_writes_no_record_without_them()
        {
            // `DESIGN.md` §124: what an admission holds is read again in the write's turn. A name
            // put back on the list after the dialog was built, which the dialog showed as dropped,
            // would be left off the renewed admission while the list holds it: the write finds the
            // list is not the list the dialog showed, and the operator is asked again.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader", "ops"))
            {
                var before = _authority.Admitted;
                _authority.Forget("ops");
                operatorAt.Meanwhile = () => _authority.Name(new[] { "ops" });

                var stale = Renew(operatorAt, old, "{}");

                Assert.That(operatorAt.LastRequest.Dropped, Is.EqualTo(new[] { "ops" }), "the dialog was built from the list without it");
                Assert.That(stale.Status, Is.EqualTo(503), stale.Json);
                Assert.That(stale.Json, Does.Contain("busy"));
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was written");

                operatorAt.Meanwhile = null;
                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(200), again.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "asked again, with the list as it stands");
                using (var renewed = Identity(again.Json))
                {
                    Assert.That(_authority.Admission(CertificateDigest.Of(renewed)).Record.Profiles,
                        Is.EquivalentTo(new[] { "reader", "ops" }));
                }
            }
        }

        [Test]
        public void The_lifetime_the_operator_picked_is_the_one_issued()
        {
            var operatorAt = new FakeRenewalApproval(
                request => RenewalApproval.Approved(request.Profiles, TimeSpan.FromDays(7)));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{\"lifetime\":\"P90D\"}");

                using (var renewed = Identity(context.Json))
                {
                    // In UTC, because `NotAfter` and `NotBefore` are local, and a week that takes in
                    // a change of the clocks is an hour longer or shorter on the wall.
                    Assert.That(renewed.NotAfter.ToUniversalTime() - renewed.NotBefore.ToUniversalTime(),
                        Is.EqualTo(TimeSpan.FromDays(7) + AuthorityIssuer.Backdate).Within(TimeSpan.FromSeconds(5)));
                }
            }
        }

        [Test]
        public void A_refusal_once_stores_nothing_and_the_next_renewal_asks_again()
        {
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused());

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(403));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("refused")));
                Assert.That(_authority.StandingRefusal(CertificateDigest.ClientKeyOf(old)), Is.Null);

                Renew(operatorAt, old, "{}");
                Assert.That(operatorAt.Asked, Is.EqualTo(2));
            }
        }

        [Test]
        public void A_refusal_until_a_day_is_answered_without_asking_until_that_day()
        {
            var day = _now.AddDays(3);
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Until(day)));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));

                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(409));
                Assert.That(again.Json, Is.EqualTo(
                    "{\"error\":\"too early\",\"notBefore\":\"" + Moments.Wire(RenewalRefusal.Until(day).NotBefore.Value) + "\"}"));
                Assert.That(operatorAt.Asked, Is.EqualTo(1), "nobody was disturbed the second time");

                _now = day;
                Renew(operatorAt, old, "{}");
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "from that moment the operator is asked again");
            }
        }

        [Test]
        public void A_renewal_approved_once_the_day_of_an_earlier_refusal_has_come_is_written()
        {
            // The answer stays in the store past its day and refuses nothing then, at the write as
            // at the question.
            var day = _now.AddDays(3);
            var operatorAt = new FakeRenewalApproval(request =>
                _now < day ? RenewalApproval.Refused(RenewalRefusal.Until(day)) : RenewalApproval.Approved(request.Profiles));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));

                _now = day;
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(200), context.Json);
            }
        }

        [Test]
        public void A_refusal_forever_is_answered_without_asking_from_then_on()
        {
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever()));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assume.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));

                _now = _now.AddDays(300);
                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(409));
                Assert.That(again.Json, Is.EqualTo(HttpResponse.ErrorBody("forever")));
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_refusal_in_this_session_is_answered_without_asking_and_writes_nothing()
        {
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.ThisSession()));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            using (var other = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));
                Assert.That(_authority.StandingRefusal(CertificateDigest.ClientKeyOf(old)), Is.Null,
                    "held in the plugin's memory, never in the database");

                _now = _now.AddDays(300);
                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(409));
                Assert.That(again.Json, Is.EqualTo(HttpResponse.ErrorBody("this session")));
                Assert.That(operatorAt.Asked, Is.EqualTo(1), "nobody was disturbed the second time");

                Renew(operatorAt, other, "{}");
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "an answer about one client and no other");
            }
        }

        [Test]
        public void A_refusal_in_this_session_ends_with_the_session()
        {
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.ThisSession()));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assume.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));

                // KeePass started again: a new plugin, and with it a session that has refused nothing.
                _session = new SessionRefusals();
                Renew(operatorAt, old, "{}");

                Assert.That(operatorAt.Asked, Is.EqualTo(2));
            }
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        public void A_session_answer_lifted_on_the_clients_page_lets_the_next_renewal_ask_once_OK_is_pressed()
        {
            // M001: one set of the session's answers for the plugin. The handler refused in it,
            // the clients page shows the same answer and lifts it, and the page's OK is what lets
            // this handler raise the dialog again: a set of the tab's own would show nothing and
            // lift nothing the gate reads.
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.ThisSession()));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assume.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));

                var page = new FakeGateDatabase();
                StoreSeeds.Authority(page.Store);
                StoreSeeds.Admit(page.Store, old, _now, "reader");
                var factory = new KeePassGate.Ui.AuthorityPanelFactory(
                    new FakeDatabaseSource(page), new FakePrompt(true), _log, null, null, null,
                    new AdmissionAudit(NullGateAudit.Instance), _session, _held);

                using (var form = Dialogs.WithNestedTabControl("General"))
                using (var panel = factory.CreatePanel(form))
                {
                    var list = KeePassGate.Ui.ControlTree.FindByName<KeePassGate.Ui.ClientList>(
                        panel, KeePassGate.Ui.ClientList.ControlName);
                    Assert.That(list.StandingAt(0).Refusal.IsThisSession, Is.True, "the page shows the gate's answer");

                    Assert.That(list.AllowRenewal(0), Is.Null);
                    Assert.That(list.StandingAt(0), Is.Null, "the name stops being red at once");

                    Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(409),
                        "the gate goes on refusing until the dialog is accepted");
                    Assert.That(operatorAt.Asked, Is.EqualTo(1));

                    form.DialogResult = System.Windows.Forms.DialogResult.OK;
                    form.RaiseClosed();
                }

                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "the next renewal raised the dialog again");
            }
        }

        [Test]
        public void A_stored_answer_is_what_the_client_is_told_when_the_session_has_one_too()
        {
            // Only a merge brings the two together, since the dialog is raised while neither
            // refuses: forever says that pairing again is the only way, which the session's answer
            // would leave the client to find out after KeePass next starts.
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.ThisSession()));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assume.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));
                StoreSeeds.Refuse(_authority.Store, CertificateDigest.ClientKeyOf(old), RenewalRefusal.Forever());

                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Json, Is.EqualTo(HttpResponse.ErrorBody("forever")));
            }
        }

        [TestCase("forever", "forever")]
        [TestCase("this session", "this session")]
        public void A_second_renewal_while_the_first_is_answered_is_busy_and_the_next_sees_the_answer(
            string given, string told)
        {
            // The second arrives while the operator is deciding the first, as an agent retrying or
            // the command run again would. It used to read the standing answer before it existed,
            // wait its turn for the screen and raise the same dialog the moment the first closed.
            var standing = given == "forever" ? RenewalRefusal.Forever() : RenewalRefusal.ThisSession();
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(standing));
            var router = Router(Handler(operatorAt));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                GateContext second = null;
                operatorAt.Meanwhile = () =>
                {
                    operatorAt.Meanwhile = null;
                    second = Context(old, "{}");
                    router.Handle(second);
                };

                var first = Context(old, "{}");
                router.Handle(first);

                Assert.That(first.Status, Is.EqualTo(403));
                Assert.That(second.Status, Is.EqualTo(503), "answered at once, with nobody asked");
                Assert.That(second.Json, Is.EqualTo(HttpResponse.ErrorBody("busy")));
                Assert.That(operatorAt.Asked, Is.EqualTo(1));

                var next = Context(old, "{}");
                router.Handle(next);

                Assert.That(next.Status, Is.EqualTo(409), "the first is answered, and its answer stands");
                Assert.That(next.Json, Is.EqualTo(HttpResponse.ErrorBody(told)));
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void One_arriving_after_the_dialog_closed_and_before_the_answer_landed_is_busy_too()
        {
            // The narrower window: the screen is free again while the first renewal's standing
            // answer is still being written, and a renewal read before that write found nothing
            // to refuse it. The first stays in flight until the answer is kept.
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever()));
            var router = Router(Handler(operatorAt));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                GateContext second = null;
                _authority.WhileRefusing = () =>
                {
                    _authority.WhileRefusing = null;
                    second = Context(old, "{}");
                    router.Handle(second);
                };

                var first = Context(old, "{}");
                router.Handle(first);

                Assert.That(first.Status, Is.EqualTo(403));
                Assert.That(second.Status, Is.EqualTo(503));
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
                Assert.That(_authority.StandingRefusal(CertificateDigest.ClientKeyOf(old)).IsForever, Is.True);
            }
        }

        [Test]
        public void A_renewal_by_another_certificate_of_a_client_whose_renewal_is_answered_is_busy()
        {
            // `STORE.md` §618: an answer is about the client, so a renewal is in flight for the
            // client. A renewal by the client's second certificate read no answer, waited its turn
            // for the screen and raised the dialog the operator had just answered.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var first = Renew(operatorAt, old, "{}");
                Assume.That(first.Status, Is.EqualTo(200), first.Json);

                using (var renewed = Identity(first.Json))
                {
                    var refusing = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever()));
                    var refusingRouter = Router(Handler(refusing));
                    GateContext second = null;
                    refusing.Meanwhile = () =>
                    {
                        refusing.Meanwhile = null;
                        second = Context(old, "{}");
                        refusingRouter.Handle(second);
                    };

                    var asking = Context(renewed, "{}");
                    refusingRouter.Handle(asking);

                    Assert.That(asking.Status, Is.EqualTo(403));
                    Assert.That(second.Status, Is.EqualTo(503), "the client's earlier certificate is held off as well");
                    Assert.That(second.Json, Is.EqualTo(HttpResponse.ErrorBody("busy")));
                    Assert.That(refusing.Asked, Is.EqualTo(1));
                }
            }
        }

        [Test]
        public void Two_certificates_of_a_client_share_its_standing_answer()
        {
            // The renewed certificate's renewal is refused by the answer the operator gave to the
            // earlier certificate's, and the other way round: the answer is about the client.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var first = Renew(operatorAt, old, "{}");
                Assume.That(first.Status, Is.EqualTo(200), first.Json);

                using (var renewed = Identity(first.Json))
                {
                    var refusing = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever()));
                    Assert.That(Renew(refusing, old, "{}").Status, Is.EqualTo(403));

                    var byTheOther = Renew(refusing, renewed, "{}");

                    Assert.That(byTheOther.Status, Is.EqualTo(409), byTheOther.Json);
                    Assert.That(byTheOther.Json, Is.EqualTo(HttpResponse.ErrorBody("forever")));
                    Assert.That(refusing.Asked, Is.EqualTo(1), "nobody was asked about the second certificate");
                    Assert.That(_authority.StandingRefusal(CertificateDigest.ClientKeyOf(old)).IsForever, Is.True, "by the client key");
                }
            }
        }

        [Test]
        public void A_refusal_names_what_the_reading_before_the_dialog_held_and_nothing_that_arrived_while_it_stood()
        {
            // `STORE.md` §618: an answer the dialog gives names in `after` the standing versions the
            // reading before the dialog held. One a merge brought in while it stood is named by
            // nothing, stands beside the new version, and the stricter is the answer.
            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var key = CertificateDigest.ClientKeyOf(old);
                var day = _now.AddDays(3);
                StoreSeeds.Refuse(_authority.Store, key, RenewalRefusal.Until(_now.AddDays(1)));
                _now = _now.AddDays(2);

                string before;
                using (var reading = _authority.Store.Read())
                {
                    before = StoredRenewals.Of(reading.InForce, key).Standing.Single();
                }

                var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Until(day)));
                operatorAt.Meanwhile = () =>
                {
                    operatorAt.Meanwhile = null;
                    StoreSeeds.Refuse(_authority.Store, key, RenewalRefusal.Forever());
                };

                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));

                Assert.That(_authority.RefusedShown, Is.EqualTo(new[] { before }), "the version the dialog was raised over");
                Assert.That(_authority.StandingRefusal(key).IsForever, Is.True, "the answer that arrived meanwhile stands, and is the stricter");
                Assert.That(Renew(operatorAt, old, "{}").Json, Is.EqualTo(HttpResponse.ErrorBody("forever")));
            }
        }

        [TestCase("lost")]
        [TestCase("unreadable")]
        public void A_lost_answer_and_a_text_out_of_form_are_answered_forever_without_asking(string how)
        {
            // `STORE.md` §618: a lost version may have been a refusal forever, and a text out of
            // form is no answer the plugin gave, so either refuses forever, and the log names it.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var key = CertificateDigest.ClientKeyOf(old);
                if (how == "lost")
                {
                    Lose(key);
                }
                else
                {
                    Garble(key);
                }

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(409), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("forever")));
                Assert.That(operatorAt.Asked, Is.Zero);
                Assert.That(_audit.Entries.Single().Reason, Is.EqualTo(AdmissionAudit.StandingForeverReason));
                Assert.That(_log.Warnings.Select(entry => entry.Message),
                    Has.Some.Contains(how == "lost" ? "was deleted from the database" : "does not read"));
            }
        }

        [TestCase("forever")]
        [TestCase("until")]
        public void An_answer_that_refuses_in_the_write_s_own_reading_stops_an_approved_renewal_and_is_answered_at_once(string how)
        {
            // A merge brings a refusal in after the handler last read the store: the write's
            // condition asks the answer once more, under the writer's lock, and issues nothing. The
            // renewal is answered with that answer at once, as a revocation landed since is.
            var operatorAt = FakeRenewalApproval.Approving();
            var refusal = how == "forever" ? RenewalRefusal.Forever() : RenewalRefusal.Until(_now.AddDays(3));
            var expected = how == "forever"
                ? HttpResponse.ErrorBody("forever")
                : "{\"error\":\"too early\",\"notBefore\":\"" + Moments.Wire(refusal.NotBefore.Value) + "\"}";

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var key = CertificateDigest.ClientKeyOf(old);
                _authority.BeforeWrite = () =>
                {
                    _authority.BeforeWrite = null;
                    StoreSeeds.Refuse(_authority.Store, key, refusal);
                };

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(409), context.Json);
                Assert.That(context.Json, Is.EqualTo(expected));
                Assert.That(_authority.Admitted, Is.Null, "nothing was issued");
                Assert.That(_held.Count, Is.Zero, "the approval is let go");
                Assert.That(_audit.Entries.Single().Reason, Is.EqualTo(
                    how == "forever" ? AdmissionAudit.StandingForeverReason : AdmissionAudit.StandingUntilReason),
                    "written down as refused without asking");

                var retry = Renew(operatorAt, old, "{}");
                Assert.That(retry.Json, Is.EqualTo(expected), "and so is the next renewal");
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_renewal_of_another_client_is_not_held_up_by_one_in_flight()
        {
            var operatorAt = FakeRenewalApproval.Approving();
            var router = Router(Handler(operatorAt));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            using (var other = _authority.IssueAdmittedClientToRead("reader"))
            {
                GateContext second = null;
                operatorAt.Meanwhile = () =>
                {
                    operatorAt.Meanwhile = null;
                    second = Context(other, "{}");
                    router.Handle(second);
                };

                var first = Context(old, "{}");
                router.Handle(first);

                Assert.That(first.Status, Is.EqualTo(200), first.Json);
                Assert.That(second.Status, Is.EqualTo(200), second.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2));
            }
        }

        [Test]
        public void A_certificate_can_be_renewed_again_once_its_renewal_has_been_answered()
        {
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused());
            var router = Router(Handler(operatorAt));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                router.Handle(Context(old, "{}"));
                var again = Context(old, "{}");
                router.Handle(again);

                Assert.That(again.Status, Is.EqualTo(403), "a refusal once keeps nothing, in flight or stored");
                Assert.That(operatorAt.Asked, Is.EqualTo(2));
            }
        }

        [Test]
        public void Records_that_could_not_be_listed_are_busy_rather_than_unpaired()
        {
            // A write on KeePass's thread changing the dictionary while it is enumerated is all
            // that takes, and the next connection is admitted again: telling the client it was
            // never admitted sends it off to pair again for nothing.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.AdmissionThrows = new KeePassGate.Diagnostics.VaultUnsettled("the admission records could not be listed");

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("busy")));
                Assert.That(operatorAt.Asked, Is.Zero);
            }
        }

        [TestCase("busy", "forever", TestName = "an answer forever that KeePass was too busy to take holds for this session and is told")]
        [TestCase("failed", "forever", TestName = "an answer forever whose write could not be made holds for this session and is told")]
        [TestCase("unsaved", "forever", TestName = "an answer forever whose save did not land holds for this session and is told")]
        [TestCase("thrown", "forever", TestName = "an answer forever whose write threw holds for this session and is told")]
        [TestCase("busy", "until", TestName = "an answer until a day that KeePass was too busy to take holds for this session and is told")]
        public void A_standing_answer_that_was_not_written_holds_for_this_session_and_is_told(string how, string given)
        {
            // An answer forever or until a day is saved as an approval's record is, and where the
            // write is refused or its save does not land, the answer holds until KeePass exits and
            // the operator is told at once with the writer's reason. Nothing waits for a save.
            var standing = given == "forever" ? RenewalRefusal.Forever() : RenewalRefusal.Until(_now.AddDays(30));
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(standing));
            string reason;
            switch (how)
            {
                case "busy":
                    reason = "a dialog is open on the database";
                    _authority.RefuseRenewalAnswers = VaultWrite.Busy(reason);
                    break;
                case "failed":
                    reason = "the database closed before the change could be made";
                    _authority.RefuseRenewalAnswers = VaultWrite.Failed(reason);
                    break;
                case "unsaved":
                    reason = "the database still has unsaved changes, so nothing is on disk";
                    _authority.RefuseRenewalAnswers = VaultWrite.Unsaved(reason);
                    break;
                default:
                    reason = "the store would not take the answer";
                    _authority.WhileRefusing = () => { throw new InvalidOperationException(reason); };
                    break;
            }

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var key = CertificateDigest.ClientKeyOf(old);
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(403), "the refusal stands");
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("refused")));
                _authority.WhileRefusing = null;
                Assert.That(_authority.StandingRefusal(key), Is.Null, "nothing is in the database");
                Assert.That(_session.Refuses(key), Is.True, "the answer holds until KeePass exits");
                Assert.That(operatorAt.Told, Is.EqualTo(new[]
                {
                    "The answer to the renewal was not written: " + reason + "." + Environment.NewLine +
                    "Renewal stays refused until KeePass exits.",
                }));

                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(409), again.Json);
                Assert.That(again.Json, Is.EqualTo(HttpResponse.ErrorBody("this session")));
                Assert.That(operatorAt.Asked, Is.EqualTo(1), "answered without the dialog");
                Assert.That(operatorAt.Told, Has.Count.EqualTo(1), "and told once");
                Assert.That(_audit.Entries[0].Reason,
                    Is.EqualTo(given == "forever" ? AdmissionAudit.RefusedForeverReason : AdmissionAudit.RefusedUntilReason),
                    "the audit holds the answer the operator gave");
            }
        }

        [Test]
        public void A_standing_answer_whose_save_did_not_verify_stays_in_force_and_is_told()
        {
            // The save ran and the file does not hold what KeePass wrote: the answer stays in the
            // open database, which stays marked, as a change of the API's stays, and the operator
            // is told that the save could not be confirmed. Nothing is held for this session.
            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever()));
            _authority.RefuseRenewalLeaves = VaultWrite.Unverified("the file on disk does not hold what KeePass wrote to it");

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var key = CertificateDigest.ClientKeyOf(old);
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(403), context.Json);
                Assert.That(_authority.StandingRefusal(key).IsForever, Is.True, "the answer is in the database");
                Assert.That(_session.Refuses(key), Is.False, "and nothing beside it in memory");
                Assert.That(operatorAt.Told, Is.EqualTo(new[]
                {
                    "The save of the answer to the renewal could not be confirmed: the file on disk does not " +
                    "hold what KeePass wrote to it.",
                }));

                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Json, Is.EqualTo(HttpResponse.ErrorBody("forever")));
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
            }
        }

        [TestCase("once")]
        [TestCase("this session")]
        [TestCase("until")]
        [TestCase("forever")]
        public void An_answer_kept_as_given_tells_the_operator_nothing(string given)
        {
            RenewalRefusal standing = null;
            if (given == "this session")
            {
                standing = RenewalRefusal.ThisSession();
            }
            else if (given == "until")
            {
                standing = RenewalRefusal.Until(_now.AddDays(3));
            }
            else if (given == "forever")
            {
                standing = RenewalRefusal.Forever();
            }

            var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(standing));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(403));
                Assert.That(operatorAt.Told, Is.Empty);
                Assert.That(_session.Refuses(CertificateDigest.ClientKeyOf(old)), Is.EqualTo(given == "this session"),
                    "the plugin's memory holds an answer for this session alone");
            }
        }

        [TestCase("timed out", 504, "unanswered")]
        [TestCase("unavailable", 503, "busy")]
        public void A_renewal_nobody_decided_changes_nothing(string outcome, int status, string error)
        {
            // A renewal nobody answered is written down, and a renewal nobody could be asked about
            // is not: a screen that was not there is not an answer.
            var timedOut = outcome == "timed out";
            var operatorAt = new FakeRenewalApproval(
                timedOut ? RenewalApproval.TimedOut() : RenewalApproval.Unavailable("no screen"));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var before = _authority.Admitted;

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(status));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(error)));
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was renewed");
                Assert.That(_authority.StandingRefusal(CertificateDigest.ClientKeyOf(old)), Is.Null,
                    "and no answer stands");
                Assert.That(
                    _audit.Entries.Select(entry => entry.Decision),
                    Is.EqualTo(timedOut ? new[] { AuditEntry.Unanswered } : Array.Empty<string>()));
            }
        }

        [Test]
        public void An_answer_the_handler_does_not_name_is_refused_as_busy_and_counted()
        {
            // An approval is the one answer that renews, so it is named. Reached by falling past
            // the other cases, a decision added without a case of its own was renewed.
            var answer = RenewalApproval.Approved(new[] { "reader" });
            typeof(RenewalApproval).GetProperty(nameof(RenewalApproval.Decision))
                .SetValue(answer, (PairingDecision)int.MaxValue);
            var operatorAt = new FakeRenewalApproval(answer);

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("busy")));
                Assert.That(_authority.Admitted, Is.Null, "nothing is renewed");
                Assert.That(_held.Count, Is.Zero, "nor held for a retry");
                Assert.That(_audit.Entries, Is.Empty, "and nothing was decided to write down");
                Assert.That(_incidents.Count, Is.EqualTo(1), "counted where the operator sees it");
            }
        }

        [Test]
        public void A_dialog_that_would_take_the_record_back_refuses_before_anybody_is_asked()
        {
            var operatorAt = FakeRenewalApproval.Approving();
            _authority.AdmissionBlocked = "the TAN wizard dialog is open on this database";

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503));
                Assert.That(operatorAt.Asked, Is.Zero);
            }
        }

        [Test]
        public void A_busy_that_outlasts_the_retry_window_holds_the_approval_for_the_next_request()
        {
            // The approval is kept across requests, held for the pairing budget, so a client that
            // waits out the busy and asks again is written without the dialog: the operator is
            // asked once, and counted here so that a change either way is seen. The busy outlasts
            // the window the request waits for it to clear, which is shortened here.
            _options.ApprovalSettle = TimeSpan.FromMilliseconds(200);
            var operatorAt = FakeRenewalApproval.Approving();
            operatorAt.Meanwhile = () => _authority.AdmissionBlocked = "the TAN wizard dialog is open on this database";

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                // Opened while the operator was deciding, the wizard is found before anything is
                // issued: nothing is written, and the line the retry writes is the only line.
                var before = _authority.Admitted;
                var busy = Renew(operatorAt, old, "{}");
                Assert.That(busy.Status, Is.EqualTo(503));
                Assert.That(busy.Json, Does.Contain("heldUntil"));
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was written");
                Assert.That(_audit.Entries, Is.Empty, "an approval that renewed nothing is not written down");

                operatorAt.Meanwhile = null;
                _authority.AdmissionBlocked = null;

                var again = Renew(operatorAt, old, "{}");

                Assert.That(again.Status, Is.EqualTo(200), again.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(1), "asked once for both requests");
                Assert.That(_audit.Entries.Count, Is.EqualTo(1), "and written down once, when it renewed");
            }
        }

        [TestCase("by the client")]
        [TestCase("by the operator")]
        public void A_record_revoked_while_the_operator_was_deciding_is_found_before_anything_is_issued(string by)
        {
            // The certificate given up on another connection, which the dialog's message loop
            // runs, or the operator's revocation landing while the renewal waited its turn: the
            // admission the renewal was about is refused, so it is told what every connection will
            // be told.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                operatorAt.Meanwhile = by == "by the client"
                    ? (Action)(() => Assume.That(_authority.GiveUp(CertificateDigest.Of(old), null).Ok, Is.True))
                    : () => Assume.That(_authority.Revoke(old), Is.True);

                var before = _authority.Admitted;
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(401), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("unpaired")));
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was written");
                Assert.That(_audit.Entries, Is.Empty, "nothing was admitted, so nothing is audited");
                Assert.That(_log.Warnings.Select(entry => entry.Message), Has.Some.Contains("after its record went"));
            }
        }

        [Test]
        public void A_revocation_that_lands_under_the_write_is_not_overtaken()
        {
            // The record is read again after the dialog, but on the connection's thread: a
            // revocation landing between that read and the write, by the client's own
            // `DELETE /gate/certificate` on another connection, was overtaken, and the revoked
            // certificate's holder was handed a new one. The write compares the record again under
            // its own lock, which is the lock the revocation is written under.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.BeforeWrite = () => Assume.That(_authority.Revoke(old), Is.True);

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(401), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("unpaired")));
                Assert.That(_authority.Admitted, Is.Null, "nothing was written");
                Assert.That(_audit.Entries.Where(entry => entry.OperationId == "renewCertificate"), Is.Empty);
            }
        }

        [TestCaseSource(nameof(HeldBackWhileTheDialogStands))]
        public void A_store_that_comes_to_hold_the_gate_back_while_the_dialog_stands_lets_the_approval_go(
            string word, IResolveConstraint[] logged)
        {
            // Answered the store's word once the dialog is answered and before anything is issued.
            // The word ends by an act of the operator's, after which the operator is asked again,
            // so the approval is not kept for a retry.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                operatorAt.Meanwhile = () => _authority.Unavailable = word;

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(word)));
                Assert.That(_held.Count, Is.Zero, "the approval is let go");
                foreach (var line in logged)
                {
                    Assert.That(_log.Warnings.Select(entry => entry.Message), line);
                }
            }
        }

        /// <summary>
        /// A word a store comes to hold the gate back with while the dialog stands, and what the
        /// log carries.
        /// </summary>
        private static IEnumerable<TestCaseData> HeldBackWhileTheDialogStands()
        {
            yield return new TestCaseData(
                    "stopped",
                    new IResolveConstraint[]
                    {
                        Has.Some.Contains("the plugin's store holds the gate back").And.Contains("stopped")
                    })
                .SetName("{m}");

            // The same for several authorities standing, which serve nothing until the operator
            // keeps an authority, and which the log names as such.
            yield return new TestCaseData(
                    "undecided",
                    new IResolveConstraint[]
                    {
                        Has.Some.Contains("several authorities stand"), Has.None.Contains("holds the gate back")
                    })
                .SetName("A_second_authority_arriving_while_the_dialog_stands_lets_the_approval_go");
        }

        [TestCaseSource(nameof(HeldBackAtTheWrite))]
        public void A_store_holding_the_gate_back_at_the_write_is_answered_its_word_and_lets_the_approval_go(
            string word, IResolveConstraint[] logged)
        {
            // Asked again in the write's own turn, `STORE.md` §627, as for a pairing, `frozen`
            // among them for a store that came to have no room while the dialog stood.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.AdmitAnswers = AdmissionWrite.Unavailable(word);

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(word)));
                Assert.That(_held.Count, Is.Zero, "the approval is let go");
                foreach (var line in logged)
                {
                    Assert.That(_log.Warnings.Select(entry => entry.Message), line);
                }
            }
        }

        /// <summary>
        /// Each word a store can hold the gate back with at the write, and what the log carries.
        /// </summary>
        private static IEnumerable<TestCaseData> HeldBackAtTheWrite()
        {
            foreach (var word in new[] { "split", "outdated", "stopped", "lost", "frozen" })
            {
                yield return new TestCaseData(word, Array.Empty<IResolveConstraint>()).SetName("{m}(\"" + word + "\")");
            }

            yield return new TestCaseData(
                    "undecided", new IResolveConstraint[] { Has.Some.Contains("several authorities stand") })
                .SetName("Several_authorities_standing_at_the_write_are_answered_undecided_and_let_the_approval_go");
        }

        [Test]
        public void A_frozen_store_answers_a_renewal_frozen_before_its_dialog()
        {
            // `STORE.md` §656: through the router, before the body is checked and before the
            // operator is asked, and nothing is written.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.IsFrozen = true;

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("frozen")));
                Assert.That(operatorAt.Asked, Is.Zero, "the operator is asked nothing");
                Assert.That(_authority.Admitted, Is.Null, "nothing is written");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void A_database_that_shuts_before_the_dialog_answers_a_renewal_locked(bool asTheRouterAsks)
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var shut = new DatabaseShut("the database closed under this connection");
                if (asTheRouterAsks)
                {
                    _authority.FrozenThrows = shut;
                }
                else
                {
                    _authority.UnavailableThrows = shut;
                }

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("locked")));
                Assert.That(operatorAt.Asked, Is.Zero, "the operator is asked nothing");
                Assert.That(_authority.Admitted, Is.Null, "nothing is written");
            }
        }

        [Test]
        public void An_authority_recreated_under_the_write_is_answered_unpaired_and_lets_the_approval_go()
        {
            // The write's plan leaves the admission out before anything is asked or spent, and the
            // answer is the answer for the authority the approval was given under going: no retry
            // under it can be written, so a `503` would invite a retry that cannot work.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.BeforeWrite = () => _authority.Retired = true;

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(401), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("unpaired")));
                Assert.That(_authority.Admitted, Is.Null, "nothing was written");
                Assert.That(_held.Count, Is.Zero, "the approval is let go");
                Assert.That(_audit.Entries.Where(entry => entry.OperationId == "renewCertificate"), Is.Empty);
            }
        }

        [Test]
        public void An_approval_KeePass_is_too_busy_to_write_is_held_and_written_on_the_retry_without_the_dialog()
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.AdmitAnswers = AdmissionWrite.Busy("KeePass is saving");
                var first = Renew(operatorAt, old, "{}");

                Assert.That(first.Status, Is.EqualTo(503), first.Json);
                Assert.That(JsonBody.Read(first.Json).Text("heldUntil"), Is.EqualTo(Moments.Wire(_now + GateOptions.DefaultPairingBudget)));

                _authority.AdmitAnswers = null;
                var second = Renew(operatorAt, old, "{}");

                Assert.That(second.Status, Is.EqualTo(200), second.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(1), "the operator answered once");
                Assert.That(_held.Count, Is.Zero);

                var third = Renew(operatorAt, old, "{}");
                Assert.That(third.Status, Is.EqualTo(200), third.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "a landed write used the approval up");
            }
        }

        [TestCase("forever")]
        [TestCase("this session")]
        public void A_standing_answer_given_after_a_held_approval_is_what_the_retry_is_told(string given)
        {
            // A merge brings a stored answer in, or the operator answers another renewal of the
            // same certificate in this session. Either outranks the approval held for the retry,
            // which used to be written without asking whether one now stood.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var key = CertificateDigest.ClientKeyOf(old);
                _authority.AdmitAnswers = AdmissionWrite.Busy("KeePass is saving");
                Assume.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(503));
                _authority.AdmitAnswers = null;

                if (given == "forever")
                {
                    StoreSeeds.Refuse(_authority.Store, key, RenewalRefusal.Forever());
                }
                else
                {
                    _session.Refuse(key);
                }

                var retry = Renew(operatorAt, old, "{}");

                Assert.That(retry.Status, Is.EqualTo(409), retry.Json);
                Assert.That(retry.Json, Is.EqualTo(HttpResponse.ErrorBody(given)));
                Assert.That(_authority.Admitted, Is.Null, "nothing was written");
                Assert.That(_held.Count, Is.Zero, "the approval is let go");
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_held_approval_runs_out_with_the_pairing_budget_and_the_dialog_comes_up_again()
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                _authority.AdmitAnswers = AdmissionWrite.Busy("KeePass is saving");
                Assume.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(503));

                _now += GateOptions.DefaultPairingBudget;
                _authority.AdmitAnswers = null;

                Assert.That(Renew(operatorAt, old, "{}").Status, Is.EqualTo(200));
                Assert.That(operatorAt.Asked, Is.EqualTo(2));
            }
        }

        [Test]
        public void A_second_certificate_of_a_client_whose_approval_is_held_puts_the_renewal_to_the_operator_again()
        {
            // An approval held for the client's earlier certificate is keyed by that certificate
            // and the lifetime as written, `ApprovalBook.Renewal`, and the client's place in
            // flight ends with the request answered `503 busy`. A renewal by the client's renewed
            // certificate before the retry finds no approval under its own key and raises the
            // dialog for the same client again; approved there, it is issued, and the held
            // approval is still written on the retry of its own request, without the dialog. Two
            // certificates are issued, each on an approval of its own.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var first = Renew(operatorAt, old, "{}");
                Assume.That(first.Status, Is.EqualTo(200), first.Json);

                using (var renewed = Identity(first.Json))
                {
                    HeldFor(operatorAt, old, "{}");

                    var byTheOther = Renew(operatorAt, renewed, "{}");

                    Assert.That(operatorAt.Asked, Is.EqualTo(3), "the dialog came up again for the same client");
                    Assert.That(operatorAt.LastRequest.Client, Is.EqualTo(CertificateDigest.Of(renewed)));
                    Assert.That(byTheOther.Status, Is.EqualTo(200), byTheOther.Json);
                    Assert.That(_held.Count, Is.EqualTo(1), "the approval held for the earlier certificate is left as it was");

                    var retry = Renew(operatorAt, old, "{}");

                    Assert.That(retry.Status, Is.EqualTo(200), retry.Json);
                    Assert.That(operatorAt.Asked, Is.EqualTo(3), "the retry is written without the dialog");
                    Assert.That(_held.Count, Is.Zero);
                    SameClientTwice(old, byTheOther, retry);
                }
            }
        }

        [TestCase("once", 200, null, 3)]
        [TestCase("this session", 409, "this session", 2)]
        [TestCase("until a date", 409, "too early", 2)]
        [TestCase("forever", 409, "forever", 2)]
        public void A_refusal_of_a_second_certificate_lets_go_of_the_client_s_held_approval(
            string given, int status, string error, int asked)
        {
            // `PAIRING.md` §312: the dialog raised again for the client's second certificate is
            // refused, and every approval held for the client in that database is let go with
            // the refusal, whichever of the four answers it is, so that the operator's latest
            // word about the client is the word that counts. The held request's retry is then a
            // request like any other: answered with the answer that stands, where an answer
            // stands, and put to the operator again where nothing stands, after a refusal once.
            var approving = FakeRenewalApproval.Approving();
            RenewalRefusal standing = null;
            switch (given)
            {
                case "this session":
                    standing = RenewalRefusal.ThisSession();
                    break;
                case "until a date":
                    standing = RenewalRefusal.Until(_now.AddDays(3));
                    break;
                case "forever":
                    standing = RenewalRefusal.Forever();
                    break;
            }

            var refusing = new FakeRenewalApproval(standing == null ? RenewalApproval.Refused() : RenewalApproval.Refused(standing));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var first = Renew(approving, old, "{}");
                Assume.That(first.Status, Is.EqualTo(200), first.Json);

                using (var renewed = Identity(first.Json))
                {
                    HeldFor(approving, old, "{}");

                    var byTheOther = Renew(refusing, renewed, "{}");

                    Assert.That(byTheOther.Status, Is.EqualTo(403), byTheOther.Json);
                    Assert.That(refusing.Asked, Is.EqualTo(1));
                    Assert.That(_held.Count, Is.Zero, "the refusal let go of the approval held for the client");

                    var retry = Renew(approving, old, "{}");

                    Assert.That(retry.Status, Is.EqualTo(status), retry.Json);
                    if (error != null)
                    {
                        Assert.That(JsonBody.Read(retry.Json).Text("error"), Is.EqualTo(error));
                    }

                    Assert.That(approving.Asked, Is.EqualTo(asked), "put to the operator again only where nothing stands");
                    Assert.That(_held.Count, Is.Zero);
                }
            }
        }

        [Test]
        public void A_refusal_without_asking_lets_go_of_the_client_s_held_approval()
        {
            // A standing answer that arrived after the approval was held, here for this session,
            // refuses the client's second certificate without asking, and that refusal lets go of
            // the approval held for the client as a refusal on the dialog does. Lifted on the
            // clients page before the retry, it leaves the retry nothing held: the retry is put to
            // the operator again rather than written on the approval given before the refusal.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var client = CertificateDigest.ClientKeyOf(old);
                var first = Renew(operatorAt, old, "{}");
                Assume.That(first.Status, Is.EqualTo(200), first.Json);

                using (var renewed = Identity(first.Json))
                {
                    HeldFor(operatorAt, old, "{}");
                    _session.Refuse(client);

                    var byTheOther = Renew(operatorAt, renewed, "{}");

                    Assert.That(byTheOther.Status, Is.EqualTo(409), byTheOther.Json);
                    Assert.That(operatorAt.Asked, Is.EqualTo(2), "refused without asking");
                    Assert.That(_held.Count, Is.Zero, "the refusal let go of the approval held for the client");

                    Assume.That(_session.Lift(client), Is.True);
                    var retry = Renew(operatorAt, old, "{}");

                    Assert.That(retry.Status, Is.EqualTo(200), retry.Json);
                    Assert.That(operatorAt.Asked, Is.EqualTo(3), "put to the operator again");
                }
            }
        }

        [Test]
        public void A_refusal_lets_go_of_its_own_client_s_held_approvals_and_no_other()
        {
            // Another client's approval held in the same database stays held through a refusal
            // of this client, and is written on its retry without the dialog.
            var approving = FakeRenewalApproval.Approving();
            var refusing = new FakeRenewalApproval(RenewalApproval.Refused());

            using (var other = _authority.IssueAdmittedClientToRead("reader"))
            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                HeldFor(approving, other, "{}");

                Assume.That(Renew(refusing, old, "{}").Status, Is.EqualTo(403));

                Assert.That(_held.Count, Is.EqualTo(1), "another client's approval stays held");
                var retry = Renew(approving, other, "{}");
                Assert.That(retry.Status, Is.EqualTo(200), retry.Json);
                Assert.That(approving.Asked, Is.EqualTo(1), "written without the dialog");
            }
        }

        [Test]
        public void The_same_certificate_asking_for_another_lifetime_beside_a_held_approval_puts_the_renewal_to_the_operator_again()
        {
            // The approval is held under the lifetime as written, so the same certificate asking
            // for another lifetime is another request: the dialog comes up for it, its approval is
            // issued, and the held approval is still written on the retry of its own request.
            // Two certificates are issued from the same certificate, each on an approval of its own.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                HeldFor(operatorAt, old, "{}");

                var another = Renew(operatorAt, old, "{\"lifetime\":\"P30D\"}");

                Assert.That(operatorAt.Asked, Is.EqualTo(2), "the dialog came up again for the same certificate");
                Assert.That(another.Status, Is.EqualTo(200), another.Json);
                Assert.That(_held.Count, Is.EqualTo(1), "the approval held under the other lifetime is left as it was");

                var retry = Renew(operatorAt, old, "{}");

                Assert.That(retry.Status, Is.EqualTo(200), retry.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "the retry is written without the dialog");
                Assert.That(_held.Count, Is.Zero);
                SameClientTwice(old, another, retry);
            }
        }

        /// <summary>
        /// Renews with this certificate while KeePass is too busy to write, so that the approval
        /// is held, and asserts that it was.
        /// </summary>
        private void HeldFor(FakeRenewalApproval operatorAt, X509Certificate2 certificate, string body)
        {
            var asked = operatorAt.Asked;
            _authority.AdmitAnswers = AdmissionWrite.Busy("KeePass is saving");
            try
            {
                var busy = Renew(operatorAt, certificate, body);
                Assume.That(busy.Status, Is.EqualTo(503), busy.Json);
                Assume.That(JsonBody.Read(busy.Json).Text("heldUntil"), Is.Not.Null, busy.Json);
                Assume.That(operatorAt.Asked, Is.EqualTo(asked + 1));
                Assume.That(_held.Count, Is.EqualTo(1));
            }
            finally
            {
                _authority.AdmitAnswers = null;
            }
        }

        /// <summary>
        /// Asserts that two renewals issued two certificates, each admitted as the client that
        /// paired with this certificate.
        /// </summary>
        private void SameClientTwice(X509Certificate2 paired, GateContext earlier, GateContext later)
        {
            var client = CertificateDigest.ClientKeyOf(paired);
            using (var first = Identity(earlier.Json))
            using (var second = Identity(later.Json))
            {
                Assert.That(CertificateDigest.Of(first), Is.Not.EqualTo(CertificateDigest.Of(second)), "two certificates");
                Assert.That(_authority.Admission(CertificateDigest.Of(first)).Record.ClientKey, Is.EqualTo(client));
                Assert.That(_authority.Admission(CertificateDigest.Of(second)).Record.ClientKey, Is.EqualTo(client));
            }
        }

        [TestCase("a lock", 503, "locked",
            TestName = "A_lock_while_the_approval_settles_is_answered_as_the_lock_and_writes_nothing")]
        [TestCase("a setting aside", 401, "unpaired",
            TestName = "An_authority_set_aside_while_the_approval_settles_is_answered_unpaired_and_writes_nothing")]
        public void What_lets_the_approval_go_while_it_settles_ends_the_wait_and_writes_nothing(
            string how, int status, string error)
        {
            // KeePass busy as the operator answers, then a lock: the approval is let go, and the
            // wait ends at once rather than writing into the database a quick unlock opens again,
            // after the unlock has closed the connection that would have carried the answer.
            //
            // Or the authority set aside by the OK of a start of the store, a Recreate or a
            // Delete, which lets go of the approval: the wait ends at once, and the renewal is
            // answered as a renewal under an authority set aside is, `401 unpaired`, rather than
            // `503 busy`, which would invite a retry that cannot be written.
            //
            // The settle is longer than the operator's two seconds because what is tested is the
            // approval let go ending the wait, and a loaded machine starting that thread late
            // would otherwise end it first. The wait ends there, so a longer settle costs nothing.
            _options.ApprovalSettle = TimeSpan.FromSeconds(30);
            var operatorAt = FakeRenewalApproval.Approving();
            System.Threading.Tasks.Task lettingGo = null;
            operatorAt.Meanwhile = () =>
            {
                _authority.AdmissionBlocked = "KeePass is saving";
                lettingGo = System.Threading.Tasks.Task.Run(() =>
                {
                    System.Threading.Thread.Sleep(300);
                    if (how == "a lock")
                    {
                        ((IApprovalScreen)_held).Locked();
                    }
                    else
                    {
                        _held.SetAside(new[] { _authority.DatabaseId });
                    }
                });
            };

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var spent = System.Diagnostics.Stopwatch.StartNew();
                var context = Renew(operatorAt, old, "{}");
                lettingGo.Wait();

                Assert.That(spent.Elapsed, Is.LessThan(TimeSpan.FromSeconds(15)), "answered as the approval goes");

                Assert.That(context.Status, Is.EqualTo(status), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(error)));
                Assert.That(_authority.Admitted, Is.Null);
            }
        }

        [TestCase("locked")]
        [TestCase("closed")]
        public void A_lock_or_a_close_while_the_write_waits_for_its_turn_is_answered_locked(string how)
        {
            // The turn then finds nothing to write to, before the write's condition is asked.
            _authority.BeforeWrite = () =>
            {
                if (how == "locked")
                {
                    ((IApprovalScreen)_held).Locked();
                }
                else
                {
                    ((IApprovalScreen)_held).Closed(new[] { _authority.DatabaseId });
                }

                _authority.ClosedUnderTheWrite = true;
            };

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(FakeRenewalApproval.Approving(), old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(LockedTarget.Error)));
            }
        }

        [TestCase("locked")]
        [TestCase("closed")]
        public void A_lock_or_a_close_between_the_operators_answer_and_its_hold_lets_the_answer_go(string how)
        {
            // S083 and D005: the dialog had answered, and the book was emptied before the answer
            // was held, which held it all the same. The client was told `503 busy` until when, and
            // the same renewal once the database was open again was written without the dialog.
            var operatorAt = FakeRenewalApproval.Approving();
            var cleared = false;
            operatorAt.Meanwhile = () =>
            {
                if (cleared)
                {
                    return;
                }

                cleared = true;
                if (how == "locked")
                {
                    ((IApprovalScreen)_held).Locked();
                }
                else
                {
                    ((IApprovalScreen)_held).Closed(new[] { _authority.DatabaseId });
                }

                _authority.AdmissionBlocked = "the database is not open";
            };

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var before = _authority.Admitted;
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(LockedTarget.Error)));
                Assert.That(_held.Count, Is.Zero);
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was written");

                _authority.AdmissionBlocked = null;
                var retry = Renew(operatorAt, old, "{}");

                Assert.That(retry.Status, Is.EqualTo(200), retry.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "the operator is asked again");
            }
        }

        [Test]
        public void A_busy_that_clears_within_the_retry_window_does_not_cost_the_approval()
        {
            // Answered at once, the approval was lost to a moment's save, and a client with a
            // budget for busy answers put the same dialog in front of the operator again.
            //
            // Longer than the operator's two seconds, for the reason the lock test above gives:
            // the wait ends as the busy clears, and a late thread must not end it first.
            _options.ApprovalSettle = TimeSpan.FromSeconds(30);
            var operatorAt = FakeRenewalApproval.Approving();
            operatorAt.Meanwhile = () =>
            {
                _authority.AdmissionBlocked = "KeePass is saving";
                var clears = new System.Threading.Thread(() =>
                {
                    System.Threading.Thread.Sleep(300);
                    _authority.AdmissionBlocked = null;
                });
                clears.IsBackground = true;
                clears.Start();
            };

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(200), context.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(1));
            }
        }

        [Test]
        public void A_record_that_did_not_land_hands_nothing_over()
        {
            var operatorAt = FakeRenewalApproval.Approving();
            _authority.AdmitAnswers = AdmissionWrite.Failed("the save did not land");

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(500));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("not recorded")));
                Assert.That(_audit.Entries, Is.Empty, "an approval that admitted nobody is not written down");
            }
        }

        [Test]
        public void An_approved_renewal_is_written_down_with_the_key_that_asked_and_the_one_issued()
        {
            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(FakeRenewalApproval.Approving(), old, "{}");

                Assert.That(context.Status, Is.EqualTo(200), context.Json);

                using (var renewed = Identity(context.Json))
                {
                    var line = _audit.Entries.Single();
                    Assert.That(line.OperationId, Is.EqualTo(GateOperations.RenewCertificate));
                    Assert.That(line.Decision, Is.EqualTo(AuditEntry.Approved));
                    Assert.That(line.AdmissionKey, Is.EqualTo(CertificateDigest.Of(old)), "the certificate that asked");
                    Assert.That(line.ClientKey, Is.EqualTo(CertificateDigest.ClientKeyOf(old)), "the client, which paired with it");
                    Assert.That(line.Issued, Is.EqualTo(CertificateDigest.Of(renewed)), "and the one admitted in its place");
                    Assert.That(line.Line(), Does.Not.Contain("reader"), "never a profile");
                }
            }
        }

        [Test]
        public void A_listener_that_fails_after_the_new_record_landed_does_not_lose_its_line()
        {
            // The writer writes the line before it tells the Clients page, so a defect there costs
            // the client its new certificate and not the operator the record of what landed, and
            // the handler writes no second line of its own.
            _authority.WhenLanded = () => { throw new NullReferenceException("a listener's defect"); };

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.Throws<NullReferenceException>(() => Renew(FakeRenewalApproval.Approving(), old, "{}"));

                var line = _audit.Entries.Single();
                Assert.That(line.Decision, Is.EqualTo(AuditEntry.Approved));
                Assert.That(line.AdmissionKey, Is.EqualTo(CertificateDigest.Of(old)));
                Assert.That(line.Issued, Is.EqualTo(_authority.Admitted.AdmissionKey));
            }
        }

        [Test]
        public void A_listener_that_fails_after_a_standing_answer_landed_does_not_lose_its_line()
        {
            _authority.WhenLanded = () => { throw new NullReferenceException("a listener's defect"); };

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.Throws<NullReferenceException>(
                    () => Renew(new FakeRenewalApproval(RenewalApproval.Refused(RenewalRefusal.Forever())), old, "{}"));

                Assert.That(_audit.Entries.Single().Reason, Is.EqualTo(AdmissionAudit.RefusedForeverReason));
            }
        }

        [TestCase("once", AdmissionAudit.RefusedOnceReason)]
        [TestCase("in this session", AdmissionAudit.RefusedThisSessionReason)]
        [TestCase("until a date", AdmissionAudit.RefusedUntilReason)]
        [TestCase("forever", AdmissionAudit.RefusedForeverReason)]
        public void A_refused_renewal_is_written_down_with_the_answer_the_operator_gave(string answer, string reason)
        {
            var standing = answer == "once" ? null
                : answer == "in this session" ? RenewalRefusal.ThisSession()
                : answer == "forever" ? RenewalRefusal.Forever()
                : RenewalRefusal.Until(_now.AddDays(3));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Renew(new FakeRenewalApproval(RenewalApproval.Refused(standing)), old, "{}");

                Assert.That(_audit.Entries.Single().Decision, Is.EqualTo(AuditEntry.Refused));
                Assert.That(_audit.Entries.Single().Reason, Is.EqualTo(reason));
                Assert.That(_audit.Entries.Single().AdmissionKey, Is.EqualTo(CertificateDigest.Of(old)));
            }
        }

        [TestCase("forever", AdmissionAudit.RefusedForeverReason, AdmissionAudit.StandingForeverReason)]
        [TestCase("in this session", AdmissionAudit.RefusedThisSessionReason, AdmissionAudit.StandingThisSessionReason)]
        public void A_renewal_an_earlier_answer_refuses_is_written_down_though_nobody_was_asked(
            string answer, string refused, string withoutAsking)
        {
            // Answered at once and as often as a client cares to ask, which is why these lines are
            // paced on the client's allowance like its decisions. The session's answer is in the
            // plugin's memory and the other in the database, and the line says which it was.
            var standing = answer == "forever" ? RenewalRefusal.Forever() : RenewalRefusal.ThisSession();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var operatorAt = new FakeRenewalApproval(RenewalApproval.Refused(standing));
                Renew(operatorAt, old, "{}");
                Renew(operatorAt, old, "{}");

                Assert.That(operatorAt.Asked, Is.EqualTo(1));
                Assert.That(_audit.Entries.Select(line => line.Reason), Is.EqualTo(new[] { refused, withoutAsking }));
            }
        }

        [Test]
        public void A_lock_that_took_the_question_away_changes_nothing_and_says_the_database_is_locked()
        {
            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var before = _authority.Admitted;
                var context = Renew(new FakeRenewalApproval(RenewalApproval.Locked()), old, "{}");

                Assert.That(context.Status, Is.EqualTo(503));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(LockedTarget.Error)));
                Assert.That(_authority.Admitted, Is.SameAs(before), "nothing was written");
                Assert.That(_authority.StandingRefusal(CertificateDigest.ClientKeyOf(old)), Is.Null);
                Assert.That(_audit.Entries, Is.Empty,
                    "the screen that took the question away wrote it down as it did, so the handler writes nothing");
            }
        }

        [Test]
        [Apartment(System.Threading.ApartmentState.STA)]
        [NonParallelizable]
        [Desktop]
        public void A_renewal_whose_dialog_a_lock_took_away_is_written_down_as_the_lock_takes_it()
        {
            // At KeePass's exit the close of every database takes the dialog away inside the press
            // that unloads the plugin, and the unload waits for the lines queued by then and
            // nothing after. The answer reaches this connection only once that press is over, so a
            // line written here was usually lost.
            var admissions = new AdmissionAudit(_audit);
            var prompt = new KeePassGate.Ui.PairingApprovalPrompt(
                KeePassGate.Ui.CurrentThread.Instance, null, admissions, _log);
            var writtenAsItClosed = -1;
            prompt.RenewalDialog = (request, timeout) =>
            {
                using (var dialog = new KeePassGate.Ui.RenewalApprovalForm(request, timeout, null))
                {
                    dialog.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                    dialog.Location = new System.Drawing.Point(-4000, -4000);
                    dialog.ShowInTaskbar = false;

                    using (var timer = new System.Windows.Forms.Timer { Interval = 100 })
                    {
                        timer.Tick += delegate
                        {
                            timer.Stop();
                            prompt.Locked();
                            writtenAsItClosed = _audit.Entries.Count;
                        };

                        timer.Start();
                        prompt.Show(dialog, request.DatabaseId);
                    }

                    return dialog.Answer();
                }
            };

            var handler = new RenewalHandler(
                prompt, _options, new AuthorityIssuer(), () => _now, _session, admissions, _log, _held);

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var client = Paired(old);
                var context = Context(client, "{}");
                Router(handler).Handle(context);

                Assert.That(context.Status, Is.EqualTo(503), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(LockedTarget.Error)));
                Assert.That(writtenAsItClosed, Is.EqualTo(1), "written as the lock took the dialog away");

                var line = _audit.Entries.Single();
                Assert.That(line.Decision, Is.EqualTo(AuditEntry.Unanswered));
                Assert.That(line.OperationId, Is.EqualTo("renewCertificate"));
                Assert.That(line.AdmissionKey, Is.EqualTo(client.AdmissionKey), "naming the certificate that asked");
                Assert.That(line.ClientKey, Is.EqualTo(client.ClientKey), "and its client");
            }
        }

        [TestCase("locked", 503, "locked")]
        [TestCase("a second authority", 503, "undecided")]
        [TestCase("its record revoked", 401, "unpaired")]
        public void A_renewal_the_store_stopped_serving_while_it_waited_is_never_shown_and_is_answered_as_before_the_wait(
            string meanwhile, int status, string answer)
        {
            // Never shown, so nobody was asked and the audit records nothing. The screen and the
            // handler write to the same audit, since the screen writes the line of a dialog it
            // takes away.
            var audit = new AdmissionAudit(_audit);
            var ui = new FakeUiThread();
            var prompt = new KeePassGate.Ui.PairingApprovalPrompt(ui, null, audit, _log)
            {
                RenewalDialog = (request, timeout) =>
                {
                    Assert.Fail("the operator was asked");
                    return null;
                }
            };
            var handler = new RenewalHandler(
                prompt, _options, new AuthorityIssuer(), () => _now, _session, audit, _log, _held);

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                ui.Meanwhile = () =>
                {
                    switch (meanwhile)
                    {
                        case "locked":
                            _authority.UnavailableThrows = new DatabaseShut("the database closed");
                            break;

                        case "a second authority":
                            _authority.Unavailable = HeldBackTarget.Undecided;
                            break;

                        default:
                            Assume.That(_authority.Revoke(old), Is.True);
                            break;
                    }
                };

                var context = Context(old, "{}");
                Router(handler).Handle(context);

                Assert.That(context.Status, Is.EqualTo(status), context.Json);
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody(answer)));
                Assert.That(_audit.Entries, Is.Empty, "nobody was asked");
                Assert.That(_log.Warnings.Any(w => w.Message.Contains("closed unanswered")), Is.False,
                    "and no dialog was closed");
            }
        }

        [Test]
        public void A_record_whose_subject_is_not_a_name_this_authority_issues_asks_nobody()
        {
            // Only a hand at the file writes one, and the renewal would issue a certificate under
            // a name nothing else accepts: an internal error, before anybody is asked.
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueClientToRead("agent-fictitious", "reader"))
            {
                var named = AdmissionRecord.For(old, _now, new[] { "reader" }, _authority.DatabaseId);
                Assume.That(named.Subject, Is.EqualTo("CN=agent-fictitious"));
                var members = named.Members().ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
                members["subject"] = "O=somebody";
                var unnamed = AdmissionRecord.Read(null, members);
                Assume.That(_authority.Admit(unnamed, null, null).Ok, Is.True);

                var context = Renew(operatorAt, old, "{}");

                Assert.That(context.Status, Is.EqualTo(500));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("internal error")));
                Assert.That(operatorAt.Asked, Is.EqualTo(0));
                Assert.That(_audit.Entries, Is.Empty);
            }
        }

        [Test]
        public void A_lifetime_no_dialog_offers_is_a_defect_rather_than_a_failed_issuance()
        {
            // The wire cannot reach it and neither can the dialog, so only a defect can: it leaves
            // the handler for the connection thread's catch-all, which counts it, instead of being
            // answered as a key that would not sign.
            var operatorAt = new FakeRenewalApproval(
                RenewalApproval.Approved(new[] { "reader" }, TimeSpan.FromDays(400)));

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                Assert.That(() => Renew(operatorAt, old, "{}"), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(_audit.Entries, Is.Empty);
            }
        }

        [Test]
        public void An_authority_past_its_century_issues_nothing_and_says_so()
        {
            var aCenturyOn = new AuthorityIssuer(
                () => DateTimeOffset.UtcNow + AuthorityIssuer.AuthorityLifetime + TimeSpan.FromDays(1));
            var handler = new RenewalHandler(
                FakeRenewalApproval.Approving(), new PairingOptions(), aCenturyOn, () => _now, _session,
                new AdmissionAudit(_audit), _log);

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Context(old, "{}");
                Router(handler).Handle(context);

                Assert.That(context.Status, Is.EqualTo(500));
                Assert.That(context.Json, Is.EqualTo(HttpResponse.ErrorBody("internal error")));
                Assert.That(_audit.Entries, Is.Empty, "an approval that renewed nothing is not written down");
            }
        }

        [Test]
        public void An_approval_whose_certificate_could_not_be_issued_is_not_kept_for_a_retry()
        {
            // S015, as pairing has it: the book holds an approval KeePass was too busy to write,
            // and nothing told the client this approval was held, yet the same renewal asked again
            // was issued without the dialog once the issuer worked again.
            var issuing = DateTimeOffset.UtcNow + AuthorityIssuer.AuthorityLifetime + TimeSpan.FromDays(1);
            var operatorAt = FakeRenewalApproval.Approving();
            var handler = new RenewalHandler(
                operatorAt, _options, new AuthorityIssuer(() => issuing), () => _now, _session,
                new AdmissionAudit(_audit), _log, _held);

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var failed = Context(old, "{}");
                Router(handler).Handle(failed);
                Assume.That(failed.Status, Is.EqualTo(500), failed.Json);
                Assert.That(_held.Count, Is.Zero);

                issuing = DateTimeOffset.UtcNow;
                var retry = Context(old, "{}");
                Router(handler).Handle(retry);

                Assert.That(retry.Status, Is.EqualTo(200), retry.Json);
                Assert.That(operatorAt.Asked, Is.EqualTo(2), "the operator is asked again");
            }
        }

        [Test]
        public void A_certificate_revoked_in_the_meantime_is_told_what_every_connection_will_be()
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var client = Paired(old);
                _authority.Revoke(old);

                var context = Context(client, "{}");
                Router(Handler(operatorAt)).Handle(context);

                Assert.That(context.Status, Is.EqualTo(401));
                Assert.That(operatorAt.Asked, Is.Zero);
            }
        }

        [TestCase("")]
        [TestCase("{\"lifetime\":\"P366D\"}")]
        [TestCase("{\"lifetime\":\"30\"}")]
        [TestCase("{\"name\":\"somebody else\"}")]
        [TestCase("[]")]
        public void A_body_that_is_not_what_the_document_declares_asks_nobody(string body)
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Renew(operatorAt, old, body);

                Assert.That(context.Status, Is.EqualTo(400), context.Json);
                Assert.That(operatorAt.Asked, Is.Zero);
            }
        }

        [Test]
        public void The_handler_reads_the_lifetime_again_rather_than_trusting_the_document()
        {
            var operatorAt = FakeRenewalApproval.Approving();

            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Context(Paired(old), "{\"lifetime\":\"P0D\"}");
                Handler(operatorAt).Renew(context);

                Assert.That(context.Status, Is.EqualTo(400));
                Assert.That(operatorAt.Asked, Is.Zero);
            }
        }

        [Test]
        public void A_build_that_renews_nothing_answers_as_a_route_it_does_not_serve()
        {
            using (var old = _authority.IssueAdmittedClientToRead("reader"))
            {
                var context = Context(Paired(old), "{}");
                GateOperations.Router("9.9.9").Handle(context);

                Assert.That(context.Status, Is.EqualTo(404));
            }
        }

        [Test]
        public void The_path_this_handler_knows_is_the_one_the_document_declares()
        {
            Assert.That(GateOperations.PathOf(GateOperations.RenewCertificate), Is.EqualTo(RenewalHandler.Path));
        }

        [TestCase("CN=agent-fictitious", "agent-fictitious")]
        [TestCase("CN=Agent One_1.2-3", "Agent One_1.2-3")]
        [TestCase("CN=", null)]
        [TestCase("O=somebody", null)]
        [TestCase("CN=a, O=b", null)]
        [TestCase("CN=\" agent\"", null)]
        [TestCase(null, null)]
        public void A_name_is_read_back_off_a_subject_that_holds_one_and_off_nothing_else(string subject, string name)
        {
            Assert.That(RenewalHandler.NameIn(subject), Is.EqualTo(name));
        }

        /// <summary>Every shape the client alphabet allows, to its longest.</summary>
        private static readonly string[] EveryShapeOfName =
        {
            "agent  one", "a  b  c", "1agent", "123", "2.5.4.3", ".a-b_c", "agent.", "-agent", "_agent", "._-", "a",
            "a" + new string(' ', AuthorityIssuer.MaxSubjectLength - 2) + "b",
            new string('x', 30) + "_" + new string('9', 16) + ".-" + new string('Z', 15)
        };

        [TestCaseSource(nameof(EveryShapeOfName))]
        public void Every_shape_of_name_the_alphabet_allows_is_issued_and_read_back_as_itself(string name)
        {
            // The issuer writes the subject, Windows renders it, the record and the bundle carry
            // the rendering, and a renewal reads the name back off it. A name that came back as
            // anything else would be a client whose page shows another name than the dialog did,
            // and whose every renewal is answered `500`.
            Assume.That(AuthorityIssuer.IsUsableSubjectName(name), Is.True, "a name the alphabet allows");

            var issued = new AuthorityIssuer().IssueClient(_authority.AuthorityKey, name, new[] { "reader" });
            using (var certificate = issued.Read())
            {
                Assert.That(certificate.Subject, Is.EqualTo("CN=" + name));
                Assert.That(AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, new[] { "reader" }, _authority.DatabaseId).Subject,
                    Is.EqualTo("CN=" + name));
                Assert.That(RenewalHandler.NameIn(certificate.Subject), Is.EqualTo(name));
            }
        }

        private GateContext Renew(FakeRenewalApproval operatorAt, X509Certificate2 certificate, string body)
        {
            var context = Context(Paired(certificate), body);
            Router(Handler(operatorAt)).Handle(context);
            return context;
        }

        private GateContext Context(X509Certificate2 certificate, string body)
        {
            return Context(Paired(certificate), body);
        }

        private GateContext Context(ClientIdentity client, string body)
        {
            var head = new HttpRequestHead(
                "POST",
                RenewalHandler.Path,
                new Dictionary<string, string>(StringComparer.Ordinal),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                Bodies.LengthOf(body));

            var context = new GateContext(head, body, client);
            new ServedDatabase(null, _authority).PutOn(context);
            ConnectionPeer.PutOn(context, Peer);
            return context;
        }

        private RenewalHandler Handler(FakeRenewalApproval operatorAt)
        {
            return new RenewalHandler(
                operatorAt, _options, new AuthorityIssuer(), () => _now, _session, new AdmissionAudit(_audit), _log,
                _held, _incidents);
        }

        private static SpecRouter Router(RenewalHandler handler)
        {
            return GateOperations.Router("9.9.9", null, handler, new AccessCheck(NullGateAudit.Instance));
        }

        /// <summary>
        /// A connection's identity as the router gives it: the certificate, and the client key its
        /// admission carries, so a renewed certificate is the client that paired. A certificate
        /// with no admission carries the key a pairing makes of it.
        /// </summary>
        private ClientIdentity Paired(X509Certificate2 certificate)
        {
            AdmissionRecord admitted;
            using (var reading = _authority.Store.Read())
            {
                admitted = StoreAdmissions.Admitted(reading, CertificateDigest.Of(certificate));
            }

            return ClientIdentity.Paired(
                _authority.DatabaseId,
                certificate,
                admitted == null ? CertificateDigest.ClientKeyOf(certificate) : admitted.ClientKey,
                new[] { "reader" });
        }

        /// <summary>
        /// A deletion record of a version of the client's answer that no version and no item names:
        /// a version deleted for good, which is lost, `STORE.md` §617.
        /// </summary>
        private void Lose(string client)
        {
            var key = StoreKey();
            try
            {
                _authority.Store.Delete(StoreComposer.RuleVersion(key, RenewalText.ObjectOf(client), RenewalText.Forever).Identifier);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        /// <summary>A version of the client's answer whose text is none the plugin composes, written as a write writes it.</summary>
        private void Garble(string client)
        {
            var key = StoreKey();
            try
            {
                string name;
                using (var reading = _authority.Store.Read())
                {
                    name = reading.InForce.Key.Name;
                }

                var record = StoreRecord.Compose(key, StoreKinds.Version, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { StoreKinds.ObjectMember, RenewalText.ObjectOf(client) },
                    { StoreKinds.After, string.Empty },
                    { StoreKinds.Doc, "allowed" },
                });
                var act = new StoreAct("a text out of form", key, name, new[] { record }, null, null);
                Assume.That(_authority.Store.Write(new[] { act }).Taken, Is.True);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        private byte[] StoreKey()
        {
            using (var reading = _authority.Store.Read())
            {
                return (byte[])reading.InForce.Key.Bytes.Clone();
            }
        }

        private static X509Certificate2 Identity(string bundle)
        {
            var start = bundle.IndexOf("\"identity\":\"", StringComparison.Ordinal) + "\"identity\":\"".Length;
            var end = bundle.IndexOf('"', start);
            var identity = CertificateBlob.Load(bundle.Substring(start, end - start));
            Assert.That(identity, Is.Not.Null, "the bundle carries a certificate with its own key");
            return identity.Read();
        }
    }
}
