# cspell:ignore passwatch gmtime
"""The harness's own watch (warm.Watch over its Canary), run alone as the measuring user, each mark
printed with its moment and the zeros' milliseconds; a line every 10 minutes that it is alive.

    python3 passwatch.py <scripts dir> [minutes]
"""
import sys
import time

sys.path.insert(0, sys.argv[1])
from warm import Watch

minutes = float(sys.argv[2]) if len(sys.argv) > 2 else 240
w = Watch()
start = time.time()
print(time.strftime('# canary from %Y-%m-%dT%H:%M:%SZ', time.gmtime(start)), flush=True)
seen = 0
beat = start
while time.time() - start < minutes * 60:
    time.sleep(1)
    marks = w.since(0)
    for when, ms in marks[seen:]:
        stamp = time.strftime('%Y-%m-%dT%H:%M:%S', time.gmtime(when)) + f'.{int(when * 1000) % 1000:03d}Z'
        print(f'PASS {stamp} canary zeros {ms:.0f} ms, {when - start:.0f} s after the canary was made', flush=True)
    seen = len(marks)
    if time.time() - beat >= 600:
        beat = time.time()
        print(time.strftime('# alive %H:%M:%S', time.gmtime(beat)), flush=True)
