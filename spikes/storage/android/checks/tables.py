"""Holds every table of `papers\\ground\\measured-android.md` to the ground: written on the branch.

What is checked is the ground's first part, at the root of `ground\\`: the read-back of every file a
program saved on the emulator or the source harness wrote for its cells, its diff against the file
it was given, KeePassLib's Synchronize of it back into KeePass (step 8), the step logs, and beside
them the sessions' run logs in `ground\\sessions\\`, with the programs' pins, the emulator and every
case's outcome and times. Each claim below is one cell, row or sentence of the paper, named by its
section; the check states it over the dumps and logs, prints `holds` or `DOES NOT HOLD` with the
lines that decide it, and exits 0 when exactly the claims listed in `scripts\\expect\\tables.txt` do
not hold. KeePassLib's side fact of 1.3 is read where the probe keeps it, `probe\\recorded\\`.

Three readings are this checker's, not the paper's, and are applied everywhere:

- a `parent` line names the parent by identifier and then by name, so a rename of G changes the
  parent line of everything in G; a carrier is compared with the name in parentheses taken off;
- "the entry the run added" is the entry with an identifier the base does not fix, printed `~...`,
  and the lines that count it (`F groups ... entries`, `children`) are set aside with it;
- "a moment of the run" is a time from 2026-11-15 on, which no base fixes.

    uv run --no-project python -I -X utf8 spikes\\storage\\android\\checks\\tables.py [-v] [--root <dir>]
    ... tables.py --bases spikes\\storage\\android\\work\\base    (base claims against a fresh make)
"""
import os
import re
import sys
from collections import Counter
from datetime import datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import expected

GROUND = os.path.join(HERE, '..', 'ground')
# KeePassLib's side fact of 1.3, beside the probe that measured it.
MEMPROT = os.path.join(HERE, '..', 'probe', 'recorded')

T0 = '2026-11-01T10:00:00Z'
# A moment of the run: every time from here on, which no base fixes.
NOW = '2026-11-15'

# The cases of this measurement on the emulator, by program, and the session each ran in.
K2A_CASES = ('rename-g', 'delete', 'merge-CP-r1', 'merge-PC-r1', 'merge-CP-r2', 'merge-PC-r2',
             'merge-CP-r3', 'merge-PC-r3')
KPD_CASES = ('save-argon', 'save-aes', 'save-aes-nocd', 'save-aes-plain', 'edit-e1-password-not-typed',
             'delete', 'menus', 'edit-e1', 'edit-carriers')
# KeePassDroid's two saves with nothing changed (3.4), in session g6.
KPD_FILL = ('edit-e1-unchanged-r1', 'edit-e1-unchanged-r2')
# KeePassDX's cases in session g2, and its step 3 (edit-carriers), which ran in the session `again`.
KDX_CASES = ('merge-fromCP-r1', 'merge-fromPC-r1', 'merge-fromPC-r2', 'merge-fromPC-r3', 'merge-fromCP-r2',
             'edit-e1', 'merge-fromCP-r3', 'rename-g')
KDX_AGAIN = ('edit-carriers',)
# The cells the source harness makes, by program (1.4).
SOURCE = {'k2a': ('save-argon', 'save-aes', 'save-aes-nocd', 'save-aes-plain', 'edit-e1', 'edit-carriers', 'move'),
          'kpd': (),
          'kpdx': ('save-argon', 'save-aes', 'save-aes-nocd', 'save-aes-plain', 'delete', 'move')}
# The table of 1.1: program, package, its download directory, the file's SHA-256, the signer's, the
# versionCode, and the sessions whose run logs hold the program's check.
PINS = (
    ('Keepass2Android', 'keepass2android.keepass2android', 'k2a-1.15-r6',
     '5c446a4fff3ac3fe29b07724dff59e756738eb1fd6611281cd594e421817891d',
     '0bf8056d3a394ed7c77173c4b42c800565b4f0a42977569cf3472c271c562939', '254', ('g1',)),
    ('KeePassDroid', 'com.android.keepass', 'kpd-2.7',
     '513b2555dbebf8324d81455642f1b709c3692e7558110b576f90f715035ca762',
     '692ed2f00824264edf569615b448a96f0220fd57137e03e146df3647ef6e4cf5', '223', ('g1', 'g6')),
    ('KeePassDX', 'com.kunzisoft.keepass.libre', 'kpdx-4.5.8',
     '8aaac6a0c55a9de760147990856726e197efbbcdc5ce2f6bfb4d4ab2a3d65f74',
     '7d55b8af210381aabf960f07e17cf7857b6d2a642ca2da6bf0bdf1b200362f04', '45800', ('g2', 'again')),
)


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

    def one(self, prefix):
        got = [x for x in self.lines if x.startswith(prefix)]
        return got[0] if len(got) == 1 else None


def norm(line):
    return re.sub(r' parent (\S+) \(.*\)$', r' parent \1', line)


def matching(d, rx):
    r = re.compile(rx)
    return Counter(norm(x) for x in d.lines if r.search(x))


def kept(b, r, rx):
    """The lines matching rx are the same in b and r, and b has some."""
    a, c = matching(b, rx), matching(r, rx)
    if not a:
        return False, 'the base has no line matching ' + rx
    if a == c:
        return True, f'{sum(a.values())} lines alike'
    return False, delta_text(a, c)


def delta_text(a, c, limit=6):
    gone = list((a - c).elements())
    new = list((c - a).elements())
    out = ['< ' + x for x in gone[:limit]] + ['> ' + x for x in new[:limit]]
    more = len(gone) + len(new) - len(out)
    return ' | '.join(x[:110] for x in out) + (f' | ... {more} more' if more > 0 else '')


def changed(b, r, rx):
    a, c = matching(b, rx), matching(r, rx)
    return list((a - c).elements()), list((c - a).elements())


def value(d, prefix):
    x = d.one(prefix)
    return None if x is None else x[len(prefix):].strip()


def all_of(*checks):
    notes = []
    for ok, note in checks:
        notes.append(note)
        if not ok:
            return False, note
    return True, '; '.join(n for n in notes if n)[:200]


def check(cond, note_ok, note_bad=None):
    return (True, note_ok) if cond else (False, note_bad or ('not: ' + note_ok))


def present(d, rx, note=None):
    got = d.get(rx)
    return check(bool(got), note or ('present: ' + (got[0][:100] if got else rx)),
                 'absent: ' + rx)


def absent(d, rx, note=None):
    got = d.get(rx)
    return check(not got, note or ('absent: ' + rx), 'present: ' + (got[0][:100] if got else ''))


def moved(b, r, node, what):
    x, y = value(b, node + ' ' + what), value(r, node + ' ' + what)
    return check(x is not None and y is not None and x != y, f'{node} {what} {x} -> {y}')


def same(b, r, node, what):
    x, y = value(b, node + ' ' + what), value(r, node + ' ' + what)
    return check(x is not None and x == y, f'{node} {what} unchanged ({x})',
                 f'{node} {what} {x} -> {y}')


def version_added(b, r, alias, h, with_cd):
    """r's history item h of alias holds b's current strings, attachments, tags (and custom data)."""
    kinds = r'(S|A|tags)' + ('|CD' if with_cd else '')
    cur = [x[len(f'E {alias} '):] for x in b.get(rf'^E {alias} ({kinds}) ')
           if not x.startswith(f'E {alias} H')]
    cur = [x for x in cur if re.match(kinds + r'\b', x)]
    hist = {x[len(f'E {alias} {h} '):] for x in r.get(rf'^E {alias} {h} ')}
    missing = [x for x in cur if x not in hist]
    if not with_cd:
        extra = [x for x in hist if x.startswith('CD ')]
        if extra:
            return False, 'the item holds custom data: ' + extra[0][:80]
    n0, n1 = value(b, f'E {alias} history.count'), value(r, f'E {alias} history.count')
    if missing:
        return False, f"the item {h} lacks: {' | '.join(missing[:3])[:160]}"
    ok = n0 is not None and n1 is not None and int(n1) == int(n0) + 1
    return check(ok, f'history {n0} -> {n1}; item {h} holds the {len(cur)} lines of the version before')


def outside_kept(b, r, cells):
    """Every line not about a cell (or the run's own entry) is as in b."""
    skip = re.compile(r'^(E ~|F groups |G \S+ children |' + cells + ')')
    a = Counter(norm(x) for x in b.lines if not skip.search(x))
    c = Counter(norm(x) for x in r.lines if not skip.search(x))
    return check(a == c, 'every line outside the cells as in the base', delta_text(a, c))


def alike(dumps, ignore=None):
    def nz(d):
        return [x for x in d.lines if not x.startswith('E ~') and not (ignore and re.search(ignore, x))]
    first = nz(dumps[0])
    bad = [os.path.basename(d.path) for d in dumps[1:] if nz(d) != first]
    return check(not bad, f'{len(dumps)} runs read back alike', 'differ: ' + ', '.join(bad))


def only_changes(b, r, allowed):
    """Lines that differ between b and r, the run's own entry set aside, all match allowed."""
    skip = re.compile(r'^(E ~|F groups |G \S+ children )')
    a = Counter(norm(x) for x in b.lines if not skip.search(x))
    c = Counter(norm(x) for x in r.lines if not skip.search(x))
    gone, new = list((a - c).elements()), list((c - a).elements())
    ok_rx = re.compile(allowed)
    bad = [x for x in gone + new if not ok_rx.search(x)]
    return check(not bad, f'{len(gone) + len(new)} lines differ, all of them {allowed}',
                 'also differs: ' + ' | '.join(x[:100] for x in bad[:4]))


class Ctx:
    def __init__(self, root, bases):
        self.root, self.bases = root, bases
        self.cache = {}

    def d(self, *parts):
        p = os.path.join(self.root, *parts)
        if p not in self.cache:
            self.cache[p] = Dump(p)
        return self.cache[p]

    def base(self, name):
        p = os.path.join(self.bases, name + '.kdbx.dump.txt')
        if p not in self.cache:
            self.cache[p] = Dump(p)
        return self.cache[p]

    def run(self, prog, tag, name=None):
        return self.d('runs', prog, tag, (name or f'{prog}-{tag}') + '.kdbx.dump.txt')

    def sync(self, label, which):
        return self.d('sync', label, which + '.dump.txt')

    def log(self, *parts):
        return read(os.path.join(self.root, 'logs', *parts))

    def session(self, name):
        """A session's run log, in `sessions\\` as the ground lays it out."""
        p = os.path.join(self.root, 'sessions', name + '.log')
        if p not in self.cache:
            self.cache[p] = read(p)
        return self.cache[p]


