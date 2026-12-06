# cspell:ignore mfPD mfPDhang extmPD HNESTg HNESTe HNESTa kunzisoft klass
"""Holds the runs of KeePassDX's merge that may never end to the record by outcome class, not run
for run (RUN.md 18.10; inventory G11): which run of the main pair hangs is not reproducible, in the
record or in the source harness (RUN.md 18.7), so a fresh run is held to a recorded run of its own
class.

    uv run --no-project python -I -X utf8 compare_classes.py <fresh keepassdx part> <recorded keepassdx part>

Both are the KeePassDX measurement's record layout (`layout.py`). The rows and their runs are the
inventory's D16, D17, D19, D52 and D53. A run's class is read off its file: **ended** when the
program wrote it (its dump is not the dump of the file the run left it as: the opened base for
"Merge from ...", the arriving copy pushed over it on the external-change path), **never ended**
when it is that file still. Each fresh run is then held, by `compare_dumps.py`'s reading (every
dump and diff of the run, the arriving copy's among them), to the recorded run of the same tag when
that run is of its class, else to the first recorded run of its class in the row, else in a row of
the same pair and path (the main pair's "Merge from ..." is D16's and D17's alike); a class the
record shows for no run of the pair and path is named as such. For every run it prints what else
shows the class: the program's progress dialog in a listing, the process's CPU where a sample was
taken, and the wait for the write.

Prints a line per run, the counts per row and class, fresh and recorded, and exits 0 when every
fresh run agrees with its reference.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import compare_dumps as cd

ROWS = {'D16': ['mfPD-r1', 'mfPD-r2', 'mfPD-r4'], 'D17': ['mfPDhang-r1', 'mfPDhang-r2'],
        'D19': ['extmPD-r2', 'extmPD-r3'], 'D52': ['mfHNESTg-r1', 'mfHNESTg-r2'], 'D53': ['mfHNESTe-r1', 'mfHNESTe-r2']}
# (opened, arriving) of each operation; the pair and path a class may be borrowed across.
PAIRS = {'mfPD': ('PHONE', 'DESK', 'mf-PD'), 'mfPDhang': ('PHONE', 'DESK', 'mf-PD'), 'extmPD': ('PHONE', 'DESK', 'ext-PD'),
         'mfHNESTg': ('HNESTg', 'HNESTa', 'mf-HNESTg'), 'mfHNESTe': ('HNESTe', 'HNESTa', 'mf-HNESTe')}
PROGRESS = "text='Loading database…'"


def op(run):
    return re.sub(r'-r\d+$', '', run)


def lines(path):
    return [x for x in cd.read(path) if not x.startswith('# file ')]


def klass(root, run):
    """'ended' or 'never ended', from the run's file, or None when the run left no dump."""
    o = op(run)
    d = os.path.join(root, 'B', 'kpdx', run, f'kpdx-{o}.kdbx.dump.txt')
    if not os.path.exists(d):
        return None
    opened, arriving, _ = PAIRS[o]
    left = arriving if o.startswith('ext') else opened
    return 'never ended' if lines(d) == lines(os.path.join(root, 'base', left + '.kdbx.dump.txt')) else 'ended'


def signs(root, run):
    """What the step log shows of the class: the progress dialog, CPU samples, the waits."""
    p = os.path.join(root, 'logs', 'B', 'kpdx', run + '.log')
    if not os.path.exists(p):
        return 'no log'
    log = cd.read(p)
    cpu = [x.split()[-4] for x in log if x.rstrip().endswith('com.kunzisoft.keepass.libre') and re.search(r'\s[RSD]\s', x)]
    waits = [re.sub(r'^\[[^]]+\]\s+', '', x) for x in log if re.search(r'\]\s+(waitchange|watch): ', x)]
    return (f'progress dialog {"listed" if any(PROGRESS in x for x in log) else "not listed"}; '
            f'CPU {"/".join(cpu) or "not sampled"} %; ' + ('; '.join(w.split(' sha256')[0] for w in waits) or 'no wait'))


def main(argv):
    fresh, rec = (os.path.abspath(a) for a in argv[:2])
    fixed = cd.times_of(os.path.join(rec, 'base')) & cd.times_of(os.path.join(fresh, 'base'))
    mask = cd.Mask(fixed, False, cd.base_lines(os.path.join(fresh, 'base'), os.path.join(rec, 'base')))
    recorded = {r: klass(rec, r) for runs in ROWS.values() for r in runs}
    bad = n = 0
    counts = []
    for row, runs in ROWS.items():
        got = {}
        for run in runs:
            k = klass(fresh, run)
            if k is None:
                print(f'{row} {run}: no fresh run')
                continue
            got[k] = got.get(k, 0) + 1
            pair = PAIRS[op(run)][2]
            same_row = [r for r in runs if recorded[r] == k]
            same_pair = [r for rs in ROWS.values() for r in rs if PAIRS[op(r)][2] == pair and recorded[r] == k]
            ref = run if recorded[run] == k else (same_row or same_pair or [None])[0]
            n += 1
            if ref is None:
                bad += 1
                print(f'{row} {run}: {k}; NO RECORDED RUN of the pair and path {pair} {k}; {signs(fresh, run)}')
                continue
            tags = [(run, ref)] + ([(f'kpdx-{op(run)}', f'kpdx-{op(ref)}')] if op(run) != op(ref) else [])
            d = os.path.join(fresh, 'B', 'kpdx', run)
            results = [cd.compare(fresh, rec, os.path.relpath(os.path.join(d, f), fresh), tags, mask)
                       for f in sorted(os.listdir(d)) if cd.kind(f) in ('dump', 'diff')]
            ok = bool(results) and all(r[0] for r in results)
            bad += not ok
            print(f'{row} {run}: {k}, held to {ref} ({recorded[ref]}): {sum(r[0] for r in results)} of {len(results)} '
                  f'files the same; {signs(fresh, run)}')
            for r in results:
                if not r[0]:
                    print(f'   DIFFERS {r[1]}')
                    for x in r[2][:12]:
                        print('   ' + x)
        rc = {}
        for r in runs:
            rc[recorded[r]] = rc.get(recorded[r], 0) + 1
        counts.append(f'{row}: fresh ' + ', '.join(f'{v} {k}' for k, v in sorted(got.items())) +
                      '; recorded ' + ', '.join(f'{v} {k}' for k, v in sorted(rc.items())))
    print('\n'.join(counts))
    print(f'{n} runs, {n - bad} held to a recorded run of their class, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
