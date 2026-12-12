# cspell:ignore dxmf dxext kpdx kpd
"""Holds every claim of `papers\\ground\\measured-bins.md` about the phone programs to the ground:
written on the branch.

What is checked is what the emulator's cases of `batches\\*-bins*.txt` left under `ground\\bins\\`: each
case's step log (`logs\\runs\\<program>\\<tag>.log`) and the reading of every file the cases pulled,
`read.txt`, which `spikes\\storage\\probes\\store-as-a-whole\\probe\\bins_phone.py read` wrote over the
part and the bases it made (RUN.md 5.4), with the session's run log beside the part
(`ground\\sessions\\<session>.log`). Each claim below is a cell of a table of the paper's phone
sections, or a number of the prose around a table, named by its section; the check states it over the
lines that decide it, prints `holds` or `DOES NOT HOLD` with those lines, and exits 0 when exactly
the claims listed in `scripts\\expect\\bins.txt` do not hold.

    uv run --no-project python -I -X utf8 spikes\\storage\\android\\checks\\bins.py [-v] [--root <dir>]
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import expected

GROUND = os.path.join(HERE, '..', 'ground', 'bins')
BATCHES = os.path.join(HERE, '..', 'scripts', 'batches')
PROGS = {'bn-k2a-stamp': 'k2a', 'bn-k2a': 'k2a-sy', 'bn-dx-stamp': 'kpdx', 'bn-dxmf': 'kpdx', 'bn-dxext': 'kpdx',
         'bn-kpd-stamp': 'kpd'}
KINDS = {'k2a': 'Keepass2Android Synchronize', 'mf': 'KeePassDX Merge from', 'ext': 'KeePassDX external change'}


def read(path):
    with open(path, encoding='utf-8') as fh:
        return [x.rstrip('\r\n') for x in fh]


class Log:
    def __init__(self, path):
        self.path = path
        self.lines = read(path) if os.path.exists(path) else []

    def rc(self):
        got = [x for x in self.lines if x.startswith('### case rc=')]
        return int(re.match(r'### case rc=(\d+)', got[-1]).group(1)) if got else None

    def dialogs(self):
        """Each dialog the case listed: {'alertTitle': ..., 'message': ..., 'button1': ...}, in order."""
        out, cur = [], None
        for x in self.lines:
            m = re.match(r"^\[\S+\]   dialog (\w+): '(.*)'$", x)
            if m:
                if m.group(1) == 'alertTitle' or cur is None:
                    cur = {}
                    out.append(cur)
                cur[m.group(1)] = m.group(2)
            elif re.match(r'^\[\S+\] \S+:\d+ ', x):
                cur = None
        return out


class Reading:
    """read.txt as blocks: a stamp case's base line and file lines, a design case's lines, the tallies."""

    def __init__(self, path):
        self.lines = read(path)
        self.stamps, self.cases, self.tally, self.records = {}, {}, {}, None
        cur = None
        for x in self.lines:
            m = re.match(r'^-- (\S+)(?: \(case rc=(\S+)\))?[:;] ?(.*)$', x)
            if m:
                cur = {'tag': m.group(1), 'rc': m.group(2), 'head': m.group(3), 'lines': []}
                (self.stamps if '-stamp-' in m.group(1) else self.cases)[m.group(1)] = cur
                continue
            m = re.match(r'^   (Keepass2Android Synchronize|KeePassDX Merge from|KeePassDX external change)\s+'
                         r'(with the second item|without the second item|in all:)\s*(\S*)\s+(\d+) closed, (\d+) open'
                         r'(?:, (\d+) wrote nothing)?$', x)
            if m:
                key = (m.group(1), m.group(2), m.group(3))
                self.tally[key] = (int(m.group(4)), int(m.group(5)), int(m.group(6) or 0))
                cur = None
                continue
            m = re.match(r'^   (\d+) merged files, (\d+) entries in all: (\d+) missing, (\d+) failing the check, '
                         r'(\d+) that', x)
            if m:
                self.records = tuple(int(g) for g in m.groups())
                continue
            if x.startswith('== '):
                cur = None
            elif cur is not None and x.startswith('   '):
                cur['lines'].append(x.strip())

    def file_line(self, tag, name):
        """A stamp case's line of the file `name` (after-first-delete, ...), or None."""
        s = self.stamps.get(tag)
        return next((x for x in s['lines'] if x.startswith(name + ':')), None) if s else None

    def merged(self, tag):
        c = self.cases.get(tag)
        return next((x for x in c['lines'] if x.startswith('the merged file:')), None) if c else None

    def verdict(self, tag):
        c = self.cases.get(tag)
        if not c:
            return None
        if any(x.startswith('the merge wrote nothing') for x in c['lines']):
            return 'none'
        got = next((x for x in c['lines'] if x.startswith('after a write in each copy:')), '')
        m = re.match(r'after a write in each copy: (open|closed):', got)
        return m.group(1) if m else None


