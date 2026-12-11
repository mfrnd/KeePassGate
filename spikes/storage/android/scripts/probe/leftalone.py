# cspell:ignore leftalone urandom gmtime trimwatch bufs
"""Which pages a pass takes, among pages left alone: zeros only, or every page another page
repeats, as Windows' page combining would. Inside WSL, as the measuring user, beside trimwatch.py:
four buffers of 64 MB in this process, written once and then left alone, one of zeros, one of
0xFF bytes, one of the same 4 KB page of random bytes over and over and one of random bytes. When
trimwatch.py marks a pass in the flag file named, or [seconds] after the buffers were left alone
where no mark has come by then, 20 s later each buffer is touched and timed: its
first half read a page at a time and then written whole, its second half written whole without
being read. Then all are written again and left alone for the next pass.

    python3 leftalone.py <flag file> [rounds] [seconds]

Prints for each pass: its mark, and for each buffer the MB/s of the read, of the write after it
and of the write alone.
"""
import mmap
import os
import sys
import time

SIZE = 64 << 20
HALF = SIZE // 2
PAGE = 4096


def contents():
    page = os.urandom(PAGE)
    return {'zeros': bytes(SIZE), 'ff': b'\xff' * SIZE, 'same': page * (SIZE // PAGE),
            'unique': os.urandom(SIZE)}


def mtime(path):
    try:
        return os.stat(path).st_mtime
    except OSError:
        return 0


def main(argv):
    flag = argv[0]
    rounds = int(argv[1]) if len(argv) > 1 else 1
    most = float(argv[2]) if len(argv) > 2 else float('inf')
    made = contents()
    bufs = {}
    for name, data in made.items():
        m = mmap.mmap(-1, SIZE)
        m.write(data)
        bufs[name] = m
    print('mark                 ' + ' '.join(f'{n + " read":>12} {n + " w-after":>12} {n + " w-alone":>12}'
                                         for n in made), flush=True)
    for _ in range(rounds):
        left = time.time()
        while mtime(flag) <= left and time.time() - left < most:
            time.sleep(2)
        with open(flag) if mtime(flag) > left else open(os.devnull) as f:
            mark = f.read().strip() or time.strftime('%Y-%m-%dT%H:%M:%SZ no mark', time.gmtime())
        time.sleep(20)
        rates = []
        for name, m in bufs.items():
            view = memoryview(m)
            t = time.perf_counter()
            total = 0
            for off in range(0, HALF, PAGE):
                total += view[off]
            read = time.perf_counter() - t
            view.release()
            t = time.perf_counter()
            m.seek(0)
            m.write(made[name][:HALF])
            after = time.perf_counter() - t
            t = time.perf_counter()
            m.write(made[name][HALF:])
            alone = time.perf_counter() - t
            rates += [SIZE / 2 / 2**20 / read, SIZE / 2 / 2**20 / after, SIZE / 2 / 2**20 / alone]
        print(f'{mark} ' + ' '.join(f'{r:12.0f}' for r in rates), flush=True)
        for name, m in bufs.items():
            m.seek(0)
            m.write(made[name])


if __name__ == '__main__':
    main(sys.argv[1:])
