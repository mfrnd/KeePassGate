#!/bin/sh
# cspell:ignore loadwatch trimwatch
# Loads of one snapshot after the host has taken back WSL's zero-filled pages, and between such
# moments, each with or without warm.py before it, in turn. As root inside WSL (KVM is opened
# first): kpg30 started as the measuring user with run.py's flags and environment, booted, the
# snapshot `kpg-trim` saved at the launcher; trimwatch.py beside it marks each moment the host takes
# the pages back, and loadwatch.sh watches each load. Then, for MIN minutes, Settings is kept
# drawing (its list swiped up and down every 2 s) until either 180 s have passed since the last
# load or trimwatch.py has marked a moment since it, 40 s after which the next load comes. Loads
# after a mark and loads without one each take turns: the first plain, the second warmed by
# warm.py just before (the emulator's memory and the snapshot's device state read by eight
# threads), and so on. Printed for each load: whether a mark came before it, whether it was warmed
# and in how long, the console's time and adb's wait. The record in recorded/snapload-trim/ names
# the three forms warm.py took over the run.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/snapload-trim.sh <user> [MIN]
U=$1; MIN=${2:-100}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")/.." && pwd)
OUT=$H/kpg-emulator/out/dig-trim
AVD=$H/.android/avd/kpg30.avd
rm -rf "$OUT"; mkdir -p "$OUT"; chown "$U" "$OUT"
sh "$S/k2a/root-setup.sh" "$U" > "$OUT/root-setup.txt" 2>&1
ENVS="export ANDROID_HOME=$H/android-sdk ANDROID_SDK_ROOT=$H/android-sdk ANDROID_AVD_HOME=$H/.android/avd ANDROID_SERIAL=emulator-5554 ANDROID_SNAPSHOT_COMPRESS=0; export PATH=$H/android-sdk/platform-tools:$H/android-sdk/emulator:\$PATH"
as() { su "$U" -s /bin/sh -c "$ENVS; $1"; }
now() { date +%s.%N | cut -c1-14; }
ms() { echo "$1 $2" | awk '{printf "%.1f", $2 - $1}'; }
con() { as "python3 $S/probe/console.py '$1'"; }
adbok() { until as "timeout 10 adb shell echo ok" 2> /dev/null | grep -q ok; do sleep 0.2; done; }

as "( emulator -avd kpg30 -port 5554 -no-window -no-audio -no-boot-anim -no-snapshot-load -no-snapshot-save -gpu swiftshader_indirect -accel on -netdelay none -netspeed full > $OUT/emu.log 2>&1 ) & sh $S/k2a/wait-boot.sh 600 | grep -E 'booted|NOT'"
sleep 5
con "avd snapshot save kpg-trim"
Q=$(pgrep -f qemu-system-x86 | head -1)
F=$OUT/trim.flag
as "python3 -u $S/probe/trimwatch.py $F $((MIN + 5)) > $OUT/trimwatch.txt 2>&1" &
sh "$S/probe/loadwatch.sh" "$OUT/loadwatch.txt" $(( (MIN + 5) * 60 )) &
W=$!
END=$(( $(date +%s) + MIN * 60 ))
i=0; nt=0; nw=0; LAST=$(date +%s)
while [ "$(date +%s)" -lt "$END" ]; do
  as "adb shell am start -a android.settings.SETTINGS > /dev/null"
  KIND='no mark since the last load'
  while [ $(( $(date +%s) - LAST )) -lt 180 ]; do
    if [ -f "$F" ] && [ "$(stat -c %Y "$F")" -gt "$LAST" ]; then KIND="after the mark of $(cat "$F")"; sleep 40; break; fi
    as "adb shell input swipe 540 1800 540 600 300; sleep 1; adb shell input swipe 540 600 540 1800 300; sleep 1" > /dev/null 2>&1
  done
  i=$((i + 1))
  case "$KIND" in after*) nt=$((nt + 1)); n=$nt ;; *) nw=$((nw + 1)); n=$nw ;; esac
  ARM=plain
  if [ $((n % 2)) = 0 ]; then
    ARM="warmed: $(python3 "$S/warm.py" "$Q" "$AVD/cache.img.qcow2" kpg-trim | tail -1)"
  fi
  T0=$(now)
  con "avd snapshot load kpg-trim" > /dev/null
  T1=$(now)
  adbok
  echo "load $i at $(date -u +%H:%M:%S), $KIND, $ARM: console $(ms "$T0" "$T1") s, adb $(ms "$T1" "$(now)") s"
  LAST=$(date +%s)
done
sleep 2
kill "$W" 2> /dev/null
pkill -f trimwatch.py
con "avd snapshot delete kpg-trim" > /dev/null
con kill > /dev/null
sleep 8
rm -rf "$AVD/snapshots/default_boot"
pgrep -fa qemu-system > /dev/null && echo "EMULATOR LEFT RUNNING" || echo "no emulator left"
as "adb kill-server" > /dev/null 2>&1
chown -R "$U" "$OUT"
