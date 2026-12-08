# cspell:ignore DXMFPD
"""Holds the files a fresh run left to the files the recorded run of the same tag left, dump by
dump, in both directions: a run's record to the ground (RUN.md 5.6), or any two records alike.

    uv run --no-project python -I -X utf8 compare_dumps.py <fresh record> <recorded record>
        [--tag <fresh suffix>=<recorded suffix>]... [--reads] [--bases <fresh bases>]
        [--scope <scope file>]... [--near <seconds>] [--moments any] [-v]

Both are parts of records in the layout `layout.py` writes (RUN.md 5.4), the recorded record
usually the ground: the dumps `*.dump.txt` the family's probe wrote beside every file a run left,
the diffs `*.diff.txt` the family's scripts wrote beside them, and the verdict files
(`*verdict*.txt`). Every fresh file is held to the recorded file at the same path below the record,
`--tag` mapping the suffix of a fresh tag to the suffix of the recorded tag in every part of the
path and in what the file holds (the phone's entry is named after its run), so that a later run of
a case is held to an earlier run of it. And every recorded file the fresh record is meant to hold
must have its fresh counterpart: with `--scope`, those the scope file expects (`scope.py`: the run
directories, step logs, verdict keys and console labels of the batches the fresh record ran), else
every one below the recorded record but its `base\\`. A recorded file, or a recorded verdict key,
with no fresh counterpart is a failure, and so is a fresh file or key with no record, unless the
scope names it (`not`, `unrecorded`), each printed with its reason. What is set aside, and nothing
else:

- a dump's first line, which names the file and its hash: the salts and IVs of every save move it;
- an identifier the program made at random, `~` and eight hex digits, written `~new`;
- a time of the moment of a run: any time on or after 2026-11-15T12:00:00Z outside a quoted value,
  unless the base dumps of both records hold it (the fixed times the probe writes into a base; a
  base a phone program wrote, such as KeePassDX's DXMFPD, holds the moments of an earlier run and
  fixes none), written `<now>`; the lines are sorted again after, since a masked time can move a
  line. KeePassDroid's `M settingsChanged`, which every read of its file answers with the moment of
  reading (`RUN.md` 8), is such a time, and so is a time a raw line of the KeePassDX
  measurement's probe prints as KDBX 4 writes it, in base64 (`R meta SettingsChanged = "..."`).
  What the masked times were is then held on its own: the lines paired by their masked text, each
  fresh moment set beside the recorded moment at its place, any two moments must come in the same
  order in both files, and two equal in one file may be at most `--near` seconds apart in the
  other, 1 s by default: the files keep whole seconds, and two events a second apart fall in one
  second or in two by the pace alone. So a time in the wrong zone, a time moved against the others
  or two history versions exchanged differ, where the run's own moment, every moment of a file
  moved alike, does not. `--near` past any distance holds the order alone, which a file of the
  source harness needs, the harness making every change of a case in one moment; `--moments any`
  holds neither;
- where a fresh base's dump differs from the recorded base's in one line alone but the first,
  that line as the fresh base has it, read as the recorded base's wherever a fresh file holds it:
  NEW-same's padding, searched until the file is OLD's length, which the random IVs move (the
  introduction of `RUN.md`). The fresh bases are the fresh record's `base\\`, or `--bases` when the part
  compared holds none;
- with `--reads`, the value of every entry's and group's access time and usage count, written
  `<read>`: which file holds the touch of an entry shown again is a race in Keepass2Android (the
  usage-count variant of the synchronize measurement's runs s5B, s6 and s7), and a reading that
  accepts either outcome sets both aside, as `checks\\k2a_synchronize.py` sets them aside for
  "SOLD with ...".

A diff is compared as the lines it removes and the lines it adds, each masked as a dump line is,
its `# file` lines set aside, and a line it removes and adds again alike once masked taken as no
change; the moments of all its lines, removed and added, are held as a dump's are. A verdict line,
`<key>: <verdict>`, is compared by its key, the hash of twelve hex digits written `<sha>` and the
marker after it (`=SOLD`, `=NEW-diff`, ...) kept: the marker is what holds "the file is that base
byte for byte". A block of a verdict file, headed `== <file>`, is compared line for line. Lines of
a verdict file that are neither (batch summaries) are not read. A record's `base\\` is read for its
times only: the bases themselves are `compare.py`'s, which holds each to the ground's but its first
line (and NEW-same's searched padding, which the random IVs move).

Prints a line for every fresh file that does not agree, with the lines that differ (every file
with `-v`), a line for every recorded file with no fresh counterpart, then the counts, and exits 0
when every fresh file agrees with its recorded counterpart and every expected recorded file and key
has a fresh one.
"""
import base64
import os
import re
import sys
from collections import Counter, defaultdict
from datetime import UTC, datetime, timedelta

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scope import Scope

