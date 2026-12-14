"""Holds every table of `papers\\ground\\measured-k2a-background.md` to the ground.

What is checked is what the emulator's cases left under `ground\\k2a-background\\`: the dumps of the
two given copies, of the server's file and the cache at each named point of a run, of the desktop's
turns, of the phone's copy before a synchronize, of the run's own SNEW and of KeePass's own
Synchronize, the diffs beside them, the verdict lines, the step logs with their watch, notification,
device, preference and dialog lines, the device logs' exceptions (`<run>.logcat.txt`) and the
servers' logs; beside them the repeats, laid out the same way under
`ground\\repeats\\k2a-background\\`, the watched repeats with what was watched beside each step log
(`<run>.inst.txt`, `scripts\\probe\\bginst.py`), rclone's race measured without the emulator
(`scripts\\probe\\recorded\\idlerace.txt`), and the sessions' run logs,
`ground\\sessions\\<session>.log`, with the program's pin and every case's outcome and times. Each
claim below is one cell of a table,
or one number of the prose around it, named by its section and case; the check states it over the
lines that decide it, prints `holds` or `DOES NOT HOLD` with those lines, and exits 0 when exactly
the claims listed in `scripts\\expect\\k2a-background.txt` do not hold.

Every item of the synchronize pair is read off a dump the way `sverdict.sh` reads it: an entry is
there when its `parent` line is, a password is the current `S Password` line, and "in history" is
an `H<time> S Password` line holding the other side's value. Three readings are this checker's, not
the paper's, and are applied everywhere:

- a time is the difference of two time stamps of the step log, rounded to the whole second as the
  paper writes its times: from the event's own line (a press by its `tapped` line, the thaw by the
  line `server thawed` that `rclone.sh` prints) to the first `watch` line that shows the change.
  `watch.sh` polls every 2 s and logs a line only when something changed, so the change happened
  between that line and the line before it; "within N s" holds when the line showing it is at most
  N s after the event, and the ground places a change no closer than its poll;
- "a merge" is a server's file that holds every item of the desktop's (KG3, `KPG.NewKey`, DZ, X1
  deleted with its record, P1, and Q1, Q2 and Q3 as the case gives them) and P2 the phone's;
- "the phone's copy" is a file that holds P2 `p2-old-phone` and none of the desktop's items, current
  or in history.

With `--root` another background part is read in the ground's place, and its repeats from
`<root>\\..\\repeats\\k2a-background\\` unless `--repeats` names them.

    uv run --no-project python -I -X utf8 spikes\\storage\\android\\checks\\k2a_background.py [-v] [--root <dir>]
        [--repeats <dir>]
"""
# cspell:ignore amcoff amcon deskstep sverdict sverdicts baseversion OfflineCache nexuslauncher
# cspell:ignore wakefulness sftpkpg norec rclone hostkey cancelsync noredact logcat notif notifs
# cspell:ignore nrec pids Uuids bgmon bginst tcpdump wlan syns idlerace
import os
import re
import sys
from collections import Counter
from datetime import UTC, datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import expected

GROUND = os.path.join(HERE, '..', 'ground', 'k2a-background')
BATCHES = os.path.join(HERE, '..', 'scripts', 'batches')
K2A_APK = '5c446a4fff3ac3fe29b07724dff59e756738eb1fd6611281cd594e421817891d'
# The server's log and the device log print the local time, an hour ahead of UTC.
LOCAL = timedelta(hours=1)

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
# The accessibility events of a save with the server out of reach: the entry's notification, the
# program's window, and the progress window, its package named or not.
NOTE = ('TYPE_NOTIFICATION_STATE_CHANGED PackageName: keepass2android.keepass2android Text: [{}: Entry is available '
        'through KP2A Keyboard]')
WINDOW = 'TYPE_WINDOW_STATE_CHANGED PackageName: keepass2android.keepass2android Text: [Keepass2Android]'
WORKING = re.compile(r'^TYPE_WINDOW_STATE_CHANGED PackageName: (keepass2android\.keepass2android)? ?Text: \[Working' +
                     chr(0x2026) + r'\]$')

# The runs, as the batch files and each log's first line name them.
OFF = {'a': ['bg-a-amcoff-r1'], 'b': ['bg-b-amcoff-r1'], 'c': ['bg-c-amcoff-r1'], 'd': ['bg-d-amcoff-r1']}
ON = {'a': ['bg-a-amcon-r1'], 'b': ['bg-b-amcon-r1', 'bg-b-amcon-r2'], 'c': ['bg-c-amcon-r1'],
      'd': ['bg-d-amcon-r1', 'bg-d-amcon-r2', 'bg-d-amcon-r3']}
ALL_OFF = [t for s in 'abcd' for t in OFF[s]]
ALL_ON = [t for s in 'abcd' for t in ON[s]]
SECTION2 = ALL_OFF + ALL_ON
# State b with the setting off: its synchronization never reached the server, and no question stood
# on return; in the other off runs the question stood.
B_OFF = 'bg-b-amcoff-r1'
STOOD = [t for t in ALL_OFF if t != B_OFF]
# State b with the setting off 42 times more: twice in session g6 (k2a-bg-off.txt), eight times in
# g7 (k2a-bg-off-cause.txt), sixteen in g9 (k2a-bg-off-silent.txt, k2a-bg-off-silent-more.txt), two
# of those again in g10, and sixteen with Windows' page combining on: six in g14
# (k2a-bg-off-combining.txt), the two it did not run in g15 (k2a-bg-off-combining-again.txt), and
# eight more with each load plain, four in g15 (k2a-bg-off-combining-plain.txt) and the four it did
# not run in g16 (k2a-bg-off-combining-plain-again.txt); the 40 watched beside the harness. r3 as
# B_OFF; the other 41 with the synchronization at the server and the question standing, as the
# other off runs.
B_WATCHED = [f'bg-b-amcoff-r{n}' for n in range(4, 44)]
# The two a pass of the watch came during in g9, run again in g10 (k2a-bg-off-pass-again.txt); the
# ground keeps g9's step log of each as <tag>.log.g9.
B_PASS = ['bg-b-amcoff-r20', 'bg-b-amcoff-r26']
# The sixteen with page combining on, where a pass during a case is the condition under test and
# not run again: eight with the load after a pass warmed, eight with every load plain (WARM=off).
# The ground keeps g14's step log of r34, which ended before its steps, as <tag>.log.g14.
B_COMBINING = B_WATCHED[24:40]
B_WARMED, B_PLAIN = B_COMBINING[:8], B_COMBINING[8:]
B_REPEATS = ['bg-b-amcoff-r2', 'bg-b-amcoff-r3', *B_WATCHED]
B_NO_QUESTION = ['bg-b-amcoff-r3']
B_STOOD = [t for t in B_REPEATS if t not in B_NO_QUESTION]
# The watched runs: the server answered the request waiting on the open's connection at the thaw,
# or reset that connection and the program sent the request again on a new one.
B_ANSWERED = [f'bg-b-amcoff-r{n}' for n in (5, 6, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19, 20, 21, 23, 24, 25,
                                            29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 43)]
B_RESET = [f'bg-b-amcoff-r{n}' for n in (4, 7, 10, 15, 22, 26, 27, 28, 42)]
# The watched runs where the server's answer at the thaw reached the device 1.5 s and more after it
# left the server, all with page combining on; the program's request with its credentials, which
# the server's log holds, came as late.
B_LATE = [f'bg-b-amcoff-r{n}' for n in (29, 36, 38, 40, 41)]
# The run whose device log holds the race's exception.
CAUGHT = 'bg-b-amcon-r2'
CANCEL = {'A': 'cancel-A-r1', 'B': 'cancel-B-r1'}
ADV = 'adv-r1'
SFTP = {'2': 'sftp-s2-r1', '4': 'sftp-s4-merge-r1'}
COUNTED = [*SECTION2, CANCEL['A'], CANCEL['B'], ADV, SFTP['2'], SFTP['4']]
NOT_COUNTED = ['sftp-s2-r1-hostkey', 'sftp-s4-merge-r1-hostkey']
# The repeats, in the ground's repeats\, each with the counted run whose pace it runs at.
C_REPEATS = ['bg-c-amcon-r2', 'bg-c-amcon-r3']
D_REPEATS = [f'bg-d-amcon-r{n}' for n in range(4, 14)]
ADV_REPEATS = [f'adv-r{n}' for n in range(2, 8)]
REPEATS = C_REPEATS + ADV_REPEATS + D_REPEATS + B_REPEATS
ON_REPEATS = C_REPEATS + ADV_REPEATS + D_REPEATS
PACE_OF = dict({t: 'bg-c-amcon-r1' for t in C_REPEATS}, **{t: 'bg-d-amcon-r2' for t in D_REPEATS},
               **{t: ADV for t in ADV_REPEATS}, **{t: B_OFF for t in B_REPEATS})
# The sessions the cases ran in, by batch: (session, batch, cases, UTC from, UTC to, shortest,
# longest).
SESSIONS = [('g4', 'k2a-background', SECTION2 + list(CANCEL.values()), '06:21', '07:54', 269.1, 516.2),
            ('g4', 'k2a-bg-restart', C_REPEATS, '08:01', '08:17', 484.9, 492.1),
            ('g5', 'k2a-desk', [ADV], '09:10', '09:22', 701.1, 701.1),
            ('g5', 'k2a-sftp', NOT_COUNTED + list(SFTP.values()), '09:22', '09:42', 152.7, 626.5),
            ('g5', 'k2a-race', ADV_REPEATS[:3] + D_REPEATS[:5], '09:42', '10:53', 410.2, 721.0),
            ('g6', 'k2a-bg-off', B_REPEATS[:2], '14:58', '15:14', 470.6, 499.3),
            ('g7', 'k2a-bg-off-cause', B_WATCHED[:8], '20:37', '21:39', 464.8, 475.3),
            ('g9', 'k2a-bg-off-silent', B_WATCHED[8:16], '09:16', '10:19', 465.5, 475.7),
            ('g9', 'k2a-race-again', ADV_REPEATS[3:] + D_REPEATS[5:], '10:19', '11:27', 409.9, 686.6),
            ('g9', 'k2a-bg-off-silent-more', B_WATCHED[16:24], '11:27', '12:30', 465.9, 474.8),
            ('g10', 'k2a-bg-off-pass-again', B_PASS, '12:33', '12:49', 469.5, 476.3),
            ('g14', 'k2a-bg-off-combining', B_WARMED[:6], '07:56', '08:44', 471.2, 480.1),
            ('g15', 'k2a-bg-off-combining-again', B_WARMED[6:], '09:07', '09:23', 472.2, 476.3),
            ('g15', 'k2a-bg-off-combining-plain', B_PLAIN[:4], '09:23', '09:55', 468.0, 487.9),
            ('g16', 'k2a-bg-off-combining-plain-again', B_PLAIN[4:], '10:39', '11:11', 467.4, 498.0)]
# The sessions' run logs, beside the part; a case a later session ran again is read from the later.
SESSION_LOGS = ('g4', 'g5', 'g6', 'g7', 'g9', 'g10', 'g14', 'g15', 'g16')
STATE_ROUTINE = {'a': 'k2a-bg-a', 'b': 'k2a-bg-b', 'c': 'k2a-bg-c', 'd': 'k2a-bg-d'}
ON_POINTS = ['unattended', 'after-return', 'second-save', '']
STAMP = '%Y-%m-%dT%H:%M:%S.%f'


def off_points(t):
    """The named points of an off run: a run where the question stood keeps `question-left`, the run
    where it did not keeps its second save."""
    if t == B_OFF or t in B_NO_QUESTION:
        return ['unattended', 'after-return', 'second-save', '']
    return ['unattended', 'question-left', 'after-return', '']


def read(path):
    with open(path, encoding='utf-8') as fh:
        return [x.rstrip('\r\n') for x in fh]


def when(text):
    return datetime.fromisoformat(text)


