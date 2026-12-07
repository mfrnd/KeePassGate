#!/bin/sh
# One way of saving and loading a snapshot, timed. As root inside WSL (KVM is opened first):
# kpg30 is started as the measuring user with the flags and the environment given, booted, the
# snapshot `kpg-dig` saved and loaded twice through the console. Around each load: the emulator's
# processor time in user and in kernel mode, its read system calls and the bytes they returned
# (/proc/<pid>/io counts these whether or not the disk was read), and its three busiest threads
# with the number of times each went to sleep.
#   TAG      names the output directory, out/dig-<TAG>
#   EMUFLAGS emulator flags added
#   EMUENV   environment for the emulator, as `A=1 B=2`
#   wsl.exe -d Ubuntu-24.04 -u root -- env TAG=plain sh <home>/kpg-emulator/scripts/probe/snapload-variant.sh [user]
#   wsl.exe -d Ubuntu-24.04 -u root -- env TAG=nocompress EMUENV=ANDROID_SNAPSHOT_COMPRESS=0 sh <home>/kpg-emulator/scripts/probe/snapload-variant.sh [user]
U=${1:-probe}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
OUT=$H/kpg-emulator/out/dig-${TAG:-plain}
rm -rf "$OUT"; mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554 ${EMUENV:-}; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
EMU=${KPG_EMULATOR:-$H/android-sdk/emulator/emulator}
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
now() { date +%s.%N | cut -c1-14; }
con() { as "python3 $S/probe/console.py '$1'"; }
threads() { for t in /proc/$Q/task/*; do echo "$(basename $t)|$(sed 's/.*) //' $t/stat 2>/dev/null | awk '{print $12, $13}')|$(awk '/^voluntary/{print $2}' $t/status 2>/dev/null)"; done; }
proc() { echo "$(sed 's/.*) //' /proc/$Q/stat | awk '{print $12, $13}') $(awk '/^syscr|^rchar/{printf "%s ", $2}' /proc/$Q/io)"; }
guest() { as "timeout 6 adb shell cat /proc/uptime" 2>&1 | tr -d '\r' | head -1; }

for d in /sys/block/sd*; do echo "$d rotational=$(cat $d/queue/rotational)"; done
echo "variant ${TAG:-plain}: flags [${EMUFLAGS:-}] environment [${EMUENV:-}]"
as "( $EMU -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -verbose -debug init,snapshot ${EMUFLAGS:-} 2>&1 | while IFS= read -r l; do echo \"\$(date +%s.%N | cut -c1-14) \$l\"; done > $OUT/emu.log ) & sh $S/k2a/wait-boot.sh 600 | grep booted"
sleep 5
con "avd snapshot save kpg-dig"
Q=$(pgrep -f qemu-system | head -1)
ls -l "$H/.android/avd/kpg30.avd/snapshots/kpg-dig/" | awk '$9 == "ram.bin" {printf "ram.bin %.0f MB\n", $5/1048576}'
grep -h 'RAM compression' "$OUT/emu.log" | cut -d' ' -f2-
sleep 3
echo "guest's uptime before: $(guest)"
for i in 1 2; do
  threads > "$OUT/t$i-a.txt"; P0=$(proc); T0=$(now)
  con "avd snapshot load kpg-dig"
  T1=$(now); P1=$(proc); threads > "$OUT/t$i-b.txt"
  until as "adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done; T2=$(now)
  echo "load $i: console $(echo "$T1 $T0" | awk '{printf "%.1f", $1-$2}') s, adb answers after $(echo "$T2 $T0" | awk '{printf "%.1f", $1-$2}') s; guest's uptime $(guest)"
  echo "$P0 $P1" | awk '{printf "  process: user %.1f s, kernel %.1f s, read calls %d, bytes read %.0f MB\n", ($5-$1)/100, ($6-$2)/100, $8-$4, ($7-$3)/1048576}'
  awk -F'|' 'NR==FNR { split($2, a, " "); u[$1]=a[1]; s[$1]=a[2]; v[$1]=$3; next } { split($2, a, " "); d=a[1]+a[2]-u[$1]-s[$1]; if ($1 in u) print d, $1, a[1]-u[$1], a[2]-s[$1], $3-v[$1] }' "$OUT/t$i-a.txt" "$OUT/t$i-b.txt" | sort -rn | head -3 | awk '{printf "  thread %s: user %.1f s, kernel %.1f s, went to sleep %d times\n", $2, $3/100, $4/100, $5}'
  sleep 20
  echo "  20 s later: guest's uptime $(guest)"
done
con "avd snapshot delete kpg-dig"
con kill
sleep 8
rm -rf "$H/.android/avd/kpg30.avd/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"
chown -R "$U" "$OUT"