NOW_CUTOFF = '2026-11-15T12:00:00Z'
# Two moments equal in one file may be this many seconds apart in the other: the files keep whole
# seconds, and two events of a case a second apart fall in one second or in two by the pace alone.
NEAR = 1
TIME = re.compile(r'\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ')
RANDOM_ID = re.compile(r'~[0-9a-f]{8}\b')
READS = re.compile(r'^((?:E|G) \S+ (?:H\S+ )?(?:t\.accessed|usage) ).*$')
SHA12 = re.compile(r'\b[0-9a-f]{12}(?=( =\S+)?$)')
KEYED = re.compile(r'^([^\s:]+): (.*)$')
RAW_TIME = re.compile(r'"([A-Za-z0-9+/]{11}=)"')


def read(path):
    with open(path, encoding='utf-8', errors='replace') as fh:
        return [x.rstrip('\r\n') for x in fh]


def raw_time(value):
    """A KDBX 4 time as a raw line of the KeePassDX measurement's probe prints it (the seconds
    since 0001-01-01, eight bytes little-endian in base64), as a time, or None."""
    try:
        seconds = int.from_bytes(base64.b64decode(value, validate=True), 'little')
        t = datetime(1, 1, 1, tzinfo=UTC) + timedelta(seconds=seconds)
    except (ValueError, OverflowError):
        return None
    return t.strftime('%Y-%m-%dT%H:%M:%SZ') if 2000 <= t.year <= 2200 else None


def seconds(t):
    return datetime.strptime(t, '%Y-%m-%dT%H:%M:%SZ').replace(tzinfo=UTC).timestamp()


def moments_agree(fresh, rec, near):
    """Whether the moments of a fresh file's lines keep the order and the equality of the recorded
    file's (the module's comment): fresh and rec are each a sorted list of (masked line, its moments), the
    masked lines alike. The lines are paired by their masked text, each text's lines in time order,
    and each moment of a fresh line set beside the moment at its place in the recorded line. Two such
    pairs disagree when one file has the first moment before the second and the other after it, or
    when one file has them equal and the other more than `near` seconds apart. Returns the pairs that
    disagree, as text, the first few."""
    by_f, by_r = defaultdict(list), defaultdict(list)
    for text, ts in fresh:
        by_f[text].append(ts)
    for text, ts in rec:
        by_r[text].append(ts)
    pairs = set()
    for text, fs in by_f.items():
        for a, b in zip(sorted(fs), sorted(by_r.get(text, [])), strict=False):
            pairs.update(zip(a, b, strict=False))
    pairs = sorted(pairs)
    bad = []
    for k, (f1, r1) in enumerate(pairs):
        for f2, r2 in pairs[k + 1:]:
            df, dr = f2 - f1, r2 - r1
            if df * dr < 0 or (df == 0) != (dr == 0) and abs(df or dr) > near:
                bad.append(f'   the moments differ in order or equality: fresh {stamp(f1)} and {stamp(f2)}, '
                           f'recorded {stamp(r1)} and {stamp(r2)}')
                if len(bad) == 6:
                    return bad
    return bad


def stamp(s):
    return datetime.fromtimestamp(s, UTC).strftime('%Y-%m-%dT%H:%M:%SZ')


