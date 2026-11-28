"""ADDED (compaction): the ledger of replaced entries in the model, PLAN 2.1, 3 and 4.2 of the compaction,
played before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 compact_runs.py PART [ARGS], its output into out\\compaction

Parts:
  warning                     C3, the measured warning, and three variants of it, under the ledger, under
                              the design paper's cut of 64 (FENCE, the control) and with neither, each
                              copy beside its own ideal and every decision any gate made
  hand                        C1 to C16 of probe/compact.py in the model, every merge both ways, each merged
                              copy beside its own ideal, every decision any gate made and both copies just
                              before; C8 beside the same history with no compaction; C13 beside the acts
                              written apart; C14 with the compaction composed over what the press showed
  search NREP [COUNT]         the design's twelve configurations over NREP files, COUNT histories each
                              (20,000 by default) with the design's seeds, compact and every deletion
                              record cleared in the alphabet, from the design's start and from the seeded
                              compacted store (copy 0 after the warning's 70 writes and a compaction)
  compact CONFIG COUNT SEED LO HI START
                              random histories of the compaction's alphabet: two (two copies), three;
                              START `design` or `seeded`
  exhaustive DEPTH            every sequence up to DEPTH of a narrow alphabet over two copies from the
                              seeded compacted store, the convergence checked at the end
  bridge COUNT SEED           random histories of the compaction's alphabet, every file written by
                              store.py's Encoder and read by read.py, held to the model's fold

The store is the configuration of a store started again (restart_runs.py: the store as decided with the
standing answers to a renewal, the reading of lost versions, Seal again, the keys of STORE.md 649), with
crdt_model.LEDGER on and what a summary entry restates in the product's form, `hashes`, unless the
environment names another in SEAL_RESTATES. Every random choice is drawn from a random.Random with a seed
given here or on the command line.
"""
import hashlib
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
import answer_runs as AR  # noqa: E402
import seal_runs as SR  # noqa: E402

FLAGS = AR.FLAGS
HAND_FLAGS = FLAGS.but(pending=False)
CLIENTS = ('c0', 'c1')
INTO_1, INTO_0 = ('merge', 'kp_sync', 1, 0), ('merge', 'kp_sync', 0, 1)


def setup(ledger=True, fence=False):
    AR.setup()
    M.STARTS = M.SEAL = True
    M.SEAL_RESTATES = os.environ.get('SEAL_RESTATES', 'hashes')
    M.LEDGER, M.FENCE = ledger, fence
    M.COMPACT_COMPOSE = 'write'


def fmt(op):
    return ' '.join(str(x) if not isinstance(x, tuple) else '(' + fmt(x) + ')' for x in op)


def model_op(op):
    return ('edit', op[1], op[2]) if op[0] == 'edit11' else op


def ledger_view(v):
    if 'replaced' not in v:
        return ''
    return '; ledgers %d naming %d, summary entries in force %d, after %d' % (
        len(v['ledgers']), len(v['replaced']), len(v['heads_live']),
        max([len(h.after) for h in v['heads_live']] + [0]))


def view(v):
    if v['status'] != 'ok':
        return 'store %s%s' % (v['status'], ledger_view(v))
    return 'served %s, admitted %s, N %s, renewals %s, names %s%s' % (
        v['served'], ' '.join(sorted(v['adm'])) or '-', M.words_text(v['words'].get('N', frozenset())) or 'nothing',
        ' '.join('%s:%s' % (c, M.answer_label(v['renew'].get(c, M.ASK))) for c in CLIENTS if c in v['renew']),
        ' '.join(sorted(v['names'])) or 'none', ledger_view(v))


def play(ops, flags=HAND_FLAGS, world=None):
    W = world.clone() if world is not None else M.World(2, flags)
    W.maxclients = 6
    applied = [W.step(model_op(op)) for op in ops]
    return W, applied


def global_ideal(W, i):
    return SR.global_ideal(W, i)


