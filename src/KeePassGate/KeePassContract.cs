using System.Reflection;
using KeePass.DataExchange;
using KeePassLib.Interfaces;
using KeePassLib.Serialization;

namespace KeePassGate
{
    /// <summary>
    /// The names inside KeePass that this plugin reaches for, beside the private fields
    /// `StoredBinaries` and `StoredStrings` read a value through and name themselves. They are
    /// constants in one place because they are the parts most likely to move under a KeePass
    /// upgrade, and because the host tests assert every one of them against the KeePass build
    /// actually installed.
    /// </summary>
    public static class KeePassContract
    {
        /// <summary>The dialog behind File, Database Settings.</summary>
        /// <remarks>
        /// It puts no entry back, which is what makes the KPG tab's own buttons safe there, since
        /// the plugin's store is entries, `StoreWritesUnderDialogsTests`, and it does hold the
        /// recycle bin choice: its combo is filled from `RecycleBinUuid` when the dialog
        /// loads, and its OK writes the choice back, setting `RecycleBinUuid` to `PwUuid.Zero` when
        /// the combo is on the item that names no group. A database with no bin yet opens that
        /// dialog with the combo on exactly that item, so a removal that makes the first bin
        /// underneath one is undone by its OK, leaving what the removal moved in an ordinary group
        /// under the root. See <see cref="Bridge.GroupDialogs"/>.
        /// </remarks>
        public const string DatabaseSettingsFormTypeName = "KeePass.Forms.DatabaseSettingsForm";

        /// <summary>
        /// The tab strip on that dialog. A name rather than a position, and the injector falls
        /// back to the first tab control it finds if KeePass ever renames the field.
        /// </summary>
        public const string DatabaseSettingsTabControlName = "m_tabMain";

        /// <summary>
        /// The property on that dialog naming the database it is editing. Reached by reflection,
        /// so that a KeePass which renames it leaves the plugin showing an empty tab rather than
        /// failing to load.
        /// </summary>
        public const string DatabaseSettingsFormDatabaseProperty = "DatabaseEx";

        /// <summary>
        /// The check box on that dialog's Advanced tab that switches the limit on history items on,
        /// a `CheckBox`. Read, with the three below, for the Store page's note about the history,
        /// `STORE.md` §636, and only ever read: a KeePass that renames any of the four leaves the
        /// note on the database's own settings.
        /// </summary>
        public const string DatabaseSettingsFormHistoryItemsCheckField = "m_cbHistoryMaxItems";

        /// <summary>The number of history items kept on that tab, a `NumericUpDown`.</summary>
        public const string DatabaseSettingsFormHistoryItemsNumberField = "m_numHistoryMaxItems";

        /// <summary>The check box that switches the history size limit on, a `CheckBox`.</summary>
        public const string DatabaseSettingsFormHistorySizeCheckField = "m_cbHistoryMaxSize";

        /// <summary>The history size limit on that tab in whole MB, a `NumericUpDown`.</summary>
        public const string DatabaseSettingsFormHistorySizeNumberField = "m_numHistoryMaxSize";

        /// <summary>
        /// The dialog behind Edit Group and Add Group. A write to the group one of these is open
        /// on is refused, because it holds a copy of the group's name and notes and puts it back on
        /// OK.
        /// </summary>
        public const string GroupFormTypeName = "KeePass.Forms.GroupForm";

        /// <summary>
        /// The group that dialog is editing. Read by reflection, and a KeePass that renames it
        /// leaves every write to a group refused while any group dialog is open, which is the safe
        /// direction.
        /// </summary>
        public const string GroupFormGroupField = "m_pwGroup";

        /// <summary>Whether that dialog is Add Group rather than Edit Group.</summary>
        /// <remarks>
        /// KeePass puts a new group into the tree before it shows the dialog and takes it back out
        /// on Cancel, with no deleted object and no recycle bin, so whatever was put into it in
        /// between goes with it, and a save in between writes a group that may be gone. A KeePass that
        /// renames this leaves every group dialog taken for an Add Group, which refuses every save of
        /// its database.
        /// </remarks>
        public const string GroupFormCreatingField = "m_bCreatingNew";

        /// <summary>The dialog behind Edit Entry, where an entry's own grants are edited.</summary>
        public const string EntryFormTypeName = "KeePass.Forms.PwEntryForm";

        /// <summary>The entry that dialog is editing.</summary>
        public const string EntryFormEntryField = "m_pwEntry";

        /// <summary>
        /// The merged-selection context, present only while several entries are edited at once.
        /// </summary>
        /// <remarks>
        /// Present means the entry behind the dialog is a synthetic entry KeePass built by merging
        /// the selection, and every value the selection disagrees about has been replaced by a
        /// cue string. That entry is no entry the plugin's store holds rules for, and what is
        /// written back is applied to every selected entry.
        /// </remarks>
        public const string EntryFormMultipleField = "m_mvec";

