using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The authority chooser, what it shows and what its two answers mean, built and pressed
    /// without ever putting a window on the screen.
    /// </summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class AuthorityChooserTests
    {
        /// <summary>The width of the smallest screen the dialog is held to, at 100%.</summary>
        private const int SmallestScreenWidth = 1024;

        private static readonly DateTimeOffset Admitted = new DateTimeOffset(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);
        private static readonly DateTimeOffset Requested = new DateTimeOffset(2026, 9, 20, 10, 30, 0, TimeSpan.Zero);

        private MemoryStore _records;
        private AuthorityService _service;
        private string[] _candidates;
        private AdmissionRecord _admission;

        [SetUp]
        public void SetUp()
        {
            _records = new MemoryStore();
            _service = new AuthorityService(_records, null);
            _candidates = Undecided();
            _admission = AdmitUnder(_candidates[0], "agent-fictitious", "ops", "reader");
        }

        [Test]
        public void Each_candidate_is_an_option_with_when_it_was_made_and_the_clients_it_admitted()
        {
            var choice = Choice(null);

            Assert.That(choice.Options.Select(o => o.Fingerprint), Is.EquivalentTo(_candidates));

            var first = choice.Options.Single(o => o.Fingerprint == _candidates[0]);
            Assert.That(first.CanKeep, Is.True);
            Assert.That(first.Created, Is.Not.Null);
            Assert.That(first.Created.Value.ToUniversalTime(), Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromMinutes(1)),
                "when it was made, not the notBefore the issuer backdates");
            Assert.That(first.Clients.Single().Name, Is.EqualTo("agent-fictitious"), "without the CN= every row would carry");
            Assert.That(first.Clients.Single().Profiles, Is.EqualTo(new[] { "ops", "reader" }));
            Assert.That(first.Clients.Single().Admitted, Is.EqualTo(Admitted));

            var second = choice.Options.Single(o => o.Fingerprint == _candidates[1]);
            Assert.That(second.Clients, Is.Empty, "a client belongs to the authority its certificate chains to");
        }

        [Test]
        public void A_candidate_s_clients_are_the_admissions_naming_it_as_their_issuer()
        {
            // A certificate the second candidate issued, admitted under an admission naming the
            // first as its issuer: the gate admits only under the authority an admission names, so
            // it is no client of the second, and the first would not let it in.
            var authority = StoreSeeds.KeyOf(_records, _candidates[1]);
            using (var client = new AuthorityIssuer().IssueClient(authority, "agent-crossed", new[] { "ops" }).Read())
            {
                StoreSeeds.Client(_records, AdmissionRecord.For(client, Admitted, new[] { "ops" }, _candidates[0]).Members());
            }

            var choice = Choice(null);

            Assert.That(choice.Options.Single(o => o.Fingerprint == _candidates[1]).Clients, Is.Empty);
            Assert.That(
                choice.Options.Single(o => o.Fingerprint == _candidates[0]).Clients.Select(c => c.Name),
                Is.EqualTo(new[] { "agent-fictitious" }));
        }

        [Test]
        public void A_certificate_two_admissions_name_is_a_client_of_no_candidate()
        {
            // Admitted by none of them, `STORE.md` §615, so it is no evidence of which copy is in
            // use.
            var authority = StoreSeeds.KeyOf(_records, _candidates[1]);
            using (var client = new AuthorityIssuer().IssueClient(authority, "agent-twice", new[] { "ops" }).Read())
            {
                StoreSeeds.Client(_records, AdmissionRecord.For(client, Admitted, new[] { "ops" }, _candidates[1]).Members());
                StoreSeeds.Client(
                    _records, AdmissionRecord.For(client, Admitted, new[] { "ops" }, _candidates[1], new string('d', 64), null).Members());
            }

            Assert.That(Choice(null).Options.Single(o => o.Fingerprint == _candidates[1]).Clients, Is.Empty);
        }

        [Test]
        public void A_renewal_that_would_not_count_were_its_issuer_kept_is_no_client_of_it()
        {
            // Renewed from a certificate nothing admits, it admits nobody whichever authority is
            // kept, `STORE.md` §648, so it is no evidence of which copy is in use.
            Admit(_candidates[1], "agent-renewed", new string('e', 64), new string('e', 64), "ops");

            Assert.That(Choice(null).Options.Single(o => o.Fingerprint == _candidates[1]).Clients, Is.Empty);
        }

        [Test]
        public void A_renewal_that_would_count_were_its_issuer_kept_is_a_client_of_it()
        {
            // Renewed from a certificate the same candidate admits, it counts once that candidate
            // is kept, as the first certificate does.
            var first = Admit(_candidates[1], "agent-first", null, null, "ops");
            Admit(_candidates[1], "agent-renewed", first.ClientKey, first.AdmissionKey, "ops");

            Assert.That(
                Choice(null).Options.Single(o => o.Fingerprint == _candidates[1]).Clients.Select(c => c.Name),
                Is.EquivalentTo(new[] { "agent-first", "agent-renewed" }));
        }

        [Test]
        public void A_record_its_authority_would_not_let_in_is_no_client_of_it()
        {
            // The clients a candidate admitted are the evidence of which copy is in use, and the
            // clients page marks a record the gate refuses: one not for a client to present, or
            // one not valid yet, was listed and counted as a client all the same.
            var authority = StoreSeeds.KeyOf(_records, _candidates[1]);

            using (var host = new AuthorityIssuer().IssueHost(authority).Read())
            using (var later = new AuthorityIssuer(() => DateTimeOffset.UtcNow.AddDays(2))
                       .IssueClient(authority, "agent-later", new[] { "ops" }).Read())
            {
                StoreSeeds.Client(_records, AdmissionRecord.For(host, Admitted, new[] { "ops" }, _candidates[1]).Members());
                StoreSeeds.Client(_records, AdmissionRecord.For(later, Admitted, new[] { "ops" }, _candidates[1]).Members());
            }

            var second = Choice(null).Options.Single(o => o.Fingerprint == _candidates[1]);

            Assert.That(second.Clients, Is.Empty);
        }

        [Test]
        public void A_candidate_naming_no_digest_is_shown_as_one()
        {
            // A row and a log line carry the short digest, and an empty one would show nothing.
            var digest = new string('d', 64);

            Assert.That(AuthorityOption.Unreadable(string.Empty, "unreadable").ShortFingerprint, Is.EqualTo(AuthorityShown.NoDigest));
            Assert.That(AuthorityShown.Of(digest), Is.EqualTo(CertificateDigest.Shorten(digest)));
        }

        [Test]
        public void The_last_request_comes_from_the_audit_and_is_shown_as_none_in_the_audit_when_there_is_none()
        {
            var choice = Choice(keys => new Dictionary<string, DateTimeOffset> { { _admission.AdmissionKey, Requested } });
            var client = choice.Options.Single(o => o.Fingerprint == _candidates[0]).Clients.Single();

            Assert.That(client.LastSeen, Is.EqualTo(Requested));
            Assert.That(AuthorityChooserForm.LastRequest(client, choice.LastSeenKnown), Is.EqualTo(Moments.OnScreen(Requested)));

            var nothing = Choice(keys => new Dictionary<string, DateTimeOffset>());
            var unseen = nothing.Options.Single(o => o.Fingerprint == _candidates[0]).Clients.Single();
            Assert.That(AuthorityChooserForm.LastRequest(unseen, nothing.LastSeenKnown), Is.EqualTo(AuthorityChooserForm.NeverSeen),
                "absent from the audit is not the same as never having connected, and the words say which");
        }

        [Test]
        public void An_audit_that_cannot_be_read_makes_every_last_request_unknown()
        {
            var choice = Choice(keys => null);
            var client = choice.Options.Single(o => o.Fingerprint == _candidates[0]).Clients.Single();

            Assert.That(choice.LastSeenKnown, Is.False);
            Assert.That(AuthorityChooserForm.LastRequest(client, choice.LastSeenKnown), Is.EqualTo(AuthorityChooserForm.Unknown));
        }

        [Test]
        public void A_candidate_that_will_not_read_is_listed_and_cannot_be_kept()
        {
            StoreSeeds.Damaged(_records);

            var option = Choice(null).Options.Single(o => o.Fingerprint == new string('d', 64));

            Assert.That(option.CanKeep, Is.False);
            Assert.That(option.Problem, Is.Not.Empty);
        }

        [Test]
        public void Clients_are_counted_under_the_candidates_that_read_beside_a_damaged_candidate()
        {
            StoreSeeds.Damaged(_records);

            Assert.That(ClientReaches.Admitted(_records.Read(), DateTimeOffset.UtcNow), Is.EqualTo(1));
        }

        [Test]
        public void A_certificate_that_has_expired_is_not_told_as_not_yet_valid()
        {
            using (var certificate = _admission.Certificate())
            {
                Assert.That(ClientReaches.Dated(ClientReach.Reaches, certificate, certificate.NotAfter.AddDays(1)), Is.EqualTo(ClientReach.Reaches),
                    "the row prints the end");
                Assert.That(ClientReaches.Dated(ClientReach.Reaches, certificate, certificate.NotBefore.AddDays(-1)), Is.EqualTo(ClientReach.NotYetValid));
            }
        }

        [Test]
        public void A_record_naming_an_algorithm_no_candidate_can_check_belongs_to_none_rather_than_throwing()
        {
            // Issued under the first candidate and then named as signed with Ed25519. The pin threw
            // `InvalidCastException` for it past the filter here, so the choice was never made: the
            // tab's Choose failed before the dialog opened, and the chooser that asks unprompted
            // left every undecided database behind this one unasked.
            var named = new Org.BouncyCastle.Asn1.X509.AlgorithmIdentifier(
                new Org.BouncyCastle.Asn1.DerObjectIdentifier("1.3.101.112"));
            var authority = StoreSeeds.KeyOf(_records, _candidates[0]);
            var issued = new AuthorityIssuer().IssueClient(authority, "agent-crafted", new[] { "ops" }).CertificateDer;

            string crafted;
            using (var certificate = new System.Security.Cryptography.X509Certificates.X509Certificate2(
                       Reshaped.Naming(issued, named, named, authority)))
            {
                var record = AdmissionRecord.For(certificate, Admitted, new[] { "ops" }, _candidates[1]);
                StoreSeeds.Client(_records, record.Members());
                crafted = record.ClientKey;
            }

            AuthorityChoice choice = null;
            Assert.That(() => choice = Choice(null), Throws.Nothing);

            Assert.That(choice.Options.SelectMany(o => o.Clients).Select(c => c.ClientKey), Does.Not.Contain(crafted));
            Assert.That(choice.Options.Single(o => o.Fingerprint == _candidates[0]).Clients.Single().ClientKey,
                Is.EqualTo(_admission.ClientKey), "and the client the first candidate did issue is still its own");
        }

        [Test]
        public void The_dialog_counts_the_authorities_and_states_the_consequence_of_choosing()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), "Invented Vault"))
            {
                var text = string.Join(" ", AllText(dialog));

                Assert.That(text, Does.Contain("Invented Vault holds 2 certificate authorities."));
                Assert.That(text, Does.Contain(AuthorityChooserForm.Consequence));
                Assert.That(text, Does.Contain(AuthorityChooserForm.OneCopy),
                    "and, before anything is chosen, what different answers on two copies do");
            }
        }

        [Test]
        public void The_selected_authority_shows_its_full_fingerprint_and_its_clients()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                dialog.Select(_candidates[0]);

                Assert.That(Box(dialog, GateTab.ChooserFingerprintBoxName).Text, Is.EqualTo(_candidates[0]));
                Assert.That(Label(dialog, GateTab.ChooserDetailLabelName).Text, Is.Empty,
                    "a readable authority has nothing wrong to say, and no date worth one: CA.md §219");

                var clients = List(dialog, GateTab.ChooserClientListName);
                Assert.That(clients.Items.Count, Is.EqualTo(1));
                Assert.That(clients.Items[0].Text, Is.EqualTo("agent-fictitious"));
                Assert.That(clients.Items[0].SubItems[1].Text, Is.EqualTo("ops, reader"));

                dialog.Select(_candidates[1]);
                Assert.That(clients.Items.Count, Is.Zero);
            }
        }

        [Test]
        public void A_client_and_its_profiles_are_named_whole_in_its_rows_tooltip()
        {
            // A client's name and each of its profiles may be as long as these, which no column
            // sharing the list's width holds, and the list showed no tooltips at all: the part cut
            // off was shown nowhere while the operator chose whose clients to keep.
            var name = "a-client-named-at-the-greatest-length-" + new string('x', 26);
            var profile = "a-profile-named-at-the-greatest-length-" + new string('x', 25);
            AdmitUnder(_candidates[1], name, profile, "ops");

            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                dialog.Select(_candidates[1]);

                var clients = List(dialog, GateTab.ChooserClientListName);
                Assert.That(clients.ShowItemToolTips, Is.True, "the list shows no tooltips");

                var tip = clients.Items[0].ToolTipText
                    .Replace(Tooltips.LeftToRightMark.ToString(), string.Empty)
                    .Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                Assert.That(tip, Is.EqualTo(new[] { name, "Profile " + profile, "Profile ops" }));
            }
        }

        [Test]
        public void Every_authority_is_a_row_named_by_the_short_fingerprint_the_tab_shows()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                var rows = List(dialog, GateTab.ChooserAuthorityListName).Items.Cast<ListViewItem>().Select(r => r.Text);

                Assert.That(rows, Is.EquivalentTo(_candidates.Select(CertificateDigest.Shorten)));
            }
        }

        [Test]
        public void A_client_that_renewed_is_one_client_in_the_row_of_its_authority()
        {
            // Listed once per certificate under the selected authority, since each can be taken
            // away on its own, and counted once in the row, since both carry one client key.
            Admit(_candidates[0], "agent-fictitious", _admission.ClientKey, _admission.AdmissionKey, "ops", "reader");

            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                var row = List(dialog, GateTab.ChooserAuthorityListName).Items.Cast<ListViewItem>()
                    .Single(item => item.Text == CertificateDigest.Shorten(_candidates[0]));

                Assert.That(row.SubItems[2].Text, Is.EqualTo("1"));
            }
        }

        [Test]
        public void Two_programs_that_paired_under_one_name_are_two_clients_in_the_row()
        {
            // A client chooses its own name, so one name is not one client: counted by name, a
            // second program under it went uncounted.
            AdmitUnder(_candidates[0], "agent-fictitious", "ops", "reader");

            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                var row = List(dialog, GateTab.ChooserAuthorityListName).Items.Cast<ListViewItem>()
                    .Single(item => item.Text == CertificateDigest.Shorten(_candidates[0]));

                Assert.That(row.SubItems[2].Text, Is.EqualTo("2"));
            }
        }

        [Test]
        public void Every_moment_column_names_UTC_and_every_heading_fits_its_column()
        {
            // The moments are printed in UTC, and a heading that is cut is a heading that does
            // not state it. A list header draws its text inside a few pixels of padding a side.
            using (var dialog = new AuthorityChooserForm(Choice(null), "Invented Vault"))
            {
                var headings = new List<string>();
                foreach (var list in new[] { GateTab.ChooserAuthorityListName, GateTab.ChooserClientListName }
                             .Select(name => ControlTree.FindByName<ListView>(dialog, name)))
                {
                    foreach (ColumnHeader column in list.Columns)
                    {
                        headings.Add(column.Text);
                        var wanted = TextRenderer.MeasureText(column.Text, list.Font).Width + 12;
                        Assert.That(column.Width, Is.GreaterThanOrEqualTo(wanted),
                            "\"" + column.Text + "\" is cut in its column");
                    }
                }

                Assert.That(headings, Is.SupersetOf(new[] { "Created (UTC)", "Admitted (UTC)", "Last request (UTC)" }));
            }
        }

        [Test]
        public void Every_control_on_it_carries_a_name()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), "Invented Vault"))
            {
                Assert.That(Unnamed.On(dialog), Is.Empty);
            }
        }

        [Test]
        public void No_authority_is_selected_as_the_dialog_opens_and_Keep_waits_for_a_choice()
        {
            var choice = Choice(null);
            Assume.That(choice.Options.All(option => option.CanKeep), Is.True);
            using (var dialog = new AuthorityChooserForm(choice, null))
            {
                var keep = Button(dialog, GateTab.KeepButtonName);

                Assert.That(List(dialog, GateTab.ChooserAuthorityListName).Items.Cast<ListViewItem>().Any(row => row.Selected), Is.False);
                Assert.That(Box(dialog, GateTab.ChooserFingerprintBoxName).Text, Is.Empty);
                Assert.That(List(dialog, GateTab.ChooserClientListName).Items, Is.Empty);
                Assert.That(keep.Enabled, Is.False);
                dialog.Keep();
                Assert.That(dialog.Chosen, Is.Null, "nothing kept");

                dialog.Select(_candidates[0]);
                Assert.That(keep.Enabled, Is.True, "an authority that can be kept is selected");
            }
        }

        [Test]
        public void Keeping_keeps_the_selected_one()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                dialog.Select(_candidates[1]);
                dialog.Keep();

                Assert.That(dialog.Chosen, Is.EqualTo(_candidates[1]));
                Assert.That(dialog.DialogResult, Is.EqualTo(DialogResult.OK));
            }
        }

        [Test]
        public void Canceling_keeps_nothing()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                dialog.Select(_candidates[0]);
                dialog.Cancel();

                Assert.That(dialog.Chosen, Is.Null);
                Assert.That(dialog.DialogResult, Is.EqualTo(DialogResult.Cancel));
            }
        }

        [Test]
        public void One_that_will_not_read_cannot_be_kept_from_the_dialog_either()
        {
            StoreSeeds.Damaged(_records);

            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                dialog.Select(new string('d', 64));

                Assert.That(Button(dialog, GateTab.KeepButtonName).Enabled, Is.False);
                Assert.That(Label(dialog, GateTab.ChooserDetailLabelName).Text, Does.StartWith("This one cannot be read"));

                dialog.Keep();
                Assert.That(dialog.Chosen, Is.Null);
            }
        }

        [Test]
        public void Escape_cancels_and_Enter_reaches_nothing()
        {
            // Keeping retires the others for good, so it takes a press. A dialog that can be
            // dismissed into a choice is a dialog that will be.
            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                Assert.That(dialog.AcceptButton, Is.Null);
                Assert.That(((Button)dialog.CancelButton).Name, Is.EqualTo(GateTab.ChooserCancelButtonName));
            }
        }

        [Test]
        [TestCase(1.00f)]
        [TestCase(1.25f)]
        [TestCase(1.50f)]
        [TestCase(2.00f)]
        public void Everything_can_be_seen_and_pressed_at_any_scaling(float scaling)
        {
            // **Built at the larger font rather than given it afterwards**, because a scaled display
            // hands the dialog its font before it is built, as the approval dialog's test explains.
            //
            // **Held to the room the dialog asks for, not the room it was given.** WinForms holds a
            // window to the screen it is on, so on a screen narrower than the dialog the client area
            // stops growing and this would be measuring the machine running it. Whether the dialog
            // fits the smallest screen at this scaling is asked separately, and of nothing but the
            // dialog: 1024 pixels across at 100%.
            using (var larger = Scaled(Control.DefaultFont, scaling))
            using (var dialog = new AuthorityChooserForm(Choice(null), "Invented Vault", larger))
            {
                dialog.CreateControl();
                dialog.PerformLayout();

                var room = Asked(dialog);
                Assert.That(dialog.PreferredSize.Width, Is.LessThanOrEqualTo(SmallestScreenWidth * scaling),
                    "the dialog is wider than the smallest screen at " + scaling);

                foreach (var name in new[]
                         {
                             GateTab.KeepButtonName, GateTab.ChooserCancelButtonName,
                             GateTab.ChooserAuthorityListName, GateTab.ChooserClientListName,
                             GateTab.ChooserFingerprintBoxName
                         })
                {
                    var control = ControlTree.FindByName<Control>(dialog, name);
                    Assert.That(control, Is.Not.Null, name);

                    var inside = dialog.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Assert.That(inside.Bottom, Is.LessThanOrEqualTo(room.Height), name + " is off the bottom at " + scaling);
                    Assert.That(inside.Right, Is.LessThanOrEqualTo(room.Width), name + " is off the side at " + scaling);
                }

                Assert.That(dialog.AutoScroll, Is.False, "the dialog itself never scrolls");
            }
        }

        [Test]
        public void The_dialog_grows_with_the_font_rather_than_clipping()
        {
            using (var larger = Scaled(Control.DefaultFont, 1.5f))
            using (var ordinary = new AuthorityChooserForm(Choice(null), null))
            using (var enlarged = new AuthorityChooserForm(Choice(null), null, larger))
            {
                ordinary.CreateControl();
                ordinary.PerformLayout();

                enlarged.CreateControl();
                enlarged.PerformLayout();

                Assert.That(Asked(enlarged).Height, Is.GreaterThan(Asked(ordinary).Height));
                Assert.That(Asked(enlarged).Width, Is.GreaterThan(Asked(ordinary).Width));
            }
        }

        /// <summary>The same font at a larger size, which is what a scaled display amounts to here.</summary>
        private static Font Scaled(Font font, float scaling)
        {
            return new Font(font.FontFamily, font.Size * scaling, font.Style);
        }

        /// <summary>
        /// The client area the dialog asks for, which is the one it has until the screen it is on
        /// is too small for it: its preferred size is not held to the screen, its size is.
        /// </summary>
        private static Size Asked(Form dialog)
        {
            return dialog.PreferredSize - (dialog.Size - dialog.ClientSize);
        }

        [Test]
        public void The_two_answers_sit_on_the_same_line()
        {
            using (var dialog = new AuthorityChooserForm(Choice(null), null))
            {
                dialog.CreateControl();
                dialog.PerformLayout();

                var keep = Button(dialog, GateTab.KeepButtonName);
                var cancel = Button(dialog, GateTab.ChooserCancelButtonName);

                Assert.That(keep.Top, Is.EqualTo(cancel.Top));
                Assert.That(keep.Height, Is.EqualTo(cancel.Height));
            }
        }

        private AuthorityChoice Choice(Func<ICollection<string>, IDictionary<string, DateTimeOffset>> lastSeen)
        {
            using (var reading = _service.Read())
            {
                Assume.That(reading.Presence, Is.EqualTo(AuthorityPresence.Undecided));
                return AuthorityChoice.From(reading, candidate => StoreSeeds.Listed(_records, candidate), lastSeen, null);
            }
        }

        /// <summary>
        /// Makes the database undecided, as copies that each recreated an authority leave it once
        /// they are merged: authorities side by side and none of them retired, two here. Answers
        /// with their digests.
        /// </summary>
        private string[] Undecided()
        {
            return StoreSeeds.Undecided(_records);
        }

        /// <summary>
        /// Admits a client whose certificate the named candidate issued, answering with its record.
        /// </summary>
        private AdmissionRecord AdmitUnder(string fingerprint, string name, params string[] profiles)
        {
            return Admit(fingerprint, name, null, null, profiles);
        }

        /// <summary>
        /// The same, for the client this client key names, renewed from the certificate whose
        /// admission key is given, as a renewal writes it, or for a new client as a pairing writes
        /// it when the client key is null.
        /// </summary>
        private AdmissionRecord Admit(string fingerprint, string name, string clientKey, string from, params string[] profiles)
        {
            var authority = StoreSeeds.KeyOf(_records, fingerprint);

            using (var client = new AuthorityIssuer().IssueClient(authority, name, profiles).Read())
            {
                var record = AdmissionRecord.For(
                    client, Admitted, profiles, fingerprint, clientKey ?? CertificateDigest.ClientKeyOf(client), from);
                StoreSeeds.Client(_records, record.Members());
                return record;
            }
        }

        private static IEnumerable<string> AllText(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child.Text;
                foreach (var text in AllText(child))
                {
                    yield return text;
                }
            }
        }

        private static ListView List(Control dialog, string name)
        {
            var list = ControlTree.FindByName<ListView>(dialog, name);
            Assert.That(list, Is.Not.Null, "no list called " + name);
            return list;
        }

        private static TextBox Box(Control dialog, string name)
        {
            var box = ControlTree.FindByName<TextBox>(dialog, name);
            Assert.That(box, Is.Not.Null, "no box called " + name);
            return box;
        }

        private static Label Label(Control dialog, string name)
        {
            var label = ControlTree.FindByName<Label>(dialog, name);
            Assert.That(label, Is.Not.Null, "no label called " + name);
            return label;
        }

        private static Button Button(Control dialog, string name)
        {
            var button = ControlTree.FindByName<Button>(dialog, name);
            Assert.That(button, Is.Not.Null, "no button called " + name);
            return button;
        }
    }
}
