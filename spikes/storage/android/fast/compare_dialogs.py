"""Holds what the screen showed in a fresh run to what the recorded run's step log shows.

    uv run --no-project python -I -X utf8 compare_dialogs.py <fresh logs> <recorded logs> [--tag a=b]

Both are directories with `k2a\\<tag>.log` and `k2a-dav\\<tag>.log`. For every fresh log with a
recorded log of the same tag (or the tag `--tag` maps it to): the "Merge changes?" question as the
screen gave it (its title, its message and its buttons, from a `dialog` step of either harness or a
`list` of the old one), and, where a flow waited for the question to come or not (`ifthen`), the
answer in order: there, or not there. Prints a line per log and exits 0 when every fresh log has a
recorded one and both agree in each.
"""
import os
import re
import sys

IDS = ('alertTitle', 'message', 'button3', 'button2', 'button1')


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


def main(argv):
    tags = dict(a.split('=', 1) for a in argv[3::2]) if len(argv) > 2 else {}
    fresh, rec = argv[0], argv[1]
    bad = n = 0
    for prog in ('k2a', 'k2a-dav'):
        d = os.path.join(fresh, prog)
        if not os.path.isdir(d):
            continue
        for name in sorted(os.listdir(d)):
            tag = name[:-4]
            for a, b in tags.items():
                tag = re.sub(re.escape(a) + '$', b, tag)
            r = os.path.join(rec, prog, tag + '.log')
            n += 1
            if not os.path.exists(r):
                print(f'NO RECORD {prog} {name[:-4]} (looked for {tag})')
                bad += 1
                continue
            fq, fw = read(os.path.join(d, name))
            rq, rw = read(r)
            ok = fq == rq and fw == rw
            bad += not ok
            q = ' | '.join(f'{k}={fq[k]!r}' for k in IDS if k in fq) or 'no question'
            print(f'{"same     " if ok else "DIFFERS  "} {prog} {name[:-4]} ~ {tag}: {q}; waits {fw}')
            if not ok:
                print(f'   recorded: {rq}; waits {rw}')
    print(f'{n} logs, {n - bad} the same, {bad} not')
    return 0 if n and not bad else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