def batch_cases(name):
    """(case, tag, opened, VARS) of a batch file's lines."""
    out = []
    path = os.path.join(BATCHES, name)
    for x in read(path):
        if not x.strip() or x.startswith('#'):
            continue
        w = x.split()
        out.append((w[0], w[3], w[1], dict(v.split('=', 1) for v in w[4:] if '=' in v)))
    return out


class Ctx:
    def __init__(self, root):
        self.root = root
        self.reading = Reading(os.path.join(root, 'read.txt'))
        self.logs = {}

    def log(self, case, tag):
        p = os.path.join(self.root, 'logs', 'runs', PROGS[case], tag + '.log')
        if p not in self.logs:
            self.logs[p] = Log(p)
        return self.logs[p]


CLAIMS = []


def claim(cid, where, text):
    def wrap(fn):
        CLAIMS.append((cid, where, text, fn))
        return fn
    return wrap


def all_of(*checks):
    notes = []
    for ok, note in checks:
        notes.append(note)
        if not ok:
            return False, note
    return True, '; '.join(n for n in notes if n)[:300]


def check(cond, note_ok, note_bad=None):
    return (True, note_ok) if cond else (False, note_bad or ('not: ' + note_ok))


# ------------------------------------------------------------------ the claims

def stamp_line(tag, name, named, stamp, made=None):
    """A stamp case's file `name`: the group RecycleBinUuid names, RecycleBinChanged (`T0`, the base's,
    or `moment`, a moment during the case), and the bin the delete made, `"<name>" icon <n>`."""
    def fn(x):
        line = x.reading.file_line(tag, name)
        if line is None:
            return False, f'{tag}: no file {name} read'
        when = r'T0' if stamp == 'T0' else r'\d\d:\d\d:\d\d \(during the case\)'
        ok = re.match(rf'{name}: RecycleBinUuid {re.escape(named)}, RecycleBinChanged {when}, ', line) is not None
        if made:
            ok = ok and f'{named} {made} under the root' in line
        return check(ok, line)
    return fn


def merged(tag, kept, *holds):
    """A merge case's merged file: the bin it names, and each fragment of what each bin of either copy
    became (`b a group holding NB`)."""
    def fn(x):
        line = x.reading.merged(tag)
        if line is None:
            return False, f'{tag}: no merged file read'
        ok = line.startswith(f'the merged file: bin {kept} changed ') and all(h in line for h in holds)
        return check(ok, line)
    return fn


def verdict(tag, want):
    def fn(x):
        got = x.reading.verdict(tag)
        c = x.reading.cases.get(tag, {})
        return check(got == want, f'{tag}: {got}: ' + next((y for y in c.get('lines', [])
                                                             if y.startswith('after a write')), ''))
    return fn


def ended(batch, rc=0):
    """Every case of the batch ran to its end with the exit `rc`, by its step log."""
    def fn(x):
        got = {tag: x.log(case, tag).rc() for case, tag, _o, _v in batch_cases(batch)}
        bad = {t: r for t, r in got.items() if r != rc}
        return check(not bad, f'{len(got)} cases of {batch}, every one rc={rc}', f'not rc={rc}: {bad}')
    return fn


def tally(word, form, cell, closed, opened, none=0):
    def fn(x):
        got = x.reading.tally.get((word, form, cell))
        return check(got == (closed, opened, none), f'{word} {form} {cell}: {got}')
    return fn


def asked(case, tag, want):
    """The dialogs a case's step log listed, by title, message and buttons, in order."""
    def fn(x):
        got = [(d.get('alertTitle'), d.get('message', ''), tuple(d.get(b) for b in ('button3', 'button2', 'button1')
                                                                 if d.get(b)))
               for d in x.log(case, tag).dialogs()]
        ok = len(got) == len(want) and all(g[0] == w[0] and re.search(w[1], g[1]) and g[2] == w[2]
                                           for g, w in zip(got, want, strict=False))
        return check(ok, f'{tag}: {got}')
    return fn


