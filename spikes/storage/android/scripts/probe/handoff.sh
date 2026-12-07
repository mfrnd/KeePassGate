#!/bin/sh
# handoff.c compiled and run, inside WSL as root (gcc comes from Ubuntu's archive if it is not
# installed): the primitives, then the eager RAM load's loop over 300,000 pages with 12, 4, 1 and
# no workers, and with 12 workers and the whole program held to one processor. The file read is
# the system image, which is large and in nobody's way.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/handoff.sh [user]
U=${1:-probe}
H=$(getent passwd "$U" | cut -d: -f6)
S=$(cd "$(dirname "$0")" && pwd)
export DEBIAN_FRONTEND=noninteractive
which gcc > /dev/null 2>&1 || { apt-get update -q > /dev/null 2>&1; apt-get install -y -q gcc libc6-dev > /dev/null 2>&1; }
B=$(mktemp -d)
gcc -O2 -pthread -o "$B/handoff" "$S/handoff.c" || exit 1
F=$(ls "$H"/android-sdk/system-images/*/*/*/system.img | head -1)
echo "$(nproc) processors, kernel $(uname -r)"
"$B/handoff" "$F" pingpong
for n in 12 4 1 0; do "$B/handoff" "$F" 300000 $n; done
echo "held to one processor:"
taskset -c 3 "$B/handoff" "$F" 300000 12
rm -rf "$B"
