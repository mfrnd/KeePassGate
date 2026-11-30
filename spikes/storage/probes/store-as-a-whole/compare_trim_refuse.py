"""ADDED (refusing seal): what `run.ps1 -TrimRefuse` prints held to the records of `run.ps1 -Trim`. Written for
measured-trimmed-lists, section 14, as compare_trim.py was for the trimmed lists.

  uv run --no-project python -I -X utf8 compare_trim_refuse.py earlier OUT
  uv run --no-project python -I -X utf8 compare_trim_refuse.py control OUT
  uv run --no-project python -I -X utf8 compare_trim_refuse.py take OUT
  uv run --no-project python -I -X utf8 compare_trim_refuse.py print VECTORS
  uv run --no-project python -I -X utf8 compare_trim_refuse.py vectors VECTORS [COMMIT]

ADDED (refusing seal's vectors): `print` writes into VECTORS the files `vectors.py --trim --refuse` prints, as
compare_trim.py's `print` writes those of `--trim`, StoreTrimVectors.json with the seal writing the refusals.
`vectors` holds every file of VECTORS but StoreTrimVectors.json to tests\\Shared at COMMIT (`20429a1d` unless named)
and to the branch's records as compare_trim.py's `vectors` does; then holds StoreTrimVectors.json to
`recorded-trim\\vectors\\StoreTrimVectors.json`, the seal taking the records: the two may differ only from a seal
over a lost ledger on, and before it only in what the seal would write (the seal's rows of `losses` and the
deletion records of versions it would take), a sequence with no such seal the same step for step, and a sequence
with a plus the same as the sequence it repeats up to that sequence's merges; and checks that the refusing form takes
no deletion record of a version and that every sequence ends whole.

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
import json
import os
import re
import subprocess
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


def print_vectors(target):
    """ADDED (refusing seal's vectors): every file `vectors.py --trim --refuse` prints, into `target`."""
    import compare_carry as CC
    import compare_trim as CT
    os.makedirs(target, exist_ok=True)
    for mode, name in (('records', 'StoreRecordVectors.json'), ('meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(target, name), 'wb') as f:
            f.write(CC.vectors_py('--trim', '--refuse', '--' + mode))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py'), '--trim', '--refuse',
                    '--writes', '--split', target], check=True)
    with open(os.path.join(target, CC.CARRIED), 'wb') as f:
        f.write(CC.vectors_py('--trim', '--refuse', '--carried'))
    with open(os.path.join(target, CT.TRIMMED), 'wb') as f:
        f.write(CC.vectors_py('--trim', '--refuse', '--trimmed'))
    print('printed: %s' % ', '.join(sorted(n for n in os.listdir(target) if n.endswith('.json'))))


def sealed_over_lost(steps):
    """The index of the first Seal again played over a store whose ledger is told lost, or None."""
    for k, x in enumerate(steps):
        if x['command'] == 'Seal again' and x['played'] and k > 0:
            led = steps[k - 1].get('losses', {}).get('ledger', {})
            if led.get('lost'):
                return k
    return None


def label_of(name):
    return name.split(':')[0]


def without_seal(step):
    """A step but for what the seal would write: the seal's rows of its losses and the deletion records of
    versions it would take as the plugin's own."""
    import copy
    x = copy.deepcopy(step)
    losses = x.get('losses', {})
    losses.pop('seal', None)
    losses.get('ledger', {}).pop('versionsTakenAsOwn', None)
    return x


def forms(refuse, take):
    """The two forms of the family file side by side; returns the failures."""
    bad = []
    rs = dict((label_of(n), s) for n, s in refuse['sequences'].items())
    ts = dict((label_of(n), s) for n, s in take['sequences'].items())
    if refuse['key'] != take['key']:
        bad.append('the key differs')
    for label in sorted(rs):
        r = rs[label]
        base = label[:-1] if label.endswith('+') else label
        t = ts.get(base)
        if t is None:
            bad.append('%s: no sequence of the form taking the records' % label)
            continue
        for member in ('clients', 'clock', 'nodes', 'profiles', 'start', 'tree'):
            if r[member] != t[member]:
                bad.append('%s: %s differs' % (label, member))
        refused_steps, taken_steps = r['steps'], t['steps']
        seal = sealed_over_lost(refused_steps)
        taken_seal = sealed_over_lost(taken_steps)
        if label.endswith('+'):
            # the sequence it repeats, but for its two merges at the end
            upto = len(rs[base]['steps']) - 2
            same = refused_steps[:upto] == rs[base]['steps'][:upto]
            print('   %s: %d steps; the same as %s up to its merges (%d steps): %s; then %d acts setting again: %s' % (
                label, len(refused_steps), base, upto, 'yes' if same else 'NO', len(refused_steps) - upto - 2,
                ' ; '.join('%s %s' % (x['command'], ' '.join(str(a) for a in x['act'][1:])) for x in
                           refused_steps[upto:-2]) or 'none'))
            if not same:
                bad.append('%s: differs from %s before its merges' % (label, base))
            continue
        first = next((k for k in range(max(len(refused_steps), len(taken_steps)))
                      if k >= len(refused_steps) or k >= len(taken_steps) or refused_steps[k] != taken_steps[k]), None)
        # before the seal, the two forms may differ only in what the seal would write: the seal's rows the reading
        # composes and the deletion records of versions it would take as the plugin's own
        dialog = [k for k in range(min(len(refused_steps), len(taken_steps), seal if seal is not None else len(refused_steps)))
                  if refused_steps[k] != taken_steps[k]]
        beyond = [k for k in dialog if without_seal(refused_steps[k]) != without_seal(taken_steps[k])]
        print('   %s: %d steps against %d; a seal over a lost ledger at %s (%s in the other form); first step that '
              'differs: %s; steps before the seal differing in the seal\'s rows alone: %s' % (
                  label, len(refused_steps), len(taken_steps), seal, taken_seal,
                  'none' if first is None else '%d (%s)' % (first, refused_steps[first]['command'] if first < len(refused_steps)
                                                            else '-'),
                  ', '.join(str(k) for k in dialog if k not in beyond) or 'none'))
        if seal != taken_seal:
            bad.append('%s: the seal over a lost ledger is at %s against %s' % (label, seal, taken_seal))
        if beyond:
            bad.append('%s: differs at step %d, before any seal over a lost ledger, in more than the seal\'s rows'
                       % (label, beyond[0]))
        if first is not None and seal is None:
            bad.append('%s: differs at step %d with no seal over a lost ledger' % (label, first))
    for label in sorted(ts):
        if label not in rs:
            bad.append('%s: missing from the refusing form' % label)
    return bad


def check_refusing(d):
    """The refusing form read as measured: no deletion record of a version taken as the plugin's own, objects
    refusing before every seal over a lost ledger, every sequence ending whole."""
    bad = []
    for name, s in sorted(d['sequences'].items()):
        label, steps = label_of(name), s['steps']
        taken = max([x.get('losses', {}).get('ledger', {}).get('versionsTakenAsOwn', 0) for x in steps] + [0])
        seal = sealed_over_lost(steps)
        refusing = steps[seal - 1]['losses']['ledger'].get('objectsRefusing', 0) if seal is not None else None
        last = [x['answer']['status'] for x in steps[-2:]]
        print('   %s: deletion records of versions taken as the plugin\'s own %d; objects refusing before the seal over'
              ' a lost ledger %s; the two last steps %s' % (label, taken, '-' if refusing is None else refusing,
                                                            ', '.join(last)))
        if taken:
            bad.append('%s: the seal takes deletion records of versions' % label)
        if seal is not None and not refusing:
            bad.append('%s: nothing refuses before the seal over a lost ledger' % label)
        if label.startswith('L2') and not label.startswith('L2s') and seal is None:
            bad.append('%s: no seal over a lost ledger' % label)
        if any(x != 'ok' for x in last):
            bad.append('%s: does not end whole' % label)
    return bad


def vectors(target, commit):
    """ADDED (refusing seal's vectors): see the module's text."""
    import json
    import compare_carry as CC
    import compare_trim as CT
    held = differ = 0
    for name in sorted(n for n in os.listdir(target) if n.endswith('.json')):
        if name == CT.TRIMMED:
            continue
        with open(os.path.join(target, name), 'rb') as f:
            mine = CC.lf(f.read())
        where, rec = CT.recorded(name)
        prod = CC.product(name, commit)
        held += 1
        a = 'the same bytes as %s\\vectors but the line ends' % where if rec == mine else (
            'DIFFERS from %s\\vectors' % where if rec is not None else 'not in the records')
        b = 'the same bytes as tests\\Shared at %s but the line ends' % commit if prod == mine else (
            'DIFFERS from tests\\Shared at %s' % commit if prod is not None else 'not in tests\\Shared at %s' % commit)
        differ += ('DIFFERS' in a) + ('DIFFERS' in b) + (prod is None)
        print('%s: %s; %s' % (name, a, b))
    with open(os.path.join(target, CT.TRIMMED), 'rb') as f:
        mine = CC.lf(f.read())
    with open(os.path.join(REC, 'vectors', CT.TRIMMED), 'rb') as f:
        taken = CC.lf(f.read())
    d, t = json.loads(mine), json.loads(taken)
    print('%s: %d sequences, %s bytes; beside recorded-trim\\vectors, the seal taking the records, %d sequences:' % (
        CT.TRIMMED, len(d['sequences']), '{:,}'.format(len(mine)), len(t['sequences'])))
    bad = forms(d, t)
    print('%s, read as the refusing form:' % CT.TRIMMED)
    bad += check_refusing(d)
    print('files held today: %d, of them differing from a file as it stands: %d; checks failing: %d%s' % (
        held, differ, len(bad), ''.join('\n   ' + x for x in bad)))


def print_trimmed_writes(target):
    """ADDED (refusing seal's vectors): every file `vectors.py --trim --refuse --trim-writes` prints, into `target`:
    every vector with the lists trimmed and the seal writing the refusals."""
    import compare_carry as CC
    import compare_trim as CT
    os.makedirs(target, exist_ok=True)
    args = ('--trim', '--refuse', '--trim-writes')
    for mode, name in (('records', 'StoreRecordVectors.json'), ('meanings', 'StoreMeaningVectors.json')):
        with open(os.path.join(target, name), 'wb') as f:
            f.write(CC.vectors_py(*(args + ('--' + mode,))))
    subprocess.run([sys.executable, '-I', '-X', 'utf8', os.path.join(HERE, 'vectors.py')] + list(args)
                   + ['--writes', '--split', target], check=True)
    with open(os.path.join(target, CC.CARRIED), 'wb') as f:
        f.write(CC.vectors_py(*(args + ('--carried',))))
    with open(os.path.join(target, CT.TRIMMED), 'wb') as f:
        f.write(CC.vectors_py(*(args + ('--trimmed',))))
    print('printed: %s' % ', '.join(sorted(n for n in os.listdir(target) if n.endswith('.json'))))


def stripped(x):
    """A vector less what read.TRIM adds to every reading of a ledger: `versionAfter` in a ledger's reading and the
    seal's row's `versionsTakenAsOwn` and `objectsRefusing`."""
    if isinstance(x, dict):
        out = {}
        for k, v in x.items():
            if k == 'versionAfter':
                continue
            if k == 'ledger' and isinstance(v, dict):
                v = dict((a, b) for a, b in v.items() if a not in ('versionsTakenAsOwn', 'objectsRefusing', 'versionAfter'))
            out[k] = stripped(v)
        return out
    if isinstance(x, list):
        return [stripped(v) for v in x]
    return x


def trimmed_writes(target, commit):
    """ADDED (refusing seal's vectors): each file of `target`, printed with every vector trimmed, beside the same file in
    tests\\Shared at COMMIT: for a family of the writes, each sequence that differs and the first step where it does,
    less what reading with the lists trimmed adds to every reading of a ledger; for every other file, whether it
    differs so."""
    import compare_carry as CC
    import compare_trim as CT
    differing = 0
    for name in sorted(n for n in os.listdir(target) if n.endswith('.json')):
        if name == CT.TRIMMED:
            continue
        with open(os.path.join(target, name), 'rb') as f:
            mine = json.loads(CC.lf(f.read()))
        prod = CC.product(name, commit)
        if prod is None:
            print('%s: not in tests\\Shared at %s' % (name, commit))
            continue
        theirs = json.loads(prod)
        if 'sequences' not in mine:
            same = stripped(mine) == stripped(theirs)
            differing += not same
            print('%s: %s' % (name, 'the same but for the trimmed reading\'s fields' if same else 'DIFFERS'))
            continue
        diff = []
        for seq in sorted(set(mine['sequences']) | set(theirs['sequences'])):
            a, b = mine['sequences'].get(seq), theirs['sequences'].get(seq)
            if a is None or b is None:
                diff.append('%s: %s' % (seq.split(':')[0], 'added' if b is None else 'missing'))
                continue
            a, b = stripped(a), stripped(b)
            if a == b:
                continue
            steps = [k for k in range(max(len(a['steps']), len(b['steps'])))
                     if k >= len(a['steps']) or k >= len(b['steps']) or a['steps'][k] != b['steps'][k]]
            first = steps[0] if steps else None
            diff.append('%s: first at %s' % (seq.split(':')[0], 'the start' if first is None else 'step %d (%s)' % (
                first, a['steps'][first]['command'] if first < len(a['steps']) else '-')))
        about = stripped(mine.get('about')) == stripped(theirs.get('about'))
        differing += len(diff)
        print('%s: %d sequences, %d differ but for the trimmed reading\'s fields%s%s' % (
            name, len(mine['sequences']), len(diff), '' if about else '; the about differs',
            ''.join('\n   ' + d for d in diff)))
    print('sequences and files differing: %d' % differing)


def main():
    what, out = sys.argv[1], sys.argv[2]
    sys.stdout.reconfigure(newline='\n')
    if what == 'vectors':
        vectors(out, sys.argv[3] if len(sys.argv) > 3 else '20429a1d')
        return
    if what == 'trimmed-writes':
        trimmed_writes(out, sys.argv[3] if len(sys.argv) > 3 else '20429a1d')
        return
    {'earlier': earlier, 'control': control, 'take': take, 'print': print_vectors,
     'print-trimmed-writes': print_trimmed_writes}[what](out)


if __name__ == '__main__':
    main()
