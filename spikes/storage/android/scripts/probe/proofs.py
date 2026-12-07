# cspell:ignore mfPDhang mfPD extmPD sverdicts kpdx keepassdx amcon amcoff devsaved
"""The proofs of RUN.md 18.13, from the branch and without the emulator: each comparison on a kept
fresh record that held, then on copies of it with one thing taken away, moved or exchanged, where
every such copy must fail, and on copies with what the comparison sets aside changed, where every
such copy must hold.

    uv run --no-project python -I -X utf8 proofs.py

The copies are made below a directory of their own in the system's temporary directory, taken away
at the end, since a copy below a long directory meets paths over 260 characters, which Python's file
calls fail on a Windows without long paths (RUN.md 18.16).

- **What is missing** (`compare_dumps.py`, `compare_dialogs.py --all`, `compare_screens.py`,
  `compare_read.py`, `compare_times.py`): a fresh dump, a fresh verdict key, a fresh step 8 label,
  a fresh step log, a dialog of a step log, a listing of a step log, a block of a reading and a
  run of the background measurement taken away, and a fresh file with no record added: each fails.
- **The times** (`compare_dumps.py`): a moment of a run moved by an hour (a wrong zone) and by a
  day, two history versions' moments exchanged, each fails; every moment of the file moved by the
  same hour, the run's own moment, holds. The same copies read with the moments set aside
  (`--moments any`, as the comparison read them before 18.13) all hold: what the order adds.
- **The classes** (`compare_classes.py`): the record held to itself holds; a never-ended run's and an
  ended run's step logs exchanged, their run directories exchanged, a never-ended run's sample at
  60 s taken away, and its CPU samples set to KeePassDX's idle 10 %, each fails.
- **The steps** (`old_lines.py`): a step that is its old line's command, or a named substitution,
  holds; a press on another element, a long press made a tap, a wait with other seconds, the open's
  wait at a bound no substitution names, a pause no substitution names and a typing of another kind
  than its line's each fail.

The kept records read are `scripts\\recorded\\kpdx-3\\` (filled from the record), `k2a-device-4\\`,
`k2a-bg\\` and the gate reading of `h4-gate\\`. Prints a line per proof, what was done and whether
the comparison answered as it must, and exits 0 when every one did.
"""
import os
import re
import shutil
import subprocess
import sys
import tempfile
from collections import defaultdict
from datetime import UTC, datetime, timedelta

PROBE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(PROBE)
A = os.path.dirname(SCRIPTS)
FR = os.path.join(SCRIPTS, 'recorded')
REC = os.path.join(A, 'recorded')
SC = os.path.join(SCRIPTS, 'scopes')
TIME = re.compile(r'\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ')
rows = []


def tool(name, *args):
    r = subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(SCRIPTS, name + '.py'), *args],
                       capture_output=True, encoding='utf-8', errors='replace', check=False)
    printed = r.stdout.strip().splitlines()
    return r.returncode, (printed or [r.stderr.strip()[-160:]])[-1]


def proof(what, want, rc, last, reads=None):
    """A proof: the comparison must hold or fail as want has it, and its last line match reads."""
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
    return sorted({t for t in TIME.findall(text) if t >= '2026-11-15T12:00:00Z' and t < '2026-12-31T00:00:00Z'})


