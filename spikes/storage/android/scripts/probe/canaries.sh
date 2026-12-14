#!/bin/sh
# cspell:ignore passwatch
# The watches inside WSL for <minutes> (RUN.md 5.7), as root: canaries.py, and the harness's own
# watch run alone as the measuring user (passwatch.py over the staged warm.py); their outputs in
# <out>. One wsl.exe invocation for the whole of it, which keeps WSL up meanwhile.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/canaries.sh <user> <out> [minutes]
U=$1; OUT=$2; MIN=${3:-240}
S=$(cd "$(dirname "$0")/.." && pwd)
mkdir -p "$OUT"; chown "$U" "$OUT"
su "$U" -s /bin/sh -c "python3 $S/probe/passwatch.py $S $MIN > $OUT/passwatch.txt 2>&1" &
C=$!
python3 "$S/probe/canaries.py" "$OUT" "$MIN" 300 > "$OUT/canaries.err" 2>&1
kill "$C" 2> /dev/null
pkill -f "$S/probe/passwatch.py" 2> /dev/null
chown -R "$U" "$OUT"
echo "watch ended $(date -u +%H:%M:%S)"