CLAIMS = []


def claim(cid, where, text):
    def wrap(fn):
        CLAIMS.append((cid, where, text, fn))
        return fn
    return wrap


# ------------------------------------------------------------------ 1.1, 1.2 the programs and the emulator

def apk_block(log, dl):
    """The lines `verify-apks.sh` printed for the APK in the download directory `dl`."""
    out, inside = [], False
    for y in log:
        if y.startswith('  === '):
            inside = y.startswith(f'  === dl/{dl}/')
        elif not y.startswith('  '):
            inside = False
        elif inside:
            out.append(y.strip())
    return out


@claim('1.1-pins', '1.1, the table', "each program held at its sessions' start (Keepass2Android and KeePassDroid "
       "in g1, KeePassDroid in g6, KeePassDX in g2 and again): the file's SHA-256, a verifying signature, one signer "
       'with the pinned digest, the versionCode, and the installed APK the pinned file')
def _(x):
    out = []
    for name, pkg, dl, sha, signer, code, sessions in PINS:
        for session in sessions:
            log = x.session(session)
            block = apk_block(log, dl)
            signed = ('Verifies' in block and 'Number of signers: 1' in block and 'SIGNER MATCH' in block and
                      any(y.endswith('certificate SHA-256 digest: ' + signer) for y in block) and
                      any(f"versionCode='{code}'" in y for y in block))
            installed = f'{pkg} installed apk sha256 {sha} (the pinned file)' in log
            out.append(check(signed and installed, f'{name} in {session}: verified, one signer {signer[:8]}..., '
                             f'versionCode {code}, installed {sha[:8]}...{sha[-4:]}'))
    return all_of(*out)


def case_lines(log):
    """The CASE lines of a run log: (program, tag) to (start, end, rc), the times in UTC."""
    out = {}
    for y in log:
        m = re.match(r'^CASE (\S+)Z (\S+) (\S+): rc=(\d+), ([\d.]+) s:', y)
        if m:
            end = datetime.fromisoformat(m.group(1))
            out[(m.group(2), m.group(3))] = (end - timedelta(seconds=float(m.group(5))), end, int(m.group(4)))
    return out


def part_time(log, part):
    """The UTC time of the run log's first PART line of that name, as hh:mm."""
    for y in log:
        m = re.match(rf'^PART {part} \S+ \S+T(\d\d:\d\d)', y)
        if m:
            return m.group(1)
    return None


@claim('1.2-sessions', '1.2 and 1.4', 'sessions g1 on 2026-12-08 from 00:52 to 03:26 UTC, g2 from 03:26 UTC, '
       'again from 10:56 to 11:46 UTC, g6 from 14:51 to 15:14 UTC: Android 11, API 30, x86_64, emulator 37.2.13.0 '
       '(build 16740729); Keepass2Android\'s and KeePassDroid\'s cases in g1 from 01:09 to 03:02, KeePassDX\'s merges, '
       'step 2 and the rename in g2 from 03:29 to 03:47, its step 3 in again from 10:58 to 11:01, KeePassDroid\'s two '
       'saves with nothing changed in g6 from 14:54 to 14:56; every one ended')
def _(x):
    out = []
    windows = {'g1': ('01:09', '03:02'), 'g2': ('03:29', '03:47'), 'again': ('10:58', '11:01'),
               'g6': ('14:54', '14:56')}
    for session, start, stop, cases in (('g1', '00:52', '03:26', [('k2a', t) for t in K2A_CASES] +
                                         [('kpd', t) for t in KPD_CASES]),
                                        ('g2', '03:26', None, [('kpdx', t) for t in KDX_CASES]),
                                        ('again', '10:56', '11:46', [('kpdx', t) for t in KDX_AGAIN]),
                                        ('g6', '14:51', '15:14', [('kpd', t) for t in KPD_FILL])):
        log = x.session(session)
        lines = case_lines(log)
        got = [lines.get(c) for c in cases]
        missing = [' '.join(c) for c, g in zip(cases, got) if g is None]
        failed = [' '.join(c) for c, g in zip(cases, got) if g is not None and g[2] != 0]
        known = [g for g in got if g is not None]
        first = min(g[0] for g in known).strftime('%H:%M') if known else None
        last = max(g[1] for g in known).strftime('%H:%M') if known else None
        out += [check(any(y.startswith('android 11 api 30 abi x86_64,') for y in log) and
                      any(y.startswith('emulator Android emulator version 37.2.13.0 (build_id 16740729)') for y in log),
                      f'{session}: Android 11, API 30, x86_64; emulator 37.2.13.0, build 16740729'),
                check(log[0].startswith('run 20261208T') and part_time(log, 'emulator') == start and
                      (stop is None or part_time(log, 'stopped') == stop),
                      f"{session}: from {part_time(log, 'emulator')} to {part_time(log, 'stopped')} UTC"),
                check(not missing and not failed, f'{session}: {len(cases)} cases, from {first} to {last} UTC, '
                      'every one rc=0', f'{session}: missing {missing}; failed {failed}'),
                check((first, last) == windows[session], f'{session}: the cases from {first} to {last}')]
    return all_of(*out)


# ------------------------------------------------------------------ 1.3 the databases

@claim('1.3-bases', '1.3, the first table', 'S-argon holds every carrier the table lists')
def _(x):
    b = x.base('S-argon')
    return all_of(
        present(b, r'^F version 4\.1$'),
        present(b, r'^F kdf Argon2d it=2 mem=1024KiB par=1$'),
        present(b, r'^G GKPG flags .* search=0 autotype=0 expanded=0 '),
        present(b, r'^G GKPG notes "The plugin'),
        present(b, r'^E R1 S KPG\.Record p=0 len=2861 '),
        present(b, r'^E R1 S KPG\.Secret p=1 '),
        present(b, r'^E R1 S KPG\.20261115T101500Z\.a1b2 p=0 '),
        present(b, r'^E R1 S KPG\.20261115T101501Z\.c3d4 p=1 '),
        present(b, r'^E R1 A authority\.p12 p=1 len=3000 sha=86f51de7a0078da7$'),
        present(b, r'^E R2 A copy\.p12 p=1 len=3000 sha=86f51de7a0078da7$'),
        present(b, r'^E R1 tags \[kpg;record\]$'),
        present(b, r'^E R1 history\.count 3$'),
        present(b, r'^E R1 H2026-11-01T11:00:00Z S KPG\.Record p=0 "\{\\"kind\\":\\"record\\",\\"version\\":1\}"$'),
        absent(b, r'^E R1 H2026-11-01T11:00:00Z S KPG\.2026'),
        present(b, r'^E R1 H2026-11-01T12:00:00Z S KPG\.20261115T101500Z\.a1b2 '),
        absent(b, r'^E R1 H2026-11-01T12:00:00Z A '),
        present(b, r'^E R1 H2026-11-01T13:00:00Z S KPG\.Secret p=1 .*v0'),
        present(b, r'^E R1 H2026-11-01T13:00:00Z A authority\.p12 '),
        present(b, r'^E R1 t\.modified 2026-11-01T14:00:00Z$'),
        present(b, r'^E R1 CD KPG\.cd = '),
        present(b, r'^E R2 S KPG\.20261115T101502Z\.e5f6 p=0 '),
        present(b, r'^E R2 tags \[kpg\]$'),
        present(b, r'^E M1 S KPG\.base p=0 "\{\\"v\\":0\}"$'),
        present(b, r'^E M2 S KPG\.base p=0 "\{\\"v\\":0\}"$'),
        present(b, r'^G G notes "\{\\"kpg\.rules'),
        present(b, r'^G G tags \[kpg\.reader;team\]$'),
        present(b, r'^G G CD KPG = '),
        present(b, r'^E Gm S KPG\.Marker p=0 '),
        present(b, r'^E E1 S Extra p=0 "extra-value-e1"$'),
        present(b, r'^E E1 A e1\.txt p=0 len=600 '),
        present(b, r'^E E1 tags \[work\]$'),
        present(b, r'^E E1 history\.count 3$'),
        absent(b, r'^E E1 H2026-11-01T11:00:00Z S Extra '),
        present(b, r'^E E1 H2026-11-01T12:00:00Z S Extra p=0 "extra-v1"$'),
        present(b, r'^E E1 H2026-11-01T13:00:00Z S Old p=0 '),
        present(b, r'^E E1 CD KPG = '),
        present(b, r'^E N1 parent N '),
        present(b, r'^G N parent G '),
        present(b, r'^M recycleBin enabled=1 group=Bin '),
        present(b, r'^G Bin children groups=0 entries=0$'),
        present(b, r'^D D1 2026-11-01T10:06:00Z$'),
        present(b, r'^D D2 2026-11-01T10:07:00Z$'),
        present(b, r'^M CD KPG\.Profiles = .* @2026-11-01T10:15:00Z$'),
        present(b, r'^M CD KPG\.Untimed = .* @none$'),
        present(b, r'^M historyMaxItems 8 historyMaxSize 5242880 maintenanceHistoryDays 200$'),
    )


@claim('1.3-aes', '1.3, after the first table', 'the AES-KDF variants: S-aes the same content, '
       'S-aes-nocd no node custom data, S-aes-plain no node custom data, no group tags, no per-key time, KDBX 4.0')