def as_watched(sha):
    """A hash as `watch.sh` logs a cache version file: Keepass2Android writes it in capitals, and the
    expression that cuts the server's hash to 12 digits cuts a run of more than 12 decimal digits in
    it to 12 as well (bg-b-amcoff-r32 and r33)."""
    return re.sub(r'(\d{12})\d+', r'\1', sha.lower())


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
    """Whether a dump holds an addition of the desktop's, or the phone's new entry."""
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
        return self.find(r'^\[[^]]+\] \S+:\d+ ' + rx, start)

    def time(self, i):
        m = re.match(r'^\[(\S+)\]', self.lines[i])
        return when(m.group(1))

    def rc(self):
        got = [x for x in self.lines if x.startswith('### case rc=')]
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
        s = self.step(r'host sh \S+/rclone\.sh thaw$')
        return self.host_time('server thawed', s)

    def freeze(self):
        s = self.step(r'host sh \S+/rclone\.sh freeze$')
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
        """The program's notifications by notif.sh: each record's channel, flags, title, text and
        actions."""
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
    def __init__(self, root, repeats=None):
        self.root = root
        self.repeats = repeats or os.path.join(root, '..', 'repeats', 'k2a-background')
        self._rep = None
        self.cache = {}
        self.verdicts = {}
        for x in read(os.path.join(root, 'logs', 'sverdicts.txt')):
            m = re.match(r'^(\S+)/(\S+): (.*)$', x)
            if m:
                self.verdicts[(m.group(1), m.group(2))] = m.group(3)
        self.verdicts_nc = {}
        # A part without the attempts (the repeats' own) has no such file: their claims then do not
        # hold.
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

    @property
    def rep(self):
        """The repeats' part, read the same way."""
        if self._rep is None:
            self._rep = Ctx(self.repeats, self.repeats)
        return self._rep

    def session(self, name):
        """A session's run log, beside the part as the ground lays it out."""
        p = os.path.join(self.root, '..', 'sessions', name + '.log')
        if p not in self.cache:
            self.cache[p] = read(p)
        return self.cache[p]

    def logcat(self, run, not_counted=False):
        """The device log's exceptions a case kept beside its step log."""
        return read(os.path.join(self.root, 'logs', 'sync-not-counted' if not_counted else 'sync',
                                 run + '.logcat.txt'))

    def requests(self):
        """The WebDAV server's requests from its log: (UTC time, file, method)."""
        p = os.path.join(self.root, 'server', 'rclone.log')
        if p not in self.cache:
            out = []
            for y in read(p):
                m = re.match(r'^(\d{4}/\d\d/\d\d \d\d:\d\d:\d\d) INFO  : //(\S+): (\w+) from ', y)
                if m:
                    t = datetime.strptime(m.group(1), '%Y/%m/%d %H:%M:%S').replace(tzinfo=UTC) - LOCAL
                    out.append((t, m.group(2), m.group(3)))
            self.cache[p] = out
        return self.cache[p]

    def conns(self):
        """The WebDAV server's GET requests of a file with the client port of the connection each came
        on: (UTC time, file, port)."""
        key = os.path.join(self.root, 'server', 'rclone.log') + '#conns'
        if key not in self.cache:
            out = []
            for y in read(os.path.join(self.root, 'server', 'rclone.log')):
                m = re.match(r'^(\d{4}/\d\d/\d\d \d\d:\d\d:\d\d) INFO  : //(\S+): GET from 127\.0\.0\.1:(\d+)$', y)
                if m:
                    t = datetime.strptime(m.group(1), '%Y/%m/%d %H:%M:%S').replace(tzinfo=UTC) - LOCAL
                    out.append((t, m.group(2), m.group(3)))
            self.cache[key] = out
        return self.cache[key]

    def inst(self, run):
        """What bgmon.py and the packets kept of a watched run, by section."""
        p = os.path.join(self.root, 'logs', 'sync', run + '.inst.txt')
        if p not in self.cache:
            parts, name = {}, ''
            for y in read(p):
                if y.startswith('## '):
                    name = y[3:]
                    parts[name] = []
                elif name:
                    parts[name].append(y)
            self.cache[p] = parts
        return self.cache[p]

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


# ------------------------------------------------------------------ 1 how the runs are made

def case_lines(x, session):
    """A session's CASE lines by tag: (start, end, rc, seconds)."""
    out = {}
    for y in x.session(session):
        m = re.match(r'^CASE (\S+)Z \S+ (\S+): rc=(\d+), ([\d.]+) s: ', y)
        if m:
            end = datetime.strptime(m.group(1), STAMP)
            secs = float(m.group(4))
            out[m.group(2)] = (end - timedelta(seconds=secs), end, int(m.group(3)), secs)
    return out


def apk_block(lines, name):
    """The lines the APK check printed for one APK, below its `=== dl/<name>/` line."""
    out, inside = [], False
    for y in lines:
        if y.startswith('  === '):
            inside = y.startswith(f'  === dl/{name}/')
        elif inside and y.startswith('  '):
            out.append(y.strip())
        else:
            inside = False
    return out


@claim('1-installed', '1, the program', 'at the start of g4, g5, g6, g7, g9, g10, g14, g15 and g16 the installed '
       'package runs from the pinned file, 5c446a4f...891d, versionCode 254, versionName 1.15-r6; the pinned APK '
       'verifies, its one signer matching')
def _(x):
    out = []
    for g in SESSION_LOGS:
        s = x.session(g)
        b = apk_block(s, 'k2a-1.15-r6')
        out.append(check(f'keepass2android.keepass2android installed apk sha256 {K2A_APK} (the pinned file)' in s and
                         any(y.startswith('keepass2android.keepass2android installed: versionCode=254 ') and
                             y.endswith(' versionName=1.15-r6') for y in s) and
                         'Verifies' in b and 'Number of signers: 1' in b and 'SIGNER MATCH' in b,
                         '', f'{g}: {b[:3]}'))
    return all_of(*out, check(True, f'{", ".join(SESSION_LOGS)}: the installed APK the pinned file, 254, 1.15-r6, the '
                              'APK verified'))


@claim('1-version', '1, the program', 'version 1.15-r6 in every step log, counted, not counted and repeated')
def _(x):
    logs = [x.log(t) for t in COUNTED] + [x.nc_log(n) for n in NOT_COUNTED] + [x.rep.log(t) for t in REPEATS]
    return each(logs, lambda lg: check('(versionName=1.15-r6)' in lg.header(), '', os.path.basename(lg.path)),
                f'{len(logs)} logs name versionName=1.15-r6')


@claim('1-booted', '1, the program', 'the emulator, Android 11 (API 30) on emulator 37.2.13.0, booted in 66 s in g4, '
       '50 s in g5, 38 s in g6, 45 s in g7, 45 s in g9, 42 s in g10, 49 s in g14, 45 s in g15 and 46 s in g16; '
       'before the first case of g5 the harness started it again, cold')
def _(x):
    out = []
    for g, secs in (('g4', 66), ('g5', 50), ('g6', 38), ('g7', 45), ('g9', 45), ('g10', 42), ('g14', 49), ('g15', 45),
                    ('g16', 46)):
        s = x.session(g)
        got = [int(m.group(1)) for m in (re.search(r'^### \S+ booted after (\d+) s$', y) for y in s) if m]
        out.append(check(got == [secs] and any(y.startswith('android 11 api 30 ') for y in s) and
                         'emulator Android emulator version 37.2.13.0 (build_id 16740729) (CL:N/A)' in s,
                         f'{g}: booted after {got} s', f'{g}: booted after {got} s'))
    again = [y for y in x.session('g5') if 'did not answer before the load of ' in y and 'started again' in y]
    first = min(case_lines(x, 'g5').items(), key=lambda kv: kv[1][0])[0]
    out.append(check(len(again) == 1 and f' the load of {first}: ' in again[0], f'g5: {again[:1]}'))
    return all_of(*out)


@claim('1-sessions', '1, the sessions', 'g4 06:21 to 07:54, k2a-background.txt, the 13 of sections 2 and 3, 269.1 to '
       '516.2 s; g4 08:01 to 08:17, k2a-bg-restart.txt, 484.9 and 492.1 s; g5 09:10 to 09:22, k2a-desk.txt, 701.1 s; '
       'g5 09:22 to 09:42, k2a-sftp.txt, 152.7 to 626.5 s; g5 09:42 to 10:53, k2a-race.txt, 410.2 to 721.0 s; '
       'g6 14:58 to 15:14, k2a-bg-off.txt, 470.6 and 499.3 s; g7 20:37 to 21:39, k2a-bg-off-cause.txt, 464.8 to '
       '475.3 s; g9 09:16 to 10:19, k2a-bg-off-silent.txt, 465.5 to 475.7 s; g9 10:19 to 11:27, '
       'k2a-race-again.txt, 409.9 to 686.6 s; g9 11:27 to 12:30, k2a-bg-off-silent-more.txt, 465.9 to 474.8 s; '
       'g10 12:33 to 12:49, k2a-bg-off-pass-again.txt, 469.5 and 476.3 s; g14 07:56 to 08:44, '
       'k2a-bg-off-combining.txt, 471.2 to 480.1 s; g15 09:07 to 09:23, k2a-bg-off-combining-again.txt, 472.2 and '
       '476.3 s; g15 09:23 to 09:55, k2a-bg-off-combining-plain.txt, 468.0 to 487.9 s; g16 10:39 to 11:11, '
       'k2a-bg-off-combining-plain-again.txt, 467.4 to 498.0 s')
def _(x):
    out = []
    for g, batch, tags, begin, end, low, high in SESSIONS:
        c = case_lines(x, g)
        lines = [y.split() for y in read(os.path.join(BATCHES, batch + '.txt')) if y.strip() and not y.startswith('#')]
        listed = {y[3] for y in lines if len(y) > 3}
        missing = [t for t in tags if t not in c or t not in listed]
        if missing:
            return False, f'{g} {batch}: no CASE line or batch line for {missing}'
        b = min(c[t][0] for t in tags).strftime('%H:%M')
        e = max(c[t][1] for t in tags).strftime('%H:%M')
        secs = [c[t][3] for t in tags]
        out.append(check((b, e, min(secs), max(secs)) == (begin, end, low, high),
                         f'{g} {batch}: {b} to {e}, {min(secs):.1f} to {max(secs):.1f} s',
                         f'{g} {batch}: {b} to {e}, {min(secs):.1f} to {max(secs):.1f} s'))
    return all_of(*out)


@claim('1-pace', '1, the pace', 'every case at its pace, scripts\\pace\\k2a-background\\<case>.txt, a repeat at the '
       'pace of bg-b-amcoff-r1, bg-c-amcon-r1, bg-d-amcon-r2 or adv-r1')
def _(x):
    out = []
    logs = [(t, t, x.log(t)) for t in COUNTED] + [(t, t, x.nc_log(t)) for t in NOT_COUNTED] + \
        [(t, PACE_OF[t], x.rep.log(t)) for t in REPEATS]
    for t, name, lg in logs:
        paced = lg.find(rf'^paced to the steps of pace/k2a-background/{re.escape(name)}\.txt, \d+ steps$') >= 0
        out.append(check(paced and f' PACE=k2a-background/{name} ' in lg.header() + ' ' and
                         os.path.exists(os.path.join(BATCHES, '..', 'pace', 'k2a-background', name + '.txt')),
                         '', f'{t}: not paced to {name}'))
    return all_of(*out, check(True, f'{len(logs)} cases, each paced'))


@claim('1-hold', '1, holding the synchronization', 'every run of section 2 froze the server before the save and '
       'thawed it once the state was set; the server stopped 46 to 61 s, the save 19 to 31 s before the thaw')
def _(x):
    out, holds, saves = [], [], []
    for t in SECTION2:
        lg = x.log(t)
        fz, fi = lg.freeze()
        th, ti = lg.thaw()
        save = lg.step(r'tap menu_save$')
        state = lg.step(r'include ' + re.escape(STATE_ROUTINE[t[3]]) + '$')
        ok = fz is not None and th is not None and fi < save < state < ti
        out.append(check(ok, '', f'{t}: freeze {fi}, save {save}, state {state}, thaw {ti}'))
        if ok:
            holds.append(after(fz, th))
            saves.append(after(lg.time(save), th))
    span = (whole(min(holds)), whole(max(holds)), whole(min(saves)), whole(max(saves))) if holds else ()
    out.append(check(span == (46, 61, 19, 31), f'{len(SECTION2)} runs: stopped {min(holds):.1f} to {max(holds):.1f} s, '
                     f'the save {min(saves):.1f} to {max(saves):.1f} s before the thaw', f'spans {span}'))
    return all_of(*out)


def file_requests(x, t):
    """The server's requests of a run's file, `kpg-<run>.kdbx`, its upload's temporary name
    apart."""
    return [(w, m) for w, name, m in x.requests() if name == f'kpg-{t}.kdbx']


@claim('1-requests', '1, holding the synchronization', 'in every run of states a, b and d the server\'s log holds the '
       'synchronization\'s request in the second of the thaw, except in bg-b-amcoff-r1, whose request never reaches it')
