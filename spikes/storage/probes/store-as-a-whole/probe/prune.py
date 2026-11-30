"""ADDED (pruned deletions): the ledger taking over the deletion records it answers, on real files, before anything of
it is built in the product.

Run:  uv run --no-project python -I -X utf8 prune.py PART [ARGS]

The configuration is model\\prune_runs.py's (the store as the fifth pull request builds it: the ledger, the statements
carried with the record staying, Seal again writing the refusals over a lost ledger, the reading of lost versions,
rules per profile in the form by what arrived with the profile tags of STORE.md 609, the versions' lists trimmed) on
files: every gate act is the model's write path written into a real .kdbx by KeePassLib 2.62 through bridge.Bridge
under the history rule, a deletion record a compaction removes written as Store.cs's `P` line; every edit, deletion
and merge is KeePassLib's or keepassxc-cli's; every file is read by read.py.

Parts:
  records            what each merge program does with KeePass's deletion records, both ways: a file holding an
                     entry against a file holding its deletion record, and a deletion record whose entry no file
                     holds, merged by KeePassLib's five methods and four keepassxc-cli releases
  cells [N] [ONLY]   P1 to P7 of prune_runs.py's hand part on real files (N rounds, 20 unless given), each in the
                     three worlds (prune, trim, plain), then every merge both ways by KeePassLib's five methods and
                     four keepassxc-cli releases and a pairing in the copy merged into; each cell's read held across
                     the worlds, with the deletion records the file holds; C, steps where file and model disagreed.
                     ONLY names sequences, comma separated, `-` for every sequence
  growth WORLD TOTAL EVERY
                     the growth run of b-growth (growth.py) with a compaction every EVERY writes to TOTAL writes, the
                     deletion records pruned (WORLD prune) or not (trim): at each mark the store before the
                     compaction there and after it, written into a real file
  big                the shapes of STORE.md 643 (2,000 versions naming 400,000 renewals, 9,000 naming 360,000), each
                     renewal with its deletion record, written into real files: before a compaction, after Compact
                     store and after the renewal that trims them, pruned and unpruned; deletion records and file bytes
"""
import os
import statistics
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
import bridge as B  # noqa: E402
import cases as C  # noqa: E402
import compact as CP  # noqa: E402
import kp  # noqa: E402
import read as RD  # noqa: E402
import store as S  # noqa: E402
import trim as TP  # noqa: E402
import crdt_model as M  # noqa: E402
import prune_runs as PR  # noqa: E402
import trim_runs as TR  # noqa: E402

P, Q = PR.P, PR.Q
WORLDS = PR.WORLDS


def setup_cells():
    PR.setup()
    B.decide()
    B.PREFIX = 'pr-'
    B.ROWS = 'off'


def world_on(name):
    M.TRIM = RD.TRIM = name != 'plain'
    M.PRUNE = RD.PRUNE = name == 'prune'
    M.AUTO = False


def read(b, i):
    """read.py's answer for file i in the model's names, and the deletion records the file holds."""
    d = b.dump(i)
    return b.as_model(B.rd(d, B.DECIDED)), len(d['dels'])


def line(rd):
    r, n = rd
    L = r.get('ledger', {})
    rules = ' '.join('%s:%s' % (TR.al(p), TR.ml(TP.gives(r, 'N', p))) for p in M.PROFS)
    return '%s; N %s; refusing %d; ledgers %d naming %d; deletion records %d%s' % (
        'served' if r['status'] == 'ok' and r['served'] else r['status'], rules,
        len([o for o, f in r.get('row_values', {}).items() if f is not None and f[0] == 'const']),
        L.get('inforce', 0), L.get('names', 0), n,
        ', answered by a ledger %d' % L['answered'] if 'answered' in L else '')


