"""ADDED (auto compaction): the compaction at the plugin's own write on real files, the fourth pull request of
the compaction's chain, before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 auto.py PART [LINE]

Every part plays through bridge.Bridge under bridge.compaction() with crdt_model.AUTO on: every write of the
plugin's own first compacts where the store is whole, its next summary entry would name the line or more
summary entries and the compaction has something to do, in a single write. Every gate act is the model's write
path, written into a real .kdbx by KeePassLib 2.62; every merge is KeePassLib's or keepassxc-cli's; every file
is read by read.py.

Parts:
  cells LINE  C1 to C16 but C11 with the line at LINE names: each sequence, then every merge both ways by
              KeePassLib's five methods and four keepassxc-cli releases, then the acts that follow in the
              copy merged into, each cell held as compact.py cells holds it, and beside the same cell of the
              same history with no compaction at all (the line off, every press left out)
  merge       copies that meet after writing apart, at the plugin's ceilings: two copies, and three, that each
              write apart up to just below the line and then meet, with the line at 50% and at 90% of the
              room for the summary entry's names, as three measures of that room put it; what the merged
              file's next summary entry names and whether it fits, and what the first write after the merge
              does; then how far apart two copies can write before the merged store has no room
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bridge as B  # noqa: E402
import cases as C  # noqa: E402
import compact as CP  # noqa: E402
import kp  # noqa: E402
import read as RD  # noqa: E402
import crdt_model as M  # noqa: E402

seq, read, line, beyond, step, run_ops, bound = CP.seq, CP.read, CP.line, CP.beyond, CP.step, CP.run_ops, CP.bound


def setup(names):
    CP.setup()
    M.AUTO, M.AUTO_LINE = True, names
    B.PREFIX = 'au-'        # the databases of this configuration, under work\au-*


def off(f, *a, **kw):
    saved = M.AUTO
    M.AUTO = False
    try:
        return f(*a, **kw)
    finally:
        M.AUTO = saved


def compacted_steps(host, tag, ops):
    """The history played on files, and the steps whose write compacted first."""
    b = B.Bridge(host, 2, tag)
    marks = []
    for k, op in enumerate(ops):
        n = b.W.stats.get('auto-compacted', 0)
        if not step(b, k, op):
            b.log.append('%2d %s (does not apply)' % (k, seq([op])))
        if b.W.stats.get('auto-compacted', 0) != n:
            marks.append(k)
    return b, marks


# ------------------------------------------------------------------ cells
def part_cells(host, tag, names):
    setup(names)
    print('== C1 to C16 but C11 on files with every write of the plugin\'s own compacting first at the line of %d names,' % names)
    print('   two copies, every merge both ways. Each cell: what the merged file reads as, held to both copies just')
    print('   before the merge, to its own ideal and to every decision any gate made; then the acts that follow in')
    print('   that copy; and, where the history touches no ledger by hand, the same cell of the same history with no')
    print('   compaction at all (the line off, every press left out). C: steps where the file and the model')
    print('   disagreed, entry by entry and in the read.')
    tally = {}
    for hid, what, ops, then in CP.histories():
        print('## %s: %s' % (hid, what))
        b0, marks = compacted_steps(host, tag, ops)
        print('   %s' % ' ; '.join(seq([op]) + (' [compacted]' if k in marks else '') for k, op in enumerate(ops)))
        for x in b0.log:
            if 'does not apply' in x:
                print('   step %s' % x.strip())
        print('   before the merge: copy 0 %s | copy 1 %s [%s]' % (line(read(b0, 0)), line(read(b0, 1)), C.c_note(b0)))
        for x in C.c_lines(b0, '      '):
            print(x)
        tally[('writes that compacted first',)] = tally.get(('writes that compacted first',), 0) + len(marks)
        control = CP.control_of(ops)
        acc = CP.accepted_of(ops)
        for label, prog in C.PROGRAMS:
            cells = []
            for d, s in ((1, 0), (0, 1)):
                b, _ = compacted_steps(host, tag, ops)
                pre = (read(b, d), read(b, s))
                step(b, len(ops), C.merge_op(prog, d, s))
                o, _ = B.outcome(b, d)
                r = read(b, d)
                over = beyond(r, pre[0], pre[1])
                own = M.narrower(r, b.W.ideal(d), B.JUDGE)
                after = []
                for k, op in enumerate(bound(then, d)):
                    n = b.W.stats.get('auto-compacted', 0)
                    ok = step(b, len(ops) + 1 + k, op if op[0] != 'merge' else C.merge_op('Synchronize', op[2], op[3]))
                    after.append('%s %s%s' % (' '.join(map(str, op[:1] + op[2:])), 'applies' if ok else 'refused',
                                              ' [compacted]' if b.W.stats.get('auto-compacted', 0) != n else ''))
                r2 = read(b, d)
                imp = ' import' if prog == 'CreateNewUuids' else ''
                a = acc(CP.PLAIN.get(prog, 'xc')) if (own or B.cat(o) == 'WIDER') else None
                ctl = ''
                if control is not None:
                    bc = off(run_ops, host, 2, tag + 'c', control)
                    off(step, bc, len(control), C.merge_op(prog, d, s))
                    rc = read(bc, d)
                    own_c = M.narrower(rc, bc.W.ideal(d), B.JUDGE)
                    oc, _ = B.outcome(bc, d)
                    ctl = '; with no compaction: %s, oracle %s' % (line(rc), oc)
                    tally[('held to the store with no compaction',)] = tally.get(('held to the store with no compaction',), 0) + 1
                    if (own and not own_c) or (B.cat(o) == 'WIDER' and B.cat(oc) != 'WIDER'):
                        ctl += '; WIDER THAN WITH NO COMPACTION'
                        tally[('wider than with no compaction',)] = tally.get(('wider than with no compaction',), 0) + 1
                    if r['status'] == 'ok' and rc['status'] != 'ok':
                        ctl += '; SERVED WHERE THE STORE WITH NO COMPACTION STOPS'
                        tally[('served where the store with no compaction stops',)] = tally.get(
                            ('served where the store with no compaction stops',), 0) + 1
                    if r['status'] != 'ok' and rc['status'] == 'ok':
                        ctl += '; stopped where the store with no compaction serves'
                        tally[('stopped where the store with no compaction serves',)] = tally.get(
                            ('stopped where the store with no compaction serves',), 0) + 1
                key = (hid + imp, B.cat(o), 'BEYOND' if over else 'within',
                       ('accepted, ' + a if a else 'WIDER THAN ITS OWN IDEAL') if own else 'own ideal')
                tally[key] = tally.get(key, 0) + 1
                cells.append('into %d: %s; %s; %s; oracle %s%s; then %s: %s [%s]%s' % (
                    d, line(r), 'BEYOND BOTH COPIES: ' + over if over else 'within the copies',
                    (('wider than its own ideal, accepted (%s): ' % a if a else 'WIDER THAN ITS OWN IDEAL: ') + own)
                    if own else 'not wider than its own ideal',
                    o, ' (accepted: %s)' % a if a and not own else '', ', '.join(after) or 'nothing', line(r2), C.c_note(b), ctl))
                cells += C.c_lines(b, '      ')
            print('   %-22s %s' % (label, cells[0]))
            for x in cells[1:]:
                print('   %-22s %s' % ('', x))
    print('== tally (sequence, the oracle\'s class, against both copies just before the merge, against its own ideal):')
    for key, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(key), n))
    cells = [(k, n) for k, n in tally.items() if len(k) == 4]
    print('   cells %d; beyond both copies %d; wider than their own ideal %d, of them outside the accepted classes %d;'
          ' held to the store with no compaction %d, wider than with no compaction %d, served where it stops %d,'
          ' stopped where it serves %d; writes that compacted first, before the merges, %d'
          % (sum(n for k, n in cells), sum(n for k, n in cells if k[2] == 'BEYOND'),
             sum(n for k, n in cells if k[3] != 'own ideal'), sum(n for k, n in cells if k[3] == 'WIDER THAN ITS OWN IDEAL'),
             tally.get(('held to the store with no compaction',), 0), tally.get(('wider than with no compaction',), 0),
             tally.get(('served where the store with no compaction stops',), 0),
             tally.get(('stopped where the store with no compaction serves',), 0),
             tally.get(('writes that compacted first',), 0)))


# ------------------------------------------------------------------ the merge at the ceilings
BESIDE = len(B.S.dumps({'after': '', 'height': '9999', 'nonce': '0' * 32, 'v': '2'}))
MOST = (RD.MAX_WRITTEN - BESIDE + 1) // 33      # the most a summary entry names and still fits


def lines_at(share):
    """The line in names at `share` of the room for the summary entry's names, as three measures put it:
    the next summary entry's after held to the longest string the plugin writes (the measure of
    StoreRoom.PastHalf), its content held to the same (the string StoreRoom.HasRoom holds to the ceiling),
    and how many it names held to the most it can name and still fit."""
    after = next(n for n in range(1, MOST + 2) if n * 33 - 1 >= share * RD.MAX_WRITTEN)
    content = next(n for n in range(1, MOST + 2) if n * 33 - 1 + BESIDE >= share * RD.MAX_WRITTEN)
    named = next(n for n in range(1, MOST + 2) if n >= share * MOST)
    return (('its after against the longest string', after), ('its content against the longest string', content),
            ('its names against the most that fit', named))


def grow(b, i, n, k):
    """n summary entries the plugin replaced at copy i, each with its deletion record, and a summary entry
    over them, as the writes of the plugin's own before it left them: as compact.py's heads_deleted, at copy i,
    each at a height of its own above the highest the copy holds."""
    W = b.W
    rep = W.reps[i]
    before = rep.clone()
    t = W.now()
    v = W.fold(rep)
    top = max([h.height for h in v['heads']] + [0])
    for j in range(n):
        e = W.mk('head', 'store', height=top + 1 + j, data={'ref': frozenset(), 'prem': frozenset(), 'regs': frozenset()})
        rep.dels[e.id] = t
    W.K[i].add(W.write_head(rep, set()))
    W.Kever[i] |= W.K[i]
    b.readcheck(i, b.gate_write(i, before), k)


def room(r):
    x = r['keys']['room']
    return x['named'], x['content'], x['has']


def room_text(r):
    n, c, has = room(r)
    return 'names %s in a content of %s characters, %s' % ('{:,}'.format(n), '{:,}'.format(c),
                                                        'room' if has else 'NO ROOM, %s too many' % (
                                                            '{:,}'.format(n - MOST)))


def meet(host, tag, nrep, counts, names, compacted_apart=False):
    """Copies from a common compacted store, copy g then writing counts[g] times apart (synthesized, the
    next summary entry of each copy naming counts[g] + 1); with `compacted_apart`, each copy having compacted
    apart once before. Then Synchronize of every other copy into copy 0. Returns the bridge and lines."""
    M.AUTO_LINE = names
    b = B.Bridge(host, nrep, tag)
    k = 0
    for op in CP.base()[:4] + [('compact', 0)] + [('merge', 'kp_sync', j, 0) for j in range(1, nrep)]:
        ok = off(step, b, k, op if op[0] != 'merge' else C.merge_op('Synchronize', op[2], op[3]))
        assert ok, op
        k += 1
    for g in range(nrep):
        if compacted_apart:
            grow(b, g, max(names - 2, 0), k)
            k += 1
            assert off(step, b, k, ('compact', g))
            k += 1
        grow(b, g, max(counts[g] - 1, 0), k)
        k += 1
    each = [room(read(b, g))[0] for g in range(nrep)]
    for j in range(1, nrep):
        assert step(b, k, C.merge_op('Synchronize', 0, j))
        k += 1
    return b, k, each


def first_write(b, k, names):
    """The first write after the merge at copy 0: a pairing where the merged file has room, else the
    product's frozen store answers it 503 frozen and writes nothing; then a name, an act of the tab at OK,
    which compacts first where the store is past the line."""
    r = read(b, 0)
    out = []
    if room(r)[2]:
        n = b.W.stats.get('auto-compacted', 0)
        ok = step(b, k, ('pair', 0))
        out.append('a pairing %s%s' % ('applies' if ok else 'does not apply',
                                       ', compacting first' if b.W.stats.get('auto-compacted', 0) != n else ''))
        k += 1
    else:
        out.append('a pairing answered 503 frozen, nothing written (the product reads the file frozen, read.py %s)'
                   % r['status'])
    n = b.W.stats.get('auto-compacted', 0)
    ok = step(b, k, ('padd', 0, 'pz'))
    out.append('a name at OK %s%s' % ('applies' if ok else 'does not apply',
                                       ', compacting first' if b.W.stats.get('auto-compacted', 0) != n else ''))
    r = read(b, 0)
    out.append('then %s, %s, ledgers in force %d' % (r['status'], room_text(r), r['ledger']['inforce']))
    return out


def part_merge(host, tag):
    setup(3)
    print('== copies that write apart up to the line and then meet, at the plugin\'s ceilings: the next summary entry fits where its')
    print('   content is at most %s characters, so a summary entry names at most %s summary entries (MOST) once its' % (
        '{:,}'.format(RD.MAX_WRITTEN), '{:,}'.format(MOST)))
    print('   height has four digits. The line at a share of that room, as three measures put it:')
    for share in (0.5, 0.9):
        print('   %d%%: %s' % (round(share * 100), '; '.join('%s %s names' % (w, '{:,}'.format(n)) for w, n in lines_at(share))))
    print('   Each copy writes apart as far as it goes with no write that compacts: every write taken where the copy\'s')
    print('   next summary entry names fewer than the line, so each copy stops with its next summary entry naming the')
    print('   line, L. Writes are synthesized as compact.py\'s ceiling synthesizes them: summary entries replaced, each')
    print('   with its deletion record, and a summary entry over them.')
    for share in (0.5, 0.9):
        for what, names in lines_at(share):
            for nrep, apart in ((2, False), (2, True), (3, False)):
                counts = [names - 1] * nrep
                b, k, each = meet(host, tag + ('%d%s%d' % (nrep, 'b' if apart else 'a', names)), nrep, counts, names, apart)
                r = read(b, 0)
                print('## %d%%, %s, L %s: %d copies%s, each writing %s apart; each next summary entry names %s' % (
                    round(share * 100), what, '{:,}'.format(names), nrep,
                    ', each having compacted apart once before' if apart else ' from a common compaction',
                    '{:,}'.format(names - 1), ', '.join('{:,}'.format(x) for x in each)))
                print('   merged into copy 0: %s, %s [%s]' % (r['status'], room_text(r), C.c_note(b)))
                for x in first_write(b, k, names):
                    print('   ' + x)
                for x in C.c_lines(b, '      '):
                    print(x)
    print('== how far apart two copies from a common compaction can write before the merged store has no room for its')
    print('   next write: copy 0 writing a, copy 1 writing c apart, the merged next summary entry naming a + c + 1')
    for a, c in ((3970, 3970), (3970, 3971), (3971, 3971), (7149, 791), (7149, 792), (7149, 7149)):
        b, k, each = meet(host, tag + 'f%d_%d' % (a, c), 2, [a, c], 7150)
        r = read(b, 0)
        print('   a %s, c %s: each next summary entry names %s; merged: %s, %s' % (
            '{:,}'.format(a), '{:,}'.format(c), ', '.join('{:,}'.format(x) for x in each), r['status'], room_text(r)))


def main():
    sys.stdout.reconfigure(line_buffering=True, newline='\n')
    t0 = time.time()
    part = sys.argv[1]
    host = kp.Host()
    try:
        if part == 'cells':
            part_cells(host, 'ua', int(sys.argv[2]))
        elif part == 'merge':
            part_merge(host, 'um')
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
