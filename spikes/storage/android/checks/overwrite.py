"""Holds every table of `papers\\ground\\measured-overwrite.md` to the ground: written on the branch.

What is checked is what the emulator's cases left under `ground\\overwrite\\`: the dumps of the four
given files, the read-back of every file a phone left, its diffs, the verdict lines and the step
logs, and beside them the sessions' run logs, `ground\\sessions\\g1.log` and `g6.log`, where case
3b ran again with its lock screen listed, with the programs' pins, the starting states and every
case's outcome and times. Each claim below is one cell of a table, or
one number of the prose around it, named by its section and case; the check states it over the
lines that decide it, prints `holds` or `DOES NOT HOLD` with those lines, and exits 0 when exactly
the claims listed in `scripts\\expect\\overwrite.txt` do not hold.

Three readings are this checker's, not the paper's, and are applied everywhere:

- "the phone's entry" is the entry with an identifier no base fixes, printed `~...`, and the lines
  that count it (`F groups ... entries`, `G Root children`) are set aside with it;
- "the per-key time dropped" is `M CD KPG.Profiles` read back `@none` where the base has a time;
- a case's runs are the run directories whose names the batch files give that case.

    uv run --no-project python -I -X utf8 spikes\\storage\\android\\checks\\overwrite.py [-v] [--root <dir>]
"""
import os
import re
import sys
from collections import Counter
from datetime import datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import expected

GROUND = os.path.join(HERE, '..', 'ground', 'overwrite')
PINS = os.path.join(HERE, '..', 'scripts', 'kpd', 'android.sha256')
# The session this measurement's cases ran in, and the session that ran case 3b again with its lock
# screen listed, their run logs beside the part in `sessions\`.
SESSION = 'g1'
FILL = 'g6'

MERGE_TITLE = 'Merge changes?'
MERGE_TEXT = ('The database file was modified externally. Do you want to load and merge the changes before '
              'saving? Select No if you want to overwrite the external changes.')
PER_KEY = r'^M CD KPG\.Profiles '
COUNTS = r'^(F groups |G Root children )'
STAMP = '%Y-%m-%dT%H:%M:%S'


def read(path):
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

    @property
    def sha(self):
        m = re.search(r'sha256=(\w+)', self.head)
        return m.group(1) if m else None

    @property
    def size(self):
        m = re.search(r'size=(\d+)', self.head)
        return int(m.group(1)) if m else None


def local_time(text):
    """A device time as the logs print it, `2026-11-15 22:08:52.988000000 +0100`, in UTC."""
    m = re.match(r'(\d{4}-\d\d-\d\d) (\d\d:\d\d:\d\d)\.(\d+) ([+-])(\d\d)(\d\d)', text)
    t = datetime.strptime(m.group(1) + 'T' + m.group(2), STAMP)
    frac = int((m.group(3) + '000000000')[:9])
    off = timedelta(hours=int(m.group(5)), minutes=int(m.group(6)))
    t = t - off if m.group(4) == '+' else t + off
    return t, frac


class Log:
    def __init__(self, path):
        self.path = path
        self.lines = read(path)

    def find(self, rx, start=0):
        r = re.compile(rx)
        for i in range(start, len(self.lines)):
            if r.search(self.lines[i]):
                return i
        return -1

    def all(self, rx):
        r = re.compile(rx)
        return [i for i, x in enumerate(self.lines) if r.search(x)]

    def step(self, rx, start=0):
        """The index of the step whose command, after its step label, matches rx."""
        return self.find(r'^\[[^]]+\] \S+\.flow:\d+ ' + rx, start)

    def first_step(self):
        """The UTC time of the case's first step."""
        i = self.find(r'^\[\S+Z\] ')
        return datetime.strptime(self.lines[i][1:24], STAMP + '.%f')

    def rc(self):
        """The case's last line, its outcome."""
        got = [x for x in self.lines if x.startswith('### flow rc=')]
        return got[-1] if got else ''

    def failed(self):
        return [x for x in self.lines if 'FAILED' in x]

    def merge_dialogs(self):
        return self.all(r"dialog alertTitle: 'Merge changes\?'")

    def any_dialog_titles(self):
        return [x for x in self.lines if 'dialog alertTitle:' in x]

    def dialog_text(self, i):
        """Title, message and buttons logged with the dialog whose title is on line i."""
        out = {}
        for x in self.lines[i:i + 8]:
            m = re.search(r"dialog (alertTitle|message|button\d): '(.*)'$", x)
            if m:
                out[m.group(1)] = m.group(2)
        return out

    def replace(self):
        b = self.find(r'\| replace: before ')
        a = self.find(r'\| replace: after ')
        if b < 0 or a < 0:
            return None
        rb = re.search(r'before (\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+)', self.lines[b])
        ra = re.search(r'after  (\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+) \(mode (\w+), from (\S+)\.kdbx\)', self.lines[a])
        return {'at': a, 'before_size': int(rb.group(1)), 'before_mtime': rb.group(2), 'before_sha': rb.group(3),
                'size': int(ra.group(1)), 'mtime': ra.group(2), 'sha': ra.group(3), 'mode': ra.group(4),
                'from': ra.group(5)}

    def given(self):
        i = self.find(r'^given ')
        m = re.search(r'given (\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+)', self.lines[i]) if i >= 0 else None
        return None if not m else {'size': int(m.group(1)), 'mtime': m.group(2), 'sha': m.group(3)}

    def pulled(self):
        got = [x for x in self.lines if x.startswith('device ')]
        if not got:
            return None
        m = re.search(r'sha256 (\w+) (\d+) bytes, mtime (\S+ \S+ \S+)', got[-1])
        return {'sha': m.group(1), 'size': int(m.group(2)), 'mtime': m.group(3)}

    def devstat(self, label):
        i = self.find(r'\| devstat ' + label + ':')
        if i < 0:
            return None
        m = re.search(r'(\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+)', self.lines[i])
        return {'size': int(m.group(1)), 'mtime': m.group(2), 'sha': m.group(3)}

    def groups(self, start):
        """The group counts of the first `list` after line start: {'G': 9, 'KPG': 4, ...}."""
        i = self.step(r'list$', start)
        if i < 0:
            return {}
        out, name = {}, None
        for x in self.lines[i + 1:]:
            if x.startswith('['):
                break
            m = re.search(r"id=group_text\s+text='([^']*)'", x)
            if m:
                name = m.group(1)
            m = re.search(r"id=group_label\s+text='Group - (\d+) entries'", x)
            if m and name:
                out[name] = int(m.group(1))
                name = None
        return out

    def kpg_entries(self):
        """What the KPG group listed, after `entries listed in KPG follow`."""
        i = self.find(r'entries listed in KPG follow')
        if i < 0:
            return None
        j = self.step(r'list$', i)
        out = []
        for x in self.lines[j + 1:]:
            if x.startswith('['):
                break
            m = re.search(r"id=entry_text\s+text='([^']*)'", x)
            if m:
                out.append(m.group(1))
        return out

    def prefs(self, label):
        i = self.find(r'\| prefs ' + label + ':')
        if i < 0:
            return None
        return dict(re.findall(r'name="(\w+)" value="(\w+)"', self.lines[i]))

    def check_states(self):
        return [x.rsplit('checked=', 1)[1] for x in self.lines if ' checked=' in x and "'" in x]


def all_of(*checks):
    notes = []
    for ok, note in checks:
        notes.append(note)
        if not ok:
            return False, note
    return True, '; '.join(n for n in notes if n)[:300]


def check(cond, note_ok, note_bad=None):
    return (True, note_ok) if cond else (False, note_bad or ('not: ' + note_ok))


def norm(line):
    return re.sub(r' parent (\S+) \(.*\)$', r' parent \1', line)


def only_changes(b, r, allowed):
    """Lines that differ between b and r, the phone's entry set aside, all match allowed."""
    skip = re.compile(r'^(E ~|' + COUNTS[2:-1] + ')')
    a = Counter(norm(x) for x in b.lines if not skip.search(x))
    c = Counter(norm(x) for x in r.lines if not skip.search(x))
    gone, new = list((a - c).elements()), list((c - a).elements())
    ok_rx = re.compile(allowed) if allowed else None
    bad = [x for x in gone + new if not (ok_rx and ok_rx.search(x))]
    return check(not bad, f'{len(gone) + len(new)} lines differ, all of them {allowed or "none"}',
                 'also differs: ' + ' | '.join(x[:100] for x in bad[:4]))


