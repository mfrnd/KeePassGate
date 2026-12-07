#!/bin/sh
# Where a slow load of an uncompressed snapshot waits. As root inside WSL (KVM is opened first; gdb
# comes from Ubuntu's archive if it is not installed): kpg30 started as the measuring user with
# ANDROID_SNAPSHOT_COMPRESS=0 and `-verbose -debug snapshot`, every line it prints stamped as it
# arrives, booted, the snapshot `kpg-dig` saved, and then N loads through the console with GAP
# seconds between them. A load that has not ended after 4 s gets every thread's processor time
# sampled and a backtrace of every thread (gdb), and again at 8 s. Printed: each load's time, and
# for a slow one where its busy and its waiting threads were.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/snapload-repeat.sh <user> [N] [GAP]
U=$1; N=${2:-20}; GAP=${3:-20}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
OUT=$H/kpg-emulator/out/dig-repeat
rm -rf "$OUT"; mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
export DEBIAN_FRONTEND=noninteractive
which gdb > /dev/null 2>&1 || { apt-get update -q > /dev/null 2>&1; apt-get install -y -q gdb > /dev/null 2>&1; }
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554 ANDROID_SNAPSHOT_COMPRESS=0; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
now() { date +%s.%N | cut -c1-14; }
con() { as "python3 $S/probe/console.py '$1'"; }
threads() { for t in /proc/$Q/task/*; do echo "$(basename $t)|$(cat $t/comm 2>/dev/null)|$(sed 's/.*) //' $t/stat 2>/dev/null | awk '{print $1, $12+$13, $12, $13}')|$(cat $t/wchan 2>/dev/null)"; done; }
# The kernel's memory counters a load could be waiting on: compaction, reclaim, huge pages.
vm() { grep -E '^(compact_stall|compact_fail|compact_success|compact_migrate_scanned|compact_free_scanned|allocstall_normal|allocstall_movable|pgscan_direct|pgsteal_direct|pgscan_kswapd|thp_fault_alloc|thp_fault_fallback|thp_collapse_alloc|pgmajfault|pgfault) ' /proc/vmstat; }
# The kernel stacks of the threads that used the most processor time since the sample in $1.
kstacks() {
  threads > "$1.now"
  for t in $(awk -F'|' 'NR==FNR { split($3, a, " "); c[$1]=a[2]; next } { split($3, a, " "); if ($1 in c) print a[2]-c[$1], $1 }' "$1" "$1.now" | sort -rn | head -2 | cut -d' ' -f2); do
    echo "-- thread $t, user and system ticks $(sed 's/.*) //' /proc/$Q/task/$t/stat | awk '{print $12, $13}')"
    cat /proc/$Q/task/$t/stack 2>/dev/null | head -14
  done
}
bt() { gdb -p $Q -batch -ex 'set debuginfod enabled off' -ex 'set pagination off' -ex 'thread apply all bt 14' 2>&1 | grep -v '^\[New LWP\|^\[Thread debugging\|^Using host' > "$1"; }

as "( emulator -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -no-snapshot-load -no-snapshot-save -verbose -debug snapshot 2>&1 | while IFS= read -r l; do echo \"\$(date +%s.%N | cut -c1-14) \$l\"; done > $OUT/emu.log ) & sh $S/k2a/wait-boot.sh 600 | grep booted"
sleep 5
con "avd snapshot save kpg-dig"
Q=$(pgrep -f qemu-system | head -1)
for i in $(seq 1 "$N"); do
  rm -f "$OUT/done"
  vm > "$OUT/vm-$i-a.txt"; threads > "$OUT/t-$i-a.txt"
  T0=$(now)
  ( con "avd snapshot load kpg-dig" > "$OUT/load-$i.txt"; touch "$OUT/done" ) &
  k=0
  while [ ! -f "$OUT/done" ]; do
    sleep 0.2; k=$((k + 1))
    if [ $k = 20 ] || [ $k = 40 ]; then
      threads > "$OUT/slow-$i-t$k.txt"; bt "$OUT/slow-$i-bt$k.txt"
      ls -l /proc/$Q/fd/ 2> /dev/null | awk '{print $9, $10, $11}' > "$OUT/slow-$i-fd$k.txt"
    fi
    if [ $k -ge 15 ] && [ $((k % 10)) = 5 ]; then kstacks "$OUT/t-$i-a.txt" >> "$OUT/slow-$i-kstacks.txt"; fi
  done
  T1=$(now)
  vm > "$OUT/vm-$i-b.txt"
  D=$(paste "$OUT/vm-$i-a.txt" "$OUT/vm-$i-b.txt" | awk '$4 != $2 { printf "%s +%d ", $1, $4 - $2 }')
  echo "load $i: $(echo "$T1 $T0" | awk '{printf "%.1f", $1 - $2}') s from $T0$([ -f "$OUT/slow-$i-bt20.txt" ] && echo ', SLOW'); $D"
  until as "adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done
  sleep "$GAP"
done
con "avd snapshot delete kpg-dig" > /dev/null
con kill > /dev/null
sleep 8
rm -rf "$H/.android/avd/kpg30.avd/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"
chown -R "$U" "$OUT"
