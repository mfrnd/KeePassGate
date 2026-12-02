"""ADDED (kept store): the vectors of the choice of a store among several, printed and held to what the product reads.

Run:
  uv run --no-project python -I -X utf8 compare_keeps.py earlier OUT
  uv run --no-project python -I -X utf8 compare_keeps.py print VECTORS
  uv run --no-project python -I -X utf8 compare_keeps.py vectors VECTORS [COMMIT [EARLIER]]

`earlier` holds each part named earlier- in OUT to the record it repeats, run with crdt_model.KEEPS off.

`print` writes into VECTORS every file `vectors.py --keeps` prints: StoreRecordVectors.json and StoreMeaningVectors.json,
and one file for each family of the writes, StoreWriteKeepsVectors.json among them.

`vectors` holds them to tests\\Shared at COMMIT (`d8df076f`, origin/master as this was measured, unless named):
  - StoreWriteKeepsVectors.json, new: its sequences, each step's keys read, and the sequences that end split;
  - StoreRecordVectors.json and StoreMeaningVectors.json: every member the product reads at COMMIT, record by record and
    store by store, the same in the print, the `about` the same text with text added after it; what is added, named;
  - every other file: the same bytes as tests\\Shared at COMMIT but the line ends, or, where COMMIT holds the file in
    the form every vector takes with the lists trimmed (StoreWriteSealVectors.json since 3c9c1c12), the same bytes as
    tests\\Shared at EARLIER (`20429a1d` unless named), the form `vectors.py --trim --refuse` prints.

ADDED (kept store, stop), for `run.ps1 -KeepStops`:
  uv run --no-project python -I -X utf8 compare_keeps.py earlier-stop OUT
  uv run --no-project python -I -X utf8 compare_keeps.py print-stop VECTORS
  uv run --no-project python -I -X utf8 compare_keeps.py first VECTORS

`earlier-stop` holds each part named earlier-keeps- in OUT to recorded-keeps, run with crdt_model.KEEP_STOPS off;
`print-stop` prints as `print` with `vectors.py --keep-stops`; `first` holds the families kept, and kept: and the
family file of the keeps to recorded-keeps\\vectors, the keep as first measured: added, gone, changed, the same.

ADDED (retirement under its own key), for `run.ps1 -Keeps` and `-KeepStops`:
  uv run --no-project python -I -X utf8 compare_keeps.py changed VECTORS COMMIT RECORD

`changed` holds the families kept, and kept: and the family file of the keeps to RECORD\\vectors as the branch held
it at COMMIT (370da4f4, before a retirement counted under its own key alone): every member added, gone or changed,
each path at which a changed member differs, and every member of another name the same.
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
KEEPS = 'StoreWriteKeepsVectors.json'
GROWN = ('StoreRecordVectors.json', 'StoreMeaningVectors.json')


EARLIER = {
    'earlier-starts-cells': ('recorded-starts', 'cells.txt'),
    'earlier-starts-model-hand': ('recorded-starts', 'model-hand.txt'),
    'earlier-starts-laws': ('recorded-starts', 'laws.txt'),
    'earlier-starts-bridge-hand': ('recorded-starts', 'bridge-hand.txt'),
    'earlier-compaction-hand': ('recorded-trim', 'earlier-compaction-hand.txt'),
    'earlier-auto-hand-3': ('recorded-trim', 'earlier-auto-hand-3.txt'),
}


# ADDED (kept store, stop): the parts of -KeepStops run with KEEP_STOPS off, each held to the first run's record
EARLIER_STOP = {'earlier-keeps-' + p: ('recorded-keeps', p + '.txt') for p in (
    'cells', 'search-2', 'room', 'dialog', 'together', 'bridge-hand', 'model-hand', 'laws')}


def earlier(out, parts=None):
    """Each part named earlier- in OUT (out\\keeps) held to the record it repeats with KEEPS off, line for line with
    the masks of compare.py. ADDED (kept store, stop): `parts`, EARLIER_STOP for out\\keeps-stop."""
    import compare as CO
    for name, (where, rec) in sorted((parts or EARLIER).items()):
        a, b = os.path.join(out, name + '.txt'), os.path.join(HERE, where, rec)
        if not os.path.exists(a):
            print('%s: not run' % name)
            continue
        x, y = CO.lines(a), CO.lines(b)
        diffs = [k for k in range(max(len(x), len(y))) if k >= len(x) or k >= len(y) or x[k] != y[k]]
        print('%s against %s\\%s: %d lines, %s' % (name, where, rec, len(y), 'the same' if not diffs else
                                                 '%d differ, first at line %d' % (len(diffs), diffs[0] + 1)))


def print_vectors(target, stops=False):
    """ADDED (kept store, stop): `stops`, every file printed with `--keep-stops` for `--keeps`."""
    import compare_carry as CC
    how = '--keep-stops' if stops else '--keeps'
    os.makedirs(target, exist_ok=True)
    for mode, name in (('records', 'StoreRecordVectors.json'), ('meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(target, name), 'wb') as f:
            f.write(CC.vectors_py(how, '--' + mode))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py'), how, '--writes',
                    '--split', target], check=True)
    print('printed: %s' % ', '.join(sorted(n for n in os.listdir(target) if n.endswith('.json'))))


def grown(mine, theirs, family):
    """Every member of `theirs` the same in `mine`, but `about`, which `mine` extends; returns (failures, added)."""
    bad, added = [], []
    for part in sorted(set(theirs) | set(mine)):
        if part not in mine:
            bad.append('%s missing' % part)
            continue
        if part not in theirs:
            added.append(part)
            continue
        a, b = mine[part], theirs[part]
        if not isinstance(b, dict):
            if a != b:
                bad.append('%s differs' % part)
            continue
        for k in sorted(set(a) | set(b)):
            if k == 'about':
                if not a[k].startswith(b[k]):
                    bad.append('%s.about does not begin with the text held' % part)
                continue
            if k == family:
                for name in sorted(set(a[k]) | set(b[k])):
                    if name not in a[k]:
                        bad.append('%s missing' % name)
                    elif name not in b[k]:
                        added.append(name)
                    elif a[k][name] != b[k][name]:
                        bad.append('%s differs' % name)
                continue
            if a.get(k) != b.get(k):
                bad.append('%s.%s differs' % (part, k))
    return bad, added


def check_keeps(d):
    """What the family file holds: its sequences, each with its keys read, and the last step's state of each."""
    bad = []
    for name, s in sorted(d['sequences'].items()):
        label = name.split(':')[0]
        steps = s['steps']
        keeps = [x for x in steps if x['command'] in ('Keep store', 'Keep store and act')]
        last = steps[-1]
        print('   %s: %d steps, keeps %d (%d played); the last step %s, standing %s, aside %s' % (
            label, len(steps), len(keeps), sum(1 for x in keeps if x['played']), last['answer']['status'],
            '+'.join(last['keysRead']['standing']) or '-', '+'.join(last['keysRead']['aside']) or '-'))
        if any('keysRead' not in x for x in steps):
            bad.append('%s: a step without keysRead' % label)
        for x in keeps:
            if x['played'] and len(x['keysRead']['standing']) != 1 and 'K13' not in label and 'K3e' not in label:
                bad.append('%s: a keep leaving %d keys standing' % (label, len(x['keysRead']['standing'])))
    return bad


