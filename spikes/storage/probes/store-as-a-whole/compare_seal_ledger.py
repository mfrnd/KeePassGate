"""ADDED (seal's ledger): the parts run with Seal again writing its ledger held to the records they were
run for before the ledger.

  uv run --no-project python -I -X utf8 compare_seal_ledger.py against OUT

`against` holds each part of `run.ps1 -SealLedger` in OUT to the record of the configuration it belongs to,
line for line with compare.py's masks: `recorded-restates\\` for the parts of `-Restates`, `recorded-seal\\`
for a part named `seal-<part>`, `recorded-starts\\` for a part named `starts-<part>` that `-Restates` does not
hold. A line that differs only in the names of authorities is told apart, where one name stands for one
name across the whole part, both ways: the ledger is an element of the model, so that an authority made
after a seal takes a later number. Every other line that differs is printed.
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compare as CO  # noqa: E402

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


def main():
    sys.stdout.reconfigure(newline='\n')
    if sys.argv[1] == 'against':
        against(sys.argv[2])
    else:
        raise SystemExit('unknown ' + sys.argv[1])


if __name__ == '__main__':
    main()
