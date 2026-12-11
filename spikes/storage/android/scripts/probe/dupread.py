# cspell:ignore dupread urandom RDONLY bufs getrusage RUSAGE minflt preadv gmtime
"""Whether memory whose pages repeat one another becomes slow to touch while it sits, and when.

    python3 dupread.py <dir> [minutes] [period seconds]

Inside WSL, as the measuring user, beside a running emulator (which keeps WSL from taking the
page cache back while it is idle): three files of 32 MB in <dir>, each read whole every period
through the page cache, and three buffers of 32 MB in this process, each read and each written
whole every period. Of each three, one holds the same 4 KB page over and over (`same`), one
zeros (`zero`) and one pages of random bytes (`unique`). Printed: every period, the MB/s of each
of the nine touches, and how many pages the process faulted meanwhile.
"""
import mmap
import os
import resource
import sys
import time

SIZE = 32 << 20
PAGE = 4096


def contents():
    page = os.urandom(PAGE)
    return {'same': page * (SIZE // PAGE), 'zero': bytes(SIZE), 'unique': os.urandom(SIZE)}


def main(argv):
    where = argv[0]
    minutes = float(argv[1]) if len(argv) > 1 else 35
    period = float(argv[2]) if len(argv) > 2 else 30
    os.makedirs(where, exist_ok=True)
    made = contents()
    files = {}
    for name, data in made.items():
        path = os.path.join(where, f'dupread-{name}.bin')
        with open(path, 'wb') as f:
            f.write(data)
        files[name] = os.open(path, os.O_RDONLY)
    bufs = {}
    for name, data in made.items():
        m = mmap.mmap(-1, SIZE)
        m.write(data)
        bufs[name] = m
    sink = bytearray(1 << 20)
    names = list(made)
    print('utc      ' + ' '.join(f'file-{n:6}' for n in names) + ' '
          + ' '.join(f'read-{n:6}' for n in names) + ' ' + ' '.join(f'write-{n:5}' for n in names) + ' faults')
    end = time.monotonic() + minutes * 60
    while time.monotonic() < end:
        faults = resource.getrusage(resource.RUSAGE_SELF).ru_minflt
        rates = []
        for n in names:
            t = time.perf_counter()
            for off in range(0, SIZE, len(sink)):
                os.preadv(files[n], [sink], off)
            rates.append(32 / (time.perf_counter() - t))
        for n in names:
            t = time.perf_counter()
            view = memoryview(bufs[n])
            total = 0
            for off in range(0, SIZE, PAGE):
                total += view[off]
            rates.append(32 / (time.perf_counter() - t))
        for n in names:
            t = time.perf_counter()
            bufs[n].seek(0)
            bufs[n].write(made[n])
            rates.append(32 / (time.perf_counter() - t))
        faults = resource.getrusage(resource.RUSAGE_SELF).ru_minflt - faults
        print(time.strftime('%H:%M:%S', time.gmtime()) + ' ' + ' '.join(f'{r:11.0f}' for r in rates) + f' {faults:6}',
              flush=True)
        time.sleep(period)
    for n in names:
        os.close(files[n])
        os.remove(os.path.join(where, f'dupread-{n}.bin'))


if __name__ == '__main__':
    main(sys.argv[1:])
