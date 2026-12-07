#!/bin/sh
# What a connection the device held before a snapshot load does to the next connection from the
# same port after it. As root inside WSL (KVM is opened first): kpg30 started as the measuring
# user, booted, the snapshot `kpg-dig` saved, a server listening on the host's port 8080. Then for
# each number of seconds D given:
#   1. the snapshot loaded and the device's clock set to the host's;
#   2. the device opens a connection to 10.0.2.2:8080 from a source port of this trial's own and
#      holds it, sending nothing;
#   3. the snapshot loaded again, so that the device knows nothing of that connection while the
#      emulator's network side still holds it, and the device's clock set D seconds after the
#      moment of step 2;
#   4. the device connects from the same source port and asks for the server's first line, with
#      12 s to get it.
# Printed for each: whether the host still held the first connection before and after step 4, the
# answer, and the seconds it took. The device's kernel starts a connection's sequence numbers from
# its clock, a full turn every 274.9 s (2^32 steps of 64 ns), so D is where in that turn the second
# connection starts, seen from the first.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/stale-syn.sh <user> 30 100 130 145 200 260 290
U=$1; shift
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
OUT=$H/kpg-emulator/out/dig-stale
rm -rf "$OUT"; mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554 ANDROID_SNAPSHOT_COMPRESS=0; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
con() { as "python3 $S/probe/console.py '$1'" > /dev/null; }
dev() { as "adb shell \"$1\"" 2>&1 | tr -d '\r'; }
held() { ss -Htn state established '( sport = :8080 )' | wc -l; }
load() {
  con "avd snapshot load kpg-dig"
  until as "adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done
}
clock() { dev "su 0 date -u $(date -u -d "@$1" +%m%d%H%M%Y.%S)" > /dev/null; }

as "nohup python3 -m http.server 8080 --bind 127.0.0.1 --directory $OUT > $OUT/server.log 2>&1 & echo \$! > $OUT/server.pid"
as "( emulator -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -no-snapshot-load -no-snapshot-save > $OUT/emu.log 2>&1 & ) ; sh $S/k2a/wait-boot.sh 600 | grep booted"
sleep 5
con "avd snapshot save kpg-dig"
echo "kernel of the device: $(dev 'uname -r')"
PORT=40100
for D in "$@"; do
  PORT=$((PORT + 1))
  load; T0=$(date +%s); clock "$T0"
  dev "nohup sh -c 'sleep 600 | toybox nc -p $PORT 10.0.2.2 8080' < /dev/null > /dev/null 2>&1 &" > /dev/null
  sleep 2
  A=$(held)
  load; clock $((T0 + D))
  B=$(held)
  S0=$(date +%s.%N)
  R=$(dev "printf 'HEAD / HTTP/1.0\r\n\r\n' | timeout 14 toybox nc -p $PORT -w 12 10.0.2.2 8080 | head -1" | tr -d '\n')
  S1=$(date +%s.%N)
  echo "D=$D s (port $PORT): held by the host $A, after the load $B, after the second connection $(held); answer [$R] after $(echo "$S1 $S0" | awk '{printf "%.1f", $1 - $2}') s"
done
con "avd snapshot delete kpg-dig"
con kill
sleep 8
kill "$(cat "$OUT/server.pid")" 2> /dev/null
rm -rf "$H/.android/avd/kpg30.avd/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"