def _(x):
    s, a, n, p = x.base('S-argon'), x.base('S-aes'), x.base('S-aes-nocd'), x.base('S-aes-plain')
    return all_of(
        present(a, r'^F kdf AES-KDF rounds=60000$'), present(n, r'^F kdf AES-KDF rounds=60000$'),
        present(p, r'^F kdf AES-KDF rounds=60000$'),
        only_changes(s, a, r'^F kdf '),
        only_changes(s, n, r'^(F kdf | ?E (E1|R1) CD |G G CD )'),
        absent(n, r' CD (?!KPG\.(Profiles|Untimed) )'),
        present(n, r'^G G tags \[kpg\.reader;team\]$'),
        present(p, r'^F version 4\.0$'), absent(p, r'^(E|G) \S+ CD '),
        present(p, r'^G G tags \[\]$'), present(p, r'^M CD KPG\.Profiles = .* @none$'),
        present(a, r'^F version 4\.1$'), present(n, r'^F version 4\.1$'),
    )


@claim('1.3-pair', '1.3, the merge pair table', 'C and P are S-argon changed cell by cell as the table has it')
def _(x):
    s, c, p = x.base('S-argon'), x.base('C'), x.base('P')
    return all_of(
        present(c, r'^E M1 S KPG\.20261115T120000Z\.c p=0 '), present(c, r'^E M1 t\.modified 2026-11-01T15:00:00Z$'),
        present(p, r'^E M1 S KPG\.20261115T140000Z\.p p=0 '), present(p, r'^E M1 t\.modified 2026-11-01T16:00:00Z$'),
        present(c, r'^E M2 S KPG\.20261115T130000Z\.c p=0 '), present(c, r'^E M2 t\.modified 2026-11-01T17:00:00Z$'),
        present(p, r'^E M2 S KPG\.20261115T130000Z\.p p=0 '), present(p, r'^E M2 t\.modified 2026-11-01T17:00:00Z$'),
        present(c, r'^E M1 H2026-11-01T10:50:00Z '), present(p, r'^E M2 H2026-11-01T10:50:00Z '),
        present(c, r'^E NC t\.modified 2026-11-01T15:00:00Z$'), present(p, r'^E NP t\.modified 2026-11-01T16:00:00Z$'),
        present(c, r'^E NC parent GKPG$|^E NC parent GKPG '), present(p, r'^E NP parent GKPG '),
        present(c, r'^E X1 S Title '), present(p, r'^D X1 2026-11-01T16:00:00Z$'), absent(p, r'^E X1 '),
        present(c, r'^D X2 2026-11-01T15:00:00Z$'), absent(c, r'^E X2 '),
        present(p, r'^E X2 S UserName p=0 "changed-in-P"$'), present(p, r'^E X2 t\.modified 2026-11-01T16:00:00Z$'),
        present(c, r'^E Y1 A added-c\.bin p=0 len=1500 '), present(c, r'^E Y1 t\.modified 2026-11-01T15:00:00Z$'),
        absent(p, r'^E Y1 A '),
        present(p, r'^E Y2 tags \[added-p\]$'), present(p, r'^E Y2 t\.modified 2026-11-01T16:00:00Z$'),
        present(c, r'^G G notes .*changedBy\\":\\"C'), present(c, r'^G G t\.modified 2026-11-01T15:00:00Z$'),
        same(s, p, 'G G', 'notes'),
        present(p, r'^E Y3 parent N '), present(p, r'^E Y3 prev G$'), present(p, r'^E Y3 t\.location 2026-11-01T16:00:00Z$'),
        present(c, r'^E Y3 parent G '),
    )


@claim('1.3-memprot', '1.3, the side fact', 'a base written with "protect user name" on came back from '
       "KeePassLib's own open and save with every UserName unprotected (measured: 42 lines, in probe\\recorded\\)")
def _(x):
    rec = read(os.path.join(MEMPROT, 'keepasslib-memprot-reset.txt'))
    s = Dump(os.path.join(MEMPROT, 'base-memprot', 'S-argon.kdbx.dump.txt'))
    c = Dump(os.path.join(MEMPROT, 'base-memprot', 'C.kdbx.dump.txt'))
    gone, new = changed(s, c, r' S UserName ')
    p1_left = [y for y in c.get(r' S UserName p=1 ')]
    lines = sorted(['< ' + y for y in gone] + ['> ' + y for y in new], key=lambda z: (z[2:], z[0]))
    want = sorted(rec[1:], key=lambda z: (z[2:], z[0]))
    return all_of(
        check(len(rec) == 42, f'the record is 42 lines: one heading and {len(rec) - 1} diff lines'),
        check(lines == want, 'they are the UserName lines of the diff of the two dumps it names'),
        check(not p1_left and all(' p=1 ' in y for y in gone),
              'every UserName in S-argon is p=1, none in C is', 'a protected UserName is left in C'),
    )


# ------------------------------------------------------------------ 1.4 the cases, 1.5 what is counted

def counted(x, prog):
    d = os.path.join(x.root, 'logs', 'runs', prog)
    return sorted(f[:-4] for f in os.listdir(d) if f.endswith('.log'))


def outcome(log):
    """A step log's last outcome line, `### flow rc=<n> ...`."""
    got = [y for y in log if y.startswith('### flow rc=')]
    return got[-1] if got else ''


STATES = {'k2a': 'none', 'kpd': 'kpd', 'kpdx': 'dx'}


@claim('1.4-source', '1.4, the cases', "Keepass2Android's four saves, its two edits and its move, and KeePassDX's "
       "four saves, its delete and its move are the source harness's cells; every other case ran on the emulator "
       "from its program's state's snapshot: none, kpd, dx")
def _(x):
    out = []
    for prog in ('k2a', 'kpd', 'kpdx'):
        cells, cases = [], []
        for tag in counted(x, prog):
            first = x.log('runs', prog, tag + '.log')[0]
            t = re.escape(tag)
            if re.match(rf'^### \S+ source harness cell {prog}/first-{t} {prog} {t} ', first):
                cells.append(tag)
            elif re.match(rf'^### \S+ \S+ {prog} {t} .* reset=snapshot state={STATES[prog]}( |$)', first):
                cases.append(tag)
        out.append(check(sorted(cells) == sorted(SOURCE[prog]) and len(cells) + len(cases) == len(counted(x, prog)),
                         f"{prog}: {len(cells)} source harness cells ({', '.join(cells) or 'none'}), "
                         f'{len(cases)} emulator cases from the state {STATES[prog]}'))
    return all_of(*out)


@claim('1.5-counted', '1.5', 'counted: Keepass2Android 15 (4 saves, 5 operations, 6 merges), KeePassDroid 8 '
       '(4 saves, 3 operations, 1 menu listing), KeePassDX 15 (4, 5, 6), every one ended without a failure; the '
       "deliberate cases edit-e1-password-not-typed and edit-e1-unchanged-r1 and r2 alone below not-counted\\")
def _(x):
    k, p, d = counted(x, 'k2a'), counted(x, 'kpd'), counted(x, 'kpdx')
    ok_k = len(k) == 15 and sum(t.startswith('save-') for t in k) == 4 and sum(t.startswith('merge-') for t in k) == 6
    ok_p = len(p) == 8 and sum(t.startswith('save-') for t in p) == 4 and 'menus' in p
    ok_d = len(d) == 15 and sum(t.startswith('save-') for t in d) == 4 and sum(t.startswith('merge-') for t in d) == 6
    failed = [f'{pr} {t}' for pr, ts in (('k2a', k), ('kpd', p), ('kpdx', d)) for t in ts
              if not outcome(x.log('runs', pr, t + '.log')).startswith('### flow rc=0 ')]
    nc = []
    for prog in ('k2a', 'kpd', 'kpdx'):
        for sub in (os.path.join('logs', 'runs', prog, 'not-counted'), os.path.join('runs', prog, 'not-counted')):
            p_nc = os.path.join(x.root, sub)
            if os.path.isdir(p_nc):
                nc += [os.path.join(sub, f) for f in sorted(os.listdir(p_nc))]
    deliberate = ('edit-e1-password-not-typed',) + KPD_FILL
    want = ([os.path.join('logs', 'runs', 'kpd', 'not-counted', t + '.log') for t in deliberate] +
            [os.path.join('runs', 'kpd', 'not-counted', t) for t in deliberate])
    return all_of(check(ok_k, f'k2a: {len(k)} logs'), check(ok_p, f'kpd: {len(p)} logs'),
                  check(ok_d, f'kpdx: {len(d)} logs'),
                  check(not failed, 'every counted log ends with flow rc=0', 'not rc=0: ' + ', '.join(failed)),
                  check(nc == want, 'below not-counted: ' + ', '.join(nc)))


# ------------------------------------------------------------------ 2.1 Keepass2Android, carrier by operation

K2A = (('1', 'save-argon'), ('2', 'edit-e1'), ('3', 'edit-carriers'), ('4', 'rename-g'), ('5', 'delete'), ('6', 'move'))
KPD = (('1', 'save-argon'), ('2', 'edit-e1'), ('3', 'edit-carriers'), ('5', 'delete'))
KDX = (('2', 'edit-e1'), ('3', 'edit-carriers'), ('4', 'rename-g'), ('5', 'delete'), ('6', 'move'))

ROWS = (
    ('kpg-group', 'group KPG: notes, searching off, auto-type off', r'^G GKPG (notes|flags) '),
    ('r1-std', 'R1 standard fields, Notes JSON', r'^E R1 S (Title|UserName|Password|URL|Notes) '),
    ('plain', 'plain custom strings with JSON, the 2861-character value, timestamp names', r'^E R[12] S KPG\.\S+ p=0 '),
    ('protected', 'protected custom strings, their flag', r'^E R1 S KPG\.\S+ p=1 '),
    ('attach', 'attachment authority.p12 (protected) and the same bytes as copy.p12 on R2', r'^E R[12] A '),
    ('tags', 'entry tags (of every entry but E2, which step 5 removes)', r'^E (?!E2 )[A-Za-z]\w* tags '),
    ('r1-hist', "R1's three history items", r'^E R1 H2026-11-01T1[123]:00:00Z '),
    ('marker', "marker entry, KPG.Marker", r'^E Gm S KPG\.Marker '),
    ('g-notes', "G's notes (JSON)", r'^G G notes '),
    ('g-tags', "G's tags", r'^G G tags '),
    ('e1', 'E1: Extra, tag, e1.txt', r'^E E1 (S Extra |tags |A e1\.txt )'),
    ('e1-hist', "E1's three history items", r'^E E1 H2026-11-01T1[123]:00:00Z '),
    ('del', 'deletion records D1, D2', r'^D D[12] '),
)


