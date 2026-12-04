using System.Collections.Generic;

namespace KeePassGate.Bridge
{
    /// <summary>
    /// The names in KeePass's main window that the guard over it reaches, `STORE.md` §635.
    /// </summary>
    /// <remarks>
    /// **Designer names, not an interface**, reached through public lookups: `Control.Controls.Find`,
    /// `ToolStripItemCollection.Find`, the window's `MainMenuStrip` and a control's
    /// `ContextMenuStrip`. Read off KeePass 2.62 by reflection and in the running window
    /// (`measured-window-guard` 9). The items of the two context menus are no fields of the main
    /// window: KeePass makes them as copies of the main menu's items, named by the main menu's names
    /// with `m_menu` turned into `m_ctx`, and the guard finds them once a database is open, rather
    /// than as the plugin loads. `KeePassContractTests` pins every name here.
    ///
    /// **The commands that only read stay enabled**, and so do Edit Entry and Edit Group: the
    /// entry dialog's save is the guard's to cancel, and the group dialog is not guarded
    /// (decision 22), so that the operator can still look at a node of the store and switch on its
    /// group's searching and auto-type.
    /// </remarks>
    public static class GuardedCommands
    {
        /// <summary>The group tree, which takes a drop.</summary>
        public const string Tree = "m_tvGroups";

        /// <summary>The entry list.</summary>
        public const string List = "m_lvEntries";

        /// <summary>The main tool bar.</summary>
        public const string ToolBar = "m_toolMain";

        /// <summary>The Entry menu.</summary>
        public const string EntryMenu = "m_menuEntry";

        /// <summary>The Group menu.</summary>
        public const string GroupMenu = "m_menuGroup";

        /// <summary>The Entry menu's Data Exchange, which holds Paste Entry.</summary>
        public const string EntryData = "m_menuEntryDX";

        /// <summary>The Group menu's Data Exchange, which holds Paste Group.</summary>
        public const string GroupData = "m_menuGroupDX";

        /// <summary>The menus whose opening the guard follows, after KeePass sets their items.</summary>
        public static readonly IReadOnlyList<string> Menus = new[] { EntryMenu, GroupMenu, EntryData, GroupData };

        /// <summary>
        /// The commands that change the selected entries, disabled while any of them is a node of
        /// the store: the quick edits, Duplicate, Delete and Rearrange, with its moves, Move to
        /// Group among them.
        /// </summary>
        public static readonly IReadOnlyList<string> OfEntries = new[]
        {
            "m_menuEntryEditQuick", "m_menuEntryDuplicate", "m_menuEntryDelete", "m_menuEntryRearrange",
            "m_ctxEntryEditQuick", "m_ctxEntryDelete", "m_ctxEntryRearrange",
        };

        /// <summary>
        /// The commands that change the selected group or what it holds, disabled while it is a
        /// node of the store: Add Group, Duplicate Group, Delete Group, Rearrange with its moves and
        /// sorts, and what puts an entry or a group into it, Add Entry and both pastes.
        /// </summary>
        public static readonly IReadOnlyList<string> OfGroup = new[]
        {
            "m_menuGroupAdd", "m_menuGroupDuplicate", "m_menuGroupDelete", "m_menuGroupRearrange", "m_menuGroupClipPaste",
            "m_menuEntryAdd", "m_menuEntryClipPaste",
            "m_ctxGroupAdd", "m_ctxGroupDelete", "m_ctxGroupRearrange", "m_ctxEntryAdd",
            "m_tbAddEntry",
        };

        /// <summary>Empty Recycle Bin, disabled while the bin holds an entry of the store.</summary>
        public static readonly IReadOnlyList<string> OfBin = new[] { "m_menuGroupEmptyRB", "m_ctxGroupEmptyRB" };
    }
}