        /// <summary>The mode of the entry dialog, one of the four values of `PwEditMode`.</summary>
        /// <remarks>
        /// `ViewReadOnlyEntry` is a history revision opened for reading. `SaveEntry` returns on
        /// its first instruction in that mode, so nothing typed anywhere on the dialog is kept,
        /// and the entry behind it is the old revision rather than the one in force.
        /// </remarks>
        public const string EntryFormEditModeField = "m_pwEditMode";

        /// <summary>The `PwEditMode` value that means a history revision opened for reading.</summary>
        public const string EntryFormReadOnlyMode = "ViewReadOnlyEntry";

        /// <summary>
        /// The number of days KeePass's options give every new entry before it expires, negative
        /// when they give none: "By default, new entries expire in the following number of days",
        /// on the Security page of Tools then Options. A create asking for `auto` applies it.
        /// </summary>
        /// <remarks>
        /// Read directly rather than found by name, so the compiler already pins that it exists, and
        /// `nameof` makes this constant the name the read binds to rather than a second copy of it.
        /// Listed so that the
        /// host tests pin what it means, which no compiler can: switched off unless somebody switched
        /// it on, and a number of days rather than anything else.
        /// </remarks>
        public const string NewEntryExpiresInDaysProperty =
            nameof(KeePass.App.Configuration.AceDefaults.NewEntryExpiresInDays);

        /// <summary>The dialog behind Tools then TAN Wizard.</summary>
        /// <remarks>
        /// It is given the selected group when it opens and adds one entry per TAN to that group on
        /// OK, while the click is handled, so nothing is saved to the database of that group while it
        /// is open, `DESIGN.md` §124.
        /// </remarks>
        public const string TanWizardFormTypeName = "KeePass.Forms.TanWizardForm";

        /// <summary>The group that wizard fills on OK, which tells the database it is open on.</summary>
        public const string TanWizardFormGroupField = "m_pgStorage";

        /// <summary>
        /// KeePass's own attachment editor, which opens a text attachment by default.
        /// </summary>
        /// <remarks>
        /// It holds the attachment's name and bytes and nothing of the entry they came from: the
        /// main window keeps the entry, and when the editor closes changed it writes the edited
        /// bytes back onto that entry with `Binaries.Set`, whatever was written to the entry
        /// meanwhile. A removal underneath it comes back, an update is overwritten, and an entry
        /// moved to the recycle bin takes the edit with it.
        /// </remarks>
        public const string DataEditorFormTypeName = "KeePass.Forms.DataEditorForm";

        /// <summary>
        /// The name of the attachment that editor is open on, set before it is shown.
        /// </summary>
        public const string DataEditorFormNameField = "m_strDataDesc";

        /// <summary>The dialog behind Tools then Database Tools then XML Replace.</summary>
        /// <remarks>
        /// Its OK replaces inside the live tree while the click is handled, by a merge.
        /// </remarks>
        public const string XmlReplaceFormTypeName = "KeePass.Forms.XmlReplaceForm";

        /// <summary>The database that dialog replaces in.</summary>
        public const string XmlReplaceFormDatabaseField = "m_pd";

        /// <summary>KeePass's OTP Generator Settings dialog.</summary>
        /// <remarks>
        /// It edits a copy of every string of one entry, and the command that opened it assigns the
        /// copy to the entry on OK.
        /// </remarks>
        public const string OtpGeneratorFormTypeName = "KeePass.Forms.OtpGeneratorForm";

        /// <summary>The database of the entry that dialog's copy came from.</summary>
        public const string OtpGeneratorFormDatabaseField = "m_pd";

        /// <summary>The window that collects entropy for a password or a key file.</summary>
        /// <remarks>
        /// Generate Password under Tools adds its entry to the tree before it opens this window, and
        /// sets the password or takes the entry out once it has closed.
        /// </remarks>
        public const string EntropyFormTypeName = "KeePass.Forms.EntropyForm";

        /// <summary>
        /// The tab strip on the group and entry dialogs, which both call it what the database
        /// settings dialog does.
        /// </summary>
        public const string NodeFormTabControlName = "m_tabMain";

        /// <summary>
        /// The database behind a group or entry dialog, whose store the grant editor reads and an
        /// OK on its tab writes. Absent, the editor has no store to read or write, so the tab
        /// takes no press and tells why.
        /// </summary>
        public const string NodeFormDatabaseField = "m_pwDatabase";

        /// <summary>
        /// The method that saves a named database. Not `UIFileSave`, which saves whichever document
        /// is active: pairing names the database it is writing to and must not save a different
        /// one.
        /// </summary>
        public const string MainFormSaveDatabaseMethod = "SaveDatabase";

