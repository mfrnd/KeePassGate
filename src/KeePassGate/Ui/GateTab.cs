using System.Collections.Generic;

namespace KeePassGate.Ui
{
    /// <summary>
    /// The names and texts of the plugin's page on a KeePass dialog. The control names are part of
    /// the contract rather than decoration: the end to end test drives a real KeePass through UI
    /// automation and finds the page, its text and its buttons by these.
    /// </summary>
    public static class GateTab
    {
        /// <summary>
        /// The caption on the tab strip: the short name, with the plugin's icon beside it.
        /// </summary>
        /// <remarks>
        /// Short because this strip is not ours. KeePass puts several of its own tabs on the
        /// dialogs this plugin decorates and any other plugin may add one, so every character
        /// spent here is width taken from everybody, and the icon shows whose tab it is in a
        /// third of the room.
        /// </remarks>
        public const string Text = GateName.OnATab;

        public const string PageControlName = "KpgTabPage";

        public const string PanelControlName = "KpgTabPanel";

        /// <summary>
        /// The text of the item under the Tools menu: the name in full, with the short form after
        /// it.
        /// </summary>
        /// <remarks>
        /// A menu item is a line of its own and costs nobody any width, so this is the one place
        /// that can afford to show both. It is also the only place that can teach the abbreviation:
        /// somebody who has seen `KPG` on three tabs finds out here what it stands for.
        /// </remarks>
        public const string MenuItemText = GateName.Full;

        public const string MenuItemName = "KpgToolsMenuItem";

        /// <summary>The table on that window: where the gate is listening, and what has gone wrong.</summary>
        public const string StatusFactsName = "KpgStatusFacts";

        /// <summary>
        /// The line under the table, with advice on what to do about what the table shows.
        /// </summary>
        public const string StatusAdviceName = "KpgStatusAdvice";

        /// <summary>
        /// The box in which the operator types the port the gate should listen on.
        /// </summary>
        public const string StatusPortBoxName = "KpgStatusPortBox";

        /// <summary>
        /// The addresses the gate binds, as a list of choices with exactly one choice on it.
        /// </summary>
        /// <remarks>
        /// **A list rather than a line of text, and that is about what comes next.** Loopback is
        /// the only address this plugin will bind, and the reason is the threat model rather than
        /// the code: everything here concedes local code execution as the user and defends against
        /// a legitimate client asking for more than it should, and an address another machine can
        /// reach is a different argument that has not been made.
        ///
        /// A list with one entry that cannot be turned off shows two true things at once: that this
        /// is a choice the plugin makes rather than a fact of the network, and that there is
        /// exactly one option today. A second entry, when a threat model arrives that allows one,
        /// is then a row rather than a redesign.
        /// </remarks>
        public const string StatusAddressListName = "KpgStatusAddressList";

        public const string StatusAddressLabelText = "Listen on";

        /// <summary>The one address there is, and the only one there has ever been.</summary>
        public const string LoopbackAddress = "127.0.0.1";

        public const string StatusAddressHelp =
            "Loopback only: the gate takes no connection from another machine. A tunnel on this "
            + "machine still passes such a connection on.";

        /// <summary>
        /// The two buttons that end this window, in the order and the place every other dialog
        /// puts them.
        /// </summary>
        /// <remarks>
        /// **OK and Cancel, and nothing else**, which is a deletion rather than a rename. This
        /// window had Apply and Close: Apply acted at once and Close did nothing, so the pair told
        /// the operator that a setting was already live and that leaving was free. Nobody expects
        /// either from a dialog with two buttons in the bottom right corner, and everything else
        /// this plugin puts in front of an operator is a dialog with two buttons in the bottom
        /// right corner. One shape for all of them, and it is Windows's shape rather than one of
        /// ours.
        /// </remarks>
        public const string StatusOkButtonName = "KpgStatusOkButton";

        public const string StatusOkButtonText = "OK";

        public const string StatusCancelButtonName = "KpgStatusCancelButton";

        public const string StatusCancelButtonText = "Cancel";

        /// <summary>The result of the last press of OK.</summary>
        public const string StatusResultLabelName = "KpgStatusResultLabel";

        /// <summary>One sentence naming the state the authority is in.</summary>
        public const string StatusLabelName = "KpgStatusLabel";

        /// <summary>
        /// The facts about the authority, as a table: a name in one column and a value in the
        /// other.
        /// </summary>
        public const string FactsTableName = "KpgFactsTable";

