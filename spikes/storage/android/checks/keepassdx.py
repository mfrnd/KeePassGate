"""Holds every table of `papers\\ground\\measured-keepassdx.md` to the ground: written on the branch.

What is checked is what the emulator's cases left in the ground's KeePassDX part,
`ground\\keepassdx\\`: the dumps of the given files (`base\\`), the read-back of every file the
program left (`runs\\`, `B\\`), the synchronizations into KeePass (`sync\\`, `expect\\`), the step
logs (`logs\\`), the batch summary and `final-verdicts.txt`, and the run logs of the sessions the
cases ran in (`ground\\sessions\\`). Each claim below is one cell of a table, or one number of the
prose around it, named by its section and case; the check states it over the lines that decide it,
prints `holds` or `DOES NOT HOLD` with those lines, and exits 0 when exactly the claims listed in
`scripts\\expect\\keepassdx.txt` do not hold.

These readings are this checker's, not the paper's, and are applied everywhere:

- "item lines" are a dump's lines but its first (the file's hash) and its raw-file lines (`R` and
  `X`), a parent line without the parent's name, which a rename of the parent changes; "every
  line as given" and "nothing else changed" compare item lines, and the raw file is compared on its
  own where a cell names it;
- a time "moved" is a time of the run's own day, where the base holds 2026-11-01: a day the step
  logs begin on, 2026-12-08 for the ground and a run's own for another record;
- in the chains, what showing a node changes (a group's access time, an entry's access time and
  usage count) is set aside where a cell names no such change, since a step opens groups on its
  way to the node it changes; where a cell names the change, it is checked;
- a time from a press to a write is the `waitchange` line's where the case waits for the write,
  and else the written file's time against the press: the harness logs a press after making it,
  and the device's clock is set to the host's to the second at each load;
- a merge of the main pair that never ended leaves the file as it was before the answer: the open
  copy after "Merge from ...", the arriving copy pushed over it before Merge data; a run is of that
  class when its file is that copy line for line, and ended otherwise, as `compare_classes.py`
  reads it;
- a file of KDBX 3.1 holds no `SettingsChanged`, so its dumps' `M settingsChanged` lines answer the
  moment of reading and are compared without it;
- a merge's items (which copy's password, which group, which record) are read off the dump by the
  rules of the probe's `mverdict` (`probe\\keepassdx\\DX.cs`), and the verdict lines the layout wrote
  are held to that reading of the dumps they name, so that both stand on the dumps;
- "the phone's entry" is the entry with an identifier no base fixes, printed `~...`;
- a case's runs are the run directories and logs the batch summary gives that case; a run whose
  file has no read-back is held to its log's hash where the log decides the cell.

`-v` prints the lines behind every claim, `--reads` the ground's files each claim read (the swap
test runs it so), and `--root` points it at another record of the same layout.

    uv run --no-project python -I -X utf8 spikes\\storage\\android\\checks\\keepassdx.py [-v] [--reads] [--root <dir>]
"""
# cspell:ignore mverdict owverdict kpdx keepassdx HNEST HNESTa HNESTe HNESTg HHIST HHISTa HATT
# cspell:ignore HATTa HATTo HATTrev HNESTrev DXMFPD DXSAVE DXAES DXEDIT DRV DRT extm extr exts
# cspell:ignore Kunzisoft kunzisoft logcat apksigner unk Argon2d Argon2id libre roundtrip noauto
# cspell:ignore inplace UNKNOWNMETA KPGUnknownMeta NPh XMLMalformedDatabaseException Rijndael
# cspell:ignore endXmlElement DatabaseInputKDBX nochange nocd typepw dumm setup_check tapuntil
# cspell:ignore gparent rlog readback readbacks apk
import os
import re
import sys
from collections import Counter
from datetime import UTC, datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import expected

GROUND = os.path.join(HERE, '..', 'ground', 'keepassdx')
MD5PAIR = os.path.join(HERE, '..', 'md5pair', 'recorded', 'md5pair.log')

# The days the cases ran on, read off their step logs' first lines when a record is read
# (`run_days`): 2026-12-08 for the ground, a run's own days for another record.
RUN_DAY = ('2026-12-08',)
# The session run logs of the ground's KeePassDX cases (`ground\\sessions\\`): the pins, the emulator.
SESSIONS = ('g2', 'g3', 'again')
# The sessions that drive Keepass2Android as well (section 8.2, and the first measurement's in g2).
K2A_SESSIONS = ('g2', 'again')
DIALOG_HEAD = 'The information contained in your database has been modified outside the app.'
DIALOG_TAIL = ('Merge the data, overwrite the external modifications by saving the database or reload '
               'it with the latest changes.')
RELOAD = 'Reloading the database will delete the locally modified data.'
PROGRESS = ("text='Loading database\u2026'", "text='Decrypting database content\u2026'")
STAMP = '%Y-%m-%dT%H:%M:%S'
BASE_RECORDS = ('AD1', 'AD2', 'PA1', 'PA2', 'GR1', 'GR2', 'LF1', 'RA1', 'RT1', 'RV1', 'PR1', 'WD1', 'MK1',
                'MK2', 'MR')


# The files the claim being checked has read, for `--reads`, which the swap test uses to know which
# claims a swapped file must make fail.
READS = set()


def read(path):
    READS.add(os.path.abspath(path))
    with open(path, encoding='utf-8') as fh:
        return [x.rstrip('\r\n') for x in fh]


class Dump:
    def __init__(self, path):
        lines = read(path)
        self.path = path
        self.head = lines[0] if lines and lines[0].startswith('# file') else ''
        self.lines = lines[1:] if self.head else lines

    def get(self, rx):
        r = re.compile(rx)
        return [x for x in self.lines if r.search(x)]

    def has(self, rx):
        return bool(self.get(rx))

    def one(self, rx, group=1):
        got = [re.search(rx, x) for x in self.lines]
        got = [m for m in got if m]
        return got[0].group(group) if got else None

    @property
    def items(self):
        """The item lines, a parent line without the parent's name, which a rename of the parent changes."""
        return [re.sub(r'^([EG] \S+(?: H\S+)? parent \S+) \(.*\)$', r'\1', x) for x in self.lines
                if not x.startswith(('R ', 'X '))]

    @property
    def raw(self):
        return [x for x in self.lines if x.startswith(('R ', 'X '))]

    @property
    def sha(self):
        m = re.search(r'sha256=(\w+)', self.head)
        return m.group(1) if m else None

    @property
    def size(self):
        m = re.search(r'size=(\d+)', self.head)
        return int(m.group(1)) if m else None


def delta(a, b, which='items'):
    """Lines of a not in b, and of b not in a, as two lists."""
    x, y = Counter(getattr(a, which)), Counter(getattr(b, which))
    return sorted((x - y).elements()), sorted((y - x).elements())


def stamp(text, fmt):
    """A time read as UTC (or, for the dialog's local times, as a time of no zone held in UTC)."""
    return datetime.strptime(text, fmt).replace(tzinfo=UTC)


def utc(text):
    """A device time as the logs print it, `2026-11-16 11:42:29.000000000 +0100`, in UTC."""
    m = re.match(r'(\d{4}-\d\d-\d\d) (\d\d:\d\d:\d\d)\.(\d+) ([+-])(\d\d)(\d\d)', text)
    t = stamp(m.group(1) + 'T' + m.group(2), STAMP)
    t += timedelta(microseconds=int((m.group(3) + '000000')[:6]))
    off = timedelta(hours=int(m.group(5)), minutes=int(m.group(6)))
    return t - off if m.group(4) == '+' else t + off


def at(line):
    m = re.match(r'^\[(\S+)Z\]', line)
    return stamp(m.group(1)[:23], STAMP + '.%f') if m else None


class Log:
    def __init__(self, path):
        self.path = path
        self.lines = read(path)

    def find(self, rx, start=0):
        r = re.compile(rx)
        for i in range(max(start, 0), len(self.lines)):
            if r.search(self.lines[i]):
                return i
        return -1

    def all(self, rx):
        r = re.compile(rx)
        return [i for i, x in enumerate(self.lines) if r.search(x)]

    def step(self, rx, start=0):
        return self.find(r'^\[[^]]+\] \S+\.flow:\d+ ' + rx, start)

    @property
    def first(self):
        return self.lines[0] if self.lines else ''

    def rc(self):
        got = [x for x in self.lines if x.startswith('### flow rc=')]
        return got[-1] if got else ''

    def ok(self):
        return self.rc().startswith('### flow rc=0') and not self.failed()

    def failed(self):
        return [x for x in self.lines if 'FAILED' in x]

    def messages(self):
        """Every dialog message, with its line and the buttons logged after it."""
        out = []
        for i in self.all(r"  dialog message: '"):
            msg = re.search(r"dialog message: '(.*)'$", self.lines[i]).group(1)
            buttons = {}
            for x in self.lines[i + 1:i + 4]:
                m = re.search(r"  dialog (button\d): '(.*)'$", x)
                if m:
                    buttons[m.group(1)] = m.group(2)
            out.append((i, msg, buttons))
        return out

    def outside(self):
        return [d for d in self.messages() if d[1].startswith(DIALOG_HEAD)]

    def replace(self):
        b = self.find(r'\| replace: before ')
        a = self.find(r'\| replace: after ')
        if b < 0 or a < 0:
            return None
        rb = re.search(r'before (\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+)', self.lines[b])
        ra = re.search(r'after  (\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+) \(mode (\w+), from (\S+)\.kdbx\)',
                       self.lines[a])
        return {'at': a, 'before_mtime': rb.group(2), 'before_sha': rb.group(3), 'size': int(ra.group(1)),
                'mtime': ra.group(2), 'sha': ra.group(3), 'mode': ra.group(4), 'from': ra.group(5)}

    def device(self, name=None):
        got = [x for x in self.lines if x.startswith('device ') and (name is None or x.startswith('device ' + name + ' '))]
        if not got:
            return None
        m = re.search(r'sha256 (\w+)(?: (\d+) bytes, mtime (\S+ \S+ \S+))?', got[-1])
        return {'sha': m.group(1), 'size': int(m.group(2)) if m.group(2) else None, 'mtime': m.group(3)}

    def mtime(self, name):
        """The mtime of a file as the last `ls -l` of the log lists it."""
        got = [x for x in self.lines if re.search(r'^-rw\S* .* ' + re.escape(name) + '$', x)]
        if not got:
            return None
        m = re.search(r' (\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d+ [+-]\d{4}) ', got[-1])
        return utc(m.group(1)) if m else None

    def waits(self):
        return [x for x in self.lines if '  waitchange: ' in x]

    def samples(self):
        """{seconds after the answer: (%CPU, CPU time) of the KeePassDX process}: the hang routine's
        samples (`log <n> s after OK`, then `top`) and the bounded watch's (`watch <n> s: ...`, then
        the process's line)."""
        out = {}
        for i, y in enumerate(self.lines):
            m = re.search(r'flow:\d+ log (\d+) s after OK$', y) or re.search(r'\]   watch (\d+) s: the screen in front', y)
            if not m:
                continue
            j = self.find(r'\s\d+\s+\S+\s+[\d.]+\s+[RSD]\s+\S+\s+com\.kunzisoft\.keepass\.libre\s*$', i)
            if j > 0:
                w = self.lines[j].split('|')[-1].split()
                out[int(m.group(1))] = (float(w[2]), w[4])
        return out

    def cpu(self):
        """{seconds after the answer: %CPU of the KeePassDX process} of `samples`."""
        return {k: v[0] for k, v in self.samples().items()}

def all_of(*checks):
    notes = []
    for ok, note in checks:
        notes.append(note)
        if not ok:
            return False, note
    return True, '; '.join(n for n in notes if n)[:400]


def check(cond, note_ok, note_bad=None):
    return (True, note_ok) if cond else (False, note_bad or ('not: ' + note_ok))


# What showing a node changes: a group's access time, an entry's access time and usage count. The
# chains set these aside where a cell names no such change, since a step opens groups on its way to
# the node it changes.
SHOWN = r'^(G \S+ t\.accessed |E \S+ (t\.accessed|usage) )'


def only(a, b, allowed, label='', aside=None):
    """Every item line differing between a and b matches allowed (or aside, a reading of this checker)."""
    gone, new = delta(a, b)
    rx = re.compile(allowed) if allowed else None
    ax = re.compile(aside) if aside else None
    bad = [x for x in gone + new if not (rx and rx.search(x)) and not (ax and ax.search(x))]
    return check(not bad, f'{label}{len(gone) + len(new)} item lines differ, all of them as named',
                 '{}also differs: {}'.format(label, ' | '.join(x[:110] for x in bad[:4])))


def same_items(a, b, but='', label=''):
    return only(a, b, but or None, label)


def moved(d, rx):
    """The value of the time a line matching rx holds, and whether it is of the run's day."""
    v = d.one(rx + r'(\S+)$')
    return v, bool(v and v.startswith(RUN_DAY))


# ------------------------------------------------------------------ the merge reading (mverdict)

def is_entry(d, a):
    return d.has(rf'^E {re.escape(a)} parent ')


def rec(d, a):
    return d.has(rf'^D {re.escape(a)} \d')


def parent(d, a):
    return d.one(rf'^E {re.escape(a)} parent (\S+) ')


def gparent(d, a):
    return d.one(rf'^G {re.escape(a)} parent (\S+) ')


def value(d, a, field):
    return d.one(rf'^E {re.escape(a)} S {field} p=\d "(.*)"$')


def where(d, a):
    return 'in ' + parent(d, a) if is_entry(d, a) else 'absent'


def pw_state(d, a):
    if not is_entry(d, a):
        return 'absent' + (' (record)' if rec(d, a) else ' (no record)')
    cur = value(d, a, 'Password')
    hist = []
    for x in d.get(rf'^E {re.escape(a)} H\S+ S Password p=\d "'):
        v = re.search(r'"(.*)"$', x).group(1)
        if v != cur and v not in hist:
            hist.append(v)
    return cur + ' in ' + parent(d, a) + (' [history: ' + ','.join(hist) + ']' if hist else '') + \
        (' (record too)' if rec(d, a) else '')


def group_state(d, a):
    r = ', record' if rec(d, a) else ', no record'
    p = gparent(d, a)
    return ('absent' if p is None else 'under ' + p) + r


class Keys:
    """The custom data keys DESK adds to B41: the revocation c3's, PR2's and WD2's."""

    def __init__(self, base, desk):
        added = [re.match(r'^M CD (\S+) ', x).group(1) for x in delta(base, desk)[1] if x.startswith('M CD ')]
        self.revoked = [k for k in added if k.startswith('KPG.Revoked.')]
        self.removed = [k for k in added if k.startswith('KPG.ProfileRemoved.')]
        self.withdrawn = [k for k in added if k.startswith('KPG.Withdrawn.')]


def key(d, k):
    return bool(k) and d.has(rf'^M CD {re.escape(k[0])} = ')


def mverdict(d, keys):
    """The probe's `mverdict` lines but the deletion order, which a sorted dump cannot give."""
    def user(a):
        return value(d, a, 'UserName') if is_entry(d, a) else '-'
    out = [
        ('RV2 revocation entry', where(d, 'RV2')),
        ('RV2 key KPG.Revoked.c3', 'present' if key(d, keys.revoked) else 'ABSENT'),
        ('RV2 record DRV2', 'present' if rec(d, 'DRV2') else 'ABSENT'),
        ('AD3 admission entry', where(d, 'AD3')),
        ('GR3 grant entry', where(d, 'GR3')),
        ('PR2 removal entry', where(d, 'PR2')),
        ('PR2 key', 'present' if key(d, keys.removed) else 'ABSENT'),
        ('WD2 withdrawal entry', where(d, 'WD2')),
        ('WD2 key', 'present' if key(d, keys.withdrawn) else 'ABSENT'),
        ('NewKey custom data', 'present' if d.has(r'^M CD KPG\.NewKey = ') else 'ABSENT'),
        ('DZ record (no entry)', 'present' if rec(d, 'DZ') else 'ABSENT'),
        ('X1 desk-deleted', pw_state(d, 'X1')),
        ('X2 desk-del, phone-later', pw_state(d, 'X2') + ' user=' + user('X2')),
        ('X3 phone-del, desk-later', pw_state(d, 'X3') + ' user=' + user('X3')),
        ('X4 phone-deleted', pw_state(d, 'X4')),
        ('P1 desk only', pw_state(d, 'P1')),
        ('P2 phone only', pw_state(d, 'P2')),
        ('Q1 desk older', pw_state(d, 'Q1')),
        ('Q2 desk newer', pw_state(d, 'Q2')),
        ('Q3 equal times', pw_state(d, 'Q3')),
        ('ND desk new', where(d, 'ND')),
        ('NPh phone new', where(d, 'NPh')),
        ('Y3 desk move PW->N', where(d, 'Y3') + ' prev=' + ((d.one(r'^E Y3 prev (\S+)$') or '-') if is_entry(d, 'Y3')
                                                            else '-')),
        ('Y4 desk->N, phone->G', where(d, 'Y4')),
        ('Y5 phone ->N, mod time', where(d, 'Y5')),
        ('Y6 phone ->N, no mod', where(d, 'Y6')),
        ('GD group desk-deleted', group_state(d, 'GD')),
        ('GD1 phone-later', pw_state(d, 'GD1')),
        ('NA tree desk-deleted', group_state(d, 'NA') + '; NB ' + group_state(d, 'NB') + '; NC ' +
         group_state(d, 'NC')),
        ('NA1 NB1 NC1', pw_state(d, 'NA1') + '; ' + pw_state(d, 'NB1') + '; ' + pw_state(d, 'NC1')),
        ('base records', ' '.join(a + ':' + ('y' if is_entry(d, a) else 'N') for a in BASE_RECORDS)),
        ('base keys', f"{len(d.get(r'^M CD KPG\.'))} KPG. keys"),
    ]
    dels = sorted(re.match(r'^D (\S+) ', x).group(1) for x in d.lines if re.match(r'^D (?!count )\S+ ', x))
    out.append(('deletion records', f"{len(dels)}: {' '.join(dels)}"))
    return dict(out)


def verdict_blocks(path):
    """{file name: {label: value}} of an mverdict output the layout wrote."""
    out, cur = {}, None
    for x in read(path):
        m = re.match(r'^== (\S+)$', x)
        if m:
            cur = out.setdefault(m.group(1), {})
            continue
        if cur is not None and x.startswith('  '):
            cur[x[2:30].rstrip()] = x[30:]
    return out


def owverdict(d, keys):
    rv, k, dr = is_entry(d, 'RV2'), key(d, keys.revoked), rec(d, 'DRV2')
    p1 = value(d, 'P1', 'Password') if is_entry(d, 'P1') else 'absent'
    x1gone, x1rec = not is_entry(d, 'X1'), rec(d, 'X1')
    if rv and k and dr and p1 == 'p1-desktop' and x1gone and x1rec:
        return 'KEPT'
    if not rv and not k and not dr and p1 == 'p1-old' and not x1gone and not x1rec:
        return 'LOST'
    return 'PARTLY'


def phone_titles(d):
    return sorted(re.search(r'"(.*)"$', x).group(1) for x in d.get(r'^E ~\S+ S Title p=\d "phone-'))


# ------------------------------------------------------------------ the ground

def run_days(root):
    """The days of the cases of the record at root: each step log's first line, `### <time> ...`,
    under logs\\ at any depth. A record holding only this measurement's console steps over the
    first measurement's files (item 8) has no step logs of its own: the days of the first
    measurement's part beside it, whose files item 8 read."""
    days = set()
    for where in (os.path.join(root, 'logs'), os.path.join(root, '..', 'logs')):
        for d, _, files in os.walk(where):
            for f in files:
                if f.endswith('.log'):
                    with open(os.path.join(d, f), encoding='utf-8', errors='replace') as fh:
                        m = re.match(r'^### (\d{4}-\d\d-\d\d)T', fh.readline())
                    if m:
                        days.add(m.group(1))
        if days:
            break
    return tuple(sorted(days))


class Ctx:
    def __init__(self, root):
        global RUN_DAY
        self.root = root
        self.cache = {}
        RUN_DAY = run_days(root) or RUN_DAY
        self.keys = Keys(self.base('B41'), self.base('DESK'))
        self.summaries = self.read_summaries()

    def path(self, *parts):
        return os.path.join(self.root, *parts)

    def dump(self, *parts):
        p = self.path(*parts)
        if p not in self.cache:
            d = Dump(p)
            want = self.named(parts)
            got = re.match(r'^# file (\S+) ', d.head)
            if want and (not got or got.group(1) != want):
                raise ValueError(f'{os.path.join(*parts)} names the file {got and got.group(1)}, not {want}')
            self.cache[p] = d
        READS.add(os.path.abspath(p))
        return self.cache[p]

    def named(self, parts):
        """The file a dump at this place must name on its first line: its own, or its label's input."""
        name = parts[-1]
        if name.endswith('.kdbx.dump.txt'):
            return name[:-len('.dump.txt')]
        if parts[0] == 'sync' and name in ('into-kp.dump.txt', 'into-phone.dump.txt', 'roundtrip.dump.txt'):
            return name[:-len('.dump.txt')] + '.kdbx'
        if parts[0] == 'sync' and name in ('phone.dump.txt', 'keepass.dump.txt'):
            inputs = read(self.path(*parts[:-1], 'inputs.txt'))[0]
            m = re.search(' ' + name[:-len('.dump.txt')] + r'=(\S+)', inputs)
            return m.group(1) if m else '-'
        return None

    def exists(self, *parts):
        return os.path.exists(self.path(*parts))

    def base(self, name):
        return self.dump('base', name + '.kdbx.dump.txt')

    def run(self, tag):
        return self.dump('runs', 'kpdx', tag, f'kpdx-{tag}.kdbx.dump.txt')

    def step(self, chain, name):
        return self.dump('runs', 'kpdx', chain, name + '.kdbx.dump.txt')

    def b(self, run, src=False):
        op = re.sub(r'-r\d+$', '', run)
        return self.dump('B', 'kpdx', run, 'kpdx-{}{}.kdbx.dump.txt'.format(op, '-src' if src else ''))

    def k2a(self, run):
        return self.dump('runs', 'k2a', run, f'k2a-{run}.kdbx.dump.txt')

    def back(self, label, which='phone'):
        return self.dump('sync', label, which + '.dump.txt')

    def expect(self, name, opened, arriving):
        return self.dump('expect', name, f'kp-{opened}-open-{arriving}-arriving.kdbx.dump.txt')

    def log(self, *parts):
        p = self.path('logs', *parts)
        if p not in self.cache:
            self.cache[p] = Log(p)
        READS.add(os.path.abspath(p))
        return self.cache[p]

    def rlog(self, tag):
        return self.log('runs', 'kpdx', tag + '.log')

    def blog(self, run):
        return self.log('B', 'kpdx', run + '.log')

    def readback(self, tag):
        """A run's file as read back: its run directory's dump, else its synchronize label's."""
        if self.exists('runs', 'kpdx', tag, f'kpdx-{tag}.kdbx.dump.txt'):
            return self.run(tag)
        label = f'back-{tag}-kpdx-{tag}'
        if self.exists('sync', label, 'phone.dump.txt'):
            return self.back(label)
        return None

    def read_summaries(self):
        out = {}
        # A record holding only the measurement's console steps over another part's files (item 8
        # over the first measurement's) has no step logs and no summary.
        if not os.path.isdir(self.path('logs')):
            return out
        for f in sorted(os.listdir(self.path('logs'))):
            if not f.startswith('batch-'):
                continue
            for x in read(self.path('logs', f)):
                m = re.match(r'^(kpdx|k2a) (\S+?)(?: (r\d+))?: ### flow rc=(\d)', x)
                if m:
                    tag = m.group(2) + ('-' + m.group(3) if m.group(3) else '')
                    out.setdefault(tag, []).append(int(m.group(4)))
        return out


