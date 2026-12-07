<#
.SYNOPSIS
    Copies this directory, and what it uses of the k2a-store family, into WSL, where the emulator
    runs: `~/kpg-fast/scripts/` (this directory) and `~/kpg-fast/scripts/k2a/` (the family's
    `root-setup.sh`, `emu-start.sh`, `wait-boot.sh`, `teardown.sh`, `setprefs.sh`, `dav.sh`,
    `davserve.py`, `pull-cache.sh` and `android.sha256`, the overwrite measurement's `replace.sh`,
    `devstat.sh` and `prefs.sh`, the synchronize measurement's `srv-put.sh`, `srv-stat.sh` and
    `mksnew.sh`, and the background measurement's `notif.sh`, `watch.sh`, `devstate.sh`, `snap.sh`,
    `keep.sh`, `kill9.sh`, `deskstep.sh` and `mksnew.sh` (as `mksnew-bg.sh`), which find adb through
    the family's `env.sh` beside them), the two probes those run through WSL's interop into
    `~/kpg-fast/probe/`, the synchronize pair into `~/kpg-fast/sync/base/`, the KeePassDX measurement's `android.sha256`, `verify-apks.sh`, `install.sh`,
    `devstat.sh`, `replace.sh`, `kpdx-prefs.sh` and `env.sh` into `~/kpg-fast/scripts/kpdx/` (its
    work directory the run's), the first measurement's `android.sha256`, `verify-apks.sh`,
    `install.sh` and `env.sh` into `~/kpg-fast/scripts/kpd/` (the same), every
    file with LF line ends, the bases named by -Bases into `~/kpg-fast/files/bases/` (only those
    named by -Only, when it is given), and `server\fetch-rclone.sh` with the root `android.sha256`
    into `~/kpg-fast/rclone/` at their places relative to each other.

.DESCRIPTION
    WSL's drive mounts do not work under a basic user token on this machine (`RUN.md` 17.3), so the
    files cross through `\\wsl.localhost\`. `<home>/k2a-store` in the family's scripts becomes the
    work directory, and `<invented>`, the WebDAV password in `dav.sh`, the environment variable
    `$KPG_DAV_PASSWORD`, which `session.sh` invents for each run, so that no password is written.

        powershell.exe -NoProfile -File spikes\storage\android\fast\stage.ps1 -Bases <dir>
#>
# cspell:ignore davpw davserve notif devstate
param(
    [Parameter(Mandatory)] [string] $Bases,
    [string[]] $Only,
    [string] $Distro = 'Ubuntu-24.04',
    [string] $User = 'probe')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$family = Join-Path $here '..\k2a-store\scripts'
$work = "\\wsl.localhost\$Distro\home\$User\kpg-fast"
$utf8 = New-Object Text.UTF8Encoding $false
function Put([string] $from, [string] $to) {
    $t = [IO.File]::ReadAllText($from).Replace("`r", '')
    $t = $t.Replace('<home>/k2a-store', "/home/$User/kpg-fast").Replace('DAVPW=<invented>', 'DAVPW=$KPG_DAV_PASSWORD')
    $t = $t.Replace('D=<work>', "D=/home/$User/kpg-fast")
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    [IO.File]::WriteAllText($to, $t, $utf8)
}
foreach ($f in Get-ChildItem -Recurse -File $here | Where-Object { $_.Extension -ne '.ps1' -and $_.FullName -notmatch '\\(source|timing)\\' }) {
    Put $f.FullName (Join-Path "$work\scripts" $f.FullName.Substring($here.Length + 1))
}
foreach ($n in 'root-setup.sh', 'emu-start.sh', 'wait-boot.sh', 'teardown.sh', 'setprefs.sh', 'dav.sh', 'davserve.py', 'pull-cache.sh', 'events.sh', 'env.sh', 'android.sha256') {
    Put (Join-Path $family $n) "$work\scripts\k2a\$n"
}
foreach ($n in 'replace.sh', 'devstat.sh', 'prefs.sh', 'srv-put.sh', 'srv-stat.sh') {
    Put (Join-Path $here "..\scripts\$n") "$work\scripts\k2a\$n"
}
Put (Join-Path $here '..\scripts\k2a-background\notif.sh') "$work\scripts\k2a\notif.sh"
# The background measurement's observers and the desktop's writer (RUN.md 16, 18.12): its watch.sh,
# devstate.sh, snap.sh, keep.sh, kill9.sh and deskstep.sh, the synchronize measurement's mksnew.sh and
# the background measurement's as mksnew-bg.sh, the two alike but for the probe each runs; the
# probes' builds where those scripts run them, `<work>/probe/bin/` (the background measurement's)
# and `<work>/probe/overwrite/bin/` (the synchronize measurement's), through WSL's interop, and the
# synchronize pair where mksnew.sh reads SOLD.
foreach ($n in 'watch.sh', 'devstate.sh', 'snap.sh', 'keep.sh', 'kill9.sh', 'deskstep.sh') {
    Put (Join-Path $here "..\scripts\k2a-background\$n") "$work\scripts\k2a\$n"
}
Put (Join-Path $here '..\scripts\mksnew.sh') "$work\scripts\k2a\mksnew.sh"
Put (Join-Path $here '..\scripts\k2a-background\mksnew.sh') "$work\scripts\k2a\mksnew-bg.sh"
foreach ($p in @(@('k2a-background', 'probe\bin\Release\net48'), @('overwrite', 'probe\overwrite\bin\Release\net48'))) {
    New-Item -ItemType Directory -Force "$work\$($p[1])" | Out-Null
    Copy-Item (Join-Path $here "..\probe\$($p[0])\bin\Release\net48\*") "$work\$($p[1])\" -Force
}
New-Item -ItemType Directory -Force "$work\sync\base" | Out-Null
Copy-Item (Join-Path $here '..\sync\base\*.kdbx') "$work\sync\base\" -Force
foreach ($n in 'android.sha256', 'verify-apks.sh', 'install.sh', 'devstat.sh', 'replace.sh', 'kpdx-prefs.sh', 'env.sh') {
    Put (Join-Path $here "..\scripts\keepassdx\$n") "$work\scripts\kpdx\$n"
}
# The first measurement's own pins of the three programs, KeePassDroid's among them, with the
# verify-apks.sh and install.sh that read them, for a run that drives KeePassDroid; its env.sh's work
# directory, the scripts' parent there, is the run's.
foreach ($n in 'android.sha256', 'verify-apks.sh', 'install.sh', 'env.sh') {
    Put (Join-Path $here "..\scripts\$n") "$work\scripts\kpd\$n"
}
$kpdEnv = "$work\scripts\kpd\env.sh"
[IO.File]::WriteAllText($kpdEnv, [IO.File]::ReadAllText($kpdEnv).Replace('D=$(cd "$P/.." && pwd)', "D=/home/$User/kpg-fast"), $utf8)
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
