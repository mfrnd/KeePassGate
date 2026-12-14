# cspell:ignore urandom RDONLY preadv pagemap kpageflags vmstat meminfo gmtime minflt majflt
# cspell:ignore pswpin pswpout pgmajfault pgmigrate kswapd pgscan pgsteal allocstall workingset
# cspell:ignore swpin swpout pgfree pgalloc shmem swapcache swapbacked kflags selfstat pread
# cspell:ignore dpsi dfaults getpid
"""What makes the canary's zeros slow, watched from inside WSL beside the harness's watch
(RUN.md 5.7).

    python3 canaries.py <out dir> [minutes] [young seconds]

As root inside WSL, so that /proc/self/pagemap gives the frames and /proc/kpageflags their flags.
Canaries of 4 MB each, in this process, looked at every 2 s, each read through /proc/self/mem in
1 MB pieces as warm.Canary reads (but zd):

    z, rnd   zeros and random bytes, shared mappings, as warm.Canary's two halves
    z2, r2   the same again, read as a pair the other way round, random bytes first
    zp       zeros, a private mapping
    zd       zeros, a shared mapping, read a byte a page by the interpreter
    zw       zeros, read and then written with zeros at every look
    ff       0xFF bytes
    same     one 4 KB page of random bytes over and over
    y*       a young set of zeros, 0xFF, the same page and random bytes, made again every
             [young seconds] (300); its age is on the line
    f        a fresh mapping every look: written with zeros, read, let go

A look reads the pairs first, z and rnd and then r2 and z2 in even looks, r2 and z2 and then z
and rnd in odd looks, so that whatever slows the look's first read can be told from what slows
zeros alone; then the rest. Each look writes one line to <out>/looks.txt: the moment, the order's
parity, each canary's milliseconds (the first read's 1 MB pieces as well, zw's read and write,
f's write and read), the canary's frames that moved since the look before and its pages not
present or swapped, the young set's age, this process's minor and major faults, the longest
oversleep of a thread that sleeps 5 ms at a time since the look before and its moment, and the
changes of the kernel's counters of reclaim, swap, migration, compaction and huge pages, of the
memory pressure's stall time and of the free memory and the page cache. A look whose z reads
slower than 10 ms and 8 times slower than rnd is a mark, by warm.Watch's test; a look whose
r2 reads so against z2 is the mirror image (`MIRROR`); a look with any read over 10 ms is `SLOW`;
each written with its frames' flags to <out>/marks.txt.
"""
import ctypes
import mmap
import os
import struct
import sys
import threading
import time

SIZE = 4 << 20
PAGE = 4096
CHUNK = 1 << 20
PASSED, RATIO = 10, 8
VM = ('pswpin', 'pswpout', 'pgmajfault', 'pgmigrate_success', 'pgmigrate_fail', 'compact_stall',
      'compact_success', 'compact_daemon_wake', 'compact_isolated', 'compact_migrate_scanned',
      'pgscan_kswapd', 'pgscan_direct', 'pgsteal_kswapd', 'pgsteal_direct', 'allocstall_normal',
      'allocstall_movable', 'workingset_refault_anon', 'workingset_refault_file', 'thp_fault_alloc',
      'thp_collapse_alloc', 'thp_split_page', 'thp_underused_split_page', 'thp_deferred_split_page',
      'drop_pagecache', 'swpin_zero', 'swpout_zero', 'pgfree', 'pgalloc_normal')
MEM = ('MemFree', 'Cached', 'AnonPages', 'Shmem', 'SwapFree', 'Dirty')
# /proc/kpageflags bits (Documentation/admin-guide/mm/pagemap.rst).
FLAGS = {'lru': 5, 'active': 6, 'anon': 12, 'swapcache': 13, 'swapbacked': 14, 'ksm': 21, 'thp': 22,
         'zero': 24, 'idle': 25}


def mapping(data, private=False):
    m = (mmap.mmap(-1, SIZE, flags=mmap.MAP_PRIVATE | mmap.MAP_ANONYMOUS) if private
         else mmap.mmap(-1, SIZE))
    m.write(data)
    return m


def address(m):
    return ctypes.addressof(ctypes.c_char.from_buffer(m))