def base_lines(fresh_base, rec_base):
    """{a fresh base's line: the recorded base's line} where the two dumps of a base differ in one
    line alone but the first: NEW-same's padding, searched until the file is OLD's length, which
    the random IVs move (the introduction of `RUN.md`). A file a run made of that base carries the
    line as is."""
    out = {}
    if not (os.path.isdir(fresh_base) and os.path.isdir(rec_base)):
        return out
    for name in os.listdir(rec_base):
        f = os.path.join(fresh_base, name)
        if not name.endswith('.dump.txt') or not os.path.exists(f):
            continue
        a = Counter(x for x in read(os.path.join(rec_base, name)) if not x.startswith('# file '))
        b = Counter(x for x in read(f) if not x.startswith('# file '))
        only_r, only_f = list((a - b).elements()), list((b - a).elements())
        if len(only_r) == len(only_f) == 1:
            out[only_f[0]] = only_r[0]
    return out


def times_of(directory):
    """Every time the base dumps of the directory hold, but those of a base a phone program wrote
    (KeePassDX's own files copied in as bases, whose generator names the program): their times
    are the moments of an earlier run."""
    out = set()
    if not os.path.isdir(directory):
        return out
    for name in os.listdir(directory):
        if name.endswith('.dump.txt'):
            lines = read(os.path.join(directory, name))
            if any(re.match(r'^R meta Generator = "', x) for x in lines):
                continue
            for line in lines:
                out.update(TIME.findall(line))
                if line.startswith('R '):
                    out.update(t for t in (raw_time(v) for v in RAW_TIME.findall(line)) if t)
    return out


def quoted_before(line, pos):
    n = k = 0
    while k < pos:
        if line[k] == '\\':
            k += 2
            continue
        if line[k] == '"':
            n += 1
        k += 1
    return n % 2 == 1


class Mask:
    def __init__(self, fixed, reads, bases=None, near=None, order=True):
        self.fixed, self.reads, self.bases = fixed, reads, bases or {}
        self.near = NEAR if near is None else near
        self.order = order

    def from_fresh(self, lines):
        """A fresh file's lines, a fresh base's line read as the recorded base's (`base_lines`)."""
        out = []
        for x in lines:
            head = x[:2] if x[:2] in ('< ', '> ') else ''
            out.append(head + self.bases.get(x[len(head):], x[len(head):]))
        return out

    def late(self, line):
        """The moments of a run a line holds: each time from the cutoff outside a quoted value that
        the bases do not fix, and each such time a raw line prints in base64."""
        out = [m.group(0) for m in TIME.finditer(line) if m.group(0) >= NOW_CUTOFF and
               m.group(0) not in self.fixed and not quoted_before(line, m.start())]
        if line.startswith('R '):
            out += [t for t in (raw_time(v) for v in RAW_TIME.findall(line))
                    if t and t >= NOW_CUTOFF and t not in self.fixed]
        return out

    def times(self, line):
        """A line, each moment of the run written `<now>`, and the moments in the order it holds
        them, as seconds."""
        out, pos, moments = [], 0, []
        for m in TIME.finditer(line):
            out.append(line[pos:m.start()])
            t = m.group(0)
            late = t >= NOW_CUTOFF and t not in self.fixed and not quoted_before(line, m.start())
            out.append('<now>' if late else t)
            if late:
                moments.append(seconds(t))
            pos = m.end()
        out.append(line[pos:])
        line = ''.join(out)
        if line.startswith('R '):
            def raw(m):
                t = raw_time(m.group(1))
                if t and t >= NOW_CUTOFF and t not in self.fixed:
                    moments.append(seconds(t))
                    return '"<now>"'
                return m.group(0)
            line = RAW_TIME.sub(raw, line)
        return line, tuple(moments)

    def prepared(self, line):
        line = RANDOM_ID.sub('~new', line)
        return READS.sub(r'\1<read>', line) if self.reads else line

    def line(self, line):
        return self.times(self.prepared(line))

    def dump(self, lines):
        """A dump's lines masked, sorted, each with the moments it held."""
        return sorted(self.line(x) for x in lines if not x.startswith('# file '))

    def diff(self, lines):
        """The lines a diff removes and adds, each masked with its moments; a line it removes and
        adds again alike once masked is no change, and its moments are read as the others are."""
        gone, new, held = Counter(), Counter(), []
        for x in lines:
            if x.startswith(('< ', '> ')) and not x.startswith(('< # file ', '> # file ')):
                m, ts = self.line(x[2:])
                (gone if x[0] == '<' else new)[m] += 1
                held.append((x[0] + m, ts))
        both = gone & new
        return (gone - both, new - both), sorted(held)

    def verdicts(self, lines):
        """{key: masked verdict} for keyed lines, {'== file': [masked lines]} for blocks."""
        out, head = {}, None
        for x, (y, _) in zip(lines, (self.line(z) for z in lines), strict=True):
            if x.startswith('== '):
                head = x
                out[head] = []
            elif head is not None and x.startswith(' '):
                out[head].append(y)
            else:
                head = None
                m = KEYED.match(y)
                if m and ('/' in m.group(1) or m.group(1).endswith('.kdbx')):
                    out[m.group(1)] = SHA12.sub('<sha>', m.group(2))
        return out