CLAIMS = []


def claim(cid, where_, text):
    def wrap(fn):
        CLAIMS.append((cid, where_, text, fn))
        return fn
    return wrap


def names_run(lg, run):
    """The log's first line names the run it is the log of."""
    op, r = re.match(r'^(.*?)(?:-(r\d+))?$', run).groups()
    spaced = re.escape(op + (' ' + r if r else ''))
    return bool(re.search(r' (kpdx|k2a) ' + spaced + r'(?: flow=| target=)', lg.first) or
                re.search(r' (kpdx|k2a) ' + re.escape(run) + ' flow=', lg.first))


def counted_b(x, runs):
    out = []
    for r in runs:
        lg = x.blog(r)
        out.append(check(lg.ok() and 0 in x.summaries.get(r, []) and names_run(lg, r) and x.exists('B', 'kpdx', r),
                         '', f'{r}: {lg.rc()}, {len(lg.failed())} failures, first line {lg.first[:60]}'))
    out.append(check(True, f'{len(runs)} runs: rc=0, no failure, a summary line, a read-back'))
    return all_of(*out)


def counted_r(x, tags):
    out = []
    for t in tags:
        lg = x.rlog(t)
        out.append(check(lg.ok() and 0 in x.summaries.get(t, []) and names_run(lg, t), '',
                         f'{t}: {lg.rc()}, {len(lg.failed())} failures, first line {lg.first[:60]}'))
    out.append(check(True, f'{len(tags)} runs: rc=0, no failure, a summary line, the log its own'))
    return all_of(*out)


# ------------------------------------------------------------------ 1 how the cases run

KPDX_PIN = ('kpdx-4.5.8/KeePassDX-4.5.8-libre.apk', '8aaac6a0c55a9de760147990856726e197efbbcdc5ce2f6bfb4d4ab2a3d65f74',
            '7d55b8af210381aabf960f07e17cf7857b6d2a642ca2da6bf0bdf1b200362f04', '45800', 'com.kunzisoft.keepass.libre',
            '4.5.8')
K2A_PIN = ('k2a-1.15-r6/keepass2android.keepass2android-Signed-x64.apk',
           '5c446a4fff3ac3fe29b07724dff59e756738eb1fd6611281cd594e421817891d',
           '0bf8056d3a394ed7c77173c4b42c800565b4f0a42977569cf3472c271c562939', '254', 'keepass2android.keepass2android',
           '1.15-r6')


def session(x, name):
    """A session's run log, beside the record's parts (`ground\\sessions\\<name>.log`)."""
    return read(os.path.join(os.path.dirname(os.path.abspath(x.root)), 'sessions', name + '.log'))


@claim('1.1-apks', '1.1, the table', 'KeePassDX 4.5.8 libre 8aaac6a0...5f74, signer 7d55b8af...2f04, versionCode 45800; '
       'Keepass2Android 1.15-r6 5c446a4f...891d, signer 0bf8056d...2939, versionCode 254; at the start of each session '
       'each held to its pinned hash and verifying with one signer, the pinned one (SIGNER MATCH), KeePassDX by the v1 '
       'and v2 schemes')
def _(x):
    out = []
    for s in SESSIONS:
        a = [y.strip() for y in session(x, s)]
        for name, _sha, signer, code, pkg, _v in (KPDX_PIN, K2A_PIN):
            i = a.index('=== dl/' + name)
            block = a[i + 1:i + 30]
            end = block.index('SIGNER MATCH') if 'SIGNER MATCH' in block else -1
            block = block[:end + 1]
            out.append(check('Verifies' in block and 'Number of signers: 1' in block and end > 0 and
                             not any('MISMATCH' in y or 'NOT FETCHED' in y for y in block) and
                             any(signer in y for y in block) and any(f"versionCode='{code}'" in y and pkg in y
                                                                     for y in block),
                             f'{s}: {pkg}, signer {signer[:8]}..., {code}', f'{s}: {name}'))
            if 'KeePassDX' in name:
                out.append(check('Verified using v1 scheme (JAR signing): true' in block and
                                 'Verified using v2 scheme (APK Signature Scheme v2): true' in block, 'v1 and v2'))
        out.append(check(a.count('SIGNER MATCH') == 2 and a.count('Verifies') == 2 and not any('MISMATCH' in y for y in a),
                         f'{s}: 2 Verifies, 2 SIGNER MATCH, no MISMATCH'))
    return all_of(*out)


@claim('1.1-installed', '1.1', 'the package the emulator runs, versionName 4.5.8, versionCode 45800, runs from an APK '
       'of the pinned SHA-256 in each session (the session\'s run log); Keepass2Android\'s 1.15-r6, versionCode 254, '
       'likewise in the sessions that drive it')
def _(x):
    out = []
    for s in SESSIONS:
        a = session(x, s)
        for _name, sha, _signer, code, pkg, version in (KPDX_PIN, K2A_PIN):
            ver = [y for y in a if y.startswith(pkg + ' installed: ')]
            apk = [y for y in a if y.startswith(pkg + ' installed apk sha256 ')]
            if pkg == K2A_PIN[4] and s not in K2A_SESSIONS:
                continue
            out.append(check(len(ver) == 1 and f'versionCode={code} ' in ver[0] and ver[0].endswith(f'versionName={version}')
                             and apk == [f'{pkg} installed apk sha256 {sha} (the pinned file)'],
                             f'{s}: {pkg} {version}, the pinned file', f'{s}: {ver} {apk}'))
    return all_of(*out)


@claim('1.1-versions', '1.1', 'every case of KeePassDX ran versionName 4.5.8')
def _(x):
    out = []
    for sub in (('runs', 'kpdx'), ('B', 'kpdx'), ('not-counted', 'B'), ('not-counted', 'runs')):
        d = x.path('logs', *sub)
        for f in sorted(os.listdir(d)):
            lg = Log(os.path.join(d, f))
            out.append(check('(versionName=4.5.8)' in lg.first, '', f'{f}: {lg.first[-40:]}'))
    out.append(check(True, f'{len(out)} logs'))
    return all_of(*out)


@claim('1.2-emulator', '1.2', 'Android 11, API 30, emulator 37.2.13.0 (build 16740729); every KeePassDX case from the '
       'snapshot of the state dx, every Keepass2Android case from the state none\'s, the device\'s clock set to the '
       'host\'s after the load; the device an hour ahead of UTC, file times at +0100 and the dialog\'s times an hour '
       'ahead of UTC')
def _(x):
    out = []
    for s in SESSIONS:
        e = session(x, s)
        out.append(check(any('Android emulator version 37.2.13.0 (build_id 16740729)' in y for y in e) and
                         any(y.startswith('android 11 api 30 ') for y in e) and 'reset by snapshot' in e[0],
                         f'{s}: Android 11, API 30, emulator 37.2.13.0, cases reset by snapshot', f'{s}: {e[0]}'))
    n = 0
    for sub, state in ((('runs', 'kpdx'), 'dx'), (('B', 'kpdx'), 'dx'), (('runs', 'k2a'), 'none')):
        d = x.path('logs', *sub)
        for f in sorted(os.listdir(d)):
            lg = Log(os.path.join(d, f))
            if not f.endswith('.log') or not lg.ok():
                continue
            n += 1
            out.append(check(f' reset=snapshot state={state} ' in lg.first and
                             any(y.startswith('device clock set: ') for y in lg.lines[:8]) and
                             any(y.startswith(f'state {state} as its preparation left it: ') for y in lg.lines[:9]), '',
                             f'{f}: not from the state {state}\'s snapshot'))
            rp = lg.replace()
            if rp:
                out.append(check(rp['mtime'].endswith('+0100'), '', '{}: {}'.format(f, rp['mtime'])))
            for i, msg, _ in lg.outside():
                # The dialog prints the new file's time; the file was given the device's clock at the
                # push (the external-change runs) or a time relative to the given file (replace.sh).
                m = re.search(r'→\\n\w+ \d+, \d{4} (\d+):(\d\d):(\d\d) ([AP]M),', msg)
                hour = int(m.group(1)) % 12 + (12 if m.group(4) == 'PM' else 0) if m else -1
                shown = f'{hour:02d}:{m.group(2)}:{m.group(3)}' if m else ''
                if rp:
                    out.append(check(rp['mtime'][11:19] == shown and utc(rp['mtime']).hour == (hour - 1) % 24, '',
                                     '{}: dialog {}, file {}'.format(f, shown, rp['mtime'])))
                else:
                    push = [j for j in lg.all(r'flow:\d+ (adb push|sh touch) ') if j < i]
                    t = at(lg.lines[push[-1]]) if push else None
                    off = (datetime(t.year, t.month, t.day, hour, int(m.group(2)), int(m.group(3)), tzinfo=UTC) -
                           t).total_seconds() \
                        if t and m else 0
                    out.append(check(3300 <= off <= 3900, '', f'{f}: dialog {shown}, pushed at {t}'))
    out.append(check(True, f'{n} logs of cases that ended without a failure: from their state\'s snapshot, the clock '
                     'set; every replacement at +0100, every dialog\'s new time an hour ahead of UTC'))
    return all_of(*out)


# ------------------------------------------------------------------ 1.3 the databases

@claim('1.3-B41', '1.3, B41', 'Argon2d, 2 iterations, 1 MiB, 1 lane, AES-256, GZip, KDBX 4.1; Carriers R1 R2, G with Gm '
       'E1 E2 E3, N under G with N1; KeePassGate with searching and auto-type off holding AD1 AD2 PA1 PA2 GR1 GR2 LF1 '
       'RA1 RT1 RV1 PR1 WD1 MK1 MK2, a KPG.Check where 6.1 gives one; Passwords with P1 P2 Q1-Q3 X1-X4 Y3-Y6 K; GD1 in '
       'GD; NA1 NB1 NC1 in NA/NB/NC; MR with KPG.Mark in Personal/Health and KPG.Mark on E3')
def _(x):
    b = x.base('B41')

    def kids(g):
        return sorted(re.match(r'^E (\S+) ', y).group(1) for y in b.get(rf'^E \S+ parent {g} '))
    checks = ['AD1', 'AD2', 'PA1', 'PA2', 'GR1', 'GR2', 'LF1', 'RA1', 'RT1']
    return all_of(
        check(b.has(r'^F kdf Argon2d it=2 mem=1024KiB par=1 ') and b.has(r'^F cipher AES/Rijndael \(256-bit key') and
              b.has(r'^F compression GZip$') and b.has(r'^F version 4\.1$'), 'Argon2d 2/1 MiB/1, AES-256, GZip, 4.1'),
        check(kids('GKPG') == ['R1', 'R2'] and kids('G') == ['E1', 'E2', 'E3', 'Gm'] and kids('N') == ['N1'] and
              b.has(r'^G N parent G '), 'Carriers, G, N'),
        check(kids('KG') == sorted(BASE_RECORDS[:14]) and b.has(r'^G KG flags .* search=0 autotype=0 '),
              'KeePassGate: 14 records, searching and auto-type off', 'KG holds {}'.format(kids('KG'))),
        check(all(b.has(rf'^E {a} S KPG\.(Kind|Record|Check) ') for a in checks) and
              not any(b.has(rf'^E {a} S KPG\.Check ') for a in ('RV1', 'PR1', 'WD1', 'MK1', 'MK2')),
              'KPG.Kind, KPG.Record and KPG.Check on the nine, no check on the five'),
        check(kids('PW') == sorted(['P1', 'P2', 'Q1', 'Q2', 'Q3', 'X1', 'X2', 'X3', 'X4', 'Y3', 'Y4', 'Y5', 'Y6', 'K']) and kids('GD') == ['GD1'] and
              kids('NA') == ['NA1'] and kids('NB') == ['NB1'] and kids('NC') == ['NC1'], 'Passwords, GD, NA/NB/NC'),
        check(b.has(r'^E MR S KPG\.Mark ') and b.has(r'^E MR parent HE \(Health\)$') and b.has(r'^G HE parent PS ') and
              b.has(r'^E E3 S KPG\.Mark '), 'the marks'))


@claim('1.3-B41-carriers', '1.3, B41, generic carriers', 'a 2817-character JSON value, a protected attachment shared by '
       'R1 and R2, three history items on R1 and on E1, entry custom data on R1 and E1, G\'s JSON notes, group tags '
       'and custom data on G, a previous parent on N1, quality check off on R2, a recycle bin the database names, '
       'deletion records D1 D2 (and DRT1 DRV1) naming no entry')
def _(x):
    b = x.base('B41')
    sha = [re.search(r'sha=(\w+)', y).group(1) for y in b.get(r'^E R[12] A \S+ p=1 len=\d+ sha=')]
    dels = [re.match(r'^D (\S+) ', y).group(1) for y in b.get(r'^D (?!count)')]
    return all_of(
        check(b.has(r'len=2817 '), 'a value of 2817 characters'),
        check(len(sha) == 2 and sha[0] == sha[1], 'R1 and R2 share a protected attachment'),
        check(b.has(r'^E R1 history\.count 3$') and b.has(r'^E E1 history\.count 3$'), 'three history items each'),
        check(b.has(r'^E R1 CD ') and b.has(r'^E E1 CD ') and b.has(r'^G G CD ') and b.has(r'^G G notes "\{') and
              b.has(r'^G G tags \[kpg\.reader;team\]$'), 'custom data, notes, tags'),
        check(b.has(r'^E N1 prev G$') and b.has(r'^E R2 misc .* quality=0$') and
              b.has(r'^M recycleBin enabled=1 group=Bin '), 'previous parent, quality, bin'),
        check(sorted(dels) == ['D1', 'D2', 'DRT1', 'DRV1'] and not any(is_entry(b, d) for d in dels),
              'deletion records D1 D2 DRT1 DRV1, no entry under any', f'records {dels}'))


@claim('1.3-B41-keys', '1.3, B41, the store\'s keys and today\'s custom data', 'two authorities, the retired one\'s '
       'KPG.RetiredAuthority, KPG.Revoked of c1 beside KPG.Client of c1 emptied, KPG.Client of c2, KPG.Profiles, '
       'KPG.ProfileRemoved, KPG.Withdrawn, two KPG.Withheld; HistoryMaxItems 8, HistoryMaxSize 5 MiB, '
       'MaintenanceHistoryDays 200; every key but KPG.Untimed with a per-key time')
def _(x):
    b = x.base('B41')
    cd = b.get(r'^M CD ')
    names = [re.match(r'^M CD (KPG\.[A-Za-z]+)', y).group(1) for y in cd]
    c1 = [re.match(r'^M CD KPG\.Revoked\.(\w+) ', y).group(1) for y in b.get(r'^M CD KPG\.Revoked\.')]
    return all_of(
        check(Counter(names) == Counter({'KPG.Authority': 2, 'KPG.RetiredAuthority': 1, 'KPG.Revoked': 1, 'KPG.Client': 2,
                                         'KPG.Profiles': 1, 'KPG.ProfileRemoved': 1, 'KPG.Withdrawn': 1,
                                         'KPG.Withheld': 2, 'KPG.Untimed': 1}), '12 keys as named', f'keys {names}'),
        check(len(c1) == 1 and b.has(rf'^M CD KPG\.Client\.{c1[0]} = "" '), 'c1 emptied beside its revocation'),
        check(b.has(r'^M historyMaxItems 8 historyMaxSize 5242880 maintenanceHistoryDays 200$'), 'the history limits'),
        check(all(y.endswith('@none') == y.startswith('M CD KPG.Untimed ') for y in cd), 'per-key times but Untimed\'s'))


def b40_like(x, name, kdf, version):
    b = x.base(name)
    return all_of(check(b.has(r'^F kdf ' + kdf) and b.has(rf'^F version {re.escape(version)}$'),
                        f'{name}: {kdf}, {version}', '{}: {} {}'.format(name, b.get(r'^F kdf'), b.get(r'^F version'))),
                  check(version == '4.1' or (all(y.endswith('tags []') for y in b.get(r'^G \S+ tags ')) and
                                             all(y.endswith('@none') for y in b.get(r'^M CD ')) and
                                             not b.has(r'^E \S+ prev (?!-)') and not b.has(r'quality=0$')),
                        '' if version == '4.1' else f'{name}: no group tags, no per-key time, no previous parent, quality '
                        'on'))


@claim('1.3-variants', '1.3, the 4.0 and KDF variants', 'B40, B40id, B40aes KDBX 4.0 with no group tags, no per-key '
       'time, no previous parent, quality check on; Argon2d (B41, B40), Argon2id 2 iterations 1 MiB 1 lane (B41id, '
       'B40id), AES-KDF 60000 rounds (B41aes, B40aes)')
def _(x):
    return all_of(b40_like(x, 'B41', r'Argon2d it=2 mem=1024KiB par=1 ', '4.1'),
                  b40_like(x, 'B41id', r'Argon2id it=2 mem=1024KiB par=1 ', '4.1'),
                  b40_like(x, 'B41aes', r'AES-KDF rounds=60000', '4.1'),
                  b40_like(x, 'B40', r'Argon2d it=2 mem=1024KiB par=1 ', '4.0'),
                  b40_like(x, 'B40id', r'Argon2id it=2 mem=1024KiB par=1 ', '4.0'),
                  b40_like(x, 'B40aes', r'AES-KDF rounds=60000', '4.0'))


@claim('1.3-B41unk', '1.3, B41unk', 'B41 with three XML elements no reader knows, in Meta, in the root group and in an '
       'entry; KeePassLib reads every item of it as B41\'s')
def _(x):
    u, b = x.base('B41unk'), x.base('B41')
    gone, new = delta(b, u, 'raw')
    return all_of(same_items(b, u),
                  check(not gone and sorted(new) == ['X KeePassFile/Meta/KPGUnknownMeta 1',
                                                     'X KeePassFile/Root/Group/Group/Entry/KPGUnknownEntry 1',
                                                     'X KeePassFile/Root/Group/KPGUnknownGroup 1'],
                        'three unknown elements in the census, nothing else', f'raw: -{gone} +{new}'))


T = '2026-11-01T%s:00:00Z'


def entry_at(d, a, field, val, hour):
    return check(value(d, a, field) == val and d.has(rf'^E {a} t\.modified {T % hour}$'),
                 f'{a} {field} {val} at {hour}:00', '{}: {} {}, modified {}'.format(
                     a, field, value(d, a, field), d.one(rf'^E {a} t\.modified (\S+)$')))


@claim('1.3-pair-DESK', '1.3, the merge pair, DESK', 'RV2 with KPG.Revoked.<c3> and DRV2, AD3 GR3 PR2 WD2 with their '
       'keys, KPG.NewKey, DZ, X1 deleted, all at +8 h; X2 deleted (+5 h); X3\'s user name at +7 h; P1 at +8 h; Q1 Q2 '
       'Q3 at +5, +7 and +6 h; ND at +8 h; Y3 and Y4 moved to N (location +6 h, modification unchanged); GD with GD1 '
       'deleted (+5 h); NA NB NC and their entries deleted (+8 h)')
def _(x):
    d, b, k = x.base('DESK'), x.base('B41'), x.keys
    recs = dict(re.match(r'^D (\S+) (\S+)$', y).groups() for y in d.get(r'^D (?!count)'))
    return all_of(
        check(is_entry(d, 'RV2') and d.has(r'^E RV2 t\.created %s$' % (T % 18)) and len(k.revoked) == 1 and
              d.has(rf'^M CD {re.escape(k.revoked[0])} = .*@{T % 18}$') and recs.get('DRV2') == T % 18,
              'the revocation\'s three carriers at 18:00'),
        check(all(is_entry(d, a) and d.has(rf'^E {a} t\.created {T % 18}$') for a in ('AD3', 'GR3', 'PR2', 'WD2', 'ND'))
              and len(k.removed) == 1 and len(k.withdrawn) == 1 and d.has(r'^M CD KPG\.NewKey = .*@%s$' % (T % 18)),
              'AD3 GR3 PR2 WD2 ND, their keys and KPG.NewKey at 18:00'),
        check(recs.get('DZ') == T % 18 and not is_entry(d, 'DZ'), 'DZ at 18:00, naming no entry'),
        check(not is_entry(d, 'X1') and recs.get('X1') == T % 18 and not is_entry(d, 'X2') and recs.get('X2') == T % 15,
              'X1 deleted at 18:00, X2 at 15:00'),
        check(value(d, 'X3', 'UserName') == 'x3-changed-on-desktop' and d.has(r'^E X3 t\.modified %s$' % (T % 17)),
              'X3 at 17:00'),
        entry_at(d, 'P1', 'Password', 'p1-desktop', 18), entry_at(d, 'Q1', 'Password', 'q1-desktop', 15),
        entry_at(d, 'Q2', 'Password', 'q2-desktop', 17), entry_at(d, 'Q3', 'Password', 'q3-desktop', 16),
        check(not delta(b, d)[0].count('E X4 parent PW (Passwords)') and is_entry(d, 'X4') and
              [y for y in delta(b, d)[0] + delta(b, d)[1] if y.startswith(('E X4 ', 'E P2 '))] == [],
              'X4 and P2 unchanged'),
        check(all(parent(d, a) == 'N' and d.has(rf'^E {a} t\.location {T % 16}$') and
                  d.one(rf'^E {a} t\.modified (\S+)$') == b.one(rf'^E {a} t\.modified (\S+)$') for a in ('Y3', 'Y4')),
              'Y3 and Y4 in N, location 16:00, modification as before'),
        check(gparent(d, 'GD') is None and not is_entry(d, 'GD1') and recs.get('GD') == T % 15 and
              recs.get('GD1') == T % 15, 'GD and GD1 deleted at 15:00'),
        check(all(recs.get(a) == T % 18 for a in ('NA', 'NB', 'NC', 'NA1', 'NB1', 'NC1')) and gparent(d, 'NA') is None,
              'the NA tree deleted at 18:00'))


