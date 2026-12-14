#!/bin/sh
# cspell:ignore memsettings hugepage khugepaged millisecs swappiness extfrag userfaultfd zcat zswap
# cspell:ignore ZSMALLOC DAMON kdamonds zram vmstat meminfo cmdline sysctls NUMA shmem kbytes
# cspell:ignore HYPERV VIRTIO HOTPLUG HOTREMOVE
# What the WSL guest has of each candidate for what slows the watch's zeros (RUN.md 5.7), read as
# root: the kernel and its command line, memory and swap, transparent huge pages, KSM, zswap, free
# page reporting, the vm sysctls, NUMA balancing, the kernel's configuration of each, the
# multi-generational LRU, DAMON, the cgroup's limits, the kernel's lines on the balloon, page
# reporting and memory, and the vm counters.
#   wsl.exe -d Ubuntu-24.04 -u root -- sh <home>/kpg-emulator/scripts/probe/memsettings.sh
s() { printf '%s: ' "$1"; cat "$1" 2> /dev/null | tr '\n' ' '; echo; }
T=/sys/kernel/mm/transparent_hugepage
echo "== kernel"; uname -r; cat /proc/cmdline; echo
echo "== memory"; head -25 /proc/meminfo; nproc
echo "== swap"; cat /proc/swaps
echo "== THP"
for f in $T/enabled $T/defrag $T/shmem_enabled $T/use_zero_page $T/khugepaged/defrag \
  $T/khugepaged/max_ptes_none $T/khugepaged/scan_sleep_millisecs $T/khugepaged/pages_to_scan \
  $T/khugepaged/full_scans $T/khugepaged/pages_collapsed $T/shrink_underused; do s "$f"; done
echo "== KSM"; for f in /sys/kernel/mm/ksm/*; do s "$f"; done
echo "== zswap"; for f in /sys/module/zswap/parameters/*; do s "$f"; done
echo "== page reporting"; for f in /sys/module/page_reporting/parameters/*; do s "$f"; done
echo "== vm sysctls"
for k in swappiness compaction_proactiveness extfrag_threshold watermark_scale_factor watermark_boost_factor \
  min_free_kbytes overcommit_memory zone_reclaim_mode compact_unevictable_allowed \
  vfs_cache_pressure dirty_ratio dirty_background_ratio unprivileged_userfaultfd; do s /proc/sys/vm/$k; done
s /proc/sys/kernel/numa_balancing
echo "== modules"; cut -d' ' -f1 /proc/modules 2> /dev/null | tr '\n' ' '; echo
echo "== config"
[ -r /proc/config.gz ] && zcat /proc/config.gz | grep -E '^(# )?CONFIG_(KSM|ZSWAP|ZRAM|PAGE_REPORTING|HYPERV_BALLOON|VIRTIO_BALLOON|TRANSPARENT_HUGEPAGE|COMPACTION|MIGRATION|NUMA_BALANCING|DAMON|LRU_GEN|MEMORY_HOTPLUG|MEMORY_HOTREMOVE|SWAP|ZSMALLOC|PAGE_IDLE|IDLE_PAGE|HYPERV)'
s /sys/kernel/mm/lru_gen/enabled; s /sys/kernel/mm/lru_gen/min_ttl_ms
echo "== damon"; ls /sys/kernel/mm/damon/admin/kdamonds 2>&1 | head
echo "== cgroups"; cat /proc/self/cgroup; s /sys/fs/cgroup/memory.max; s /sys/fs/cgroup/memory.swap.max
echo "== kernel lines"
dmesg 2> /dev/null | grep -i -E 'balloon|hot.?add|report|hv_|zswap|ksm|hugepage|memory|swap' | head -60
echo "== vmstat"; tr '\n' ' ' < /proc/vmstat; echo
