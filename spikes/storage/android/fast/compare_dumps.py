# cspell:ignore DXMFPD
"""Holds the files a fresh run left to the files the recorded run of the same tag left, dump by
dump.

    uv run --no-project python -I -X utf8 compare_dumps.py <fresh record> <recorded record>
        [--tag <fresh suffix>=<recorded suffix>]... [--reads] [--bases <fresh bases>] [-v]

Both are records in a family's legacy layout (`RUN.md` 18.7; `layout.py` writes a fresh record):
the dumps `*.dump.txt` the family's probe wrote beside every file a run left, the diffs
`*.diff.txt` the family's scripts wrote beside them, and the verdict files (`*verdict*.txt`).
Every fresh file is held to the recorded file at the same path below the record, `--tag` mapping
the suffix of a fresh tag to the suffix of the recorded tag in every part of the path and in what
the file holds (the phone's entry is named after its run), so that a second run is held to the
first run's record. What is set aside, and nothing else:

- a dump's first line, which names the file and its hash: the salts and IVs of every save move it;
- an identifier the program made at random, `~` and eight hex digits, written `~new`;
- a time of the moment of a run: any time on or after 2026-11-15T12:00:00Z outside a quoted value,
  written `<now>`, unless the base dumps of both records hold it (the fixed times the probe writes
  into a base; a base a phone program wrote, such as KeePassDX's DXMFPD, holds the moments of an
  earlier run and fixes none); the lines are sorted again after, since a masked time can move a
  line. These two are the source harness's `common.normalize`. KeePassDroid's
  `M settingsChanged`, which every read of its file answers with the moment of reading
  (`RUN.md` 8.2), is such a time, and so is a time a raw line of the KeePassDX measurement's probe
  prints as KDBX 4 writes it, in base64 (`R meta SettingsChanged = "..."`);
- where a fresh base's dump differs from the recorded base's in one line alone but the first,
  that line as the fresh base has it, read as the recorded base's wherever a fresh file holds it:
  NEW-same's padding, searched until the file is OLD's length, which the random IVs move
  (`RUN.md` 11.5). The fresh bases are the fresh record's `base\\`, or `--bases` when the part
  compared holds none;
- with `--reads`, the value of every entry's and group's access time and usage count, written
  `<read>`: which file holds the touch of an entry shown again is a race in Keepass2Android (the
  usage-count variant of the synchronize measurement's runs s5B, s6 and s7), and a proof that
  accepts either outcome sets both aside, as `checks\\k2a_synchronize.py` sets them aside for
  "SOLD with ...".

A diff is compared as the lines it removes and the lines it adds, each masked as a dump line is,
its `# file` lines set aside, and a line it removes and adds again alike once masked (a time moved
from one run moment to another) taken as no change. A verdict line, `<key>: <verdict>`, is compared by its key, the
hash of twelve hex digits written `<sha>` and the marker after it (`=SOLD`, `=NEW-diff`, ...)
kept: the marker is what holds "the file is that base byte for byte". A block of a verdict file,
headed `== <file>`, is compared line for line. Lines of a verdict file that are neither (batch
summaries) are not read. A record's `base\\` is read for its times only: the bases themselves are
`compare.py`'s, which holds each to the record but its first line (and NEW-same's searched
padding, which the random IVs move).

Prints a line for every fresh file that does not agree, with the lines that differ (every file
with `-v`), then the counts, and exits 0 when every fresh file has a recorded counterpart and all
agree.
"""
import base64
import os
import re
import sys
from collections import Counter
from datetime import UTC, datetime, timedelta

NOW_CUTOFF = '2026-11-15T12:00:00Z'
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


def base_lines(fresh_base, rec_base):
    """{a fresh base's line: the recorded base's line} where the two dumps of a base differ in one
    line alone but the first: NEW-same's padding, searched until the file is OLD's length, which
    the random IVs move (`RUN.md` 11.5). A file a run made of that base carries the line as is."""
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
    def __init__(self, fixed, reads, bases=None):
        self.fixed, self.reads, self.bases = fixed, reads, bases or {}

    def from_fresh(self, lines):
        """A fresh file's lines, a fresh base's line read as the recorded base's (`base_lines`)."""
        out = []
        for x in lines:
            head = x[:2] if x[:2] in ('< ', '> ') else ''
            out.append(head + self.bases.get(x[len(head):], x[len(head):]))
        return out

    def times(self, line):
        out, pos = [], 0
        for m in TIME.finditer(line):
            out.append(line[pos:m.start()])
            t = m.group(0)
            late = t >= NOW_CUTOFF and t not in self.fixed and not quoted_before(line, m.start())
            out.append('<now>' if late else t)
            pos = m.end()
        out.append(line[pos:])
        line = ''.join(out)
        if line.startswith('R '):
            def raw(m):
                t = raw_time(m.group(1))
                return '"<now>"' if t and t >= NOW_CUTOFF and t not in self.fixed else m.group(0)
            line = RAW_TIME.sub(raw, line)
        return line

    def line(self, line):
        line = RANDOM_ID.sub('~new', line)
        if self.reads:
            line = READS.sub(r'\1<read>', line)
        return self.times(line)

    def dump(self, lines):
        return sorted(self.line(x) for x in lines if not x.startswith('# file '))

    def diff(self, lines):
        gone, new = Counter(), Counter()
        for x in lines:
            if x.startswith(('< # file ', '> # file ')):
                continue
            if x.startswith('< '):
                gone[self.line(x[2:])] += 1
            elif x.startswith('> '):
                new[self.line(x[2:])] += 1
        # A line removed and added again that only a mask told apart (an access time moved from
        # one run moment to another) is no change.
        both = gone & new
        return gone - both, new - both

    def verdicts(self, lines):
        """{key: masked verdict} for keyed lines, {'== file': [masked lines]} for blocks."""
        out, head = {}, None
        for x in lines:
            if x.startswith('== '):
                head = x
                out[head] = []
            elif head is not None and x.startswith(' '):
                out[head].append(self.line(x))
            else:
                head = None
                m = KEYED.match(x)
                if m and ('/' in m.group(1) or m.group(1).endswith('.kdbx')):
                    out[m.group(1)] = SHA12.sub('<sha>', self.line(m.group(2)))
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


