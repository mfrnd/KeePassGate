# cspell:ignore mfPDhang mfPD extmPD sverdicts kpdx keepassdx amcon amcoff klass
"""The comparisons' own tests, on the ground and without the emulator (RUN.md 5.6): each comparison
holds the ground to itself (the self tests), then copies of the ground with one thing taken away,
added, moved or exchanged, where every such copy must fail, and copies with what the comparison sets
aside changed, where every such copy must hold (the swap tests).

    uv run --no-project python -I -X utf8 proofs.py

The copies are made below a directory of their own in the system's temporary directory, taken away
at the end, since a copy below a long directory meets paths over 260 characters, which Python's file
calls fail on a Windows without long paths.

- **Self** (`compare_dumps.py`, `compare_dialogs.py --all`, `compare_screens.py`,
  `compare_classes.py`, `compare_times.py`, `compare_read.py`): every part of the ground held to
  itself holds.
- **What is missing**: a dump, a diff, a step 8 label, a step log, a dialog of a step log, a listing
  of a step log, a verdict key, a block of a reading and a run of the background measurement taken
  away, and a dump with no record added: each fails.
- **The times** (`compare_dumps.py`): a moment of a run moved by an hour (a wrong zone) and by a
  day, two history versions' moments exchanged, each fails; every moment of the file moved by the
  same hour, the run's own moment, holds. The same copies read with the moments set aside
  (`--moments any`) all hold: what the order adds.
- **The classes** (`compare_classes.py`): a never-ended run's and an ended run's step logs exchanged,
  their run directories exchanged, a never-ended run's sample at 60 s taken away, and its CPU samples
  set to KeePassDX's idle 10 %, each fails.
- **The background times' reach** (`compare_times.py`): two runs of the same kind exchanged whole
  hold, each time being held to the paper's number; a setting-off run's log in a setting-on run's
  place fails.

Prints a line per test, what was done and whether the comparison answered as it must, and exits 0
when every one did.
"""
import os
import re
import shutil
import subprocess
import sys
import tempfile
from datetime import UTC, datetime, timedelta

SCRIPTS = os.path.dirname(os.path.abspath(__file__))
A = os.path.dirname(SCRIPTS)
GROUND = os.path.join(A, 'ground')
SUBS = ('overwrite', 'k2a-synchronize', 'k2a-background', 'keepassdx', 'repeats', 'k2a-store', 'k2a-crash',
        'sessions')
TIME = re.compile(r'\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ')
rows = []


def tool(name, *args):
    r = subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(SCRIPTS, name + '.py'), *args],
                       capture_output=True, encoding='utf-8', errors='replace', check=False)
    printed = r.stdout.strip().splitlines()
    return r.returncode, (printed or [r.stderr.strip()[-160:]])[-1]


def proof(what, want, rc, last, reads=None):
    """A test: the comparison must hold or fail as want has it, and its last line match reads."""
    ok = (rc == 0) == (want == 'holds') and (reads is None or re.search(reads, last) is not None)
    rows.append((ok, f'{"as it must" if ok else "NOT AS IT MUST"}: {what}: must {want}, exit {rc}: {last[:150]}'))
    print(rows[-1][1], flush=True)


def copy(src, dst):
    shutil.rmtree(dst, ignore_errors=True)
    shutil.copytree(src, dst)
    return dst


