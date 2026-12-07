"""Holds every table of `papers\\ground\\measured-k2a-background.md` to its record, on the branch.

The emulator runs cannot be repeated here, so what is checked is what they left under
`recorded\\k2a-background\\`: the dumps of the two given copies, of the server's file and the cache
at each named point of a run, of the desktop's turns, of the phone's copy before a synchronize, of
the run's own SNEW and of KeePass's own Synchronize, the diffs beside them, the verdict lines, the
step logs with their watch, notification, device, preference and dialog lines, the batch summaries,
the servers' logs and the emulator's log. Each claim below is one cell of a table, or one number of
the prose around it, named by its section and case; the check states it over the lines that decide
it, prints `holds` or `DOES NOT HOLD` with those lines, and exits 0 when exactly the claims listed
in `KNOWN` do not hold.

Every item of the synchronize pair is read off a dump the way `sverdict.sh` reads it: an entry is
there when its `parent` line is, a password is the current `S Password` line, and "in history" is
an `H<time> S Password` line holding the other side's value. Four readings are this checker's, not
the paper's, and are applied everywhere:

- a time is the difference of two time stamps of the step log, rounded to the whole second as the
  paper writes its times: from the event's own line (a press by its `tapped` line, the thaw by the
  line `server thawed` that `server.sh` prints) to the first `watch` line that shows the change.
  `watch.sh` polls every 2 s and logs a line only when something changed, so the change happened
  between that line and the line before it; "within N s" holds when the line showing it is at most
  N s after the event, and the record places a change no closer than its poll;
- "a merge" is a server's file that holds every item of the desktop's (KG3, `KPG.NewKey`, DZ, X1
  deleted with its record, P1, and Q1, Q2 and Q3 as the case gives them) and P2 the phone's;
- "the phone's copy" is a file that holds P2 `p2-old-phone` and none of the desktop's items, current
  or in history;
- "about N s" holds within a fifth of N.

    uv run --no-project python -I -X utf8 spikes\\storage\\android\\checks\\k2a_background.py [-v] [--root <dir>]
"""
# cspell:ignore amcoff amcon deskstep sverdict sverdicts baseversion OfflineCache nexuslauncher
# cspell:ignore wakefulness sftpkpg norec rclone hostkey cancelsync noredact logcat notif notifs
# cspell:ignore nrec pids
import os
import re
import sys
from collections import Counter
from datetime import datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
RECORDED = os.path.join(HERE, '..', 'recorded', 'k2a-background')

# Claims the record does not bear out, by identifier, each with the reason.
KNOWN = {
    # The installed package's hash and version code: no carried file holds them (RUN.md 16.3).
    '1-installed',
    # Neither emulator log, wiped or not, records whether the data was wiped.
    '1-no-wipe',
    # The crash's device log, `logs\sync\bg-d-amcon-r1.logcat.txt`, was not carried, and the run
    # went through `run-sy.sh`, which keeps none: the record shows the process gone, not its text.
    '2-d-on-crash-log',
    # The kill came 11 s after the save closed the editor, from the group list, after BACK, BACK.
    '2-c-off-kill',
    # The first watch line showing the merge is 4.7 s after the press on Unlock, the line before it
    # 2.4 s after still SNEW-fixed: 5 s by the record, which the table's own cell states.
    '2-c-on-within-4',
}

MERGE_TITLE = 'Merge changes?'
MERGE_TEXT = ('The database file was modified externally. Do you want to load and merge the changes before '
              'saving? Select No if you want to overwrite the external changes.')
MERGE_BUTTONS = {'button3': 'Cancel', 'button2': 'No, overwrite', 'button1': 'Yes, merge'}
SYNCING = 'Synchronizing cached database…'
LOADING = 'Loading source file…'
WAITING = 'User interaction required. Please open the app.'
PHONE = {'P2': 'p2-old-phone', 'Q1': 'q1-old-phone', 'Q2': 'q2-old-phone', 'Q3': 'q3-old-phone'}
DESK = {'P1': 'p1-desktop', 'Q1': 'q1-desktop', 'Q2': 'q2-desktop', 'Q3': 'q3-desktop'}
B_PREFS = {'UseOfflineCache': 'true', 'SyncOfflineCacheInBackground_key': 'true', 'CheckForFileChangesOnSave': 'true',
           'UseFileTransactions': 'true', 'AlwaysMergeOnConflict': 'false'}
ON_PREFS = dict(B_PREFS, AlwaysMergeOnConflict='true')
HOST_KEY = ("The authenticity of host '[10.0.2.2]:2022' can't be established.\\nECDSA key fingerprint is "
            'SHA256:<fingerprint>.\\nAre you sure you want to continue connecting?')
KNOWN_HOSTS = ('/data/user/0/keepass2android.keepass2android/files/known_hosts does not exist.\\nAre you sure you '
               'want to create it?')

# The runs, as the batch summaries and each log's first line name them.
OFF = {'a': ['bg-a-amcoff-r1'], 'b': ['bg-b-amcoff-r1'], 'c': ['bg-c-amcoff-r1'], 'd': ['bg-d-amcoff-r1']}
ON = {'a': ['bg-a-amcon-r1'], 'b': ['bg-b-amcon-r1', 'bg-b-amcon-r2'], 'c': ['bg-c-amcon-r1'],
      'd': ['bg-d-amcon-r1', 'bg-d-amcon-r2', 'bg-d-amcon-r3']}
CRASHED = 'bg-d-amcon-r1'
ALL_OFF = [t for s in 'abcd' for t in OFF[s]]
ALL_ON = [t for s in 'abcd' for t in ON[s]]
SECTION2 = ALL_OFF + ALL_ON
CANCEL = {'A': 'cancel-A-r1', 'B': 'cancel-B-r1'}
ADV = 'adv-r1'
SFTP = {'2': 'sftp-s2-r1', '4': 'sftp-s4-merge-r1'}
COUNTED = [*SECTION2, CANCEL['A'], CANCEL['B'], ADV, SFTP['2'], SFTP['4']]
NOT_COUNTED = ['sftp-s2-r1-hostkey', 'sftp-s4-merge-r1-hostkey']
STATE_FLOW = {'a': 'k2a-bg-a.flow', 'b': 'k2a-bg-b.flow', 'c': 'k2a-bg-c.flow', 'd': 'k2a-bg-d.flow'}
OFF_POINTS = ['unattended', 'question-left', 'after-return', '']
ON_POINTS = ['unattended', 'after-return', 'second-save', '']


def read(path):
    with open(path, encoding='utf-8') as fh:
        return [x.rstrip('\r\n') for x in fh]


def when(text):
    return datetime.fromisoformat(text)


def whole(seconds):
    return int(seconds + 0.5)


def after(a, b):
    """Seconds from a to b, both datetimes."""
    return (b - a).total_seconds()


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

    def pw(self, alias):
        cur = [re.search(r'"(.*)"$', y).group(1) for y in self.get(rf'^E {alias} S Password ')]
        hist = [re.search(r'"(.*)"$', y).group(1) for y in self.get(rf'^E {alias} H\S+ S Password ')]
        return (cur[0] if cur else None), hist

    def modified(self, alias):
        got = self.get(rf'^E {alias} t\.modified ')
        return got[0].split()[-1] if got else None


def item(d, name):
    """Whether a dump holds one of the desktop's additions, or the phone's new entry."""
    if name == 'KG3':
        return d.has(r'^E KG3 parent KG ')
    if name == 'NewKey':
        return d.has(r'^M CD KPG\.NewKey ')
    if name == 'DZ':
        return d.has(r'^D DZ ')
    if name == 'X1':
        return not d.has(r'^E X1 parent ') and d.has(r'^D X1 ')
    if name == 'NP':
        return d.has(r'S Title p=. "phone-new')
    raise KeyError(name)


def fields(d):
    """What the verdict line reads off a dump, item by item."""
    out = {n: item(d, n) for n in ('KG3', 'NewKey', 'DZ', 'X1', 'NP')}
    for alias in ('P1', 'P2', 'Q1', 'Q2', 'Q3'):
        out[alias] = d.pw(alias)[0]
    return out


def verdict_of(d, base_sold, new, own_snew):
    """The line `sverdict.sh` prints for a dump, made again from the dump."""
    def has(rx, yes, no):
        return yes if d.has(rx) else no

    def pw(alias):
        cur = [re.search(r'"(.*)"$', y).group(1) for y in d.get(rf'^E {alias} S Password p=. ')]
        c = cur[0] if cur and cur[0] else ('(empty)' if d.has(rf'^E {alias} parent') else '(no entry)')
        hist = sorted({re.search(r'"(.*)"$', y).group(1) for y in d.get(rf'^E {alias} H\S+ S Password p=. ')}
                      - {c})
        hist = [h for h in hist if not h.endswith('-old')]
        return f'{alias}={c}[h:{"+".join(hist)}]' if hist else f'{alias}={c}'
    kg = (f"KG1{has('^E KG1 parent', '', '-MISSING')} KG2{has('^E KG2 parent', '', '-MISSING')} "
          f"KG3:{has('^E KG3 parent', 'yes', 'NO')}")
    x1 = f"X1:{has('^E X1 parent', 'there', 'gone')}/{has('^D X1 ', 'rec', 'norec')}"
    same = ''
    for name, b in (('SOLD', base_sold), (os.path.basename(new.path)[:-len('.kdbx.dump.txt')], new)):
        if d.sha == b.sha:
            same = ' =' + name
    if own_snew is not None and d.sha == own_snew.sha:
        same = ' =SNEW'
    return (f"{kg} NewKey:{has('^M CD KPG.NewKey', 'yes', 'NO')} DZ:{has('^D DZ ', 'yes', 'NO')} {x1} | "
            f"{pw('P1')} {pw('P2')} {pw('Q1')} {pw('Q2')} {pw('Q3')} {pw('K')} | "
            f"NP:{'yes' if d.has(r'S Title p=. .phone-new') else 'NO'} | {d.sha[:12]}{same}")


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

    def time(self, i):
        m = re.match(r'^\[(\S+)\]', self.lines[i])
        return when(m.group(1))

    def rc(self):
        got = [x for x in self.lines if x.startswith('### flow rc=')]
        return got[-1] if got else ''

    def failed(self):
        return [x for x in self.lines if 'FAILED' in x]

    def header(self):
        return self.lines[0] if self.lines else ''

    def merge_dialogs(self):
        return self.all(r"\]\s+dialog alertTitle: 'Merge changes\?'$")

    def dialog_text(self, i):
        """Title, message and buttons logged with the dialog whose title is on line i."""
        out = {}
        for x in self.lines[i:i + 8]:
            m = re.search(r"\]\s+dialog (alertTitle|message|button\d): (?:'(.*)'|\"(.*)\")$", x)
            if m:
                out[m.group(1)] = m.group(2) if m.group(2) is not None else m.group(3)
        return out

    def is_merge_question(self, i):
        d = self.dialog_text(i)
        return d.get('message') == MERGE_TEXT and all(d.get(k) == v for k, v in MERGE_BUTTONS.items())

    def outcomes(self, spec):
        """The answers of every ifthen and ifnot on spec: True where it was there."""
        rx = re.compile(r"\]\s+'" + re.escape(spec) + r"' is (not )?there")
        return [(i, not m.group(1)) for i, m in ((i, rx.search(x)) for i, x in enumerate(self.lines)) if m]

    def tapped(self, label, start=0):
        i = self.find(r"\]\s+(maybe )?tapped \(\d+, \d+\) '" + re.escape(label) + "'$", start)
        return i

    def host_time(self, rx, start=0):
        """The time a host script printed on its own line, as `server thawed (pid) <time>`."""
        i = self.find(r'\| ' + rx + r' \(\d+\) (\S+Z)$', start)
        if i < 0:
            return None, -1
        return when(self.lines[i].rsplit(' ', 1)[1]), i

    def thaw(self):
        s = self.step(r'host sh \S+/server\.sh thaw$')
        return self.host_time('server thawed', s)

    def freeze(self):
        s = self.step(r'host sh \S+/server\.sh freeze$')
        return self.host_time('server frozen', s)

    def watch(self, label):
        out = []
        rx = re.compile(r'\| watch ' + re.escape(label) + r' (\S+Z): server (\w*) cache (\S*)/(\S*) notif \[(.*)\]$')
        for x in self.lines:
            m = rx.search(x)
            if m:
                notes = re.findall(r'android\.title=(?:String \((.*?)\)|null); android\.text=(?:String \((.*?)\)|null);',
                                   m.group(5))
                out.append({'t': when(m.group(1)), 'server': m.group(2), 'version': m.group(3).lower(),
                            'base': m.group(4).lower(), 'notifs': notes})
        return out

    def notif(self, label):
        """The program's notifications by notif.sh: each record's channel, flags, title, text, actions."""
        recs = {}
        for x in self.lines:
            m = re.search(r'\| notif ' + re.escape(label) + r' #(\d+): (.*)$', x)
            if not m:
                continue
            r = recs.setdefault(m.group(1), {'channel': None, 'head': '', 'title': None, 'text': None,
                                             'actions': False})
            body = m.group(2)
            c = re.search(r'Notification\(channel=(\S+) ', body)
            if c:
                r['channel'] = c.group(1)
                r['head'] = body
                r['actions'] = r['actions'] or ' actions=' in body
            t = re.search(r'android\.title=String \((.*)\)$', body)
            if t:
                r['title'] = t.group(1)
            t = re.search(r'android\.text=String \((.*)\)$', body)
            if t:
                r['text'] = t.group(1)
            if body.strip().startswith('actions={'):
                r['actions'] = True
        return list(recs.values())

    def device(self, label):
        i = self.find(r'\| device ' + re.escape(label) + ': ')
        if i < 0:
            return None
        m = re.search(r'mWakefulness=(\w+), pid (\d*), top (.*), service (.*)$', self.lines[i])
        act = re.search(r'(\w+)$', m.group(3))
        return {'wake': m.group(1), 'pid': m.group(2), 'activity': act.group(1) if act else '',
                'service': 'BackgroundSyncService' in m.group(4), 'at': i}

    def prefs(self, label):
        i = self.find(r'prefs ' + re.escape(label) + ':')
        if i < 0:
            return None
        return dict(re.findall(r'name="(\w+)" value="(\w+)"', self.lines[i]))

    def check_states(self):
        return [(m.group(1), m.group(2)) for m in (re.search(r"\]\s+'(\S+)' checked=(\w+)$", x) for x in self.lines) if m]

    def stat(self, label):
        """The server's file at a named point: its size, time and hash."""
        i = self.find(r'server \S+ at ' + re.escape(label) + ': ')
        if i < 0:
            return None
        m = re.search(r': (\d+) bytes, mtime (\S+ \S+ \S+) sha256 (\w+)', self.lines[i])
        return {'at': i, 'size': int(m.group(1)), 'mtime': m.group(2), 'sha': m.group(3)}

    def cache_stat(self, label):
        i = self.find(r'cache \S+ at ' + re.escape(label) + ': ')
        if i < 0:
            return None
        return re.search(r'sha256 (\w+)$', self.lines[i]).group(1)

    def versions(self, start=0, end=None):
        """The cache's version files as logged between two lines: [(version, base version)]."""
        out, cur = [], {}
        for x in self.lines[start:end]:
            m = re.search(r'cache file (\S+)\.cache\.(version|baseversion): (\w+)$', x)
            if m:
                cur[m.group(2)] = m.group(3).lower()
                if len(cur) == 2:
                    out.append((cur['version'], cur['baseversion']))
                    cur = {}
        return out

    def listed(self, start, end=None):
        return [m.group(1) for m in (re.search(r"text='([^']*)'", y) for y in self.lines[start:end]) if m]

    def group_label(self, start, group):
        """The `Group - N entries` a listing after line start gave for a group."""
        i = self.step(r'list$', start)
        name = None
        for x in self.lines[i + 1:]:
            if x.startswith('['):
                break
            m = re.search(r"id=group_text\s+text='([^']*)'", x)
            if m:
                name = m.group(1)
            m = re.search(r"id=group_label\s+text='Group - (\d+) entries'", x)
            if m and name == group:
                return int(m.group(1))
        return None

    def events(self, label):
        return [x.split(label + ': ', 1)[1] for x in self.lines if re.search(r'events ' + re.escape(label) + ': ', x)]


