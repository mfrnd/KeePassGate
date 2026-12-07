"""The time split of the recorded k2a-store runs, from their step logs alone.

    uv run --no-project python -I -X utf8 recorded_split.py <step log>...

A recorded step log has a UTC time on its first line, on every flow line and on its last line. The
parts: the reset before the flow (data cleared, the base pushed: first line to the first flow
line), the opening (the flow lines of k2a-open.flow, picker.flow and k2a-dav-open.flow: the start,
the first-start notice, the picker or the server's dialog, the password, the unlock), the operation
(every other flow line up to the last), and the pull after it (the last flow line's step, the
fixed 2 s, the pull, to the last line). Within the opening and the operation, the time of the
screen dumps is not in these logs: `split.py` measured it on a timed run of the old drivers (RUN.md
18.1).
"""
import re
import sys
from datetime import datetime

T = r'(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3})Z'


def t(s):
    return datetime.strptime(s, '%Y-%m-%dT%H:%M:%S.%f')


def one(path):
    first = last = None
    lines = []
    with open(path, encoding='utf-8', errors='replace') as f:
        for ln in f:
            m = re.match(r'### ' + T + ' ', ln)
            if m and first is None:
                first = t(m.group(1))
            m = re.match(r'### flow rc=\d+ ' + T, ln)
            if m:
                last = t(m.group(1))
            m = re.match(r'\[' + T + r'\] ([\w.-]+\.flow):\d+ ', ln)
            if m:
                lines.append((t(m.group(1)), m.group(2)))
    opening = ('k2a-open.flow', 'picker.flow', 'k2a-dav-open.flow')
    o_start = lines[0][0]
    i = next(k for k, (_, fl) in enumerate(lines) if fl in opening)
    o_end = next((tm for tm, fl in lines[i:] if fl not in opening), lines[-1][0])
    return {
        'reset': (o_start - first).total_seconds(),
        'open': (o_end - o_start).total_seconds(),
        'operation': (lines[-1][0] - o_end).total_seconds(),
        'pull': (last - lines[-1][0]).total_seconds(),
        'all': (last - first).total_seconds(),
    }


def main(paths):
    keys = ('reset', 'open', 'operation', 'pull', 'all')
    print(f'{"run":<22}' + ''.join(f'{k:>11}' for k in keys))
    for p in paths:
        r = one(p)
        name = re.sub(r'.*[\\/]', '', p).replace('.log', '')
        print(f'{name:<22}' + ''.join(f'{r[k]:10.1f}s' for k in keys))


if __name__ == '__main__':
    main(sys.argv[1:])