def compare(fresh, rec, rel, tags, mask):
    """One fresh file against its recorded counterpart: (ok, label, detail lines)."""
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
        return False, 'NO RECORD ' + label, []
    f_lines = mask.from_fresh(map_text(read(os.path.join(fresh, rel)), renames))
    r_lines = read(r)
    k = kind(parts[-1])
    detail = []
    if k == 'dump':
        a, b = mask.dump(f_lines), mask.dump(r_lines)
        only_f, only_r = Counter(a) - Counter(b), Counter(b) - Counter(a)
        ok = not only_f and not only_r
        detail = ['   recorded only: ' + x for x in sorted(only_r.elements())] + \
                 ['   fresh only:    ' + x for x in sorted(only_f.elements())]
        what = f'{len(b)} lines'
    elif k == 'diff':
        a, b = mask.diff(f_lines), mask.diff(r_lines)
        ok = a == b
        what = f'{sum(b[0].values())} removed, {sum(b[1].values())} added'
        if not ok:
            for side, fa, ra in (('removed', a[0], b[0]), ('added', a[1], b[1])):
                detail += [f'   recorded only, {side}: {x}' for x in sorted((ra - fa).elements())]
                detail += [f'   fresh only, {side}:    {x}' for x in sorted((fa - ra).elements())]
    else:
        a = {}
        for key, v in mask.verdicts(f_lines).items():
            run = key.split('/')[0]
            a[mapped_key(key, tags)] = v.replace(run, mapped(run, tags)) if isinstance(v, str) else v
        b = mask.verdicts(r_lines)
        missing = [key for key in a if key not in b]
        bad = [key for key in a if key in b and a[key] != b[key]]
        ok = bool(a) and not missing and not bad
        what = f'{len(a)} verdicts'
        detail = ['   no recorded verdict for ' + key for key in missing]
        for key in bad:
            detail += [f'   {key}: recorded {b[key]}', f'   {key}: fresh    {a[key]}']
    return ok, f'{label} ({what})', [] if ok else detail if k == 'verdict' else detail[:40]


def mapped_key(key, tags):
    return '/'.join(mapped(p, tags) for p in key.split('/'))


def main(argv):
    tags, args, reads, verbose, fresh_base = [], [], '--reads' in argv, '-v' in argv, None
    i = 0
    while i < len(argv):
        if argv[i] == '--tag':
            a, b = argv[i + 1].split('=', 1)
            tags.append((a, b))
            i += 2
            continue
        if argv[i] == '--bases':
            fresh_base = os.path.abspath(argv[i + 1])
            i += 2
            continue
        if not argv[i].startswith('-'):
            args.append(argv[i])
        i += 1
    fresh, rec = (os.path.abspath(a) for a in args[:2])
    fixed = times_of(os.path.join(rec, 'base'))
    fresh_base = fresh_base or os.path.join(fresh, 'base')
    same = os.path.normcase(fresh_base) == os.path.normcase(os.path.join(rec, 'base'))
    if os.path.isdir(fresh_base) and not same:
        fixed &= times_of(fresh_base)
    mask = Mask(fixed, reads, {} if same else base_lines(fresh_base, os.path.join(rec, 'base')))
    n = bad = 0
    for top, dirs, files in os.walk(fresh):
        dirs.sort()
        if top == fresh and 'base' in dirs:
            dirs.remove('base')
        for name in sorted(files):
            if kind(name) is None:
                continue
            rel = os.path.relpath(os.path.join(top, name), fresh)
            ok, label, detail = compare(fresh, rec, rel, tags, mask)
            n += 1
            bad += not ok
            if ok and not verbose:
                continue
            print(('same      ' if ok else '' if label.startswith('NO RECORD') else 'DIFFERS   ') + label)
            for x in detail:
                print(x)
    print(f'{n} files, {n - bad} the same, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
