#!/bin/sh
# What the emulator does while it loads a snapshot, thread by thread. As root inside WSL, since
# gdb and strace attach to another user's process: kpg30 is started as the measuring user, booted,
# the snapshot `kpg-dig` saved and loaded twice through the console. During the first load: every
# thread's processor time at four moments, the guest asked for its uptime over adb, a backtrace of
# every thread twice (gdb), and every system call from 34 s on (strace, which slows the load).
# The second load runs with nothing attached. At the end: the busiest thread, where it was, and
# what it called. gdb and strace come from Ubuntu's archive if they are not installed.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/snapload-threads.sh [user]
U=${1:-probe}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
OUT=$H/kpg-emulator/out/dig-threads
rm -rf "$OUT"; mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
export DEBIAN_FRONTEND=noninteractive
which gdb strace > /dev/null 2>&1 || { apt-get update -q > /dev/null 2>&1; apt-get install -y -q gdb strace > /dev/null 2>&1; }
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
EMU=${KPG_EMULATOR:-$H/android-sdk/emulator/emulator}
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
now() { date +%s.%N | cut -c1-14; }
con() { as "python3 $S/probe/console.py '$1'"; }
# One line a thread: its id, state, processor time in ticks of 10 ms, and where the kernel has it.
threads() { for t in /proc/$Q/task/*; do echo "$(basename $t)|$(sed 's/.*) //' $t/stat 2>/dev/null | awk '{print $1, $12+$13}')|$(cat $t/wchan 2>/dev/null)"; done; }
guest() { echo "guest's uptime over adb at $(now): [$(as "timeout 4 adb shell cat /proc/uptime" 2>&1 | tr -d '\r' | head -1)]"; }
bt() { gdb -p $Q -batch -ex 'set debuginfod enabled off' -ex 'set pagination off' -ex 'thread apply all bt 16' > "$OUT/$1" 2>&1; }

as "( $EMU -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -verbose -debug init,snapshot 2>&1 | while IFS= read -r l; do echo \"\$(date +%s.%N | cut -c1-14) \$l\"; done > $OUT/emu.log ) & sh $S/k2a/wait-boot.sh 600 | grep booted"
sleep 5
echo "save $(now)"; con "avd snapshot save kpg-dig"
Q=$(pgrep -f qemu-system | head -1)
sleep 3
guest

rm -f "$OUT/loaded"
echo "load 1 $(now)"
threads > "$OUT/threads-a.txt"
( con "avd snapshot load kpg-dig"; touch "$OUT/loaded" ) &
sleep 3; guest
sleep 2; bt gdb1.txt
sleep 4; guest; threads > "$OUT/threads-b.txt"
sleep 5; threads > "$OUT/threads-c.txt"
bt gdb2.txt
guest
echo "strace from $(now)"
timeout 150 strace -f -tt -T -s 48 -p $Q -o "$OUT/strace.txt" > /dev/null 2>&1 &
while [ ! -f "$OUT/loaded" ]; do sleep 0.5; done
sleep 2; pkill -x strace 2> /dev/null
until as "adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done; echo "adb answers $(now)"
sleep 3

echo "load 2 $(now), nothing attached"
con "avd snapshot load kpg-dig"
until as "adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done; echo "adb answers $(now)"
guest
con "avd snapshot delete kpg-dig"
con kill
sleep 8
rm -rf "$H/.android/avd/kpg30.avd/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"

cd "$OUT"
grep -h 'RAM compression' emu.log | cut -d' ' -f2-
echo "== threads that used more than 0.2 s of processor between two moments 5 s apart, in ticks of 10 ms"
awk -F'|' 'NR==FNR { split($2, a, " "); c[$1]=a[2]; next } { split($2, a, " "); d=a[2]-c[$1]; if (($1 in c) && d > 20) print d, "thread " $1, "state " a[1], $3 }' threads-b.txt threads-c.txt | sort -rn | head -5
B=$(awk -F'|' 'NR==FNR { split($2, a, " "); c[$1]=a[2]; next } { split($2, a, " "); if ($1 in c) print a[2]-c[$1], $1 }' threads-b.txt threads-c.txt | sort -rn | head -1 | cut -d' ' -f2)
for g in gdb1.txt gdb2.txt; do
  echo "== the busiest thread, $B, in $g (frames with a name)"
  awk -v t="LWP $B)" 'index($0, t) { p=1 } p && /^$/ { exit } p' $g | grep -v ' in ?? ()' | sed 's/^\(#[0-9]* *\)0x[0-9a-f]* in /\1/' | cut -c1-150
done
echo "== its system calls while strace was attached"
awk -v t="$B" '$1==t && $3 !~ /^</ { s=$3; sub(/\(.*/, "", s); n[s]++ } END { for (k in n) print n[k], k }' strace.txt | sort -rn | head -5
echo "== all threads' system calls while strace was attached"
awk '$3 !~ /^</ { s=$3; sub(/\(.*/, "", s); n[s]++ } END { for (k in n) print n[k], k }' strace.txt | sort -rn | head -6
rm -f strace.txt
chown -R "$U" "$OUT"
