#!/bin/sh
# The WebDAV server of the synchronize measurement (RUN.md 12 and 14), for the fast harness: rclone
# v1.68.2, fetched by the family's own server/fetch-rclone.sh and held there to the published
# SHA256SUMS and to the root android.sha256, run with the flags the family's server.sh gave it and
# reached by the emulator as http://10.0.2.2:8080/. It serves the same directory as dav.sh,
# $W/server/root, with the user kpg and the run's WebDAV password ($KPG_DAV_PASSWORD), and logs
# every request to out/rclone.log, which the fast steps read as they read davserve.py's log.
#   sh rclone.sh start | stop | status | freeze | thaw | version
# stage.ps1 puts fetch-rclone.sh where it finds the root android.sha256 by its own relative path:
#   sh ~/kpg-fast/rclone/spikes/storage/android/server/fetch-rclone.sh
# cspell:ignore rclone
. "$(dirname "$0")/env.sh"
R="$W/rclone/spikes/storage/android/server/rclone-dl/rclone"
ROOT="$W/server/root"; PID="$W/out/rclone.pid"; LOG="$W/out/rclone.log"
case "$1" in
  start)
    if [ -f "$PID" ] && kill -0 "$(cat "$PID")" 2>/dev/null; then echo "server already running ($(cat "$PID"))"; exit 0; fi
    [ -x "$R" ] || { echo "no rclone at $R: run fetch-rclone.sh first"; exit 1; }
    mkdir -p "$ROOT"
    nohup "$R" serve webdav "$ROOT" --addr 0.0.0.0:8080 --user kpg --pass "$KPG_DAV_PASSWORD" \
      --dir-cache-time 0s --poll-interval 0 --log-file "$LOG" -v >/dev/null 2>&1 &
    echo $! > "$PID"
    sleep 2
    echo "server started ($(cat "$PID")) $(curl -s -o /dev/null -w 'PROPFIND %{http_code}' -u "kpg:$KPG_DAV_PASSWORD" -X PROPFIND -H 'Depth: 1' http://127.0.0.1:8080/)"
    ;;
  stop)
    [ -f "$PID" ] && kill "$(cat "$PID")" 2>/dev/null; rm -f "$PID"; sleep 1
    echo "server stopped $(curl -s -o /dev/null -w '%{http_code}' --max-time 2 http://127.0.0.1:8080/ 2>&1)"
    ;;
  status)
    [ -f "$PID" ] && kill -0 "$(cat "$PID")" 2>/dev/null && echo "running $(cat "$PID")" || echo "not running"
    ;;
  freeze)
    # The process stopped (SIGSTOP): the kernel still accepts a connection, and a request waits
    # unanswered until thaw, as dav.sh does with davserve.py.
    kill -STOP "$(cat "$PID")" && echo "server frozen ($(cat "$PID")) $(ts)"
    ;;
  thaw)
    kill -CONT "$(cat "$PID")" && echo "server thawed ($(cat "$PID")) $(ts)"
    ;;
  version)
    "$R" version | head -1
    sha256sum "$R" "$(dirname "$R")/rclone-v1.68.2-linux-amd64.zip" | sed "s|$(dirname "$R")/||"
    ;;
esac
