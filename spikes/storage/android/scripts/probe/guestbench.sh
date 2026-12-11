#!/bin/sh
# cspell:ignore guestbench toybox
# guestbench.sh <out file> [seconds]: what a pass does to the guest while it runs, as a case's
# program would meet it. As the measuring user beside a running emulator: every 5 s the guest runs
# toybox's dd over a fresh buffer of 64 MB four times, its memory newly touched each run, timed by
# the guest's own uptime; one line a run, the host's moment and the guest's milliseconds, or the
# failure where adb did not answer (a load in progress).
OUT=$1; SECS=${2:-1800}
export ANDROID_SERIAL=emulator-5554 PATH=$HOME/android-sdk/platform-tools:$PATH
END=$(( $(date +%s) + SECS ))
echo "utc guest_ms" > "$OUT"
while [ "$(date +%s)" -lt "$END" ]; do
  r=$(timeout 60 adb shell 'a=$(cut -d" " -f1 /proc/uptime); dd if=/dev/zero of=/dev/null bs=64M count=4 2>/dev/null; b=$(cut -d" " -f1 /proc/uptime); echo "$a $b"' 2>/dev/null | tr -d '\r')
  echo "$(date -u +%H:%M:%S) $(echo "$r" | awk 'NF == 2 {printf "%.0f", ($2 - $1) * 1000; ok = 1} END {if (!ok) printf "no answer"}')" >> "$OUT"
  sleep 5
done