        /// <summary>The sentences under it, which are the warnings and nothing else.</summary>
        public const string DetailLabelName = "KpgDetailLabel";

        /// <summary>The standing notice that nothing on this tab lands before OK.</summary>
        public const string NoticeLabelName = "KpgNoticeLabel";

        /// <summary>The result of the last button press.</summary>
        public const string ResultLabelName = "KpgResultLabel";

        public const string CreateButtonName = "KpgCreateButton";

        public const string RecreateButtonName = "KpgRecreateButton";

        public const string DeleteButtonName = "KpgDeleteButton";

        public const string CreateButtonText = "Create authority";

        public const string RecreateButtonText = "Recreate authority";

        public const string DeleteButtonText = "Delete authority";

        public const string InviteButtonName = "KpgInviteButton";

        /// <summary>
        /// The caption of the button that hands a code out, while no code is outstanding.
        /// </summary>
        /// <remarks>
        /// Not the caption it has once a code is out, because the first press renews nothing: the
        /// empty box beside it shows that no code is outstanding, and a button offering to renew
        /// one was offering something the page had just stated does not exist.
        /// </remarks>
        public const string InviteButtonText = "Invite";

        /// <summary>
        /// The caption of the same button, while a code is outstanding. "Renew" rather than
        /// "Invite", because pressing it again does not add a second code: it replaces the one that
        /// is there.
        /// </summary>
        /// <remarks>
        /// Two words, and it used to be five. "One-time" and "client" were both stated again beside
        /// the box, whose tooltip names the first client spending the code and a renewal replacing
        /// it, so the button was spending width to repeat its own explanation. **The width is what
        /// it was spending it on**: the box beside it holds a forty-three character code and shares
        /// this row with the button, so every character of caption is width taken from the box,
        /// which has to hold the whole code and at 100 percent has little more than that. This is
        /// the caption that is up while the box holds one.
        /// </remarks>
        public const string RenewInviteButtonText = "Renew invite";

        /// <summary>
        /// The pages inside the KPG tab. Four subjects live here, the authority, the profiles, the
        /// clients and the store, and they answer different questions: what this database can
        /// issue, which names it can issue for, who holds what it already issued, and how much
        /// room the records of all of it have. One page showing all of them means every line
        /// competing for the same 449 by 314, which is a tab that has to be shortened rather than
        /// read. A fifth page, Assignments, is no subject of its own: it reads the clients and the
        /// profiles together, pair by pair.
        /// </summary>
        public const string SubTabsName = "KpgSubTabs";

        public const string AuthorityPageName = "KpgAuthorityPage";

        /// <summary>
        /// Spelled out rather than abbreviated, because the tab strip above it reads KPG.
        /// </summary>
        public const string AuthorityPageText = "Certificate Authority";

        public const string ClientsPageName = "KpgClientsPage";

        public const string ClientsPageText = "Clients";

        /// <summary>
        /// The page after Clients, listing each profile each admitted client holds, grouped by
        /// client or by profile. Read only: what a client holds is decided when it is admitted, and
        /// what a profile grants on the groups and entries.
        /// </summary>
        public const string AssignmentsPageName = "KpgAssignmentsPage";

        public const string AssignmentsPageText = "Assignments";

        public const string ProfilesPageName = "KpgProfilesPage";

        /// <summary>
        /// The names a rule can grant to and a client can be approved for. Its
        /// own page because it is neither what this database can issue nor who holds what it
        /// issued, and because whether it names a profile decides whether every rule for that
        /// profile grants anything.
        /// </summary>
        public const string ProfilesPageText = "Profiles";

        /// <summary>
        /// The token itself, in a box rather than a label so the operator can select and copy it.
        /// It is never written to the database, so nothing here survives KeePass closing.
        /// </summary>
        public const string InvitationBoxName = "KpgInvitationBox";

        /// <summary>
        /// The approval dialog's label for the invitation this request is against.
        /// </summary>
        /// <remarks>
        /// Here rather than at the one place that shows it, because `Fact.ControlName` derives the
        /// control's identifier from this text and the screenshot fixture has to cover that
        /// control. A caption reworded in the dialog and copied by hand into the fixture leaves
        /// the fixture matching nothing, and matching nothing is silent: no bar is painted, no
        /// test fails, and the next regeneration publishes a value that moves on every run.
        /// </remarks>
        public const string InvitationIdFactName = "Invitation id";

