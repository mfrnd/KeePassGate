#!/bin/sh
# cspell:ignore emumoments adbok multiinstance netdelay netspeed
# The moments the watch's marks came at with page combining off (RUN.md 5.7), brought about with the
# emulator, as root inside WSL, beside canaries.sh: kpg30 started as the measuring user with
# run.py's flags and environment and booted; a state prepared (Keepass2Android cleared and
# started); its snapshot saved; then N rounds, each a stretch of G seconds with Settings drawn and
# swiped (a case's steps), the page cache dropped before the load of every odd round (the load then
# reads its snapshot from the disk), the load, and in every third round the snapshot saved again.
# Each step's start and end, with the free memory and the page cache in MB, into <log>.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/emumoments.sh <user> <log> [N] [G]
U=$1; LOG=$2; N=${3:-12}; G=${4:-100}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
AVD=$H/.android/avd/kpg30.avd
PKG=keepass2android.keepass2android
OUT=$(dirname "$LOG")
mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554 ANDROID_SNAPSHOT_COMPRESS=0; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
m() { echo "MOMENT $1 $(date -u +%H:%M:%S.%N | cut -c1-12) free=$(awk '/^MemFree/{print int($2/1024)}' /proc/meminfo) cached=$(awk '/^Cached/{print int($2/1024)}' /proc/meminfo)" >> "$LOG"; }
con() { as "python3 $S/probe/console.py '$1'" >> "$LOG"; }
adbok() { k=0; until as "timeout 10 adb shell echo ok" 2> /dev/null | grep -q ok || [ $k -ge 600 ]; do sleep 0.2; k=$((k + 1)); done; }
swipe() {
  as "adb shell am start -a android.settings.SETTINGS > /dev/null"
  E=$(( $(date +%s) + $1 ))
  while [ "$(date +%s)" -lt "$E" ]; do
    as "adb shell input swipe 540 1800 540 600 300; sleep 1; adb shell input swipe 540 600 540 1800 300; sleep 1" > /dev/null 2>&1
  done
}
pgrep -f qemu-system > /dev/null && { echo "an emulator runs already" >> "$LOG"; exit 1; }
rm -f "$AVD/hardware-qemu.ini.lock" "$AVD/multiinstance.lock"
m emulator-start
as "( emulator -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -no-snapshot-load -no-snapshot-save -gpu swiftshader_indirect -accel on -netdelay none -netspeed full > $OUT/emu.log 2>&1 ) & sh $S/k2a/wait-boot.sh 600 | grep -E 'booted|NOT'" >> "$LOG"
m booted
sleep 5
m prep-start
as "adb shell pm clear $PKG; adb shell monkey -p $PKG -c android.intent.category.LAUNCHER 1 > /dev/null 2>&1; sleep 12; adb shell am force-stop $PKG" >> "$LOG" 2>&1
m prep-end
m save-start; con "avd snapshot save kpg-pc"; m save-end
for i in $(seq 1 "$N"); do
  m "steps-$i"; swipe "$G"; m "steps-$i-end"
  as "adb shell am force-stop com.android.settings" > /dev/null 2>&1
  if [ $((i % 2)) = 1 ]; then m drop-start; sync; echo 1 > /proc/sys/vm/drop_caches; m drop-end; fi
  m "load-$i-start"; con "avd snapshot load kpg-pc"; adbok; m "load-$i-end"
  if [ $((i % 3)) = 0 ]; then m save-start; con "avd snapshot save kpg-pc"; m save-end; fi
done
m stop
con "avd snapshot delete kpg-pc"
con kill
sleep 8
rm -rf "$AVD/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" >> "$LOG" || echo "no emulator left" >> "$LOG"
as "adb kill-server" > /dev/null 2>&1
m done
chown -R "$U" "$OUT"