def missing(work):
    """H1: each kind of absence fails, and a fresh file with no record fails."""
    k3 = os.path.join(work, 'kpdx-3')
    copy(os.path.join(FR, 'kpdx-3', 'record'), k3)
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(SCRIPTS, 'thin.py'), 'fill', k3, REC],
                   capture_output=True, check=True)
    first = os.path.join(work, 'kpdx-3-first')
    os.makedirs(first, exist_ok=True)
    for n in ('base', 'logs', 'runs', 'sync'):
        copy(os.path.join(k3, n), os.path.join(first, n))
    x1 = ['--scope', os.path.join(SC, 'kpdx-first-first.txt'), '--scope', os.path.join(SC, 'kpdx-first-first-console.txt')]
    proof('kpdx-3 first part as kept, held to the record', 'fail (only the edit of A-X07)', *tool('compare_dumps', first, REC, *x1))
    intended = os.path.join(work, 'intended')
    if not os.path.isdir(intended):
        subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(SCRIPTS, 'intended.py'), REC, intended],
                       capture_output=True, check=True)
    proof('kpdx-3 first part as kept, held to the intended record', 'holds', *tool('compare_dumps', first, intended, *x1))
    for what, rel in (('a dump taken away', 'runs/kpdx/merge-fromCP-r1/kpdx-merge-fromCP-r1.kdbx.dump.txt'),
                      ('a diff taken away', 'runs/kpdx/rename-g/kpdx-rename-g.kdbx.diff.txt'),
                      ('a step 8 label taken away', 'sync/kpdx-rename-g')):
        c = copy(first, os.path.join(work, 'h1-' + what.split()[1]))
        p = os.path.join(c, *rel.split('/'))
        (shutil.rmtree if os.path.isdir(p) else os.remove)(p)
        proof(f'kpdx-3 first part, {what} ({rel})', 'fail', *tool('compare_dumps', c, intended, *x1))
    c = copy(first, os.path.join(work, 'h1-extra'))
    shutil.copy(os.path.join(c, 'runs', 'kpdx', 'rename-g', 'kpdx-rename-g.kdbx.dump.txt'),
                os.path.join(c, 'runs', 'kpdx', 'rename-g', 'kpdx-rename-g-again.kdbx.dump.txt'))
    proof('kpdx-3 first part, a fresh dump with no record added', 'fail', *tool('compare_dumps', c, intended, *x1))
    k4 = os.path.join(FR, 'k2a-device-4', 'record', 'overwrite')
    ow = ['--scope', os.path.join(SC, 'k2a-device-overwrite.txt'), '--scope', os.path.join(SC, 'k2a-settings-overwrite.txt'),
          '--scope', os.path.join(SC, 'k2a-webdav-overwrite.txt')]
    proof('k2a-device-4 overwrite part as kept', 'holds', *tool('compare_dumps', k4, os.path.join(REC, 'overwrite'), *ow))
    for t in ('compare_dialogs', 'compare_screens'):
        proof(f'k2a-device-4 overwrite logs as kept, {t}', 'fail (only the screens the record varies, RUN.md 18.9)'
              if t == 'compare_screens' else 'holds',
              *tool(t, os.path.join(k4, 'logs'), os.path.join(REC, 'overwrite', 'logs'), *ow,
                    *(['--all'] if t == 'compare_dialogs' else [])))
    for what, fn in (('the step log taken away', None),
                     ('its dialog taken away', lambda t: re.sub(r"(?m)^\[[^]]+\]   dialog \w+: .*\n", '', t)),
                     ('its listing taken away', lambda t: re.sub(r"(?m)^(\[[^]]+\] \S+\.flow:\d+ list\n)(  \S.*\n)+", r'\1', t))):
        c = copy(k4, os.path.join(work, 'h1-log-' + what.split()[1]))
        log = os.path.join(c, 'logs', 'runs', 'k2a', 'fg-later-diff-merge-r1.log')
        if fn is None:
            os.remove(log)
        else:
            edit(log, fn)
        for t in ('compare_dialogs', 'compare_screens'):
            # The one log changed: the comparison of the other logs as kept is the baseline above.
            scope = os.path.join(work, 'h1-log-scope.txt')
            with open(scope, 'w', encoding='utf-8', newline='\n') as fh:
                fh.write('expect logs/runs/k2a/fg-later-diff-merge-r1.log\n')
            only = os.path.join(work, 'h1-log-only-' + what.split()[1] + '-' + t)
            shutil.rmtree(only, ignore_errors=True)
            os.makedirs(os.path.join(only, 'runs', 'k2a'))
            if fn is not None:
                shutil.copy(log, os.path.join(only, 'runs', 'k2a'))
            fails = fn is None or (t == 'compare_dialogs') == ('dialog' in what)
            proof(f'k2a-device-4 fg-later-diff-merge-r1, {what}, {t}', 'fail' if fails else 'holds',
                  *tool(t, only, os.path.join(REC, 'overwrite', 'logs'), '--scope', scope,
                        *(['--all'] if t == 'compare_dialogs' else [])))
    c = copy(k4, os.path.join(work, 'h1-key'))
    edit(os.path.join(c, 'logs', 'verdicts.txt'), lambda t: re.sub(r'(?m)^fg-later-diff-merge-r2/.*\n', '', t))
    proof('k2a-device-4 overwrite part, a verdict key taken away', 'fail',
          *tool('compare_dumps', c, os.path.join(REC, 'overwrite'), *ow))
    store = os.path.join(A, 'k2a-store', 'recorded')
    reading = os.path.join(FR, 'h4-gate', 'gate', 'read.txt')
    proof('h4-gate reading as kept', 'holds', *tool('compare_read', reading, os.path.join(store, 'read-main.txt'),
                                                    os.path.join(store, 'read-dav.txt'), '--batch', 'k2a-store.txt'))
    r = os.path.join(work, 'h1-read.txt')
    shutil.copy(reading, r)
    edit(r, lambda t: re.sub(r'(?ms)^== k2a merge-BA-r2:.*?(?=^== )', '', t))
    proof('h4-gate reading, a block taken away', 'fail', *tool('compare_read', r, os.path.join(store, 'read-main.txt'),
                                                              os.path.join(store, 'read-dav.txt'), '--batch', 'k2a-store.txt'))
    rec = copy(os.path.join(FR, 'k2a-bg', 'record'), os.path.join(work, 'h1-bg'))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(SCRIPTS, 'thin.py'), 'fill', rec, REC],
                   capture_output=True, check=True)
    bg = os.path.join(rec, 'k2a-background')
    proof('k2a-bg background part as kept, its times', 'fail (only the turn-2 time, RUN.md 18.12)',
          *tool('compare_times', bg, os.path.join(REC, 'k2a-background')))
    # Its reach (RUN.md 18.13): two runs of the same kind exchanged hold, each time being held to the
    # paper's number; a run of another kind in a run's place does not.
    swap = copy(bg, os.path.join(work, 'l4-same'))
    for a, b in (('bg-a-amcon-r1', 'bg-b-amcon-r1'),):
        for p, q in ((os.path.join(swap, 'logs', 'sync', a + '.log'), os.path.join(swap, 'logs', 'sync', b + '.log')),
                     (os.path.join(swap, 'runs', a), os.path.join(swap, 'runs', b))):
            os.rename(p, p + '.x')
            os.rename(q, p)
            os.rename(p + '.x', q)
    proof('k2a-bg, two runs of the same kind exchanged whole, logs and files (bg-a-amcon-r1, bg-b-amcon-r1): not seen',
          'fail (only the turn-2 time, as kept)', *tool('compare_times', swap, os.path.join(REC, 'k2a-background')),
          reads=r' 13 hold, 1 miss;')
    swap = copy(bg, os.path.join(work, 'l4-other'))
    shutil.copy(os.path.join(swap, 'logs', 'sync', 'bg-a-amcoff-r1.log'), os.path.join(swap, 'logs', 'sync', 'bg-a-amcon-r1.log'))
    proof('k2a-bg, the setting-off run\'s log in the place of the setting-on run of state a: seen', 'fail',
          *tool('compare_times', swap, os.path.join(REC, 'k2a-background')), reads=r' [2-9] miss;')
    os.remove(os.path.join(bg, 'logs', 'sync', 'bg-b-amcon-r2.log'))
    proof('k2a-bg background part, a run of the times taken away (bg-b-amcon-r2)', 'fail',
          *tool('compare_times', bg, os.path.join(REC, 'k2a-background')))
    return first, intended, x1


