"""ADDED (pruned deletions): what `run.ps1 -Prune` holds besides its record.

Run:  uv run --no-project python -I -X utf8 compare_prune.py WHAT OUT

  earlier OUT   each part named earlier- in OUT (out\\prune) held to the record it repeats with PRUNE unset: the
                searches, the bridge and the cells of `recorded-trim-refuse`, and the hand parts of `recorded-trim`
  design OUT    design-2 and design-3 in OUT beside the same parts of `recorded-trim-refuse`, run with the pruning
                off: every count of histories that differs and every class held by one side alone, the
                pruning's own count aside

Lines are masked as compare.py masks them. Exits 0 when every earlier part is its record line for line.
"""
import os
import sys

FAMILY = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, FAMILY)
import compare as CMP  # noqa: E402
EARLIER = {
    'earlier-search-long-2': ('recorded-trim-refuse', 'search-long-2.txt'),
    'earlier-search-handw-2': ('recorded-trim-refuse', 'search-handw-2.txt'),
    'earlier-bridge-hand': ('recorded-trim-refuse', 'bridge-hand.txt'),
    'earlier-cells': ('recorded-trim-refuse', 'cells.txt'),
    'earlier-compaction-hand': ('recorded-trim', 'earlier-compaction-hand.txt'),
    'earlier-auto-hand-3': ('recorded-trim', 'earlier-auto-hand-3.txt'),
}


def earlier(out):
    bad = 0
    for part, (rec, name) in sorted(EARLIER.items()):
        a, b = os.path.join(out, part + '.txt'), os.path.join(FAMILY, rec, name)
        if not os.path.exists(a):
            print('%s: not in out' % part)
            bad += 1
            continue
        x, y = CMP.lines(a), CMP.lines(b)
        diffs = [k for k in range(max(len(x), len(y))) if k >= len(x) or k >= len(y) or x[k] != y[k]]
        print('%s against %s\\%s: %d lines, %s' % (part, rec, name, len(y), 'the same' if not diffs else
                                                   '%d differ, first at line %d' % (len(diffs), diffs[0] + 1)))
        bad += bool(diffs)
    return bad


def design(out):
    for name in ('design-2.txt', 'design-3.txt'):
        a, b = os.path.join(out, name), os.path.join(FAMILY, 'recorded-trim-refuse', name)
        x, y = parsed(CMP.lines(a)), parsed(CMP.lines(b))
        print('== %s, pruned beside the record with the pruning off: per start and configuration, every property whose'
              ' count of histories differs, and every class of a failing history held by one side alone' % name)
        same = True
        for key in sorted(set(x) | set(y)):
            cx, kx = x.get(key, ({}, set()))
            cy, ky = y.get(key, ({}, set()))
            props = sorted(p for p in set(cx) | set(cy) if cx.get(p, 0) != cy.get(p, 0))
            if props or kx != ky:
                same = False
                print('   %s, %s:' % key)
                for p in props:
                    print('      %-48s pruned %6d, unpruned %6d' % (p, cx.get(p, 0), cy.get(p, 0)))
                for k in sorted(kx - ky):
                    print('      class pruned alone: %s' % k)
                for k in sorted(ky - kx):
                    print('      class unpruned alone: %s' % k)
        if same:
            print('   every count and every class the same')


def parsed(lines):
    """{(start, configuration): ({property: histories}, {class line})} of a design part, the pruning's own count
    aside."""
    out, start, key = {}, None, None
    for ln in lines:
        if ln.startswith('-- start: '):
            start = ln[len('-- start: '):]
            continue
        if ln[:1].isalpha() and ' histories: ' in ln and start is not None:
            key = (start, ln.split('  ')[0].strip())
            counts = {}
            for part in ln.split(' histories: ', 1)[1].split(', '):
                if ' x' in part:
                    p, n = part.rsplit(' x', 1)
                    if p != 'info:pruned-deletion-records' and n.isdigit():
                        counts[p] = int(n)
            out[key] = (counts, set())
            continue
        if key is not None and ln.startswith('    ') and ' distinct once shrunk' in ln:
            out[key][1].add(ln.strip().rsplit(':', 1)[0])
    return out


def main():
    sys.stdout.reconfigure(newline='\n')
    what, out = sys.argv[1], sys.argv[2]
    if what == 'earlier':
        sys.exit(1 if earlier(out) else 0)
    elif what == 'design':
        design(out)
    else:
        raise SystemExit('unknown ' + what)


if __name__ == '__main__':
    main()