def phone_entry(r, title):
    got = r.get(r'^E ~\S+ S Title p=. "' + re.escape(title) + '"$')
    return check(len(got) == 1, f'the phone\'s entry "{title}" is there', f'no entry "{title}"')


def no_phone_entry(r):
    return check(not r.has(r'^E ~'), 'no entry the bases do not hold', 'an entry the bases do not hold')


def per_key_dropped(b, r):
    x, y = b.get(PER_KEY), r.get(PER_KEY)
    return check(x and y and not x[0].endswith('@none') and y[0].endswith('@none'),
                 'the per-key time dropped: ' + (y[0][-30:] if y else ''), f'per-key line: {y[:1]}')


class Ctx:
    def __init__(self, root):
        self.root = root
        self.cache = {}
        self.verdicts = self.read_verdicts('verdicts.txt')
        self.verdicts_nc = self.read_verdicts('verdicts-not-counted.txt')

    def session(self, name=SESSION):
        """A session's run log, beside the part as the ground lays it out."""
        p = os.path.join(self.root, '..', 'sessions', name + '.log')
        if p not in self.cache:
            self.cache[p] = read(p)
        return self.cache[p]

    def read_verdicts(self, name):
        out = {}
        path = os.path.join(self.root, 'logs', name)
        # A layout of batches without the attempts has no verdicts of them, and the claims about them
        # do not hold there.
        if not os.path.exists(path):
            return out
        for x in read(path):
            m = re.match(r"^(\S+)/(\S+)\.kdbx: NEW's changes (\w+) \| (.*) \| phone: (\S+) \| v(\S+) (\w+)( =(\S+))?$", x)
            if m:
                out[m.group(1)] = {'name': m.group(2), 'new': m.group(3), 'items': m.group(4), 'phone': m.group(5),
                                   'version': m.group(6), 'sha12': m.group(7), 'same': m.group(9), 'line': x}
        return out

    def dump(self, *parts):
        p = os.path.join(self.root, *parts)
        if p not in self.cache:
            self.cache[p] = Dump(p)
        return self.cache[p]

    def base(self, name):
        return self.dump('base', name + '.kdbx.dump.txt')

    def run(self, prog, tag):
        return self.dump('runs', prog, tag, f'{prog}-{tag}.kdbx.dump.txt')

    def log(self, prog, tag):
        p = os.path.join(self.root, 'logs', 'runs', prog, tag + '.log')
        if p not in self.cache:
            self.cache[p] = Log(p)
        return self.cache[p]

    def nc_log(self, name):
        return Log(os.path.join(self.root, 'logs', 'not-counted', name + '.log'))

    def verdict(self, prog, tag):
        v = self.verdicts.get(tag)
        return v if v and v['name'] == f'{prog}-{tag}' else None


CLAIMS = []


def claim(cid, where, text):
    def wrap(fn):
        CLAIMS.append((cid, where, text, fn))
        return fn
    return wrap


def runs(base, n):
    return [f'{base}-r{i}' for i in range(1, n + 1)]


# ------------------------------------------------------------------ the cases and their runs

# case, arriving copy, time, on screen or in the background, answer, runs (section 2.1)
K2A_21 = [
    ('1a', 'NEW-diff', 'later', 'fg', 'overwrite', runs('fg-later-diff-overwrite', 3)),
    ('1b', 'NEW-diff', 'later', 'fg', 'merge', runs('fg-later-diff-merge', 3)),
    ('1c', 'NEW-diff', 'later', 'fg', 'cancel', runs('fg-later-diff-cancel', 1)),
    ('2a', 'NEW-same', 'equal', 'fg', 'overwrite', runs('fg-equal-same-overwrite', 3)),
    ('2b', 'NEW-same', 'earlier', 'fg', 'overwrite', runs('fg-earlier-same-overwrite', 1)),
    ('2c', 'NEW-diff', 'earlier', 'fg', 'overwrite', runs('fg-earlier-diff-overwrite', 1)),
    ('2d', 'NEW-diff', 'equal', 'fg', 'overwrite', runs('fg-equal-diff-overwrite', 1)),
    ('2e', 'NEW-same', 'later', 'fg', 'overwrite', runs('fg-later-same-overwrite', 1)),
    ('2f', 'NEW-ident', 'later', 'fg', 'none', runs('fg-later-ident', 3)),
    ('2g', 'NEW-diff', 'later', 'bg', 'overwrite', runs('bg-later-diff-overwrite', 3)),
    ('2h', 'NEW-same', 'equal', 'bg', 'overwrite', runs('bg-equal-same-overwrite', 1)),
]
K2A_OTHER = {
    '3b': runs('openclose-later-diff', 1),
    '3c': runs('close-later-diff', 3),
    '5': runs('look-later-diff', 2),
    '4': runs('sync-later-diff', 1),
    '6a': ['nocheck-later-diff-overwrite-r1'],
    '6b': ['nocheck-reopen-later-diff-r1'],
    '3d': runs('qu-later-diff-overwrite', 2),
}
KPD = {'1': runs('fg-later-diff', 3), '3b': runs('lock-later-diff', 1)}
K2A_COUNTED = [t for c in K2A_21 for t in c[5]] + [t for v in K2A_OTHER.values() for t in v]
KPD_COUNTED = [t for v in KPD.values() for t in v]
OVERWRITE_ANSWERED = ([t for c in K2A_21 if c[4] == 'overwrite' for t in c[5]] + K2A_OTHER['6a'] +
                      K2A_OTHER['6b'] + K2A_OTHER['3d'])
# The four deliberate attempts of section 2.5, by their names below `not-counted\`: the screen shown
# and nothing pressed (attempt1), the setting turned off (attempt2), each expecting no question.
NOT_COUNTED = {
    'shown': ['k2a-nocheck-later-diff-r1-attempt1', 'k2a-nocheck-later-diff-r2-attempt1'],
    'off': ['k2a-nocheck-later-diff-r1-attempt2', 'k2a-nocheck-later-diff-r2-attempt2'],
}
EXPLORATIONS = ('x-storages', 'x-menu', 'x-webdav')


def state_of(prog, tag):
    """The starting state a case of this measurement loads: none-pin for QuickUnlock, kpd for KeePassDroid."""
    return 'kpd' if prog == 'kpd' else 'none-pin' if tag in K2A_OTHER['3d'] else 'none'


def counted(x, prog, tags):
    out = []
    for t in tags:
        lg = x.log(prog, t)
        out.append(check(lg.rc().startswith('### flow rc=0') and not lg.failed() and x.verdict(prog, t) is not None,
                         f'{t}: rc=0, no failure, read back', f'{t}: {lg.rc()}, {len(lg.failed())} failures'))
    out.append(check(True, f'{len(tags)} runs'))
    return all_of(*out)


def replaced(x, prog, tag, arriving, mode, where):
    lg = x.log(prog, tag)
    rp = lg.replace()
    if rp is None:
        return False, f'{tag}: no replacement logged'
    tb, _ = local_time(rp['before_mtime'])
    ta, _ = local_time(rp['mtime'])
    want = x.base(arriving)
    out = [check(rp['from'] == arriving and rp['sha'] == want.sha and rp['size'] == want.size,
                 f"{tag}: {rp['from']} arrived, {rp['size']} bytes", f"{tag}: from {rp['from']}"),
           check(rp['mode'] == mode, 'mode ' + mode)]
    if mode == 'later':
        out.append(check((ta - tb).total_seconds() >= 600, f'the time moved on {int((ta - tb).total_seconds())} s',
                         f'{tag}: moved {(ta - tb).total_seconds()} s only'))
    elif mode == 'equal':
        out.append(check(rp['mtime'] == rp['before_mtime'], 'the time to the nanosecond: ' + rp['mtime'],
                         f"{tag}: {rp['mtime']} against {rp['before_mtime']}"))
    else:
        out.append(check((tb - ta).total_seconds() == 3600, 'an hour earlier: ' + rp['mtime'],
                         f"{tag}: {rp['mtime']} against {rp['before_mtime']}"))
    home = lg.step(r'key HOME$')
    if where == 'bg':
        back = lg.step(r'sh monkey ', rp['at'])
        out.append(check(0 <= home < rp['at'] < back, 'HOME before it, the launcher after it',
                         f"{tag}: HOME {home}, replacement {rp['at']}, launcher {back}"))
    else:
        out.append(check(home < 0, 'the program in front', f'{tag}: HOME pressed'))
    return all_of(*out)