        /// <summary>
        /// The same dialog's label for the address the client reached the gate from.
        /// </summary>
        public const string PeerFactName = "Connected from";

        /// <summary>The icon button beside the box, which puts the token on the clipboard.</summary>
        public const string CopyButtonName = "KpgCopyButton";

        /// <summary>
        /// The name a screen reader announces for the tab's contents, which have no caption.
        /// </summary>
        public const string PanelAccessibleLabel = GateName.Product + " settings for this database";

        /// <summary>
        /// The name a screen reader announces for the box holding an invitation code.
        /// </summary>
        public const string InvitationBoxLabel = "Invitation code";

        /// <summary>
        /// The name a screen reader announces for the list of addresses to listen on.
        /// </summary>
        public const string StatusAddressListLabel = "Addresses to listen on";

        /// <summary>The name a screen reader announces for the port box.</summary>
        public const string StatusPortBoxLabel = "Port to listen on";

        /// <summary>
        /// The name UI automation and a screen reader read off the copy button, since an icon has
        /// no caption for them to read. Every other button on this tab is found by its own text.
        /// </summary>
        public const string CopyButtonLabel = "Copy the invitation";

        /// <summary>
        /// The code box's tooltip: the three things about a code that surprise people.
        /// </summary>
        /// <remarks>
        /// On the box rather than on the line over it, the operator's ruling of 2026-11-09. They
        /// read the same on every visit and took a second line of a page that is 449 by 314,
        /// while the line keeps what changes: the minutes left and the name the approval dialog
        /// gives the code.
        /// </remarks>
        public const string InvitationBoxHelp =
            "The code lives in this KeePass's memory only. The first client to use it spends it, " +
            "and " + RenewInviteButtonText + " replaces it.";

        /// <summary>The invitation that is outstanding, and until when.</summary>
        public const string InvitationLabelName = "KpgInvitationLabel";

        /// <summary>
        /// The band on the clients page that explains why the button under it would hand out a code
        /// nothing could redeem.
        /// </summary>
        /// <remarks>
        /// One band for every such reason rather than one band each, because they answer the same
        /// question and the page is 449 by 314. It was named for the only reason it had, which
        /// stopped being true when a second one arrived.
        ///
        /// **Every reason is one line**, and that is a measurement. The band sits over the client
        /// list, which takes whatever the band leaves, and on the most crowded page the longest
        /// reason, at three lines, left the list 72 pixels where `GateTabFitsTests` holds it to 90.
        /// So each sentence states what is wrong and what to do about it, and stops.
        /// </remarks>
        public const string InviteNoticeName = "KpgInviteNotice";

        /// <summary>
        /// The text it shows while an authority change is waiting for OK, which is the one thing
        /// the waiting arrangement costs an operator.
        /// </summary>
        /// <remarks>
        /// A client pairs against the gate, and the gate answers out of the database KeePass is
        /// holding. It cannot see a change that is still waiting for this dialog, so a client that
        /// paired now would be answered by the authority as it was: refused if there is none yet,
        /// or issued a certificate that OK is about to invalidate. Neither is a failure anybody
        /// would connect back to a dialog they had not finished with.
        ///
        /// Shown only while there is something to tell, because a warning that is always there is a
        /// warning nobody reads.
        /// </remarks>
        public const string PendingAuthorityNotice =
            "The authority change is not applied yet. Press OK and reopen this dialog to pair.";

        /// <summary>
        /// The text it shows while a change that leaves no authority, a delete, is waiting for OK.
        /// </summary>
        /// <remarks>
        /// The notice above tells the operator to press OK and reopen the dialog to pair, and after
        /// a delete there is nothing to pair with once OK has been pressed: the line beside it
        /// already states that the database has no authority. All that is left to tell is that the
        /// change has not been made yet.
        /// </remarks>
        public const string PendingDeleteNotice =
            "Deleting the authority is not applied yet. It takes effect when OK is pressed.";

        /// <summary>
        /// The text it shows while a seal of the store is waiting for OK, and the store holds an
        /// authority to pair with once OK has landed it, `STORE.md` §625.
        /// </summary>
        /// <remarks>
        /// The gate goes on answering out of the stopped store until OK, so a code handed out now
        /// would be refused. The seal changes no authority, and the notice about an authority
        /// change named a change nobody made.
        /// </remarks>
        public const string PendingSealNotice =
            "The seal is not applied yet. Press OK and reopen this dialog to pair.";

