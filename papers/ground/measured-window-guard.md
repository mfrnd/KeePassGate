# Measured: what the guard over KeePass's window rests on, before it is built

Run 2026-12-04 on this machine's desktop. The question: the guard of `STORE.md` §635 (the entry
dialog's save cancelled for an entry of the store, the commands that change a node disabled while
a node of the store is selected, the keys that bypass the menus swallowed, a drop refused by the
selection, Empty Recycle Bin disabled while the bin holds an entry of the store, the plugin's group
blocked from being deleted or moved as a command) was measured with a probe plugin in
`measured-hide-and-lock` (sections 3, 4 and 6.2). Which routes that measurement left out does the
guard stop, what does the recognizer the guard asks cost, and which names of KeePass 2.62 does the
guard reach?

**Everything in the tables is measured**: the window read through UI automation, the
accessibility interface or Win32 messages and pictured, the probe plugin's own log of what it saw
and did inside KeePass, and each file KeePass left read back with KeePassLib 2.62. What is read
from KeePass 2.62 is marked **read**; it was read from the IL of `KeePass.exe` with nothing run
(the source tree of the family `ground-keepass` was not on this machine), and nothing read is in a
table.

| Part | Cases | Counted runs | Not counted |
| --- | --- | --- | --- |
| G1, several entries in one dialog | `g1-multi`, `g1-multi-watch` | 4 | 0 |
| G2, the entry dialog's History tab | `g2-history`, `g2-history-watch` | 4 | 4 |
| G3, a store entry selected beside a user's | `g3-mixed`, `g3-mixed-watch` | 4 | 3 |
| G4, moves, sorts and deletes by command | `g4-commands`, `g4-commands-watch`, `g4-delete`, `g4-delete-watch`, `g4-above` | 10 | 6 |
| G5, the Find menu's list dialogs | `g5-lists`, `g5-lists-watch` | 4 | 2 |
| G6, a drop into the store | `g6-drop`, `g6-drop-watch` | 4 | 1 |
| G8, the names in the running window | `g0-names`, `g0-names-guard` | 4 | 0 |
| G7 and G8, in process | `guardcost`, `guardnames` | 4 | 0 |
| an earlier case again, as a check of the probe's switches | `b-block2` | 1 | 0 |
| total | | **39** | **16** |

Every window case ran twice, and the second run of each gave what the first gave, line for line
once clock times and drawn identifiers are masked (section 1.4).

**In short.** The guard as decided stopped every route of G1, G3 and G5, the drop of G6 and the
moves, sorts and deletes of G4 that a store node selected reaches. It did not stop: the History
tab's **Restore**, which writes the entry in KeePass's own code without the save the guard cancels;
**Paste Entry** under Entry, Data Exchange, which the probe's list of commands leaves enabled with
the plugin's group selected; **Delete Group of the recycle bin** while the bin holds an entry of
the store, which deletes that entry for good; **Delete Group and Duplicate Group of a group above
the store**; **Sort Recursively** of the root; and **Move to Group of a user's entry into the
plugin's group**, after which the guard treats that entry as the store's and keeps it there. The
recognizer costs about 0.4 µs for each entry it is asked about; the bin scan 45 ms over a bin of
100,000 entries.

