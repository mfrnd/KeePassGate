"""ADDED (auto compaction): the parts of earlier configurations that `run.ps1 -Auto` runs again with the line
off, held to their records, and the vectors of the compaction at the plugin's own write held to the files as
they stand. Written for measured-auto-compaction as compare_drop.py and compare_seal_ledger.py were.

  uv run --no-project python -I -X utf8 compare_auto.py earlier OUT
  uv run --no-project python -I -X utf8 compare_auto.py print VECTORS
  uv run --no-project python -I -X utf8 compare_auto.py vectors VECTORS [COMMIT]

`earlier` holds each part named earlier- in OUT to its record line for line with compare.py's masks; the
design's record but its last line, the time.

`print` writes into VECTORS the files `vectors.py --auto` prints: `--records` and `--meanings` as
StoreRecordVectors.json and StoreMeaningVectors.json, and `--writes --split` as one file per family.

`vectors` holds every file of VECTORS to the file of the same name as the branch's records hold it
(`recorded-compaction\\vectors\\` for the records and the meanings, `recorded-seal-ledger\\vectors\\` for the
families the seal's ledger printed again, `recorded-families\\vectors\\` for the others) and as the product
holds it in `tests\\Shared` at COMMIT (`b976899a` unless named), byte for byte but the line ends; a file of
VECTORS that neither holds is added, and is shown with its sequences, their names, its `about` against the
shared text every family's `about` opens with, and its size. Every file held today has to be the same bytes.
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BRANCH = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
sys.path.insert(0, HERE)

EARLIER = {
    'earlier-design-full': os.path.join('..', '..', 'model', 'recorded', 'results-full.txt'),
    'earlier-compact-two': os.path.join('recorded-compaction', 'compact-two.txt'),
    'earlier-compact-three': os.path.join('recorded-compaction', 'compact-three.txt'),
    'earlier-compact-long': os.path.join('recorded-compaction', 'compact-long.txt'),
    'earlier-compact-seeded': os.path.join('recorded-compaction', 'compact-seeded.txt'),
    'earlier-bridge': os.path.join('recorded-compaction', 'bridge.txt'),
    'earlier-warning': os.path.join('recorded-compaction', 'warning.txt'),
    'earlier-hand': os.path.join('recorded-compaction', 'hand.txt'),
    'earlier-cells': os.path.join('recorded-compaction', 'cells.txt'),
    'earlier-ceiling': os.path.join('recorded-compaction', 'ceiling.txt'),
    'earlier-store-scenarios': os.path.join('recorded', 'store-scenarios.txt'),
    'earlier-store-section6': os.path.join('recorded', 'store-section6.txt'),
    'earlier-answers-hand': os.path.join('recorded-answers', 'model-hand.txt'),
    'earlier-seal-hand': os.path.join('recorded-seal', 'hand.txt'),
    'earlier-seal-bridge': os.path.join('recorded-seal', 'bridge.txt'),
    'earlier-starts-hand': os.path.join('recorded-starts', 'model-hand.txt'),
    'earlier-starts-bridge-hand': os.path.join('recorded-starts', 'bridge-hand.txt'),
    'earlier-restates-hand': os.path.join('recorded-restates', 'hand.txt'),
    'earlier-drop-product': os.path.join('recorded-drop', 'product.txt'),
    'earlier-drop-d3': os.path.join('recorded-drop', 'd3.txt'),
    'earlier-drop-d3-shrunk': os.path.join('recorded-drop', 'd3-shrunk.txt'),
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


def vectors_py(*args):
    made = subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py')] + list(args),
                          capture_output=True, check=True)
    return made.stdout


def lf(b):
    return b.replace(b'\r\n', b'\n')


def print_vectors(target):
    os.makedirs(target, exist_ok=True)
    for mode, name in (('records', 'StoreRecordVectors.json'), ('meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(target, name), 'wb') as f:
            f.write(vectors_py('--auto', '--' + mode))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py'), '--auto', '--writes',
                    '--split', target], check=True)
    print('printed: %s' % ', '.join(sorted(n for n in os.listdir(target) if n.endswith('.json'))))


def recorded(name):
    for d in ('recorded-seal-ledger', 'recorded-families', 'recorded-compaction'):
        p = os.path.join(HERE, d, 'vectors', name)
        if os.path.exists(p):
            with open(p, 'rb') as f:
                return d, lf(f.read())
    return None, None


def product(name, commit):
    made = subprocess.run(['git', '-C', BRANCH, 'show', '%s:tests/Shared/%s' % (commit, name)], capture_output=True)
    return lf(made.stdout) if made.returncode == 0 else None


def vectors(target, commit):
    held = added = 0
    shared = None
    for name in sorted(n for n in os.listdir(target) if n.endswith('.json')):
        with open(os.path.join(target, name), 'rb') as f:
            mine = lf(f.read())
        where, rec = recorded(name)
        prod = product(name, commit)
        if rec is None and prod is None:
            added += 1
            d = json.loads(mine)
            seqs = d.get('sequences', {})
            print('%s: added, %d sequences, %s bytes' % (name, len(seqs), '{:,}'.format(len(mine))))
            for s in sorted(seqs):
                print('   %s' % s)
            continue
        held += 1
        a = 'the same bytes as %s\\vectors but the line ends' % where if rec == mine else (
            'DIFFERS from %s\\vectors' % where if rec is not None else 'not in the records')
        b = 'the same bytes as tests\\Shared at %s but the line ends' % commit if prod == mine else (
            'DIFFERS from tests\\Shared at %s' % commit if prod is not None else 'not in tests\\Shared at %s' % commit)
        print('%s: %s; %s' % (name, a, b))
        if name.startswith('StoreWrite') and shared is None and prod is not None:
            shared = json.loads(mine)['about']
    acts = os.path.join(target, 'StoreWriteActsVectors.json')
    if os.path.exists(acts):
        with open(acts, 'rb') as f:
            shared = json.loads(f.read())['about']
    auto = os.path.join(target, 'StoreWriteAutoVectors.json')
    if os.path.exists(auto) and shared is not None:
        with open(auto, 'rb') as f:
            about = json.loads(f.read())['about']
        print('StoreWriteAutoVectors.json: its about opens with the shared text of the families: %s; adds %s characters'
              % ('yes' if about.startswith(shared) else 'NO', '{:,}'.format(len(about) - len(shared))))
    print('files held today: %d; added: %d' % (held, added))


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'earlier':
        earlier(sys.argv[2])
    elif sys.argv[1] == 'print':
        print_vectors(sys.argv[2])
    elif sys.argv[1] == 'vectors':
        vectors(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else 'b976899a')
    else:
        raise SystemExit('unknown ' + sys.argv[1])


if __name__ == '__main__':
    main()