def _(x):
    out = []
    for t in [t for t in SECTION2 if t[3] != 'c']:
        lg = x.log(t)
        th, _ = lg.thaw()
        sec = th.replace(microsecond=0)
        gets = [w for w, m in file_requests(x, t) if m == 'GET']
        if t == B_OFF:
            second = lg.time(lg.tapped('Save', lg.find(r'\] k2a-bg-second:\d+ ')))
            between = [w for w in gets[1:] if w < second.replace(microsecond=0)]
            out.append(check(len(gets) >= 2 and gets[0] < lg.freeze()[0] and not between and
                             gets[1] - second.replace(microsecond=0) <= timedelta(seconds=1),
                             f'{t}: no request from the open to the second save',
                             f'{t}: requests {[str(w.time()) for w in gets]}'))
        else:
            out.append(check(any(sec <= w <= sec + timedelta(seconds=1) for w in gets), '',
                             f'{t}: thaw {th.time()}, requests {[str(w.time()) for w in gets]}'))
    return all_of(*out, check(True, 'the other 8 runs: a GET in the second of the thaw'))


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


@claim('1-webdav', '1, the server', 'rclone serving WebDAV on port 8080: its log holds the server\'s start and the '
       'program\'s requests of every counted WebDAV run\'s file')
def _(x):
    log = read(os.path.join(x.root, 'server', 'rclone.log'))
    started = [y for y in log if 'WebDav Server started on [http://[::]:8080/]' in y]
    dav = [t for t in COUNTED if t not in SFTP.values()]
    none = [t for t in dav if not file_requests(x, t)]
    return check(started and not none, f'rclone.log: started on :8080 {len(started)} times, requests of all {len(dav)} '
                 'WebDAV runs\' files', f'{len(started)} starts, no request of {none}')


@claim('1-sftp', '1, SFTP', 'rclone serve sftp on port 2022, password authentication (no authorized keys), the user '
       'kpg')
def _(x):
    log = read(os.path.join(x.root, 'server', 'rclone-sftp.log'))
    keys = [y for y in log if 'Loaded 0 authorized keys' in y]
    listen = [y for y in log if 'SFTP server listening on [::]:2022' in y]
    logins = [y for y in log if re.search(r': SSH login from kpg using ', y)]
    return check(len(keys) == 1 and len(listen) == 1 and logins, f'listening on :2022 once, no authorized keys, '
                 f'{len(logins)} logins as kpg', f'keys {len(keys)}, listen {len(listen)}, logins {len(logins)}')


def outcomes_in_sessions(x):
    """Every case's CASE line in the sessions, by tag."""
    return {k: v for g in SESSION_LOGS for k, v in case_lines(x, g).items()}


@claim('1-counted', '1, counted', '16 runs: 11 in section 2, 2 in section 3, 1 in section 4, 2 in section 5; each '
       'ended without a failure')
def _(x):
    logs = sorted(f[:-4] for f in os.listdir(os.path.join(x.root, 'logs', 'sync')) if f.endswith('.log'))
    c = outcomes_in_sessions(x)
    ok_runs = sorted(t for t in COUNTED if t in c and c[t][2] == 0)
    out = [check(logs == sorted(COUNTED), '16 step logs, each a run named here', f'logs {logs}'),
           check(ok_runs == sorted(COUNTED), 'the sessions\' CASE lines end those 16 with rc=0',
                 f'rc=0 for {ok_runs}'),
           check((len(SECTION2), 2, 1, 2) == (11, len(CANCEL), 1, len(SFTP)), '11 + 2 + 1 + 2')]
    for t in COUNTED:
        lg = x.log(t)
        out.append(check(lg.rc().startswith('### case rc=0') and not lg.failed() and f' sync {t} routine=' in lg.header()
                         and os.path.exists(os.path.join(x.root, 'runs', t, 'server.kdbx.dump.txt')), '',
                         f'{t}: {lg.rc()}, {len(lg.failed())} failures, first line {lg.header()[:70]}'))
    out.append(check(True, 'each log\'s first line names its run'))
    return all_of(*out)


@claim('1-repeats', '1, the repeats', 'state c with the setting on twice more, state d with it on ten times more, the '
       'six turns six times more, state b with the setting off 42 times more; laid out apart; all 60 ended without a '
       'failure')
def _(x):
    logs = sorted(f[:-4] for f in os.listdir(os.path.join(x.repeats, 'logs', 'sync')) if f.endswith('.log'))
    c = outcomes_in_sessions(x)
    out = [check(logs == sorted(REPEATS), f'{len(logs)} step logs in the repeats, each a repeat',
                 f'logs {logs}'),
           check(not set(REPEATS) & set(os.listdir(os.path.join(x.root, 'runs'))), 'none in the part\'s runs')]
    for t in REPEATS:
        lg = x.rep.log(t)
        out.append(check(t in c and c[t][2] == 0 and lg.rc().startswith('### case rc=0') and not lg.failed() and
                         os.path.exists(os.path.join(x.repeats, 'runs', t, 'server.kdbx.dump.txt')), '',
                         f'{t}: {lg.rc()}, {len(lg.failed())} failures'))
    return all_of(*out, check(True, f'{len(REPEATS)} repeats, rc=0, no failure'))


@claim('1-not-counted', '1, not counted', 'the first run of each SFTP case, 2 runs, a deliberate attempt of its own on '
       'its case\'s file name, run before it: the program\'s second host key question ("...known_hosts does not '
       'exist...") left unanswered, the attempt failing at the file list; both left the server\'s file as put there')
def _(x):
    out = []
    c = case_lines(x, 'g5')
    failed = sorted(t for t, v in c.items() if v[2] != 0)
    out.append(check(failed == sorted(NOT_COUNTED) and all(c[n][1] <= c[n[:-len('-hostkey')]][0] for n in NOT_COUNTED),
                     'g5: the two attempts end with rc=1, each before its case', f'failed {failed}'))
    for n in NOT_COUNTED:
        lg = x.nc_log(n)
        msgs = [lg.dialog_text(i).get('message', '') for i in lg.all(r"\]\s+dialog alertTitle: 'Keepass2Android'$")]
        second = lg.find(r'\]\s+dialog message: .*known_hosts does not exist')
        tapped_after = lg.find(r"\]\s+(maybe )?tapped .*'Yes'$", second)
        put = lg.find(r'^server \S+ after: .*\(from SOLD\.kdbx\)$')
        v = x.verdicts_nc.get((n, 'server'), '')
        named = f' sync {n[:-len("-hostkey")]} routine=' in lg.header()
        out.append(check(named and any('known_hosts does not exist' in m for m in msgs) and second > 0 and
                         tapped_after < 0 and
                         any('FAILED: tap: no node matches ^kpg-' in y for y in lg.failed()) and lg.rc().startswith(
                             '### case rc=1') and put > 0 and v.endswith(' =SOLD'),
                         f'{n}: the second question stood, the tap on the file failed, the server SOLD as put',
                         f'{n}: second {second}, answered {tapped_after}, verdict {v[-20:]}'))
    return all_of(*out)


def device_logs(x):
    """Every case's kept device log: (tag, its lines), the counted runs', the attempts' and the
    repeats'."""
    return [(t, x.logcat(t)) for t in COUNTED] + [(t, x.logcat(t, True)) for t in NOT_COUNTED] + \
        [(t, x.rep.logcat(t)) for t in REPEATS]


@claim('1-device-log', '1, the device log', 'every case keeps the device log\'s fatal exceptions and '
       'DuplicateUuidsException lines in <case>.logcat.txt beside its step log, and the session\'s run log counts '
       'each case\'s fatal exceptions')
def _(x):
    kept = device_logs(x)
    counted = [t for t, _ in kept if any(re.match(rf'^  {re.escape(t)}: \d+ fatal exception\(s\) in the device log$', y)
                                         for g in SESSION_LOGS for y in x.session(g))]
    return check(len(kept) == len(COUNTED) + len(NOT_COUNTED) + len(REPEATS) and len(counted) == len(kept),
                 f'{len(kept)} cases, each with its logcat.txt and its count in the session\'s run log',
                 f'counted in the sessions: {len(counted)} of {len(kept)}')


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
        out.append(check(got == line, '', f'{run}/{name}: made {got[-60:]!r}, read back {line[-60:]!r}'))
    dumps = sum(1 for top, _, fs in os.walk(os.path.join(x.root, 'runs')) for f in fs
                if f.endswith('.kdbx.dump.txt') and 'keepass-sync' not in top and 'sync-not-counted' not in top)
    out.append(check(len(x.verdicts) == dumps, f'{len(x.verdicts)} lines, one a dump', f'{len(x.verdicts)} lines, '
                     f'{dumps} dumps'))
    for (run, name), line in x.verdicts_nc.items():
        d = x.dump('sync-not-counted/' + run, name)
        got = verdict_of(d, x.base('SOLD'), x.base('SNEW-fixed'), None)
        out.append(check(got == line, '', f'{run}/{name}: made {got[-60:]!r}, read back {line[-60:]!r}'))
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
    """The File handling screen shown, "Always merge on conflict" pressed: what it showed and
    stored."""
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
    rxs = [r'include k2a-sy-open$', r'host sh \S+/srv-put\.sh \S+ \S+/SNEW-fixed\.kdbx$',
           r'host sh \S+/rclone\.sh freeze$', r'appendpw entry_password -phone$', r'tap menu_save$', r'key BACK$',
           r'key BACK$', r'waitfor fabAddNew ', r'include ' + re.escape(STATE_ROUTINE[t[3]]) + '$',
           r'host sh \S+/rclone\.sh thaw$', r'host sh \S+/watch\.sh \S+ 45 unattended$',
           r'include k2a-bg-return-' + t[3] + '$', r'include k2a-bg-after$']
    stood = lg.find(r'\] k2a-bg-pending:\d+ ') >= 0
    if stood:
        rxs += [r'dialog$', r'key BACK$', r'key HOME$', r'host sh \S+/watch\.sh \S+ 30 question-left$',
                r'sh am force-stop keepass2android\.keepass2android$', r'include k2a-bg-reopen$',
                r'tap pass_ok$']
    at, idx = 0, []
    for rx in rxs:
        at = lg.step(rx, at)
        idx.append(at)
        if at < 0:
            break
    second = lg.find(r'\] k2a-bg-second:\d+ ')
    fab = lg.outcomes('fabAddNew')
    want_second = fab and fab[-1][1]
    return check(all(i >= 0 for i in idx) and (second >= 0) == bool(want_second) and stood == (t in STOOD),
                 '', f'{t}: step {rxs[len(idx) - 1]} not in that order, a second save where none could be made, or '
                 f'the question standing {stood}')


@claim('2-sequence', '2, every run', 'opened over WebDAV; SNEW-fixed put; the server frozen; P2 edited and saved; back '
       'to the group list; the state set; thawed, 45 s watched; taken up again; a question that stood (in the off runs '
       'but bg-b-amcoff-r1) logged, BACK, 30 s at HOME, force-stopped, started, unlocked; a second save where the group '
       'list could be reached')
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
        ok = restarted(lg, 'FileSelectActivity')
    else:
        ok = st['wake'] == 'Asleep' and st['service']
    return check(bool(ok) and saved['activity'] == 'GroupActivity', '', f'{t}: {st}')


def restarted(lg, first):
    """State c: the process that saved killed, a new process at once, `first` in front at the first
    look and the password screen by the end of the 45 s, the database not loaded."""
    saved, st, un = lg.device('after-save'), lg.device('state-c'), lg.device('unattended')
    k = lg.find(r"\| killed (\d+) at \S+; now pid '(\d+)'$")
    m = re.search(r"killed (\d+) at \S+; now pid '(\d+)'$", lg.lines[k]) if k >= 0 else None
    unl = [w for w in lg.watch('unattended') if any(n[0] == 'Keepass2Android' for n in w['notifs'])]
    return (m and m.group(1) == saved['pid'] and m.group(2) == st['pid'] == un['pid'] and st['pid'] != saved['pid']
            and st['activity'] == first and un['activity'] == 'PasswordActivity' and not unl)


STATE_TEXT = {'a': 'in front on its Settings screen, DatabaseSettingsActivity',
              'b': 'in the background (HOME), BackgroundSyncService running',
              'c': 'the process killed (SIGKILL) after the save reached the cache: a new process at once, '
                   'FileSelectActivity at the first look, PasswordActivity by the end of the 45 s',
              'd': 'the screen off, mWakefulness=Asleep, BackgroundSyncService running'}


