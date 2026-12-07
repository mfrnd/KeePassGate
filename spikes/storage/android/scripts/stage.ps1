<#
.SYNOPSIS
    Copies this directory into WSL, where the emulator runs: `~/kpg-emulator/scripts/` holds the
    harness and, below it as here, the measurements' own scripts it runs on the device's side:
    `k2a\` (the k2a-store family's `root-setup.sh`, `wait-boot.sh`, `setprefs.sh`, `dav.sh`,
    `davserve.py`, `pull-cache.sh`, `events.sh`, `env.sh` and `android.sha256`, the overwrite
    measurement's `replace.sh`, `devstat.sh` and `prefs.sh`, the synchronize measurement's
    `srv-put.sh`, `srv-stat.sh` and `mksnew.sh`, and the background measurement's `notif.sh`,
    `watch.sh`, `devstate.sh`, `snap.sh`, `keep.sh`, `kill9.sh`, `deskstep.sh` and `mksnew-bg.sh`,
    which find adb through the `env.sh` beside them), `kpdx\` (the KeePassDX measurement's pins,
    `verify-apks.sh`, `install.sh`, `devstat.sh`, `replace.sh`, `kpdx-prefs.sh`, `fetch-kpdx.sh`
    and `env.sh`) and `kpd\` (the first measurement's pins of the three programs, `verify-apks.sh`,
    `install.sh`, `env.sh` and the setup's `fetch.sh`, `sdk-setup.sh` and `avd-create.sh`), each
    `env.sh`'s work directory the run's. What is read on the Windows side alone stays here: every
    `recorded\`, `scopes\`, `expect\`, `source\`, `timing\`, the console steps of `keepassdx\` and
    `k2a-background\`, and this script. Besides: the two probes the background measurement's
    scripts run through WSL's interop into `~/kpg-emulator/probe/`, the synchronize pair into
    `~/kpg-emulator/sync/base/`, the bases named by -Bases into `~/kpg-emulator/files/bases/`
    (only those named by -Only, when it is given), and `server\fetch-rclone.sh` with the root
    `android.sha256` into `~/kpg-emulator/rclone/` at their places relative to each other; every
    text file with LF line ends.

.DESCRIPTION
    WSL's drive mounts do not work under a basic user token on this machine (`RUN.md` 17.3), so the
    files cross through `\\wsl.localhost\`. `<home>/k2a-store` in the k2a-store family's scripts, and
    each measurement's own work directory in its `env.sh`, become the work directory, and
    `<invented>`, the WebDAV password in `dav.sh`, the environment variable `$KPG_DAV_PASSWORD`,
    which `session.sh` invents for each run, so that no password is written. The staged
    `scripts\` is replaced whole, so that nothing staged before and since taken away stays there.

        powershell.exe -NoProfile -File spikes\storage\android\scripts\stage.ps1 -Bases <dir>
#>
# cspell:ignore davpw davserve notif devstate
param(
    [Parameter(Mandatory)] [string] $Bases,
    [string[]] $Only,
    [string] $Distro = 'Ubuntu-24.04',
    [string] $User = 'probe')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$work = "\\wsl.localhost\$Distro\home\$User\kpg-emulator"
$utf8 = New-Object Text.UTF8Encoding $false
function Put([string] $from, [string] $to) {
    $t = [IO.File]::ReadAllText($from).Replace("`r", '')
    $t = $t.Replace('<home>/k2a-store', "/home/$User/kpg-emulator").Replace('DAVPW=<invented>', 'DAVPW=$KPG_DAV_PASSWORD')
    $t = $t.Replace('D=<work>', "D=/home/$User/kpg-emulator").Replace('D=$(cd "$P/.." && pwd)', "D=/home/$User/kpg-emulator")
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    [IO.File]::WriteAllText($to, $t, $utf8)
}
if (Test-Path "$work\scripts") { Remove-Item -Recurse -Force "$work\scripts" }
$windowsOnly = '^(scopes|expect|source|timing|keepassdx|k2a-background)\\|(^|\\)recorded\\'
foreach ($f in Get-ChildItem -Recurse -File $here | Where-Object { $_.Extension -ne '.ps1' }) {
    $rel = $f.FullName.Substring($here.Length + 1)
    if ($rel -notmatch $windowsOnly -and $rel -notmatch '\\__pycache__\\|^__pycache__\\') { Put $f.FullName "$work\scripts\$rel" }
}
# The probes' builds where the background measurement's deskstep.sh and mksnew-bg.sh and the
# synchronize measurement's mksnew.sh run them through WSL's interop (RUN.md 16, 18.12),
# `<work>/probe/bin/` and `<work>/probe/overwrite/bin/`, and the synchronize pair where they read SOLD.
foreach ($p in @(@('k2a-background', 'probe\bin\Release\net48'), @('overwrite', 'probe\overwrite\bin\Release\net48'))) {
    New-Item -ItemType Directory -Force "$work\$($p[1])" | Out-Null
    Copy-Item (Join-Path $here "..\probe\$($p[0])\bin\Release\net48\*") "$work\$($p[1])\" -Force
}
New-Item -ItemType Directory -Force "$work\sync\base" | Out-Null
Copy-Item (Join-Path $here '..\sync\base\*.kdbx') "$work\sync\base\" -Force
# The synchronize measurement's fetch-rclone.sh where it finds the root android.sha256 by its own
# relative path, so that it runs unchanged; it fetches into rclone-dl\ beside itself (rclone.sh).
Put (Join-Path $here '..\server\fetch-rclone.sh') "$work\rclone\spikes\storage\android\server\fetch-rclone.sh"
Put (Join-Path $here '..\..\..\..\android.sha256') "$work\rclone\android.sha256"
New-Item -ItemType Directory -Force "$work\files\bases" | Out-Null
# -Only: the bases of one family whose names another family uses for other files (the KeePassDX
# measurement's OLD and NEW-* are not the overwrite measurement's) staged by name.
$names = if ($Only) { $Only -split ',' | ForEach-Object { Join-Path $Bases "$_.kdbx" } } else { Join-Path $Bases '*.kdbx' }
Copy-Item $names "$work\files\bases\" -Force
"staged into $work"
