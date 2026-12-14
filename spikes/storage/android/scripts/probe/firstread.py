# cspell:ignore firstread
"""The slow reads of the four paired canaries of `canaries.py` (z and rnd, r2 and z2) by their
place in the look, 1 to 4, in looks with no stall of the guest's sleeping thread over 30 ms,
between two moments; and the harness's test, a read over 10 ms and eight times the other of its
pair, on the pair read first and on the pair read second, both ways, in every look (RUN.md 5.7).

    python firstread.py <looks.txt> <from> <to> [ms]
"""
import re
import sys
from collections import Counter
from pathlib import Path

looks, start, end = sys.argv[1:4]
bound = float(sys.argv[4]) if len(sys.argv) > 4 else 2
slow, seen, tests = Counter(), Counter(), Counter()
n = 0
for ln in Path(looks).read_text().splitlines():
    if not start <= ln[:8] <= end:
        continue
    kv = dict(re.findall(r'(\S+?)=(\S+)', ln))
    order = ['r2', 'z2', 'z', 'rnd'] if ' odd ' in ln[:20] else ['z', 'rnd', 'r2', 'z2']
    stalled = float(kv.get('gap', '0@').split('@')[0]) > 30
    for pair, (a, b) in (('first', order[:2]), ('second', order[2:])):
        x, y = float(kv[a]), float(kv[b])
        zeros_first = a.startswith('z')
        if x > 10 and x > 8 * y:
            tests[(pair, 'zeros against random' if zeros_first else 'random against zeros', stalled)] += 1
        if y > 10 and y > 8 * x:
            tests[(pair, 'random against zeros' if zeros_first else 'zeros against random', stalled)] += 1
    if stalled:
        continue
    n += 1
    for place, k in enumerate(order, 1):
        seen[(k, place)] += 1
        if float(kv[k]) > bound:
            slow[(k, place)] += 1
print(f'{n} looks with no stall; reads over {bound} ms by canary and place (slow/looks):')
for k in ('z', 'rnd', 'r2', 'z2'):
    print('  ' + k + ': ' + ', '.join(f'place {p} {slow[(k, p)]}/{seen[(k, p)]}' for p in (1, 2, 3, 4) if seen[(k, p)]))
print('over 10 ms and 8 times the other of its pair, in every look (with a stall of the guest, without):')
for pair in ('first', 'second'):
    for test in ('zeros against random', 'random against zeros'):
        print(f'  pair read {pair}, {test}: {tests[(pair, test, True)]}, {tests[(pair, test, False)]}')