def times(work, first, intended, x1):
    """M7: a moment moved or two versions exchanged fail; every moment moved alike holds."""
    target = None
    for top, _, files in os.walk(first):
        for f in sorted(files):
            if f.endswith('.dump.txt') and 'runs' in top:
                p = os.path.join(top, f)
                with open(p, encoding='utf-8') as fh:
                    text = fh.read()
                if len(late(text)) >= 2:
                    target = os.path.relpath(p, first)
                    break
        if target:
            break
    with open(os.path.join(first, target), encoding='utf-8') as fh:
        moments = late(fh.read())
    one = moments[-1]
    cases = [
        ('a moment moved by an hour, a wrong zone', 'fail', lambda t: t.replace(one, shifted(one, -3600))),
        ('a moment moved by a day', 'fail', lambda t: t.replace(one, shifted(one, -86400))),
        ('every moment moved by the same hour, the run\'s own moment', 'holds',
         lambda t: TIME.sub(lambda m: shifted(m.group(0), 3600) if m.group(0) in moments else m.group(0), t)),
    ]
    for what, want, fn in cases:
        c = copy(first, os.path.join(work, 'm7-' + str(len(rows))))
        edit(os.path.join(c, target), fn)
        proof(f'{target}, {what}', want, *tool('compare_dumps', c, intended, *x1))
        proof(f'{target}, {what}, the moments set aside as before 18.13 (--moments any)', 'holds',
              *tool('compare_dumps', c, intended, *x1, '--moments', 'any'))
    # Two history versions exchanged: chain E's last file in kpdx-3 (D08), whose E1 holds three
    # history items keyed by moments of the run, the keys of two of them exchanged in every line.
    part = os.path.join(work, 'kpdx-3', 'keepassdx')
    run, f = os.path.join('kpdx', 'ch-entry'), 'kpdx-ch-entry.kdbx.dump.txt'
    by = {}
    with open(os.path.join(part, 'runs', run, f), encoding='utf-8') as fh:
        for m in re.finditer(r'(?m)^E (\S+) H(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ) ', fh.read()):
            if m.group(2) >= '2026-11-15':
                by.setdefault(m.group(1), set()).add(m.group(2))
    entry, keys = next((e, sorted(k)) for e, k in sorted(by.items()) if len(k) >= 2)
    mini = os.path.join(work, 'm7-history')
    copy(os.path.join(part, 'base'), os.path.join(mini, 'base'))
    copy(os.path.join(part, 'runs', run), os.path.join(mini, 'runs', run))
    scope = os.path.join(work, 'm7-history-scope.txt')
    with open(scope, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('expect runs/kpdx/ch-entry/*\n')
    rel = os.path.join('runs', run, f)
    proof(f'kpdx-3 {rel} as kept', 'holds',
          *tool('compare_dumps', mini, os.path.join(REC, 'keepassdx'), '--scope', scope))
    a, b = keys[0], keys[1]
    edit(os.path.join(mini, rel), lambda t: t.replace(f'E {entry} H{a} ', '<a>').replace(f'E {entry} H{b} ', f'E {entry} H{a} ')
         .replace('<a>', f'E {entry} H{b} '))
    proof(f'kpdx-3 {rel}, two history versions of {entry} exchanged ({a}, {b})', 'fail',
          *tool('compare_dumps', mini, os.path.join(REC, 'keepassdx'), '--scope', scope))
    proof(f'kpdx-3 {rel}, the same, the moments set aside as before 18.13', 'holds',
          *tool('compare_dumps', mini, os.path.join(REC, 'keepassdx'), '--scope', scope, '--moments', 'any'))


def classes(work):
    """H4: the record to itself holds; a run whose signs do not show its class fails."""
    k3 = os.path.join(work, 'kpdx-3', 'keepassdx')
    proof('compare_classes, the record held to itself', 'holds',
          *tool('compare_classes', os.path.join(REC, 'keepassdx'), os.path.join(REC, 'keepassdx')))
    proof('compare_classes, kpdx-3 as kept', 'holds', *tool('compare_classes', k3, os.path.join(REC, 'keepassdx')))
    logs = os.path.join('logs', 'B', 'kpdx')
    for what, fn in (
            ('the step logs of mfPDhang-r1 (never ended) and mfPDhang-r2 (ended) exchanged', 'logs'),
            ('the run directories of mfPDhang-r1 and mfPDhang-r2 exchanged', 'runs'),
            ('extmPD-r2 (never ended) with its sample at 60 s taken away', 'sample'),
            ('mfHNESTg-r1 (never ended) with its CPU samples at 10 %', 'cpu')):
        c = copy(k3, os.path.join(work, 'h4-' + fn))
        if fn in ('logs', 'runs'):
            if fn == 'logs':
                p, q = os.path.join(c, logs, 'mfPDhang-r1.log'), os.path.join(c, logs, 'mfPDhang-r2.log')
            else:
                p, q = os.path.join(c, 'B', 'kpdx', 'mfPDhang-r1'), os.path.join(c, 'B', 'kpdx', 'mfPDhang-r2')
            # The files of both runs are named after the operation, `kpdx-mfPDhang.kdbx.*`.
            os.rename(p, p + '.x')
            os.rename(q, p)
            os.rename(p + '.x', q)
        elif fn == 'sample':
            edit(os.path.join(c, logs, 'extmPD-r2.log'),
                 lambda t: re.sub(r'(?ms)^\[[^]]+\]   watch 60 s: .*?(?=^\[[^]]+\]   waitchange: )', '', t))
        else:
            edit(os.path.join(c, logs, 'mfHNESTg-r1.log'),
                 lambda t: re.sub(r'(?m)^(\s*\d+\s+\S+\s+)[\d.]+(\s+[RSD]\s+\S+\s+com\.kunzisoft\.keepass\.libre\s*)$',
                                  r'\g<1>10.0\2', t))
        proof(f'compare_classes, kpdx-3 with {what}', 'fail', *tool('compare_classes', c, os.path.join(REC, 'keepassdx')))


def lines():
    """M3: a step is its old line's command or a named substitution; a changed kind, target or
    number, and an unnamed step between the old lines, are not."""
    sys.path.insert(0, PROBE)
    import old_lines as ol
    for what, pair, want in (
            ('a press on the answer its line names', ('k2a-ans-merge.flow:3 tap ^Yes..merge$', ('tap', 'text:Yes, merge')),
             'holds'),
            ('a press on another answer', ('k2a-ans-merge.flow:3 tap ^Yes..merge$', ('tap', 'text:No, overwrite')), 'fail'),
            ('a long press made a tap', ('k2a-rename-g.flow:9 longpress ^G$', ('tap', 'text:G')), 'fail'),
            ('the wait for a question with other seconds', ('k2a-ans-none.flow:2 ifthen Merge.changes 25 k2a-x.flow',
                                                             ('ifthen', 'text:Merge changes?', 5)), 'fail'),
            ('the first measurement\'s sleep after a save made the wait for the write (named)',
             ('k2a-rename-g.flow:11 sleep 5', ('devsaved', '/sdcard/Download/x.kdbx', '<sha>', 60)), 'holds'),
            (('the overwrite measurement\'s sleep after a save made the wait for the write, named for the first '
              'measurement\'s flows alone (RUN.md 18.14)'),
             ('k2a-ow-edit.flow:14 sleep 4', ('devsaved', '/sdcard/Download/x.kdbx', '<sha>', 60)), 'fail'),
            ('the wait for the open at 90 s', ('k2a-open.flow:13 waitfor fabAddNew 60', ('waitfor', 'rid:fabAddNew', 90)),
             'fail'),
            ('the wait for the open at 120 s, which no substitution names (RUN.md 18.14)',
             ('k2a-open.flow:13 waitfor fabAddNew 60', ('waitfor', 'rid:fabAddNew', 120)), 'fail'),
            ('a pause of 3 s with no old line, where 2.5 s is named', (None, ('sleep', 3)), 'fail'),
            ('a pause of 2.5 s with no old line (named)', (None, ('sleep', 2.5)), 'holds'),
            ('k.py\'s typepwdx made the session\'s typing of the password (named, RUN.md 18.16)',
             ('kpdx-open.flow:9 typepwdx <the password>', ('typepw', 'rid:password_text_view', '<the password>')),
             'holds'),
            ('k.py\'s typepwck made typepwdx, a kind of its own (RUN.md 18.16)',
             ('k2a-sftp-open.flow:35 typepwck password_edit <the password>',
              ('typepwdx', 'rid:password_edit', '<the password>')), 'fail')):
        bad = ol.judge([pair], defaultdict(lambda: [0, set()]), 'proof')
        proof(f'old_lines, {what}', want, 1 if bad else 0, '; '.join(bad) or 'the line\'s or a named substitution')


def main(argv):
    work = tempfile.mkdtemp(prefix='proofs-')
    try:
        first, intended, x1 = missing(work)
        times(work, first, intended, x1)
        classes(work)
    finally:
        shutil.rmtree(work, ignore_errors=True)
    lines()
    bad = sum(not ok for ok, _ in rows)
    print(f'{len(rows)} proofs, {len(rows) - bad} as they must, {bad} not')
    return 0 if not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