def mapped(part, tags):
    for a, b in tags:
        part = re.sub(re.escape(a) + r'(?=$|\.)', b, part)
    return part


def map_text(lines, renames):
    out = []
    for x in lines:
        for a, b in renames:
            x = x.replace(a, b)
        out.append(x)
    return out


def kind(name):
    if name.endswith('.dump.txt'):
        return 'dump'
    if name.endswith('.diff.txt'):
        return 'diff'
    if 'verdict' in name and name.endswith('.txt'):
        return 'verdict'
    return None


def wanted(rel, tags):
    """The recorded path a fresh file is held to."""
    return os.path.join(*[mapped(p, tags) for p in rel.split(os.sep)])


def compare(fresh, rec, rel, tags, mask, scope=None):
    """One fresh file against its recorded counterpart: (ok, label, detail lines). A fresh file the
    scope names as unrecorded is ok, its label beginning `UNRECORDED`."""
    scope = scope or Scope()
    parts = rel.split(os.sep)
    want_parts = [mapped(p, tags) for p in parts]
    renames = sorted({(p, q) for p, q in zip(parts, want_parts, strict=True) if p != q} |
                     {(p.split('.kdbx')[0], q.split('.kdbx')[0])
                      for p, q in zip(parts, want_parts, strict=True) if p != q and '.kdbx' in p},
                     key=lambda r: -len(r[0]))
    want = os.path.join(*want_parts)
    label = rel if want == rel else f'{rel} ~ {want}'
    r = os.path.join(rec, want)
    if not os.path.exists(r):
        why = scope.unrecorded(rel)
        if why:
            return True, f'UNRECORDED {label}: {why}', []
        return False, 'NO RECORD ' + label, []
    f_lines = mask.from_fresh(map_text(read(os.path.join(fresh, rel)), renames))
    r_lines = read(r)
    k = kind(parts[-1])
    detail = []
    if k == 'dump':
        fa, ra = mask.dump(f_lines), mask.dump(r_lines)
        a, b = Counter(m for m, _ in fa), Counter(m for m, _ in ra)
        only_f, only_r = a - b, b - a
        ok = not only_f and not only_r
        detail = ['   recorded only: ' + x for x in sorted(only_r.elements())] + \
                 ['   fresh only:    ' + x for x in sorted(only_f.elements())]
        if ok and mask.order:
            detail = moments_agree(fa, ra, mask.near)
            ok = not detail
        what = f'{len(ra)} lines'
    elif k == 'diff':
        (a, fa), (b, ra) = mask.diff(f_lines), mask.diff(r_lines)
        ok = a == b
        what = f'{sum(b[0].values())} removed, {sum(b[1].values())} added'
        if not ok:
            for side, fs, rs in (('removed', a[0], b[0]), ('added', a[1], b[1])):
                detail += [f'   recorded only, {side}: {x}' for x in sorted((rs - fs).elements())]
                detail += [f'   fresh only, {side}:    {x}' for x in sorted((fs - rs).elements())]
        elif mask.order:
            detail = moments_agree(fa, ra, mask.near)
            ok = not detail
    else:
        a = {}
        for key, v in mask.verdicts(f_lines).items():
            run = key.split('/')[0]
            a[mapped_key(key, tags)] = v.replace(run, mapped(run, tags)) if isinstance(v, str) else v
        b = mask.verdicts(r_lines)
        named, extra, missing = [], [], []
        for key in a:
            if key not in b:
                why = scope.unrecorded(want, key)
                (named if why else extra).append(f'   no recorded verdict for {key}' + (f' (named: {why})' if why else ''))
        for key in b:
            if key not in a and scope.key_expected(want, key):
                why = scope.not_made(want, key)
                (named if why else missing).append(f'   no fresh verdict for {key}' + (f' (named: {why})' if why else ''))
        bad = [key for key in a if key in b and a[key] != b[key]]
        ok = bool(a) and not extra and not missing and not bad
        what = f'{len(a)} verdicts' + (f', {len(missing)} recorded with no fresh one' if missing else '')
        detail = extra + missing + named
        for key in bad:
            detail += [f'   {key}: recorded {b[key]}', f'   {key}: fresh    {a[key]}']
    return ok, f'{label} ({what})', [] if ok else detail if k == 'verdict' else detail[:40]


