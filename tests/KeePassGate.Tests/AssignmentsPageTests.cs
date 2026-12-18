using System;
using System.Collections.Generic;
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
    /// The Assignments page on the KPG tab: read through the buffer the tab writes into, so that it
    /// shows what the dialog's OK would apply, and opened at a group from the counts on the Clients
    /// and the Profiles pages.
    /// </summary>
    /// <remarks>
    /// Over a `PendingDatabase`, as the factory builds the tab, because what is pinned is that an
    /// edit waiting for OK on another page is on this page at once.
    /// </remarks>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public sealed class AssignmentsPageTests
    {
        private FakeGateDatabase _database;
        private RecordingGateLog _log;
        private string _authority;

        [SetUp]
        public void SetUp()
        {
            _database = new FakeGateDatabase();
            _log = new RecordingGateLog();
            _authority = StoreSeeds.Authority(_database.Store);
            StoreSeeds.Name(_database.Store, "ops");
            StoreSeeds.Name(_database.Store, "reader");
        }

        [Test]
        public void The_page_lists_each_profile_each_client_of_this_authority_holds()
        {
            var nightly = Admit("agent-nightly", "reader", "ops");
            var backup = Admit("agent-backup", "reader");

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                var list = Assignments(panel);

                Assert.That(list.Rows.Select(row => row.ClientKey + " " + row.Profile), Is.EqualTo(new[]
                {
                    backup.ClientKey + " reader",
                    nightly.ClientKey + " ops",
                    nightly.ClientKey + " reader",
                }));
            }
        }

        [Test]
        public void A_client_revoked_on_the_Clients_page_leaves_this_page_before_OK()
        {
            var nightly = Admit("agent-nightly", "reader", "ops");
            var backup = Admit("agent-backup", "reader");

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);

                Assert.That(clients.Revoke(clients.Rows.ToList().FindIndex(row => row.ClientKey == nightly.ClientKey)), Is.Null);

                Assert.That(Assignments(panel).Rows.Select(row => row.ClientKey), Is.All.EqualTo(backup.ClientKey),
                    "the page shows what OK would apply");
                Assert.That(StoreSeeds.Listed(_database.Store).Records.Select(record => record.ClientKey),
                    Does.Contain(nightly.ClientKey), "and nothing has reached the database yet");
            }
        }

        [Test]
        public void A_certificate_taken_away_on_the_Clients_page_takes_its_profiles_from_this_page_before_OK()
        {
            var nightly = Admit("agent-nightly", "reader");
            var renewed = Admit("agent-nightly", new[] { "ops", "reader" }, nightly);

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                var list = Assignments(panel);
                Assume.That(list.Rows.Select(row => row.Profile), Is.EqualTo(new[] { "ops", "reader" }));

                var row = clients.Rows.ToList().FindIndex(
                    shown => shown.Record != null && shown.Record.AdmissionKey == renewed.AdmissionKey);
                Assert.That(clients.TakeAway(row), Is.Null);

                Assert.That(list.Rows.Select(row => row.Profile), Is.EqualTo(new[] { "reader" }),
                    "the client keeps what its other certificate holds, and that alone");
            }
        }

        [Test]
        public void A_profile_removed_on_the_Profiles_page_is_marked_here_before_OK_and_unmarked_when_it_is_added_back()
        {
            Admit("agent-nightly", "reader", "ops");

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                var profiles = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                var list = Assignments(panel);
                profiles.Describe();

                profiles.Remove(0);

                Assert.That(list.Rows.Where(row => row.Removed).Select(row => row.Profile), Is.EqualTo(new[] { "ops" }));

                profiles.Add("ops");

                Assert.That(list.Rows.Any(row => row.Removed), Is.False);
            }
        }

        [Test]
        public void A_double_click_on_a_client_s_count_opens_the_page_at_the_client_grouped_by_client()
        {
            Admit("agent-nightly", "reader", "ops");
            var backup = Admit("agent-backup", "reader");

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
                var clients = ControlTree.FindByName<ClientList>(panel, ClientList.ControlName);
                var list = Assignments(panel);
                list.GroupBy(AssignmentGrouping.Profile);

                clients.ShowAssignments(clients.Rows.ToList().FindIndex(row => row.ClientKey == backup.ClientKey));

                Assert.That(tabs.SelectedTab.Name, Is.EqualTo(GateTab.AssignmentsPageName));
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Client));
                Assert.That(list.SelectedLines.Select(at => list.Rows[at].ClientKey), Is.EqualTo(new[] { backup.ClientKey }));
            }
        }

        [Test]
        public void A_double_click_on_a_profile_s_count_opens_the_page_at_the_profile_grouped_by_profile()
        {
            Admit("agent-nightly", "reader", "ops");
            Admit("agent-backup", "reader");

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                var tabs = ControlTree.FindByName<TabControl>(panel, GateTab.SubTabsName);
                var profiles = ControlTree.FindByName<ProfileList>(panel, ProfileList.ControlName);
                var list = Assignments(panel);
                profiles.Describe();

                // `reader` is the second name, and two clients hold it.
                profiles.ShowAssignments(1);

                Assert.That(tabs.SelectedTab.Name, Is.EqualTo(GateTab.AssignmentsPageName));
                Assert.That(list.Grouping, Is.EqualTo(AssignmentGrouping.Profile));
                Assert.That(list.SelectedLines.Select(at => list.Rows[at].Profile), Is.EqualTo(new[] { "reader", "reader" }),
                    "every line of the group, as many as the count");
            }
        }

        [Test]
        public void A_client_of_another_authority_is_not_listed()
        {
            // As every count of clients on the tab: its certificate gets nobody in.
            var counted = Admit("agent-nightly", "ops");
            using (var foreign = new AuthorityIssuer().IssueClient(new AuthorityIssuer().CreateAuthority(), "agent-elsewhere", new[] { "ops" }).Read())
            {
                StoreSeeds.Client(_database.Store, AdmissionRecord.For(foreign, DateTimeOffset.UtcNow, new[] { "ops" }, _authority).Members());
            }

            using (var panel = NewPanel(new PendingDatabase(_database, _log)))
            {
                Assert.That(Assignments(panel).Rows.Select(row => row.ClientKey), Is.EqualTo(new[] { counted.ClientKey }));
            }
        }

        private AuthorityPanel NewPanel(PendingDatabase pending)
        {
            return new AuthorityPanel(pending, new FakePrompt(true), _log, null, new DatabaseProfiles(pending, _log));
        }

        private static AssignmentList Assignments(Control panel)
        {
            var list = ControlTree.FindByName<AssignmentList>(panel, AssignmentList.ControlName);
            Assert.That(list, Is.Not.Null, "the tab has no Assignments page");
            return list;
        }

        /// <summary>A client of the database's authority, admitted for these profiles.</summary>
        private AdmissionRecord Admit(string name, params string[] profiles)
        {
            return Admit(name, profiles, null);
        }

        /// <summary>The same, or a renewal of <paramref name="origin"/>'s client where an origin is given.</summary>
        private AdmissionRecord Admit(string name, string[] profiles, AdmissionRecord origin)
        {
            using (var client = new AuthorityIssuer().IssueClient(StoreSeeds.KeyOf(_database.Store, _authority), name, profiles).Read())
            {
                var record = origin == null
                    ? AdmissionRecord.For(client, DateTimeOffset.UtcNow, profiles, _authority)
                    : AdmissionRecord.For(client, origin.Admitted.AddMinutes(1), profiles, _authority, origin.ClientKey, origin.AdmissionKey);
                StoreSeeds.Client(_database.Store, record.Members());
                return record;
            }
        }
    }
}