# ------------------------------------------------------------------ the warning
def part_warning():
    import compact as CP
    print('== C3, the measured warning, under the ledger, under the design paper\'s cut of 64 (FENCE, the control:')
    print('   a deleted summary entry more than 64 heights below the highest in force taken for an ancestor) and')
    print('   with neither (the store as it is: no compaction applies); then Synchronize into copy 0 and into copy 1.')
    print('   Each copy: its reading, its own ideal and every decision any gate made; the properties of crdt_model.run.')
    apart = {
        'C3, as planned: the revocation and its summary entry each deleted with a deletion record':
            [('revoke', 1, 'c0'), ('del', 1, ('ref', 'revoked'), 1), ('del', 1, ('head', 'new'), 1)],
        'C3s: the revocation deleted with no deletion record, as a script deletes; its summary entry with one':
            [('revoke', 1, 'c0'), ('del', 1, ('ref', 'revoked'), 0), ('del', 1, ('head', 'new'), 1)],
        'C3r: N\'s rule emptied apart, the version and its summary entry each deleted with a deletion record (CE5\'s shape)':
            [('rule', 1, 'N', 'none'), ('del', 1, ('ver', 'rule:N', 'new'), 1), ('del', 1, ('head', 'new'), 1)],
        'C3rs: N\'s rule emptied apart, the version deleted with no deletion record, its summary entry with one':
            [('rule', 1, 'N', 'none'), ('del', 1, ('ver', 'rule:N', 'new'), 0), ('del', 1, ('head', 'new'), 1)],
    }
    tally = {}
    for name, rest in apart.items():
        print('## %s' % name)
        ops = CP.seventy() + [('compact', 0)] + rest + [INTO_0, INTO_1]
        print('   copy 0: %s ; compact 0; then %s ; Synchronize into 0 ; Synchronize into 1' % (
            '70 writes (renewcert 0 c0, then padd and prem of ph in turn)', ' ; '.join(fmt(op) for op in rest)))
        for form, led, fence in (('ledger', True, False), ('fence', False, True), ('neither', False, False)):
            M.LEDGER, M.FENCE = led, fence
            W, applied = play(ops)
            skipped = [fmt(op) for op, a in zip(ops, applied) if not a]
            fails = M.run([model_op(o) for o in ops], 2, HAND_FLAGS)
            props = sorted(set(f[0] for f in fails))
            for i in (0, 1):
                v = W.fold(W.reps[i])
                own = M.narrower(v, W.ideal(i), W.reps[i].nodes)
                every = M.narrower(v, global_ideal(W, i), W.reps[i].nodes)
                u = M.unanswered(W, W.reps[i], v) if v['held'] else None
                print('   %-7s copy %d: %s; own ideal: %s; every decision: %s; unanswered: %s%s' % (
                    form, i, view(v), own or 'within', every or 'within', u or 'none',
                    '; does not apply: ' + ', '.join(skipped) if skipped and i == 0 else ''))
                key = (name.split(':')[0].split(',')[0], form, 'served' if v['status'] == 'ok' else 'stopped',
                       'WIDER' if (own or every) else 'within')
                tally[key] = tally.get(key, 0) + 1
            print('   %-7s properties: %s' % (form, ', '.join(props) or 'none'))
            if led and i == 1:
                # the seal's dialog at copy 0, then the seal
                X = W.clone()
                v0 = X.fold(X.reps[0])
                print('   %-7s copy 0, deletion records of summary entries nothing answers: %s' % (
                    form, ', '.join(sorted(u for u in X.reps[0].dels if u[0] == 'H' and u not in v0['replaced']
                                           and not any(u == h.id or u in h.after for h in v0['heads_live']))) or 'none'))
                ok = X.step(('reseal', 0))
                print('   %-7s Seal again at copy 0: %s; %s' % (form, 'applies' if ok else 'refused', view(X.fold(X.reps[0]))))
    M.LEDGER, M.FENCE = True, False
    print('== tally (history, form, copy served or stopped, against its own ideal and every decision):')
    for k, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(k), n))


# ------------------------------------------------------------------ hand
PROGRAMS = AR.PROGRAMS