# ------------------------------------------------------------------ the merge programs and deletion records
def part_records(host):
    """Copy 0 deletes the newest version of the root's row of pf with a deletion record and holds a deletion record
    of a version no file holds; copy 1 holds that version. Each program merges each way, into a fork."""
    setup_cells()
    world_on('trim')
    print('== what each merge program does with KeePass\'s deletion records (DeletedObjects): copy 0 deletes an entry'
          ' (the newest version of the root\'s row of r) with a deletion record and holds a deletion record of a version'
          ' no file holds; copy 1, synchronized before, holds that entry and neither record. Each program merges each'
          ' way into a fork of the two files; the target\'s records and that entry after it, read from the file')
    b = B.Bridge(host, 2, 'records')
    b.W.maxclients = 6
    ops = [('row', 0, 'root', 'pf', 'rw'), ('merge', 'kp_sync', 1, 0, ), ('del', 0, ('ver', TR.rp('root', 'pf'), 'new'), 1),
           ('lose', 0, TR.rp('N', 'pf'))]
    for k, op in enumerate(TP.ops_of('trim', ops)):
        assert CP.step(b, k, op), op
    d0, d1 = b.dump(0), b.dump(1)
    gone = sorted(set(d1['entries']) - set(d0['entries']))
    rec = sorted(set(d0['dels']) - set(d1['dels']))
    print('   copy 0: %d deletion records; copy 1: %d; the entry copy 0 deleted %s; copy 0\'s records copy 1 lacks %s' % (
        len(d0['dels']), len(d1['dels']), ', '.join(u[:8] for u in gone), ', '.join(u[:8] for u in rec)))
    for label, prog in C.PROGRAMS:
        for dd, s in ((1, 0), (0, 1)):
            c = TP.fork(b, 'records-cell')
            before = c.dump(dd)
            CP.step(c, 9, C.merge_op(prog, dd, s))
            after = c.dump(dd)
            src = d0 if s == 0 else d1
            arrived = sorted(u for u in src['dels'] if u not in before['dels'] and u in after['dels'])
            notarrived = sorted(u for u in src['dels'] if u not in before['dels'] and u not in after['dels'])
            kept = sorted(u for u in before['dels'] if u in after['dels'])
            dropped = sorted(u for u in before['dels'] if u not in after['dels'])
            entry = 'held' if gone and gone[0] in after['entries'] else 'not held'
            print('   %-28s into %d: source records arriving %d of %d, the target\'s own kept %d of %d (dropped %s);'
                  ' the entry %s after it; C %d' % (
                      label, dd, len(arrived), len(arrived) + len(notarrived), len(kept), len(kept) + len(dropped),
                      ', '.join(u[:8] for u in dropped) or 'none', entry, len(c.disagree) - len(b.disagree)))
            for x in C.c_lines(c, '      ')[len(C.c_lines(b, '      ')):]:
                print(x)


