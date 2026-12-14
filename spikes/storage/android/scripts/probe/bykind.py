# cspell:ignore bykind hostwatch wbound ysame yrnd wover yunique
"""By canary, how many reads were slower than a bound between two moments: those of
`canaries.py` in looks with no stall of the guest's sleeping thread over 30 ms, and those of
`hostwatch.ps1`'s own canary in lines with no stall of its sleeping thread over 40 ms (RUN.md 5.7).

    python bykind.py <looks.txt> <hostwatch.txt> <from> <to> [guest ms] [Windows ms]
"""
import re
import sys
from collections import Counter
from pathlib import Path

looks, host, start, end = sys.argv[1:5]
bound = float(sys.argv[5]) if len(sys.argv) > 5 else 2
wbound = float(sys.argv[6]) if len(sys.argv) > 6 else 1
NAMES = ['z', 'rnd', 'r2', 'z2', 'zp', 'ff', 'same', 'zw', 'zw-w', 'zd', 'yz', 'yff', 'ysame', 'yrnd', 'f-w', 'f']
over, n, stalled = Counter(), 0, 0
for ln in Path(looks).read_text().splitlines():
    if not start <= ln[:8] <= end:
        continue
    kv = dict(re.findall(r'(\S+?)=(\S+)', ln))
    if float(kv.get('gap', '0@').split('@')[0]) > 30:
        stalled += 1
        continue
    n += 1
    for k in NAMES:
        if float(kv.get(k, 0)) > bound:
            over[k] += 1
print(f'guest: {n} looks with no stall ({stalled} with one), reads over {bound} ms: '
      + ', '.join(f'{k} {over[k]}' for k in NAMES))
head, wn, wover = None, 0, Counter()
WN = ['z_ms', 'ff_ms', 'same_ms', 'unique_ms', 'yz_ms', 'yff_ms', 'ysame_ms', 'yunique_ms']
for ln in Path(host).read_text().splitlines():
    w = ln.split()
    if head is None:
        head = w
        continue
    if len(w) != len(head) or not start <= w[0] <= end:
        continue
    d = dict(zip(head, w))
    if float(d['gap_ms']) > 40:
        continue
    wn += 1
    for k in WN:
        if float(d[k]) > wbound:
            wover[k] += 1
print(f'Windows: {wn} lines with no stall, reads over {wbound} ms: ' + ', '.join(f'{k[:-3]} {wover[k]}' for k in WN))