def mapped_key(key, tags):
    return '/'.join(mapped(p, tags) for p in key.split('/'))


def main(argv):
    tags, args, reads, verbose, fresh_base, scopes, near, order = [], [], '--reads' in argv, '-v' in argv, None, [], \
        NEAR, True
    i = 0
    while i < len(argv):
        if argv[i] == '--tag':
            a, b = argv[i + 1].split('=', 1)
            tags.append((a, b))
            i += 2
            continue
        if argv[i] in ('--bases', '--scope', '--near', '--moments'):
            if argv[i] == '--bases':
                fresh_base = os.path.abspath(argv[i + 1])
            elif argv[i] == '--near':
                near = float(argv[i + 1])
            elif argv[i] == '--moments':
                order = argv[i + 1] != 'any'
            else:
                scopes.append(argv[i + 1])
            i += 2
            continue
        if not argv[i].startswith('-'):
            args.append(argv[i])
        i += 1
    fresh, rec = (os.path.abspath(a) for a in args[:2])
    scope = Scope(scopes)
    fixed = times_of(os.path.join(rec, 'base'))
    fresh_base = fresh_base or os.path.join(fresh, 'base')
    same = os.path.normcase(fresh_base) == os.path.normcase(os.path.join(rec, 'base'))
    if os.path.isdir(fresh_base) and not same:
        fixed &= times_of(fresh_base)
    mask = Mask(fixed, reads, {} if same else base_lines(fresh_base, os.path.join(rec, 'base')), near, order)
    n = bad = no_record = 0
    seen = set()
    for top, dirs, files in os.walk(fresh):
        dirs.sort()
        if top == fresh and 'base' in dirs:
            dirs.remove('base')
        for name in sorted(files):
            if kind(name) is None:
                continue
            rel = os.path.relpath(os.path.join(top, name), fresh)
            seen.add(os.path.normcase(wanted(rel, tags)))
            ok, label, detail = compare(fresh, rec, rel, tags, mask, scope)
            if label.startswith('UNRECORDED'):
                no_record += 1
                print(label)
                continue
            n += 1
            bad += not ok
            if ok and not verbose:
                continue
            print(('same      ' if ok else '' if label.startswith('NO RECORD') else 'DIFFERS   ') + label)
            for x in detail:
                print(x)
    # The recorded files the fresh record is meant to hold and does not: each a failure, unless the
    # scope names it as a file the fresh run does not make.
    missing = not_made = 0
    for top, dirs, files in os.walk(rec):
        dirs.sort()
        if top == rec and 'base' in dirs:
            dirs.remove('base')
        for name in sorted(files):
            if kind(name) is None:
                continue
            rel = os.path.relpath(os.path.join(top, name), rec)
            if os.path.normcase(rel) in seen:
                continue
            keys = [k for k in mask.verdicts(read(os.path.join(rec, rel))) if scope.key_expected(rel, k)] \
                if kind(name) == 'verdict' else []
            if not (scope.expected(rel) or keys):
                continue
            why = scope.not_made(rel)
            if why:
                not_made += 1
                print(f'NOT MADE  {rel}: {why}')
                continue
            missing += 1
            print(f'MISSING   {rel}' + (f' ({len(keys)} recorded verdicts expected)' if keys else ''))
    print(f'{n} files, {n - bad} the same, {bad} not; {missing} recorded with no fresh counterpart'
          + (f'; named: {no_record} with no record, {not_made} not made' if no_record or not_made else ''))
    return 0 if n and not bad and not missing else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