def dialog_at_save(lg, tag):
    save = lg.step(r'tap menu_save$')
    md = lg.merge_dialogs()
    return check(save >= 0 and md and md[0] > save, f'{tag}: the dialog after Save',
                 f'{tag}: Save at {save}, dialogs at {md[:3]}')


def no_merge_dialog(lg, tag):
    return check(not lg.merge_dialogs(), f'{tag}: no "Merge changes?"', f'{tag}: the dialog came')


def file_is(x, prog, tag, base, answer, entry, extra_allowed=''):
    r = x.run(prog, tag)
    v = x.verdict(prog, tag)
    if answer == 'cancel':
        return all_of(check(v['same'] == 'NEW-diff' and r.sha == x.base('NEW-diff').sha,
                            f'{tag}: NEW-diff byte for byte', f"{tag}: {v['line'][-40:]}"),
                      check(v['phone'] == 'none', 'phone: none'), no_phone_entry(r))
    allowed = PER_KEY + extra_allowed
    out = [phone_entry(r, entry), only_changes(x.base(base), r, allowed)]
    if prog == 'k2a':
        out.append(per_key_dropped(x.base(base), r))
    return all_of(*out)


def verdict_is(x, prog, tag, want):
    v = x.verdict(prog, tag)
    return check(v is not None and v['new'] == want, f"{tag}: NEW's changes {want} ({v['items'] if v else ''})",
                 f"{tag}: {v['line'] if v else 'no verdict'}")


def entry_of(tag):
    return 'phone-' + tag


# ------------------------------------------------------------------ 1.1 and 1.4

def pins():
    """The pinned APKs by name: the file's SHA-256, the file, the signing certificate's SHA-256."""
    out = {}
    for line in read(PINS):
        f = line.split()
        if line and not line.startswith('#') and len(f) >= 4 and f[1].endswith('.apk'):
            out[f[1].split('/')[0]] = (f[0], f[1].split('/', 1)[1], f[2])
    return out


def apk_blocks(lines):
    """verify-apks.sh's lines in the session's run log, by the pinned name each block opens with."""
    out, name = {}, None
    for y in lines:
        m = re.match(r'^\s+=== dl/([^/]+)/(\S+)$', y)
        if m:
            name = m.group(1)
            out[name] = [m.group(2)]
        elif name and y.startswith('  '):
            out[name].append(y.strip())
        else:
            name = None
    return out


def case_lines(x, name=SESSION):
    """A session's CASE lines by program and tag: (end, rc, seconds)."""
    out = {}
    for y in x.session(name):
        m = re.match(r'^CASE (\S+)Z (\S+) (\S+): rc=(\d+), ([\d.]+) s:', y)
        if m:
            out[(m.group(2), m.group(3))] = (datetime.strptime(m.group(1)[:19], STAMP), int(m.group(4)), float(m.group(5)))
    return out


def counted_lines(x):
    """The CASE line of every run the part holds: case 3b's from the session that ran it again,
    every other from the measurement's session."""
    out = case_lines(x)
    later = case_lines(x, FILL)
    out.update({('k2a', t): later[('k2a', t)] for t in K2A_OTHER['3b'] if ('k2a', t) in later})
    return out


@claim('1.1-emulator', '1.1', 'session g1 on 2026-12-08, from 00:52 to 03:26 UTC: Android 11, API 30, x86_64, '
       'emulator 37.2.13.0 (build 16740729)')
def _(x):
    s = x.session()
    first = [y for y in s if y.startswith('PART emulator ')]
    last = [y for y in s if y.startswith('PART stopped ')]
    return all_of(check(first and first[0].endswith(' 2026-12-08T00:52:34.116Z') and last and
                        last[0].split()[-1].startswith('2026-12-08T03:26:'),
                        f'from {first and first[0].split()[-1]} to {last and last[0].split()[-1]}'),
                  check(any(y.startswith('android 11 api 30 abi x86_64,') for y in s), 'Android 11, API 30, x86_64'),
                  check('emulator Android emulator version 37.2.13.0 (build_id 16740729) (CL:N/A)' in s,
                        'emulator 37.2.13.0, build 16740729'))


@claim('1.1-apks', '1.1', 'verify-apks.sh passed for all three pinned APKs, in g1 and in g6: the hash, a verifying '
       'signature, the one pinned signer')
def _(x):
    out = []
    for session in (SESSION, FILL):
        blocks = apk_blocks(x.session(session))
        for name, (_, f, signer) in sorted(pins().items()):
            b = blocks.get(name, [])
            out.append(check(b[:1] == [f] and 'Verifies' in b and 'Number of signers: 1' in b and
                             any(y.endswith('certificate SHA-256 digest: ' + signer) for y in b) and
                             'SIGNER MATCH' in b and not [y for y in b if 'MISMATCH' in y or 'NOT FETCHED' in y],
                             f'{session} {name}: Verifies, one signer, {signer[:8]}..., SIGNER MATCH',
                             f'{session} {name}: {b[:3]}'))
        out.append(check(len(blocks) == 3, f'{session}: three APKs held'))
    return all_of(*out)


@claim('1.1-installed', '1.1', 'the APK each installed package runs from hashed to its pinned file, in g1 and in g6: '
       'Keepass2Android 1.15-r6 (versionCode 254) 5c446a4f...891d, KeePassDroid 2.7 (versionCode 223) 513b2555...a762')
def _(x):
    p, out = pins(), []
    for session in (SESSION, FILL):
        s = x.session(session)
        for pkg, name, code, version, short in (('keepass2android.keepass2android', 'k2a-1.15-r6', '254', '1.15-r6',
                                                 ('5c446a4f', '891d')),
                                                ('com.android.keepass', 'kpd-2.7', '223', '2.7', ('513b2555', 'a762'))):
            got = [y for y in s if y.startswith(pkg + ' installed apk sha256 ')]
            ver = [y for y in s if y.startswith(pkg + ' installed: ')]
            h = got[0].split()[4] if got else ''
            out.append(check(h == p[name][0] and h.startswith(short[0]) and h.endswith(short[1]) and
                             got[0].endswith(' (the pinned file)') and ver and
                             re.search(rf'versionCode={code} .*versionName={re.escape(version)}$', ver[0]),
                             f'{session} {name}: {h[:8]}...{h[-4:]}, the pinned file, versionCode {code}',
                             f'{session} {name}: {got}; {ver}'))
    return all_of(*out)


@claim('1.1-timezone', '1.1', 'every case loaded its state\'s snapshot (none, none-pin for 3d, kpd for KeePassDroid) '
       'and set the device\'s clock to the host\'s; the logs print file times at +0100')
def _(x):
    out = []
    logs = ([('k2a', t, x.log('k2a', t)) for t in K2A_COUNTED] + [('kpd', t, x.log('kpd', t)) for t in KPD_COUNTED] +
            [('k2a', n, x.nc_log(n)) for n in NOT_COUNTED['shown'] + NOT_COUNTED['off']])
    for prog, t, lg in logs:
        rp, g, p = lg.replace(), lg.given(), lg.pulled()
        want = state_of(prog, t)
        out.append(check(f' reset=snapshot state={want} ' in lg.lines[0] and lg.lines[1] == 'OK' and
                         lg.find(r'^device clock set: ') > 0 and
                         all(y and y['mtime'].endswith(' +0100') for y in (rp, g, p)),
                         '', f"{t}: {lg.lines[0][-60:]}; {rp and rp['mtime']}"))
    out.append(check(True, f'{len(out)} cases: the snapshot of their state loaded, the clock set, every time +0100'))
    return all_of(*out)


@claim('1.3-given', '1.3', 'the opened file given the device clock less 600 s as it is pushed, just before the first '
       'step; each replacement and the pull logged')
def _(x):
    out = []
    lags = []
    for prog, tags in (('k2a', K2A_COUNTED), ('kpd', KPD_COUNTED)):
        for t in tags:
            lg = x.log(prog, t)
            g, rp, p = lg.given(), lg.replace(), lg.pulled()
            gt, _ = local_time(g['mtime'])
            lag = (lg.first_step() - gt).total_seconds()
            lags.append(lag)
            out.append(check(600 <= lag < 603 and rp and p and rp['before_sha'] == g['sha'],
                             '', f"{t}: given {g['mtime']}, first step {lg.first_step()}"))
    out.append(check(True, f'{len(lags)} runs: the first step {min(lags):.1f} to {max(lags):.1f} s after the given time; '
                           'before, after and pull logged'))
    return all_of(*out)


