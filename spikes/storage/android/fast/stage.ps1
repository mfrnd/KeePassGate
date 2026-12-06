<#
.SYNOPSIS
    Copies this directory, and what it uses of the k2a-store family, into WSL, where the emulator
    runs: `~/kpg-fast/scripts/` (this directory) and `~/kpg-fast/scripts/k2a/` (the family's
    `root-setup.sh`, `emu-start.sh`, `wait-boot.sh`, `teardown.sh`, `setprefs.sh`, `dav.sh`,
    `davserve.py`, `pull-cache.sh` and `android.sha256`, and the overwrite measurement's
    `replace.sh` and `devstat.sh`, which find adb through the family's `env.sh` beside them), every
    file with LF line ends, and the bases named by -Bases into `~/kpg-fast/files/bases/`.

.DESCRIPTION
    WSL's drive mounts do not work under a basic user token on this machine (`RUN.md` 17.3), so the
    files cross through `\\wsl.localhost\`. `<home>/k2a-store` in the family's scripts becomes the
    work directory, and `<invented>`, the WebDAV password in `dav.sh`, the environment variable
    `$KPG_DAV_PASSWORD`, which `session.sh` invents for each run, so that no password is written.

        powershell.exe -NoProfile -File spikes\storage\android\fast\stage.ps1 -Bases <dir>
#>
# cspell:ignore davpw davserve
param(
    [Parameter(Mandatory)] [string] $Bases,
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
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    [IO.File]::WriteAllText($to, $t, $utf8)
}
foreach ($f in Get-ChildItem -Recurse -File $here | Where-Object { $_.Extension -ne '.ps1' -and $_.FullName -notmatch '\\(source|timing)\\' }) {
    Put $f.FullName (Join-Path "$work\scripts" $f.FullName.Substring($here.Length + 1))
}
foreach ($n in 'root-setup.sh', 'emu-start.sh', 'wait-boot.sh', 'teardown.sh', 'setprefs.sh', 'dav.sh', 'davserve.py', 'pull-cache.sh', 'events.sh', 'env.sh', 'android.sha256') {
    Put (Join-Path $family $n) "$work\scripts\k2a\$n"
}
foreach ($n in 'replace.sh', 'devstat.sh') {
    Put (Join-Path $here "..\scripts\$n") "$work\scripts\k2a\$n"
}
New-Item -ItemType Directory -Force "$work\files\bases" | Out-Null
Copy-Item (Join-Path $Bases '*.kdbx') "$work\files\bases\" -Force
"staged into $work"
