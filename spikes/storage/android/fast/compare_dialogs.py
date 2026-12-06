# cspell:ignore textre
"""Holds what the screen showed in a fresh run to what the recorded run's step log shows.

    uv run --no-project python -I -X utf8 compare_dialogs.py <fresh logs> <recorded logs>
        [--tag a=b]... [--all] [--waits <regex>]

Both are directories of step logs, `<dir>\\<tag>.log` at any depth: section 17's `k2a\\` and
`k2a-dav\\`, or a family's record layout (`runs\\<program>\\`, `sync\\`, `B\\kpdx\\` under
`logs\\`). Every fresh log is held to the recorded log at the same place with the same tag, or the
tag `--tag` maps it to (a fresh tag ending in a, read as ending in b). Prints a line per log and
exits 0 when every fresh log has a recorded log and both agree in each.

By default, as section 17's proof has it (`RUN.md` 18.4): the "Merge changes?" question as the
screen gave it (its title, its message and its buttons, from a `dialog` step of either harness or
a `list` of the old harness), and, where a flow waited for the question to come or not
(`ifthen`), the answer in order: there, or not there.

With `--all`, the same for every question a run met (`RUN.md` 18.7):

- every dialog, in order: the title, the message and the three buttons, from a `dialog` step of
  either harness or a `list` of the old harness, the same dialog seen twice running counted once
  (the old flows list a screen and log its dialog both); a `dialog` step that found no title and
  no message on the screen is no dialog;
- every wait for something to come or not (`ifthen`, `ifnot`), in order: what was waited for,
  read as its letters and digits (the old harness wrote a pattern, `Merge.changes`, the new
  harness a selector, `text:Merge changes?`, a pattern's inline flags such as `(?s)` set aside),
  and whether it was there; `--waits <regex>` keeps only the waits for what matches;
- set aside in every text: a local date and time (`Nov 16, 2026 8:16:22 AM`, KeePassDX's
  external-change dialog), a size (`16.52 kB`), a host key's fingerprint (`SHA256:...`, a new
  server's key), and the log's own tag, written `<time>`, `<size>`, `<key>` and `<tag>`.
"""
import ast
import os
import re
import sys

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


def main(argv):
    tags, args, every, waits_rx = {}, [], '--all' in argv, None
    i = 0
    while i < len(argv):
        if argv[i] == '--tag':
            a, b = argv[i + 1].split('=', 1)
            tags[a] = b
            i += 2
        elif argv[i] == '--waits':
            waits_rx = argv[i + 1]
            i += 2
        else:
            if not argv[i].startswith('--'):
                args.append(argv[i])
            i += 1
    fresh, rec = args[0], args[1]
    bad = n = 0
    for prog, name in logs(fresh):
        tag = name
        for a, b in tags.items():
            tag = re.sub(re.escape(a) + '$', b, tag)
        r = os.path.join(rec, prog, tag + '.log')
        n += 1
        if not os.path.exists(r):
            print(f'NO RECORD {prog} {name} (looked for {tag})')
            bad += 1
            continue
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
    print(f'{n} logs, {n - bad} the same, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