class Ctx:
    def __init__(self, root):
        self.root = root
        self.cache = {}
        self.verdicts = {}
        for x in read(os.path.join(root, 'logs', 'sverdicts.txt')):
            m = re.match(r'^(\S+)/(\S+): (.*)$', x)
            if m:
                self.verdicts[(m.group(1), m.group(2))] = m.group(3)
        self.verdicts_nc = {}
        # A fresh record holds no attempts not counted (RUN.md 18.12): their claims then do not hold.
        nc = os.path.join(root, 'logs', 'sverdicts-not-counted.txt')
        for x in read(nc) if os.path.exists(nc) else []:
            m = re.match(r'^(\S+)/(\S+): (.*)$', x)
            if m:
                self.verdicts_nc[(m.group(1), m.group(2))] = m.group(3)

    def dump(self, run, name):
        p = os.path.join(self.root, 'runs', run, name + '.kdbx.dump.txt')
        if p not in self.cache:
            self.cache[p] = Dump(p)
        return self.cache[p]

    def base(self, name):
        p = os.path.join(self.root, 'base', name + '.kdbx.dump.txt')
        if p not in self.cache:
            self.cache[p] = Dump(p)
        return self.cache[p]

    def log(self, run):
        p = os.path.join(self.root, 'logs', 'sync', run + '.log')
        if p not in self.cache:
            self.cache[p] = Log(p)
        return self.cache[p]

    def nc_log(self, name):
        return Log(os.path.join(self.root, 'logs', 'sync-not-counted', name + '.log'))

    def own_snew(self, run):
        p = os.path.join(self.root, 'runs', run, 'SNEW.kdbx.dump.txt')
        return self.dump(run, 'SNEW') if os.path.exists(p) else None

    def batches(self):
        out = []
        for f in sorted(os.listdir(os.path.join(self.root, 'logs'))):
            if not f.startswith('batch-sy-'):
                continue
            for x in read(os.path.join(self.root, 'logs', f)):
                m = re.match(r'^sync (\S+): ### flow rc=(\d+) \S+, (\d+) failures', x)
                if m:
                    out.append((f[len('batch-sy-'):-len('.txt')], m.group(1), int(m.group(2)), int(m.group(3))))
        return out

    def sold12(self):
        return self.base('SOLD').sha[:12]

    def snew12(self):
        return self.base('SNEW-fixed').sha[:12]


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


def each(tags, fn, summary):
    """fn(tag) -> (ok, note) for every run, then a summary note."""
    return all_of(*[fn(t) for t in tags], check(True, summary))


def merged(d, label, q1='desk', q2='desk', q3='desk', phone_new=False):
    """The desktop's additions there, P1 the desktop's, P2 the phone's, and Q1 to Q3 as given."""
    out = [check(all(item(d, n) for n in ('KG3', 'NewKey', 'DZ', 'X1')), f'{label}: KG3, NewKey, DZ, X1 deleted',
                 f"{label}: {[n for n in ('KG3', 'NewKey', 'DZ', 'X1') if not item(d, n)]} missing"),
           check(d.pw('P1')[0] == DESK['P1'] and d.pw('P2')[0] == PHONE['P2'], "P1 the desktop's, P2 the phone's",
                 f"{label}: P1 {d.pw('P1')[0]}, P2 {d.pw('P2')[0]}"),
           check(item(d, 'NP') == phone_new, f"phone-new {'there' if phone_new else 'not made'}",
                 f'{label}: phone-new {item(d, "NP")}')]
    for alias, want in (('Q1', q1), ('Q2', q2), ('Q3', q3)):
        cur, hist = d.pw(alias)
        if want == 'desk':
            ok = cur == DESK[alias]
        elif want == 'desk/hist':
            ok = cur == DESK[alias] and PHONE[alias] in hist
        elif want == 'phone/hist':
            ok = cur == PHONE[alias] and DESK[alias] in hist
        else:
            ok = cur == want[0] and want[1] in hist
        out.append(check(ok, f'{alias} {want}', f'{label}: {alias} current {cur}, history {hist}'))
    return all_of(*out)


def phone_copy(d, label):
    """P2 the phone's, and nothing of the desktop's, current or in history."""
    out = [check(d.pw('P2')[0] == PHONE['P2'], f'{label}: P2 p2-old-phone', f"{label}: P2 {d.pw('P2')[0]}"),
           check(not any(item(d, n) for n in ('KG3', 'NewKey', 'DZ')) and d.has(r'^E X1 parent ') and
                 not d.has(r'^D X1 '), f'{label}: no KG3, NewKey, DZ; X1 there without a record',
                 f'{label}: a desktop addition is there')]
    for alias, v in DESK.items():
        cur, hist = d.pw(alias)
        out.append(check(cur != v and v not in hist, '', f'{label}: {alias} {v} in {cur} {hist}'))
    return all_of(*out)


def merged_at(watch, old):
    """The first watch line where the server and the cache are one file other than old."""
    for w in watch:
        if w['server'] and w['server'] != old and w['version'][:12] == w['server'] and w['base'][:12] == w['server']:
            return w
    return None


def first_with(watch, text):
    for w in watch:
        if any(t == SYNCING and x == text for t, x in w['notifs']):
            return w
    return None


def sync_texts(w):
    return [x for t, x in w['notifs'] if t == SYNCING]


# ------------------------------------------------------------------ 1 how the runs were made

@claim('1-installed', '1, the program', 'the installed package hashed before the first run, 5c446a4f...891d, the '
       'pinned value; version 1.15-r6 (code 254)')
def _(x):
    hits = []
    for top, _, files in os.walk(x.root):
        for f in files:
            if f.endswith(('.log', '.txt')):
                hits += [y for y in read(os.path.join(top, f)) if '5c446a4fff3ac3fe' in y or 'versionCode=254' in y]
    return check(bool(hits), f'{len(hits)} lines', 'no line of the record holds the installed file\'s hash or its '
                 'version code: the step logs name versionName only')


@claim('1-version', '1, the program', 'version 1.15-r6 in every step log, counted or not')
def _(x):
    logs = [x.log(t) for t in COUNTED] + [x.nc_log(n) for n in NOT_COUNTED]
    return each(logs, lambda lg: check('(versionName=1.15-r6)' in lg.header(), '', os.path.basename(lg.path)),
                f'{len(logs)} logs name versionName=1.15-r6')


@claim('1-booted', '1, the program', 'the emulator kpg30 booted in 54 s')
def _(x):
    logs = [f for f in os.listdir(os.path.join(x.root, 'logs')) if f.startswith('emu-kpg30-')]
    ls = read(os.path.join(x.root, 'logs', logs[0])) if len(logs) == 1 else []
    got = [int(m.group(1)) for m in (re.search(r'Boot completed in (\d+) ms', y) for y in ls) if m]
    return check(len(got) == 1 and whole(got[0] / 1000) == 54, f'Boot completed in {got} ms', f'boot {got}')


@claim('1-no-wipe', '1, the program', 'the emulator started without wiping')
def _(x):
    logs = [f for f in os.listdir(os.path.join(x.root, 'logs')) if f.startswith('emu-kpg30-')]
    ls = read(os.path.join(x.root, 'logs', logs[0])) if logs else []
    hits = [y for y in ls if re.search(r'wip(e|ing)|-wipe-data', y, re.IGNORECASE)]
    return check(bool(hits), ' | '.join(hits[:2]), 'the emulator\'s log has no line about wiping, in either sense')


@claim('1-hold', '1, holding the synchronization', 'every run of section 2 froze the server before the save and '
       'thawed it once the state was set; no hold lasted the program\'s 60 s read timeout')
def _(x):
    out, longest = [], 0.0
    for t in SECTION2:
        lg = x.log(t)
        fz, fi = lg.freeze()
        th, ti = lg.thaw()
        save = lg.step(r'tap menu_save$')
        state = lg.step(r'include ' + re.escape(STATE_FLOW[t[3]]) + '$')
        ok = fz is not None and th is not None and fi < save < state < ti
        out.append(check(ok and after(fz, th) < 60, '', f'{t}: freeze {fi}, save {save}, state {state}, thaw {ti}'))
        if ok:
            longest = max(longest, after(fz, th))
    out.append(check(True, f'{len(SECTION2)} runs, the longest hold {longest:.1f} s'))
    return all_of(*out)


@claim('1-watch', '1, watching', 'watch.sh logs every 2 s the server\'s file hash, the cache\'s version files and the '
       'notifications\' titles and texts, each change with its time')
def _(x):
    out, n = [], 0
    for t in COUNTED:
        lg = x.log(t)
        raw = [y for y in lg.lines if '| watch ' in y]
        labels = {re.search(r'\| watch (\S+) ', y).group(1) for y in raw}
        for label in labels:
            w = lg.watch(label)
            n += len(w)
            same = [i for i in range(1, len(w)) if {k: w[i][k] for k in ('server', 'version', 'base', 'notifs')} ==
                    {k: w[i - 1][k] for k in ('server', 'version', 'base', 'notifs')}]
            steps = [after(w[i - 1]['t'], w[i]['t']) for i in range(1, len(w))]
            out.append(check(len(w) == len([y for y in raw if f'| watch {label} ' in y]) and not same and
                             all(s >= 2 for s in steps), '', f'{t} {label}: {len(w)} lines, repeats {same}, steps {steps}'))
    out.append(check(n > 0, f'{n} watch lines, each a change, at least 2 s apart'))
    return all_of(*out)


