"""ADDED (refusing seal): what `run.ps1 -TrimRefuse` prints held to the records of `run.ps1 -Trim`. Written for
measured-trimmed-lists, section 14, as compare_trim.py was for the trimmed lists.

  uv run --no-project python -I -X utf8 compare_trim_refuse.py earlier OUT
  uv run --no-project python -I -X utf8 compare_trim_refuse.py control OUT
  uv run --no-project python -I -X utf8 compare_trim_refuse.py take OUT

`earlier` holds each part named earlier-trim-<part> in OUT, run with the seal taking the records, to
`recorded-trim\\<part>.txt` line for line with compare.py's masks.

`control` holds the searches of hand and long over two and three copies in OUT, the seal writing the refusals, to
-Trim's control parts of the same seeds (`recorded-trim\\control-<c>-<n>.txt`, run before the refusing seal was
counted): every row of the table of histories flagged but `info:trim-seal-refused`, the steps drawn, the histories
with a compaction and with the ledger by hand, and every shortest history but that of `info:trim-seal-refused`.

`take` sets every search in OUT beside -Trim's search of the same seed (`recorded-trim\\search-<c>-<n>.txt`, the seal
taking the records): the histories wider than the store with no compaction and beyond their own ideal, by whether a
ledger was deleted or edited by hand and sealed over, the seals over a lost ledger, and the refusing seal's cost.
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import compare as CO  # noqa: E402

REC = os.path.join(HERE, 'recorded-trim')
ROW = re.compile(r'^      (\S+)\s+(\d+)\s+(\d+)\s+(\d+)$')
KEPT = ('steps drawn', 'histories with a compaction', 'with the ledger by hand')
REFUSED = 'info:trim-seal-refused'


def earlier(out):
    for name in sorted(os.listdir(out)):
        if not (name.startswith('earlier-trim-') and name.endswith('.txt')):
            continue
        rec = os.path.join(REC, name[len('earlier-trim-'):])
        x, y = CO.lines(os.path.join(out, name)), CO.lines(rec)
        diffs = [k for k in range(max(len(x), len(y))) if k >= len(x) or k >= len(y) or x[k] != y[k]]
        print('%s against recorded-trim\\%s: %d lines, %s' % (
            name[:-4], os.path.basename(rec), len(y),
            'the same' if not diffs else '%d differ, first at line %d' % (len(diffs), diffs[0] + 1)))


def parse(path):
    """The table of histories flagged, the counts of the line of steps drawn, and the shortest histories with
    the line of detail under each."""
    rows, counts, shortest = {}, {}, []
    lines = CO.lines(path)
    for k, line in enumerate(lines):
        if line.startswith('   steps drawn '):
            parts = line.strip().split('; ')
            counts['steps drawn'] = int(parts[0].split()[-1])
            for p in parts[1:]:
                key, n = p.rsplit(' ', 1)
                counts[key] = int(n)
            continue
        m = ROW.match(line)
        if m:
            rows[m.group(1)] = tuple(int(x) for x in m.groups()[1:])
            continue
        if line.startswith('   shortest, '):
            more = lines[k + 1] if k + 1 < len(lines) and lines[k + 1].startswith('      at step') else ''
            shortest.append((line, more))
    return rows, counts, shortest


def control(out):
    bad = 0
    for c in ('hand-2', 'hand-3', 'long-2', 'long-3'):
        a, b = os.path.join(out, 'search-%s.txt' % c), os.path.join(REC, 'control-%s.txt' % c)
        if not os.path.exists(a):
            print('search-%s: not run' % c)
            continue
        (ra, ca, sa), (rb, cb, sb) = parse(a), parse(b)
        differ = []
        for key in sorted(set(ra) | set(rb)):
            if key != REFUSED and ra.get(key) != rb.get(key):
                differ.append('row %s: %s against %s' % (key, ra.get(key), rb.get(key)))
        for key in KEPT:
            if ca.get(key) != cb.get(key):
                differ.append('%s: %s against %s' % (key, ca.get(key), cb.get(key)))
        sa = [s for s in sa if REFUSED not in s[0]]
        if sa != sb:
            differ.append('shortest histories: %d against %d, %d differ' % (
                len(sa), len(sb), len([x for x, y in zip(sa, sb) if x != y]) + abs(len(sa) - len(sb))))
        bad += bool(differ)
        print('search-%s against recorded-trim\\control-%s.txt: %d rows, %d shortest histories; %s' % (
            c, c, len(rb), len(sb), 'the same' if not differ else 'DIFFERS: ' + '; '.join(differ)))
    print('%s' % ('every search the same as its control' if not bad else '%d searches differ' % bad))


def three(rows, key):
    return '%d %d %d' % rows.get(key, (0, 0, 0))


def take(out):
    print('Every search with the seal writing the refusals beside the same search with the seal taking the records'
          ' (recorded-trim); three counts are: with no ledger deleted or edited by hand, with one not sealed over, with'
          ' one sealed over')
    for name in sorted(os.listdir(out)):
        if not (name.startswith('search-') and name.endswith('.txt')):
            continue
        ra, ca, _ = parse(os.path.join(out, name))
        rec = os.path.join(REC, name)
        print('%s:' % name[:-4])
        if os.path.exists(rec):
            rb, cb, _ = parse(rec)
            print('   wider than the store with no compaction, its own widening: take %s, refuse %s' % (
                three(rb, 'wider-than-no-compaction'), three(ra, 'wider-than-no-compaction')))
            print('   beyond its own ideal: take %s, refuse %s' % (three(rb, 'beyond-own-ideal'),
                                                                  three(ra, 'beyond-own-ideal')))
            print('   seals over a lost ledger with versions lost: take %d, refuse %d' % (
                rb.get('info:trim-seal-took', (0, 0, 0))[2], ra.get(REFUSED, (0, 0, 0))[2]))
        else:
            print('   no search with the seal taking the records; refuse: wider than the store with no compaction %s,'
                  ' beyond its own ideal %s, seals over a lost ledger with versions lost %d' % (
                      three(ra, 'wider-than-no-compaction'), three(ra, 'beyond-own-ideal'),
                      ra.get(REFUSED, (0, 0, 0))[2]))
        keys = [k for k in sorted(ca) if k not in KEPT and k != 'with a seal over a lost ledger']
        print('   the refusing seals: %s' % ('; '.join('%s %d' % (k, ca[k]) for k in keys) or 'none'))


def main():
    what, out = sys.argv[1], sys.argv[2]
    sys.stdout.reconfigure(newline='\n')
    {'earlier': earlier, 'control': control, 'take': take}[what](out)


if __name__ == '__main__':
    main()
