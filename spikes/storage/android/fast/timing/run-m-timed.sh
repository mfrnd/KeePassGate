#!/bin/sh
# run-m.sh of the k2a-store family, command for command, with a PART line and a monotonic time
# before each part, and k.py run under ktime.py, which records every adb call, sleep and flow line.
#   sh run-m-timed.sh <prog> <flow> <package> <opened base> <arriving base or -> <tag> [VAR=value ...]
S=${KPG_OLD:-$HOME/speedup/old}/scripts
. "$S/env.sh"
P=$S
F=$D/files
mt() { cat /proc/uptime | cut -d' ' -f1; }
part() { echo "PART $1 $(mt)"; }
PROG=$1; FLOW=$2; PKG=$3; OPENED=$4; ARRIVING=$5; TAG=$6; shift 6
W="$D/work/runs/$PROG/$TAG"; L="$D/out/runs/$PROG"
rm -rf "$W"; mkdir -p "$W" "$L" "$F/pulled/$PROG" "$F/logs/$PROG"
name="$PROG-$TAG"
EV=$D/out/timing/$TAG.jsonl; mkdir -p "$D/out/timing"; rm -f "$EV"
{
  part header
  echo "### $(ts) run $PROG $TAG flow=$FLOW opened=$OPENED arriving=$ARRIVING $* ($(adb shell dumpsys package $PKG | grep -m1 versionName | tr -d ' \r'))"
  part force-stop
  adb shell am force-stop $PKG
  part pm-clear
  adb shell pm clear $PKG
  part appops
  adb shell appops set $PKG MANAGE_EXTERNAL_STORAGE allow 2>&1
  part rm-download
  adb shell 'rm -f /sdcard/Download/*'
  part push
  adb push "$F/bases/$OPENED.kdbx" "/sdcard/Download/$name.kdbx"
  part hash-check
  echo "opened sha256 $(adb shell sha256sum /sdcard/Download/$name.kdbx | cut -d' ' -f1), given $(sha256sum "$F/bases/$OPENED.kdbx" | cut -d' ' -f1)"
  [ "$ARRIVING" != - ] && echo "arriving sha256 $(sha256sum "$F/bases/$ARRIVING.kdbx" | cut -d' ' -f1)"
  part flow
  python3 "$(dirname "$0")/ktime.py" "$P" "$EV" run "$P/flows/$FLOW" NAME="$name" PKG="$PKG" SRCDIR="$F/bases" ARRIVING="$ARRIVING" \
    SRC="$F/bases/$ARRIVING.kdbx" SRCNAME="$name-src" ENTRY=phone-entry OUT="$W" P="$P" "$@"
  rc=$?
  part sleep-2
  sleep 2
  part ls
  adb shell ls -l --full-time /sdcard/Download/
  part pull
  for f in $(adb shell 'ls /sdcard/Download/' | tr -d '\r'); do
    echo "device $f sha256 $(adb shell sha256sum /sdcard/Download/$f | cut -d' ' -f1)"
    adb pull "/sdcard/Download/$f" "$W/$f"
  done
  part force-stop-end
  adb shell am force-stop $PKG
  part end
  echo "### flow rc=$rc $(ts)"
} > "$L/$TAG.log" 2>&1
cp "$L/$TAG.log" "$F/logs/$PROG/$TAG.log"
rc=$(sed -n 's/^### flow rc=\([0-9]*\).*/\1/p' "$L/$TAG.log")
fails=$(grep -c FAILED "$L/$TAG.log")
if [ "$rc" = 0 ] && [ "$fails" = 0 ] && [ -f "$W/$name.kdbx" ]; then
  cp "$W/$name.kdbx" "$F/pulled/$PROG/$TAG.kdbx"
  line="$PROG $TAG $OPENED"; [ "$ARRIVING" != - ] && line="$line $ARRIVING"
  { grep -v "^$PROG $TAG " "$F/pulled/manifest.txt" 2>/dev/null; echo "$line"; } > "$F/pulled/manifest.tmp"
  mv "$F/pulled/manifest.tmp" "$F/pulled/manifest.txt"
fi
echo "$(ts) $PROG $TAG: rc=$rc, $fails failures, $(ls "$W" | tr '\n' ' ')"
