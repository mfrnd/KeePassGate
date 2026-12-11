# cspell:ignore vmmem hostmem
# The Windows side of WSL's memory beside a probe or a run: once a second for <Seconds>, the
# working set and the private bytes of vmmemWSL, the process that holds WSL's memory, in MB, into
# <Out> as one line a sample. Nothing elevated reads more: the system's page fault counters answer
# an unelevated token with an error.
#   powershell.exe -NoProfile -File hostmem.ps1 -Out <file> [-Seconds <n>]
param([Parameter(Mandatory)] [string] $Out, [int] $Seconds = 900)
'utc ws_mb private_mb' | Set-Content $Out -Encoding ASCII
$until = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $until) {
    $p = Get-Process vmmemWSL -ErrorAction SilentlyContinue
    $line = '{0} {1} {2}' -f (Get-Date).ToUniversalTime().ToString('HH:mm:ss'),
        $(if ($p) { [int]($p.WorkingSet64 / 1MB) } else { -1 }),
        $(if ($p) { [int]($p.PrivateMemorySize64 / 1MB) } else { -1 })
    Add-Content $Out $line -Encoding ASCII
    Start-Sleep -Seconds 1
}