def carriers(prog, cols, special, base='S-argon'):
    for cid, label, rx in ROWS:
        for col, tag in cols:
            key = (cid, col)
            name = '2.1' if prog == 'k2a' else ('3.2' if prog == 'kpd' else '4.4')
            kind = 'as the cell has it' if key in special else 'kept'
            text = f'{prog}, step {col} ({tag}): "{label}" {kind}'

            def fn(x, rx=rx, tag=tag, key=key):
                b, r = x.base(base), x.run(prog, tag)
                if key in special:
                    return special[key](x, b, r)
                return kept(b, r, rx)
            CLAIMS.append((f'{name}-{cid}-{col}', name + ', table', text, fn))


def k2a_special():
    def s3_r1(x, b, r):
        gone, new = changed(b, r, r'^E R1 S (Title|UserName|Password|URL|Notes) ')
        return check(len(gone) == 1 and new == ['E R1 S Title p=0 "KPG record 1-phone"'],
                     'only the title changed: ' + ' -> '.join(gone + new))

    def hist_added(alias, cd):
        def fn(x, b, r):
            old = rf'^E {alias} H2026-11-01T1[123]:00:00Z '
            return all_of(kept(b, r, old), version_added(b, r, alias, 'H2026-11-01T14:00:00Z', cd))
        return fn

    def s3_marker(x, b, r):
        return all_of(kept(b, r, r'^E Gm S KPG\.Marker '), present(r, r'^E Gm S Title p=0 "KPG marker-phone"$'),
                      version_added(b, r, 'Gm', 'H2026-11-01T10:35:00Z', True))

    def s2_e1(x, b, r):
        return all_of(kept(b, r, r'^E E1 (S Extra |tags |A e1\.txt )'),
                      present(r, r'^E E1 S Password p=1 "pw-e1-not-real-phone"$'))

    def s6_e1(x, b, r):
        return all_of(kept(b, r, r'^E E1 (S Extra |tags |A e1\.txt )'), present(r, r'^E E1 parent N'))

    def s5_del(x, b, r):
        return all_of(kept(b, r, r'^D D[12] '), present(r, r'^D E2 '), present(r, r'^D count 3$'))

    def s1_attach(x, b, r):
        return all_of(kept(b, r, r'^E R[12] A '),
                      check(len({y.split(' sha=')[1] for y in r.get(r'^E R[12] A ')}) == 1 and
                            len(r.get(r'^E R[12] A ')) == 2, 'two attachments, one body'))
    return {('r1-std', '3'): s3_r1, ('r1-hist', '3'): hist_added('R1', True), ('marker', '3'): s3_marker,
            ('e1', '2'): s2_e1, ('e1-hist', '2'): hist_added('E1', True), ('e1', '6'): s6_e1,
            ('del', '5'): s5_del, ('attach', '1'): s1_attach}


carriers('k2a', K2A, k2a_special())


def per_column(prog, cols, cid, label, cells, table):
    for col, tag in cols:
        if col not in cells:
            continue

        def fn(x, tag=tag, col=col):
            return cells[col](x, x.base('S-argon'), x.run(prog, tag), tag)
        CLAIMS.append((f'{table}-{cid}-{col}', table + ', table',
                       f'{prog}, step {col} ({tag}): "{label}" as the cell has it', fn))


def mid(x, prog, tag, name):
    return x.run(prog, tag, name)


def node_times_kept(b, r, but=()):
    rx = r'^(E [A-Za-z]\w*|G \S+) t\.modified '
    a, c = matching(b, rx), matching(r, rx)
    gone = [y for y in (a - c).elements() if y.split(' t.modified')[0] not in but]
    return check(not gone, 'no other node t.modified moved', 'moved: ' + ' | '.join(gone[:4]))


per_column('k2a', K2A, 'n', 'N and N1', {
    '1': lambda x, b, r, t: kept(b, r, r'^(G N |E N1 )'),
    '2': lambda x, b, r, t: kept(b, r, r'^(G N |E N1 )'),
    '3': lambda x, b, r, t: kept(b, r, r'^(G N |E N1 )'),
    '4': lambda x, b, r, t: kept(b, r, r'^(G N |E N1 )'),
    '5': lambda x, b, r, t: kept(b, r, r'^(G N |E N1 )'),
    '6': lambda x, b, r, t: all_of(present(r, r'^G N parent Root '), present(r, r'^E N1 parent N ')),
}, '2.1')

per_column('k2a', K2A, 'times', 'modification times of nodes not edited', {
    '1': lambda x, b, r, t: node_times_kept(b, r),
    '2': lambda x, b, r, t: all_of(moved(b, r, 'E E1', 't.modified'), node_times_kept(b, r, ('E E1',)),
                                   moved(b, r, 'G G', 't.accessed'), moved(b, r, 'G Root', 't.accessed')),
    '3': lambda x, b, r, t: all_of(node_times_kept(b, r, ('E R1', 'E Gm')), moved(b, r, 'G GKPG', 't.accessed'),
                                   moved(b, r, 'G G', 't.accessed'), moved(b, r, 'G Root', 't.accessed')),
    '4': lambda x, b, r, t: all_of(moved(b, r, 'G G', 't.modified'), moved(b, r, 'G Root', 't.modified'),
                                   check(value(r, 'G G t.modified') == value(r, 'G Root t.modified'),
                                         f"G and the root at one time, {value(r, 'G G t.modified')}"),
                                   node_times_kept(b, r, ('G G', 'G Root'))),
    '5': lambda x, b, r, t: all_of(same(b, mid(x, 'k2a', t, 'mid-recycled'), 'E E2', 't.modified'),
                                   moved(b, mid(x, 'k2a', t, 'mid-recycled'), 'E E2', 't.location'),
                                   present(mid(x, 'k2a', t, 'mid-recycled'), r'^E E2 parent Bin ')),
    '6': lambda x, b, r, t: all_of(same(b, r, 'E E1', 't.modified'), same(b, r, 'G N', 't.modified'),
                                   moved(b, r, 'E E1', 't.location'), moved(b, r, 'G N', 't.location')),
}, '2.1')

per_column('k2a', K2A, 'prev', 'previous parent', {
    '5': lambda x, b, r, t: present(mid(x, 'k2a', t, 'mid-recycled'), r'^E E2 prev -$', 'not recorded for the recycled E2'),
    '6': lambda x, b, r, t: all_of(present(r, r'^E E1 prev -$'), present(r, r'^G N prev -$')),
}, '2.1')

ALL6 = {c: None for c, _ in K2A}
per_column('k2a', K2A, 'format', 'format 4.1', {c: lambda x, b, r, t: present(r, r'^F version 4\.1$') for c in ALL6}, '2.1')
per_column('k2a', K2A, 'node-cd', 'control: entry custom data (E1, R1), group custom data (G)',
           {c: lambda x, b, r, t: kept(b, r, r'^(E (E1|R1)|G G) CD ') for c in ALL6}, '2.1')
per_column('k2a', K2A, 'db-cd', 'control: database custom data: values kept, the per-key time dropped',
           {c: lambda x, b, r, t: all_of(present(r, r'^M CD KPG\.Profiles = "\[\\"reader\\",\\"writer\\"\]" @none$'),
                                         kept(b, r, r'^M CD KPG\.Untimed ')) for c in ALL6}, '2.1')


@claim('2.1-aes', '2.1, after the table', "S-aes and S-aes-nocd came back 4.1 with the same result as "
       "S-argon (only the per-key time gone); S-aes-plain came back as KDBX 3.1 with no SettingsChanged, "
       "every carrier it held kept")
def _(x):
    out = []
    for v in ('S-aes', 'S-aes-nocd'):
        b, r = x.base(v), x.run('k2a', 'save-' + v[2:])
        out.append(only_changes(b, r, r'^M CD KPG\.Profiles '))
        out.append(present(r, r'^F version 4\.1$'))
    b, r = x.base('S-aes-plain'), x.run('k2a', 'save-aes-plain')
    out.append(present(r, r'^F version 3\.1$'))
    out.append(check(value(r, 'M settingsChanged') != T0, f"settingsChanged {value(r, 'M settingsChanged')}, not the base's"))
    out.append(only_changes(b, r, r'^(F version |M settingsChanged )'))
    return all_of(*out)


@claim('2.1-step5', '2.1, step 5', 'K2A asked "Delete permanently? ... Press No to recycle." (Cancel, No, '
       'Yes); inside the bin the question had no recycle option; Yes deleted E2 and wrote its record')
def _(x):
    log = '\n'.join(x.log('runs', 'k2a', 'delete.log'))
    first = 'Press No to recycle.' in log and log.count("id=button2                      text='No'") == 1
    second = 'Do you want to delete the selected elements permanently? (content://' in log
    r = x.run('k2a', 'delete')
    return all_of(check(first and second and log.count("text='Cancel'") == 2 and log.count("text='Yes'") == 2,
                        'the first question offers Cancel, No, Yes and reads Press No to recycle; the second '
                        'offers Cancel and Yes'),
                  present(mid(x, 'k2a', 'delete', 'mid-recycled'), r'^E E2 parent Bin '),
                  absent(r, r'^E E2 '), present(r, r'^D E2 '))


@claim('2.1-menu', '2.1, step 5', "K2A's group menu lists Advanced Search, Settings, Synchronize database, Work on "
       'internal cache only, Sort by, Open another database (the overwrite measurement\'s exploration): no emptying '
       'of the recycle bin')
def _(x):
    log = read(os.path.join(x.root, 'overwrite', 'logs', 'explore', 'k2a-menu.log'))
    i = [k for k, y in enumerate(log) if re.search(r'x-k2a-menu\.flow:\d+ list$', y)]
    items = []
    for y in log[i[0] + 1:] if i else []:
        if y.startswith('['):
            break
        m = re.search(r"id=title\s+text='([^']*)'", y)
        if m:
            items.append(m.group(1).rstrip('.' + chr(0x2026)))
    want = ['Advanced Search', 'Settings', 'Synchronize database', 'Work on internal cache only', 'Sort by',
            'Open another database']
    return check(items == want, 'listed: ' + ', '.join(items))