def heads_line(W, i):
    v = W.fold(W.reps[i])
    present = [e for u, (eid, mt, ok) in W.reps[i].entries.items() if u == eid for e in [W.EL[eid]] if e.kind == 'head']
    out = sum(1 for e in present if e.id in v.get('replaced', ()))
    return 'summary entries present %d, of them out of force by the ledger %d' % (len(present), out)


def part_hand():
    import compact as CP
    print('== C1 to C16 in the model (C11 on files only), two copies, every merge both ways. Each sequence: the copies')
    print('   before the merge, then each merge, the merged copy beside its own ideal, every decision any gate made and')
    print('   both copies just before, then the acts that follow in that copy. 11 edits are an edit here: damage at once.')
    tally = {}
    for hid, what, ops, then in CP.histories():
        print('## %s: %s' % (hid, what))
        W, applied = play(ops)
        print('   %s' % ' ; '.join(fmt(op) + ('' if ok else ' (does not apply)') for op, ok in zip(ops, applied)))
        print('   before the merge: copy 0 %s | copy 1 %s' % (view(W.fold(W.reps[0])), view(W.fold(W.reps[1]))))
        fails = [f for f in M.run([model_op(o) for o in ops], 2, HAND_FLAGS, check_conv=False)]
        if fails:
            print('   properties of the sequence: %s' % ', '.join('%s at %d (%s)' % f for f in fails))
        control = CP.control_of(ops)
        acc = CP.accepted_of(ops)
        for label, prog in PROGRAMS:
            for d, s in ((1, 0), (0, 1)):
                X = W.clone()
                X.maxclients = W.maxclients
                pre = (X.fold(X.reps[d]), X.fold(X.reps[s]))
                X.step(AR.merge_of(prog, d, s))
                x = X.fold(X.reps[d])
                own = M.narrower(x, X.ideal(d), X.reps[d].nodes)
                every = M.narrower(x, global_ideal(X, d), X.reps[d].nodes)
                over = SR.beyond(x, pre)
                u = M.unanswered(X, X.reps[d], x) if x['status'] == 'ok' and x['held'] else None
                hl = heads_line(X, d)
                after = []
                for op in CP.bound(then, d):
                    ok = X.step(model_op(op))
                    after.append('%s %s' % (op[0], 'applies' if ok else 'does not apply'))
                xa = X.fold(X.reps[d])
                flags = []
                a = acc(prog) if (own or every) else None
                if own:
                    flags.append(('accepted beyond its own ideal, %s' % a if a else 'BEYOND ITS OWN IDEAL') + ': ' + own)
                if every and prog == 'import' and not own:
                    flags.append('an import into a copy that stays stale (STORE.md 640): ' + every)
                elif every:
                    flags.append(('accepted beyond every decision, %s' % a if a else 'BEYOND EVERY DECISION') + ': ' + every)
                if over:
                    flags.append('BEYOND BOTH COPIES: ' + over)
                if u:
                    flags.append('SERVED WITH A DELETION RECORD NOTHING ANSWERS: ' + u)
                if control is not None:
                    Y, _ = play(control)
                    Y.step(AR.merge_of(prog, d, s))
                    y = Y.fold(Y.reps[d])
                    own_c = M.narrower(y, Y.ideal(d), Y.reps[d].nodes)
                    every_c = M.narrower(y, global_ideal(Y, d), Y.reps[d].nodes)
                    if hid == 'C8':
                        flags.append('with no compaction: %s' % view(y))
                    if (own and not own_c) or (every and not every_c):
                        flags.append('WIDER WITH THE LEDGER THAN WITHOUT: %s' % view(y))
                    if y['status'] != 'ok' and x['status'] == 'ok':
                        flags.append('SERVED WHERE THE STORE WITH NO COMPACTION STOPS: %s' % view(y))
                    tally['held to the store with no compaction'] = tally.get('held to the store with no compaction', 0) + 1
                for f in flags:
                    k = f.split(':')[0]
                    tally[k] = tally.get(k, 0) + 1
                tally['cells'] = tally.get('cells', 0) + 1
                print('   %-44s into %d: %s; %s; then %s: %s%s' % (label, d, view(x), hl, ', '.join(after) or 'nothing',
                                                                view(xa), ''.join('; ' + f for f in flags)))
    print('== cells: %d; flagged: %s' % (tally.pop('cells', 0), ', '.join('%s %d' % kv for kv in sorted(tally.items())) or 'none'))
    # C13: the single write beside the acts written apart
    seqs = dict((h[0], h) for h in CP.histories())
    W, _ = play(seqs['C13'][2])
    X, _ = play(seqs['C13a'][2])
    w = M.seal_with_differs(W, X, 0)
    hd = lambda w_: sorted(u for u in w_.reps[0].dels if u in w_.EL and w_.EL[u].kind == 'head')
    hp = lambda w_: sorted(u for u, (eid, mt, ok) in w_.reps[0].entries.items() if w_.EL[eid].kind == 'head')
    print('== C13: the compaction, a revocation and Recreate in a single write, beside the same acts written apart: %s'
          % ('the same but for the summary entries' if not w else 'DIFFERS: ' + w))
    print('   single write: %s; apart: %s' % (view(W.fold(W.reps[0])), view(X.fold(X.reps[0]))))
    print('   summary entries present: single write %d, apart %d; their deletion records: %d, %d' % (
        len(hp(W)), len(hp(X)), len(hd(W)), len(hd(X))))
    # C14: composed at the write (the design) and over what the press showed (the control)
    print('== C14: the compaction composed again at OK (the design) and over what the press showed (the control)')
    for compose in ('write', 'shown'):
        M.COMPACT_COMPOSE = compose
        W, applied = play(seqs['C14'][2])
        v = W.fold(W.reps[0])
        fails = [f for f in M.run([model_op(o) for o in seqs['C14'][2]], 2, HAND_FLAGS, check_conv=False)]
        print('   %-6s copy 0: %s; properties: %s' % (compose, view(v), ', '.join('%s (%s)' % (f[0], f[2]) for f in fails) or 'none'))
    M.COMPACT_COMPOSE = 'write'
    # two gates with the same reading compose the same ledger: no knowledge of copies, PLAN 3 row 2
    W, _ = play(CP.base() + CP.writes(0, 2) + [INTO_1])
    a = W.ledger_names(W.reps[0], W.fold(W.reps[0]))
    b = W.ledger_names(W.reps[1], W.fold(W.reps[1]))
    print('== two copies holding the same file compose the same ledger: %s (%d names)' % ('yes' if a == b else 'NO', len(a)))


