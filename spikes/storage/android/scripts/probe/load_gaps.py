"""The snapshot loads of a record, by state, by the time since the load before and by the time
since the last slow load: every step log under the record (the ground's sessions' logs aside)
whose first line names its state and whose load line `run.py` wrote, a load slow where the
console's and adb's waits come to more than 15 s.

    python load_gaps.py <record> [<record> ...]

Prints the loads and the slow ones per state; per span of time since the run's load before; and
per span of time since the session's last slow load, from the session's first slow load on. A gap
over 30 minutes (a new session) starts the counting again.
"""
import re
import sys
from datetime import datetime
from pathlib import Path

SLOW = 15.0
NEW_SESSION = 1800
SPANS = ((90, 'under 90 s'), (150, '90 to 150 s'), (300, '150 to 300 s'), (600, '300 to 600 s'),
         (NEW_SESSION, '600 s and more'))


def loads(record):
    """Each load of the record: its moment, its state, the console's and adb's waits together."""
    out = []
    for p in sorted(record.rglob('*.log*')):
        if 'sessions' in p.parts or not p.is_file():
            continue
        text = p.read_text(encoding='utf-8', errors='replace')
        first = re.search(r'^### (\S+) .*state=(\S+)', text)
        line = re.search(r'^load: .*console ([\d.]+) s, adb ([\d.]+) s', text, re.MULTILINE)
        if first and line:
            when = datetime.strptime(first.group(1), '%Y-%m-%dT%H:%M:%S.%fZ')
            out.append((when, first.group(2), float(line.group(1)) + float(line.group(2))))
    return sorted(out)


def count(table, key, slow):
    entry = table.setdefault(key, [0, 0])
    entry[0] += 1
    entry[1] += slow


def main(argv):
    rows = sorted(x for r in argv for x in loads(Path(r)))
    states, gaps, since = {}, {}, {}
    before = last_slow = None
    for when, state, took in rows:
        slow = took > SLOW
        count(states, state, slow)
        if before is not None and (when - before).total_seconds() > NEW_SESSION:
            before = last_slow = None
        if before is not None:
            gap = (when - before).total_seconds()
            count(gaps, next(n for limit, n in SPANS if gap < limit), slow)
        if last_slow is not None:
            minutes = int((when - last_slow).total_seconds() // 180) * 3
            count(since, minutes, slow)
        before = when
        if slow:
            last_slow = when
    print(f'{len(rows)} loads, {sum(1 for r in rows if r[2] > SLOW)} over {SLOW:.0f} s')
    print('by state:')
    for state, (n, s) in sorted(states.items()):
        print(f'  {state:9} {n:4} loads, {s:3} slow')
    print("by the time since the run's load before (the case before it and its load):")
    for _, name in SPANS:
        n, s = gaps.get(name, (0, 0))
        print(f'  {name:15} {n:4} loads, {s:3} slow')
    print("by the time since the session's last slow load:")
    for minutes, (n, s) in sorted(since.items()):
        print(f'  {minutes:2} to {minutes + 3:2} min {n:4} loads, {s:3} slow')


if __name__ == '__main__':
    main(sys.argv[1:])