for _s in 'abcd':
    def _make_state(s):
        @claim(f'2-state-{s}', f'2, state {s}', STATE_TEXT[s])
        def _(x):
            return each(OFF[s] + ON[s], lambda t: state_is(x, s, t), f'{len(OFF[s] + ON[s])} runs')
    _make_state(_s)


def quiet_off(x, t, labels=('unattended', 'question-left', 'after-unlock', 'after-return')):
    """Nothing written in the windows watched: the server SNEW-fixed, the cache as the save left
    it."""
    lg = x.log(t)
    c = lg.cache_stat('after-save')
    ws = [w for label in labels for w in lg.watch(label)]
    return check(ws and c == x.dump(t, 'cache-unattended').sha and
                 all(w['server'] == x.snew12() and w['version'] == as_watched(c) and
                     w['base'] == as_watched(x.base('SOLD').sha) for w in ws),
                 f'{t}: {len(ws)} watch lines, the server SNEW-fixed, the cache the saved copy on SOLD\'s base',
                 f'{t}: a watch line shows a write, or the log\'s cache is not the run\'s')


def off_question_left(x, t):
    """BACK left the dialog; HOME 30 s nothing written and the notification; after a restart the
    dialog again."""
    lg = x.log(t)
    pend = lg.step(r'ifthen Merge\.changes 5 k2a-bg-pending$')
    back = lg.step(r'key BACK$', pend) if pend > 0 else -1
    after_back = [i for i in lg.merge_dialogs() if i > back]
    home = lg.step(r'key HOME$', back)
    left = lg.watch('question-left')
    nrec = [r for r in lg.notif('question-left') if r['channel'] == 'BackgroundSyncServiceChannel']
    unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-reopen$', home))
    after_unlock = [i for i in lg.merge_dialogs() if i > unlock]
    fab = lg.outcomes('fabAddNew')
    return all_of(check(back > 0 and after_back and after_back[0] < home and lg.is_merge_question(after_back[0]),
                        f'{t}: BACK, the dialog still there'),
                  check(any(WAITING in sync_texts(w) for w in left) and nrec and nrec[0]['text'] == WAITING,
                        'HOME: the notification "User interaction required. Please open the app."'),
                  quiet_off(x, t, ('question-left',)),
                  check(unlock > 0 and after_unlock and lg.is_merge_question(after_unlock[0]),
                        'started, unlocked: the dialog again at the first look'),
                  check(fab and not fab[-1][1] and lg.find(r'\] k2a-bg-second:\d+ ') < 0, 'no second save'))


def second_save(x, t, within=None):
    """Q1's password saved again: merged on the server, in the cache the same file, Q1 the
    phone's."""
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
        'started': 'yes, the synchronization the save started, at the thaw',
        'asked': 'the "Merge changes?" dialog over the Settings screen, at the first look, 50 s after the thaw',
        'server': 'SNEW-fixed byte for byte, through the end of the run',
        'cache': 'the phone\'s copy (P2 p2-old-phone, nothing of the desktop\'s), its base version SOLD\'s hash',
        'return': 'the dialog',
        'left': 'BACK: the dialog stayed; HOME 30 s: nothing written, the notification "User interaction required. '
                'Please open the app."; force-stopped, started, unlocked: the dialog again; no second save'},
    ('a', 'on'): {'started': 'yes, at the thaw', 'asked': 'no', 'server': 'the merge within 3 s of the thaw',
                  'cache': 'the same file', 'return': 'no dialog',
                  'left': 'second save merged on the server within 3 s of reaching the cache'},
    ('b', 'off'): {
        'started': 'yes, the synchronization the save started, its notification there at the thaw; its request '
                   'never reached the server, and 41 s after the thaw, 62 s after the save, the notification and '
                   'BackgroundSyncService were gone',
        'asked': 'no: the notification "Synchronizing cached database..." / "Loading source file..." alone, never '
                 '"User interaction required"',
        'server': 'SNEW-fixed byte for byte, through the end of the run',
        'cache': 'the phone\'s copy (P2, and after the second save Q1, the phone\'s; nothing of the desktop\'s), its '
                 'base version SOLD\'s hash',
        'return': 'no dialog: the group list',
        'left': 'no question stood; a second save (Q1) went to the cache, its synchronization read the server\'s file '
                'at once, and the dialog stood over the entry at the first look, 31 s after the press on Save'},
    ('b', 'on'): {'started': 'yes, at the thaw', 'asked': 'no',
                  'server': 'the merge within 3 s, the program still in the background', 'cache': 'the same file',
                  'return': 'no dialog', 'left': 'second save merged on the server within 3 s of reaching the cache'},
    ('c', 'off'): {
        'started': 'no: Android started the program again at once (a new process, FileSelectActivity at the first look '
                   'and the password screen in front within the 45 s, the database not loaded); nothing in 45 s',
        'server': 'SNEW-fixed', 'cache': 'the phone\'s copy',
        'return': 'password screen; unlocked: the open read the cache and synchronized, the dialog at the first look '
                  'after the unlock', 'left': 'as state a, off'},
    ('c', 'on'): {'started': 'no, until the unlock', 'asked': 'no',
                  'server': 'the merge within 5 s of the press on Unlock', 'cache': 'the same file',
                  'return': 'no dialog', 'left': 'second save merged'},
    ('d', 'off'): {'started': 'yes, at the thaw',
                   'asked': 'a notification only: "Synchronizing cached database..." / "Loading source file...", within '
                            '2 s "... / User interaction required. Please open the app."; ongoing, silent, channel '
                            'BackgroundSyncServiceChannel, no action',
                   'server': 'SNEW-fixed', 'cache': 'the phone\'s copy',
                   'return': 'woken: the dialog at once over the group list', 'left': 'as state a, off'},
    ('d', 'on'): {'started': 'yes, at the thaw', 'asked': 'no',
                  'server': 'the merge within 3 s (all three runs), the screen still off', 'cache': 'the same file',
                  'return': 'woken: the group list, no dialog',
                  'left': 'second save merged on the server within 3 s of reaching the cache'},
}
RUN_COUNTS = {('a', 'off'): 1, ('a', 'on'): 1, ('b', 'off'): 1, ('b', 'on'): 2, ('c', 'off'): 1, ('c', 'on'): 1,
              ('d', 'off'): 1, ('d', 'on'): 3}


def b_off_cell(x, col, t):
    """State b with the setting off: the synchronization the save started ended without reaching the
    server and without a question; the second save asked it."""
    lg = x.log(t)
    th, _ = lg.thaw()
    un = lg.watch('unattended')
    second = lg.find(r'\] k2a-bg-second:\d+ ')
    press = lg.tapped('Save', second) if second > 0 else -1
    if col == 'started':
        save = lg.time(lg.tapped('Save'))
        gone = next((w for w in un if SYNCING not in [n[0] for n in w['notifs']]), None)
        same = lg.device('unattended')['pid'] == lg.device('after-save')['pid'] != ''
        return check(same and un and LOADING in sync_texts(un[0]) and after(th, un[0]['t']) < 2 and gone and
                     whole(after(th, gone['t'])) == 41 and whole(after(save, gone['t'])) == 62 and
                     lg.device('state-b')['service'] and not lg.device('unattended')['service'],
                     f'{t}: Loading at the thaw, gone {after(th, gone["t"]):.1f} s after it, '
                     f'{after(save, gone["t"]):.1f} s after the save' if gone else '',
                     f'{t}: {[sync_texts(w) for w in un]}')
    if col == 'asked':
        texts = [n for w in un for n in sync_texts(w)]
        rec = [r for r in lg.notif('unattended') if r['text'] == WAITING]
        return check(texts and set(texts) == {LOADING} and not rec and
                     not [i for i in lg.merge_dialogs() if i < second], f'{t}: {sorted(set(texts))} alone',
                     f'{t}: {texts}, {len(rec)} waiting')
    if col == 'server':
        names = [f'server-{p}' if p else 'server' for p in off_points(t)]
        stats = [lg.stat(label) for label in ('after-save', 'unattended', 'end')]
        ws = lg.watch('second-save')
        return all_of(check(all(x.dump(t, n).sha == x.base('SNEW-fixed').sha for n in names) and
                            all(st and st['sha'] == x.base('SNEW-fixed').sha for st in stats) and ws and
                            all(w['server'] == x.snew12() for w in ws), '', f'{t}: a server file is not SNEW-fixed'),
                      quiet_off(x, t, ('unattended', 'after-return')))
    if col == 'cache':
        names = [f'cache-{p}' if p else 'cache' for p in off_points(t)]
        vers = lg.versions()
        return all_of(*[phone_copy(x.dump(t, n), f'{t} {n}') for n in names],
                      check(all(x.dump(t, n).pw('Q1')[0] == PHONE['Q1'] for n in ('cache-second-save', 'cache')),
                            'after the second save Q1 the phone\'s'),
                      check(vers and all(b == x.base('SOLD').sha for _v, b in vers), 'its base version SOLD\'s hash',
                            f'{t}: base versions {vers}'))
    if col == 'return':
        ret = lg.step(r'include k2a-bg-return-b$')
        pend = [o for o in lg.outcomes('Merge.changes') if o[0] > ret]
        return check(lg.device('on-return')['activity'] == 'GroupActivity' and pend and not pend[0][1] and
                     not [i for i in lg.merge_dialogs() if ret < i < second], f'{t}: the group list, no dialog',
                     f'{t}: {lg.device("on-return")}, {pend[:1]}')
    # col == 'left'
    before = x.dump(t, 'server-after-return').sha[:12]
    ws = lg.watch('second-save')
    cached = next((w for w in ws if w['version'][:12] != x.dump(t, 'cache-after-return').sha[:12]), None)
    md = [i for i in lg.merge_dialogs() if i > press]
    gap = after(lg.time(press), lg.time(md[0])) if press > 0 and md else -1
    sec = lg.time(press).replace(microsecond=0) if press > 0 else None
    got = [w for w, m in file_requests(x, t) if m == 'GET' and sec and sec <= w <= sec + timedelta(seconds=1)]
    answered = lg.find(r"\]\s+(maybe )?tapped .*'(Yes, merge|No, overwrite|Cancel)'$", md[0]) if md else -1
    return check(second > 0 and cached and before == x.snew12() and got and md and lg.is_merge_question(md[0]) and
                 whole(gap) == 31 and answered < 0,
                 f'{t}: the second save to the cache, the server\'s file read at once, the dialog {gap:.1f} s after '
                 'the press, unanswered', f'{t}: cache {bool(cached)}, request {got}, dialog {gap:.1f} s')