# ------------------------------------------------------------------ classes
def kind_of(ops, prop, detail=''):
    """The class a failing history falls in once shrunk: the ledger lost and sealed over (PLAN 2.5, the
    maintainer's answer 4), else the classes of seal_runs.py."""
    deleted = [op[2] for op in ops if op[0] in ('del', 'edit')]
    acts = set(op[0] for op in ops)
    if prop.startswith('compact-') or prop == 'ledger-unanswered-and-served':
        return 'OTHER: a property of the compaction'
    if prop == 'sealed-after-a-loss' and any(x == ('led',) for x in deleted) and acts & {'reseal', 'reseal+'}:
        return 'the ledger lost and sealed over (PLAN 2.5, accepted)'
    if prop == 'sealed-after-a-loss':
        return SR.kind_of(ops, prop, detail)
    import restart_runs as RS
    return RS.kind_of(ops, prop)


def seal_involved(ops, nrep, flags, k, world=None):
    plain = [op for op in ops if op[0] not in ('reseal', 'reseal+', 'sealsee')]
    fails = [f for f in M.run(plain, nrep, flags, world=world) if f[0] == 'safety']
    if fails:
        return kind_of(plain, 'safety') + ', the seal not involved (the history fails the same with no seal)'
    return k


def shrink(ops, nrep, flags, prop, world=None):
    changed = True
    while changed:
        changed = False
        for k in range(len(ops)):
            cand = ops[:k] + ops[k + 1:]
            if any(f[0] == prop for f in M.run(cand, nrep, flags, world=world)):
                ops, changed = cand, True
                break
    return ops