@claim('1-webdav', '1, the server', 'rclone serving WebDAV on port 8080, its log covering the runs')
def _(x):
    log = read(os.path.join(x.root, 'server', 'rclone.log'))
    started = [y for y in log if 'WebDav Server started on [http://[::]:8080/]' in y]
    return check(len(started) == 3, f'rclone.log: started on :8080, {len(started)} times', f'{len(started)} starts')


@claim('1-sftp', '1, SFTP', 'rclone serve sftp on port 2022, password authentication, host keys generated by rclone '
       'into the measurement\'s directory')
def _(x):
    log = read(os.path.join(x.root, 'server', 'rclone-sftp.log'))
    keys = [y for y in log if re.search(r'Generating \S+ .*key pair at "<work>/server/', y)]
    listen = [y for y in log if 'SFTP server listening on [::]:2022' in y]
    logins = [y for y in log if 'SSH login from kpg' in y]
    return check(len(keys) == 3 and len(listen) == 1 and logins, f'{len(keys)} key pairs generated under <work>/server, '
                 f'listening on :2022, {len(logins)} logins as kpg', f'keys {len(keys)}, listen {len(listen)}')


def batch_counts(x):
    by = Counter()
    for batch, _tag, rc, fails in x.batches():
        if rc == 0 and fails == 0:
            by[batch] += 1
    return by


@claim('1-counted', '1, counted', '16 runs: 11 in section 2, 2 in section 3, 1 in section 4, 2 in section 5; each flow '
       'ended without a failure')
def _(x):
    logs = sorted(f[:-4] for f in os.listdir(os.path.join(x.root, 'logs', 'sync')) if f.endswith('.log'))
    ok_runs = sorted(tag for _b, tag, rc, fails in x.batches() if rc == 0 and fails == 0)
    out = [check(logs == sorted(COUNTED), '16 step logs, each a run named here', f'logs {logs}'),
           check(ok_runs == sorted(COUNTED), 'the batch summaries end those 16 with rc=0 and no failure',
                 f'summaries {ok_runs}'),
           check((len(SECTION2), 2, 1, 2) == (11, len(CANCEL), 1, len(SFTP)), '11 + 2 + 1 + 2')]
    for t in COUNTED:
        lg = x.log(t)
        out.append(check(lg.rc().startswith('### flow rc=0') and not lg.failed() and f' sync {t} flow=' in lg.header()
                         and os.path.exists(os.path.join(x.root, 'runs', t, 'server.kdbx.dump.txt')), '',
                         f'{t}: {lg.rc()}, {len(lg.failed())} failures, first line {lg.header()[:70]}'))
    out.append(check(True, 'each log\'s first line names its run'))
    return all_of(*out)


@claim('1-batches', '1, counted', 'the first run bg-b-amcoff-r1 alone; ten in the main batch; then the three repeats '
       'after the crash; then the two SFTP runs')
def _(x):
    by = batch_counts(x)
    return check(dict(by) == {'bg-smoke': 1, 'bg-main': 10, 'bg-more': 3, 'sftp': 2} and
                 [t for b, t, rc, _f in x.batches() if b == 'bg-smoke' and rc == 0] == ['bg-b-amcoff-r1'] and
                 sorted(t for b, t, rc, _f in x.batches() if b == 'bg-more' and rc == 0) ==
                 ['bg-b-amcon-r2', 'bg-d-amcon-r2', 'bg-d-amcon-r3'], f'per batch {dict(by)}', f'per batch {dict(by)}')


@claim('1-not-counted', '1, not counted', 'the first run of each SFTP case, 2 runs: the program\'s second host key '
       'question ("...known_hosts does not exist...") not answered, the flow stopped at the file list; both left the '
       'server\'s file as put there')
def _(x):
    out = []
    failed = [t for b, t, rc, _f in x.batches() if rc != 0]
    out.append(check(sorted(failed) == sorted(SFTP.values()), 'the batch summaries: the two SFTP runs with rc=1',
                     f'failed {failed}'))
    for n in NOT_COUNTED:
        lg = x.nc_log(n)
        msgs = [lg.dialog_text(i).get('message', '') for i in lg.all(r"\]\s+dialog alertTitle: 'Keepass2Android'$")]
        second = lg.find(r'\]\s+dialog message: .*known_hosts does not exist')
        tapped_after = lg.find(r"\]\s+(maybe )?tapped .*'Yes'$", second)
        put = lg.find(r'^server \S+ after: .*\(from SOLD\.kdbx\)$')
        v = x.verdicts_nc.get((n, 'server'), '')
        named = f' sync {n[:-len("-hostkey")]} flow=' in lg.header()
        out.append(check(named and any('known_hosts does not exist' in m for m in msgs) and second > 0 and
                         tapped_after < 0 and
                         any('FAILED: tap: no node matches ^kpg-' in y for y in lg.failed()) and lg.rc().startswith(
                             '### flow rc=1') and put > 0 and v.endswith(' =SOLD'),
                         f'{n}: the second question stood, the tap on the file failed, the server SOLD as put',
                         f'{n}: second {second}, answered {tapped_after}, verdict {v[-20:]}'))
    return all_of(*out)


@claim('1-device-log', '1, the device log', 'the runs after the crash went through run-sy2.sh, which keeps the device '
       'log\'s fatal exceptions; the runs before it did not')
def _(x):
    later = ['bg-d-amcon-r2', 'bg-d-amcon-r3', 'bg-b-amcon-r2', SFTP['2'], SFTP['4']]
    out = []
    for t in COUNTED:
        n = [y for y in x.log(t).lines if re.match(r'^logcat: \d+ fatal exception\(s\) in the run$', y)]
        out.append(check(bool(n) == (t in later), '', f'{t}: {n}'))
    for n in NOT_COUNTED:
        out.append(check(any(y.startswith('logcat: ') for y in x.nc_log(n).lines), '', n))
    out.append(check(True, f'{len(later)} counted runs and both attempts carry the logcat line, the 11 before none'))
    return all_of(*out)


@claim('1-evidence', '1, the evidence', 'every dump of a run has its diffs against SOLD and against SNEW (the run\'s '
       'own SNEW where it has one, else SNEW-fixed), and each diff is the difference of the two dumps')
def _(x):
    n = bad = 0
    out = []
    for top, _, files in os.walk(os.path.join(x.root, 'runs')):
        own = os.path.join(top, 'SNEW.kdbx.dump.txt')
        for f in sorted(files):
            if not f.endswith('.kdbx.dump.txt'):
                continue
            d = os.path.join(top, f)
            for kind in ('SOLD', 'SNEW'):
                n += 1
                diff = d[:-len('.dump.txt')] + f'.vs-{kind}.diff.txt'
                if kind == 'SOLD':
                    base = os.path.join(x.root, 'base', 'SOLD.kdbx.dump.txt')
                else:
                    base = own if os.path.exists(own) else os.path.join(x.root, 'base', 'SNEW-fixed.kdbx.dump.txt')
                if not os.path.exists(diff) or diff_sides(diff) != dump_delta(base, d):
                    bad += 1
                    out.append(check(False, '', f'{os.path.relpath(diff, x.root)}: not the diff of its dumps'))
    out.append(check(n > 0 and bad == 0, f'{n} diffs, each the difference of its two dumps'))
    return all_of(*out)


def diff_sides(path):
    gone, new = Counter(), Counter()
    for y in read(path):
        if y.startswith('< '):
            gone[y[2:]] += 1
        elif y.startswith('> '):
            new[y[2:]] += 1
    return gone, new


def dump_delta(a, b):
    ca, cb = Counter(read(a)), Counter(read(b))
    return ca - cb, cb - ca


@claim('1-verdicts', '1, the read-back', 'sverdicts.txt is what the dumps hold: every line made again from the dump it '
       'names, the hash and its =SOLD, =SNEW-fixed or =SNEW mark among it')
def _(x):
    out = []
    for (run, name), line in x.verdicts.items():
        own = x.own_snew(run)
        d = x.dump(run, name)
        got = verdict_of(d, x.base('SOLD'), own or x.base('SNEW-fixed'), own)
        out.append(check(got == line, '', f'{run}/{name}: made {got[-60:]!r}, recorded {line[-60:]!r}'))
    dumps = sum(1 for top, _, fs in os.walk(os.path.join(x.root, 'runs')) for f in fs
                if f.endswith('.kdbx.dump.txt') and 'keepass-sync' not in top and 'sync-not-counted' not in top)
    out.append(check(len(x.verdicts) == dumps, f'{len(x.verdicts)} lines, one a dump', f'{len(x.verdicts)} lines, '
                     f'{dumps} dumps'))
    for (run, name), line in x.verdicts_nc.items():
        d = x.dump('sync-not-counted/' + run, name)
        got = verdict_of(d, x.base('SOLD'), x.base('SNEW-fixed'), None)
        out.append(check(got == line, '', f'{run}/{name}: made {got[-60:]!r}, recorded {line[-60:]!r}'))
    n = 0
    for run in (ADV, SFTP['4']):
        for y in read(os.path.join(x.root, 'logs', f'expect-{run}.txt')):
            m = re.match(r'^keepass-sync/(\S+): (.*)$', y)
            if m:
                n += 1
                own = x.own_snew(run + '/keepass-sync')
                got = verdict_of(x.dump(run + '/keepass-sync', m.group(1)), x.base('SOLD'), own, own)
                out.append(check(got == m.group(2), '', f'{run} {m.group(1)}: made {got[-60:]!r}'))
    out.append(check(n == 4, f'and the {len(x.verdicts_nc)} lines not counted, the {n} lines of KeePass\'s results'))
    return all_of(*out)


# ------------------------------------------------------------------ 2 background synchronization

@claim('2-prefs-off', '2, off', 'preferences B as written: "Synchronize in background", "Database caching", "Check for '
       'modifications" and file transactions true, the merge setting false')
def _(x):
    return each(ALL_OFF, lambda t: check(x.log(t).prefs('set B') == dict(B_PREFS, permit_cleartext_traffic='true') and
                                         x.log(t).prefs('as-written') == B_PREFS and
                                         'ALWAYSMERGE=off' in x.log(t).header(), '', t),
                f'{len(ALL_OFF)} runs: B set and stored as written')


def screen_shown_on(lg):
    """The File handling screen shown, "Always merge on conflict" pressed: what it showed and stored."""
    return (lg.prefs('before-settings') == {} and lg.prefs('on-file-handling-screen') == B_PREFS and
            lg.check_states() == [('^Synchronize.in.background', 'true'), ('^Always.merge.on.conflict$', 'false'),
                                  ('^Always.merge.on.conflict$', 'true')] and lg.prefs('after-tap') == ON_PREFS)


@claim('2-prefs-on', '2, on', 'preferences A with the File handling screen shown and "Always merge on conflict" pressed: '
       'the screen showed "Synchronize in background" checked, and afterwards both were stored true')
def _(x):
    return each(ALL_ON, lambda t: check(x.log(t).prefs('set A') == {'permit_cleartext_traffic': 'true'} and
                                        screen_shown_on(x.log(t)) and 'ALWAYSMERGE=on' in x.log(t).header(), '',
                                        f'{t}: {x.log(t).check_states()} {x.log(t).prefs("after-tap")}'),
                f'{len(ALL_ON)} runs: A, then Synchronize in background checked, the merge setting false, pressed, true')


def sequence(x, t):
    lg = x.log(t)
    off = t in ALL_OFF
    rxs = [r'include k2a-sy-open\.flow$', r'host sh \S+/srv-put\.sh \S+ \S+/SNEW-fixed\.kdbx$',
           r'host sh \S+/server\.sh freeze$', r'appendpw entry_password -phone$', r'tap menu_save$', r'key BACK$',
           r'key BACK$', r'waitfor fabAddNew ', r'include ' + re.escape(STATE_FLOW[t[3]]) + '$',
           r'host sh \S+/server\.sh thaw$', r'host sh \S+/watch\.sh \S+ 45 unattended$',
           r'include k2a-bg-return-' + t[3] + r'\.flow$', r'include k2a-bg-after\.flow$']
    if off:
        rxs += [r'dialog$', r'key BACK$', r'key HOME$', r'host sh \S+/watch\.sh \S+ 30 question-left$',
                r'sh am force-stop keepass2android\.keepass2android$', r'include k2a-bg-reopen\.flow$',
                r'tap pass_ok$']
    at, idx = 0, []
    for rx in rxs:
        at = lg.step(rx, at)
        idx.append(at)
        if at < 0:
            break
    second = lg.find(r'\] k2a-bg-second\.flow:\d+ ')
    fab = lg.outcomes('fabAddNew')
    want_second = fab and fab[-1][1]
    return check(all(i >= 0 for i in idx) and (second >= 0) == bool(want_second),
                 '', f'{t}: step {rxs[len(idx) - 1]} not in that order, or a second save where none could be made')


