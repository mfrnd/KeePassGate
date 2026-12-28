# The tabs and dialogs

Traps in WinForms and in KeePass's dialogs. `FINDINGS.md` section 28 has the measured facts, and
`DECISIONS.md` the decisions, under "Pairing and renewal", "The settings tab and the dialogs",
"Conventions of the code" and "The grant editor".

## Dialogs and closing

- **The tab writes nothing at a press.** A press goes into the buffer, and `FormClosed` with
  `DialogResult.OK` applies it. The buffer holds acts and is composed again at OK, never written
  back as a snapshot.
- **A dialog directly over KeePass's main window is shown through `WindowEnabling.ShowDialog`**,
  because a trigger of KeePass's can run under it and enable the main window behind it. A dialog
  opened from the KPG tab belongs to KeePass's settings dialog and is shown with a plain
  `ShowDialog`. The approval dialogs are not registered with `GlobalWindowManager`.
- **An approval dialog takes no focus, and no key approves it**, because a client decides when it
  comes up.
- **`FormClosed` of a modal dialog comes from the dialog's own loop**, after a save that pumped
  under it.
- **An earlier version of an entry has no parent group.** `NodeDialog` reads through the entry
  itself.

## Controls

- **A `ToolStripDropDown` is never disposed in its own `Closed` handler**: the exception reaches the
  message loop and ends KeePass. `GrantPanel.Finish` defers it. A drop-down can outlive its window.
- **Code never closes a menu of `SplitButton`.** The next menu would close as it opens.
- **A single line `TextBox` gets no `KeyDown` for Enter** on a form with an `AcceptButton`. Use
  `PreviewKeyDown` and `IsInputKey`.
- **A `DataGridView` keeps Enter and Escape for itself.** `DialogGrid` hands both to the dialog.
- **A control made visible before its parent has a window can change its place in `Controls`**, and
  docking follows that order.
- **A page added after the dialog has scaled is not scaled.** `TabPageInjector` does it. A window of
  the plugin's own needs an `AutoScaleMode`.
- **A picture for a tab lives as long as its `ImageList`.** `Images.Add` does not copy it.
- **GDI+ replaces a missing font without an error.** Compare the family's name afterwards.
- **A tooltip is read right to left when the form is.** Its text goes through `Tooltips.Wrapped`.

## Texts and layout

- **A page has 449 by 314 at the normal scaling** and never scrolls. `GateTabFitsTests` and
  `GrantTabFitsTests` measure it, with the longest texts.
- **In the grant editor, a text above the table takes at most two lines**, since each line costs a
  row, and no sentence names a profile or a client. A cell may.
- **A color alone never carries information.** The State column, a tooltip and the accessible text
  have it as well.
- **Every distance comes from `Spacing`**: `Gap`, `Tight` and `Window`. No number but zero goes into
  a `Padding`.
- **KeePass's own commands, keys and dialogs are left alone**: never disabled, hidden or
  intercepted.
- **`AccessibleName` is set only on a control without text of its own**, since it replaces the text
  for a screen reader. Tests find a control by `Name`.
- **A changed tab changes its pictures.** `build.ps1 -Task Screenshots` retakes them; commit those
  of the changed tab alone.