def vectors(target, commit, earlier):
    import compare_carry as CC
    held = differ = 0
    bad = []
    for name in sorted(n for n in os.listdir(target) if n.endswith('.json')):
        with open(os.path.join(target, name), 'rb') as f:
            mine = CC.lf(f.read())
        prod = CC.product(name, commit)
        if name == KEEPS:
            d = json.loads(mine)
            print('%s: not in tests\\Shared at %s; %d sequences, %s bytes:' % (
                name, commit, len(d['sequences']), '{:,}'.format(len(mine))))
            bad += check_keeps(d)
            continue
        held += prod is not None
        if prod is None:
            print('%s: not in tests\\Shared at %s' % (name, commit))
            bad.append('%s: not held' % name)
            continue
        if name in GROWN:
            family = 'records' if name.startswith('StoreRecord') else 'meanings'
            fails, added = grown({family: json.loads(mine)}, {family: json.loads(prod)}, family)
            differ += bool(fails)
            print('%s: every member held at %s the same, the about extended: %s; added: %d%s' % (
                name, commit, 'yes' if not fails else 'NO (%s)' % '; '.join(fails[:5]), len(added),
                ''.join('\n   ' + x for x in added)))
            bad += fails
            continue
        if mine == prod:
            print('%s: the same bytes as tests\\Shared at %s but the line ends' % (name, commit))
            continue
        old = CC.product(name, earlier)
        if old == mine:
            print('%s: the same bytes as tests\\Shared at %s but the line ends; at %s held in the form with the lists '
                  'trimmed, which --keeps does not print' % (name, earlier, commit))
            continue
        differ += 1
        bad.append('%s differs' % name)
        print('%s: DIFFERS from tests\\Shared at %s and at %s' % (name, commit, earlier))
    print('files held today: %d, of them differing from a file as it stands: %d; checks failing: %d%s' % (
        held, differ, len(bad), ''.join('\n   ' + x for x in bad)))


