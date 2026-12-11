#!/bin/sh
# cspell:ignore vmwatch allocstall pgscan pgsteal kswapd pgmajfault pgfault pgpgin workingset refault
# vmwatch.sh <out file> [seconds]: the kernel's memory counters inside WSL once a second, beside a
# run: the free memory and the page cache in MB, and per second the pages scanned and reclaimed by
# kswapd and by the allocating threads themselves (direct reclaim, which a thread waits for), the
# allocations that stalled on reclaim, the compactions, the page faults, the kilobytes read from
# the disk and the page cache's refaults.
OUT=$1
SECS=${2:-3600}
K='pgscan_kswapd pgscan_direct pgsteal_kswapd pgsteal_direct allocstall_normal allocstall_movable compact_stall pgfault pgmajfault pgpgin workingset_refault_file'
echo "utc free_mb cache_mb $K" > "$OUT"
v() { awk -v k="$K" '{c[$1] = $2} END {n = split(k, a, " "); for (i = 1; i <= n; i++) printf "%s ", c[a[i]] + 0}' /proc/vmstat; }
m() { awk '/^MemFree/{f = int($2 / 1024)} /^Cached/{c = int($2 / 1024)} END {printf "%d %d", f, c}' /proc/meminfo; }
P=$(v)
END=$(( $(date +%s) + SECS ))
while [ "$(date +%s)" -lt "$END" ]; do
  sleep 1
  N=$(v)
  echo "$(date -u +%H:%M:%S) $(m) $(echo "$P|$N" | awk -F'|' '{n = split($1, a, " "); split($2, b, " "); for (i = 1; i <= n; i++) printf "%d ", b[i] - a[i]}')" >> "$OUT"
  P=$N
done