def cell(x, s, setting, col, t):
    if (s, setting) == ('b', 'off'):
        return b_off_cell(x, col, t)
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
            unlock = lg.tapped('Unlock', lg.step(r'host sh \S+/rclone\.sh thaw$'))
            return check(same and first and lg.time(first[0]) > th and lg.is_merge_question(first[0]) and
                         (unlock < 0 or first[0] < unlock), '', f'{t}: no question after the thaw before any unlock')
        if s == 'd':
            return check(same and un and LOADING in sync_texts(un[0]) and after(th, un[0]['t']) < 2, '',
                         f'{t}: no synchronization notification at the thaw')
        # state c: nothing until the unlock; the program restarted with the database not loaded
        rec = [r for r in lg.notif('unattended') if r['title'] == 'Keepass2Android']
        return all_of(check(restarted(lg, 'FileSelectActivity') and not rec,
                            f'{t}: a new process, FileSelectActivity, then the password screen, no database unlocked',
                            f"{t}: {lg.device('state-c')}, unlocked notifications {len(rec)}"),
                      check(len(un) == 1 and un[0]['server'] == x.snew12(), 'nothing in 45 s',
                            f'{t}: {len(un)} watch lines'))
    if col == 'asked':
        if setting == 'on':
            return no_merge_question(x, t)
        if s == 'a':
            first = lg.merge_dialogs()
            dev = lg.device('on-return')
            gap = after(th, lg.time(first[0])) if first else -1
            return check(first and whole(gap) == 50 and lg.is_merge_question(first[0]) and
                         lg.device('unattended')['activity'] == dev['activity'] == 'DatabaseSettingsActivity',
                         f'{t}: the dialog {gap:.1f} s after the thaw, over DatabaseSettingsActivity',
                         f'{t}: the dialog {gap:.1f} s after the thaw')
        within = 2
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
            names = [f'server-{p}' if p else 'server' for p in off_points(t)]
            stats = [lg.stat(label) for label in ('after-save', 'unattended', 'end')]
            return all_of(check(all(x.dump(t, n).sha == x.base('SNEW-fixed').sha for n in names) and
                                all(st and st['sha'] == x.base('SNEW-fixed').sha for st in stats), '',
                                f'{t}: a server file is not SNEW-fixed'), quiet_off(x, t))
        if s == 'c':
            unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-return-c$'))
            w = merged_at(lg.watch('after-unlock'), x.snew12())
            gap = after(lg.time(unlock), w['t']) if w and unlock > 0 else 99
            return all_of(check(whole(gap) <= 5, f'{t}: merged {gap:.1f} s after the press on Unlock',
                                f'{t}: {gap:.1f} s after the press on Unlock'),
                          merged(x.dump(t, 'server-after-return'), t))
        out = [merge_after_thaw(x, t, 3)]
        if s in ('a', 'b'):
            where = 'DatabaseSettingsActivity' if s == 'a' else 'NexusLauncherActivity'
            out.append(check(lg.device('unattended')['activity'] == where, f'still on {where}',
                             f"{t}: {lg.device('unattended')}"))
        if s == 'd':
            out.append(check(lg.device('unattended')['wake'] == 'Asleep', 'the screen still off',
                             f"{t}: {lg.device('unattended')}"))
        return all_of(*out)
    if col == 'cache':
        if setting == 'off':
            names = [f'cache-{p}' if p else 'cache' for p in off_points(t)]
            vers = lg.versions()
            return all_of(*[phone_copy(x.dump(t, n), f'{t} {n}') for n in names],
                          check(vers and all(b == x.base('SOLD').sha for _v, b in vers), 'its base version SOLD\'s hash',
                                f'{t}: base versions {vers}'))
        names = ON_POINTS[1:] if s == 'c' else ON_POINTS
        return check(all(x.dump(t, f'server-{p}' if p else 'server').sha == x.dump(t, f'cache-{p}' if p else 'cache').sha
                         for p in names), '', f'{t}: the cache not the server\'s file')
    if col == 'return':
        if setting == 'on':
            if s == 'd':
                return all_of(no_merge_question(x, t), woken_group_list(lg, t))
            return no_merge_question(x, t)
        ret = lg.step(r'include k2a-bg-return-')
        nxt = lg.step(r'include k2a-bg-after$')
        if s == 'c':
            unlock = lg.tapped('Unlock', ret)
            dialogs = [i for i in lg.merge_dialogs() if unlock < i < nxt]
            name = lg.find(r"id=filename\s+text='http://10\.0\.2\.2:8080/kpg-" + re.escape(t) + r"\.kdbx'", ret)
            return check(name > ret and unlock > 0 and dialogs and lg.is_merge_question(dialogs[0]), '',
                         f'{t}: the password screen, then the dialog after the unlock')
        dialogs = [i for i in lg.merge_dialogs() if ret < i < nxt]
        unlock = lg.tapped('Unlock', ret)
        ok = dialogs and lg.is_merge_question(dialogs[0]) and not ret < unlock < nxt
        if s == 'd':
            ok = ok and lg.step(r'key WAKEUP$', ret) < dialogs[0] and lg.device('on-return')['activity'] == 'GroupActivity'
        return check(bool(ok), '', f'{t}: no dialog on return')
    # col == 'left'
    if setting == 'off':
        return off_question_left(x, t)
    return second_save(x, t, within=None if s == 'c' else 3)


def woken_group_list(lg, t):
    """State d on return: the screen woken, the group list in front, the process that saved."""
    ret, wake = lg.device('on-return'), lg.step(r'key WAKEUP$')
    return check(wake > 0 and ret['wake'] == 'Awake' and ret['activity'] == 'GroupActivity' and
                 ret['pid'] == lg.device('after-save')['pid'], f'{t}: woken, the group list',
                 f'{t}: on return {ret}')