# ------------------------------------------------------------------ 2.2 Keepass2Android, the merge

def merge_cells(table, prog, pre, rules):
    for cell, (cp_fn, pc_fn) in rules.items():
        for d, fn, base in (('CP', cp_fn, 'C'), ('PC', pc_fn, 'P')):
            if fn is None:
                continue

            def f(x, fn=fn, d=d, base=base):
                rs = [x.run(prog, f'{pre}{d}-r{i}') for i in (1, 2, 3)]
                return all_of(*[fn(x, x.base(base), r) for r in rs])
            CLAIMS.append((f'{table}-{cell}-{d}', table + ', table',
                           f'{prog} merge {d}, all three runs: cell {cell} as the table has it', f))


def m1_whole(x, b, r):
    return all_of(present(r, r'^E M1 S KPG\.20261115T140000Z\.p '), absent(r, r'^E M1 S KPG\.20261115T120000Z\.c '),
                  present(r, r'^E M1 t\.modified 2026-11-01T16:00:00Z$'), present(r, r'^E M1 history\.count 2$'),
                  present(r, r'^E M1 H2026-11-01T10:50:00Z t\.modified '),
                  present(r, r'^E M1 H2026-11-01T15:00:00Z S KPG\.20261115T120000Z\.c '))


def m2_side(win, lose):
    def fn(x, b, r):
        return all_of(present(r, rf'^E M2 S KPG\.20261115T130000Z\.{win} '),
                      absent(r, rf'KPG\.20261115T130000Z\.{lose} ', "the other side's field exists nowhere"),
                      present(r, r'^E M2 history\.count 1$'))
    return fn


def both_new(x, b, r):
    return all_of(present(r, r'^E NC parent GKPG'), present(r, r'^E NP parent GKPG'))


def x1_gone(record):
    def fn(x, b, r):
        return all_of(absent(r, r'^E X1 '), present(r, r'^D X1 ') if record else absent(r, r'^D X1 '))
    return fn


def x2_back(record):
    def fn(x, b, r):
        return all_of(present(r, r'^E X2 S UserName p=0 "changed-in-P"$'),
                      present(r, r'^D X2 ') if record else absent(r, r'^D X2 '))
    return fn


def records(*ids):
    def fn(x, b, r):
        got = sorted(y.split()[1] for y in r.get(r'^D (?!count)'))
        return check(got == sorted(ids), 'deletion records ' + ', '.join(got))
    return fn


def y_cells(x, b, r):
    return all_of(present(r, r'^E Y1 A added-c\.bin '), present(r, r'^E Y2 tags \[added-p\]$'))


def g_notes_c(x, b, r):
    return present(r, r'^G G notes .*changedBy\\":\\"C')


def y3_in_n(x, b, r):
    return all_of(present(r, r'^E Y3 parent N '), present(r, r'^E Y3 prev G$'))


merge_cells('2.2', 'k2a', 'merge-', {
    'M1': (m1_whole, m1_whole),
    'M2': (m2_side('p', 'c'), m2_side('c', 'p')),
    'NC-NP': (both_new, both_new),
    'X1': (x1_gone(True), x1_gone(True)),
    'X2': (x2_back(False), x2_back(False)),
    'records': (records('D1', 'D2', 'X1'), records('D1', 'D2', 'X1')),
    'Y1-Y2': (y_cells, y_cells),
    'G-notes': (lambda x, b, r: all_of(g_notes_c(x, b, r), present(r, r'^G G t\.modified 2026-11-01T15:00:00Z$')), g_notes_c),
    'Y3': (y3_in_n, y3_in_n),
    'rest': (lambda x, b, r: all_of(present(r, r'^F version 4\.1$'), present(r, r'^M CD KPG\.Profiles .* @none$'),
                                    outside_kept(b, r, r'E (M1|M2|NC|NP|X1|X2|Y1|Y2|Y3) |D |G G (notes|t\.modified) |M CD KPG\.Profiles ')),) * 2,
})


@claim('2.2-runs', '2.2, the first paragraph', 'within each cell the three runs read back identically '
       '(the entry the run added set aside), and the two directions differ in exactly one line, M2\'s field')
def _(x):
    cp = [x.run('k2a', f'merge-CP-r{i}') for i in (1, 2, 3)]
    pc = [x.run('k2a', f'merge-PC-r{i}') for i in (1, 2, 3)]
    a = Counter(y for y in cp[0].lines if not y.startswith('E ~'))
    c = Counter(y for y in pc[0].lines if not y.startswith('E ~'))
    gone, new = list((a - c).elements()), list((c - a).elements())
    return all_of(alike(cp), alike(pc),
                  check(len(gone) == 1 and len(new) == 1 and gone[0].startswith('E M2 S ') and new[0].startswith('E M2 S '),
                        f'CP and PC differ in one line: {gone[:1]} / {new[:1]}'))


# ------------------------------------------------------------------ 3.1 to 3.3 KeePassDroid

@claim('3.1-menus', '3.1', 'a long press on a group offers Open only; on an entry, Open and Delete; the '
       'group view\'s menu holds Donate, Settings, Change master key, DB sort order; the file came back as given')
def _(x):
    log = x.log('runs', 'kpd', 'menus.log')
    lists, cur = [], None
    for y in log:
        if re.search(r'kpd-menus\.flow:\d+ list$', y):
            cur = []
            lists.append(cur)
        elif cur is not None:
            m = re.search(r"id=title\s+text='([^']*)'", y)
            if m:
                cur.append(m.group(1))
            elif y.startswith('['):
                cur = None
    want = [['Open'], ['Open', 'Delete'], ['Donate', 'Settings', 'Change master key', 'DB sort order']]
    pushed = [m.group(1) for m in (re.search(r'pushed sha256 ([0-9a-f]{64})', y) for y in log) if m]
    dev = [m.group(1) for m in (re.search(r'^device \S+ sha256 ([0-9a-f]{64})', y) for y in log) if m]
    return all_of(check(lists[:3] == want, f'menus listed: {lists[:3]}'),
                  check(dev and all(v == pushed[0] for v in dev), 'the file came back as pushed'))


def kpd_special():
    sp = k2a_special()

    def no_cd_hist(x, b, r):
        return all_of(kept(b, r, r'^E R1 H2026-11-01T1[123]:00:00Z (?!.* CD )'),
                      version_added(b, r, 'R1', 'H2026-11-01T14:00:00Z', False))

    def e1_hist(x, b, r):
        return all_of(kept(b, r, r'^E E1 H2026-11-01T1[123]:00:00Z '), version_added(b, r, 'E1', 'H2026-11-01T14:00:00Z', False))
    sp[('r1-hist', '3')] = no_cd_hist
    sp[('e1-hist', '2')] = e1_hist
    sp[('marker', '3')] = lambda x, b, r: all_of(kept(b, r, r'^E Gm S KPG\.Marker '),
                                                 present(r, r'^E Gm S Title p=0 "KPG marker-phone"$'),
                                                 version_added(b, r, 'Gm', 'H2026-11-01T10:35:00Z', False))
    del sp[('e1', '6')]
    return sp


carriers('kpd', KPD, kpd_special())

per_column('kpd', KPD, 'kpg-time', "group KPG: its modification time", {
    '1': lambda x, b, r, t: same(b, r, 'G GKPG', 't.modified'),
    '2': lambda x, b, r, t: same(b, r, 'G GKPG', 't.modified'),
    '3': lambda x, b, r, t: moved(b, r, 'G GKPG', 't.modified'),
    '5': lambda x, b, r, t: same(b, r, 'G GKPG', 't.modified'),
}, '3.2')
per_column('kpd', KPD, 'times', 'modification times', {
    '1': lambda x, b, r, t: node_times_kept(b, r),
    '2': lambda x, b, r, t: all_of(moved(b, r, 'E E1', 't.modified'), moved(b, r, 'G G', 't.modified'),
                                   moved(b, r, 'G Root', 't.modified'), node_times_kept(b, r, ('E E1', 'G G', 'G Root'))),
    '3': lambda x, b, r, t: all_of(*[moved(b, r, n, 't.modified') for n in ('E R1', 'E Gm', 'G GKPG', 'G G', 'G Root')] +
                                   [node_times_kept(b, r, ('E R1', 'E Gm', 'G GKPG', 'G G', 'G Root'))]),
    '5': lambda x, b, r, t: all_of(same(b, mid(x, 'kpd', t, 'mid-recycled'), 'E E2', 't.modified'),
                                   moved(b, mid(x, 'kpd', t, 'mid-recycled'), 'E E2', 't.location'),
                                   present(mid(x, 'kpd', t, 'mid-recycled'), r'^E E2 prev -$')),
}, '3.2')
ALL4 = ('1', '2', '3', '5')
per_column('kpd', KPD, 'format', 'format 4.1, as given', {c: lambda x, b, r, t: present(r, r'^F version 4\.1$') for c in ALL4}, '3.2')
per_column('kpd', KPD, 'settings', 'SettingsChanged not written (reads back as the moment of reading)',
           {c: lambda x, b, r, t: check(value(r, 'M settingsChanged') > '2026-11-15',
                                        f"settingsChanged {value(r, 'M settingsChanged')}") for c in ALL4}, '3.2')
per_column('kpd', KPD, 'entry-cd', 'control: entry custom data (E1, R1) deleted',
           {c: lambda x, b, r, t: all_of(present(b, r'^E (E1|R1) CD '), absent(r, r'^E (E1|R1) CD ')) for c in ALL4}, '3.2')
per_column('kpd', KPD, 'group-cd', 'control: group custom data (G) deleted',
           {c: lambda x, b, r, t: all_of(present(b, r'^G G CD '), absent(r, r'^G G CD ')) for c in ALL4}, '3.2')
per_column('kpd', KPD, 'db-cd', 'control: database custom data kept, per-key time kept',
           {c: lambda x, b, r, t: kept(b, r, r'^M CD ') for c in ALL4}, '3.2')