# 3.1: each stamp case's files, (tag, file, the group RecycleBinUuid names, RecycleBinChanged, the bin made)
STAMP_FILES = [
    ('bn-k2a-stamp-nobin', 'after-first-delete', 'new group 1', 'T0', '"Recycle Bin" icon 43'),
    ('bn-k2a-stamp-nobin', 'after-bin-deleted', 'new group 1, which the file does not hold', 'T0', None),
    ('bn-k2a-stamp-nobin', 'after-second-delete', 'new group 2', 'T0', '"Recycle Bin" icon 43'),
    ('bn-k2a-stamp-purged', 'after-first-delete', 'new group 1', 'T0', '"Recycle Bin" icon 43'),
    ('bn-kpd-stamp-nobin', 'after-first-delete', 'new group 1', 'T0', '"RecycleBin" icon 43'),
    ('bn-kpd-stamp-purged', 'after-first-delete', 'new group 1', 'T0', '"RecycleBin" icon 43'),
]
for _t, _f, _n, _s, _m in STAMP_FILES:
    _p = 'k2a' if _t.startswith('bn-k2a') else 'kpd' if _t.startswith('bn-kpd') else 'dx'
    claim(f'3.1-{_p}-{_t.rsplit("-", 1)[1]}-{_f}', '3.1',
          f'{_t} {_f}: RecycleBinUuid {_n}, RecycleBinChanged {_s}' + (f', {_m} made' if _m else ''))(
        stamp_line(_t, _f, _n, _s, _m))

RECYCLE = (r'^Do you want to delete the selected elements permanently\? Press No to recycle\. ',
           ('Cancel', 'No', 'Yes'))
PERMANENT = (r'^Do you want to delete the selected elements permanently\? \(', ('Cancel', 'Yes'))
claim('3.1-k2a-nobin-asked', '3.1', 'Keepass2Android asks "Delete permanently?" at each delete, offering No to '
      'recycle where the node can go to the bin, and not at the bin itself')(
    asked('bn-k2a-stamp', 'bn-k2a-stamp-nobin', [('Delete permanently?',) + RECYCLE,
                                                 ('Delete permanently?',) + PERMANENT,
                                                 ('Delete permanently?',) + RECYCLE]))
claim('3.1-k2a-purged-asked', '3.1', 'the same where RecycleBinUuid names a group the file does not hold')(
    asked('bn-k2a-stamp', 'bn-k2a-stamp-purged', [('Delete permanently?',) + RECYCLE]))
claim('3.1-kpd-asked', '3.1', 'KeePassDroid asks nothing at its delete')(
    lambda x: all_of(*(asked('bn-kpd-stamp', t, [])(x) for t in ('bn-kpd-stamp-nobin', 'bn-kpd-stamp-purged'))))

# 3.3 and 4.4: each merge case, (tag, the bin the merged file names, what the other bins became, the cell)
K2A = 'Keepass2Android Synchronize'
WITHOUT, WITH = 'without the second item', 'with the second item'
MERGES = [
    ('bn-k2a-2kkx-0', 'a', ('b a group holding NB',), 'closed'),
    ('bn-k2a-2kkx-1', 'b', ('a a group holding NA',), 'closed'),
    ('bn-k2a-2kxx-0', 'b', ('a a group holding NA',), 'closed'),
    ('bn-k2a-2kxx-1', 'b', ('a a group holding NA',), 'closed'),
    ('bn-k2a-3x-0', '-', ('a gone',), 'closed'),
    ('bn-k2a-3x-1', '-', ('a gone',), 'closed'),
    ('bn-k2a-3w-0', '-', ('0 gone',), 'closed'),
    ('bn-k2a-3w-1', '-', ('0 gone',), 'closed'),
    ('bn-k2a-4ax-0', 'a', ('b a group holding NB',), 'open'),
    ('bn-k2a-4ax-1', 'b', ('a a group holding NA',), 'open'),
    ('bn-k2a-4aw-0', '0', ('0 the bin holding NA,NB',), 'closed'),
    ('bn-k2a-4aw-1', '0', ('0 the bin holding NA,NB',), 'closed'),
    ('bn-k2a-4bx-0', 'a', ('b a group holding NB',), 'open'),
    ('bn-k2a-4bx-1', 'b', ('a a group holding NA',), 'closed'),
    ('bn-k2a-4bw-0', '0', ('0 the bin holding NA,NB',), 'closed'),
    ('bn-k2a-4bw-1', '0', ('0 the bin holding NA,NB',), 'closed'),
    ('bn-k2a-4dx-0', 'b', ('b the bin holding nothing', 'c a group holding NB'), 'closed'),
    ('bn-k2a-4dx-1', 'c', ('b a group holding nothing', 'c the bin holding NB'), 'closed'),
    ('bn-k2a-4dw-0', 'a', ('a the bin holding nothing', 'b a group holding NB'), 'closed'),
    ('bn-k2a-4dw-1', 'b', ('a a group holding nothing', 'b the bin holding NB'), 'closed'),
    ('bn-k2a-4ex-0', 'b', ('b the bin holding NB', 'c a group holding nothing'), 'closed'),
    ('bn-k2a-4ex-1', 'c', ('b a group holding nothing', 'c the bin holding NB'), 'closed'),
    ('bn-k2a-4ew-0', 'a', ('a the bin holding NB', 'b a group holding nothing'), 'closed'),
    ('bn-k2a-4ew-1', 'b', ('a a group holding nothing', 'b the bin holding NB'), 'closed'),
]
for _t, _k, _h, _v in MERGES:
    _c = _t[len('bn-'):]
    claim(f'3.3-{_c}', '3.3', f'{_t}: the merged file names bin {_k}; ' + '; '.join(_h))(merged(_t, _k, *_h))
    claim(f'4.4-{_c}', '4.4', f'{_t}: {_v} after a write of the plugin\'s own in each copy')(verdict(_t, _v))
