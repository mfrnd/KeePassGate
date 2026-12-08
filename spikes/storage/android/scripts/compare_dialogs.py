# cspell:ignore textre
"""Holds what the screen showed in a fresh run to what the recorded run's step log shows: a run's
step logs to the ground's (RUN.md 5.6), or any two runs' alike.

    uv run --no-project python -I -X utf8 compare_dialogs.py <fresh logs> <recorded logs>
        [--tag a=b]... [--all] [--waits <regex>] [--scope <scope file>]

Both are directories of step logs, `<dir>\\<tag>.log` at any depth: the k2a-store measurement's `k2a\\` and
`k2a-dav\\`, or a family's record layout (`runs\\<program>\\`, `sync\\`, `B\\kpdx\\` under
`logs\\`). Every fresh log is held to the recorded log at the same place with the same tag, or the
tag `--tag` maps it to (a fresh tag ending in a, read as ending in b). And every recorded log the
fresh record is meant to hold must have its fresh log: with `--scope`, those the scope file expects
(`scope.py`, its paths below the part whose `logs\\` the recorded logs are), else every recorded
log. A recorded log with no fresh log is a failure, and so is a fresh log with no record, unless
the scope names it. Prints a line per log and exits 0 when every fresh log has a recorded log,
every expected recorded log a fresh one, and both agree in each.

By default, for the k2a-store measurement's cases (RUN.md 5.3): the "Merge changes?" question as the screen gave
it (its title, its message and its buttons, from a `dialog` step or a `list` step's listing), and,
where a case waited for the question to come or not (`ifthen`), the answer in order: there, or not
there.

With `--all`, the same for every question a run met:

- every dialog, in order: the title, the message and the three buttons, from a `dialog` step or a
  `list` step's listing, the same dialog seen twice running counted once (a case may list a screen
  and log its dialog both); a `dialog` step that found no title and no message on the screen is no
  dialog;
- every wait for something to come or not (`ifthen`, `ifnot`), in order: what was waited for,
  read as its letters and digits (a step label's pattern, `Merge.changes`, or the session's
  selector, `text:Merge changes?`, a pattern's inline flags such as `(?s)` set aside), and whether
  it was there; `--waits <regex>` keeps only the waits for what matches;
- set aside in every text: a local date and time (`Nov 16, 2026 8:16:22 AM`, KeePassDX's
  external-change dialog), a size (`16.52 kB`), a host key's fingerprint (`SHA256:...`, a new
  server's key), and the log's own tag, written `<time>`, `<size>`, `<key>` and `<tag>`.
"""
import ast
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scope import Scope

IDS = ('alertTitle', 'message', 'button3', 'button2', 'button1')
STEP = re.compile(r'^\[[^]]+\] (?:\S+\.flow:\d+ )?(\S+)(.*)$')
NODE = re.compile(r"""\bid=(\S*)\s+text=('(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*") desc=""")
DIALOG = re.compile(r"""^(?:\[[^]]+\])?\s+dialog ([\w.]+): ('(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*")$""")
WAIT = re.compile(r"""^(?:\[[^]]+\])?\s+('(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*"|(?:id|rid|text|textre|desc|ui):.+?)"""
                  r""" is (not )?there\b""")
MONTH = r'(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)'
MASKS = [
    (re.compile(MONTH + r' \d{1,2}, \d{4},? \d{1,2}:\d\d(?::\d\d)?\s?[AP]M'), '<time>'),
    (re.compile(r'\d{4}-\d\d-\d\d[ T]\d\d:\d\d(?::\d\d)?'), '<time>'),
    (re.compile(r'\b\d+(?:\.\d+)? ?(?:B|kB|KB|MB|GB)\b'), '<size>'),
    (re.compile(r'\b(SHA256|MD5):[A-Za-z0-9+/:]+=*'), r'\1:<key>'),
]


def read(path):
    question, seen, waits = {}, False, []
    with open(path, encoding='utf-8', errors='replace') as f:
        for ln in f:
            m = re.search(r"dialog (\w+): '(.*)'$", ln.rstrip()) or re.search(r"id=(\w+)\s+text='(.*)' desc=", ln)
            if m and m.group(1) in IDS:
                if m.group(1) == 'alertTitle':
                    seen = m.group(2) == 'Merge changes?'
                if seen:
                    question[m.group(1)] = m.group(2)
            m = re.search(r"Merge.changes\S*'? is (not )?there", ln)
            if m:
                waits.append('not there' if m.group(1) else 'there')
    return question, waits


def text(quoted):
    try:
        return ast.literal_eval(quoted)
    except (ValueError, SyntaxError):
        return quoted[1:-1]


def masked(value, tag):
    for rx, to in MASKS:
        value = rx.sub(to, value)
    return value.replace(tag, '<tag>') if tag else value


def key(spec):
    spec = text(spec) if spec[:1] in '\'"' else spec
    spec = re.sub(r'^(?:id|rid|text|textre|desc|ui):', '', spec)
    spec = re.sub(r'\(\?[a-z]+\)', '', spec)
    return re.sub(r'[^0-9a-z_]', '', spec.lower())