per_column('kpd', KPD, 'n', 'N and N1 (not in the table; kept in every run)',
           {c: lambda x, b, r, t: kept(b, r, r'^(G N |E N1 )') for c in ALL4}, '3.2')


@claim('3.2-aes', '3.2, after the table', 'all three AES variants came back at the version given (4.1, '
       '4.1, 4.0): carriers kept, node custom data deleted where there was any, no SettingsChanged')
def _(x):
    out = []
    for v, ver in (('S-aes', '4.1'), ('S-aes-nocd', '4.1'), ('S-aes-plain', '4.0')):
        b, r = x.base(v), x.run('kpd', 'save-' + v[2:])
        out += [present(r, rf'^F version {re.escape(ver)}$'), absent(r, r'^(E|G) \S+ CD '),
                only_changes(b, r, r'^(M settingsChanged |E (E1|R1) CD |G G CD )')]
    return all_of(*out)


@claim('3.2-step5', '3.2, step 5', 'Delete in G moved E2 into the database\'s own Recycle Bin, its '
       'modification time unchanged; Delete inside the bin deleted it and wrote its record; Delete asks nothing')
def _(x):
    m, r = mid(x, 'kpd', 'delete', 'mid-recycled'), x.run('kpd', 'delete')
    log = x.log('runs', 'kpd', 'delete.log')
    dialogs = [y for y in log if 'id=alertTitle' in y or 'id=button1' in y]
    return all_of(present(m, r'^E E2 parent Bin '), same(x.base('S-argon'), m, 'E E2', 't.modified'),
                  absent(r, r'^E E2 '), present(r, r'^D E2 '), check(not dialogs, 'no dialog listed'))


def masked(d):
    """A dump's lines with every moment of the run written `<now>`."""
    def one(m):
        return '<now>' if m.group(0) >= NOW else m.group(0)
    return [re.sub(r'\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ', one, y) for y in d.lines]


UNCHANGED = ('edit-e1-unchanged-r1', 'edit-e1-unchanged-r2')


def unchanged_run(x, t):
    """A run of 3.4: its step log, the file the session pushed and the file pulled, and its dump."""
    log = x.log('runs', 'kpd', 'not-counted', t + '.log')
    pushed = [m.group(1) for m in (re.search(r'^pushed sha256 ([0-9a-f]{64})$', y) for y in log) if m]
    dev = [m.group(1) for m in (re.search(r'^device \S+ sha256 ([0-9a-f]{64}) ', y) for y in log) if m]
    return log, pushed, dev, x.d('runs', 'kpd', 'not-counted', t, f'kpd-{t}.kdbx.dump.txt')


@claim('3.4-written', '3.4', 'E1 opened in the editor by EDIT and saved by SAVE with nothing typed, twice: both runs '
       'ended without a failure, and in both the program wrote the file at the press on SAVE, the file\'s time within '
       'a second of the press')
def _(x):
    out = []
    for t in UNCHANGED:
        log, pushed, dev, _ = unchanged_run(x, t)
        typed = [y for y in log if re.search(r'kpd-edit-unchanged\.flow:\d+ (append|appendpw|type) ', y)]
        save = next((i for i, y in enumerate(log) if re.search(r'kpd-edit-unchanged\.flow:\d+ tapor entry_save ', y)), -1)
        tap = next((y for y in log[save + 1:] if re.search(r"tapped .*'SAVE'$", y)), '') if save >= 0 else ''
        pressed = datetime.fromisoformat(tap[1:24]) if tap else None
        m = [re.search(r' mtime (\S+) (\d\d:\d\d:\d\d\.\d{6})\d* \+0100$', y) for y in log if y.startswith('device ')]
        written = (datetime.fromisoformat(f'{m[-1].group(1)}T{m[-1].group(2)}') - timedelta(hours=1)) if m and m[-1] \
            else None
        gap = abs((written - pressed).total_seconds()) if written and pressed else 99.0
        out.append(check(outcome(log).startswith('### flow rc=0 ') and not typed and pushed and dev and
                         dev[-1] != pushed[0] and gap <= 1,
                         f'{t}: rc=0, nothing typed, the file written {gap:.1f} s from the press on SAVE '
                         f'({pushed[:1] and pushed[0][:8]} to {dev[-1:] and dev[-1][:8]})',
                         f'{t}: {outcome(log)}; {pushed[:1]} {dev[-1:]}; {gap:.1f} s'))
    return all_of(*out)


@claim('3.4-file', '3.4', "in both runs E1's every field as it was; E1's modification time moved and one history item "
       "added holding the version before the save, the same strings, attachment and tags; G's and the root's "
       "modification times moved, KPG's, R1's and the marker's kept; and, as at every KeePassDroid save, the node "
       'custom data deleted and SettingsChanged not written; nothing else')
def _(x):
    b = x.base('S-argon')
    out = []
    for t in UNCHANGED:
        _, _, _, r = unchanged_run(x, t)
        cur = [y for y in b.get(r'^E E1 (S|A|tags) ')]
        out += [check(cur and all(y in r.lines for y in cur), f'{t}: E1\'s {len(cur)} strings, attachment and tags as '
                      'given', f'{t}: E1 differs'),
                version_added(b, r, 'E1', 'H2026-11-01T14:00:00Z', False),
                moved(b, r, 'E E1', 't.modified'), moved(b, r, 'G G', 't.modified'), moved(b, r, 'G Root', 't.modified'),
                same(b, r, 'G GKPG', 't.modified'), same(b, r, 'E R1', 't.modified'), same(b, r, 'E Gm', 't.modified'),
                only_changes(b, r, r'^(E E1 (H2026-11-01T14:00:00Z |history\.count |t\.(modified|accessed) |usage |CD )'
                                   r'|G (G|Root) t\.(modified|accessed) |E R1 CD |G G CD |M settingsChanged )')]
    return all_of(*out)


@claim('3.4-alike', '3.4', 'the two runs read back alike, the moments of the run set aside')
def _(x):
    a, c = (Counter(masked(unchanged_run(x, t)[3])) for t in UNCHANGED)
    return check(a == c, 'the two files alike but for the moments of the run', delta_text(a, c))


@claim('3.3', '3.3', 'the deliberate case edit-e1-password-not-typed ended without a failure and made step 2\'s edit: '
       'its file reads as step 2\'s line for line but for the moments of the run')
def _(x):
    b = x.base('S-argon')
    r = x.d('runs', 'kpd', 'not-counted', 'edit-e1-password-not-typed', 'kpd-edit-e1.kdbx.dump.txt')
    s = x.run('kpd', 'edit-e1')
    log = x.log('runs', 'kpd', 'not-counted', 'edit-e1-password-not-typed.log')
    a, c = Counter(masked(r)), Counter(masked(s))
    return all_of(check(outcome(log).startswith('### flow rc=0 '), 'the case ended: ' + outcome(log)),
                  present(r, r'^E E1 S Password p=1 "pw-e1-not-real-phone"$'),
                  version_added(b, r, 'E1', 'H2026-11-01T14:00:00Z', False),
                  moved(b, r, 'E E1', 't.modified'), moved(b, r, 'G G', 't.modified'), moved(b, r, 'G Root', 't.modified'),
                  check(a == c, f"its {len(r.lines)} lines are step 2's, the moments of the run set aside",
                        delta_text(a, c)))


# ------------------------------------------------------------------ 4.1 to 4.4 KeePassDX

@claim('4.1', '4.1', 'all four bases came back with every line as given but the root group\'s '
       'modification and access times: every control, SettingsChanged and the format (4.1, 4.0)')
def _(x):
    out = []
    for v, ver in (('S-argon', '4.1'), ('S-aes', '4.1'), ('S-aes-nocd', '4.1'), ('S-aes-plain', '4.0')):
        b, r = x.base(v), x.run('kpdx', 'save-' + v[2:])
        out += [only_changes(b, r, r'^G Root t\.(modified|accessed) '), present(r, rf'^F version {re.escape(ver)}$'),
                moved(b, r, 'G Root', 't.modified')]
    return all_of(*out)


def m2_open(win, lose):
    return m2_side(win, lose)


merge_cells('4.3', 'kpdx', 'merge-from', {
    'M1': (m1_whole, m1_whole),
    'M2': (m2_open('c', 'p'), m2_open('p', 'c')),
    'NC-NP': (both_new, both_new),
    'X1': (x1_gone(False), x1_gone(True)),
    'X2': (x2_back(True), x2_back(False)),
    'records': (records('D1', 'D2', 'X2'), records('D1', 'D2', 'X1')),
    'Y1-Y2': (y_cells, y_cells),
    'G-notes': (g_notes_c, g_notes_c),
    'Y3': (lambda x, b, r: all_of(present(r, r'^E Y3 parent N '), present(r, r'^E Y3 prev -$'),
                                  present(r, r'^E Y3 t\.location 2026-11-01T10:55:00Z$')),
           lambda x, b, r: all_of(present(r, r'^E Y3 parent G '), present(r, r'^E Y3 prev G$'),
                                  present(r, r'^E Y3 t\.location 2026-11-01T16:00:00Z$'))),
    'rest': (lambda x, b, r: all_of(present(r, r'^F version 4\.1$'),
                                    outside_kept(b, r, r'E (M1|M2|NC|NP|X1|X2|Y1|Y2|Y3) |D |G G (notes|t\.modified) |G Root t\.accessed ')),) * 2,
})


@claim('4.3-runs', '4.3, the first paragraph', 'within each cell the three runs read back identically but '
       'for the root group\'s access time; the arriving copy came back byte for byte as given in every run')
def _(x):
    out = []
    for d, src in (('CP', 'P'), ('PC', 'C')):
        rs = [x.run('kpdx', f'merge-from{d}-r{i}') for i in (1, 2, 3)]
        out.append(alike(rs, r'^G Root t\.accessed '))
        sha = x.base(src).head.split('sha256=')[1]
        for i in (1, 2, 3):
            s = x.run('kpdx', f'merge-from{d}-r{i}', f'kpdx-merge-from{d}-r{i}-src')
            out.append(check(s.head.endswith('sha256=' + sha), f"the arriving {src} of {d} r{i} has {src}'s hash"))
    return all_of(*out)