def against_first(target):
    """ADDED (kept store, stop): the files printed with the stop against those of the keep as first measured,
    recorded-keeps\\vectors: the members of the families kept, and kept: and the sequences of the family file of the
    keeps, added, gone, changed and the same; every member of another name the same."""
    first = os.path.join(HERE, 'recorded-keeps', 'vectors')
    for name, family, prefix in (('StoreRecordVectors.json', 'records', 'kept,'),
                                 ('StoreMeaningVectors.json', 'meanings', 'kept:'),
                                 (KEEPS, 'sequences', 'keeps,')):
        with open(os.path.join(target, name), encoding='utf-8') as f:
            mine = json.load(f)
        with open(os.path.join(first, name), encoding='utf-8') as f:
            theirs = json.load(f)
        a = {k: v for k, v in mine[family].items() if k.startswith(prefix)}
        b = {k: v for k, v in theirs[family].items() if k.startswith(prefix)}
        others = sorted(k for k in set(mine[family]) | set(theirs[family]) if not k.startswith(prefix)
                        and mine[family].get(k) != theirs[family].get(k))
        print('%s: named %s, %d with the stop and %d as first measured; every member of another name %s' % (
            name, prefix, len(a), len(b), 'the same' if not others else 'NOT the same: %s' % ', '.join(others[:5])))
        for k in sorted(set(a) - set(b)):
            print('   added: %s' % k)
        for k in sorted(set(b) - set(a)):
            print('   gone: %s' % k)
        for k in sorted(set(a) & set(b)):
            print('   %s: %s' % ('the same' if a[k] == b[k] else 'changed', k))


def leaves(a, b, path=''):
    """ADDED (retirement under its own key): the paths at which two JSON values differ, a step's index and a
    client's or an entry's identifier written as they are."""
    if isinstance(a, dict) and isinstance(b, dict):
        out = []
        for k in sorted(set(a) | set(b)):
            if k not in a or k not in b:
                out.append('%s.%s %s' % (path, k, 'added' if k not in b else 'gone'))
            else:
                out += leaves(a[k], b[k], '%s.%s' % (path, k))
        return out
    if isinstance(a, list) and isinstance(b, list) and len(a) == len(b) and all(
            isinstance(x, (dict, list)) for x in a + b):
        out = []
        for k, (x, y) in enumerate(zip(a, b)):
            out += leaves(x, y, '%s[%d]' % (path, k))
        return out
    return [] if a == b else ['%s: %s, recorded %s' % (path, json.dumps(a, sort_keys=True)[:160],
                                                      json.dumps(b, sort_keys=True)[:160])]


def changed(target, commit, where):
    """ADDED (retirement under its own key): the members of the families kept, and kept: and the sequences of the family
    file of the keeps printed into TARGET, held to WHERE\\vectors as the branch held it at COMMIT: each member added,
    gone or changed, and for a changed member every path at which it differs; every member of another name held to
    be the same."""
    for name, family, prefix in (('StoreRecordVectors.json', 'records', 'kept,'),
                                 ('StoreMeaningVectors.json', 'meanings', 'kept:'),
                                 (KEEPS, 'sequences', 'keeps,')):
        with open(os.path.join(target, name), encoding='utf-8') as f:
            mine = json.load(f)
        rel = 'spikes/storage/probes/store-as-a-whole/%s/vectors/%s' % (where, name)
        made = subprocess.run(['git', '-C', HERE, 'show', '%s:%s' % (commit, rel)], capture_output=True, check=True)
        theirs = json.loads(made.stdout.decode('utf-8'))
        a = {k: v for k, v in mine[family].items() if k.startswith(prefix)}
        b = {k: v for k, v in theirs[family].items() if k.startswith(prefix)}
        others = sorted(k for k in set(mine[family]) | set(theirs[family]) if not k.startswith(prefix)
                        and mine[family].get(k) != theirs[family].get(k))
        rest = sorted(k for k in set(mine) | set(theirs) if k != family and mine.get(k) != theirs.get(k))
        diff = sorted(k for k in set(a) & set(b) if a[k] != b[k])
        print('%s against %s at %s: named %s, %d and %d; %d changed; every member of another name %s; every other '
              'part %s' % (name, where, commit, prefix, len(a), len(b), len(diff),
                           'the same' if not others else 'NOT the same: %s' % ', '.join(others[:5]),
                           'the same' if not rest else 'NOT the same: %s' % ', '.join(rest)))
        for k in sorted(set(a) - set(b)):
            print('   added: %s' % k)
        for k in sorted(set(b) - set(a)):
            print('   gone: %s' % k)
        for k in diff:
            print('   changed: %s' % k)
            for line in leaves(a[k], b[k]):
                print('      %s' % line)


def main():
    what, out = sys.argv[1], sys.argv[2]
    sys.stdout.reconfigure(newline='\n')
    if what == 'earlier':
        earlier(out)
    elif what == 'print':
        print_vectors(out)
    elif what == 'earlier-stop':    # ADDED (kept store, stop)
        earlier(out, EARLIER_STOP)
    elif what == 'print-stop':      # ADDED (kept store, stop)
        print_vectors(out, stops=True)
    elif what == 'first':           # ADDED (kept store, stop)
        against_first(out)
    elif what == 'changed':         # ADDED (retirement under its own key)
        changed(out, sys.argv[3], sys.argv[4])
    elif what == 'vectors':
        vectors(out, sys.argv[3] if len(sys.argv) > 3 else 'd8df076f', sys.argv[4] if len(sys.argv) > 4 else '20429a1d')
    else:
        raise SystemExit('unknown ' + what)


if __name__ == '__main__':
    main()