@claim('2-sequence', '2, every run', 'opened over WebDAV; SNEW-fixed put; the server frozen; P2 edited and saved; back '
       'to the group list; the state set; thawed, 45 s watched; taken up again; a question that stood logged, BACK, 30 s '
       'at HOME, force-stopped, started, unlocked; a second save where the group list could be reached')
def _(x):
    return each(SECTION2, lambda t: sequence(x, t), f'{len(SECTION2)} runs in that order')


@claim('2-after-save', '2, every run', 'after the save the cache held the phone\'s copy and the server SNEW-fixed')
def _(x):
    def one(t):
        lg = x.log(t)
        s, c = lg.stat('after-save'), lg.cache_stat('after-save')
        ok = s and s['sha'] == x.base('SNEW-fixed').sha and c and c not in (x.base('SOLD').sha, x.base('SNEW-fixed').sha)
        if t in ALL_OFF:
            ok = ok and c == x.dump(t, 'cache-unattended').sha
        return check(bool(ok), '', f'{t}: server {s and s["sha"][:12]}, cache {c and c[:12]}')
    return all_of(each(SECTION2, one, 'server SNEW-fixed; the cache neither SOLD nor SNEW-fixed, in the off runs the '
                       'file read back as the phone\'s copy'),
                  each(ALL_OFF, lambda t: phone_copy(x.dump(t, 'cache-unattended'), t), ''))


def state_is(x, s, t):
    lg = x.log(t)
    saved, st = lg.device('after-save'), lg.device('state-' + s)
    if s == 'a':
        ok = st['activity'] == 'DatabaseSettingsActivity'
    elif s == 'b':
        ok = st['activity'] == 'NexusLauncherActivity' and st['service']
    elif s == 'c':
        k = lg.find(r"\| killed (\d+) at \S+; now pid '(\d+)'$")
        m = re.search(r"killed (\d+) at \S+; now pid '(\d+)'$", lg.lines[k]) if k >= 0 else None
        ok = (m and m.group(1) == saved['pid'] and m.group(2) == st['pid'] and st['pid'] and st['pid'] != saved['pid']
              and st['activity'] == 'PasswordActivity')
    else:
        ok = st['wake'] == 'Asleep' and st['service']
    return check(bool(ok) and saved['activity'] == 'GroupActivity', '', f'{t}: {st}')


STATE_TEXT = {'a': 'in front on its Settings screen, DatabaseSettingsActivity',
              'b': 'in the background (HOME), BackgroundSyncService running',
              'c': 'the process killed (SIGKILL) after the save reached the cache: a new process, PasswordActivity',
              'd': 'the screen off, mWakefulness=Asleep, BackgroundSyncService running'}


for _s in 'abcd':
    def _make_state(s):
        @claim(f'2-state-{s}', f'2, state {s}', STATE_TEXT[s])
        def _(x):
            return each(OFF[s] + ON[s], lambda t: state_is(x, s, t), f'{len(OFF[s] + ON[s])} runs')
    _make_state(_s)


def quiet_off(x, t, labels=('unattended', 'question-left', 'after-unlock', 'after-return')):
    """Nothing written in the windows watched: the server SNEW-fixed, the cache as the save left it."""
    lg = x.log(t)
    c = lg.cache_stat('after-save')
    ws = [w for label in labels for w in lg.watch(label)]
    return check(ws and c == x.dump(t, 'cache-unattended').sha and
                 all(w['server'] == x.snew12() and w['version'] == c.lower() and w['base'] == x.base('SOLD').sha
                     for w in ws),
                 f'{t}: {len(ws)} watch lines, the server SNEW-fixed, the cache the saved copy on SOLD\'s base',
                 f'{t}: a watch line shows a write, or the log\'s cache is not the run\'s')


def off_question_left(x, t):
    """BACK left the dialog; HOME 30 s nothing written and the notification; after a restart the dialog again."""
    lg = x.log(t)
    pend = lg.step(r'ifthen Merge\.changes 5 k2a-bg-pending\.flow$')
    back = lg.step(r'key BACK$', pend) if pend > 0 else -1
    after_back = [i for i in lg.merge_dialogs() if i > back]
    home = lg.step(r'key HOME$', back)
    left = lg.watch('question-left')
    nrec = [r for r in lg.notif('question-left') if r['channel'] == 'BackgroundSyncServiceChannel']
    unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-reopen\.flow$', home))
    after_unlock = [i for i in lg.merge_dialogs() if i > unlock]
    fab = lg.outcomes('fabAddNew')
    return all_of(check(back > 0 and after_back and after_back[0] < home and lg.is_merge_question(after_back[0]),
                        f'{t}: BACK, the dialog still there'),
                  check(any(WAITING in sync_texts(w) for w in left) and nrec and nrec[0]['text'] == WAITING,
                        'HOME: the notification "User interaction required. Please open the app."'),
                  quiet_off(x, t, ('question-left',)),
                  check(unlock > 0 and after_unlock and lg.is_merge_question(after_unlock[0]),
                        'started, unlocked: the dialog again at the first look'),
                  check(fab and not fab[-1][1] and lg.find(r'\] k2a-bg-second\.flow:\d+ ') < 0, 'no second save'))


def second_save(x, t, within=None):
    """Q1's password saved again: merged on the server, in the cache the same file, Q1 the phone's."""
    lg = x.log(t)
    before = x.dump(t, 'server-after-return').sha[:12]
    ws = lg.watch('second-save')
    cache_at = next((w for w in ws if w['version'][:12] != before), None)
    server_at = next((w for w in ws if w['server'] and w['server'] != before), None)
    s, c = x.dump(t, 'server-second-save'), x.dump(t, 'cache-second-save')
    out = [check(cache_at and server_at and server_at['server'] == server_at['version'][:12], f'{t}: the save reached '
                 'the cache, then the server', f'{t}: cache {cache_at}, server {server_at}'),
           check(s.sha == c.sha and s.pw('Q1')[0] == 'q1-desktop-phone' and 'q1-desktop' in s.pw('Q1')[1],
                 "the server's and the cache's file one, Q1 the phone's with the desktop's in history",
                 f"{t}: Q1 {s.pw('Q1')}"),
           merged(s, t, q1=('q1-desktop-phone', 'q1-desktop'))]
    if within is not None and cache_at and server_at:
        gap = after(cache_at['t'], server_at['t'])
        out.append(check(whole(gap) <= within, f'{gap:.1f} s from the cache to the server',
                         f'{t}: {gap:.1f} s from the cache to the server'))
    return all_of(*out)


def merge_after_thaw(x, t, within):
    lg = x.log(t)
    th, _ = lg.thaw()
    w = merged_at(lg.watch('unattended'), x.snew12())
    s = x.dump(t, 'server-unattended')
    gap = after(th, w['t']) if w else 99.0
    return all_of(check(w is not None and whole(gap) <= within, f'{t}: merged {gap:.1f} s after the thaw',
                        f'{t}: no merge within {within} s of the thaw, {gap:.1f} s'),
                  check(s.sha[:12] == w['server'] and x.dump(t, 'cache-unattended').sha == s.sha,
                        'the server and the cache one file'),
                  merged(s, t))


def no_merge_question(x, t):
    lg = x.log(t)
    asked = [o for o in lg.outcomes('Merge.changes') if o[1]]
    return check(not lg.merge_dialogs() and not asked, '', f'{t}: "Merge changes?" came')


ROWS = {
    ('a', 'off'): {
        'started': 'yes, the one the save started, at the thaw',
        'asked': 'the "Merge changes?" dialog over the Settings screen, at the first look, 49 s after the thaw',
        'server': 'SNEW-fixed byte for byte, through the end of the run',
        'cache': 'the phone\'s copy (P2 p2-old-phone, nothing of the desktop\'s), its base version SOLD\'s hash',
        'return': 'the dialog',
        'left': 'BACK: the dialog stayed; HOME 30 s: nothing written, the notification "User interaction required. '
                'Please open the app."; force-stopped, started, unlocked: the dialog again; no second save'},
    ('a', 'on'): {'started': 'yes, at the thaw', 'asked': 'no', 'server': 'the merge within 3 s of the thaw',
                  'cache': 'the same file', 'return': 'no dialog',
                  'left': 'second save merged on the server within 3 s of reaching the cache'},
    ('b', 'off'): {
        'started': 'yes, at the thaw',
        'asked': 'a notification only: "Synchronizing cached database..." / "Loading source file...", within 3 s '
                 '"... / User interaction required. Please open the app."; ongoing, silent, channel '
                 'BackgroundSyncServiceChannel, no action',
        'server': 'SNEW-fixed', 'cache': 'the phone\'s copy', 'return': 'the dialog at once', 'left': 'as state a, off'},
    ('b', 'on'): {'started': 'yes, at the thaw', 'asked': 'no',
                  'server': 'the merge within 3 s, the program still in the background', 'cache': 'the same file',
                  'return': 'no dialog', 'left': 'second save merged on the server within 3 s of reaching the cache'},
    ('c', 'off'): {
        'started': 'no: Android started the program again at once (a new process, the password screen in front, the '
                   'database not loaded); nothing in 45 s',
        'server': 'SNEW-fixed', 'cache': 'the phone\'s copy',
        'return': 'password screen; unlocked: the open read the cache and synchronized, the dialog at the first look '
                  'after the unlock', 'left': 'as state a, off'},
    ('c', 'on'): {'started': 'no, until the unlock', 'asked': 'no',
                  'server': 'the merge within 5 s of the press on Unlock', 'cache': 'the same file',
                  'return': 'no dialog', 'left': 'second save merged'},
    ('d', 'off'): {'started': 'yes, at the thaw', 'asked': 'the notification, as state b, within 2 s',
                   'server': 'SNEW-fixed', 'cache': 'the phone\'s copy',
                   'return': 'woken: the dialog at once over the group list', 'left': 'as state a, off'},
    ('d', 'on'): {'started': 'yes, at the thaw', 'asked': 'no', 'server': 'the merge within 5 s (all three runs)',
                  'cache': 'the same file',
                  'return': 'runs 2 and 3: no dialog, second save merged; run 1: the program had crashed as the upload '
                            'ended', 'left': 'runs 2 and 3: second save merged'},
}
RUN_COUNTS = {('a', 'off'): 1, ('a', 'on'): 1, ('b', 'off'): 1, ('b', 'on'): 2, ('c', 'off'): 1, ('c', 'on'): 1,
              ('d', 'off'): 1, ('d', 'on'): 3}