**The evidence** is the family `spikes\storage\probes\desktop-hide-and-lock` on this branch:
`recorded\runs\<case>-1\` and `-2\` for each counted run (`run.log`, `plugin.log` with a `DRIVER`
line per step, `dump-before.txt`, `dump-after.txt`, `diff.txt` and the pictures),
`recorded\runs\not-counted\<case>-1-<why>\` with a `WHY.txt` each,
`recorded\runs\recheck-b-block2-1\`, `recorded\cost\` for the two in-process measurements, and
`recorded\logs\guard-batch-*.log` for the batches' console output. The work directory is written
`<work>`, the branch root `<branch>`, the temporary directory `<session>`. No database is copied.

## 1. How the runs were made

### 1.1 Programs, token, database

- **KeePass 2.62**, the pinned `.keepass\2.62` of the branch, copied into the work directory as
  `kp-hl` with the probe plugin `HideLock.dll` in `Plugins\HideLock`; a fresh `KeePass.config.xml`
  before every start, as in `measured-hide-and-lock` 1.
- **The token.** Every command of these runs, from the build of the probe to the last window, was
  started under a basic user token (`runas /trustlevel:0x20000`), so the driver itself runs under it
  and KeePass is its child. KeePass's token, read from the process: Administrators present only as
  a deny-only group, `TokenIsElevated` 1, integrity level High, as in the earlier desktop runs.
- **No drive letter.** A basic user token is refused `subst` ("Access denied", for any target), so
  the work directory is not mapped as `W:`. `Run.ps1 -NoDrive` uses the work directory under its
  own path in the branch's worktree, a path that names no user; no file dialog is opened in any
  case, and the pictures show `db.kdbx` and no path.
- **The database**, made a moment before each case by the probe (`probe\Hl.cs`, `hlbase`), the same
  shape as in `measured-hide-and-lock` 1: KeePassGate (searching and auto-type off) with ten store
  entries S1 to S10, S9 and S10 in its subgroup Archive, S11 in the recycle bin with KeePassGate as
  its previous parent, S12; Passwords with `Mail account` (one history item), `Bank` and `Linked`.
  The cases of G2 add the option `hist`: S3 then carries two history items, the older with another
  title, body and secret (`KPG admission 1 v0`), the newer with another title (`v1`). `g4-above`
  places KeePassGate under Passwords/Old/2019/Misc (`deep`).
- **The recognizer of the probe** is the one `measured-hide-and-lock` used: a store entry carries
  `KPG.Kind` or lies under a group named KeePassGate. The product's (section 8) tells the group by
  its identifier and an entry by its parent or the tag of its identifier; on this database both
  answer alike for every node the cases select.

### 1.2 The guard as run

Each G case runs under the guard as `STORE.md` §635 decides it, the probe's switches
`dialogs=cancelsave`, `menus=disable`, `keyfilter=decided`, `drag=block`, `dragsel=on`,
`guardbin=on`, with `names=on` and `timing=on` for the reads of section 9 and 10. Where what KeePass
does on a route had not been run, the same steps run again with nothing switched on (`-watch`).
Three switches are new, each off by default:

- `keyfilter=decided` swallows the keys §635 lists, Delete with any modifier, Alt with Up, Down,
  Home or End, Ctrl+V with any modifier and Shift+Insert, and leaves Enter, F2 and Insert to the
  entry dialog's cancelled save (`keyfilter=on` also swallowed those three);
- `names=on` logs the main menu, the tool bar and both context menus at the first update with a
  database open, each drop-down's items with their place on the screen as it opens (`Bounds`), and
  the tool bar's buttons whenever their state changes;
- `timing=on` sums the time the menu guard takes at each event.

### 1.3 Driving the windows

The desktop-windows family's `Ui.ps1` and `Kp.ps1` and this family's `Hl.ps1`, unchanged in what
they did for the earlier cases; the new cases are `scripts\Guard.ps1`. Four things cost time:

- **UI automation left items of the Entry menu out**: Add Entry, Select All and Rearrange were
  absent from every read of that drop-down, so the earlier "Move to Group" was looked for and not
  found (`measured-hide-and-lock` 4.2: it is under Rearrange). A menu below the menu bar is
  opened where the plugin's `Bounds` line places each item, with a click there.
- **The entry dialog's tabs are absent from UI automation**; a tab is clicked where the tab
  control's accessibility interface places it.
- **A single click on a row of a Find list dialog ends the dialog** and hands the entry to the main
  window.
- **A step that reorders the tree comes last**, since the driver clicks the tree at places read
  before and a rebuilt tree answers the accessibility interface with no rows.

### 1.4 Twice, and the earlier case again

`scripts\compare.py` holds each case's second run to its first: every line the driver wrote, the
plugin's lines about windows, saves, keys, drags and the store's fingerprint, and `diff.txt`, after
masking clock times, dates of the run, process numbers, screen coordinates, picture sizes, the
identifiers drawn for a copy (and the order they put a copy in), the file's hash and size, and how
many `DragOver` events a drag raised. All 17 cases: **same**. The in-process measurements ran twice:
`guardnames` byte for byte, `guardcost` with every answer alike and each time within a few percent.

`b-block2` of `measured-hide-and-lock` ran again with the extended probe: its `run.log` the same as
the record once clock times and process numbers are masked, its `diff.txt` "no difference" (the
same, but for a byte order mark), the plugin's refusals of the same drags with another number of
`DragOver` events. The new switches leave the earlier cases printing as before.

### 1.5 Not counted

16 runs, each in `recorded\runs\not-counted\` with its reason: the History tab looked for through UI
automation (2); the dialog's own row deleted and restored for a history item (2); "Edit Entry
(Quick)" looked for where KeePass names it "Edit Entries (Quick)" for several entries (2); the icon
picker's empty list read (1); the tree clicked at places read before a sort or a delete had moved
them (5); a run with the step list of the run set apart beside it (1); a list dialog's row asked
for its place after the dialog had closed (2); a step that stopped when a drag back had succeeded
(1).

## 2. G1: several entries in one dialog

KeePassGate selected, Ctrl+A and Enter opened "Edit Entries (9)", every field "(Multiple values)";
the URL box was typed into. A store entry and a user's entry selected together (Find, All, then
Bank and, with Ctrl, KPG grant 1) opened "Edit Entries (2)". The plugin decides from
`MultipleValuesEntryContext.Entries` and found the store in both (`store=True`).

| Step | Under the guard | Nothing switched on |
| --- | --- | --- |
| Edit Entries (9): OK | `EntrySaving cancelled`, the dialog stays open, OK enabled | the dialog closed with OK; **all nine entries saved** with the URL, each with a history item holding the earlier version and the edit's modification time |
| the same: Escape, "Do you want to save the changes before closing?" Yes | `EntrySaving cancelled` again, the dialog stays; Escape and No closed it with Cancel | (closed already) |
| Edit Entries (2), store and user's: OK, then Escape and Yes | cancelled both times; **Bank's edit is not saved either**; No closed it | both saved, S1 with a second history item |
| the file | no entry changed; only the groups' access times and usage counts | as above |

## 3. G2: the entry dialog's History tab

S3 opened, its History tab: four rows, "Dialog (unsaved)", "Current (01.11.2026 11:12:00)" and the
two history items, newest first.

| Step | Under the guard | Nothing switched on |
| --- | --- | --- |
| the newer history item selected, Delete | the list holds three rows | the same |
| the other item selected, Restore, after the delete | nothing: the dialog stays, unchanged | nothing |
| OK | `EntrySaving cancelled`, the dialog stays | closed with OK: **the history item deleted** in the file, a history item of the version before the edit added (two in all) |
| Escape, Yes | cancelled, the dialog stays; No closed it with Cancel | (closed already) |
| S3 opened again, the oldest item selected, **Restore** on a dialog changed in nothing | **the dialog closed at once with OK; no `EntrySaving`** reached the plugin (`WindowRemoved ... result=OK`) | the same |
| the file after that Restore | **S3's current version is the oldest version** (title `KPG admission 1 v0`, its `KPG.Body` and `KPG.Secret`), the version that was current is a history item (three in all), the modification time that of the click | the current version the oldest, two history items |

**Read** (`PwEntryForm.OnBtnHistoryRestore`): with exactly one history item selected, the dialog
unmodified (`HasModifiedEntryEx` false) and its history list as long as the entry's, the button
calls `m_pwEntry.RestoreFromBackup` on the entry itself, then `Touch`, sets `m_bForceClosing` and
`DialogResult.OK`. `SaveEntry`, the only place `EntrySaving` is raised, and only for the entry
itself (`pe == m_pwEntry`), is not called. A history item deleted first makes the lengths differ,
which is why Restore after a Delete did nothing. Of the dialog's methods, only `SaveEntry`,
`OnBtnHistoryRestore` and `OnFormClosed` (`Touch`) write the entry itself (**read**, every method
of `PwEntryForm` scanned for a call on `m_pwEntry` that changes it).

## 4. G3: a store entry selected beside a user's

Find, All; Bank, then KPG grant 1 with Ctrl. The main window then lists the results, with
Passwords as the selected group.

| Command or key | Under the guard | Nothing switched on |
| --- | --- | --- |
| the Entry menu | Edit Entries..., Edit Entries (Quick), Duplicate Entries..., Delete Entries and Rearrange disabled; Add Entry, Select All, Compare and Data Exchange enabled | every item enabled |
| the context menu (Shift+F10) | Add Entry and Select All enabled, Edit Entries, Edit Entries (Quick), Delete Entries and Rearrange disabled | |
| Edit Entries (Quick), Icon..., an icon, OK | **the submenu disabled**: Icon and Add Tag cannot be reached | both entries get the icon, each a history item |
| Edit Entries (Quick), Add Tag, kpgtag | the same | both entries tagged, a further history item each |
| Alt+Down | swallowed (`KeySwallowed list key=Down mods=Alt`) | nothing visible |
| Ctrl+D | nothing: the disabled item's shortcut does not fire | "Duplication Options", OK: "KPG grant 1 - Copy" and "Bank - Copy" under new identifiers |
| Delete | swallowed | "Are you sure you want to move the selected entries to the recycle bin? - Bank - KPG grant 1", Yes: both in the bin |
| the file | no entry changed | as above |

A user's entry selected beside a store entry is held by the guard as the store entry is.

## 5. G4: moves, sorts and deletes by command

### 5.1 With a node of the store selected

| Command | Under the guard | Nothing switched on |
| --- | --- | --- |
| S2: Entry, Rearrange, Move to Group, Passwords | Rearrange disabled | S2 in Passwords |
| S6: Entry, Rearrange, Move Entry to Top, One Up, One Down, to Bottom | Rearrange disabled | each move made |
| S11 in the recycle bin: Entry, Rearrange, Move to Previous Parent Group | Rearrange disabled | **offered disabled by KeePass itself** for S11 |
| S12 copied (Ctrl+Shift+C); KeePassGate selected: Entry, Data Exchange, **Paste Entry** | **enabled; a copy of S12 pasted into KeePassGate** under a new identifier | the same |
| KeePassGate: the tool bar | Add Entry disabled; New, Open and Save Database, Find, Find Entries and Lock Workspace enabled; the copy, URL and auto-type buttons disabled with no entry selected | Add Entry enabled |
| S1: Entry, Data Exchange | Copy Entry (Encrypted), Copy Entry (Unencrypted), Paste Entry, Print Entry..., Export Entry... enabled | the same |
| KeePassGate: Group, Data Exchange | Copy Group twice, Print Group..., Export Group... enabled; Paste Group disabled (an entry on the clipboard) | the same |
| the context menus' **More Commands** | opens the main Entry or Group menu itself (the plugin saw `m_menuEntry` and `m_menuGroup` open), with the guard's states | |
| Archive: Shift+Delete | swallowed on the tree | "Are you sure you want to permanently delete the selected group? - KPG grant 9 - KPG admission 10", Delete: Archive, S9 and S10 gone, three deletion records |
| KeePassGate: Group, Rearrange, Sort Direct Subgroups and Sort Recursively | Rearrange disabled | both offered disabled (a single subgroup, then none) |
| KeePassGate: Group, Rearrange, Move Group to Top, One Up, One Down, to Bottom | Rearrange disabled | each move made |
| the root: Group, Rearrange, **Sort Recursively** | **enabled and run**: the root's groups reordered, KeePassGate among them | the same |
| KeePassGate: Group, Delete Group | disabled | "Are you sure you want to move the selected group to the recycle bin?" Yes: KeePassGate with Archive in the bin |

### 5.2 With a group selected that holds the store and is not a node of it

| Command | Under the guard | Nothing switched on |
| --- | --- | --- |
| **the recycle bin, holding S11: Group, Delete Group** | **enabled**: "Are you sure you want to permanently delete the selected group? - KPG grant 11", Delete: **the bin and S11 gone for good**, two deletion records | the same, after KeePassGate had been moved into the bin: the bin, KeePassGate, Archive and every store entry gone for good, fifteen records |
| KeePassGate under Passwords/Old/2019/Misc; **Passwords: Group, Duplicate Group** | **enabled**: "Duplication Options", OK: a second Passwords with a copy of everything below it, **a second KeePassGate under a new identifier**, searching and auto-type off as the original, its entries titled "... - Copy" under new identifiers | not run |
| the same: **Passwords: Group, Delete Group** | **enabled**: "Are you sure you want to move the selected group to the recycle bin? ... - KPG grant 1 ...", Yes: Passwords with the whole store in the bin | not run |
| the same: the recycle bin, Group, Empty Recycle Bin | **disabled** (the bin holds store entries) | not run |

Under the guard the menu items read disabled through the plugin's own read of each drop-down as it
opened, after KeePass had set them; KeePass enabled them again at each event and the guard,
running after it, disabled them every time, as in `measured-hide-and-lock` 4.2.

## 6. G5: the Find menu's list dialogs

| Dialog | What it lists of the store | What it offers |
| --- | --- | --- |
| Last Modified Entries... | all 12 store entries with the user's 3, title, user name, time | Print..., Export..., a filter box; no context menu and no edit |
| Large Entries... | all 12 | the same |
| History... | all 12, with every version event | the same |
| Password Quality... | none (Mail account, Bank, Linked) | the same, with a button hiding the passwords |
| Duplicate Passwords... | "No duplicate passwords have been found." | |
| Similar Passwords (Pairs)... | none | the same as Password Quality |

**Read** (`ListViewForm`, `MainForm.CreateAndShowEntryList`): the dialog's public members are
`InitEx`, `ResultItem`, `ResultGroup`, `FlagsEx`, `DatabaseEx` and `EnsureForeground`; its controls
a list, and a tool bar with print, export, hide and filter; nothing in it writes an entry. The main
window, given `ResultItem`, shows the entry's group and selects the entry.

A single click on a store entry's row closed the dialog, and the main window showed KeePassGate
with that entry selected. Delete then: under the guard swallowed each time (three
`KeySwallowed list key=Delete`); with nothing switched on, "Are you sure you want to move the
selected entry to the recycle bin?" Yes, and for an entry already in the bin "permanently delete",
Delete. The list dialogs offer no route of their own: what they hand over meets the main window's
guard.

## 7. G6: a drop into the store

| Step | Under the guard | Nothing switched on |
| --- | --- | --- |
| Find, All: Bank's row dragged onto KPG grant 1's row in the list | nothing happened | nothing happened |
| Passwords: Bank dragged onto KeePassGate in the tree | **refused**: `DragBlocked tree ... onto the store group` at every `DragOver`; Bank stays in Passwords | Bank in KeePassGate |
| Passwords: Mail account, **Entry, Rearrange, Move to Group, KeePassGate** | **enabled: Mail account in KeePassGate** (a user's entry selected is no node of the store) | the same |
| KeePassGate: Mail account selected | **the Entry menu's changing commands disabled**, as for a store entry; a drag back to Passwords refused (`store entries selected while dragging`); Rearrange disabled for the move back | dragged back to Passwords |
| the file | Mail account in KeePassGate | Bank in KeePassGate, Mail account back in Passwords |

**Read**: the entry list has a handler for the start of a drag and none for a drop
(`OnPwListItemDrag`; the drop handlers are the tree's), which is why the row dropped on a row did
nothing.

**What a user's entry in the plugin's group does to the store** (reasoning): the store's reading
takes as candidates only entries with a string whose name begins `KPG.` (`STORE.md` §621), so a
user's entry moved there is no record and changes no answer. The API's guard (`StoreNodes.Holds`)
holds an entry by its parent group as well, so the API hides it from then on, and the window guard,
asking the same recognizer, keeps it from being changed or moved out while the guard is on. Bank
was kept out only because the drop was judged by its target as well as by the selection.

## 8. G7: what the recognizer costs

In process (`probe\Guard.cs`, `guardcost`), KeePassLib 2.62, no window, the recognizer written as
the product writes it: a group by the eight bytes `KPG/STOR` at the start of its identifier, with
every group above it; an entry by its parent group, then by the first three bytes of its identifier
among the tags of the kinds under each store key, then by its identifier in hexadecimal among the
copies that passed their check. The reading: two store keys, 24 tags, 50 passing copies. User
entries sit four groups below the root. Median of 1,001 calls (101 for 10,000 entries, 51 for
100,000), after 20 (5) calls not counted, 64-bit process, 12 processors, Stopwatch at 10 MHz.

| Selection, `Any` as the guard asks | Entries | Run 1, µs | Run 2, µs | ns per entry |
| --- | --- | --- | --- | --- |
| user entries (every entry asked) | 1 | 3.8 | 3.9 | |
| store entries in the plugin's group (the first answers) | 1 | 3.1 | 3.1 | |
| user entries | 100 | 45.5 | 45.9 | 455 to 459 |
| store entries | 100 | 3.2 | 3.1 | |
| user entries, one store entry outside the group last | 100 | 44.4 | 44.6 | |
| user entries | 10,000 | 4,172 | 4,119 | 412 to 417 |
| store entries | 10,000 | 3.2 | 3.1 | |
| user entries, one store entry outside the group last | 10,000 | 4,126 | 4,177 | |

| The recycle bin, `GetEntries(true)` then `Any` | Entries | Run 1, µs | Run 2, µs | ns per entry |
| --- | --- | --- | --- | --- |
| empty | 0 | 3.2 | 3.2 | |
| user entries only | 1,000 | 407 | 405 | 405 to 407 |
| user entries, one store entry last | 1,000 | 411 | 403 | |
| user entries only | 100,000 | 47,270 | 45,271 | 453 to 473 |
| user entries, one store entry last | 100,000 | 45,601 | 44,085 | |

About 3 µs of every call are fixed; each entry asked adds about 0.4 µs. Not measured: what a
reading of the store costs to obtain (the tags and the passing copies), which the API's guard holds
per request.

**The menu guard in the window** (`timing=on`, the probe's own implementation, which looks each
item up by name in the whole menu at every event, over this database's nine-entry store group):
median 0.2 to 1.9 ms per event across the cases, the 90th percentile up to 4.3 ms, the longest
5.3 ms, at 7 to 64 events per case. It runs at every `UIStateUpdated`, every opening of the Entry
and Group menus and of the two context menus, and the bin scan inside it at each of those events.

## 9. G8: the names the guard reaches

Read off KeePass 2.62 by reflection (`guardnames`, the same twice) and by the running window
(`names=on`, `g0-names` and `g0-names-guard`, both runs alike). Every name below is a designer
name, reached through public lookups (`Control.Controls.Find`, `ToolStripItemCollection.Find`,
`MainForm.MainMenuStrip`, a control's `ContextMenuStrip`); none is API.

| Where | Names |
| --- | --- |
| controls | `m_tvGroups` (`KeePass.UI.CustomTreeViewEx`), `m_lvEntries` (`CustomListViewEx`), `m_toolMain` (`CustomToolStripEx`), `m_menuMain` (`CustomMenuStripEx`, the main window's `MainMenuStrip`), `m_ctxGroupList` and `m_ctxPwList` (`CustomContextMenuStripEx`, the tree's and the list's `ContextMenuStrip`) |
| menus whose opening the guard follows | `m_menuEntry`, `m_menuGroup` |
| Entry menu | `m_menuEntryAdd`, `m_menuEntryEdit`, `m_menuEntryEditQuick`, `m_menuEntryDuplicate`, `m_menuEntryDelete`, `m_menuEntryRearrange`, `m_menuEntryDX`, `m_menuEntryClipPaste` |
| Edit Entry (Quick) | `m_menuEntryIcon`, `m_menuEntryColor` (`m_menuEntryColorStandard`, `...LightRed`, `...LightGreen`, `...LightBlue`, `...LightYellow`, `...Custom`), `m_menuEntryTagAdd`, `m_menuEntryTagNew`, `m_menuEntryTagRemove`, `m_menuEntryExpiresNow`, `m_menuEntryExpiresNever`, `m_menuEntryOtpGenSettings` |
| Entry, Rearrange | `m_menuEntryMoveToTop`, `m_menuEntryMoveOneUp`, `m_menuEntryMoveOneDown`, `m_menuEntryMoveToBottom`, `m_menuEntryMoveToGroup` (filled at its opening, one unnamed item per group, indented by depth), `m_menuEntryMoveToPreviousParent` |
| Group menu | `m_menuGroupAdd`, `m_menuGroupEdit`, `m_menuGroupDuplicate`, `m_menuGroupDelete`, `m_menuGroupEmptyRB`, `m_menuGroupRearrange`, `m_menuGroupDX`, `m_menuGroupClipPaste` |
| Group, Rearrange | `m_menuGroupMoveToTop`, `m_menuGroupMoveOneUp`, `m_menuGroupMoveOneDown`, `m_menuGroupMoveToBottom`, `m_menuGroupMoveToPreviousParent`, `m_menuGroupSort`, `m_menuGroupSortRec` |
| the list's context menu | `m_ctxEntryAdd`, `m_ctxEntryEdit`, `m_ctxEntryEditQuick` (with `m_ctxEntryIcon`, `m_ctxEntryColor` and its six, `m_ctxEntryTagAdd`, `m_ctxEntryTagNew`, `m_ctxEntryTagRemove`, `m_ctxEntryExpiresNow`, `m_ctxEntryExpiresNever`, `m_ctxEntryOtpGenSettings`), `m_ctxEntryDelete`, `m_ctxEntryRearrange` (with `m_ctxEntryMoveToTop`, `...MoveOneUp`, `...MoveOneDown`, `...MoveToBottom`, `m_ctxEntryMoveToGroup`, `m_ctxEntryMoveToPreviousParent`), and an unnamed "More Commands" that opens `m_menuEntry` |
| the tree's context menu | `m_ctxGroupAdd`, `m_ctxGroupEdit`, `m_ctxGroupDelete`, `m_ctxGroupEmptyRB`, `m_ctxGroupRearrange` (with `m_ctxGroupMoveToTop`, `...MoveOneUp`, `...MoveOneDown`, `...MoveToBottom`, `m_ctxGroupMoveToPreviousParent`, `m_ctxGroupSort`, `m_ctxGroupSortRec`), and an unnamed "More Commands" that opens `m_menuGroup` |
| tool bar | `m_tbAddEntry` (a split button) with `m_tbAddEntryDefault`; no other button changes a node: `m_tbNewDatabase`, `m_tbOpenDatabase`, `m_tbSaveDatabase`, `m_tbSaveAll`, `m_tbCopyUserName`, `m_tbCopyPassword`, `m_tbOpenUrl`, `m_tbCopyUrl`, `m_tbAutoType`, `m_tbFind`, `m_tbEntryViewsDropDown`, `m_tbLockWorkspace`, `m_tbQuickFind`, `m_tbCloseTab` |
| the entry dialog | `m_btnHistoryRestore` (section 3; not reached by the guard as decided) |
| public members | `GlobalWindowManager.WindowAdded` and `WindowRemoved`; `PwEntryForm.EntrySaving` (`EventHandler<CancellableOperationEventArgs>`), `EntryRef`, `MultipleValuesEntryContext`, `EditModeEx`; `MainForm.UIStateUpdated`, `GetSelectedEntries()`, `GetSelectedGroup()`, `ActiveDatabase`, `MainMenuStrip`, `DefaultEntryAction` |
| private, read and not used | `PwEntryForm.m_pwEditMode` (`PwEditMode`), `GroupForm.m_pwGroup` (`PwGroup`) |

Shortcut keys the menu items carry themselves (WinForms fires these from a disabled item never and
from an enabled hidden item always): Add Entry Ctrl+I, Duplicate Entry Ctrl+D, Copy User Name
Ctrl+B, Expand and Collapse Recursively Ctrl+\* and Ctrl+/. Delete, the Alt moves, Enter and the
paste shortcut are shown on the items and handled by the tree's and the list's own key handlers
(`measured-hide-and-lock` 4.1). Empty Recycle Bin carries no shortcut and is on no tool bar button.

## 10. Not run, and why

- **XML Replace, Database Maintenance, Delete Duplicate Entries, Delete Empty Groups, Import,
  Synchronize**: outside the guard by §635, measured in `measured-desktop-windows` 5 and 6; not
  run again.
- **Delete Group of a group above the store followed by Delete Group of the recycle bin**: each
  half run (5.2), not the two in one case.
- **A user's entry pasted into the plugin's group, and Duplicate Group of the plugin's group's
  parent at the root**: follow from the rows of 5.1 and 5.2, not run.
- **Paste between two databases**: one database per run.
- **The OTP generator settings, the colors and Expires of Edit Entries (Quick) on a mixed
  selection**: the submenu is disabled as a whole under the guard; without it, Icon and Add Tag
  were run.
- **What a reading of the store costs to obtain**: the product's reading was not built here.
- **The product's recognizer in the window**: the window cases ask the probe's (1.1).
- **The guard as product code with its switch**: not built yet (`STORE.md` §644, item 4).

## 11. What can be relied on in KeePass 2.62

**The guard as decided stops**, in the cases run here: every save of the dialog for several
entries, OK and Yes alike, including a selection that mixes the store with a user's entry; the
quick edits, the moves, the duplicate and the delete of a mixed selection; every Rearrange command
of a store entry and of the plugin's group, including Move to Group and Move to Previous Parent
Group; Delete for good of a subgroup of the store by Shift+Delete; Delete Group of the plugin's
group; Empty Recycle Bin while the bin holds a store entry; a drop onto the plugin's group, and a
drag of a store entry; every change offered through the Find menu's list dialogs, which only hand
the entry to the main window.

**It does not stop:**

1. **The History tab's Restore** on a store entry's dialog changed in nothing: KeePass writes the
   chosen version over the entry itself and keeps the current version as a history item, with no
   `EntrySaving`. The button is `m_btnHistoryRestore`, reachable by name through the dialog's
   controls.
2. **Entry, Data Exchange, Paste Entry** with the plugin's group selected: a copy of a store entry
   under a new identifier lands in the plugin's group. The command changes a node, so it belongs
   to the commands §635 disables; the probe's list lacks `m_menuEntryClipPaste` (and
   `m_menuGroupClipPaste`).
3. **Delete Group of the recycle bin** while it holds a store entry: the store entries in it are
   deleted for good, with one question naming them. Empty Recycle Bin is guarded for the same bin.
4. **Delete Group and Duplicate Group of a group above the store**, and **Sort Recursively** of the
   root: the selection is no node of the store.
5. **Move to Group of a user's entry into the plugin's group**: the move is not refused, and the
   moved entry is held by the guard from then on as the store's, since the recognizer counts an
   entry in the plugin's group as the store's.

**What it costs**: about 0.4 µs for each entry the recognizer is asked about and 3 µs a call, so a
selection of 10,000 user entries costs 4 ms each time the guard asks; the bin scan costs the same
per binned entry, 0.4 ms at 1,000 and 45 ms at 100,000, at every event the menu guard follows.
