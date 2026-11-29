"""ADDED (drop): the drop of the compaction's third pull request in the model, PLAN 2.3 and 4.3, played
before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 drop_runs.py PART, its output into out\\drop

Parts:
  d3     D3, the attacker's renewal from a dropped certificate, and its variants: each history, then every
         merge both ways, each merged copy read at its own clock beside its own ideal, every decision any
         gate made, both copies just before and the same history with no compaction; then the next write
         in the copy merged into

The store is the configuration of the compaction (compact_runs.py) with crdt_model.CHAIN and DROP on, the
amended rule 4 (ROOTS) on unless a part names the control.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'probe'))
import crdt_model as M  # noqa: E402
import compact_runs as CR  # noqa: E402
import seal_runs as SR  # noqa: E402

FLAGS = CR.HAND_FLAGS
PROGRAMS = CR.PROGRAMS


def setup(roots=True):
    CR.setup()
    M.CHAIN = M.DROP = True
    M.ROOTS = roots


def fmt(op):
    return CR.fmt(op)


def play(ops):
    W = M.World(2, FLAGS)
    W.maxclients = 6
    applied = [W.step(op) for op in ops]
    return W, applied


def certs_of(W):
    return sorted(c for c in W.notafter)


def adm_at(W, v, i):
    if v['status'] != 'ok' or not v['served']:
        return {}
    return M.at_clock(W, v, i)['adm']


def why(W, v, c):
    """Why a certificate is refused in a reading, by the rule that refuses it first."""
    if v['status'] != 'ok':
        return 'store %s' % v['status']
    if not v['served']:
        return 'no authority served'
    if c in v['adm']:
        return 'admitted' if not W.expired(c, 0) else 'admitted, past its dates'
    ch, stm = v['chain'], v['stm']
    if c in stm['taken']:
        return 'taken away'
    recs = ch['inforce'].get(c, [])
    if not recs:
        return 'no admission in force'
    e = ch['one'](c)
    if e is None:
        return 'refused by a decision or listed twice'
    o = e.frm
    seen = set()
    while o is not None and o not in seen:
        seen.add(o)
        st = stm['of'].get(o)
        if st:
            if not all(c in r for (r, f) in st):
                return 'rule 3 at %s' % o
            nxt = [f for (r, f) in st if f is not None]
            o, c = (nxt[0] if nxt else None), o
            continue
        s = ch['one'](o)
        if s is None:
            return 'rule 5 at %s' % o
        o, c = s.frm, o
    return 'rule 4 further back'


def line(W, v, i, watch):
    a = adm_at(W, v, i)
    out = []
    for c in watch:
        out.append('%s %s' % (c, 'ADMITTED' if c in a else 'refused (%s)' % why(W, v, c)))
    led = ''
    if v.get('replaced') is not None and v['status'] == 'ok':
        led = '; ledgers %d naming %d' % (len(v['ledgers']), len(v['replaced']))
    return 'store %s, %s%s' % (v['status'], ', '.join(out), led)


def wider(W, x, I, i):
    return M.narrower(M.at_clock(W, x, i), M.at_clock(W, I, i), W.reps[i].nodes)


def beyond(W, x, pre, d, s):
    a = adm_at(W, x, d)
    out = []
    for c in sorted(a):
        if all(c not in adm_at(W, p, j) for p, j in ((pre[0], d), (pre[1], s))):
            out.append('client %s admitted' % c)
    return '; '.join(out)


def cells(name, what, ops, watch, then=(), control=True, tally=None):
    print('## %s: %s' % (name, what))
    W, applied = play(ops)
    print('   %s' % ' ; '.join(fmt(op) + ('' if ok else ' (does not apply)') for op, ok in zip(ops, applied)))
    for i in (0, 1):
        print('   before the merges, copy %d at clock %d: %s' % (i, W.clock[i], line(W, W.fold(W.reps[i]), i, watch)))
    fails = M.run(list(ops), 2, FLAGS, check_conv=False)
    if fails:
        print('   properties of the history: %s' % ', '.join('%s at %d (%s)' % f for f in fails))
    plain = [op for op in ops if op[0] not in ('compact', 'compact+')]
    for label, prog in PROGRAMS:
        for d, s in ((0, 1), (1, 0)):
            X = W.clone()
            X.maxclients = 6
            pre = (X.fold(X.reps[d]), X.fold(X.reps[s]))
            X.step(CR.AR.merge_of(prog, d, s))
            x = X.fold(X.reps[d])
            own = wider(X, x, X.ideal(d), d)
            every = wider(X, x, CR.global_ideal(X, d), d)
            over = beyond(X, x, pre, d, s)
            flags = []
            if own:
                flags.append('BEYOND ITS OWN IDEAL: ' + own)
            if every and not own:
                flags.append(('an import into a copy that stays stale (STORE.md 640): ' if prog == 'import'
                              else 'BEYOND EVERY DECISION: ') + every)
            if over:
                flags.append('BEYOND BOTH COPIES: ' + over)
            if control:
                Y, _ = play(plain)
                Y.step(CR.AR.merge_of(prog, d, s))
                y = Y.fold(Y.reps[d])
                ya, xa = adm_at(Y, y, d), adm_at(X, x, d)
                more = sorted(c for c in xa if c not in ya)
                flags.append('with no compaction: %s' % line(Y, y, d, watch))
                if more:
                    flags.append('WIDER THAN WITH NO COMPACTION: %s' % ', '.join(more))
            after = []
            for op in then:
                op = tuple(d if z == 'D' else z for z in op)
                after.append('%s %s' % (fmt(op), 'applies' if X.step(op) else 'does not apply'))
            xa2 = X.fold(X.reps[d])
            if tally is not None:
                if prog != 'import':
                    k = (name, 'the attacker\'s renewal %s admitted, outside Create new IDs' % watch[-1])
                    tally[k] = tally.get(k, 0) + (watch[-1] in adm_at(X, x, d))
                for c in watch:
                    k = (name, c, 'ADMITTED' if c in adm_at(X, x, d) else 'refused')
                    tally[k] = tally.get(k, 0) + 1
                for f in flags:
                    if f.startswith('BEYOND') or f.startswith('WIDER'):
                        k = (name, f.split(':')[0])
                        tally[k] = tally.get(k, 0) + 1
            print('   %-44s into %d: %s%s; then %s: %s' % (
                label, d, line(X, x, d, watch), ''.join('; ' + f for f in flags),
                ', '.join(after) or 'nothing', line(X, xa2, d, watch)))


def d3_histories():
    X, Y, A = 'c0', 'c0.y', 'c0.a'
    owner = [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X)]
    late = [('clock', 0, 1), ('clock', 1, 1)]
    out = [
        ('D3', 'X (c0, the first certificate) taken by an attacker; its owner renews it to Y and gives it up at copy 0; '
               'the attacker renews it to Y\' (c0.a) at copy 1, the copy from before; both clocks past X\'s notAfter; '
               'copy 0 compacts, dropping X\'s statement and rooting Y',
         owner + [('renewcert', 1, 'c0', X, A)] + late + [('compact', 0)], (X, Y, A)),
        ('D3g', 'D3, the attacker giving X up at copy 1 as well, after its renewal there: copy 1\'s statement about X '
                'names Y\'',
         owner + [('renewcert', 1, 'c0', X, A), ('giveup', 1, X)] + late + [('compact', 0)], (X, Y, A)),
        ('D3t', 'D3 with X taken away on the tab at copy 0 by the operator instead of given up by its owner',
         [('renewcert', 0, 'c0', X, Y), ('takeaway', 0, X), ('renewcert', 1, 'c0', X, A)] + late + [('compact', 0)],
         (X, Y, A)),
    ]
    # X a renewal itself: the first certificate P (c0) renewed to X (c0.x) and given up before the copy; at
    # copy 0, at clock 1, X renewed to Y and given up; at copy 1 X renewed to Y'; both clocks past X's
    # notAfter; copy 0 compacts, dropping the statements about P and X
    P, X2, Y2, A2 = 'c0', 'c0.x', 'c0.y', 'c0.a'
    before = [('renewcert', 0, 'c0', P, X2), ('giveup', 0, P), ('merge', 'kp_sync', 1, 0)]
    mid = [('clock', 0, 1), ('renewcert', 0, 'c0', X2, Y2), ('giveup', 0, X2), ('renewcert', 1, 'c0', X2, A2)]
    end = [('clock', 0, 2), ('clock', 1, 2), ('compact', 0)]
    out.append(('D3n', 'X a renewal of the first certificate, given up before the copy; X renewed to Y at copy 0 '
                       'and given up, renewed to Y\' at copy 1; both clocks past X\'s notAfter; copy 0 compacts',
                before + mid + end, (X2, Y2, A2)))
    out.append(('D3ng', 'D3n, the attacker giving X up at copy 1 as well',
                before + mid + [('giveup', 1, X2)] + end, (X2, Y2, A2)))
    return out


def part_d3():
    setup()
    tally = {}
    print('== D3, the attacker\'s renewal from a dropped certificate (PLAN 4.3), in the model: crdt_model.CHAIN, DROP')
    print('   and ROOTS on. Each history, then every merge both ways; the merged copy read at its own clock beside')
    print('   its own ideal (every record it received, the dropped statements among them, a root standing for the')
    print('   admission it was written from), every decision any gate made, both copies just before, and the same')
    print('   history with no compaction; then a pairing in the copy merged into, its next write.')
    for name, what, ops, watch in d3_histories():
        cells(name, what, ops, watch, then=[('pair', 'D')], tally=tally)
    print('== tally (history, certificate or flag, cells):')
    for k, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(k), n))


def main():
    sys.stdout.reconfigure(newline='\n')
    part = sys.argv[1]
    if part == 'd3':
        part_d3()
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
