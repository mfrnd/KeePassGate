#!/bin/sh
# cspell:ignore slowstack debuginfod
# slowstack.sh <out file> [loads]: where a slow snapshot load spends its time, from beside a run or
# a probe, as root inside WSL (gdb attaches to another user's process): each load of a snapshot
# `kpg-...` still going after 4 s has every thread's stack taken by gdb, and again after 8 s, and
# kept in <out file> with the thread that used the most processor time between the two marked;
# for the first [loads] such loads, 3 by default.
OUT=$1; N=${2:-3}
# A load's own process: run.py's adb client or console.py, never a pgrep looking for one.
LOAD='(adb emu|console\.py) [a]vd snapshot load kpg-'
now() { date +%s.%N | cut -c1-14; }
threads() { for t in /proc/$Q/task/*; do echo "${t##*/} $(sed 's/^[0-9]* (.*) //' "$t/stat" 2>/dev/null | awk '{print $12 + $13}')"; done; }
bt() { gdb -p "$Q" -batch -ex 'set debuginfod enabled off' -ex 'set pagination off' -ex 'thread apply all bt 20' 2>&1 | grep -v '^\[New LWP\|^\[Thread debugging\|^Using host'; }
: > "$OUT"
n=0
while [ "$n" -lt "$N" ]; do
  L=$(pgrep -f "$LOAD" | head -1)
  Q=$(pgrep -f 'qemu-system-x86' | head -1)
  if [ -z "$L" ] || [ -z "$Q" ]; then sleep 0.2; continue; fi
  T0=$(now)
  sleep 4
  if pgrep -f "$LOAD" > /dev/null; then
    n=$((n + 1))
    threads > /tmp/ss-a
    { echo "== load still going after 4 s, at $(date -u +%FT%TZ)"; bt; } >> "$OUT"
    sleep 3
    threads > /tmp/ss-b
    B=$(awk 'NR == FNR {c[$1] = $2; next} ($1 in c) {print $2 - c[$1], $1}' /tmp/ss-a /tmp/ss-b | sort -rn | head -1)
    { echo "== after 8 s; the busiest thread between: LWP ${B#* }, ${B%% *} ticks of 10 ms"; bt; } >> "$OUT"
    while pgrep -f "$LOAD" > /dev/null; do sleep 0.2; done
    echo "== the load took $(echo "$(now) $T0" | awk '{printf "%.1f", $1 - $2}') s" >> "$OUT"
  fi
done
rm -f /tmp/ss-a /tmp/ss-b
