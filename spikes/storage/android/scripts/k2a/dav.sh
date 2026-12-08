#!/bin/sh
# This run's WebDAV server (davserve.py), which the emulator reaches as http://10.0.2.2:8080/,
# serving $D/server/root with an invented user and password, its log in out/dav.log.
#   sh dav.sh start | stop | status | put <served name> <file> | stat <served name> <label>
. "$(dirname "$0")/env.sh"
ROOT="$D/server/root"; PID="$D/out/dav.pid"; DAVPW=<invented>
case "$1" in
  start)
    if [ -f "$PID" ] && kill -0 "$(cat "$PID")" 2>/dev/null; then echo "server already running ($(cat "$PID"))"; exit 0; fi
    mkdir -p "$ROOT"
    nohup python3 "$P/davserve.py" "$ROOT" 8080 kpg "$DAVPW" "$D/out/dav.log" >/dev/null 2>&1 &
    echo $! > "$PID"
    sleep 1
    echo "server started ($(cat "$PID")) $(curl -s -o /dev/null -w 'PROPFIND %{http_code}' -u "kpg:$DAVPW" -X PROPFIND -H 'Depth: 1' http://127.0.0.1:8080/)"
    ;;
  stop)
    [ -f "$PID" ] && kill "$(cat "$PID")" 2>/dev/null; rm -f "$PID"; sleep 1
    echo "server stopped $(curl -s -o /dev/null -w '%{http_code}' --max-time 2 http://127.0.0.1:8080/ 2>&1)"
    ;;
  status)
    [ -f "$PID" ] && kill -0 "$(cat "$PID")" 2>/dev/null && echo "running $(cat "$PID")" || echo "not running"
    ;;
  freeze)
    # The server's process stopped (SIGSTOP): the kernel still accepts a connection and a request
    # waits unanswered until thaw, as the earlier background runs held the program's request.
    kill -STOP "$(cat "$PID")" && echo "server frozen ($(cat "$PID")) $(ts)"
    ;;
  thaw)
    kill -CONT "$(cat "$PID")" && echo "server thawed ($(cat "$PID")) $(ts)"
    ;;
  mark)
    # The server log's length at the mark, for wait-put.sh.
    wc -l < "$D/out/dav.log" > "$D/out/slow-mark"; echo "marked $(cat "$D/out/slow-mark") $(ts)"
    ;;
  slow)
    # A PUT's body read 2 KiB every 0.1 s while on, so that a kill lands in the middle of it.
    if [ "$2" = on ]; then wc -l < "$D/out/dav.log" > "$D/out/slow-mark"; touch "$D/server/slow-put"; else rm -f "$D/server/slow-put"; fi
    echo "slow PUT $2 $(ts)"
    ;;
  put)
    F="$ROOT/$2"
    [ -f "$F" ] && echo "server $2 before: $(stat -c '%s bytes, mtime %y' "$F") sha256 $(sha256sum "$F" | cut -d' ' -f1)"
    cp "$3" "$F.tmp-put" && mv -f "$F.tmp-put" "$F"
    echo "server $2 after:  $(stat -c '%s bytes, mtime %y' "$F") sha256 $(sha256sum "$F" | cut -d' ' -f1) (from ${3##*/})"
    ;;
  stat)
    F="$ROOT/$2"
    echo "server $2 at $3: $(stat -c '%s bytes, mtime %y' "$F") sha256 $(sha256sum "$F" | cut -d' ' -f1)"
    ;;
esac