@claim('1.4-counts', '1.4', 'counted: Keepass2Android 32 runs (21, 7, 2 and 2), KeePassDroid 4 runs')
def _(x):
    k21 = sum(len(c[5]) for c in K2A_21)
    k22 = sum(len(K2A_OTHER[k]) for k in ('3b', '3c', '5', '4'))
    k25 = len(K2A_OTHER['6a']) + len(K2A_OTHER['6b'])
    k26 = len(K2A_OTHER['3d'])
    k = sorted(t for t in x.verdicts if x.verdicts[t]['name'].startswith('k2a-'))
    d = sorted(t for t in x.verdicts if x.verdicts[t]['name'].startswith('kpd-'))
    logs_k = len(os.listdir(os.path.join(x.root, 'logs', 'runs', 'k2a')))
    logs_d = len(os.listdir(os.path.join(x.root, 'logs', 'runs', 'kpd')))
    named = set(K2A_COUNTED)
    return all_of(check((k21, k22, k25, k26) == (21, 7, 2, 2), 'the cases name 21, 7, 2 and 2 runs',
                        f'the cases name {k21}, {k22}, {k25}, {k26}'),
                  check(len(k) == 32 and set(k) == named and logs_k == 32, '32 Keepass2Android read-backs and logs',
                        f'{len(k)} read-backs, {logs_k} logs'),
                  check(len(d) == 4 and logs_d == 4, '4 KeePassDroid read-backs and logs'))


@claim('1.4-not-counted', '1.4', 'four deliberate attempts not counted, each failing at the dialog it did not expect '
       'and leaving NEW-diff byte for byte: two that show the screen and press nothing (checked before and after, '
       'stored true), two that turn the setting off (checked, then not, stored false)')
def _(x):
    names = NOT_COUNTED['shown'] + NOT_COUNTED['off']
    out = [check(sorted(x.verdicts_nc) == sorted(names) and all(v['same'] == 'NEW-diff' and v['phone'] == 'none'
                                                                for v in x.verdicts_nc.values()),
                 '4 read-backs, all =NEW-diff', f'read-backs {sorted(x.verdicts_nc)}')]
    for n in names:
        lg = x.nc_log(n)
        off = n in NOT_COUNTED['off']
        states, stored = (['true', 'false'], 'false') if off else (['true', 'true'], 'true')
        out.append(check(lg.check_states() == states and (lg.step(r'tapb ') >= 0) == off and
                         (lg.prefs('after-tap') or {}).get('CheckForFileChangesOnSave') == stored and
                         dialog_at_save(lg, n)[0] and lg.rc().startswith('### flow rc=1') and
                         [f for f in lg.failed() if 'this-case-expected-no-question' in f],
                         f'{n}: checked ' + ' then '.join(states) + f', stored {stored}, the dialog at Save, failed there',
                         f"{n}: {lg.check_states()}, {lg.prefs('after-tap')}, {lg.failed()}"))
    return all_of(*out)


@claim('1.4-session', '1.4', 'in session g1 between 01:23 and 03:06 UTC, case 3b again in session g6 from 14:56 to '
       '14:58 UTC: Keepass2Android\'s counted runs 62.4 to 130.1 s each, KeePassDroid\'s 47.3 to 65.4 s; every '
       'counted run rc=0, the four attempts and the WebDAV exploration rc=1')
def _(x):
    c = counted_lines(x)
    attempts = [n[4:] for n in NOT_COUNTED['shown'] + NOT_COUNTED['off']]
    mine = ([('k2a', t) for t in K2A_COUNTED + attempts + list(EXPLORATIONS)] + [('kpd', t) for t in KPD_COUNTED])
    missing = [k for k in mine if k not in c]
    if missing:
        return False, f'no CASE line for {missing}'
    later = [('k2a', t) for t in K2A_OTHER['3b']]
    g1 = [k for k in mine if k not in later]
    begin = min(c[k][0] - timedelta(seconds=c[k][2]) for k in g1)
    end = max(c[k][0] for k in g1)
    b3 = c[later[0]]
    k2a = [c[('k2a', t)][2] for t in K2A_COUNTED]
    kpd = [c[('kpd', t)][2] for t in KPD_COUNTED]
    failed = sorted(t for (p, t), v in c.items() if (p, t) in mine and v[1] != 0)
    return all_of(check(begin.strftime('%H:%M') == '01:23' and end.strftime('%H:%M') == '03:06',
                        f'g1: from {begin.strftime(STAMP)} to {end.strftime(STAMP)}'),
                  check(later[0] in case_lines(x, FILL) and
                        (b3[0] - timedelta(seconds=b3[2])).strftime('%H:%M') == '14:56' and
                        b3[0].strftime('%H:%M') == '14:58', f'3b in {FILL}: {b3[2]} s to {b3[0].strftime(STAMP)}'),
                  check((min(k2a), max(k2a)) == (62.4, 130.1), f'Keepass2Android {min(k2a):.1f} to {max(k2a):.1f} s'),
                  check((min(kpd), max(kpd)) == (47.3, 65.4), f'KeePassDroid {min(kpd):.1f} to {max(kpd):.1f} s'),
                  check(failed == sorted(attempts + ['x-webdav']), 'rc=1: ' + ', '.join(failed)))


@claim('1.4-explorations', '1.4', 'the storage list and the group view\'s menu, which offers "Synchronize '
       'database...", end without a failure; the open over WebDAV with nothing stored is refused as cleartext and '
       'fails at the file the browser does not list')
def _(x):
    def log(name):
        return Log(os.path.join(x.root, 'logs', 'explore', f'k2a-{name}.log'))
    st, menu, dav = log('storages'), log('menu'), log('webdav')
    refused = ('Cannot connect to file provider service  Cleartext HTTP is disabled by user preference. Go to app '
               'settings/File handling if you really want to use HTTP.')
    return all_of(check(st.rc().startswith('### flow rc=0') and menu.rc().startswith('### flow rc=0'),
                        'the storage list and the menu: rc=0'),
                  check(menu.find(r"id=title\s+text='Synchronize database") > 0, 'the menu offers Synchronize database'),
                  check(any(f"dialog message: '{refused}'" in y for y in dav.lines), f'WebDAV: "{refused[:60]}"'),
                  check(dav.failed() and dav.failed()[-1].endswith('FAILED: tap: no node matches ^x-explore.kdbx$') and
                        dav.rc().startswith('### flow rc=1'), 'failed at the file the browser does not list',
                        f'WebDAV: {dav.failed()}'))


# ------------------------------------------------------------------ 1.2 the databases

@claim('1.2-OLD', '1.2, OLD', "the main base S-argon (Argon2d, KDBX 4.1), X1's notes 1500 random characters; 9301 bytes")
def _(x):
    # The first measurement's bases, at the ground's root beside this part.
    b, s = x.base('OLD'), Dump(os.path.join(x.root, '..', 'base', 'S-argon.kdbx.dump.txt'))
    diff = Counter(s.lines) - Counter(b.lines), Counter(b.lines) - Counter(s.lines)
    return all_of(check(b.size == 9301, '9301 bytes', f'{b.size} bytes'),
                  check(b.has(r'^F kdf Argon2d ') and b.has(r'^F version 4\.1$'), 'Argon2d, KDBX 4.1'),
                  check(list(diff[0]) == ['E X1 S Notes p=0 ""'] and len(diff[1]) == 1 and
                        re.match(r'^E X1 S Notes p=0 len=1500 ', next(iter(diff[1]))),
                        "S-argon's lines but X1's notes, 1500 characters", f'differs from S-argon: {diff}'))


def new_changes(b, n, notes):
    return all_of(
        only_changes(b, n, r'^(E (RV|M1|X1) |D (X1 |count )|G (G|GKPG) children )'),
        check(n.has(r'^E RV parent GKPG \(KPG\)$') and n.has(r'^E RV S Title p=0 "KPG revocation"$') and
              n.has(r'^E RV S KPG\.Revoked\.c2 ') and n.has(r'^E RV t\.created 2026-11-01T18:00:00Z$'),
              'RV "KPG revocation" in KPG with KPG.Revoked.c2, at 18:00Z'),
        check(n.has(rf'^E RV S Notes p=0 len={notes} '), f"RV's notes {notes} characters"),
        check(n.has(r'^E M1 S KPG\.base p=0 "\{\\"v\\":1,\\"by\\":\\"KeePass\\"\}"$') and
              n.has(r'^E M1 H\S+ S KPG\.base p=0 "\{\\"v\\":0\}"$') and n.has(r'^E M1 history\.count 1$') and
              n.has(r'^E M1 t\.modified 2026-11-01T18:00:00Z$'),
              'M1 v0 -> v1 at 18:00Z, the old version in history'),
        check(not n.has(r'^E X1 ') and n.has(r'^D X1 2026-11-01T18:00:00Z$'), 'X1 deleted with its record'))


