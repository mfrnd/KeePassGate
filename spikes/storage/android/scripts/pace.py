# cspell:ignore tapb typepwck typepwdx appendpw appendto longpressuntil tapuntil tapxy tapor checkstate
"""The record's pace (RUN.md 18.14): the moments of a recorded step log's steps, which a case whose
outcome is a race inside the program is held to (PACE on its batch line, run.py, and steps.Runner's
`pace`): before each step that carries an old flow's line, the case waits until as long has passed
since its last paced step as passed in the record between the same two steps. A step the case runs
faster than the record ran it is so held back to the record's interval, and a step it runs slower is
not made up for, so that every interval is at least the record's.

A step's moment in the record, from the times its step log has:

- a press or a typing (`ACT`): its last timed line, the press or the text landed (`tapped (x, y)
  'label'`, `typed ...`), since `k.py` dumped the screen before it pressed, about 2.5 s after the
  step's own line;
- a look at the screen (`LOOK`): the line of the step after it, when `k.py`'s dump had ended;
- any other (a wait, a sleep, a key, a host script): its own line, when it began.

The case's own moment of a step is when it begins, after the wait: its press follows within the
fraction of a second the session takes to find the element.

    uv run --no-project python -I -X utf8 pace.py <recorded step log> <pace file>
    uv run --no-project python -I -X utf8 pace.py --check

The first writes a pace file, `<moment in s from the first step's> <flow>:<line> <command>` a line;
`--check` makes every file below `pace\\` again from the log its first line names and fails on any
difference.
"""
import os
import re
import sys
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
ANDROID = os.path.dirname(HERE)
STEP = re.compile(r'^\[(\d{4}-\d\d-\d\dT[\d:.]+)Z\] (\S+\.flow:\d+)(?: (\S+))?')
TIMED = re.compile(r'^\[(\d{4}-\d\d-\d\dT[\d:.]+)Z\] ')
ACT = {'tap', 'tapb', 'maybe', 'tapuntil', 'longpress', 'longpressuntil', 'type', 'text', 'typepw', 'typepwck',
       'typepwdx', 'append', 'appendpw', 'appendto', 'pick', 'clear', 'tapor', 'tapxy', 'drawer'}
LOOK = {'dialog', 'list', 'checkstate'}


def at(stamp):
    return datetime.fromisoformat(stamp).timestamp()


def moments(path):
    """[(moment in s, '<flow>:<line> <command>')] of every step of the log but an `include`."""
    with open(path, encoding='utf-8', errors='replace') as fh:
        lines = fh.read().splitlines()
    steps = [(i, m) for i, m in ((i, STEP.match(x)) for i, x in enumerate(lines)) if m]
    out = []
    for k, (i, m) in enumerate(steps):
        verb = m.group(3) or 'include'
        if verb == 'include':
            continue
        end = steps[k + 1][0] if k + 1 < len(steps) else len(lines)
        timed = [at(t.group(1)) for t in (TIMED.match(x) for x in lines[i + 1:end]) if t]
        if verb in ACT and timed:
            t = timed[-1]
        elif verb in LOOK:
            t = at(steps[k + 1][1].group(1)) if k + 1 < len(steps) else (timed[-1] if timed else at(m.group(1)))
        else:
            t = at(m.group(1))
        out.append((t, f'{m.group(2)} {verb}'))
    t0 = out[0][0] if out else 0
    return [(round(t - t0, 3), key) for t, key in out]


def write(log, target):
    rel = os.path.relpath(os.path.abspath(log), ANDROID).replace('\\', '/')
    body = [f'# the moments of {rel}: <s from the first step> <flow>:<line> <command> (scripts\\pace.py)']
    body += [f'{t:.3f} {key}' for t, key in moments(log)]
    text = '\n'.join(body) + '\n'
    if target is None:
        return text
    os.makedirs(os.path.dirname(os.path.abspath(target)), exist_ok=True)
    with open(target, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write(text)
    return text


def check():
    bad = n = 0
    for root, _, files in os.walk(os.path.join(HERE, 'pace')):
        for f in sorted(files):
            path = os.path.join(root, f)
            with open(path, encoding='utf-8') as fh:
                held = fh.read()
            log = re.match(r'^# the moments of (\S+):', held).group(1)
            n += 1
            same = write(os.path.join(ANDROID, log), None) == held
            bad += not same
            print(f'{"same     " if same else "DIFFERS  "} {os.path.relpath(path, HERE)} from {log}')
    print(f'{n} pace files, {n - bad} made again the same')
    return 0 if n and not bad else 1


def load(path):
    """A pace file as steps.Runner takes it: [(moment, key)]."""
    with open(path, encoding='utf-8') as fh:
        return [(float(x.split(' ', 1)[0]), x.split(' ', 1)[1]) for x in fh.read().splitlines()
                if x and not x.startswith('#')]


if __name__ == '__main__':
    if sys.argv[1:] == ['--check']:
        sys.exit(check())
    write(sys.argv[1], sys.argv[2])
    sys.exit(0)
