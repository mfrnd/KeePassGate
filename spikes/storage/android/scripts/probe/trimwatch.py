# cspell:ignore trimwatch RDONLY preadv gmtime
"""When the host takes back WSL's zero-filled pages, and how fast they come back to one thread and
to eight: 16 MB of this process's memory written with zeros and read again every 2 s, a page at a
time, each read timed. A read of more than 20 ms (a read of pages the host has taken back; 0.1 ms
otherwise) marks its moment in the flag file named, which a probe beside it waits on. 15 s later,
the host's pass being over, two more stretches of 128 MB written with zeros at the start are read
through /proc/self/mem, the first by one thread and the second by eight, as warm.py reads, each
timed, and both written with zeros again. Printed for each mark: its moment, the canary's read and
the two stretches' reads.

    python3 trimwatch.py <flag file> [minutes]
"""
import ctypes
import mmap
import os
import sys
import threading
import time

SIZE = 16 << 20
SPAN = 128 << 20
PAGE = 4096
CHUNK = 1 << 20


def zeros(size):
    m = mmap.mmap(-1, size)
    m.write(bytes(size))
    return m


def address(m):
    """Where a mapping of this process starts, from a pointer to its first byte."""
    return ctypes.addressof(ctypes.c_char.from_buffer(m))


def read(start, size, threads):
    """The stretch read through /proc/self/mem in 1 MB pieces by the threads named; seconds."""
    fd = os.open('/proc/self/mem', os.O_RDONLY)
    pieces = list(range(start, start + size, CHUNK))

    def work(k):
        buf = bytearray(CHUNK)
        for off in pieces[k::threads]:
            os.preadv(fd, [buf], off)

    t = time.perf_counter()
    ts = [threading.Thread(target=work, args=(k,)) for k in range(threads)]
    for x in ts:
        x.start()
    for x in ts:
        x.join()
    os.close(fd)
    return time.perf_counter() - t


def main(argv):
    flag = argv[0]
    minutes = float(argv[1]) if len(argv) > 1 else 240
    canary = zeros(SIZE)
    one, eight = zeros(SPAN), zeros(SPAN)
    where = (address(one), address(eight))
    view = memoryview(canary)
    end = time.monotonic() + minutes * 60
    while time.monotonic() < end:
        t = time.perf_counter()
        total = 0
        for off in range(0, SIZE, PAGE):
            total += view[off]
        took = (time.perf_counter() - t) * 1000
        if took > 20:
            stamp = time.strftime('%Y-%m-%dT%H:%M:%SZ', time.gmtime())
            with open(flag, 'w') as f:
                f.write(stamp + '\n')
            time.sleep(15)
            a = read(where[0], SPAN, 1)
            b = read(where[1], SPAN, 8)
            print(f'{stamp} 16 MB of zeros read in {took:.0f} ms; 15 s later 128 MB of zeros read by one '
                  f'thread in {a:.2f} s ({128 / a:.0f} MB/s), 128 MB by eight in {b:.2f} s ({128 / b:.0f} MB/s)',
                  flush=True)
            for m in (one, eight):
                m.seek(0)
                m.write(bytes(SPAN))
        time.sleep(2)


if __name__ == '__main__':
    main(sys.argv[1:])
