"""ADDED (carry): the statements of certificates taken away moved into the ledger, on real files (drop-plan
PLAN-DROP 5.3), before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 carry.py PART

Every part plays its sequences through bridge.Bridge under bridge.carry(): the configuration of the ledger
(bridge.compaction()) with STORE.md 648 in the model and in read.py, the record of kind `withdrawn` among the kinds
the file holds, and every statement in force carried into the ledger at every compaction and seal, the record
moving as the maintainer's answer 11 has it. Every gate act is the model's write path, written into a real .kdbx
by KeePassLib 2.62; every deletion and merge is KeePassLib's or keepassxc-cli's; every file is read by read.py,
held to the model's prediction entry by entry and in the read (C), to every decision any gate made, to its own
ideal, to both copies just before the merge and to the same cell of the same history with no compaction.

Parts:
  cells    D3s, D3, D3g, D3ng, D1, D2, D4, D5, D9, D10 and D11: each history once, then every merge both ways by
           KeePassLib's five methods and four keepassxc-cli releases, each cell a copy of the two files, then
           a pairing in the copy merged into; the same for the history with every compaction left out
  growth   ten clients renewing and giving the old certificate up, a compaction every 500 writes: the summary
           entry, the ledger and the file after 1,000 and 10,000 writes
  big      read.py over a ledger carrying 30,000 statements, composed in the probe and read from a dump
"""
import os
import random
import shutil
import statistics
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
import bridge as B  # noqa: E402
import cases as C  # noqa: E402
import kp  # noqa: E402
import read as RD  # noqa: E402
import restart as R  # noqa: E402
import store as S  # noqa: E402
import crdt_model as M  # noqa: E402
import carry_runs as CA  # noqa: E402
import drop_runs as DR  # noqa: E402


def setup():
    B.carry()


def seq(ops):
    return ' ; '.join(CA.fmt(op) for op in ops)


def run_ops(host, tag, ops):
    b = B.Bridge(host, 2, tag)
    for k, op in enumerate(ops):
        if not R.step(b, k, op):
            b.log.append('%2d %s (does not apply)' % (k, seq([op])))
    return b


def fork(b, tag):
    """A copy of the bridge and of its two files, under work\\<prefix><tag>, to play a cell on."""
    f = B.Bridge.__new__(B.Bridge)
    f.__dict__.update(b.__dict__)
    f.W = b.W.clone()
    f.W.maxclients = R.MAXCLIENTS
    f.enc = S.Encoder(f.W, b.enc.nodes)
    f.enc.uuid, f.enc.eid = dict(b.enc.uuid), dict(b.enc.eid)
    f.macs = dict(b.macs)
    f.log, f.disagree, f.readdiff = list(b.log), list(b.disagree), list(b.readdiff)
    f.dir = os.path.join(B.WORK, B.PREFIX + tag)
    os.makedirs(f.dir, exist_ok=True)
    for x in os.listdir(f.dir):
        os.remove(os.path.join(f.dir, x))
    f.files = [os.path.join(f.dir, 'f%d.kdbx' % i) for i in range(2)]
    for a, z in zip(b.files, f.files):
        shutil.copyfile(a, z)
    return f


def read(b, i):
    return b.as_model(B.rd(b.dump(i), B.DECIDED))


def line(r, watch):
    ch = r.get('chain', {})
    L = r.get('ledger', {})
    return '%s, %s; ledgers %d naming %d; statements %d (records %d, items %d, carried %d, deletion %d)' % (
        r['status'], ', '.join('%s %s' % (c, 'ADMITTED' if c in r['adm'] else 'refused') for c in watch),
        L.get('inforce', 0), L.get('names', 0), ch.get('statements', 0), ch.get('records', 0), ch.get('items', 0),
        ch.get('carried', 0), ch.get('told', 0))


