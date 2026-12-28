using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using KeePassGate.Acl;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Testing;
using KeePassGate.Ui;
using NUnit.Framework;

namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// Walks the whole operator flow through a real KeePass and screenshots it, so that the
    /// documentation shows what the plugin looks like rather than what it looked like once.
    /// </summary>
    /// <remarks>
    /// **The pictures are a build output that happens to be checked in**, which is the only
    /// arrangement that keeps them true. A screenshot pasted in by hand is correct on the day it is
    /// taken and silently wrong from the next change onwards, and nothing tells the reader which
    /// day that was. Regenerating them is one command, so a change to the tab is a change to the
    /// documentation in the same pass.
    ///
    /// **It is one session in one order**, because that is what the documentation describes: a
    /// database with no authority, an authority created, an invitation handed out, a client asking,
    /// the operator answering, and the client listed afterwards; and last, a copy of the database
    /// that made an authority of its own synchronized back in. Each step is screenshotted where it
    /// happens, so the images cannot show a sequence the plugin does not actually produce.
    ///
    /// **One picture moves**: the whole journey, from a database holding only entries to a client
    /// refused once it is revoked, with PyKeePassGate's real command line on one side and the real
    /// dialogs on the other, put together from a timeline rather than filmed. See
    /// `DocumentationLifecycle.cs` and <see cref="Storyboard"/>.
    ///
    /// The pairing half drives a real client from this process. Nothing else can make the approval
    /// dialog appear, and a dialog mocked up for a screenshot would be a drawing of the plugin
    /// rather than a picture of it.
    ///
    /// Every name in these images is invented. They are published, and what is legible in a
    /// screenshot is published with it.
    ///
    /// **Regenerate at one hundred per cent display scaling.** Nothing here declares itself
    /// aware of anything else, so the rectangle UI automation reports is in real pixels while
    /// the copy off the screen is of a surface Windows has scaled: the two disagree by whatever
    /// the scaling is, and every picture comes out cropped wrong. The failure is loud rather than
    /// quiet, since the first image already shows it. Finding out still costs a run.
    /// </remarks>
    [TestFixture]
    [Category(TestCategories.Live)]
    [Category(TestCategories.Screenshots)]
    [Apartment(ApartmentState.STA)]
    [NonParallelizable]
    public sealed partial class DocumentationScreenshots
    {
        /// <summary>The client's name while it pairs, and therefore in two of the images.</summary>
        private const string ClientName = "agent-invented";

        /// <summary>
        /// The profile the operator approves the client for, which the rules below then grant
        /// access.
        /// </summary>
        private const string Profile = "reader";

        /// <summary>
        /// A second profile the same client is approved for.
        /// </summary>
        /// <remarks>
        /// **Two, because one screenshots the easy half of every surface that lists them.** A
        /// client holding one profile is a clients table that never shows a row growing to fit a
        /// list, an approval dialog with nothing to compare against, and a profiles page whose
        /// counts could all be ones by coincidence. It carries no rule anywhere, so the profiles
        /// page shows a name that costs a client something and grants that client nothing, which
        /// is the case the two counts beside a name exist to tell apart.
        /// </remarks>
        private const string SecondProfile = "ops";

        /// <summary>The second copy of the database, which the last picture merges back in.</summary>
        private const string OtherCopy = "other-copy.kdbx";

        /// <summary>A client whose renewals the operator refused forever, in the standing answers picture.</summary>
        private const string RefusedForeverName = "agent-nightly";

        /// <summary>One refused until a day, whose menu that picture shows open.</summary>
        private const string RefusedUntilName = "agent-backup";

        /// <summary>The client the renewal dialog is photographed asking about.</summary>
        private const string RenewingName = "agent-renewing";

        /// <summary>The copy of the database the pictures of rules made apart are taken over, put back after them.</summary>
        private const string BeforeTheCopies = "before-the-copies.kdbx";

        /// <summary>The copy of the database the pictures of a stopped store are taken over, put back after them.</summary>
        private const string BeforeTheStop = "before-the-stop.kdbx";

        /// <summary>The copy of the database the pictures of the Store page are taken over, put back after them.</summary>
        private const string BeforeTheCompaction = "before-the-compaction.kdbx";

        /// <summary>The copy of the database the pictures of a split store are taken over, put back after them.</summary>
        private const string BeforeTheSplit = "before-the-split.kdbx";

        /// <summary>A copy of the database holding a store from outside besides, which the pictures of a split store merge in.</summary>
        private const string OutsideCopy = "from-outside.kdbx";

        /// <summary>A copy of the database changed apart from it and merged back in before KeePass starts.</summary>
        private const string ApartCopy = "apart-one.kdbx";

        /// <summary>A second such copy.</summary>
        private const string OtherApartCopy = "apart-two.kdbx";

        /// <summary>A group whose rule for the profile three copies of the database changed apart.</summary>
        private const string VersionsGroup = "Releases";

        /// <summary>
        /// The identifier of <see cref="VersionsGroup"/>, written down and patterned as
        /// `ThrowawayKeePass.AutomationUuid` is.
        /// </summary>
        private const string VersionsUuid = "AA000000000000000000000000000003";

        /// <summary>A group whose rule for the profile was taken off while the root granted less than it grants now.</summary>
        private const string LimitGroup = "Deploy";

        /// <summary>The identifier of <see cref="LimitGroup"/>.</summary>
        private const string LimitUuid = "AA000000000000000000000000000004";

        /// <summary>A group whose box two copies of the database set differently.</summary>
        private const string MixedGroup = "Vendors";

        /// <summary>The identifier of <see cref="MixedGroup"/>.</summary>
        private const string MixedUuid = "AA000000000000000000000000000005";

        /// <summary>A group whose rule for the profile stands in a version no new version fits beside.</summary>
        private const string FullGroup = "Reports";

        /// <summary>The identifier of <see cref="FullGroup"/>.</summary>
        private const string FullUuid = "AA000000000000000000000000000006";

        /// <summary>The groups the pictures of rules made apart are of, each with its identifier.</summary>
        private static readonly (string Name, string Uuid)[] RulesMadeApart =
        {
            (VersionsGroup, VersionsUuid), (LimitGroup, LimitUuid), (MixedGroup, MixedUuid), (FullGroup, FullUuid),
        };

        private static readonly TimeSpan DialogTimeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);

        private LiveSession _session;
        private string _directory;

        private NodeRule _ruleOnTheRoot;
        private int _rulesOnEntries;

        private readonly List<string> _written = new List<string>();

        [OneTimeSetUp]
        public void ScreenshotTheWholeFlow()
        {
            _directory = Screenshot.DirectoryOrIgnore();

            // Before the session, for the reason `LiveReferenceClientTests` asks it first: the one
            // step that can take minutes is about the environment, not about anything filmed.
            SettleTheClient();

            _session = LiveSession.Begin();

            // In the formats of English (United States), whatever the account formats in: the
            // documentation is read in English, and a count of thousands written with a period
            // reads there as a decimal. Only for this KeePass's process, `ThrowawayKeePass.FormatAs`.
            _session.KeePass.FormatAs("en-US");

            // The plugin's window shows the port twice, in the address and in its box, and every
            // example in the documentation uses this one. A session given another because this one
            // was taken would publish that instead, and the run would still end green.
            Assert.That(_session.KeePass.Port, Is.EqualTo(ThrowawayKeePass.Documented),
                "something on this machine holds port " + ThrowawayKeePass.Documented +
                ", so the pictures would show another. Free it and take them again.");

            _session.KeePass.FillWithInventedContent();

            // The moving picture starts from here, a database with entries and nothing else, so it
            // is kept as it is now and put back when the picture is taken, last.
            _pristine = _session.KeePass.CopyDatabase(PristineCopy);

            Capture();
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            if (_session != null)
            {
                _session.Dispose();
            }
        }

        [Test]
        public void Every_picture_the_documentation_needs_was_taken()
        {
            Assert.That(_written, Is.EquivalentTo(DocumentationImages.Expected),
                "The set of images written is not the set the documentation refers to.");

            foreach (var name in DocumentationImages.Expected)
            {
                var path = Paths.Join(_directory, DocumentationImages.FileName(name));
                Assert.That(File.Exists(path), Is.True, path + " was not written.");
                Assert.That(new FileInfo(path).Length, Is.GreaterThan(1024),
                    path + " is too small to be a picture of a dialog.");
            }
        }

        private void Capture()
        {
            // **Two sessions over one file, and the authority is why.** The pictures after the
            // first two show a fingerprint and two dates, and a minted authority has different ones
            // every run. A written down authority cannot simply be there from the start either,
            // because the first picture is of a database that has none. So: a session with no
            // authority for those two, then the file is seeded, then a session with it for the
            // rest. The banner reads the same throughout, because it is the same file.
            var driver = KeePassDriver.Start(_session.KeePass);

            // Listening is all there is to wait for here, and it is enough: this database has no
            // authority, so nothing is ever served for it and nothing is asked of it over the wire.
            WaitUntilListening(driver, 0);

            // The plugin's own window first, because it is what an operator opens first: it shows
            // what is loaded and whether anything is listening, before any database is involved.
            var status = driver.OpenStatusWindow();
            Assert.That(status, Is.Not.Null, "the Tools menu opened nothing. " + driver.Diagnostics);

            // On OK rather than where the window puts it. The window opens with the port box
            // focused deliberately, and a focused text box blinks: measured, that is the whole of
            // the difference between two runs of this picture. Parking it on a button leaves the
            // window looking exactly as it does between blinks, which is half of what an operator
            // sees anyway.
            var ok = Uia.ById(status, ControlType.Button, GateTab.StatusOkButtonName);
            Assert.That(ok, Is.Not.Null, "the window has no OK button to rest the focus on.");

            Shoot(status, DocumentationImages.PluginStatus, ok);
            driver.CloseDialog(status);
            Thread.Sleep(500);

            AutomationElement settings = driver.OpenDatabaseSettings();
            driver.SelectGateTab(settings);

            Shoot(settings, DocumentationImages.AuthorityBeforeCreating);

            driver.CloseDialog(settings);
            Thread.Sleep(500);

            // Everything from here is about a database that has an authority, so it gets the one
            // that was written down rather than one made this minute.
            _session.KeePass.Stop();
            Thread.Sleep(1000);
            _session.KeePass.SeedAuthority();

            // And the names the rule is written against, which is what the profiles page lists:
            // records of the plugin's store, so under the store key the authority just started,
            // and after the picture above, of a database holding nothing of the plugin's. The
            // second carries no rule anywhere and is held by the same client, so the page shows
            // the two counts beside a name disagreeing, which is the pair of numbers it exists to
            // tell apart.
            _session.KeePass.NameProfiles(Profile, SecondProfile);

            // The rule the access pages are screenshotted showing, a record of the store as well,
            // so under the same key and after the same picture. Written into the database rather
            // than chosen in the dialog: what the pictures are of is an editor reading a real rule,
            // and driving a dropdown to produce one would screenshot the automation instead.
            _session.KeePass.Grant((Profile, "RLA"));

            driver = KeePassDriver.Start(_session.KeePass);
            WaitUntilServing(driver, 1, 0);

            settings = driver.OpenDatabaseSettings();
            driver.SelectGateTab(settings);
            Shoot(settings, DocumentationImages.AuthorityAfterCreating);
            driver.CloseDialog(settings);
            Thread.Sleep(500);

            // **The admitted client arrives here and not with the authority.** The picture above is
            // captioned as the tab once the authority exists, and the page it is taken from is the
            // one the getting-started walkthrough puts directly under "Press Create authority": a
            // reader who has just pressed it has admitted nobody, so a picture counting one
            // admission record is a picture of somebody else's database. Everything below needs the
            // record, and nothing above it does.
            _session.KeePass.Stop();
            Thread.Sleep(1000);
            _session.KeePass.SeedAdmittedClient();

            driver = KeePassDriver.Start(_session.KeePass);
            WaitUntilServing(driver, 2, 1);

            settings = driver.OpenDatabaseSettings();
            driver.SelectGateTab(settings);
            driver.SelectPage(settings, GateTab.ClientsPageText);
            Assert.That(driver.PressButton(settings, GateTab.InviteButtonText), Is.True, driver.Diagnostics);
            Thread.Sleep(700);
            Shoot(settings, DocumentationImages.ClientsInvitation);

            var token = driver.ValueOf(settings, GateTab.InvitationBoxName);
            Assert.That(token, Is.Not.Null.And.Not.Empty, "the tab handed out no invitation");

            ApproveAClient(driver, token);

            // Away and back, because the page reads the database when it comes forward and the
            // counts on it are taken then. Selecting the page it is already on would change
            // nothing. The client in the list is the seeded one: the pairing above is refused, so
            // it writes no record.
            driver.SelectGateTab(settings);
            driver.SelectPage(settings, GateTab.AuthorityPageText);
            Thread.Sleep(400);
            driver.SelectPage(settings, GateTab.ClientsPageText);
            Thread.Sleep(900);
            Shoot(settings, DocumentationImages.ClientsAdmitted);

            // The profiles page last, and after the pairing rather than before it, because the two
            // counts beside a name are the whole of what that page has to show and both of them
            // are zero until a client holds something. Coming to the page is what recounts them:
            // the tab reads the database again whenever one of its pages comes forward.
            driver.SelectPage(settings, GateTab.ProfilesPageText);
            Thread.Sleep(900);
            Shoot(settings, DocumentationImages.Profiles);

            driver.CloseDialog(settings);
            Thread.Sleep(700);

            var group = driver.OpenGroupDialog();
            SelectAccessTab(group);

            // Let the page finish drawing. A tab that has just come forward reports its bounds
            // before it has painted, and what a camera gets then is a black rectangle.
            Thread.Sleep(700);
            Shoot(group, DocumentationImages.GroupAccess, Seal(group));
            driver.CloseDialog(group);
            Thread.Sleep(700);

            var entry = driver.OpenEntryDialog();
            SelectAccessTab(entry);

            // The same wait, for the same reason, and this tab needs it more than the one above:
            // it lists what the group grants as well as what the entry does, so there is more to
            // paint before the bounds it reports mean anything.
            Thread.Sleep(700);
            Shoot(entry, DocumentationImages.EntryAccess, Seal(entry));
            driver.CloseDialog(entry);

            driver.ShutDown();

            var read = _session.KeePass.ReadRules();
            _ruleOnTheRoot = read.Rules.At(read.Root);
            _rulesOnEntries = _session.KeePass.ReadEntries()
                .Count(stored => read.Rules.At(Hex.Of(stored.Uuid.UuidBytes)).Profiles.Count > 0);

            Assert.That(_ruleOnTheRoot.Profiles, Does.Contain(Profile),
                "the rule the pictures are of is not in the database they were taken from");

            ShowRulesMadeApart();

            ShowAStoppedStore();

            ShowTheStorePage();

            ShowStandingAnswers();

            AskToRenew();

            ShowTheStoreChooser();

            ShowTheAuthorityChooser();

            // The moving picture last, because it starts from the database as it was before any
            // of this, which it puts back, and ends with a client paired and revoked in it.
            FilmTheLifecycle();
        }

        /// <summary>
        /// The KPG tab of groups whose rules copies of the database changed apart: a rule in
        /// several versions, a limit under the inherited rule it cuts, and the box in its third
        /// mark; then the message after an OK that left a change out.
        /// </summary>
        /// <remarks>
        /// **Groups of their own, in a database put back afterwards.** The pictures before these
        /// and after them are of the database as the walkthrough leaves it: the profiles page
        /// counts rules, so the groups are made after its picture, and the file is copied before
        /// they are made and put back once KeePass has gone.
        ///
        /// **Made apart in copies and merged before KeePass starts**, as a synchronize merges
        /// them, for the reason the rule on the root is written into the file: the pictures are of
        /// the tab reading what copies of a database leave, and nothing written underneath a
        /// running KeePass is seen.
        ///
        /// **Read through UI automation before each shutter**, so that a picture shows the rows
        /// the page describes rather than whatever the seed happened to leave.
        /// </remarks>
        private void ShowRulesMadeApart()
        {
            var keePass = _session.KeePass;
            var before = keePass.CopyDatabase(BeforeTheCopies);
            SeedRulesMadeApart(keePass);

            var log = keePass.ReadPluginLog();
            var driver = KeePassDriver.Start(keePass);
            WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

            var versions = RuleTab.OfGroup(driver, VersionsGroup);
            Assert.That(Rows(versions), Is.EquivalentTo(new[]
            {
                Row(Profile, ".R...LA.", GrantTab.RemovedWord),
                Row(Profile, ".R...L..", GrantTab.UnmergedWord),
                Row(Profile, "CR...L..", GrantTab.UnmergedWord),
            }), "the rule in several versions");
            Shoot(versions.Dialog, DocumentationImages.RuleVersions, Seal(versions.Dialog));
            driver.CloseDialog(versions.Dialog);

            var limit = RuleTab.OfGroup(driver, LimitGroup);
            Assert.That(Rows(limit), Is.EquivalentTo(new[]
            {
                Row(Profile, ".R...LA.", GrantTab.InheritedWord),
                Row(Profile, ".R...L..", GrantTab.AtMostWord),
            }), "the limit under the inherited rule");
            Shoot(limit.Dialog, DocumentationImages.RuleLimit, Seal(limit.Dialog));
            driver.CloseDialog(limit.Dialog);

            var mixed = RuleTab.OfGroup(driver, MixedGroup);
            Assert.That(Rows(mixed), Is.EquivalentTo(new[]
            {
                Row(SecondProfile, ".R...L..", string.Empty),
                Row(Profile, ".R...LA.", GrantTab.RefusedWord),
            }), "the rows under the box in its third mark");
            var box = Seal(mixed.Dialog);
            Assert.That(((TogglePattern)box.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState,
                Is.EqualTo(ToggleState.Indeterminate), "the box in its third mark");
            Shoot(mixed.Dialog, DocumentationImages.RuleBoxMixed, box);
            driver.CloseDialog(mixed.Dialog);

            ShowAChangeNotKept(driver);

            // Saved, since the OK wrote the change it kept, and KeePass asks before it exits over
            // changes nobody saved; and then put back, as the remarks above have it.
            Assert.That(LiveRules.Marked(LiveRules.Save(driver)), Is.False, "the save after the OK that left a change out");
            Assert.That(driver.ShutDown(), Is.True, "KeePass did not exit cleanly after the pictures of rules made apart");
            keePass.RestoreDatabase(before);
        }

        /// <summary>
        /// The rule of each profile changed on the tab of the group whose rule for the profile no
        /// new version fits beside, the dialog's OK, and the message raised once the dialog has
        /// closed: screenshotted, and closed with its OK.
        /// </summary>
        private void ShowAChangeNotKept(KeePassDriver driver)
        {
            var full = RuleTab.OfGroup(driver, FullGroup);
            full.SetRule(full.Line("the second profile's rule", line => line.Profile == SecondProfile), "U", ".RU..L..");
            full.SetRule(full.Line("the profile's rule", line => line.Profile == Profile), "U", ".RU.....");
            Assert.That(LiveRules.Accept(driver, full.Dialog), Is.True, "the group dialog did not close at its OK");

            var message = driver.WaitForWindow(GrantTab.NotKeptTitle, LiveRules.WindowTimeout);
            Assert.That(message, Is.Not.Null, "no message after the OK. " + driver.Diagnostics);
            var text = Uia.Descendant(message, ControlType.Text, shown => shown.Length > 0);
            Assert.That(
                text == null ? Uia.Inventory(message) : Uia.Name(text).Replace("\r\n", "\n"),
                Is.EqualTo(string.Join("\n", GrantTab.NotAllKept, GrantTab.NoRoom, GrantTab.ShownAsKept)),
                "the message");

            Shoot(message, DocumentationImages.RuleNotKept);

            var window = LiveRules.HandleOf(message);
            Assert.That(driver.PressButton(message, "OK") && LiveRules.Gone(window, LiveRules.WindowTimeout), Is.True,
                "the message did not close at its OK");
        }

        /// <summary>
        /// The groups the pictures of rules made apart are of, and their rules: some written into
        /// the file, some made in copies of it and merged as a synchronize merges them, and a
        /// version no new version fits beside; held to what each picture shows.
        /// </summary>
        /// <remarks>
        /// The root's rule grants the profile `.R...LA.`, so that is what arrives at each group
        /// and what a version taking the rule off records. The limit records less, `.R...L..`, as
        /// a rule taken off before the root's rule was widened to what it grants now records.
        /// </remarks>
        private static void SeedRulesMadeApart(ThrowawayKeePass keePass)
        {
            keePass.ChangeTheStore(database =>
            {
                foreach (var (name, uuid) in RulesMadeApart)
                {
                    LiveRules.AddGroup(database.RootGroup, name, uuid);
                }

                var store = DatabaseAuthority.Store(database);
                StoreSeeds.TakeOff(store, LiveRules.Node(LimitUuid), Profile, "RL");
                StoreSeeds.Rule(store, LiveRules.Node(MixedUuid), (SecondProfile, "RL"));
                StoreSeeds.Rule(store, LiveRules.Node(FullUuid), (SecondProfile, "RL"));
            });

            // This copy and two more, each changing the profile's rule at a group: a version
            // granting, a wider version and a version taking the rule off. And the box at another
            // group, ticked in this copy, and ticked and cleared again in the first of the others.
            var one = keePass.CopyDatabase(ApartCopy);
            var two = keePass.CopyDatabase(OtherApartCopy);
            keePass.ChangeTheStore(database =>
            {
                var store = DatabaseAuthority.Store(database);
                StoreSeeds.Rule(store, LiveRules.Node(VersionsUuid), (Profile, "RL"));
                StoreSeeds.Seal(store, LiveRules.Node(MixedUuid));
            });
            LiveRules.ChangeACopy(one, database =>
            {
                var store = DatabaseAuthority.Store(database);
                StoreSeeds.Rule(store, LiveRules.Node(VersionsUuid), (Profile, "CRL"));
                StoreSeeds.Seal(store, LiveRules.Node(MixedUuid));
                StoreSeeds.Unseal(store, LiveRules.Node(MixedUuid), (Profile, "RLA"));
            });
            LiveRules.ChangeACopy(two, database => StoreSeeds.TakeOff(DatabaseAuthority.Store(database), LiveRules.Node(VersionsUuid), Profile, "RLA"));
            keePass.MergeIntoDatabase(one);
            keePass.MergeIntoDatabase(two);

            keePass.ChangeTheStore(database => LiveRules.Crowded(database, LiveRules.Node(FullUuid), Profile, "row:R"));

            var seeded = keePass.ReadRules().Rules;
            Assert.That(LiveRules.Versions(seeded, LiveRules.Node(VersionsUuid), Profile),
                Is.EqualTo("Grants .R...L.., TakenOff .R...LA., Grants CR...L.."), "seeded at " + VersionsGroup);
            Assert.That(LiveRules.Versions(seeded, LiveRules.Node(LimitUuid), Profile), Is.EqualTo("TakenOff .R...L.."), "seeded at " + LimitGroup);
            Assert.That(seeded.At(LiveRules.Node(MixedUuid)).Switch.Mixed, Is.True, "seeded at " + MixedGroup);
            Assert.That(LiveRules.Versions(seeded, LiveRules.Node(FullUuid), Profile), Is.EqualTo("Grants .R......"), "seeded at " + FullGroup);
        }

        /// <summary>Every line of the table but the empty line, as its profile, its mask and its state.</summary>
        private static IReadOnlyList<string> Rows(RuleTab tab)
        {
            return tab.Lines().Where(line => !line.Empty).Select(line => Row(line.Profile, line.Mask, line.State)).ToList();
        }

        /// <summary>A line of the table as <see cref="Rows"/> gives it.</summary>
        private static string Row(string profile, string mask, string state)
        {
            return profile + " | " + mask + " | " + state;
        }

        /// <summary>
        /// The Certificate Authority page over a stopped store, offering Seal store again, and the
        /// dialog its press opens: screenshotted, and both canceled.
        /// </summary>
        /// <remarks>
        /// **A KeePass of its own, over a database put back afterwards**, as the pictures of rules
        /// made apart are: every picture after these is of the store whole.
        ///
        /// **Stopped in the file before KeePass starts**, as `LiveSealTests` stops it, for the
        /// reason the rules made apart are merged there: nothing written underneath a running
        /// KeePass is seen. The summary entry and every version of a rule are deleted, each with a
        /// deletion record, as KeePass's own delete and an emptied recycle bin leave them, so the
        /// page states that no summary entry is in force and the dialog lists the summary entry
        /// deleted last beside the rules it lost.
        ///
        /// **Canceled rather than sealed**, because the pictures are of the question, and the
        /// database is put back either way.
        /// </remarks>
        private void ShowAStoppedStore()
        {
            var keePass = _session.KeePass;
            var before = keePass.CopyDatabase(BeforeTheStop);
            keePass.ChangeTheStore(database =>
            {
                var kind = KeePassGate.Store.StoreFormat.KindField;
                var deleted = database.RootGroup.GetEntries(true)
                    .Where(found => found.Strings.ReadSafe(kind) == KeePassGate.Store.StoreKinds.Head
                                    || found.Strings.ReadSafe(kind) == KeePassGate.Store.StoreKinds.Version)
                    .ToList();
                Assert.That(deleted.Count(found => found.Strings.ReadSafe(kind) == KeePassGate.Store.StoreKinds.Head), Is.EqualTo(1),
                    "a whole store holds a single summary entry");
                foreach (var entry in deleted)
                {
                    entry.ParentGroup.Entries.Remove(entry);
                    database.DeletedObjects.Add(new KeePassLib.PwDeletedObject(entry.Uuid, DateTime.UtcNow));
                }
            });

            var log = keePass.ReadPluginLog();
            var driver = KeePassDriver.Start(keePass);
            WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

            var settings = driver.OpenDatabaseSettings();
            Assert.That(settings, Is.Not.Null, "The database settings dialog never opened. " + driver.Diagnostics);
            driver.SelectGateTab(settings);
            Assert.That(driver.SelectPage(settings, GateTab.AuthorityPageText), Is.Not.Null, driver.Diagnostics);
            Assert.That(
                driver.TextMatching(settings, System.Text.RegularExpressions.Regex.Escape(AuthorityDescription.SealLine)),
                Is.Not.Null,
                "the page offers no seal. " + driver.Diagnostics);

            Shoot(settings, DocumentationImages.StoreStopped);

            Assert.That(LiveSealTests.Press(settings, GateTab.SealButtonText), Is.True, driver.Diagnostics);
            var sealDialog = driver.WaitForWindowById(GateTab.SealFormName, DialogTimeout);
            Assert.That(sealDialog, Is.Not.Null, "No dialog appeared after Seal store again. " + driver.Diagnostics);

            Shoot(sealDialog, DocumentationImages.SealAgain);

            Assert.That(driver.PressButton(sealDialog, GateTab.SealCancelButtonText), Is.True, driver.Diagnostics);
            Assert.That(driver.WaitForWindowToClose(GateTab.SealFormName, DialogTimeout), Is.True,
                "The seal's dialog was still open after Cancel. " + driver.Diagnostics);
            driver.CloseDialog(settings);
            Assert.That(driver.ShutDown(), Is.True, "KeePass did not exit cleanly after the pictures of a stopped store");
            keePass.RestoreDatabase(before);
        }

        /// <summary>
        /// The Store page over a store past half its room, offering Compact store, and the dialog
        /// its press opens: screenshotted, and both canceled.
        /// </summary>
        /// <remarks>
        /// **A KeePass of its own, over a database put back afterwards**, as the pictures of a
        /// stopped store are, and seeded past half its room in the file before KeePass starts, as
        /// `LiveCompactTests` seeds it: the summary entry names thousands of summary entries
        /// replaced, each with a deletion record. **Canceled rather than compacted**, because the
        /// pictures are of the question, and the database is put back either way.
        /// </remarks>
        private void ShowTheStorePage()
        {
            var keePass = _session.KeePass;
            var before = keePass.CopyDatabase(BeforeTheCompaction);
            keePass.ChangeTheStore(database =>
            {
                LiveCompactTests.PastHalf(database, LiveCompactTests.Seeded);
                PassedOver(database);

                // Fewer history items than KeePass's own default, for the line that states it.
                database.HistoryMaxItems = PictureHistoryLimit;
            });

            var log = keePass.ReadPluginLog();
            var driver = KeePassDriver.Start(keePass);
            WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

            var settings = driver.OpenDatabaseSettings();
            Assert.That(settings, Is.Not.Null, "The database settings dialog never opened. " + driver.Diagnostics);
            driver.SelectGateTab(settings);
            Assert.That(driver.SelectPage(settings, GateTab.StorePageText), Is.Not.Null, driver.Diagnostics);
            Assert.That(driver.TextStartingWith(settings, AuthorityDescription.Fullness(new KeePassGate.Store.StoreRoom(LiveCompactTests.Seeded + 1, 2, 1))), Is.Not.Null, "the store is not past its share. " + driver.Diagnostics);
            Assert.That(LiveCompactTests.CompactOffered(settings), Is.True, "the page offers no compaction. " + driver.Diagnostics);
            Assert.That(driver.TextMatching(settings, "^" + System.Text.RegularExpressions.Regex.Escape(StorePanel.PassedOverName) + "$"), Is.Not.Null,
                "the page counts no entry passed over. " + driver.Diagnostics);
            Assert.That(driver.TextMatching(settings, "^" + System.Text.RegularExpressions.Regex.Escape(StorePanel.HistoryLine(PictureHistoryLimit)) + "$"), Is.Not.Null,
                "the page states no history limit. " + driver.Diagnostics);

            // Let the page finish drawing, as the pages before it are given.
            Thread.Sleep(700);
            Shoot(settings, DocumentationImages.StorePage);

            Assert.That(LiveSealTests.Press(settings, GateTab.CompactButtonText), Is.True, driver.Diagnostics);
            var compactDialog = driver.WaitForWindowById(GateTab.CompactFormName, DialogTimeout);
            Assert.That(compactDialog, Is.Not.Null, "No dialog appeared after Compact store. " + driver.Diagnostics);

            Shoot(compactDialog, DocumentationImages.CompactStore);

            Assert.That(driver.PressButton(compactDialog, GateTab.CompactCancelButtonText), Is.True, driver.Diagnostics);
            Assert.That(driver.WaitForWindowToClose(GateTab.CompactFormName, DialogTimeout), Is.True,
                "The compaction's dialog was still open after Cancel. " + driver.Diagnostics);
            driver.CloseDialog(settings);
            Assert.That(driver.ShutDown(), Is.True, "KeePass did not exit cleanly after the pictures of the Store page");
            keePass.RestoreDatabase(before);
        }

        /// <summary>
        /// The history limit of the database the Store page is taken over: fewer items than
        /// KeePass's own default, so that the picture shows the line stating it, `STORE.md` §636.
        /// </summary>
        private const int PictureHistoryLimit = 5;

        /// <summary>
        /// An entry passed over, for the Store page's row of them, `STORE.md` §636: an invented
        /// note in an invented group, carrying a string of the store's as an entry an import brought
        /// in from somewhere else can, and no record of any store.
        /// </summary>
        private static void PassedOver(KeePassLib.PwDatabase database)
        {
            var group = new KeePassLib.PwGroup(true, true, "Imported", KeePassLib.PwIcon.Folder);
            database.RootGroup.AddGroup(group, true);
            var entry = new KeePassLib.PwEntry(true, true);
            entry.Strings.Set(KeePassLib.PwDefs.TitleField, new KeePassLib.Security.ProtectedString(false, "Imported note"));
            entry.Strings.Set(KeePassGate.Store.StoreFormat.KindField, new KeePassLib.Security.ProtectedString(false, "note"));
            group.AddEntry(entry, true);
        }

        /// <summary>
        /// The clients page with two more clients whose renewals the operator refused, one forever
        /// and one until a day, screenshotted with the second one's menu open, and then the
        /// Assignments page over the same clients.
        /// </summary>
        /// <remarks>
        /// **Admitted and refused in the file, at moments that do not move**, before this KeePass
        /// starts, for the reason the seeded client is: the rows show both dates, and a client
        /// paired or refused this minute would put this minute in the picture. Both moments come
        /// after the seeded client's, since the authority they are issued by is no older than that
        /// and refuses to issue a certificate that starts before it does. The day refused until is
        /// the day before their certificates end, which is as far as the dialog lets an operator
        /// choose, and it is named in this computer's zone as the dialog names it.
        ///
        /// **Two of them**, so that the picture shows a name in red as well as a menu: the row the
        /// menu is opened on becomes the selected one, and a selected row keeps the grid's colors.
        ///
        /// **Opened with the right button and the pointer parked clear again**, as the Refuse menu
        /// is for its picture, so that nothing on the menu is highlighted and no tooltip is up.
        /// </remarks>
        private void ShowStandingAnswers()
        {
            var keePass = _session.KeePass;

            var forever = keePass.AdmitAsOf(
                RefusedForeverName, new DateTimeOffset(2026, 8, 22, 8, 50, 0, TimeSpan.Zero), Profile);
            var until = keePass.AdmitAsOf(
                RefusedUntilName, new DateTimeOffset(2026, 8, 22, 8, 40, 0, TimeSpan.Zero), Profile, SecondProfile);
            keePass.RefuseRenewal(forever, RenewalRefusal.Forever());
            keePass.RefuseRenewal(
                until,
                RenewalRefusal.Until(new DateTimeOffset(new DateTime(2027, 8, 21, 0, 0, 0, DateTimeKind.Local))));

            var log = keePass.ReadPluginLog();
            var driver = KeePassDriver.Start(keePass);
            WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

            var settings = driver.OpenDatabaseSettings();
            driver.SelectGateTab(settings);
            driver.SelectPage(settings, GateTab.ClientsPageText);
            Thread.Sleep(900);

            Shoot(settings, DocumentationImages.ClientsStandingAnswers, null, new ClientMenuOpen(driver, settings, RefusedUntilName));

            Keyboard.SendEscape();

            // The clients of the picture before and the profiles they hold, grouped by client,
            // which is how the page opens.
            driver.SelectPage(settings, GateTab.AssignmentsPageText);
            Thread.Sleep(900);
            Shoot(settings, DocumentationImages.Assignments);

            driver.CloseDialog(settings);
            Assert.That(driver.ShutDown(), Is.True, "KeePass did not exit cleanly after the standing answers picture");
        }

        /// <summary>
        /// An admitted client asking for a new certificate, and the dialog that raises:
        /// screenshotted with the Refuse button's menu open, and then refused once from that menu,
        /// which keeps nothing.
        /// </summary>
        /// <remarks>
        /// **A client of its own, admitted after every picture of the clients page**, because the
        /// seeded one is a certificate without its key and a renewal is asked with the key. Issued
        /// now, so when it was admitted and when its certificate ends are this minute's, which
        /// `Redacted` covers rather than anything settling them.
        ///
        /// **It asks for thirty days**, so the picture shows a lifetime asked for, as the pairing
        /// one does.
        ///
        /// **The menu is open in the picture**, because what refusing can mean is the point of it,
        /// and the menu opens upward over the dialog, inside the rectangle the picture is of. See
        /// <see cref="RefuseMenuOpen"/> for when it is opened.
        /// </remarks>
        private void AskToRenew()
        {
            var keePass = _session.KeePass;

            using (var renewing = keePass.IssueClientCertificate(RenewingName))
            {
                keePass.Admit(renewing, Profile);

                var log = keePass.ReadPluginLog();
                var driver = KeePassDriver.Start(keePass);
                WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

                // The name before the thread and everything the thread throws kept, as the
                // renewal fixture does: an exception escaping a bare thread ends the test host with
                // KeePass left behind showing the dialog.
                var gateName = keePass.NewGateName();
                LiveReply reply = null;
                Exception failed = null;
                var asking = new Thread(() =>
                {
                    failed = Thrown.By(() =>
                    {
                        reply = LiveGateClient.Send(
                            keePass.Port,
                            gateName,
                            renewing,
                            "POST",
                            KeePassGate.Pairing.RenewalHandler.Path,
                            "{\"lifetime\":\"P30D\"}",
                            LiveGateClient.OnTheOperator);
                    });
                }) { IsBackground = true };
                asking.Start();

                var renewal = driver.WaitForWindow("asking to renew", DialogTimeout);
                Assert.That(renewal, Is.Not.Null, "The renewal dialog never appeared. " + driver.Diagnostics);

                // Twenty seconds in rather than the pairing picture's fifteen, because opening the
                // menu inside the wait for the shutter costs a second and more of its own.
                var second = (int)new PairingOptions().ApprovalTimeout.TotalSeconds - 20;
                Shoot(
                    renewal,
                    DocumentationImages.RenewalApproval,
                    null,
                    new RefuseMenuOpen(
                        driver,
                        renewal,
                        new Countdown(renewal, second, GateTab.RenewalCountdownName, GateTab.RenewalCountdownFormat)));

                // Refused once from the menu that is still open, which is the gesture the picture
                // invites and the one that keeps nothing.
                var menu = driver.WaitForWindowById(GateTab.RefuseMenuName, TimeSpan.FromSeconds(5));
                Assert.That(menu, Is.Not.Null, "the menu closed after the picture. " + driver.Diagnostics);

                var once = Uia.Descendant(menu, ControlType.MenuItem, name => name == GateTab.RefuseOnceText);
                Assert.That(once, Is.Not.Null, "the menu offers no '" + GateTab.RefuseOnceText + "': " + Uia.Inventory(menu));
                Mouse.Click(once);

                Assert.That(asking.Join(TimeSpan.FromSeconds(60)), Is.True,
                    "the client was still waiting after the operator answered");
                Assert.That(failed, Is.Null, "the renewal failed: " + failed);
                Assert.That(reply.Status, Is.EqualTo(403),
                    "the press on Refuse once is what answered it: " + (reply.Failure ?? reply.Body));

                Assert.That(driver.ShutDown(), Is.True, "KeePass did not exit cleanly after the renewal picture");
            }
        }

        /// <summary>
        /// A copy of this database holding a store from outside besides, merged by a real
        /// synchronize, and the dialog that raises, `STORE.md` §649: screenshotted with the store
        /// from outside selected, and canceled; then the Certificate Authority page over the store
        /// left split, screenshotted, and the settings dialog closed.
        /// </summary>
        /// <remarks>
        /// **A KeePass of its own, over a database put back afterwards**, as the pictures of a
        /// stopped store are, and before the authority chooser's, which ends the database every
        /// picture describes.
        ///
        /// **The store from outside is composed, under a key and with records that do not move**:
        /// a retirement holding a key of its own and naming no authority of the database, a rule
        /// version for a node the database does not hold and a summary entry restating both, as a
        /// file from outside brings them (`measured-kept-store` K6). Its identifiers follow from
        /// its key and its content, so the row reads the same at every regeneration.
        ///
        /// **The store from outside is selected before the shutter**, rather than the database's
        /// own: its row and the box below show what tells a file from outside apart, no authority,
        /// no client and no name, and the client list below stays empty, where the database's own
        /// store would list the client paired earlier in the walkthrough, at a moment that moves.
        ///
        /// **Canceled rather than answered**, because the pictures are of the question and of the
        /// page while it stands, and the database is put back either way.
        /// </remarks>
        private void ShowTheStoreChooser()
        {
            var keePass = _session.KeePass;
            var before = keePass.CopyDatabase(BeforeTheSplit);
            var outside = keePass.CopyDatabase(OutsideCopy);
            var foreign = KeePassGate.Testing.StoreComposer.Key("a file from outside");
            keePass.ChangeTheStore(outside, database => FromOutside(database, foreign));

            var log = keePass.ReadPluginLog();
            var driver = KeePassDriver.Start(keePass);
            WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

            driver.Synchronize(outside);

            var chooser = driver.WaitForWindowById(GateTab.StoreChooserFormName, DialogTimeout);
            Assert.That(chooser, Is.Not.Null, "The synchronize raised no store chooser. " + driver.Diagnostics);

            driver.SelectStore(chooser, KeePassGate.Testing.StoreComposer.KeyName(foreign).Substring(0, 8));
            // By its identifier alone, for the reason the authority chooser's picture gives.
            Shoot(
                chooser,
                DocumentationImages.StoreChooser,
                Uia.ById(chooser, GateTab.StoreChooserListName));

            Assert.That(driver.PressButton(chooser, GateTab.ChooserCancelButtonText), Is.True, driver.Diagnostics);
            Assert.That(driver.WaitForWindowToClose(GateTab.StoreChooserFormName, DialogTimeout), Is.True,
                "The store chooser was still open after Cancel. " + driver.Diagnostics);

            var settings = driver.OpenDatabaseSettings();
            Assert.That(settings, Is.Not.Null, "The database settings dialog never opened. " + driver.Diagnostics);
            driver.SelectGateTab(settings);
            Assert.That(driver.SelectPage(settings, GateTab.AuthorityPageText), Is.Not.Null, driver.Diagnostics);

            // Let the page finish drawing, as the pages before it are given.
            Thread.Sleep(700);
            Shoot(settings, DocumentationImages.StoreSplit);

            driver.CloseDialog(settings);
            Assert.That(driver.ShutDown(), Is.True, "KeePass did not exit cleanly after the pictures of a split store");
            keePass.RestoreDatabase(before);
            File.Delete(outside);
        }

        /// <summary>
        /// A store from outside put into a copy of the database, under this key: a retirement
        /// holding the key and naming no authority of the database, a rule version for a node the
        /// database does not hold, and a summary entry restating both.
        /// </summary>
        private static void FromOutside(KeePassLib.PwDatabase database, byte[] key)
        {
            var retired = new string('9', 64);
            var node = new string('b', 32);
            var row = KeePassGate.Testing.StoreComposer.RowObject(node, Profile);
            var version = KeePassGate.Testing.StoreComposer.RuleVersion(key, row, "row:RU");
            var records = new[]
            {
                KeePassGate.Testing.StoreComposer.Record(
                    key,
                    "retired",
                    "authority:" + retired,
                    KeePassGate.Testing.StoreComposer.Content(("authority", retired), ("storeKey", KeePassGate.Testing.StoreComposer.HexOf(key)))),
                version,
                KeePassGate.Testing.StoreComposer.Record(
                    key,
                    "head",
                    "store",
                    KeePassGate.Testing.StoreComposer.Content(("after", string.Empty), ("height", "1")),
                    1,
                    new[]
                    {
                        KeePassGate.Testing.StoreComposer.Item(("format", KeePassGate.Store.StoreFormat.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("kind", "format"), ("plugin", "0.3.0")),
                        KeePassGate.Testing.StoreComposer.Item(("authority", retired), ("kind", "retired")),
                        KeePassGate.Testing.StoreComposer.Item(("after", string.Empty), ("doc", "row:RU"), ("id", version.Hex), ("kind", "version"), ("object", row)),
                    }),
            };

            foreach (var record in records)
            {
                database.RootGroup.AddEntry(KeePassGate.Host.Tests.StoreEntries.Of(record), true);
            }
        }

        /// <summary>
        /// Two copies of this database that each replaced the authority they shared, merged by a
        /// real synchronize, and the dialog that raises: screenshotted with this copy's authority
        /// selected, and then canceled.
        /// </summary>
        /// <remarks>
        /// **Last, because it ends the database every picture before it describes.** A recreate
        /// retires the authority and takes every client with it, so nothing earlier in the
        /// walkthrough could be photographed after this.
        ///
        /// **Both authorities, their clients and the one request the audit remembers are written
        /// down**, in `SeededCopies`, for the reasons `SeededAuthority` and its client are: the
        /// dialog shows two fingerprints, when each authority was made and until when it and its
        /// host certificate hold, and for the selected one when each client was admitted and when
        /// it last made a request. Minted, paired or asked for, every one of those would differ on
        /// every run.
        ///
        /// **Merged by the menu, not written merged.** The file could have been given both
        /// authorities before KeePass opened it, and the dialog would have come up at the open. The
        /// page describes two copies synchronized, so that is what is photographed.
        ///
        /// **This copy's authority is selected before the shutter**, since the dialog opens with
        /// none selected, and because it is the one with two clients: one the audit remembers and
        /// one it does not, which are the two things its last column shows. The focus is left on
        /// the list of authorities, where it rests when the dialog opens, rather than on the box of
        /// the full fingerprint below it, where a caret would blink.
        ///
        /// **Canceled rather than answered**, because the picture is of the question and nothing
        /// after it needs an answer.
        /// </remarks>
        private void ShowTheAuthorityChooser()
        {
            var keePass = _session.KeePass;
            var other = keePass.CopyDatabase(OtherCopy);

            var ours = keePass.SeedRecreatedAuthority(
                keePass.DatabasePath,
                SeededCopies.ThisCopyAuthority,
                SeededCopies.ThisCopyHost,
                SeededCopies.ThisCopySniKey);
            keePass.SeedRecreatedAuthority(
                other,
                SeededCopies.OtherCopyAuthority,
                SeededCopies.OtherCopyHost,
                SeededCopies.OtherCopySniKey);

            keePass.SeedAdmittedClient(keePass.DatabasePath, SeededCopies.Agent());
            keePass.SeedAdmittedClient(keePass.DatabasePath, SeededCopies.Backup());
            keePass.SeedAdmittedClient(other, SeededCopies.OtherAgent());

            keePass.SeedLastRequest(SeededCopies.Agent(), ours, SeededCopies.AgentLastRequest);

            // Counted before this KeePass starts rather than written down, because how often an
            // earlier session logged the line is that session's business.
            var log = keePass.ReadPluginLog();
            var driver = KeePassDriver.Start(keePass);
            WaitUntilServing(driver, Occurrences(log, ListeningLine), Occurrences(log, ServingLine));

            driver.Synchronize(other);

            var chooser = driver.WaitForWindowById(GateTab.ChooserFormName, DialogTimeout);
            Assert.That(chooser, Is.Not.Null, "The synchronize raised no chooser. " + driver.Diagnostics);

            driver.SelectAuthority(chooser, CertificateDigest.Shorten(ours));
            // By its identifier alone, for the reason `KeePassDriver.SelectAuthority` gives: the list
            // is a `DataGrid` to UI automation, and a `List` lookup would park the focus nowhere.
            Shoot(
                chooser,
                DocumentationImages.AuthorityChooser,
                Uia.ById(chooser, GateTab.ChooserAuthorityListName));

            Assert.That(driver.PressButton(chooser, GateTab.ChooserCancelButtonText), Is.True, driver.Diagnostics);
            driver.ShutDown();
        }

        [Test]
        public void The_entry_picture_shows_an_inherited_rule_rather_than_its_own()
        {
            // The entry page is worth showing because it shows a rule made on the group above, seen
            // from an entry that does not carry one. If the rule had landed on the entry the
            // picture would teach the reader the opposite of how this works.
            Assert.That(_ruleOnTheRoot.Profiles, Is.Not.Empty,
                "the rule the pictures were taken of is not on the group");
            Assert.That(_rulesOnEntries, Is.Zero,
                "an entry carries a rule of its own, so the picture is not of an inherited one");
        }

        /// <summary>
        /// Runs a real pairing, screenshots the dialog KeePass raises, and refuses it.
        /// </summary>
        /// <remarks>
        /// KeePass's own dialog rather than one built here, which costs a wait and is worth it: a
        /// dialog constructed in the test host is drawn by a process nobody runs, and a picture of
        /// one would go on looking right through a layout change that only KeePass would show.
        ///
        /// The countdown is what made that hard, and <see cref="Countdown"/> is the answer.
        /// </remarks>
        private void ApproveAClient(KeePassDriver driver, string token)
        {
            // Asking for thirty days, so the picture shows a lifetime asked for, marked among the
            // presets, rather than the year a client that asks for nothing is offered.
            var client = new PairingClient(_session.KeePass.Port, token) { Lifetime = "P30D" };
            Assert.That(client.Hello().ServerProved, Is.True, "the gate did not prove itself");

            var asking = new Thread(
                () => client.Request(ClientName, new[] { Profile, SecondProfile })) { IsBackground = true };
            asking.Start();

            var approval = driver.WaitForWindow("asking to pair", DialogTimeout);
            Assert.That(approval, Is.Not.Null, "The approval dialog never appeared. " + driver.Diagnostics);

            // Fifteen seconds in. Everything between the dialog appearing and the shutter has to
            // fit before that second: finding the countdown, bringing the dialog forward, letting
            // it settle, steadying its text and putting the backdrop behind it. Measured on
            // 2026-12-12 at six to eight seconds, which a margin of five no longer covered. The
            // number in the picture is a real one and it is the same number every run, because
            // the wait is for the tick into that second rather than for the value: see
            // `Countdown`. Read off the options the plugin itself uses, so the total is not a
            // number written down in two places.
            var second = (int)new PairingOptions().ApprovalTimeout.TotalSeconds - 15;
            Shoot(approval, DocumentationImages.PairingApproval, null, new Countdown(approval, second));

            // Refused, not approved. The dialog is what this picture is of; the client in the list
            // below comes from the seed, and approving as well would put two in a list the
            // documentation describes as holding one.
            Assert.That(driver.PressButton(approval, GateTab.RefuseButtonName), Is.True, driver.Diagnostics);
            Assert.That(asking.Join(TimeSpan.FromSeconds(60)), Is.True,
                "the client was still waiting after the operator answered");
        }

        private static void SelectAccessTab(AutomationElement dialog)
        {
            var tab = Uia.WaitFor(
                "the " + GrantTab.Text + " tab",
                () => Uia.Descendant(dialog, ControlType.TabItem, name => name == GrantTab.Text));

            object pattern;
            if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern))
            {
                ((SelectionItemPattern)pattern).Select();
                Thread.Sleep(700);
            }
        }

        /// <summary>
        /// The check box on the grant tab, which is where the focus rests for a picture of it.
        /// </summary>
        /// <remarks>
        /// Off the grid, in other words. A grid cell holding the focus draws itself selected, and a
        /// row that looks chosen reads as one the operator has just chosen, which is not a thing
        /// this picture is showing. A cell also publishes as an editable one, caret and all, which
        /// is the race `plugin-status.png` lost: see <see cref="Screenshot.Capture"/>'s
        /// `parkFocusOn`.
        /// </remarks>
        private static AutomationElement Seal(AutomationElement dialog)
        {
            return Uia.ById(dialog, ControlType.CheckBox, GrantTab.SealCheckBoxName);
        }

        /// <summary>
        /// The renewal dialog with its Refuse menu open, in the second the countdown holds still for.
        /// </summary>
        /// <remarks>
        /// **Opened at the last moment, from inside the wait for the shutter**, rather than before
        /// the capture begins. The capture first brings the dialog forward and parks the pointer,
        /// which an open menu might not survive, and the open menu is what the picture is of. By
        /// the time this runs the backdrop is already behind the dialog.
        ///
        /// **Opened with the pointer, and the pointer parked clear again**, so that nothing on the
        /// menu is highlighted and the button is not drawn hovered: what the picture shows is the
        /// menu as it comes up under a click, with no choice made yet. The keyboard would have
        /// highlighted the first choice, and Alt would have drawn the underlines the capture takes
        /// away from every other picture.
        ///
        /// **And it is asked again afterwards**, beside the countdown, because a picture of a menu
        /// that closed before the shutter did is a picture of something else.
        /// </remarks>
        private sealed class RefuseMenuOpen : ISteadyMoment
        {
            private readonly KeePassDriver _driver;
            private readonly AutomationElement _dialog;
            private readonly ISteadyMoment _countdown;

            public RefuseMenuOpen(KeePassDriver driver, AutomationElement dialog, ISteadyMoment countdown)
            {
                _driver = driver;
                _dialog = dialog;
                _countdown = countdown;
            }

            public void WaitForIt()
            {
                Assert.That(_driver.OpenRefuseMenu(_dialog), Is.Not.Null, _driver.Diagnostics);

                var window = _dialog.Current.BoundingRectangle;
                Mouse.Park((int)window.Left, (int)window.Top, (int)window.Right, (int)window.Bottom);

                _countdown.WaitForIt();
            }

            public void ConfirmItHeld()
            {
                _countdown.ConfirmItHeld();

                Assert.That(
                    _driver.WaitForWindowById(GateTab.RefuseMenuName, TimeSpan.Zero),
                    Is.Not.Null,
                    "the menu closed before the shutter did, so the picture is not of it");
            }
        }

        /// <summary>
        /// The clients page with one row's menu open, opened at the last moment as the Refuse menu
        /// is and asked again after the shutter.
        /// </summary>
        /// <remarks>
        /// Opened inside the wait for the shutter, for the reason <see cref="RefuseMenuOpen"/>
        /// gives, and with the pointer parked clear afterwards, which also keeps the tooltip the
        /// row's cells carry from coming up over the menu.
        /// </remarks>
        private sealed class ClientMenuOpen : ISteadyMoment
        {
            private readonly KeePassDriver _driver;
            private readonly AutomationElement _dialog;
            private readonly string _client;

            public ClientMenuOpen(KeePassDriver driver, AutomationElement dialog, string client)
            {
                _driver = driver;
                _dialog = dialog;
                _client = client;
            }

            public void WaitForIt()
            {
                Assert.That(_driver.OpenClientMenu(_dialog, _client, false), Is.Not.Null, _driver.Diagnostics);

                var window = _dialog.Current.BoundingRectangle;
                Mouse.Park((int)window.Left, (int)window.Top, (int)window.Right, (int)window.Bottom);
            }

            public void ConfirmItHeld()
            {
                Assert.That(
                    _driver.WaitForWindowById(ClientList.MenuName, TimeSpan.Zero),
                    Is.Not.Null,
                    "the menu closed before the shutter did, so the picture is not of it");
            }
        }

        private void Shoot(
            AutomationElement window,
            string name,
            AutomationElement parkFocusOn = null,
            ISteadyMoment moment = null)
        {
            // Before the shutter rather than at the end, because what it replaces is what the
            // picture would otherwise carry: a fingerprint minted this minute, a code of
            // thirty-two random bytes.
            Screenshot.Capture(_directory, window, name, parkFocusOn, moment);
            _written.Add(name);
        }

        /// <summary>
        /// Waits until the plugin is loaded and its gate is up. A session whose database has no
        /// authority gets no further: nothing is served for it, so there is no later line to wait
        /// for.
        /// </summary>
        /// <param name="already">
        /// The number of times the plugin has logged the line already, in an earlier session of
        /// this same KeePass. The log is opened for append and the port does not change, so asking
        /// whether the line is present answers yes on the first poll after a restart and proves
        /// nothing about the gate that has just started. Every KeePass this fixture starts after
        /// the first is such a restart, over the same log.
        /// </param>
        private void WaitUntilListening(KeePassDriver driver, int already)
        {
            WaitForLog(driver, ListeningLine, already, "The plugin never reported a listening gate.");
        }

        /// <summary>The line the plugin logs once its gate is up on this session's port.</summary>
        private string ListeningLine
        {
            get { return "listening on 127.0.0.1:" + _session.KeePass.Port; }
        }

        /// <summary>The line it logs once the database KeePass opened is served.</summary>
        private const string ServingLine = "serving a database with authority";

        /// <summary>
        /// Waits until the database is served, not merely until the socket is open.
        /// </summary>
        /// <remarks>
        /// The listener starts inside the plugin's `Initialize`, and KeePass opens the database it
        /// was given on its command line only once its plugins are initialized. Until it does,
        /// there is no target: the tab has no authority to describe, and a connection resolves no
        /// name and is dropped before any TLS answer, which is the gate being fail-closed and is
        /// correct. `serving a database with authority` is written when the target is built.
        /// Opening the database is an unlock, and the unlock builds the target, so that line marks
        /// the moment both of those become true. The pairing below sends on it, and every picture
        /// from here on is of a page that read the database.
        ///
        /// Both lines, in that order, because the serving line on its own would not tell a gate
        /// that never started from one that started and has nothing to serve yet.
        /// </remarks>
        /// <param name="listened">
        /// The number of times an earlier session of this same KeePass has reported a listening
        /// gate.
        /// </param>
        /// <param name="served">
        /// The same count for the serving line, which runs one behind: the first session's database
        /// has no authority yet, so that session is never served and never logs the line.
        /// </param>
        private void WaitUntilServing(KeePassDriver driver, int listened, int served)
        {
            WaitUntilListening(driver, listened);

            WaitForLog(driver, ServingLine, served,
                "The plugin never reported serving the database KeePass was started with.");
        }

        private void WaitForLog(KeePassDriver driver, string marker, int already, string failure)
        {
            var deadline = DateTime.UtcNow + StartTimeout;
            while (DateTime.UtcNow < deadline)
            {
                if (Occurrences(_session.KeePass.ReadPluginLog(), marker) > already)
                {
                    return;
                }

                Thread.Sleep(250);
            }

            Assert.Fail(failure + " " + driver.Diagnostics);
        }

        private static int Occurrences(string log, string marker)
        {
            var found = 0;
            var at = log.IndexOf(marker, StringComparison.Ordinal);
            while (at >= 0)
            {
                found++;
                at = log.IndexOf(marker, at + marker.Length, StringComparison.Ordinal);
            }

            return found;
        }
    }
}