@claim('1.2-NEW-diff', '1.2, NEW-diff', "OLD with RV, M1's v1 and X1 deleted, all at 18:00Z; RV's notes 4000 characters; 11621 bytes")
def _(x):
    n = x.base('NEW-diff')
    return all_of(check(n.size == 11621, '11621 bytes', f'{n.size} bytes'), new_changes(x.base('OLD'), n, 4000))


@claim('1.2-NEW-same', '1.2, NEW-same', "the same changes, RV's notes 1313 characters, exactly OLD's length; one line from NEW-diff's")
def _(x):
    s, d = x.base('NEW-same'), x.base('NEW-diff')
    diff = Counter(s.lines) - Counter(d.lines)
    return all_of(check(s.size == x.base('OLD').size == 9301, '9301 bytes, OLD\'s length'),
                  new_changes(x.base('OLD'), s, 1313),
                  check(len(diff) == 1 and next(iter(diff)).startswith('E RV S Notes '), 'one line from NEW-diff\'s'))


@claim('1.2-NEW-ident', '1.2, NEW-ident', "OLD's bytes exactly; 9301 bytes")
def _(x):
    i, o = x.base('NEW-ident'), x.base('OLD')
    return check(i.sha == o.sha and i.size == 9301 and i.lines == o.lines, "OLD's SHA-256, 9301 bytes")


# ---------------------------------------------------------- 2.1 Keepass2Android, the overwrite

def row21(case, arriving, mode, where, answer, tags):
    label = '2.1-' + case

    @claim(label + '-replacement', f'2.1, case {case}, replacement',
           f'{arriving}, {mode}, ' + ('in the background' if where == 'bg' else 'on screen'))
    def _(x):
        return all_of(*[replaced(x, 'k2a', t, arriving, mode, where) for t in tags])

    @claim(label + '-runs', f'2.1, case {case}, counted runs', str(len(tags)))
    def _(x):
        return counted(x, 'k2a', tags)

    if answer == 'none':
        showed = 'no dialog; the save went straight through'
    elif where == 'bg':
        showed = "nothing on return (OLD's counts, KPG 4 entries, G 9); the dialog at Save"
    elif answer == 'cancel':
        showed = 'the dialog; the editor stayed open with the entry; its own cancel wrote nothing'
    else:
        showed = 'the dialog at Save'

    @claim(label + '-showed', f'2.1, case {case}, what the program showed', showed)
    def _(x):
        out = []
        for t in tags:
            lg = x.log('k2a', t)
            if answer == 'none':
                out.append(no_merge_dialog(lg, t))
                continue
            out.append(dialog_at_save(lg, t))
            if where == 'bg':
                back = lg.step(r'sh monkey ', lg.replace()['at'])
                d = lg.step(r'dialog$', back)
                g = lg.groups(back)
                out.append(check(back > lg.replace()['at'] > lg.step(r'key HOME$') >= 0 and
                                 not [i for i in lg.all("dialog alertTitle") if back < i < lg.step(r'tap menu_save$')]
                                 and g.get('KPG') == 4 and g.get('G') == 9 and d > back,
                                 f'{t}: nothing on return; KPG 4 entries, G 9', f'{t}: {g}'))
            if answer == 'cancel':
                c = lg.step(r'tap \^Cancel\$')
                out.append(check(lg.step(r'assert entry_title@', c) > c and lg.step(r'tap menu_cancel$', c) > c and
                                 not lg.failed() and lg.pulled()['sha'] == x.base('NEW-diff').sha,
                                 f'{t}: the editor still open, its cancel taken, the file NEW-diff'))
        return all_of(*out)

    if answer in ('overwrite', 'none'):
        after = "OLD with the phone's entry; the per-key time dropped, the only other line"
    elif answer == 'merge':
        after = "NEW with the phone's entry; the per-key time dropped"
    else:
        after = "NEW-diff byte for byte; the phone's entry nowhere"

    @claim(label + '-file', f'2.1, case {case}, the file afterwards', after)
    def _(x):
        base = 'NEW-diff' if answer == 'merge' else 'OLD'
        return all_of(*[file_is(x, 'k2a', t, base, answer, entry_of(t)) for t in tags])

    want = {'overwrite': 'LOST', 'merge': 'KEPT', 'cancel': 'KEPT', 'none': 'LOST'}[answer]

    @claim(label + '-new', f"2.1, case {case}, NEW's changes",
           {'overwrite': 'lost', 'merge': 'kept', 'cancel': 'kept; the entry not saved',
            'none': 'nothing to lose: the arriving file held no change'}[answer])
    def _(x):
        out = [verdict_is(x, 'k2a', t, want) for t in tags]
        if answer == 'none':
            out.append(check(x.base('NEW-ident').sha == x.base('OLD').sha, "NEW-ident is OLD's bytes"))
        return all_of(*out)


for _row in K2A_21:
    row21(*_row)


@claim('2.1-dialog-18', '2.1, after the table', 'the dialog in all 18 runs of the table that showed it, every run '
       'but the three of 2f, exactly: the title, the message, [Cancel] [No, overwrite] [Yes, merge]')
def _(x):
    shown, without = [], []
    out = []
    for c in K2A_21:
        for t in c[5]:
            lg = x.log('k2a', t)
            md = lg.merge_dialogs()
            (shown if md else without).append(t)
            for i in md:
                d = lg.dialog_text(i)
                out.append(check(d == {'alertTitle': MERGE_TITLE, 'message': MERGE_TEXT, 'button3': 'Cancel',
                                       'button2': 'No, overwrite', 'button1': 'Yes, merge'}, '', f'{t}: {d}'))
    out.insert(0, check(len(shown) == 18 and sorted(without) == sorted(K2A_21[8][5]),
                        '18 runs showed it; the three without are 2f\'s', f'shown {len(shown)}, without {without}'))
    return all_of(*out)


@claim('2.1-only-entry', '2.1, after the table', 'every "No, overwrite" run read back as OLD with the phone\'s entry and '
       'nothing else; every "Yes, merge" run as NEW with the phone\'s entry and nothing else')
def _(x):
    out = [file_is(x, 'k2a', t, 'OLD', 'overwrite', entry_of(t)) for t in OVERWRITE_ANSWERED]
    out += [file_is(x, 'k2a', t, 'NEW-diff', 'merge', entry_of(t)) for t in K2A_21[1][5]]
    out.append(check(len(OVERWRITE_ANSWERED) == 18, '18 "No, overwrite" runs and 3 "Yes, merge" runs'))
    return all_of(*out)


@claim('2.1-storages', '2.1, the first paragraph', 'the list of storage types offers no local file: System file '
       'picker, Dropbox, Google Drive, OneDrive, SFTP, FTP, WebDAV, ownCloud, Nextcloud, Samba, pCloud, MEGA')
def _(x):
    ls = read(os.path.join(x.root, 'logs', 'explore', 'k2a-storages.log'))
    names = [m.group(1) for m in (re.search(r"Button .*text='([^']+)'", y) for y in ls) if m]
    want = ['System file picker', 'Dropbox', 'Google Drive', 'OneDrive', 'SFTP', 'FTP', 'WebDav', 'OwnCloud',
            'Nextcloud', 'Samba', 'PCloud', 'MEGA']
    missing = [w for w in want if not any(n.lower().startswith(w.lower()) or w.lower() in n.lower() for n in names)]
    local = [n for n in names if re.search(r'local|internal|device', n, re.IGNORECASE)]
    return check(not missing and not local, f'{len(names)} buttons: ' + ', '.join(names),
                 f'missing {missing}, local {local}')


# ------------------------------------------------------------------ 2.2 to 2.4

@claim('2.2-3a', '2.2, case 3a', 'open and unlocked, as 2.1: the dialog at Save, the file by the answer')
def _(x):
    out = []
    for c in K2A_21:
        if c[4] in ('overwrite', 'merge', 'cancel'):
            for t in c[5]:
                out.append(dialog_at_save(x.log('k2a', t), t))
                out.append(verdict_is(x, 'k2a', t, 'LOST' if c[4] == 'overwrite' else 'KEPT'))
    return all_of(*out)


