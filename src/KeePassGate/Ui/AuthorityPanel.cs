using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using KeePassGate.Acl;
using KeePassGate.Audit;
using KeePassGate.Authority;
using KeePassGate.Diagnostics;
using KeePassGate.Pairing;
using KeePassGate.Store;
using KeePassGate.Pipeline;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The KPG tab: what this database's authority is, what it can grant, who has been let
    /// in through it, and what an operator can do to any of them.
    /// </summary>
    /// <remarks>
    /// **A page for each of four subjects.** The authority is what this database can issue; the
    /// profiles are the names it can issue for; the clients are who it is issued to; and the store
    /// is where the records of all three are kept, with its room and Compact store. They are
    /// changed on different occasions and read on different occasions, and one page carrying all
    /// of them meant every line competing for the same 449 by 314. A fifth page, Assignments,
    /// after Clients, reads the clients and the profiles together and changes nothing.
    ///
    /// Two things are put on screen rather than assumed. Under every page, that nothing here
    /// reaches the database until this dialog is accepted, because a tab inside a dialog with OK
    /// and Cancel on it has to mean the same thing they do. And in the question asked before
    /// Recreate or Delete, what either costs, in the number of clients that lose their admission,
    /// because that is the number the operator cannot work out for themselves.
    ///
    /// **Nothing it can foresee is thrown**, because it runs on the UI thread of a password manager,
    /// where an exception leaving a click handler is recorded as a defect by `WindowHandlers` and
    /// nothing on this page tells the operator what happened. That is a claim about every path,
    /// including the ones that only draw: filling a grid and creating a window handle both fail in
    /// ways that have nothing to do with certificates, so the filters here name
    /// <see cref="Expected.OfUserInterface"/> as well.
    /// </remarks>
    public sealed class AuthorityPanel : UserControl
    {
        /// <summary>
        /// What OK and Cancel mean for everything on this tab, in one line.
        /// </summary>
        /// <remarks>
        /// Kept to one line on purpose, and that is a measurement rather than a preference: the tab
        /// is 449 by 314, nothing on it scrolls, and a sentence that wraps costs a whole line the
        /// pages underneath do not have. It says the two things that are true and useful: which
        /// button makes any of this real, and that the file is written when the database is
        /// saved. `GateTabFitsTests` is what fails when it grows back.
        ///
        /// **This sentence used to say the opposite**, and the reversal is the point. The tab wrote
        /// at once, which was safe, because KeePass's settings dialog copies nothing this plugin
        /// writes and so never undid any of it. It was still wrong: a dialog with OK and
        /// Cancel on it says nothing has happened yet, and a tab inside one that has already
        /// happened is a tab lying about the buttons around it.
        ///
        /// Shorter since the operator's ruling of 2026-11-09, which cut the clients page's words:
        /// the same two things, as one instruction.
        /// </remarks>
        public const string ImmediateNotice =
            "Changes apply on OK, then save the database.";

        /// <summary>
        /// What the invitation box, and the copy button as tall as it, drop by to sit centered on
        /// the Invite button beside them.
        /// </summary>
        /// <remarks>
        /// At the default font a button is 24 pixels tall and a one line box 20, so two is half the
        /// difference. It lines two controls up rather than putting air between them, which is why
        /// it is not a `Spacing`.
        /// </remarks>
        private const int BoxNudge = 2;

        private readonly IGateDatabase _database;
        private readonly IOperatorPrompt _prompt;
        private readonly IGateLog _log;
        private readonly IInvitations _invitations;

        private readonly IAdmissionNotice _admissions;
        private readonly AuthorityService _service;

        /// <summary>The bold font of the facts' values, built again with the panel's.</summary>
        private Font _valueFont;

        /// <summary>The invitation box's own font, built again whenever the panel's changes.</summary>
        private Font _tokenFont;

        /// <summary>The family that font is asked for in: <see cref="CodeFamily"/>.</summary>
        private string _codeFamily = PreferredCodeFamily;

        private readonly TabControl _tabs;
        private readonly FlowLayoutPanel _inviting;

        /// <summary>The labels that wrap, which are the ones a narrow tab has to be told about.</summary>
        private readonly List<Label> _wrapping = new List<Label>();

        /// <summary>
        /// What the anchor and the usage answered for each record's certificate, by admission key,
        /// under the authority named by <see cref="_judgedBy"/>.
        /// </summary>
        /// <remarks>
        /// Kept, because asking is not cheap: the pin reads the anchor again and checks its own
        /// signature as well as the record's, measured at 0.35 ms a record, half of it the anchor's
        /// half, where the chain engine it replaced took 0.31 ms. A redraw with a few hundred
        /// clients would spend a tenth of a second on KeePass's thread asking it again, and
        /// building a chain for each was most of such a redraw before anything was kept. And kept
        /// because nothing changes the answer but the two certificates: the admission key is the
        /// digest of the certificate its record holds, which loading the record checks, and the
        /// authority is named by its own digest. Emptied whenever that digest changes. The dates
        /// are asked on every redraw, since a clock does change them.
        /// </remarks>
        private readonly Dictionary<string, ClientReach> _judged =
            new Dictionary<string, ClientReach>(StringComparer.Ordinal);

        /// <summary>The digest of the authority <see cref="_judged"/> answers for, or null for none.</summary>
        private string _judgedBy;

        /// <summary>
        /// The digest of the authority the gate resolves a code against, or null for none, kept so
        /// that the invitation band can follow the clock without reading the database again. While
        /// a change to the authority waits for OK it is the authority read before that change.
        /// </summary>
        private string _offered;

        /// <summary>Whether the store as the dialog holds it has an authority to pair with.</summary>
        private bool _authorityHeld;

        /// <summary>
        /// Why the store keeps the invite button off, as the band over it states it, or null: a
        /// full store, which the gate answers a pairing `frozen` over, and a compaction waiting
        /// over a full store, `STORE.md` §643. Kept for the reason <see cref="_offered"/> is.
        /// </summary>
        private string _storeNotice;

        /// <summary>
        /// The renewals refused in this session, as this dialog's OK would leave them, or null for
        /// a tab that shows none.
        /// </summary>
        private readonly PendingSessionRefusals _sessionRefusals;

        /// <summary>Wakes the invitation band when its line next changes, while a code is out.</summary>
        private readonly Timer _ticking = new Timer();

        private readonly Label _status;
        private readonly TableLayoutPanel _facts;
        private readonly Label _detail;
        private readonly Label _result;
        private readonly Button _create;
        private readonly Button _recreate;
        private readonly Button _delete;
        private readonly Button _choose;
        private readonly Button _seal;
        private readonly Button _start;
        private readonly Button _invite;
        private readonly CodeBox _token;
        private readonly Button _copy;
        private readonly ToolTip _tips;
        private readonly Label _invitation;
        private readonly ClientList _clients;
        private readonly Label _notice;
        private readonly ProfileList _profiles;
        private readonly AssignmentList _assignments;
        private readonly StorePanel _store;

        /// <summary>
        /// Where a copied invitation goes. Settable for the same reason the button's work is a
        /// public method: a test that took the developer's clipboard away every time it ran would
        /// be a test nobody runs.
        /// </summary>
        internal IClipboard Clipboard { get; set; }

        public AuthorityPanel(IGateDatabase database, IOperatorPrompt prompt, IGateLog log)
            : this(database, prompt, log, null, null)
        {
        }

        public AuthorityPanel(
            IGateDatabase database, IOperatorPrompt prompt, IGateLog log, IInvitations invitations)
            : this(database, prompt, log, invitations, null)
        {
        }

        /// <summary>
        /// The tab, for one database.
        /// </summary>
        /// <remarks>
        /// It takes what it is about and nothing else. The plugin's version and whether the gate is
        /// listening used to arrive here too, and they were answers about the plugin rather than
        /// about this database: they are the same whichever one is open, and are wanted when none
        /// is. They live on the window the Tools menu opens, and this is what stopped needing them.
        /// </remarks>
        public AuthorityPanel(
            IGateDatabase database,
            IOperatorPrompt prompt,
            IGateLog log,
            IInvitations invitations,
            IProfiles profiles)
            : this(database, prompt, log, invitations, profiles, null)
        {
        }

        /// <summary>
        /// The same, and listening for a record landing while this tab is open.
        /// </summary>
        /// <remarks>
        /// Pairing is invited from this very tab and writes its record from a connection thread,
        /// so the one moment the clients page is most likely to be wrong is the moment somebody is
        /// watching it. Without this the list changes when a page comes forward and at no other
        /// time, and an operator who paired while looking at it would have to switch away and
        /// back.
        /// </remarks>
        public AuthorityPanel(
            IGateDatabase database,
            IOperatorPrompt prompt,
            IGateLog log,
            IInvitations invitations,
            IProfiles profiles,
            IAdmissionNotice admissions)
            : this(database, prompt, log, invitations, profiles, admissions, null)
        {
        }

        /// <summary>
        /// The same, and showing the renewals refused in this session beside the clients they are
        /// about.
        /// </summary>
        /// <remarks>
        /// The database's standing answers are read from the database; this session's are the
        /// plugin's memory, so they arrive here, through what the dialog holds back until OK. Null
        /// for a tab that shows none, which is what a tab built without the plugin around it is.
        /// </remarks>
        public AuthorityPanel(
            IGateDatabase database,
            IOperatorPrompt prompt,
            IGateLog log,
            IInvitations invitations,
            IProfiles profiles,
            IAdmissionNotice admissions,
            PendingSessionRefusals sessionRefusals)
        {
            _database = database;
            Clipboard = SystemClipboard.Instance;
            AskWhichToKeep = ShowChooser;
            AskWhichStoreToKeep = ShowStoreChooser;
            AskToSeal = ShowSealForm;
            AskToCompact = ShowCompactForm;
            AskWhichBinsToRelease = ShowReleaseBinsForm;
            _prompt = prompt ?? new MessageBoxPrompt();
            _log = log ?? NullGateLog.Instance;
            _invitations = invitations;
            _admissions = admissions;
            _sessionRefusals = sessionRefusals;

            _service = database == null || !database.IsOpen
                ? null
                : new AuthorityService(database.Store, _log);

            Name = GateTab.PanelControlName;
            AccessibleName = GateTab.PanelAccessibleLabel;
            Dock = DockStyle.Fill;
            Padding = new Padding(Spacing.Gap);

            // Neither axis scrolls. KeePass gives a settings tab a fixed area and the content has
            // to fit it: a scroll bar here would hide the half of the tab that says what the
            // buttons cost. `GateTabFitsTests` measures this against the real dialog, so content
            // that outgrows the tab fails a test rather than appearing on somebody's screen.
            AutoScroll = false;

            // From the panel's own font, which is the system's until a dialog hands it another, and
            // which is not this panel's to dispose: `new Font(prototype, style)` copies.
            _valueFont = new Font(Font, FontStyle.Bold);

            _tabs = new TabControl
            {
                Name = GateTab.SubTabsName,
                Dock = DockStyle.Fill
            };

            _tabs.TabPages.Add(NewPage(GateTab.AuthorityPageName, GateTab.AuthorityPageText));
            _tabs.TabPages.Add(NewPage(GateTab.ProfilesPageName, GateTab.ProfilesPageText));
            _tabs.TabPages.Add(NewPage(GateTab.ClientsPageName, GateTab.ClientsPageText));
            _tabs.TabPages.Add(NewPage(GateTab.AssignmentsPageName, GateTab.AssignmentsPageText));
            _tabs.TabPages.Add(NewPage(GateTab.StorePageName, GateTab.StorePageText));

            // Read and fitted again whenever a page comes forward, which are two different repairs
            // that both hang off the same moment.
            //
            // Fitting, because a page that was behind another was never given the width it will
            // have, so anything measured against it while it was hidden stays measured that way:
            // labels wrap after a few words and the invitation box shrinks until a code cannot be
            // read out of it.
            //
            // Reading, because the database changes while this dialog is open. Pairing is invited
            // from this very page and writes its record from somewhere else entirely, so a page
            // that only ever showed what was true when the tab was built would answer "no client
            // has been admitted" about the client the operator had just approved. Bringing a page
            // to the front is a request to see what is there.
            _tabs.SelectedIndexChanged += delegate
            {
                WindowHandlers.Run("a page of the KPG tab could not be brought forward", () =>
                {
                    Describe();
                    PerformLayout();
                });
            };

            var authority = NewColumn("KpgAuthorityColumn", DockStyle.Fill);

            // Air above as well as below, so it reads as the opening sentence of the page
            // rather than as a caption on whatever is over it or a label on the table under
            // it. A first line pressed against the top edge reads as one of those two, and
            // which one is not something the page gets to choose.
            _status = NewTextLabel(
                GateTab.StatusLabelName, new Padding(0, Spacing.Gap, 0, Spacing.Gap));

            // A table rather than sentences, because these are scanned rather than read. Two
            // columns that size themselves: the names are known and short, and the values are what
            // somebody came to look at.
            _facts = new TableLayoutPanel
            {
                Name = GateTab.FactsTableName,
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows,
                Margin = new Padding(0, 0, 0, Spacing.Tight)
            };

            _facts.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _facts.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _detail = NewTextLabel(GateTab.DetailLabelName, new Padding(0, 0, 0, Spacing.Gap));
            authority.Controls.Add(_status);
            authority.Controls.Add(_facts);
            authority.Controls.Add(_detail);

            var buttons = NewRow("KpgAuthorityButtonRow", new Padding(0, 0, 0, Spacing.Tight));
            _create = NewButton(GateTab.CreateButtonName, GateTab.CreateButtonText, OnCreate);
            _recreate = NewButton(GateTab.RecreateButtonName, GateTab.RecreateButtonText, OnRecreate);
            _delete = NewButton(GateTab.DeleteButtonName, GateTab.DeleteButtonText, OnDelete);

            // In Create's place rather than beside it, and shown only while there is a choice to
            // make: Create has nothing to do in that state, and a fourth button in a row the page
            // is barely wide enough for three of would not fit.
            _choose = NewButton(GateTab.ChooseButtonName, GateTab.ChooseButtonText, OnChoose);
            _choose.Visible = false;

            // In Recreate's place, and shown only over a stopped store whose seal OK would write,
            // `STORE.md` §625: nothing else is written into a stopped store.
            _seal = NewButton(GateTab.SealButtonName, GateTab.SealButtonText, OnSeal);
            _seal.Visible = false;

            // In Create's place as well, wherever a key is found and judged and Create has nothing
            // to do, `STORE.md` §632.
            _start = NewButton(GateTab.StartAgainButtonName, GateTab.StartAgainButtonText, OnStartAgain);
            _start.Visible = false;
            buttons.Controls.Add(_choose);
            buttons.Controls.Add(_start);
            buttons.Controls.Add(_create);
            buttons.Controls.Add(_seal);
            buttons.Controls.Add(_recreate);
            buttons.Controls.Add(_delete);
            authority.Controls.Add(buttons);

            _tabs.TabPages[GateTab.AuthorityPageName].Controls.Add(authority);

            // The button, the token it produces and the copy button sit on one line, and the box
            // takes whatever width is left over, so nothing here has a size that a wider or
            // narrower tab breaks.
            var invitation = NewColumn("KpgInvitationColumn", DockStyle.Top);

            // A docked band is laid out edge to edge against what it is given, so its margin is
            // never consulted and the space above it has to be padding.
            invitation.Padding = new Padding(0, Spacing.Gap, 0, 0);

            // Tight above, because the lines over it are about the code this row hands out and
            // the three read as one thing. Nothing below: the list is what separates itself from
            // this band, with its own top padding.
            _inviting = NewRow("KpgInvitingRow", new Padding(0, Spacing.Tight, 0, 0));
            _invite = NewButton(GateTab.InviteButtonName, GateTab.InviteButtonText, OnInvite);
            _invite.Margin = new Padding(0, 0, Spacing.Gap, 0);

            // Monospaced, because what is in it is forty-three characters of an alphabet with no
            // narrow letters and no wide ones to average out: in a proportional font the same
            // code is a different width every time it is minted, so a box that held one would cut
            // the next. Fixed width makes the widest code the only code, which is a width the box
            // can be built for.
            _tokenFont = CodeFont(_codeFamily, Font.Size);

            _token = new CodeBox
            {
                Name = GateTab.InvitationBoxName,

                // The words, not the lookup name. `AccessibleName` is what a screen reader says
                // about the control, and announcing "KpgInvitationBox" tells nobody anything;
                // `InvitationBoxLabel` is the phrase written for exactly this and had no reader.
                AccessibleName = GateTab.InvitationBoxLabel,
                ReadOnly = true,
                Font = _tokenFont,
                Margin = new Padding(0, BoxNudge, Spacing.Tight, 0)
            };

            // Behind the box, where the thing it acts on is already in view. The operator can still
            // select the text and copy it by hand, which is what happens when the clipboard is
            // busy, so this saves a gesture rather than being the only way through.
            _copy = new CopyButton
            {
                Name = GateTab.CopyButtonName,
                AccessibleName = GateTab.CopyButtonLabel,
                Margin = new Padding(0, BoxNudge, 0, 0)
            };

            _copy.Click += (sender, e) =>
                WindowHandlers.Run("the invitation could not be copied", () => OnCopy(sender, e));

            _tips = Tooltips.New();
            Tooltips.Set(_tips, _copy, GateTab.CopyButtonLabel);
            Tooltips.Set(_tips, _token, GateTab.InvitationBoxHelp);
            Tooltips.Set(_tips, _start, GateTab.StartAgainButtonHelp);

            _ticking.Tick += (sender, e) =>
                WindowHandlers.Run("the KPG tab's countdown could not be moved on", () => OnTick(sender, e));

            _inviting.Controls.Add(_invite);
            _inviting.Controls.Add(_token);
            _inviting.Controls.Add(_copy);

            // What is said comes before what is pressed. The column flows top down and renders in
            // the order things are added, so these two go in first: an operator reads what this
            // page is about and why the button is or is not alive, and then reaches the button.
            // Reversed, the reason a dead button is dead sat underneath it, which is past the
            // point where somebody has already tried to press it.
            //
            // Nothing under this one. The line below it qualifies it and the two are one band.
            // Collapsed while it has nothing to state, which is whenever no code is out: the box
            // shows that itself, and an empty line still takes its height from the list.
            _invitation = NewTextLabel(GateTab.InvitationLabelName, new Padding(0));
            _invitation.Visible = false;
            invitation.Controls.Add(_invitation);

            // Under the invitation, because it qualifies what was just handed out. The column
            // flows top down, so what is added after it renders below it. Collapsed when there is
            // nothing to say, so the page is not permanently a line shorter for a state most
            // visits are never in.
            _notice = NewTextLabel(GateTab.InviteNoticeName, new Padding(0));
            _notice.ForeColor = RowTints.Warning(SystemInformation.HighContrast);
            _notice.Visible = false;
            invitation.Controls.Add(_notice);

            // And the button last, under both lines that say what it is for.
            invitation.Controls.Add(_inviting);

            // Under the widgets that hand an invitation out, because the list is what an invitation
            // turns into. The list fills what the invitation band leaves, so it goes in first:
            // docking is applied from the end of the collection backwards.
            _clients = new ClientList(RevokeAndDescribe, AllowRenewalAndDescribe, TakeAwayAndDescribe);
            _tabs.TabPages[GateTab.ClientsPageName].Controls.Add(_clients);
            _tabs.TabPages[GateTab.ClientsPageName].Controls.Add(invitation);

            // The names a rule can grant to, which is neither of the other two subjects: what this
            // database can issue, and who holds what it issued.
            _profiles = new ProfileList(profiles ?? new NoProfiles(), _prompt) { Saving = InASave };
            _tabs.TabPages[GateTab.ProfilesPageName].Controls.Add(_profiles);

            // The clients and the profiles read together, pair by pair, and a double-click on a
            // count on either page brings it forward at the group counted.
            _assignments = new AssignmentList();
            _tabs.TabPages[GateTab.AssignmentsPageName].Controls.Add(_assignments);
            _clients.AssignmentsAsked += (sender, e) =>
                WindowHandlers.Run("the Assignments page could not be brought forward", () => ShowAssignments(e.Grouping, e.Key));
            _profiles.AssignmentsAsked += (sender, e) =>
                WindowHandlers.Run("the Assignments page could not be brought forward", () => ShowAssignments(e.Grouping, e.Key));

            // The store the other pages are records of, `STORE.md` §636: its room, what it holds,
            // and Compact store.
            _store = new StorePanel(CompactStore, ChooseStore, ReleaseBins);
            _tabs.TabPages[GateTab.StorePageName].Controls.Add(_store);
            _wrapping.AddRange(_store.Wrapping);

            // A name put on the list or taken off it waits for OK, and the code made on this
            // dialog goes at once rather than when the clients page is next brought forward.
            _profiles.Edited += delegate
            {
                WindowHandlers.Run("the KPG tab could not answer a profile edit", Describe);
            };

            // What the last press did, below the pages rather than on a page. Every page has
            // something to say here: the authority page has three buttons and the clients page has
            // an invitation, a copy and a revocation, and while this label lived on the authority
            // page an invitation that could not be made reported itself onto a page the operator
            // was not looking at.
            var footer = NewColumn("KpgAuthorityFooter", DockStyle.Bottom);
            _result = NewTextLabel(GateTab.ResultLabelName, new Padding(0, Spacing.Gap, 0, 0));

            // Nothing to say means no room taken. The band sizes itself to its content, so an
            // empty label still reserves a line and the pages above it are a line shorter than
            // they could be, for the whole time the operator has pressed nothing.
            _result.Visible = false;
            _result.TextChanged += delegate
            {
                WindowHandlers.Run("the KPG tab's sentence could not be shown",
                    () => _result.Visible = _result.Text.Length > 0);
            };

            footer.Controls.Add(_result);

            // **Under every page rather than on one of them**, for the reason the line above it is:
            // what it says is true of the whole tab. It used to sit at the bottom of the authority
            // page, where an operator revoking a client on the clients page never saw it and was
            // never told that the revocation was waiting for OK like everything else. It is also
            // the last thing above the dialog's own OK button, which is what it is about.
            footer.Controls.Add(
                NewTextLabel(GateTab.NoticeLabelName, new Padding(0, Spacing.Tight, 0, 0), ImmediateNotice));

            Controls.Add(_tabs);
            Controls.Add(footer);

            // The first read of the database, and so the one step here a record can make throw.
            // A failure it does not name leaves the constructor with the fonts, the tooltip, the
            // timer and every control already made, and nothing that holds them: disposed here,
            // since nobody else will ever have the panel to dispose.
            var described = false;
            try
            {
                Describe();
                described = true;
            }
            finally
            {
                if (!described)
                {
                    Dispose();
                }
            }

            // **Last, once there is a whole panel to tell.** The notice lives as long as the
            // plugin, and a constructor that failed after subscribing left a panel nobody would
            // ever dispose listening to it: the next pairing then drew into controls that were
            // never built, with its record already on the disk.
            if (_admissions != null)
            {
                _admissions.Landed += OnAdmitted;
            }
        }

        /// <summary>
        /// The tips of the copy button, the invitation box and Start store again.
        /// </summary>
        /// <remarks>
        /// Internal so that a test can read the tip a control of the panel shows.
        /// </remarks>
        internal ToolTip Tips
        {
            get { return _tips; }
        }

        /// <summary>
        /// Creates an authority, exactly as the button does. Public because a button press needs a
        /// visible control tree and a test of the real dialog does not have one.
        /// </summary>
        public void CreateAuthority()
        {
            Act(() => _service.Create());
        }

        /// <summary>Recreates it, asking first. Nothing happens if the answer is no.</summary>
        public void RecreateAuthority()
        {
            Act(() =>
            {
                if (!_prompt.Confirm(
                        "Recreate the authority",
                        Paragraphs(
                            "Recreating the authority replaces it and revokes every client at once.",
                            Cost(),
                            "Recreate it?")))
                {
                    return null;
                }

                return _service.Recreate();
            });
        }

        /// <summary>
        /// Deletes it, asking first. Nothing happens if the answer is no, or where no authority
        /// stands to be deleted, where the page offers no Delete. A Delete the store has no room
        /// for is refused before anything is asked, `STORE.md` §643, as Create and Recreate are.
        /// </summary>
        public void DeleteAuthority()
        {
            Act(() =>
            {
                using (var reading = _service.Read())
                {
                    if (reading.Presence == AuthorityPresence.None)
                    {
                        return null;
                    }
                }

                var full = _service.DeleteRefused();
                if (full != null)
                {
                    return full;
                }

                if (!_prompt.Confirm(
                        "Delete the authority",
                        Paragraphs("Deleting the authority stops this database being served at all.", Cost(), "Delete it?")))
                {
                    return null;
                }

                return _service.Delete();
            });
        }

        /// <summary>
        /// Asks which of several authorities to keep, in the dialog KeePass's main window raises
        /// for the same question, and keeps the answer. Nothing happens if none is kept.
        /// </summary>
        /// <remarks>
        /// **The choice waits for this dialog's OK**, like everything else on the tab, and that is
        /// a difference from the same dialog raised over the main window, whose choice is written
        /// at once. A button on a tab inside a dialog with OK and Cancel on it that acted
        /// immediately would be the one gesture here that Cancel does not undo, and the page reads
        /// its own buffered writes, so it shows the kept authority straight away all the same.
        /// </remarks>
        public void ChooseAuthority()
        {
            Act(() =>
            {
                AuthorityChoice choice;
                using (var reading = _service.Read())
                {
                    if (reading.Presence != AuthorityPresence.Undecided)
                    {
                        return null;
                    }

                    // Where the audit is writing, as the plugin opened it, rather than the variable
                    // read again: a relative path is made whole once, against the directory KeePass
                    // started in, and made whole again here it named wherever KeePass's working
                    // directory had moved to since. No path is an audit nobody can read.
                    var audit = AuditPath == null ? null : AuditPath();
                    choice = AuthorityChoice.From(
                        reading,
                        ClientsUnder,
                        audit == null
                            ? (Func<ICollection<string>, IDictionary<string, DateTimeOffset>>)null
                            : clients => JsonLinesAudit.LastSeen(audit, clients),
                        _log);
                }

                var chosen = AskWhichToKeep(choice, _database.Name);
                return chosen == null ? null : _service.Keep(chosen, choice.Offered);
            });
        }

        /// <summary>
        /// Shows the chooser and answers with the digest kept, or null. Settable for the reason
        /// <see cref="Clipboard"/> is: a test that put a modal dialog up would wait for somebody.
        /// </summary>
        internal Func<AuthorityChoice, string, string> AskWhichToKeep { get; set; }

        /// <summary>
        /// Choose store on the Store page, `STORE.md` §649: over a whole store whose reading finds
        /// more than one store key, the store chooser lists every key found, and the store kept is
        /// held for the dialog's OK as every press on the tab is, the pages reading the store as
        /// the keep leaves it from the press on.
        /// </summary>
        public void ChooseStore()
        {
            Act(() =>
            {
                var withheld = WithheldFirst();
                if (withheld != null)
                {
                    return AuthorityChange.Refused("The store could not be kept: " + withheld);
                }

                StoreChoice choice;
                using (var reading = _database.Store.Read())
                {
                    var audit = AuditPath == null ? null : AuditPath();
                    choice = StoreChoice.From(
                        reading,
                        _database.Store.Line,
                        audit == null
                            ? (Func<ICollection<string>, IDictionary<string, DateTimeOffset>>)null
                            : clients => JsonLinesAudit.LastSeen(audit, clients),
                        _log);
                }

                if (choice == null)
                {
                    return AuthorityChange.Refused("This database holds a single store key, so there is no other store to keep.");
                }

                var chosen = AskWhichStoreToKeep(choice, _database.Name);
                return chosen == null ? null : _service.KeepStore(chosen, choice.Listed, choice.Split);
            });
        }

        /// <summary>
        /// The reason the acts held withhold a keep and a seal, or null: asked before the question each
        /// puts to the operator, so that no answer is asked for that OK could not write.
        /// </summary>
        private string WithheldFirst()
        {
            var pending = _database as IPendingChanges;
            return pending == null ? null : pending.WithheldFirst;
        }

        /// <summary>
        /// Shows the store chooser and answers with the name of the key kept, or null. Settable for
        /// the reason <see cref="AskWhichToKeep"/> is.
        /// </summary>
        internal Func<StoreChoice, string, string> AskWhichStoreToKeep { get; set; }

        /// <summary>
        /// Former bins on the Store page, `STORE.md` §619 and §636: every group the store holds out
        /// of reach but the current bin is listed, each by its name as the tree holds it, and a
        /// release of each the operator ticks is held for the dialog's OK as every press on the
        /// tab is, a version `released` naming each version of the group the page shows,
        /// `BinActs.Release`, composed again at OK.
        /// </summary>
        public void ReleaseBins()
        {
            Act(() =>
            {
                IReadOnlyList<StoreBin> bins;
                IReadOnlyList<ReleaseBinRow> rows;
                using (var reading = _database.Store.Read())
                {
                    var names = (_database.Nodes == null ? Enumerable.Empty<IRuledNode>() : _database.Nodes.Held(reading))
                        .GroupBy(node => node.Id, StringComparer.Ordinal)
                        .ToDictionary(found => found.Key, found => found.First(), StringComparer.Ordinal);
                    bins = BinActs.Releasable(reading);
                    rows = bins
                        .Select(bin =>
                        {
                            IRuledNode node;
                            return new ReleaseBinRow(bin.Group, names.TryGetValue(bin.Group, out node) ? node.Title : null);
                        })
                        .ToList();
                }

                if (rows.Count == 0)
                {
                    return AuthorityChange.Refused("This database's store holds no former recycle bin to release.");
                }

                var chosen = AskWhichBinsToRelease(rows);
                if (chosen == null || chosen.Count == 0)
                {
                    return null;
                }

                // Held together or not at all, each naming the versions the list was built from.
                var refused = Hold(
                    reading => bins.Where(bin => chosen.Contains(bin.Group, StringComparer.Ordinal))
                        .Select(bin => BinActs.Release(reading, bin.Group, bin.Standing, bin.Lost))
                        .ToList(),
                    "a release of a former recycle bin",
                    "a group chosen is no longer a former recycle bin");
                return refused == null
                    ? AuthorityChange.Done()
                    : AuthorityChange.Refused("No recycle bin was released: " + refused + ".");
            });
        }

        /// <summary>
        /// Shows the former recycle bins and answers with the groups the operator chose to
        /// release, none for Cancel. Settable for the reason <see cref="AskWhichToKeep"/> is.
        /// </summary>
        internal Func<IReadOnlyList<ReleaseBinRow>, IReadOnlyList<string>> AskWhichBinsToRelease { get; set; }

        private IReadOnlyList<string> ShowReleaseBinsForm(IReadOnlyList<ReleaseBinRow> rows)
        {
            using (var form = new ReleaseBinsForm(rows))
            {
                form.ShowDialog(FindForm());
                return form.Chosen;
            }
        }

        private string ShowStoreChooser(StoreChoice choice, string databaseName)
        {
            using (var form = new StoreChooserForm(choice, databaseName))
            {
                form.ShowDialog(FindForm());
                return form.Chosen;
            }
        }

        /// <summary>
        /// Shows what a stopped store lost and what the seal keeps, and answers whether the operator
        /// pressed Seal again. Settable for the reason <see cref="AskWhichToKeep"/> is.
        /// </summary>
        internal Func<SealSummary, bool> AskToSeal { get; set; }

        /// <summary>
        /// Seals the stopped store again, `STORE.md` §625, once the operator has read what it lost
        /// in the seal's dialog and pressed Seal again there: the seal is held for this dialog's OK,
        /// like everything on the tab, and the pages read the store as the seal leaves it. Nothing
        /// happens if the answer is no, or where the store is not stopped.
        /// </summary>
        /// <remarks>
        /// **What the dialog shows is the store as it stands at the press**, and what OK writes is
        /// the seal composed again over the store as it stands then, `StoreAct.Again`.
        /// </remarks>
        public void SealAgain()
        {
            Act(() =>
            {
                var withheld = WithheldFirst();
                if (withheld != null)
                {
                    return AuthorityChange.Refused("The store could not be sealed again: " + withheld);
                }

                SealSummary summary;
                using (var reading = _database.Store.Read())
                {
                    var losses = StoreLosses.Of(reading);
                    if (losses == null)
                    {
                        return null;
                    }

                    string refused;
                    var act = SealActs.Seal(reading, out refused);
                    if (act == null)
                    {
                        return AuthorityChange.Refused("The store of this database cannot be sealed again, since " + refused + ".");
                    }

                    try
                    {
                        // Every node the tree holds, the recycle bin among them: a rule a store
                        // lost may be about a node removed into the bin, which the database holds.
                        var titles = new Dictionary<string, string>(StringComparer.Ordinal);
                        foreach (var node in (_database.Nodes == null ? Enumerable.Empty<IRuledNode>() : _database.Nodes.Held(reading)).Where(node => !titles.ContainsKey(node.Id)))
                        {
                            titles[node.Id] = node.Title;
                        }

                        var names = new Dictionary<string, string>(StringComparer.Ordinal);
                        foreach (var record in StoreAdmissions.Listing(reading).Records.Where(record => !names.ContainsKey(record.ClientKey)))
                        {
                            names[record.ClientKey] = ClientList.Describe(record);
                        }

                        // Asked before the dialog opens, as the page asked it at its last redraw:
                        // a merge since can leave a seal OK could not write, and no dialog is
                        // shown over it.
                        string unsealed;
                        using (var sealedStore = SealActs.Sealed(reading, act, out unsealed))
                        {
                            if (sealedStore == null)
                            {
                                return AuthorityChange.Refused("The store of this database cannot be sealed again, since " + unsealed + ".");
                            }

                            summary = SealSummary.Of(
                                losses,
                                sealedStore,
                                node =>
                                {
                                    string title;
                                    return titles.TryGetValue(node, out title) ? title : null;
                                },
                                client =>
                                {
                                    string name;
                                    return names.TryGetValue(client, out name) ? name : null;
                                });
                        }
                    }
                    finally
                    {
                        act.Forget();
                    }
                }

                return AskToSeal(summary) ? _service.Seal() : null;
            });
        }

        /// <summary>
        /// Starts the store again under a new key, `STORE.md` §632, asking first in the form Delete
        /// asks, "No" the default: the start is held for this dialog's OK, and the pages read the
        /// new store from the press on. Nothing happens if the answer is no, or where the store
        /// takes no start.
        /// </summary>
        public void StartStoreAgain()
        {
            Act(() =>
            {
                int standing;
                using (var reading = _database.Store.Read())
                {
                    if (reading.State == StoreState.None || !reading.Judged)
                    {
                        return null;
                    }

                    standing = reading.Standing.Count;
                }

                if (!_prompt.Confirm(StartAgainTitle, StartAgainQuestion(Cost(), standing)))
                {
                    return null;
                }

                return _service.StartAgain();
            });
        }

        /// <summary>The title of the question Start store again asks.</summary>
        public const string StartAgainTitle = "Start the store again";

        /// <summary>
        /// The question Start store again asks, `STORE.md` §632: what it does, what has to be
        /// entered again, what the clients lose where any is counted, and how many store keys it
        /// sets aside where several stand.
        /// </summary>
        /// <param name="cost">The line counting the clients that would have to pair again, or null where none is counted.</param>
        /// <param name="standing">How many store keys stand.</param>
        public static string StartAgainQuestion(string cost, int standing)
        {
            return Paragraphs(
                "Starting the store again makes a new store under a new key and sets every earlier store of this " +
                "database aside, in this copy and in every copy that takes the file in. Nothing is carried " +
                "over. Choose store on the Store page can keep an earlier store again, unless that store is stopped, " +
                "outdated or full.",
                "Every client has to be paired again. Every profile name, every rule, every revocation, every " +
                "certificate taken away and every standing answer to a renewal has to be entered again, the rules " +
                "that narrow among them. The entries of the earlier store stay in the database, passed over.",
                cost,
                standing > 1
                    ? standing.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) + " store keys stand. All of them are set aside."
                    : null,
                "Start it again?");
        }

        /// <summary>The paragraphs of a question, a null left out.</summary>
        private static string Paragraphs(params string[] paragraphs)
        {
            return string.Join(Environment.NewLine + Environment.NewLine, paragraphs.Where(paragraph => paragraph != null));
        }

        /// <summary>
        /// Compacts the store, `STORE.md` §643, once the operator has read what the compaction
        /// moves in its dialog and pressed Compact there: the compaction is held for this dialog's
        /// OK, like everything on the tab, and the pages read the store as it leaves it. Nothing
        /// happens if the answer is no.
        /// </summary>
        /// <remarks>
        /// **What the dialog shows is the store as it stands at the press**, the compaction planned
        /// and applied in memory before it opens, so that no dialog is shown over a compaction OK
        /// could not write; what OK writes is the compaction composed again over the store as it
        /// stands then, `StoreAct.Again`, before every other act held. **What it counts is the
        /// store that compaction is composed over**, as the Store page counts it,
        /// <see cref="CompactionGround"/>, and the press is refused where that store has nothing to
        /// compact.
        /// </remarks>
        public void CompactStore()
        {
            Act(() =>
            {
                int before;
                int after;
                int moved;
                int versions;
                int statements;
                using (var reading = _database.Store.Read())
                using (var ground = CompactionGround(reading))
                {
                    string refused = CompactActs.Nothing;
                    var act = ground.Reading == null ? null : CompactActs.Compact(ground.Reading, out refused);
                    if (act == null)
                    {
                        return AuthorityChange.Refused("The store of this database is not compacted, since " + refused + ".");
                    }

                    moved = ground.Reading.InForce.HeadsReplaced;
                    versions = ground.Reading.InForce.VersionsReplaced();
                    statements = ground.Reading.InForce.Room.Movable;
                    act.Forget();
                    act = CompactActs.Compact(reading, out refused);
                    if (act == null)
                    {
                        return AuthorityChange.Refused("The store of this database is not compacted, since " + refused + ".");
                    }

                    try
                    {
                        using (var compacted = CompactActs.Compacted(reading, act, out refused))
                        {
                            if (compacted == null)
                            {
                                return AuthorityChange.Refused("The store of this database is not compacted, since " + refused + ".");
                            }

                            before = StorePanel.Changes(reading.Room);
                            after = StorePanel.Changes(compacted.Room);
                        }
                    }
                    finally
                    {
                        act.Forget();
                    }
                }

                return AskToCompact(before, after, moved, versions, statements) ? _service.Compact() : null;
            });
        }

        /// <summary>
        /// Shows what a compaction moves, the room before and after it, how many summary entries
        /// replaced and how many versions replaced it moves the names of and how many statements of
        /// certificates taken away it moves out of the summary entry, and answers whether the
        /// operator pressed Compact. Settable for the reason <see cref="AskWhichToKeep"/> is.
        /// </summary>
        internal Func<int, int, int, int, int, bool> AskToCompact { get; set; }

        private bool ShowCompactForm(int before, int after, int moved, int versions, int statements)
        {
            using (var form = new CompactForm(before, after, moved, versions, statements))
            {
                form.ShowDialog(FindForm());
                return form.Compacted;
            }
        }

        /// <summary>
        /// The store a press of Compact store would be composed over at OK, as the Store page asks
        /// it, `IPendingChanges.ReadCompactionGround`: the store the page reads where nothing waits
        /// for this dialog's OK, which stays the caller's, and otherwise the database's own store,
        /// let go with the answer, or none where a press would write nothing at OK.
        /// </summary>
        private Ground CompactionGround(StoreReading stored)
        {
            var pending = _database as IPendingChanges;
            return pending == null || !pending.Waiting ? new Ground(stored, false) : new Ground(pending.ReadCompactionGround(), true);
        }

        /// <summary>A reading of the store a compaction is composed over, let go with it where it was read for it.</summary>
        private sealed class Ground : IDisposable
        {
            private readonly bool _own;

            public Ground(StoreReading reading, bool own)
            {
                Reading = reading;
                _own = own;
            }

            /// <summary>The reading, or null where a press would write nothing at OK.</summary>
            public StoreReading Reading { get; private set; }

            public void Dispose()
            {
                if (_own && Reading != null)
                {
                    Reading.Dispose();
                }
            }
        }

        /// <summary>Whether a start waits for this dialog's OK.</summary>
        private bool StartWaiting
        {
            get
            {
                var pending = _database as IPendingChanges;
                return pending != null && pending.StartWaiting;
            }
        }

        private bool ShowSealForm(SealSummary summary)
        {
            using (var form = new SealForm(summary))
            {
                form.ShowDialog(FindForm());
                return form.Sealed;
            }
        }

        /// <summary>
        /// Where the gate's audit is writing, which the chooser reads each client's last request
        /// from, or null for a tab with no audit behind it.
        /// </summary>
        public Func<string> AuditPath { get; set; }

        /// <summary>Whether the gate is listening, or null where there is none to ask.</summary>
        public Func<bool> Listening { get; set; }

        /// <summary>
        /// Whether a save of the plugin's own is running, `IWriterState.Saving`, or null where no
        /// writer is behind the tab.
        /// </summary>
        /// <remarks>
        /// KeePass handles messages during a save, so a press on this dialog can arrive inside a
        /// save made for a client. A question or a dialog the press opened there would hold that
        /// save, the client's answer and every other write until the operator answered, so the
        /// press is refused.
        /// </remarks>
        public Func<bool> Saving { get; set; }

        /// <summary>The line answering a press that arrived inside a save of the plugin's own.</summary>
        internal const string SavingLine = "A client's change is being saved. Press again once it is.";

        private bool InASave()
        {
            return Saving != null && Saving();
        }

        private string ShowChooser(AuthorityChoice choice, string databaseName)
        {
            using (var form = new AuthorityChooserForm(choice, databaseName))
            {
                form.ShowDialog(FindForm());
                return form.Chosen;
            }
        }

        /// <summary>
        /// Creates an invitation and shows the token.
        /// </summary>
        /// <remarks>
        /// Nothing is written to the database: the invitation lives in `InvitationBook`, which is
        /// plugin memory, and is good for pairing from the moment it is made. It is made through
        /// `PendingInvitations`, so `AuthorityPanelFactory.Commit` withdraws it when the dialog
        /// closes without OK, and a profile edit waiting for that OK withdraws it at once.
        /// </remarks>
        public void InviteClient()
        {
            if (_service == null || _invitations == null)
            {
                return;
            }

            // **Not while the authority itself is still waiting for OK.** Everything else on this
            // tab reads through the decorator holding the dialog's changes, and reads its own
            // writes, so an authority created a moment ago on this very page describes itself
            // perfectly here. The gate does not read through it: it reads the live database, and
            // the digest of an authority that has not been applied yet names nothing it can find.
            // The code would look right, count down, and resolve nowhere, and every attempt to use
            // it would be dropped without an answer.
            if (AuthorityIsWaiting)
            {
                Said(InvitationText.AuthorityWaiting);
                return;
            }

            // **Nor while the profile list is.** The button already refuses this state, and this
            // is what makes the two agree: `Describe` decided the button, and a profile typed on
            // the second page after the clients page was last drawn leaves the button alive over a
            // list that is about to change under whoever is approved next.
            if (ProfilesAreWaiting)
            {
                Said(InvitationText.ProfilesWaiting);
                return;
            }

            // **Nor while the gate is not listening**, as where its port was taken: no program
            // reaches it before KeePass starts again, and the code does not live that long.
            if (Listening != null && !Listening())
            {
                Said(InvitationText.NotListening);
                return;
            }

            // **Nor over a store the gate answers a pairing `frozen` over**, `STORE.md` §643 and
            // §656: full, and given no room by the compaction a pairing's write makes first, as a
            // store with no item left. The button refuses it, and a store can fill under the
            // dialog after the clients page was last drawn.
            try
            {
                string databaseId;
                StoreReading stored;
                using (var reading = _service.Read(out stored))
                using (stored)
                {
                    if (!reading.IsPresent)
                    {
                        Said(InvitationText.NoAuthority);
                        return;
                    }

                    if (CompactActs.Frozen(stored))
                    {
                        Said(InvitationText.StoreFull);
                        return;
                    }

                    databaseId = reading.Material.AuthorityDigest;
                }

                var invitation = _invitations.Invite(databaseId);
                if (invitation == null)
                {
                    // The book refuses only when it has been disposed, which is KeePass shutting
                    // down under an open dialog. It used to say there were too many invitations
                    // outstanding, which cannot happen: a new one replaces whatever that database
                    // had, so the count never reaches a ceiling and the sentence named a state
                    // nobody could ever be in or do anything about.
                    Said("The plugin is shutting down, so no code was made.");
                    return;
                }

                _token.Text = invitation.Text;
                Said(string.Empty);
            }
            catch (Exception error) when (Expected.OfCustomData(error)
                                          || Expected.OfCryptography(error)
                                          || Expected.OfUserInterface(error))
            {
                _log.Error("an invitation could not be created", error);

                // Cut by the band itself, like everything else it is given. Nothing here scrolls,
                // so an untrimmed message pushes the buttons off the tab.
                Said("That did not work: " + error.Message);
            }

            Describe();
        }

        /// <summary>
        /// Puts the invitation on screen onto the clipboard. Nothing happens if there is none.
        /// </summary>
        /// <remarks>
        /// The clipboard is readable by everything running as this user, which is worth being clear
        /// about and is not a change: `DESIGN.md` §125 concedes local code execution as the user
        /// throughout, and the token is already on screen in a box built to be copied out of. What
        /// this adds is one gesture, not one exposure.
        ///
        /// What the copy is marked with is a different question, and `SystemClipboard` answers it:
        /// clipboard history and the cloud clipboard keep a copy where nobody looks and long past
        /// the invitation's own minutes, so the copy asks to be left out of both.
        ///
        /// Nothing clears the clipboard afterwards. A plugin that wiped somebody's clipboard on a
        /// timer would be taking away whatever they copied next, and the invitation expires on its
        /// own in minutes and is spent by the first client to use it.
        ///
        /// Public because a button press needs a visible control tree, and a test of the real
        /// KeePass dialog does not have one.
        /// </remarks>
        public void CopyInvitation()
        {
            if (string.IsNullOrEmpty(_token.Text))
            {
                return;
            }

            // **Asked again at the press**, because the code in the box can have run out, or been
            // spent, since the band was last brought up to date, and a copy of it is a code the
            // gate drops without a word. The band is brought up to date instead, which empties the
            // box and says there is no code.
            var outstanding = OutstandingCodes(DateTimeOffset.UtcNow);
            if (!outstanding.Any)
            {
                ShowOutstanding(outstanding);
                Said(InvitationText.NotCopied);
                return;
            }

            try
            {
                Clipboard.Set(_token.Text);
                Said(InvitationText.Copied);
            }
            catch (Exception error) when (Expected.OfClipboard(error))
            {
                _log.Warn("the invitation could not be put on the clipboard: " + error.Message);
                Said(InvitationText.ClipboardBusy);
            }
        }

        /// <summary>
        /// Subscribes <see cref="OnDialogTabChanged"/> to the nearest tab strip above this panel,
        /// which on Database Settings is KeePass's own, once; nothing where there is none. Asked at
        /// every layout and every drawing, `STORE.md` §636: the one handler this plugin puts on a
        /// control of KeePass's dialog, and it only listens.
        /// </summary>
        private void WatchDialogTabs()
        {
            if (_dialogTabs != null)
            {
                return;
            }

            for (var at = Parent; at != null; at = at.Parent)
            {
                var tabs = at as TabControl;
                if (tabs != null)
                {
                    _dialogTabs = tabs;
                    tabs.SelectedIndexChanged += OnDialogTabChanged;
                    return;
                }
            }
        }

        /// <summary>
        /// A tab of the dialog brought forward: from then on the page reads the history limits the
        /// dialog's Advanced tab shows, and where the tab in front is this one, it is drawn again.
        /// </summary>
        /// <remarks>
        /// **The dialog's own controls only once its tabs have been switched**, since KeePass puts
        /// this tab on the dialog while the dialog loads and fills the Advanced tab later in the
        /// same load: before that, its controls hold what its designer put there. A limit on them can
        /// differ from the database's only once the operator has been to another tab, which is a
        /// switch of this very strip.
        /// </remarks>
        private void OnDialogTabChanged(object sender, EventArgs e)
        {
            WindowHandlers.Run("the KPG tab could not follow the dialog's tabs", () =>
            {
                _dialogSwitched = true;
                var tabs = sender as TabControl;
                var page = tabs == null ? null : tabs.SelectedTab;
                if (page != null && page.Contains(this))
                {
                    Describe();
                    PerformLayout();
                }
            });
        }

        private TabControl _dialogTabs;
        private bool _dialogSwitched;

        /// <summary>Reads the database again and redraws. Safe to call at any time.</summary>
        public void Describe()
        {
            WatchDialogTabs();

            // **Read once for the whole redraw**: the authority, the records, and how far each
            // record gets with the gate. The page reads again every time it is asked to, because
            // the database changes while this dialog is open; what it stopped doing is reading the
            // same things several times over in one redraw. The authority was read three times and
            // the records twice, and a chain was built for every record, which with two hundred
            // clients was about 0.4 seconds on KeePass's own thread for every page switch, every
            // button and every pairing that landed.
            // The store once, for the authority and for whether it holds the gate back, and let
            // go once the page is drawn. A store that could not be read is a damaged authority.
            StoreReading stored = null;
            using (var reading = _service == null || !_database.IsOpen ? null : _service.Read(out stored))
            using (stored)
            {
                // A store that could not be read leaves nobody to list: which authority stands is
                // what tells a record that reaches from a record that does not, and the safe answer to
                // who can reach the database is nobody, as the listing that could not be made.
                var admitted = reading != null && stored == null
                    ? new AdmissionListing(Array.Empty<AdmissionRecord>(), false)
                    : stored == null ? AdmittedClients() : StoreAdmissions.Listing(stored);
                var reaches = Reaches(admitted, reading, DateTimeOffset.UtcNow);

                string unwritable;
                string unsealable;
                DescribeAuthority(reading, stored, admitted, reaches, out unwritable, out unsealable);
                DescribeClients(admitted, reaches, NamedProfiles(stored, reading != null), stored);
                DescribeStore(reading != null, stored, unwritable, unsealable);
            }
        }

        /// <summary>
        /// The Store page, from the redraw's reading, while it is the page in front or before the
        /// pages have a window: what it asks plans the compaction over the whole store, and it is
        /// drawn again at every redraw while it is in front and whenever it is brought forward, as
        /// the profiles page is. The press is asked of the store the compaction is composed over
        /// at OK, <see cref="CompactionGround"/>.
        /// </summary>
        private void DescribeStore(bool open, StoreReading stored, string unwritable, string unsealable)
        {
            if (_tabs.IsHandleCreated && !InFront(GateTab.StorePageName))
            {
                return;
            }

            try
            {
                using (var ground = CompactionGround(stored))
                {
                    // Choose store is hidden while a store started again or a seal waits: the
                    // pages read the new store, and a keep would keep a store the start sets aside;
                    // a seal and a keep are each written first, and neither behind the other,
                    // `STORE.md` §625 and §649.
                    // The history limits read at every drawing, as the store is: as the dialog's
                    // Advanced tab shows them once its tabs have been switched, where its controls
                    // are found, and otherwise as the database holds them, `OnDialogTabChanged`.
                    var shown = open && _dialogSwitched ? _database.ShownHistory : null;
                    var page = StorePanel.Of(
                        open,
                        stored,
                        ground.Reading,
                        unwritable,
                        unsealable,
                        !open ? null : shown != null ? shown.Items : _database.HistoryLimit,
                        !open ? null : shown != null ? shown.Size : _database.HistorySizeLimit);
                    _store.Show(page);
                }
            }
            catch (Exception error) when (Expected.OfUserInterface(error) || Expected.OfCustomData(error))
            {
                _log.Error("the store page could not be drawn", error);
                _store.Show(new StorePage(StorePanel.UnreadHeadline, null, Clipped.Message(error.Message), false, false));
            }
        }

        /// <summary>
        /// Brings the Assignments page forward, grouped by <paramref name="grouping"/>, with the
        /// group of <paramref name="key"/> selected and in view: what a double-click on a count on
        /// the Clients page or the Profiles page asks for.
        /// </summary>
        /// <remarks>
        /// Bringing the page forward reads the database again, as bringing any page forward does,
        /// so the group selected is the group as the dialog's OK would apply it. Public, like the
        /// buttons' work, so a test reaches it without a double-click on a form nobody showed.
        /// </remarks>
        public void ShowAssignments(AssignmentGrouping grouping, string key)
        {
            var page = _tabs.TabPages[GateTab.AssignmentsPageName];
            if (_tabs.SelectedTab != page)
            {
                _tabs.SelectedTab = page;
            }

            _assignments.SelectGroup(grouping, key);
        }

        /// <summary>Whether the page of this name is the page showing.</summary>
        private bool InFront(string name)
        {
            var page = _tabs.SelectedTab;
            return page != null && string.Equals(page.Name, name, StringComparison.Ordinal);
        }

        /// <summary>Whether the profiles page is the one showing.</summary>
        /// <remarks>
        /// False before the pages have a window, which is while the panel is being built: the page
        /// has just drawn itself then, and nothing is in front of anybody yet.
        /// </remarks>
        private bool ProfilesInFront
        {
            get
            {
                var page = _tabs.SelectedTab;
                return page != null && string.Equals(page.Name, GateTab.ProfilesPageName, StringComparison.Ordinal);
            }
        }

        /// <summary>The first page, the invitation band and the buttons, from one reading.</summary>
        /// <param name="unwritable">Why nothing is written into the store in this session, or null, for the Store page.</param>
        /// <param name="unsealable">Why a stopped store cannot be sealed again, or null, for the Store page.</param>
        private void DescribeAuthority(
            AuthorityReading reading,
            StoreReading stored,
            AdmissionListing admitted,
            IDictionary<string, ClientReach> reaches,
            out string unwritable,
            out string unsealable)
        {
            unwritable = null;
            unsealable = null;
            try
            {
                unwritable = _service == null || !_database.IsOpen ? null : _database.Store.Unwritable;
                // Whether the write of Create or Recreate would be taken and leave the store whole,
                // asked only where the page would offer either over a store that takes writes.
                var described = DescribeNow(reading, admitted, reaches);
                var issueRefusal = stored != null && unwritable == null && StoreWords.Of(stored.State) == null
                                 && (described.CanCreate || described.CanRecreate)
                    ? AuthorityService.IssueRefusal(stored, _database.Store.Line)
                    : null;
                unsealable = stored != null && stored.State == StoreState.Stopped ? SealActs.Unsealable(stored) : null;
                var description = described.Under(stored, unwritable, issueRefusal, unsealable);
                _status.Text = description.Headline;

                Draw(description.Facts);
                _detail.Text = description.DetailText;
                _create.Enabled = description.CanCreate;
                _recreate.Enabled = description.CanRecreate;
                _delete.Enabled = description.CanDelete;
                // Not offered again while a start waits for this dialog's OK: the page reads the
                // store the start leaves, and a second start pressed over it would name a key
                // the first start made, which OK leaves out.
                var offersStart = description.CanStartAgain && !StartWaiting;
                _choose.Visible = description.CanChoose;
                _start.Visible = offersStart;
                _start.Enabled = offersStart;
                _create.Visible = !description.CanChoose && !offersStart;
                _seal.Visible = description.CanSeal;
                _seal.Enabled = description.CanSeal;
                _recreate.Visible = !description.CanSeal;

                // Inviting needs an authority that can issue, which is narrower than what
                // recreating and deleting need: `CanRecreate` is true of a damaged authority, and
                // a code handed out for one is a code whose redemption answers with a failure
                // about a state only the operator can do anything about.
                //
                // And an authority the gate can see. One that is still waiting for this dialog's
                // OK would hand out a code that cannot be spent, or worse, on a recreate, one that
                // is spent against the authority this dialog is about to replace: the client pairs,
                // is issued a certificate, and OK invalidates it. The notice beside the button says
                // what to do; the button being dead is what stops somebody doing it anyway.
                //
                // And a store that takes a pairing. The gate answers a pairing `frozen` over a full
                // store whose compaction gives it no room, `STORE.md` §643 and §656, and a pairing
                // over a store full for want of names compacts first, as every write does.
                _storeNotice = !description.CanInvite ? null
                    : CompactActs.Frozen(stored) ? GateTab.FullStoreNotice
                    : null;
                _invite.Enabled = _invitations != null && description.CanInvite
                    && !AuthorityIsWaiting && !ProfilesAreWaiting && _storeNotice == null;

                // A code that is no longer outstanding is a code that has been spent, has run out,
                // or belonged to an authority that has since been deleted or replaced. In every one
                // of those the box stops showing it: leaving it there put a code on screen beside a
                // line saying there is none, and the one on screen was the one that no longer
                // works, which is exactly the string somebody would copy and hand over.
                //
                // **Asked of the invitations rather than of the sentence.** Comparing the line
                // against one of the things it can say missed the other two, and the case it missed
                // by name was a deleted authority, where the box kept a code for something that no
                // longer exists.
                _authorityHeld = reading != null && reading.IsPresent;
                if (!AuthorityIsWaiting)
                {
                    _offered = _authorityHeld ? reading.Material.AuthorityDigest : null;
                }

                WithdrawBeforeAChange();
                ShowOutstanding(OutstandingCodes(DateTimeOffset.UtcNow));
            }
            catch (Exception error) when (Expected.OfCustomData(error)
                                          || Expected.OfCryptography(error)
                                          || Expected.OfUserInterface(error))
            {
                _log.Error("the authority could not be described", error);
                _status.Text = "The authority could not be read.";
                Draw(null);
                _detail.Text = Clipped.Message(error.Message);
                _create.Enabled = false;
                _recreate.Enabled = false;
                _delete.Enabled = false;
                _seal.Enabled = false;
                _start.Enabled = false;
                _invite.Enabled = false;
                _storeNotice = null;
                _copy.Enabled = !string.IsNullOrEmpty(_token.Text);
                _ticking.Stop();
            }
        }

        /// <summary>
        /// The clients page, the profiles page, the Assignments page and the notice, from the same
        /// reading.
        /// </summary>
        /// <param name="named">
        /// The profiles the database names, from that reading: see <see cref="NamedProfiles"/>.
        /// </param>
        /// <param name="stored">The redraw's reading of the store, which the answers are read from, or null.</param>
        private void DescribeClients(
            AdmissionListing admitted, IDictionary<string, ClientReach> reaches, ICollection<string> named, StoreReading stored)
        {
            // Apart from the first page's catch, because a tab that failed to describe its
            // authority and went on showing the clients it listed a minute ago would be lying about
            // who can reach this database. Reading the records has its own refusal and answers
            // with nobody, and so does reading the profiles.
            //
            // Inside a catch of its own, though, because drawing is not reading a database: rows
            // and window handles fail for reasons of their own, and this runs on the click of every
            // button on the tab. An ordinary failure of drawing leaving here would leave a click
            // handler, whose `WindowHandlers` records it as a defect, where a sentence on the tab
            // is what it deserves.
            try
            {
                // No command on the store where nothing is written into it in the session, as the
                // first page turns its buttons off, `STORE.md` §636: no X on the clients page, and
                // neither the row that adds a name nor an X on the profiles page. And no command
                // about a name where the store cannot be judged, under several keys or in a form
                // the plugin does not read: the clients page lists nobody there and so offers
                // nothing, and the first page states why.
                var writable = _database == null || !_database.IsOpen || _database.Store.Unwritable == null;
                _clients.Writable = writable;
                _profiles.Writable = writable && admitted.Complete;
                var pending = _database as IPendingChanges;
                _clients.Waiting = pending != null && pending.Waiting;
                _assignments.Waiting = _clients.Waiting;
                var now = DateTimeOffset.UtcNow;
                _clients.Fill(admitted, reaches, named, StandingAnswers(admitted, stored, now));

                // The Assignments page from the same listing, so that it shows what the Clients
                // page shows, while it is in front or before the pages have a window: it reads
                // every certificate's end again, and it is drawn whenever it is brought forward.
                if (!_tabs.IsHandleCreated || InFront(GateTab.AssignmentsPageName))
                {
                    _assignments.Fill(admitted, reaches, named, now);
                }

                // The profiles page only while it is the page in front. It counts every rule in the
                // tree and every record, which on a large database is the slowest thing on the tab,
                // and like every page it is read again whenever it is brought forward. Drawn on
                // every redraw, it was counted for each button on the other two pages and twice as
                // the dialog was built, once by its own constructor and once by this panel's.
                if (ProfilesInFront)
                {
                    _profiles.Describe();
                }

                ShowNotice(OutstandingCodes(DateTimeOffset.UtcNow).Any);
            }
            catch (Exception error) when (Expected.OfUserInterface(error) || Expected.OfCustomData(error))
            {
                _log.Error("the tab could not be drawn", error);
            }
        }

        /// <summary>
        /// Why a code handed out now could not be redeemed, or nothing when it could.
        /// </summary>
        /// <remarks>
        /// **One band, whichever reason applies**, because they answer one question and the page
        /// is 449 by 314. Three kinds share it: an authority waiting for this dialog's OK, a store
        /// the gate answers a pairing `frozen` over, full or waiting for a compaction at OK, and a
        /// profile list waiting for OK. Each is shown, because a dead button with no sentence
        /// anywhere on the tab about it leaves the operator nothing to act on.
        ///
        /// The authority comes first, because it is the one that stops a code resolving at all.
        ///
        /// **A change waiting over a code still out is worded for that code.** The change takes back
        /// the code made on this dialog, and a code from an accepted dialog stays good, so whatever
        /// is still out is the second kind, and a program can pair with it before OK. Telling the
        /// operator to press OK and reopen the dialog to pair, over that code's countdown, denied
        /// a pairing that could happen at once.
        /// </remarks>
        private string InviteNotice(bool codeOut)
        {
            if (codeOut && _storeNotice == null && (AuthorityIsWaiting || ProfilesAreWaiting))
            {
                return GateTab.PendingCodeOutNotice;
            }

            // Against what the dialog is holding: a change that leaves an authority is one to pair
            // with once OK has landed it, and a delete is not.
            if (AuthorityIsWaiting)
            {
                // A seal changes no authority, and over a store with none it deletes none.
                var pending = _database as IPendingChanges;
                if (pending != null && pending.KeepWaiting)
                {
                    return GateTab.PendingKeepNotice;
                }

                if (pending != null && pending.SealWaiting)
                {
                    return _authorityHeld ? GateTab.PendingSealNotice : GateTab.PendingSealNoAuthorityNotice;
                }

                return _authorityHeld ? GateTab.PendingAuthorityNotice : GateTab.PendingDeleteNotice;
            }

            // Before a profile edit, since a full store stays full at OK.
            if (_storeNotice != null)
            {
                return _storeNotice;
            }

            return ProfilesAreWaiting ? GateTab.PendingProfilesNotice : string.Empty;
        }

        /// <summary>Puts the band over the invite button up to date, and hides it when empty.</summary>
        /// <remarks>
        /// Also from <see cref="ShowOutstanding"/>, because which sentence a change waiting gets
        /// turns on whether a code is out, and that changes on the clock as well as on a redraw.
        /// </remarks>
        private void ShowNotice(bool codeOut)
        {
            _notice.Text = InviteNotice(codeOut);
            _notice.Visible = _notice.Text.Length > 0;
        }

        /// <summary>
        /// Takes back the code made on this dialog while a profile edit or a change to the authority
        /// waits for its OK, as Cancel takes it back, and clears it from the box.
        /// </summary>
        /// <remarks>
        /// The operator's ruling of 2026-11-08, for the reason the invite button is dead while the
        /// edit waits: a client approved for a profile the operator is part way through removing
        /// is admitted to a name OK takes off the list, where it grants nothing. The dead button
        /// stopped a new code, and a code made before the edit stayed in the box, copyable and
        /// good, under a band telling the operator to press OK and reopen the dialog to pair. Over a
        /// change to the authority it paired a client whose certificate the same OK ends. A code
        /// made on an earlier dialog that was accepted is not this dialog's to take back.
        /// </remarks>
        private void WithdrawBeforeAChange()
        {
            var made = _invitations as PendingInvitations;
            if (made == null || !(ProfilesAreWaiting || AuthorityIsWaiting))
            {
                return;
            }

            if (made.Discard() > 0)
            {
                _token.Text = string.Empty;
                _log.Info("the invitation made on the " + GateName.OnATab +
                          " tab was withdrawn: a change waits for the dialog's OK");
            }
        }

        /// <summary>Whether a profile edit is buffered and the list is about to change under a client.</summary>
        /// <remarks>
        /// A pairing writes its approved names into the live store and saves, while the tab holds
        /// its acts about names until OK. Each act is composed again at OK against the store as it
        /// stands, so a name an approval added is not thrown away by OK. What is left is the
        /// direction nothing can decide: an operator who is part way through taking a profile out,
        /// and approves a client for it in the middle of that, presses OK and removes the name
        /// from the list, and the client is admitted to a profile that grants nothing anywhere.
        ///
        /// Separate from `AuthorityIsWaiting` rather than folded into it, because that one also
        /// decides whether the notice about invalidated invitations is shown, and a buffered
        /// profile name invalidates nothing.
        /// </remarks>
        public bool ProfilesAreWaiting
        {
            get
            {
                var pending = _database as IPendingChanges;
                return pending != null && pending.ProfilesWaiting;
            }
        }

        /// <summary>
        /// Whether the authority on screen is one the gate cannot see yet.
        /// </summary>
        /// <remarks>
        /// The clients page is the one place on this tab where waiting costs something, and it is
        /// not obvious from where the operator is standing: they created an authority, the first
        /// page says there is one, and a client pairing against the gate is answered out of the
        /// database KeePass is holding, which has not been told. Recreating counts for the same
        /// reason with a worse ending, since the certificate a client would be issued is one this
        /// dialog's OK is about to invalidate.
        /// </remarks>
        public bool AuthorityIsWaiting
        {
            get
            {
                var pending = _database as IPendingChanges;
                if (pending == null)
                {
                    return false;
                }

                return pending.AuthorityWaiting;
            }
        }

        /// <summary>
        /// Puts what is outstanding on the clients page: the line, the caption, the box and the
        /// copy button, and when the line next has to change.
        /// </summary>
        private void ShowOutstanding(Outstanding outstanding)
        {
            _invitation.Text = outstanding.Text;
            _invitation.Visible = outstanding.Text.Length > 0;

            // In the box rather than on the line over it, the operator's ruling of 2026-11-09: the
            // line stated what the empty box beside it already showed, on a page of 449 by 314.
            // **Only while nothing is out.** A code made on an earlier dialog is counted down on
            // the line and never shown again, so the box is empty then too, and a placeholder
            // there would deny the code the line is counting down.
            _token.Placeholder = outstanding.Any ? string.Empty : InvitationText.None;

            // Offering to renew a code only while there is one to renew: the first press
            // renews nothing, and the line just set says so.
            var caption = outstanding.Any ? GateTab.RenewInviteButtonText : GateTab.InviteButtonText;
            if (!string.Equals(_invite.Text, caption, StringComparison.Ordinal))
            {
                _invite.Text = caption;

                // The box beside it takes whatever width the button leaves, and that is worked
                // out in this panel's own layout, which a caption changing inside a row further
                // down is not guaranteed to reach.
                PerformLayout();
            }

            // A code that is no longer outstanding is a code that has been spent, has run out,
            // or belonged to an authority that has since been deleted or replaced. In every one
            // of those the box stops showing it: leaving it there put a code on screen beside a
            // line saying there is none, and the one on screen was the one that no longer
            // works, which is exactly the string somebody would copy and hand over.
            //
            // **Asked of the invitations rather than of the sentence.** Comparing the line
            // against one of the things it can say missed the other two, and the case it missed
            // by name was a deleted authority, where the box kept a code for something that no
            // longer exists.
            if (!outstanding.Any)
            {
                _token.Text = string.Empty;
            }

            // Last, and after the box has been settled. Copying needs something to copy, which
            // is a different question from whether a new invitation can be made, and reading it
            // before the line above left the button enabled over an empty box: pressing it then
            // did nothing at all, said nothing, and looked exactly like a clipboard failure.
            _copy.Enabled = !string.IsNullOrEmpty(_token.Text);

            ShowNotice(outstanding.Any);
            Schedule(outstanding);
        }

        /// <summary>
        /// Wakes the clients page when its line next changes, for as long as a code is out.
        /// </summary>
        /// <remarks>
        /// **The line counts down and the box empties on the clock, not only on a redraw.** It
        /// used to be worked out when the page was drawn and at no other time, so an operator who
        /// handed out a code and left the page in front was told it was good for ten more minutes
        /// at minute eleven, with the code in the box and the copy button alive: the gate had
        /// swept it by then and dropped every connection that used it, without a word. The line
        /// counts whole minutes rounding up, so it changes as what is left crosses a whole minute,
        /// and the code goes when nothing is left; the timer is set for the next of those and a
        /// moment more. It stops when nothing is outstanding and when the panel goes. What
        /// `AdmissionNotice` says against polling is about records, which only the writer can say
        /// have landed; nothing announces a clock.
        /// </remarks>
        private void Schedule(Outstanding outstanding)
        {
            _ticking.Stop();

            if (!outstanding.Any || outstanding.Expires == null)
            {
                return;
            }

            var left = outstanding.Expires.Value - DateTimeOffset.UtcNow;
            var next = TimeSpan.FromTicks(Math.Max(0, left.Ticks) % TimeSpan.TicksPerMinute);
            if (next <= TimeSpan.Zero)
            {
                next = TimeSpan.FromMinutes(1);
            }

            _ticking.Interval = (int)Math.Max(1, next.TotalMilliseconds + Late.TotalMilliseconds);
            _ticking.Start();
        }

        /// <summary>
        /// How long after a line's change or a code's end the page wakes, so that what it reads
        /// then is on the far side of it.
        /// </summary>
        private static readonly TimeSpan Late = TimeSpan.FromMilliseconds(200);

        /// <summary>
        /// Brings the invitation band up to date with the clock. What the timer does, and public
        /// for the reason every button's work is: a test cannot wait on a timer that no message
        /// loop is running.
        /// </summary>
        /// <remarks>
        /// Asks the invitations again, which is memory, and not the database: the authority's
        /// digest is kept from the last reading.
        /// </remarks>
        public void Tick()
        {
            _ticking.Stop();

            if (IsDisposed || Disposing)
            {
                return;
            }

            try
            {
                ShowOutstanding(OutstandingCodes(DateTimeOffset.UtcNow));
            }
            catch (Exception error) when (Expected.OfUserInterface(error))
            {
                _log.Warn("the invitation on the clients page could not be brought up to date: " + error.Message);
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            Tick();
        }

        /// <summary>
        /// What the clients page says about outstanding codes, and whether there is one at all.
        /// </summary>
        /// <remarks>
        /// Two answers rather than one sentence, because the caller has to decide whether the box
        /// may go on showing a code and cannot work that out by reading the sentence: three
        /// different ones mean "nothing is outstanding", and testing for one of them missed the
        /// other two. Against what the last reading found, kept in <see cref="_offered"/>.
        /// </remarks>
        private Outstanding OutstandingCodes(DateTimeOffset now)
        {
            if (_invitations == null || _service == null)
            {
                return new Outstanding(string.Empty, false, null);
            }

            if (_offered == null)
            {
                return new Outstanding(InvitationText.NoAuthority, false, null);
            }

            var live = _invitations.For(_offered);
            if (live == null || live.Count == 0)
            {
                return new Outstanding(InvitationText.For(live, now), false, null);
            }

            var soonest = live.Min(invitation => invitation.Expires);
            return new Outstanding(InvitationText.For(live, now), true, soonest);
        }

        /// <summary>
        /// What the tab says about outstanding codes, whether any of them is live, and when the
        /// soonest of them runs out.
        /// </summary>
        private sealed class Outstanding
        {
            private readonly string _text;
            private readonly bool _any;
            private readonly DateTimeOffset? _expires;

            public Outstanding(string text, bool any, DateTimeOffset? expires)
            {
                _text = text ?? string.Empty;
                _any = any;
                _expires = expires;
            }

            public string Text
            {
                get { return _text; }
            }

            public bool Any
            {
                get { return _any; }
            }

            /// <summary>When the soonest outstanding code runs out, or null when none is out.</summary>
            public DateTimeOffset? Expires
            {
                get { return _expires; }
            }
        }

        /// <summary>
        /// A record landed in some database, so what this tab draws from the records is stale.
        /// </summary>
        /// <remarks>
        /// Raised on the user interface thread, inside the write it follows, so this reads the
        /// database and redraws directly rather than marshaling.
        ///
        /// **Disposal is the only thing asked about**, and a window existing is deliberately not:
        /// `Describe` is what the constructor itself ends with, long before there is a handle, so
        /// a panel that has not been shown yet reads and draws exactly as one that has. Asking for
        /// a handle here meant the redraw was skipped for any tab built and not yet displayed.
        ///
        /// The whole tab rather than the clients page alone, because a pairing writes a profile
        /// name beside the record whenever it approved one this database did not have, so the
        /// profiles page is stale in exactly the same moment: it is drawn again here when it is the
        /// page in front, and when it is brought forward otherwise, like every page. Nothing here is
        /// typed into by the operator: `ProfileList.Describe` rebuilds its grid and leaves the name
        /// box alone.
        /// </remarks>
        private void OnAdmitted(object sender, EventArgs e)
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            try
            {
                Describe();
            }
            catch (Exception error) when (Expected.OfUserInterface(error)
                                          || Expected.OfCustomData(error))
            {
                // A tab that could not redraw is a tab an operator can bring forward again. The
                // record is already written and the client is already being answered.
                _log.Warn("the tab could not be redrawn after a record landed: " + error.Message);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // First, and not conditional on anything below it. This tab lives as long as the
                // dialog it is injected into and the notice lives as long as the plugin, so a
                // subscription left behind is a disposed control handed an event on the next
                // pairing, for every settings dialog the operator ever opened.
                if (_admissions != null)
                {
                    _admissions.Landed -= OnAdmitted;
                }

                // KeePass's dialog outlives nothing here, but its tab strip is not ours to leave a
                // handler on.
                if (_dialogTabs != null)
                {
                    _dialogTabs.SelectedIndexChanged -= OnDialogTabChanged;
                    _dialogTabs = null;
                }

                if (_valueFont != null)
                {
                    _valueFont.Dispose();
                }

                if (_tokenFont != null)
                {
                    _tokenFont.Dispose();
                }

                // A `ToolTip` is a component rather than a control, so it is not in `Controls` and
                // nothing disposes it for us. The timer is one too, and stopping it is what keeps a
                // tick from arriving at a panel that has gone.
                if (_tips != null)
                {
                    _tips.Dispose();
                }

                _ticking.Stop();
                _ticking.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Gives the invitation box a monospaced font at the panel's new size, and the facts'
        /// values a bold font at that size.
        /// </summary>
        /// <remarks>
        /// Both fonts are the panel's own, and a font set on a control is not a font it inherits:
        /// built once, each stayed at the size the panel had in its constructor while everything
        /// around it followed the panel's font. A panel is given a larger font by a dialog whose
        /// font is not the system's, as the page is attached, and by the scaled fit test, which
        /// measured the row holding the box with the box at the unscaled size nobody sees, and the
        /// facts with bold values smaller than the names beside them. Nothing happens before the
        /// box exists, because the constructor sets properties that lay the panel out.
        /// </remarks>
        protected override void OnFontChanged(EventArgs e)
        {
            WindowHandlers.Run("the KPG tab could not take its new font", () =>
            {
                base.OnFontChanged(e);

                if (_token == null)
                {
                    return;
                }

                TakeCodeFont();

                // The values already drawn as well as those drawn next, since a reading draws the
                // table again and a change of font draws nothing.
                var was = _valueFont;
                _valueFont = new Font(Font, FontStyle.Bold);
                foreach (var value in _facts.Controls.Cast<Control>()
                             .Where(control => ReferenceEquals(control.Font, was)).ToList())
                {
                    value.Font = _valueFont;
                }

                was.Dispose();
            });
        }

        /// <summary>
        /// The family the invitation code is asked for in: Consolas, unless a test names another.
        /// </summary>
        /// <remarks>
        /// **A seam for measuring the fallback.** <see cref="CodeFont"/> falls back to the generic
        /// monospaced family where the family asked for is not installed, and every machine the
        /// fit tests run on has Consolas, so what the tab looks like without it was worked out in a
        /// remark and measured by nothing. Naming a family no machine has is how `GateTabFitsTests`
        /// lays the tab out in the font a Windows without Consolas shows the code in.
        /// </remarks>
        internal string CodeFamily
        {
            get
            {
                return _codeFamily;
            }

            set
            {
                _codeFamily = value;
                TakeCodeFont();
            }
        }

        /// <summary>Gives the invitation box its monospaced font, at the panel's size.</summary>
        private void TakeCodeFont()
        {
            var before = _tokenFont;
            _tokenFont = CodeFont(_codeFamily, Font.Size);
            _token.Font = _tokenFont;

            if (before != null)
            {
                before.Dispose();
            }
        }

        /// <summary>
        /// Keeps everything inside the width the tab actually has, whatever that turns out to be.
        /// </summary>
        /// <remarks>
        /// Wrapping labels are given a maximum width rather than a fixed one, so they grow
        /// downwards instead of sideways, and the token box takes the width left beside its button,
        /// or a line of its own under the button where a whole code does not fit beside it.
        /// Sizes are read from the panel rather than written into it, because a number chosen here
        /// is a number that is wrong at another font size, another display scaling, or on a KeePass
        /// whose dialog is not the size this one is.
        /// </remarks>
        protected override void OnLayout(LayoutEventArgs e)
        {
            WindowHandlers.Run("the KPG tab could not be laid out", () =>
            {
                // A layout is the first thing this panel is told once its page is on a tab strip,
                // whichever of the two was put where first.
                WatchDialogTabs();
                FitToWidth();
                base.OnLayout(e);
            });
        }

        private void FitToWidth()
        {
            // Setting a property in the constructor lays the panel out before it has been built,
            // so this runs at least once with nothing to fit.
            if (_tabs == null)
            {
                return;
            }

            foreach (var label in _wrapping)
            {
                var width = RoomAround(label) - label.Margin.Horizontal;

                // Only when it changes: assigning this asks for another layout pass.
                if (width > 0 && label.MaximumSize.Width != width)
                {
                    label.MaximumSize = new Size(width, 0);
                }
            }

            if (_token != null && _invite != null && _copy != null)
            {
                // Square, and as tall as the box it sits beside, so the row reads as one thing.
                // Taken from the box rather than written down, because a text box is as tall as the
                // font makes it.
                var side = _token.Height;
                if (side > 0 && (_copy.Width != side || _copy.Height != side))
                {
                    _copy.Size = new Size(side, side);
                }

                var available = RoomAround(_inviting) - _inviting.Margin.Horizontal;
                var code = CodeWidth();

                var line = available
                           - _copy.Width - _copy.Margin.Horizontal
                           - _token.Margin.Horizontal;
                var beside = line - _invite.Width - _invite.Margin.Horizontal;

                // **Under the button where a whole code does not fit beside it.** In Consolas it
                // fits at every scaling `GateTabFitsTests` measures. In the family a Windows
                // without Consolas falls back to, it does not at 100 percent while the button
                // reads "Renew invite", which is whenever there is a code in the box, and the row
                // ran 12 pixels past the page. A line of its own gives the box the page's width.
                var under = beside < code;
                if (_inviting.GetFlowBreak(_invite) != under)
                {
                    // Both, since a row that does not wrap takes no notice of a break.
                    _inviting.WrapContents = under;
                    _inviting.SetFlowBreak(_invite, under);
                }

                // **Never narrower than a whole code.** Where even a line of its own is too
                // narrow, the row runs past the page, which that test sees, rather than the box
                // cutting the code off, which no test saw: at 100 percent the last character was
                // missing whenever there was a code in the box.
                var width = Math.Max(under ? line : beside, code);

                if (width > 0 && _token.Width != width)
                {
                    _token.Width = width;
                }
            }
        }

        /// <summary>
        /// How much width whatever this control sits on really offers.
        /// </summary>
        /// <remarks>
        /// Asked of the page, or of the panel above the pages, rather than of the band the control
        /// happens to be in. A `FlowLayoutPanel` that sizes itself to its content reports the width
        /// of that content, so a band docked to the top of a page answers with how wide it is
        /// rather than with how wide it may be. Everything measured against that comes out narrow,
        /// and it is visible rather than subtle: labels wrap after a few words and the invitation
        /// box shrinks until a code cannot be read out of it.
        /// </remarks>
        private int RoomAround(Control control)
        {
            for (var at = control.Parent; at != null; at = at.Parent)
            {
                var page = at as TabPage;
                if (page != null)
                {
                    return page.ClientSize.Width - page.Padding.Horizontal;
                }

                if (ReferenceEquals(at, this))
                {
                    return ClientSize.Width - Padding.Horizontal;
                }
            }

            return 0;
        }

        /// <summary>
        /// One of the pages inside the KPG tab, inset so its content does not touch the border the
        /// tab control draws around it.
        /// </summary>
        private static TabPage NewPage(string name, string text)
        {
            return new TabPage
            {
                Name = name,
                Text = text,
                UseVisualStyleBackColor = true,

                // Inset at the sides only. The border the tab control draws is what the content
                // has to keep off, and vertically the strip above and the frame below already do
                // that: a second helping of the panel's own padding, top and bottom, was sixteen
                // pixels of the tab spent on nothing, on the one control here that has none to
                // spare.
                //
                // Nothing at the top, because the first thing on every page carries a gap of its
                // own and the two together are one inset asked for twice. The Certificate
                // Authority page is the tallest thing this tab has to hold and was over its room
                // by exactly those two pixels.
                Padding = new Padding(Spacing.Gap, 0, Spacing.Gap, Spacing.Tight),

                // Same rule as the tab itself. What is on a page has to fit the page.
                AutoScroll = false
            };
        }

        /// <summary>A stack of things, one under the next, that never wraps and never scrolls.</summary>
        private static FlowLayoutPanel NewColumn(string name, DockStyle dock)
        {
            return new FlowLayoutPanel
            {
                Name = name,
                Dock = dock,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false,

                // A band docked to an edge has to say how tall it is; one that fills does not, and
                // measuring it would fight whatever it was given.
                AutoSize = dock != DockStyle.Fill,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
        }

        private static FlowLayoutPanel NewRow(string name, Padding margin)
        {
            return new FlowLayoutPanel
            {
                Name = name,
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Margin = margin
            };
        }

        private Label NewTextLabel(string name, Padding margin, string text = "")
        {
            var label = new TextLabel
            {
                Name = name,
                Text = text,
                AutoSize = true,
                Margin = margin
            };

            _wrapping.Add(label);
            return label;
        }

        private static Button NewButton(string name, string text, EventHandler onClick)
        {
            var button = new Button
            {
                Name = name,
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, Spacing.Gap, 0)
            };

            button.Click += (sender, e) => WindowHandlers.Run(
                "\"" + text + "\" on the KPG tab could not be carried out", () => onClick(sender, e));
            return button;
        }

        /// <summary>
        /// The font an invitation code is shown in, asked for in a family and at a size.
        /// </summary>
        /// <remarks>
        /// **Consolas where it is installed, and the generic monospaced family where it is not.**
        /// Both are monospaced, which is what the box needs, and Consolas is narrower, which is
        /// what the row needed. In Courier New, the generic family on Windows, a code at the size
        /// of the rest of the page is 301 pixels wide at 100 percent, and the box beside "Renew
        /// invite" has 294 inside its frame, so the box goes under the button there, as
        /// `FitToWidth` sets out. Consolas sets the same code in 258, and it tells `0` from `O` and
        /// `1` from `l` and `I`, which a code read off the screen needs and Courier New barely
        /// does.
        ///
        /// **Asked for by name and checked**, because GDI+ answers a family it does not have with
        /// Microsoft Sans Serif rather than a refusal, and a proportional code is what this font is
        /// here to prevent. Windows has shipped Consolas since Vista.
        /// </remarks>
        private static Font CodeFont(string family, float size)
        {
            // codeql[cs/missed-using-statement] disposed only when it is not kept, which no `using` can do
            var font = new Font(family, size, FontStyle.Regular);

            // Let go of on every way out but the return, a throw while GDI+ is asked for the name
            // among them.
            var handedOver = false;
            try
            {
                if (string.Equals(font.Name, family, StringComparison.OrdinalIgnoreCase))
                {
                    handedOver = true;
                    return font;
                }
            }
            finally
            {
                if (!handedOver)
                {
                    font.Dispose();
                }
            }

            return new Font(FontFamily.GenericMonospace, size, FontStyle.Regular);
        }

        /// <summary>The family a code is asked for in unless a test names another.</summary>
        private const string PreferredCodeFamily = "Consolas";

        /// <summary>
        /// How wide the box has to be to show a whole code, its frame included.
        /// </summary>
        /// <remarks>
        /// Measured the way a text box measures its own text, and in the box's own font, so that it
        /// follows the font to whatever size the panel is given. Any forty-three characters will do,
        /// since the font is monospaced.
        /// </remarks>
        private int CodeWidth()
        {
            var code = TextRenderer.MeasureText(
                new string('W', PairingToken.TextLength),
                _token.Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            return code.Width + _token.Width - _token.ClientSize.Width;
        }

        /// <summary>
        /// Draws the widest facts the table can ever hold, which this database does not.
        /// </summary>
        /// <remarks>
        /// For measurement. What has to fit the tab is the longest each value can ever be, and a
        /// database created a moment ago holds none of them. The next reading replaces whatever is
        /// put here, so this cannot leave anything on screen that outlives it.
        ///
        /// **Composed here, in the font the values are drawn in**, because the widest fingerprint
        /// is a question about that font: <see cref="AuthorityDescription.LongestFacts"/> spells it
        /// in whichever digit is widest there.
        /// </remarks>
        public void DrawLongestFacts()
        {
            Draw(AuthorityDescription.LongestFacts(_valueFont));
        }

        /// <summary>
        /// Puts the facts into the table, replacing whatever was there.
        /// </summary>
        /// <remarks>
        /// Rebuilt rather than updated in place, because the number of rows changes with what the
        /// database holds and a table that kept a row from the last reading would be showing a fact
        /// about an authority that has since been deleted.
        ///
        /// The value is bold and the name is not. One of the two columns is what somebody came to
        /// read, and which one it is should not have to be worked out.
        /// </remarks>
        private void Draw(IReadOnlyList<Fact> facts)
        {
            _facts.SuspendLayout();

            try
            {
                var old = new List<Control>();
                foreach (Control child in _facts.Controls)
                {
                    old.Add(child);
                }

                _facts.Controls.Clear();
                _facts.RowStyles.Clear();
                _facts.RowCount = 0;

                foreach (var control in old)
                {
                    control.Dispose();
                }

                if (facts == null)
                {
                    return;
                }

                _facts.RowCount = facts.Count;

                for (var at = 0; at < facts.Count; at++)
                {
                    _facts.Controls.Add(NewFactLabel(facts[at], false), 0, at);
                    _facts.Controls.Add(NewFactLabel(facts[at], true), 1, at);
                }
            }
            finally
            {
                _facts.ResumeLayout();
            }
        }

        private Label NewFactLabel(Fact fact, bool value)
        {
            var label = new TextLabel
            {
                Name = fact.ControlName(value),
                Text = value ? fact.Value : fact.Name,
                AutoSize = true,

                // Enough of a gap between the columns to read as two, and none above or below: the
                // rows are one line each, and leading between them costs height the tab does not
                // have to spare.
                //
                // The panel's own inset, which `Spacing` makes the same amount, rather than the
                // constant: this row is built on every reading, after the page was scaled to its
                // dialog, and a scaling reaches only the controls that are already there. The inset
                // was one of those.
                Margin = value ? new Padding(0) : new Padding(0, 0, Padding.Left, 0)
            };

            // The name keeps the font it inherits, which follows the panel's. Set to the panel's
            // font as it was, it stayed at that size through any later change.
            if (value)
            {
                label.Font = _valueFont;
            }

            return label;
        }

        /// <summary>
        /// The authority as the database holds it now, or null when there is no database to read.
        /// </summary>
        /// <remarks>
        /// **Asked of the database, not of the store it hands out.** The database can be gone by
        /// now: KeePass locks or closes it while this dialog is open, which is a state
        /// `PendingDatabase.Apply` names and answers. What that leaves is a store over nothing,
        /// never a null one, because every implementation here builds one on demand and the tab's
        /// own buffer wraps whatever that answers with. Reading through it finds no keys, which
        /// reads exactly like a database that has no authority yet, so the tab offered Create for a
        /// database that was not there. `IsOpen` is the question with an answer, and
        /// `AdmittedClients` and `Revoke` were already asking it.
        /// </remarks>
        private AuthorityReading Read()
        {
            return _service == null || !_database.IsOpen ? null : _service.Read();
        }

        /// <summary>What the first page says, from the redraw's one reading.</summary>
        /// <remarks>
        /// The listing itself rather than its records: whether it could be made at all is what
        /// tells a database that admitted nobody from one this could not read, and the two say
        /// opposite things to an operator deciding whether to recreate the authority. And how far
        /// each record gets with the gate, so that the expiry warnings count the records the
        /// clients page lists as clients and no others.
        /// </remarks>
        private static AuthorityDescription DescribeNow(
            AuthorityReading reading, AdmissionListing admitted, IDictionary<string, ClientReach> reaches)
        {
            return reading == null
                ? AuthorityDescription.NoDatabase()
                : AuthorityDescription.Of(reading, admitted, reaches, DateTimeOffset.UtcNow);
        }

        /// <summary>
        /// How many clients recreating or deleting the authority cuts off, read now rather than
        /// remembered: each client that gets in once, by its client key, judged by
        /// `ClientReaches` as the clients page judges its rows.
        /// </summary>
        /// <remarks>
        /// A client that renewed holds two admissions until it gives the older certificate up, and
        /// was counted as two clients that would have to pair again; two programs that paired
        /// under one name are two clients, and counted by name were a single client. A store that
        /// cannot be judged lists nobody, and so counts nobody.
        ///
        /// This reads every admission and the whole authority to get one integer, which parses
        /// both stored PKCS#12 blobs and asks the anchor pin about every admission. Caching it from
        /// the last `Describe` was tried and reverted: a panel can be asked to confirm before it
        /// has ever described itself, and the number would then be zero in a sentence telling the
        /// operator what they are about to lose. A wrong count there is worse than a slow count.
        ///
        /// **It is not cheap, and this remark used to say it was**: a quarter of a millisecond,
        /// counting the two imports alone, while Windows imported the blobs. Measured whole, a
        /// read of the authority was about 44 milliseconds then on the machine the review ran on,
        /// and is about 4 now that Bouncy Castle parses them. Either is the right price for one
        /// press of Recreate or Delete, which is when this runs. What was not affordable was the
        /// redraw reading the authority three times and asking about every record each time, and
        /// `Describe` reads it once and keeps what the pin answered.
        /// </remarks>
        private int CountRecords()
        {
            if (_database == null || !_database.IsOpen)
            {
                return 0;
            }

            // The clients that get in, judged as the clients page judges its rows, by the single
            // count of `ClientReaches.Admitted`: while several authorities wait to be chosen
            // between, a client of any of them is counted, since choosing would keep it and this
            // keeps none.
            try
            {
                using (var reading = _database.Store.Read())
                {
                    return ClientReaches.Admitted(reading, DateTimeOffset.UtcNow);
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Error("the admitted clients could not be read", error);
                return 0;
            }
        }

        private void OnCreate(object sender, EventArgs e)
        {
            CreateAuthority();
        }

        private void OnRecreate(object sender, EventArgs e)
        {
            RecreateAuthority();
        }

        private void OnDelete(object sender, EventArgs e)
        {
            DeleteAuthority();
        }

        private void OnChoose(object sender, EventArgs e)
        {
            ChooseAuthority();
        }

        private void OnSeal(object sender, EventArgs e)
        {
            SealAgain();
        }

        private void OnStartAgain(object sender, EventArgs e)
        {
            StartStoreAgain();
        }

        private void OnInvite(object sender, EventArgs e)
        {
            InviteClient();
        }

        /// <summary>
        /// What the list revokes through: the revocation is held, and the tab is read again so the
        /// count on the authority page stops naming a client that is no longer admitted.
        /// </summary>
        private string RevokeAndDescribe(string clientKey)
        {
            var refused = Revoke(clientKey);
            if (refused == null)
            {
                Describe();
            }

            return refused;
        }

        /// <summary>
        /// What the list takes a certificate away through: the act is held, and the tab is read
        /// again so the page shows the client's other certificates as OK would leave them.
        /// </summary>
        private string TakeAwayAndDescribe(string admissionKey)
        {
            var refused = TakeAway(admissionKey);
            if (refused == null)
            {
                Describe();
            }

            return refused;
        }

        /// <summary>
        /// What the list lifts a standing answer through: the lift is held in what the dialog
        /// holds, and the tab is read again so the row shows what OK would leave.
        /// </summary>
        private string AllowRenewalAndDescribe(string clientKey)
        {
            var refused = AllowRenewal(clientKey);
            if (refused == null)
            {
                Describe();
            }

            return refused;
        }

        /// <summary>
        /// Each listed client's standing answer to its renewals, by client key, asked as the gate
        /// asks it: the store's first, then this session's. A client with none is absent, and so
        /// is one whose day has come.
        /// </summary>
        /// <remarks>
        /// **Read through what the dialog holds**, so an answer lifted on the page and waiting for
        /// OK is already gone from it, and an answer the renewal dialog gave meanwhile that the
        /// press was not shown is back, `STORE.md` §627.
        ///
        /// **Nothing is logged here about an answer that is lost or does not read.** Each refuses
        /// forever, as the gate answers it, and the gate names the cause in the log every time it
        /// answers; this runs on every redraw, and telling it again on each would bury the line
        /// that matters.
        ///
        /// Public, and given the moment, like `Reaches`: what the page shows on each client's row
        /// is a decision worth testing without a control tree to walk.
        /// </remarks>
        public IDictionary<string, ClientAnswer> StandingAnswers(AdmissionListing admitted, DateTimeOffset now)
        {
            return StandingAnswers(admitted, null, now);
        }

        /// <summary>The same, from a reading of the store the caller holds, or from a reading of its own where it holds none.</summary>
        private IDictionary<string, ClientAnswer> StandingAnswers(AdmissionListing admitted, StoreReading stored, DateTimeOffset now)
        {
            var answers = new Dictionary<string, ClientAnswer>(StringComparer.Ordinal);
            if (_database == null || !_database.IsOpen || admitted == null)
            {
                return answers;
            }

            var clients = admitted.Records.Select(record => record.ClientKey).Where(CertificateDigest.IsDigest)
                .Distinct(StringComparer.Ordinal).ToList();
            if (clients.Count == 0)
            {
                return answers;
            }

            try
            {
                using (var own = stored == null ? _database.Store.Read() : null)
                {
                    var reading = stored ?? own;
                    foreach (var client in clients)
                    {
                        var answer = StoredRenewals.Of(reading.InForce, client);
                        if (answer.Refuses(now))
                        {
                            answers[client] = new ClientAnswer(
                                answer.Answer, answer.Cause == RenewalCause.Lost, answer.Cause == RenewalCause.Unreadable);
                            continue;
                        }

                        var session = _sessionRefusals == null ? null : _sessionRefusals.Answer(client);
                        if (session != null)
                        {
                            answers[client] = new ClientAnswer(session, false, false);
                        }
                    }
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                // Shown as none rather than guessed at: the gate reads the same store when it is
                // asked, and answers from what it finds there, which this page cannot change.
                _log.Warn("the standing answers to renewals could not be read: " + error.Message);
            }

            return answers;
        }

        /// <summary>
        /// Lift every standing answer that refuses a client's renewals, so that its next renewal
        /// raises the dialog again. Answers with why it could not, or null when it did.
        /// </summary>
        /// <remarks>
        /// **It waits for the dialog's OK, like a revocation.** A stored answer, forever, until a
        /// date, lost or unreadable, is lifted by an act the dialog's buffer holds, a version `ask`
        /// naming each standing and lost version of the client's answer the page shows now,
        /// `RenewalActs.Lift`, and composed again at OK: an answer that arrived under the dialog
        /// and that the press was not shown stands at OK, and refuses. This session's is taken
        /// away in what the dialog holds of the plugin's memory. Both land when the dialog is
        /// accepted, and Cancel leaves the gate refusing as it did.
        ///
        /// **Both, where both stand**, as after a merge brings in another copy's answer, or a file
        /// holding a stored answer is opened again: the gate asks the store's first and the
        /// session's after it, so lifting one alone would leave the client refused by the other and
        /// the row red after the press. **A stored
        /// answer that cannot be lifted lifts nothing**, where the store takes no write in the
        /// session among it, `STORE.md` §636, and the reason is the answer.
        ///
        /// By client key, as a revocation is, because an answer is about the client, every
        /// certificate it holds.
        /// </remarks>
        public string AllowRenewal(string clientKey)
        {
            if (!CertificateDigest.IsDigest(clientKey))
            {
                return "there is no client to allow";
            }

            if (_database == null || !_database.IsOpen)
            {
                return "the database is not open";
            }

            bool stored;
            try
            {
                using (var reading = _database.Store.Read())
                {
                    stored = StoredRenewals.Of(reading.InForce, clientKey).Refuses(DateTimeOffset.UtcNow);
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Error("a standing answer to a renewal could not be read", error);
                return error.Message;
            }

            // With neither, the renewals are allowed already, as where the day an answer named has
            // come since the page was drawn.
            var session = _sessionRefusals != null && _sessionRefusals.Answer(clientKey) != null;
            if (stored)
            {
                // Nothing logged here: the lift waits for the dialog's OK, which logs what it
                // lands, and a line at the press stayed in the log after a Cancel that lifted
                // nothing.
                var refused = Hold("a lift of a standing answer", reading =>
                {
                    var standing = StoredRenewals.Of(reading.InForce, clientKey);
                    return RenewalActs.Lift(reading, clientKey, standing.Standing, standing.Lost);
                });
                if (refused != null)
                {
                    return refused;
                }
            }

            if (session)
            {
                _sessionRefusals.Lift(clientKey);
            }

            return null;
        }

        /// <summary>
        /// Every client this database's store admits, newest first, read through what the dialog
        /// holds, so that a client revoked on the page and waiting for OK is already gone from it.
        /// </summary>
        /// <remarks>
        /// Public, and separate from the list that shows it, because what the operator is shown is
        /// a decision worth testing on its own, without a control tree to walk to reach it.
        /// </remarks>
        public AdmissionListing AdmittedClients()
        {
            return Listed(StoreAdmissions.Listing);
        }

        /// <summary>
        /// The same, as it would stand were the authority of this `id` kept, which is what a
        /// candidate among several authorities is judged by.
        /// </summary>
        private AdmissionListing ClientsUnder(string authority)
        {
            return Listed(reading => StoreAdmissions.Listing(reading, authority));
        }

        private AdmissionListing Listed(Func<StoreReading, AdmissionListing> list)
        {
            if (_database == null || !_database.IsOpen)
            {
                // Read rather than unreadable: there is no database to have admitted anybody,
                // and the tab says that in its own words on the page above this one.
                return new AdmissionListing(Array.Empty<AdmissionRecord>(), true);
            }

            try
            {
                using (var reading = _database.Store.Read())
                {
                    return list(reading);
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Error("the admitted clients could not be read", error);
                return new AdmissionListing(Array.Empty<AdmissionRecord>(), false);
            }
        }

        /// <summary>
        /// The profiles this database names, which the clients page marks every other held
        /// profile against.
        /// </summary>
        /// <remarks>
        /// From the reading the redraw made of the tab's own store, so a removal waiting for OK is
        /// shown as it will be once OK is pressed, the way everything else on the tab is, and the
        /// store is not read again for it. A store that could not be read names nothing, which
        /// marks every held profile, because that is what the gate grants then: nothing. Null where
        /// no database was read.
        /// </remarks>
        /// <param name="stored">The redraw's reading of the store, or null.</param>
        /// <param name="read">
        /// Whether the redraw read a database, whose store could not be read where no reading came
        /// of it.
        /// </param>
        private static ICollection<string> NamedProfiles(StoreReading stored, bool read)
        {
            if (!read)
            {
                return null;
            }

            return new HashSet<string>(ProfileNames.Of(stored).Names, StringComparer.Ordinal);
        }

        /// <summary>
        /// How far each of those records' certificates gets with the gate before the gate looks
        /// at the record itself, by admission key.
        /// </summary>
        /// <remarks>
        /// **Asked in the gate's order, through the gate's own questions.** `ClientCredentials`
        /// pins the anchor, then asks for client authentication, then the dates, and only then
        /// looks the record up, so a certificate any of the first three refuses is refused
        /// whatever its record says. The clients page asked the first alone, and a record
        /// carrying this authority's own host certificate, or a certificate not valid yet, was
        /// listed as a client admitted until next year: a page promising access nobody has. Such
        /// records arrive by a recreate or a delete landing while a pairing does, by a merge or a
        /// partial restore carrying records past the authority that made sense of them, by a file
        /// edited by hand, and, for the dates, by a clock that is wrong on one of two machines
        /// sharing a file. The last date, the end, is the one the list shows, and it says
        /// "expired" through `CertificateValidity` as the gate does.
        ///
        /// **An absent, damaged or undecided authority makes every record a stranger**, and that
        /// is an answer rather than a gap: nothing is served for such a database at all, so no
        /// record in it reaches anything. The first page says the same in words, and the two
        /// agreeing is the point.
        ///
        /// **Every answer the pin gives is one**, about the certificate rather than the machine.
        /// While a chain engine answered, a locked down machine store or a CryptoAPI that would not
        /// load could leave it unable to answer at all, and such a record was asked the other
        /// questions rather than called foreign, since that points the operator at Recreate. The
        /// pin asks nothing of the machine now.
        ///
        /// Public, like the listing it judges, because what the operator is shown is worth testing
        /// without a control tree to walk to reach it.
        /// </remarks>
        public IDictionary<string, ClientReach> Reaches(AdmissionListing listing)
        {
            using (var reading = Read())
            {
                return Reaches(listing, reading, DateTimeOffset.UtcNow);
            }
        }

        /// <summary>The same, against a reading the caller already holds.</summary>
        private IDictionary<string, ClientReach> Reaches(
            AdmissionListing listing, AuthorityReading reading, DateTimeOffset now)
        {
            var reaches = new Dictionary<string, ClientReach>(StringComparer.Ordinal);

            if (_service == null || listing == null || listing.Records.Count == 0)
            {
                return reaches;
            }

            var authority = reading != null && reading.IsPresent ? reading.Material.Authority : null;
            var digest = authority == null ? null : reading.Material.AuthorityDigest;

            if (!string.Equals(digest, _judgedBy, StringComparison.Ordinal))
            {
                _judged.Clear();
                _judgedBy = digest;
            }

            foreach (var record in listing.Records)
            {
                if (record == null)
                {
                    continue;
                }

                reaches[record.AdmissionKey] = Reach(record, authority, now);
            }

            return reaches;
        }

        /// <summary>What the gate asks of one record's certificate before the record, in its order.</summary>
        /// <remarks>
        /// **A record that cannot be asked about is answered for itself**, as the stranger the gate
        /// answers the same certificate with, since `ClientCredentials.For` refuses whatever it
        /// cannot check. It used to end the whole list: one try around every record, so the one
        /// that threw and every record after it had no answer, and the page shows a record with no
        /// answer as a client admitted until its date. A certificate whose extended key usage will
        /// not decode passes the pin, which reads no usage, and throws from the usage check, and
        /// behind it this authority's own host certificate and a foreign authority's client were
        /// listed as clients that worked. The answer is kept with the rest, being as much a matter
        /// of the two certificates, so the log names the record once for each authority rather
        /// than at every redraw.
        /// </remarks>
        private ClientReach Reach(AdmissionRecord record, X509Certificate2 authority, DateTimeOffset now)
        {
            try
            {
                using (var certificate = record.Certificate())
                {
                    ClientReach judged;
                    if (!_judged.TryGetValue(record.AdmissionKey, out judged))
                    {
                        judged = ClientReaches.Issued(certificate, authority);
                        _judged[record.AdmissionKey] = judged;
                    }

                    return ClientReaches.Dated(judged, certificate, now);
                }
            }
            catch (Exception error) when (Expected.OfCryptography(error) || Expected.OfCustomData(error))
            {
                _log.Error("an admitted client could not be checked against this authority: " +
                           CertificateDigest.Shorten(record.AdmissionKey), error);
                _judged[record.AdmissionKey] = ClientReach.Stranger;
                return ClientReach.Stranger;
            }
        }

        /// <summary>
        /// Revoke a client, every certificate it holds, answering with why it could not or null
        /// when it did, `STORE.md` §615.
        /// </summary>
        /// <remarks>
        /// **This waits the way every other button on this tab waits**, which is to say it goes
        /// into what the dialog is holding and reaches the database when the dialog is accepted.
        /// A revocation that acted at once would be the one gesture on this tab behaving
        /// differently from the rest, and the one that loses a disagreement like that is always the
        /// one somebody assumed.
        ///
        /// **The cost of that is worth naming.** Immediacy is something a security control would
        /// rather have: an operator who revokes a client and then leaves the dialog open has taken
        /// nothing away. What it buys is one model for the whole tab, and a Cancel that means
        /// Cancel.
        ///
        /// **An act of the plugin's store**, a record of kind `revoked` holding the client key,
        /// held by the dialog's buffer and composed again at OK against the store as it stands
        /// then, `STORE.md` §627. It has no ground, so OK always writes it, and the pages read the
        /// client's admissions as gone while it waits, since the plan deletes what it refuses.
        ///
        /// **Once accepted it takes effect at once, and saving is what keeps it**: the store is
        /// read from the live database on every connection, so the client is refused from the next
        /// request onwards without anything being told.
        /// </remarks>
        public string Revoke(string clientKey)
        {
            if (!CertificateDigest.IsDigest(clientKey))
            {
                return "there is no client to revoke";
            }

            return Hold("a revocation", reading => AdmissionActs.Revoke(reading, clientKey));
        }

        /// <summary>
        /// Take a single certificate away, answering with why it could not or null when it did,
        /// `STORE.md` §648: records of kind `withdrawn`, each naming what the store holds as
        /// renewed from the certificate it takes away, held by the dialog's buffer as a revocation
        /// is and composed again at OK against the store as it stands then.
        /// </summary>
        /// <remarks>
        /// **Nothing else of the client goes.** Every certificate the store holds as renewed from
        /// this certificate is named, an admission or a certificate itself taken away before, so
        /// its other certificates keep admitting it; and a client whose last certificate goes is
        /// not revoked, and can pair again.
        /// </remarks>
        public string TakeAway(string admissionKey)
        {
            if (!CertificateDigest.IsDigest(admissionKey))
            {
                return "there is no certificate to take away";
            }

            return Hold("a certificate taken away", reading => AdmissionActs.TakeAway(reading, admissionKey));
        }

        /// <summary>
        /// Composes an act from the store as the page shows it and holds it in the dialog's buffer,
        /// answering with why it could not or null when it did.
        /// </summary>
        private string Hold(string what, Func<StoreReading, StoreAct> compose)
        {
            return Hold(reading => new[] { compose(reading) }, what, "the database holds no store to write " + what + " into");
        }

        /// <summary>The same of several acts, held together or not at all.</summary>
        /// <param name="nothing">The reason nothing is held where an act composes to nothing.</param>
        private string Hold(Func<StoreReading, IReadOnlyList<StoreAct>> compose, string what, string nothing)
        {
            if (_database == null || !_database.IsOpen)
            {
                return "the database is not open";
            }

            IReadOnlyList<StoreAct> acts;
            try
            {
                using (var reading = _database.Store.Read())
                {
                    acts = compose(reading);
                }
            }
            catch (Exception error) when (Expected.OfCustomData(error))
            {
                _log.Error(what + " could not be composed", error);
                return error.Message;
            }

            // **On the tab the store is the dialog's buffer**, which holds the act and writes it at
            // OK; whether it reached the database is stated in the log there. A store that takes no
            // write of the operator's in this session refuses it here, with nothing held.
            // The act's copy of the store key is overwritten once the store is done with it, unless
            // the store holds the act for the dialog's OK, which lets it go itself.
            StoreWritten written = null;
            try
            {
                if (acts.Contains(null))
                {
                    return nothing;
                }

                written = _database.Store.Write(acts);
            }
            finally
            {
                if (written == null || !written.Taken || !written.Waits)
                {
                    foreach (var act in acts.Where(act => act != null))
                    {
                        act.Forget();
                    }
                }
            }

            if (!written.Taken)
            {
                return written.Reason;
            }

            // Nothing logged here either, for the same reason: `AuthorityPanelFactory` logs and
            // audits the act as the dialog's OK lands it.
            _database.MarkModified();
            return null;
        }

        private void OnCopy(object sender, EventArgs e)
        {
            CopyInvitation();
        }

        /// <summary>
        /// The clients that would have to pair again, or null where none is counted: a damaged
        /// authority and a stopped store admit no client, whatever admissions they hold, so that a
        /// count of none is no statement that nothing is lost.
        /// </summary>
        private string Cost()
        {
            var records = CountRecords();
            if (records <= 0)
            {
                return null;
            }

            return records == 1
                ? "One client is admitted, and it would have to pair again."
                : records + " clients are admitted, and every one of them would have to pair again.";
        }

        /// <summary>
        /// Runs one operator action. A null result means they were asked and said no, which is not
        /// a failure and is not reported as one.
        /// </summary>
        private void Act(Func<AuthorityChange> action)
        {
            if (_service == null)
            {
                return;
            }

            if (InASave())
            {
                Said(SavingLine);
                return;
            }

            AuthorityChange change;
            try
            {
                change = action();
            }
            catch (Exception error) when (Expected.OfCustomData(error)
                                          || Expected.OfCryptography(error)
                                          || Expected.OfUserInterface(error))
            {
                _log.Error("an authority action failed", error);
                Said("That did not work: " + error.Message);
                Describe();
                return;
            }

            if (change == null)
            {
                return;
            }

            if (change.Succeeded)
            {
                try
                {
                    _database.MarkModified();
                }
                catch (Exception error) when (Expected.OfCustomData(error))
                {
                    _log.Error("the database could not be marked as modified", error);
                }

                // Nothing said, and the line collapses so the page gets its height back.
                //
                // What a sentence would add is the word for something already on screen. The
                // table above fills in, empties, or shows a different fingerprint; the buttons
                // swap over between create and delete; and what recreating costs is in the
                // question the operator answers before pressing anything, which is the only
                // moment that number is any use to them.
                //
                // A failure still says so, because nothing else on the page would.
                Said(string.Empty);
            }
            else
            {
                Said(change.Message);
            }

            Describe();
        }

        /// <summary>
        /// Puts one line in the band under the pages, cut to something the band can hold.
        /// </summary>
        /// <remarks>
        /// **Every path goes through here, including the ones whose words are this plugin's own.**
        /// Two of them were not this plugin's: `AuthorityChange.Message` carries whatever the
        /// store threw, and so does the sentence this page composes after a failure. Cutting at
        /// each site meant the two that were missed were exactly the two that could not be
        /// bounded, and it meant the band's own limit was whatever the last author remembered.
        /// One setter, one bound, and <see cref="LongestResult"/> is that bound written down for
        /// the test that measures the band.
        /// </remarks>
        private void Said(string line)
        {
            _result.Text = Clipped.Message(line);
        }

        /// <summary>
        /// The longest line the band under the pages can ever hold.
        /// </summary>
        /// <remarks>
        /// For measurement, like <see cref="DrawLongestFacts"/>. What has to fit the tab is the
        /// longest this band can be, which is a refusal carrying somebody else's exception message,
        /// rather than a sentence a third of that. A band measured against the short one fits while
        /// the long one arrives on somebody's screen, and the room for the long one is what the
        /// gate's address and the version leaving this tab pay for.
        ///
        /// The words are ordinary words in ordinary lengths rather than a run of one character,
        /// because what is being measured is how many lines the band wraps to and a string with
        /// nowhere to break does not wrap at all.
        ///
        /// It is the longest there is only while it is long enough to be cut, which is why a test
        /// holds it to the length <see cref="Said"/> cuts at rather than trusting the words.
        /// </remarks>
        public static string LongestResult()
        {
            return Clipped.Message(
                "The authority could not be recreated: the key set for this certificate is not "
                + "available on this machine, and the profile it would have been written to could "
                + "not be loaded either. Ask whoever administers this computer.");
        }
    }
}
