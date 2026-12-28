using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeePassGate.Authority;
using KeePassGate.Testing;
using KeePassGate.Tests.Fakes;
using KeePassGate.Store;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Tests
{
    /// <summary>
    /// The wording of the tab, and the buttons left enabled with it. The wording is tested because
    /// it is the only thing standing between an operator and a decision that revokes every client
    /// at once.
    /// </summary>
    [TestFixture]
    public sealed class AuthorityDescriptionTests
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

        /// <summary>
        /// These records, listed in full. A test that means the other case states it.
        /// </summary>
        private static AdmissionListing Listed(params AdmissionRecord[] records)
        {
            return new AdmissionListing(records, true);
        }

        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 3, 4, 0, 0, 0, TimeSpan.Zero);

        private MemoryStore _records;
        private AuthorityService _service;

        [SetUp]
        public void SetUp()
        {
            _records = new MemoryStore();
            _service = new AuthorityService(_records, null);
        }

        [Test]
        public void Without_a_database_nothing_can_be_done()
        {
            var description = AuthorityDescription.NoDatabase();

            Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.NoDatabaseHeadline));
            Assert.That(description.CanCreate, Is.False);
            Assert.That(description.CanRecreate, Is.False);
            Assert.That(description.CanDelete, Is.False);
        }

        [Test]
        public void Under_a_stopped_store_the_seal_s_line_and_press_are_offered_where_its_write_would_be_taken_and_nothing_else()
        {
            // `STORE.md` §625: a stopped store takes the seal and no other command.
            var store = HeldBack.Database(StoreWords.Stopped);
            using (var authority = new AuthorityService(store.Store, null).Read())
            using (var reading = store.Store.Read())
            {
                var page = AuthorityDescription.Of(authority, null, null, Now);

                var sealable = page.Under(reading, null, null, null);
                Assert.That(sealable.Headline, Is.EqualTo(AuthorityDescription.HeldBackHeadline(StoreWords.Stopped)));
                Assert.That(sealable.Details, Is.EqualTo(new[]
                {
                    AuthorityDescription.HeldBackLine(StoreWords.Stopped), AsSentence(reading.Reason),
                    "Seal store again lifts the stop. The losses are shown first.",
                }));
                Assert.That(sealable.CanSeal, Is.True);
                Assert.That(new[] { sealable.CanCreate, sealable.CanRecreate, sealable.CanDelete, sealable.CanInvite }, Is.All.False);

                var unsealable = page.Under(reading, null, null, "the write would leave no entry holding the store key");
                Assert.That(unsealable.CanSeal, Is.False, "no press OK could not write");
                Assert.That(
                    unsealable.Details[unsealable.Details.Count - 1],
                    Is.EqualTo("It cannot be sealed again, since the write would leave no entry holding the store key. Start store again is the way out."),
                    "the command that the page holds there");
                Assert.That(unsealable.CanStartAgain, Is.True);

                // A reason that ends cut, and that carries a colon of its own: a single colon on the
                // line, and the cut followed by the next sentence and no further period.
                var cut = page.Under(reading, null, null, "the store has no room for the seal's write: " + string.Join(" ", Enumerable.Repeat("a summary entry names more than it holds", 6)));
                var line = cut.Details[cut.Details.Count - 1];
                Assert.That(line, Does.EndWith("... " + AuthorityDescription.StartLine));
                Assert.That(line, Does.Not.Contain("...."));
                Assert.That(line.Count(character => character == ':'), Is.EqualTo(1), line);

                var unwritable = page.Under(reading, "the dialogs that would take a write back could not be watched", null, null);
                Assert.That(unwritable.CanSeal, Is.False);
                Assert.That(
                    unwritable.Details[unwritable.Details.Count - 1],
                    Is.EqualTo("The dialogs that would take a write back could not be watched."));
            }

            using (var outdated = HeldBack.Database(StoreWords.Outdated).Store.Read())
            using (var authority = new AuthorityService(new MemoryStore(), null).Read())
            {
                Assert.That(AuthorityDescription.Of(authority, null, null, Now).Under(outdated, null, null, null).CanSeal, Is.False, "only a stopped store is sealed");
            }
        }

        [Test]
        public void Past_the_ceiling_on_store_keys_the_page_names_the_entries_to_delete_and_no_question()
        {
            // Nothing is judged there, so KeePass never asks which store to keep.
            var candidates = StoreReadingBoundTests.Keyed(StoreFormat.MaxKeys + 1).Candidates;
            using (var authority = new AuthorityService(new MemoryStore(), null).Read())
            using (var reading = StoreReading.Afresh(candidates, Array.Empty<byte[]>()))
            {
                Assume.That(reading.Judged, Is.False);
                var page = AuthorityDescription.Of(authority, null, null, Now).Under(reading, null, null, null);
                Assert.That(page.CanStartAgain, Is.False);
                Assert.That(page.Details[1], Does.Contain("33 store keys"));
                Assert.That(page.Details[page.Details.Count - 1], Is.EqualTo("Delete the entries that brought the store keys. The store is judged again after that."));
            }
        }

        [TestCase("split")]
        [TestCase("outdated")]
        public void Under_a_split_or_an_outdated_store_Start_store_again_is_offered_and_named(string word)
        {
            // `STORE.md` §632: a store started again sets aside whatever holds the gate back.
            var store = HeldBack.Database(word);
            using (var authority = new AuthorityService(store.Store, null).Read())
            using (var reading = store.Store.Read())
            {
                var page = AuthorityDescription.Of(authority, null, null, Now).Under(reading, null, null, null);

                // A split store is lifted by a store kept as well, `STORE.md` §649, which KeePass
                // asks over its main window; a store a later release wrote into by an update first,
                // `STORE.md` §652.
                var wayOut = word == "split"
                    ? "KeePass asks which store to keep; Start store again is the other way out."
                    : "Updating the plugin lifts this. Start store again is for staying on this version.";
                Assert.That(page.CanStartAgain, Is.True);
                Assert.That(page.Details, Is.EqualTo(new[] { AuthorityDescription.HeldBackLine(word), AsSentence(reading.Reason), wayOut }));
                Assert.That(new[] { page.CanCreate, page.CanRecreate, page.CanDelete, page.CanSeal, page.CanInvite }, Is.All.False);

                var unwritable = AuthorityDescription.Of(authority, null, null, Now).Under(reading, "the dialogs that would take a write back could not be watched", null, null);
                Assert.That(unwritable.CanStartAgain, Is.False, "nothing is written in this session");
                Assert.That(unwritable.DetailText, Does.Not.Contain("Start store again"));
                if (word == "split")
                {
                    Assert.That(unwritable.DetailText, Does.EndWith("KeePass asks which store to keep."));
                }
            }
        }

        [Test]
        public void Over_a_whole_store_Start_store_again_is_offered_where_an_authority_stands_and_nowhere_Create_or_the_chooser_acts()
        {
            var whole = new MemoryStore();
            StoreSeeds.Authority(whole);
            using (var authority = new AuthorityService(whole, null).Read())
            using (var reading = whole.Read())
            {
                var page = AuthorityDescription.Of(authority, null, null, Now).Under(reading, null, null, null);
                Assert.That(page.CanStartAgain, Is.True, "an authority stands");
                Assert.That(page.DetailText, Does.Not.Contain("Start store again"),
                    "no line: the button's tooltip describes the action");
            }

            var empty = new MemoryStore();
            using (var authority = new AuthorityService(empty, null).Read())
            using (var reading = empty.Read())
            {
                Assert.That(AuthorityDescription.Of(authority, null, null, Now).Under(reading, null, null, null).CanStartAgain, Is.False, "no key: Create starts the store");
            }

            var deleted = new MemoryStore();
            StoreSeeds.Authority(deleted);
            new AuthorityService(deleted, null).Delete();
            using (var authority = new AuthorityService(deleted, null).Read())
            using (var reading = deleted.Read())
            {
                Assume.That(reading.State, Is.EqualTo(StoreState.Whole));
                Assert.That(AuthorityDescription.Of(authority, null, null, Now).Under(reading, null, null, null).CanStartAgain, Is.False, "no authority stands: Create's");
            }
        }

        [Test]
        public void An_empty_database_offers_creation_and_nothing_else()
        {
            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);

                Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.AbsentHeadline));
                Assert.That(description.CanCreate, Is.True);
                Assert.That(description.CanRecreate, Is.False);
                Assert.That(description.CanDelete, Is.False);
            }
        }

        [Test]
        public void A_database_that_retired_every_authority_it_held_states_the_retirement_and_offers_creation()
        {
            // "No authority yet" is what a database that never had an authority is shown, and a
            // database whose authorities were all retired was shown it too, which sent the operator
            // looking for a step they had missed rather than at what retired them.
            _service.Create();
            _service.Delete();

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);

                Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.RetiredHeadline));
                Assert.That(description.Details, Is.EqualTo(new[] { AuthorityDescription.RetiredLine }));
                Assert.That(description.CanCreate, Is.True);
                Assert.That(description.CanRecreate, Is.False);
                Assert.That(description.CanDelete, Is.False);
            }
        }

        [Test]
        public void Records_left_beside_retired_authorities_are_called_inert_under_the_retirement()
        {
            _service.Create();
            _service.Delete();
            StoreSeeds.Client(_records, StoreRecords.Unread('a'));

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);

                Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.RetiredHeadline));
                Assert.That(description.Details.Count, Is.EqualTo(2));
                Assert.That(description.Details[0], Is.EqualTo(AuthorityDescription.RetiredLine));
                Assert.That(description.Details[1], Does.Contain("inert"));
                Assert.That(description.CanDelete, Is.False, "no authority stands to be deleted, and no write deletes these records");
            }
        }

        [Test]
        public void A_healthy_authority_offers_recreation_and_deletion_but_not_creation()
        {
            _service.Create();

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);

                Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.PresentHeadline));
                Assert.That(description.CanCreate, Is.False);
                Assert.That(description.CanRecreate, Is.True);
                Assert.That(description.CanDelete, Is.True);
            }
        }

        [Test]
        public void A_healthy_authority_shows_its_fingerprint_and_record_count()
        {
            _service.Create();

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, DateTimeOffset.UtcNow);

                Assert.That(Named(description, "Fingerprint"),
                    Is.EqualTo(CertificateDigest.Shorten(reading.Material.AuthorityDigest)));
                Assert.That(Named(description, "Admission records"), Is.EqualTo("0"));

                // A table of two, and nothing else unless something is wrong. The tab has to fit
                // without scrolling, every row costs the same height, and the sentences are the
                // part of it that grows. Until when the authority and its host certificate are
                // valid is not a row: they are issued for a hundred years.
                Assert.That(description.Facts.Count, Is.EqualTo(2));
                Assert.That(description.Details, Is.Empty);
            }
        }

        [Test]
        public void A_fact_is_a_name_and_a_value_rather_than_a_sentence()
        {
            // This lets the tab lay the facts out as a table. A value that carried its own label
            // would put the label in the wrong column.
            _service.Create();

            using (var reading = _service.Read())
            {
                foreach (var fact in AuthorityDescription.Of(reading, null, null, DateTimeOffset.UtcNow).Facts)
                {
                    Assert.That(fact.Name, Is.Not.Empty);
                    Assert.That(fact.Value, Is.Not.Empty);
                    Assert.That(fact.Name, Does.Not.EndWith(":"), "the layout separates them");
                    Assert.That(fact.Value, Does.Not.Contain(fact.Name));
                }
            }
        }

        private static string Named(AuthorityDescription description, string name)
        {
            foreach (var fact in description.Facts)
            {
                if (fact.Name == name)
                {
                    return fact.Value;
                }
            }

            Assert.Fail("no fact called " + name);
            return null;
        }

        [Test]
        public void The_authority_and_its_host_are_never_warned_about_or_refused_on_their_dates()
        {
            // `CA.md` §219: issued for a hundred years, so nothing on the page counts down to their
            // end and nothing refuses an invitation ahead of it. Ten days before the end and a day
            // after it read the same as a fresh authority, which is what a database a century old
            // gets: `PAIRING.md` §311 answers the pairing itself, once the issuer refuses to sign.
            //
            // Asked of a clock a century on rather than of an authority made a century ago, because
            // `CertificateRequest`, which made these before Bouncy Castle did, refused to write a
            // date before 1950 at all, and a clock moved on asks the same question.
            _service.Create();

            using (var reading = _service.Read())
            {
                var end = new DateTimeOffset(reading.Material.Authority.NotAfter.ToUniversalTime(), TimeSpan.Zero);

                foreach (var at in new[] { end - TimeSpan.FromDays(10), end + TimeSpan.FromDays(1) })
                {
                    var description = AuthorityDescription.Of(reading, null, null, at);

                    Assert.That(description.Details, Is.Empty, "at " + Moments.Wire(at));
                    Assert.That(description.CanInvite, Is.True, "at " + Moments.Wire(at));
                }
            }
        }

        [Test]
        public void A_readable_authority_is_one_anybody_can_be_invited_to()
        {
            _service.Create();

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, DateTimeOffset.UtcNow);

                Assert.That(description.CanInvite, Is.True);
            }
        }

        [Test]
        public void Damage_is_shown_with_what_is_wrong_and_what_it_costs()
        {
            StoreSeeds.Damaged(_records);
            StoreSeeds.Client(_records, StoreRecords.Unread('a'));

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);
                var text = string.Join(Environment.NewLine, description.Details);

                Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.DamagedHeadline));
                Assert.That(text, Does.Contain("Nothing is served"));
                Assert.That(text, Does.Contain("One admission record"));
                Assert.That(description.CanCreate, Is.False, "Creating over damage would hide it.");
                Assert.That(description.CanRecreate, Is.True);
                Assert.That(description.CanDelete, Is.True);
                Assert.That(description.CanInvite, Is.False,
                    "an authority that cannot be read cannot issue either");
            }
        }

        [Test]
        public void Several_authorities_are_described_as_serving_nothing_and_offer_no_creation()
        {
            StoreSeeds.Undecided(_records);

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);

                Assert.That(description.Headline, Is.EqualTo(AuthorityDescription.UndecidedHeadline));
                Assert.That(description.Facts, Is.Empty, "there is no one authority to describe");
                Assert.That(string.Join(" ", description.Details), Does.Contain("2 authorities"));
                Assert.That(description.CanCreate, Is.False, "there is no absence to fill");
                Assert.That(description.CanRecreate, Is.True, "recreating retires every one of them");
                Assert.That(description.CanDelete, Is.True);
                Assert.That(description.CanInvite, Is.False, "a code for any one of them would resolve to a refusal");
            }
        }

        [Test]
        public void No_line_about_a_new_authority_is_empty()
        {
            _service.Create();

            using (var reading = _service.Read())
            {
                var description = AuthorityDescription.Of(reading, null, null, Now);

                Assert.That(description.Headline, Is.Not.Empty);
                Assert.That(description.Details.All(d => !string.IsNullOrWhiteSpace(d)), Is.True);
            }
        }

        // A client that expires simply stops being admitted one morning, which is exactly the sort
        // of failure a tab should see coming.
        [TestCase(-10, "One client expires within 10 days.", TestName = "An_admitted_client_about_to_expire_is_mentioned")]
        [TestCase(1, "One client has expired", TestName = "An_admitted_client_that_has_expired_is_mentioned")]
        public void An_admitted_client_near_or_past_its_end_is_mentioned(int daysFromTheEnd, string mentioned)
        {
            _service.Create();

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious"))
            {
                var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, InventedIssuer.Id);
                var then = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero)
                    .AddDays(daysFromTheEnd);

                using (var reading = _service.Read())
                {
                    var text = string.Join(" ", AuthorityDescription.Of(reading, Listed(record), null, then).Details);

                    Assert.That(text, Does.Contain(mentioned));
                }
            }
        }

        [TestCase(1, 8)]
        [TestCase(7, 56)]
        [TestCase(30, 240)]
        [TestCase(90, 720)]
        [TestCase(365, 720)]
        public void A_client_is_warned_about_in_the_last_third_of_its_own_life_and_thirty_days_at_most(
            int days, int hours)
        {
            // A fixed thirty days warned about a week-long certificate from the moment it was
            // issued. The five minutes the issuer backdates by count as part of the life, which
            // moves each uncapped third by a hundred seconds.
            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", TimeSpan.FromDays(days)))
            {
                var warning = AuthorityDescription.ClientWarning(certificate);
                var expected = TimeSpan.FromHours(hours);

                Assert.That(warning, Is.EqualTo(expected).Within(TimeSpan.FromMinutes(2)));
            }
        }

        [TestCase(7)]
        [TestCase(30)]
        [TestCase(365)]
        public void A_client_is_warned_about_from_where_its_warning_starts_and_not_before(int days)
        {
            _service.Create();

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", TimeSpan.FromDays(days)))
            {
                var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, InventedIssuer.Id);
                var end = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero);
                var starts = end - AuthorityDescription.ClientWarning(certificate);

                using (var reading = _service.Read())
                {
                    Assert.That(DetailsAt(reading, record, starts.AddMinutes(-1)), Does.Not.Contain("expire"));
                    Assert.That(DetailsAt(reading, record, starts.AddMinutes(1)), Does.Contain("One client expires within"));
                }
            }
        }

        [Test]
        public void A_week_long_client_is_not_expiring_on_the_day_it_was_issued()
        {
            _service.Create();

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious", TimeSpan.FromDays(7)))
            {
                var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, InventedIssuer.Id);

                using (var reading = _service.Read())
                {
                    Assert.That(DetailsAt(reading, record, DateTimeOffset.UtcNow.AddHours(1)), Does.Not.Contain("expire"));
                }
            }
        }

        [Test]
        public void The_expiry_warning_names_the_days_left_and_counts_an_expired_client_apart()
        {
            _service.Create();

            using (var day = _issuer.IssueClientToRead("agent-fictitious", TimeSpan.FromDays(1)))
            using (var week = _issuer.IssueClientToRead("agent-invented", TimeSpan.FromDays(7)))
            {
                var records = new[]
                {
                    AdmissionRecord.For(day, DateTimeOffset.UtcNow, null, InventedIssuer.Id),
                    AdmissionRecord.For(week, DateTimeOffset.UtcNow, null, InventedIssuer.Id)
                };

                var dayEnd = new DateTimeOffset(day.NotAfter.ToUniversalTime(), TimeSpan.Zero);
                var weekEnd = new DateTimeOffset(week.NotAfter.ToUniversalTime(), TimeSpan.Zero);

                using (var reading = _service.Read())
                {
                    // An hour before the day ends, only the day-long one is in its last third, and
                    // what it expires within is one day rather than one days.
                    Assert.That(
                        string.Join(" ", AuthorityDescription.Of(reading, Listed(records), null, dayEnd.AddHours(-1)).Details),
                        Does.Contain("One client expires within 1 day."));

                    // Two days before the week ends the day-long one has expired, and the week is
                    // in its last third.
                    var text = string.Join(" ",
                        AuthorityDescription.Of(reading, Listed(records), null, weekEnd.AddDays(-2)).Details);
                    Assert.That(text, Does.Contain("One client has expired."));
                    Assert.That(text, Does.Contain("One client expires within 2 days."));
                }
            }
        }

        [Test]
        public void A_client_that_renewed_is_judged_by_the_certificate_that_ends_last()
        {
            // The record it renewed from stays until the client gives that certificate up, and
            // counted on its own it reported the client as expiring, and then as expired, while the
            // renewed certificate had a year left.
            _service.Create();

            using (var older = _issuer.IssueClientToRead("agent-renewing", TimeSpan.FromDays(7)))
            using (var renewed = _issuer.IssueClientToRead("agent-renewing", TimeSpan.FromDays(365)))
            {
                var paired = AdmissionRecord.For(older, DateTimeOffset.UtcNow.AddDays(-1), null, InventedIssuer.Id);
                var records = new[]
                {
                    AdmissionRecord.For(renewed, DateTimeOffset.UtcNow, null, InventedIssuer.Id, paired.ClientKey, paired.AdmissionKey),
                    paired
                };

                var olderEnd = new DateTimeOffset(older.NotAfter.ToUniversalTime(), TimeSpan.Zero);

                using (var reading = _service.Read())
                {
                    var soon = string.Join(" ",
                        AuthorityDescription.Of(reading, Listed(records), null, olderEnd.AddDays(-1)).Details);
                    var after = string.Join(" ",
                        AuthorityDescription.Of(reading, Listed(records), null, olderEnd.AddDays(1)).Details);

                    Assert.That(soon, Does.Not.Contain("expires within"));
                    Assert.That(after, Does.Not.Contain("has expired"));
                }
            }
        }

        [Test]
        public void Two_programs_under_one_name_are_each_warned_about()
        {
            // Two clients that chose one name, not one client that renewed: judged by name, the one
            // ending first was hidden behind the one ending last.
            _service.Create();

            using (var shorter = _issuer.IssueClientToRead("agent", TimeSpan.FromDays(7)))
            using (var longer = _issuer.IssueClientToRead("agent", TimeSpan.FromDays(365)))
            {
                var records = new[]
                {
                    AdmissionRecord.For(longer, DateTimeOffset.UtcNow, null, InventedIssuer.Id),
                    AdmissionRecord.For(shorter, DateTimeOffset.UtcNow.AddDays(-1), null, InventedIssuer.Id)
                };

                var shorterEnd = new DateTimeOffset(shorter.NotAfter.ToUniversalTime(), TimeSpan.Zero);

                using (var reading = _service.Read())
                {
                    var soon = string.Join(" ",
                        AuthorityDescription.Of(reading, Listed(records), null, shorterEnd.AddDays(-1)).Details);

                    Assert.That(soon, Does.Contain("One client expires within"));
                }
            }
        }

        private static string DetailsAt(AuthorityReading reading, AdmissionRecord record, DateTimeOffset now)
        {
            return string.Join(" ", AuthorityDescription.Of(reading, Listed(record), null, now).Details);
        }

        [TestCase(AdmissionStanding.NotServed)]
        [TestCase(AdmissionStanding.Twice)]
        [TestCase(AdmissionStanding.Uncounted)]
        public void An_admission_that_admits_nobody_is_not_warned_about(AdmissionStanding standing)
        {
            // As the clients page lists it: not a client, so not a client about to stop being
            // admitted either.
            _service.Create();

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious"))
            {
                var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, InventedIssuer.Id);
                var almostExpired = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero)
                    .AddDays(-10);
                var listing = new AdmissionListing(
                    new[] { record },
                    new Dictionary<AdmissionRecord, AdmissionStanding> { { record, standing } },
                    null,
                    0,
                    true);

                using (var reading = _service.Read())
                {
                    Assert.That(string.Join(" ", AuthorityDescription.Of(reading, listing, null, almostExpired).Details),
                        Does.Not.Contain("expire"));
                }
            }
        }

        [TestCase(ClientReach.Stranger)]
        [TestCase(ClientReach.NotForClients)]
        [TestCase(ClientReach.NotYetValid)]
        public void A_record_the_gate_refuses_before_its_dates_is_not_warned_about(ClientReach reach)
        {
            // J065: the warning means that a client is about to stop being admitted, and a record
            // from another authority never was admitted. The clients page shows "not this
            // authority" beside it, while this page told the operator to expect it to expire.
            _service.Create();

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious"))
            {
                var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, InventedIssuer.Id);
                var almostExpired = new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero)
                    .AddDays(-10);
                var afterwards = almostExpired.AddDays(11);
                var reaches = new Dictionary<string, ClientReach> { { record.AdmissionKey, reach } };

                using (var reading = _service.Read())
                {
                    Assert.That(string.Join(" ",
                            AuthorityDescription.Of(reading, Listed(record), reaches, almostExpired).Details),
                        Does.Not.Contain("expire"));
                    Assert.That(string.Join(" ",
                            AuthorityDescription.Of(reading, Listed(record), reaches, afterwards).Details),
                        Does.Not.Contain("expire"));

                    reaches[record.AdmissionKey] = ClientReach.Reaches;
                    Assert.That(string.Join(" ",
                            AuthorityDescription.Of(reading, Listed(record), reaches, almostExpired).Details),
                        Does.Contain("One client expires within 10 days."),
                        "one the gate gets as far as the dates of is still warned about");
                }
            }
        }

        [Test]
        public void A_client_with_plenty_of_time_left_is_not_mentioned()
        {
            _service.Create();

            using (var certificate = _issuer.IssueClientToRead("agent-fictitious"))
            {
                var record = AdmissionRecord.For(certificate, DateTimeOffset.UtcNow, null, InventedIssuer.Id);

                using (var reading = _service.Read())
                {
                    var text = string.Join(" ",
                        AuthorityDescription.Of(reading, Listed(record), null, DateTimeOffset.UtcNow).Details);

                    // Asserted on a word the description can actually contain. "admitted client" is
                    // not a phrase it produces in any state, so asserting its absence passed
                    // whatever the text was. Expiry is all a client is ever mentioned for.
                    Assert.That(text, Does.Not.Contain("expire"),
                        "a client with plenty of time left is not worth a line");
                }
            }
        }

        [Test]
        public void Records_that_cannot_be_read_are_counted_with_a_pointer_to_the_Clients_page()
        {
            // Otherwise the tab counts one thing and warns about another, with nothing on screen to
            // reconcile them: the fact is every stored key and only a readable record can be checked.
            _service.Create();
            StoreSeeds.Client(_records, StoreRecords.Unread('a'));

            using (var reading = _service.Read())
            {
                var text = string.Join(" ", AuthorityDescription.Of(
                    reading, Listed(), null, DateTimeOffset.UtcNow).Details);

                Assert.That(text, Does.Contain(
                    "One admission record cannot be read and admits nobody. The Clients page lists it."));
            }

            // K024: the sentence names the place where the operator can act, the clients page and
            // its X, and is in the plural once there is more than one record.
            StoreSeeds.Client(_records, StoreRecords.Unread('b'));

            using (var reading = _service.Read())
            {
                var text = string.Join(" ", AuthorityDescription.Of(
                    reading, Listed(), null, DateTimeOffset.UtcNow).Details);

                Assert.That(text, Does.Contain(
                    "2 admission records cannot be read and admit nobody. The Clients page lists them."));
            }
        }

        [Test]
        public void A_listing_that_could_not_be_made_is_not_reported_as_damage()
        {
            // The count and the records are two reads of the same store. When the read that
            // produced the records fails, every stored record looks unreadable, and reporting that
            // points the operator at Recreate, which destroys the authority and all of them.
            _service.Create();

            using (var reading = _service.Read())
            {
                var unread = new AdmissionListing(Array.Empty<AdmissionRecord>(), false);
                var text = string.Join(" ", AuthorityDescription.Of(reading, unread, null, DateTimeOffset.UtcNow).Details);

                Assert.That(text, Does.Not.Contain("cannot be read"),
                    "a listing that was never made is not a count of damaged records");
                Assert.That(text, Does.Contain("could not be read"),
                    "and the text reports a listing that failed");
            }
        }

        [Test]
        public void The_longest_pages_are_composed_by_what_composes_the_page_a_line_each()
        {
            // J031: the tab was measured against one paragraph written out by hand, which held
            // neither of the lines `Damage` adds, mixed damage with warnings never shown beside it,
            // and was joined with spaces; cut to six characters, it failed nothing.
            var longest = AuthorityDescription.LongestDescriptions();

            Assert.That(longest.Select(description => description.Headline), Is.EquivalentTo(new[]
            {
                AuthorityDescription.DamagedHeadline,
                AuthorityDescription.PresentHeadline,
                AuthorityDescription.UndecidedHeadline,
                AuthorityDescription.AbsentHeadline,
                AuthorityDescription.RetiredHeadline,
                AuthorityDescription.HeldBackHeadline(StoreWords.Outdated),
                AuthorityDescription.HeldBackHeadline(StoreWords.Stopped),
                AuthorityDescription.HeldBackHeadline(StoreWords.Stopped),
                AuthorityDescription.HeldBackHeadline(StoreWords.Split),
                AuthorityDescription.UnwritableHeadline
            }), "every headline, since which is tallest is not something to assume");

            var damaged = longest.Single(description => description.Headline == AuthorityDescription.DamagedHeadline);
            var lines = damaged.DetailText.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            var problems = AuthorityRecord.LongestProblems(string.Empty);

            // The line of how full the store is, the line that holds Recreate back in its place, or
            // the line of a full store, whichever is longer, naming Start store again where the
            // page offers it, and never a compaction, which a write past the line makes first.
            var room = new[]
            {
                AuthorityDescription.Fullness(new StoreRoom(1, 2, StoreFormat.MaxItems)),
                AuthorityDescription.Fullness(new StoreRoom(7941, 9999, 0)),
                AuthorityDescription.Off(GateTab.RecreateButtonText, AuthorityService.Full, true),
                AuthorityDescription.Off(GateTab.RecreateButtonText, AuthorityDescription.NotTaken, true),
                AuthorityDescription.FullLine(true),
            }.OrderByDescending(line => line.Length).First();
            Assert.That(
                AuthorityDescription.Off(GateTab.RecreateButtonText, AuthorityService.Full, true),
                Does.EndWith(AuthorityDescription.StartLine),
                "the start where the page offers it");

            // Beside the chooser and beside Create no start is offered, and none is named.
            var undecided = longest.Single(description => description.Headline == AuthorityDescription.UndecidedHeadline);
            Assert.That(undecided.Details[undecided.Details.Count - 1], Is.EqualTo(Longest(GateTab.RecreateButtonText)));
            foreach (var headline in new[] { AuthorityDescription.AbsentHeadline, AuthorityDescription.RetiredHeadline })
            {
                var created = longest.Single(description => description.Headline == headline);
                Assert.That(created.Details[created.Details.Count - 1], Is.EqualTo(Longest(GateTab.CreateButtonText)), headline);
                Assert.That(created.DetailText, Does.Not.Contain(GateTab.StartAgainButtonText), headline);
            }

            Assert.That(lines.Length, Is.EqualTo(problems.Count + 3),
                "every problem, the two lines under them, and the line of the room that is left");
            Assert.That(lines[0], Is.EqualTo(problems[0]));
            Assert.That(lines[1], Is.EqualTo(problems[1]));
            Assert.That(lines[2], Does.StartWith(problems[2]));
            Assert.That(lines[2].Length, Is.EqualTo(Clipped.Limit + 3), "a message long enough to be cut");
            Assert.That(lines[3], Does.StartWith("Nothing is served while this is true."));
            Assert.That(lines[4], Is.EqualTo("9999 admission records would be removed with it."));
            Assert.That(lines[5], Is.EqualTo(room));

            var whole = longest.Single(description => description.Headline == AuthorityDescription.PresentHeadline);
            Assert.That(whole.Details.Count, Is.EqualTo(2), "the warnings on a line, as they are drawn, and the line of the room that is left");
            Assert.That(whole.Details[1], Is.EqualTo(room));
            Assert.That(whole.DetailText, Does.Contain("clients have expired"));
            Assert.That(whole.DetailText, Does.Not.Contain("Authority"),
                "the authority and its host certificate are not warned about, CA.md §219");
            Assert.That(whole.Facts, Is.Not.Empty);
        }

        /// <summary>
        /// The longest line under a page that offers no start beside this button: how full the
        /// store is at the fullest of either measure, the button off, or the line of a full store.
        /// </summary>
        private static string Longest(string button)
        {
            return new[]
            {
                AuthorityDescription.Fullness(new StoreRoom(1, 2, StoreFormat.MaxItems)),
                AuthorityDescription.Fullness(new StoreRoom(7941, 9999, 0)),
                AuthorityDescription.Off(button, AuthorityService.Full, false),
                AuthorityDescription.Off(button, AuthorityDescription.NotTaken, false),
                AuthorityDescription.FullLine(false),
            }.OrderByDescending(line => line.Length).First();
        }

        [TestCase("Microsoft Sans Serif", 8.25f)]
        [TestCase("Segoe UI", 9f)]
        [TestCase("Tahoma", 8.25f)]
        // cspell:ignore Tahoma
        public void The_widest_fingerprint_is_as_wide_as_a_real_fingerprint_can_be_in_the_values_font(
            string family, float size)
        {
            // T070: the table was measured with every hex digit once, three or four pixels short of
            // sixteen zeros in each of these fonts, and a real fingerprint is the start of a random
            // digest, so it can be sixteen of whichever digit is widest.
            using (var values = new Font(family, size, FontStyle.Bold))
            {
                var fingerprint = AuthorityDescription.LongestFacts(values)
                    .Single(fact => fact.Name == "Fingerprint").Value;

                Assert.That(fingerprint.Length, Is.EqualTo(CertificateDigest.Shorten(new string('0', 64)).Length),
                    "as long as a fingerprint the tab shows");

                var widest = "0123456789abcdef".Max(
                    digit => TextRenderer.MeasureText(new string(digit, fingerprint.Length), values).Width);
                Assert.That(TextRenderer.MeasureText(fingerprint, values).Width, Is.GreaterThanOrEqualTo(widest),
                    "a fingerprint of nothing but one digit is wider than the fingerprint measured in " + family);
            }
        }

        [Test]
        public void The_line_of_how_full_the_store_is_names_the_share_it_compacts_itself_at_and_what_a_full_store_takes()
        {
            // `STORE.md` §643: the line gives the fuller of the two measures in whole percent, the
            // share at which the store compacts itself, and what a full store takes. A full store
            // is frozen and served for reads, so what stops is a write that needs room. If the
            // names have reached the share, the next write compacts first, and the line states that
            // in place of the share. A store full for want of names gets that line too. If the
            // items are the fuller and those a compaction keeps are past the share, the line states
            // that instead.
            var names = new StoreRoom(2000, 2001, 10);
            Assume.That(names.NamesFull, Is.EqualTo(25));
            Assert.That(AuthorityDescription.Fullness(names), Is.EqualTo(
                "The store is 25% full. It compacts itself at 50%; a full store takes no write that needs room."));
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(StoreRoom.Line, StoreRoom.Line + 1, 10)), Is.EqualTo(
                "The store is 50% full; its next write compacts it first."), "at the line");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(StoreRoom.Line - 1, StoreRoom.Line, 10)), Is.EqualTo(
                "The store is 49% full. It compacts itself at 50%; a full store takes no write that needs room."), "just below it");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(100, 101, 3400)), Is.EqualTo(
                "The store is 34% full. It compacts itself at 50%; a full store takes no write that needs room."),
                "the items the fuller, below the share");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(100, 101, 6300)), Is.EqualTo(
                "The store is 63% full in items; compacting leaves it past 50%. A full store takes no write that needs room."));
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(7942, 7943, 10)), Is.EqualTo(
                "The store is 100% full; its next write compacts it first."), "full for want of names, which its next write compacts");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(StoreRoom.Line, StoreRoom.Line + 1, 7000)), Is.EqualTo(
                "The store is 70% full in items; compacting leaves it past 50%. A full store takes no write that needs room."),
                "the items the fuller, with the names past the share");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(StoreRoom.Line + 1000, StoreRoom.Line + 1001, 5500)), Is.EqualTo(
                "The store is 62% full; its next write compacts it first."), "the names the fuller, with the items past the share");

            // If the items past the share hold statements of certificates taken away, a compaction
            // moves those into its ledger, `STORE.md` §611, and the next write of the plugin's own
            // compacts first if that brings the items back under the share. If the items a
            // compaction keeps are past the share too, the line is the one about items past the
            // share. Below the share, the compaction waits for the share as it does for the names.
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(100, 101, 6300, 1400)), Is.EqualTo(
                "The store is 63% full; its next write compacts it first."), "the items the fuller, a compaction moving them under the share");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(100, 101, 6300, 10)), Is.EqualTo(
                "The store is 63% full in items; compacting leaves it past 50%. A full store takes no write that needs room."),
                "the items the fuller, a compaction moving a few and keeping the items past the share");
            Assert.That(AuthorityDescription.Fullness(new StoreRoom(100, 101, 3400, 3000)), Is.EqualTo(
                "The store is 34% full. It compacts itself at 50%; a full store takes no write that needs room."),
                "the items the fuller and statements among them, below the share");
            Assert.That(AuthorityDescription.FullLine(true), Is.EqualTo(
                "The store is full, and takes no write that needs room. Start store again is the way out."));
            Assert.That(AuthorityDescription.FullLine(false), Is.EqualTo(
                "The store is full, and takes no write that needs room. Nothing on this page makes room."));
            Assert.That(AuthorityDescription.Off(GateTab.RecreateButtonText, AuthorityService.Full, false), Is.EqualTo(
                "Recreate authority is off: the store would be left full, and no client pairs then. "
                + "Nothing on this page makes room."));
            Assert.That(AuthorityDescription.HeldBackLine(StoreWords.Stopped), Is.EqualTo("It is not whole. Nothing is served for this database."));
        }

        [Test]
        public void A_missing_reading_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => AuthorityDescription.Of(null, null, null, Now));
        }

        /// <summary>
        /// A reason the store gives, composed for the log in lower case and with no period, as the
        /// page shows it on a line of its own.
        /// </summary>
        private static string AsSentence(string reason)
        {
            Assert.That(reason, Does.Match("^[a-z]").And.Not.EndWith("."), "a reason as the store composes it");
            return char.ToUpperInvariant(reason[0]) + reason.Substring(1) + ".";
        }
    }
}