for (_s, _setting), _cells in ROWS.items():
    def _make_row(s, setting, cells):
        tags = (OFF if setting == 'off' else ON)[s]
        label = f'2-{s}-{setting}'

        @claim(label + '-runs', f'2, state {s}, {setting}, counted runs', str(RUN_COUNTS[(s, setting)]))
        def _(x):
            return all_of(check(len(tags) == RUN_COUNTS[(s, setting)], f'{len(tags)} runs'),
                          *[check(x.log(t).rc().startswith('### case rc=0') and not x.log(t).failed(), '', t)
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
       'run\'s case failed')
def _(x):
    return all_of(check((len(ALL_OFF), len(ALL_ON), len(SECTION2)) == (4, 7, 11), '4, 7, 11'),
                  each(SECTION2, lambda t: check(x.log(t).rc().startswith('### case rc=0') and not x.log(t).failed(), '',
                                                 t), 'every case rc=0'))


@claim('2-held-off', '2, what the server and the cache held', 'in every off run, at every named point, the server '
       'SNEW-fixed byte for byte and the cache the phone\'s copy (in bg-b-amcoff-r1, after its second save, Q1 '
       'q1-old-phone as well); nothing of the phone\'s on the server')
def _(x):
    out, n = [], 0
    for t in ALL_OFF:
        for p in off_points(t):
            n += 1
            sv = x.verdicts.get((t, f'server-{p}' if p else 'server'), '')
            cv = x.verdicts.get((t, f'cache-{p}' if p else 'cache'), '')
            q1 = 'q1-old-phone' if t == B_OFF and p in ('second-save', '') else 'q1-old'
            out.append(check(sv.endswith(' =SNEW-fixed') and 'P2=p2-old ' in sv and
                             'KG3:NO NewKey:NO DZ:NO X1:there/norec | P1=p1-old P2=p2-old-phone '
                             f'Q1={q1} Q2=q2-old Q3=q3-old ' in cv, '', f'{t} {p}: {sv[-30:]} / {cv[:90]}'))
    return all_of(*out, check(True, f'{len(ALL_OFF)} runs at {n} points'))


@claim('2-held-on', '2, what the server and the cache held', 'in every on run, after the merge, the server and the cache '
       'one file: KG3, KPG.NewKey, DZ, X1 deleted with its record, P1, Q1, Q2, Q3 the desktop\'s, P2 the phone\'s; after '
       'the second save, in all 7, Q1 the phone\'s with the desktop\'s in history')
def _(x):
    out = []
    for t in ALL_ON:
        first = 'server-unattended' if t[3] != 'c' else 'server-after-return'
        out.append(merged(x.dump(t, first), t))
        out.append(check(x.dump(t, first).sha == x.dump(t, 'cache-' + first[len('server-'):]).sha, '', t))
        s = x.dump(t, 'server-second-save')
        out.append(check(s.pw('Q1')[0] == 'q1-desktop-phone' and 'q1-desktop' in s.pw('Q1')[1], '',
                         f'{t}: Q1 {s.pw("Q1")}'))
    return all_of(*out, check(True, f'{len(ALL_ON)} runs, {len(ALL_ON)} second saves'))


@claim('2-unattended-off', '2, each run', 'in every off run nothing was written to the server or the cache in the 45 s '
       'after the thaw')
def _(x):
    return each(ALL_OFF, lambda t: quiet_off(x, t, ('unattended',)), f'{len(ALL_OFF)} runs')


def device_time(line, year):
    """A device log line's time, the device's clock an hour ahead of UTC, as UTC."""
    m = re.match(r'^(\d\d-\d\d \d\d:\d\d:\d\d\.\d+) ', line)
    return datetime.strptime(f'{year}-{m.group(1)}', '%Y-%m-%d %H:%M:%S.%f').replace(tzinfo=UTC) - LOCAL


def race_met(lines):
    """A kept device log's crashes and DuplicateUuidsException lines."""
    return ([y for y in lines if 'FATAL EXCEPTION' in y], [y for y in lines if 'DuplicateUuidsException' in y])


@claim('2-race', '2, the race', 'bg-b-amcon-r2\'s device log holds DuplicateUuidsException "Same UUID for entries \'Q3\' '
       'and \'Q3\'" from Database.PopulateGlobals, Database.UpdateGlobals, SynchronizeCachedDatabase.Run(), at level D, '
       '07:51:43.503 UTC, in the second the server\'s log moves the merged file into place, no fatal exception; one '
       'process from the save to the return; the merge on the server and in the cache')
def _(x):
    t = CAUGHT
    lg = x.log(t)
    lc = x.logcat(t)
    fatal, dup = race_met(lc)
    exc = [y for y in dup if "keepass2android.DuplicateUuidsException: Same UUID for entries 'Q3' and 'Q3'." in y]
    th, _ = lg.thaw()
    at = device_time(exc[0], th.year) if exc else None
    moves = [w for w, name, m in x.requests() if m == 'MOVE' and name.startswith(f'kpg-{t}_tmp_') and w >= th.replace(
        microsecond=0)]
    pids = {lg.device(label)['pid'] for label in ('after-save', 'state-b', 'unattended', 'on-return')}
    return all_of(check(len(exc) == 1 and re.match(r'^\S+ \S+ D/KP2A ', exc[0]) and not fatal and
                        any('at keepass2android.Database.PopulateGlobals(' in y for y in lc) and
                        any(y.endswith('at keepass2android.Database.UpdateGlobals()') for y in lc) and
                        any('at keepass2android.SynchronizeCachedDatabase.Run()' in y for y in lc),
                        f'{t}: the exception at D from SynchronizeCachedDatabase.Run(), no fatal exception',
                        f'{t}: {len(exc)} exceptions, {len(fatal)} fatal'),
                  check(at and at.strftime('%H:%M:%S.%f')[:12] == '07:51:43.503' and moves and
                        moves[0] == at.replace(microsecond=0), f'at {at and at.time()}, the move at '
                        f'{moves and moves[0].time()}', f'{t}: at {at}, moves {moves[:1]}'),
                  check(len(pids) == 1 and '' not in pids, f'one process {pids}', f'{t}: pids {pids}'),
                  merge_after_thaw(x, t, 3))


def race_runs(x):
    """The race's runs: state d with the setting on, thirteen, and the six turns, seven, each (tag,
    part)."""
    return [(t, x) for t in ON['d']] + [(t, x.rep) for t in D_REPEATS] + [(ADV, x)] + [(t, x.rep) for t in ADV_REPEATS]


def race_none(x):
    """Neither the exception nor a crash in the race's twenty runs, nor in any case but CAUGHT; no
    crash in the sessions, whose run logs count the fatal exceptions of every synchronize case."""
    out = []
    for t, part in race_runs(x):
        fatal, dup = race_met(part.logcat(t))
        out.append(check(not fatal and not dup, '', f'{t}: {len(fatal)} fatal, {len(dup)} exceptions'))
    others = [(t, lc) for t, lc in device_logs(x) if t != CAUGHT]
    out.append(check(not any(any(race_met(lc)) for _t, lc in others), f'{len(others)} other cases: neither',
                     f'met in {[t for t, lc in others if any(race_met(lc))]}'))
    counts = [m.group(1) for g in SESSION_LOGS for y in x.session(g)
              for m in [re.match(r'^  \S+: (\d+) fatal exception\(s\) in the device log$', y)] if m]
    cases = sum(1 for g in SESSION_LOGS for y in x.session(g) if re.match(r'^CASE \S+ k2a-sy ', y))
    out.append(check(len(counts) == cases and set(counts) == {'0'},
                     f'{", ".join(SESSION_LOGS)}: 0 fatal exceptions in all {cases} synchronize cases',
                     f'{len(counts)} counts for {cases} cases: {sorted(set(counts))}'))
    return all_of(*out, check(True, f'0 of {len(race_runs(x))} race runs met either'))


@claim('2-race-none', '2, the race', 'every other case of this report keeps a device log with neither the exception nor '
       'a fatal exception; state d with the setting on in thirteen runs and the six turns in seven, 0 of 20; no case '
       'of the sessions crashed')
def _(x):
    return race_none(x)


def d_on_run(part, t):
    """State d with the setting on: the merge within 3 s, the screen off, a single process, woken
    the group list, no dialog, the second save merged within 3 s."""
    lg = part.log(t)
    pids = {lg.device(label)['pid'] for label in ('after-save', 'state-d', 'unattended', 'on-return')}
    return all_of(merge_after_thaw(part, t, 3), check(lg.device('unattended')['wake'] == 'Asleep', 'screen off'),
                  check(len(pids) == 1 and '' not in pids, '', f'{t}: pids {pids}'), woken_group_list(lg, t),
                  no_merge_question(part, t), second_save(part, t, within=3))


@claim('2-d-on-each', '2, each run', 'bg-d-amcon-r1 to r3: the merge within 3 s of the thaw, the screen still off; one '
       'process throughout; woken, the group list, no dialog; the second save merged within 3 s')
def _(x):
    return each(ON['d'], lambda t: d_on_run(x, t), f'{len(ON["d"])} runs')


@claim('2-d-repeats', '2, each run', 'the race\'s ten repeats of state d with the setting on ran the same way')
def _(x):
    return each(D_REPEATS, lambda t: d_on_run(x.rep, t), f'{len(D_REPEATS)} repeats')


@claim('2-c-off-kill', '2, each run', 'bg-c-amcoff-r1: SIGKILL 11 s after the save had closed the editor, from the '
       'group list')
def _(x):
    t = OFF['c'][0]
    lg = x.log(t)
    save = lg.step(r'tap menu_save$')
    closed = lg.step(r'dialog$', lg.step(r'waitfor entry_edit 60$', save))
    k = lg.find(r"\| killed \d+ at (\S+); now pid ")
    at = when(re.search(r'killed \d+ at (\S+);', lg.lines[k]).group(1)) if k > 0 else None
    gap = after(lg.time(closed), at) if closed > 0 and at else -1
    group = lg.device('after-save')
    return check(whole(gap) == 11 and group['activity'] == 'GroupActivity' and lg.step(r'key BACK$', closed) < k,
                 f'{gap:.1f} s, from the group list', f'the kill {gap:.1f} s after the editor closed, {group}')


@claim('2-c-on-within-5', '2, each run', 'bg-c-amcon-r1: at the unlock the server\'s file and the cache became one merged '
       'file within 5 s')
def _(x):
    t = ON['c'][0]
    lg = x.log(t)
    unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-return-c$'))
    w = merged_at(lg.watch('after-unlock'), x.snew12())
    gap = after(lg.time(unlock), w['t']) if w else 99
    return check(whole(gap) <= 5, f'{gap:.1f} s', f'the first line showing the merge {gap:.1f} s after the press on '
                 'Unlock')


@claim('2-c-repeats', '2, each run', 'the state\'s two repeats: at the first look after the kill no activity of the '
       'program in front, then the password screen (r2), and the password screen at once (r3); the merge 9 and 7 s '
       'after the press on Unlock; no dialog; the second save merged')
def _(x):
    out = []
    for t, first, secs in (('bg-c-amcon-r2', '', 9), ('bg-c-amcon-r3', 'PasswordActivity', 7)):
        lg = x.rep.log(t)
        unlock = lg.tapped('Unlock', lg.step(r'include k2a-bg-return-c$'))
        w = merged_at(lg.watch('after-unlock'), x.rep.snew12())
        gap = after(lg.time(unlock), w['t']) if w else 99
        out.append(all_of(check(restarted(lg, first), f'{t}: first {first or "nothing"}, then the password screen',
                                f"{t}: {lg.device('state-c')}"),
                          check(whole(gap) == secs, f'merged {gap:.1f} s after the press on Unlock', f'{t}: {gap:.1f} s'),
                          merged(x.rep.dump(t, 'server-after-return'), t), no_merge_question(x.rep, t),
                          second_save(x.rep, t)))
    return all_of(*out)


def b_stood_cell(x, col, t):
    """State b with the setting off where the synchronization reached the server: read as the off
    runs where the question stood, state d's cells but the return, which is a start from the
    launcher, as state a's."""
    return cell(x, 'a' if col == 'return' else 'd', 'off', col, t)


@claim('2-b-off-repeats', '2, each run', 'state b with the setting off 42 times more: bg-b-amcoff-r3 as '
       'bg-b-amcoff-r1 (the notification "Synchronizing cached database..." / "Loading source file..." at the thaw and '
       'gone 41 s after it, 62 s after the save; no request of the program at the server from the open to the second '
       'save; no question, the group list on return; the second save asked, the dialog 31 s after the press); '
       'bg-b-amcoff-r2 and r4 to r43 as the off runs where the question stood (the request in the second of the thaw, '
       'within 2 s of it in the five whose answer at the thaw reached the device late, "User interaction required" '
       'within 2 s, the dialog on return, BACK, HOME 30 s, force-stopped, started and '
       'unlocked: the dialog again, no second save); in all the server\'s file SNEW-fixed and the cache the phone\'s '
       'copy throughout')
def _(x):
    out = []
    for t in B_REPEATS:
        out.append(state_is(x.rep, 'b', t))
        for col in ('started', 'asked', 'server', 'cache', 'return', 'left'):
            out.append(b_off_cell(x.rep, col, t) if t in B_NO_QUESTION else b_stood_cell(x.rep, col, t))
    for t in B_NO_QUESTION:
        lg = x.rep.log(t)
        second = lg.time(lg.tapped('Save', lg.find(r'\] k2a-bg-second:\d+ '))).replace(microsecond=0)
        gets = [w for w, m in file_requests(x.rep, t) if m == 'GET']
        out.append(check(len(gets) >= 2 and gets[0] < lg.freeze()[0] and not [w for w in gets[1:] if w < second] and
                         gets[1] - second <= timedelta(seconds=1),
                         f'{t}: no request from the open to the second save',
                         f'{t}: requests {[str(w.time()) for w in gets]}'))
    for t in B_STOOD:
        sec = x.rep.log(t).thaw()[0].replace(microsecond=0)
        gets = [w for w, m in file_requests(x.rep, t) if m == 'GET']
        out.append(check(any(sec <= w <= sec + timedelta(seconds=2 if t in B_LATE else 1) for w in gets), '',
                         f'{t}: requests {gets}'))
    return all_of(*out, check(True, f'{len(B_STOOD)} runs: the request in the second of the thaw, '
                              f'{len(B_LATE)} within 2 s of it'))


# ------------------------------------------------------------------ 2 what decides it

# The runs of states a, b and d with the setting off and on, the counted and the repeats: (run, part).
def held_runs(x, setting):
    names = ALL_OFF if setting == 'off' else ALL_ON
    reps = B_REPEATS if setting == 'off' else D_REPEATS
    return [(t, x) for t in names if t[3] != 'c'] + [(t, x.rep) for t in reps]


def open_and_thaw(part, t, within=1):
    """The open's last GET of the run's file before the freeze, (time, port), and the GETs of it in the
    second of the thaw, or within the seconds given after it."""
    lg = part.log(t)
    fz, th = lg.freeze()[0].replace(microsecond=0), lg.thaw()[0].replace(microsecond=0)
    gets = [(w, port) for w, name, port in part.conns() if name == f'kpg-{t}.kdbx']
    before = [g for g in gets if g[0] <= fz]
    return (before[-1] if before else None), [g for g in gets if th <= g[0] <= th + timedelta(seconds=within)]


# By the server's log: the request at the thaw on the open's connection, on a new one, or none.
SAME_CONN = ['bg-a-amcoff-r1', 'bg-b-amcoff-r2', *B_ANSWERED]
NEW_CONN = ['bg-d-amcoff-r1', *B_RESET]
NO_REQUEST = [B_OFF, *B_NO_QUESTION]


# The watched run whose open a pass of Windows came during: the group list showed 22.9 s after the
# step waiting for it began, against 7.0 s at most in the other runs of the state.
SLOW_OPEN = 'bg-b-amcoff-r31'


def pass_in_open(lg):
    """The open's wait for the group list, in seconds, and whether a pass the run's log names came
    during it."""
    i = lg.step(r'waitfor fabAddNew 90$')
    j = lg.find(r'^\[[^]]+\]   \(([\d.]+) s: waitfor rid:fabAddNew 90\)$', i)
    secs = float(re.search(r'\(([\d.]+) s:', lg.lines[j]).group(1))
    at = [when(m.group(1)) for m in (re.match(r'^A PASS (?:of Windows )?at (\S+), in the case\'s steps:', y)
                                     for y in lg.lines) if m]
    return secs, any(lg.time(i) <= w <= lg.time(j) for w in at)


@claim('2-idle', '2, what decides it', 'in every run of states a, b and d with the setting off the open\'s last request '
       'of the file came 34 to 40 s before the freeze, 53 s in bg-b-amcoff-r31, whose open a pass of Windows came '
       'during, the group list showing after 22.9 s against 7.0 s at most in the other runs of the state, and 83 to '
       '110 s before the thaw, so that the server\'s 60 s for an idle connection ran out while it was stopped; with '
       'the setting on, 105 to 128 s before the freeze')
def _(x):
    out, notes = [], []
    for setting, lo, hi in (('off', 34, 40), ('on', 105, 128)):
        fs, hs, slow = [], [], []
        for t, part in held_runs(x, setting):
            lg = part.log(t)
            first, _ = open_and_thaw(part, t)
            f, h = after(first[0], lg.freeze()[0]), after(first[0], lg.thaw()[0])
            (slow if t == SLOW_OPEN else fs).append(f)
            hs.append(h)
            out.append(check((f < 60 < h) if setting == 'off' else f > 60, '',
                             f'{t}: {f:.1f} s before the freeze, {h:.1f} s before the thaw'))
        ok = lo <= int(min(fs)) and int(max(fs)) <= hi
        if setting == 'off':
            ok = ok and [int(f) for f in slow] == [53] and 83 <= int(min(hs)) and int(max(hs)) <= 110
        out.append(check(ok, '', f'{setting}: {min(fs):.1f} to {max(fs):.1f} s, {slow}, {min(hs):.1f} to '
                         f'{max(hs):.1f} s'))
        notes.append(f'{setting}: {len(hs)} runs, {int(min(fs))} to {int(max(fs))} s before the freeze'
                     f'{f", {int(slow[0])} s in {SLOW_OPEN}" if slow else ""}, {int(min(hs))} to {int(max(hs))} s '
                     'before the thaw')
    waits = {t: pass_in_open(x.rep.log(t)) for t in B_REPEATS}
    others = max(s for t, (s, _) in waits.items() if t != SLOW_OPEN)
    out.append(check(waits[SLOW_OPEN] == (22.88, True) and round(others, 1) == 7.0 and
                     not [t for t, (_, p) in waits.items() if p and t != SLOW_OPEN],
                     f'{SLOW_OPEN}: the group list after {waits[SLOW_OPEN][0]:.1f} s, a pass during it; '
                     f'{others:.1f} s at most in the other {len(waits) - 1}',
                     f'{SLOW_OPEN}: {waits[SLOW_OPEN]}, the others at most {others:.2f} s, passes in the open '
                     f'{[t for t, (_, p) in waits.items() if p]}'))
    return all_of(*out, check(True, '; '.join(notes)))


@claim('2-thaw', '2, what decides it', 'the synchronization\'s request at the server, by its log: in the second of the '
       'thaw on the open\'s connection in bg-a-amcoff-r1, bg-b-amcoff-r2, r5, r6, r8, r9, r11 to r14, r16 to r21, '
       'r23 to r25, r29 to r41 and r43; in the second of the thaw on a new connection in bg-d-amcoff-r1, '
       'bg-b-amcoff-r4, r7, r10, r15, r22, r26 to r28 and r42; none in bg-b-amcoff-r1 and r3; with the setting on, on '
       'a new connection in the second of the thaw in all 16 runs of states a, b and d; within 2 s of the thaw in '
       'r29, r36, r38, r40 and r41, whose answer at the thaw reached the device late (2-watched-delivery)')
def _(x):
    out = []
    for t, part in held_runs(x, 'off') + held_runs(x, 'on'):
        first, at = open_and_thaw(part, t, 2 if t in B_LATE else 1)
        got = 'none' if not at else ('same' if at[0][1] == first[1] else 'new')
        want = 'same' if t in SAME_CONN else 'none' if t in NO_REQUEST else 'new'
        out.append(check(got == want, '', f'{t}: {got}, wanted {want} ({first}, {at})'))
    return all_of(*out, check(True, f'off: {len(SAME_CONN)} on the open\'s connection, {len(NEW_CONN)} on a new one, '
                              f'{len(NO_REQUEST)} none; on: all on a new one'))


def packets(lines, day):
    """tcpdump's lines of a watched run: (UTC time, source, destination, flags, the rest)."""
    out = []
    for y in lines:
        m = re.match(r'^(\d\d:\d\d:\d\d\.\d+) IP (\S+) > (\S+): Flags \[(\S+)\](.*)$', y)
        if m:
            t = datetime.strptime(f'{day} {m.group(1)}', '%Y-%m-%d %H:%M:%S.%f').replace(tzinfo=UTC)
            out.append((t, m.group(2), m.group(3).rstrip(':'), m.group(4), m.group(5)))
    return out


def watched(x, t):
    """A watched run read off its packets: the open's last GET and the synchronization's on the host's
    loopback, (time, port) each, what the server sent on that connection first after the thaw
    ('answered' or 'reset') and when, and the first GET on another port after the thaw."""
    lg, inst = x.rep.log(t), x.rep.inst(t)
    fz, th = lg.freeze()[0], lg.thaw()[0]
    day = th.strftime('%Y-%m-%d')
    pk = packets(inst["the packets of port 8080 on the host's loopback"], day)
    gets = [(w, src.rsplit('.', 1)[1]) for w, src, dst, _f, rest in pk
            if dst == '127.0.0.1.8080' and f'HTTP: GET /kpg-{t}.kdbx ' in rest]
    opened = [g for g in gets if g[0] < fz][-1]
    sync = next(g for g in gets if fz < g[0] < th)
    first = next(((w, 'reset' if 'R' in f else 'answered') for w, src, dst, f, rest in pk
                  if src == '127.0.0.1.8080' and dst == f'127.0.0.1.{sync[1]}' and w > th - timedelta(seconds=1) and
                  ('R' in f or 'HTTP/1.1 ' in rest)), (None, 'nothing'))
    again = next((g for g in gets if g[0] > th - timedelta(seconds=1) and g[1] != sync[1]), None)
    return opened, sync, first, again


@claim('2-watched', '2, what decides it', 'in each watched run (bg-b-amcoff-r4 to r43): the synchronization\'s request '
       'went out 0.65 to 1.36 s after the step pressing Save began, on the open\'s connection, and waited in the server\'s '
       'socket until the thaw; at the thaw the server answered it on that connection in r5, r6, r8, r9, r11 to r14, '
       'r16 to r21, r23 to r25, r29 to r41 and r43, and reset the connection in r4, r7, r10, r15, r22, r26 to r28 and '
       'r42, each within 0.01 s of the thaw, and after the reset the program sent the request again on a new '
       'connection within 0.1 s; in every run the program logged the conflict within 2 s of the thaw')
def _(x):
    out, delays = [], []
    for t in B_WATCHED:
        lg, inst = x.rep.log(t), x.rep.inst(t)
        opened, sync, (when, what), again = watched(x, t)
        delay = after(lg.time(lg.step(r'tap menu_save$')), sync[0])
        delays.append(delay)
        waiting = [y for y in inst["the host's connections to and from port 8080, each change"]
                   if re.search(rf'rq=13[67] sq=0 \S+:8080 > \S+:{sync[1]} rclone$', y)]
        th = lg.thaw()[0]
        want = 'answered' if t in B_ANSWERED else 'reset'
        ok = sync[1] == opened[1] and 0.65 <= round(delay, 2) <= 1.36 and waiting and what == want and \
            abs(after(th, when)) <= 0.01
        if want == 'reset':
            ok = ok and again is not None and 0 <= after(when, again[0]) <= 0.1
        logged = inst["the program's lines of the device log"]
        day = th.strftime('%Y-%m-%d')
        conflict = [datetime.strptime(f'{day} {y[:12]}', '%Y-%m-%d %H:%M:%S.%f').replace(tzinfo=UTC)
                    for y in logged if 'KP2A: Conflict. True True True' in y]
        ok = ok and any(abs(after(th, c)) <= 2 for c in conflict)
        out.append(check(bool(ok), '', f'{t}: {opened}, {sync}, {delay:.2f} s, waiting {len(waiting)}, {what} at '
                         f'{when}, again {again}, conflict {conflict}'))
    return all_of(*out, check(True, f'{len(B_WATCHED)} runs, the request {min(delays):.2f} to {max(delays):.2f} s '
                              'after the press on Save'))


@claim('2-watched-device', '2, what decides it', 'after the server\'s reset, the device\'s connection tracking closed the '
       'open\'s connection at the thaw (r4, r7, r10, r15, r22, r26 to r28, r42), and on the device\'s wlan0 the reset '
       'came before the new connection\'s first packet (all but r4, whose device was not captured)')
def _(x):
    out = []
    for t in B_RESET:
        lg, inst = x.rep.log(t), x.rep.inst(t)
        day = lg.thaw()[0].strftime('%Y-%m-%d')
        dev = inst["the device's sockets to port 8080 and its connection tracking, each change"]
        closed = [y for y in dev if re.search(r' ct ipv4 2 tcp 6 CLOSE src=10\.0\.2\.16 ', y)]
        pk = packets(inst["the packets of port 8080 on the device's wlan0"], day)
        resets = [w for w, src, dst, f, _r in pk if src == '10.0.2.2.8080' and 'R' in f]
        syns = [w for w, src, dst, f, _r in pk if dst == '10.0.2.2.8080' and f == 'S']
        seen = (t == 'bg-b-amcoff-r4' and not pk) or (resets and any(0 <= after(resets[0], s) <= 0.1 for s in syns))
        out.append(check(bool(closed and seen), '', f'{t}: closed {closed[:1]}, resets {resets}, syns {syns}'))
    return all_of(*out, check(True, f'{len(B_RESET)} runs'))


def crossings(x, t):
    """At the thaw of a watched run, in seconds: the server's first answer on the open's connection
    from the host's loopback to the device's wlan0, the program's next request after the answer
    reached it, and that request from the device's wlan0 to the host's loopback; None where the
    device's packets were not captured. The device's clock is its own, so each crossing is read
    against the offset of the open's last request, the device's packet of it against the host's."""
    lg, inst = x.rep.log(t), x.rep.inst(t)
    fz, th = lg.freeze()[0], lg.thaw()[0]
    day = th.strftime('%Y-%m-%d')
    dev = packets(inst["the packets of port 8080 on the device's wlan0"], day)
    if not dev:
        return None
    host = packets(inst["the packets of port 8080 on the host's loopback"], day)
    get = f'HTTP: GET /kpg-{t}.kdbx '
    opened, _sync, (answered, _what), _again = watched(x, t)
    d_gets = [w for w, _s, dst, _f, rest in dev if dst == '10.0.2.2.8080' and get in rest]
    d_open = [w for w in d_gets if w < fz][-1]
    offset = after(opened[0], d_open)
    d_sync = next(w for w in d_gets if w > d_open)
    d_answer = next(w for w, src, _d, f, rest in dev
                    if src == '10.0.2.2.8080' and w > d_sync and ('R' in f or 'HTTP/1.1 ' in rest))
    d_next = next(w for w in d_gets if w > d_answer)
    h_next = next(w for w, _s, dst, _f, rest in host if dst == '127.0.0.1.8080' and get in rest and w > th)
    return after(answered, d_answer) - offset, after(d_answer, d_next), after(d_next, h_next) + offset


@claim('2-watched-delivery', '2, what decides it', 'at the thaw, each crossing read against the offset of the device\'s '
       'clock at the open\'s request: the server\'s answer on the open\'s connection reached the device\'s wlan0 within '
       '0.06 s in every watched run but r4, whose device was not captured, and r29, r36, r38, r40 and r41, all with '
       'Windows\' page combining on, where it took 1.50 to 1.76 s; the program sent its next request 0.006 to 0.18 s '
       'after the answer reached it, and the request reached the host within 0.01 s')
def _(x):
    got = {t: crossings(x, t) for t in B_WATCHED}
    seen = {t: c for t, c in got.items() if c}
    late = sorted((t for t, c in seen.items() if c[0] > 0.06), key=B_WATCHED.index)
    downs = [seen[t][0] for t in late]
    turns = [c[1] for c in seen.values()]
    ups = [c[2] for c in seen.values()]
    note = (f'{len(seen)} runs captured, late {late}, {min(downs):.3f} to {max(downs):.3f} s; on time at most '
            f'{max(c[0] for t, c in seen.items() if t not in late):.3f} s; the next request {min(turns):.3f} to '
            f'{max(turns):.3f} s; back {min(ups):+.3f} to {max(ups):+.3f} s')
    return check([t for t, c in got.items() if not c] == ['bg-b-amcoff-r4'] and late == B_LATE and
                 set(late) <= set(B_COMBINING) and round(min(downs), 2) >= 1.50 and round(max(downs), 2) <= 1.76 and
                 min(c[0] for c in seen.values()) >= 0 and 0.006 <= round(min(turns), 3) and
                 round(max(turns), 2) <= 0.18 and max(abs(u) for u in ups) <= 0.01, note, note)


def snapshot(lines):
    """A watched point's snapshot, by its parts."""
    parts, name = {'connectivity': []}, 'connectivity'
    for y in lines:
        if y.startswith('-- '):
            name = y[3:]
            parts[name] = []
        else:
            parts[name].append(y.strip())
    return parts


@claim('2-watched-state', '2, what decides it', 'at the press on Save, at the thaw and 5 s after it in every watched run: '
       'the default network the Wi-Fi, it and the mobile network connected; no job of the program; its one alarm the '
       'database\'s lock after its timeout; no restriction of its network; the device active, the screen on and awake; '
       'the program in the standby bucket 10 (active); at the thaw and after it BackgroundSyncService in the foreground')
def _(x):
    out = []
    for t in B_WATCHED:
        inst = x.rep.inst(t)
        for point in ('save', 'thaw', 'thaw5'):
            lines = inst[f'at {point}']
            uid = re.search(r"the program's user id (\d+)", lines[0]).group(1)
            p = snapshot(lines[1:])
            net = next((y.split(': ', 1)[1] for y in p['connectivity'] if y.startswith('Active default network: ')), '')
            wifi = [y for y in p['connectivity'] if 'type: WIFI' in y]
            mobile = [y for y in p['connectivity'] if 'type: MOBILE' in y]
            alarms = [y for y in p['alarms'] if 'keepass2android.keepass2android}' in y]
            tags = [y for y in p['alarms'] if y.startswith('tag=') and 'keepass2android' in y]
            ok = (wifi and f'network{{{net}}}' in wifi[0] and 'state: CONNECTED/CONNECTED' in wifi[0] and mobile and
                  'state: CONNECTED/CONNECTED' in mobile[0] and
                  not [y for y in p['jobs'] if f'#u0a{int(uid) - 10000}/' in y] and
                  len(alarms) == len(tags) and all('lock_database_by_timeout' in y for y in tags) and
                  'Restrict background: false' in p['policy'] and 'Restrict power: false' in p['policy'] and
                  'mState=ACTIVE mLightState=ACTIVE' in p['idle'] and 'mScreenOn=true' in p['idle'] and
                  'mWakefulness=Awake' in p['power'] and p['standby'] == ['10'])
            if point != 'save':
                bss = [i for i, y in enumerate(p['services']) if 'BackgroundSyncService' in y]
                ok = ok and bss and p['services'][bss[0] + 1].startswith('isForeground=true')
            out.append(check(bool(ok), '', f'{t} {point}: network {net}, {len(alarms)} alarms, {p.get("standby")}'))
    return all_of(*out, check(True, f'{len(B_WATCHED)} runs, 3 points each'))


@claim('2-idlerace', '2, what decides it', 'rclone held so without the emulator (idlerace.py): a connection left alone '
       'closed after 60.0 s; with the thaw 25 s after the last answer, 6 of 6 requests answered; with the idle time run '
       'out in the stop, 10 of 18 answered and 8 of 18 reset')
def _(x):
    rec = read(os.path.join(HERE, '..', 'scripts', 'probe', 'recorded', 'idlerace.txt'))
    return check(any(y.endswith('left alone: closed (FIN) after 60.0 s') for y in rec) and
                 any(y.endswith('control: 6 connections: answered 6') for y in rec) and
                 any(y.endswith('race: 18 connections: answered 10, reset 8') for y in rec),
                 'closed after 60.0 s; 6 of 6; 10 answered, 8 reset', f'{rec[-1:]}')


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
    return check(lg.rc().startswith('### case rc=0') and lg.prefs('set A') == {'permit_cleartext_traffic': 'true'},
                 '1 run, A')


@claim('3-A-sequence', '3, case A, sequence', 'open; server stopped; P2 edited and saved (to the cache, no question); '
       'SNEW-fixed put; server started; More options, Synchronize database...')
def _(x):
    lg = x.log(CANCEL['A'])
    ok, rx = in_order(lg, [r'include k2a-sy-open$', r'host sh \S+/rclone\.sh stop$', r'appendpw entry_password -phone$',
                           r'tap menu_save$', r'ifthen Merge\.changes 3 ', r'host sh \S+/srv-put\.sh \S+ \S+/SNEW-fixed\.kdbx$',
                           r'host sh \S+/rclone\.sh start$', r'tap More\.options$', r'tap \^Synchronize\.database'])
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
        # "That day" is the device's own date at the save, its clock an hour ahead of UTC: the
        # save's UTC time plus the hour.
        at = lg.time(save) if save > 0 else when(re.match(r'^### (\S+?)Z? ', lg.header()).group(1))
        day = at + LOCAL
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
                        all(w['server'] == x.snew12() and w['version'] == as_watched(c.sha) and
                            w['base'] == as_watched(x.base('SOLD').sha) for w in ws),
                        f'{t}: 15 s watched, nothing written; the base version SOLD\'s hash',
                        f'{t}: {ws}'),
                  check(x.dump(t, 'server-after-cancel').sha == x.base('SNEW-fixed').sha, 'the server SNEW-fixed'),
                  phone_copy(c, t))