def listing(lg, i):
    """The lines a `list` step at line i printed, up to the next timed line."""
    out = []
    for y in lg.lines[i + 1:]:
        if y.startswith('['):
            break
        out.append(y)
    return out


@claim('2.2-3b-runs', '2.2, case 3b, counted runs', '1')
def _(x):
    return counted(x, 'k2a', K2A_OTHER['3b'])


@claim('2.2-3b-sequence', '2.2, case 3b, sequence', 'replacement while open; the lock; on the lock screen Close '
       'database pressed; the program started again; the password screen for the same file; unlocked; entry added '
       'and saved')
def _(x):
    t = K2A_OTHER['3b'][0]
    lg = x.log('k2a', t)
    rp = lg.replace()
    lock = lg.step(r'tap menu_lock$')
    close = lg.step(r'tap QuickUnlock_buttonLock$', lock)
    start = lg.step(r'sh monkey ', close)
    shown = listing(lg, lg.step(r'list$', start))
    unlock = lg.step(r'tap pass_ok$', start)
    return all_of(check(rp and 0 <= rp['at'] < lock < close < start, 'replacement, lock, Close database, started again'),
                  check(any(re.search(rf"id=filename\s+text='content://k2a-{re.escape(t)}\.kdbx'", y) for y in shown) and
                        any('id=password_edit' in y for y in shown), f'the password screen for k2a-{t}.kdbx',
                        'the listing after the start: ' + ' | '.join(shown[:8])),
                  check(start < unlock < lg.step(r'waitfor fabAddNew', unlock) < lg.step(r'tap menu_save$', unlock),
                        'unlocked, the entry saved'))


LOCK_SCREEN = [('collapsing_toolbar', 'desc', 'QuickUnlock'), ('filename_label', 'text', 'Storage probe (invented)'),
               ('quick_unlock_blocked_title', 'text', 'Password-based QuickUnlock not available'),
               ('alert_message', 'text', ('QuickUnlock using a part of your password is blocked because screen lock '
                                          'is not activated on your device. This behavior is to protect you in case '
                                          'somebody watched you entering your QuickUnlock key.')),
               ('QuickUnlock_buttonEnableLock', 'text', 'Enable screen lock'),
               ('QuickUnlock_buttonLock', 'text', 'Close database'), ('QuickUnlock_button', 'text', 'QuickUnlock!')]


@claim('2.2-3b-lock-screen', '2.2, case 3b, the lock screen', 'listed before Close database is pressed: the '
       'QuickUnlock screen, the database named "Storage probe (invented)", "Password-based QuickUnlock not available", '
       '"QuickUnlock using a part of your password is blocked because screen lock is not activated on your device. '
       'This behavior is to protect you in case somebody watched you entering your QuickUnlock key.", the buttons '
       'Enable screen lock, Close database and QuickUnlock!, and no field for the password\'s characters')
def _(x):
    lg = x.log('k2a', K2A_OTHER['3b'][0])
    lock = lg.step(r'tap menu_lock$')
    at = lg.step(r'list$', lock)
    close = lg.step(r'tap QuickUnlock_buttonLock$', lock)
    if not 0 <= lock < at < close:
        return False, f'no listing between the lock ({lock}) and Close database ({close})'
    nodes = {}
    for y in listing(lg, at):
        m = re.search(r"id=(\S*)\s+text='(.*)' desc='(.*)'$", y)
        if m and m.group(1):
            nodes.setdefault(m.group(1), (m.group(2), m.group(3)))
    out = [check(rid in nodes and nodes[rid][0 if kind == 'text' else 1] == want, f'{rid} {want[:40]}',
                 f'{rid}: {nodes.get(rid)}') for rid, kind, want in LOCK_SCREEN]
    edits = [y for y in listing(lg, at) if y.lstrip().startswith('EditText')]
    out.append(check(not edits, f'{len(nodes)} nodes, no field', f'a field: {edits[:1]}'))
    return all_of(*out)


@claim('2.2-quickunlock-default', '2.2 and 2.6', '"Enable QuickUnlock" checked on the password screen, in every '
       'listing of it (the reopens of 3b, 3c and 6b)')
def _(x):
    out = []
    for t in K2A_OTHER['3b'] + K2A_OTHER['3c'] + K2A_OTHER['6b']:
        lg = x.log('k2a', t)
        # A listing's line, or the same line in the screen a wait logs when what it waits for is not there.
        boxes = [re.match(r"^(?:\[\S+\])?\s*CheckBox\s+(\w+)\s", y) for y in lg.lines if "id=enable_quickunlock " in y]
        out.append(check(boxes and all(b and 'k' in b.group(1) for b in boxes), f'{t}: {len(boxes)} listings, checked',
                         f'{t}: {[b and b.group(1) for b in boxes]}'))
    return all_of(*out)


def kept_after_reopen(x, tags):
    out = []
    for t in tags:
        lg = x.log('k2a', t)
        k = lg.kpg_entries() or []
        out.append(check('KPG revocation' in k, f'{t}: KPG listed KPG revocation', f'{t}: KPG listed {k}'))
        out.append(no_merge_dialog(lg, t))
    return all_of(*out)


@claim('2.2-3b-showed', '2.2, case 3b, what the program showed', 'after unlocking, KPG listed KPG revocation; no dialog at Save')
def _(x):
    return kept_after_reopen(x, K2A_OTHER['3b'])


@claim('2.2-3b-file', '2.2, case 3b, the file afterwards', "NEW with the phone's entry")
def _(x):
    t = K2A_OTHER['3b'][0]
    return file_is(x, 'k2a', t, 'NEW-diff', 'merge', entry_of(t))


@claim('2.2-3b-new', "2.2, case 3b, NEW's changes", 'kept')
def _(x):
    return verdict_is(x, 'k2a', K2A_OTHER['3b'][0], 'KEPT')


@claim('2.2-3c-runs', '2.2, case 3c, counted runs', '3')
def _(x):
    return counted(x, 'k2a', K2A_OTHER['3c'])


@claim('2.2-3c-sequence', '2.2, case 3c, sequence', 'open; lock; Close database; replacement while closed; '
       'started again, unlocked, entry added and saved')
def _(x):
    out = []
    for t in K2A_OTHER['3c']:
        lg = x.log('k2a', t)
        lock = lg.step(r'tap menu_lock$')
        close = lg.step(r'tap QuickUnlock_buttonLock$', lock)
        rp = lg.replace()
        out.append(check(0 <= lock < close < rp['at'] < lg.step(r'waitfor password_edit', rp['at']) <
                         lg.step(r'tap menu_save$'), f'{t}: lock, close, replace, unlock, save'))
    return all_of(*out)


@claim('2.2-3c-showed', '2.2, case 3c, what the program showed', 'KPG listed KPG revocation; no dialog at Save')
def _(x):
    return kept_after_reopen(x, K2A_OTHER['3c'])


@claim('2.2-3c-file', '2.2, case 3c, the file afterwards', "NEW with the phone's entry")
def _(x):
    return all_of(*[file_is(x, 'k2a', t, 'NEW-diff', 'merge', entry_of(t)) for t in K2A_OTHER['3c']])


@claim('2.2-3c-new', "2.2, case 3c, NEW's changes", 'kept, in every run')
def _(x):
    return all_of(*[verdict_is(x, 'k2a', t, 'KEPT') for t in K2A_OTHER['3c']])


@claim('2.3-5-runs', '2.3, case 5, counted runs', '2')
def _(x):
    return counted(x, 'k2a', K2A_OTHER['5'])


@claim('2.3-5-sequence', '2.3, case 5, sequence', 'open; replacement; G, E1 opened, back, back, KPG listed, back; '
       'lock; Close database')
def _(x):
    out = []
    for t in K2A_OTHER['5']:
        lg = x.log('k2a', t)
        r = lg.replace()['at']
        idx = [lg.step(rx, r) for rx in (r'tap \^G\$', r'tap \^E1\$', r'key BACK', r'tap \^KPG\$', r'tap menu_lock$',
                                         r'tap QuickUnlock_buttonLock$')]
        out.append(check(all(i > r for i in idx) and idx == sorted(idx) and lg.step(r'tap menu_save$') < 0,
                         f'{t}: in that order, nothing saved by the case', f'{t}: {idx}'))
    return all_of(*out)