claim('3.3-k2a-cache', '3.3', 'Keepass2Android\'s cache is the same file as the server\'s after every merge')(
    lambda x: check(all(any(y.endswith('the cache the same file') for y in x.reading.cases[t]['lines'])
                        for t, *_r in MERGES if t.startswith('bn-k2a-')), 'every Keepass2Android case'))
for _form, _cell, _closed, _open in (
        (WITHOUT, '2kk', 2, 0), (WITHOUT, '2kx', 2, 0), (WITHOUT, '3', 2, 0), (WITHOUT, '4a', 0, 2),
        (WITHOUT, '4b', 1, 1), (WITHOUT, '4d', 2, 0), (WITHOUT, '4e', 2, 0), (WITH, '3', 2, 0), (WITH, '4a', 2, 0),
        (WITH, '4b', 2, 0), (WITH, '4d', 2, 0), (WITH, '4e', 2, 0)):
    claim(f'4.4-k2a-{"w" if _form == WITH else "x"}-{_cell}', '4.4',
          f'{K2A}, {_form}, cell {_cell}: {_closed} closed, {_open} open')(tally(K2A, _form, _cell, _closed, _open))
claim('4.4-k2a-all', '4.4', f'{K2A} in all: 21 closed, 3 open')(tally(K2A, 'in all:', '', 21, 3))
claim('4.4-k2a-asked', '4.4', 'every Keepass2Android merge case met "Merge changes?" at its save')(
    lambda x: check(all(any(d.get('alertTitle') == 'Merge changes?' for d in x.log('bn-k2a', t).dialogs())
                        for t, *_r in MERGES if t.startswith('bn-k2a-')), 'every Keepass2Android case'))

# The records, and the cases' ends.
claim('4.4-records', '4.4', 'the store\'s entries of either copy arrive intact in every merged file: 24 files, '
      '162 entries, none missing, none failing its check, none from elsewhere')(
    lambda x: check(x.reading.records == (24, 162, 0, 0, 0), f'{x.reading.records}'))
claim('sessions-k2a', '5.5', 'every case of k2a-bins.txt ended rc=0')(ended('k2a-bins.txt'))
claim('sessions-kpd', '5.5', 'every case of kpd-bins.txt ended rc=0')(ended('kpd-bins.txt'))


def main(argv):
    root = GROUND
    if '--root' in argv:
        root = os.path.abspath(argv[argv.index('--root') + 1])
    x = Ctx(root)
    known = expected.known('bins', [c[0] for c in CLAIMS])
    bad = []
    for cid, _where, text, fn in CLAIMS:
        try:
            ok, note = fn(x)
        except (OSError, IndexError, ValueError, AttributeError, TypeError, KeyError) as e:
            ok, note = False, f'cannot check: {type(e).__name__}: {e}'
        if not ok:
            bad.append(cid)
        print(f'{"holds" if ok else "DOES NOT HOLD":<15} {cid:<24} {text[:150]}')
        if not ok or '-v' in argv:
            print(f'{"":15} {note[:400]}')
    unexpected = set(bad) - known
    missing = known - set(bad)
    print(f'== {len(CLAIMS)} claims, {len(CLAIMS) - len(bad)} hold, {len(bad)} do not: ' + (', '.join(bad) or 'none'))
    if unexpected or missing:
        print(f'== UNEXPECTED: {sorted(unexpected)}; listed in scripts\\expect\\bins.txt but held: '
              f'{sorted(missing)}')
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
