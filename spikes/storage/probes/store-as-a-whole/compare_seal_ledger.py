"""ADDED (seal's ledger): the parts run with Seal again writing its ledger held to the records they were
run for before the ledger, and the families of the writes printed with the seal's ledger held to the files
as they stand.

  uv run --no-project python -I -X utf8 compare_seal_ledger.py against OUT
  uv run --no-project python -I -X utf8 compare_seal_ledger.py print VECTORS
  uv run --no-project python -I -X utf8 compare_seal_ledger.py families VECTORS STANDING

`against` holds each part of `run.ps1 -SealLedger` in OUT to the record of the configuration it belongs to,
line for line with compare.py's masks: `recorded-restates\\` for the parts of `-Restates`, `recorded-seal\\`
for a part named `seal-<part>`, `recorded-starts\\` for a part named `starts-<part>` that `-Restates` does not
hold. A line that differs only in the names of authorities is told apart, where one name stands for one
name across the whole part, both ways: the ledger is an element of the model, so that an authority made
after a seal takes a later number. Every other line that differs is printed.

`print` writes into VECTORS the files `vectors.py --seal-ledger --writes --split` writes, and holds what
the switches leave: `--seal-ledger --records` and `--meanings` the same bytes as
`recorded-compaction\\vectors\\`, and `--compaction --writes --split` the same bytes as
`recorded-families\\vectors\\`, but the line ends; the single file `--seal-ledger --writes` prints goes beside
VECTORS, as `StoreWriteVectors.json`, for compare_families.py.

`families` holds every file of VECTORS to the file of the same name in STANDING (`recorded-families\\
vectors\\`, or the product's `tests\\Shared`): each sequence the same bytes, changed, added or removed; a
sequence of the seal's family held as well to the sequence the compaction's family printed of it under
`compaction, the seal's ledger, `; whether each changed sequence holds Seal again, and the first step at
which it changes; the `about` texts, what each adds and takes away; and the size of each file.
"""
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compare as CO  # noqa: E402
import compare_families as CF  # noqa: E402

# The parts of run.ps1 -Restates, each held to recorded-restates\<part>.txt
RESTATES = ['exhaustive-seal-4', 'exhaustive-told-4', 'cells-all', 'cells-named', 'cells-ids', 'cells-hashes',
            'search-3', 'search-2', 'seal-two', 'seal-three', 'seal-long', 'bridge', 'bridge-hand', 'hand']
for form in ('named', 'ids', 'hashes'):
    RESTATES += ['edits-' + form, 'hand-' + form, 'damage-' + form, 'seal-bridge-' + form]
    if form != 'named':
        RESTATES += ['starts-%s-%s' % (p, form) for p in (
            'exhaustive-5', 'cells', 'random', 'room', 'dialog', 'exhaustive-4', 'exhaustive-4-noauth', 'search-3',
            'search-2', 'search-noauth-3', 'search-noauth-2', 'starts-long', 'starts-three', 'starts-hand',
            'starts-hand-noauth', 'starts-two', 'bridge-two', 'bridge-hand', 'model-hand', 'laws')]

AUTHORITY = re.compile(r'\ba(\d+)\b')


def record_of(name):
    if name in RESTATES:
        return os.path.join('recorded-restates', name + '.txt')
    if name.startswith('seal-'):
        return os.path.join('recorded-seal', name[len('seal-'):] + '.txt')
    if name.startswith('starts-'):
        return os.path.join('recorded-starts', name[len('starts-'):] + '.txt')
    return None


def against(out):
    names = sorted(n[:-4] for n in os.listdir(out) if n.endswith('.txt') and record_of(n[:-4])
                   and os.path.exists(os.path.join(HERE, record_of(n[:-4]))))
    same = renamed = 0
    for name in names:
        rec = record_of(name)
        x, y = CO.lines(os.path.join(out, name + '.txt')), CO.lines(os.path.join(HERE, rec))
        if len(x) != len(y):
            print('%s against %s: %d lines, %d here' % (name, rec, len(y), len(x)))
        pairs = [(k, a, b) for k, (a, b) in enumerate(zip(x, y)) if a != b]
        # a line that differs only in the authorities' names, one name for one name across the part
        ours, theirs, other = {}, {}, []
        for k, a, b in pairs:
            if AUTHORITY.sub('aN', a) != AUTHORITY.sub('aN', b):
                other.append((k, a, b))
                continue
            for p, q in zip(AUTHORITY.findall(a), AUTHORITY.findall(b)):
                if ours.setdefault(q, p) != p or theirs.setdefault(p, q) != q:
                    other.append((k, a, b))
                    break
        if not pairs and len(x) == len(y):
            same += 1
            print('%s against %s: %d lines, the same' % (name, rec, len(y)))
            continue
        moved = len(pairs) - len(other)
        renamed += not other and len(x) == len(y)
        print('%s against %s: %d lines, %d differ: %d in the names of authorities alone (%s), %d otherwise' % (
            name, rec, len(y), len(pairs), moved, ', '.join('a%s for a%s' % (ours[q], q) for q in sorted(ours, key=int)
                                                            if ours[q] != q) or 'none', len(other)))
        for k, a, b in other[:40]:
            print('   line %d, recorded: %s' % (k + 1, b))
            print('   line %d, here:     %s' % (k + 1, a))
        if len(other) > 40:
            print('   and %d lines more' % (len(other) - 40))
    print('%d parts: %d the same, %d the same but for the names of authorities, %d otherwise' % (
        len(names), same, renamed, len(names) - same - renamed))


