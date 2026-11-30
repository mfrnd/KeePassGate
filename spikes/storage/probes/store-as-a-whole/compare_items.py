"""ADDED (items trigger): the parts of earlier configurations that `run.ps1 -Items` runs again with the items
trigger off and AUTO_ITEMS unset, held to their records line for line with compare.py's masks. Written for the
section "The record staying" of RUN.md as compare_carry.py was for measured-carry.

  uv run --no-project python -I -X utf8 compare_items.py earlier OUT
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

EARLIER = {
    'earlier-auto-hand-3': os.path.join('recorded-auto', 'hand-3.txt'),
    'earlier-auto-hand-6': os.path.join('recorded-auto', 'hand-6.txt'),
    'earlier-auto-merge': os.path.join('recorded-auto', 'merge.txt'),
    'earlier-auto-compact-two': os.path.join('recorded-auto', 'compact-two.txt'),
    'earlier-auto-bridge': os.path.join('recorded-auto', 'bridge.txt'),
    'earlier-carry-d3s': os.path.join('recorded-carry', 'd3s.txt'),
    'earlier-carry-d3': os.path.join('recorded-carry', 'd3.txt'),
    'earlier-carry-hand': os.path.join('recorded-carry', 'hand.txt'),
    'earlier-carry-clock': os.path.join('recorded-carry', 'clock.txt'),
    'earlier-carry-chain-two-stays': os.path.join('recorded-carry', 'chain-two-stays.txt'),
}


def earlier(out):
    import compare as CO
    for name, rec in sorted(EARLIER.items()):
        a = os.path.join(out, name + '.txt')
        if not os.path.exists(a):
            print('%s: not run' % name)
            continue
        x, y = CO.lines(a), CO.lines(os.path.join(HERE, rec))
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