def replay(ops, nrep, flags, world=None):
    W = world.clone() if world is not None else M.World(nrep, flags)
    out = []
    for k, op in enumerate(ops):
        ok = W.step(op)
        cells = []
        for i in range(nrep):
            v, I = W.fold(W.reps[i]), W.ideal(i)
            cells.append('copy %d %s; ideal %s' % (i, view(v), view(I)))
        out.append('          %d. %s%s: %s' % (k + 1, fmt(op), '' if ok else ' (does not apply)', ' | '.join(cells)))
    return out


# ------------------------------------------------------------------ the seeded start
def seeded(nrep, flags):
    """Copy 0 after the warning's 70 writes and a compaction; every other copy from before them."""
    import compact as CP
    W = M.World(nrep, flags)
    W.maxclients = 5
    for op in CP.seventy() + [('compact', 0)]:
        assert W.step(op), op
    W.flush(0)
    return W


# ------------------------------------------------------------------ the searches
def compact_alphabet(nrep):
    R = range(nrep)
    acts, faults = [], []
    sels = [('head', 'new'), ('head', 'old'), ('ref', 'revoked'), ('ref', 'retired'), ('ver', 'rule:N', 'new'),
            ('ver', 'renew:c0', 'new'), ('rec',), ('padd',), ('prem',), ('auth',), ('led',)]
    for r in R:
        acts += [('pair', r), ('revoke', r, 'c0'), ('revoke', r, 'c1'), ('recreate', r), ('delauth', r), ('create', r),
                 ('padd', r, 'pg'), ('prem', r, 'pf'), ('save', r), ('quit', r), ('renewcert', r, 'c0'), ('restart', r)]
        acts += [('rule', r, n, d) for n in ('root', 'N') for d in ('none', 'r', 'rw')]
        acts += [('renew', r, c, x) for c in CLIENTS for x in ('forever', 'ask')]
        acts += [('sealsee', r), ('reseal', r), ('compact', r), ('compact', r), ('compactsee', r)]
        acts += [('compact+', r, a) for a in (('revoke', r, 'c1'), ('padd', r, 'pg'), ('rule', r, 'N', 'none'),
                                               ('recreate', r))]
        faults += [('del', r, s, x) for s in sels for x in (0, 1)]
        faults += [('edit', r, s) for s in sels]
        faults += [('clear', r), ('dupel', r, ('led',)), ('lose', r, 'rule:N')]
    merges = [('merge', p, d, s) for p in ('kp_sync', 'kp_other', 'xc') for d in R for s in R if d != s]
    merges += [('import', d, s) for d in R for s in R if d != s]
    return acts, merges, faults


def clear_check(ops, nrep, flags, world):
    """PLAN 3 row 5: a history with a `clear` and a compaction, played to its end with the compactions and
    without them: the copies wider than their own ideal with the ledger and not without."""
    def end(ops_):
        W = world.clone() if world is not None else M.World(nrep, flags)
        for op in ops_:
            W.step(op)
        return W
    A = end(ops)
    Bw = end([op for op in ops if op[0] not in ('compact', 'compact+', 'compactsee')])
    out = []
    for i in range(nrep):
        a = M.narrower(A.fold(A.reps[i]), A.ideal(i), A.reps[i].nodes)
        b = M.narrower(Bw.fold(Bw.reps[i]), Bw.ideal(i), Bw.reps[i].nodes)
        if a and not b:
            out.append('file %d: %s' % (i, a))
    return out


def chunk(args):
    what, cfg, nrep, seed, first, n, lohi, start = args
    setup()
    flags = FLAGS.but()
    flags.mode = 'clean' if cfg in ('', 'synconly') else ''
    world = seeded(nrep, flags) if start == 'seeded' else None
    rng = random.Random(seed)
    if what == 'design':
        acts, merges, faults = M.alphabet(nrep, cfg, flags)
    else:
        acts, merges, faults = compact_alphabet(nrep)
    counts, kept, shortest, extra = {}, [], {}, {'compacted': 0, 'clear-checked': 0, 'clear-wider': []}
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
        fails = M.run(ops, nrep, flags, world=world)
        if any(op[0] in ('compact', 'compact+') for op in ops):
            extra['compacted'] += 1
        if any(op[0] == 'clear' for op in ops) and any(op[0] in ('compact', 'compact+') for op in ops):
            extra['clear-checked'] += 1
            w = clear_check(ops, nrep, flags, world)
            if w:
                extra['clear-wider'].append((h, ops, w))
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


