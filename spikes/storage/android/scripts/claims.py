"""Holds the claims a check leaves not holding on a record to the list of those expected not to hold
there, each named with why, so that a claim that stops holding is a failure and not one more
DOES NOT HOLD among dozens (RUN.md 5.6). The lists of `expect\\` are the ground's.

    uv run --no-project python -I -X utf8 claims.py <check output> <expected list>
    uv run --no-project python -I -X utf8 claims.py --write <check output> <expected list>

<check output> is what a check of `checks\\` printed (`DOES NOT HOLD <id> ...` per claim). The
expected list has a line per claim, or per fnmatch glob of claims, `<id or glob> <why>`, and `#`
remarks. Prints every claim that does not hold and is not listed, and every listed claim that
holds or that the check has no claim of (a stale line), and exits 0 when there are none. `--write`
writes the list from an output already read and accepted, each claim's why to be written in place of
`(why)`.
"""
import re
import sys
from fnmatch import fnmatchcase

LINE = re.compile(r'^(holds|DOES NOT HOLD)\s+(\S+)')


def read_output(path):
    status = {}
    with open(path, encoding='utf-8', errors='replace') as fh:
        for x in fh:
            m = LINE.match(x)
            if m:
                status[m.group(2)] = m.group(1) == 'holds'
    return status


def main(argv):
    write = argv[:1] == ['--write']
    out, listed = argv[-2], argv[-1]
    status = read_output(out)
    if write:
        with open(listed, 'w', encoding='utf-8', newline='\n') as fh:
            fh.writelines(f'{c} (why)\n' for c, ok in status.items() if not ok)
        print(f'{sum(not ok for ok in status.values())} claims written to {listed}')
        return 0
    rules = []
    with open(listed, encoding='utf-8') as fh:
        for x in fh.read().splitlines():
            x = x.strip()
            if x and not x.startswith('#'):
                glob, _, why = x.partition(' ')
                rules.append((glob, why.strip()))
    bad, met = [], set()
    for c, ok in status.items():
        hit = next((g for g, _ in rules if fnmatchcase(c, g)), None)
        if hit:
            met.add(hit)
            if ok:
                bad.append(f'HOLDS, listed as not holding: {c} ({hit})')
        elif not ok:
            bad.append(f'DOES NOT HOLD, not listed: {c}')
    bad += [f'LISTED, no such claim: {g}' for g, _ in rules if g not in met]
    for x in bad:
        print(x)
    print(f'{len(status)} claims, {sum(not ok for ok in status.values())} not holding, '
          f'{len(rules)} listed; {len(bad)} unexpected')
    return 1 if bad or not status else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