def histories():
    """(name, what, ops, watch) on files."""
    X, Y, Z = 'c0', 'c0.y', 'c0.z'
    out = []
    seen = set()
    for ops in CA.D3S:
        pre = tuple(ops[:-1])
        if pre not in seen:
            seen.add(pre)
            out.append(('D3s-%d' % len(seen), 'a shrunk cell of recorded-drop\\d3-shrunk.txt, before its merge',
                        list(pre), CA.WATCH))
    for name, what, ops, watch in DR.d3_histories():
        if name in ('D3', 'D3g', 'D3ng'):
            out.append((name, what.split(';')[0], ops, watch))
    d1 = CA.d1_ops()
    out.append(('D1', 'a client renews weekly for a year, giving each old certificate up; compact', d1 + [('compact', 0)],
                ('c0', 'c0.50', 'c0.51')))
    out.append(('D2', 'the stale gate\'s give-up', [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X),
                                                   ('merge', 'kp_sync', 1, 0), ('compact', 0),
                                                   ('renewcert', 1, 'c0', Y, Z), ('giveup', 1, Y)], (X, Y, Z)))
    out.append(('D4', 'clear at copy 0 after the compaction; copy 1 holds X\'s admission',
                [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('compact', 0), ('clear', 0)], (X, Y)))
    out.append(('D5', 'two gates compact apart', [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('compact', 0),
                                                  ('pair', 1), ('renewcert', 1, 'c1', 'c1', 'c1.z'),
                                                  ('giveup', 1, 'c1'), ('compact', 1)], (X, Y, 'c1', 'c1.z')))
    out.append(('D9', 'a stale summary entry restating a carried statement brought back',
                [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('merge', 'kp_sync', 1, 0), ('compact', 0)], (X, Y)))
    out.append(('D10', 'D1, the ledger deleted for good with a deletion record, sealed',
                d1 + [('compact', 0), ('del', 0, ('led',), 1), ('reseal', 0)], ('c0', 'c0.50', 'c0.51')))
    out.append(('D11', 'D1, the ledger deleted for good with none, sealed',
                d1 + [('compact', 0), ('del', 0, ('led',), 0), ('reseal', 0)], ('c0', 'c0.50', 'c0.51')))
    return out


def part_cells(host, tag, only=None):
    print('== D3s, D3, D3g, D3ng, D1, D2, D4, D5, D9, D10 and D11 on files, two copies, every merge both ways by')
    print('   KeePassLib\'s five methods and four keepassxc-cli releases; each cell a copy of the two files the')
    print('   history left. Each cell: what the merged file reads as by read.py, held to both copies just before,')
    print('   to its own ideal, to every decision any gate made and to the same cell of the same history with')
    print('   every compaction left out, played on files as well; then a pairing in that copy. C: steps where the')
    print('   file and the model disagreed, entry by entry and in the read.')
    tally = {}
    for name, what, ops, watch in histories():
        if only and name not in only:
            continue
        print('## %s: %s' % (name, what))
        print('   %s' % seq(ops))
        b0 = run_ops(host, tag, ops)
        plain = [x for op in ops for x in M.plain_ops(op)]
        p0 = run_ops(host, tag + 'p', plain)
        for x in b0.log:
            if 'does not apply' in x:
                print('   step %s' % x.strip())
        print('   before the merge: copy 0 %s | copy 1 %s [%s]' % (line(read(b0, 0), watch), line(read(b0, 1), watch),
                                                                  C.c_note(b0)))
        print('   with no compaction: copy 0 %s | copy 1 %s [%s]' % (line(read(p0, 0), watch), line(read(p0, 1), watch),
                                                                    C.c_note(p0)))
        for x in C.c_lines(b0, '      ') + C.c_lines(p0, '      '):
            print(x)
        for label, prog in C.PROGRAMS:
            for d, s in ((1, 0), (0, 1)):
                b, p = fork(b0, tag + 'x'), fork(p0, tag + 'y')
                pre = (read(b, d), read(b, s))
                n0 = (len(b.disagree), len(b.readdiff))
                R.step(b, len(ops), C.merge_op(prog, d, s))
                R.step(p, len(plain), C.merge_op(prog, d, s))
                o, _ = B.outcome(b, d)
                r, rp = read(b, d), read(p, d)
                over = R.beyond(r, pre[0], pre[1])
                own = M.narrower(r, b.W.ideal(d), B.JUDGE)
                w = M.wider_copy(r, rp, B.JUDGE)
                eq = 'equal' if not w and M.plain_summary(r) == M.plain_summary(rp) else (
                    'WIDER THAN WITH NO COMPACTION: ' + w if w else 'NARROWER THAN WITH NO COMPACTION: %s against %s' % (
                        line(r, watch), line(rp, watch)))
                if w and rp['status'] != 'ok' and not own:
                    eq = 'served where the store with no compaction stops (%s), within its own ideal' % rp['status']
                R.step(b, len(ops) + 1, ('pair', d))
                R.step(p, len(plain) + 1, ('pair', d))
                r2, rp2 = read(b, d), read(p, d)
                w2 = M.wider_copy(r2, rp2, B.JUDGE)
                eq2 = 'equal' if not w2 and M.plain_summary(r2) == M.plain_summary(rp2) else (
                    'WIDER' if w2 else 'NARROWER')
                cn = (len(b.disagree) - n0[0], len(b.readdiff) - n0[1])
                print('   %-22s into %d: %s; %s; %s; oracle %s; with no compaction: %s; after the pairing %s;'
                      ' C entries %d, read %d' % (
                          label, d, line(r, watch), 'BEYOND BOTH COPIES: ' + over if over else 'within the copies',
                          'BEYOND ITS OWN IDEAL: ' + own if own else 'not beyond its own ideal', o, eq, eq2, cn[0], cn[1]))
                for x in C.c_lines(b, '      ')[n0[0] + n0[1]:]:
                    print(x)
                key = (name, B.cat(o), 'BEYOND' if over else 'within', 'BEYOND ITS OWN IDEAL' if own else 'own ideal',
                       eq.split(':')[0].split(' (')[0])
                tally[key] = tally.get(key, 0) + 1
                tally[('C entries',)] = tally.get(('C entries',), 0) + cn[0]
                tally[('C read',)] = tally.get(('C read',), 0) + cn[1]
                if eq2 != 'equal':
                    tally[(name, 'after the pairing ' + eq2)] = tally.get((name, 'after the pairing ' + eq2), 0) + 1
    print('== tally (history, the oracle\'s class, against both copies just before the merge, against its own ideal,'
          ' against the store with no compaction):')
    for key, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(key), n))
    cells = [(k, n) for k, n in tally.items() if len(k) == 5]
    print('   cells %d; beyond both copies %d; beyond their own ideal %d; equal to the store with no compaction %d,'
          ' wider %d, narrower %d, served where it stops %d; C entries %d, read %d' % (
              sum(n for k, n in cells), sum(n for k, n in cells if k[2] == 'BEYOND'),
              sum(n for k, n in cells if k[3] != 'own ideal'), sum(n for k, n in cells if k[4] == 'equal'),
              sum(n for k, n in cells if k[4].startswith('WIDER')), sum(n for k, n in cells if k[4].startswith('NARROWER')),
              sum(n for k, n in cells if k[4].startswith('served')), tally.get(('C entries',), 0),
              tally.get(('C read',), 0)))


