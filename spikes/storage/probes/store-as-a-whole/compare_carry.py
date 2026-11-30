"""ADDED (carry): the parts of earlier configurations that `run.ps1 -Carry` runs again with the carry's switches
off, held to their records, and the vectors of the carried statements held to the files as they stand. Written for
measured-carry as compare_auto.py was for the compaction at the plugin's own write.

  uv run --no-project python -I -X utf8 compare_carry.py earlier OUT
  uv run --no-project python -I -X utf8 compare_carry.py print VECTORS
  uv run --no-project python -I -X utf8 compare_carry.py vectors VECTORS [COMMIT]
  uv run --no-project python -I -X utf8 compare_carry.py print VECTORS --stays
  uv run --no-project python -I -X utf8 compare_carry.py stays VECTORS COMMIT

ADDED (carry stays): `print ... --stays` prints every file with `vectors.py --carry --stays`, the record of kind
withdrawn staying where it is; `stays` holds the family file so printed to the form the product builds and to
the product's print in `tests\\Shared` at COMMIT.

`earlier` holds each part named earlier- in OUT to its record line for line with compare.py's masks; the
design's record but its last line, the time.

`print` writes into VECTORS the files `vectors.py --carry` prints: `--records` and `--meanings` as
StoreRecordVectors.json and StoreMeaningVectors.json, `--writes --split` as one file per family, and `--carried`
as StoreCarryVectors.json, the family file of the carried statements.

`vectors` holds every file of VECTORS but StoreCarryVectors.json to the file of the same name as the branch's
records hold it (`recorded-compaction\\vectors\\`, `recorded-seal-ledger\\vectors\\`, `recorded-families\\vectors\\`
or `recorded-auto\\vectors\\`) and as the product holds it in `tests\\Shared` at COMMIT (`b976899a` unless named),
byte for byte but the line ends, and refuses a difference; then shows StoreCarryVectors.json, what it holds and
its size, and checks that its records, stores and sequences read as the measurement has them.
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
    'earlier-auto-hand-3': os.path.join('recorded-auto', 'hand-3.txt'),
    'earlier-auto-merge': os.path.join('recorded-auto', 'merge.txt'),
    'earlier-auto-bridge': os.path.join('recorded-auto', 'bridge.txt'),
    'earlier-auto-cells-3': os.path.join('recorded-auto', 'cells-3.txt'),
}
CARRIED = 'StoreCarryVectors.json'
# ADDED (carry stays): the compaction's ledger among the records, as each print names it
COMPACTION_MOVES = ('replaced, the ledger a compaction writes, naming the summary entry it replaces and both withdrawn '
                    'records, carrying their statements, the first with no from and the second with a from')
COMPACTION_STAYS = ('replaced, the ledger a compaction writes, naming the summary entry it replaces and carrying the '
                    'statements of both withdrawn records, which stay where they are, the first with no from and the '
                    'second with a from')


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


def print_vectors(target, staying=False):
    """ADDED (carry stays): `staying`, every file printed with `--stays` beside `--carry`."""
    os.makedirs(target, exist_ok=True)
    carry = ['--carry'] + (['--stays'] if staying else [])
    for mode, name in (('records', 'StoreRecordVectors.json'), ('meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(target, name), 'wb') as f:
            f.write(vectors_py(*(carry + ['--' + mode])))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py')] + carry + ['--writes',
                    '--split', target], check=True)
    with open(os.path.join(target, CARRIED), 'wb') as f:
        f.write(vectors_py(*(carry + ['--carried'])))
    print('printed: %s' % ', '.join(sorted(n for n in os.listdir(target) if n.endswith('.json'))))


def recorded(name):
    for d in ('recorded-auto', 'recorded-seal-ledger', 'recorded-families', 'recorded-compaction'):
        p = os.path.join(HERE, d, 'vectors', name)
        if os.path.exists(p):
            with open(p, 'rb') as f:
                return d, lf(f.read())
    return None, None


def product(name, commit):
    made = subprocess.run(['git', '-C', BRANCH, 'show', '%s:tests/Shared/%s' % (commit, name)], capture_output=True)
    return lf(made.stdout) if made.returncode == 0 else None


def check_carried(d):
    """What the family file holds, and whether it reads as measured: every ledger's KPG.W strings in their form,
    every store's answer and every sequence's last answers."""
    import re
    bad = []
    for name, r in sorted(d['records'].items()):
        ws = sorted(k for k in r['strings'] if k.startswith('KPG.W.'))
        if ws != ['KPG.W.%04d' % (k + 1) for k in range(len(ws))]:
            bad.append('%s: KPG.W numbered with a gap' % name)
        ids = []
        for k in ws:
            text = r['strings'][k]
            if len(text) > 262144:
                bad.append('%s: %s past 262,144 characters' % (name, k))
            for i, val in json.loads(text).items():
                if not re.fullmatch('[0-9a-f]{32}', i) or len(val) not in (2, 3):
                    bad.append('%s: %s holds %s' % (name, k, i))
                ids.append(i)
        if ids != sorted(ids) or len(ids) != len(r['statements']):
            bad.append('%s: the statements not ascending, or not all carried' % name)
    print('   records: %d ledgers, %s' % (len(d['records']), ', '.join(
        '%s with %d statements in %d KPG.W strings' % (n.split(',')[0], len(r['statements']),
                                                      len([k for k in r['strings'] if k.startswith('KPG.W.')]))
        for n, r in sorted(d['records'].items()))))
    want = {
        'carried: a statement a ledger alone carries': ('ok', 1, 0),
        'carried: the record and a ledger carrying': ('ok', 1, 0),
        'carried: an item of a stale summary entry': ('ok', 1, 0),
        'carried: two ledgers in force': ('ok', 1, 0),
        'carried: the ledger lost with no deletion record': ('ok', 0, 1),
        'carried: a record no item and no ledger restates': ('incomplete', 0, 0),
        'carried: a ledger whose KPG.W string does not read': ('incomplete', 0, 1),
    }
    for name, m in sorted(d['meanings'].items()):
        key = next((k for k in want if name.startswith(k)), None)
        got = (m['status'], len(m['adm']), m['chain']['told'])
        print('   %s: %s, admitted %d, deletion records naming nothing %d' % (name, got[0], got[1], got[2]))
        if key is None or got != want[key]:
            bad.append('%s: %r' % (name, got))
    for name, s in sorted(d['sequences'].items()):
        last = s['steps'][-1]
        print('   %s: %d steps, the last %s: %s, admitted %s' % (
            name.split(':')[0], len(s['steps']), last['command'], last['answer']['status'],
            ', '.join(sorted(last['answer']['adm'])) or 'nobody'))
    print('   checks failing: %d%s' % (len(bad), ''.join('\n      ' + b for b in bad)))


def vectors(target, commit):
    held = differ = 0
    for name in sorted(n for n in os.listdir(target) if n.endswith('.json')):
        if name == CARRIED:
            continue
        with open(os.path.join(target, name), 'rb') as f:
            mine = lf(f.read())
        where, rec = recorded(name)
        prod = product(name, commit)
        held += 1
        a = 'the same bytes as %s\\vectors but the line ends' % where if rec == mine else (
            'DIFFERS from %s\\vectors' % where if rec is not None else 'not in the records')
        b = 'the same bytes as tests\\Shared at %s but the line ends' % commit if prod == mine else (
            'DIFFERS from tests\\Shared at %s' % commit if prod is not None else 'not in tests\\Shared at %s' % commit)
        differ += ('DIFFERS' in a) + ('DIFFERS' in b) + (rec is None and prod is None)
        print('%s: %s; %s' % (name, a, b))
    p = os.path.join(target, CARRIED)
    if os.path.exists(p):
        with open(p, 'rb') as f:
            mine = lf(f.read())
        d = json.loads(mine)
        print('%s: added, %d records, %d stores, %d sequences, %s bytes' % (
            CARRIED, len(d['records']), len(d['meanings']), len(d['sequences']), '{:,}'.format(len(mine))))
        check_carried(d)
    print('files held today: %d, of them differing from a file as it stands: %d; added: %d' % (
        held, differ, 1 if os.path.exists(p) else 0))


def stays(target, commit):
    """ADDED (carry stays): the family file printed with the record staying, held to the form the product
    builds: beside the print with the record moving as `recorded-carry\\vectors\\` holds it, the records and the
    stores the same member for member and the sequences the same steps; at every step of every sequence no
    ledger names a record of kind withdrawn, no deletion record of such a record that the copy held is written
    by a step that is not a deletion by hand or a merge, and no Compact store, compaction beside acts or Seal
    again takes one away; then the file beside the product's print in tests\\Shared at COMMIT."""
    with open(os.path.join(target, CARRIED), 'rb') as f:
        mine = lf(f.read())
    with open(os.path.join(HERE, 'recorded-carry', 'vectors', CARRIED), 'rb') as f:
        moves = json.loads(lf(f.read()))
    d = json.loads(mine)
    bad = []
    for part in ('key', 'meanings'):
        if moves[part] != d[part]:
            bad.append('%s differ from the print with the record moving' % part)
    # the compaction's ledger: answer 11's names the withdrawn records it deletes, the record staying names none
    # of them and carries the same statements; every other record the same
    rm, rs = dict(moves['records']), dict(d['records'])
    ledger_m, ledger_s = rm.pop(COMPACTION_MOVES, None), rs.pop(COMPACTION_STAYS, None)
    if rm != rs:
        bad.append('records other than the compaction\'s ledger differ from the print with the record moving')
    if ledger_m is None or ledger_s is None:
        bad.append('the compaction\'s ledger is not in both prints')
    elif not (set(ledger_s['names']) < set(ledger_m['names']) and ledger_s['statements'] == ledger_m['statements']
              and set(ledger_m['names']) - set(ledger_s['names']) == set(s[0] for s in ledger_s['statements'])):
        bad.append('the compaction\'s ledger with the record staying is not answer 11\'s less the records it names')
    naming = []     # stores whose ledger names a record whose statement it carries: answer 11's form, read
    for name, m in sorted(d['meanings'].items()):
        for e in m['entries'].values():
            s = e['strings']
            if s.get('KPG.Kind') != 'replaced':
                continue
            named = set(x for n, v in s.items() if n.startswith('KPG.S.') for x in v.split(' '))
            carried = set()
            for n, v in s.items():
                if n.startswith('KPG.W.'):
                    try:
                        carried |= set(json.loads(v))
                    except ValueError:
                        pass
            if named & carried:
                naming.append(name)
                break
    if sorted(moves['sequences']) != sorted(d['sequences']):
        bad.append('the sequences are not those of the print with the record moving')
    differing = 0
    seals = ('Compact store', 'Seal again')
    merges = ('Overwrite if newer', 'Merge by KeePassXC', 'Create new IDs')
    for name in sorted(d['sequences']):
        b = d['sequences'][name]
        a = moves['sequences'].get(name)
        if a is not None and [(s['command'], s['copy'], s['act']) for s in a['steps']] != \
                [(s['command'], s['copy'], s['act']) for s in b['steps']]:
            bad.append('%s: steps differ from the print with the record moving' % name)
        differing += a is not None and a != b
        withdrawn = set()
        for st in [b['start']] + b['steps']:
            withdrawn |= set(it['id'] for it in st['present'] if it['kind'] == 'withdrawn')
        start = set(it['id'] for it in b['start']['present'] if it['kind'] == 'withdrawn')
        held = {0: set(start), 1: set(start)}
        for k, st in enumerate(b['steps']):
            where = '%s, step %d (%s)' % (name.split(':')[0], k + 1, st['command'])
            present = set(it['id'] for it in st['present'] if it['kind'] == 'withdrawn')
            for e in st['file']['entries'].values():
                if e['strings'].get('KPG.Kind') != 'replaced':
                    continue
                named = set()
                for n, v in e['strings'].items():
                    if n.startswith('KPG.S.'):
                        named |= set(v.split(' '))
                if named & withdrawn:
                    bad.append('%s: a ledger names a record of kind withdrawn' % where)
            gone = held[st['copy']] - present
            if (st['command'] in seals or st['command'].startswith('Compact store with')) and gone:
                bad.append('%s: %d records of kind withdrawn taken away' % (where, len(gone)))
            if st['command'] != 'Delete by hand' and not st['command'].startswith('Synchronize') and \
                    st['command'] not in merges:
                told = set(x['id'] for x in st['deletions'] if x['kind'] == 'withdrawn')
                if told & gone:
                    bad.append('%s: a deletion record of a record of kind withdrawn the copy held' % where)
            held[st['copy']] = present
    print('%s with the record staying: %d records, %d stores, %d sequences, %s bytes; beside the print with the'
          ' record moving (recorded-carry\\vectors): records but the compaction\'s ledger, stores and steps %s, %d'
          ' sequences differing in what'
          ' they write' % (CARRIED, len(d['records']), len(d['meanings']), len(d['sequences']),
                           '{:,}'.format(len(mine)), 'the same' if not bad else 'see below', differing))
    print('   the compaction\'s ledger (records): %s' % (
        'answer 11\'s less the %d withdrawn records it names, the same statements carried' % (
            len(set(ledger_m['names']) - set(ledger_s['names']))) if ledger_m is not None and ledger_s is not None
        else 'MISSING'))
    print('   ledgers naming a record of kind withdrawn, compactions or seals taking one away, deletion records of'
          ' one written by a write of the plugin\'s own: %d%s' % (len(bad), ''.join('\n      ' + x for x in bad)))
    print('   stores of the family carried: whose ledger names a record whose statement it carries, a form no'
          ' compaction writes with the record staying, held as read.py reads it: %d%s' % (
              len(naming), ''.join('\n      ' + x for x in naming)))
    prod = product(CARRIED, commit)
    if prod is None:
        print('   not in tests\\Shared at %s' % commit)
    elif prod == mine:
        print('   the same bytes as tests\\Shared at %s but the line ends' % commit)
    else:
        p = json.loads(prod)
        parts = [x for x in sorted(set(p) | set(d)) if p.get(x) != d.get(x)]
        seqs = sorted(n for n in set(p.get('sequences', {})) | set(d['sequences'])
                      if p.get('sequences', {}).get(n) != d['sequences'].get(n))
        seqs = ['records: %s %s' % ('only here' if n not in p.get('records', {}) else 'only there' if n not in
                                    d['records'] else 'differs', n)
                for n in sorted(set(p.get('records', {})) | set(d['records']))
                if p.get('records', {}).get(n) != d['records'].get(n)] + seqs
        print('   DIFFERS from tests\\Shared at %s: %s%s' % (commit, ', '.join(parts),
                                                           ''.join('\n      ' + n for n in seqs)))


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'earlier':
        earlier(sys.argv[2])
    elif sys.argv[1] == 'print':
        print_vectors(sys.argv[2], sys.argv[3:] == ['--stays'])
    elif sys.argv[1] == 'stays':
        stays(sys.argv[2], sys.argv[3])
    elif sys.argv[1] == 'vectors':
        vectors(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else 'b976899a')
    else:
        raise SystemExit('unknown ' + sys.argv[1])


if __name__ == '__main__':
    main()