@claim('2.3-5-file', '2.3, case 5, the file afterwards', "NEW-diff byte for byte, with the replacement's own time")
def _(x):
    out = []
    for t in K2A_OTHER['5']:
        lg, v = x.log('k2a', t), x.verdict('k2a', t)
        p, rp = lg.pulled(), lg.replace()
        out.append(check(v['same'] == 'NEW-diff' and p['sha'] == rp['sha'] and p['mtime'] == rp['mtime'],
                         f"{t}: =NEW-diff, mtime {p['mtime']}", f"{t}: {p} {rp['mtime']}"))
    return all_of(*out)


@claim('2.4-4-runs', '2.4, case 4, counted runs', '1')
def _(x):
    return counted(x, 'k2a', K2A_OTHER['4'])


@claim('2.4-4-showed', '2.4, case 4, what the program showed', "no dialog; NEW's counts (KPG 5 entries, G 8); the "
       'file not written by it (the bytes and time of the replacement); then no dialog at Save')
def _(x):
    t = K2A_OTHER['4'][0]
    lg = x.log('k2a', t)
    s = lg.step(r'tap \^Synchronize\.database')
    g = lg.groups(s)
    d, rp = lg.devstat('after-sync'), lg.replace()
    return all_of(check(s > rp['at'], 'Synchronize database... after the replacement'),
                  check(g.get('KPG') == 5 and g.get('G') == 8, 'KPG 5 entries, G 8', f'counts {g}'),
                  check(d and d['sha'] == rp['sha'] and d['mtime'] == rp['mtime'],
                        'after it the file is the replacement\'s bytes and time', f'after-sync {d}'),
                  no_merge_dialog(lg, t))


@claim('2.4-4-file', '2.4, case 4, the file afterwards', "NEW with the phone's entry")
def _(x):
    t = K2A_OTHER['4'][0]
    return file_is(x, 'k2a', t, 'NEW-diff', 'merge', entry_of(t))


@claim('2.4-4-new', "2.4, case 4, NEW's changes", 'kept')
def _(x):
    return verdict_is(x, 'k2a', K2A_OTHER['4'][0], 'KEPT')


# ------------------------------------------------------------------ 2.5 Check for modifications off

def turned_off(lg, t):
    return check(lg.check_states() == ['true', 'false'], f'{t}: checkbox true, then false',
                 f'{t}: {lg.check_states()}')


for _case, _tags, _seq in (('6a', K2A_OTHER['6a'], 'the setting pressed; back; replacement; entry saved; "No, overwrite"'),
                           ('6b', K2A_OTHER['6b'], 'as 6a, with lock, Close database, start, unlock before the replacement')):
    def _make(case, tags, seq):
        @claim(f'2.5-{case}-runs', f'2.5, case {case}, counted runs', '1')
        def _(x):
            return counted(x, 'k2a', tags)

        @claim(f'2.5-{case}-sequence', f'2.5, case {case}, sequence', seq)
        def _(x):
            t = tags[0]
            lg = x.log('k2a', t)
            press = lg.step(r'tapb ')
            rp = lg.replace()
            out = [turned_off(lg, t), check(0 <= press < rp['at'] < lg.step(r'tap menu_save$'), 'press, replace, save')]
            if case == '6b':
                lock = lg.step(r'tap menu_lock$', press)
                out.append(check(press < lock < lg.step(r'waitfor password_edit', lock) < rp['at'],
                                 'lock, close, unlock between the press and the replacement'))
            return all_of(*out)

        @claim(f'2.5-{case}-pref', f'2.5, case {case}, stored preference',
               'CheckForFileChangesOnSave false' + (', before and after the reopen' if case == '6b' else ''))
        def _(x):
            lg = x.log('k2a', tags[0])
            labels = ['after-tap'] + (['after-reopen'] if case == '6b' else [])
            return all_of(*[check((lg.prefs(lb) or {}).get('CheckForFileChangesOnSave') == 'false', f'{lb}: false',
                                  f'{lb}: {lg.prefs(lb)}') for lb in labels])

        @claim(f'2.5-{case}-showed', f'2.5, case {case}, what the program showed', 'the dialog all the same')
        def _(x):
            return dialog_at_save(x.log('k2a', tags[0]), tags[0])

        @claim(f'2.5-{case}-file', f'2.5, case {case}, the file afterwards', "OLD with the phone's entry")
        def _(x):
            return file_is(x, 'k2a', tags[0], 'OLD', 'overwrite', entry_of(tags[0]))

        @claim(f'2.5-{case}-new', f"2.5, case {case}, NEW's changes", 'lost (by the answer)')
        def _(x):
            return verdict_is(x, 'k2a', tags[0], 'LOST')
    _make(_case, _tags, _seq)


@claim('2.5-four-false', '2.5, after the table', 'the two attempts that turn the setting off stored false and showed '
       'the dialog, the file left as NEW-diff: four cases that stored it false, all four asked')
def _(x):
    out = []
    for n in NOT_COUNTED['off']:
        lg = x.nc_log(n)
        out.append(check((lg.prefs('after-tap') or {}).get('CheckForFileChangesOnSave') == 'false' and lg.merge_dialogs()
                         and x.verdicts_nc[n]['same'] == 'NEW-diff', f'{n}: false, the dialog, NEW-diff'))
    for t in K2A_OTHER['6a'] + K2A_OTHER['6b']:
        lg = x.log('k2a', t)
        out.append(check((lg.prefs('after-tap') or {}).get('CheckForFileChangesOnSave') == 'false' and lg.merge_dialogs(),
                         f'{t}: false, the dialog'))
    return all_of(*out)


@claim('2.5-side-effect', '2.5, the second paragraph', 'in all six cases that showed the screen (6a, 6b, the four '
       'attempts): nothing stored before it; UseOfflineCache, SyncOfflineCacheInBackground_key, '
       'CheckForFileChangesOnSave, UseFileTransactions true and AlwaysMergeOnConflict false once shown, with nothing '
       'pressed; the dialog in all six')
def _(x):
    want = {'UseOfflineCache': 'true', 'SyncOfflineCacheInBackground_key': 'true', 'CheckForFileChangesOnSave': 'true',
            'UseFileTransactions': 'true', 'AlwaysMergeOnConflict': 'false'}
    logs = [x.log('k2a', t) for t in K2A_OTHER['6a'] + K2A_OTHER['6b']] + \
           [x.nc_log(n) for n in NOT_COUNTED['shown'] + NOT_COUNTED['off']]
    out = []
    for lg in logs:
        n = os.path.basename(lg.path)
        out.append(check(lg.prefs('before-settings') == {} and lg.prefs('on-file-handling-screen') == want and
                         lg.find(r'on-file-handling-screen') < lg.step(r'checkstate ') and lg.merge_dialogs(),
                         '', f"{n}: before {lg.prefs('before-settings')}, on the screen "
                             f"{lg.prefs('on-file-handling-screen')}"))
    out.append(check(len(logs) == 6, 'six cases, all alike'))
    return all_of(*out)


# ------------------------------------------------------------------ 2.6 QuickUnlock

@claim('2.6-pin', '2.6, the first paragraph', 'the state none-pin prepared with the screen lock PIN set, none '
       'without it; the QuickUnlock runs start from none-pin, every other Keepass2Android case from none')
def _(x):
    s = x.session()

    def pin_of(state):
        i = next((n for n, y in enumerate(s) if re.match(rf'^PART prep {state} ', y)), -1)
        got = next((y for y in s[i + 1:] if y.startswith('screen lock PIN set: ')), '') if i >= 0 else ''
        return got.rsplit(' ', 1)[-1]
    states = {t: re.search(r' state=(\S+)', x.log('k2a', t).lines[0]).group(1) for t in K2A_COUNTED}
    others = len(states) - len(K2A_OTHER['3d'])
    return all_of(check(pin_of('none-pin') == 'True' and pin_of('none') == 'False',
                        f"none-pin: PIN set {pin_of('none-pin')}; none: PIN set {pin_of('none')}"),
                  check(sorted(t for t, v in states.items() if v == 'none-pin') == sorted(K2A_OTHER['3d']) and
                        set(states.values()) == {'none', 'none-pin'}, f'3d from none-pin, the other {others} from none',
                        f'states {states}'))


@claim('2.6-3d-runs', '2.6, case 3d, counted runs', '2')
def _(x):
    return counted(x, 'k2a', K2A_OTHER['3d'])


