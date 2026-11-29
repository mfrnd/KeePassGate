"""ADDED (drop): the parts of earlier configurations that `run.ps1 -Drop` runs again with the drop's switches
off, held to their records. Written for measured-drop as compare_compaction.py was for the ledger.

  uv run --no-project python -I -X utf8 compare_drop.py earlier OUT

Each part named earlier- in OUT is held to its record line for line with compare.py's masks; the design's
record but its last line, the time.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

EARLIER = {
    'earlier-design-full': os.path.join('..', '..', 'model', 'recorded', 'results-full.txt'),
    'earlier-compact-two': os.path.join('recorded-compaction', 'compact-two.txt'),
    'earlier-compact-three': os.path.join('recorded-compaction', 'compact-three.txt'),
    'earlier-compact-long': os.path.join('recorded-compaction', 'compact-long.txt'),
    'earlier-bridge': os.path.join('recorded-compaction', 'bridge.txt'),
    'earlier-warning': os.path.join('recorded-compaction', 'warning.txt'),
    'earlier-hand': os.path.join('recorded-compaction', 'hand.txt'),
    'earlier-store-scenarios': os.path.join('recorded', 'store-scenarios.txt'),
    'earlier-store-section6': os.path.join('recorded', 'store-section6.txt'),
    'earlier-answers-hand': os.path.join('recorded-answers', 'model-hand.txt'),
    'earlier-seal-hand': os.path.join('recorded-seal', 'hand.txt'),
    'earlier-seal-bridge': os.path.join('recorded-seal', 'bridge.txt'),
    'earlier-starts-hand': os.path.join('recorded-starts', 'model-hand.txt'),
    'earlier-starts-bridge-hand': os.path.join('recorded-starts', 'bridge-hand.txt'),
    'earlier-restates-hand': os.path.join('recorded-restates', 'hand.txt'),
}


def earlier(out):
    import compare as CO
    for name, rec in sorted(EARLIER.items()):
        a = os.path.join(out, name + '.txt')
        if not os.path.exists(a):
            print('%s: not run' % name)
            continue
        x, y = CO.lines(a), CO.lines(os.path.join(HERE, rec))
        if name == 'earlier-design-full':
            x, y = x[:-1], y[:-1]
        diffs = [k for k in range(max(len(x), len(y))) if k >= len(x) or k >= len(y) or x[k] != y[k]]
        print('%s against %s: %d lines, %s' % (name, rec.replace(os.sep, '\\'), len(y),
                                               'the same' if not diffs else '%d differ, first at line %d' % (
                                                   len(diffs), diffs[0] + 1)))


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'earlier':
        earlier(sys.argv[2])
    else:
        raise SystemExit('unknown ' + sys.argv[1])


if __name__ == '__main__':
    main()