def contents():
    page = os.urandom(PAGE)
    return {'z': bytes(SIZE), 'ff': b'\xff' * SIZE, 'same': page * (SIZE // PAGE), 'rnd': os.urandom(SIZE)}


class Gaps:
    """A thread that sleeps 5 ms at a time and keeps its longest oversleep and when it was."""

    def __init__(self):
        self.lock = threading.Lock()
        self.most, self.at = 0.0, 0.0
        threading.Thread(target=self.run, daemon=True).start()

    def run(self):
        while True:
            t = time.perf_counter()
            time.sleep(0.005)
            over = (time.perf_counter() - t - 0.005) * 1000
            if over > self.most:
                with self.lock:
                    self.most, self.at = over, time.time()

    def take(self):
        with self.lock:
            most, at = self.most, self.at
            self.most, self.at = 0.0, 0.0
        return most, at


class Watch:
    def __init__(self, out, young):
        self.out = out
        self.young_every = young
        self.mem = os.open('/proc/self/mem', os.O_RDONLY)
        self.pagemap = os.open('/proc/self/pagemap', os.O_RDONLY)
        try:
            self.kflags = os.open('/proc/kpageflags', os.O_RDONLY)
        except OSError:
            self.kflags = None
        self.buf = bytearray(CHUNK)
        made = contents()
        r2 = os.urandom(SIZE)
        self.old = {'z': mapping(made['z']), 'rnd': mapping(made['rnd']), 'z2': mapping(made['z']),
                    'r2': mapping(r2), 'zp': mapping(made['z'], True), 'zd': mapping(made['z']),
                    'zw': mapping(made['z']), 'ff': mapping(made['ff']), 'same': mapping(made['same'])}
        self.young = {}
        self.young_at = 0
        self.frames = {}
        self.vm = self.vmstat()
        self.psi = self.pressure()
        self.faults = self.selfstat()
        self.prev = None
        self.n = 0
        self.gaps = Gaps()

    def make_young(self):
        made = contents()
        for m in self.young.values():
            m.close()
        self.young = {'y' + k: mapping(v) for k, v in made.items()}
        self.young_at = time.time()

    def read(self, m, pieces=None):
        at = address(m)
        t = time.perf_counter()
        for off in range(at, at + SIZE, CHUNK):
            os.preadv(self.mem, [self.buf], off)
            if pieces is not None:
                now = time.perf_counter()
                pieces.append((now - t) * 1000)
                t = now
        return sum(pieces) if pieces is not None else (time.perf_counter() - t) * 1000

    def direct(self, m):
        view = memoryview(m)
        t = time.perf_counter()
        total = 0
        for off in range(0, SIZE, PAGE):
            total += view[off]
        took = (time.perf_counter() - t) * 1000
        view.release()
        return took

    @staticmethod
    def write(m, data):
        t = time.perf_counter()
        m.seek(0)
        m.write(data)
        return (time.perf_counter() - t) * 1000

    def entries(self, m):
        raw = os.pread(self.pagemap, 8 * (SIZE // PAGE), address(m) // PAGE * 8)
        return struct.unpack(f'<{SIZE // PAGE}Q', raw)

    def frames_of(self, name, m):
        """Pages whose frame moved since the look before, pages not present, pages swapped."""
        e = self.entries(m)
        pfn = [x & ((1 << 55) - 1) if x >> 63 else -1 for x in e]
        absent = sum(1 for x in e if not x >> 63)
        swapped = sum(1 for x in e if (x >> 62) & 1)
        before = self.frames.get(name)
        moved = sum(1 for a, b in zip(before, pfn) if a != b) if before and len(before) == len(pfn) else 0
        self.frames[name] = pfn
        return moved, absent, swapped

    def flags_of(self, m):
        if self.kflags is None:
            return {}
        count = dict.fromkeys(FLAGS, 0)
        for x in self.entries(m):
            if not x >> 63:
                continue
            try:
                f, = struct.unpack('<Q', os.pread(self.kflags, 8, (x & ((1 << 55) - 1)) * 8))
            except OSError:
                continue
            for k, bit in FLAGS.items():
                count[k] += (f >> bit) & 1
        return count

    @staticmethod
    def vmstat():
        out = {}
        with open('/proc/vmstat') as f:
            for ln in f:
                k, v = ln.split()
                out[k] = int(v)
        return out

    @staticmethod
    def meminfo():
        out = {}
        with open('/proc/meminfo') as f:
            for ln in f:
                k, v = ln.split(':')
                out[k] = int(v.split()[0]) // 1024
        return out

    @staticmethod
    def pressure():
        with open('/proc/pressure/memory') as f:
            return [int(ln.rsplit('total=', 1)[1]) for ln in f]

    @staticmethod
    def selfstat():
        with open('/proc/self/stat') as f:
            w = f.read().rsplit(')', 1)[1].split()
        return int(w[7]), int(w[9])

    def look(self):
        now = time.time()
        if now - self.young_at >= self.young_every:
            self.make_young()
        self.n += 1
        odd = self.n % 2
        pairs = (('r2', 'z2'), ('z', 'rnd')) if odd else (('z', 'rnd'), ('r2', 'z2'))
        ms, first = {}, []
        for pair in pairs:
            for k in pair:
                ms[k] = self.read(self.old[k], first if not ms else None)
        for k in ('zp', 'ff', 'same', 'zw'):
            ms[k] = self.read(self.old[k])
        ms['zd'] = self.direct(self.old['zd'])
        ms['zw-w'] = self.write(self.old['zw'], bytes(SIZE))
        for k, m in self.young.items():
            ms[k] = self.read(m)
        fresh = mmap.mmap(-1, SIZE)
        ms['f-w'] = self.write(fresh, bytes(SIZE))
        ms['f'] = self.read(fresh)
        fresh.close()
        gap, gap_at = self.gaps.take()
        frames = {k: self.frames_of(k, m) for k, m in list(self.old.items()) + list(self.young.items())}
        vm = self.vmstat()
        dvm = {k: vm.get(k, 0) - self.vm.get(k, 0) for k in VM}
        self.vm = vm
        psi = self.pressure()
        dpsi = [b - a for a, b in zip(self.psi, psi)]
        self.psi = psi
        faults = self.selfstat()
        dfaults = (faults[0] - self.faults[0], faults[1] - self.faults[1])
        self.faults = faults
        mem = self.meminfo()
        stamp = time.strftime('%H:%M:%S', time.gmtime(now)) + f'.{int(now * 1000) % 1000:03d}'
        gap_stamp = (time.strftime('%H:%M:%S', time.gmtime(gap_at)) + f'.{int(gap_at * 1000) % 1000:03d}'
                     if gap_at else '-')
        line = (stamp + (' odd ' if odd else ' even ') + ' '.join(f'{k}={v:.1f}' for k, v in ms.items())
                + ' first=' + '/'.join(f'{p:.1f}' for p in first)
                + f' age={now - self.young_at:.0f}'
                + ' moved=' + ','.join(f'{k}:{v[0]}' for k, v in frames.items() if v[0])
                + ' absent=' + ','.join(f'{k}:{v[1]}/{v[2]}' for k, v in frames.items() if v[1] or v[2])
                + f' flt={dfaults[0]}/{dfaults[1]} gap={gap:.1f}@{gap_stamp}'
                + f' psi={dpsi[0]}/{dpsi[1] if len(dpsi) > 1 else 0}'
                + ' vm=' + ','.join(f'{k}:{v}' for k, v in dvm.items() if v)
                + ' ' + ' '.join(f'{k}={mem.get(k, -1)}' for k in MEM))
        with open(os.path.join(self.out, 'looks.txt'), 'a') as f:
            f.write(line + '\n')
        mark = ms['z'] > PASSED and ms['z'] > RATIO * ms['rnd']
        mirror = ms['r2'] > PASSED and ms['r2'] > RATIO * ms['z2']
        slow = [k for k, v in ms.items() if v > PASSED]
        if mark or mirror or slow:
            flags = {k: self.flags_of(m) for k, m in list(self.old.items()) + list(self.young.items())}
            kind = 'MARK' if mark else 'MIRROR' if mirror else 'SLOW'
            with open(os.path.join(self.out, 'marks.txt'), 'a') as f:
                f.write(f'{kind} {line}\n')
                f.write('  flags ' + ' '.join(f'{k}:' + ','.join(f'{a}={b}' for a, b in v.items() if b)
                                             for k, v in flags.items()) + '\n')
                if self.prev:
                    f.write('  before ' + self.prev + '\n')
        self.prev = line


def main(argv):
    out = argv[0]
    minutes = float(argv[1]) if len(argv) > 1 else 240
    young = float(argv[2]) if len(argv) > 2 else 300
    os.makedirs(out, exist_ok=True)
    w = Watch(out, young)
    with open(os.path.join(out, 'marks.txt'), 'a') as f:
        f.write(f'# canaries.py from {time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}, pid {os.getpid()}, '
                f'kpageflags {"read" if w.kflags is not None else "not readable"}\n')
    end = time.monotonic() + minutes * 60
    while time.monotonic() < end:
        w.look()
        time.sleep(2)


if __name__ == '__main__':
    main(sys.argv[1:])
