# cspell:ignore sverdicts amcon amcoff kpdx keepassdx
"""Holds a run's laid-out record to the ground (RUN.md 5.6): each part the ground holds by
`compare_dumps.py`, `compare_dialogs.py --all` and `compare_screens.py`, the KeePassDX part's classes
by `compare_classes.py`, the background part's times by `compare_times.py`, the k2a-store measurement's readings by
`compare_read.py` and its step logs by `compare_dialogs.py`, and every check pointed at the record,
each check's output held to the claims the ground leaves not holding (`claims.py`, `expect\\`). The
runs of `repeats\\` are each read in the place of the ground's run of their case.

    uv run --no-project python -I -X utf8 reread.py <out> <record> [--batch <batch file>]...

<record> is a run laid out as the ground is (RUN.md 5.4), or `ground`, the ground held to itself.
With `--batch`, each part holds only what those batches' cases make: the scope files (`scope.py`,
with the console steps' labels of `scopes\\`) are written into `<out>\\scopes\\`, and a check's
output is not held to its list, which counts on every batch. Every output is written to
`<out>\\<name>.txt` and a line per output to `<out>\\summary.txt`; the copies a reading needs are made
below a directory of their own in the system's temporary directory and taken away at the end, since
a copy below a long directory meets paths over 260 characters, which Python's file calls fail on a
Windows without long paths.
"""
import os
import re
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
A = os.path.dirname(HERE)
GROUND = os.path.join(A, 'ground')
SUBS = ('overwrite', 'k2a-synchronize', 'k2a-background', 'keepassdx')
# The families a run is laid out in (layout.py's --family), each case in the first whose tag regex
# matches: the ground's layout, and the scope a batch's cases are expected in.
FAMILIES = [
    ('first', (r'^(rename-g|delete|merge-(CP|PC)-r\d|save-(argon|aes|aes-nocd|aes-plain)|edit-e1|edit-carriers'
               r'|edit-e1-password-not-typed|edit-e1-unchanged-r\d|menus|move|merge-from(CP|PC)-r\d)$')),
    ('overwrite', r'^(x-|fg-|bg-(later|equal)-|close-|openclose-|look-|sync-|nocheck|qu-|lock-)'),
    ('synchronize', r'^s\d'),
    ('keepassdx', r'^(ro-|mf|ext|save-(B4|HATT)|ch-|ow-|k2a-)'),
    ('background', r'^(bg-[a-d]-(amcon|amcoff)-r1|bg-b-amcon-r2|bg-d-amcon-r[23]|cancel-[AB]-r1|adv-r1|sftp-.*)$'),
]
# The runs beyond the measurement's batches (k2a-race.txt, k2a-race-again.txt, k2a-bg-restart.txt,
# k2a-bg-off.txt), laid out alone in `repeats\\`, and the run of their case each is read in the
# place of: the run whose pace it keeps.
REPEATS = r'^(bg-b-amcoff-r[23]|bg-c-amcon-r[23]|bg-d-amcon-r([4-9]|1[0-3])|adv-r[2-7])$'
CASE_RUN = ((r'^adv-r\d+$', 'adv-r1'), (r'^bg-b-amcoff-r\d+$', 'bg-b-amcoff-r1'), (r'^bg-c-amcon-r\d+$', 'bg-c-amcon-r1'),
            (r'^bg-d-amcon-r\d+$', 'bg-d-amcon-r2'))
# Each part: its name, its directory below the record (the first measurement's part is the record
# but the others), its family, the screens' set-aside that a run's moment decides (RUN.md 5.6).
PARTS = [
    ('first', '', 'first', None),
    ('overwrite', 'overwrite', 'overwrite', None),
    ('synchronize', 'k2a-synchronize', 'synchronize', None),
    ('keepassdx', 'keepassdx', 'keepassdx', ('database_modified,nav_database_modified,desc:Navigation drawer,'
                                             'password_text_view')),
    ('background', 'k2a-background', 'background', 'sftp_password'),
]
CHECKS = [('tables', ''), ('overwrite', 'overwrite'), ('k2a_synchronize', 'k2a-synchronize'),
          ('keepassdx', 'keepassdx'), ('k2a_background', 'k2a-background'), ('bins', 'bins')]
