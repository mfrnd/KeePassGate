# cspell:ignore winzero psapi
# Whether the passes that take WSL's zero-filled pages back (RUN.md 5.7) take a Windows process's
# zero pages too, as Windows' page combining would, which works on every process alike. Unelevated:
# this process holds 64 MB written with zeros and 64 MB of one 4 KB page of random bytes over and
# over, reads one byte of each page every 2 s, and writes a line whenever the read of either took
# more than 20 ms or the process's page faults rose by more than 1000 since the line before: the
# moment, each read's milliseconds, the page faults meanwhile and the working set in MB.
#   powershell.exe -NoProfile -File winzero.ps1 -Out <file> [-Seconds <n>]
param([Parameter(Mandatory)] [string] $Out, [int] $Seconds = 3600)
Add-Type -TypeDefinition @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
public static class WinZero {
    [StructLayout(LayoutKind.Sequential)]
    public struct Counters {
        public uint cb; public uint PageFaultCount; public UIntPtr PeakWorkingSetSize; public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage; public UIntPtr QuotaPagedPoolUsage; public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage; public UIntPtr PagefileUsage; public UIntPtr PeakPagefileUsage;
    }
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr process, out Counters c, uint size);
    public static byte[] Zeros = new byte[64 << 20];
    public static byte[] Same = new byte[64 << 20];
    public static void Fill() {
        var page = new byte[4096];
        new Random().NextBytes(page);
        for (int i = 0; i < Same.Length; i += 4096) { Buffer.BlockCopy(page, 0, Same, i, 4096); Zeros[i] = 1; Zeros[i] = 0; }
    }
    public static double Read(byte[] a) {
        var w = Stopwatch.StartNew(); int s = 0;
        for (int i = 0; i < a.Length; i += 4096) s += a[i];
        return w.Elapsed.TotalMilliseconds + (s == -1 ? 1 : 0);
    }
    public static uint[] Faults() {
        Counters c; GetProcessMemoryInfo(Process.GetCurrentProcess().Handle, out c, (uint)Marshal.SizeOf(typeof(Counters)));
        return new uint[] { c.PageFaultCount, (uint)((ulong)c.WorkingSetSize >> 20) };
    }
}
'@
[WinZero]::Fill()
'utc zeros_ms same_ms page_faults ws_mb' | Set-Content $Out -Encoding ASCII
$before = [WinZero]::Faults()
$until = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $until) {
    $z = [WinZero]::Read([WinZero]::Zeros)
    $s = [WinZero]::Read([WinZero]::Same)
    $now = [WinZero]::Faults()
    if ($z -gt 20 -or $s -gt 20 -or ($now[0] - $before[0]) -gt 1000) {
        '{0} {1:N1} {2:N1} {3} {4}' -f (Get-Date).ToUniversalTime().ToString('HH:mm:ss'), $z, $s, ($now[0] - $before[0]), $now[1] |
            Add-Content $Out -Encoding ASCII
    }
    $before = $now
    Start-Sleep -Seconds 2
}
