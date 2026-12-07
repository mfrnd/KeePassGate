# cspell:ignore notif
"""Holds what the screen and the device showed in a fresh run to what the recorded run's step log
shows, fact by fact, apart from the questions, which `compare_dialogs.py --all` holds.

    uv run --no-project python -I -X utf8 compare_screens.py <fresh logs> <recorded logs>
        [--tag a=b]... [--only listings,checks,prefs,device,notif] [--aside id,id...]
        [--scope <scope file>]

Both are directories of step logs, `<dir>\\<tag>.log` at any depth, as `compare_dialogs.py` reads
them. Every fresh log is held to the recorded log at the same place with the same tag, or the tag
`--tag` maps it to, and every recorded log the fresh record is meant to hold must have its fresh log,
as `compare_dialogs.py` has it (`--scope`). The facts, each kind in the order the log has them
(`RUN.md` 18.7); a listing, a check or a line the record holds and the fresh log does not, or the
other way, differs, as do two in another order:

- listings: every screen a `list` step listed, as the old harness's `list` printed it and as the
  new harness's `Runner.screen()` prints it under a `list` step, each node read as its id, its text
  and its description, the class, the flags and the place set aside. Menus, the fields of a dialog,
  a group's count of entries, what a group lists and the launcher are all read off these;
- checks: every `checkstate`, the row's text read as its letters and digits and the state;
- prefs: every `| prefs <label>:` line a host script printed, as the preferences it names;
- device: every `| device <label>:` line, as the screen's wakefulness, whether the program had a
  process, the activity in front and the service running;
- notif: every `| notif <label>` record, as each notification's channel, flags, title, text and
  actions.

Set aside in every text, as in `compare_dialogs.py --all`: a local date and time, a size, a host
key's fingerprint and the log's own tag, and here a clock time and a short date as well. Set aside
in every listing: the window decor's two views `statusBarBackground` and `navigationBarBackground`,
Android's and not the program's, which `uiautomator dump` lists and the session's page source does
not, on the same screen (`scripts\\probe\\h1.py`, RUN.md 18.8), and a toast, which the session's page
source keeps for 3.5 s after it shows and `uiautomator dump` never lists (RUN.md 18.11). `--aside`
sets aside the nodes of the ids named as well, and with `desc:<text>` the nodes whose description
begins so, for a reading that shows what is left once a fact the record itself varies is set aside
(KeePassDX's "modified" image,
`database_modified`, and its drawer's button, "Navigation drawer open" or "close", RUN.md 18.10).
Prints a line per log and, for a log that differs, the first fact of each kind that differs, and
exits 0 when every fresh log has a recorded log and both agree in every kind.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from compare_dialogs import NODE, STEP, key, masked, recorded_logs, text
from scope import Scope

KINDS = ('listings', 'checks', 'prefs', 'device', 'notif')
DECOR = ('statusBarBackground', 'navigationBarBackground')
# A toast, which the session's page source keeps for 3.5 s after it shows and `uiautomator dump`
# never listed: KeePassDroid's "Select to copy username to clipboard" (RUN.md 18.11).
TOAST = re.compile(r'^\s+Toast\s')
CLOCK = [(re.compile(r'\b\d{1,2}:\d\d(?::\d\d)?(?:\s?[AP]M)?\b'), '<clock>'),
         (re.compile(r'\b\d{1,2}[./]\d{1,2}[./]\d{2,4}\b'), '<date>')]
HOST = re.compile(r'^(?:\[[^]]+\])?\s+\| (prefs|device|notif) (\S+?)( #\d+)?: ?(.*)$')
CHECK = re.compile(r"""^(?:\[[^]]+\])?\s+('(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*") checked=(\w+)\s*$""")
# The activity in front may be none, the screen off (`top , service ...`): read as no activity, where
# the line would otherwise be compared whole, the program's process number with it (RUN.md 18.12).
DEVICE = re.compile(r'mWakefulness=(\w*), pid (\d*), top (?:mResumedActivity: (?:ActivityRecord\{\S+ \S+ )?([^\s,}]*)'
                    r'[^,]*)?, service ?(.*)$')


def screen_text(value, tag):
    value = masked(value, tag)
    for rx, to in CLOCK:
        value = rx.sub(to, value)
    return value


def facts(path, tag):
    out = {k: [] for k in KINDS}
    step, listing, notes = None, None, {}
    with open(path, encoding='utf-8', errors='replace') as f:
        lines = f.read().splitlines()
    for ln in lines:
        m = STEP.match(ln)
        if m and not ln.split('] ', 1)[1].startswith(' '):
            step = m.group(1)
            listing = [] if step == 'list' else None
            if listing is not None:
                out['listings'].append(listing)
            continue
        m = NODE.search(ln)
        if m and listing is not None:
            if m.group(1) in DECOR or TOAST.match(ln):
                continue
            desc = re.search(r"""desc=('(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*")""", ln)
            d = screen_text(text(desc.group(1)), tag) if desc else ''
            if any(d.startswith(a[len('desc:'):]) for a in DECOR if a.startswith('desc:')):
                continue
            listing.append((m.group(1), screen_text(text(m.group(2)), tag), d))
            continue
        m = CHECK.match(ln)
        if m:
            out['checks'].append((key(m.group(1)), m.group(2)))
            continue
        m = HOST.match(ln)
        if not m:
            continue
        kind, label, number, rest = m.groups()
        if kind == 'prefs':
            got = re.findall(r'name="([^"]+)" value="([^"]*)"', rest)
            got += re.findall(r'<string name="([^"]+)">([^<]*)</string>', rest)
            out['prefs'].append((label, tuple(sorted(got))))
        elif kind == 'device':
            d = DEVICE.search(rest)
            out['device'].append((label,) + ((d.group(1), 'a process' if d.group(2) else 'no process',
                                              d.group(3) or '', d.group(4).strip()) if d else (rest,)))
        else:
            n = notes.setdefault((label, number), {'actions': []})
            if (label, number) not in [x[0] for x in out['notif']]:
                out['notif'].append(((label, number), n))
            for name, rx in (('channel', r'Notification\(channel=(\S+)'), ('flags', r'^\s*flags=(\S+)$'),
                             ('title', r'android\.title=\S+ \((.*)\)$'), ('text', r'android\.text=\S+ \((.*)\)$')):
                v = re.search(rx, rest)
                if v:
                    n[name] = screen_text(v.group(1), tag)
            v = re.match(r'^\s*\[\d+\] "(.*)" -> ', rest)
            if v:
                n['actions'].append(v.group(1))
    out['notif'] = [(k[0], tuple(sorted((a, tuple(b) if isinstance(b, list) else b) for a, b in n.items())))
                    for k, n in out['notif']]
    return out


def first_difference(a, b):
    for i in range(max(len(a), len(b))):
        x = a[i] if i < len(a) else '<none>'
        y = b[i] if i < len(b) else '<none>'
        if x != y:
            if isinstance(x, list) and isinstance(y, list):
                return f'#{i + 1}: ' + first_difference(x, y)
            return f'#{i + 1}: fresh {str(x)[:200]}; recorded {str(y)[:200]}'
    return ''


def summary(f):
    return (f'{len(f["listings"])} listings ({sum(len(x) for x in f["listings"])} nodes), '
            f'{len(f["checks"])} checks, {len(f["prefs"])} prefs, {len(f["device"])} device, {len(f["notif"])} notif')


def main(argv):
    global DECOR
    tags, args, only, scopes = {}, [], KINDS, []
    i = 0
    while i < len(argv):
        if argv[i] == '--tag':
            a, b = argv[i + 1].split('=', 1)
            tags[a] = b
            i += 2
        elif argv[i] == '--only':
            only = tuple(argv[i + 1].split(','))
            i += 2
        elif argv[i] == '--aside':
            DECOR = (*DECOR, *argv[i + 1].split(','))
            i += 2
        elif argv[i] == '--scope':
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
        ff = facts(os.path.join(fresh, prog, name + '.log'), name)
        rf = facts(r, tag)
        wrong = [k for k in only if ff[k] != rf[k]]
        bad += bool(wrong)
        print(f'{"DIFFERS  " if wrong else "same     "} {prog} {name} ~ {tag}: {summary(ff)}')
        for k in wrong:
            print(f'   {k} {first_difference(ff[k], rf[k])}')
    for x in absent:
        print(x)
    print(f'{n} logs, {n - bad} the same, {bad} not; {missing} recorded with no fresh log'
          + (f'; named: {no_record} with no record, {len(absent) - missing} not made' if no_record or len(absent) > missing else ''))
    return 0 if n and not bad and not missing else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
