# cspell:ignore mfPD mfPDhang extmPD HNESTg HNESTe HNESTa kunzisoft klass
"""Holds the runs of KeePassDX's merge that may never end to the record by outcome class, not run
for run (RUN.md 18.10; inventory G11): which run of the main pair hangs is not reproducible, in the
record or in the source harness (RUN.md 18.7), so a fresh run is held to a recorded run of its own
class, and its class is held by its signs as well as by its file (RUN.md 18.13).

    uv run --no-project python -I -X utf8 compare_classes.py <fresh keepassdx part> <recorded keepassdx part>

Both are the KeePassDX measurement's record layout (`layout.py`). The rows and their runs are the
inventory's D16, D17, D19, D52 and D53. A run's class is read off its file: **ended** when the
program wrote it (its dump is not the dump of the file the run left it as: the opened base for
"Merge from ...", the arriving copy pushed over it on the external-change path), **never ended**
when it is that file still. Each fresh run is then held, by `compare_dumps.py`'s reading (every
dump and diff of the run, the arriving copy's among them), to the recorded run of the same tag when
that run is of its class, else to the first recorded run of its class in the row, else in a row of
the same pair and path (the main pair's "Merge from ..." is D16's and D17's alike); a class the
record shows for no run of the pair and path is named as such.

And each run must show its class in its step log, from the first wait for the write on (the
watched flow's `waitchange` or `watch`, the hang flow's samples):

- **never ended**: the file unchanged at the last look (the watch's `UNCHANGED after 150 s, the
  bound`, the hang flow's `sha256sum` at its end the pushed file's, or an older flow's
  `UNCHANGED after 90 s`); KeePassDX's progress dialog, "Loading database…", in every listing
  taken; and KeePassDX's CPU in every sample above 50 %, where the record's busy samples read 92 to
  191 % and KeePassDX with nothing to do read 10 % (`scripts\\probe\\h3.py`, RUN.md 18.10);
- **ended**: the file written (`changed after ... stable`, or the hang flow's `sha256sum` other than
  the pushed file's) where the flow waited for the write, and the progress dialog in no listing.

A fresh run of these rows is watched to the bound of 150 s or runs the hang flow, so its log must
hold those signs: for a run that never ended, the samples at 15, 60 and 150 s, each with the
progress dialog and the CPU above the threshold, and the unchanged file at the bound; for a run that
ended, the write. Held to itself, the record's own runs are read by the signs their flows took. A
run whose signs do not show its class fails, whatever its file.

Prints a line per run, the counts per row and class, fresh and recorded, and exits 0 when every
fresh run agrees with its reference and shows its class.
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
# KeePassDX busy: the record's samples of a merge that never ended read 92 to 191 %, KeePassDX with
# nothing to do 10 % (RUN.md 18.10).
BUSY = 50.0
STEP = re.compile(r'^\[[^]]+\] (?:\S+\.flow:\d+ )?(\S+)(.*)$')
SAMPLE = re.compile(r'^\[[^]]+\]   watch (\d+) s: the screen in front|^\[[^]]+\] \S+\.flow:\d+ log (\d+) s after OK$')
CPU = re.compile(r'^(?:\[[^]]+\]   \| )?\s*\d+\s+\S+\s+([\d.]+)\s+[RSD]\s+\S+\s+com\.kunzisoft\.keepass\.libre\s*$')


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
    """What the step log shows of the class, from its first wait for the write on: the listings
    (whether each holds the progress dialog), the samples at 15, 60 and 150 s, KeePassDX's CPU in
    each process sample, whether the file was found unchanged at the last look or written, and
    whether the run was watched to a bound (the bounded watch or the hang flow)."""
    p = os.path.join(root, 'logs', 'B', 'kpdx', run + '.log')
    if not os.path.exists(p):
        return None
    log = cd.read(p)
    s = {'listings': [], 'samples': {}, 'cpu': [], 'unchanged': None, 'written': None, 'bound': False}
    target = next((x.split()[-1] for x in log if x.startswith('target sha256 ')), None)
    start = next((i for i, x in enumerate(log) if re.search(r'\.flow:\d+ (waitchange|watch) ', x) or SAMPLE.match(x)
                  or re.search(r'\]   (waitchange|watch): ', x)), None)
    if start is None:
        return s
    listing = sample = None
    for i, x in enumerate(log[start:], start):
        m = SAMPLE.match(x)
        if m:
            sample = int(m.group(1) or m.group(2))
            s['samples'].setdefault(sample, {'progress': False, 'cpu': []})
            s['bound'] = True
            if m.group(1):
                # The watch's sample lists the screen at once, with no `list` step.
                listing = len(s['listings'])
                s['listings'].append(False)
            continue
        m = STEP.match(x)
        if m and not x.split('] ', 1)[1].startswith(' '):
            # A step: a listing begins at `list`; the hang flow's sample is its `log`, `list` and
            # `sh top` steps, and ends at the next step of another kind.
            listing = None
            if m.group(1) == 'list':
                listing = len(s['listings'])
                s['listings'].append(False)
            elif m.group(1) != 'sh':
                sample = None
            if re.match(r'^ sha256sum /sdcard/Download/', m.group(2)) and i + 1 < len(log) and target:
                got = log[i + 1].split()[0] if log[i + 1].split() else ''
                if re.fullmatch(r'[0-9a-f]{64}', got):
                    s['unchanged'], s['written'] = got == target, got != target
            continue
        if PROGRESS in x:
            if listing is not None:
                s['listings'][listing] = True
            if sample is not None:
                s['samples'][sample]['progress'] = True
        m = CPU.match(x)
        if m:
            s['cpu'].append(float(m.group(1)))
            if sample is not None:
                s['samples'][sample]['cpu'].append(float(m.group(1)))
        if re.search(r'(waitchange|watch): \S+ UNCHANGED after', x):
            s['unchanged'], s['written'] = True, False
            s['bound'] = s['bound'] or 'the bound' in x
        elif re.search(r'(waitchange|watch): \S+ changed after [\d.]+ s, stable', x):
            s['unchanged'], s['written'] = False, True
        if re.search(r'\((?:[\d.]+ s: )?(?:waitchange \S+ \d+ \d+|watch \S+ \d+)\)$', x):
            s['bound'] = True
    return s


def shows(s, k, fresh):
    """Whether the signs show the class k, and what they show."""
    if s is None:
        return False, 'no log'
    told = (f'{len(s["listings"])} listings, {sum(s["listings"])} with the progress dialog; samples '
            + ('/'.join(f'{t} s{" progress" if v["progress"] else ""}' for t, v in sorted(s['samples'].items())) or 'none')
            + f'; CPU {"/".join(f"{c:g}" for c in s["cpu"]) or "not sampled"} %; '
            + ('unchanged at the last look' if s['unchanged'] else 'written' if s['written'] else 'the file not looked at'))
    if k == 'never ended':
        ok = bool(s['unchanged']) and bool(s['listings']) and all(s['listings']) and all(c > BUSY for c in s['cpu'])
        if fresh or s['bound']:
            ok = ok and all(t in s['samples'] and s['samples'][t]['progress'] and s['samples'][t]['cpu'] and
                            all(c > BUSY for c in s['samples'][t]['cpu']) for t in (15, 60, 150))
    else:
        ok = not any(s['listings']) and (bool(s['written']) if fresh or s['unchanged'] is not None else True)
    return ok, told


def main(argv):
    fresh, rec = (os.path.abspath(a) for a in argv[:2])
    strict = os.path.normcase(fresh) != os.path.normcase(rec)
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
                print(f'{row} {run}: NO FRESH RUN')
                bad += 1
                n += 1
                continue
            got[k] = got.get(k, 0) + 1
            pair = PAIRS[op(run)][2]
            same_row = [r for r in runs if recorded[r] == k]
            same_pair = [r for rs in ROWS.values() for r in rs if PAIRS[op(r)][2] == pair and recorded[r] == k]
            ref = run if recorded[run] == k else (same_row or same_pair or [None])[0]
            n += 1
            shown, told = shows(signs(fresh, run), k, strict)
            if ref is None:
                bad += 1
                print(f'{row} {run}: {k}; NO RECORDED RUN of the pair and path {pair} {k}; {told}')
                continue
            tags = [(run, ref)] + ([(f'kpdx-{op(run)}', f'kpdx-{op(ref)}')] if op(run) != op(ref) else [])
            d = os.path.join(fresh, 'B', 'kpdx', run)
            results = [cd.compare(fresh, rec, os.path.relpath(os.path.join(d, f), fresh), tags, mask)
                       for f in sorted(os.listdir(d)) if cd.kind(f) in ('dump', 'diff')]
            ok = bool(results) and all(r[0] for r in results) and shown
            bad += not ok
            print(f'{row} {run}: {k}, held to {ref} ({recorded[ref]}): {sum(r[0] for r in results)} of {len(results)} '
                  f'files the same; signs {"shown" if shown else "NOT SHOWN"}: {told}')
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
    print(f'{n} runs, {n - bad} held to a recorded run of their class and showing it, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