        /// <summary>
        /// The text it shows while a kept store is waiting for OK, `STORE.md` §649: the gate
        /// answers out of the store as it stands until OK, so a code handed out now would pair
        /// against a store not served yet.
        /// </summary>
        public const string PendingKeepNotice =
            "The store is not kept yet. Press OK and reopen this dialog to pair.";

        /// <summary>
        /// The text it shows while a seal of a store that holds no authority is waiting for OK:
        /// there is nothing to pair with once OK has landed it, and no authority is being deleted.
        /// </summary>
        public const string PendingSealNoAuthorityNotice =
            "The seal is not applied yet. It takes effect when OK is pressed.";

        /// <summary>
        /// The text it shows over a store that is full and given no room by a compaction,
        /// `STORE.md` §643 and §656: the gate answers a pairing `frozen` there, so the button that
        /// hands a code out is off, as every press the store could only refuse is. The way to give
        /// the store room is on the Certificate Authority page.
        /// </summary>
        public const string FullStoreNotice = "Invite is off: the store is full.";

        /// <summary>
        /// The text it shows while a profile edit is waiting for OK.
        /// </summary>
        /// <remarks>
        /// The profile names are what this tab and pairing both write, and they write them
        /// differently: the tab holds its acts until OK, pairing writes live and saves. A client
        /// approved while an edit is buffered is approved against a list that is about to change
        /// under it, so the invite button is dead for that span, and this text explains it.
        ///
        /// The remedy is the remedy above, because the state is the same state: something on this
        /// tab has not reached the database, and OK is what puts it there.
        /// </remarks>
        public const string PendingProfilesNotice =
            "The profile change is not applied yet. Press OK and reopen this dialog to pair.";

        /// <summary>
        /// The text it shows instead while a change waits and a code is still out.
        /// </summary>
        /// <remarks>
        /// The change takes back the code made on this dialog, and a code from an earlier dialog
        /// that was accepted is not this dialog's to take back, so it stays good and a program can
        /// pair with it before OK. The notices above, over that code's countdown, denied a pairing
        /// that could happen at once.
        /// </remarks>
        public const string PendingCodeOutNotice =
            "A change is not applied yet. The code handed out earlier still pairs.";

        /// <summary>
        /// Every sentence the band over the invite button can hold, which is what the tab has to
        /// be measured against.
        /// </summary>
        /// <remarks>
        /// Here rather than in the test that measures it, so that a further reason to show
        /// something above the invite button is measured by adding it to this rather than by
        /// somebody remembering to. `GateTabFitsTests` is what reads it, and it picks the widest in
        /// the band's own font: more characters is not more pixels in a proportional font, and
        /// the longest by count was the sentence measured.
        /// </remarks>
        public static readonly IReadOnlyList<string> InviteNotices = new[]
        {
            PendingAuthorityNotice, PendingDeleteNotice, PendingSealNotice, PendingSealNoAuthorityNotice, PendingKeepNotice,
            FullStoreNotice, PendingProfilesNotice, PendingCodeOutNotice
        };

        /// <summary>The dialog raised when somebody asks to pair.</summary>
        public const string ApprovalFormName = "KpgApprovalForm";

        public const string ApprovalDetailLabelName = "KpgApprovalDetailLabel";

        /// <summary>
        /// The words beside Refresh, on the line above the table, stating that the database
        /// changed under the dialog, that the database cannot be read, for now or for the rest of
        /// the dialog, or that the dialog is shown again after Approve.
        /// </summary>
        public const string ApprovalChangeName = "KpgApprovalChange";

        /// <summary>
        /// The button with a picture and no text, at the end of the line above the table, that
        /// shows a change of the database under the dialog.
        /// </summary>
        public const string ApprovalRefreshName = "KpgApprovalRefresh";

        /// <summary>The table of the profiles asked for, a row for each with a check box.</summary>
        public const string ApprovalProfilesListName = "KpgApprovalProfilesList";

        /// <summary>The table's column of check boxes.</summary>
        public const string ApprovalGrantColumnName = "KpgApprovalGrantColumn";

        /// <summary>The table's column of names.</summary>
        public const string ApprovalProfileColumnName = "KpgApprovalProfileColumn";

        /// <summary>The table's column stating the state of a name off the list.</summary>
        public const string ApprovalStateColumnName = "KpgApprovalStateColumn";

