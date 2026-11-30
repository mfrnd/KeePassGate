"""ADDED (trimmed lists): the parts of earlier configurations that `run.ps1 -Trim` runs again with TRIM unset, held to
their records, and the vectors of the trimmed lists held to the files as they stand. Written for measured-trimmed-lists
as compare_carry.py was for the carried statements.

  uv run --no-project python -I -X utf8 compare_trim.py earlier OUT
  uv run --no-project python -I -X utf8 compare_trim.py print VECTORS
  uv run --no-project python -I -X utf8 compare_trim.py vectors VECTORS [COMMIT]

`earlier` holds each part named earlier- in OUT to its record line for line with compare.py's masks.

`print` writes into VECTORS the files `vectors.py --trim` prints: `--records` and `--meanings` as StoreRecordVectors.json
and StoreMeaningVectors.json, `--writes --split` as one file per family, `--carried` as StoreCarryVectors.json and
`--trimmed` as StoreTrimVectors.json, the family file of the trimmed lists.

`vectors` holds every file of VECTORS but StoreTrimVectors.json to the file of the same name as the branch's records
hold it (`recorded-carry-stays\\vectors\\` for StoreCarryVectors.json, else as compare_carry.py finds it) and as the
product holds it in `tests\\Shared` at COMMIT (`20429a1d` unless named), byte for byte but the line ends, and refuses a
difference; then shows StoreTrimVectors.json, what it holds and its size, and checks that its sequences read as the
measurement has them.
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compare_carry as CC  # noqa: E402

EARLIER = {
    'earlier-lost-hand': os.path.join('recorded-lost', 'hand.txt'),
    'earlier-compaction-hand': os.path.join('recorded-compaction', 'hand.txt'),
    'earlier-auto-hand-3': os.path.join('recorded-items', 'earlier-auto-hand-3.txt'),
    'earlier-carry-hand': os.path.join('recorded-items', 'earlier-carry-hand.txt'),
    'earlier-carry-d3': os.path.join('recorded-items', 'earlier-carry-d3.txt'),
    'earlier-auto-bridge': os.path.join('recorded-items', 'earlier-auto-bridge.txt'),
}
TRIMMED = 'StoreTrimVectors.json'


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


def print_vectors(target):
    os.makedirs(target, exist_ok=True)
    for mode, name in (('records', 'StoreRecordVectors.json'), ('meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(target, name), 'wb') as f:
            f.write(CC.vectors_py('--trim', '--' + mode))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py'), '--trim', '--writes',
                    '--split', target], check=True)
    with open(os.path.join(target, CC.CARRIED), 'wb') as f:
        f.write(CC.vectors_py('--trim', '--carried'))
    with open(os.path.join(target, TRIMMED), 'wb') as f:
        f.write(CC.vectors_py('--trim', '--trimmed'))
    print('printed: %s' % ', '.join(sorted(n for n in os.listdir(target) if n.endswith('.json'))))


def recorded(name):
    if name == CC.CARRIED:
        p = os.path.join(HERE, 'recorded-carry-stays', 'vectors', name)
        with open(p, 'rb') as f:
            return 'recorded-carry-stays', CC.lf(f.read())
    return CC.recorded(name)


def check_trimmed(d):
    """What the family file holds, and whether its sequences read as measured: after the first compaction no version
    in force names more than a few identifiers, every step that follows a lost ledger and a seal over it is whole."""
    bad = []
    for name, s in sorted(d['sequences'].items()):
        steps = s['steps']
        label = name.split(':')[0]
        at = next((k for k, x in enumerate(steps) if x['command'] == 'Compact store' and x['played']), None)
        longest_before = max([x.get('ledgerRead', {}).get('versionAfter', 0) for x in steps[:at]] + [0]) if at else 0
        longest_after = max([x.get('ledgerRead', {}).get('versionAfter', 0)
                             for x in steps[at + 2:] if x['copy'] == 0] + [0]) if at is not None else None
        taken = max([x.get('losses', {}).get('ledger', {}).get('versionsTakenAsOwn', 0) for x in steps] + [0])
        refusing = max([x.get('losses', {}).get('ledger', {}).get('objectsRefusing', 0) for x in steps] + [0])
        last = steps[-1]['answer']
        print('   %s: %d steps; the longest after before the compaction %d, in copy 0 after the write that follows it'
              ' %s; deletion records of versions the seal takes as the plugin\'s own %d, objects refusing with the'
              ' ledger lost %d; the last step %s' % (label, len(steps), longest_before, longest_after, taken, refusing,
                                                    last['status']))
        if at is None:
            bad.append('%s: no compaction applied' % label)
        elif longest_after is not None and longest_after > 2:
            bad.append('%s: a version names %d after the compaction' % (label, longest_after))
        if label == 'L2' and (taken == 0 or refusing == 0):
            bad.append('L2: the seal takes no deletion record of a version')
        if label in ('L2s',) and taken:
            bad.append('L2s: the seal takes deletion records with no ledger told lost')
    print('   checks failing: %d%s' % (len(bad), ''.join('\n      ' + b for b in bad)))


def vectors(target, commit):
    held = differ = 0
    for name in sorted(n for n in os.listdir(target) if n.endswith('.json')):
        if name == TRIMMED:
            continue
        with open(os.path.join(target, name), 'rb') as f:
            mine = CC.lf(f.read())
        where, rec = recorded(name)
        prod = CC.product(name, commit)
        held += 1
        a = 'the same bytes as %s\\vectors but the line ends' % where if rec == mine else (
            'DIFFERS from %s\\vectors' % where if rec is not None else 'not in the records')
        b = 'the same bytes as tests\\Shared at %s but the line ends' % commit if prod == mine else (
            'DIFFERS from tests\\Shared at %s' % commit if prod is not None else 'not in tests\\Shared at %s' % commit)
        differ += ('DIFFERS' in a) + ('DIFFERS' in b) + (rec is None and prod is None)
        print('%s: %s; %s' % (name, a, b))
    p = os.path.join(target, TRIMMED)
    if os.path.exists(p):
        with open(p, 'rb') as f:
            mine = CC.lf(f.read())
        d = json.loads(mine)
        print('%s: added, %d sequences, %s bytes' % (TRIMMED, len(d['sequences']), '{:,}'.format(len(mine))))
        check_trimmed(d)
    print('files held today: %d, of them differing from a file as it stands: %d; added: %d' % (
        held, differ, 1 if os.path.exists(p) else 0))


def main():
    sys.stdout.reconfigure(newline='\n')
    part = sys.argv[1]
    if part == 'earlier':
        earlier(sys.argv[2])
    elif part == 'print':
        print_vectors(sys.argv[2])
    elif part == 'vectors':
        vectors(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else '20429a1d')
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
