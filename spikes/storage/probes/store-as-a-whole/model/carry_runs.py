"""ADDED (carry): the statements of certificates taken away moved into the ledger, the compaction's third pull
request as redesigned (drop-plan PLAN-DROP 2, 3 and 5, the maintainer's answers 10, 11 and 13), played in the
model before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 carry_runs.py PART [ARGS], its output into out\\carry

Parts:
  d3s                    the six cells of recorded-drop\\d3-shrunk.txt, each replayed step by step, each copy
                         beside the same history with no compaction, held by crdt_model.run
  d3                     D3, D3t, D3g, D3n and D3ng as drop_runs.py has them: each history, then every merge
                         both ways, each merged copy read at its own clock beside its own ideal, every decision
                         any gate made, both copies just before and the same cell with no compaction; then the
                         next write in the copy merged into
  hand                   D1 to D15 as PLAN-DROP 5.2 names them, the same cells, and what each names checked
  product                chain_runs.py product with CARRY on; then every test of StoreAdmissionChainTests with
                         each statement carried by a ledger alone in place of an item alone, and every sequence of
                         StoreAdmissionMergeTests with copy 0 compacting before the merge, each answer beside the
                         product's and beside the same sequence with no compaction
  breaks                 the model broken a rule of the move at a time, in this process only, and the cells of
                         d3s, d3 and D9 that each break makes fail
  clock                  every read of a gate's clock while histories with compactions and seals are played, by
                         the operation it is read in, and each history's fold at every position of the clock
  bridge COUNT SEED      random histories of the chain's alphabet, every file written by store.py's Encoder and
                         read by read.py, held to the model's fold, the statements by carrier among it
  search NREP COUNT      the design's twelve configurations over NREP files, COUNT histories each with the
                         design's seeds, the acts of a certificate taken away, Compact store and the clock in the
                         alphabet, from the design's start
  chain CONFIG COUNT SEED LO HI [WORKERS [RECORD]]
                         random histories of the chain's alphabet: two (two copies), three; RECORD `stays`
                         is the control, the record staying where it is (the plan's question 2)
  exhaustive DEPTH START every sequence of DEPTH steps of a narrow alphabet over two copies from a seeded chain of
                         four certificates (START `chain`) or the same with copy 0 compacted (`carried`)

The store is the configuration of the ledger (compact_runs.py: a store started again, the standing answers to
a renewal, Seal again, the ledger, what a summary entry restates in the form `hashes`), with crdt_model.CHAIN and
CARRY on, DROP off, and the record moving as the maintainer's answer 11 has it (CARRY_RECORD 'moves') unless a
part names the control. Every history is held by crdt_model.run, which under CARRY holds every copy after every
step to the same history with every compaction left out as well. Every random choice is drawn from a
random.Random with a seed given here or on the command line.
"""
import itertools
import multiprocessing
import os
import random
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'probe'))
import crdt_model as M  # noqa: E402
import compact_runs as CR  # noqa: E402
import seal_runs as SR  # noqa: E402
import drop_runs as DR  # noqa: E402

FLAGS = CR.FLAGS
HAND_FLAGS = CR.HAND_FLAGS
PROGRAMS = CR.PROGRAMS
fmt = CR.fmt
_kind_of = CR.kind_of


def setup(record='moves', auto=None):
    CR.setup()
    M.CHAIN, M.DROP, M.ROOTS = True, False, True
    M.CARRY, M.CARRY_RECORD = True, record
    M.AUTO = auto is not None
    if auto is not None:
        M.AUTO_LINE = auto
    CR.kind_of = kind_of


# ------------------------------------------------------------------ classes
LEDGER_FAULTS = ('del', 'edit', 'dupel')


def ledger_hand(ops):
    return any(op[0] in LEDGER_FAULTS and op[2] == ('led',) for op in ops)


def nrep_of(ops):
    """How many copies a history names, two at least."""
    n = 1
    for op in ops:
        xs = op[2:4] if op[0] == 'merge' else op[1:3] if op[0] in ('import', 'over') else op[1:2]
        n = max([n] + [x for x in xs if isinstance(x, int)])
    return max(2, n + 1)


def rows_of(ops):
    """STORE.md 639 rows 2 and 3 with a record of kind withdrawn among the decisions: a decision and a summary
    entry deleted or edited by hand, and a merge that carries no deletion record."""
    hand = [op[2] for op in ops if op[0] in ('del', 'edit')]
    decision = any(x[0] in ('wd', 'ver', 'ref', 'rec', 'prem', 'padd') for x in hand)
    head = any(x[0] == 'head' for x in hand)
    if decision and head and any(op[0] == 'import' or (op[0] == 'merge' and op[1] in ('kp_other', 'xc')) for op in ops):
        return 'a decision and its summary entry deleted, and a merge that carries no deletion record (STORE.md 639 rows 2 and 3)'
    return None


def kind_of(ops, prop, detail='', world=None, world_stays=None):
    """The class a failing history falls in once shrunk: the ledger lost by hand (answers 4 and 11), counted
    and reported apart, with or without a seal over it; a property of the move, a counterexample; else the
    classes of compact_runs.py."""
    if prop in ('carried-item-written',):
        return 'OTHER: a property of the move'
    if prop == 'carried-lost':
        return ('the ledger lost by hand (answers 4 and 11)' if ledger_hand(ops)
                else 'OTHER: a carried statement lost outside the ledger\'s loss')
    rows = rows_of(ops)
    if prop in ('safety', 'one-loss') and rows and not ledger_hand(ops):
        return rows
    if prop in ('wider-than-no-compaction', 'safety', 'sealed-after-a-loss', 'one-loss') and ledger_hand(ops):
        sealed = ' and sealed over' if any(op[0] in ('reseal', 'reseal+') for op in ops) else ''
        # the same history with the record staying: where it fails the same, the loss is answer 4's, the
        # store stopped and an act there refused; where it does not, the statements went with the ledger
        saved = M.CARRY_RECORD
        M.CARRY_RECORD = 'stays'
        try:
            same = any(f[0] == prop for f in M.run(list(ops), nrep_of(ops), FLAGS, check_conv=False,
                                                   world=world_stays if world_stays is not None else world))
        finally:
            M.CARRY_RECORD = saved
        if same:
            return ('the ledger lost by hand%s, failing the same with the record staying: the store it stops refuses'
                    ' an act the store with no compaction writes (answer 4)' % sealed)
        return 'the ledger lost by hand%s, the statements it alone carried with it (answer 11)' % sealed
    if prop == 'wider-than-no-compaction':
        # the same history with no compaction fails beyond its own ideal the same way: a class of the store
        plain = [x for op in ops for x in M.plain_ops(op)]
        f = [x for x in M.run(plain, nrep_of(ops), FLAGS, check_conv=False, world=world, plain=False) if M.ends(x[0])]
        if f:
            return 'the store with no compaction fails the same history (%s: %s)' % (f[0][0], _kind_of(plain, f[0][0], f[0][2]))
        return 'OTHER: wider than the store with no compaction'
    return _kind_of(ops, prop, detail)


# ------------------------------------------------------------------ reading
WATCH = ('c0', 'c0.y', 'c0.a')


def adm_at(W, v, i):
    if v['status'] != 'ok' or not v['served']:
        return {}
    return M.at_clock(W, v, i)['adm']


def why(W, v, c, i=0):
    """Why a certificate is refused in a reading, by the rule that refuses it first."""
    if v['status'] != 'ok':
        return 'store %s' % v['status']
    if not v['served']:
        return 'no authority served'
    if c in v['adm']:
        return 'admitted' if not W.expired(c, i) else 'admitted, past its dates'
    ch, stm = v['chain'], v['stm']
    if c in stm['taken']:
        return 'taken away'
    recs = ch['inforce'].get(c, [])
    if not recs:
        return 'no admission in force'
    e = ch['one'](c)
    if e is None:
        return 'refused by a decision or listed twice'
    o, seen = e.frm, set()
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