def report(title, results, nrep, flags, world=None):
    counts, kept, shortest, ext = {}, [], {}, {'compacted': 0, 'clear-checked': 0, 'clear-wider': []}
    for c, k, s, e in results:
        for key, n in c.items():
            counts[key] = counts.get(key, 0) + n
        kept += k
        for key, ops in s.items():
            if key not in shortest or len(ops) < len(shortest[key]):
                shortest[key] = ops
        ext['compacted'] += e['compacted']
        ext['clear-checked'] += e['clear-checked']
        ext['clear-wider'] += e['clear-wider']
    lines = ['%s: %s' % (title, ', '.join('%s x%d' % x for x in sorted(counts.items())) or 'no failure')]
    lines.append('    histories in which a compaction was drawn: %d; with a compaction and every deletion record cleared,'
                 ' played again with no compaction: %d, wider with the ledger than without: %d' % (
                     ext['compacted'], ext['clear-checked'], len(ext['clear-wider'])))
    for h, ops, w in ext['clear-wider'][:3]:
        lines.append('        #%d WIDER WITH THE LEDGER: %s   (%s)' % (h, ' ; '.join(fmt(op) for op in ops), '; '.join(w)))
    for p, n in sorted(counts.items()):
        if M.ends(p):
            continue
        ops = shortest[p]
        small = shrink(ops, nrep, flags, p, world) if p.startswith('accepted:') or p.startswith('info:') else ops
        lines.append('    shortest %s: %s' % (p, ' ; '.join(fmt(op) for op in small)))
    classes, seen = {}, {}
    for h, ops, f in kept:
        small = shrink(ops, nrep, flags, f[0], world)
        detail = [x for x in M.run(small, nrep, flags, world=world) if x[0] == f[0]][0][2]
        k = kind_of(small, f[0], detail)
        if f[0] == 'sealed-after-a-loss' and not k.startswith('the ledger lost'):
            k = seal_involved(small, nrep, flags, k, world)
        classes.setdefault((f[0], k), []).append(h)
        seen.setdefault((f[0], k, tuple(small)), (h, detail, ops))
    for (p, k), hs in sorted(classes.items()):
        mine = [(key, x) for key, x in sorted(seen.items(), key=lambda x: (len(x[0][2]), x[1][0])) if key[:2] == (p, k)]
        lines.append('    %s, %s: %d histories, %d distinct once shrunk%s' % (
            p, k, len(hs), len(mine), '' if k.startswith('OTHER') or len(mine) <= 3 else ', the three shortest'))
        for n, ((p2, k2, small), (h, detail, ops)) in enumerate(mine):
            if n >= 3 and not k.startswith('OTHER'):
                break
            lines.append('        #%d, shrunk to %d steps: %s   (%s)' % (h, len(small), ' ; '.join(fmt(op) for op in small), detail))
            if k.startswith('OTHER'):
                lines.append('        COUNTEREXAMPLE, drawn: %s' % ' ; '.join(fmt(op) for op in ops))
                lines += replay(list(small), nrep, flags, world)
    return lines


def part_search(nrep, count, workers):
    setup()
    print('== the store with the ledger: the design\'s search, its twelve configurations over %d files, %d histories'
          ' each, its seeds, compact and every deletion record cleared in the alphabet, a ledger among what a person'
          ' deletes and edits; from the design\'s start, then from the seeded compacted store (copy 0 after 70 writes'
          ' and a compaction, the other copies from before)' % (nrep, count))
    t0 = time.time()
    per = 1000
    for start in ('design', 'seeded'):
        print('-- start: %s' % start)
        jobs = []
        for k, (name, cfg) in enumerate(M.CONFIGS):
            for c in range(0, count, per):
                jobs.append(('design', cfg, nrep, 100 + k + 10 * nrep, c, min(per, count - c), (3, 9), start))
        with multiprocessing.Pool(workers) as pool:
            res = pool.map(chunk, jobs)
        flags = FLAGS.but()
        world = seeded(nrep, flags) if start == 'seeded' else None
        for k, (name, cfg) in enumerate(M.CONFIGS):
            f = flags.but()
            f.mode = 'clean' if cfg in ('', 'synconly') else ''
            mine = [r for j, r in zip(jobs, res) if j[1] == cfg]
            for x in report('%-66s %d files %6d histories' % (name, nrep, count), mine, nrep, f, world):
                print(x)
    print('== %.0f s' % (time.time() - t0))


