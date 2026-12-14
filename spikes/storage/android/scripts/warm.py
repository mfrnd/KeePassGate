# cspell:ignore smaps RDONLY preadv pread qcow vmstate QIHH urandom
"""After Windows has taken WSL's zero-filled pages back, what a snapshot load would touch of them,
touched first by eight threads together (RUN.md 5.7).

Windows' page combining takes the pages that hold one byte value over and over, zeros above all,
out of every process's memory, WSL's among them, in a pass about every 15 minutes, and the first
touch of each such page afterwards waits on the host. A load touches about 1 GB of them, one page
at a time: in the emulator's own memory, where the blocks of the device state, zero-filled for the
most part, are restored into heap memory that held the blocks before, and in the page cache,
where the device state is read from. Eight threads bring pages back about four times as fast as
one.

`Watch` tells when a pass has come: a thread looks at a `Canary` every 2 s, 4 MB of zeros and 4 MB
of random bytes of this process, which a pass takes the zeros of and leaves the bytes of. Its marks
are where the zeros read slow against the bytes, whatever slowed them: a stall of the machine that
falls in the zeros' read, as while WSL gives memory back to Windows, is marked too (RUN.md 5.7).
`warm` reads the emulator's writable memory, every mapping of it that holds 1 MB or more, through
/proc/<pid>/mem, and what the page cache holds of the snapshot's device state in the qcow2 image
the emulator keeps it in (`vmstate`).

    python3 warm.py <emulator pid> [<image> <snapshot>]

As the emulator's parent (run.py), or as root: reading another process's memory is allowed to its
ancestors under Yama's ptrace scope 1. Prints the device state's spans in the image, and the
seconds and the megabytes read.
"""
import ctypes
import mmap
import os
import struct
import sys
import threading
import time

# An L1 or L2 entry's cluster offset, and an L2 entry's mark of a compressed cluster (qcow2).
OFFSET = 0x00FFFFFFFFFFFE00
COMPRESSED = 1 << 62
CHUNK = 1 << 20
THREADS = 8
# A mapping is read when it holds at least this much in memory, in kB.
RESIDENT = 1024


# A pass is marked where the canary's zeros read slower than PASSED ms and RATIO times slower than
# its random bytes: a machine merely busy, or swapping, slows both alike.
PASSED = 10
RATIO = 8


class Canary:
    """4 MB written with zeros and 4 MB of random bytes, which a pass leaves; `look` reads both
    again through /proc/self/mem, the kernel touching each page with the interpreter's lock let
    go, and answers the milliseconds each read took, the bytes' and then the zeros': under 1 each
    where no pass has come since the last look, and for the zeros tens or hundreds where one has.
    The bytes are read first, since the first read after the watch's sleep is slowed most often,
    whatever it holds, while the emulator runs (RUN.md 5.7)."""

    SIZE = 4 << 20

    def __init__(self):
        self.zeros = mmap.mmap(-1, self.SIZE)
        self.zeros.write(bytes(self.SIZE))
        self.bytes = mmap.mmap(-1, self.SIZE)
        self.bytes.write(os.urandom(self.SIZE))
        self.at = [ctypes.addressof(ctypes.c_char.from_buffer(m)) for m in (self.bytes, self.zeros)]
        self.buf = bytearray(CHUNK)

    def look(self):
        fd = os.open('/proc/self/mem', os.O_RDONLY)
        try:
            took = []
            for at in self.at:
                t = time.perf_counter()
                for off in range(at, at + self.SIZE, CHUNK):
                    os.preadv(fd, [self.buf], off)
                took.append((time.perf_counter() - t) * 1000)
            return took
        finally:
            os.close(fd)


class Watch:
    """The canary looked at every 2 s by a thread of its own, a mark made where its zeros turn
    slow (`PASSED`, `RATIO`) after a look where they were not; `since(t)` answers the marks after
    the moment t (time.time()), each as its moment and the zeros' milliseconds. A stall of the
    machine that falls in the zeros' read and not the bytes' is marked as well (RUN.md 5.7)."""

    def __init__(self, period=2):
        self.canary = Canary()
        self.period = period
        self.marks = []
        self.lock = threading.Lock()
        threading.Thread(target=self.run, daemon=True).start()

    def run(self):
        slow = False
        while True:
            other, zeros = self.canary.look()
            was, slow = slow, zeros > PASSED and zeros > RATIO * other
            if slow and not was:
                with self.lock:
                    self.marks.append((time.time(), zeros))
            time.sleep(self.period)

    def since(self, t):
        with self.lock:
            return [m for m in self.marks if m[0] >= t]