        /// <summary>The table's column of the clients still holding a removed name.</summary>
        public const string ApprovalHeldByColumnName = "KpgApprovalHeldByColumn";

        /// <summary>
        /// A row of a table of profiles on an approval dialog, holding the row's check box and a
        /// cell for each column of text, each cell named as its column's heading is.
        /// </summary>
        public const string ProfileRowName = "KpgProfileRow";

        /// <summary>
        /// The check box of a row of a table of profiles, which UI automation reads as a check box
        /// named by the row's text read out.
        /// </summary>
        public const string ProfileBoxName = "KpgProfileBox";

        /// <summary>The choice of how long the certificate lasts.</summary>
        public const string ApprovalLifetimeName = "KpgApprovalLifetime";

        /// <summary>
        /// The name a screen reader announces for that choice, whose own text is the answer rather
        /// than the question.
        /// </summary>
        public const string ApprovalLifetimeLabel = "Certificate lifetime";

        public const string ApprovalCountdownName = "KpgApprovalCountdown";

        /// <summary>
        /// The text of the countdown, with the seconds left in place of the placeholder.
        /// </summary>
        /// <remarks>
        /// Here rather than inside the dialog, because the documentation fixture waits for this
        /// sentence to read a particular number before it opens the shutter. A fixture that spelled
        /// the sentence out a second time would go on matching a wording that had changed
        /// underneath it, and the failure would be a picture nobody could take rather than a
        /// compile error.
        /// </remarks>
        public const string ApprovalCountdownFormat =
            "Times out in {0} s; nothing is issued.";

        /// <summary>The dialog raised when an admitted client asks for a new certificate.</summary>
        public const string RenewalFormName = "KpgRenewalForm";

        public const string RenewalProfilesListName = "KpgRenewalProfilesList";

        /// <summary>The renewal table's column of check boxes, and of the X in place of a box.</summary>
        public const string RenewalGrantColumnName = "KpgRenewalGrantColumn";

        /// <summary>The renewal table's column of names.</summary>
        public const string RenewalProfileColumnName = "KpgRenewalProfileColumn";

        public const string RenewalCountdownName = "KpgRenewalCountdown";

        /// <summary>
        /// The text of the renewal dialog's countdown, with the seconds left in place.
        /// </summary>
        public const string RenewalCountdownFormat =
            "Times out in {0} s; nothing is issued.";

        /// <summary>
        /// The renewal dialog's label for the moment the client's record was written.
        /// </summary>
        /// <remarks>
        /// Each of the two moments names its zone, because every moment on screen is printed in
        /// UTC and a bare moment reads as local time, wrong by the operator's own offset on the one
        /// dialog where that date decides something.
        /// </remarks>
        public const string RenewalAdmittedFactName = "Admitted (UTC)";

        /// <summary>
        /// The same dialog's label for the end of the certificate the client holds now.
        /// </summary>
        public const string RenewalExpiresFactName = "Certificate expires (UTC)";

        /// <summary>
        /// The menu the renewal dialog's Refuse button opens, listing what refusing can mean.
        /// </summary>
        public const string RefuseMenuName = "KpgRefuseMenu";

        /// <summary>
        /// The name a screen reader announces for that menu, which has no text of its own to name
        /// it.
        /// </summary>
        public const string RefuseMenuLabel = "Ways of refusing";

        public const string RefuseOnceName = "KpgRefuseOnce";

        public const string RefuseThisSessionName = "KpgRefuseThisSession";

        public const string RefuseUntilName = "KpgRefuseUntil";

        public const string RefuseForeverName = "KpgRefuseForever";

        /// <summary>The same as pressing Refuse itself, offered in the menu as well.</summary>
        public const string RefuseOnceText = "Refuse once";

        public const string RefuseThisSessionText = "Refuse in this session";

        /// <summary>
        /// The one choice that asks something more, which is what the three dots show. ASCII
        /// rather than the ellipsis character, as every string here is.
        /// </summary>
        public const string RefuseUntilText = "Refuse until a date...";

        /// <summary>
        /// The same choice on a certificate's last day, when there is no day left to name, grayed
        /// out and giving the reason rather than leaving the operator to guess.
        /// </summary>
        public const string RefuseUntilEndingText = "Refuse until a date (the certificate ends today)";

        public const string RefuseForeverText = "Refuse forever";

