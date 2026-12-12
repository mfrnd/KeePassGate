# cspell:ignore WHPX whpx emubench PSHOME
# The Android emulator on Windows, beside the harness's in WSL, for the measurement of RUN.md 5.7
# that runs one emulator release on Windows' own hypervisor (WHPX) and on WSL's KVM. Fetches the
# emulator, the platform tools and the system image that the harness's SDK has, each held to its
# line in tools.sha256, the platform tools and the image to the SHA-1 that Google's SDK repository
# publishes as well; holds emulator.exe, its QEMU and adb.exe to Google's Authenticode signature;
# and unpacks them into an SDK of their own. Needs the Windows feature HypervisorPlatform turned on.
# Then, unelevated, `emubench.py <sdk> <kpg30's config.ini> <out file>` measures.
#   powershell.exe -NoProfile -File whpx-setup.ps1 -Sdk <dir>
param([Parameter(Mandatory)] [string] $Sdk)
$ErrorActionPreference = 'Stop'
# A Windows PowerShell started below PowerShell 7 inherits 7's module path first, and there found
# neither Get-FileHash nor Get-AuthenticodeSignature; the two modules from its own home have both.
foreach ($m in 'Microsoft.PowerShell.Utility', 'Microsoft.PowerShell.Security') {
    Import-Module (Join-Path $PSHOME "Modules\$m\$m.psd1") -Force
}

$pins = Get-Content (Join-Path $PSScriptRoot '..\tools.sha256') |
    Where-Object { $_ -and -not $_.StartsWith('#') }
$dl = Join-Path $Sdk 'dl'
New-Item -ItemType Directory -Force -Path $dl | Out-Null

function Get-Pinned([string] $Name, [string] $Repository) {
    $line = $pins | Where-Object { ($_ -split '\s+')[1] -like "$Name/*" }
    if (-not $line) { throw "tools.sha256 has no line for $Name" }
    $hash, $file, $null, $url = $line -split '\s+'
    $to = Join-Path $dl (Split-Path -Leaf $file)
    & curl.exe -sSfL -o $to $url
    if ($LASTEXITCODE -ne 0) { throw "curl.exe ended with $LASTEXITCODE for $url" }
    $got = (Get-FileHash $to -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($got -ne $hash) { throw "$file arrived with SHA-256 $got, pinned $hash" }
    $said = 'SHA-256 as pinned'
    if ($Repository) {
        $xml = [xml](& curl.exe -sSfL $Repository)
        $leaf = Split-Path -Leaf $url
        $published = $null
        foreach ($c in $xml.SelectNodes('//*[local-name()="complete"]')) {
            if ($c.SelectSingleNode('*[local-name()="url"]').InnerText -eq $leaf) {
                $published = $c.SelectSingleNode('*[local-name()="checksum"]').InnerText
            }
        }
        $sha1 = (Get-FileHash $to -Algorithm SHA1).Hash.ToLowerInvariant()
        if ($sha1 -ne $published) { throw "$leaf has SHA-1 $sha1, the repository publishes '$published'" }
        $said += ', SHA-1 as published'
    }
    Write-Host "${Name}: $said"
    return $to
}

function Expand-Into([string] $Zip, [string] $Dir) {
    New-Item -ItemType Directory -Force -Path $Dir | Out-Null
    & tar.exe -xf $Zip -C $Dir
    if ($LASTEXITCODE -ne 0) { throw "tar.exe ended with $LASTEXITCODE for $Zip" }
}

function Test-Signed([string] $Path) {
    $sig = Get-AuthenticodeSignature $Path
    if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notlike 'CN=Google LLC,*') {
        throw "$Path is not signed by Google LLC ($($sig.Status), $($sig.SignerCertificate.Subject))"
    }
    Write-Host "$(Split-Path -Leaf $Path): signed by Google LLC"
}

$repo = 'https://dl.google.com/android/repository/repository2-3.xml'
$images = 'https://dl.google.com/android/repository/sys-img/google_apis/sys-img2-3.xml'
$emu = Get-Pinned 'emulator-37.2.13-win' ''
$tools = Get-Pinned 'platform-tools-37.0.3-win' $repo
$image = Get-Pinned 'sysimg-30-google_apis-x86_64-r16' $images

foreach ($d in 'emulator', 'platform-tools', 'system-images\android-30\google_apis\x86_64') {
    $p = Join-Path $Sdk $d
    if (Test-Path $p) { Remove-Item -Recurse -Force $p }
}
Expand-Into $emu $Sdk
Expand-Into $tools $Sdk
Expand-Into $image (Join-Path $Sdk 'system-images\android-30\google_apis')
Remove-Item -Recurse -Force $dl

Test-Signed (Join-Path $Sdk 'emulator\emulator.exe')
Test-Signed (Join-Path $Sdk 'emulator\qemu\windows-x86_64\qemu-system-x86_64.exe')
Test-Signed (Join-Path $Sdk 'platform-tools\adb.exe')
$env:ANDROID_SDK_ROOT = $Sdk
& (Join-Path $Sdk 'emulator\emulator.exe') -version | Select-Object -First 1
& (Join-Path $Sdk 'emulator\emulator.exe') -accel-check