def kdx_special():
    sp = k2a_special()
    sp[('r1-hist', '3')] = lambda x, b, r: all_of(kept(b, r, r'^E R1 H2026-11-01T1[123]:00:00Z '),
                                                  version_added(b, r, 'R1', 'H2026-11-01T14:00:00Z', True))
    sp[('e1-hist', '2')] = lambda x, b, r: all_of(kept(b, r, r'^E E1 H2026-11-01T1[123]:00:00Z '),
                                                  version_added(b, r, 'E1', 'H2026-11-01T14:00:00Z', True))
    sp[('e1', '2')] = lambda x, b, r: all_of(kept(b, r, r'^E E1 (S Extra |tags |A e1\.txt |CD )'),
                                             present(r, r'^E E1 S Password p=1 "pw-e1-not-real-phone"$'))
    sp[('del', '5')] = sp[('del', '5')]
    del sp[('attach', '1')]
    return sp


carriers('kpdx', KDX, kdx_special())

EXPIRY = r'^%s t\.expires 0 2999-11-28T23:59:59Z$'
per_column('kpdx', KDX, 'expiry', 'expiry time of an edited entry or group rewritten to 2999-11-28T23:59:59Z (expiry still off)', {
    '2': lambda x, b, r, t: present(r, EXPIRY % 'E E1'),
    '3': lambda x, b, r, t: all_of(present(r, EXPIRY % 'E R1'), present(r, EXPIRY % 'E Gm')),
    '4': lambda x, b, r, t: present(r, EXPIRY % 'G G'),
}, '4.4')
per_column('kpdx', KDX, 'kpg-time', 'group KPG and its flags (modification time)', {
    '2': lambda x, b, r, t: all_of(kept(b, r, r'^G GKPG (notes|flags) '), same(b, r, 'G GKPG', 't.modified')),
    '3': lambda x, b, r, t: all_of(kept(b, r, r'^G GKPG (notes|flags) '), moved(b, r, 'G GKPG', 't.modified')),
}, '4.4')
per_column('kpdx', KDX, 'times', 'modification times', {
    '2': lambda x, b, r, t: all_of(*[moved(b, r, n, 't.modified') for n in ('E E1', 'G G', 'G Root')] +
                                   [node_times_kept(b, r, ('E E1', 'G G', 'G Root'))]),
    '3': lambda x, b, r, t: all_of(*[moved(b, r, n, 't.modified') for n in ('E R1', 'E Gm', 'G GKPG', 'G G', 'G Root')] +
                                   [node_times_kept(b, r, ('E R1', 'E Gm', 'G GKPG', 'G G', 'G Root'))]),
    '4': lambda x, b, r, t: all_of(moved(b, r, 'G G', 't.modified'), moved(b, r, 'G Root', 't.modified'),
                                   node_times_kept(b, r, ('G G', 'G Root'))),
    '5': lambda x, b, r, t: all_of(moved(b, mid(x, 'kpdx', t, 'mid-recycled'), 'E E2', 't.modified'),
                                   *[moved(b, r, n, 't.modified') for n in ('G G', 'G Bin', 'G Root')]),
    '6': lambda x, b, r, t: all_of(*[moved(b, r, n, 't.modified') for n in ('E E1', 'G N', 'G G', 'G Root')]),
}, '4.4')
per_column('kpdx', KDX, 'prev', 'previous parent recorded (G)', {
    '5': lambda x, b, r, t: present(mid(x, 'kpdx', t, 'mid-recycled'), r'^E E2 prev G$'),
    '6': lambda x, b, r, t: all_of(present(r, r'^E E1 prev G$'), present(r, r'^G N prev G$')),
}, '4.4')
ALL5 = ('2', '3', '4', '5', '6')
per_column('kpdx', KDX, 'controls', 'controls: entry, group and database custom data kept',
           {c: lambda x, b, r, t: kept(b, r, r'^(E [A-Za-z]\w*|G \S+|M) CD ') for c in ALL5}, '4.4')
per_column('kpdx', KDX, 'format', 'format 4.1', {c: lambda x, b, r, t: present(r, r'^F version 4\.1$') for c in ALL5}, '4.4')
per_column('kpdx', KDX, 'n', 'N and N1 (kept; in step 6 N under the root)', {
    '2': lambda x, b, r, t: kept(b, r, r'^(G N (name|notes|parent)|E N1 )'),
    '3': lambda x, b, r, t: kept(b, r, r'^(G N (name|notes|parent)|E N1 )'),
    '4': lambda x, b, r, t: kept(b, r, r'^(G N (name|notes|parent)|E N1 )'),
    '5': lambda x, b, r, t: kept(b, r, r'^(G N (name|notes|parent)|E N1 )'),
    '6': lambda x, b, r, t: all_of(present(r, r'^G N parent Root '), present(r, r'^E N1 parent N ')),
}, '4.4')


@claim('4.4-steps', '4.4, before the table', 'step 2 changes E1\'s password, -phone appended, and not its title')
def _(x):
    b, r = x.base('S-argon'), x.run('kpdx', 'edit-e1')
    return all_of(present(r, r'^E E1 S Password p=1 "pw-e1-not-real-phone"$'), same(b, r, 'E E1', 'S Title'))


@claim('6-kpdx-notes', '6, the last item', 'KeePassDX\'s group dialog holds the notes: the rename\'s listing shows '
       'group_edit_note holding G\'s JSON')
def _(x):
    log = x.log('runs', 'kpdx', 'rename-g.log')
    i = [k for k, y in enumerate(log) if 'id=group_edit_note ' in y]
    j = [k for k, y in enumerate(log) if 'id=group_edit_note_container' in y]
    return check(i and j and j[0] < i[0] and 'kpg.rules' in log[i[0]],
                 'group_edit_note holds G\'s JSON, listed after group_edit_note_container')


@claim('6-k2a-dialog', '6, the second item', 'Keepass2Android\'s group dialog holds a name and an icon only '
       '(the dialog listed group_name, icon_button, OK, Cancel)')
def _(x):
    log = x.log('runs', 'k2a', 'rename-g.log')
    ids = [m.group(1) for m in (re.search(r' id=(\S+)\s+text=', y) for y in log) if m]
    return check({'group_name', 'icon_button', 'ok', 'cancel'} <= set(ids) and 'group_edit_note' not in ids,
                 'listed: group_name, icon_button, ok, cancel; no notes field')


@claim('1.4-merge-question', '1.4, the table, step 7', 'the save\'s "Merge changes?" answered "Yes, merge"')
def _(x):
    n = 0
    for d in ('CP', 'PC'):
        for i in (1, 2, 3):
            log = '\n'.join(x.log('runs', 'k2a', f'merge-{d}-r{i}.log'))
            n += "text='Merge changes?'" in log and "text='Yes, merge'" in log
    return check(n == 6, f'in all {n} merge logs')


# ------------------------------------------------------------------ 5 back into KeePass

def sync_rows(table, rows):
    for label, which, text, fn in rows:
        def f(x, label=label, which=which, fn=fn):
            return fn(x, x.sync(label, 'phone'), x.sync(label, which), x.sync(label, 'keepass'))
        side = 'kp' if which == 'into-kp' else 'phone'
        CLAIMS.append((f"{table}-{label.split('-', 1)[1]}-{side}", table + ', table', f'{label}, {which}: {text}', f))


def exactly(allowed=None):
    def fn(x, ph, r, kp):
        if allowed is None:
            a, c = Counter(ph.lines), Counter(r.lines)
            return check(a == c, "the phone's file exactly", delta_text(a, c))
        return only_changes(ph, r, allowed)
    return fn


PER_KEY = r'^M CD KPG\.Profiles '
GROUP_ACCESS = r'^G \S+ (t\.accessed|usage) '


def per_key_back(x, ph, r, kp):
    return present(r, r'^M CD KPG\.Profiles = .* @2026-11-01T10:15:00Z$', 'per-key time restored')


def plus(*fns):
    def fn(x, ph, r, kp):
        return all_of(*[f(x, ph, r, kp) for f in fns])
    return fn


def m2_is(side):
    return lambda x, ph, r, kp: present(r, rf'^E M2 S KPG\.20261115T130000Z\.{side} ', f"M2 is {side.upper()}'s version")