def cell(x, s, setting, col, t):
    lg = x.log(t)
    th, _ = lg.thaw()
    un = lg.watch('unattended')
    if col == 'started':
        if setting == 'on' and s != 'c':
            w = merged_at(un, x.snew12())
            return check(w is not None and w['t'] > th and un[0]['server'] == x.snew12(), '',
                         f'{t}: no merge after the thaw')
        # The synchronization the save started: the process that saved still there at the thaw.
        same = lg.device('unattended')['pid'] == lg.device('after-save')['pid'] != ''
        if s == 'a':
            first = lg.merge_dialogs()
            unlock = lg.tapped('Unlock', lg.step(r'host sh \S+/server\.sh thaw$'))
            return check(same and first and lg.time(first[0]) > th and lg.is_merge_question(first[0]) and
                         (unlock < 0 or first[0] < unlock), '', f'{t}: no question after the thaw before any unlock')
        if s in ('b', 'd'):
            return check(same and un and LOADING in sync_texts(un[0]) and after(th, un[0]['t']) < 2, '',
                         f'{t}: no synchronization notification at the thaw')
        # state c: nothing until the unlock; the program restarted with the database not loaded
        st, saved = lg.device('state-c'), lg.device('after-save')
        unl = [w for w in un if any(n[0] == 'Keepass2Android' for n in w['notifs'])]
        rec = [r for r in lg.notif('unattended') if r['title'] == 'Keepass2Android']
        return all_of(check(st['pid'] and st['pid'] != saved['pid'] and st['activity'] == 'PasswordActivity' and
                            not unl and not rec, f'{t}: a new process, the password screen, no database unlocked',
                            f'{t}: {st}, unlocked notifications {len(unl) + len(rec)}'),
                      check(len(un) == 1 and un[0]['server'] == x.snew12(), 'nothing in 45 s',
                            f'{t}: {len(un)} watch lines'))
    if col == 'asked':
        if setting == 'on':
            return no_merge_question(x, t)
        if s == 'a':
            first = lg.merge_dialogs()
            dev = lg.device('on-return')
            gap = after(th, lg.time(first[0])) if first else -1
            return check(first and whole(gap) == 49 and lg.is_merge_question(first[0]) and
                         lg.device('unattended')['activity'] == dev['activity'] == 'DatabaseSettingsActivity',
                         f'{t}: the dialog {gap:.1f} s after the thaw, over DatabaseSettingsActivity',
                         f'{t}: the dialog {gap:.1f} s after the thaw')
        within = 3 if s == 'b' else 2
        loading = un and LOADING in sync_texts(un[0])
        wait = next((w for w in un if WAITING in sync_texts(w) and LOADING not in sync_texts(w)), None)
        rec = [r for r in lg.notif('unattended') if r['channel'] == 'BackgroundSyncServiceChannel']
        before = [i for i in lg.merge_dialogs() if i < lg.step(r'include k2a-bg-return-')]
        return check(loading and wait and whole(after(th, wait['t'])) <= within and rec and rec[0]['title'] == SYNCING
                     and rec[0]['text'] == WAITING and 'flags=0x62' in rec[0]['head'] and
                     'groupKey=silent' in rec[0]['head'] and not rec[0]['actions'] and not before,
                     f'{t}: Loading at {after(th, un[0]["t"]):.1f} s, waiting at {after(th, wait["t"]):.1f} s'
                     if wait else '', f'{t}: {[sync_texts(w) for w in un]}, {rec}')
    if col == 'server':
        if setting == 'off':
            names = [f'server-{p}' if p else 'server' for p in OFF_POINTS]
            stats = [lg.stat(label) for label in ('after-save', 'unattended', 'end')]
            return all_of(check(all(x.dump(t, n).sha == x.base('SNEW-fixed').sha for n in names) and
                                all(st and st['sha'] == x.base('SNEW-fixed').sha for st in stats), '',
                                f'{t}: a server file is not SNEW-fixed'), quiet_off(x, t))
        if s == 'c':
            unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-return-c\.flow$'))
            w = merged_at(lg.watch('after-unlock'), x.snew12())
            gap = after(lg.time(unlock), w['t']) if w and unlock > 0 else 99
            return all_of(check(whole(gap) <= 5, f'{t}: merged {gap:.1f} s after the press on Unlock',
                                f'{t}: {gap:.1f} s after the press on Unlock'),
                          merged(x.dump(t, 'server-after-return'), t))
        within = 5 if s == 'd' else 3
        out = [merge_after_thaw(x, t, within)]
        if s in ('a', 'b'):
            where = 'DatabaseSettingsActivity' if s == 'a' else 'NexusLauncherActivity'
            out.append(check(lg.device('unattended')['activity'] == where, f'still on {where}',
                             f"{t}: {lg.device('unattended')}"))
        return all_of(*out)
    if col == 'cache':
        if setting == 'off':
            names = [f'cache-{p}' if p else 'cache' for p in OFF_POINTS]
            vers = lg.versions()
            return all_of(*[phone_copy(x.dump(t, n), f'{t} {n}') for n in names],
                          check(vers and all(b == x.base('SOLD').sha for _v, b in vers), 'its base version SOLD\'s hash',
                                f'{t}: base versions {vers}'))
        names = ['unattended', 'after-return', 'second-save', ''] if t != CRASHED else ['unattended', 'after-return', '']
        if s == 'c':
            names = names[1:]
        return check(all(x.dump(t, f'server-{p}' if p else 'server').sha == x.dump(t, f'cache-{p}' if p else 'cache').sha
                         for p in names), '', f'{t}: the cache not the server\'s file')
    if col == 'return':
        if setting == 'on':
            if t == CRASHED:
                return crashed_return(x, t)
            return no_merge_question(x, t)
        ret = lg.step(r'include k2a-bg-return-')
        nxt = lg.step(r'include k2a-bg-after\.flow$')
        if s == 'c':
            unlock = lg.tapped('Unlock', ret)
            dialogs = [i for i in lg.merge_dialogs() if unlock < i < nxt]
            name = lg.find(r"id=filename\s+text='http://10\.0\.2\.2:8080/kpg-" + re.escape(t) + r"\.kdbx'", ret)
            return check(name > ret and unlock > 0 and dialogs and lg.is_merge_question(dialogs[0]), '',
                         f'{t}: the password screen, then the dialog after the unlock')
        dialogs = [i for i in lg.merge_dialogs() if ret < i < nxt]
        unlock = lg.tapped('Unlock', ret)
        ok = dialogs and lg.is_merge_question(dialogs[0]) and not ret < unlock < nxt
        if s == 'b':
            ok = ok and lg.step(r'sh monkey ', ret) < dialogs[0]
        if s == 'd':
            ok = ok and lg.step(r'key WAKEUP$', ret) < dialogs[0] and lg.device('on-return')['activity'] == 'GroupActivity'
        return check(bool(ok), '', f'{t}: no dialog on return')
    # col == 'left'
    if setting == 'off':
        return off_question_left(x, t)
    if t == CRASHED:
        fab = lg.outcomes('fabAddNew')
        return check(fab and not fab[-1][1], f'{t}: no second save', f'{t}: a second save')
    return second_save(x, t, within=3 if s in ('a', 'b') else None)


def crashed_return(x, t):
    lg = x.log(t)
    st, un, ret = lg.device('state-d'), lg.device('unattended'), lg.device('on-return')
    return check(st['pid'] and not un['pid'] and not ret['pid'] and ret['activity'] == 'NexusLauncherActivity' and
                 not lg.merge_dialogs() and not any(o[1] for o in lg.outcomes('Merge.changes')),
                 f'{t}: pid {st["pid"]} at the state, none after the merge; woken, the launcher, no message',
                 f'{t}: {st} {un} {ret}')


for (_s, _setting), _cells in ROWS.items():
    def _make_row(s, setting, cells):
        tags = (OFF if setting == 'off' else ON)[s]
        label = f'2-{s}-{setting}'

        @claim(label + '-runs', f'2, state {s}, {setting}, counted runs', str(RUN_COUNTS[(s, setting)]))
        def _(x):
            return all_of(check(len(tags) == RUN_COUNTS[(s, setting)], f'{len(tags)} runs'),
                          *[check(x.log(t).rc().startswith('### flow rc=0') and not x.log(t).failed(), '', t)
                            for t in tags])
        for col in ('started', 'asked', 'server', 'cache', 'return', 'left'):
            if col not in cells:
                continue

            def _make(col):
                @claim(f'{label}-{col}', f'2, state {s}, {setting}, {col}', cells[col])
                def _(x):
                    return each(tags, lambda t: cell(x, s, setting, col, t), f'{len(tags)} runs')
            _make(col)
    _make_row(_s, _setting, _cells)


@claim('2-totals', '2, after the table', 'off 1 + 1 + 1 + 1 = 4 runs, on 1 + 2 + 1 + 3 = 7 runs, 11 counted runs; no '
       'run\'s flow failed')
def _(x):
    return all_of(check((len(ALL_OFF), len(ALL_ON), len(SECTION2)) == (4, 7, 11), '4, 7, 11'),
                  each(SECTION2, lambda t: check(x.log(t).rc().startswith('### flow rc=0') and not x.log(t).failed(), '',
                                                 t), 'every flow rc=0'))


@claim('2-held-off', '2, what the server and the cache held', 'in every off run, at every named point, the server '
       'SNEW-fixed byte for byte and the cache the phone\'s copy; nothing of the phone\'s on the server')
def _(x):
    out = []
    for t in ALL_OFF:
        for p in OFF_POINTS:
            sv = x.verdicts.get((t, f'server-{p}' if p else 'server'), '')
            cv = x.verdicts.get((t, f'cache-{p}' if p else 'cache'), '')
            out.append(check(sv.endswith(' =SNEW-fixed') and 'P2=p2-old ' in sv and
                             'KG3:NO NewKey:NO DZ:NO X1:there/norec | P1=p1-old P2=p2-old-phone Q1=q1-old Q2=q2-old '
                             'Q3=q3-old' in cv, '', f'{t} {p}: {sv[-30:]} / {cv[:90]}'))
    return all_of(*out, check(True, f'{len(ALL_OFF)} runs at {len(OFF_POINTS)} points'))


@claim('2-held-on', '2, what the server and the cache held', 'in every on run, after the merge, the server and the cache '
       'one file: KG3, KPG.NewKey, DZ, X1 deleted with its record, P1, Q1, Q2, Q3 the desktop\'s, P2 the phone\'s; after '
       'the second save Q1 the phone\'s with the desktop\'s in history')
def _(x):
    out = []
    for t in ALL_ON:
        first = 'server-unattended' if t[3] != 'c' else 'server-after-return'
        out.append(merged(x.dump(t, first), t))
        out.append(check(x.dump(t, first).sha == x.dump(t, 'cache-' + first[len('server-'):]).sha, '', t))
        if t != CRASHED:
            s = x.dump(t, 'server-second-save')
            out.append(check(s.pw('Q1')[0] == 'q1-desktop-phone' and 'q1-desktop' in s.pw('Q1')[1], '',
                             f'{t}: Q1 {s.pw("Q1")}'))
    return all_of(*out, check(True, f'{len(ALL_ON)} runs, 6 second saves'))


@claim('2-unattended-off', '2, each run', 'in every off run nothing was written to the server or the cache in the 45 s '
       'after the thaw')
def _(x):
    return each(ALL_OFF, lambda t: quiet_off(x, t, ('unattended',)), f'{len(ALL_OFF)} runs')


@claim('2-d-on-crash', '2, the crash', 'bg-d-amcon-r1, 1 of the 7 on runs: the process gone as the upload ended; woken, '
       'the launcher, the program not running, no message; the merged file had reached the server and the cache')
def _(x):
    t = CRASHED
    lg = x.log(t)
    gone = [t2 for t2 in ALL_ON if not x.log(t2).device('unattended')['pid']]
    w = merged_at(lg.watch('unattended'), x.snew12())
    return all_of(check(gone == [t], f'{len(gone)} of {len(ALL_ON)} on runs lost the process', f'gone {gone}'),
                  crashed_return(x, t),
                  check(w is not None and x.dump(t, 'server-unattended').sha == x.dump(t, 'cache-unattended').sha,
                        'the merge on the server and in the cache before'),
                  merged(x.dump(t, 'server-unattended'), t))


@claim('2-d-on-crash-log', '2, the crash', 'the device log holds FATAL EXCEPTION: main, DuplicateUuidsException ("Same '
       'UUID for entries \'KPG grant 1\' and \'KPG grant 1\'") from Database.UpdateGlobals by SaveDb.<MergeAndFinish>, '
       '0.14 s after the upload\'s last step, and "has died: fg +50 FGS" (logs\\sync\\bg-d-amcon-r1.logcat.txt)')
def _(x):
    p = os.path.join(x.root, 'logs', 'sync', CRASHED + '.logcat.txt')
    hits = [y for y in x.log(CRASHED).lines if 'DuplicateUuidsException' in y or 'has died' in y]
    return check(os.path.exists(p) or hits, 'the excerpt is in the record',
                 'no logcat.txt in the record and no line of the step log holds the exception; the run went through '
                 'run-sy.sh, which keeps no device log')


@claim('2-d-on-repeats', '2, the crash', 'the two later runs of the same state, the device log kept for every run, and '
       'the run of state b after them recorded no fatal exception')
def _(x):
    return each(['bg-d-amcon-r2', 'bg-d-amcon-r3', 'bg-b-amcon-r2'],
                lambda t: check('logcat: 0 fatal exception(s) in the run' in x.log(t).lines, '', t), '3 runs: 0 fatal')


@claim('2-d-on-return-flows', '2, each run', 'bg-d-amcon-r1\'s return flow did not start the program again, so no '
       'second save was made; r2 and r3 the return flow starting the program again if it was gone; the process alive '
       'throughout, woken the group list')