@claim('1.3-pair-PHONE', '1.3, the merge pair, PHONE', 'X2\'s user name at +6 h; X3 and X4 deleted (+6 h); P2 at +6 h; '
       'Q1 Q2 Q3 at +6 h; NPh at +6 h; Y5 to N with the modification time moved, Y6 to N without; Y4 to G (+7 h, '
       'modification moved); GD1\'s password at +6 h; nothing of DESK\'s')
def _(x):
    p, b = x.base('PHONE'), x.base('B41')
    recs = dict(re.match(r'^D (\S+) (\S+)$', y).groups() for y in p.get(r'^D (?!count)'))
    return all_of(
        check(value(p, 'X2', 'UserName') == 'x2-changed-on-phone' and p.has(r'^E X2 t\.modified %s$' % (T % 16)),
              'X2 at 16:00'),
        check(not is_entry(p, 'X3') and not is_entry(p, 'X4') and recs.get('X3') == T % 16 and recs.get('X4') == T % 16,
              'X3 and X4 deleted at 16:00'),
        entry_at(p, 'P2', 'Password', 'p2-phone', 16), entry_at(p, 'Q1', 'Password', 'q1-phone', 16),
        entry_at(p, 'Q2', 'Password', 'q2-phone', 16), entry_at(p, 'Q3', 'Password', 'q3-phone', 16),
        entry_at(p, 'GD1', 'Password', 'gd1-phone', 16),
        check(is_entry(p, 'NPh') and p.has(r'^E NPh t\.modified %s$' % (T % 16)), 'NPh at 16:00'),
        check(parent(p, 'Y5') == 'N' and p.has(r'^E Y5 t\.modified %s$' % (T % 16)) and parent(p, 'Y6') == 'N' and
              p.one(r'^E Y6 t\.modified (\S+)$') == b.one(r'^E Y6 t\.modified (\S+)$'), 'Y5 moved with a time, Y6 without'),
        check(parent(p, 'Y4') == 'G' and p.has(r'^E Y4 t\.modified %s$' % (T % 17)), 'Y4 to G at 17:00'),
        check(not any(is_entry(p, a) for a in ('RV2', 'AD3', 'GR3', 'PR2', 'WD2', 'ND')) and not rec(p, 'DZ') and
              not p.has(r'^M CD KPG\.NewKey '), 'nothing of DESK\'s'))


@claim('1.3-overwrite-set', '1.3, the overwrite set', 'OLD is B41 with X1\'s notes padded, 17,349 bytes; NEW-diff is OLD '
       'with RV2, its key and its record, P1\'s password and X1 deleted with its record, at +8 h; NEW-same the same '
       'changes at OLD\'s length; NEW-ident OLD\'s bytes')
def _(x):
    o, b, n, s, i = (x.base(a) for a in ('OLD', 'B41', 'NEW-diff', 'NEW-same', 'NEW-ident'))
    k = x.keys

    def new_changes(d):
        return all_of(only(o, d, r'^(E (RV2|P1|X1) |D (X1|DRV2|count) |M CD KPG\.Revoked\.|F groups |G (KG|PW) )'),
                      check(is_entry(d, 'RV2') and key(d, k.revoked) and rec(d, 'DRV2') and
                            value(d, 'P1', 'Password') == 'p1-desktop' and not is_entry(d, 'X1') and rec(d, 'X1') and
                            d.has(r'^D X1 %s$' % (T % 18)), 'RV2 with key and record, P1, X1 deleted at 18:00'))
    return all_of(only(b, o, r'^E X1 S Notes ', 'OLD against B41: '), check(o.size == 17349, 'OLD 17349 bytes',
                                                                           f'OLD {o.size} bytes'),
                  new_changes(n), new_changes(s), check(s.size == o.size, 'NEW-same OLD\'s length'),
                  check(i.sha == o.sha and i.lines == o.lines, 'NEW-ident OLD\'s bytes'))


@claim('1.3-hazards', '1.3, the hazard sets', 'HATT: A1 a.bin, A2 b.bin, A3 both, 48 bytes each; HATTo A1 a.bin, HATTa '
       'with A4 b.bin; HHISTa: hist-a.bin (700) and hist-b.bin (800) only in E1\'s history, H1\'s h1-old.bin (900) '
       'only in its history; HNESTa the NA tree deleted at +8 h, HNESTg NC changed at +9 h, HNESTe NB1 at +9 h; HL '
       'and HLa: HistoryMaxItems 3, HistoryMaxSize 6000, HL1 three items 10:20 10:30 10:40 current 10:50, HL2 one item '
       'with 2000-character notes')
def _(x):
    h, ho, ha, hh = x.base('HATT'), x.base('HATTo'), x.base('HATTa'), x.base('HHISTa')
    sha = {re.search(r'^E (\S+) A (\S+) ', y).group(1, 2): re.search(r'sha=(\w+)', y).group(1)
           for y in h.get(r'^E A\d A ')}
    hl, hla = x.base('HL'), x.base('HLa')
    hist = sorted(re.search(r'^E HL1 (H\S+) ', y).group(1) for y in hl.get(r'^E HL1 H\S+ t\.modified '))
    return all_of(
        check(sha.get(('A1', 'a.bin')) == sha.get(('A3', 'first-a.bin')) and
              sha.get(('A2', 'b.bin')) == sha.get(('A3', 'second-b.bin')) and sha.get(('A1', 'a.bin')) != sha.get(('A2', 'b.bin'))
              and len(h.get(r'^E A\d A \S+ p=0 len=48 ')) == 4, 'HATT: four attachments, two bodies of 48 bytes'),
        check(ho.has(r'^E A1 A a\.bin ') and not is_entry(ho, 'A4') and ha.has(r'^E A4 A b\.bin p=0 len=48 '),
              'HATTo and HATTa'),
        check(hh.has(r'^E E1 H\S+ A hist-a\.bin p=0 len=700 ') and hh.has(r'^E E1 H\S+ A hist-b\.bin p=0 len=800 ') and
              not hh.has(r'^E E1 A hist-') and hh.has(r'^E H1 H\S+ A h1-old\.bin p=0 len=900 ') and
              not hh.has(r'^E H1 A h1-old'), 'HHISTa'),
        check(all(x.base('HNESTa').has(rf'^D {a} {T % 18}$') for a in ('NA', 'NB', 'NC', 'NA1', 'NB1', 'NC1')) and
              x.base('HNESTg').has(r'^G NC t\.modified %s$' % (T % 19)) and
              x.base('HNESTe').has(r'^E NB1 t\.modified %s$' % (T % 19)), 'the HNEST sets'),
        check(all(d.has(r'^M historyMaxItems 3 historyMaxSize 6000 ') for d in (hl, hla)) and
              hist == ['H2026-11-01T10:20:00Z', 'H2026-11-01T10:30:00Z', 'H2026-11-01T10:40:00Z'] and
              hl.has(r'^E HL1 t\.modified 2026-11-01T10:50:00Z$') and hl.has(r'^E HL2 history\.count 1$') and
              hl.has(r'^E HL2 H\S+ S Notes p=0 len=2000 ') and hl.has(r'^E HL2 S Notes p=0 len=2000 '),
              'HL: 3 and 6000; HL1 at the limit; HL2 near the size', f'HL1 history {hist}'))


# ------------------------------------------------------------------ 2.1 open and save unchanged

SAVES = [('B41', 'Argon2d', '4.1'), ('B41id', 'Argon2id', '4.1'), ('B41aes', 'AES-KDF', '4.1'), ('B40', 'Argon2d', '4.0'),
         ('B40id', 'Argon2id', '4.0'), ('B40aes', 'AES-KDF', '4.0')]
TAGS_CENSUS = r'^X KeePassFile/.*/Tags \d+$'


def raw_of_save(base, r, extra=''):
    """The raw file as KeePassDX writes it: the generator, Meta/HeaderHash added, empty Tags left out."""
    gone, new = delta(base, r, 'raw')
    tags_g = {y.rsplit(' ', 1)[0]: int(y.rsplit(' ', 1)[1]) for y in gone if re.match(TAGS_CENSUS, y)}
    tags_n = {y.rsplit(' ', 1)[0]: int(y.rsplit(' ', 1)[1]) for y in new if re.match(TAGS_CENSUS, y)}
    rest = [y for y in gone + new if not re.match(TAGS_CENSUS, y) and not re.match(r'^R meta Generator = ', y) and
            y != 'X KeePassFile/Meta/HeaderHash 1' and not (extra and re.search(extra, y))]
    return all_of(check(r.has(r'^R meta Generator = "KeePassDX"$'), 'generator KeePassDX'),
                  check('X KeePassFile/Meta/HeaderHash 1' in new, 'Meta/HeaderHash added'),
                  check(bool(tags_g) and all(tags_n.get(k, 0) < v for k, v in tags_g.items()) and
                        set(tags_n) <= set(tags_g), 'Tags elements fewer ({})'.format(', '.join(
                            f"{k.rsplit('/', 2)[-2]} {v}->{tags_n.get(k, 0)}" for k, v in tags_g.items()))),
                  check(not rest, 'nothing else in the raw file', 'raw also differs: {}'.format(' | '.join(rest[:4]))))


def save_row(base, kdf, version):
    tag = 'save-' + base

    @claim(f'2.1-{base}-run', f'2.1, {base}, counted runs', '1, written within 1.4 s of the press')
    def _(x):
        lg = x.rlog(tag)
        w = [float(re.search(r'changed after ([\d.]+) s', y).group(1)) for y in lg.waits() if 'changed after' in y]
        return all_of(counted_r(x, [tag]), check(len(w) == 1 and w[0] <= 1.4, f'written {w} s after Save data',
                                                 f'waits {w}'),
                      check(lg.step(r'tap \^Save\.data\$') >= 0, 'Save data pressed'))

    @claim(f'2.1-{base}-format', f'2.1, {base}, KDF and format', f'{kdf}, {version} given, {version} written')
    def _(x):
        b, r = x.base(base), x.run(tag)
        return check(b.get(r'^F (kdf|version) ') == r.get(r'^F (kdf|version) ') and
                     b.has(rf'^F kdf {kdf} ') and b.has(rf'^F version {re.escape(version)}$') and
                     b.get(r'^R header kdf ') == r.get(r'^R header kdf '),
                     '{}; {}'.format(' '.join(r.get(r'^F kdf ')), ' '.join(r.get(r'^F version '))),
                     'given {}, written {}'.format(b.get(r'^F (kdf|version) '), r.get(r'^F (kdf|version) ')))

    @claim(f'2.1-{base}-items', f'2.1, {base}, items', 'every line as given but the root group\'s access time')
    def _(x):
        b, r = x.base(base), x.run(tag)
        gone, new = delta(b, r)
        return all_of(only(b, r, r'^G Root t\.accessed '),
                      check(gone == ['G Root t.accessed 2026-11-01T10:00:00Z'] and len(new) == 1 and
                            new[0].startswith(tuple('G Root t.accessed ' + d for d in RUN_DAY)),
                            'only the root\'s access time moved',
                            f'{gone} / {new}'))

    @claim(f'2.1-{base}-raw', f'2.1, {base}, raw file', 'generator KeePassDX; a Meta/HeaderHash element added; empty '
           'Tags elements left out')
    def _(x):
        return raw_of_save(x.base(base), x.run(tag))


for _row in SAVES:
    save_row(*_row)


@claim('2.1-B41unk', '2.1, B41unk', 'in both runs the unlock went through the key derivation and the decryption and failed '
       'with XMLMalformedDatabaseException, Invalid end element: Context MetaEnd element: KPGUnknownMeta '
       '(DatabaseInputKDBX.endXmlElement), the second\'s device log kept; the password field emptied and the unlock '
       'screen stayed, no message; nothing written')
def _(x):
    lc = read(x.path('logs', 'logcat-B41unk.txt'))
    out = [check(any('Start decrypting database content' in y for y in lc) and
                 any('XMLMalformedDatabaseException: Invalid end element: Context MetaEnd element: KPGUnknownMeta' in y
                     for y in lc) and any('DatabaseInputKDBX.endXmlElement' in y for y in lc) and
                 any('Stop retrieving database key' in y for y in lc), 'the device log: key, decryption, the exception')]
    lg2 = x.rlog('save-B41unk-r2')
    t = [at(y) for y in lg2.lines if at(y)]
    m = re.match(r'^(\d\d)-(\d\d) (\d\d:\d\d:\d\d)', next(y for y in lc if 'XMLMalformed' in y))
    exc = stamp(f'2026-{m.group(1)}-{m.group(2)}T{m.group(3)}', STAMP) - timedelta(hours=1)
    out.append(check(t and t[0] <= exc <= t[-1], f'the device log is the second run\'s ({exc} UTC)'))
    given = x.base('B41unk')
    for r in ('save-B41unk-r1', 'save-B41unk-r2'):
        lg = x.rlog(r)
        unlock = lg.step(r'tapuntil activity_password_open_button add_button')
        out.append(check(lg.rc().startswith('### flow rc=1') and
                         any('tapuntil: never reached add_button' in y for y in lg.failed()) and unlock >= 0 and
                         any("id=password_text_view" in y and "text='Password'" in y for y in lg.lines[unlock:]) and
                         not lg.messages() and lg.device() and lg.device()['sha'] == given.sha,
                         f'{r}: refused at the unlock, the field emptied, no message, the file as given',
                         f'{r}: {lg.rc()}'))
    return all_of(*out)


# ------------------------------------------------------------------ 2.2 to 2.7 the chains

def chain_only(prev, cur, allowed):
    return only(prev, cur, allowed, aside=SHOWN)


def chain_steps(x, chain, names, start='B41'):
    """The dumps of a chain's steps, each with the dump before it (the base's for the first step)."""
    prev = x.base(start)
    out = []
    for n in names:
        d = x.step(chain, n)
        out.append((n, prev, d))
        prev = d
    return out


def pair(x, chain, names, name, start='B41'):
    """One step's dump and the dump before it, and no other step's."""
    i = names.index(name)
    return (x.base(start) if i == 0 else x.step(chain, names[i - 1])), x.step(chain, name)


def step_pulled(lg, name):
    i = lg.find(rf'  pulled \S+ to \S+/{re.escape(name)}\.kdbx$')
    return i


def counted_steps(x, chain, log, names):
    lg = x.rlog(log)
    pulls = [step_pulled(lg, n) for n in names]
    out = [check(all(p >= 0 for p in pulls) and pulls == sorted(pulls), f'{log}: {len(names)} steps pulled in order',
                 f'{log}: pulls at {pulls}')]
    out.append(check(lg.ok() and 0 in x.summaries.get(log, []), f'{log} ended without a failure'))
    out.append(check(all(x.exists('runs', 'kpdx', chain, n + '.kdbx.dump.txt') for n in names), 'every step read back'))
    return all_of(*out)


def history_holds_before(prev, cur, a):
    """The history item a step added on entry a holds the whole version before it."""
    t = prev.one(rf'^E {a} t\.modified (\S+)$')
    want = sorted('E {} H{} {}'.format(a, t, y.split(' ', 2)[2]) for y in prev.get(rf'^E {a} (?!H\S+ )')
                  if not re.match(r'^E \S+ (history\.count|parent) ', y))
    got = sorted(cur.get(rf'^E {a} H{re.escape(t)} '))
    return check(want == got and int(cur.one(rf'^E {a} history\.count (\d+)$')) ==
                 int(prev.one(rf'^E {a} history\.count (\d+)$')) + 1,
                 f'{a}: one history item, the whole version of {t}',
                 f'{a}: history item of {t}: {len(got)} lines against {len(want)}')


def moved_on(cur, prev, rx):
    a, b = cur.one(rx + r'(\S+)$'), prev.one(rx + r'(\S+)$')
    return check(a != b and a and a.startswith(RUN_DAY), '', f'{rx}: {b} -> {a}')


def edit_effects(prev, cur, a, groups, first):
    """What every entry edit did: a version, the times, usage, the expiry, the parents' times."""
    out = [history_holds_before(prev, cur, a), moved_on(cur, prev, rf'^E {a} t\.modified '),
           moved_on(cur, prev, rf'^E {a} t\.accessed '),
           check(int(cur.one(rf'^E {a} usage (\d+)$')) == int(prev.one(rf'^E {a} usage (\d+)$')) + 1, 'usage +1'),
           check(cur.has(rf'^E {a} t\.expires 0 2999-11-28T23:59:59Z$'), 'expiry 2999-11-28, off')]
    if first:
        out.append(check(not prev.has(rf'^E {a} t\.expires 0 2999'), 'the expiry rewritten on this step'))
    out += [moved_on(cur, prev, rf'^G {g} t\.modified ') for g in groups]
    return all_of(*out)


def edit_allowed(a, groups, field):
    return r'^(E {} (H\S+ |history\.count |t\.(accessed|expires|modified) |usage |{})|G ({}) t\.(accessed|modified) )'.format(
        a, field, '|'.join(groups))


E_STEPS = [('s01-nochange', None, None), ('s02-title', 'S Title ', ('Title', 'E1-t')),
           ('s03-password', 'S Password ', ('Password', 'pw-e1-not-real-p')),
           ('s04-notes', 'S Notes ', ('Notes', 'ordinary notes-n'))]


@claim('2.2-runs', '2.2, counted runs', 'chain E: s01 to s04, one counted run, the file pulled after each step')
def _(x):
    return counted_steps(x, 'ch-entry', 'ch-entry', [s[0] for s in E_STEPS])


def e_step(name, field, change):
    @claim(f'2.2-{name[:3]}', f'2.2, {name}', ('the editor validated with nothing changed: a new version all the '
                                                     'same' if not field else '{} to "{}"'.format(*change)) +
           '; E1\'s times, usage, one history item of the whole version before, the expiry 2999-11-28 off, G\'s and the '
           'root\'s times; nothing else')
    def _(x):
        prev, cur = pair(x, 'ch-entry', [s[0] for s in E_STEPS], name)
        out = [chain_only(prev, cur, edit_allowed('E1', ('G', 'Root'), field or 'NONE ')),
               edit_effects(prev, cur, 'E1', ('G', 'Root'), name.startswith('s01'))]
        if field:
            out.append(check(value(cur, 'E1', change[0]) == change[1] and
                             (change[0] != 'Password' or cur.has(r'^E E1 S Password p=1 ')),
                             '{} now "{}"'.format(*change), '{}: {}'.format(change[0], value(cur, 'E1', change[0]))))
        else:
            out.append(check(all(value(cur, 'E1', f) == value(prev, 'E1', f) for f in ('Title', 'Password', 'Notes')),
                             'every field as it was'))
        return all_of(*out)


for _s in E_STEPS:
    e_step(*_s)


R_STEPS = [('s01-ad1-title', 'AD1', 'KPG client build-agent', ('KG', 'Root')),
           ('s02-gr1-title', 'GR1', None, ('KG', 'Root')),
           ('s03-e3-title', 'E3', None, ('G', 'Root')),
           ('s04-mr-title', 'MR', None, ('HE', 'PS', 'Root'))]


@claim('2.3-runs', '2.3, counted runs', 'chain R: one counted run, four steps')
def _(x):
    return counted_steps(x, 'ch-records', 'ch-records', [s[0] for s in R_STEPS])


def r_step(name, a, title, groups):
    @claim(f'2.3-{name[:3]}', f'2.3, {name}', '{}: -phone appended to the title; every KPG. string as given; one '
           'history item; the expiry 2999-11-28; {}\'s times moved; nothing else'.format(a, '\'s, '.join(groups)))
    def _(x):
        prev, cur = pair(x, 'ch-records', [s[0] for s in R_STEPS], name)
        before = value(prev, a, 'Title')
        return all_of(chain_only(prev, cur, edit_allowed(a, groups, 'S Title ')),
                      edit_effects(prev, cur, a, groups, True),
                      check(value(cur, a, 'Title') == before + '-phone' and (title is None or before == title),
                            'title "{}"'.format(value(cur, a, 'Title'))),
                      check(cur.get(rf'^E {a} S KPG\.') == prev.get(rf'^E {a} S KPG\.') and cur.has(rf'^E {a} S KPG\.'),
                            f"{len(cur.get(rf'^E {a} S KPG\.'))} KPG. strings as given"))


for _s in R_STEPS:
    r_step(*_s)


@claim('2.4-runs', '2.4, counted runs', 'chain G: s01 and s02, one counted run; a second chain from the base, s04, one '
       'counted run')
def _(x):
    return all_of(counted_steps(x, 'ch-group', 'ch-group', ['s01-rename', 's02-notes']),
                  counted_steps(x, 'ch-group2', 'ch-group2', ['s04-tags']))


@claim('2.4-s01', '2.4, s01 rename G', '-r appended to the name; G\'s expiry 2999-11-28 (off); G\'s and the root\'s '
       'modification times moved; notes, tags, custom data, flags as given')
def _(x):
    (_, prev, cur), = chain_steps(x, 'ch-group', ['s01-rename'])
    return all_of(chain_only(prev, cur, r'^G (G (name|t\.(expires|modified|accessed)) |Root t\.(modified|accessed) )'),
                  check(cur.has(r'^G G name "G-r"$') and cur.has(r'^G G t\.expires 0 2999-11-28T23:59:59Z$'),
                        'name G-r, expiry 2999-11-28 off'),
                  moved_on(cur, prev, r'^G G t\.modified '), moved_on(cur, prev, r'^G Root t\.modified '))


@claim('2.4-s02', '2.4, s02 G\'s notes', '-n after the JSON\'s last brace, so the notes do not parse; G\'s and the '
       'root\'s times moved; tags, group custom data and flags as given')
