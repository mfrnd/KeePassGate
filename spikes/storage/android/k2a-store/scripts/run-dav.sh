#!/bin/sh
# One Keepass2Android run over this run's WebDAV server, from cleared data: its data cleared, the
# preferences A of the earlier synchronize runs written (cleartext HTTP allowed, nothing else
# stored), the server's directory emptied and the opened base put there as kpg-<tag>.kdbx, the flow
# run (handed the arriving base as SRC), then the server's file and the program's cache pulled into
# work/dav/<tag>/, the server's file copied to the measurement's directory on the Windows side as
# pulled/k2a-dav/<tag>.kdbx with a line in pulled/manifest.txt when the flow ended without a
# failure. Every step is logged in out/dav/<tag>.log, copied as logs/k2a-dav/<tag>.log.
#   sh run-dav.sh <flow> <opened base> <arriving base or -> <tag> [VAR=value ...]
. "$(dirname "$0")/env.sh"
F=$D/files
FLOW=$1; OPENED=$2; ARRIVING=$3; TAG=$4; shift 4
PKG=keepass2android.keepass2android; PROG=k2a-dav
W="$D/work/dav/$TAG"; L="$D/out/dav"
rm -rf "$W"; mkdir -p "$W" "$L" "$F/pulled/$PROG" "$F/logs/$PROG"
name="kpg-$TAG"
{
  echo "### $(ts) dav $TAG flow=$FLOW opened=$OPENED arriving=$ARRIVING $* ($(adb shell dumpsys package $PKG | grep -m1 versionName | tr -d ' \r'))"
  adb shell am force-stop $PKG
  adb shell pm clear $PKG
  adb shell input keyevent KEYCODE_WAKEUP; adb shell wm dismiss-keyguard
  sh "$P/dav.sh" start
  rm -f "$D"/server/root/*
  sh "$P/dav.sh" put "$name.kdbx" "$F/bases/$OPENED.kdbx"
  [ "$ARRIVING" != - ] && echo "arriving sha256 $(sha256sum "$F/bases/$ARRIVING.kdbx" | cut -d' ' -f1)"
  PREFS=A; for a in "$@"; do case "$a" in PREFS=*) PREFS=${a#PREFS=} ;; esac; done
  sh "$P/setprefs.sh" "$PREFS"
  python3 "$P/k.py" run "$P/flows/$FLOW" NAME="$name" SNAME="$name.kdbx" PKG="$PKG" SRCDIR="$F/bases" \
    SRC="$F/bases/$ARRIVING.kdbx" ENTRY=phone-entry SANSWER=merge ANSWER=merge PW=dummy-password-for-a-throwaway-file W="$W" P="$P" "$@"
  rc=$?
  sleep 2
  sh "$P/dav.sh" start
  sh "$P/dav.sh" stat "$name.kdbx" end
  cp "$D/server/root/$name.kdbx" "$W/server.kdbx"
  sh "$P/pull-cache.sh" "$W" cache
  adb shell am force-stop $PKG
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
