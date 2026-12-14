# cspell:ignore kdbx
"""Lays the source harness's files of the first measurement's cells out as a run's work
directory, so that `layout.py --dump` and `console.sh` read them as they read an emulator run's
(RUN.md 5.4): step 8 of the first measurement and item 8 of the KeePassDX measurement are then
made over the source harness's files of Keepass2Android and KeePassDX, and over an emulator run's
KeePassDroid files, which no harness makes. The thirteen cells no emulator case makes (RUN.md 5.3:
Keepass2Android's four saves, two edits and move, KeePassDX's four saves, delete and move) are
read over the same files.

    uv run --no-project python -I -X utf8 source_work.py <work> [--kpd <run work>] [--k2a <release>]

Run `spikes\\storage\\probes\\source-harness\\calibrate.py k2a kpdx` first. `--k2a` lays out
Keepass2Android's cells alone, those of another release's harness, `calibrate.py --k2a <release>
k2a` (`work\\calibrate-<release>\\k2a\\`), for a record of that release (RUN.md 5.10). <work> is
written as `run.py` leaves a work directory: each cell `first-<run>` of those two sets has its
files in `work\\runs\\<program>\\<run>\\` and a step log `out\\runs\\<program>\\<run>.log` of one
line, naming the cell and the base it opened, which is all `layout.py` reads of a log. A KeePassDX
merge's run directory gets the arriving base as its `-src` file: the copy the emulator's case pushed
beside the target, which the program read and did not write. `--kpd` copies KeePassDroid's run
directories and step logs from an emulator run's work directory as they are. Every base a cell
opened is held to `run.ps1`'s in `work\\base\\`, against which `layout.py` reads the files back: its
dump the same but the first line, which the salts and IVs of each save of a base move, and the run
stops where one is not.
"""
import os
import re
import shutil
import sys
from datetime import UTC, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
ANDROID = os.path.dirname(HERE)
SOURCE = os.path.join(os.path.dirname(os.path.dirname(ANDROID)), 'storage', 'probes', 'source-harness')
sys.path.insert(0, SOURCE)
BASES = os.path.join(ANDROID, 'work', 'base')


def body(path):
    """A dump but its first line, which names the file and its hash: the salts and IVs of each save
    of a base move them, and nothing else."""
    with open(path, encoding='utf-8') as f:
        return [x for x in f.read().splitlines() if not x.startswith('# file ')]


def first_cells():
    """(program, cell) of every first measurement cell of the two sets."""
    import cells_android
    import cells_kpdx
    return [('k2a', c) for c in cells_android._k2a_first()] + [('kpdx', c) for c in cells_kpdx.cells()]


def main(argv):
    import common
    work = os.path.abspath(argv[0])
    kpd = os.path.abspath(argv[argv.index('--kpd') + 1]) if '--kpd' in argv else None
    release = argv[argv.index('--k2a') + 1] if '--k2a' in argv else '1.15-r6'
    calibrated = 'calibrate' + ('' if release == '1.15-r6' else '-' + release)
    shutil.rmtree(work, ignore_errors=True)
    now = datetime.now(UTC).strftime('%Y-%m-%dT%H:%M:%S.%f')[:-3] + 'Z'
    held = {}
    n = 0
    for prog, cell in first_cells():
        if '--k2a' in argv and prog != 'k2a':
            continue
        run = cell.name[len('first-'):]
        src = os.path.join(str(common.WORK), calibrated, prog, cell.name)
        files = sorted(f for f in os.listdir(src) if f.endswith('.kdbx')) if os.path.isdir(src) else []
        if not files:
            print(f'{prog} {run}: no file in {src}, not laid out')
            continue
        opened = next(re.search(r'\{base\}/(\S+)\.kdbx', x).group(1) for x in cell.script if x.startswith('open '))
        arriving = next((re.search(r'\{base\}/(\S+)\.kdbx', x).group(1) for x in cell.script if x.startswith('merge ')),
                        None)
        for b in filter(None, (opened, arriving)):
            if b not in held:
                mine, theirs = (os.path.join(d, b + '.kdbx.dump.txt') for d in (str(common.BASE), BASES))
                held[b] = os.path.exists(mine) and os.path.exists(theirs) and body(mine) == body(theirs)
                if not held[b]:
                    raise SystemExit(f'the base {b}: the source harness\'s dump is not that of run.ps1\'s '
                                     f'work\\base\\{b}.kdbx but its first line')
        d = os.path.join(work, 'work', 'runs', prog, run)
        os.makedirs(d)
        for f in files:
            shutil.copy(os.path.join(src, f), d)
        if prog == 'kpdx' and arriving:
            shutil.copy(os.path.join(BASES, arriving + '.kdbx'), os.path.join(d, f'kpdx-{run}-src.kdbx'))
        log = os.path.join(work, 'out', 'runs', prog, run + '.log')
        os.makedirs(os.path.dirname(log), exist_ok=True)
        with open(log, 'w', encoding='utf-8', newline='\n') as fh:
            fh.write(f'### {now} source harness cell {prog}/{cell.name} {prog} {run} opened={opened}'
                     + (f' arriving={arriving}' if arriving else '') + '\n'
                     + ''.join(f'  {x}\n' for x in cell.script) + f'### case rc=0 {now}\n')
        n += 1
        print(f'{prog} {run}: {len(files)} files of {cell.name}, opened {opened}' + (f', arriving {arriving}' if arriving else ''))
    if kpd:
        for top in ('work', 'out'):
            s = os.path.join(kpd, top, 'runs', 'kpd')
            if os.path.isdir(s):
                shutil.copytree(s, os.path.join(work, top, 'runs', 'kpd'))
        runs = sorted(os.listdir(os.path.join(work, 'work', 'runs', 'kpd'))) if os.path.isdir(
            os.path.join(work, 'work', 'runs', 'kpd')) else []
        print(f'kpd: {len(runs)} run directories of the emulator run {kpd}')
    print(f'{n} cells laid out; the bases held to run.ps1\'s: {", ".join(sorted(held))}')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