def _(x):
    prev, cur = x.step('ch-group', 's01-rename'), x.step('ch-group', 's02-notes')
    before = prev.one(r'^G G notes "(.*)"$')
    after = cur.one(r'^G G notes "(.*)"$')
    return all_of(chain_only(prev, cur, r'^G (G (notes|t\.(modified|accessed)) |Root t\.(modified|accessed) )'),
                  check(before and before.endswith('}') and after == before + '-n', 'notes: ...{}'.format(
                      (after or '')[-12:]), f'notes {before!r} -> {after!r}'),
                  check(cur.get(r'^G G (tags|CD|flags) ') == prev.get(r'^G G (tags|CD|flags) ') and
                        cur.has(r'^G G CD ') and cur.has(r'^G G flags '), 'tags, custom data, flags as given'),
                  moved_on(cur, prev, r'^G G t\.modified '), moved_on(cur, prev, r'^G Root t\.modified '))


@claim('2.4-s04', '2.4, s04 G\'s tags', 'added, typed at the end of "kpg.reader, team, ": the tags became added;kpg.reader, '
       'team gone; G\'s expiry 2999-11-28; G\'s and the root\'s times moved')
def _(x):
    (_, prev, cur), = chain_steps(x, 'ch-group2', ['s04-tags'])
    return all_of(chain_only(prev, cur, r'^G (G (tags|t\.(expires|modified|accessed)) |Root t\.(modified|accessed) )'),
                  check(prev.has(r'^G G tags \[kpg\.reader;team\]$') and cur.has(r'^G G tags \[added;kpg\.reader\]$') and
                        cur.has(r'^G G t\.expires 0 2999-11-28T23:59:59Z$'), 'tags [added;kpg.reader], expiry 2999'),
                  moved_on(cur, prev, r'^G G t\.modified '), moved_on(cur, prev, r'^G Root t\.modified '))


D_STEPS = ['s01-e2-recycled', 's02-ad1-recycled', 's03-gd-recycled', 's04-e2-deleted', 's05-bin-emptied']


@claim('2.5-runs', '2.5, counted runs', 'chain D: one counted run, five steps')
def _(x):
    return counted_steps(x, 'ch-delete', 'ch-delete', D_STEPS)


def d_step(x, name):
    return pair(x, 'ch-delete', D_STEPS, name)


def asked(lg, step_rx, nxt_rx):
    """The dialog messages logged between two steps of a chain."""
    a, b = lg.step(step_rx), lg.step(nxt_rx) if nxt_rx else len(lg.lines)
    return [(m, bt) for i, m, bt in lg.messages() if a < i < (b if b > 0 else len(lg.lines))]


@claim('2.5-s01', '2.5, s01 E2 deleted from G', 'no question; E2 in the bin, its modification time moved, previous '
       'parent G and location time recorded; the bin\'s, G\'s and the root\'s modification times moved')
def _(x):
    prev, cur = d_step(x, 's01-e2-recycled')
    lg = x.rlog('ch-delete')
    return all_of(check(not asked(lg, r'log s01 ', r'log s02 '), 'no question'),
                  chain_only(prev, cur, r'^(E E2 (parent|prev|t\.|usage)|G (Bin|G|Root) (children|t\.))'),
                  check(parent(cur, 'E2') == 'Bin' and cur.has(r'^E E2 prev G$'), 'E2 in the bin, previous parent G'),
                  moved_on(cur, prev, r'^E E2 t\.modified '), moved_on(cur, prev, r'^E E2 t\.location '),
                  moved_on(cur, prev, r'^G Bin t\.modified '), moved_on(cur, prev, r'^G G t\.modified '),
                  moved_on(cur, prev, r'^G Root t\.modified '))


@claim('2.5-s02', '2.5, s02 AD1 deleted', 'no question; AD1 in the bin with every KPG. string as given; its modification '
       'time moved, previous parent KeePassGate recorded')
def _(x):
    prev, cur = d_step(x, 's02-ad1-recycled')
    lg = x.rlog('ch-delete')
    return all_of(check(not asked(lg, r'log s02 ', r'log s03 '), 'no question'),
                  chain_only(prev, cur, r'^(E AD1 (parent|prev|t\.|usage)|G (Bin|KG|Root) (children|t\.))'),
                  check(parent(cur, 'AD1') == 'Bin' and cur.has(r'^E AD1 prev KG$') and
                        cur.get(r'^E AD1 S KPG\.') == prev.get(r'^E AD1 S KPG\.'), 'AD1 in the bin, its strings as given'),
                  moved_on(cur, prev, r'^E AD1 t\.modified '))


@claim('2.5-s03', '2.5, s03 GD deleted', 'no question; GD with GD1 in the bin, previous parent recorded, GD\'s '
       'modification time moved')
def _(x):
    prev, cur = d_step(x, 's03-gd-recycled')
    lg = x.rlog('ch-delete')
    return all_of(check(not asked(lg, r'log s03 ', r'log s04 '), 'no question'),
                  chain_only(prev, cur, r'^(G (GD|Bin|Root) (parent|prev|children|t\.)|E GD1 t\.accessed )'),
                  check(gparent(cur, 'GD') == 'Bin' and parent(cur, 'GD1') == 'GD' and cur.has(r'^G GD prev Root$'),
                        'GD in the bin with GD1, previous parent the root'),
                  moved_on(cur, prev, r'^G GD t\.modified '))


@claim('2.5-s04', '2.5, s04 E2 deleted inside the bin', '"Permanently delete selected nodes?" [Cancel] [OK]; OK; E2 gone, '
       'its deletion record added')
def _(x):
    prev, cur = d_step(x, 's04-e2-deleted')
    q = asked(x.rlog('ch-delete'), r'log s04 ', r'log s05 ')
    return all_of(check(q == [('Permanently delete selected nodes?', {'button2': 'Cancel', 'button1': 'OK'})],
                        'the question, [Cancel] [OK]', f'asked {q}'),
                  chain_only(prev, cur, r'^(E E2 |D (E2|count) |F groups |G (Bin|Root) (children|t\.))'),
                  check(not is_entry(cur, 'E2') and rec(cur, 'E2'), 'E2 gone with a record'))


@claim('2.5-s05', '2.5, s05 the bin emptied', '"Permanently delete all nodes from the recycle bin?" [Cancel] [OK]; OK; AD1, '
       'GD and GD1 gone, a deletion record for each')
def _(x):
    prev, cur = d_step(x, 's05-bin-emptied')
    q = asked(x.rlog('ch-delete'), r'log s05 ', None)
    return all_of(check(q == [('Permanently delete all nodes from the recycle bin?', {'button2': 'Cancel', 'button1': 'OK'})],
                        'the question, [Cancel] [OK]', f'asked {q}'),
                  chain_only(prev, cur, r'^(E (AD1|GD1) |G GD |D (AD1|GD|GD1|count) |F groups |G (Bin|Root) (children|t\.))'),
                  check(not is_entry(cur, 'AD1') and not is_entry(cur, 'GD1') and gparent(cur, 'GD') is None and
                        all(rec(cur, a) for a in ('AD1', 'GD', 'GD1')), 'AD1, GD, GD1 gone, a record each'))


@claim('2.6-runs', '2.6, counted runs', 'chain M: s01, one counted run')
def _(x):
    return counted_steps(x, 'ch-move', 'ch-move', ['s01-e1-into-n'])


@claim('2.6-s01', '2.6, s01 E1 into N', 'E1 in N; its modification time moved, previous parent G and location time '
       'recorded; G\'s, N\'s and the root\'s modification times moved; every carrier of E1 as given')
def _(x):
    (_, prev, cur), = chain_steps(x, 'ch-move', ['s01-e1-into-n'])
    return all_of(chain_only(prev, cur, r'^(E E1 (parent|prev|t\.(location|modified|accessed) )|G (G|N|Root) (children|t\.))'),
                  check(parent(cur, 'E1') == 'N' and cur.has(r'^E E1 prev G$'), 'E1 in N, previous parent G'),
                  moved_on(cur, prev, r'^E E1 t\.modified '), moved_on(cur, prev, r'^E E1 t\.location '),
                  moved_on(cur, prev, r'^G G t\.modified '), moved_on(cur, prev, r'^G N t\.modified '),
                  moved_on(cur, prev, r'^G Root t\.modified '))


@claim('2.7-runs', '2.7, counted runs', 'chain C: s01 and s02, one counted run; a second chain from the base, s03 to s05')
def _(x):
    return all_of(counted_steps(x, 'ch-copy', 'ch-copy', ['s01-e1-copied', 's02-new-entry-kg']),
                  counted_steps(x, 'ch-copy2', 'ch-copy2', ['s03-new-group-kg', 's04-new-group-root', 's05-new-entry-root']))


def new_nodes(prev, cur, kind):
    return sorted({re.match(rf'^{kind} (~\S+) ', y).group(1) for y in delta(prev, cur)[1] if re.match(rf'^{kind} ~', y)})


@claim('2.7-s01', '2.7, s01 E1 copied', 'the paste landed in G: a new entry, titled "E1 (~)", every string with its flag, '
       'the tag, the attachment and the custom data copied, no history, created time E1\'s, modification and location '
       'new; G\'s and the root\'s times moved')
def _(x):
    (_, prev, cur), = chain_steps(x, 'ch-copy', ['s01-e1-copied'])
    new = new_nodes(prev, cur, 'E')
    c = new[0] if len(new) == 1 else None

    def fields(d, a, rx):
        return sorted(y.split(' ', 2)[2] for y in d.get(rf'^E {re.escape(a)} {rx}'))
    strings_e1 = [y for y in fields(prev, 'E1', r'S ') if not y.startswith('S Title ')]
    return all_of(check(c is not None and parent(cur, c) == 'G', 'one new entry, in G', f'new entries {new}'),
                  check(value(cur, c, 'Title') == 'E1 (~)', 'titled "E1 (~)"', 'title {}'.format(value(cur, c, 'Title'))),
                  check([y for y in fields(cur, c, r'S ') if not y.startswith('S Title ')] == strings_e1 and
                        fields(cur, c, r'(A|CD|tags) ') == fields(prev, 'E1', r'(A|CD|tags) '),
                        'strings, flags, tag, attachment, custom data copied'),
                  check(cur.has(rf'^E {re.escape(c)} history\.count 0$') and
                        cur.one(rf'^E {re.escape(c)} t\.created (\S+)$') == prev.one(r'^E E1 t\.created (\S+)$') and
                        (cur.one(rf'^E {re.escape(c)} t\.modified (\S+)$') or '').startswith(RUN_DAY) and
                        (cur.one(rf'^E {re.escape(c)} t\.location (\S+)$') or '').startswith(RUN_DAY),
                        'no history, E1\'s created time, new modification and location'),
                  chain_only(prev, cur, r'^(E {} |F groups |G (G|Root) (children|t\.))'.format(re.escape(c or 'NONE'))))


def new_node_step(chain, name, kind, title, where_):
    @claim(f'2.7-{name[:3]}', f'2.7, {name}', 'a new {} "{}" in {}; expiry 2999-11-28 (off){}; {}\'s and the root\'s '
           'times moved; nothing else'.format('entry' if kind == 'E' else 'group', title, where_,
                                         ', the default user name' if kind == 'E' else ', searching and auto-type '
                                         'inherited', where_))
    def _(x):
        prev, cur = pair(x, chain, ['s01-e1-copied', 's02-new-entry-kg'] if chain == 'ch-copy' else
                         ['s03-new-group-kg', 's04-new-group-root', 's05-new-entry-root'], name)
        new = new_nodes(prev, cur, kind)
        a = new[0] if len(new) == 1 else 'NONE'
        out = [check(len(new) == 1, f'one new {kind}', f'new {new}'),
               check(cur.has(rf'^{kind} {re.escape(a)} t\.expires 0 2999-11-28T23:59:59Z$'), 'expiry 2999-11-28 off')]
        if kind == 'E':
            out.append(check(value(cur, a, 'Title') == title and parent(cur, a) == where_ and
                             value(cur, a, 'UserName') == 'invented-default-user', 'title, place, default user name'))
            groups = ('KG', 'Root') if where_ == 'KG' else ('Root',)
        else:
            out.append(check(cur.has(rf'^G {re.escape(a)} name "{title}"$') and gparent(cur, a) == where_ and
                             cur.has(rf'^G {re.escape(a)} flags .* search=inherit autotype=inherit '),
                             'name, place, searching and auto-type inherited'))
            groups = ('KG', 'Root') if where_ == 'KG' else ('Root',)
        out.append(chain_only(prev, cur, r'^({} {} |F groups |G ({}) (children|t\.))'.format(kind, re.escape(a), '|'.join(groups))))
        out += [moved_on(cur, prev, rf'^G {g} t\.modified ') for g in groups]
        if where_ == 'KG':
            out.append(check(cur.get(r'^E (AD|PA|GR|LF|RA|RT|RV|PR|WD|MK)\d ') == prev.get(r'^E (AD|PA|GR|LF|RA|RT|RV|PR|WD|MK)\d '),
                             'the store\'s entries as given'))
        return all_of(*out)


new_node_step('ch-copy', 's02-new-entry-kg', 'E', 'phone-entry-in-kg', 'KG')
new_node_step('ch-copy2', 's03-new-group-kg', 'G', 'phone-group-in-kg', 'KG')
new_node_step('ch-copy2', 's04-new-group-root', 'G', 'phone-group-root', 'Root')
new_node_step('ch-copy2', 's05-new-entry-root', 'E', 'phone-entry-root', 'Root')


@claim('2-step-diffs', '2.2 to 2.7, the ground', 'every step diff the layout wrote is the difference of the dump before it '
       'and its own')
def _(x):
    out, n = [], 0
    for chain, start in (('ch-entry', 'B41'), ('ch-records', 'B41'), ('ch-group', 'B41'), ('ch-group2', 'B41'),
                         ('ch-delete', 'B41'), ('ch-move', 'B41'), ('ch-copy', 'B41'), ('ch-copy2', 'B41'),
                         ('ch-history-r1', 'HL')):
        names = sorted(f[:-len('.step.diff.txt')] for f in os.listdir(x.path('runs', 'kpdx', chain))
                       if f.endswith('.step.diff.txt'))
        prev = x.base(start)
        for name in names:
            cur = x.step(chain, name)
            d = read(x.path('runs', 'kpdx', chain, name + '.step.diff.txt'))
            gone = Counter(y[2:] for y in d if y.startswith('< '))
            new = Counter(y[2:] for y in d if y.startswith('> '))
            a, b = Counter(prev.lines), Counter(cur.lines)
            n += 1
            out.append(check((gone, new) == (a - b, b - a), '', f'{chain} {name}: not the diff of its dumps'))
            prev = cur
    out.append(check(n == 25, f'{n} step diffs are the differences of their dumps', f'{n} step diffs'))
    return all_of(*out)


# ------------------------------------------------------------------ 3 both merge paths

MF_PD = ['mfPD-r1', 'mfPD-r2', 'mfPD-r4', 'mfPDhang-r1', 'mfPDhang-r2']
MF_DP = ['mfDP-r1', 'mfDP-r2', 'mfDP-r3']
EXTM_PD, EXTM_DP = ['extmPD-r2', 'extmPD-r3'], ['extmDP-r1', 'extmDP-r2']
EXTR_PD, EXTR_DP = ['extrPD-r1', 'extrPD-r2', 'extrPD-r3'], ['extrDP-r1']
EXTS_PD, EXTS_DP = ['extsPD-r1', 'extsPD-r2'], ['extsDP-r2']
# The main pair's merges with the phone's copy open, and with the desktop's: which of them never end
# is read off their files (`ended`), since it is not the same runs from one run of the batches to
# the next.
PD_RUNS, DP_RUNS = MF_PD + EXTM_PD, MF_DP + EXTM_DP


def progress_shown(lg, start=0):
    seen = [i for i in lg.all(re.escape(PROGRESS[0])) if i > start]
    return bool(seen) and any(PROGRESS[1] in y for y in lg.lines[seen[-1]:seen[-1] + 3])


def answered(lg):
    """The line of the last press on OK or on the overflow menu's answer."""
    ok = list(lg.all(r"  tapped \(\d+, \d+\) '(OK|Merge data|Save data)'$"))
    return ok[-1] if ok else -1


def written_after_ok(lg, name):
    """Seconds from the press on OK (or on the answer) to the time of the file the case pulled."""
    i, dev = answered(lg), lg.device(name)
    if i < 0 or not dev or not dev['mtime']:
        return None
    return (utc(dev['mtime']) - at(lg.lines[i])).total_seconds()


def left_as(run):
    """The copy a merge of the main pair that never ended leaves the file as: the open copy after
    "Merge from ...", the arriving copy pushed over it before Merge data."""
    pd = 'PD' in run
    if run.startswith('ext'):
        return 'DESK' if pd else 'PHONE'
    return 'PHONE' if pd else 'DESK'


def ended(x, run):
    return x.b(run).lines != x.base(left_as(run)).lines


def merged(x, runs):
    """The runs of `runs` the ground holds whose merge ended."""
    return [r for r in runs if x.exists('B', 'kpdx', r) and ended(x, r)]


def never_watched(lg, run, bound):
    """A merge watched to its bound and never ended: the file unchanged at the bound, the progress
    dialog at every look, KeePassDX busy at every sample."""
    looks = [i for i, y in enumerate(lg.lines) if i > answered(lg) and
             (re.search(r'flow:\d+ list$', y) or re.search(r'\]   watch \d+ s: the screen in front', y))]
    samples = lg.samples()
    shown = bool(looks) and all(any(PROGRESS[0] in y for y in lg.lines[i + 1:i + 14]) for i in looks)
    return check(any(f'UNCHANGED after {bound} s' in y for y in lg.lines) and shown and bool(samples) and
                 all(c > 50 for c, _ in samples.values()), '',
                 f'{run}: never ended? unchanged after {bound} s, progress at {len(looks)} looks {shown}, '
                 f'samples {samples}')


@claim('3.1-mfPD', '3.1, Merge from ..., PD', '5 counted runs; no dialog; the drawer item, the check of the open '
       'database\'s first password characters, the picker, the arriving file\'s password; 3 runs a merge, 2 never '
       'ended: the progress dialog at every look until the watch ended, 148 s after the answer, the process at 120 to '
       '141 % CPU at 15 and 60 s, nothing written')
def _(x):
    out = [counted_b(x, MF_PD)]
    cpu = []
    for r in MF_PD:
        lg = x.blog(r)
        out.append(check(not lg.messages() and lg.step(r'tap menu_merge_from$') >= 0 and
                         lg.step(r'type setup_check_password_edit_text dumm$') >= 0 and
                         lg.step(r'include picker-src\.flow$') >= 0 and lg.step(r'typepw password_text_view ') >= 0,
                         '', f'{r}: the steps or a dialog'))
        if ended(x, r):
            out.append(check(x.b(r).lines != x.base('DESK').lines, '', f'{r}: not a merge'))
            continue
        out.append(never_watched(lg, r, 138))
        end = lg.find(r'UNCHANGED after 138 s, the bound')
        secs = (at(lg.lines[end]) - at(lg.lines[answered(lg)])).total_seconds() if end > 0 else 0
        out.append(check(148 <= secs < 149, '', f'{r}: the watch ended {secs:.1f} s after the answer'))
        cpu += [v for k, v in lg.cpu().items() if k in (15, 60)]
    never = [r for r in MF_PD if not ended(x, r)]
    out.append(check(len(never) == 2 and len(cpu) == 4 and round(min(cpu)) == 120 and round(max(cpu)) == 141,
                     f'3 merged, never ended: {", ".join(never)}, at {sorted(cpu)} % CPU', f'never {never}, cpu {cpu}'))
    return all_of(*out)


@claim('3.1-mfPD-written', '3.1, Merge from ..., PD', 'the 3 merges written at once, the file\'s time within a second of '
       'the answer')
def _(x):
    out = []
    for r in merged(x, MF_PD):
        w = written_after_ok(x.blog(r), 'kpdx-{}.kdbx'.format(re.sub(r'-r\d+$', '', r)))
        out.append(check(w is not None and -1 <= w <= 1, f'{r}: {w:+.2f} s' if w is not None else '',
                         f'{r}: the file\'s time {w} s from the logged press on OK'))
    return all_of(*out, check(len(out) == 3, f'{len(out)} merges'))


@claim('3.1-mfDP', '3.1, Merge from ..., DP', '3 counted runs; no dialog; a merge every run')
def _(x):
    return all_of(counted_b(x, MF_DP),
                  *[check(not x.blog(r).messages() and ended(x, r) and x.b(r).lines != x.base('PHONE').lines,
                          f'{r}: merged, no dialog') for r in MF_DP])


def outside_dialog(lg, run):
    """The external-change dialog at the return from the home screen: its words, one button OK."""
    d = lg.outside()
    home = lg.step(r'key HOME$')
    back = lg.step(r'sh monkey ', home)
    if not d:
        return check(False, '', f'{run}: no dialog')
    i, msg, bt = d[0]
    m = re.findall(r'([A-Z][a-z]{2} \d+, \d{4} \d+:\d\d:\d\d [AP]M), ([\d.]+) kB', msg)
    times = [stamp(y[0], '%b %d, %Y %I:%M:%S %p') for y in m]
    return all_of(check(msg.startswith(DIALOG_HEAD + '\\n\\n') and msg.endswith('\\n\\n' + DIALOG_TAIL) and
                        len(m) == 2 and bt == {'button1': 'OK'}, '', f'{run}: {msg[:60]!r} {bt}'),
                  check(0 <= home < back < i, '', f'{run}: HOME {home}, launcher {back}, dialog {i}'),
                  check(len(times) == 2 and (times[1] - times[0]).total_seconds() > 10, '', f'{run}: {times}'))


def ext_rows(x, runs, answer):
    out = [counted_b(x, runs)]
    for r in runs:
        lg = x.blog(r)
        out.append(outside_dialog(lg, r))
        first = lg.outside()
        out.append(check(bool(first) and lg.step(rf'tapuntil More\.options \^{answer}\.data\$') > first[0][0], '',
                         f'{r}: the overflow menu after OK'))
    out.append(check(True, f'{len(runs)} runs: the dialog at the return, its words and OK alone, the new time more than 10 s '
                     f'later; the overflow menu; {answer} data'))
    return out


@claim('3.1-extmPD', '3.1, external change, Merge data, PD', '2 counted runs; the dialog at the return; after OK the '
       'overflow menu; Merge data; both never ended: the progress dialog at every look, still 161 s after the answer, '
       'the process busy (103 to 133 % CPU at 15, 60 and 150 s), nothing written, the arriving copy left as pushed')