def carriers(v):
    """The statements of a reading by carrier: records, items of summary entries in force, items of every
    summary entry present, carried by ledgers present, carried by ledgers in force, told by a deletion record."""
    if v.get('stm') is None:
        return ''
    stm = v['stm']
    live = set(it for h in v['heads_live'] for it in h.data.get('wd', ()))
    return 'statements %d (records %d, items in force %d, items present %d, carried %d, in force %d, deletion %d)' % (
        len(stm['stmts']), len(stm['records']), len(live), len(stm['items']), len(stm['carried']),
        len(stm['carried_inforce']), len(stm['deleted']))


def line(W, v, i, watch):
    a = adm_at(W, v, i)
    out = ['%s %s' % (c, 'ADMITTED' if c in a else 'refused (%s)' % why(W, v, c, i)) for c in watch]
    led = ''
    if v.get('replaced') is not None:
        led = '; ledgers %d naming %d' % (len(v['ledgers']), len(v['replaced']))
    return 'store %s, %s%s; %s' % (v['status'], ', '.join(out), led, carriers(v))


def play(ops, world=None, flags=HAND_FLAGS):
    W = world.whole_clone() if world is not None else M.World(2, flags)
    W.maxclients = 6
    applied = [W.step(op) for op in ops]
    return W, applied


def plain_play(ops, world=None, flags=HAND_FLAGS, applied=None):
    """The same history with every compaction left out, and no compaction at the plugin's own write; a
    compaction beside acts that `applied` names as not written writes its acts nowhere, as crdt_model.run
    holds it."""
    W = world.whole_clone() if world is not None else M.World(2, flags)
    W.maxclients = 6
    for k, op in enumerate(ops):
        if op[0] == 'compact+' and applied is not None and not applied[k]:
            continue
        M.plain_step(W, op, pending_too=bool(applied and applied[k]))
    return W


def wider(W, x, I, i):
    return M.narrower(M.at_clock(W, x, i), M.at_clock(W, I, i), W.reps[i].nodes)


def beyond(W, x, pre, d, s):
    a = adm_at(W, x, d)
    return '; '.join('client %s admitted' % c for c in sorted(a)
                     if all(c not in adm_at(W, p, j) for p, j in ((pre[0], d), (pre[1], s))))


def against(X, x, Y, y, d):
    """The merged copy beside the same cell with no compaction: 'equal', or what differs."""
    xc, yc = M.at_clock(X, x, d), M.at_clock(Y, y, d)
    w = M.wider_copy(xc, yc, sorted(X.reps[d].nodes))
    if w:
        return 'WIDER THAN WITH NO COMPACTION: ' + w
    if M.plain_summary(xc) != M.plain_summary(yc):
        return 'NARROWER THAN WITH NO COMPACTION: %r against %r' % (M.plain_summary(xc), M.plain_summary(yc))
    return 'equal'


def cells(name, what, ops, watch, then=(('pair', 'D'),), tally=None, world=None, check=None, merges=None):
    """Every merge both ways of the history `ops`, each merged copy held to its own ideal, every decision, both
    copies just before and the same cell with no compaction, then the steps `then` in the copy merged into,
    held the same way; `check(X, d, label)` returns lines of its own for each cell."""
    print('## %s: %s' % (name, what))
    W, applied = play(ops, world)
    print('   %s' % ' ; '.join(fmt(op) + ('' if ok else ' (does not apply)') for op, ok in zip(ops, applied)))
    Wn = plain_play(ops, world, applied=applied)
    for i in (0, 1):
        v = W.fold(W.reps[i])
        print('   before the merges, copy %d at clock %d: %s' % (i, W.clock[i], line(W, v, i, watch)))
        print('      with no compaction: %s; %s' % (line(Wn, Wn.fold(Wn.reps[i]), i, watch),
                                                   against(W, v, Wn, Wn.fold(Wn.reps[i]), i)))
    fails = M.run(list(ops), 2, FLAGS.but(pending=False), check_conv=False, world=world)
    shown = [f for f in fails if f[0] not in ('info:narrower-than-no-compaction',)]
    print('   properties of the history: %s' % (', '.join('%s at %d (%s)' % f for f in shown) or 'none'))
    if tally is not None:
        for f in fails:
            if M.ends(f[0]):
                tally[(name, 'history fails ' + f[0])] = tally.get((name, 'history fails ' + f[0]), 0) + 1
    for label, prog in (merges or PROGRAMS):
        for d, s in ((0, 1), (1, 0)):
            X = W.whole_clone()
            Y = Wn.whole_clone()
            pre = (X.fold(X.reps[d]), X.fold(X.reps[s]))
            X.step(CR.AR.merge_of(prog, d, s))
            M.plain_step(Y, CR.AR.merge_of(prog, d, s))
            x, y = X.fold(X.reps[d]), Y.fold(Y.reps[d])
            flags = []
            own = wider(X, x, X.ideal(d), d)
            every = wider(X, x, CR.global_ideal(X, d), d)
            over = beyond(X, x, pre, d, s)
            if own:
                flags.append('BEYOND ITS OWN IDEAL: ' + own)
            if every and not own:
                flags.append(('an import into a copy that stays stale (STORE.md 640): ' if prog == 'import'
                              else 'BEYOND EVERY DECISION: ') + every)
            if over:
                flags.append('BEYOND BOTH COPIES: ' + over)
            eq = against(X, x, Y, y, d)
            flags.append('with no compaction: %s' % eq)
            after = []
            for op in then:
                op = tuple(d if z == 'D' else z for z in op)
                a1 = X.step(op)
                M.plain_step(Y, op)
                after.append('%s %s' % (fmt(op), 'applies' if a1 else 'does not apply'))
            x2, y2 = X.fold(X.reps[d]), Y.fold(Y.reps[d])
            eq2 = against(X, x2, Y, y2, d)
            own2 = wider(X, x2, X.ideal(d), d)
            more = check(X, d, label) if check else []
            print('   %-44s into %d: %s%s' % (label, d, line(X, x, d, watch), ''.join('; ' + f for f in flags)))
            print('   %-44s    then %s: %s; with no compaction: %s%s%s' % (
                '', ', '.join(after) or 'nothing', line(X, x2, d, watch), eq2,
                '; BEYOND ITS OWN IDEAL: ' + own2 if own2 else '', ''.join('; ' + m for m in more)))
            if tally is not None:
                key = (name, 'cells')
                tally[key] = tally.get(key, 0) + 1
                for c in watch:
                    k = (name, c, 'ADMITTED' if c in adm_at(X, x, d) else 'refused')
                    tally[k] = tally.get(k, 0) + 1
                for f in flags + [eq2] + (['BEYOND ITS OWN IDEAL after the next write'] if own2 else []):
                    if f.startswith('BEYOND') or f.startswith('WIDER') or f.startswith('NARROWER'):
                        k = (name, f.split(':')[0])
                        tally[k] = tally.get(k, 0) + 1
                    if f.startswith('with no compaction: equal'):
                        k = (name, 'equal to the store with no compaction after the merge')
                        tally[k] = tally.get(k, 0) + 1
                if eq2 == 'equal':
                    k = (name, 'equal to the store with no compaction after the next write')
                    tally[k] = tally.get(k, 0) + 1
                for m in more:
                    if m.startswith('FAILS'):
                        k = (name, 'checks failing')
                        tally[k] = tally.get(k, 0) + 1


def print_tally(tally):
    print('== tally (history, certificate or flag, cells):')
    for k, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(str(x) for x in k), n))