@claim('2.6-3d-sequence', '2.6, case 3d, sequence', 'the lock; the QuickUnlock screen ("Enter last 3 characters of your '
       'password:", QuickUnlock!, Close database); replacement while locked; the last three characters, QuickUnlock!')
def _(x):
    out = []
    for t in K2A_OTHER['3d']:
        lg = x.log('k2a', t)
        lock = lg.step(r'tap menu_lock$')
        q = lg.step(r'tap QuickUnlock_button\$?$', lock)
        screen = lg.lines[lock:lg.replace()['at']]
        out.append(check(any("text='Enter last 3 characters of your password:'" in y for y in screen) and
                         any("text='QuickUnlock!'" in y for y in screen) and any("text='Close database'" in y for y in screen)
                         and lock < lg.replace()['at'] < lg.step(r'typepw QuickUnlock_password ile$') < q,
                         f'{t}: the screen, the replacement while locked, three characters, QuickUnlock!'))
    return all_of(*out)


@claim('2.6-3d-showed', '2.6, case 3d, what the program showed', "the home screen after QuickUnlock!, the launcher; "
       "OLD's counts (KPG 4 entries, G 9); KPG without KPG revocation; the dialog at Save")
def _(x):
    out = []
    for t in K2A_OTHER['3d']:
        lg = x.log('k2a', t)
        q = lg.step(r'tap QuickUnlock_button')
        back = lg.step(r'sh monkey ', q)
        g = lg.groups(back)
        k = lg.kpg_entries() or []
        out.append(check(q < lg.find(r'id=launcher', q) < back and g.get('KPG') == 4 and g.get('G') == 9 and
                         'KPG revocation' not in k and k, f'{t}: launcher, KPG 4, G 9, KPG: ' + ', '.join(k),
                         f'{t}: {g} {k}'))
        out.append(dialog_at_save(lg, t))
    return all_of(*out)


@claim('2.6-3d-file', '2.6, case 3d, the file afterwards', "OLD with the phone's entry")
def _(x):
    return all_of(*[file_is(x, 'k2a', t, 'OLD', 'overwrite', entry_of(t)) for t in K2A_OTHER['3d']])


@claim('2.6-3d-new', "2.6, case 3d, NEW's changes", 'lost (by the answer)')
def _(x):
    return all_of(*[verdict_is(x, 'k2a', t, 'LOST') for t in K2A_OTHER['3d']])


# ------------------------------------------------------------------ 3 KeePassDroid

KPD_ALLOWED = r'|^(E \S+ CD |G \S+ CD |M settingsChanged )'


def kpd_custom_data_gone(x, t):
    r, lg = x.run('kpd', t), x.log('kpd', t)
    s = next((y for y in r.lines if y.startswith('M settingsChanged ')), '').split()[-1]
    end = re.search(r'rc=\d+ (\S+)Z', lg.rc()).group(1)[:19]
    return all_of(check(not r.has(r'^(E \S+|G \S+) CD '), f'{t}: no entry or group custom data'),
                  check(s[:19] > end, f'{t}: SettingsChanged {s}, after the case ended {end}'))


@claim('3-1-replacement', '3, case 1, replacement', 'NEW-diff, later, on screen')
def _(x):
    return all_of(*[replaced(x, 'kpd', t, 'NEW-diff', 'later', 'fg') for t in KPD['1']])


@claim('3-1-runs', '3, case 1, counted runs', '3')
def _(x):
    return counted(x, 'kpd', KPD['1'])


@claim('3-1-showed', '3, case 1, what the program showed', 'nothing: no dialog at the replacement, none at SAVE; '
       'the new entry listed at the root')
def _(x):
    out = []
    for t in KPD['1']:
        lg = x.log('kpd', t)
        last = lg.all(r'flow:\d+ list$')[-1]
        out.append(check(not lg.any_dialog_titles() and any(f"text='{entry_of(t)}'" in y for y in lg.lines[last:]),
                         f'{t}: no dialog, the entry listed'))
    return all_of(*out)


@claim('3-1-file', '3, case 1, the file afterwards', "OLD with the phone's entry; entry and group custom data "
       'deleted and SettingsChanged the moment of reading')
def _(x):
    out = []
    for t in KPD['1']:
        out.append(file_is(x, 'kpd', t, 'OLD', 'overwrite', entry_of(t), KPD_ALLOWED))
        out.append(kpd_custom_data_gone(x, t))
    return all_of(*out)


@claim('3-1-new', "3, case 1, NEW's changes", 'lost, all three, in all three runs')
def _(x):
    return all_of(*[verdict_is(x, 'kpd', t, 'LOST') for t in KPD['1']])


@claim('3-3b-runs', '3, case 3b, counted runs', '1')
def _(x):
    return counted(x, 'kpd', KPD['3b'])


@claim('3-3b-sequence', '3, case 3b, replacement', 'NEW-diff, later, while open; then Lock Database; unlocked again')
def _(x):
    t = KPD['3b'][0]
    lg = x.log('kpd', t)
    rp = lg.replace()
    lock = lg.step(r'tap Lock\.Database$')
    return all_of(replaced(x, 'kpd', t, 'NEW-diff', 'later', 'fg'),
                  check(rp['at'] < lock < lg.step(r'typepwck? ', lock), 'replacement, Lock Database, the password'))


@claim('3-3b-showed', '3, case 3b, what the program showed', 'the lock left the password screen for the same file; '
       'KPG listed KPG revocation; nothing at SAVE')
def _(x):
    t = KPD['3b'][0]
    lg = x.log('kpd', t)
    lock = lg.step(r'tap Lock\.Database$')
    nxt = lg.lines[lock:lg.step(r'list$', lock) + 40]
    k = lg.kpg_entries() or []
    return all_of(check(any('password' in y.lower() for y in nxt) and any(entry_of(t)[6:] in y or f'kpd-{t}' in y
                                                                           for y in nxt),
                        f'the password screen for kpd-{t}.kdbx', 'after the lock: ' + ' | '.join(nxt[:6])),
                  check('KPG revocation' in k, 'KPG listed KPG revocation', f'KPG listed {k}'),
                  check(not lg.any_dialog_titles(), 'no dialog'))


@claim('3-3b-file', '3, case 3b, the file afterwards', "NEW with the phone's entry, custom data deleted as above")
def _(x):
    t = KPD['3b'][0]
    return all_of(file_is(x, 'kpd', t, 'NEW-diff', 'merge', entry_of(t), KPD_ALLOWED), kpd_custom_data_gone(x, t))


@claim('3-3b-new', "3, case 3b, NEW's changes", 'kept')
def _(x):
    return verdict_is(x, 'kpd', KPD['3b'][0], 'KEPT')


# ------------------------------------------------------------------ 5 what the operator can rely on

@claim('5-k2a', '5, Keepass2Android', '18 runs of 18 with "No, overwrite" lost NEW\'s changes and no other '
       'sequence lost anything: 3 of 3 merges, 2 of 2 looks, 4 of 4 Close database, 1 of 1 Synchronize')
def _(x):
    k = {t: v for t, v in x.verdicts.items() if v['name'].startswith('k2a-')}
    lost = sorted(t for t, v in k.items() if v['new'] == 'LOST')
    want_lost = sorted(OVERWRITE_ANSWERED + K2A_21[8][5])
    return all_of(check(lost == want_lost, f'{len(lost)} lost: the 18 "No, overwrite" runs and the 3 of 2f, which had '
                        'nothing to lose', f'lost: {lost}'),
                  check(all(k[t]['new'] == 'KEPT' for t in K2A_21[1][5] + K2A_OTHER['5'] + K2A_OTHER['3b'] +
                            K2A_OTHER['3c'] + K2A_OTHER['4']), '3 + 2 + 4 + 1 kept'))


@claim('5-kpd', '5, KeePassDroid', 'saved over the changed file without any question, 3 of 3; unlocking after its '
       'own lock read the file afresh, 1 run')
def _(x):
    return all_of(*[verdict_is(x, 'kpd', t, 'LOST') for t in KPD['1']] + [verdict_is(x, 'kpd', KPD['3b'][0], 'KEPT')])


def main(argv):
    root = GROUND
    if '--root' in argv:
        root = os.path.abspath(argv[argv.index('--root') + 1])
    x = Ctx(root)
    known = expected.known('overwrite', [c[0] for c in CLAIMS])
    bad = []
    for cid, where, text, fn in CLAIMS:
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
        print(f'== UNEXPECTED: {sorted(unexpected)}; listed in scripts\\expect\\overwrite.txt but held: '
              f'{sorted(missing)}')
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
