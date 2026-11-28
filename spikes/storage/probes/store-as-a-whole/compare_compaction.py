"""ADDED (compaction): the vectors of the ledger held to the files as they stand on the branch. Written for
measured-compaction as compare_starts.py was for a store started again.

  uv run --no-project python -I -X utf8 compare_compaction.py print VECTORS
  uv run --no-project python -I -X utf8 compare_compaction.py vectors VECTORS STANDING

`print` writes the three files of `vectors.py --compaction` into VECTORS, and holds what `vectors.py
--restates` prints to `recorded-restates\\vectors\\` byte for byte but the line ends, so that the switches
added for the ledger leave every earlier vector as it was. `vectors` is compare_answers.py's: it compares
the files in VECTORS with those in STANDING (the files as they stand: `recorded-restates\\vectors\\`, or the
product's `tests\\Shared`), every member added, changed or removed, the `about` texts, and every line of the
files.
"""
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compare_answers as CA  # noqa: E402


def print_vectors(target):
    os.makedirs(target, exist_ok=True)
    held = os.path.join(HERE, 'recorded-restates', 'vectors')
    for mode, name, _ in CA.FILES:
        with open(os.path.join(held, name), 'rb') as f:
            standing = CA.lf(f.read())
        print('%s with --restates: %s' % (name, 'the same bytes as recorded-restates\\vectors but the line ends'
                                          if CA.lf(CA.vectors_py('--restates', '--' + mode)) == standing else 'DIFFERS'))
        made = subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py'), '--compaction',
                               '--' + mode], capture_output=True, check=True)
        with open(os.path.join(target, name), 'wb') as f:
            f.write(made.stdout)


# Each part of an earlier configuration run again with the ledger's switches off, and its record.
EARLIER = {
    'earlier-design-full': os.path.join('..', '..', 'model', 'recorded', 'results-full.txt'),
    'earlier-store-scenarios': os.path.join('recorded', 'store-scenarios.txt'),
    'earlier-store-section6': os.path.join('recorded', 'store-section6.txt'),
    'earlier-answers-hand': os.path.join('recorded-answers', 'model-hand.txt'),
    'earlier-seal-hand': os.path.join('recorded-seal', 'hand.txt'),
    'earlier-seal-bridge': os.path.join('recorded-seal', 'bridge.txt'),
    'earlier-seal-cells': os.path.join('recorded-seal', 'cells.txt'),
    'earlier-starts-hand': os.path.join('recorded-starts', 'model-hand.txt'),
    'earlier-starts-bridge-hand': os.path.join('recorded-starts', 'bridge-hand.txt'),
    'earlier-starts-cells': os.path.join('recorded-starts', 'cells.txt'),
    'earlier-restates-hand': os.path.join('recorded-restates', 'hand.txt'),
}


def earlier(out):
    """Every part of an earlier configuration run again, held to its record line for line with
    compare.py's masks; the design's record but its last line, the time."""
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
    elif sys.argv[1] == 'print':
        print_vectors(sys.argv[2])
    elif sys.argv[1] == 'vectors':
        CA.vectors(sys.argv[2], sys.argv[3])
    else:
        raise SystemExit('unknown ' + sys.argv[1])


if __name__ == '__main__':
    main()