def _(x):
    out = ext_rows(x, EXTM_PD, 'Merge')
    cpu = []
    for r in EXTM_PD:
        lg = x.blog(r)
        out.append(never_watched(lg, r, 150))
        last = lg.all(r'flow:\d+ list$')[-1]
        late = (at(lg.lines[last]) - at(lg.lines[answered(lg)])).total_seconds()
        out.append(check(161 <= late < 162 and any(PROGRESS[0] in y for y in lg.lines[last:last + 14]) and
                         x.b(r).lines == x.base('DESK').lines, '', f'{r}: the last look {late:.1f} s after the answer'))
        cpu += list(lg.cpu().values())
    never = [r for r in EXTM_PD if not ended(x, r)]
    return all_of(*out, check(never == EXTM_PD and len(cpu) == 6 and round(min(cpu)) == 103 and round(max(cpu)) == 133,
                              f'never ended: {", ".join(never)}, at {sorted(cpu)} % CPU', f'never ended: {never}, cpu {cpu}'))


@claim('3.1-extmDP', '3.1, external change, Merge data, DP', '2 counted runs; the same as Merge from DP')
def _(x):
    out = ext_rows(x, EXTM_DP, 'Merge')
    out += [same_items(x.b('mfDP-r1'), x.b(r), r'^G Root t\.accessed ', f'{r} against mfDP-r1: ') for r in EXTM_DP]
    return all_of(*out)


def reloaded(x, run):
    lg = x.blog(run)
    msgs = lg.messages()
    return check(len(msgs) == 2 and msgs[1][1] == RELOAD and msgs[1][2] == {'button2': 'Cancel', 'button1': 'OK'} and
                 lg.find(r"  (maybe )?tapped \(\d+, \d+\) 'OK'$", msgs[1][0]) > msgs[1][0],
                 '', f'{run}: {[m[1][:40] for m in msgs]}')


def plus_entry(x, run, given):
    """The given copy and one new entry, titled as the log typed it, nothing else."""
    d, g = x.b(run), x.base(given)
    typed = [re.search(r' type \^Title\$ (\S+)$', y).group(1) for y in x.blog(run).lines
             if re.search(r' type \^Title\$ (\S+)$', y)]
    new = new_nodes(g, d, 'E')
    a = new[0] if len(new) == 1 else 'NONE'
    return all_of(check(len(new) == 1 and typed and value(d, a, 'Title') == typed[-1],
                        '{}: the entry {}'.format(run, typed[-1] if typed else '-'), f'{run}: new {new}, typed {typed}'),
                  only(g, d, rf'^(E {re.escape(a)} |F groups |G (PW|Root) (children|t\.))',
                       f'{run} against {given}: '))


@claim('3.1-extrPD', '3.1, external change, Reload data, PD', '3 counted runs; the dialog; then "Reloading the database '
       'will delete the locally modified data." [Cancel] [OK]; OK; nothing written: the arriving copy byte for byte; '
       'in the run that added an entry, the arriving copy and the entry, nothing else')
def _(x):
    out = ext_rows(x, EXTR_PD, 'Reload') + [reloaded(x, r) for r in EXTR_PD]
    out += [check(x.b(r).sha == x.base('DESK').sha, f'{r}: DESK byte for byte') for r in ('extrPD-r1', 'extrPD-r2')]
    out.append(plus_entry(x, 'extrPD-r3', 'DESK'))
    return all_of(*out)


@claim('3.1-extrDP', '3.1, external change, Reload data, then an entry, DP', '1 counted run; as above; the entry editor '
       'then opened with no further dialog; the arriving copy and the new entry, nothing else')
def _(x):
    return all_of(*ext_rows(x, EXTR_DP, 'Reload'), reloaded(x, 'extrDP-r1'),
                  check(len(x.blog('extrDP-r1').messages()) == 2, 'no further dialog'), plus_entry(x, 'extrDP-r1', 'PHONE'))


@claim('3.1-extsPD', '3.1, external change, Save data, PD', '2 counted runs; the dialog; Save data wrote the file at once, '
       'no further question; the open copy whole, no line but the root group\'s access time differing from the '
       'phone\'s copy; every desktop change gone')
def _(x):
    out = ext_rows(x, EXTS_PD, 'Save')
    for r in EXTS_PD:
        v = mverdict(x.b(r), x.keys)
        out += [check(len(x.blog(r).messages()) == 1, f'{r}: one question'),
                same_items(x.base('PHONE'), x.b(r), r'^G Root t\.accessed ', f'{r} against PHONE: '),
                check(v['RV2 revocation entry'] == 'absent' and v['RV2 key KPG.Revoked.c3'] == 'ABSENT' and
                      v['NewKey custom data'] == 'ABSENT' and v['DZ record (no entry)'] == 'ABSENT' and
                      v['X1 desk-deleted'].startswith('x1-old') and v['P1 desk only'].startswith('p1-old'),
                      f'{r}: the desktop\'s changes gone')]
    return all_of(*out)


@claim('3.1-extsDP', '3.1, external change, Save data, DP', '1 counted run; the open copy (the desktop\'s) whole: every '
       'phone change gone')
def _(x):
    return all_of(*ext_rows(x, EXTS_DP, 'Save'),
                  same_items(x.base('DESK'), x.b('extsDP-r2'), r'^G Root t\.accessed ', 'extsDP-r2 against DESK: '))


@claim('3.1-counts', '3.1 and 11', 'item 2: Merge from PD 5 and DP 3, Merge data PD 2 and DP 2, Reload data PD 3 and '
       'DP 1, Save data PD 2 and DP 1: 19 counted runs')
def _(x):
    runs = MF_PD + MF_DP + EXTM_PD + EXTM_DP + EXTR_PD + EXTR_DP + EXTS_PD + EXTS_DP
    main = [r for r in os.listdir(x.path('B', 'kpdx')) if re.match(r'^(mf(PD|DP|PDhang)|ext[mrs](PD|DP))-r\d$', r)]
    return check(len(runs) == 19 and sorted(main) == sorted(runs), '19 runs, every one of the main pair the ground holds',
                 f'named {len(runs)}, the ground {sorted(set(main) ^ set(runs))}')


# 3.2: each column's files and what the paper's cell is, as the merge reading prints it; a KeePassDX
# column is every merge of its direction that ended.
COLUMNS = (('KeePassDX, PD', 'dx', PD_RUNS), ('KeePass, phone open', 'kp', ('PHONE', 'DESK')),
           ('KeePassDX, DP', 'dx', DP_RUNS), ('KeePass, desktop open', 'kp', ('DESK', 'PHONE')))
PRESENT = ('in KG', 'in KG', 'in KG', 'present', 'in KG', 'present')
ROWS = [
    ('RV2', 'RV2 revocation entry', ('in KG',) * 4),
    ('RV2-key', 'RV2 key KPG.Revoked.c3', ('present',) * 4),
    ('DRV2', 'RV2 record DRV2', ('ABSENT', 'present', 'present', 'present')),
    ('new-records', ('AD3 admission entry', 'GR3 grant entry', 'PR2 removal entry', 'PR2 key', 'WD2 withdrawal entry',
                     'WD2 key'), (PRESENT,) * 4),
    ('NewKey', 'NewKey custom data', ('present',) * 4),
    ('DZ', 'DZ record (no entry)', ('ABSENT', 'present', 'present', 'present')),
    ('X1', 'X1 desk-deleted', ('absent (no record)', 'absent (record)', 'absent (record)', 'absent (record)')),
    ('X2', 'X2 desk-del, phone-later', ('x2-old in PW user=x2-changed-on-phone',) * 2 +
     ('x2-old in PW (record too) user=x2-changed-on-phone', 'x2-old in PW user=x2-changed-on-phone')),
    ('X3', 'X3 phone-del, desk-later', ('x3-old in PW (record too) user=x3-changed-on-desktop',) +
     ('x3-old in PW user=x3-changed-on-desktop',) * 3),
    ('X4', 'X4 phone-deleted', ('absent (record)', 'absent (record)', 'absent (no record)', 'absent (record)')),
    ('P1-P2', ('P1 desk only', 'P2 phone only'), (('p1-desktop in PW [history: p1-old]',
                                                   'p2-phone in PW [history: p2-old]'),) * 4),
    ('Q1', 'Q1 desk older', ('q1-phone in PW [history: q1-old,q1-desktop]',) * 4),
    ('Q2', 'Q2 desk newer', ('q2-desktop in PW [history: q2-old,q2-phone]',) * 4),
    ('Q3', 'Q3 equal times', ('q3-phone in PW [history: q3-old]', 'q3-desktop in PW [history: q3-old]',
                              'q3-desktop in PW [history: q3-old]', 'q3-phone in PW [history: q3-old]')),
    ('ND-NPh', ('ND desk new', 'NPh phone new'), (('in PW', 'in PW'),) * 4),
    ('Y3', 'Y3 desk move PW->N', ('in N prev=-', 'in N prev=PW', 'in PW prev=PW', 'in N prev=PW')),
    ('Y4', 'Y4 desk->N, phone->G', ('in G',) * 4),
    ('Y5', 'Y5 phone ->N, mod time', ('in N',) * 4),
    ('Y6', 'Y6 phone ->N, no mod', ('in PW', 'in N', 'in N', 'in N')),
    ('GD', ('GD group desk-deleted', 'GD1 phone-later'),
     (('absent, no record', 'absent (no record)'), ('under Root, no record', 'gd1-phone in GD [history: gd1-old]'),
      ('under Root, record', 'gd1-phone in GD [history: gd1-old] (record too)'),
      ('under Root, no record', 'gd1-phone in GD [history: gd1-old]'))),
    ('NA', ('NA tree desk-deleted', 'NA1 NB1 NC1'),
     (('absent, no record; NB absent, no record; NC absent, no record',
       'absent (no record); absent (no record); absent (no record)'),
      ('absent, record; NB absent, record; NC absent, record', 'absent (record); absent (record); absent (record)'),
      ('under Root, record; NB under NA, record; NC under NB, record', 'absent (record); absent (record); absent (record)'),
      ('absent, record; NB absent, record; NC absent, record', 'absent (record); absent (record); absent (record)'))),
    ('base', ('base records', 'base keys'), ((' '.join(a + ':y' for a in BASE_RECORDS), '16 KPG. keys'),) * 4),
    ('deletions', 'deletion records', ('6: D1 D2 DRT1 DRV1 X3 X4', '14: D1 D2 DRT1 DRV1 DRV2 DZ NA NA1 NB NB1 NC NC1 X1 X4',
                                       '16: D1 D2 DRT1 DRV1 DRV2 DZ GD GD1 NA NA1 NB NB1 NC NC1 X1 X2',
                                       '14: D1 D2 DRT1 DRV1 DRV2 DZ NA NA1 NB NB1 NC NC1 X1 X4')),
]


def column_dumps(x, kind, files):
    """A column's files: the KeePassDX results of the merges that ended, neither copy as given."""
    if kind == 'dx':
        out = []
        for r in merged(x, files):
            d = x.b(r)
            if d.lines in (x.base('PHONE').lines, x.base('DESK').lines):
                raise ValueError(f'{r} left a copy as given, no merge')
            out.append((r, d))
        return out
    return [(f'kp {files[0]} open', x.expect('PD', files[0], files[1]))]


def row32(name, labels, cells):
    labels = (labels,) if isinstance(labels, str) else labels

    def cell(c):
        return c if isinstance(c, str) else '; '.join(c)

    @claim(f'3.2-{name}', f'3.2, {name}', ' | '.join(f'{c[0]}: {cell(cells[i])}' for i, c in enumerate(COLUMNS)))
    def _(x):
        out = []
        for (col, kind, files), want in zip(COLUMNS, cells):
            want = (want,) if isinstance(want, str) else tuple(want)
            for run, d in column_dumps(x, kind, files):
                v = mverdict(d, x.keys)
                got = tuple(v[k] for k in labels)
                out.append(check(got == want, '', '{}, {}: {}'.format(col, run, ' | '.join(got))))
        n = len(merged(x, PD_RUNS)) + len(merged(x, DP_RUNS))
        out.append(check(True, f'every column: {n} KeePassDX results and KeePass\'s two'))
        return all_of(*out)


for _row in ROWS:
    row32(*_row)


@claim('3.2-NewKey-time', '3.2, KPG.NewKey', 'with the phone\'s copy open, KeePassDX keeps KPG.NewKey with its per-key '
       'time')
def _(x):
    pd = merged(x, PD_RUNS)
    return all_of(*[check(x.b(r).has(r'^M CD KPG\.NewKey = .*@%s$' % (T % 18)), '', f'{r}: no time') for r in pd],
                  check(bool(pd), f'{len(pd)} results'))


@claim('3.2-Y3-Y6-places', '3.2, Y3 and Y6', 'Y3 with the phone\'s copy open: previous parent dropped, location time not '
       'moved; Y6 with the desktop\'s copy open: previous parent and location time differ from KeePass\'s')
def _(x):
    kp = x.expect('PD', 'DESK', 'PHONE')
    pd, dp = column_dumps(x, 'dx', PD_RUNS), column_dumps(x, 'dx', DP_RUNS)
    out = [check(d.one(r'^E Y3 t\.location (\S+)$') == x.base('PHONE').one(r'^E Y3 t\.location (\S+)$'), '',
                 '{}: Y3 location {}'.format(r, d.one(r'^E Y3 t\.location (\S+)$'))) for r, d in pd]
    out += [check(d.get(r'^E Y6 (prev|t\.location) ') != kp.get(r'^E Y6 (prev|t\.location) '), '',
                  f'{r}: Y6 as KeePass') for r, d in dp]
    return all_of(*out, check(True, 'Y3\'s location the phone\'s copy\'s; Y6 apart from KeePass\'s'))


@claim('3.2-NA-empty', '3.2, NA NB NC, DP', 'the three groups back, empty: their entries gone')
def _(x):
    return all_of(*[check(x.b(r).has(r'^G NA children groups=1 entries=0$') and
                          x.b(r).has(r'^G NB children groups=1 entries=0$') and
                          x.b(r).has(r'^G NC children groups=0 entries=0$'), '', r) for r in merged(x, DP_RUNS)],
                  check(True, f'NA, NB, NC empty in {len(merged(x, DP_RUNS))} results'))


@claim('3.2-alike', '3.2, the first paragraph', 'KeePassDX\'s results within each direction read back alike in every run '
       'that ended, but for the root group\'s access time: with the phone\'s copy open only Merge from ended, with the '
       'desktop\'s Merge from and Merge data alike')
def _(x):
    out = []
    pd, dp = merged(x, PD_RUNS), merged(x, DP_RUNS)
    for runs in (pd, dp):
        out += [same_items(x.b(runs[0]), x.b(r), r'^G Root t\.accessed ', f'{r} against {runs[0]}: ')
                for r in runs[1:]]
    return all_of(*out, check(not set(pd) & set(EXTM_PD) and set(EXTM_DP) <= set(dp),
                              f'{len(pd)} PD results (Merge from) and {len(dp)} DP results alike', f'PD {pd}, DP {dp}'))


@claim('3.2-verdict-lines', '3.2, the ground', 'the verdict lines the layout wrote of KeePassDX\'s and KeePass\'s results '
       '(verdicts-dx.txt, expect\\PD\\verdict.txt) are the reading of their dumps, each KeePassDX block of every run of its '
       'file name that ended, but the deletion order; the block of kpdx-mfPD.kdbx reads DXMFPD, mfPD-r4\'s file')
def _(x):
    out = []
    dx = verdict_blocks(x.path('expect', 'PD', 'verdicts-dx.txt'))
    for f, dumps in (('kpdx-mfPD.kdbx', [x.base('DXMFPD')] + [x.b(r) for r in merged(x, MF_PD)]),
                     ('kpdx-mfDP.kdbx', [x.b(r) for r in MF_DP]), ('kpdx-extrDP.kdbx', [x.b(r) for r in EXTR_DP]),
                     ('kpdx-extsPD.kdbx', [x.b(r) for r in EXTS_PD])):
        want = {k: v for k, v in dx.get(f, {}).items() if k != 'deletion order'}
        got = mverdict(dumps[0], x.keys)
        out.append(check(bool(want) and all(mverdict(d, x.keys) == want for d in dumps), '',
                         f'{f}: {[(k, got.get(k), want[k]) for k in want if got.get(k) != want[k]][:2]}'))
    kp = verdict_blocks(x.path('expect', 'PD', 'verdict.txt'))
    for o, a in (('PHONE', 'DESK'), ('DESK', 'PHONE')):
        want = {k: v for k, v in kp.get(f'kp-{o}-open-{a}-arriving.kdbx', {}).items() if k != 'deletion order'}
        got = mverdict(x.expect('PD', o, a), x.keys)
        out.append(check(bool(want) and got == want, '', f'kp {o} open: {[(k, got.get(k), want[k]) for k in want if got.get(k) != want[k]][:2]}'))
    return all_of(*out, check(True, '4 KeePassDX blocks, 2 KeePass blocks'))


# ------------------------------------------------------------------ 4 the overwrite

# case, how, arriving, mode, runs, dialogs (where), the file afterwards, the desktop's changes
OW = [
    ('fg-diff-equal', 'fg', 'NEW-diff', 'equal', ['r1'], 0, 'OLD', 'LOST'),
    ('fg-diff-plus1', 'fg', 'NEW-diff', 'plus1', ['r1'], 0, 'OLD', 'LOST'),
    ('fg-diff-plus5', 'fg', 'NEW-diff', 'plus5', ['r1', 'r2'], 0, 'OLD', 'LOST'),
    ('fg-diff-plus9', 'fg', 'NEW-diff', 'plus9', ['r1'], 0, 'OLD', 'LOST'),
    ('fg-diff-plus10', 'fg', 'NEW-diff', 'plus10', ['r1', 'r2'], 0, 'OLD', 'LOST'),
    ('fg-diff-plus11', 'fg', 'NEW-diff', 'plus11', ['r2', 'r3'], 2, 'OLD', 'LOST'),
    ('fg-diff-plus15', 'fg', 'NEW-diff', 'plus15', ['r2'], 2, 'OLD', 'LOST'),
    ('fg-diff-plus60', 'fg', 'NEW-diff', 'plus60', ['r1', 'r2'], 2, 'OLD', 'LOST'),
    ('fg-diff-earlier', 'fg', 'NEW-diff', 'earlier', ['r1'], 0, 'OLD', 'LOST'),
    ('fg-same-equal', 'fg', 'NEW-same', 'equal', ['r1'], 0, 'OLD', 'LOST'),
    ('fg-same-plus5', 'fg', 'NEW-same', 'plus5', ['r1'], 0, 'OLD', 'LOST'),
    ('fg-same-plus60', 'fg', 'NEW-same', 'plus60', ['r1'], 2, 'OLD', 'LOST'),
    ('fg-ident-plus60', 'fg', 'NEW-ident', 'plus60', ['r1'], 2, 'OLD', 'NONE'),
    ('bg-diff-plus5', 'bg', 'NEW-diff', 'plus5', ['r1'], 0, 'OLD', 'LOST'),
    ('bg-diff-plus60', 'bg', 'NEW-diff', 'plus60', ['r1', 'r2'], 1, 'OLD', 'LOST'),
    ('inplace-diff-plus5', 'inplace', 'NEW-diff', 'plus5', ['r1'], 0, 'OLD-bin', 'LOST'),
    ('inplace-diff-plus60', 'inplace', 'NEW-diff', 'plus60', ['r1'], 0, 'OLD-bin', 'LOST'),
    ('kill-diff-plus5', 'kill', 'NEW-diff', 'plus5', ['r1'], 0, 'NEW-diff', 'KEPT'),
    ('lock-diff-plus5', 'lock', 'NEW-diff', 'plus5', ['r1'], 0, 'NEW-diff', 'KEPT'),
    ('lock-diff-plus60', 'lock', 'NEW-diff', 'plus60', ['r1'], 0, 'NEW-diff', 'KEPT'),
    ('noauto-merge-plus60', 'noauto', 'NEW-diff', 'plus60', ['r1'], 2, 'NEW-diff-bytes', 'KEPT'),
    ('noauto-save-plus60', 'noauto', 'NEW-diff', 'plus60', ['r2'], 2, 'OLD', 'LOST'),
]
OW_TAGS = [f'ow-{c[0]}-{r}' for c in OW for r in c[4]]


def final_verdicts(x):
    """{run: {dialogs, owverdict line, devstat lines}} of logs\\final-verdicts.txt."""
    out, cur, run = {}, None, None
    for y in read(x.path('logs', 'final-verdicts.txt')):
        m = re.match(r'^### (ow-\S+) dialogs (\d+)$', y)
        if m:
            run = m.group(1)
            cur = out.setdefault(run, {'dialogs': int(m.group(2)), 'verdict': None, 'devstat': []})
            continue
        if y.startswith('### '):
            cur = None
        elif cur is not None and y.startswith('devstat '):
            cur['devstat'].append(y)
        elif cur is not None and ": NEW's changes " in y:
            # A verdict counts for the run it names, under the run's own heading.
            cur['verdict'] = y if y.startswith(f'kpdx-{run}.kdbx: ') else None
    return out


def stat_matches(dev, stat):
    return bool(dev and stat and dev['sha'].startswith(stat[-1].split('sha256 ')[1].strip()))


