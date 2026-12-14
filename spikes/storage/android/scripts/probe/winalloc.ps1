# cspell:ignore winalloc
# Windows' own memory taken up, unelevated: <GB> GB written in 64 MB pieces of random bytes (no
# page repeats another and none holds one byte value), held <Seconds>, let go.
#   powershell.exe -NoProfile -File winalloc.ps1 -GB <n> [-Seconds <s>]
param([Parameter(Mandatory)] [int] $GB, [int] $Seconds = 180)
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
public static class WinAlloc {
    public static List<byte[]> Held = new List<byte[]>();
    public static void Take(int gb) {
        var r = new Random();
        for (int k = 0; k < gb * 16; k++) {
            var a = new byte[64 << 20];
            r.NextBytes(a);
            Held.Add(a);
        }
    }
}
'@
"take start $((Get-Date).ToUniversalTime().ToString('HH:mm:ss.fff'))"
[WinAlloc]::Take($GB)
"taken $((Get-Date).ToUniversalTime().ToString('HH:mm:ss.fff'))"
Start-Sleep -Seconds $Seconds
[WinAlloc]::Held.Clear(); [GC]::Collect()
"let go $((Get-Date).ToUniversalTime().ToString('HH:mm:ss.fff'))"