SHORT = ''
rows = []


def py(script, *args, out):
    """A script of the branch run with this Python, its output written to out; (exit, last line)."""
    r = subprocess.run([sys.executable, '-I', '-X', 'utf8', script, *args], capture_output=True, encoding='utf-8',
                       errors='replace', check=False)
    with open(out, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(r.stdout + (('\n' + r.stderr) if r.stderr.strip() else ''))
    printed = r.stdout.strip().splitlines()
    # A check's count is its `== N claims, ...` line, which a list of what was not expected follows.
    last = next((x for x in reversed(printed) if x.startswith('== ') and ' claims, ' in x), None) or \
        (printed or [r.stderr.strip()[-200:]])[-1]
    return r.returncode, last


def row(label, rc, last):
    rows.append(f'{label:<44} exit {rc}  {re.sub(r"^== ", "", last)[:180]}')
    print(rows[-1], flush=True)


def first_part(record, name):
    """The first measurement's part alone (the record but the later parts), copied below SHORT."""
    d = os.path.join(SHORT, name)
    shutil.rmtree(d, ignore_errors=True)
    os.makedirs(d)
    for n in os.listdir(record):
        if n not in SUBS and n not in ('repeats', 'k2a-store', 'k2a-crash', 'sessions', 'bins'):
            src = os.path.join(record, n)
            (shutil.copytree if os.path.isdir(src) else shutil.copy)(src, os.path.join(d, n))
    return d


def scopes(out, batches):
    """The scope file of each family for the batches given, with each batch's console labels."""
    sys.path.insert(0, HERE)
    import scope
    every = scope.cases()
    d = os.path.join(out, 'scopes')
    os.makedirs(d, exist_ok=True)
    files = {}
    for family, rx in FAMILIES + [('store', None)]:
        body = []
        for b in batches:
            if family == 'store' and os.path.basename(b) != 'k2a-store.txt':
                continue
            body += scope.lines(family, b, rx, [], every)
            console = os.path.join(HERE, 'scopes', f'{os.path.splitext(os.path.basename(b))[0]}-{family}-console.txt')
            if os.path.exists(console):
                with open(console, encoding='utf-8') as fh:
                    body += fh.read().splitlines()
        files[family] = os.path.join(d, family + '.txt')
        with open(files[family], 'w', encoding='utf-8', newline='\n') as fh:
            fh.write('\n'.join([f'# the scope of the {family} part for: '
                                + ' '.join(os.path.basename(b) for b in batches)] + body) + '\n')
    return files


def parts(out, record, batches):
    first = first_part(record, 'first')
    sc = scopes(out, batches) if batches else {}
    ground_first = first_part(GROUND, 'ground-first')
    for name, sub, family, aside in PARTS:
        if batches:
            with open(sc[family], encoding='utf-8') as fh:
                if not any(x.startswith('expect ') for x in fh.read().splitlines()):
                    continue
        fresh = os.path.join(record, sub) if sub else first
        # The first part alone is held to the ground's first part alone.
        ground = os.path.join(GROUND, sub) if sub else ground_first
        if not os.path.isdir(fresh):
            row(f'{name}: no part', 1, 'the record has no such part')
            continue
        words = ['--scope', sc[family]] if batches else []
        reads = (['--reads'] if family in ('synchronize', 'background') else [])
        rc, last = py(os.path.join(HERE, 'compare_dumps.py'), fresh, ground, *words,
                      out=os.path.join(out, f'dumps-{name}.txt'))
        row(f'dumps {name}', rc, last)
        if reads:
            rc, last = py(os.path.join(HERE, 'compare_dumps.py'), fresh, ground, *words, *reads,
                          out=os.path.join(out, f'dumps-{name}-reads.txt'))
            row(f'dumps {name} --reads', rc, last)
        logs, ground_logs = os.path.join(fresh, 'logs'), os.path.join(ground, 'logs')
        rc, last = py(os.path.join(HERE, 'compare_dialogs.py'), logs, ground_logs, *words, '--all',
                      out=os.path.join(out, f'dialogs-{name}.txt'))
        row(f'questions {name}', rc, last)
        rc, last = py(os.path.join(HERE, 'compare_screens.py'), logs, ground_logs, *words,
                      out=os.path.join(out, f'screens-{name}.txt'))
        row(f'screens {name}', rc, last)
        if aside:
            rc, last = py(os.path.join(HERE, 'compare_screens.py'), logs, ground_logs, *words, '--aside', aside,
                          out=os.path.join(out, f'screens-{name}-aside.txt'))
            row(f'screens {name}, {aside} set aside', rc, last)
        if family == 'keepassdx':
            rc, last = py(os.path.join(HERE, 'compare_classes.py'), fresh, ground,
                          out=os.path.join(out, 'classes.txt'))
            row('classes keepassdx', rc, last)
        if family == 'background':
            rc, last = py(os.path.join(HERE, 'compare_times.py'), fresh, ground, out=os.path.join(out, 'times.txt'))
            row('times background', rc, last)


def store(out, record, batches):
    """The k2a-store measurement's part: the product's readings of the files and the step logs' questions."""
    s, gs = os.path.join(record, 'k2a-store'), os.path.join(GROUND, 'k2a-store')
    if batches and 'k2a-store.txt' not in [os.path.basename(b) for b in batches]:
        return
    for label, f, g, more in (('reading k2a-store', 'read.txt', 'read.txt', ['--batch', 'k2a-store.txt']),
                              ('reading k2a-store source jobs', os.path.join('source', 'read.txt'),
                               os.path.join('source', 'read.txt'), [])):
        if not os.path.exists(os.path.join(s, f)):
            row(label, 0 if label.endswith('jobs') else 1, f'no {f}')
            continue
        rc, last = py(os.path.join(HERE, 'compare_read.py'), os.path.join(s, f), os.path.join(gs, g), *more,
                      out=os.path.join(out, label.replace(' ', '-') + '.txt'))
        row(label, rc, last)
    sc = os.path.join(out, 'store-scope.txt')
    r = subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'scope.py'), 'store', 'k2a-store.txt'],
                       capture_output=True, encoding='utf-8', check=True)
    with open(sc, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(r.stdout)
    rc, last = py(os.path.join(HERE, 'compare_dialogs.py'), os.path.join(s, 'logs'), os.path.join(gs, 'logs'),
                  '--scope', sc, out=os.path.join(out, 'questions-k2a-store.txt'))
    row('questions k2a-store', rc, last)


def checks(out, record, batches):
    for check, sub in CHECKS:
        target = os.path.join(out, f'check-{check}.txt')
        rc, last = py(os.path.join(A, 'checks', check + '.py'), '--root', os.path.join(record, sub), out=target)
        row(f'check {check}', rc, last)
        listed = os.path.join(HERE, 'expect', check.replace('_', '-') + '.txt')
        if not batches:
            rc, last = py(os.path.join(HERE, 'claims.py'), target, listed,
                          out=os.path.join(out, f'check-{check}-expected.txt'))
            row(f'check {check}, held to expect\\{os.path.basename(listed)}', rc, last)


def gone(log):
    with open(log, encoding='utf-8', errors='replace') as fh:
        return re.search(r'\| device unattended: \S+, pid ,', fh.read()) is not None


def repeats(out, record):
    """Each run of the record's `repeats\\` read in the place of the ground's run of its case: a copy
    of the ground's background part with that run's directory, step log, verdict lines and expect
    lines replaced by the repeat's under the case run's tag; then the background check over it,
    `compare_times.py`, and the comparisons held to the ground with that run alone expected. A run
    of E8's state whose process was gone at `unattended`, a crash, is read as well in the place of
    each ground run of the state that crashed so."""
    bg = os.path.join(GROUND, 'k2a-background')
    fresh = os.path.join(record, 'repeats', 'k2a-background')
    if not os.path.isdir(fresh) or not os.path.isdir(os.path.join(bg, 'logs', 'sync')):
        return
    crashed = sorted(f[:-4] for f in os.listdir(os.path.join(bg, 'logs', 'sync'))
                     if f.startswith('bg-d-amcon-') and gone(os.path.join(bg, 'logs', 'sync', f)))
    work = os.path.join(out, 'repeats')
    os.makedirs(work, exist_ok=True)
    for f in sorted(os.listdir(os.path.join(fresh, 'runs'))):
        if not re.search(REPEATS, f):
            continue
        t = next(c for rx, c in CASE_RUN if re.search(rx, f))
        places = [t] + ([c for c in crashed if c != t] if f.startswith('bg-d-amcon-') and gone(
            os.path.join(fresh, 'logs', 'sync', f + '.log')) else [])
        for t in places:
            d = os.path.join(SHORT, 'repeats', f'{f}-as-{t}')
            shutil.rmtree(d, ignore_errors=True)
            part = os.path.join(d, 'k2a-background')
            shutil.copytree(bg, part)
            shutil.rmtree(os.path.join(part, 'runs', t))
            shutil.copytree(os.path.join(fresh, 'runs', f), os.path.join(part, 'runs', t))

            def moved(text, f=f, t=t):
                return re.sub(re.escape(f) + r'(?!\d)', t, text)

            def put(path, text):
                with open(path, 'w', encoding='utf-8', newline='\n') as fh:
                    fh.write(text)
            with open(os.path.join(fresh, 'logs', 'sync', f + '.log'), encoding='utf-8') as fh:
                put(os.path.join(part, 'logs', 'sync', t + '.log'), moved(fh.read()))
            with open(os.path.join(part, 'logs', 'sverdicts.txt'), encoding='utf-8') as fh:
                held = [x for x in fh.read().splitlines() if x and not x.startswith(t + '/')]
            with open(os.path.join(fresh, 'logs', 'sverdicts.txt'), encoding='utf-8') as fh:
                mine = [moved(x) for x in fh.read().splitlines() if x.startswith(f + '/')]
            put(os.path.join(part, 'logs', 'sverdicts.txt'), '\n'.join(held + mine) + '\n')
            if os.path.exists(os.path.join(fresh, 'logs', f'expect-{f}.txt')):
                with open(os.path.join(fresh, 'logs', f'expect-{f}.txt'), encoding='utf-8') as fh:
                    put(os.path.join(part, 'logs', f'expect-{t}.txt'), moved(fh.read()))
            scope = os.path.join(d, 'scope.txt')
            put(scope, f'expect runs/{t}/*\nexpect logs/sync/{t}.log\nkey logs/sverdicts.txt:{t}/*\n')
            for label, tool, args in (
                    ('k2a_background', os.path.join(A, 'checks', 'k2a_background.py'), ['--root', part]),
                    ('times', os.path.join(HERE, 'compare_times.py'), [part, bg]),
                    ('dumps', os.path.join(HERE, 'compare_dumps.py'), [part, bg, '--scope', scope]),
                    ('dumps-reads', os.path.join(HERE, 'compare_dumps.py'), [part, bg, '--scope', scope, '--reads']),
                    ('questions', os.path.join(HERE, 'compare_dialogs.py'),
                     [os.path.join(part, 'logs'), os.path.join(bg, 'logs'), '--scope', scope, '--all']),
                    ('screens', os.path.join(HERE, 'compare_screens.py'),
                     [os.path.join(part, 'logs'), os.path.join(bg, 'logs'), '--scope', scope])):
                rc, last = py(tool, *args, out=os.path.join(work, f'{f}-as-{t}-{label}.txt'))
                row(f'repeat {f} as {t} {label}', rc, last)


def main(argv):
    global SHORT
    out, record = os.path.abspath(argv[0]), argv[1]
    record = GROUND if record == 'ground' else os.path.abspath(record)
    batches = []
    i = 2
    while i < len(argv):
        if argv[i] == '--batch':
            b = argv[i + 1]
            batches.append(b if os.path.exists(b) else os.path.join(HERE, 'batches', b))
            i += 2
        else:
            raise SystemExit(f'no such option {argv[i]}')
    os.makedirs(out, exist_ok=True)
    SHORT = tempfile.mkdtemp(prefix='reread-')
    try:
        parts(out, record, batches)
        store(out, record, batches)
        checks(out, record, batches)
        repeats(out, record)
    finally:
        shutil.rmtree(SHORT, ignore_errors=True)
    with open(os.path.join(out, 'summary.txt'), 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(rows) + '\n')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
