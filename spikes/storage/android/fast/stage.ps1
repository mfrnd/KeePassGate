<#
.SYNOPSIS
    Copies this directory into WSL, where the emulator runs, as `~/kpg-fast/scripts/`, every file
    with LF line ends, and the bases named by -Bases into `~/kpg-fast/files/bases/`. What runs only
    on Windows, and what was recorded, stays behind: the PowerShell scripts, `source\`, `timing\`
    and every `recorded\`.

.DESCRIPTION
    WSL's drive mounts do not work under a basic user token on this machine (`RUN.md` 17.3), so the
    files cross through `\\wsl.localhost\`.

        powershell.exe -NoProfile -File spikes\storage\android\fast\stage.ps1 -Bases <dir>
#>
param(
    [Parameter(Mandatory)] [string] $Bases,
    [string] $Distro = 'Ubuntu-24.04',
    [string] $User = 'probe')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$work = "\\wsl.localhost\$Distro\home\$User\kpg-fast"
$utf8 = New-Object Text.UTF8Encoding $false
$staged = Get-ChildItem -Recurse -File $here | Where-Object {
    $_.Extension -ne '.ps1' -and $_.FullName -notmatch '\\(source|timing|recorded)\\' }
foreach ($f in $staged) {
    $to = Join-Path "$work\scripts" $f.FullName.Substring($here.Length + 1)
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    [IO.File]::WriteAllText($to, [IO.File]::ReadAllText($f.FullName).Replace("`r", ''), $utf8)
}
New-Item -ItemType Directory -Force "$work\files\bases" | Out-Null
Copy-Item (Join-Path $Bases '*.kdbx') "$work\files\bases\" -Force
"staged into $work"