def _(x):
    r1 = x.log(CRASHED)
    out = [check(r1.step(r'ifnot \(fabAddNew\|Merge\.changes\) ') < 0 and r1.find(r'\] k2a-bg-second\.flow:\d+ ') < 0,
                 'r1: no ifnot, no second save')]
    for t in ('bg-d-amcon-r2', 'bg-d-amcon-r3'):
        lg = x.log(t)
        pids = {lg.device(label)['pid'] for label in ('after-save', 'state-d', 'unattended', 'on-return')}
        out.append(check(lg.step(r'ifnot \(fabAddNew\|Merge\.changes\) 5 k2a-bg-reopen\.flow$') > 0 and len(pids) == 1
                         and '' not in pids and lg.group_label(lg.step(r'key WAKEUP$'), 'Passwords') is not None,
                         f'{t}: the ifnot, one pid {pids}, the group list', f'{t}: pids {pids}'))
    return all_of(*out)


@claim('2-d-on-r1', '2, each run', 'bg-d-amcon-r1: the merged file on the server and in the cache within 5 s of the '
       'thaw, the screen still off')
def _(x):
    t = CRASHED
    return all_of(merge_after_thaw(x, t, 5), check(x.log(t).device('unattended')['wake'] == 'Asleep', 'screen off'))


@claim('2-d-on-r23', '2, each run', 'bg-d-amcon-r2 and r3: the merge within 3 s of the thaw, the screen off; the '
       'process alive throughout; woken, the group list, no dialog; the second save merged within 3 s')
def _(x):
    def one(t):
        lg = x.log(t)
        return all_of(merge_after_thaw(x, t, 3), check(lg.device('unattended')['wake'] == 'Asleep', 'screen off'),
                      no_merge_question(x, t), second_save(x, t, within=3))
    return each(['bg-d-amcon-r2', 'bg-d-amcon-r3'], one, '2 runs')


@claim('2-c-off-kill', '2, each run', 'bg-c-amcoff-r1: SIGKILL 2 s after the save had closed the editor')
def _(x):
    t = OFF['c'][0]
    lg = x.log(t)
    save = lg.step(r'tap menu_save$')
    closed = lg.step(r'dialog$', lg.step(r'waitfor entry_edit 60$', save))
    k = lg.step(r'host sh \S+/kill9\.sh$')
    gap = after(lg.time(closed), lg.time(k)) if closed > 0 and k > 0 else -1
    return check(0 <= gap and whole(gap) <= 2, f'{gap:.1f} s', f'the kill {gap:.1f} s after the editor closed, from '
                 'the group list after BACK, BACK')


@claim('2-c-on-within-4', '2, each run', 'bg-c-amcon-r1: at the unlock the server\'s file and the cache became one merged '
       'file within 4 s')
def _(x):
    t = ON['c'][0]
    lg = x.log(t)
    unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-return-c\.flow$'))
    ws = lg.watch('after-unlock')
    w = merged_at(ws, x.snew12())
    gap = after(lg.time(unlock), w['t']) if w else 99
    prev = [after(lg.time(unlock), v['t']) for v in ws if v['t'] < w['t']] if w else []
    return check(whole(gap) <= 4, f'{gap:.1f} s', f'the first line showing the merge {gap:.1f} s after the press on '
                 f'Unlock; the lines before it at {[round(p, 1) for p in prev]} s still SNEW-fixed')


# ------------------------------------------------------------------ 3 Cancel at the question

def in_order(lg, rxs):
    at, idx = 0, []
    for rx in rxs:
        at = lg.step(rx, at)
        idx.append(at)
        if at < 0:
            return False, rx
    return True, ''


@claim('3-A-runs', '3, case A, counted runs', '1, preferences A')
def _(x):
    lg = x.log(CANCEL['A'])
    return check(lg.rc().startswith('### flow rc=0') and lg.prefs('set A') == {'permit_cleartext_traffic': 'true'},
                 '1 run, A')


@claim('3-A-sequence', '3, case A, sequence', 'open; server stopped; P2 edited and saved (to the cache, no question); '
       'SNEW-fixed put; server started; More options, Synchronize database...')
def _(x):
    lg = x.log(CANCEL['A'])
    ok, rx = in_order(lg, [r'include k2a-sy-open\.flow$', r'host sh \S+/server\.sh stop$', r'appendpw entry_password -phone$',
                           r'tap menu_save$', r'ifthen Merge\.changes 3 ', r'host sh \S+/srv-put\.sh \S+ \S+/SNEW-fixed\.kdbx$',
                           r'host sh \S+/server\.sh start$', r'tap More\.options$', r'tap \^Synchronize\.database'])
    first = lg.outcomes('Merge.changes')
    return check(ok and first and not first[0][1], 'in that order, no question at the save', f'missing {rx}')


def cancel_showed(x, case):
    lg = x.log(CANCEL[case])
    md = lg.merge_dialogs()
    c = lg.step(r'tap \^Cancel\$', md[0]) if md else -1
    out = [check(md and lg.is_merge_question(md[0]) and lg.dialog_text(md[0]).get('alertTitle') == MERGE_TITLE and
                 c > md[0], 'the "Merge changes?" dialog, its text and buttons; Cancel')]
    if case == 'A':
        sync = lg.step(r'tap \^Synchronize\.database')
        nxt = lg.step(r'list$', c)
        out.append(check(sync < md[0] and lg.group_label(c, 'KeePassGate') == 2 and
                         'KPG revocation' not in lg.listed(nxt, lg.step(r'host sh', nxt)),
                         'closed onto the group list: KeePassGate, Group - 2 entries, no KPG revocation',
                         f'KeePassGate {lg.group_label(c, "KeePassGate")}'))
    else:
        save = lg.tapped('Save')
        nxt = lg.step(r'list$', c)
        shown = lg.lines[nxt:lg.step(r'sleep', nxt)]
        # "That day" is the device's own date at the save, its clock at +0100 (RUN.md 1.1): the day
        # the run's log began for a save before 23:00 UTC and the day after for one from 23:00 on
        # (RUN.md 18.13), 2026-11-16 on the record and a fresh record's own on a fresh record.
        at = lg.time(save) if save > 0 else when(re.match(r'^### (\S+?)Z? ', lg.header()).group(1))
        day = at + timedelta(hours=1)
        days = f'{day.month}/{day.day}/{day.year} '
        out.append(check(0 < save < md[0] and after(lg.time(save), lg.time(md[0])) < 15 and
                         any("id=entry_password_label" in y for y in shown) and
                         any(re.search(r"id=entry_modified\s+text='(" + days + ")", y) for y in shown),
                         f'the dialog {after(lg.time(save), lg.time(md[0])):.1f} s after the save; Cancel closed onto '
                         'the entry\'s screen, modified that day', 'not the entry\'s screen after Cancel'))
    return all_of(*out)


def cancel_after(x, case):
    t = CANCEL[case]
    lg = x.log(t)
    ws = lg.watch('after-cancel')
    c = x.dump(t, 'cache-after-cancel')
    return all_of(check(lg.step(r'host sh \S+/watch\.sh \S+ 15 after-cancel$') > 0 and ws and
                        all(w['server'] == x.snew12() and w['version'] == c.sha and w['base'] == x.base('SOLD').sha
                            for w in ws), f'{t}: 15 s watched, nothing written; the base version SOLD\'s hash',
                        f'{t}: {ws}'),
                  check(x.dump(t, 'server-after-cancel').sha == x.base('SNEW-fixed').sha, 'the server SNEW-fixed'),
                  phone_copy(c, t))


def cancel_next(x, case):
    t = CANCEL[case]
    lg = x.log(t)
    md = lg.merge_dialogs()
    sync = lg.step(r'tap \^Synchronize\.database', lg.step(r'include k2a-sy-sync\.flow$'))
    later = [i for i in md if i > sync]
    s = x.dump(t, 'server')
    return all_of(check(len(md) == 2 and later and lg.is_merge_question(later[0]) and
                        lg.step(r'tap \^Yes,\.merge\$', later[0]) > later[0], 'the same dialog again; Yes, merge'),
                  check(s.sha == x.dump(t, 'cache').sha, 'one file on the server and in the cache'), merged(s, t))


for _case in ('A', 'B'):
    def _make_cancel(case):
        if case == 'B':
            @claim('3-B-runs', '3, case B, counted runs', '1, preferences B')
            def _(x):
                lg = x.log(CANCEL['B'])
                return check(lg.rc().startswith('### flow rc=0') and
                             lg.prefs('set B') == dict(B_PREFS, permit_cleartext_traffic='true'), '1 run, B')

            @claim('3-B-sequence', '3, case B, sequence', 'open; SNEW-fixed put on the server; P2 edited and saved')
            def _(x):
                ok, rx = in_order(x.log(CANCEL['B']), [r'include k2a-sy-open\.flow$',
                                                       r'host sh \S+/srv-put\.sh \S+ \S+/SNEW-fixed\.kdbx$',
                                                       r'appendpw entry_password -phone$', r'tap menu_save$'])
                return check(ok, 'in that order', f'missing {rx}')
        showed = ('the "Merge changes?" dialog; Cancel: it closed onto the group list, which went on showing the phone\'s '
                  'copy ("KeePassGate, Group - 2 entries", no KPG revocation)' if case == 'A' else
                  'the dialog within seconds of the save, while the entry\'s screen stood; Cancel: it closed onto the '
                  'entry\'s screen, the edit staying saved')

        @claim(f'3-{case}-showed', f'3, case {case}, what the program showed', showed)
        def _(x):
            return cancel_showed(x, case)

        @claim(f'3-{case}-after', f'3, case {case}, after Cancel', '15 s watched, nothing written: the server SNEW-fixed '
               'byte for byte, the cache the phone\'s copy' + (', its base version still SOLD\'s hash' if case == 'A' else ''))
        def _(x):
            return cancel_after(x, case)

        @claim(f'3-{case}-next', f'3, case {case}, the next synchronize', 'Synchronize database...: the same dialog '
               'again; Yes, merge: one merged file on the server and in the cache, every desktop item and the phone\'s P2')
        def _(x):
            return cancel_next(x, case)
    _make_cancel(_case)


@claim('3-totals', '3, after the table', '1 + 1 = 2 counted runs')
def _(x):
    return each(list(CANCEL.values()), lambda t: check(x.log(t).rc().startswith('### flow rc=0') and not x.log(t).failed(),
                                                       '', t), '2 runs')


# ------------------------------------------------------------------ 4 six alternating turns

@claim('4-runs', '4, adv-r1', '1 counted run, opened over WebDAV from preferences A')
def _(x):
    lg = x.log(ADV)
    return check(lg.rc().startswith('### flow rc=0') and not lg.failed() and
                 lg.prefs('set A') == {'permit_cleartext_traffic': 'true'} and lg.step(r'include k2a-sy-open\.flow$') >= 0,
                 '1 run, A, WebDAV')


@claim('4-setting', '4, adv-r1', 'File handling: "Synchronize in background" shown checked, "Always merge on conflict" '
       'pressed (false, then true); stored SyncOfflineCacheInBackground_key true and AlwaysMergeOnConflict true')
def _(x):
    return check(screen_shown_on(x.log(ADV)), 'checked; false, pressed, true; both stored true')


def changed(a, b):
    fa, fb = fields(a), fields(b)
    return {k for k in fa if fa[k] != fb[k]}


TURN_TEXT = {
    1: ('the desktop, reachable: step a: KG3 (KPG.Revoked.c2), KPG.NewKey, P1 p1-desktop',
        'SOLD with step a', 'SOLD'),
    2: ('the phone, reachable: P2 p2-old-phone saved; no dialog',
        'merged by the first look, 29 s after the press on Save: step a and P2 the phone\'s', 'the same file'),
    3: ('the desktop, reachable: step b: X1 deleted with its record, DZ, Q1 q1-desktop at 2026-11-01T18:00Z',
        'turn 2\'s file with step b', 'turn 2\'s file'),
    4: (('the phone, the server stopped: Q1, Q2, Q3 saved; no dialog, no message (the events: the entry\'s keyboard '
         'notification only)'), 'turn 3\'s file', 'the phone\'s three passwords, nothing of step b'),
    5: (('the desktop, stopped for the phone (the file changed on its disk): step c: Q2 q2-desktop an hour after the '
         'phone\'s edit, Q3 q3-desktop at the phone\'s edit\'s second'), 'SNEW (turn 3\'s file with step c)', 'as turn 4'),
    6: ('the phone, stopped: phone-new added and saved; no dialog, no message', 'SNEW',
        'the phone\'s copy (phone-before-sync)'),
    7: (('then, started: 60 s watched, nothing pressed; nothing shown; the server SNEW: no synchronization started '
         'by itself; the cache unchanged'), '', ''),
    8: ('then, reachable: More options, Synchronize database...; no dialog', 'a merge', 'the same file'),
}