def read_all(path, tag, waits_rx=None):
    """Every dialog and every wait of a step log, in order, masked."""
    dialogs, waits, step, cur = [], [], None, {}

    def close():
        if cur and ('alertTitle' in cur or 'message' in cur):
            d = tuple((k, masked(cur[k], tag)) for k in IDS if k in cur)
            if not dialogs or dialogs[-1] != d:
                dialogs.append(d)
        cur.clear()

    with open(path, encoding='utf-8', errors='replace') as f:
        for ln in f.read().splitlines():
            m = STEP.match(ln)
            if m and not ln.split('] ', 1)[1].startswith(' '):
                close()
                step = m.group(1)
                continue
            m = DIALOG.match(ln)
            if m and step == 'dialog':
                if m.group(1) in IDS:
                    cur[m.group(1)] = text(m.group(2))
                continue
            m = NODE.search(ln)
            if m and step == 'list':
                if m.group(1) in IDS:
                    cur[m.group(1)] = text(m.group(2))
                continue
            m = WAIT.match(ln)
            if m:
                k = key(m.group(1))
                if waits_rx is None or re.search(waits_rx, k):
                    waits.append((k, 'not there' if m.group(2) else 'there'))
    close()
    return dialogs, waits


def show(dialogs):
    return ' / '.join('[' + ' | '.join(f'{k}={v!r}' for k, v in d) + ']' for d in dialogs) or 'no dialog'


def logs(directory):
    for top, dirs, files in os.walk(directory):
        dirs.sort()
        for name in sorted(files):
            if name.endswith('.log'):
                yield os.path.relpath(top, directory), name[:-4]


def recorded_logs(fresh, rec, tags, scope):
    """Every fresh log's place and tag, and its recorded log; and the recorded logs the scope
    expects with no fresh log, as (lines to print, failures)."""
    pairs, seen = [], set()
    for prog, name in logs(fresh):
        tag = name
        for a, b in tags.items():
            tag = re.sub(re.escape(a) + '$', b, tag)
        r = os.path.join(rec, prog, tag + '.log')
        seen.add(os.path.normcase(os.path.normpath(r)))
        pairs.append((prog, name, tag, r))
    out, missing = [], 0
    for prog, name in logs(rec):
        r = os.path.join(rec, prog, name + '.log')
        rel = os.path.normpath(os.path.join(prog, name + '.log'))
        if os.path.normcase(os.path.normpath(r)) in seen or not scope.expected(rel):
            continue
        why = scope.not_made(rel)
        if why:
            out.append(f'NOT MADE  {rel}: {why}')
        else:
            out.append(f'MISSING   {rel}')
            missing += 1
    return pairs, out, missing


def main(argv):
    tags, args, every, waits_rx, scopes = {}, [], '--all' in argv, None, []
    i = 0
    while i < len(argv):
        if argv[i] == '--tag':
            a, b = argv[i + 1].split('=', 1)
            tags[a] = b
            i += 2
        elif argv[i] in ('--waits', '--scope'):
            if argv[i] == '--waits':
                waits_rx = argv[i + 1]
            else:
                scopes.append(argv[i + 1])
            i += 2
        else:
            if not argv[i].startswith('--'):
                args.append(argv[i])
            i += 1
    fresh, rec = args[0], args[1]
    scope = Scope(scopes, 'logs')
    pairs, absent, missing = recorded_logs(fresh, rec, tags, scope)
    bad = n = no_record = 0
    for prog, name, tag, r in pairs:
        if not os.path.exists(r):
            why = scope.unrecorded(os.path.normpath(os.path.join(prog, name + '.log')))
            if why:
                print(f'UNRECORDED {prog} {name}: {why}')
                no_record += 1
                continue
            n += 1
            print(f'NO RECORD {prog} {name} (looked for {tag})')
            bad += 1
            continue
        n += 1
        if every:
            fq, fw = read_all(os.path.join(fresh, prog, name + '.log'), name, waits_rx)
            rq, rw = read_all(r, tag, waits_rx)
            ok = fq == rq and fw == rw
            bad += not ok
            w = ', '.join(f'{k} {v}' for k, v in fw) or 'none'
            print(f'{"same     " if ok else "DIFFERS  "} {prog} {name} ~ {tag}: {len(fq)} dialogs {show(fq)}; '
                  f'waits {w}')
            if not ok:
                print(f'   recorded: {len(rq)} dialogs {show(rq)}; waits {", ".join(f"{k} {v}" for k, v in rw) or "none"}')
            continue
        fq, fw = read(os.path.join(fresh, prog, name + '.log'))
        rq, rw = read(r)
        ok = fq == rq and fw == rw
        bad += not ok
        q = ' | '.join(f'{k}={fq[k]!r}' for k in IDS if k in fq) or 'no question'
        print(f'{"same     " if ok else "DIFFERS  "} {prog} {name} ~ {tag}: {q}; waits {fw}')
        if not ok:
            print(f'   recorded: {rq}; waits {rw}')
    for x in absent:
        print(x)
    print(f'{n} logs, {n - bad} the same, {bad} not; {missing} recorded with no fresh log'
          + (f'; named: {no_record} with no record, {len(absent) - missing} not made' if no_record or len(absent) > missing else ''))
    return 0 if n and not bad and not missing else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