        /// <summary>
        /// The description a screen reader adds to the caption of the Refuse button, which names
        /// what a press does and not what else the button offers.
        /// </summary>
        public const string RefuseButtonDescription =
            "Refuses once. Alt and Down open the other ways of refusing.";

        /// <summary>The dialog that asks which day renewals are refused until.</summary>
        public const string RefuseUntilFormName = "KpgRefuseUntilForm";

        public const string RefuseUntilCalendarName = "KpgRefuseUntilCalendar";

        /// <summary>
        /// The name a screen reader announces for the calendar, whose own text is a date rather
        /// than what the date is for.
        /// </summary>
        public const string RefuseUntilCalendarLabel = "The day renewals are asked about again";

        public const string RefuseUntilAcceptName = "KpgRefuseUntilAccept";

        public const string RefuseUntilCancelName = "KpgRefuseUntilCancel";

        public const string RefuseUntilAcceptText = "Refuse";

        public const string RefuseUntilCancelText = "Cancel";

        public const string ApproveButtonName = "KpgApproveButton";

        public const string RefuseButtonName = "KpgRefuseButton";

        public const string ApproveButtonText = "Approve";

        /// <summary>The caption of Approve while it is held back, `ApprovalDialog.HeldBack`.</summary>
        public const string ApproveCooldownText = "Approve (cooldown...)";

        public const string RefuseButtonText = "Refuse";

        /// <summary>
        /// The authority page's button for a database holding several authorities, in the place
        /// Create has, since that one has nothing to do in that state.
        /// </summary>
        public const string ChooseButtonName = "KpgChooseButton";

        public const string ChooseButtonText = "Choose authority";

        /// <summary>The dialog that asks which of several authorities to keep.</summary>
        public const string ChooserFormName = "KpgChooserForm";

        public const string ChooserAuthorityListName = "KpgChooserAuthorityList";

        public const string ChooserAuthorityListLabel = "Authorities this database holds";

        public const string ChooserFingerprintBoxName = "KpgChooserFingerprintBox";

        public const string ChooserFingerprintBoxLabel = "Full fingerprint of the selected authority";

        public const string ChooserDetailLabelName = "KpgChooserDetailLabel";

        public const string ChooserClientListName = "KpgChooserClientList";

        public const string ChooserClientListLabel = "Clients the selected authority admitted";

        public const string KeepButtonName = "KpgKeepButton";

        public const string KeepButtonText = "Keep this authority";

        public const string ChooserCancelButtonName = "KpgChooserCancelButton";

        public const string ChooserCancelButtonText = "Cancel";

        public const string StoreChooserFormName = "KpgStoreChooserForm";

        public const string StoreChooserListName = "KpgStoreChooserList";

        public const string StoreChooserListLabel = "Stores this database holds";

        public const string StoreChooserKeyBoxName = "KpgStoreChooserKeyBox";

        public const string StoreChooserKeyBoxLabel = "Store key and authority of the selected store";

        public const string StoreChooserDetailLabelName = "KpgStoreChooserDetailLabel";

        public const string StoreChooserClientListName = "KpgStoreChooserClientList";

        public const string StoreChooserClientListLabel = "Clients the selected store admits";

        public const string KeepStoreButtonName = "KpgKeepStoreButton";

        public const string KeepStoreButtonText = "Keep this store";

        public const string StoreChooserCancelButtonName = "KpgStoreChooserCancelButton";

        /// <summary>
        /// The authority page's button for a stopped store the seal applies to, in the place
        /// Recreate has, since nothing else is written into a stopped store, `STORE.md` §625.
        /// </summary>
        public const string SealButtonName = "KpgSealButton";

        public const string SealButtonText = "Seal store again";

        /// <summary>The dialog that shows what a stopped store lost before it is sealed again.</summary>
        public const string SealFormName = "KpgSealForm";

        public const string SealListName = "KpgSealList";

        public const string SealListLabel = "Entries lost";

        public const string SealKeptLabelName = "KpgSealKeptLabel";

        public const string SealConfirmButtonName = "KpgSealConfirmButton";

        public const string SealConfirmButtonText = "Seal again";

        public const string SealCancelButtonName = "KpgSealCancelButton";

        public const string SealCancelButtonText = "Cancel";

        /// <summary>
        /// The authority page's button that starts the store again under a new key, in the place
        /// Create has wherever a key is found and Create has nothing to do, `STORE.md` §632.
        /// </summary>
        public const string StartAgainButtonName = "KpgStartAgainButton";