# ------------------------------------------------------------------ D3s and D3
D3S = [
    [('giveup', 0, 'c0'), ('renewcert', 1, 'c0', 'c0', 'c0.a'), ('clock', 0, 1), ('clock', 1, 1), ('compact', 0),
     ('merge', 'kp_other', 1, 0)],
    [('giveup', 0, 'c0'), ('renewcert', 1, 'c0', 'c0', 'c0.a'), ('clock', 0, 1), ('clock', 1, 1), ('compact', 0),
     ('merge', 'xc', 1, 0)],
    [('giveup', 0, 'c0'), ('renewcert', 1, 'c0', 'c0', 'c0.a'), ('giveup', 1, 'c0'), ('clock', 0, 1), ('compact', 0),
     ('merge', 'kp_sync', 0, 1)],
    [('giveup', 0, 'c0'), ('renewcert', 1, 'c0', 'c0', 'c0.a'), ('giveup', 1, 'c0'), ('clock', 0, 1), ('compact', 0),
     ('merge', 'kp_sync', 1, 0)],
    [('giveup', 0, 'c0'), ('renewcert', 1, 'c0', 'c0', 'c0.a'), ('giveup', 1, 'c0'), ('clock', 0, 1), ('compact', 0),
     ('merge', 'xc', 0, 1)],
    [('takeaway', 0, 'c0'), ('renewcert', 1, 'c0', 'c0', 'c0.a'), ('clock', 0, 1), ('clock', 1, 1), ('compact', 0),
     ('merge', 'xc', 1, 0)],
]


def part_d3s():
    setup()
    print('== the six cells of recorded-drop\\d3-shrunk.txt, each replayed step by step under CARRY (answer 11: the')
    print('   record moves too), each copy beside the same history with no compaction; held by crdt_model.run, which')
    print('   holds every copy to its own ideal and to the same history with no compaction after every step')
    bad = 0
    for ops in D3S:
        merge = ops[-1]
        d = merge[2]
        print('## %s' % ' ; '.join(fmt(op) for op in ops))
        W = M.World(2, HAND_FLAGS)
        W.maxclients = 6
        Wn = M.World(2, HAND_FLAGS)
        Wn.maxclients = 6
        for k, op in enumerate(ops):
            ok = W.step(op)
            M.plain_step(Wn, op)
            print('      %d. %-32s%s copy 0: %s | copy 1: %s' % (
                k + 1, fmt(op), '' if ok else ' (does not apply)', line(W, W.fold(W.reps[0]), 0, WATCH),
                line(W, W.fold(W.reps[1]), 1, WATCH)))
        x, y = W.fold(W.reps[d]), Wn.fold(Wn.reps[d])
        eq = against(W, x, Wn, y, d)
        refused = 'c0.a' not in adm_at(W, x, d) and why(W, x, 'c0.a', d) == 'rule 3 at c0'
        fails = [f for f in M.run(list(ops), 2, HAND_FLAGS, check_conv=False) if M.ends(f[0])]
        print('   copy %d: c0.a %s; with no compaction: %s, c0.a %s; %s; properties: %s' % (
            d, 'refused by rule 3 at c0' if refused else 'NOT REFUSED BY RULE 3 AT c0 (%s)' % why(W, x, 'c0.a', d),
            line(Wn, y, d, WATCH), 'refused (%s)' % why(Wn, y, 'c0.a', d) if 'c0.a' not in adm_at(Wn, y, d) else 'ADMITTED',
            eq, ', '.join('%s at %d (%s)' % f for f in fails) or 'none'))
        if not refused or eq != 'equal' or fails:
            bad += 1
    print('== cells %d; failing %d%s' % (len(D3S), bad, '' if not bad else '; THE RUN STOPS HERE'))
    return bad


def part_d3():
    setup()
    tally = {}
    print('== D3 and its variants (drop_runs.py) under CARRY (answer 11: the record moves too). Each history, then')
    print('   every merge both ways; the merged copy read at its own clock beside its own ideal, every decision any')
    print('   gate made, both copies just before and the same cell with no compaction; then a pairing in the copy')
    print('   merged into, its next write.')
    for name, what, ops, watch in DR.d3_histories():
        cells(name, what.replace(', dropping X\'s statement and rooting Y', '').replace(
            ', dropping the statements about P and X', ''), ops, watch, tally=tally)
    print_tally(tally)
    bad = sum(n for k, n in tally.items() if len(k) == 2 and (k[1].startswith('BEYOND ITS OWN') or k[1].startswith(
        'WIDER') or k[1].startswith('NARROWER') or k[1].startswith('history fails')))
    cells_ = sum(n for k, n in tally.items() if k[1:] == ('cells',))
    print('== cells %d; beyond their own ideal, unequal to the store with no compaction or failing a property: %d%s' % (
        cells_, bad, '' if not bad else '; THE RUN STOPS HERE'))
    return bad


# ------------------------------------------------------------------ D1 to D15
def items_live(v):
    return sum(len(h.data.get('wd', ())) for h in v['heads_live'])


def ledgers_carry(v):
    leds = [e for e in v['ents'].values() if e.kind == 'led']
    return len(leds), sum(len(e.data.get('wd', ())) if e.data else 0 for e in leds)


def d1_ops():
    ops = []
    for _ in range(50):
        ops += [('renewcert', 0, 'c0'), ('giveup', 0, 'c0', 'old')]
    ops += [('clock', 0, 1), ('renewcert', 0, 'c0'), ('giveup', 0, 'c0', 'old'), ('clock', 0, 2)]
    return ops