# ------------------------------------------------------------------ the cells
def part_cells(host, n, only=None):
    setup_cells()
    print('== P1 to P7 on real files, two copies, %d rounds; each sequence in the three worlds (prune: the deletion' % n)
    print('   records a ledger in force answers removed at every compaction; trim: the store as the fifth pull request')
    print('   builds it; plain: the store with no compaction), then every merge both ways by KeePassLib\'s five methods')
    print('   and four keepassxc-cli releases and a pairing in the copy merged into. Each cell: read.py\'s read of the')
    print('   merged file in each world, with the deletion records the file holds; the prune world held to the plain and')
    print('   the trim world by what each serves; C, steps where the file and the model disagreed, entry by entry (the')
    print('   deletion records among them) and in the read')
    tally = {}
    for label, what, ops in PR.hand_sequences(n):
        if only and label not in only:
            continue
        print()
        print('## %s: %s' % (label, what))
        reads, notes = {}, {}
        for name in WORLDS:
            world_on(name)
            b = B.Bridge(host, 2, 'cells-' + name)
            b.W.maxclients = 6
            steps = TP.ops_of(name, ops)
            for k, op in enumerate(steps):
                if not CP.step(b, k, op):
                    b.log.append('%2d %s (does not apply)' % (k, TR.op_text(op)))
            notes[name] = (len(b.disagree), len(b.readdiff), C.c_lines(b, '      '))
            reads[(name, 'before')] = (read(b, 0), read(b, 1))
            for prog_label, prog in C.PROGRAMS:
                for d, s in ((1, 0), (0, 1)):
                    c = TP.fork(b, 'cell-' + name)
                    k = len(steps)
                    CP.step(c, k, C.merge_op(prog, d, s))
                    r = read(c, d)
                    CP.step(c, k + 1, ('pair', d))
                    r2 = read(c, d)
                    reads[(name, prog, d)] = (r, r2, len(c.disagree) - len(b.disagree),
                                              len(c.readdiff) - len(b.readdiff),
                                              C.c_lines(c, '         ')[len(notes[name][2]):])
        world_on('trim')
        for name in WORLDS:
            dis, rdd, lines = notes[name]
            print('   %-6s before the merges: copy 0 %s | copy 1 %s [C entries %d, read %d]' % (
                name, line(reads[(name, 'before')][0]), line(reads[(name, 'before')][1]), dis, rdd))
            for x in lines[:4]:
                print(x)
        for prog_label, prog in C.PROGRAMS:
            for d, s in ((1, 0), (0, 1)):
                rp_, rp2, ce, cr, cl = reads[('prune', prog, d)]
                rt, rt2, cet, crt, clt = reads[('trim', prog, d)]
                rn, rn2, cen, crn, cln = reads[('plain', prog, d)]
                flags = []
                for when, a, t_, p_ in (('merged', rp_[0], rt[0], rn[0]), ('then paired', rp2[0], rt2[0], rn2[0])):
                    w = TR.wider(TP.serves(a), TP.serves(p_))
                    if w:
                        own = sorted(set(w) - set(TR.wider(TP.serves(t_), TP.serves(p_))))
                        flags.append('%s WIDER THAN NO COMPACTION%s: %s' % (
                            when, '' if own else ' (as unpruned)', ', '.join(w)))
                    w = TR.wider(TP.serves(a), TP.serves(t_))
                    if w:
                        flags.append('%s wider than unpruned: %s' % (when, ', '.join(w)))
                    if TR.wider(TP.serves(p_), TP.serves(a)):
                        flags.append('%s narrower than no compaction' % when)
                    if TR.wider(TP.serves(t_), TP.serves(a)):
                        flags.append('%s narrower than unpruned' % when)
                cls = 'wider' if any('WIDER' in f and '(as unpruned)' not in f for f in flags) else \
                    'wider as unpruned' if any('WIDER' in f for f in flags) else \
                    'narrower' if any('narrower' in f for f in flags) else \
                    'wider than unpruned' if flags else 'equal'
                tally[(label, cls)] = tally.get((label, cls), 0) + 1
                for w, x in (('prune', ce + cr), ('trim', cet + crt), ('plain', cen + crn)):
                    tally[('C', w)] = tally.get(('C', w), 0) + x
                tally[('deletion records after the merge', 'prune')] = \
                    tally.get(('deletion records after the merge', 'prune'), 0) + rp_[1]
                tally[('deletion records after the merge', 'trim')] = \
                    tally.get(('deletion records after the merge', 'trim'), 0) + rt[1]
                print('   %-28s into %d: %s [C %d, %d]' % (prog_label, d, '; '.join(flags) or 'equal across the worlds',
                                                          ce, cr))
                print('      prune  %s; then %s' % (line(rp_), line(rp2)))
                print('      trim   %s; then %s' % (line(rt), line(rt2)))
                print('      plain  %s; then %s' % (line(rn), line(rn2)))
                for x in cl:
                    print(x)
    print()
    print('== the cells by sequence, the prune world against the other two after the merge and after the pairing:')
    for key, c in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(key), c))


