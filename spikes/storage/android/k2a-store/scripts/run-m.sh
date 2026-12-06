#!/bin/sh
# One run from cleared data: the program's data cleared, the opened base alone in
# /sdcard/Download as <prog>-<tag>.kdbx, the flow run (handed the arriving base as ARRIVING and SRC,
# for a merge), every file left in Download pulled back to work/runs/<prog>/<tag>/, and the opened
# file copied to the measurement's directory on the Windows side as pulled/<prog>/<tag>.kdbx with a
# line in pulled/manifest.txt, when the flow ended without a failure. Every step is logged in
# out/runs/<prog>/<tag>.log, copied beside it as logs/<prog>/<tag>.log.
#   sh run-m.sh <prog> <flow> <package> <opened base> <arriving base or -> <tag> [VAR=value ...]
. "$(dirname "$0")/env.sh"
F=$D/files
PROG=$1; FLOW=$2; PKG=$3; OPENED=$4; ARRIVING=$5; TAG=$6; shift 6
W="$D/work/runs/$PROG/$TAG"; L="$D/out/runs/$PROG"
rm -rf "$W"; mkdir -p "$W" "$L" "$F/pulled/$PROG" "$F/logs/$PROG"
name="$PROG-$TAG"
{
  echo "### $(ts) run $PROG $TAG flow=$FLOW opened=$OPENED arriving=$ARRIVING $* ($(adb shell dumpsys package $PKG | grep -m1 versionName | tr -d ' \r'))"
  adb shell am force-stop $PKG
  adb shell pm clear $PKG
  adb shell appops set $PKG MANAGE_EXTERNAL_STORAGE allow 2>&1
  adb shell 'rm -f /sdcard/Download/*'
  adb push "$F/bases/$OPENED.kdbx" "/sdcard/Download/$name.kdbx"
  echo "opened sha256 $(adb shell sha256sum /sdcard/Download/$name.kdbx | cut -d' ' -f1), given $(sha256sum "$F/bases/$OPENED.kdbx" | cut -d' ' -f1)"
  [ "$ARRIVING" != - ] && echo "arriving sha256 $(sha256sum "$F/bases/$ARRIVING.kdbx" | cut -d' ' -f1)"
  python3 "$P/k.py" run "$P/flows/$FLOW" NAME="$name" PKG="$PKG" SRCDIR="$F/bases" ARRIVING="$ARRIVING" \
    SRC="$F/bases/$ARRIVING.kdbx" SRCNAME="$name-src" ENTRY=phone-entry OUT="$W" P="$P" "$@"
  rc=$?
  sleep 2
  adb shell ls -l --full-time /sdcard/Download/
  for f in $(adb shell 'ls /sdcard/Download/' | tr -d '\r'); do
    echo "device $f sha256 $(adb shell sha256sum /sdcard/Download/$f | cut -d' ' -f1)"
    adb pull "/sdcard/Download/$f" "$W/$f"
  done
  adb shell am force-stop $PKG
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