def cancel_next(x, case):
    t = CANCEL[case]
    lg = x.log(t)
    md = lg.merge_dialogs()
    sync = lg.step(r'tap \^Synchronize\.database', lg.step(r'include k2a-sy-sync$'))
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
                return check(lg.rc().startswith('### case rc=0') and
                             lg.prefs('set B') == dict(B_PREFS, permit_cleartext_traffic='true'), '1 run, B')

            @claim('3-B-sequence', '3, case B, sequence', 'open; SNEW-fixed put on the server; P2 edited and saved')
            def _(x):
                ok, rx = in_order(x.log(CANCEL['B']), [r'include k2a-sy-open$',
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
    return each(list(CANCEL.values()), lambda t: check(x.log(t).rc().startswith('### case rc=0') and not x.log(t).failed(),
                                                       '', t), '2 runs')


# ------------------------------------------------------------------ 4 six alternating turns

@claim('4-runs', '4, adv-r1', '1 counted run, opened over WebDAV from preferences A')
def _(x):
    lg = x.log(ADV)
    return check(lg.rc().startswith('### case rc=0') and not lg.failed() and
                 lg.prefs('set A') == {'permit_cleartext_traffic': 'true'} and lg.step(r'include k2a-sy-open$') >= 0,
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
        'merged by the first look, 30 s after the press on Save: step a and P2 the phone\'s', 'the same file'),
    3: ('the desktop, reachable: step b: X1 deleted with its record, DZ, Q1 q1-desktop at 2026-11-01T18:00Z',
        'turn 2\'s file with step b', 'turn 2\'s file'),
    4: (('the phone, the server stopped: Q1, Q2, Q3 saved; no dialog, no message (the events at each save: the '
         'entry\'s keyboard notification and the program\'s window, at two of them the progress window "Working...")'),
        'turn 3\'s file', 'the phone\'s three passwords, nothing of step b'),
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
            save = lg.tapped('Save', lg.step(r'include k2a-sy-pw-P2$'))
            return check(save > 0 and lg.step(r'host sh \S+/rclone\.sh stop$') > save and o and not o[0][1] and
                         not lg.merge_dialogs(), 'P2 saved while the server was reachable; no dialog')
        if col == 'server':
            save = lg.tapped('Save', lg.step(r'include k2a-sy-pw-P2$'))
            w = lg.watch('turn-2')
            s = d('server-turn-2')
            gap = after(lg.time(save), w[0]['t']) if w else -1
            return check(w and whole(gap) == 30 and w[0]['server'] == s.sha[:12] == w[0]['version'][:12] and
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
            stop = lg.step(r'host sh \S+/rclone\.sh stop$')
            saves = [lg.step(r'include k2a-sy-pw-' + a + r'-offline$') for a in ('Q1', 'Q2', 'Q3')]
            ev = [lg.events('save-' + a) for a in ('Q1', 'Q2', 'Q3')]
            quiet = all(any(y == NOTE.format(a) for y in e) and WINDOW in e and
                        all(y in (NOTE.format(a), WINDOW) or WORKING.match(y) for y in e)
                        for a, e in zip(('Q1', 'Q2', 'Q3'), ev, strict=True))
            working = [a for a, e in zip(('Q1', 'Q2', 'Q3'), ev, strict=True) if any(WORKING.match(y) for y in e)]
            nrec = [r['title'] for r in lg.notif('turn-4')]
            return check(0 < stop < saves[0] < saves[1] < saves[2] and quiet and len(working) == 2 and
                         nrec == ['Q3', 'Keepass2Android'] and not lg.merge_dialogs(),
                         f'stopped; Q1, Q2, Q3 saved; the keyboard notification and the window, the progress window '
                         f'at {working}', f'events {ev}, notifications {nrec}')
        if col == 'server':
            return check(d('server-turn-4').sha == d('server-turn-3').sha, 'turn 3\'s file')
        c = d('cache-turn-4')
        return check(all(c.pw(a)[0] == PHONE[a] for a in ('Q1', 'Q2', 'Q3')) and not item(c, 'DZ') and
                     c.has(r'^E X1 parent ') and 'q1-desktop' not in c.pw('Q1')[1], 'the phone\'s three, nothing of b')
    if n == 5:
        if col == 'done':
            c_in, c, pb = d('desk-c-in'), d('desk-c'), d('phone-before-c')
            stop, start = lg.step(r'host sh \S+/rclone\.sh stop$'), lg.step(r'host sh \S+/rclone\.sh start$')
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
        start = lg.step(r'host sh \S+/rclone\.sh start$')
        ok = (start > 0 and lg.step(r'host sh \S+/watch\.sh \S+ 60 server-back$') > start and len(ws) == 1 and
              ws[0]['server'] == d('SNEW').sha[:12] and ws[0]['version'] == as_watched(d('phone-before-sync').sha))
        return check(ok, 'started; 60 s, one watch line: the server SNEW, the cache the phone\'s copy', f'{ws}')
    if col == 'done':
        o = lg.outcomes('Merge.changes')
        return check(lg.step(r'tap \^Synchronize\.database', lg.step(r'include k2a-sy-sync$')) > 0 and o and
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


@claim('4-repeats', '4, after the table', 'the race\'s six repeats of the six turns ended with the same final file, '
       'item for item in the read-back, with no dialog in any')
def _(x):
    def items(line):
        return line.rsplit(' | ', 1)[0]
    want = items(x.verdicts.get((ADV, 'server'), ''))
    out = []
    for t in ADV_REPEATS:
        s, c = x.rep.verdicts.get((t, 'server'), ''), x.rep.verdicts.get((t, 'cache'), '')
        out.append(check(want and items(s) == want and items(c) == want and not x.rep.log(t).merge_dialogs(), '',
                         f'{t}: {items(s)[-80:]}'))
    return all_of(*out, check(True, f'{len(ADV_REPEATS)} repeats: {want[:60]}...'))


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
    return check(x.log(SFTP['2']).rc().startswith('### case rc=0') and not x.log(SFTP['2']).failed(), '1 run')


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
    return check(x.log(SFTP['4']).rc().startswith('### case rc=0') and not x.log(SFTP['4']).failed(), '1 run')


@claim('5-4-showed', '5, case 4, what the program showed', 'the four password edits and phone-new saved with no '
       'question; "Merge changes?" at "Synchronize cache copy with source"; nothing at Synchronize database... after it')
def _(x):
    lg = x.log(SFTP['4'])
    cache = lg.step(r'tap \^Work\.on\.internal\.cache\.only\$')
    saves = lg.all(r'\] \S+:\d+ tap menu_save$')
    put = lg.step(r'host sh \S+/mksnew-bg\.sh ')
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
            # Only Keepass2Android's write drops the per-key time; KeePass keeps the time it was
            # given.
            out.append(check(item_cell(s, name, None) and item(po, name) and item(so, name), '', name))
            continue
        out.append(check(all(item_cell(d, name, None) for d in (s, po, so)), '', name))
    out.append(check(item_cell(po, 'Q3', 'desk only') and item_cell(so, 'Q3', 'phone only'), 'Q3: the arriving copy\'s'))
    return all_of(*out)


@claim('5-totals', '5, after the table', '1 + 1 = 2 counted runs')
def _(x):
    return each(list(SFTP.values()), lambda t: check(x.log(t).rc().startswith('### case rc=0'), '', t), '2 runs')


# ------------------------------------------------------------------ 7 not run, and why

@claim('7-more-repeats', '7, more repeats', 'with the setting off, state b 43 times (42 repeats) and every other '
       'state once; with it on, state a once, state b twice, state c three times (two repeats), state d thirteen times '
       '(ten repeats)')
def _(x):
    runs = {(s, 'off'): len(OFF[s]) + sum(1 for t in REPEATS if t.startswith(f'bg-{s}-amcoff-')) for s in 'abcd'}
    runs.update({(s, 'on'): len(ON[s]) + sum(1 for t in REPEATS if t.startswith(f'bg-{s}-amcon-')) for s in 'abcd'})
    want = {('a', 'off'): 1, ('b', 'off'): 43, ('c', 'off'): 1, ('d', 'off'): 1, ('a', 'on'): 1, ('b', 'on'): 2,
            ('c', 'on'): 3, ('d', 'on'): 13}
    logs = {f[:-4] for f in os.listdir(os.path.join(x.repeats, 'logs', 'sync')) if f.endswith('.log')}
    return check(runs == want and set(C_REPEATS + D_REPEATS + B_REPEATS) <= logs, f'{runs}',
                 f'runs {runs}, repeats {sorted(logs)}')


@claim('7-question-stands', '7, a second save while the question stands', 'BACK left the dialog in all 44 off '
       'runs where it stood, bg-b-amcoff-r2 and r4 to r43 among them, and after a restart the open raised it again '
       'before the group list could be reached, 44 runs of 44; in bg-b-amcoff-r1 and r3 no question stood on return, '
       'and the second save asked it itself')
def _(x):
    return all_of(each(STOOD, lambda t: off_question_left(x, t), '3 of 3'),
                  each(B_STOOD, lambda t: off_question_left(x.rep, t), f'{len(B_STOOD)} of {len(B_STOOD)}'),
                  cell(x, 'b', 'off', 'return', B_OFF), cell(x, 'b', 'off', 'left', B_OFF),
                  *[b_off_cell(x.rep, col, t) for t in B_NO_QUESTION for col in ('return', 'left')])


@claim('7-screen-off', '7, a long time with the screen off', 'the screen off for 50 to 56 s per run')
def _(x):
    gaps = []
    for t in OFF['d'] + ON['d']:
        lg = x.log(t)
        a, b = lg.step(r'key SLEEP$'), lg.step(r'key WAKEUP$')
        gaps.append(after(lg.time(a), lg.time(b)))
    return check((whole(min(gaps)), whole(max(gaps))) == (50, 56), f'{len(gaps)} runs, {min(gaps):.1f} to '
                 f'{max(gaps):.1f} s', f'{[round(g, 1) for g in gaps]}')


@claim('7-race', '7, the race on demand', 'its exception once, caught, in bg-b-amcon-r2, and in none of the race\'s 20 '
       'runs; no run crashed')
def _(x):
    fatal, dup = race_met(x.logcat(CAUGHT))
    return all_of(check(not fatal and len(dup) == 1, 'bg-b-amcon-r2: the exception once, no crash'), race_none(x))


# ------------------------------------------------------------------ 8 what the setting loses

@claim('8-no-question', '8', 'with the setting on, no "Merge changes?" question in any of the 8 runs that had it, 7 in '
       'section 2 and 1 in section 4, or in the 18 repeats; every such run showed and stored "Synchronize in '
       'background" on')
def _(x):
    runs = [(t, x) for t in [*ALL_ON, ADV]] + [(t, x.rep) for t in ON_REPEATS]
    return each(runs, lambda tp: all_of(no_merge_question(tp[1], tp[0]),
                                        check(screen_shown_on(tp[1].log(tp[0])), '', f'{tp[0]}: the screen')),
                f'{len(runs)} runs')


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
    root, repeats = GROUND, None
    if '--root' in argv:
        root = os.path.abspath(argv[argv.index('--root') + 1])
    if '--repeats' in argv:
        repeats = os.path.abspath(argv[argv.index('--repeats') + 1])
    x = Ctx(root, repeats)
    known = expected.known('k2a-background', [c[0] for c in CLAIMS])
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
    unexpected = set(bad) - known
    missing = known - set(bad)
    print(f"== {len(CLAIMS)} claims, {len(CLAIMS) - len(bad)} hold, {len(bad)} do not: {', '.join(bad) or 'none'}")
    if unexpected or missing:
        print(f'== UNEXPECTED: {sorted(unexpected)}; listed in scripts\\expect\\k2a-background.txt but held: '
              f'{sorted(missing)}')
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
