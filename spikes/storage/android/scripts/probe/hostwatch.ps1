# cspell:ignore hostwatch vmmem ntdll psapi nonpaged nlen ysame yunique HKLM
# The Windows side of WSL's memory, unelevated, once a second for <Seconds>, into <Out>: what an
# unelevated token is given of the machine (NtQuerySystemInformation's performance and process
# classes, GetPerformanceInfo) and of vmmemWSL, the process that holds WSL's memory, and Memory
# Compression, whose working set is the compression store; beside them a canary of this process,
# 64 MB each of zeros, 0xFF bytes, one random page over and over and random bytes, old and made
# again every <YoungSeconds>, a byte a page read at each sample, and the longest round of a thread
# that sleeps 1 ms at a time (RUN.md 5.7). One line a sample, counts as deltas since the line
# before; sizes in MB.
#   powershell.exe -NoProfile -File hostwatch.ps1 -Out <file> [-Seconds <n>] [-Once]
param([Parameter(Mandatory)] [string] $Out, [int] $Seconds = 3600, [int] $YoungSeconds = 300, [switch] $Once)
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class HostWatch {
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int ret);
    [StructLayout(LayoutKind.Sequential)]
    public struct PerfInfo {
        public uint cb; public UIntPtr CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache,
            KernelTotal, KernelPaged, KernelNonpaged, PageSize; public uint HandleCount, ProcessCount, ThreadCount;
    }
    [DllImport("psapi.dll")] static extern bool GetPerformanceInfo(out PerfInfo p, uint size);
    public static long[] Perf() {
        // SYSTEM_PERFORMANCE_INFORMATION: AvailablePages 44, CommittedPages 48, PageFaultCount 60,
        // CopyOnWriteCount 64, TransitionCount 68, CacheTransitionCount 72, DemandZeroCount 76,
        // PageReadCount 80, PageReadIoCount 84, DirtyPagesWriteCount 96, DirtyWriteIoCount 100.
        IntPtr b = Marshal.AllocHGlobal(4096);
        try {
            int ret; int st = NtQuerySystemInformation(2, b, 4096, out ret);
            if (st != 0) return new long[] { st };
            int[] at = { 44, 48, 60, 64, 68, 72, 76, 80, 84, 96, 100 };
            var v = new long[at.Length + 1]; v[0] = 0;
            for (int i = 0; i < at.Length; i++) v[i + 1] = (uint)Marshal.ReadInt32(b, at[i]);
            return v;
        } finally { Marshal.FreeHGlobal(b); }
    }
    public static long[] Cache() {
        PerfInfo p; GetPerformanceInfo(out p, (uint)Marshal.SizeOf(typeof(PerfInfo)));
        long ps = (long)(ulong)p.PageSize;
        return new long[] { (long)(ulong)p.PhysicalTotal * ps, (long)(ulong)p.PhysicalAvailable * ps, (long)(ulong)p.SystemCache * ps, (long)(ulong)p.CommitTotal * ps };
    }
    // A canary of this process: 64 MB each of zeros, 0xFF bytes, one random 4 KB page over and
    // over and random bytes, made at the start (old) and again every YoungSeconds (young); each
    // look reads a byte a page of each and answers the milliseconds, then this process's page faults
    // since the look before.
    public const int Size = 64 << 20;
    static byte[][] Make() {
        var r = new Random(); var page = new byte[4096]; r.NextBytes(page);
        var z = new byte[Size]; var ff = new byte[Size]; var same = new byte[Size]; var uniq = new byte[Size];
        for (int i = 0; i < Size; i += 4096) { z[i] = 1; z[i] = 0; Buffer.BlockCopy(page, 0, same, i, 4096); }
        for (int i = 0; i < Size; i++) ff[i] = 0xFF;
        r.NextBytes(uniq);
        return new byte[][] { z, ff, same, uniq };
    }
    static byte[][] Old, Young; public static DateTime YoungAt; static uint LastFaults;
    [StructLayout(LayoutKind.Sequential)]
    public struct Counters {
        public uint cb; public uint PageFaultCount; public UIntPtr PeakWorkingSetSize; public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage; public UIntPtr QuotaPagedPoolUsage; public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage; public UIntPtr PagefileUsage; public UIntPtr PeakPagefileUsage;
    }
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr process, out Counters c, uint size);
    static uint Faults() {
        Counters c; GetProcessMemoryInfo(System.Diagnostics.Process.GetCurrentProcess().Handle, out c, (uint)Marshal.SizeOf(typeof(Counters)));
        return c.PageFaultCount;
    }
    static double Touch(byte[] a) {
        var w = System.Diagnostics.Stopwatch.StartNew(); int s = 0;
        for (int i = 0; i < a.Length; i += 4096) s += a[i];
        return w.Elapsed.TotalMilliseconds + (s == -1 ? 1 : 0);
    }
    // A thread that sleeps 1 ms at a time (15.6 ms at the timer's own resolution) and keeps its
    // longest round since the look before.
    static double GapMax; static readonly object GapLock = new object();
    public static void StartGaps() {
        var t = new System.Threading.Thread(() => {
            var w = System.Diagnostics.Stopwatch.StartNew();
            while (true) {
                double a = w.Elapsed.TotalMilliseconds; System.Threading.Thread.Sleep(1);
                double d = w.Elapsed.TotalMilliseconds - a;
                lock (GapLock) { if (d > GapMax) GapMax = d; }
            }
        });
        t.IsBackground = true; t.Start();
    }
    public static double TakeGap() { lock (GapLock) { double g = GapMax; GapMax = 0; return g; } }
    public static string Look(int youngSeconds) {
        if (Old == null) { Old = Make(); LastFaults = Faults(); }
        if (Young == null || (DateTime.UtcNow - YoungAt).TotalSeconds >= youngSeconds) { Young = null; GC.Collect(); Young = Make(); YoungAt = DateTime.UtcNow; }
        var sb = new System.Text.StringBuilder();
        foreach (var a in Old) sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:F1} ", Touch(a));
        foreach (var a in Young) sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:F1} ", Touch(a));
        uint f = Faults(); sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0} {1:F0} {2:F0}", f - LastFaults, (DateTime.UtcNow - YoungAt).TotalSeconds, TakeGap()); LastFaults = f;
        return sb.ToString();
    }
    // For a process named: WorkingSetPrivateSize 0x08, HardFaultCount 0x10, PageFaultCount 0x80,
    // WorkingSetSize 0x90, PagefileUsage 0xB8, PrivatePageCount 0xC8 (SYSTEM_PROCESS_INFORMATION, x64).
    public static long[] Proc(string name) {
        int len = 1 << 20; IntPtr b = IntPtr.Zero;
        try {
            while (true) {
                b = Marshal.AllocHGlobal(len); int ret;
                int st = NtQuerySystemInformation(5, b, len, out ret);
                if (st == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(b); b = IntPtr.Zero; len *= 2; continue; }
                if (st != 0) return null;
                break;
            }
            long off = 0;
            while (true) {
                IntPtr e = new IntPtr(b.ToInt64() + off);
                int nlen = Marshal.ReadInt16(e, 0x38);
                IntPtr np = Marshal.ReadIntPtr(e, 0x40);
                string n = np == IntPtr.Zero ? "" : Marshal.PtrToStringUni(np, nlen / 2);
                if (n == name)
                    return new long[] { Marshal.ReadInt64(e, 0x90), Marshal.ReadInt64(e, 0x08), Marshal.ReadInt64(e, 0xC8),
                        (uint)Marshal.ReadInt32(e, 0x80), (uint)Marshal.ReadInt32(e, 0x10), Marshal.ReadInt64(e, 0xB8) };
                int next = Marshal.ReadInt32(e, 0);
                if (next == 0) return null;
                off += next;
            }
        } finally { if (b != IntPtr.Zero) Marshal.FreeHGlobal(b); }
    }
}
'@
function Mb($x) { [int]($x / 1MB) }
$page = 4096
$head = 'utc total_mb avail_mb cache_mb commit_mb faults cow transition cache_transition demand_zero page_read page_read_io dirty_write dirty_write_io vm_ws_mb vm_ws_private_mb vm_private_mb vm_faults vm_hard_faults comp_ws_mb z_ms ff_ms same_ms unique_ms yz_ms yff_ms ysame_ms yunique_ms own_faults young_age_s gap_ms'
if ($Once) {
    $p = [HostWatch]::Perf(); $c = [HostWatch]::Cache(); $v = [HostWatch]::Proc('vmmemWSL'); $m = [HostWatch]::Proc('Memory Compression')
    "perf status $($p[0]), available pages $($p[1]); total $(Mb $c[0]) MB, available $(Mb $c[1]) MB, cache $(Mb $c[2]) MB, commit $(Mb $c[3]) MB"
    "vmmemWSL: " + $(if ($v) { "ws $(Mb $v[0]) MB, ws private $(Mb $v[1]) MB, private $(Mb $v[2]) MB, faults $($v[3]), hard faults $($v[4])" } else { 'none' })
    "Memory Compression: " + $(if ($m) { "ws $(Mb $m[0]) MB, faults $($m[3])" } else { 'none' })
    $bios = Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\BIOS' -ErrorAction SilentlyContinue
    "BIOS: $($bios.SystemManufacturer) / $($bios.SystemProductName) / $($bios.BIOSVendor) $($bios.BIOSVersion)"
    exit 0
}
$head | Set-Content $Out -Encoding ASCII
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
[HostWatch]::StartGaps()
$pp =[HostWatch]::Perf(); $pv = [HostWatch]::Proc('vmmemWSL')
$until = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $until) {
    Start-Sleep -Milliseconds 1000
    $p = [HostWatch]::Perf(); $c = [HostWatch]::Cache(); $v = [HostWatch]::Proc('vmmemWSL'); $m = [HostWatch]::Proc('Memory Compression')
    $d = for ($i = 3; $i -le 11; $i++) { $p[$i] - $pp[$i] }
    $vm = if ($v) { '{0} {1} {2} {3} {4}' -f (Mb $v[0]), (Mb $v[1]), (Mb $v[2]), $(if ($pv) { $v[3] - $pv[3] } else { 0 }), $(if ($pv) { $v[4] - $pv[4] } else { 0 }) } else { '-1 -1 -1 0 0' }
    $canary = [HostWatch]::Look($YoungSeconds)
    $line = '{0} {1} {2} {3} {4} {5} {6} {7} {8}' -f (Get-Date).ToUniversalTime().ToString('HH:mm:ss'), (Mb $c[0]), (Mb $c[1]), (Mb $c[2]), (Mb $c[3]),
        ($d -join ' '), $vm, $(if ($m) { Mb $m[0] } else { -1 }), $canary
    Add-Content $Out $line -Encoding ASCII
    $pp = $p; $pv = $v
}