        public const string StartAgainButtonText = "Start store again";

        /// <summary>The button's tooltip, which states what the button does.</summary>
        public const string StartAgainButtonHelp =
            "Makes a new store under a new key and sets every earlier store of this database aside.";

        /// <summary>
        /// The last page: the store of the database, how much room it has, and Compact store,
        /// `STORE.md` §636 and §643. Neither what the database can issue nor who holds what it
        /// issued, and the Certificate Authority page's button row has no room for a fourth press.
        /// </summary>
        public const string StorePageName = "KpgStorePage";

        public const string StorePageText = "Store";

        /// <summary>The page's first line: the state of the store, with what it means in its tooltip.</summary>
        public const string StoreHeadlineName = "KpgStoreHeadline";

        /// <summary>
        /// The note beside the table stating a database that keeps fewer history items than
        /// KeePass's own default, with what that costs the store in its tooltip, `STORE.md` §622
        /// and §636, under the headline where no table is shown; shown only for such a database.
        /// </summary>
        public const string StoreHistoryName = "KpgStoreHistory";

        /// <summary>The row holding the table and, to its right, the note about the history.</summary>
        public const string StoreFactsName = "KpgStoreFacts";

        /// <summary>
        /// The changes left and what the store holds, as a table: a name in one column and a count
        /// in the other.
        /// </summary>
        public const string StoreTableName = "KpgStoreTable";

        /// <summary>
        /// The line under the table, shown only where Compact store is off, and why, or under a
        /// stopped store whose seal the Certificate Authority page offers.
        /// </summary>
        public const string StoreLineName = "KpgStoreLine";

        /// <summary>
        /// The Store page's button that compacts the store, `STORE.md` §643: a ledger of replaced
        /// entries takes the names the summary entry holds.
        /// </summary>
        public const string CompactButtonName = "KpgCompactButton";

        public const string ChooseStoreButtonName = "KpgChooseStoreButton";

        public const string ChooseStoreButtonText = "Choose store";

        /// <summary>
        /// The tooltip of Choose store, which states what the button does, `STORE.md` §649.
        /// </summary>
        public const string ChooseStoreButtonHelp =
            "Lists every store key this database holds and keeps the store under the key chosen, setting the store that "
            + "stands aside. The clients of the store set aside stop working and pair again. Written at OK.";

        public const string StoreButtonRowName = "KpgStoreButtonRow";

        public const string CompactButtonText = "Compact store";

        /// <summary>
        /// The button's tooltip, which states what the button does, since the page states it
        /// nowhere else.
        /// </summary>
        public const string CompactButtonHelp =
            "Moves the names of replaced summary entries and of replaced versions into a record of their own, which "
            + "takes in any earlier such record, and gives the store its room back under the key it has. Nothing a client "
            + "reaches changes.";

        /// <summary>The dialog that shows what a compaction moves before it is held.</summary>
        public const string CompactFormName = "KpgCompactForm";

        public const string CompactConfirmButtonName = "KpgCompactConfirmButton";

        public const string CompactConfirmButtonText = "Compact";

        public const string CompactCancelButtonName = "KpgCompactCancelButton";

        public const string CompactCancelButtonText = "Cancel";

        /// <summary>
        /// The Store page's button that opens the list of former recycle bins, `STORE.md` §619 and
        /// §636, shown only where the store holds a former bin out of reach.
        /// </summary>
        public const string ReleaseBinsButtonName = "KpgReleaseBinsButton";

        public const string ReleaseBinsButtonText = "Former bins";

        /// <summary>The button's tooltip, which states what the button does.</summary>
        public const string ReleaseBinsButtonHelp =
            "Lists the groups that were this database's recycle bin, each out of every program's reach with what it "
            + "holds. A group released is served again, under the rules, at OK.";

        /// <summary>The dialog listing the former recycle bins a release is offered for.</summary>
        public const string ReleaseBinsFormName = "KpgReleaseBinsForm";

        /// <summary>The list of former bins on that dialog, each with a box to tick.</summary>
        public const string ReleaseBinsListName = "KpgReleaseBinsList";

        public const string ReleaseBinsConfirmButtonName = "KpgReleaseBinsConfirmButton";

        public const string ReleaseBinsConfirmButtonText = "Release";

        public const string ReleaseBinsCancelButtonName = "KpgReleaseBinsCancelButton";

        public const string ReleaseBinsCancelButtonText = "Cancel";
    }
}