        /// <summary>
        /// Whether KeePass has blocked its own window for an operation of its own: a save, an
        /// import, a synchronize, opening a database. One of the two things a write asks before it
        /// is put in KeePass's way.
        /// </summary>
        /// <remarks>
        /// Called directly rather than found by name, so the compiler already pins that it exists,
        /// and `nameof` makes this constant the name the call binds to rather than a second copy of
        /// it. Listed here so that the host tests pin what it answers, which no compiler can.
        /// </remarks>
        public const string MainFormInteractionBlockedMethod =
            nameof(KeePass.Forms.MainForm.UIIsInteractionBlocked);

        /// <summary>
        /// The moments KeePass's main window locks at, in universal time and `DateTime.MaxValue`
        /// for never: after KeePass inactivity, and after global user inactivity.
        /// </summary>
        public static readonly string[] MainFormLockDeadlineFields = { "m_dtLock", "m_dtLockGlobal" };

        /// <summary>
        /// KeePass's count of the message boxes it is waiting on, which is also raised while an
        /// export runs. The other thing a write asks.
        /// </summary>
        /// <remarks>
        /// Called directly, for the reason <see cref="MainFormInteractionBlockedMethod"/> is. An
        /// export raises it through `ExternalIncrementMessageCount` rather than blocking the window,
        /// so what the host tests pin is that the one still moves the other.
        /// </remarks>
        public const string MessageServiceCountProperty =
            nameof(KeePassLib.Utility.MessageService.CurrentMessageCount);

        /// <summary>
        /// KeePass's progress window, open for as long as an operation of its own reports progress
        /// in it. The third thing a write asks.
        /// </summary>
        /// <remarks>
        /// Needed for the operation that raises neither of the other two: XML Replace, under Tools
        /// then Database Tools, merges its result back into the live database through
        /// `PwDatabase.MergeIn` with this window as the status logger, and the window's
        /// `ContinueWork` is `Application.DoEvents` on every call. By name rather than by type, as
        /// the dialogs are, so that a KeePass which renames it is caught by the host tests rather
        /// than by a build that no longer finds it.
        /// </remarks>
        public const string StatusProgressFormTypeName = "KeePass.Forms.StatusProgressForm";

        /// <summary>
        /// The method every merge runs inside: a synchronize, an import, XML Replace and a merge
        /// another plugin asks for. A read looks for it on KeePass's thread before it starts.
        /// </summary>
        /// <remarks>
        /// Never called by the plugin, which merges nothing: `MergeWatch` looks for it by name on
        /// the stack of the thread it is asked on, and every overload is meant, since the short
        /// one calls the long one. `nameof` for the reason
        /// <see cref="MainFormInteractionBlockedMethod"/> gives, which pins that a method of that
        /// name exists. That a merge still runs inside it, with a frame of its own to find, is
        /// what the host tests pin.
        /// </remarks>
        public const string DatabaseMergeMethod = nameof(KeePassLib.PwDatabase.MergeIn);

        /// <summary>
        /// The method that writes an export, the overload in which KeePass puts a copy in the place
        /// of the database's root group, and not the overload that shows the export dialog. Null
        /// for a KeePass without it. Never called by the plugin: `MergeWatch` looks for it.
        /// </summary>
        public static MethodInfo ExportMethod
        {
            get
            {
                return typeof(ExportUtil).GetMethod(
                    nameof(ExportUtil.Export),
                    new[] { typeof(PwExportInfo), typeof(FileFormatProvider), typeof(IOConnectionInfo), typeof(IStatusLogger) });
            }
        }

        /// <summary>
        /// KeePass's own resources, a class it keeps to itself, where the pictures of its menus and
        /// toolbars are.
        /// </summary>
        public const string ResourcesTypeName = "KeePass.Properties.Resources";

        /// <summary>
        /// The picture KeePass draws for Synchronize, a green pair of arrows sixteen pixels square,
        /// which Refresh on the pairing dialog shows: a static property of
        /// <see cref="ResourcesTypeName"/>, kept to KeePass as the class is.
        /// </summary>
        /// <remarks>
        /// **Each reading is a new picture**, since a resource manager makes a picture afresh each
        /// time a picture is asked for, so the plugin lets go of what it read once it has made the
        /// copy it keeps; the host tests pin that as well as the picture, since letting go of a
        /// picture KeePass kept would take the picture from KeePass's own window.
        /// </remarks>
        public const string RefreshPictureProperty = "B16x16_Reload_Page";

        /// <summary>
        /// The private method of `KdbxFile` that answers the least format a database can be saved
        /// in, which KeePass saves it in. It answers a `uint` and takes nothing.
        /// </summary>
        public const string LeastFormatMethod = "GetMinKdbxVersion";

        /// <summary>KDBX 4.1 as that method writes it, the major version in the upper half.</summary>
        public const uint FormatWithIconNames = 0x00040001;
    }
}
