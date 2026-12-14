<#
.SYNOPSIS
    Runs the k2a-store measurement's saves, edits and merges through Keepass2Android 1.15-r6's own
    database code (the source harness), into a files directory the product's reader takes as it
    takes the emulator's. -Release 1.16-r2 runs them through that release's harness, which
    `fetch.ps1` builds beside 1.15-r6's.

.DESCRIPTION
    -Files names a directory holding `bases\big-A.kdbx`, `bases\big-B.kdbx` and `bases\big.certs`,
    as `K2aStoreFilesTests.Write_the_bases` wrote them. Every job of `k2a-store.jobs` runs -Runs
    times (r1, r2, ...), its files written to `pulled\k2a\` and `pulled\k2a-dav\` and named in
    `pulled\manifest.txt` exactly as the emulator runs name theirs, so that
    `K2aStoreFilesTests.Read_the_runs` reads both alike. The harness must be built first
    (`spikes\storage\probes\source-harness\RUN.md` 9.2, with `libargon2.dll` from `fetch.ps1`,
    since the bases use Argon2d). Windows PowerShell 5.1, unelevated:

        powershell.exe -NoProfile -File spikes\storage\android\scripts\source\run-source.ps1 -Files <dir>
#>
param([Parameter(Mandatory)] [string] $Files, [int] $Runs = 2, [string] $Release = '1.15-r6')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$bin = if ($Release -eq '1.15-r6') { 'bin' } else { "bin\$Release" }
$harness = Join-Path $here "..\..\..\probes\source-harness\k2a\$bin\Release\net10.0\K2aHarness.exe"
$harness = [IO.Path]::GetFullPath($harness)
if (-not (Test-Path $harness)) { throw "build the source harness first: $harness" }
if (-not (Test-Path (Join-Path (Split-Path $harness) 'libargon2.dll'))) { throw 'libargon2.dll is not beside the harness: run fetch.ps1, then build' }
$Files = [IO.Path]::GetFullPath($Files)
$bases = Join-Path $Files 'bases'
foreach ($b in 'big-A.kdbx', 'big-B.kdbx', 'big.certs') {
    if (-not (Test-Path (Join-Path $bases $b))) { throw "missing $bases\$b" }
}
foreach ($d in 'pulled\k2a', 'pulled\k2a-dav', 'work') { New-Item -ItemType Directory -Force (Join-Path $Files $d) | Out-Null }

$template = [IO.File]::ReadAllText((Join-Path $here 'k2a-store.jobs'))
$jobs = New-Object Text.StringBuilder
$manifest = New-Object Collections.Generic.List[string]
foreach ($r in 1..$Runs) {
    [void]$jobs.Append($template.Replace('{bases}', $bases).Replace('{out}', $Files).Replace('{r}', "$r"))
    foreach ($c in 'add', 'edit', 'rec') { $manifest.Add("k2a $c-r$r big-A") }
    $manifest.Add("k2a merge-AB-r$r big-A big-B"); $manifest.Add("k2a merge-BA-r$r big-B big-A")
    foreach ($p in @(@('AB', 'big-A', 'big-B'), @('BA', 'big-B', 'big-A'))) {
        $manifest.Add("k2a-dav dav-$($p[0])-r$r $($p[1]) $($p[2])")
        $manifest.Add("k2a-dav dav-$($p[0])-r$r-cache $($p[1]) $($p[2])")
    }
}
$jobsFile = Join-Path $Files 'work\jobs-k2a.txt'
[IO.File]::WriteAllText($jobsFile, $jobs.ToString())
[IO.File]::WriteAllLines((Join-Path $Files 'pulled\manifest.txt'), $manifest)

$sw = [Diagnostics.Stopwatch]::StartNew()
& $harness batch $jobsFile
$rc = $LASTEXITCODE
"source harness: exit $rc, $($sw.ElapsedMilliseconds) ms, $($manifest.Count) files named"
exit $rc
