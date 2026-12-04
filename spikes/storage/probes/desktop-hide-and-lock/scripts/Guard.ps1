# The cases of the window guard's measurement (`measured-window-guard.md`), dot-sourced by
# Cases.ps1 after its own cases. Each G case runs under the guard as STORE.md §635 decides it
# ($script:Decided) and, where what KeePass does on that route was not run before, with nothing
# switched on (watch only). Every step is marked in the plugin's log (DRIVER lines).

# The guard as decided: the entry dialog's save cancelled, the commands disabled, the decided keys
# swallowed, a drop refused (by the drag's target and by the selection), Empty Recycle Bin guarded;
# the names read off the running window and the menu guard's time summed.
$script:Decided = @{ dialogs = 'cancelsave'; menus = 'disable'; keyfilter = 'decided'; drag = 'block'; dragsel = 'on'; guardbin = 'on'; names = 'on'; timing = 'on' }
$script:Watch = @{ watch = 'on'; names = 'on' }

$script:GuardAnswers = @('*Unhandled exception*', 'Continue', '*recycle bin*', 'Yes', '*permanently delete*', 'Delete', '*Duplication Options*', 'OK', '*Are you sure*', 'Yes')

# Selects one more entry of the list shown, with Ctrl held, as a person adds to a selection.
function Ctrl-ClickEntry($kp, [string] $Title) {
    $list = Kp-List $kp
    $item = Kp-Entries $kp | Where-Object { $_.Name -eq $Title } | Select-Object -First 1
    if (-not $item) { throw "no entry $Title in the list" }
    $loc = [DeskMsaa]::Location([IntPtr](Get-Handle $list), $item.Id).Split(',')
    [DeskNative]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    Click-At ([int]$loc[0] + 30) ([int]$loc[1] + [int]$loc[3] / 2)
    Start-Sleep -Milliseconds 100
    [DeskNative]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 400
}

# The selection of a store entry beside a user's entry: Find, All lists both; Bank, then
# KPG grant 1 with Ctrl.
function Select-Mixed($kp) {
    # Once more where the Find menu did not open at the first click.
    if (-not (Try-Menu $kp @('Find', 'All') 'find-all')) { [void](Try-Menu $kp @('Find', 'All') 'find-all') }
    Start-Sleep -Milliseconds 900
    [void](Kp-SelectEntry $kp $null 'Bank')
    Ctrl-ClickEntry $kp 'KPG grant 1'
    Say "mixed selection: status <<$(Kp-StatusText $kp)>>"
}

function Plugin-Lines { @(Get-Content -LiteralPath $script:PluginLog -Encoding UTF8 -ErrorAction SilentlyContinue) }

# The newest drop-down the plugin placed after line $After (its `Bounds` line, written when
# names=on): each item with its text, its place on the screen and whether it is enabled.
function Wait-Bounds([int] $After, [double] $Seconds = 4) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    do {
        $lines = Plugin-Lines
        $hit = $null
        for ($i = $lines.Count - 1; $i -ge $After; $i--) { if ($lines[$i] -match '^\S+ Bounds (\S+) (.*)$') { $hit = $Matches; break } }
        if ($hit) {
            $owner = $hit[1]
            return @($hit[2].Split(';') | Where-Object { $_ } | ForEach-Object {
                $f = $_.Split('|'); $r = $f[2].Split(',')
                [pscustomobject]@{ Owner = $owner; Name = $f[0]; Text = $f[1]; X = [int]$r[0]; Y = [int]$r[1]; W = [int]$r[2]; H = [int]$r[3]; Enabled = $f[3] -eq 'on' }
            })
        }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    @()
}