# ------------------------------------------------------------------ growth
def part_growth(host, tag, total, every):
    import growth as G
    rng = random.Random(20261130)
    t0 = time.time()
    W = M.World(1, B.FLAGS)
    W.maxclients = 10 ** 6
    while len(W.fold(W.reps[0])['adm']) < 10:
        assert W.step(('pair', 0))
    work = os.path.join(B.WORK, B.PREFIX + tag)
    os.makedirs(work, exist_ok=True)
    for x in os.listdir(work):
        os.remove(os.path.join(work, x))
    print('== the growth run: one gate, ten clients, each write a renewal of a client drawn with seed 20261130 or'
          ' the give-up of that client\'s certificate before it, in turn; a compaction after every %d writes; at'
          ' each mark the summary entry, the file, the ledger and read.py\'s room' % every)

    def ledger_line(path):
        d = host.dump(path, history=B.DECIDED)
        leds = [e for e in d['entries'].values() if e['strings'].get('KPG.Kind') == S.LEDGER_KIND]
        names = [v for e in leds for k, v in e['strings'].items() if k.startswith('KPG.S.')]
        carried = [v for e in leds for k, v in e['strings'].items() if k.startswith('KPG.W.')]
        r = RD.read(d, history=B.DECIDED)
        room = r['keys']['room']
        return ('             ledger: %d record, %d KPG.S strings, %s characters; %d KPG.W strings, %s characters,'
                ' %s statements; records of kind withdrawn present %d; read %s, admitted %d; room: the next summary'
                ' entry names %d in %s characters of content, %d items' % (
                    len(leds), len(names), '{:,}'.format(sum(len(x) for x in names)), len(carried),
                    '{:,}'.format(sum(len(x) for x in carried)), '{:,}'.format(r['chain']['carried']),
                    r['chain']['records'], r['status'], len(r['adm']), room['named'], '{:,}'.format(room['content']),
                    room['items']))
    print(G.measure(host, W, 'start', os.path.join(work, 'g0.kdbx')))
    done, compactions, pending = 0, 0, {}
    for target in [m for m in (10, 100, 1000, 10000) if m <= total]:
        while done < target:
            v = W.fold(W.reps[0])
            keys = sorted(set(M.ckey(c) for c in v['adm']))
            c = rng.choice(keys)
            if c in pending:
                ok = W.step(('giveup', 0, pending.pop(c)))
            else:
                old = max((x for x in v['adm'] if M.ckey(x) == c), key=lambda x: (len(x), x))
                ok = W.step(('renewcert', 0, c, old))
                if ok:
                    pending[c] = old
            if ok:
                done += 1
                if done % every == 0:
                    assert W.step(('compact', 0))
                    compactions += 1
        p = os.path.join(work, 'g%d.kdbx' % target)
        print(G.measure(host, W, '%d writes' % target, p))
        print(ledger_line(p))
        v = W.fold(W.reps[0])
        print('             the model: statements %d, carried %d, items in force %d; compactions so far %d, %.0f s' % (
            len(v['stm']['stmts']), len(v['stm']['carried']), CA.items_live(v), compactions, time.time() - t0))