# ------------------------------------------------------------------ the growth run
def part_growth(host, name, total, every):
    import growth as G
    import random
    B.compaction()
    M.CHAIN = M.CARRY = RD.CHAIN = True
    M.DROP, M.CARRY_RECORD = False, 'stays'
    if S.WITHDRAWN not in S.KINDS:
        S.KINDS = S.KINDS + (S.WITHDRAWN,)
    M.TRIM = RD.TRIM = True
    M.PRUNE = RD.PRUNE = name == 'prune'
    B.PREFIX = 'pr-'
    print('== the growth run of b-growth (growth.py: one gate, %d clients, 5 names, 20 ruled nodes, writes drawn with'
          ' seed 20261116) under the ledger\'s configuration, the statements carried with the record staying, the'
          ' versions\' lists trimmed, a compaction after every %d writes, to %d writes; the deletion records a ledger'
          ' answers %s' % (10, every, total, 'removed at every compaction' if name == 'prune' else 'kept'))
    rng = random.Random(20261116)
    t0 = time.time()
    W = G.setup()
    W.maxclients = 10 ** 6
    work = os.path.join(B.WORK, B.PREFIX + 'growth-' + name)
    os.makedirs(work, exist_ok=True)
    for x in os.listdir(work):
        os.remove(os.path.join(work, x))

    def write(W, rng):
        v = W.fold(W.reps[0])
        if M.ANSWERS and 0.60 <= rng.random() < 0.75:
            c = rng.choice(sorted(M.ckey(c) for c in v['adm']))
            return W.step(('renew', 0, c, rng.choice(['forever', 'ask'])))
        return G.one_write(W, rng)

    def kinds(W):
        out = {}
        for u in W.reps[0].dels:
            e = W.EL.get(u)
            k = e.kind if e is not None else '?'
            out[k] = out.get(k, 0) + 1
        return ', '.join('%s %d' % x for x in sorted(out.items()))
    print(G.measure(host, W, 'start', os.path.join(work, 'g0.kdbx')))
    done, compactions = 0, 0
    marks = [m for m in (1000, 10000) if m <= total]
    for target in marks:
        while done < target:
            if write(W, rng):
                done += 1
                if done % every == 0 and done != target:
                    assert W.step(('compact', 0))
                    compactions += 1
        p = os.path.join(work, 'g%d-before.kdbx' % target)
        print(G.measure(host, W, '%d writes' % target, p))
        print('             deletion records by kind: %s; answered by a ledger in force %d' % (
            kinds(W), len(W.prunable(W.reps[0]))))
        assert W.step(('compact', 0))
        compactions += 1
        p = os.path.join(work, 'g%d-after.kdbx' % target)
        print(G.measure(host, W, 'compacted', p))
        print('             deletion records by kind: %s; answered by a ledger in force %d; pruned so far %d' % (
            kinds(W), len(W.prunable(W.reps[0])), W.stats.get('pruned-deletion-records', 0)))
        print('             compactions so far %d' % compactions)
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the shapes of STORE.md 643
def compose(host, nver, per, prune, tag):
    """trim.py's store of `nver` versions below the root, each naming `per` renewals at its own place, each renewal
    with its deletion record; Compact store; then the write above renewing every version once, trimmed. The pruning on
    or off. Answers (label, dump, file bytes) for each of the three moments."""
    B.compaction()
    M.TRIM = RD.TRIM = True
    M.PRUNE = RD.PRUNE = prune
    W = M.World(1, B.FLAGS)
    W.maxclients = 5
    rep = W.reps[0]
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    t = W.now()
    stand = []
    for k in range(nver):
        node = 'v%05d' % k
        nodes[node] = '%032x' % (0xee << 120 | k)
        obj = 'rule:' + node
        olds = []
        for j in range(per):
            e = W.mk('ver', obj, data=M.DOCS['r'])
            rep.dels[e.id] = t
            olds.append(e.id)
        e = W.mk('ver', obj, after=olds, data=M.DOCS['r'])
        rep.entries[e.id] = [e.id, t, True]
        stand.append(e)
    W.K[0] |= set(rep.entries)
    W.K[0].add(W.write_head(rep, set(e.id for e in stand)))
    out = [('before a compaction', file_of(host, W, nodes, tag + '-0'))]
    assert W.step(('compact', 0))
    out.append(('after Compact store', file_of(host, W, nodes, tag + '-1')))
    v = W.fold(rep)
    W.trim_names = v['replaced']
    t = W.now()
    new = []
    for e in stand:
        n = W.mk('ver', e.obj, after={e.id} | e.after, data=M.DOCS['rw'])
        rep.entries[n.id] = [n.id, t, True]
        new.append(n.id)
    W.trim_names = None
    W.K[0] |= set(new)
    W.K[0].add(W.write_head(rep, set(new)))
    out.append(('after the renewal that trims them', file_of(host, W, nodes, tag + '-2')))
    return out