def vectors_py(*args):
    made = subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py')] + list(args),
                          capture_output=True, check=True)
    for line in made.stderr.decode('utf-8').splitlines():
        print('   vectors.py %s: %s' % (' '.join(args[:1]), line))
    return made.stdout


def lf(b):
    return b.replace(b'\r\n', b'\n')


def print_vectors(target):
    os.makedirs(target, exist_ok=True)
    vectors_py('--seal-ledger', '--writes', '--split', target)
    with open(os.path.join(os.path.dirname(os.path.abspath(target)), 'StoreWriteVectors.json'), 'wb') as f:
        f.write(vectors_py('--seal-ledger', '--writes'))
    held = os.path.join(HERE, 'recorded-compaction', 'vectors')
    for mode, name in (('--records', 'StoreRecordVectors.json'), ('--meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(held, name), 'rb') as f:
            standing = lf(f.read())
        print('%s with --seal-ledger: %s' % (name, 'the same bytes as recorded-compaction\\vectors but the line ends'
                                             if lf(vectors_py('--seal-ledger', mode)) == standing else 'DIFFERS'))
    earlier = os.path.join(os.path.dirname(os.path.abspath(target)), 'families-compaction')
    vectors_py('--compaction', '--writes', '--split', earlier)
    standing = os.path.join(HERE, 'recorded-families', 'vectors')
    for name in sorted(os.listdir(standing)):
        with open(os.path.join(standing, name), 'rb') as f, open(os.path.join(earlier, name), 'rb') as g:
            print('%s with --compaction --writes --split: %s' % (
                name, 'the same bytes as recorded-families\\vectors but the line ends' if lf(f.read()) == lf(g.read())
                else 'DIFFERS'))


SEALED = 'compaction, the seal\'s ledger, '


def sealed(sequence):
    return any((s.get('command') or '').startswith('Seal again') for s in sequence['steps'])


def first_change(new, old):
    """Whether every step and the start gain ledgerRead alone of what they did not hold, and the first step
    at which a sequence changes otherwise, by its index and command, and the members it changes."""
    steps = [new['start']] + new['steps']
    gained = set()
    for a, b in zip(steps, [old['start']] + old['steps']):
        gained |= set(a) - set(b)
        gained |= set('losses.' + m for m in set(a.get('losses') or {}) - set(b.get('losses') or {}))
    every = all('ledgerRead' in s and 'ledger' in (s.get('losses') or {'ledger': 0}) for s in steps)
    lead = '%s %s' % ('in every step' if every else 'GAINING', ' and '.join(sorted(gained)) or 'nothing')

    def bare(x):
        made = {m: v for m, v in x.items() if m != 'ledgerRead'}
        if 'losses' in made:
            made['losses'] = {m: v for m, v in made['losses'].items() if m != 'ledger'}
        return made
    # the steps whose answer differs, and whether in the names of authorities alone
    answers = [(k, json.dumps(a.get('answer'), sort_keys=True), json.dumps(b.get('answer'), sort_keys=True))
               for k, (a, b) in enumerate(zip(new['steps'], old['steps'])) if a.get('answer') != b.get('answer')]
    told = '; the answer the same in every step'
    if answers:
        names = all(AUTHORITY.sub('aN', x) == AUTHORITY.sub('aN', y) for k, x, y in answers)
        told = '; the answer differs at step%s %s, %s' % (
            's' if len(answers) > 1 else '', ', '.join(str(k) for k, x, y in answers),
            'in the names of authorities alone' if names else 'OTHERWISE THAN IN THE NAMES OF AUTHORITIES')
    if bare(new['start']) != bare(old['start']):
        return lead + '; otherwise from the start' + told
    for k, (a, b) in enumerate(zip(new['steps'], old['steps'])):
        if bare(a) != bare(b):
            members = sorted(m for m in set(bare(a)) | set(bare(b)) if bare(a).get(m) != bare(b).get(m))
            return '%s; otherwise from step %d, %s (%s)%s' % (lead, k, a.get('command'), ', '.join(members), told)
    if len(new['steps']) != len(old['steps']):
        return 'the number of steps'
    members = sorted(m for m in set(new) | set(old) if new.get(m) != old.get(m))
    return 'the members ' + ', '.join(members)


def differ_text(a, b):
    """What text b holds that a does not, and the reverse, as the parts between a common start and end."""
    i = 0
    while i < min(len(a), len(b)) and a[i] == b[i]:
        i += 1
    j = 0
    while j < min(len(a), len(b)) - i and a[-1 - j] == b[-1 - j]:
        j += 1
    return a[i:len(a) - j], b[i:len(b) - j]


def families(target, standing):
    names = sorted(n for n in os.listdir(target) if n.startswith('StoreWrite') and n.endswith('Vectors.json'))
    whole_standing = {}
    for name in sorted(os.listdir(standing)):
        if name.startswith('StoreWrite') and name.endswith('Vectors.json'):
            text = CF.text(os.path.join(standing, name))
            whole_standing[name] = (text, json.loads(text), CF.blocks(text))
    wrong = 0
    for name in names:
        text = CF.text(os.path.join(target, name))
        held, blocks = json.loads(text), CF.blocks(text)
        size = os.path.getsize(os.path.join(target, name))
        if name not in whole_standing:
            print('%s: %d sequences, %d bytes; not in the files as they stand' % (name, len(held['sequences']), size))
            continue
        old_text, old, old_blocks = whole_standing[name]
        old_size = os.path.getsize(os.path.join(standing, name))
        seqs, olds = held['sequences'], old['sequences']
        same = [s for s in seqs if s in olds and blocks[s] == old_blocks[s]]
        changed = [s for s in seqs if s in olds and blocks[s] != old_blocks[s]]
        added = [s for s in seqs if s not in olds]
        removed = [s for s in olds if s not in seqs]
        print('%s: %d sequences, %d bytes (%d as it stands): %d the same bytes, %d changed, %d added, %d removed' % (
            name, len(seqs), size, old_size, len(same), len(changed), len(added), len(removed)))
        for s in same:
            if sealed(seqs[s]):
                print('   holds Seal again and is the same: %s' % s[:100])
        for s in changed:
            print('   changed, %s Seal again, from %s: %s' % ('holding' if sealed(seqs[s]) else 'HOLDING NO',
                                                              first_change(seqs[s], olds[s]), s[:100]))
            wrong += not sealed(seqs[s])
        for s in added:
            print('   added%s: %s' % (', holding Seal again' if sealed(seqs[s]) else '', s[:100]))
        for s in removed:
            print('   removed%s: %s' % (', holding Seal again' if sealed(olds[s]) else '', s[:100]))
        if held['about'] != old['about']:
            gone, new = differ_text(old['about'], held['about'])
            print('   about: %d characters as it stands, %d here; taken away: %s' % (
                len(old['about']), len(held['about']), json.dumps(gone)))
            print('   added: %s' % json.dumps(new))
        else:
            print('   about: the same')
    # the seal's family held to what the compaction's family printed of it
    seal = json.loads(CF.text(os.path.join(target, 'StoreWriteSealVectors.json')))['sequences']
    seal_blocks = CF.blocks(CF.text(os.path.join(target, 'StoreWriteSealVectors.json')))
    compaction_name = 'StoreWriteCompactionVectors.json'
    if compaction_name in whole_standing:
        old_blocks = whole_standing[compaction_name][2]
        n = held_same = 0
        for s in sorted(seal):
            o = SEALED + s[len('seal, '):]
            if o not in old_blocks:
                print('   the compaction\'s family as it stands holds nothing of %s' % s[:60])
                continue
            n += 1
            mine = seal_blocks[s].split('\n', 1)[1]
            theirs = old_blocks[o].split('\n', 1)[1]
            if mine == theirs:
                held_same += 1
            else:
                print('   %s: DIFFERS from %s' % (s[:60], o[:80]))
                wrong += 1
        print('the seal\'s family against the sequences the compaction\'s family printed under %s: %d of %d the same '
              'bytes but the line that names them' % (json.dumps(SEALED), held_same, n))
    print('%s' % ('every sequence that changed holds Seal again' if not wrong else '%d things differ' % wrong))
    sys.exit(1 if wrong else 0)


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'against':
        against(sys.argv[2])
    elif sys.argv[1] == 'print':
        print_vectors(sys.argv[2])
    elif sys.argv[1] == 'families':
        families(sys.argv[2], sys.argv[3])
    else:
        raise SystemExit('unknown ' + sys.argv[1])


if __name__ == '__main__':
    main()