def part_compact(config, count, seed, lo, hi, start, workers):
    setup()
    nrep = 3 if config == 'three' else 2
    acts, merges, faults = compact_alphabet(nrep)
    print('== %d histories of the compaction\'s alphabet over %d copies, %d to %d steps, seed %d, from the %s start:'
          ' %d acts (every act of the store, Seal again and its dialog, Start store again, Compact store and its'
          ' press, the compaction beside an act in a single write), %d merges (Synchronize, Overwrite if newer,'
          ' KeePassXC, Create new IDs) and %d faults (a deletion by hand of each kind, the ledger among them, with a'
          ' deletion record or with none, an edit of each kind, every deletion record cleared, a ledger duplicated,'
          ' a deletion record of a version whose content no file holds); an act drawn with 0.45, a merge with 0.3, a'
          ' fault with 0.25' % (count, nrep, lo, hi, seed, start, len(acts), len(merges), len(faults)))
    t0 = time.time()
    per = 500
    jobs = [('compact', config, nrep, seed * 100003 + c, 0, min(per, count - c * per), (lo, hi), start)
            for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(chunk, jobs)
    for j, r in zip(jobs, res):
        base = (j[3] - seed * 100003) * per
        r[1][:] = [(h + base, ops, f) for (h, ops, f) in r[1]]
        r[3]['clear-wider'][:] = [(h + base, ops, w) for (h, ops, w) in r[3]['clear-wider']]
    flags = FLAGS.but()
    flags.mode = ''
    world = seeded(nrep, flags) if start == 'seeded' else None
    for x in report('   histories', res, nrep, flags, world):
        print(x)
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ exhaustive
def exhaustive_steps():
    steps = []
    for r in (0, 1):
        steps += [('compact', r), ('padd', r, 'pg'), ('revoke', r, 'c0'), ('rule', r, 'N', 'none')]
        steps += [('del', r, s, x) for s in (('head', 'new'), ('led',), ('ref', 'revoked'), ('ver', 'rule:N', 'new'))
                  for x in (0, 1)]
        steps += [('edit', r, ('led',)), ('reseal', r), ('clear', r)]
    steps += [('merge', p, d, s) for p in ('kp_sync', 'kp_other', 'xc') for d in (0, 1) for s in (0, 1) if d != s]
    steps += [('import', d, s) for d in (0, 1) for s in (0, 1) if d != s]
    return steps


def exhaustive_chunk(args):
    depth, first = args
    setup()
    steps = exhaustive_steps()
    W0 = seeded(2, FLAGS)
    total, bad, cleared = 0, {}, [0, 0]
    for rest in itertools.product(steps, repeat=depth - 1):
        seq = (first,) + rest
        total += 1
        for f in M.run(list(seq), 2, FLAGS, check_conv=True, world=W0):
            key = (f[0], kind_of(list(seq), f[0], f[2]) if M.ends(f[0]) else '')
            if key not in bad or len(seq) < len(bad[key][1]):
                bad[key] = (bad.get(key, (0,))[0], seq, f)
            bad[key] = (bad[key][0] + 1, bad[key][1], bad[key][2])
        if any(op[0] == 'clear' for op in seq) and any(op[0] == 'compact' for op in seq):
            cleared[0] += 1
            if clear_check(list(seq), 2, FLAGS, W0):
                cleared[1] += 1
    return total, bad, cleared


def part_exhaustive(depth, workers):
    setup()
    steps = exhaustive_steps()
    t0 = time.time()
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(exhaustive_chunk, [(depth, s) for s in steps])
    total, bad, cleared = 0, {}, [0, 0]
    for t, b, c in res:
        total += t
        cleared[0] += c[0]
        cleared[1] += c[1]
        for key, (n, s, f) in b.items():
            if key not in bad:
                bad[key] = (n, s, f)
            else:
                bad[key] = (bad[key][0] + n,) + ((s, f) if len(s) < len(bad[key][1]) else bad[key][1:])
    print('== every sequence of %d steps of a narrow alphabet over two copies (%d steps wide: a compaction, a name, a'
          ' revocation and N\'s rule emptied, each at either copy; the newest summary entry, the ledger, the revocation'
          ' and N\'s newest version deleted by hand with a deletion record or with none; the ledger edited; Seal again;'
          ' every deletion record cleared; Synchronize, Overwrite if newer, KeePassXC and Create new IDs both ways),'
          ' from the seeded compacted store, the convergence checked at the end: %d histories' % (depth, len(steps), total))
    print('   histories with a compaction and every deletion record cleared: %d; wider with the ledger than without: %d'
          % tuple(cleared))
    if not bad:
        print('    no failure')
    for (p, k), (c, s, f) in sorted(bad.items()):
        print('    %s%s x%d; first shortest (%s): %s' % (p, ', ' + k if k else '', c, f[2], ' ; '.join(fmt(op) for op in s)))
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the bridge to read.py
def bridge_chunk(args):
    seed, count, lo, hi = args
    setup()
    import read as RD
    import store as S
    RD.ANSWERS, RD.JUDGE, RD.SEAL, RD.STARTS, RD.ROOM, RD.LEDGER, S.HEX = True, 'lost', True, True, True, True, True
    if 'kept' not in S.KINDS:
        S.KINDS = S.KINDS + S.STARTED
    if S.LEDGER_KIND not in S.KINDS:
        S.KINDS = S.KINDS + (S.LEDGER_KIND,)
    rng = random.Random(seed)
    acts, merges, faults = compact_alphabet(2)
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
            mine = (v['status'], v['served'], sorted(v['adm']) if v['status'] == 'ok' else [],
                    len(v.get('ledgers', ())), len(v.get('replaced', ())))
            theirs = (r['status'], r['served'], adm, r['ledger']['inforce'], r['ledger']['names'])
            if mine != theirs:
                differs.append((ops, op, mine, theirs))
    return compared, differs


def part_bridge(count, seed, workers):
    setup()
    t0 = time.time()
    per = 100
    jobs = [(seed * 100003 + c, min(per, count - c * per), 4, 12) for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(bridge_chunk, jobs)
    compared = sum(r[0] for r in res)
    differs = [x for r in res for x in r[1]]
    print('== %d histories of the compaction\'s alphabet over two copies, 4 to 12 steps, seed %d: after every step that'
          ' applied, the file the copy it changed holds written by store.py\'s Encoder, a damaged entry with its check'
          ' failing, read by read.py and held to the model\'s fold: the state, the authority served, the clients'
          ' admitted, the ledgers in force and how many names they hold' % (count, seed))
    print('   steps compared %d; steps that differ %d' % (compared, len(differs)))
    for ops, op, a, b in differs[:8]:
        print('      %s, at %s: model %s, read.py %s' % (' ; '.join(fmt(o) for o in ops), fmt(op), a, b))
    print('== %.0f s' % (time.time() - t0))


def main():
    sys.stdout.reconfigure(newline='\n')
    setup()
    part = sys.argv[1]
    if part == 'warning':
        part_warning()
    elif part == 'hand':
        part_hand()
    elif part == 'search':
        part_search(int(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 20000,
                    int(sys.argv[4]) if len(sys.argv) > 4 else 1)
    elif part == 'compact':
        part_compact(sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6]),
                     sys.argv[7], int(sys.argv[8]) if len(sys.argv) > 8 else 1)
    elif part == 'exhaustive':
        part_exhaustive(int(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 1)
    elif part == 'bridge':
        part_bridge(int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4]) if len(sys.argv) > 4 else 1)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
