# cspell:ignore ktime
"""The time split of one old-harness run, from what `ktime.py` and the timed run scripts recorded
(RUN.md 18.1); `ktime.py` and those scripts drove the old path and are in git at `b2c202f4`
(RUN.md 18.16).

    uv run --no-project python -I -X utf8 split.py <run log> <events .jsonl>

The run log is the step log of `run-m-timed.sh` or `run-dav-timed.sh`, whose PART lines carry the
system's uptime before each part; the events are `ktime.py`'s, one per flow line, adb call and
sleep. Prints the parts around the flow, then every flow line with its time, how much of it went
to screen dumps (count and seconds), to input events, to other adb calls, to sleeps the flow asks
for (`sleep N`) and to the sleeps inside k.py's commands (its polling and settling waits), and a
total per kind.
"""
import json
import re
import sys
from collections import defaultdict
from itertools import pairwise
from pathlib import Path


def parts(log):
    marks = []
    with open(log, encoding='utf-8', errors='replace') as f:
        for line in f:
            m = re.match(r'PART (\S+) ([\d.]+)', line)
            if m:
                marks.append((m.group(1), float(m.group(2))))
    return [(a[0], b[1] - a[1]) for a, b in pairwise(marks)]


def main(log, events):
    print('parts:')
    total = 0.0
    for name, d in parts(log):
        total += d
        print(f'  {name:<16} {d:7.1f} s')
    print(f'  {"all":<16} {total:7.1f} s')

    ev = [json.loads(x) for x in Path(events).read_text(encoding='utf-8').splitlines()]
    lines = []  # (label, t0)
    end = None
    for e in ev:
        if e['e'] == 'line' and re.match(r'[\w.-]+\.flow:\d+ ', e['msg']):
            lines.append((e['msg'], e['t']))
        elif e['e'] == 'end':
            end = e['t']
        elif e['e'] == 'start' and not lines:
            pass
    bounds = [(lab, t0, (lines[i + 1][1] if i + 1 < len(lines) else end)) for i, (lab, t0) in enumerate(lines)]

    def owner(t):
        for i, (lab, a, b) in enumerate(bounds):
            if a <= t < b:
                return i
        return None

    acc = defaultdict(lambda: defaultdict(float))
    for e in ev:
        if e['e'] == 'adb':
            i = owner(e['t0'])
            if i is None:
                continue
            k = e['k']
            key = 'dump' if k == 'dump' else 'input' if k == 'input' else 'adb'
            acc[i][key] += e['t1'] - e['t0']
            acc[i][key + '#'] += 1
        elif e['e'] == 'sleep':
            i = owner(e['t0'])
            if i is None:
                continue
            cmd = bounds[i][0].split(' ', 2)[1] if ' ' in bounds[i][0] else ''
            acc[i]['sleep-flow' if cmd == 'sleep' else 'sleep-k'] += e['s']

    kinds = ('dump', 'input', 'adb', 'sleep-flow', 'sleep-k')
    tot = defaultdict(float)
    print('flow lines: seconds; dumps n/s; input s; other adb s; flow sleep s; k.py sleep s; rest s')
    for i, (lab, a, b) in enumerate(bounds):
        d = b - a
        r = acc[i]
        rest = d - sum(r[k] for k in kinds)
        tot['all'] += d
        tot['dump#'] += r['dump#']
        for k in kinds:
            tot[k] += r[k]
        tot['rest'] += rest
        lab = lab if len(lab) <= 70 else lab[:67] + '...'
        print(f'  {d:6.1f}  {int(r["dump#"]):3d}/{r["dump"]:5.1f}  {r["input"]:4.1f}  {r["adb"]:4.1f}  {r["sleep-flow"]:4.1f}  {r["sleep-k"]:4.1f}  {rest:5.1f}  {lab}')
    print(f'flow total {tot["all"]:.1f} s: dumps {int(tot["dump#"])} taking {tot["dump"]:.1f} s '
          f'({tot["dump"] / tot["dump#"] if tot["dump#"] else 0:.2f} s each), input {tot["input"]:.1f} s, '
          f'other adb {tot["adb"]:.1f} s, flow sleeps {tot["sleep-flow"]:.1f} s, k.py sleeps {tot["sleep-k"]:.1f} s, '
          f'the rest (host commands, Python) {tot["rest"]:.1f} s')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
