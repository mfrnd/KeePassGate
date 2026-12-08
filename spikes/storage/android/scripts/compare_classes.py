# cspell:ignore mfPD mfPDhang extmPD HNESTg HNESTe HNESTa kunzisoft klass
"""Holds the runs of KeePassDX's merge that may never end to the ground by outcome class, not run
for run (RUN.md 5.6): which run of the main pair hangs is not reproducible, on the emulator or in
the source harness, so a fresh run is held to a recorded run of its own class, and its class is
held by its signs as well as by its file.

    uv run --no-project python -I -X utf8 compare_classes.py <fresh keepassdx part> <recorded keepassdx part>

Both are the KeePassDX measurement's part of a record (`layout.py`), the recorded part usually the
ground's. The operations and their runs are `ROWS`'s: "Merge from ..." of the main pair, watched
(mfPD) and by the hang routine (mfPDhang), the external-change merge of the main pair (extmPD), and
"Merge from ..." of the two nested pairs (mfHNESTg, mfHNESTe). A run's class is read off its file:
**ended** when the program wrote it (its dump is not the dump of the file the run left it as: the
opened base for "Merge from ...", the arriving copy pushed over it on the external-change path),
**never ended** when it is that file still. Each fresh run is then held, by `compare_dumps.py`'s
reading (every dump and diff of the run, the arriving copy's among them), to the recorded run of the
same tag when that run is of its class, else to the first recorded run of its class of the same
operation, else of the same pair and path (the main pair's "Merge from ..." is mfPD's and mfPDhang's
alike); a class the recorded part shows for no run of the pair and path is named as such.

And each run must show its class in its step log, from the first wait for the write on (the bounded
watch, `waitchange` or `watch`, or the hang routine's samples), at 15, 60 and 150 s:

- **never ended**: the file unchanged at the last look (the watch's `UNCHANGED after 150 s, the
  bound`, or the hang routine's `sha256sum` at its end the pushed file's); KeePassDX's progress
  dialog, "Loading database…", in every listing taken and every sample; and KeePassDX's CPU in every
  sample above 50 %, where a merge that never ended reads 92 to 191 % and KeePassDX with nothing to
  do 10 %;
- **ended**: the file written (`changed after ... stable`, or the hang routine's `sha256sum` other
  than the pushed file's), and the progress dialog in no listing.

A run whose signs do not show its class fails, whatever its file. Prints a line per run, the counts
per operation and class, fresh and recorded, and exits 0 when every fresh run agrees with its
reference and shows its class.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import compare_dumps as cd

ROWS = {'mfPD': ['mfPD-r1', 'mfPD-r2', 'mfPD-r4'], 'mfPDhang': ['mfPDhang-r1', 'mfPDhang-r2'],
        'extmPD': ['extmPD-r2', 'extmPD-r3'], 'mfHNESTg': ['mfHNESTg-r1', 'mfHNESTg-r2'],
        'mfHNESTe': ['mfHNESTe-r1', 'mfHNESTe-r2']}
# (opened, arriving) of each operation; the pair and path a class may be borrowed across.
PAIRS = {'mfPD': ('PHONE', 'DESK', 'mf-PD'), 'mfPDhang': ('PHONE', 'DESK', 'mf-PD'), 'extmPD': ('PHONE', 'DESK', 'ext-PD'),
         'mfHNESTg': ('HNESTg', 'HNESTa', 'mf-HNESTg'), 'mfHNESTe': ('HNESTe', 'HNESTa', 'mf-HNESTe')}
PROGRESS = "text='Loading database…'"
# KeePassDX busy: a merge that never ended reads 92 to 191 % in a sample, KeePassDX with nothing to
# do 10 %.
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
    each process sample, and whether the file was found unchanged at the last look or written."""
    p = os.path.join(root, 'logs', 'B', 'kpdx', run + '.log')
    if not os.path.exists(p):
        return None
    log = cd.read(p)
    s = {'listings': [], 'samples': {}, 'cpu': [], 'unchanged': None, 'written': None, 'bound': 150.0}
    # The bounded watch's own bound, the time left of the 150 s from the press when the watch began:
    # a sample past it is never taken.
    s['bound'] = next((float(m.group(1)) for m in (re.search(r'\] (?:\S+\.flow:\d+ )?watch \S+ ([\d.]+)$', x)
                                                    for x in log) if m), 150.0)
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
            if m.group(1):
                # The watch's sample lists the screen at once, with no `list` step.
                listing = len(s['listings'])
                s['listings'].append(False)
            continue
        m = STEP.match(x)
        if m and not x.split('] ', 1)[1].startswith(' '):
            # A step: a listing begins at `list`; the hang routine's sample is its `log`, `list` and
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
        elif re.search(r'(waitchange|watch): \S+ changed after [\d.]+ s, stable', x):
            s['unchanged'], s['written'] = False, True
    return s


def shows(s, k):
    """Whether the signs show the class k, and what they show."""
    if s is None:
        return False, 'no log'
    told = (f'{len(s["listings"])} listings, {sum(s["listings"])} with the progress dialog; samples '
            + ('/'.join(f'{t} s{" progress" if v["progress"] else ""}' for t, v in sorted(s['samples'].items())) or 'none')
            + f'; CPU {"/".join(f"{c:g}" for c in s["cpu"]) or "not sampled"} %; '
            + ('unchanged at the last look' if s['unchanged'] else 'written' if s['written'] else 'the file not looked at'))
    if k == 'never ended':
        ok = bool(s['unchanged']) and bool(s['listings']) and all(s['listings']) and all(c > BUSY for c in s['cpu'])
        ok = ok and all(t in s['samples'] and s['samples'][t]['progress'] and s['samples'][t]['cpu'] and
                        all(c > BUSY for c in s['samples'][t]['cpu']) for t in (15, 60, 150) if t <= s['bound'])
    else:
        ok = not any(s['listings']) and bool(s['written'])
    return ok, told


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
            shown, told = shows(signs(fresh, run), k)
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
            k = recorded[r] or 'no run'
            rc[k] = rc.get(k, 0) + 1
        counts.append(f'{row}: fresh ' + ', '.join(f'{v} {k}' for k, v in sorted(got.items())) +
                      '; recorded ' + ', '.join(f'{v} {k}' for k, v in sorted(rc.items())))
    print('\n'.join(counts))
    print(f'{n} runs, {n - bad} held to a recorded run of their class and showing it, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
