#!/bin/sh
# cspell:ignore memmoments mmap
# The guest's memory moments apart from the emulator (RUN.md 5.7), as root inside WSL, beside
# canaries.sh, each step's start and end, with the free memory and the page cache in MB, into
# <log>: the page cache dropped (`drop`), the system image of 5.1, about 3 GB, read from the disk
# into it (`read`), memory compacted (`compact`), 3 GB of anonymous memory written and let go
# 20 s later (`anon`), and quiet between (`idle<seconds>`).
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/memmoments.sh <user> <log> <step>...
U=$1; LOG=$2; shift 2
H=$(getent passwd "$U" | cut -d: -f6)
IMG=$H/android-sdk/system-images/android-30/google_apis/x86_64/system.img
m() { echo "MOMENT $1 $(date -u +%H:%M:%S.%N | cut -c1-12) free=$(awk '/^MemFree/{print int($2/1024)}' /proc/meminfo) cached=$(awk '/^Cached/{print int($2/1024)}' /proc/meminfo)" >> "$LOG"; }
for s in "$@"; do
  case $s in
    drop) m drop-start; sync; echo 1 > /proc/sys/vm/drop_caches; m drop-end ;;
    read) m read-start; dd if="$IMG" of=/dev/null bs=1M 2>> "$LOG"; m read-end ;;
    compact) m compact-start; echo 1 > /proc/sys/vm/compact_memory; m compact-end ;;
    anon) m anon-start
          python3 -c "
import mmap, time
m = mmap.mmap(-1, 3 << 30, flags=mmap.MAP_PRIVATE | mmap.MAP_ANONYMOUS)
page = bytes(range(256)) * 16
for off in range(0, 3 << 30, 4096):
    m[off:off + 4096] = page
print('written', flush=True)
time.sleep(20)
m.close()" >> "$LOG" 2>&1
          m anon-end ;;
    idle*) m "idle-${s#idle}"; sleep "${s#idle}" ;;
  esac
done
m done