def file_of(host, W, nodes, tag):
    """The model's copy written into a real file, as growth.py writes it: its dump and its bytes."""
    enc = S.Encoder(W, nodes)
    rep = W.reps[0]
    work = os.path.join(B.WORK, 'pr-big')
    os.makedirs(work, exist_ok=True)
    path = os.path.join(work, tag + '.kdbx')
    lines = []
    for u, (eid, mt, ok) in rep.entries.items():
        uu, title, strings, prot = enc.entry(eid)
        parts = ['A', uu, str(mt), kp.b64(title)]
        for k in sorted(strings):
            parts.append(('!' if k in prot else '') + k + '=' + kp.b64(strings[k]))
        lines.append('\t'.join(parts))
    for u, t in rep.dels.items():
        lines.append('\t'.join(['D', enc.u(u), str(t)]))
    host.run('new', path, '5a17c0de00000003', 'fast', B.TREE)
    spec = path + '.spec'
    with open(spec, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(lines) + '\n')
    host.run('patch', path, spec)
    os.remove(spec)
    d = host.dump(path, history=True)
    size = os.path.getsize(path)
    os.remove(path)
    return d, size


def part_big(host):
    B.PREFIX = 'pr-'
    print('== stores of the shapes of STORE.md 643 (2,000 versions below the root naming 400,000 renewals, 9,000 naming')
    print('   360,000), each renewal an identifier at its own version\'s place with its deletion record; written into')
    print('   real files by KeePassLib 2.62: before a compaction, after Compact store, and after a write above that renews')
    print('   every version once, trimmed; the deletion records a ledger in force answers removed at the compaction or')
    print('   kept. The sizes of the strings, the deletion records, the file\'s bytes, and read.py\'s read in this Python')
    print('   process, the median of 5 after a first')
    for nver, per in ((2000, 200), (9000, 40)):
        for prune in (True, False):
            print('## %d versions naming %s renewals, the deletion records %s' % (
                nver, '{:,}'.format(nver * per), 'pruned' if prune else 'kept'))
            for label, (d, size) in compose(host, nver, per, prune, '%d-%s' % (nver, 'p' if prune else 'k')):
                RD.PRUNE = True     # the deletion records a ledger answers, counted in both
                times = []
                for k in range(6):
                    t0 = time.perf_counter()
                    r = RD.read(d, history=True)
                    times.append(time.perf_counter() - t0)
                times = sorted(times[1:])
                store = dict(d, entries=dict((u, e) for u, e in d['entries'].items() if 'KPG.Kind' in e['strings']))
                print('   %-34s %s' % (label, TP.describe(store)))
                print('   %-34s file %s bytes; read %s, ledger names %s, deletion records a ledger answers %s, %.1f ms' % (
                    '', '{:,}'.format(size), r['status'], '{:,}'.format(r['ledger']['names']),
                    '{:,}'.format(r['ledger'].get('answered', 0)), times[2] * 1000))


def main():
    sys.stdout.reconfigure(line_buffering=True, newline='\n')
    t0 = time.time()
    part = sys.argv[1]
    host = kp.Host()
    try:
        if part == 'records':
            part_records(host)
        elif part == 'cells':
            part_cells(host, int(sys.argv[2]) if len(sys.argv) > 2 else 20,
                       sys.argv[3].split(',') if len(sys.argv) > 3 and sys.argv[3] != '-' else None)
        elif part == 'growth':
            part_growth(host, sys.argv[2], int(sys.argv[3]), int(sys.argv[4]))
        elif part == 'big':
            part_big(host)
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