def resident(pid):
    """The emulator's writable mappings that hold 1 MB or more in memory: the guest's memory, the
    heap the device state's blocks are restored into, the renderer's shared memory."""
    out = []
    span = None
    with open(f'/proc/{pid}/smaps') as f:
        for ln in f:
            w = ln.split()
            if '-' in w[0] and len(w) >= 5:
                a, b = (int(x, 16) for x in w[0].split('-'))
                span = (a, b) if w[1].startswith('rw') else None
            elif w[0] == 'Rss:' and span and int(w[1]) >= RESIDENT:
                out.append(span)
    return out


def vmstate(path, name):
    """Where the device state of the snapshot named lies in the qcow2 image the emulator keeps it
    in (cache.img.qcow2): the image's spans of the clusters the snapshot's L1 and L2 tables map the
    state's offsets to, the state beginning at the first L1 entry past the disk, as QEMU's
    qcow2_vm_state_offset places it. None where the image has no such snapshot."""
    fd = os.open(path, os.O_RDONLY)
    try:
        head = os.pread(fd, 72, 0)
        if head[:4] != b'QFI\xfb':
            return None
        bits, = struct.unpack_from('>I', head, 20)
        size, = struct.unpack_from('>Q', head, 24)
        count, = struct.unpack_from('>I', head, 60)
        at, = struct.unpack_from('>Q', head, 64)
        cluster, l2_bits = 1 << bits, bits - 3
        for _ in range(count):
            entry = os.pread(fd, 40, at)
            l1_at, l1_size, id_size, name_size = struct.unpack_from('>QIHH', entry, 0)
            state, extra = struct.unpack_from('>II', entry, 32)
            more = os.pread(fd, extra, at + 40)
            if extra >= 8:
                state, = struct.unpack_from('>Q', more, 0)
            label = os.pread(fd, name_size, at + 40 + extra + id_size).decode(errors='replace')
            at = (at + 40 + extra + id_size + name_size + 7) & ~7
            if label != name:
                continue
            l1 = os.pread(fd, 8 * l1_size, l1_at)
            start = -(-size // (cluster << l2_bits)) << (bits + l2_bits)
            spans, l2_cache = [], {}
            for off in range(start, start + state, cluster):
                i, j = off >> (bits + l2_bits), (off >> bits) & ((1 << l2_bits) - 1)
                if i >= l1_size:
                    break
                l2_at = struct.unpack_from('>Q', l1, 8 * i)[0] & OFFSET
                if not l2_at:
                    continue
                if l2_at not in l2_cache:
                    l2_cache[l2_at] = os.pread(fd, cluster, l2_at)
                l2e = struct.unpack_from('>Q', l2_cache[l2_at], 8 * j)[0]
                host = l2e & OFFSET
                if host and not l2e & COMPRESSED:
                    if spans and spans[-1][1] == host:
                        spans[-1] = (spans[-1][0], host + cluster)
                    else:
                        spans.append((host, host + cluster))
            return spans
        return None
    finally:
        os.close(fd)


def touch(fd, spans, flags=0):
    """The spans read in 1 MB pieces by THREADS threads taking the pieces in turn, a piece that
    cannot be read passed over; the bytes read."""
    pieces = [(o, min(CHUNK, end - o)) for start, end in spans for o in range(start, end, CHUNK)]
    done = [0] * THREADS

    def work(k):
        buf = bytearray(CHUNK)
        for off, size in pieces[k::THREADS]:
            try:
                done[k] += os.preadv(fd, [memoryview(buf)[:size]], off, flags)
            except OSError:
                pass

    threads = [threading.Thread(target=work, args=(k,)) for k in range(THREADS)]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    return sum(done)


def warm(pid, image=None, snapshot=None):
    """The emulator's memory read through /proc/<pid>/mem, and, given the image and the snapshot,
    what the page cache holds of the snapshot's device state (RWF_NOWAIT: nothing is read from the
    disk); the seconds it took and the MB read."""
    t0 = time.monotonic()
    fd = os.open(f'/proc/{pid}/mem', os.O_RDONLY)
    try:
        total = touch(fd, resident(pid))
    finally:
        os.close(fd)
    spans = vmstate(image, snapshot) if image and snapshot and os.path.exists(image) else None
    if spans:
        fd = os.open(image, os.O_RDONLY)
        try:
            total += touch(fd, spans, os.RWF_NOWAIT)
        finally:
            os.close(fd)
    return time.monotonic() - t0, total >> 20


if __name__ == '__main__':
    if len(sys.argv) > 3:
        for start, end in vmstate(sys.argv[2], sys.argv[3]) or []:
            print(f'device state at {start} to {end}')
    took, mb = warm(int(sys.argv[1]), *sys.argv[2:4])
    print(f'warmed {mb} MB in {took:.1f} s')