def part_hand():
    setup()
    tally = {}
    X, Y, Z = 'c0', 'c0.y', 'c0.z'
    print('== D1 to D15 of PLAN-DROP 5.2 under CARRY (answer 11: the record moves too), each history then every merge')
    print('   both ways, each merged copy beside its own ideal, every decision, both copies just before and the same')
    print('   cell with no compaction, then the next write; what each names checked in its own lines')

    # D1
    ops = d1_ops()
    W, applied = play(ops)
    v = W.fold(W.reps[0])
    newest = 'c0.51'
    print('## D1: a client renews weekly for a year, giving each old certificate up; the clock past them; compact')
    print('   %d steps, every step applying: %s' % (len(ops), all(applied)))
    print('   before: statements %d, items of the summary entry in force %d, records %d, %s %s' % (
        len(v['stm']['stmts']), items_live(v), len(v['stm']['records']), newest,
        'ADMITTED' if newest in adm_at(W, v, 0) else 'refused'))
    ok = W.step(('compact', 0))
    a = W.fold(W.reps[0])
    nl, nc = ledgers_carry(a)
    print('   compact 0 %s: carried %d by %d ledger, items of the summary entry in force %d (down by %d), records %d'
          ' (answer 11: deleted with a deletion record and named in the ledger: %d named), %s %s' % (
              'applies' if ok else 'DOES NOT APPLY', nc, nl, items_live(a), items_live(v) - items_live(a),
              len(a['stm']['records']), len([u for u in a['replaced'] if u.startswith('wd:')]), newest,
              'ADMITTED' if newest in adm_at(W, a, 0) else 'REFUSED'))
    print('   compact 0 again, with no new write: %s' % ('APPLIES' if W.step(('compact', 0)) else 'refused, nothing to do'))
    print('   properties of the history with both compactions: %s' % (
        ', '.join('%s at %d (%s)' % f for f in M.run(ops + [('compact', 0), ('compact', 0)], 2, HAND_FLAGS,
                                                    check_conv=False)) or 'none'))
    cells('D1', 'D1 with its compaction, every merge with copy 1 from the start',
          ops + [('compact', 0)], ('c0', 'c0.50', newest), tally=tally)

    # D2
    cells('D2', 'the stale gate\'s give-up: copy 1, from before the compaction, renews Y to Z and gives Y up',
          [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('merge', 'kp_sync', 1, 0), ('compact', 0),
           ('renewcert', 1, 'c0', Y, Z), ('giveup', 1, Y)], (X, Y, Z), tally=tally)

    # D4
    def stale(Xw, d, label):
        """An import into the copy from before, which stays stale (STORE.md 640) and holds no ledger."""
        return label == 'Create new IDs' and not Xw.fold(Xw.reps[d])['ledgers']

    def d4_check(Xw, d, label):
        if stale(Xw, d, label):
            return ['the copy stays stale (STORE.md 640), as with no compaction: not asked']
        out = []
        for p in range(len(M.CLOCK)):
            T = Xw.whole_clone()
            T.clock[d] = p
            v2 = T.fold(T.reps[d])
            out.append('%s at clock %d: %s' % (X, p, 'ADMITTED' if X in adm_at(T, v2, d) else 'refused (%s)' % why(T, v2, X, d)))
        v2 = Xw.fold(Xw.reps[d])
        adm_left = any(e.kind == 'rec' and e.obj == X for e in v2['ents'].values())
        back = [s[0] for h in v2['heads_live'] for s in h.data.get('wd', ()) if s[1] == X]
        out.append('admission of %s present after the next write: %s' % (X, 'YES' if adm_left else 'no'))
        out.append('item of %s in the summary entry in force: %s' % (X, 'YES' if back else 'no'))
        if any(t.endswith('ADMITTED') for t in out[:3]):
            out.append('FAILS: %s admitted at a position of the clock' % X)
        return out
    cells('D4', 'clear at copy 0 after the compaction, then the stale copy holding X\'s admission merged in',
          [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('compact', 0), ('clear', 0)], (X, Y),
          tally=tally, check=d4_check)

    # D5
    def d5_check(Xw, d, label):
        T = Xw.whole_clone()
        before = ledgers_carry(T.fold(T.reps[d]))
        ok = T.step(('compact', d))
        v2 = T.fold(T.reps[d])
        nl, nc = ledgers_carry(v2)
        ids = [s[0] for e in v2['ents'].values() if e.kind == 'led' and e.data for s in e.data.get('wd', ())]
        out = ['ledgers present %d carrying %d before compact %d; compact %s: ledgers %d carrying %d, each once %s' % (
            before[0], before[1], d, 'applies' if ok else 'does not apply', nl, nc, len(ids) == len(set(ids)))]
        return out
    cells('D5', 'two gates compact apart, each carrying the statements its copy holds',
          [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('compact', 0),
           ('pair', 1), ('renewcert', 1, 'c1', 'c1', 'c1.z'), ('giveup', 1, 'c1'), ('compact', 1)],
          (X, Y, 'c1', 'c1.z'), tally=tally, check=d5_check)

    # D6
    for x in (1, 0):
        cells('D6%s' % ('r' if x else 'n'), 'a carried statement\'s record, kept by the copy from before and taken in'
              ' with the ledger by Overwrite if newer, deleted by hand there %s' % (
                  'with a deletion record' if x else 'with none'),
              [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('merge', 'kp_sync', 1, 0), ('compact', 0),
               ('merge', 'kp_other', 1, 0), ('del', 1, ('wd',), x), ('renewcert', 1, 'c0', X, 'c0.a')],
              (X, Y, 'c0.a'), tally=tally)

    # D7
    W, _ = play([('renewcert', 0, 'c0', X, Y), ('giveup', 0, X)])
    adm0 = [u for u, e in W.fold(W.reps[0])['ents'].items() if e.kind == 'rec' and e.obj == Y]
    W.step(('compact', 0))
    adm1 = [u for u, e in W.fold(W.reps[0])['ents'].items() if e.kind == 'rec' and e.obj == Y]
    lands = W.step(('renewcert', 0, 'c0', Y, Z))
    print('## D7: a renewal approved against an admission before a compaction, landing after it')
    print('   the admission of %s before the compaction %s, after %s: %s; the renewal from it lands: %s; %s %s' % (
        Y, adm0, adm1, 'unchanged' if adm0 == adm1 else 'CHANGED', lands, Z,
        'ADMITTED' if Z in adm_at(W, W.fold(W.reps[0]), 0) else 'REFUSED'))

    # D8
    cells('D8', 'X taken away at two gates apart, one statement carried at copy 0 and the other a record with its'
          ' item at copy 1, naming Y and Z',
          [('renewcert', 0, 'c0', X, Y), ('merge', 'kp_sync', 1, 0), ('giveup', 0, X), ('compact', 0),
           ('renewcert', 1, 'c0', X, Z), ('takeaway', 1, X)], (X, Y, Z), tally=tally)

    # D9
    def d9_check(Xw, d, label):
        if stale(Xw, d, label):
            return ['the copy stays stale (STORE.md 640), as with no compaction: not asked']
        v2 = Xw.fold(Xw.reps[d])
        back = [s[0] for h in v2['heads_live'] for s in h.data.get('wd', ())]
        left = [h.id for h in v2['heads'] if h.id in v2['replaced']]
        out = ['items in the summary entry in force after the next write: %d; stale summary entries present: %d' % (
            len(back), len(left))]
        if back or left:
            out.append('FAILS: an item carried on or a stale summary entry left')
        return out
    for clear in (False, True):
        cells('D9%s' % ('c' if clear else ''), 'a carried statement\'s item brought back by a stale summary entry%s' % (
            ', copy 0\'s deletion records cleared first' if clear else ''),
              [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('merge', 'kp_sync', 1, 0), ('compact', 0)]
              + ([('clear', 0)] if clear else []), (X, Y), tally=tally, check=d9_check)

    # D10 and D11
    for name, x in (('D10', 1), ('D11', 0)):
        for record in ('moves', 'stays'):
            M.CARRY_RECORD = record
            ops = d1_ops() + [('compact', 0), ('del', 0, ('led',), x)]
            W, applied = play(ops)
            v = W.fold(W.reps[0])
            print('## %s, the record %s: D1 and its compaction, then the ledger deleted for good %s' % (
                name, 'moving (answer 11)' if record == 'moves' else 'staying (the control, the plan\'s question 2)',
                'with a deletion record' if x else 'with none'))
            print('   after the deletion: store %s; %s' % (v['status'], carriers(v)))
            shown = W.whole_clone()
            shown.step(('sealsee', 0))
            ok = W.step(('reseal', 0))
            s = W.fold(W.reps[0])
            nl, nc = ledgers_carry(s)
            refused = [c for c in sorted(W.notafter) if c.startswith('c0') and c not in adm_at(W, s, 0)
                       and not W.expired(c, 0)]
            print('   reseal 0 %s: store %s; the seal\'s ledger carrying %d; %s; c0.51 %s; certificates within their'
                  ' dates refused after the seal: %s' % (
                      'applies' if ok else 'DOES NOT APPLY', s['status'], nc, carriers(s),
                      'ADMITTED' if 'c0.51' in adm_at(W, s, 0) else 'refused (%s)' % why(W, s, 'c0.51', 0),
                      ', '.join(refused) or 'none'))
            cells('%s-%s' % (name, record), '%s, the record %s, sealed, then every merge with copy 1 from the start' % (
                name, record), ops + [('reseal', 0)], ('c0', 'c0.50', 'c0.51'), tally=tally)
            cells('%s-%s-unsealed' % (name, record), '%s, the record %s, not sealed, every merge with copy 1' % (
                name, record), ops, ('c0', 'c0.50', 'c0.51'), tally=tally)
        M.CARRY_RECORD = 'moves'

    # D12
    print('## D12: a store frozen for items, most of them statements, and a store of revocations alone (the model holds'
          ' no ceiling: the items counted)')
    ops = []
    for _ in range(20):
        ops += [('renewcert', 0, 'c0'), ('giveup', 0, 'c0', 'old')]
    ops += [('pair', 0), ('revoke', 0, 'c1')]
    W, _ = play(ops)
    v = W.fold(W.reps[0])
    refs = len(v['refusals'])
    print('   before: statement items %d, revocations %d' % (items_live(v), refs))
    W.step(('compact', 0))
    a = W.fold(W.reps[0])
    print('   compact: statement items %d, revocations %d (the revocations stay items, StillFull where they fill it)' % (
        items_live(a), len(a['refusals'])))

    # D13
    for compose in ('write', 'shown'):
        M.COMPACT_COMPOSE = compose
        W, applied = play([('renewcert', 0, 'c0', X, Y), ('compactsee', 0), ('giveup', 0, X), ('compact', 0)])
        v = W.fold(W.reps[0])
        carried = [s[1] for s in v['stm']['carried']]
        print('## D13 (composed %s): compact shown at the press, X given up under the dialog, OK: %s; the ledger'
              ' carries %s; X\'s record present %s; item %s' % (
                  'at the write, StoreAct.Again' if compose == 'write' else 'over what the press showed, the control',
                  applied, carried or 'nothing', any(e.kind == 'wd' for e in v['ents'].values()), items_live(v)))
    M.COMPACT_COMPOSE = 'write'

    # D14
    W, applied = play([('renewcert', 0, 'c0', X, Y), ('compact+', 0, ('takeaway', 0, X))])
    v = W.fold(W.reps[0])
    print('## D14: compact pressed, then X taken away on the same dialog, OK: %s; the ledger carries %s; X\'s record'
          ' present %s; items %d; %s %s' % (
              applied, [s[1] for s in v['stm']['carried']] or 'nothing',
              any(e.kind == 'wd' and e.obj == X for e in v['ents'].values()), items_live(v), Y,
              'ADMITTED' if Y in adm_at(W, v, 0) else 'REFUSED'))

    # D15
    for line_ in (2, 3):
        M.AUTO, M.AUTO_LINE = True, line_
        W, applied = play([('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('padd', 0, 'pg'), ('pair', 0)])
        v = W.fold(W.reps[0])
        print('## D15 (the line at %d): X given up, then writes of the plugin\'s own, a pairing last: %s; writes that'
              ' compacted first %d; the ledger carries %s; X\'s record present %s; items %d' % (
                  line_, applied, W.stats.get('auto-compacted', 0), [s[1] for s in v['stm']['carried']] or 'nothing',
                  any(e.kind == 'wd' for e in v['ents'].values()), items_live(v)))
        fails = M.run([('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('padd', 0, 'pg'), ('pair', 0)], 2, HAND_FLAGS,
                      check_conv=False)
        print('   properties: %s' % (', '.join('%s at %d (%s)' % f for f in fails) or 'none'))
    M.AUTO = False
    print_tally(tally)


# ------------------------------------------------------------------ the product's tests
def part_product():
    import chain_runs as CH
    setup()
    print('== chain_runs.py product with crdt_model.CARRY on (nothing here compacts)')
    ck = CH.Checks()
    CH.chain_tests(ck)
    CH.merge_tests(ck)
    print('== answers compared %d; differing %d' % (ck.n, len(ck.bad)))
    for b in ck.bad:
        print('   DIFFERS: %s' % b)
    n0, b0 = ck.n, len(ck.bad)

    # every statement an item alone restates carried by a ledger alone instead
    orig_read = CH.Chained.read

    def read_carried(self):
        W = self.W
        rep = M.Rep()
        rep.nodes = dict(W.reps[0].nodes)
        rep.entries['auth:a0'] = ['auth:a0', 1, True]
        for e in self.records:
            rep.entries[e.id] = [e.id, 2, True]
        for u in self.deleted:
            rep.dels[u] = 3
        W.n += 1
        h = M.El('H001.%d' % W.n, 'head', 'store', height=1,
                 data={'ref': frozenset(self.refs), 'prem': frozenset(), 'regs': frozenset()})
        W.EL[h.id] = h
        rep.entries[h.id] = [h.id, 2, True]
        if self.items:
            W.n += 1
            led = M.El('led:store#%d' % W.n, 'led', 'store', data={'wd': frozenset(self.items)})
            W.EL[led.id] = led
            rep.entries[led.id] = [led.id, 2, True]
        return W.fold(rep)
    print('== StoreAdmissionChainTests with every statement an item restates carried by a ledger alone instead')
    CH.Chained.read = read_carried
    ck2 = CH.Checks()
    CH.chain_tests(ck2)
    CH.Chained.read = orig_read
    print('== answers compared %d; differing %d' % (ck2.n, len(ck2.bad)))
    for b in ck2.bad:
        print('   DIFFERS: %s' % b)

    # the merge sequences with copy 0 compacting before the merge, held to the same sequence with no compaction
    print('== StoreAdmissionMergeTests with copy 0 compacting after its acts, before the merge: each answer beside the'
          ' product\'s and beside the same sequence with no compaction')
    certs = (CH.PAIRED, CH.RENEWED, CH.ELSEWHERE, CH.ONWARD)
    n, diff, unequal = 0, [], []
    for name, before, first, second, after2, expected, stops, after_merge in CH.merge_sequences():
        print('## StoreAdmissionMergeTests.%s, copy 0 compacting' % name)
        W = M.World(2, FLAGS.but(pending=False))
        W.maxclients = 6
        for op in before:
            W.step(op)
        if before:
            W.step(('merge', 'kp_sync', 1, 0))
        Wn = W.whole_clone()
        for op in first + second + after2:
            W.step(op)
            M.plain_step(Wn, op)
        ok = W.step(('compact', 0))
        print('   compact 0 %s' % ('applies' if ok else 'does not apply'))
        for label, prog in CH.METHODS:
            for into_first in (True, False):
                d, s = (0, 1) if into_first else (1, 0)
                X, Y = W.whole_clone(), Wn.whole_clone()
                X.step(CR.AR.merge_of(prog, d, s))
                M.plain_step(Y, CR.AR.merge_of(prog, d, s))
                if prog != 'import':
                    for op in after_merge:
                        op = tuple(d if x == 'D' else x for x in op)
                        if X.fold(X.reps[d])['status'] == 'ok':
                            X.step(op)
                        if Y.fold(Y.reps[d])['status'] == 'ok':
                            M.plain_step(Y, op)
                got, status = CH.answers_of(X, d, certs)
                had, status_n = CH.answers_of(Y, d, certs)
                want = expected(prog, into_first) if prog != 'import' else None
                where = '%s, into the %s copy' % (label, 'first' if into_first else 'second')
                for c in sorted(set(want or {}) | set(c for c in certs if got[c] or had[c])):
                    n += 1
                    mark = ''
                    if want is not None and c in want and got[c] != want[c]:
                        mark += '   DIFFERS FROM THE PRODUCT'
                        diff.append('%s: %s %s' % (name, where, CH.LABEL[c]))
                    if got[c] != had[c]:
                        mark += '   UNEQUAL TO NO COMPACTION'
                        unequal.append('%s: %s %s' % (name, where, CH.LABEL[c]))
                    print('   %-58s model %-5s no compaction %-5s product %s%s' % (
                        '%s: %s admitted' % (where, CH.LABEL[c]), got[c], had[c],
                        want.get(c, '-') if want is not None else 'as before', mark))
                if status != status_n:
                    print('   %s: stopped %s, with no compaction %s' % (where, status != 'ok', status_n != 'ok'))
    print('== merge answers compared %d; differing from the product %d; unequal to no compaction %d' % (
        n, len(diff), len(unequal)))
    for b in diff:
        print('   DIFFERS FROM THE PRODUCT: %s' % b)
    for b in unequal:
        print('   UNEQUAL TO NO COMPACTION: %s' % b)
    print('== in all: the product\'s tests as they stand %d answers, %d differing; carried by a ledger alone %d, %d'
          ' differing' % (n0, b0, ck2.n, len(ck2.bad)))


# ------------------------------------------------------------------ the clock
def part_clock():
    """Every read of a gate's clock while D1 and its compactions, D3 and its merges, D10, D13, D14 and D15 are
    played, counted by the innermost operation it is read in (answer_runs.py's watched clock); then each history's
    last fold of every copy at every position of the clock."""
    AR = CR.AR
    setup()
    X, Y = 'c0', 'c0.y'
    d1 = d1_ops()
    hist = [('D1, compacted twice', d1 + [('compact', 0), ('compact', 0), ('merge', 'kp_sync', 1, 0)], None),
            ('D3, every merge both ways', DR.d3_histories()[0][2] + [('merge', p, d, s) for p in ('kp_sync', 'kp_other', 'xc')
                                                                     for d, s in ((0, 1), (1, 0))], None),
            ('D10', d1 + [('compact', 0), ('del', 0, ('led',), 1), ('reseal', 0)], None),
            ('D13', [('renewcert', 0, 'c0', X, Y), ('compactsee', 0), ('giveup', 0, X), ('compact', 0)], None),
            ('D14', [('renewcert', 0, 'c0', X, Y), ('compact+', 0, ('takeaway', 0, X))], None),
            ('D15, the line at 2', [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('padd', 0, 'pg'), ('pair', 0)], 2)]
    allowed = AR.ALLOWED + ('act:giveup', 'act:pair')
    print('== every read of a gate\'s clock under CARRY, by the innermost operation it is read in, while these histories'
          ' are played by World.step alone; a pairing and a renewal issue a certificate whose dates the gate\'s clock'
          ' gives, a renewal, a give-up and a connection are the gate\'s own check of a certificate\'s dates (CA.md'
          ' 219), and each reads it; nothing else may. Then each history\'s last fold of every copy, read at every'
          ' position of the clock')
    AR.READS.clear()
    finals = []
    for name, ops, line_ in hist:
        M.AUTO = line_ is not None
        if line_ is not None:
            M.AUTO_LINE = line_
        W = M.World(2, HAND_FLAGS)
        W.maxclients = 6
        applied = [W.step(op) for op in ops]
        M.AUTO = False
        finals.append((name, W, applied))
    bad = sorted((k, n) for k, n in AR.READS.items() if k not in allowed)
    print('   the clock read: %s; elsewhere: %s' % (
        ', '.join('%s %d' % kv for kv in sorted(AR.READS.items()) if kv[0] in allowed) or 'never',
        ', '.join('%s %d FAILS' % kv for kv in bad) if bad else 'never'))
    for name, W, applied in finals:
        same = []
        for i in range(2):
            seen = set()
            for p in range(len(M.CLOCK)):
                W.clock[i] = p
                seen.add(M.summary(W.fold(W.reps[i])))
            same.append(len(seen) == 1)
        print('   %s: %d steps, %d applying; the fold of copy 0 and of copy 1 the same at every position: %s' % (
            name, len(applied), sum(applied), ', '.join('yes' if x else 'NO' for x in same)))
    print('== reads outside the gate\'s own checks: %d' % sum(n for k, n in bad))


# ------------------------------------------------------------------ the model broken, a rule at a time
def broken(name):
    """The model with one rule of the move broken, in this process only, as a scratch copy of its source
    would break it; returns a function that puts it back."""
    W = M.World
    saved = dict((k, getattr(W, k)) for k in ('statements', 'write_head', 'carried_of'))
    orig = saved['statements']

    def regroup(res, stmts):
        of = {}
        for s in stmts:
            of.setdefault(s[1], []).append((s[2], s[3]))
        res = dict(res)
        res.update(stmts=frozenset(stmts), of=of, taken=frozenset(of))
        return res

    if name == 'unread':        # a carried statement left out of what the reading takes as statements
        def statements(self, *a, **kw):
            res = orig(self, *a, **kw)
            keep = set(res['records'].values()) | set(res['items']) | set(res['deleted'])
            return regroup(res, set(res['stmts']) - (set(res['carried']) - keep))
        W.statements = statements
    elif name == 'deletion':    # a deletion record a ledger carries read as a statement naming nothing
        def statements(self, rep, ents, heads, held, replaced, fl, ledgers=()):
            res = orig(self, rep, ents, heads, held, replaced, fl, ledgers)
            ids = set(s[0] for s in res['carried'])
            more = set(res['stmts'])
            for u in rep.dels:
                e = self.EL.get(u)
                if e is not None and e.kind == 'wd' and e.key in held and u in ids:
                    more.add((u, e.obj, frozenset(), None, None))
            return regroup(res, more)
        W.statements = statements
    elif name == 'items':       # an item written for a statement a ledger in force carries
        def statements(self, *a, **kw):
            res = orig(self, *a, **kw)
            if getattr(self, '_writing', False):
                res = dict(res)
                res['carried_inforce'] = frozenset()
            return res

        def write_head(self, *a, **kw):
            self._writing = True
            try:
                return saved['write_head'](self, *a, **kw)
            finally:
                self._writing = False
        W.statements, W.write_head = statements, write_head
    elif name == 'ledger-items':    # the compaction's ledger leaving out what only an item carried
        def carried_of(self, v):
            if not (M.CARRY and M.CHAIN):
                return frozenset()
            return frozenset(set(v['stm']['records'].values()) | set(v['stm']['carried']))
        W.carried_of = carried_of
    else:
        raise ValueError(name)

    def restore():
        for k, f in saved.items():
            setattr(W, k, f)
    return restore


def score():
    """The six shrunk cells, D3's forty cells, D9's cells and the cells of a statement only an item carries
    (its record deleted by hand with no deletion record before the compaction, d6i), each held as the parts
    hold them: the cells that fail a property, that end unequal to the same cell with no compaction, or beyond
    their own ideal."""
    out = {'d3s': 0, 'd3': 0, 'd9': 0, 'd6i': 0}
    for ops in D3S:
        d = ops[-1][2]
        W, _ = play(ops)
        Wn = plain_play(ops)
        x = W.fold(W.reps[d])
        fails = [f for f in M.run(list(ops), 2, HAND_FLAGS, check_conv=False) if M.ends(f[0])]
        if fails or against(W, x, Wn, Wn.fold(Wn.reps[d]), d) != 'equal' or 'c0.a' in adm_at(W, x, d):
            out['d3s'] += 1
    X, Y = 'c0', 'c0.y'
    d9 = [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('merge', 'kp_sync', 1, 0), ('compact', 0)]
    d6i = [('renewcert', 0, 'c0', X, Y), ('giveup', 0, X), ('del', 0, ('wd',), 0), ('compact', 0)]
    for key, hists in (('d3', [(ops, w) for _, _, ops, w in DR.d3_histories()]), ('d9', [(d9, (X, Y))]),
                       ('d6i', [(d6i, (X, Y))])):
        for ops, watch in hists:
            W, _ = play(ops)
            Wn = plain_play(ops)
            for label, prog in PROGRAMS:
                for d, s in ((0, 1), (1, 0)):
                    A, B = W.whole_clone(), Wn.whole_clone()
                    A.step(CR.AR.merge_of(prog, d, s))
                    M.plain_step(B, CR.AR.merge_of(prog, d, s))
                    A.step(('pair', d))
                    M.plain_step(B, ('pair', d))
                    a = A.fold(A.reps[d])
                    bad = against(A, a, B, B.fold(B.reps[d]), d) != 'equal' or wider(A, a, A.ideal(d), d)
                    back = [s_ for h in a['heads_live'] for s_ in h.data.get('wd', ())
                            if s_[0] in a['stm']['carried_inforce']]
                    fails = [f for f in M.run(list(ops) + [CR.AR.merge_of(prog, d, s), ('pair', d)], 2, HAND_FLAGS,
                                              check_conv=False) if M.ends(f[0])]
                    if bad or back or fails:
                        out[key] += 1
    return out


def part_breaks():
    setup()
    print('== the model broken a rule at a time, in this process only, as a scratch copy of its source would break it;')
    print('   for each break, the cells of d3s, d3 (with the next write), D9 (the stale summary entry brought back,')
    print('   with the next write) and d6i (a statement an item alone carries at the compaction) that fail a')
    print('   property of crdt_model.run, end unequal to the same cell with no compaction or beyond their own')
    print('   ideal, or hold an item a ledger in force carries')
    print('   as built: %s' % score())
    for name, what in (('unread', 'a carried statement left out of the statements the reading takes'),
                       ('deletion', 'a deletion record a ledger carries read as a statement naming nothing'),
                       ('items', 'an item written for a statement a ledger in force carries'),
                       ('ledger-items', 'the compaction\'s ledger leaving out what only an item of a summary entry'
                                        ' or a deletion record carried')):
        restore = broken(name)
        try:
            print('   %s (%s): %s' % (name, what, score()))
        finally:
            restore()


# ------------------------------------------------------------------ the searches
def carry_alphabet(nrep):
    """The chain's alphabet: pair, renew, give up, take away, revoke, compact, reseal, every deletion by hand
    and edit of each kind, every deletion record cleared, four merges."""
    R = range(nrep)
    acts, faults = [], []
    sels = [('head', 'new'), ('head', 'old'), ('wd',), ('rec',), ('led',), ('ref', 'revoked'), ('auth',)]
    for r in R:
        acts += [('pair', r), ('renewcert', r, 'c0'), ('renewcert', r, 'c1'), ('renewcert', r, 'c0', 'old'),
                 ('revoke', r, 'c0'), ('revoke', r, 'c1')]
        acts += [(k, r, c, w) for k in ('giveup', 'takeaway') for c in ('c0', 'c1') for w in ('old', 'new')]
        acts += [('compact', r), ('compact', r), ('compactsee', r), ('reseal', r), ('sealsee', r)]
        acts += [('compact+', r, a) for a in (('giveup', r, 'c0', 'old'), ('takeaway', r, 'c0', 'new'),
                                               ('renewcert', r, 'c0'))]
        acts += [('clock', r, p) for p in range(len(M.CLOCK))]
        faults += [('del', r, s, x) for s in sels for x in (0, 1)]
        faults += [('edit', r, s) for s in sels]
        faults += [('clear', r), ('dupel', r, ('led',))]
    merges = [('merge', p, d, s) for p in ('kp_sync', 'kp_other', 'xc') for d in R for s in R if d != s]
    merges += [('import', d, s) for d in R for s in R if d != s]
    return acts, merges, faults


def chunk(args):
    what, cfg, nrep, seed, first, n, lohi, record = args
    setup(record)
    flags = FLAGS.but()
    flags.mode = 'clean' if cfg in ('', 'synconly') else ''
    rng = random.Random(seed)
    if what == 'design':
        acts, merges, faults = M.alphabet(nrep, cfg, flags)
    else:
        acts, merges, faults = carry_alphabet(nrep)
    counts, kept, shortest, extra = {}, [], {}, {'compacted': 0, 'clear-checked': 0, 'clear-wider': [], 'carried': 0}
    lo, hi = lohi
    for h in range(first + n):
        if what == 'design':
            ops = []
            for _ in range(rng.randint(lo, hi)):
                x = rng.random()
                pool = acts if x < 0.45 else merges if x < 0.75 or not faults else faults
                ops.append(rng.choice(pool))
        else:
            ops = SR.draw(rng, (acts, merges, faults), lo, hi, (0.45, 0.30, 0.25))
        if h < first:
            continue
        once = set()
        fails = M.run(ops, nrep, flags)
        if any(op[0] in ('compact', 'compact+') for op in ops):
            extra['compacted'] += 1
        for f in fails:
            if not M.ends(f[0]):
                if f[0] in once:
                    continue
                once.add(f[0])
            counts[f[0]] = counts.get(f[0], 0) + 1
            if f[0] not in shortest or len(ops) < len(shortest[f[0]]):
                shortest[f[0]] = ops
            if M.ends(f[0]):
                kept.append((h, ops, f))
    return counts, kept, shortest, extra


def part_search(nrep, count, workers):
    setup()
    print('== the design\'s search under CARRY, its twelve configurations over %d files, %d histories each, its seeds;'
          ' the acts of a certificate taken away (a give-up and a take-away, of the oldest and the newest certificate'
          ' of each client), Compact store and the clock\'s positions in the alphabet, a record of kind withdrawn and'
          ' a ledger among what a person deletes and edits; from the design\'s start' % (nrep, count))
    t0 = time.time()
    per = 1000
    jobs = []
    for k, (name, cfg) in enumerate(M.CONFIGS):
        for c in range(0, count, per):
            jobs.append(('design', cfg, nrep, 100 + k + 10 * nrep, c, min(per, count - c), (3, 9), 'moves'))
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(chunk, jobs)
    flags = FLAGS.but()
    for k, (name, cfg) in enumerate(M.CONFIGS):
        f = flags.but()
        f.mode = 'clean' if cfg in ('', 'synconly') else ''
        mine = [r for j, r in zip(jobs, res) if j[1] == cfg]
        for x in CR.report('%-66s %d files %6d histories' % (name, nrep, count), mine, nrep, f):
            print(x)
    print('== %.0f s' % (time.time() - t0))


def part_chain(config, count, seed, lo, hi, workers, record='moves'):
    setup(record)
    nrep = 3 if config == 'three' else 2
    acts, merges, faults = carry_alphabet(nrep)
    print('== %d histories of the chain\'s alphabet over %d copies, %d to %d steps, seed %d: %d acts (a pairing, a'
          ' renewal, a give-up and a take-away of the oldest and newest certificate of each client, a revocation,'
          ' Compact store, its press and the compaction beside an act, Seal again and its dialog, the clock), %d'
          ' merges (Synchronize, Overwrite if newer, KeePassXC, Create new IDs) and %d faults (a deletion by hand of'
          ' each kind with a deletion record or with none, an edit of each kind, every deletion record cleared, a'
          ' ledger duplicated); an act drawn with 0.45, a merge with 0.3, a fault with 0.25%s' % (
              count, nrep, lo, hi, seed, len(acts), len(merges), len(faults),
              '' if record == 'moves' else '; the record staying where it is, the control (the plan\'s question 2)'))
    t0 = time.time()
    per = 500
    jobs = [('chain', config, nrep, seed * 100003 + c, 0, min(per, count - c * per), (lo, hi), record)
            for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(chunk, jobs)
    for j, r in zip(jobs, res):
        base = (j[3] - seed * 100003) * per
        r[1][:] = [(h + base, ops, f) for (h, ops, f) in r[1]]
    flags = FLAGS.but()
    flags.mode = ''
    for x in CR.report('   histories', res, nrep, flags):
        print(x)
    print('== %.0f s' % (time.time() - t0))


def bridge_chunk(args):
    """compact_runs.py's bridge over the chain's alphabet under CARRY: after every step that applied, the file the
    copy it changed holds written by store.py's Encoder, read by read.py and held to the model's fold."""
    import hashlib
    seed, count, lo, hi = args
    setup()
    import read as RD
    import store as S
    RD.ANSWERS, RD.JUDGE, RD.SEAL, RD.STARTS, RD.ROOM, RD.LEDGER, S.HEX = True, 'lost', True, True, True, True, True
    RD.CHAIN = True
    for k in S.STARTED + (S.LEDGER_KIND, S.WITHDRAWN):
        if k not in S.KINDS:
            S.KINDS = S.KINDS + (k,)
    rng = random.Random(seed)
    acts, merges, faults = carry_alphabet(2)
    compared, differs = 0, []
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    for _ in range(count):
        ops = SR.draw(rng, (acts, merges, faults), lo, hi, (0.45, 0.3, 0.25))
        W = M.World(2, FLAGS)
        W.maxclients = 5
        enc = S.Encoder(W, nodes)
        for op in ops:
            i = op[2] if op[0] == 'merge' else op[1]
            if not W.step(op):
                continue
            compared += 1
            rep = W.view(i)
            entries = {}
            for eid in sorted(eid for u, (eid, mt, ok) in rep.entries.items() if u == eid):
                u, title, s, prot = enc.entry(eid)
                if not rep.entries[eid][2]:
                    s = dict(s)
                    s['KPG.Data'] = s['KPG.Data'] + ' '
                entries[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root'], 'title': title}
            for u, (eid, mt, ok) in rep.entries.items():
                if u != eid:
                    uu, title, s, prot = enc.entry(eid)
                    entries['ee' + hashlib.sha256(u.encode()).hexdigest()[:30]] = {
                        'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root'], 'title': title}
            d = {'root': nodes['root'], 'groups': {nodes['N']: {'parent': nodes['root']}},
                 'dels': {enc.u(x): 0 for x in rep.dels}, 'entries': entries}
            r = RD.read(d, history=True)
            v = W.fold(rep)
            adm = sorted(S.NAMES.get(c, c) for c in r['adm'])
            st = v['stm']
            mine = (v['status'], v['served'], sorted(v['adm']) if v['status'] == 'ok' else [],
                    len(v.get('ledgers', ())), len(v.get('replaced', ())), len(st['stmts']), len(st['carried']),
                    len(st['records']), len(st['items']))
            ch = r['chain']
            theirs = (r['status'], r['served'], adm, r['ledger']['inforce'], r['ledger']['names'], ch['statements'],
                      ch['carried'], ch['records'], ch['items'])
            if mine != theirs:
                differs.append((ops, op, mine, theirs))
    return compared, differs


def part_bridge(count, seed, workers):
    t0 = time.time()
    per = 100
    jobs = [(seed * 100003 + c, min(per, count - c * per), 4, 12) for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(bridge_chunk, jobs)
    compared = sum(r[0] for r in res)
    differs = [x for r in res for x in r[1]]
    print('== %d histories of the chain\'s alphabet over two copies, 4 to 12 steps, seed %d, under CARRY: after every'
          ' step that applied, the file the copy it changed holds written by store.py\'s Encoder (records of kind'
          ' withdrawn, admissions with from, items of kind withdrawn, a ledger\'s KPG.W strings), read by read.py and'
          ' held to the model\'s fold: the state, the authority served, the clients admitted, the ledgers in force and'
          ' how many names they hold, and the statements, those the ledgers present carry, the records and the items'
          % (count, seed))
    print('   steps compared %d; steps that differ %d' % (compared, len(differs)))
    for ops, op, a, b in differs[:8]:
        print('      %s, at %s: model %s, read.py %s' % (' ; '.join(fmt(o) for o in ops), fmt(op), a, b))
    print('== %.0f s' % (time.time() - t0))


def seeded(start, record='moves'):
    """A chain of four certificates at copy 0, c0 renewed to c0.1, c0.2 and c0.3 and each given up, copy 1
    synchronized after the first renewal; with `carried`, copy 0 then compacted, the record moving or staying
    as `record` names."""
    W = M.World(2, FLAGS)
    W.maxclients = 4
    ops = [('renewcert', 0, 'c0'), ('merge', 'kp_sync', 1, 0), ('giveup', 0, 'c0', 'old'),
           ('renewcert', 0, 'c0'), ('giveup', 0, 'c0', 'old'), ('renewcert', 0, 'c0'), ('giveup', 0, 'c0', 'old')]
    if start == 'carried':
        ops.append(('compact', 0))
    saved = M.CARRY_RECORD
    M.CARRY_RECORD = record
    try:
        for op in ops:
            assert W.step(op), op
    finally:
        M.CARRY_RECORD = saved
    return W


def exhaustive_steps():
    steps = []
    for r in (0, 1):
        steps += [('renewcert', r, 'c0'), ('renewcert', r, 'c0', 'old'), ('giveup', r, 'c0', 'old'),
                  ('takeaway', r, 'c0', 'new'), ('compact', r)]
        steps += [('del', r, s, x) for s in (('wd',), ('led',), ('rec',)) for x in (0, 1)]
        steps += [('del', r, ('head', 'new'), 1), ('clear', r)]
    steps += [('merge', p, d, s) for p in ('kp_sync', 'kp_other', 'xc') for d in (0, 1) for s in (0, 1) if d != s]
    steps += [('import', d, s) for d in (0, 1) for s in (0, 1) if d != s]
    return steps


def exhaustive_chunk(args):
    depth, first, start = args
    setup()
    steps = exhaustive_steps()
    W0 = seeded(start)
    W0s = seeded(start, 'stays')    # the same start with the record staying, for the class of a lost ledger
    total, bad, compacted = 0, {}, 0
    for rest in itertools.product(steps, repeat=depth - 1):
        seq = (first,) + rest
        total += 1
        if any(op[0] == 'compact' for op in seq):
            compacted += 1
        fails = M.run(list(seq), 2, FLAGS, check_conv=True, world=W0)
        for f in fails:
            key = (f[0], kind_of(list(seq), f[0], f[2], W0, W0s) if M.ends(f[0]) else '')
            if key not in bad or len(seq) < len(bad[key][1]):
                bad[key] = (bad.get(key, (0,))[0], seq, f)
            bad[key] = (bad[key][0] + 1, bad[key][1], bad[key][2])
    return total, bad, compacted


def part_exhaustive(depth, start, workers):
    setup()
    steps = exhaustive_steps()
    t0 = time.time()
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(exhaustive_chunk, [(depth, s, start) for s in steps])
    total, bad, compacted = 0, {}, 0
    for t, b, n in res:
        total += t
        compacted += n
        for key, (k, s, f) in b.items():
            if key not in bad:
                bad[key] = (k, s, f)
            else:
                bad[key] = (bad[key][0] + k,) + ((s, f) if len(s) < len(bad[key][1]) else bad[key][1:])
    W0 = seeded(start)
    v0, v1 = W0.fold(W0.reps[0]), W0.fold(W0.reps[1])
    print('== every sequence of %d steps of a narrow alphabet over two copies (%d steps wide: a renewal from the newest'
          ' and from the oldest certificate, a give-up of the oldest, a take-away of the newest, Compact store, a'
          ' deletion by hand of a record of kind withdrawn, of a ledger and of an admission with a deletion record and'
          ' with none, of the newest summary entry, every deletion record cleared, three merges and Create new IDs both'
          ' ways), from the seeded %s (copy 0: %s; copy 1: %s), the convergence checked at the end: %d histories, %d'
          ' with a compaction' % (depth, len(steps), 'chain of four certificates' if start == 'chain'
                                  else 'chain of four certificates with copy 0 compacted, its ledger carrying the chain',
                                  line(W0, v0, 0, ('c0', 'c0.1', 'c0.3')), line(W0, v1, 1, ('c0', 'c0.1', 'c0.3')),
                                  total, compacted))
    if not bad:
        print('    no failure')
    for (p, k), (c, s, f) in sorted(bad.items()):
        print('    %s%s x%d; first shortest (%s): %s' % (p, ', ' + k if k else '', c, f[2], ' ; '.join(fmt(op) for op in s)))
    print('== %.0f s' % (time.time() - t0))


def main():
    sys.stdout.reconfigure(newline='\n')
    part = sys.argv[1]
    if part == 'd3s':
        raise SystemExit(1 if part_d3s() else 0)
    elif part == 'd3':
        raise SystemExit(1 if part_d3() else 0)
    elif part == 'hand':
        part_hand()
    elif part == 'product':
        part_product()
    elif part == 'breaks':
        part_breaks()
    elif part == 'clock':
        part_clock()
    elif part == 'bridge':
        part_bridge(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]) if len(sys.argv) > 4 else 4)
    elif part == 'search':
        part_search(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]) if len(sys.argv) > 4 else 4)
    elif part == 'chain':
        a = sys.argv[2:]
        part_chain(a[0], int(a[1]), int(a[2]), int(a[3]), int(a[4]), int(a[5]) if len(a) > 5 else 4,
                   a[6] if len(a) > 6 else 'moves')
    elif part == 'exhaustive':
        part_exhaustive(int(sys.argv[2]), sys.argv[3], int(sys.argv[4]) if len(sys.argv) > 4 else 4)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