# Opens a menu path one level at a time, as a person clicks it, and reads each item's enabled
# state before clicking it: the top menu found through UI automation, each item below it where the
# plugin's `Bounds` line places it (UI automation left some of the Entry menu's items out). A
# disabled item is not clicked, and the menus are closed. Answers whether the last item was
# clicked.
#
# A path that begins with `ctx` opens the context menu of the control that has the focus (the
# list or the tree) with Shift+F10, as a person's keyboard does.
function Try-Menu($kp, [string[]] $Path, [string] $Label) {
    Show-Front $kp.Main
    $mark = (Plugin-Lines).Count
    $script:LastMark = $mark
    if ($Path[0] -eq 'ctx') {
        [System.Windows.Forms.SendKeys]::SendWait('+{F10}')
        Start-Sleep -Milliseconds 700
        $items = Wait-Bounds $mark 2
        Say "[$Label] context menu: $(@($items | ForEach-Object { "$($_.Text)=$(if ($_.Enabled) { 'on' } else { 'off' })" }) -join '; ')"
        if ($Path.Count -eq 1) { return $true }
    } else {
        $top = Need (Find-El $kp.Main -Name $Path[0] -ControlType $CT::MenuItem -Seconds 3) "menu $($Path[0])"
        $xy = Center $top
        Click-At $xy[0] $xy[1]
    }
    Start-Sleep -Milliseconds 700
    for ($i = 1; $i -lt $Path.Count; $i++) {
        $items = Wait-Bounds $mark
        $item = $items | Where-Object { $_.Text.Trim().StartsWith($Path[$i]) } | Select-Object -First 1
        if (-not $item) {
            Say "[$Label] no menu item <<$($Path[$i])>> under <<$($Path[$i - 1])>>: $(@($items | ForEach-Object Text) -join ' | ')"
            foreach ($j in 1..4) { [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 150 }
            return $false
        }
        Say "[$Label] menu <<$($item.Text)>> ($($item.Name)) enabled=$($item.Enabled)"
        if (-not $item.Enabled) {
            Say "[$Label] disabled: not clicked"
            foreach ($j in 1..4) { [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 150 }
            return $false
        }
        $mark = (Plugin-Lines).Count
        $script:LastMark = $mark
        Click-At ([int]($item.X + [Math]::Min(40, $item.W / 2))) ([int]($item.Y + $item.H / 2))
        Start-Sleep -Milliseconds 700
    }
    $true
}

# The items of a menu path as the plugin read them where they opened (the `Bounds` line), each
# with its enabled state; closed with Escape.
function Menu-Read($kp, [string[]] $Path, [string] $Label) {
    if (-not (Try-Menu $kp $Path $Label)) { return }
    $items = Wait-Bounds $script:LastMark 2
    Say "[$Label] items: $(@($items | ForEach-Object { "$($_.Text)=$(if ($_.Enabled) { 'on' } else { 'off' })" }) -join '; ')"
    foreach ($j in 1..4) { [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 150 }
}

# Opens the context menu of the list (Shift+F10 on the selection) and reads its items.
function Context-Items($kp, [string] $Label) {
    Show-Front $kp.Main
    [System.Windows.Forms.SendKeys]::SendWait('+{F10}'); Start-Sleep -Milliseconds 900
    foreach ($w in (Get-ProcWindows $kp.Process.Id)) {
        foreach ($e in (Find-All $w $null $CT::MenuItem $null)) {
            try { if (-not $e.Current.IsOffscreen -and $e.Current.BoundingRectangle.Width -gt 0) { Say "[$Label] item <<$($e.Current.Name)>> enabled=$($e.Current.IsEnabled)" } } catch { }
        }
    }
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 300
}

# The tool bar's buttons as UI automation reads them.
function Toolbar-State($kp, [string] $Label) {
    $tb = Find-El $kp.Main -ControlType $CT::ToolBar -Seconds 2
    if (-not $tb) { Say "[$Label] no tool bar"; return }
    $parts = foreach ($e in (Find-All $tb $null $null $null)) {
        try {
            $t = $e.Current.ControlType.ProgrammaticName.Replace('ControlType.', '')
            if ($t -in 'Button', 'SplitButton', 'MenuItem') { "$($e.Current.Name)=$(if ($e.Current.IsEnabled) { 'on' } else { 'off' })" }
        } catch { }
    }
    Say "[$Label] tool bar: $($parts -join '; ')"
}

# A list view inside a dialog and its rows (role 34), read through the accessibility interface.
#
# Where a dialog shows several lists (the icon picker's standard and custom icons), the one with
# the most rows.
function Dialog-Rows($w, [string] $Label) {
    $best = $null; $rows = @()
    foreach ($lv in @(Get-Kids (Get-Handle $w) | Where-Object { $_.Class -like '*SysListView32*' })) {
        $r = @(Get-MsaaItems $lv.H | Where-Object { $_.Role -eq '34' })
        if (-not $best -or $r.Count -gt $rows.Count) { $best = $lv; $rows = $r }
    }
    $lv = $best
    if (-not $lv) { Say "[$Label] no list"; return $null }
    Say "[$Label] rows ($($rows.Count)): $(@($rows | ForEach-Object Name) -join ', ')"
    [pscustomobject]@{ H = $lv.H; Rows = $rows }
}

function Click-Row([int64] $ListH, $Row, [switch] $Double) {
    $loc = [DeskMsaa]::Location([IntPtr]$ListH, $Row.Id).Split(',')
    Click-At ([int]$loc[0] + 30) ([int]$loc[1] + [int]$loc[3] / 2) -Double:$Double
    Start-Sleep -Milliseconds 500
}

# Clicks a tab of a dialog's tab control where its accessibility interface places it: UI
# automation did not find the entry dialog's tabs.
function Click-Tab($w, [string] $Name) {
    $tc = Get-Kids (Get-Handle $w) | Where-Object { $_.Class -like '*SysTabControl32*' } | Select-Object -First 1
    if (-not $tc) { throw "no tab control" }
    $tab = Get-MsaaItems $tc.H | Where-Object { $_.Name.Replace('&', '') -eq $Name } | Select-Object -First 1
    if (-not $tab) { throw "no tab $Name among $(@(Get-MsaaItems $tc.H | ForEach-Object Name) -join ', ')" }
    $loc = [DeskMsaa]::Location([IntPtr]$tc.H, $tab.Id).Split(',')
    Click-At ([int]$loc[0] + [int]$loc[2] / 2) ([int]$loc[1] + [int]$loc[3] / 2)
    Start-Sleep -Milliseconds 600
}

# Escape on an entry dialog and the save question answered as given; reads whether the dialog
# still stands.
function Escape-Answer($kp, $w, [string] $Answer, [string] $Label) {
    if (-not $w -or -not [DeskNative]::IsWindowVisible([IntPtr](Get-Handle $w))) { Say "[$Label] no dialog stands"; return }
    Show-Front $w
    $known = Get-Handles $kp.Process.Id
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    Start-Sleep -Milliseconds 800
    [void](Kp-Dialogs $kp $known "$Label-question" @('*save the changes*', $Answer) 3)
    Ok-State $w "$Label-after-$Answer"
}

function Click-Ok($w, [string] $Label) {
    if (-not $w -or -not [DeskNative]::IsWindowVisible([IntPtr](Get-Handle $w))) { Say "[$Label] no dialog stands"; return }
    Show-Front $w
    try { [void](Click-KidAt (Get-Handle $w) 'OK') } catch { Say "[$Label] no OK: $($_.Exception.Message)" }
    Start-Sleep -Milliseconds 1200
    Ok-State $w "$Label-after-ok"
}

# ------------------------------------------------------------------ G8 and G4: the names

# The running window's menus, tool bar and context menus with a store entry, the store's group, a
# user's entry and the recycle bin selected: what KeePass offers and, under the guard, what it
# left enabled.
function Names-Tour($kp, [string] $P) {
    Step $kp "$P S1 selected: menus" {
        [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG grant 1')
        Toolbar-State $kp "$P-01-toolbar-S1"
        foreach ($path in @(@('Entry'), @('Entry', 'Edit Entry (Quick)'), @('Entry', 'Rearrange'), @('Entry', 'Rearrange', 'Move to Group'), @('Entry', 'Edit Entry (Quick)', 'Add Tag'), @('Group'), @('Group', 'Rearrange'), @('Find'))) {
            Menu-Read $kp $path "$P-01-$($path -join '>')"
        }
        [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG grant 1')
        Context-Items $kp "$P-01-ctx-entry"
    }
    Step $kp "$P KeePassGate selected in the tree: group menu and context menu" {
        [void](Kp-Group $kp 'KeePassGate')
        Toolbar-State $kp "$P-02-toolbar-KG"
        Menu-Read $kp @('Group') "$P-02-Group"
        Menu-Read $kp @('Group', 'Rearrange') "$P-02-Group>Rearrange"
        Menu-Read $kp @('Entry') "$P-02-Entry"
        Show-Front $kp.Main; [System.Windows.Forms.SendKeys]::SendWait('+{F10}'); Start-Sleep -Milliseconds 900
        foreach ($w in (Get-ProcWindows $kp.Process.Id)) { foreach ($e in (Find-All $w $null $CT::MenuItem $null)) { try { if (-not $e.Current.IsOffscreen -and $e.Current.BoundingRectangle.Width -gt 0) { Say "[$P-02-ctx-group] item <<$($e.Current.Name)>> enabled=$($e.Current.IsEnabled)" } } catch { } } }
        [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 300
    }
    Step $kp "$P Bank selected: menus" {
        [void](Kp-SelectEntry $kp 'Passwords' 'Bank')
        Toolbar-State $kp "$P-03-toolbar-Bank"
        Menu-Read $kp @('Entry') "$P-03-Entry"
        Menu-Read $kp @('Entry', 'Rearrange', 'Move to Group') "$P-03-Entry>Move to Group"
    }
    Step $kp "$P Recycle Bin selected: group menu" {
        [void](Kp-Group $kp 'Recycle Bin')
        Menu-Read $kp @('Group') "$P-04-Group"
    }
}

Run-Case 'g0-names' $script:Watch 'top' @{} { param($kp, $dir) Names-Tour $kp 'names' }
Run-Case 'g0-names-guard' $script:Decided 'top' @{} { param($kp, $dir) Names-Tour $kp 'gnames' }

# ------------------------------------------------------------------ G1: several entries at once

function G1-Steps($kp, [string] $P) {
    Step $kp "$P KeePassGate, Ctrl+A, Enter: one dialog for the nine; URL typed; OK" {
        [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG admission 1')
        [System.Windows.Forms.SendKeys]::SendWait('^a'); Start-Sleep -Milliseconds 400
        $w = Keys-Dialog $kp '{ENTER}' "$P-01-multi"
        Ok-State $w "$P-01"
        $script:G1W = $w
        if ($w) {
            $u = Find-BoxBy (Get-Handle $w) 'URL:'
            if ($u) { Type-Hwnd $u.H 'https://zqx-multi.invalid/'; Say "[$P-01] URL box <<$([DeskNative]::Text([IntPtr]$u.H))>>" } else { Say "[$P-01] no URL box" }
            Save-Shot $w "$P-01-typed"
            Click-Ok $w "$P-01"
        }
    }
    Step $kp "$P the same dialog: Escape, Yes to the save question" {
        Escape-Answer $kp $script:G1W 'Yes' "$P-02"
        if ($script:G1W -and [DeskNative]::IsWindowVisible([IntPtr](Get-Handle $script:G1W))) { Save-Shot $script:G1W "$P-02-after-yes" }
        Close-Dialog $script:G1W $kp
        Look $kp "$P-02-main" -NoShot
    }
    Step $kp "$P mixed: Bank and KPG grant 1, Enter, URL typed, OK, then Escape and Yes" {
        Select-Mixed $kp
        $w = Keys-Dialog $kp '{ENTER}' "$P-03-mixed"
        Ok-State $w "$P-03"
        if ($w) {
            $u = Find-BoxBy (Get-Handle $w) 'URL:'
            if ($u) { Type-Hwnd $u.H 'https://zqx-mixed.invalid/' } else { Say "[$P-03] no URL box" }
            Click-Ok $w "$P-03"
            Escape-Answer $kp $w 'Yes' "$P-03"
            Close-Dialog $w $kp
        }
        Look $kp "$P-03-main" -NoShot
    }
}
Run-Case 'g1-multi' $script:Decided 'top' @{} { param($kp, $dir) G1-Steps $kp 'g1' } -Save
Run-Case 'g1-multi-watch' $script:Watch 'top' @{} { param($kp, $dir) G1-Steps $kp 'g1w' } -Save

# ------------------------------------------------------------------ G2: the History tab

function History-Open($kp, [string] $Label) {
    $w = Open-Entry $kp 'KeePassGate' 'KPG admission 1' $Label
    if (-not $w) { return $null }
    Click-Tab $w 'History'
    Save-Shot $w "$Label-history"
    $w
}

function G2-Steps($kp, [string] $P) {
    Step $kp "$P S3, History: Delete an item, Restore after it, OK, Escape, Yes" {
        $w = History-Open $kp "$P-01"
        if ($w) {
            $l = Dialog-Rows $w "$P-01-rows"
            # The list's first two rows are the dialog's own state and the current version; the
            # history items follow, newest first.
            $old = @($l.Rows | Where-Object { $_.Name -notlike 'Dialog*' -and $_.Name -notlike 'Current*' })
            if ($old.Count -gt 0) {
                Say "[$P-01] deleting the history item <<$($old[0].Name)>>"
                Click-Row $l.H $old[0]
                try { [void](Click-KidAt (Get-Handle $w) 'Delete') } catch { Say "[$P-01] no Delete: $($_.Exception.Message)" }
                Start-Sleep -Milliseconds 600
                $l = Dialog-Rows $w "$P-01-rows-after-delete"
                $old = @($l.Rows | Where-Object { $_.Name -notlike 'Dialog*' -and $_.Name -notlike 'Current*' })
                if ($old.Count -gt 0) {
                    Say "[$P-01] restoring the history item <<$($old[0].Name)>>"
                    Click-Row $l.H $old[0]
                    try { [void](Click-KidAt (Get-Handle $w) 'Restore') } catch { Say "[$P-01] no Restore: $($_.Exception.Message)" }
                    Start-Sleep -Milliseconds 800
                    Ok-State $w "$P-01-after-restore"
                }
            }
            Click-Ok $w "$P-01"
            Escape-Answer $kp $w 'Yes' "$P-01"
            Close-Dialog $w $kp
        }
        Look $kp "$P-01-main" -NoShot
    }
    Step $kp "$P S3, History: Restore on a dialog changed in nothing" {
        $w = History-Open $kp "$P-02"
        if ($w) {
            $l = Dialog-Rows $w "$P-02-rows"
            if ($l -and $l.Rows.Count -gt 0) {
                Say "[$P-02] restoring the oldest history item <<$($l.Rows[$l.Rows.Count - 1].Name)>>"
                Click-Row $l.H $l.Rows[$l.Rows.Count - 1]
                try { [void](Click-KidAt (Get-Handle $w) 'Restore') } catch { Say "[$P-02] no Restore: $($_.Exception.Message)" }
                Start-Sleep -Milliseconds 1200
                Ok-State $w "$P-02-after-restore"
                [void](Other-Windows $kp "$P-02-after-restore")
            }
            Close-Dialog $w $kp
        }
        Look $kp "$P-02-main"
    }
}
Run-Case 'g2-history' $script:Decided 'top' @{} { param($kp, $dir) G2-Steps $kp 'g2' } -Save -DbOptions @('hist')
Run-Case 'g2-history-watch' $script:Watch 'top' @{} { param($kp, $dir) G2-Steps $kp 'g2w' } -Save -DbOptions @('hist')

# ------------------------------------------------------------------ G3: a mixed selection

function G3-Steps($kp, [string] $P) {
    Step $kp "$P mixed: menus and context menu" {
        Select-Mixed $kp
        Toolbar-State $kp "$P-01-toolbar"
        Menu-Read $kp @('Entry') "$P-01-Entry"
        Select-Mixed $kp
        Menu-Read $kp @('Entry', 'Edit Entries (Quick)') "$P-01-Quick"
        Select-Mixed $kp
        Context-Items $kp "$P-01-ctx"
    }
    Step $kp "$P mixed: Edit Entries (Quick), Icon" {
        Select-Mixed $kp
        $known = Get-Handles $kp.Process.Id
        if (Try-Menu $kp @('Entry', 'Edit Entries (Quick)', 'Icon') "$P-02") {
            $w = Wait-NewWindow $kp.Process.Id $known 4
            if ($w) {
                [void](Read-Window $w "$P-02-icon"); Save-Shot $w "$P-02-icon"
                $l = Dialog-Rows $w "$P-02-icons"
                if ($l -and $l.Rows.Count -gt 6) { Click-Row $l.H $l.Rows[6] }
                Click-Ok $w "$P-02-icon"
            }
        }
        Look $kp "$P-02-main" -NoShot
    }
    Step $kp "$P mixed: Edit Entries (Quick), Add Tag, kpgtag" {
        Select-Mixed $kp
        [void](Try-Menu $kp @('Entry', 'Edit Entries (Quick)', 'Add Tag', 'kpgtag') "$P-03")
        Start-Sleep -Milliseconds 600
        Look $kp "$P-03-main" -NoShot
    }
    Step $kp "$P mixed: Alt+Down" { Select-Mixed $kp; [System.Windows.Forms.SendKeys]::SendWait('%{DOWN}'); Start-Sleep -Milliseconds 800 }
    Step $kp "$P mixed: Ctrl+D" { Select-Mixed $kp; $k = Get-Handles $kp.Process.Id; [System.Windows.Forms.SendKeys]::SendWait('^d'); Dialogs $kp $k "$P-05-dup" }
    Step $kp "$P mixed: Delete" { Select-Mixed $kp; $k = Get-Handles $kp.Process.Id; [System.Windows.Forms.SendKeys]::SendWait('{DEL}'); Dialogs $kp $k "$P-06-del" }
    Step $kp "$P end" { Look $kp "$P-07-end" -NoShot }
}
Run-Case 'g3-mixed' $script:Decided 'top' @{} { param($kp, $dir) G3-Steps $kp 'g3' } -Save
Run-Case 'g3-mixed-watch' $script:Watch 'top' @{} { param($kp, $dir) G3-Steps $kp 'g3w' } -Save

# ------------------------------------------------------------------ G4: moves, sorts and deletes by command

function G4-Steps($kp, [string] $P) {
    Step $kp "$P S2: Entry, Move to Group, Passwords" { [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG grant 2'); [void](Try-Menu $kp @('Entry', 'Rearrange', 'Move to Group', 'Passwords') "$P-01"); Start-Sleep -Milliseconds 600 }
    Step $kp "$P S6: Entry, Rearrange, the four moves" {
        foreach ($m in 'Move Entry to Top', 'Move Entry One Up', 'Move Entry One Down', 'Move Entry to Bottom') {
            [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG profile 1'); [void](Try-Menu $kp @('Entry', 'Rearrange', $m) "$P-02-$m"); Start-Sleep -Milliseconds 500
        }
    }
    Step $kp "$P S11 in the recycle bin: Move to Previous Parent Group" { [void](Kp-SelectEntry $kp 'Recycle Bin' 'KPG grant 11'); $k = Get-Handles $kp.Process.Id; [void](Try-Menu $kp @('Entry', 'Rearrange', 'Move to Previous Parent Group') "$P-03"); Dialogs $kp $k "$P-03-dialogs" 2 }
    Step $kp "$P S12 copied; KeePassGate: Entry, Paste Entries" {
        [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG profile 12'); [System.Windows.Forms.SendKeys]::SendWait('^+c'); Start-Sleep -Milliseconds 600
        [void](Kp-Group $kp 'KeePassGate'); $k = Get-Handles $kp.Process.Id
        [void](Try-Menu $kp @('Entry', 'Data Exchange', 'Paste') "$P-07"); Dialogs $kp $k "$P-07-dialogs" 2
    }
    Step $kp "$P KeePassGate: tool bar, Add Entry" {
        [void](Kp-Group $kp 'KeePassGate'); Toolbar-State $kp "$P-08"
    }
    Step $kp "$P what the Data Exchange menus and the context menus' More Commands offer" {
        [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG grant 1'); Menu-Read $kp @('Entry', 'Data Exchange') "$P-08a-Entry>DX"
        [void](Kp-SelectEntry $kp 'KeePassGate' 'KPG grant 1'); Menu-Read $kp @('ctx', 'More Commands') "$P-08a-ctxEntry>More"
        [void](Kp-Group $kp 'KeePassGate'); Menu-Read $kp @('Group', 'Data Exchange') "$P-08a-Group>DX"
        [void](Kp-Group $kp 'KeePassGate'); Menu-Read $kp @('ctx', 'More Commands') "$P-08a-ctxGroup>More"
    }
    Step $kp "$P Archive: Shift+Delete" {
        [void](Kp-Group $kp 'Archive'); $k = Get-Handles $kp.Process.Id; [System.Windows.Forms.SendKeys]::SendWait('+{DEL}'); Dialogs $kp $k "$P-09-shiftdel"
    }
    # The steps below reorder the tree, so they come last: the driver clicks the tree at the places
    # read before, which a reordered tree no longer holds. The deletes of a group are a case of
    # their own (G4-Deletes).
    Step $kp "$P KeePassGate: Sort Direct Subgroups and Sort Recursively" {
        foreach ($m in 'Sort Direct Subgroups', 'Sort Recursively') { [void](Kp-Group $kp 'KeePassGate'); [void](Try-Menu $kp @('Group', 'Rearrange', $m) "$P-05-$m"); Start-Sleep -Milliseconds 500 }
    }
    Step $kp "$P KeePassGate: Group, Rearrange, the moves" {
        foreach ($m in 'Move Group to Top', 'Move Group One Up', 'Move Group One Down', 'Move Group to Bottom') {
            [void](Kp-Group $kp 'KeePassGate'); [void](Try-Menu $kp @('Group', 'Rearrange', $m) "$P-04-$m"); Start-Sleep -Milliseconds 500
        }
    }
    Step $kp "$P the root: Sort Recursively" { [void](Kp-Group $kp 'Desk store'); [void](Try-Menu $kp @('Group', 'Rearrange', 'Sort Recursively') "$P-06"); Start-Sleep -Milliseconds 600 }
    Step $kp "$P end" { Look $kp "$P-11-end" }
}
Run-Case 'g4-commands' $script:Decided 'top' @{} { param($kp, $dir) G4-Steps $kp 'g4' } -Save
Run-Case 'g4-commands-watch' $script:Watch 'top' @{} { param($kp, $dir) G4-Steps $kp 'g4w' } -Save

# The two deletes of a group by the Group menu: KeePassGate itself, then the recycle bin, which
# holds the store entry S11 and sits above KeePassGate, so that neither delete moves the other's
# row.
function G4-Deletes($kp, [string] $P) {
    Step $kp "$P KeePassGate: Group, Delete Group" { [void](Kp-Group $kp 'KeePassGate'); $k = Get-Handles $kp.Process.Id; [void](Try-Menu $kp @('Group', 'Delete Group') "$P-01"); Dialogs $kp $k "$P-01-dialogs" }
    Step $kp "$P the recycle bin, holding the store entry S11: Group, Delete Group" {
        [void](Kp-Group $kp 'Recycle Bin'); $k = Get-Handles $kp.Process.Id; [void](Try-Menu $kp @('Group', 'Delete Group') "$P-02"); Dialogs $kp $k "$P-02-dialogs"
    }
    Step $kp "$P end" { Look $kp "$P-03-end" }
}
Run-Case 'g4-delete' $script:Decided 'top' @{} { param($kp, $dir) G4-Deletes $kp 'g4d' } -Save
Run-Case 'g4-delete-watch' $script:Watch 'top' @{} { param($kp, $dir) G4-Deletes $kp 'g4dw' } -Save

# A group above the store (KeePassGate deep under Passwords/Old/2019/Misc), under the guard:
# duplicated, deleted into the recycle bin, and the bin emptied.
Run-Case 'g4-above' $script:Decided 'deep' @{} {
    param($kp, $dir)
    Step $kp 'g4a Passwords: Group, Duplicate Group' { [void](Kp-Group $kp 'Passwords'); $k = Get-Handles $kp.Process.Id; [void](Try-Menu $kp @('Group', 'Duplicate Group') 'g4a-01'); Dialogs $kp $k 'g4a-01-dialogs' }
    Step $kp 'g4a Passwords: Group, Delete Group' { [void](Kp-Group $kp 'Passwords'); $k = Get-Handles $kp.Process.Id; [void](Try-Menu $kp @('Group', 'Delete Group') 'g4a-02'); Dialogs $kp $k 'g4a-02-dialogs' }
    Step $kp 'g4a Recycle Bin: Group, Empty Recycle Bin' { [void](Kp-Group $kp 'Recycle Bin'); $k = Get-Handles $kp.Process.Id; [void](Try-Menu $kp @('Group', 'Empty Recycle Bin') 'g4a-03'); Dialogs $kp $k 'g4a-03-dialogs' }
    Step $kp 'g4a end' { Look $kp 'g4a-04-end' }
} -Save

# ------------------------------------------------------------------ G5: the Find menu's list dialogs

function G5-Steps($kp, [string] $P) {
    $n = 0
    foreach ($item in 'Last Modified Entries', 'Large Entries', 'History', 'Password Quality', 'Duplicate Passwords', 'Similar Passwords') {
        $n++
        Step $kp "$P Find, $item" {
            $known = Get-Handles $kp.Process.Id
            if (Try-Menu $kp @('Find', $item) "$P-0$n") {
                Start-Sleep -Milliseconds 1500
                $w = Wait-NewWindow $kp.Process.Id $known 4
                if ($w) {
                    [void](Read-Window $w "$P-0$n-dialog"); Save-Shot $w "$P-0$n-dialog"
                    $l = Dialog-Rows $w "$P-0$n"
                    $row = if ($l) { $l.Rows | Where-Object { $_.Name -like 'KPG*' } | Select-Object -First 1 }
                    if ($row) {
                        # A single click on a row ends the dialog and hands the entry to the main
                        # window (the first runs: the dialog's list was gone after the click).
                        Say "[$P-0$n] clicking the row <<$($row.Name)>>"
                        Click-Row $l.H $row
                        Start-Sleep -Milliseconds 1200
                        Say "[$P-0$n] after the click: dialog visible=$([DeskNative]::IsWindowVisible([IntPtr](Get-Handle $w)))"
                        Look $kp "$P-0$n-selected"
                        $k = Get-Handles $kp.Process.Id
                        Show-Front $kp.Main
                        [System.Windows.Forms.SendKeys]::SendWait('{DEL}'); Dialogs $kp $k "$P-0$n-del"
                        Look $kp "$P-0$n-after-del" -NoShot
                    }
                    if ([DeskNative]::IsWindowVisible([IntPtr](Get-Handle $w))) { Close-Dialog $w $kp }
                }
                [void](Other-Windows $kp "$P-0$n-left")
            }
        }
    }
    Step $kp "$P end" { Look $kp "$P-09-end" -NoShot }
}
Run-Case 'g5-lists' $script:Decided 'top' @{} { param($kp, $dir) G5-Steps $kp 'g5' } -Save
Run-Case 'g5-lists-watch' $script:Watch 'top' @{} { param($kp, $dir) G5-Steps $kp 'g5w' } -Save

# ------------------------------------------------------------------ G6: a drop into the store

# Drags a row of the list onto another row of the same list.
function Drag-Row($kp, [string] $From, [string] $Onto) {
    $list = Get-Handle (Kp-List $kp)
    $rows = Kp-Entries $kp
    $a = ($rows | Where-Object { $_.Name -eq $From } | Select-Object -First 1)
    $b = ($rows | Where-Object { $_.Name -eq $Onto } | Select-Object -First 1)
    if (-not $a -or -not $b) { throw "rows $From or $Onto not listed" }
    $s = [DeskMsaa]::Location([IntPtr]$list, $a.Id).Split(','); $t = [DeskMsaa]::Location([IntPtr]$list, $b.Id).Split(',')
    $sx = [int]$s[0] + 30; $sy = [int]$s[1] + [int]$s[3] / 2; $tx = [int]$t[0] + 30; $ty = [int]$t[1] + [int]$t[3] / 2
    [void][DeskNative]::SetCursorPos($sx, $sy); Start-Sleep -Milliseconds 200
    [DeskNative]::mouse_event(0x2, 0, 0, 0, [UIntPtr]::Zero)
    for ($i = 1; $i -le 30; $i++) { [void][DeskNative]::SetCursorPos([int]($sx + ($tx - $sx) * $i / 30), [int]($sy + ($ty - $sy) * $i / 30)); Start-Sleep -Milliseconds 40 }
    Start-Sleep -Milliseconds 600
    [DeskNative]::mouse_event(0x4, 0, 0, 0, [UIntPtr]::Zero)
    Say "dragged row $From onto row $Onto"
    Start-Sleep -Milliseconds 800
}

function G6-Steps($kp, [string] $P) {
    Step $kp "$P Find All: Bank's row dragged onto KPG grant 1's row" {
        [void](Try-Menu $kp @('Find', 'All') 'find-all'); Start-Sleep -Milliseconds 900
        [void](Kp-SelectEntry $kp $null 'Bank')
        Drag-Row $kp 'Bank' 'KPG grant 1'
        Dialogs $kp @(Get-Handles $kp.Process.Id) "$P-01" 1
        Look $kp "$P-01-after" -NoShot
    }
    Step $kp "$P Passwords: Bank dragged onto KeePassGate in the tree" {
        [void](Kp-SelectEntry $kp 'Passwords' 'Bank')
        Kp-DragEntry $kp 'Bank' 'KeePassGate'
        Dialogs $kp @(Get-Handles $kp.Process.Id) "$P-02" 1
        Look $kp "$P-02-after" -NoShot
    }
    Step $kp "$P Passwords: Mail account, Entry, Move to Group, KeePassGate" {
        [void](Kp-SelectEntry $kp 'Passwords' 'Mail account')
        [void](Try-Menu $kp @('Entry', 'Rearrange', 'Move to Group', 'KeePassGate') "$P-03")
        Start-Sleep -Milliseconds 600
        Look $kp "$P-03-after" -NoShot
    }
    Step $kp "$P KeePassGate: Mail account, now in the store's group: menus, a drag back, Delete" {
        [void](Kp-SelectEntry $kp 'KeePassGate' 'Mail account')
        Menu-Read $kp @('Entry') "$P-04-Entry"
        [void](Kp-SelectEntry $kp 'KeePassGate' 'Mail account')
        Kp-DragEntry $kp 'Mail account' 'Passwords'
        Dialogs $kp @(Get-Handles $kp.Process.Id) "$P-04-drag" 1
        $still = $true
        try { [void](Kp-SelectEntry $kp 'KeePassGate' 'Mail account') } catch { $still = $false; Say "[$P-04-move] Mail account is no longer in KeePassGate: the move is not asked" }
        if ($still) { [void](Try-Menu $kp @('Entry', 'Rearrange', 'Move to Group', 'Passwords') "$P-04-move") }
        Start-Sleep -Milliseconds 600
        Look $kp "$P-04-after"
    }
}
Run-Case 'g6-drop' $script:Decided 'top' @{} { param($kp, $dir) G6-Steps $kp 'g6' } -Save
Run-Case 'g6-drop-watch' $script:Watch 'top' @{} { param($kp, $dir) G6-Steps $kp 'g6w' } -Save
