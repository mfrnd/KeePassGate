namespace KeePassGate.Host.Tests.Live
{
    /// <summary>
    /// The pictures the documentation is written around, named once.
    /// </summary>
    /// <remarks>
    /// One place rather than two, because a name that drifts between the fixture that writes a file
    /// and the page that shows it produces a broken image on a published page and nothing anywhere
    /// that says so. `build.ps1 -Task Lint` closes the other half of that loop: it refuses an image
    /// no page refers to and a reference to an image that is not there.
    ///
    /// They are declared in the order the fixture takes them in, which is the order of
    /// <see cref="Expected"/>; the pages that show them put them in an order of their own.
    /// </remarks>
    internal static class DocumentationImages
    {
        /// <summary>The window the Tools menu opens: what is loaded, and whether it is serving.</summary>
        public const string PluginStatus = "plugin-status";

        /// <summary>The KPG tab on a database that has never had an authority.</summary>
        public const string AuthorityBeforeCreating = "authority-before-creating";

        /// <summary>The same tab once there is one: fingerprint, dates and record count.</summary>
        public const string AuthorityAfterCreating = "authority-after-creating";

        /// <summary>The clients page with an invitation outstanding and its code on screen.</summary>
        public const string ClientsInvitation = "clients-invitation";

        /// <summary>The dialog raised while a client waits, naming what it asked for.</summary>
        public const string PairingApproval = "pairing-approval";

        /// <summary>The clients page, with an admitted client on it.</summary>
        public const string ClientsAdmitted = "clients-admitted";

        /// <summary>The profiles page: the names this database keeps, and what grants them.</summary>
        public const string Profiles = "profiles";

        /// <summary>The access tab on a group dialog, with a rule written into it.</summary>
        public const string GroupAccess = "group-access";

        /// <summary>The same tab on an entry dialog, showing what the group above already grants.</summary>
        public const string EntryAccess = "entry-access";

        /// <summary>
        /// The tab on a group whose rule copies of the database changed apart: the rule's versions
        /// bound by a bracket, a version taking the rule off among them.
        /// </summary>
        public const string RuleVersions = "rule-versions";

        /// <summary>The tab on a group with a limit under the inherited rule the limit cuts.</summary>
        public const string RuleLimit = "rule-limit";

        /// <summary>The tab on a group whose box copies of the database set differently.</summary>
        public const string RuleBoxMixed = "rule-box-mixed";

        /// <summary>The message after an OK on a group dialog that left a change of the tab out.</summary>
        public const string RuleNotKept = "rule-not-kept";

        /// <summary>The Certificate Authority page over a stopped store, offering Seal store again.</summary>
        public const string StoreStopped = "store-stopped";

        /// <summary>The dialog Seal store again opens: what the deletion records show as deleted, and what sealing makes of it.</summary>
        public const string SealAgain = "seal-again";

        /// <summary>The Store page over a store past half its room, offering Compact store.</summary>
        public const string StorePage = "store-page";

        /// <summary>The dialog Compact store opens: the room before and after, and the names it moves.</summary>
        public const string CompactStore = "compact-store";

        /// <summary>
        /// The clients page with two clients whose renewals stand refused, and the row menu of one
        /// of them open on the answer and Allow renewal.
        /// </summary>
        public const string ClientsStandingAnswers = "clients-standing-answers";

        /// <summary>
        /// The Assignments page over the clients of the picture before it, grouped by client.
        /// </summary>
        public const string Assignments = "assignments";

        /// <summary>The dialog raised when an admitted client asks for a new certificate.</summary>
        public const string RenewalApproval = "renewal-approval";

        /// <summary>
        /// The dialog a synchronize raises when a file brings a store under a key of its own,
        /// asking which store to keep.
        /// </summary>
        public const string StoreChooser = "store-chooser";

        /// <summary>The Certificate Authority page over a store left split between store keys.</summary>
        public const string StoreSplit = "store-split";

        /// <summary>
        /// The dialog a synchronize raises when two copies each made an authority of their own,
        /// asking which one to keep.
        /// </summary>
        public const string AuthorityChooser = "authority-chooser";

        /// <summary>
        /// The one that moves: a client paired, reading what its rule allows, refused what it does
        /// not, revoked, and refused again, with its terminal beside the operator's KeePass.
        /// </summary>
        public const string Lifecycle = "lifecycle";

        /// <summary>The pictures that move, which are GIFs where every other one is a PNG.</summary>
        private static readonly string[] Moving = { Lifecycle };

        /// <summary>The file a picture is written to: its name, and the extension its kind takes.</summary>
        /// <remarks>
        /// The names are written without one, because every page refers to a still by the same
        /// shape of name and only the moving picture differs. Deciding the extension here keeps
        /// that difference in one place, beside the list it is a fact about.
        /// </remarks>
        public static string FileName(string name)
        {
            return name + (System.Array.IndexOf(Moving, name) >= 0 ? ".gif" : ".png");
        }

        /// <summary>Every one of them, in the order one session takes them.</summary>
        /// <remarks>
        /// The fixture's order rather than any reading order, because that is the one this file
        /// can be checked against: the pages that show these arrive later and put them in an order
        /// of their own. What the list is actually for is the count, and the test compares it
        /// without regard to order, so a sequence written here that matched nothing would be a
        /// sentence nothing could contradict.
        /// </remarks>
        public static readonly string[] Expected =
        {
            PluginStatus,
            AuthorityBeforeCreating,
            AuthorityAfterCreating,
            ClientsInvitation,
            PairingApproval,
            ClientsAdmitted,
            Profiles,
            GroupAccess,
            EntryAccess,
            RuleVersions,
            RuleLimit,
            RuleBoxMixed,
            RuleNotKept,
            StoreStopped,
            SealAgain,
            StorePage,
            CompactStore,
            ClientsStandingAnswers,
            Assignments,
            RenewalApproval,
            StoreChooser,
            StoreSplit,
            AuthorityChooser,
            Lifecycle
        };
    }
}