def ow_row(case, how, arriving, mode, runs, dialogs, after, changes):
    tags = [f'ow-{case}-{r}' for r in runs]
    label = '4.1-' + case.replace('-diff', '')

    @claim(label + '-runs', f'4.1, {case}, counted runs', str(len(tags)))
    def _(x):
        return counted_r(x, tags)

    @claim(label + '-replacement', f'4.1, {case}, replacement', f'{arriving}, {mode}, relative to the opened file\'s time')
    def _(x):
        out = []
        for t in tags:
            lg = x.rlog(t)
            rp = lg.replace()
            if rp is None:
                out.append(check(False, '', f'{t}: no replacement'))
                continue
            d = (utc(rp['mtime']) - utc(rp['before_mtime'])).total_seconds()
            want = {'equal': 0, 'earlier': -3600}.get(mode, int(mode[4:]) if mode.startswith('plus') else None)
            out.append(check(rp['from'] == arriving and rp['mode'] == mode and rp['sha'] == x.base(arriving).sha and
                             d == want and (mode != 'equal' or rp['mtime'] == rp['before_mtime']),
                             '', '{}: {} {}, {:+.3f} s'.format(t, rp['from'], rp['mode'], d)))
            if how == 'bg':
                home, back = lg.step(r'key HOME$'), lg.step(r'sh monkey ', rp['at'])
                out.append(check(0 <= home < rp['at'] < back, '', f'{t}: HOME, replacement, launcher'))
            if how == 'kill':
                stop = lg.step(r'sh am force-stop ')
                out.append(check(0 <= stop < rp['at'] < lg.step(r'sh monkey ', rp['at']), '', f'{t}: force-stop first'))
            if how == 'lock':
                lock = lg.step(r'tap menu_lock_all$')
                out.append(check(0 <= lock < rp['at'] < lg.step(r'waitfor password_text_view', rp['at']),
                                 '', f'{t}: the lock first'))
        out.append(check(True, f'{arriving}, {mode} in {len(tags)} runs'))
        return all_of(*out)

    shown = {0: 'nothing' if how != 'bg' else 'nothing at the return',
             1: 'the dialog at the return; OK; the entry added and saved with no further question',
             2: 'the dialog twice, OK each time; no other question'}[dialogs]

    @claim(label + '-showed', f'4.1, {case}, what the program showed', shown)
    def _(x):
        out = []
        for t in tags:
            lg = x.rlog(t)
            msgs = lg.messages()
            outside = lg.outside()
            ok = len(msgs) == dialogs and len(outside) == dialogs and all(b == {'button1': 'OK'} for _, _, b in outside)
            if ok and dialogs == 2 and how == 'fg':
                ed, val = lg.step(r'tapuntil fab_add_entry '), lg.step(r'tapuntil entry_edit_validate ')
                ok = ed < outside[0][0] < lg.step(r'type \^Title\$ ') < val < outside[1][0]
            if ok and dialogs == 1:
                back = lg.step(r'sh monkey ', lg.replace()['at'])
                ok = back < outside[0][0] < lg.step(r'include kpdx-ow-add\.flow$')
            out.append(check(ok, '', f'{t}: {len(msgs)} messages, {len(outside)} of them the dialog'))
        return all_of(*out, check(True, f'{len(tags)} runs: {dialogs} dialog(s) each'))

    def entry_ok(d, t):
        titles = phone_titles(d)
        return check(titles in (['phone-' + t], ['phone-ow']), '', f'{t}: phone entries {titles}')

    what = {'OLD': "OLD and the phone's entry, nothing else but the root group's times",
            'OLD-bin': 'OLD with E2 in the bin', 'NEW-diff': "NEW-diff and the phone's entry",
            'NEW-diff-bytes': "NEW-diff byte for byte: the phone's entry in no file"}[after]

    @claim(label + '-file', f'4.1, {case}, the file afterwards', what)
    def _(x):
        out = []
        for t in tags:
            d = x.readback(t)
            if after == 'NEW-diff-bytes':
                lg = x.rlog(t)
                dev = lg.device()
                stat = [y.split('| ', 1)[1] for y in lg.lines if '| devstat after-answer:' in y]
                out.append(check(bool(dev) and dev['sha'] == x.base('NEW-diff').sha and stat_matches(dev, stat),
                                 f'{t}: the device file NEW-diff\'s bytes after the answer'))
                continue
            if d is None:
                fv = final_verdicts(x)
                v = fv.get(t, {}).get('verdict') or ''
                stat = [y for y in fv.get(t, {}).get('devstat', []) if y.startswith('devstat after-')]
                want = "NEW's changes KEPT" if after == 'NEW-diff' else "NEW's changes LOST"
                out.append(check(stat_matches(x.rlog(t).device(), stat) and want in v and v.endswith('| phone: phone-ow'),
                                 f'{t}: no read-back; the owverdict line: {v[:60]}',
                                 f'{t}: no read-back and no owverdict line for its file'))
                continue
            if after == 'OLD':
                out.append(only(x.base('OLD'), d, r'^(E ~\S+ |F groups |G Root (children|t\.))', f'{t}: '))
                out.append(entry_ok(d, t))
            elif after == 'OLD-bin':
                out.append(only(x.base('OLD'), d, r'^(E E2 (parent|prev|t\.|usage)|G (Bin|G|Root) (children|t\.))',
                                f'{t}: '))
                out.append(check(parent(d, 'E2') == 'Bin' and not phone_titles(d), '', f'{t}: E2 not in the bin'))
            else:
                out.append(only(x.base('NEW-diff'), d, r'^(E ~\S+ |F groups |G Root (children|t\.))', f'{t}: '))
                out.append(entry_ok(d, t))
        return all_of(*out, check(True, f'{len(tags)} runs'))

    @claim(label + '-changes', f'4.1, {case}, the desktop\'s changes',
           {'LOST': 'lost', 'KEPT': 'kept', 'NONE': 'nothing to lose: the arriving file held no change'}[changes])
    def _(x):
        out = []
        for t in tags:
            d = x.readback(t)
            if changes == 'NONE':
                out.append(check(x.base('NEW-ident').sha == x.base('OLD').sha and d is not None and
                                 owverdict(d, x.keys) == 'LOST', f'{t}: NEW-ident is OLD\'s bytes'))
            elif after == 'NEW-diff-bytes':
                dev = x.rlog(t).device()
                out.append(check(bool(dev) and dev['sha'] == x.base('NEW-diff').sha, f'{t}: kept (NEW-diff\'s bytes)'))
            elif d is None:
                v = final_verdicts(x).get(t, {}).get('verdict') or ''
                out.append(check(f"NEW's changes {changes}" in v, f'{t}: {changes} (owverdict)',
                                 f'{t}: no read-back and no owverdict line'))
            else:
                out.append(check(owverdict(d, x.keys) == changes, f'{t}: {changes}',
                                 f'{t}: {owverdict(d, x.keys)}'))
        return all_of(*out)


for _row in OW:
    ow_row(*_row)


@claim('4.1-readbacks', '4.1, the ground', 'where a run has both, its run directory\'s dump and its synchronize label\'s '
       'phone dump are the same file; the final verdict lines read the logged files')
def _(x):
    out, n = [], 0
    for t in OW_TAGS:
        label = f'back-{t}-kpdx-{t}'
        if x.exists('runs', 'kpdx', t) and x.exists('sync', label):
            n += 1
            out.append(check(x.run(t).lines == x.back(label).lines and x.run(t).sha == x.back(label).sha, '',
                             f'{t}: two different files'))
    fv = final_verdicts(x)
    for t, v in fv.items():
        stat = [y for y in v['devstat'] if y.startswith('devstat after-')]
        out.append(check(stat_matches(x.rlog(t).device(), stat) and v['dialogs'] == len(x.rlog(t).outside()), '',
                         f'{t}: {stat} against {x.rlog(t).device()}'))
    return all_of(*out, check(True, f'{n} runs with both; {len(fv)} final verdicts'))


@claim('4.1-boundary', '4.1, after the table', 'a replacement is reported only when its time is more than ten seconds '
       'later: +11 s reported in 2 of 2 runs, +10 s in 0 of 2; and only when a screen resumes: a delete on the same '
       'screen at +60 s was never reported; NEW-same at an equal time not reported, NEW-ident at +60 s reported')
def _(x):
    def n(case, runs):
        return [len(x.rlog(f'ow-{case}-{r}').outside()) > 0 for r in runs]
    return check(n('fg-diff-plus11', ['r2', 'r3']) == [True, True] and n('fg-diff-plus10', ['r1', 'r2']) == [False, False]
                 and n('inplace-diff-plus60', ['r1']) == [False] and n('fg-same-equal', ['r1']) == [False] and
                 n('fg-ident-plus60', ['r1']) == [True], '+11 s 2 of 2, +10 s 0 of 2, the delete at +60 s none, NEW-same '
                 'equal none, NEW-ident +60 s reported')


def lost_with(x, t):
    d = x.readback(t)
    if d is not None:
        return owverdict(d, x.keys) == 'LOST'
    v = final_verdicts(x).get(t, {}).get('verdict') or ''
    return "NEW's changes LOST" in v


@claim('4.1-lost-9-of-9', '4.1, after the table', 'in every run where the dialog showed and the phone\'s change was then '
       'saved, the phone\'s copy was written over the newer file: 9 of 9 with a change to lose')
def _(x):
    runs = [t for c in OW for t in [f'ow-{c[0]}-{r}' for r in c[4]]
            if c[5] > 0 and c[7] != 'NONE' and c[6] != 'NEW-diff-bytes']
    lost = [t for t in runs if lost_with(x, t)]
    return check(len(runs) == 9 and lost == runs, '9 runs: {}'.format(', '.join(runs)), f'lost {len(lost)} of {len(runs)}')


@claim('4.1-kept-4-of-4', '4.1, after the table', 'only Merge data after the dialog with autosave off, the program\'s '
       'own lock and unlock, and a new process kept the desktop\'s changes: 4 of 4')
def _(x):
    runs = [t for c in OW for t in [f'ow-{c[0]}-{r}' for r in c[4]] if c[7] == 'KEPT']
    kept = []
    for t in runs:
        d = x.readback(t)
        fv = final_verdicts(x).get(t, {}).get('verdict') or ''
        dev = x.rlog(t).device()
        if (d is not None and owverdict(d, x.keys) == 'KEPT') or "NEW's changes KEPT" in fv or \
                (dev and dev['sha'] == x.base('NEW-diff').sha):
            kept.append(t)
    return check(len(runs) == 4 and kept == runs, '4 of 4', f'kept read from the ground for {kept} of {runs}')


@claim('4-counts', '4.1 and 11', 'the boundary on screen 17 counted runs; from the background 3, without a screen change '
       '2, a new process 1, the lock 2, autosave off 2: 10')
def _(x):
    fg = [t for c in OW if c[1] == 'fg' for t in c[4]]
    other = [t for c in OW if c[1] != 'fg' for t in c[4]]
    return check(len(fg) == 17 and len(other) == 10, '17 and 10', f'{len(fg)} and {len(other)}')


@claim('12-lost-22-of-22', '12 (b) 1', 'the file replaced underneath while KeePassDX holds it open, and a change then '
       'saved: the newer file\'s changes gone, 22 runs of 22 with a change to lose')
def _(x):
    runs = [t for c in OW for t in [f'ow-{c[0]}-{r}' for r in c[4]] if c[7] == 'LOST']
    lost = [t for t in runs if lost_with(x, t)]
    return check(len(runs) == 22 and lost == runs, '22 of 22', f'lost {len(lost)} of {len(runs)}')


# ------------------------------------------------------------------ 5 write-protected opening

def nc(x, name, sub='runs'):
    return Log(x.path('logs', 'not-counted', sub, name + '.log'))


@claim('5-ro-r1-a1', '5', 'in ro-r1-a1: Write-protected before the unlock; the group screen offered no add button and a '
       'toolbar of Search, Sort and Reload data only; the file byte for byte as given for the 15 s watched; the case '
       'fails at the add button the screen does not offer; not counted')
def _(x):
    lg = nc(x, 'ro-r1-a1')
    g = lg.step(r'log the group screen$')
    shown = lg.lines[g:lg.step(r'tapuntil More\.options ', g)]
    ids = [re.search(r'id=(\S+)', y).group(1) for y in shown if re.search(r'id=menu_', y)]
    given = re.search(r'sha256 (\w+)', next(y for y in lg.lines if y.startswith('given '))).group(1)
    return all_of(check(0 <= lg.find(r"desc='Write-protected'") < lg.step(r'tapuntil activity_password_open_button '),
                        'Write-protected before the unlock'),
                  check(ids == ['menu_search', 'menu_sort', 'menu_reload_database'] and
                        not any('add_button' in y or "desc='More options'" in y for y in shown),
                        'Search, Sort, Reload data; no add button, no overflow', f'shown {ids}'),
                  check(any('UNCHANGED after 15 s' in y for y in lg.waits()) and lg.device()['sha'] == given,
                        'unchanged for 15 s, the file as given'),
                  check(any('no node matches add_button' in y for y in lg.failed()), 'stopped at the add button'),
                  check(not os.path.exists(x.path('logs', 'runs', 'kpdx', 'ro-r1.log')), 'not counted'))


# ------------------------------------------------------------------ 6 the hazards

def a_sha(d, a, name):
    return d.one(rf'^E {a} A {re.escape(name)} p=\d len=\d+ sha=(\w+)$')


@claim('6.1-save', '6.1, HATT saved unchanged', '2 counted runs; A2\'s b.bin and A3\'s second-b.bin hold a.bin\'s bytes, '
       'names and lengths unchanged; b.bin\'s bytes nowhere in the file; nothing on screen')
def _(x):
    h = x.base('HATT')
    sa, sb = a_sha(h, 'A1', 'a.bin'), a_sha(h, 'A2', 'b.bin')
    out = [counted_r(x, ['save-HATT-r1', 'save-HATT-r2'])]
    for t in ('save-HATT-r1', 'save-HATT-r2'):
        r = x.run(t)
        out.append(check(all(a_sha(r, a, n) == sa for a, n in (('A1', 'a.bin'), ('A2', 'b.bin'), ('A3', 'first-a.bin'),
                                                                 ('A3', 'second-b.bin'))) and
                         len(r.get(r'^E A\d A \S+ p=0 len=48 ')) == 4 and not any(sb in y for y in r.lines) and
                         not x.rlog(t).messages(), '', '{}: {}'.format(t, r.get(r'^E A\d A '))))
        out.append(only(h, r, r'^(E A[23] A |G Root t\.accessed )', f'{t}: '))
    return all_of(*out, check(True, 'b.bin\'s bytes a.bin\'s in both, no message'))


@claim('6.1-merge', '6.1, Merge from: HATTo open, HATTa arriving', '2 counted runs; A4 added, its b.bin holding a.bin\'s '
       'bytes')
def _(x):
    sa = a_sha(x.base('HATT'), 'A1', 'a.bin')
    return all_of(counted_b(x, ['mfHATT-r1', 'mfHATT-r2']),
                  *[check(is_entry(x.b(r), 'A4') and a_sha(x.b(r), 'A4', 'b.bin') == sa, '', r)
                    for r in ('mfHATT-r1', 'mfHATT-r2')], check(True, 'A4\'s b.bin a.bin\'s in both'))


@claim('6.1-reverse', '6.1, Merge from: HATTa open, HATTo arriving', '1 counted run; A4\'s b.bin holds a.bin\'s bytes')
def _(x):
    sa = a_sha(x.base('HATT'), 'A1', 'a.bin')
    return all_of(counted_b(x, ['mfHATTrev-r1']),
                  check(a_sha(x.b('mfHATTrev-r1'), 'A4', 'b.bin') == sa and a_sha(x.base('HATTa'), 'A4', 'b.bin') != sa,
                        'the open copy\'s own b.bin replaced'))


@claim('6.1-keepass', '6.1, KeePass', 'KeePass\'s Synchronize with KeePassDX\'s saved HATT open and HATT arriving (8.1): '
       'both bodies kept, each of the four attachments its own bytes')
def _(x):
    h = x.base('HATT')
    want = {(a, n): a_sha(h, a, n) for a, n in (('A1', 'a.bin'), ('A2', 'b.bin'), ('A3', 'first-a.bin'),
                                                ('A3', 'second-b.bin'))}
    out = []
    for lb in labels(x, L_HATT):
        d = x.back(lb, 'into-phone')
        got = {k: a_sha(d, *k) for k in want}
        out.append(check(got == want and len(set(want.values())) == 2, '', f'{lb}: {got}'))
    return all_of(*out, check(len(out) == 2, f'{len(out)} synchronizations, both bodies in each', f'{len(out)} labels'))


@claim('6.1-bodies', '6.1', 'a.bin and b.bin: 48 bytes each, SHA-256 prefixes a9467b6b and 9b0f7af0, MD5 digests '
       'd71a4c0f eb19... and d71a4c0f 6eb8...; found by trying 72,707 nonces in 0.2 s')
def _(x):
    h = x.base('HATT')
    m = read(MD5PAIR)
    head = re.match(r'^tries=(\d+) seconds=([\d.]+) length=(\d+)$', m[0])
    return all_of(check((a_sha(h, 'A1', 'a.bin') or '').startswith('a9467b6b') and
                        (a_sha(h, 'A2', 'b.bin') or '').startswith('9b0f7af0'), 'SHA-256 a9467b6b, 9b0f7af0'),
                  check(head and head.group(1) == '72707' and round(float(head.group(2)), 1) == 0.2 and head.group(3) == '48'
                        and m[1].endswith(' d71a4c0feb19107487eb7b1e72f99c32') and
                        m[2].endswith(' d71a4c0f6eb8866fa44bd26df5b08b4e'), '72707 tries, %s s, the two digests' % (
                            head.group(2) if head else '-')))


@claim('6.2-table', '6.2, HHISTa arriving, B41 open', '2 counted runs alike; E1\'s hist-a.bin 3000 bytes protected, the '
       'bytes of authority.p12; hist-b.bin 600 bytes, e1.txt\'s; H1\'s h1-old.bin 1000 bytes, h1-cur.bin\'s; the current '
       'attachments kept; 3 binaries in the file against KeePass\'s 6, KeePass\'s history attachments as arriving')
def _(x):
    b, a = x.base('B41'), x.base('HHISTa')
    kp = x.expect('HHIST', 'B41', 'HHISTa')
    p12 = b.one(r'^E R1 A authority\.p12 p=1 len=3000 sha=(\w+)$')
    e1 = b.one(r'^E E1 A e1\.txt p=0 len=600 sha=(\w+)$')
    out = [counted_b(x, ['mfHHIST-r1', 'mfHHIST-r2']),
           same_items(x.b('mfHHIST-r1'), x.b('mfHHIST-r2'), r'^G Root t\.accessed ', 'r2 against r1: ')]
    for r in ('mfHHIST-r1', 'mfHHIST-r2'):
        d = x.b(r)
        cur = d.one(r'^E H1 A h1-cur\.bin p=0 len=1000 sha=(\w+)$')
        out.append(check(d.has(rf'^E E1 H2026-11-01T15:00:00Z A hist-a\.bin p=1 len=3000 sha={p12}$') and
                         d.has(rf'^E E1 H2026-11-01T16:00:00Z A hist-b\.bin p=0 len=600 sha={e1}$') and
                         cur and d.has(rf'^E H1 H2026-11-01T15:00:00Z A h1-old\.bin p=0 len=1000 sha={cur}$') and
                         d.has(r'^E E1 A e1\.txt ') and d.has(r'^R inner streamId=\d+ binaries=3 '), '', r))
    hist = sorted(y for y in a.lines if re.match(r'^E (E1|H1) H\S+ A ', y))
    out.append(check(sorted(y for y in kp.lines if re.match(r'^E (E1|H1) H\S+ A ', y)) == hist and
                     kp.has(r'^R inner streamId=\d+ binaries=6 '), 'KeePass: every history attachment as arriving, 6'))
    return all_of(*out)


def cpu_of(x, run):
    return x.blog(run).cpu()


@claim('6.3-HNESTg', '6.3, HNESTg open', '2 counted runs; the progress dialog for the whole 150 s; 116 % and 138 % CPU '
       'at 15 s, 129 to 148 % at 60 and 150 s; unchanged, nothing written; KeePass: NA, NB, NC kept (NC with its '
       'change), the three entries deleted')
def _(x):
    out = [counted_b(x, ['mfHNESTg-r1', 'mfHNESTg-r2'])]
    c15, later = [], []
    for r in ('mfHNESTg-r1', 'mfHNESTg-r2'):
        lg, c = x.blog(r), cpu_of(x, r)
        c15.append(c.get(15))
        later += [v for k, v in c.items() if k in (60, 150)]
        last = lg.step(r'log 150 s after OK$')
        out.append(check(x.b(r).lines == x.base('HNESTg').lines and progress_shown(lg, last) and
                         sorted(c) == [15, 60, 150] and min(c.values()) > 50, '', f'{r}: cpu {c}'))
    out.append(check(sorted(round(v) for v in c15) == [116, 138] and len(later) == 4 and round(min(later)) == 129 and
                     round(max(later)) == 148, f'{c15} % at 15 s, {later} % at 60 and 150 s', f'at 15 s {c15}, later {later}'))
    kp = x.expect('HNESTg', 'HNESTg', 'HNESTa')
    out.append(check(gparent(kp, 'NA') == 'Root' and gparent(kp, 'NB') == 'NA' and gparent(kp, 'NC') == 'NB' and
                     kp.has(r'^G NC t\.modified %s$' % (T % 19)) and
                     not any(is_entry(kp, a) for a in ('NA1', 'NB1', 'NC1')), 'KeePass: the groups kept, NC changed, '
                     'the entries deleted'))
    return all_of(*out)


@claim('6.3-HNESTe', '6.3, HNESTe open', '2 counted runs; no dialog, the merge ended at once; 0 % CPU; the whole tree '
       'gone, NB1 with its later change included, no record for any of the six; KeePass: NA, NB and NB1 (with its '
       'change) kept, NA1, NC1, NC deleted')
def _(x):
    out = [counted_b(x, ['mfHNESTe-r1', 'mfHNESTe-r2'])]
    for r in ('mfHNESTe-r1', 'mfHNESTe-r2'):
        lg, d, c = x.blog(r), x.b(r), cpu_of(x, r)
        ok = lg.step(r'log 15 s after OK$')
        out.append(check(not progress_shown(lg, ok) and sorted(c) == [15, 60, 150] and max(c.values()) == 0 and
                         not any(gparent(d, a) or is_entry(d, a) for a in ('NA', 'NB', 'NC', 'NA1', 'NB1', 'NC1')) and
                         not any(rec(d, a) for a in ('NA', 'NB', 'NC', 'NA1', 'NB1', 'NC1')), '', f'{r}: cpu {c}'))
    kp = x.expect('HNESTe', 'HNESTe', 'HNESTa')
    out.append(check(gparent(kp, 'NA') == 'Root' and gparent(kp, 'NB') == 'NA' and is_entry(kp, 'NB1') and
                     kp.has(r'^E NB1 t\.modified %s$' % (T % 19)) and gparent(kp, 'NC') is None and
                     not is_entry(kp, 'NA1') and not is_entry(kp, 'NC1'), 'KeePass: NA, NB, NB1 kept'))
    return all_of(*out)


@claim('6.3-reverse', '6.3, HNESTa open, HNESTg arriving', '1 counted run; NA, NB, NC back (NC with its change), their '
       'records kept; KeePass: the same groups back, the groups\' records dropped')