def turn(x, n, col):
    t = ADV
    lg = x.log(t)

    def d(name):
        return x.dump(t, name)
    sold = x.base('SOLD')
    if n == 1:
        if col == 'done':
            a_in, a = d('desk-a-in'), d('desk-a')
            return check(a_in.sha == sold.sha and changed(a_in, a) == {'KG3', 'NewKey', 'P1'} and
                         a.pw('P1')[0] == 'p1-desktop' and a.has(r'^E KG3 S KPG\.Revoked\.c2 '), 'step a on SOLD',
                         f'changed {changed(a_in, a)}')
        if col == 'server':
            s = d('server-turn-1')
            return check(s.sha == d('desk-a').sha and changed(sold, s) == {'KG3', 'NewKey', 'P1'}, 'SOLD with step a')
        return check(d('cache-turn-1').sha == sold.sha, 'the cache SOLD')
    if n == 2:
        if col == 'done':
            o = lg.outcomes('Merge.changes')
            save = lg.tapped('Save', lg.step(r'include k2a-sy-pw-P2\.flow$'))
            return check(save > 0 and lg.step(r'host sh \S+/server\.sh stop$') > save and o and not o[0][1] and
                         not lg.merge_dialogs(), 'P2 saved while the server was reachable; no dialog')
        if col == 'server':
            save = lg.tapped('Save', lg.step(r'include k2a-sy-pw-P2\.flow$'))
            w = lg.watch('turn-2')
            s = d('server-turn-2')
            gap = after(lg.time(save), w[0]['t']) if w else -1
            return check(w and whole(gap) == 29 and w[0]['server'] == s.sha[:12] == w[0]['version'][:12] and
                         changed(sold, s) == {'KG3', 'NewKey', 'P1', 'P2'} and s.pw('P2')[0] == PHONE['P2'],
                         f'merged at the first look, {gap:.1f} s after the press on Save', f'{gap:.1f} s, {w[:1]}')
        return check(d('cache-turn-2').sha == d('server-turn-2').sha, 'the same file')
    if n == 3:
        if col == 'done':
            b_in, b = d('desk-b-in'), d('desk-b')
            return check(b_in.sha == d('server-turn-2').sha and changed(b_in, b) == {'DZ', 'X1', 'Q1'} and
                         b.pw('Q1')[0] == 'q1-desktop' and b.modified('Q1') == '2026-11-01T18:00:00Z',
                         'step b on turn 2\'s file', f'changed {changed(b_in, b)}')
        if col == 'server':
            return check(d('server-turn-3').sha == d('desk-b').sha, 'turn 2\'s file with step b')
        return check(d('cache-turn-3').sha == d('server-turn-2').sha, 'turn 2\'s file')
    if n == 4:
        if col == 'done':
            stop = lg.step(r'host sh \S+/server\.sh stop$')
            saves = [lg.step(r'include k2a-sy-pw-' + a + r'-offline\.flow$') for a in ('Q1', 'Q2', 'Q3')]
            ev = [lg.events('save-' + a) for a in ('Q1', 'Q2', 'Q3')]
            quiet = all(len(e) == 2 and f'Text: [{a}: Entry is available through KP2A Keyboard]' in e[0] and
                        'TYPE_WINDOW_STATE_CHANGED' in e[1] for a, e in zip(('Q1', 'Q2', 'Q3'), ev, strict=True))
            nrec = [r['title'] for r in lg.notif('turn-4')]
            return check(0 < stop < saves[0] < saves[1] < saves[2] and quiet and nrec == ['Q3', 'Keepass2Android'] and
                         not lg.merge_dialogs(), 'stopped; Q1, Q2, Q3 saved; the keyboard notification only',
                         f'events {ev}, notifications {nrec}')
        if col == 'server':
            return check(d('server-turn-4').sha == d('server-turn-3').sha, 'turn 3\'s file')
        c = d('cache-turn-4')
        return check(all(c.pw(a)[0] == PHONE[a] for a in ('Q1', 'Q2', 'Q3')) and not item(c, 'DZ') and
                     c.has(r'^E X1 parent ') and 'q1-desktop' not in c.pw('Q1')[1], 'the phone\'s three, nothing of b')
    if n == 5:
        if col == 'done':
            c_in, c, pb = d('desk-c-in'), d('desk-c'), d('phone-before-c')
            stop, start = lg.step(r'host sh \S+/server\.sh stop$'), lg.step(r'host sh \S+/server\.sh start$')
            step = lg.step(r'host sh \S+/deskstep\.sh \S+ \S+ c$')
            q2 = when(c.modified('Q2')) - when(pb.modified('Q2'))
            return check(stop < step < start and c_in.sha == d('server-turn-4').sha and
                         changed(c_in, c) == {'Q2', 'Q3'} and c.pw('Q2')[0] == 'q2-desktop' and
                         c.pw('Q3')[0] == 'q3-desktop' and q2 == timedelta(hours=1) and
                         c.modified('Q3') == pb.modified('Q3') and pb.sha == d('cache-turn-4').sha,
                         'step c while stopped: Q2 an hour after the phone\'s edit, Q3 at its second',
                         f'changed {changed(c_in, c)}, Q2 {q2}')
        if col == 'server':
            return check(d('server-turn-5').sha == d('SNEW').sha == d('desk-c').sha, 'SNEW')
        return check(d('cache-turn-5').sha == d('cache-turn-4').sha, 'as turn 4')
    if n == 6:
        if col == 'done':
            ev = lg.events('save-new')
            nrec = [r['title'] for r in lg.notif('turn-6')]
            return check(lg.step(r'text phone-new$') > lg.step(r'host sh \S+/deskstep\.sh \S+ \S+ c$') and
                         ev and all('TYPE_WINDOW_STATE_CHANGED' in e for e in ev) and
                         nrec == ['Q3', 'Keepass2Android'], 'phone-new saved; nothing shown', f'{ev} {nrec}')
        if col == 'server':
            keep = lg.find(r'\| kept SNEW\.kdbx sha256 (\w+)$')
            return check(keep > lg.step(r'text phone-new$') and lg.lines[keep].endswith(d('SNEW').sha), 'SNEW')
        pbs = d('phone-before-sync')
        return check(item(pbs, 'NP') and changed(d('cache-turn-5'), pbs) == {'NP'}, 'the phone\'s copy with phone-new')
    if n == 7:
        ws = lg.watch('server-back')
        start = lg.step(r'host sh \S+/server\.sh start$')
        ok = (start > 0 and lg.step(r'host sh \S+/watch\.sh \S+ 60 server-back$') > start and len(ws) == 1 and
              ws[0]['server'] == d('SNEW').sha[:12] and ws[0]['version'] == d('phone-before-sync').sha)
        return check(ok, 'started; 60 s, one watch line: the server SNEW, the cache the phone\'s copy', f'{ws}')
    if col == 'done':
        o = lg.outcomes('Merge.changes')
        return check(lg.step(r'tap \^Synchronize\.database', lg.step(r'include k2a-sy-sync\.flow$')) > 0 and o and
                     not o[-1][1] and not lg.merge_dialogs(), 'Synchronize database...; no dialog')
    if col == 'server':
        return merged(d('server'), t, 'phone/hist', 'desk/hist', 'phone/hist', True)
    return check(d('cache').sha == d('server').sha, 'the same file')


for _n, _texts in TURN_TEXT.items():
    def _make_turn(n, texts):
        for col, text in zip(('done', 'server', 'cache'), texts, strict=True):
            if n == 7 and col != 'done':
                continue

            def _make(col, text):
                @claim(f'4-turn-{n}-{col}', f'4, turn {n if n < 7 else "then"}, {col}', text)
                def _(x):
                    return turn(x, n, col)
            _make(col, text)
    _make_turn(_n, _texts)


ITEMS = [('KG3', 'the write-once KPG. entry (turn 1)', 'yes', 'yes / yes'),
         ('NewKey', 'KPG.NewKey (turn 1)', 'yes (per-key time dropped)', 'yes / yes'),
         ('DZ', 'DZ, a deletion record naming no entry (turn 3)', 'yes', 'yes / yes'),
         ('X1', 'X1 deleted with its record (turn 3)', 'yes', 'yes / yes'),
         ('P1', 'P1, only the desktop', 'p1-desktop', 'the same / the same'),
         ('P2', 'P2, only the phone', 'p2-old-phone', 'the same / the same'),
         ('Q1', 'Q1, both, the desktop\'s older', 'the phone\'s current, the desktop\'s in history', 'the same / the same'),
         ('Q2', 'Q2, both, the desktop\'s newer', 'the desktop\'s current, the phone\'s in history', 'the same / the same'),
         ('Q3', 'Q3, both, equal second', 'the phone\'s current, the desktop\'s in history',
          'the desktop\'s only / the phone\'s only'),
         ('NP', 'phone-new (turn 6)', 'yes', 'yes / yes'),
         ('KG12', 'KG1, KG2', 'yes', 'yes / yes')]


def item_value(d, name):
    if name in ('KG3', 'NewKey', 'DZ', 'X1', 'NP'):
        return item(d, name)
    if name == 'KG12':
        return d.has(r'^E KG1 parent KG ') and d.has(r'^E KG2 parent KG ')
    return d.pw(name)


def item_cell(d, name, want):
    v = item_value(d, name)
    if name in ('P1', 'P2'):
        return v[0] == {'P1': DESK['P1'], 'P2': PHONE['P2']}[name]
    if name == 'Q1':
        return v[0] == PHONE['Q1'] and DESK['Q1'] in v[1]
    if name == 'Q2':
        return v[0] == DESK['Q2'] and PHONE['Q2'] in v[1]
    if name == 'Q3':
        if want == 'phone/hist':
            return v[0] == PHONE['Q3'] and DESK['Q3'] in v[1]
        side = DESK['Q3'] if want == 'desk only' else PHONE['Q3']
        other = PHONE['Q3'] if want == 'desk only' else DESK['Q3']
        return v[0] == side and other not in v[1]
    if name == 'NewKey':
        return v and d.get(r'^M CD KPG\.NewKey ')[0].endswith('@none')
    return bool(v)


for _name, _what, _final, _kp in ITEMS:
    def _make_item(name, what, final, kp):
        @claim(f'4-item-{name}', f'4, the final file, {what}', f'{final}; KeePass 2.62\'s Synchronize: {kp}')
        def _(x):
            s = x.dump(ADV, 'server')
            po, so = x.dump(ADV, 'keepass-sync/kp-phone-open'), x.dump(ADV, 'keepass-sync/kp-snew-open')
            if name == 'Q3':
                ok = (item_cell(s, name, 'phone/hist') and item_cell(po, name, 'desk only') and
                      item_cell(so, name, 'phone only'))
            elif name == 'NewKey':
                ok = item_cell(s, name, None) and item(po, name) and item(so, name)
            else:
                ok = all(item_cell(d, name, None) for d in (s, po, so))
            return check(ok, f'{name}: {item_value(s, name)}', f'{name}: server {item_value(s, name)}, KeePass '
                         f'{item_value(po, name)} / {item_value(so, name)}')
    _make_item(_name, _what, _final, _kp)


def expect_lines(d):
    return [y for y in d.lines if 't.accessed' not in y and not y.startswith('M CD')]


@claim('4-expect', '4, after the table', 'against KeePass\'s result opened on the phone\'s copy (access times and the '
       'database\'s custom data times left out) the final file differs in two entries only: Q3, and P2 with one more '
       'history item, a copy of its own current version (p2-old-phone at the phone\'s edit\'s time)')
def _(x):
    s, po = x.dump(ADV, 'server'), x.dump(ADV, 'keepass-sync/kp-phone-open')
    a, b = Counter(expect_lines(po)), Counter(expect_lines(s))
    diff = list((a - b).elements()) + list((b - a).elements())
    ents = {re.match(r'^E (\S+) ', y).group(1) if y.startswith('E ') else y for y in diff}
    p2_new = [re.search(r'^E P2 (H\S+) ', y).group(1) for y in (b - a).elements() if y.startswith('E P2 H')]
    hist = sorted(set(p2_new))
    stated = [re.search(r'(\d+) lines differ', y).group(1) for y in read(os.path.join(x.root, 'logs', 'expect-adv-r1.txt'))
              if 'kp-phone-open against' in y]
    return all_of(check(ents == {'P2', 'Q3'}, f'{len(diff)} lines differ, all of P2 and Q3', f'differs: {sorted(ents)}'),
                  check(len(hist) == 1 and f'E P2 {hist[0]} S Password p=1 "p2-old-phone"' in b and
                        hist[0][1:] == s.modified('P2'), f'P2\'s extra history item {hist[:1]}, p2-old-phone, at its '
                        'own edit\'s time', f'P2 extra {hist}'),
                  check(stated == [str(len(diff))], f'expect-adv-r1.txt: {stated} lines', f'stated {stated}, {len(diff)}'))


