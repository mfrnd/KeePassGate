# cspell:ignore vmmem hostwatch yrnd ysame houtside
"""The looks of `canaries.py` counted between two moments, beside the lines of `hostwatch.ps1`
(RUN.md 5.7).

    python stalls.py <looks.txt> <hostwatch.txt> <from> <to>

Prints the looks; the stalls of the guest's sleeping thread (over 30 ms) and of Windows' (over
40 ms), with the give-backs near them (the working set of `vmmemWSL` falling 100 MB or more within
4 s), and the stalls outside them; the reads over 10 ms by canary, by what the canary holds and by
place in the look's order; the harness's test on z against rnd (marks), the same test the other
way (rnd against z), and on r2 against z2 (mirrors).
"""
import re
import sys
from collections import Counter
from pathlib import Path

looks, host, start, end = sys.argv[1:5]
CONTENT = {'z': 'zeros', 'z2': 'zeros', 'zp': 'zeros', 'zd': 'zeros', 'zw': 'zeros', 'yz': 'zeros', 'f': 'zeros',
           'rnd': 'random', 'r2': 'random', 'yrnd': 'random', 'ff': '0xFF', 'yff': '0xFF', 'same': 'same page',
           'ysame': 'same page'}
ORDER = {'even': ['z', 'rnd', 'r2', 'z2'], 'odd': ['r2', 'z2', 'z', 'rnd']}
REST = ['zp', 'ff', 'same', 'zw', 'zd', 'yz', 'yff', 'ysame', 'yrnd', 'f']

hosts = []
head = None
for ln in Path(host).read_text().splitlines():
    w = ln.split()
    if head is None:
        head = w
        continue
    if len(w) == len(head) and start <= w[0] <= end:
        hosts.append(dict(zip(head, w)))

n = 0
slow = Counter()
slow_kind = Counter()
place = Counter()
reads = Counter()
marks, mirrors, anti = [], [], []
stalls = []
for ln in Path(looks).read_text().splitlines():
    t = ln[:8]
    if not start <= t <= end:
        continue
    n += 1
    kv = dict(re.findall(r'(\S+?)=(\S+)', ln))
    parity = ln.split()[1]
    order = ORDER[parity] + REST
    for i, k in enumerate(order):
        v = float(kv.get(k, 0))
        reads[k] += 1
        if v > 10:
            slow[k] += 1
            slow_kind[CONTENT[k]] += 1
            place[i + 1] += 1
    z, rnd, r2, z2 = (float(kv[k]) for k in ('z', 'rnd', 'r2', 'z2'))
    if z > 10 and z > 8 * rnd:
        marks.append(f'{ln[:12]} {parity} z={z} rnd={rnd}')
    if r2 > 10 and r2 > 8 * z2:
        mirrors.append(f'{ln[:12]} {parity} r2={r2} z2={z2}')
    if rnd > 10 and rnd > 8 * z:
        anti.append(f'{ln[:12]} {parity} rnd={rnd} z={z}')
    gap = float(kv.get('gap', '0@').split('@')[0])
    if gap > 30:
        stalls.append((kv['gap'].split('@')[1], gap))

print(f'looks {n}, {start} to {end}')
print(f'guest stalls over 30 ms: {len(stalls)}; longest {max((g for _, g in stalls), default=0):.0f} ms')
hs = [(h['utc'], float(h['gap_ms'])) for h in hosts if float(h['gap_ms']) > 40]
print(f"Windows' stalls over 40 ms: {len(hs)}; longest {max((g for _, g in hs), default=0):.0f} ms")
falls = []
for i in range(4, len(hosts)):
    a, b = int(hosts[i - 4]['vm_ws_mb']), int(hosts[i]['vm_ws_mb'])
    if a - b >= 100 and (not falls or falls[-1][1] != hosts[i - 1]['utc']):
        falls.append([hosts[i - 4]['utc'], hosts[i]['utc'], a, b])
    elif falls and falls[-1][1] == hosts[i - 1]['utc'] and int(hosts[i]['vm_ws_mb']) < falls[-1][3]:
        falls[-1][1], falls[-1][3] = hosts[i]['utc'], int(hosts[i]['vm_ws_mb'])
print(f"vmmemWSL's working set falling 100 MB or more within 4 s: {len(falls)}")
for f in falls:
    inside = [s for s in stalls if f[0] <= s[0][:8] <= f[1]]
    hin = [s for s in hs if f[0] <= s[0] <= f[1]]
    print(f'  {f[0]} to {f[1]}: {f[2]} to {f[3]} MB; guest stalls {len(inside)}, Windows stalls {len(hin)}')
outside = [s for s in stalls if not any(f[0] <= s[0][:8] <= f[1] for f in falls)]
print(f'guest stalls outside those falls: {len(outside)}' + ''.join(f'\n  {s[0]} {s[1]:.0f} ms' for s in outside[:20]))
houtside = [s for s in hs if not any(f[0] <= s[0] <= f[1] for f in falls)]
print(f"Windows' stalls outside them: {len(houtside)}" + ''.join(f'\n  {s[0]} {s[1]:.0f} ms' for s in houtside[:20]))
print('reads over 10 ms by canary: ' + ', '.join(f'{k} {slow[k]} of {reads[k]}' for k in ORDER['even'] + REST if slow[k]))
print('by content: ' + ', '.join(f'{k} {v}' for k, v in slow_kind.items()))
print('by place in the look: ' + ', '.join(f'{k}: {place[k]}' for k in sorted(place)))
print(f'marks (z over 10 ms and 8 times rnd): {len(marks)}' + ''.join(f'\n  {m}' for m in marks))
print(f'the same test the other way, rnd against z: {len(anti)}' + ''.join(f'\n  {m}' for m in anti))
print(f'mirrors (r2 against z2): {len(mirrors)}' + ''.join(f'\n  {m}' for m in mirrors))
