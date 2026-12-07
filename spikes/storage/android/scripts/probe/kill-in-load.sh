#!/bin/sh
# cspell:ignore SIGSEGV SEGV
# kill-in-load.sh <out dir> <tag>: the restart probe of RUN.md 18.11. Run beside a run of run.py
# (as root, as the run is), it waits for the step log of <tag> under <out dir>/runs/kpdx/, written
# as the case begins and before its load, then 2 s, and ends the emulator by SIGSEGV, as the
# emulator ended by itself in a load (its crash handler's "no stack mapping", exit -11).
O=$1
T=$2
n=0
until [ -f "$O/runs/kpdx/$T.log" ] || [ $n -ge 900 ]; do sleep 1; n=$((n+1)); done
[ -f "$O/runs/kpdx/$T.log" ] || { echo "no log of $T in 900 s"; exit 1; }
sleep 2
P=$(pgrep -f 'qemu-system' | head -1)
echo "$(date -u +%FT%TZ) SIGSEGV to $P in the load of $T"
kill -SEGV "$P"