sync_rows('5.1', [
    ('k2a-save-argon', 'into-kp', "the phone's file exactly, the per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-save-argon', 'into-phone', 'the same', plus(exactly(PER_KEY), per_key_back)),
    ('k2a-edit-e1', 'into-kp', "the phone's file exactly, per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-edit-e1', 'into-phone', 'the same, group access times from the arriving copy',
     plus(exactly(PER_KEY + '|' + GROUP_ACCESS), per_key_back)),
    ('k2a-edit-carriers', 'into-kp', "the phone's file exactly, per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-edit-carriers', 'into-phone', 'the same, group access times from the arriving copy',
     plus(exactly(PER_KEY + '|' + GROUP_ACCESS), per_key_back)),
    ('k2a-merge-CP-with-C', 'into-kp', "the phone's merge result exactly, per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-merge-CP-with-C', 'into-phone', "the same, but M2 becomes C's version",
     plus(exactly(PER_KEY + r'|^E M2 S KPG\.20261115T130000Z\.'), per_key_back, m2_is('c'))),
    ('k2a-merge-CP-with-P', 'into-kp', "the phone's merge result exactly, per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-merge-CP-with-P', 'into-phone', 'the same', plus(exactly(PER_KEY), per_key_back)),
    ('k2a-merge-PC-with-C', 'into-kp', "the phone's merge result exactly, per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-merge-PC-with-C', 'into-phone', 'the same', plus(exactly(PER_KEY), per_key_back)),
    ('k2a-merge-PC-with-P', 'into-kp', "the phone's merge result exactly, per-key time restored", plus(exactly(PER_KEY), per_key_back)),
    ('k2a-merge-PC-with-P', 'into-phone', "the same, but M2 becomes P's version",
     plus(exactly(PER_KEY + r'|^E M2 S KPG\.20261115T130000Z\.'), per_key_back, m2_is('p'))),
])

CARRY = r'^(E \S+( H\S+)? (S|A) |E \S+( H\S+)? tags |G \S+ (notes|tags|flags) |D )'


def carriers_as_phone(x, ph, r, kp):
    return kept(ph, r, CARRY)


def cd(rx_present=(), rx_absent=()):
    def fn(x, ph, r, kp):
        return all_of(*[present(r, p) for p in rx_present] + [absent(r, a) for a in rx_absent])
    return fn


def settings_now(x, ph, r, kp):
    """The result's SettingsChanged is the moment the phone's file was read, to within two seconds."""
    a, c = value(ph, 'M settingsChanged'), value(r, 'M settingsChanged')

    def t(s):
        return datetime.strptime(s, '%Y-%m-%dT%H:%M:%SZ')
    near = a is not None and c is not None and abs((t(c) - t(a)).total_seconds()) <= 2
    return check(near and c > '2026-11-15', f"SettingsChanged {c}, the moment the phone's file was read, {a}")


sync_rows('5.2', [
    ('kpd-save-argon', 'into-kp', "carriers kept; E1's, R1's and G's custom data lost; SettingsChanged becomes the phone's now",
     plus(carriers_as_phone, cd((), (r'^E E1 CD ', r'^E R1 CD ', r'^G G CD ')), settings_now)),
    ('kpd-save-argon', 'into-phone', 'carriers kept; all custom data restored from KeePass\'s copy',
     plus(carriers_as_phone, cd((r'^E E1 CD ', r'^E R1 CD ', r'^G G CD ')))),
    ('kpd-edit-e1', 'into-kp', ("carriers kept; the new password; G's and R1's custom data lost; E1's current lost, "
                                'kept only in its history item at +4 h'),
     plus(carriers_as_phone, cd((r'^E E1 S Password p=1 "pw-e1-not-real-phone"$', r'^E E1 H2026-11-01T14:00:00Z CD KPG '),
                                (r'^G G CD ', r'^E R1 CD ', r'^E E1 CD ')))),
    ('kpd-edit-e1', 'into-phone', "carriers kept; G's and E1's custom data lost, E1's history item at +4 h without it; R1's restored",
     plus(carriers_as_phone, cd((r'^E R1 CD ',), (r'^G G CD ', r'^E E1 CD ', r'^E E1 H2026-11-01T14:00:00Z CD ')))),
    ('kpd-edit-carriers', 'into-kp', "carriers kept; G's and E1's custom data lost; R1's current lost, kept only in its history item",
     plus(carriers_as_phone, cd((r'^E R1 H2026-11-01T14:00:00Z CD KPG\.cd ',), (r'^G G CD ', r'^E E1 CD ', r'^E R1 CD ')))),
    ('kpd-edit-carriers', 'into-phone', "carriers kept; G's and R1's lost; E1's restored",
     plus(carriers_as_phone, cd((r'^E E1 CD ',), (r'^G G CD ', r'^E R1 CD ')))),
    ('kpd-delete', 'into-kp', 'E2 gone, its record kept, D1 and D2 kept; custom data lost as in step 1',
     plus(carriers_as_phone, cd((r'^D E2 ', r'^D D1 ', r'^D D2 '), (r'^E E2 ', r'^E E1 CD ', r'^E R1 CD ', r'^G G CD ')))),
    ('kpd-delete', 'into-phone', 'E2 gone, record kept; custom data restored',
     plus(carriers_as_phone, cd((r'^D E2 ', r'^E E1 CD ', r'^E R1 CD ', r'^G G CD '), (r'^E E2 ',)))),
])

ROOT_ACCESS = r'^G Root t\.accessed '


def root_access_kp(x, ph, r, kp):
    """The result's root group access time is KeePass's copy's, and not the phone's file's."""
    a, c, k = value(ph, 'G Root t.accessed'), value(r, 'G Root t.accessed'), value(kp, 'G Root t.accessed')
    return check(c is not None and c == k and c != a,
                 f"the root group's access time KeePass's copy's, {c} (the phone's {a})")


ROOT_KP = "the root group's access time KeePass's copy's"

sync_rows('5.3', [(lbl, w, "the phone's file exactly", exactly())
                  for lbl in ('kpdx-save-argon', 'kpdx-edit-e1', 'kpdx-edit-carriers', 'kpdx-rename-g', 'kpdx-delete')
                  for w in ('into-kp', 'into-phone')] + [
    ('kpdx-merge-fromCP-with-C', 'into-kp', "X1 back; C's stale record for X2 dropped; Y3 back in G",
     cd((r'^E X1 S Title ', r'^E Y3 parent G '), (r'^D X2 ',))),
    ('kpdx-merge-fromCP-with-C', 'into-phone', "X1 back; X2's record dropped; " + ROOT_KP,
     plus(cd((r'^E X1 S Title ',), (r'^D X2 ',)), root_access_kp)),
    ('kpdx-merge-fromCP-with-P', 'into-kp', "P's record for X1 restored; X2's record dropped; Y3's previous parent and location time restored",
     cd((r'^D X1 2026-11-01T16:00:00Z$', r'^E Y3 prev G$', r'^E Y3 t\.location 2026-11-01T16:00:00Z$'), (r'^D X2 ',))),
    ('kpdx-merge-fromCP-with-P', 'into-phone', "the same, M2 becomes P's version, and " + ROOT_KP,
     plus(cd((r'^D X1 2026-11-01T16:00:00Z$', r'^E Y3 prev G$', r'^E Y3 t\.location 2026-11-01T16:00:00Z$'), (r'^D X2 ',)),
          m2_is('p'), root_access_kp)),
    ('kpdx-merge-fromPC-with-C', 'into-kp', "the phone's merge result exactly", exactly()),
    ('kpdx-merge-fromPC-with-C', 'into-phone', "the same, but M2 becomes C's version and " + ROOT_KP,
     plus(exactly(r'^E M2 S KPG\.20261115T130000Z\.|' + ROOT_ACCESS), m2_is('c'), root_access_kp)),
    ('kpdx-merge-fromPC-with-P', 'into-kp', 'Y3 back in N (P\'s place)',
     plus(exactly(r'^(E Y3 parent |G (G|N) children )'), cd((r'^E Y3 parent N ',)))),
    ('kpdx-merge-fromPC-with-P', 'into-phone', "the phone's merge result but " + ROOT_KP,
     plus(exactly(ROOT_ACCESS), root_access_kp)),
])


@claim('5.3-root', '5.3, after the table', "after every merge, the root group's access time is the arriving "
       "copy's: the phone's into KeePass, KeePass's copy's into the phone's file")
def _(x):
    out = []
    for label in ('kpdx-merge-fromCP-with-C', 'kpdx-merge-fromCP-with-P', 'kpdx-merge-fromPC-with-C',
                  'kpdx-merge-fromPC-with-P'):
        ph, kp = x.sync(label, 'phone'), x.sync(label, 'keepass')
        a, k = value(ph, 'G Root t.accessed'), value(kp, 'G Root t.accessed')
        i, p = value(x.sync(label, 'into-kp'), 'G Root t.accessed'), value(x.sync(label, 'into-phone'), 'G Root t.accessed')
        out.append(check(a != k and i == a and p == k,
                         f"{label}: into KeePass {i} (the phone's), into the phone's file {p} (KeePass's copy's)"))
    return all_of(*out)


@claim('5-inputs', '5, the first paragraph', 'each phone-saved file synchronized with the copy KeePass would '
       'hold: the base the phone was given, and for the merges run 1 of each cell with C and with P')
def _(x):
    out = []
    for label in sorted(os.listdir(os.path.join(x.root, 'sync'))):
        ph, kp = x.sync(label, 'phone'), x.sync(label, 'keepass')
        name = ph.head.split()[2]
        merge = '-merge-' in label
        want_kp = label.rsplit('-with-', 1)[1] if merge else 'S-argon'
        out.append(check(name.endswith('-r1.kdbx') if merge else name == label + '.kdbx',
                         f'{label}: the phone file {name}'))
        out.append(check(kp.head.split('sha256=')[1] == x.base(want_kp).head.split('sha256=')[1],
                         f"{label}: KeePass's copy is {want_kp} as given"))
    return all_of(*out)


@claim('6-history', '6, the eighth item', 'no entry reached HistoryMaxItems (8) in any run')
def _(x):
    top, where = 0, ''
    for sub in ('runs', 'sync'):
        for d, _, files in os.walk(os.path.join(x.root, sub)):
            for f in files:
                if f.endswith('.dump.txt'):
                    for y in Dump(os.path.join(d, f)).get(r'^E \S+ history\.count '):
                        n = int(y.split()[-1])
                        if n > top:
                            top, where = n, f'{y.split()[1]} in {f}'
    return check(0 < top < 8, f'the most history items any entry holds is {top} ({where})')


def main(argv):
    bases = None
    root = GROUND
    known = expected.known('tables', [c[0] for c in CLAIMS])
    if '--bases' in argv:
        bases = os.path.abspath(argv[argv.index('--bases') + 1])
    if '--root' in argv:
        root = os.path.abspath(argv[argv.index('--root') + 1])
    x = Ctx(root, bases or os.path.join(root, 'base'))
    only_bases = bases is not None
    bad = []
    n = 0
    for cid, where, text, fn in CLAIMS:
        if only_bases and not cid.startswith('1.3-') or (only_bases and cid == '1.3-memprot'):
            continue
        n += 1
        try:
            ok, note = fn(x)
        except (OSError, IndexError, ValueError, AttributeError, TypeError) as e:
            ok, note = False, f'cannot check: {type(e).__name__}: {e}'
        if not ok:
            bad.append(cid)
        outcome_word = 'holds' if ok else 'DOES NOT HOLD'
        print(f'{outcome_word:<15} {cid:<28} {text[:150]}')
        if not ok or '-v' in argv:
            print(f"{'':>15} {note[:400]}")
    unexpected = set(bad) - known
    missing = set() if only_bases else known - set(bad)
    print(f"== {n} claims, {n - len(bad)} hold, {len(bad)} do not: {', '.join(bad) or 'none'}")
    if unexpected or missing:
        print(f'== UNEXPECTED: {sorted(unexpected)}; listed in scripts\\expect\\tables.txt but held: {sorted(missing)}')
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