def _(x):
    d = x.b('mfHNESTrev-r1')
    kp = x.expect('HNESTg', 'HNESTa', 'HNESTg')
    return all_of(counted_b(x, ['mfHNESTrev-r1']),
                  check(gparent(d, 'NA') == 'Root' and gparent(d, 'NB') == 'NA' and gparent(d, 'NC') == 'NB' and
                        d.has(r'^G NC t\.modified %s$' % (T % 19)) and all(rec(d, a) for a in ('NA', 'NB', 'NC')),
                        'KeePassDX: the groups back with their records'),
                  check(gparent(kp, 'NA') == 'Root' and gparent(kp, 'NB') == 'NA' and gparent(kp, 'NC') == 'NB' and
                        not any(rec(kp, a) for a in ('NA', 'NB', 'NC')), 'KeePass: the groups back, no records'))


PAIR_NEVER = ['mfPD-r1', 'mfPD-r2', 'extmPD-r2', 'extmPD-r3']
PAIR_ENDED = ['mfPD-r4', 'mfPDhang-r1', 'mfPDhang-r2']


@claim('6.3-pair', '6.3, the main pair', 'mfPD-r1 and mfPD-r2 (Merge from) and extmPD-r2 and extmPD-r3 (Merge data), the '
       'phone\'s copy open, never ended: the progress dialog at every look, still 161 s after the answer in the Merge data '
       'runs; mfPD-r1 and mfPD-r2 at 120 to 141 % CPU at 15 and 60 s, the Merge data runs at 103 to 133 % at 15, 60 and '
       '150 s, their CPU time from 0:31 and 0:36 to 3:01 and 3:30; mfPD-r4, mfPDhang-r1 and mfPDhang-r2 wrote their '
       'result at once; mfPD-r3, not counted, pulled 12.6 s after the answer: ended, the file written within a second of '
       'the answer, the same merge as the three')
def _(x):
    never = [r for r in PD_RUNS if x.exists('B', 'kpdx', r) and not ended(x, r)]
    cpu = [v for r in PAIR_NEVER[:2] for k, v in x.blog(r).cpu().items() if k in (15, 60)]
    late, ext, times = [], [], []
    for r in EXTM_PD:
        lg = x.blog(r)
        last = lg.all(r'flow:\d+ list$')[-1]
        if any(PROGRESS[0] in y for y in lg.lines[last:last + 14]):
            late.append(round((at(lg.lines[last]) - at(lg.lines[answered(lg)])).total_seconds(), 1))
        s = lg.samples()
        ext += [s[k][0] for k in sorted(s)]
        times.append((s[15][1], s[150][1]))
    r3 = nc(x, 'mfPD-r3', 'B')
    end = stamp(re.search(r'rc=\d (\S+)Z', r3.rc()).group(1)[:23], STAMP + '.%f')
    pulled = (end - at(r3.lines[answered(r3)])).total_seconds() if answered(r3) >= 0 else -1
    w3 = written_after_ok(r3, 'kpdx-mfPD.kdbx')
    nc3 = Dump(x.path('not-counted', 'mfPD-r3-pulled-before-the-save', 'kpdx-mfPD.kdbx.dump.txt'))
    return all_of(check(never == PAIR_NEVER and merged(x, PD_RUNS) == PAIR_ENDED, 'never ended: ' + ', '.join(never),
                        f'never ended: {never}, ended {merged(x, PD_RUNS)}'),
                  *[never_watched(x.blog(r), r, 138 if r.startswith('mf') else 150) for r in never],
                  check(len(late) == 2 and all(161 <= t < 162 for t in late),
                        f'Merge data: the progress dialog {late} s after the answer', f'Merge data: {late} s'),
                  check(len(cpu) == 4 and round(min(cpu)) == 120 and round(max(cpu)) == 141, f'Merge from at {cpu} %'),
                  check(len(ext) == 6 and round(min(ext)) == 103 and round(max(ext)) == 133 and
                        [(a[:4], b[:4]) for a, b in times] == [('0:31', '3:01'), ('0:36', '3:30')],
                        f'Merge data at {ext} %, CPU time {times}', f'Merge data at {ext} %, CPU time {times}'),
                  check(12.5 <= pulled < 12.7 and w3 is not None and -1 <= w3 <= 1 and
                        nc3.lines != x.base('PHONE').lines and nc3.sha == r3.device('kpdx-mfPD.kdbx')['sha'],
                        f'mfPD-r3 pulled {pulled:.1f} s after OK, written {w3:+.2f} s after it' if w3 is not None else '',
                        f'mfPD-r3: pulled {pulled:.1f} s, written {w3}'),
                  same_items(x.b(PAIR_ENDED[0]), nc3, r'^G Root t\.accessed ', f'mfPD-r3 against {PAIR_ENDED[0]}: '))


@claim('6.3-pair-file', '6.3, the main pair', 'the runs that never ended left the file byte for byte as it was before the '
       'answer: the phone\'s copy after Merge from, the desktop\'s copy pushed over it before Merge data')
def _(x):
    out = []
    for r in PD_RUNS:
        if not x.exists('B', 'kpdx', r) or ended(x, r):
            continue
        dev = x.blog(r).device(f'kpdx-{re.sub(r"-r[0-9]+$", "", r)}.kdbx')
        out.append(check(bool(dev) and dev['sha'] == x.base(left_as(r)).sha, f'{r}: {left_as(r)} byte for byte',
                         f'{r}: {dev}'))
    return all_of(*out, check(len(out) > 0, f'{len(out)} runs'))


@claim('6.3-order', '6.3', 'KeePassDX writes DESK\'s set in the order DRV2 D1 NC D2 DRT1 DRV1 DZ X1 X2 NB GD1 GD NB1 NA1 '
       'NC1 NA (its own save of DESK, mfDP-r1\'s file)')
def _(x):
    dx = verdict_blocks(x.path('expect', 'PD', 'verdicts-dx.txt'))
    order = (dx.get('kpdx-mfDP.kdbx', {}).get('deletion order') or '').split()
    want = ['DRV2', 'D1', 'NC', 'D2', 'DRT1', 'DRV1', 'DZ', 'X1', 'X2', 'NB', 'GD1', 'GD', 'NB1', 'NA1', 'NC1', 'NA']
    return check(order == want, ' '.join(order), f'order {order}')


@claim('6.3-4-of-7', '6.3, 10 and 12', 'a merge of the main pair with the phone\'s copy open never ended in 4 of 7 runs of '
       'the same two copies, both of Merge data\'s and 2 of 5 of Merge from\'s; with a surviving child group (HNESTg) in 2 '
       'of 2')
def _(x):
    never = [r for r in PD_RUNS if not ended(x, r)]
    g = [r for r in ('mfHNESTg-r1', 'mfHNESTg-r2') if x.b(r).lines == x.base('HNESTg').lines]
    return check(len(PD_RUNS) == 7 and len(never) == 4 and set(EXTM_PD) <= set(never) and len(g) == 2,
                 f'{len(never)} of {len(PD_RUNS)}: {", ".join(never)}; HNESTg 2 of 2', f'never ended: {never}; HNESTg {g}')


@claim('6-verdict-lines', '6, 7 and 8.2, the ground', 'the verdict lines the layout wrote of KeePass\'s results of the '
       'hazard, history and Keepass2Android sets (expect\\<set>\\verdict.txt) are the reading of their dumps, but the '
       'deletion order')
def _(x):
    out, n = [], 0
    for s in ('HHIST', 'HL', 'HNESTe', 'HNESTg', 'K2AM'):
        for f, want in verdict_blocks(x.path('expect', s, 'verdict.txt')).items():
            n += 1
            want = {k: v for k, v in want.items() if k != 'deletion order'}
            got = mverdict(x.dump('expect', s, f + '.dump.txt'), x.keys)
            out.append(check(got == want, '', '{} {}: {}'.format(s, f, [(k, got.get(k), want[k]) for k in want
                                                                     if got.get(k) != want[k]][:2])))
    return all_of(*out, check(n == 10, f'{n} blocks of 5 sets', f'{n} blocks'))


STALE = ('X1 desk-deleted', 'NA tree desk-deleted', 'NA1 NB1 NC1', 'GD group desk-deleted', 'GD1 phone-later',
         'RV2 record DRV2', 'DZ record (no entry)', 'RV2 revocation entry', 'RV2 key KPG.Revoked.c3', 'X4 phone-deleted')


@claim('6.5-stale-mfPD', '6.5, KeePassDX\'s merge result, then KeePass with the stale copy', 'both directions alike: X1 '
       'back at its old value; the NA tree all back; GD and GD1 back, GD1 at its old value; DRV2 and DZ absent; RV2 and '
       'its key present; X4 stays deleted')
def _(x):
    p = x.back('stale-mfPD', 'phone')
    out = [check(p.lines == x.base('DXMFPD').lines, 'the phone side is KeePassDX\'s merge result DXMFPD',
                 'the label\'s phone file is not KeePassDX\'s merge result DXMFPD but {}'.format(
                     'the phone\'s copy as given, mfPD-r1\'s file of a merge that never ended'
                     if p.lines == x.base('PHONE').lines else 'another file'))]
    for r in ('into-kp', 'into-phone'):
        v = mverdict(x.back('stale-mfPD', r), x.keys)
        out.append(check(v['X1 desk-deleted'] == 'x1-old in PW' and
                         v['NA tree desk-deleted'].startswith('under Root, no record; NB under NA') and
                         v['NA1 NB1 NC1'] == 'na1-old in NA; nb1-old in NB; nc1-old in NC' and
                         v['GD group desk-deleted'].startswith('under Root') and v['GD1 phone-later'].startswith('gd1-old ')
                         and v['RV2 record DRV2'] == 'ABSENT' and v['DZ record (no entry)'] == 'ABSENT' and
                         v['RV2 revocation entry'] == 'in KG' and v['RV2 key KPG.Revoked.c3'] == 'present' and
                         v['X4 phone-deleted'].startswith('absent'), '', f'{r}: {[v[k] for k in STALE]}'))
    return all_of(*out, check(True, 'both directions'))


@claim('6.5-stale-kpPD', '6.5, KeePass\'s merge result, then KeePass with the stale copy', 'X1 stays deleted, record kept; '
       'the NA tree stays deleted, six records kept; GD and GD1 with the phone\'s change; DRV2 and DZ present; RV2 and '
       'its key present; X4 stays deleted')
def _(x):
    out = []
    for r in ('into-kp', 'into-phone'):
        v = mverdict(x.back('stale-kpPD', r), x.keys)
        out.append(check(v['X1 desk-deleted'] == 'absent (record)' and
                         v['NA tree desk-deleted'] == 'absent, record; NB absent, record; NC absent, record' and
                         v['NA1 NB1 NC1'] == 'absent (record); absent (record); absent (record)' and
                         v['GD1 phone-later'].startswith('gd1-phone in GD') and v['RV2 record DRV2'] == 'present' and
                         v['DZ record (no entry)'] == 'present' and v['RV2 revocation entry'] == 'in KG' and
                         v['RV2 key KPG.Revoked.c3'] == 'present' and v['X4 phone-deleted'] == 'absent (record)',
                         '', f'{r}: {[v[k] for k in STALE]}'))
    out.append(check(x.back('stale-kpPD', 'phone').lines == x.expect('PD', 'PHONE', 'DESK').lines,
                     'the phone side is KeePass\'s merge result'))
    return all_of(*out, check(True, 'both directions'))


@claim('6.5-device', '6.5, on the device', 'KeePassDX\'s own mfPD-r4 result open, B41 arriving, Merge from, 1 counted run: '
       'X1 back, the whole NA tree back, GD and GD1 back at their old values, DRV2 and DZ absent: the same items as '
       'KeePass\'s headless result')
def _(x):
    v = mverdict(x.b('mfStale-r1'), x.keys)
    k = mverdict(x.back('stale-mfPD', 'into-phone'), x.keys)
    first = x.blog('mfStale-r1').first
    return all_of(counted_b(x, ['mfStale-r1']),
                  check('target=DXMFPD source=B41' in first and x.base('DXMFPD').lines == x.b('mfPD-r4').lines,
                        'DXMFPD is mfPD-r4\'s file'),
                  check(all(v[a] == k[a] for a in STALE[:7]) and v['X1 desk-deleted'] == 'x1-old in PW',
                        'the same items', f'device {[v[a] for a in STALE[:7]]}, KeePass {[k[a] for a in STALE[:7]]}'))


@claim('6-counts', '6 and 11', 'item 5: collision save 2, merge 2, reverse 1; history attachments 2; nested group 2, entry '
       '2, reverse 1; the stale third copy 1: 13')
def _(x):
    runs = ['save-HATT-r1', 'save-HATT-r2'] + [r for r in os.listdir(x.path('B', 'kpdx'))
                                               if re.match(r'^mf(HATT|HATTrev|HHIST|HNESTg|HNESTe|HNESTrev|Stale)-r\d$', r)]
    return check(len(runs) == 13, '13 runs', f'{len(runs)}: {runs}')


# ------------------------------------------------------------------ 7 history limits

@claim('7-edits', '7, chain ch-history', 'HL1\'s password one past the item limit: 3 items 10:30, 10:40, 10:50, the oldest '
       'gone; again: 3 items 10:40, 10:50 and the edit\'s time; HL2\'s password past the size limit: 1 item, the pre-edit '
       'version, the older item gone')
def _(x):
    names = ['s01-hl1-a', 's02-hl1-b', 's03-hl2-a']
    steps = {n: (p, d) for n, p, d in chain_steps(x, 'ch-history-r1', names, 'HL')}

    def hist(d, a):
        return sorted(re.search(rf'^E {a} H(\S+) t\.modified ', y).group(1) for y in d.get(rf'^E {a} H\S+ t\.modified '))
    s1, s2, s3 = (steps[n][1] for n in names)
    e2 = s1.one(r'^E HL1 t\.modified (\S+)$')
    return all_of(counted_steps(x, 'ch-history-r1', 'ch-history-r1', names),
                  check(hist(s1, 'HL1') == ['2026-11-01T10:30:00Z', '2026-11-01T10:40:00Z', '2026-11-01T10:50:00Z'],
                        's01: 10:30 10:40 10:50', 's01 {}'.format(hist(s1, 'HL1'))),
                  check(hist(s2, 'HL1') == ['2026-11-01T10:40:00Z', '2026-11-01T10:50:00Z', e2], f's02: 10:40 10:50 {e2}',
                        's02 {}'.format(hist(s2, 'HL1'))),
                  check(hist(steps['s03-hl2-a'][0], 'HL2') == ['2026-11-01T10:30:00Z'] and
                        hist(s3, 'HL2') == ['2026-11-01T10:40:00Z'] and s3.has(r'^E HL2 H\S+ S Notes p=0 len=2000 '),
                        's03: the pre-edit version alone', 's03 {}'.format(hist(s3, 'HL2'))))


@claim('7-merge', '7, Merge from: HL open, HLa arriving', '2 counted runs; HL1: 3 items 15:40, 15:50, 16:00; HL2: 1 item '
       '15:50; every version the open copy held gone; KeePass\'s Synchronize the same three and one items')
def _(x):
    def hist(d, a):
        return sorted(re.search(rf'^E {a} H(\S+) t\.modified ', y).group(1) for y in d.get(rf'^E {a} H\S+ t\.modified '))
    kp = x.expect('HL', 'HL', 'HLa')
    want = (['2026-11-01T15:40:00Z', '2026-11-01T15:50:00Z', '2026-11-01T16:00:00Z'], ['2026-11-01T15:50:00Z'])
    out = [counted_b(x, ['mfHL-r1', 'mfHL-r2'])]
    for r in ('mfHL-r1', 'mfHL-r2'):
        out.append(check((hist(x.b(r), 'HL1'), hist(x.b(r), 'HL2')) == want, '', '{}: {} {}'.format(
            r, hist(x.b(r), 'HL1'), hist(x.b(r), 'HL2'))))
    out.append(check((hist(kp, 'HL1'), hist(kp, 'HL2')) == want, 'KeePass the same', 'KeePass {} {}'.format(
        hist(kp, 'HL1'), hist(kp, 'HL2'))))
    return all_of(*out)


# ------------------------------------------------------------------ 8 the way back

def labels(x, rx):
    return sorted(s for s in os.listdir(x.path('sync')) if re.match(rx, s))


L_SAVES = r'^back-save-B4\d\w*-'
L_CHAINS = r'^back-ch-(entry|records|group2?|delete|move|copy2?)-s\d\d-'
L_PAIR = r'^back-(mf(PD|DP|PDhang)|ext[mrs](PD|DP))-r\d-'
L_OW = r'^back-ow-'
L_HATT = r'^back-save-HATT-'
L_HHIST = r'^back-mfHHIST-'
L_HNESTE = r'^back-mfHNESTe-'
L_LIMITS = r'^back-(ch-history-r1|mfHL-r\d)-'


@claim('8.1-roundtrip', '8.1, KeePassLib\'s open and save', 'every KeePassDX file of sections 2 to 7 opened and saved by '
       'KeePassLib alone reads back line for line')
def _(x):
    ls = labels(x, r'^back-')
    out = [same_items(x.back(lb), x.back(lb, 'roundtrip'), None, f'{lb}: ') for lb in ls]
    return all_of(*out, check(len(ls) > 0, f'{len(ls)} labels'))


@claim('8.1-saves', '8.1, the saves', 'into KeePass\'s copy: KeePassDX\'s file line for line; into KeePassDX\'s file: the '
       'desktop copy; the two differ only in the root\'s access time')
def _(x):
    out = []
    for lb in labels(x, L_SAVES):
        p, k = x.back(lb), x.back(lb, 'keepass')
        out += [same_items(p, x.back(lb, 'into-kp'), None, f'{lb} into-kp: '),
                same_items(k, x.back(lb, 'into-phone'), None, f'{lb} into-phone: '),
                only(k, p, r'^G Root t\.accessed ', f'{lb}: ')]
    return all_of(*out, check(len(labels(x, L_SAVES)) == 6, '6 labels', f'{len(labels(x, L_SAVES))} labels'))


def extra_history(x, lb, which):
    """Item lines of a result that the phone's file lacks: history items of KeePass's copy's versions only."""
    p, k, r = x.back(lb), x.back(lb, 'keepass'), x.back(lb, which)
    gone, new = delta(p, r)
    bad = [y for y in gone if not re.match(r'^E \S+ history\.count ', y)]
    for y in new:
        m = re.match(r'^E (\S+) (H(\S+) .*|history\.count \d+)$', y)
        if not m or m.group(3) and k.one(rf'^E {re.escape(m.group(1))} t\.modified (\S+)$') != m.group(3):
            bad.append(y)
    entries = sorted({re.match(r'^E (\S+) ', y).group(1) for y in new})
    return bad, entries


@claim('8.1-chains', '8.1, the operation chains', 'into KeePass\'s copy and into KeePassDX\'s file: KeePassDX\'s file, every '
       'edit and history item; where KeePassDX moved an entry\'s modification time without a version (a delete to the '
       'bin, a move), one history item more, KeePass\'s copy\'s version')
def _(x):
    out, more = [], []
    for lb in labels(x, L_CHAINS):
        for which in ('into-kp', 'into-phone'):
            bad, entries = extra_history(x, lb, which)
            out.append(check(not bad, '', f'{lb} {which}: {bad[:3]}'))
            more += ['{} {}'.format(lb.split('-', 3)[3] if lb.count('-') > 2 else lb, e) for e in entries if which == 'into-kp']
    return all_of(*out, check(len(labels(x, L_CHAINS)) == 22, '{} labels; one history item more: {}'.format(
        len(labels(x, L_CHAINS)), ', '.join(more))))


@claim('8.1-merges', '8.1, the merges of the pair', 'KeePass puts back what KeePassDX\'s merge dropped where the '
       'desktop\'s copy holds it (DRV2, DZ, X1\'s and the NA tree\'s records, Y3\'s previous parent), drops the stale '
       'records KeePassDX kept and the empty groups it brought back; GD1\'s phone change and the losing side of Q3 stay '
       'lost')
def _(x):
    out = []
    pd, dp = merged(x, PD_RUNS), merged(x, DP_RUNS)
    for lb in labels(x, L_PAIR):
        run = re.match(r'^back-(\S+?-r\d)-', lb).group(1)
        if run not in pd + dp:
            continue
        v = mverdict(x.back(lb, 'into-kp'), x.keys)
        d = x.back(lb, 'into-kp')
        # GD1's phone change is what the PD merge lost; the DP merge kept it, and so does KeePass then.
        common = (v['RV2 record DRV2'] == 'present' and v['DZ record (no entry)'] == 'present' and
                  v['X1 desk-deleted'] == 'absent (record)' and v['NA tree desk-deleted'] ==
                  'absent, record; NB absent, record; NC absent, record' and v['Y3 desk move PW->N'] == 'in N prev=PW' and
                  '(record too)' not in v['X2 desk-del, phone-later'] + v['X3 phone-del, desk-later'] +
                  v['GD1 phone-later'] and (run not in pd or not d.has(r'"gd1-phone"')))
        lost = 'q3-desktop' if run in pd else 'q3-phone'
        out.append(check(common and not d.has(rf'"{lost}"'), '', '{}: {}'.format(lb, [v[k] for k in (
            'RV2 record DRV2', 'X1 desk-deleted', 'Y3 desk move PW->N', 'GD1 phone-later', 'Q3 equal times')])))
    return all_of(*out, check(len(out) == len(pd + dp), f'{len(out)} merged results',
                              f'{len(out)} labels of {len(pd + dp)} merged results'))


@claim('8.1-overwrites', '8.1, the overwrites', 'both directions: every desktop change back (the revocation\'s entry, key '
       'and record, P1, X1\'s deletion), with the phone\'s own change')
def _(x):
    out, n = [], 0
    for lb in labels(x, L_OW):
        if '-ident-' in lb:
            continue
        n += 1
        own = x.back(lb)
        for which in ('into-kp', 'into-phone'):
            d = x.back(lb, which)
            mine = phone_titles(own) == phone_titles(d) and (not phone_titles(own) or phone_titles(d))
            e2 = parent(own, 'E2') != 'Bin' or parent(d, 'E2') == 'Bin'
            out.append(check(owverdict(d, x.keys) == 'KEPT' and mine and e2, '', f'{lb} {which}: {owverdict(d, x.keys)}, phone {phone_titles(d)}'))
    return all_of(*out, check(n == 26, f'{n} labels, both directions', f'{n} labels'))


