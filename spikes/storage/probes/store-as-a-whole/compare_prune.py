"""ADDED (pruned deletions): what `run.ps1 -Prune` holds besides its record.

Run:  uv run --no-project python -I -X utf8 compare_prune.py WHAT OUT

  earlier OUT   each part named earlier- in OUT (out\\prune) held to the record it repeats with PRUNE unset: the
                searches, the bridge and the cells of `recorded-trim-refuse`, and the hand parts of `recorded-trim`
  design OUT    design-2 and design-3 in OUT beside the same parts of `recorded-trim-refuse`, run with the pruning
                off: every line that differs, the header and the counts of the pruning aside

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


def pruning_line(line):
    return 'pruned-deletion-records' in line or 'ADDED (pruned deletions)' in line


def design(out):
    for name in ('design-2.txt', 'design-3.txt'):
        a, b = os.path.join(out, name), os.path.join(FAMILY, 'recorded-trim-refuse', name)
        x = [ln for ln in CMP.lines(a) if not pruning_line(ln)]
        y = CMP.lines(b)
        print('== %s, pruned (%d lines, the pruning\'s own lines aside) beside the record with the pruning off (%d lines)'
              % (name, len(x), len(y)))
        sx, sy = set(x), set(y)
        only_x = [ln for ln in x if ln not in sy]
        only_y = [ln for ln in y if ln not in sx]
        print('   lines only pruned: %d; lines only unpruned: %d' % (len(only_x), len(only_y)))
        for ln in only_x:
            print('   + ' + ln)
        for ln in only_y:
            print('   - ' + ln)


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