# ------------------------------------------------------------------ a ledger carrying 30,000 statements
def part_big(count):
    print('== read.py over a store whose ledger carries %s statements of certificates taken away, composed in the'
          ' probe and read from a dump (no KeePass), beside the same statements as records each restated by an item'
          ' of the summary entry: the read, and its time, the median of 21 after a first' % '{:,}'.format(count))
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    out = []
    for carried in (True, False):
        W = M.World(1, B.FLAGS)
        W.maxclients = 5
        rep = W.reps[0]
        t = W.now()
        stmts = []
        for k in range(count):
            e = W.mk('wd', 'c0.x%d' % k)
            e.ren, e.frm = frozenset(['c0.x%d' % (k + 1)]), ('c0.x%d' % (k - 1) if k else None)
            stmts.append((e.id, e.obj, e.ren, e.frm, e.na))
            if not carried:
                rep.entries[e.id] = [e.id, t, True]
        if carried:
            e = W.mk('led', 'store', after=())
            e.data = {'wd': frozenset(stmts)}
            rep.entries[e.id] = [e.id, t, True]
        W.K[0].add(W.write_head(rep, set()))
        enc = S.Encoder(W, nodes)
        entries = {}
        for eid in sorted(eid for u, (eid, mt, ok) in rep.entries.items() if u == eid):
            u, title, s, prot = enc.entry(eid)
            entries[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root'], 'title': title}
        dump = {'root': nodes['root'], 'groups': {nodes['N']: {'parent': nodes['root']}},
                'dels': {enc.u(x): 0 for x in rep.dels}, 'entries': entries}
        r = RD.read(dump, history=True)
        v = W.fold(rep)
        strs = [x for s in entries.values() for k, x in s['strings'].items() if k.startswith('KPG.W.')]
        times = []
        for k in range(22):
            t0 = time.perf_counter()
            RD.read(dump, history=True)
            times.append(time.perf_counter() - t0)
        times = sorted(times[1:])
        out.append('   %s: records %d; KPG.W strings %d, %s characters; read %s, statements %s (carried %s), the model'
                   ' %s, %s statements; room %s, items %s; the read %.1f ms at the median of 21 after a first, %.1f ms'
                   ' to %.1f ms' % (
                       'carried by the ledger' if carried else 'records each restated by an item', len(entries),
                       len(strs), '{:,}'.format(sum(len(x) for x in strs)), r['status'],
                       '{:,}'.format(r['chain']['statements']), '{:,}'.format(r['chain']['carried']), v['status'],
                       '{:,}'.format(len(v['stm']['stmts'])), 'has' if r['keys']['room']['has'] else 'NONE',
                       '{:,}'.format(r['keys']['room']['items']), statistics.median(times) * 1000,
                       times[0] * 1000, times[-1] * 1000))
    for x in out:
        print(x)


def main():
    sys.stdout.reconfigure(line_buffering=True, newline='\n')
    setup()
    t0 = time.time()
    part = sys.argv[1]
    if part == 'big':
        part_big(int(sys.argv[2]) if len(sys.argv) > 2 else 30000)
        print('== %.0f s' % (time.time() - t0))
        return
    host = kp.Host()
    try:
        if part == 'cells':
            part_cells(host, 'cc', sys.argv[2].split(',') if len(sys.argv) > 2 else None)
        elif part == 'growth':
            part_growth(host, 'cg', int(sys.argv[2]) if len(sys.argv) > 2 else 10000,
                        int(sys.argv[3]) if len(sys.argv) > 3 else 500)
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