def edit(path, fn):
    """A copy's file changed by fn, read with its line ends as LF whatever the checkout wrote (Git
    checks a text file out with CRLF on Windows, which fn's patterns do not match), written LF; the
    comparisons read either alike."""
    with open(path, encoding='utf-8') as fh:
        text = fh.read()
    new = fn(text)
    if new == text:
        raise SystemExit(f'nothing changed in {path}')
    with open(path, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(new)


def shifted(t, seconds):
    d = datetime.strptime(t, '%Y-%m-%dT%H:%M:%SZ').replace(tzinfo=UTC) + timedelta(seconds=seconds)
    return d.strftime('%Y-%m-%dT%H:%M:%SZ')


def late(text):
    return sorted({t for t in TIME.findall(text) if '2026-11-15T12:00:00Z' <= t < '2027-12-31T00:00:00Z'})


def first_part(work):
    """The ground's first measurement's part alone, as reread.py reads it."""
    d = os.path.join(work, 'ground-first')
    os.makedirs(d, exist_ok=True)
    for n in os.listdir(GROUND):
        if n not in SUBS:
            src = os.path.join(GROUND, n)
            (shutil.copytree if os.path.isdir(src) else shutil.copy)(src, os.path.join(d, n))
    return d


def self_tests(work):
    first = first_part(work)
    for label, sub in (('first', None), ('overwrite', 'overwrite'), ('synchronize', 'k2a-synchronize'),
                       ('keepassdx', 'keepassdx'), ('background', 'k2a-background')):
        part = first if sub is None else os.path.join(GROUND, sub)
        proof(f'the ground\'s {label} part held to itself, files', 'holds', *tool('compare_dumps', part, part))
        logs = os.path.join(part, 'logs')
        proof(f'the ground\'s {label} part held to itself, questions', 'holds',
              *tool('compare_dialogs', logs, logs, '--all'))
        proof(f'the ground\'s {label} part held to itself, screens', 'holds', *tool('compare_screens', logs, logs))
    kpdx, bg = os.path.join(GROUND, 'keepassdx'), os.path.join(GROUND, 'k2a-background')
    proof('the ground\'s KeePassDX part held to itself, classes', 'holds', *tool('compare_classes', kpdx, kpdx))
    proof('the ground\'s background part held to itself, times', 'holds', *tool('compare_times', bg, bg))
    store = os.path.join(GROUND, 'k2a-store')
    for f in ('read.txt', os.path.join('source', 'read.txt')):
        proof(f'the ground\'s section 17 reading {f} held to itself', 'holds',
              *tool('compare_read', os.path.join(store, f), os.path.join(store, f)))
    proof('the ground\'s section 17 step logs held to themselves, questions', 'holds',
          *tool('compare_dialogs', os.path.join(store, 'logs'), os.path.join(store, 'logs')))
    return first


def missing(work, first):
    for what, rel in (('a dump taken away', 'runs/kpdx/merge-fromCP-r1/kpdx-merge-fromCP-r1.kdbx.dump.txt'),
                      ('a diff taken away', 'runs/kpdx/rename-g/kpdx-rename-g.kdbx.diff.txt'),
                      ('a step 8 label taken away', 'sync/kpdx-rename-g')):
        c = copy(first, os.path.join(work, 'gone-' + what.split()[1]))
        p = os.path.join(c, *rel.split('/'))
        (shutil.rmtree if os.path.isdir(p) else os.remove)(p)
        proof(f'the first part, {what} ({rel})', 'fail', *tool('compare_dumps', c, first))
    c = copy(first, os.path.join(work, 'gone-extra'))
    shutil.copy(os.path.join(c, 'runs', 'kpdx', 'rename-g', 'kpdx-rename-g.kdbx.dump.txt'),
                os.path.join(c, 'runs', 'kpdx', 'rename-g', 'kpdx-rename-g-again.kdbx.dump.txt'))
    proof('the first part, a dump with no record added', 'fail', *tool('compare_dumps', c, first))
    ow = os.path.join(GROUND, 'overwrite')
    tag = 'fg-later-diff-merge-r1'
    for what, fn in (('the step log taken away', None),
                     ('its dialog taken away', lambda t: re.sub(r"(?m)^\[[^]]+\]   dialog \w+: .*\n", '', t)),
                     ('its listing taken away', lambda t: re.sub(r"(?m)^(\[[^]]+\] \S+\.flow:\d+ list\n)(  \S.*\n)+",
                                                                 r'\1', t))):
        c = copy(os.path.join(ow, 'logs'), os.path.join(work, 'gone-log-' + what.split()[1]))
        log = os.path.join(c, 'runs', 'k2a', tag + '.log')
        if fn is None:
            os.remove(log)
        else:
            edit(log, fn)
        for t in ('compare_dialogs', 'compare_screens'):
            fails = fn is None or (t == 'compare_dialogs') == ('dialog' in what)
            proof(f'the overwrite part\'s {tag}, {what}, {t}', 'fail' if fails else 'holds',
                  *tool(t, c, os.path.join(ow, 'logs'), *(['--all'] if t == 'compare_dialogs' else [])))
    c = copy(ow, os.path.join(work, 'gone-key'))
    edit(os.path.join(c, 'logs', 'verdicts.txt'), lambda t: re.sub(r'(?m)^fg-later-diff-merge-r2/.*\n', '', t))
    proof('the overwrite part, a verdict key taken away', 'fail', *tool('compare_dumps', c, ow))
    reading = os.path.join(GROUND, 'k2a-store', 'read.txt')
    r = os.path.join(work, 'gone-read.txt')
    shutil.copy(reading, r)
    edit(r, lambda t: re.sub(r'(?ms)^== k2a merge-BA-r2:.*?(?=^== )', '', t))
    proof('section 17\'s reading, a block taken away', 'fail',
          *tool('compare_read', r, reading, '--batch', 'k2a-store.txt'))
    bg = os.path.join(GROUND, 'k2a-background')
    c = copy(bg, os.path.join(work, 'gone-bg'))
    os.remove(os.path.join(c, 'logs', 'sync', 'bg-b-amcon-r2.log'))
    proof('the background part, a run of the times taken away (bg-b-amcon-r2)', 'fail', *tool('compare_times', c, bg))
    # The reach of the times: two runs of the same kind exchanged whole hold, each time being held to
    # the paper's number; a run of another kind in a run's place does not.
    swap = copy(bg, os.path.join(work, 'reach-same'))
    a, b = 'bg-a-amcon-r1', 'bg-b-amcon-r1'
    for p, q in ((os.path.join(swap, 'logs', 'sync', a + '.log'), os.path.join(swap, 'logs', 'sync', b + '.log')),
                 (os.path.join(swap, 'runs', a), os.path.join(swap, 'runs', b))):
        os.rename(p, p + '.x')
        os.rename(q, p)
        os.rename(p + '.x', q)
    proof(f'the background part, two runs of the same kind exchanged whole ({a}, {b}): not seen', 'holds',
          *tool('compare_times', swap, bg))
    swap = copy(bg, os.path.join(work, 'reach-other'))
    shutil.copy(os.path.join(swap, 'logs', 'sync', 'bg-a-amcoff-r1.log'), os.path.join(swap, 'logs', 'sync', 'bg-a-amcon-r1.log'))
    proof('the background part, the setting-off run\'s log in the place of the setting-on run of state a: seen',
          'fail', *tool('compare_times', swap, bg))


def times(work, first):
    """A moment moved or two versions exchanged fail; every moment moved alike holds."""
    target = None
    for top, _, files in os.walk(os.path.join(first, 'runs')):
        for f in sorted(files):
            if f.endswith('.dump.txt'):
                p = os.path.join(top, f)
                with open(p, encoding='utf-8') as fh:
                    if len(late(fh.read())) >= 2:
                        target = os.path.relpath(p, first)
                        break
        if target:
            break
    with open(os.path.join(first, target), encoding='utf-8') as fh:
        moments = late(fh.read())
    one = moments[-1]
    for what, want, fn in (
            ('a moment moved by an hour, a wrong zone', 'fail', lambda t: t.replace(one, shifted(one, -3600))),
            ('a moment moved by a day', 'fail', lambda t: t.replace(one, shifted(one, -86400))),
            ('every moment moved by the same hour, the run\'s own moment', 'holds',
             lambda t: TIME.sub(lambda m: shifted(m.group(0), 3600) if m.group(0) in moments else m.group(0), t))):
        c = copy(first, os.path.join(work, 'moment-' + str(len(rows))))
        edit(os.path.join(c, target), fn)
        proof(f'{target}, {what}', want, *tool('compare_dumps', c, first))
        proof(f'{target}, {what}, the moments set aside (--moments any)', 'holds',
              *tool('compare_dumps', c, first, '--moments', 'any'))
    # Two history versions exchanged: chain E's last file, whose E1 holds history items keyed by
    # moments of the run, the keys of two of them exchanged in every line.
    part = os.path.join(GROUND, 'keepassdx')
    run, f = os.path.join('kpdx', 'ch-entry'), 'kpdx-ch-entry.kdbx.dump.txt'
    by = {}
    with open(os.path.join(part, 'runs', run, f), encoding='utf-8') as fh:
        for m in re.finditer(r'(?m)^E (\S+) H(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ) ', fh.read()):
            if m.group(2) >= '2026-11-15':
                by.setdefault(m.group(1), set()).add(m.group(2))
    entry, keys = next((e, sorted(k)) for e, k in sorted(by.items()) if len(k) >= 2)
    mini = os.path.join(work, 'moment-history')
    copy(os.path.join(part, 'base'), os.path.join(mini, 'base'))
    copy(os.path.join(part, 'runs', run), os.path.join(mini, 'runs', run))
    scope = os.path.join(work, 'moment-history-scope.txt')
    with open(scope, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('expect runs/kpdx/ch-entry/*\n')
    rel = os.path.join('runs', run, f)
    proof(f'keepassdx {rel} as it is', 'holds', *tool('compare_dumps', mini, part, '--scope', scope))
    a, b = keys[0], keys[1]
    edit(os.path.join(mini, rel), lambda t: t.replace(f'E {entry} H{a} ', '<a>').replace(f'E {entry} H{b} ', f'E {entry} H{a} ')
         .replace('<a>', f'E {entry} H{b} '))
    proof(f'keepassdx {rel}, two history versions of {entry} exchanged ({a}, {b})', 'fail',
          *tool('compare_dumps', mini, part, '--scope', scope))
    proof(f'keepassdx {rel}, the same, the moments set aside', 'holds',
          *tool('compare_dumps', mini, part, '--scope', scope, '--moments', 'any'))


def classes(work):
    """A run whose signs do not show its class fails: a never-ended and an ended run of the main
    pair's operations exchanged, or a never-ended run's sample or CPU changed."""
    sys.path.insert(0, SCRIPTS)
    import compare_classes as cc
    part = os.path.join(GROUND, 'keepassdx')
    runs = [r for rs in cc.ROWS.values() for r in rs]
    k = {r: cc.klass(part, r) for r in runs}
    never = [r for r in runs if k[r] == 'never ended']
    ended = [r for r in runs if k[r] == 'ended']
    pair = next(((n, e) for n in never for e in ended if cc.op(n) == cc.op(e)), None)
    if pair is None:
        proof('the classes: a never-ended and an ended run of one operation in the ground', 'holds', 1,
              f'none: never ended {never}, ended {ended}')
        return
    n, e = pair
    logs = os.path.join('logs', 'B', 'kpdx')
    for what, fn in ((f'the step logs of {n} (never ended) and {e} (ended) exchanged', 'logs'),
                     (f'the run directories of {n} and {e} exchanged', 'runs'),
                     (f'{n} (never ended) with its sample at 60 s taken away', 'sample'),
                     (f'{n} (never ended) with its CPU samples at 10 %', 'cpu')):
        c = copy(part, os.path.join(work, 'class-' + fn))
        if fn in ('logs', 'runs'):
            if fn == 'logs':
                p, q = os.path.join(c, logs, n + '.log'), os.path.join(c, logs, e + '.log')
            else:
                p, q = os.path.join(c, 'B', 'kpdx', n), os.path.join(c, 'B', 'kpdx', e)
            os.rename(p, p + '.x')
            os.rename(q, p)
            os.rename(p + '.x', q)
        elif fn == 'sample':
            edit(os.path.join(c, logs, n + '.log'),
                 lambda t: re.sub(r'(?ms)^\[[^]]+\]   watch 60 s: .*?(?=^\[[^]]+\]   (?:watch|waitchange)\b)', '', t, count=1)
                 if '   watch 60 s: ' in t else
                 re.sub(r'(?ms)^\[[^]]+\] \S+\.flow:\d+ log 60 s after OK\n.*?(?=^\[[^]]+\] \S+\.flow:\d+ log )', '', t,
                        count=1))
        else:
            edit(os.path.join(c, logs, n + '.log'),
                 lambda t: re.sub(r'(?m)^(.*?\s\d+\s+\S+\s+)[\d.]+(\s+[RSD]\s+\S+\s+com\.kunzisoft\.keepass\.libre\s*)$',
                                  r'\g<1>10.0\2', t))
        proof(f'compare_classes, the ground with {what}', 'fail', *tool('compare_classes', c, part))


def main(argv):
    work = tempfile.mkdtemp(prefix='proofs-')
    try:
        first = self_tests(work)
        missing(work, first)
        times(work, first)
        classes(work)
    finally:
        shutil.rmtree(work, ignore_errors=True)
    bad = sum(not ok for ok, _ in rows)
    print(f'{len(rows)} tests, {len(rows) - bad} as they must, {bad} not')
    return 0 if not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
