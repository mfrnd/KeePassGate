#!/bin/sh
# run-dav.sh of the k2a-store family, command for command, with a PART line and a monotonic time
# before each part, and k.py run under ktime.py.
#   sh run-dav-timed.sh <flow> <opened base> <arriving base or -> <tag> [VAR=value ...]
S=${KPG_OLD:-$HOME/speedup/old}/scripts
. "$S/env.sh"
P=$S
F=$D/files
mt() { cat /proc/uptime | cut -d' ' -f1; }
part() { echo "PART $1 $(mt)"; }
FLOW=$1; OPENED=$2; ARRIVING=$3; TAG=$4; shift 4
PKG=keepass2android.keepass2android; PROG=k2a-dav
W="$D/work/dav/$TAG"; L="$D/out/dav"
rm -rf "$W"; mkdir -p "$W" "$L" "$F/pulled/$PROG" "$F/logs/$PROG"
name="kpg-$TAG"
EV=$D/out/timing/$TAG.jsonl; mkdir -p "$D/out/timing"; rm -f "$EV"
{
  part header
  echo "### $(ts) dav $TAG flow=$FLOW opened=$OPENED arriving=$ARRIVING $* ($(adb shell dumpsys package $PKG | grep -m1 versionName | tr -d ' \r'))"
  part force-stop
  adb shell am force-stop $PKG
  part pm-clear
  adb shell pm clear $PKG
  part wake
  adb shell input keyevent KEYCODE_WAKEUP; adb shell wm dismiss-keyguard
  part dav-start
  sh "$P/dav.sh" start
  part dav-put
  rm -f "$D"/server/root/*
  sh "$P/dav.sh" put "$name.kdbx" "$F/bases/$OPENED.kdbx"
  [ "$ARRIVING" != - ] && echo "arriving sha256 $(sha256sum "$F/bases/$ARRIVING.kdbx" | cut -d' ' -f1)"
  part setprefs
  PREFS=A; for a in "$@"; do case "$a" in PREFS=*) PREFS=${a#PREFS=} ;; esac; done
  sh "$P/setprefs.sh" "$PREFS"
  part flow
  python3 "$(dirname "$0")/ktime.py" "$P" "$EV" run "$P/flows/$FLOW" NAME="$name" SNAME="$name.kdbx" PKG="$PKG" SRCDIR="$F/bases" \
    SRC="$F/bases/$ARRIVING.kdbx" ENTRY=phone-entry SANSWER=merge ANSWER=merge PW=dummy-password-for-a-throwaway-file W="$W" P="$P" "$@"
  rc=$?
  part sleep-2
  sleep 2
  part dav-stat
  sh "$P/dav.sh" start
  sh "$P/dav.sh" stat "$name.kdbx" end
  cp "$D/server/root/$name.kdbx" "$W/server.kdbx"
  part pull-cache
  sh "$P/pull-cache.sh" "$W" cache
  part force-stop-end
  adb shell am force-stop $PKG
  part end
  echo "### flow rc=$rc $(ts)"
} > "$L/$TAG.log" 2>&1
cp "$L/$TAG.log" "$F/logs/$PROG/$TAG.log"
rc=$(sed -n 's/^### flow rc=\([0-9]*\).*/\1/p' "$L/$TAG.log")
fails=$(grep -c FAILED "$L/$TAG.log")
if [ "$rc" = 0 ] && [ "$fails" = 0 ]; then
  cp "$W/server.kdbx" "$F/pulled/$PROG/$TAG.kdbx"
  [ -f "$W/cache.kdbx" ] && cp "$W/cache.kdbx" "$F/pulled/$PROG/$TAG-cache.kdbx"
  line="$PROG $TAG $OPENED"; [ "$ARRIVING" != - ] && line="$line $ARRIVING"
  { grep -v "^$PROG $TAG " "$F/pulled/manifest.txt" 2>/dev/null; echo "$line"; } > "$F/pulled/manifest.tmp"
  mv "$F/pulled/manifest.tmp" "$F/pulled/manifest.txt"
fi
echo "$(ts) dav $TAG: rc=$rc, $fails failures, $(ls "$W" | tr '\n' ' ')"
