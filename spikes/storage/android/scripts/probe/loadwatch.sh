#!/bin/sh
# cspell:ignore loadwatch minflt fincore
# loadwatch.sh <out file> [seconds]: what each snapshot load of a run costs and where, watched from
# beside the run (as root inside WSL, as kill-in-load.sh is; the run's own emulator, found by its
# process). A load is the console's `avd snapshot load` of a snapshot `kpg-...`, seen as the
# process that carries it (run.py's adb client, or console.py). For each: the snapshot, its length,
# the share of its ram.bin and of the vmstate file (cache.img.qcow2) in the page cache, the blocks
# of shared graphics memory the emulator held before and after (its 64 MB anonymous mappings), the
# free memory, the three threads that used the most processor time, each with its user and kernel
# time and its minor faults, and every 0.5 s the system call and kernel stack of the two threads
# busiest in the half second before; the change of the kernel's counters of reclaim and faults over
# the load; and, with STRACE=1, the system calls of the busiest thread for 2 s of a load still
# going after 4 s.
OUT=$1
SECS=${2:-14400}
AVD=$(getent passwd probe | cut -d: -f6)/.android/avd/kpg30.avd
# A load's own process: run.py's adb client or console.py, never a pgrep looking for one.
LOAD='(adb emu|console\.py) [a]vd snapshot load kpg-'
now() { date +%s.%N | cut -c1-14; }
# One line a thread: id, user ticks, kernel ticks, minor faults.
threads() { for t in /proc/$Q/task/*; do sed 's/^[0-9]* (.*) //' "$t/stat" 2>/dev/null | awk -v id="${t##*/}" '{print id, $12, $13, $8}'; done; }
blocks() {
  python3 -c "import sys
n = 0
for ln in open('/proc/$Q/maps'):
    w = ln.split()
    a, b = (int(x, 16) for x in w[0].split('-'))
    n += len(w) == 5 and 64 << 20 <= b - a < 65 << 20
print(n)"
}
# The share of a file in the page cache, by mincore over a mapping of it, as run.py reads it.
cached() {
  python3 -c "import ctypes, mmap, os, sys
libc = ctypes.CDLL(None)
libc.mmap.restype = ctypes.c_void_p
libc.mmap.argtypes = (ctypes.c_void_p, ctypes.c_size_t, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_long)
libc.mincore.argtypes = (ctypes.c_void_p, ctypes.c_size_t, ctypes.c_void_p)
libc.munmap.argtypes = (ctypes.c_void_p, ctypes.c_size_t)
f = os.open(sys.argv[1], os.O_RDONLY)
size = os.fstat(f).st_size
a = libc.mmap(None, size, mmap.PROT_READ, mmap.MAP_SHARED, f, 0)
pages = (size + 4095) // 4096
v = (ctypes.c_ubyte * pages)()
libc.mincore(a, size, v)
print(f'{sum(b & 1 for b in v) * 100 // pages}%')" "$1" 2> /dev/null || echo '?'
}
free_mb() { awk '/^MemFree/{print int($2 / 1024)}' /proc/meminfo; }
# The kernel's counters of reclaim, compaction, faults and reads, for their change over a load.
VK='pgscan_direct pgsteal_direct allocstall_normal allocstall_movable compact_stall pgfault pgmajfault pgpgin workingset_refault_file'
vm() { awk -v k="$VK" '{c[$1] = $2} END {n = split(k, a, " "); for (i = 1; i <= n; i++) printf "%s ", c[a[i]] + 0}' /proc/vmstat; }
# The three threads that used the most processor time between two samples.
top() {
  awk 'NR == FNR {u[$1] = $2; s[$1] = $3; f[$1] = $4; next} ($1 in u) {printf "%d %s %d %d %d\n", $2 + $3 - u[$1] - s[$1], $1, $2 - u[$1], $3 - s[$1], $4 - f[$1]}' "$1" "$2" | sort -rn | head -3
}
END=$(( $(date +%s) + SECS ))
: > "$OUT"
while [ "$(date +%s)" -lt "$END" ]; do
  L=$(pgrep -af "$LOAD" | head -1)
  Q=$(pgrep -f 'qemu-system-x86' | head -1)
  if [ -z "$L" ] || [ -z "$Q" ]; then sleep 0.1; continue; fi
  SNAP=$(echo "${L##* }" | tr -d "'\"")
  T0=$(now)
  threads > /tmp/lw-a
  cp /tmp/lw-a /tmp/lw-p
  V=$(vm); B0=$(blocks); F0=$(free_mb); R0=$(cached "$AVD/snapshots/$SNAP/ram.bin"); V0=$(cached "$AVD/cache.img.qcow2")
  {
    echo "load $SNAP at $(date -u +%FT%TZ): ram.bin $R0 and cache.img.qcow2 $V0 in the page cache, free $F0 MB, blocks of 64 MB $B0"
    k=0
    while pgrep -f "$LOAD" > /dev/null && [ "$k" -lt 240 ]; do
      sleep 0.5; k=$((k + 1))
      threads > /tmp/lw-n
      for t in $(top /tmp/lw-p /tmp/lw-n | head -2 | awk '$1 > 10 {print $2}'); do
        echo "  at $((k / 2)).$((k % 2 * 5)) s thread $t: $(cut -d' ' -f1 "/proc/$Q/task/$t/syscall" 2>/dev/null) $(head -6 "/proc/$Q/task/$t/stack" 2>/dev/null | sed 's/^\[<0>\] //; s/+.*//' | tr '\n' ' ')"
      done
      mv /tmp/lw-n /tmp/lw-p
      # A load still going after 4 s: the busiest thread's system calls for 2 s, each with
      # its length (strace, which slows what it watches; once a load).
      if [ "$k" = 8 ] && [ -n "$STRACE" ]; then
        t=$(top /tmp/lw-a /tmp/lw-p | head -1 | awk '{print $2}')
        timeout 2 strace -T -tt -p "$t" -o /tmp/lw-s > /dev/null 2>&1
        echo "  thread $t's system calls for 2 s after the 4th second:"
        awk '{c = $2; sub(/\(.*/, "", c); n[c]++; if (match($0, /<[0-9.]+>$/)) t[c] += substr($0, RSTART + 1, RLENGTH - 2)} END {for (k in n) printf "    %d %s, %.3f s in all\n", n[k], k, t[k]}' /tmp/lw-s | sort -rn
        grep -m 3 pread /tmp/lw-s | sed 's/^/    e.g. /; s/"[^"]*"\.*/.../' | cut -c1-140
        k=$((k + 4))
      fi
    done
    T1=$(now)
    threads > /tmp/lw-b
    echo "  took $(echo "$T1 $T0" | awk '{printf "%.1f", $1 - $2}') s; blocks of 64 MB after $(blocks), free $(free_mb) MB"
    echo "$V|$(vm)" | awk -F'|' -v k="$VK" '{n = split(k, h, " "); split($1, a, " "); split($2, b, " "); printf "  kernel:"; for (i = 1; i <= n; i++) if (b[i] != a[i]) printf " %s +%d", h[i], b[i] - a[i]; print ""}'
    top /tmp/lw-a /tmp/lw-b | awk '{printf "  thread %s: user %.2f s, kernel %.2f s, minor faults %d\n", $2, $3 / 100, $4 / 100, $5}'
  } >> "$OUT"
  while pgrep -f "$LOAD" > /dev/null; do sleep 0.2; done
done
rm -f /tmp/lw-a /tmp/lw-b /tmp/lw-n /tmp/lw-p