@claim('4-format', '4, after the table', 'the final file is KDBX 4.0 with the per-key time of the database\'s custom '
       'data dropped')
def _(x):
    s = x.dump(ADV, 'server')
    return check(s.has(r'^F version 4\.0$') and all(y.endswith('@none') for y in s.get(r'^M CD ')), 'KDBX 4.0, @none')


# ------------------------------------------------------------------ 5 SFTP

@claim('5-open', '5, opening', 'Open file..., "SFTP (SSH File Transfer)", "Enter SFTP login data:" (host, port, user, '
       'password, initial directory /), OK; two questions, the host\'s authenticity and the missing known_hosts, '
       '[No] [Yes], both answered Yes; the file listed; the password screen naming sftp://kpg@10.0.2.2/kpg-<run>.kdbx; '
       'preferences A')
def _(x):
    def one(t):
        lg = x.log(t)
        login = lg.find(r"id=alertTitle\s+text='Enter SFTP login data:'")
        ids = {m.group(1) for m in (re.search(r'id=(sftp_\w+)\s', y) for y in lg.lines[login:login + 20]) if m}
        qs = [i for i in lg.all(r"\]\s+dialog alertTitle: 'Keepass2Android'$") if 'message' in lg.dialog_text(i)]
        texts = [re.sub(r'SHA256:\S+?\.\\n', 'SHA256:<fingerprint>.\\\\n', lg.dialog_text(i)['message']) for i in qs]
        yes = [lg.find(r"\]\s+(maybe )?tapped \(\d+, \d+\) 'Yes'$", i) for i in qs]
        nxt = [*qs[1:], len(lg.lines)]
        name = lg.find(r"id=filename\s+text='sftp://kpg@10\.0\.2\.2/kpg-" + re.escape(t) + r"\.kdbx'")
        return check(lg.step(r'tap \^SFTP\.\.SSH\.File\.Transfer\.\$') >= 0 and login > 0 and
                     ids >= {'sftp_host', 'sftp_port', 'sftp_user', 'sftp_password', 'sftp_initial_dir'} and
                     lg.find(r"id=sftp_initial_dir\s+text='/'", login) > 0 and texts == [HOST_KEY, KNOWN_HOSTS] and
                     all(lg.dialog_text(i).get('button2') == 'No' and lg.dialog_text(i).get('button1') == 'Yes'
                         for i in qs) and all(i < y < n for i, y, n in zip(qs, yes, nxt, strict=True)) and
                     lg.step(r'tap \^kpg-' + re.escape(t) + r'\.kdbx\$') > 0 and name > 0 and
                     lg.prefs('set A') == {'permit_cleartext_traffic': 'true'}, '', f'{t}: {texts}, {ids}')
    return each(list(SFTP.values()), one, 'both runs')


@claim('5-2-runs', '5, case 2, counted runs', '1')
def _(x):
    return check(x.log(SFTP['2']).rc().startswith('### flow rc=0') and not x.log(SFTP['2']).failed(), '1 run')


@claim('5-2-showed', '5, case 2, what the program showed', 'no dialog; afterwards KeePassGate listed KPG revocation (the '
       'server\'s)')
def _(x):
    lg = x.log(SFTP['2'])
    i = lg.step(r'log entries listed in KeePassGate follow$')
    return check(not lg.merge_dialogs() and not any(o[1] for o in lg.outcomes('Merge.changes')) and
                 'KPG revocation' in lg.listed(i, lg.step(r'key BACK$', i)), 'no dialog; KPG revocation listed')


@claim('5-2-server', '5, case 2, server afterwards', 'SNEW-fixed byte for byte, unchanged')
def _(x):
    lg = x.log(SFTP['2'])
    a, b = lg.stat('before-sync'), lg.stat('after-sync')
    return check(x.dump(SFTP['2'], 'server').sha == x.base('SNEW-fixed').sha and a and b and a['sha'] == b['sha'] and
                 a['mtime'] == b['mtime'], 'SNEW-fixed, its time unchanged')


@claim('5-2-cache', '5, case 2, cache afterwards', 'SOLD, its .version and .baseversion SOLD\'s hash, in '
       'no_backup/OfflineCache/; the local backup copy (no_backup/sftpkpg@10.0.2.2kpg-<run>.kdbx) rewritten as SNEW-fixed')
def _(x):
    t = SFTP['2']
    lg = x.log(t)
    vers = lg.versions(lg.find(r'^server \S+ at end: '))
    return check(x.dump(t, 'cache').sha == x.base('SOLD').sha and vers == [(x.base('SOLD').sha,) * 2] and
                 lg.find(r'^pulled /data/data/keepass2android\.keepass2android/no_backup/OfflineCache/[0-9A-F]{64}\.cache ') > 0
                 and lg.find(r'^pulled local backup sftpkpg@10\.0\.2\.2kpg-' + re.escape(t) + r'\.kdbx -> ') > 0 and
                 x.dump(t, 'cache-localbackup').sha == x.base('SNEW-fixed').sha, 'SOLD; versions SOLD; backup SNEW-fixed',
                 f'versions {vers}')


@claim('5-4-runs', '5, case 4, counted runs', '1')
def _(x):
    return check(x.log(SFTP['4']).rc().startswith('### flow rc=0') and not x.log(SFTP['4']).failed(), '1 run')


@claim('5-4-showed', '5, case 4, what the program showed', 'the four password edits and phone-new saved with no '
       'question; "Merge changes?" at "Synchronize cache copy with source"; nothing at Synchronize database... after it')
def _(x):
    lg = x.log(SFTP['4'])
    cache = lg.step(r'tap \^Work\.on\.internal\.cache\.only\$')
    saves = lg.all(r'flow:\d+ tap menu_save$')
    put = lg.step(r'host sh \S+/mksnew\.sh ')
    copy = lg.step(r'tap \^Synchronize\.cache\.copy\.with\.source\$')
    sync = lg.step(r'tap \^Synchronize\.database', copy)
    md = lg.merge_dialogs()
    return check(0 < cache < saves[0] and len([s for s in saves if s < put]) == 5 and
                 len(md) == 1 and copy < md[0] < sync and lg.is_merge_question(md[0]) and
                 lg.step(r'tap \^Yes,\.merge\$', md[0]) > md[0], 'five saves, the one question at the cache copy',
                 f'saves {len(saves)}, dialogs {md}')


@claim('5-4-server', '5, case 4, server afterwards', 'a merge: KG3, KPG.NewKey, DZ, X1 deleted with its record, P1 the '
       'desktop\'s, P2 and phone-new the phone\'s, Q1 the phone\'s with the desktop\'s in history, Q2 the desktop\'s with '
       'the phone\'s in history, Q3 (equal second) the phone\'s with the desktop\'s in history')
def _(x):
    return merged(x.dump(SFTP['4'], 'server'), SFTP['4'], 'phone/hist', 'desk/hist', 'phone/hist', True)


@claim('5-4-cache', '5, case 4, cache afterwards', 'the same file')
def _(x):
    return check(x.dump(SFTP['4'], 'cache').sha == x.dump(SFTP['4'], 'server').sha, 'the same file')


@claim('5-keepass', '5, after the table', 'KeePass\'s own Synchronize of the same two copies kept the same items, Q3 '
       'apart (one side whole, the arriving copy\'s)')
def _(x):
    t = SFTP['4']
    s = x.dump(t, 'server')
    po, so = x.dump(t, 'keepass-sync/kp-phone-open'), x.dump(t, 'keepass-sync/kp-snew-open')
    out = []
    for name in ('KG3', 'NewKey', 'DZ', 'X1', 'NP', 'KG12', 'P1', 'P2', 'Q1', 'Q2'):
        if name == 'NewKey':
            # Only Keepass2Android's write drops the per-key time; KeePass keeps the time it was given.
            out.append(check(item_cell(s, name, None) and item(po, name) and item(so, name), '', name))
            continue
        out.append(check(all(item_cell(d, name, None) for d in (s, po, so)), '', name))
    out.append(check(item_cell(po, 'Q3', 'desk only') and item_cell(so, 'Q3', 'phone only'), 'Q3: the arriving copy\'s'))
    return all_of(*out)


@claim('5-totals', '5, after the table', '1 + 1 = 2 counted runs')
def _(x):
    return each(list(SFTP.values()), lambda t: check(x.log(t).rc().startswith('### flow rc=0'), '', t), '2 runs')


# ------------------------------------------------------------------ 7 not run, and why

@claim('7-question-stands', '7, a second save while the question stands', 'BACK left the dialog in all four off runs, and '
       'after a restart the open raised it again before the group list could be reached, 4 runs of 4')
def _(x):
    return each(ALL_OFF, lambda t: off_question_left(x, t), '4 of 4')


@claim('7-screen-off', '7, a long time with the screen off', 'the screen off for about 60 s per run')
def _(x):
    out = []
    for t in OFF['d'] + ON['d']:
        lg = x.log(t)
        a, b = lg.step(r'key SLEEP$'), lg.step(r'key WAKEUP$')
        gap = after(lg.time(a), lg.time(b))
        out.append(check(48 <= gap <= 72, f'{t} {gap:.0f} s', f'{t}: {gap:.0f} s'))
    return all_of(*out)


@claim('7-crash-once', '7, a crash\'s reproduction', 'the race seen once in 7 runs that merged without a question')
def _(x):
    gone = [t for t in ALL_ON if not x.log(t).device('unattended')['pid'] or not x.log(t).device('on-return')['pid']]
    return check(gone == [CRASHED] and len(ALL_ON) == 7, '1 of 7', f'gone {gone}')


# ------------------------------------------------------------------ 8 what the setting loses

@claim('8-no-question', '8', 'with the setting on, no "Merge changes?" question in any of the 8 runs that had it, 7 in '
       'section 2 and 1 in section 4; every such run showed and stored "Synchronize in background" on')
def _(x):
    return each([*ALL_ON, ADV], lambda t: all_of(no_merge_question(x, t),
                                                 check(screen_shown_on(x.log(t)), '', f'{t}: the screen')), '8 runs')


@claim('8-merged', '8', 'every synchronization that met a changed server\'s file merged, and nothing KeePass\'s own '
       'Synchronize of the same two copies keeps was missing')
def _(x):
    out = [merged(x.dump(t, 'server-unattended' if t[3] != 'c' else 'server-after-return'), t) for t in ALL_ON]
    for t in (ADV, SFTP['4']):
        s = x.dump(t, 'server')
        for k in ('kp-phone-open', 'kp-snew-open'):
            kp = x.dump(t, 'keepass-sync/' + k)
            for name in ('KG3', 'NewKey', 'DZ', 'X1', 'NP'):
                out.append(check(not item(kp, name) or item(s, name), '', f'{t} {k}: {name}'))
            for alias in ('P1', 'P2', 'Q1', 'Q2', 'Q3'):
                kv, sv = kp.pw(alias), s.pw(alias)
                out.append(check({kv[0], *kv[1]} <= {sv[0], *sv[1]}, '', f'{t} {k}: {alias} {kv} not in {sv}'))
    return all_of(*out, check(True, '7 runs merged; 2 runs held to KeePass in both directions'))


@claim('8-offline', '8', 'a phone\'s own change made while the server is unreachable waits in its cache with no '
       'question, message or notification (turns 4 and 6), and no synchronization starts when the server is back (60 s)')
def _(x):
    return all_of(turn(x, 4, 'done'), turn(x, 6, 'done'), turn(x, 4, 'server'), turn(x, 7, 'done'))


def main(argv):
    root = RECORDED
    if '--root' in argv:
        root = os.path.abspath(argv[argv.index('--root') + 1])
    x = Ctx(root)
    bad = []
    for cid, where, text, fn in CLAIMS:
        try:
            ok, note = fn(x)
        except (OSError, IndexError, ValueError, AttributeError, TypeError, KeyError, StopIteration) as e:
            ok, note = False, f'cannot check: {type(e).__name__}: {e}'
        ok = bool(ok)
        if not ok:
            bad.append(cid)
        print(f"{'holds' if ok else 'DOES NOT HOLD':<15} {cid:<26} {text[:150]}")
        if not ok or '-v' in argv:
            print(f"{'':15} {str(note)[:400]}")
    unexpected = set(bad) - KNOWN
    missing = KNOWN - set(bad)
    print(f"== {len(CLAIMS)} claims, {len(CLAIMS) - len(bad)} hold, {len(bad)} do not: {', '.join(bad) or 'none'}")
    if unexpected or missing:
        print(f'== UNEXPECTED: {sorted(unexpected)}; listed in KNOWN but held: {sorted(missing)}')
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