@claim('8.1-collision', '8.1, the attachment collision', 'into KeePass\'s copy the wrong bytes arrive: A2\'s and A3\'s '
       'b.bin hold a.bin\'s bytes; into KeePassDX\'s file: KeePass\'s copy, the right bytes')
def _(x):
    h = x.base('HATT')
    sa, sb = a_sha(h, 'A1', 'a.bin'), a_sha(h, 'A2', 'b.bin')
    out = []
    for lb in labels(x, L_HATT):
        kp, ph = x.back(lb, 'into-kp'), x.back(lb, 'into-phone')
        out.append(check(a_sha(kp, 'A2', 'b.bin') == sa and a_sha(kp, 'A3', 'second-b.bin') == sa and
                         a_sha(ph, 'A2', 'b.bin') == sb and a_sha(ph, 'A3', 'second-b.bin') == sb, '', lb))
    return all_of(*out, check(len(out) == 2, '2 labels'))


@claim('8.1-history-attachments', '8.1, the history attachments', 'KeePass\'s copy open: its right bytes kept; KeePassDX\'s '
       'file open: the wrong bytes stay in E1\'s and H1\'s history')
def _(x):
    out = []
    for lb in labels(x, L_HHIST):
        kp, ph = x.back(lb, 'into-kp'), x.back(lb, 'into-phone')
        out.append(check(kp.has(r'^E E1 H\S+ A hist-a\.bin p=0 len=700 ') and kp.has(r'^E H1 H\S+ A h1-old\.bin p=0 len=900 ')
                         and ph.has(r'^E E1 H\S+ A hist-a\.bin p=1 len=3000 ') and
                         ph.has(r'^E H1 H\S+ A h1-old\.bin p=0 len=1000 '), '', lb))
    return all_of(*out, check(len(out) == 2, '2 labels'))


@claim('8.1-nested', '8.1, the nested deletion, HNESTe', 'both directions: the deleting copy, the tree deleted; NB1\'s later '
       'change stays lost')
def _(x):
    out = []
    for lb in labels(x, L_HNESTE):
        for which in ('into-kp', 'into-phone'):
            d = x.back(lb, which)
            out.append(check(not any(gparent(d, a) or is_entry(d, a) for a in ('NA', 'NB', 'NC', 'NA1', 'NB1', 'NC1')) and
                             not d.has(r'^E NB1 '), '', f'{lb} {which}'))
    return all_of(*out, check(len(out) == 4, '2 labels, both directions'))


def versions(d, a):
    """The times of an entry's versions in a dump: its history items' and its current version's."""
    return {re.search(r' t\.modified (\S+)$', y).group(1) for y in d.get(rf'^E {a} (H\S+ )?t\.modified ')}


@claim('8.1-limits', '8.1, the history limits', 'both directions: the newer version current, and in history the newest of '
       'the other versions the two copies hold, to the limits (3 for HL1, 1 for HL2): after the chain\'s s02, HL1\'s '
       'history the desktop copy\'s 16:00 and 16:10 and the phone\'s own version of its s01 edit')
def _(x):
    bad, n = [], 0
    for lb in labels(x, L_LIMITS):
        p, k = x.back(lb), x.back(lb, 'keepass')
        for which in ('into-kp', 'into-phone'):
            d = x.back(lb, which)
            for a, keep in (('HL1', 3), ('HL2', 1)):
                every = versions(p, a) | versions(k, a)
                cur = d.one(rf'^E {a} t\.modified (\S+)$')
                hist = sorted(re.search(rf'^E {a} H(\S+) ', y).group(1) for y in d.get(rf'^E {a} H\S+ t\.modified '))
                n += 1
                if cur != max(every) or hist != sorted(every - {cur})[-keep:]:
                    bad.append(f'{lb[5:]} {which} {a}: current {cur}, history {hist}')
    s02 = x.back('back-ch-history-r1-s02-hl1-b', 'into-kp')
    own = x.back('back-ch-history-r1-s01-hl1-a').one(r'^E HL1 t\.modified (\S+)$')
    want = ['2026-11-01T16:00:00Z', '2026-11-01T16:10:00Z', own]
    got = sorted(re.search(r'^E HL1 H(\S+) ', y).group(1) for y in s02.get(r'^E HL1 H\S+ t\.modified '))
    return all_of(check(not bad and n > 0, f'{n} entries of {len(labels(x, L_LIMITS))} labels, both directions',
                        '; '.join(bad)),
                  check(got == want, f's02 into KeePass\'s copy: HL1\'s history {" ".join(got)}', f's02: {got}'))


for _name, _rx, _n in (('saves', L_SAVES, 6), ('chains', L_CHAINS, 22), ('merges', L_PAIR, 17), ('overwrites', L_OW, 27),
                       ('collision', L_HATT, 2), ('history-attachments', L_HHIST, 2), ('nested', L_HNESTE, 2),
                       ('limits', L_LIMITS, 6)):
    def _count(name, rx, n):
        @claim(f'8.1-count-{name}', f'8.1, {name}, files', str(n))
        def _(x):
            ls = labels(x, rx)
            return check(len(ls) == n, f'{n} labels', f'{len(ls)} labels in the ground')
    _count(_name, _rx, _n)


K2A_RUNS = [('k2a-DXMFPD', 'DXMFPD'), ('k2a-DXSAVE', 'DXSAVE'), ('k2a-DXAES', 'DXAES'), ('k2a-DXEDIT', 'DXEDIT')]


@claim('8.2-bases', '8.2', 'the files given to Keepass2Android are KeePassDX\'s: the PD merge mfPD-r4, the first that '
       'ended, the save of B41, the save of B41aes, the edits of E1 (s01 to s04)')
def _(x):
    pairs = (('DXMFPD', x.b('mfPD-r4')), ('DXSAVE', x.run('save-B41')), ('DXAES', x.run('save-B41aes')),
             ('DXEDIT', x.step('ch-entry', 's04-notes')))
    return all_of(*[check(x.base(n).sha == d.sha and x.base(n).lines == d.lines, '', n) for n, d in pairs],
                  check(merged(x, MF_PD)[:1] == ['mfPD-r4'], 'mfPD-r4 the first Merge from of the pair that ended',
                        f'the first that ended: {merged(x, MF_PD)[:1]}'),
                  check(True, 'DXMFPD, DXSAVE, DXAES, DXEDIT byte for byte'))


def k2a_wrote(x, run, given):
    g, d = x.base(given), x.k2a(run)
    cd_g = {re.match(r'^M CD (\S+) = (.*) @\S+$', y).group(1, 2) for y in g.get(r'^M CD ')}
    cd_d = {re.match(r'^M CD (\S+) = (.*) @\S+$', y).group(1, 2) for y in d.get(r'^M CD ')}
    return all_of(counted_k2a(x, run),
                  only(g, d, r'^(E ~\S+ |F groups |G Root (children|t\.)|M CD )', f'{run} against {given}: '),
                  check(cd_g == cd_d and all(y.endswith('@none') for y in d.get(r'^M CD ')) and
                        any(not y.endswith('@none') for y in g.get(r'^M CD ')), 'every per-key time dropped'),
                  check(d.has(r'^R meta Generator = \(empty\)$') and d.has(r'^F version 4\.1$'), 'generator emptied, 4.1'))


def counted_k2a(x, run):
    lg = x.log('runs', 'k2a', run + '.log')
    return check(lg.ok() and 0 in x.summaries.get(run, []) and names_run(lg, run), f'{run}: rc=0',
                 f'{run}: {lg.rc()}, first line {lg.first[:60]}')


def restored(x, lb):
    out = []
    for which in ('into-kp', 'into-phone'):
        d, k = x.back(lb, which), x.back(lb, 'keepass')
        out.append(check(d.get(r'^M CD ') == k.get(r'^M CD ') or all(not y.endswith('@none') or y.startswith('M CD KPG.Untimed')
                                                                    for y in d.get(r'^M CD ')),
                         '', '{} {}: per-key times {}'.format(lb, which, d.get(r'^M CD ')[:1])))
    return all_of(*out)


@claim('8.2-saves', '8.2, mfPD-r4, B41, B41aes and E1\'s edits through Keepass2Android', 'the given file and the new entry; '
       'every per-key time dropped; the generator emptied; 4.1 kept; into KeePass both directions: the phone\'s file with '
       'the per-key times restored, and for the PD merge the records KeePassDX had dropped put back from DESK')
def _(x):
    out = [k2a_wrote(x, run, given) for run, given in K2A_RUNS]
    out += [restored(x, 'back-' + run) for run, _ in K2A_RUNS]
    for which in ('into-kp', 'into-phone'):
        v = mverdict(x.back('back-k2a-DXMFPD', which), x.keys)
        out.append(check(v['RV2 record DRV2'] == 'present' and v['DZ record (no entry)'] == 'present' and
                         v['X1 desk-deleted'] == 'absent (record)', '', f'DXMFPD {which}: records not back'))
    out.append(check(x.k2a('k2a-DXEDIT').get(r'^E E1 (H\S+ t\.modified|t\.expires) ') ==
                     x.base('DXEDIT').get(r'^E E1 (H\S+ t\.modified|t\.expires) '), 'E1\'s history and expiry kept'))
    return all_of(*out)


@claim('8.2-merge', '8.2, E1\'s edits with DESK arriving, "Yes, merge"', '"Merge changes?" at the save; the merged file '
       'line for line KeePass\'s Synchronize of the same two copies but the per-key times and the root group\'s access '
       'time; into KeePass the per-key times restored')
def _(x):
    run = 'k2a-merge-DXEDIT-DESK'
    lg = x.log('runs', 'k2a', run + '.log')
    save = lg.step(r'tap menu_save$')
    q = lg.find(r"id=alertTitle\s+text='Merge changes\?'", save)
    d, kp = x.k2a(run), x.expect('K2AM', 'DXEDIT', 'DESK')
    entry = new_nodes(kp, d, 'E')
    return all_of(counted_k2a(x, run), check(0 <= save < q < lg.step(r'tap \^Yes,\.merge\$'), '"Merge changes?", Yes, merge'),
                  only(kp, d, r'^(M CD |G Root t\.accessed |E {} |F groups |G Root children )'.format(re.escape(
                      entry[0] if len(entry) == 1 else 'NONE')), 'against KeePass\'s: '),
                  check(len(entry) == 1 and value(d, entry[0], 'Title') == 'k2a-merged', 'and the entry k2a-merged'),
                  restored(x, 'back-' + run))


@claim('8.2-counts', '8.2 and 11', 'Keepass2Android: open, add, save 4; merge on save 1: 5 on the emulator, each '
       'running versionName 1.15-r6')
def _(x):
    d = x.path('logs', 'runs', 'k2a')
    logs = sorted(f[:-4] for f in os.listdir(d))
    return all_of(check(logs == sorted([r for r, _ in K2A_RUNS] + ['k2a-merge-DXEDIT-DESK']), '5 logs', f'logs {logs}'),
                  *[check('(versionName=1.15-r6)' in Log(os.path.join(d, f + '.log')).first, '', f'{f}: not 1.15-r6')
                    for f in logs])


# ------------------------------------------------------------------ 9 two gaps of the first measurement

ITEM8 = [('k2a', 'rename-g', 'S-argon'), ('k2a', 'delete', 'S-argon'), ('k2a', 'move', 'S-argon'),
         ('k2a', 'save-aes', 'S-aes'), ('k2a', 'save-aes-nocd', 'S-aes-nocd'), ('k2a', 'save-aes-plain', 'S-aes-plain'),
         ('kpdx', 'move', 'S-argon'), ('kpdx', 'save-aes', 'S-aes'), ('kpdx', 'save-aes-nocd', 'S-aes-nocd'),
         ('kpdx', 'save-aes-plain', 'S-aes-plain')]


@claim('9-inputs', '9', 'the files of the first measurement\'s part of the ground, their SHA-256 in item8\\inputs.sha256: '
       'Keepass2Android\'s rename and delete from the emulator, the moves and the AES-KDF saves of both programs from the '
       'source harness; each synchronized with the base it was given')
def _(x):
    sums = {}
    for y in read(x.path('item8', 'inputs.sha256')):
        m = re.match(r'^(\w{64}) \*\S+/item8/(files|base)/(\S+)\.kdbx$', y)
        if m:
            sums[m.group(3)] = m.group(1)
    out = []
    top = os.path.dirname(os.path.abspath(x.root))
    for prog, tag, base in ITEM8:
        name = f'{prog}-{tag}'
        f = Dump(x.path('item8', 'files', name + '.kdbx.dump.txt'))
        # The first measurement's part beside this one, as a record lays them out.
        first = Dump(os.path.join(top, 'runs', prog, tag, name + '.kdbx.dump.txt'))
        made = Log(os.path.join(top, 'logs', 'runs', prog, tag + '.log')).first
        emulator = prog == 'k2a' and tag in ('rename-g', 'delete')
        lb = 'item8-' + name
        inp = read(x.path('sync', lb, 'inputs.txt'))[0]
        # A KDBX 3.1 file holds no SettingsChanged, and every read of it answers the moment of reading.
        def body(d):
            return [y for y in d.lines if not (y.startswith('M settingsChanged ') and d.has(r'^F version 3\.1$'))]
        out.append(check(f.sha == sums.get(name) == first.sha and f'keepass={base}.kdbx' in inp and
                         body(x.back(lb)) == body(f) and
                         (' reset=snapshot state=none' in made if emulator else ' source harness cell ' in made),
                         '', f'{name}: {f.sha} {sums.get(name)} {first.sha}; {made[:80]}'))
    return all_of(*out, check(True, '10 files: 2 of the emulator, 8 of the source harness'))


def item8_row(prog, tag, base):
    name = f'{prog}-{tag}'
    lb = 'item8-' + name
    if prog == 'kpdx' and tag == 'move':
        text = 'the phone\'s file and one history item more on E1, KeePass\'s copy\'s version at 14:00, both directions'
    elif prog == 'kpdx':
        text = 'the phone\'s file exactly, both directions'
    elif tag == 'save-aes-plain':
        text = 'every item the phone\'s; written as KDBX 4.0; SettingsChanged the moment of the synchronize; the open ' \
               'and save KDBX 4.0'
    elif tag == 'delete':
        text = 'E2 gone with its record, every other line the phone\'s; into the phone\'s file also the bin\'s and the ' \
               'root\'s access times and usage counts from KeePass\'s copy'
    else:
        text = 'the phone\'s file exactly, the per-key time of KPG.Profiles restored from KeePass\'s copy'

    @claim(f'9-{name}', f'9, {name}', text)
    def _(x):
        p, k = x.back(lb), x.back(lb, 'keepass')
        out = []
        for which in ('into-kp', 'into-phone'):
            d = x.back(lb, which)
            if prog == 'kpdx' and tag == 'move':
                gone, new = delta(p, d)
                out.append(check(set(new) - set(gone) and all(re.match(r'^E E1 (H2026-11-01T14:00:00Z |history\.count )', y)
                                                              for y in gone + new) and
                                 len(d.get(r'^E E1 H2026-11-01T14:00:00Z t\.modified ')) == 1,
                                 '', f'{name} {which}: {(gone + new)[:3]}'))
            elif prog == 'kpdx':
                out.append(same_items(p, d, None, f'{name} {which}: '))
            elif tag == 'save-aes-plain':
                out.append(only(p, d, r'^(F version |M settingsChanged )', f'{name} {which}: '))
                out.append(check(d.has(r'^F version 4\.0$') and p.has(r'^F version 3\.1$') and
                                 (d.one(r'^M settingsChanged (\S+)$') or '').startswith(RUN_DAY), '', '{} {}: {} {}'.format(
                                     name, which, d.get(r'^F version'), d.get(r'^M settingsChanged'))))
            else:
                aside = r'^M CD KPG\.Profiles '
                if tag == 'delete' and which == 'into-phone':
                    aside += r'|^(G (Bin|Root) (t\.accessed|usage) )'
                out.append(only(p, d, aside, f'{name} {which}: '))
                out.append(check(d.get(r'^M CD KPG\.Profiles ') == k.get(r'^M CD KPG\.Profiles ') and
                                 p.get(r'^M CD KPG\.Profiles ')[0].endswith('@none'), '', f'{name} {which}: per-key time'))
                if tag == 'delete':
                    out.append(check(not is_entry(d, 'E2') and rec(d, 'E2'), '', f'{which}: E2'))
        r = x.back(lb, 'roundtrip')
        if tag == 'save-aes-plain':
            out.append(only(p, r, r'^(F version |M settingsChanged )', 'roundtrip: '))
            out.append(check(r.has(r'^F version 4\.0$'), 'the open and save KDBX 4.0'))
        else:
            out.append(same_items(p, r, None, 'roundtrip: '))
        return all_of(*out)


for _row in ITEM8:
    item8_row(*_row)


# ------------------------------------------------------------------ 10 and 11 what was counted

DELIBERATE = [('B', 'mfPD-r3'), ('runs', 'ro-r1-a1')]
REFUSAL = ['save-B41unk-r1', 'save-B41unk-r2']


@claim('10-not-counted', '10 and 11', 'not counted: the two deliberate cases, mfPD-r3 (at its pace, the screen listed 10 s '
       'after the answer and the file pulled after it) and ro-r1-a1 (failing at the add button the write-protected screen '
       'does not offer), their logs alone '
       'under logs\\not-counted\\; every other case ended without a failure but the two refusals of B41unk, counted as '
       'that result')
def _(x):
    top = x.path('logs', 'not-counted')
    logs = sorted((s, f[:-4]) for s in os.listdir(top) for f in os.listdir(os.path.join(top, s)) if f.endswith('.log'))
    paced = nc(x, 'mfPD-r3', 'B')
    failed = sorted(t for t, rcs in x.summaries.items() if rcs != [0] and t not in REFUSAL + [n for _, n in DELIBERATE])
    return all_of(check(logs == sorted(DELIBERATE), 'not counted: ' + ', '.join(n for _, n in logs), f'not counted: {logs}'),
                  check('PACE=keepassdx/mfPD-r3' in paced.first and paced.ok(), 'mfPD-r3 at its pace'),
                  check(any('no node matches add_button' in y for y in nc(x, 'ro-r1-a1').failed()),
                        'ro-r1-a1 failed at the add button'),
                  check(all(x.summaries.get(t) == [1] for t in REFUSAL) and not failed,
                        f'{len(x.summaries)} cases in the summary, every other one rc=0', f'failed: {failed}'))


CHAIN_RUNS = ['ch-entry', 'ch-records', 'ch-group', 'ch-group2', 'ch-delete', 'ch-move', 'ch-copy', 'ch-copy2']
CHAIN_STEPS = {'ch-entry': 4, 'ch-records': 4, 'ch-group': 2, 'ch-group2': 1, 'ch-delete': 5, 'ch-move': 1, 'ch-copy': 2,
               'ch-copy2': 3}


@claim('11-total', '11', 'counted emulator runs: 6 + 2 + 8 + 19 + 27 + 13 + 3 + 5 = 83; the chains 22 counted steps')
def _(x):
    saves = [t for t in ('save-' + b for b, _, _ in SAVES)]
    refusal = ['save-B41unk-r1', 'save-B41unk-r2']
    item2 = MF_PD + MF_DP + EXTM_PD + EXTM_DP + EXTR_PD + EXTR_DP + EXTS_PD + EXTS_DP
    item5 = ['save-HATT-r1', 'save-HATT-r2', 'mfHATT-r1', 'mfHATT-r2', 'mfHATTrev-r1', 'mfHHIST-r1', 'mfHHIST-r2',
             'mfHNESTg-r1', 'mfHNESTg-r2', 'mfHNESTe-r1', 'mfHNESTe-r2', 'mfHNESTrev-r1', 'mfStale-r1']
    item6 = ['ch-history-r1', 'mfHL-r1', 'mfHL-r2']
    item7 = [r for r, _ in K2A_RUNS] + ['k2a-merge-DXEDIT-DESK']
    counts = [len(saves), len(refusal), len(CHAIN_RUNS), len(item2), len(OW_TAGS), len(item5), len(item6), len(item7)]
    steps = sum(CHAIN_STEPS.values())
    pulled = sum(len([f for f in os.listdir(x.path('runs', 'kpdx', c)) if re.match(r'^s\d\d-.*\.kdbx\.dump\.txt$', f)])
                 for c in CHAIN_RUNS)
    return check(counts == [6, 2, 8, 19, 27, 13, 3, 5] and sum(counts) == 83 and steps == 22 and pulled == 22,
                 f'6 + 2 + 8 + 19 + 27 + 13 + 3 + 5 = {sum(counts)}; {pulled} steps read back',
                 f'counts {counts}, steps {steps}, read back {pulled}')


# ------------------------------------------------------------------ the run

def main(argv):
    root = GROUND
    if '--root' in argv:
        root = os.path.abspath(argv[argv.index('--root') + 1])
    known = expected.known('keepassdx', [c[0] for c in CLAIMS])
    try:
        x = Ctx(root)
    except (OSError, IndexError, ValueError, AttributeError) as e:
        print(f'cannot read the record at {root}: {type(e).__name__}: {e}')
        return 1
    bad = []
    top = os.path.abspath(root)
    for cid, _where, text, fn in CLAIMS:
        READS.clear()
        try:
            ok, note = fn(x)
        except (OSError, IndexError, ValueError, AttributeError, TypeError, KeyError) as e:
            ok, note = False, f'cannot check: {type(e).__name__}: {e}'
        if not ok:
            bad.append(cid)
        print('{:<15} {:<28} {}'.format('holds' if ok else 'DOES NOT HOLD', cid, text[:150]))
        if not ok or '-v' in argv:
            print('{:>15} {}'.format('', note[:400]))
        if '--reads' in argv:
            inside = sorted(os.path.relpath(p, top) for p in READS if p.startswith(top + os.sep))
            print('{:>15} reads {}'.format('', ' '.join(inside)))
    unexpected = set(bad) - known
    missing = known - set(bad)
    print('== {} claims, {} hold, {} do not: {}'.format(len(CLAIMS), len(CLAIMS) - len(bad), len(bad),
                                                       ', '.join(bad) or 'none'))
    if unexpected or missing:
        print(f'== UNEXPECTED: {sorted(unexpected)}; listed in scripts\\expect\\keepassdx.txt but held: '
              f'{sorted(missing)}')
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))