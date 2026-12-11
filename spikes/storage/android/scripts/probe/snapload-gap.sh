#!/bin/sh
# cspell:ignore loadwatch PREREAD preread
# Loads of one snapshot with a gap between them, as a run's cases leave one, watched by
# loadwatch.sh. As root inside WSL (KVM is opened first): kpg30 started as the measuring user with
# run.py's flags and environment, booted, the snapshot `kpg-gap` saved at the launcher, then N
# loads, each followed by a gap of G seconds in which the guest is either left alone (`idle`) or
# kept drawing (`swipe`: Settings opened and its list swiped up and down every 2 s). With
# PREREAD=alt, every second load is preceded by a read of the snapshot's two files, ram.bin and the
# vmstate file cache.img.qcow2, each timed. Printed: each load's console time and adb's wait.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/snapload-gap.sh <user> [N] [G] [idle|swipe]
U=$1; N=${2:-8}; G=${3:-240}; ACT=${4:-swipe}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
OUT=$H/kpg-emulator/out/dig-gap
AVD=$H/.android/avd/kpg30.avd
rm -rf "$OUT"; mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554 ANDROID_SNAPSHOT_COMPRESS=0; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
now() { date +%s.%N | cut -c1-14; }
ms() { echo "$1 $2" | awk '{printf "%.1f", $2 - $1}'; }
con() { as "python3 $S/probe/console.py '$1'"; }
adbok() { until as "timeout 10 adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done; }
timed_read() { t=$(now); dd if="$1" of=/dev/null bs=1M 2> /dev/null; echo "$(basename "$1") $(ms "$t" "$(now)") s"; }

as "( emulator -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -no-snapshot-load -no-snapshot-save -gpu swiftshader_indirect -accel on -netdelay none -netspeed full > $OUT/emu.log 2>&1 ) & sh $S/k2a/wait-boot.sh 600 | grep -E 'booted|NOT'"
sleep 5
con "avd snapshot save kpg-gap"
sh "$S/probe/loadwatch.sh" "$OUT/loadwatch.txt" 14400 &
W=$!
for i in $(seq 1 "$N"); do
  PRE=''
  if [ "${PREREAD:-0}" = alt ] && [ $((i % 2)) = 0 ]; then
    PRE="; read first: $(timed_read "$AVD/snapshots/kpg-gap/ram.bin"), $(timed_read "$AVD/cache.img.qcow2")"
  fi
  T0=$(now)
  con "avd snapshot load kpg-gap" > /dev/null
  T1=$(now)
  adbok
  echo "load $i at $(date -u +%H:%M:%S): console $(ms "$T0" "$T1") s, adb $(ms "$T1" "$(now)") s$PRE"
  if [ "$i" -lt "$N" ]; then
    if [ "$ACT" = swipe ]; then
      as "adb shell am start -a android.settings.SETTINGS > /dev/null"
      E=$(( $(date +%s) + G ))
      while [ "$(date +%s)" -lt "$E" ]; do
        as "adb shell input swipe 540 1800 540 600 300; sleep 1; adb shell input swipe 540 600 540 1800 300; sleep 1" > /dev/null 2>&1
      done
    else
      sleep "$G"
    fi
  fi
done
sleep 2
kill "$W" 2> /dev/null
con "avd snapshot delete kpg-gap" > /dev/null
con kill > /dev/null
sleep 8
rm -rf "$AVD/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"
as "adb kill-server" > /dev/null 2>&1
chown -R "$U" "$OUT"
