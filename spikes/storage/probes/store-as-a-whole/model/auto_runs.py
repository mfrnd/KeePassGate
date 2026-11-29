"""ADDED (auto compaction): the compaction at the plugin's own write in the model, the fourth pull request of
the compaction's chain, played before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 auto_runs.py PART [ARGS], its output into out\\auto

Every write of the plugin's own (crdt_model.AUTO_ACTS) first compacts where the store is whole, its next
summary entry would name the line or more summary entries (crdt_model.AUTO_LINE, a count of names here) and
the compaction has something to do, the compaction and the act in a single write as Compact store held before
other acts is written; the press stays. Each part names its line.

Parts:
  hand LINE                   C1 to C16 of probe/compact.py in the model, the writes that compacted named, every
                              merge both ways, each merged copy beside its own ideal, every decision any gate
                              made and both copies just before, and beside the same history with no compaction
                              at all (AUTO off, every press left out); the properties of crdt_model.run, C13's
                              equality for every write that compacted among them
  merge                       copies that meet after writing apart: two copies that each write apart up to just
                              below the line and then meet, at several lines; how many names the merged copy's
                              next summary entry names, and what the first write after the merge does; three
                              copies as well
  search NREP COUNT LINE      the design's twelve configurations over NREP files with AUTO on, as
                              compact_runs.py search runs them, from the design's start and the seeded start
  compact CONFIG COUNT SEED LO HI START LINE
                              random histories of the compaction's alphabet with AUTO on, as compact_runs.py
                              compact draws them
  exhaustive DEPTH LINE       every sequence of DEPTH steps of compact_runs.py's narrow alphabet over two copies
                              from the seeded compacted store, with AUTO on
  bridge COUNT SEED LINE      compact_runs.py's bridge with AUTO on: every file the Encoder writes read by read.py
                              and held to the model's fold

The store is compact_runs.py's: a store started again with the answers, Seal again and the ledger on, what a
summary entry restates in the form `hashes`. The seeded start is built with AUTO off, as compact_runs.py builds
it (copy 0 after the warning's 70 writes and a compaction, every other copy from before them), and every
history from it is played with AUTO on. Every random choice is drawn from a random.Random with a seed given
here or on the command line, as compact_runs.py draws it.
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

FLAGS = CR.FLAGS
HAND_FLAGS = CR.HAND_FLAGS
INTO_1, INTO_0 = CR.INTO_1, CR.INTO_0
fmt, view, model_op, global_ideal = CR.fmt, CR.view, CR.model_op, CR.global_ideal


def setup(line):
    CR.setup()
    M.AUTO, M.AUTO_LINE = True, line
    CR.kind_of = kind_of
    CR.seeded = _seeded_off


_kind_of = CR.kind_of


def kind_of(ops, prop, detail=''):
    """compact_runs.py's classes, and the property of the single write a counterexample as well."""
    if prop == 'auto-reads-otherwise':
        return 'OTHER: a property of the compaction'
    return _kind_of(ops, prop, detail)


def off(f, *a, **kw):
    """f with AUTO off, for the store with no compaction and the seeded start."""
    saved = M.AUTO
    M.AUTO = False
    try:
        return f(*a, **kw)
    finally:
        M.AUTO = saved


def play(ops, flags=HAND_FLAGS, world=None):
    """The history played; for each step whether it applied and whether its write compacted first."""
    W = world.whole_clone() if world is not None else M.World(2, flags)
    if world is None:
        W.maxclients = 6
    steps = []
    for op in ops:
        n = W.stats.get('auto-compacted', 0)
        ok = W.step(model_op(op))
        steps.append((ok, W.stats.get('auto-compacted', 0) != n))
    return W, steps


def named(W, i):
    v = W.fold(W.reps[i])
    return W.auto_named(W.reps[i], v)


def control_of(ops):
    """The same history with no compaction at all: every press left out, played with AUTO off; None where the
    history deletes, edits or copies a ledger, as compact.py's control."""
    import compact as CP
    return CP.control_of(ops)


# ------------------------------------------------------------------ hand
def part_hand(line):
    import compact as CP
    setup(line)
    print('== C1 to C16 in the model (C11 on files only) with every write of the plugin\'s own compacting first at the')
    print('   line of %d names (the next summary entry naming %d or more summary entries), two copies, every merge both' % (line, line))
    print('   ways. Each sequence: its steps, a write that compacted first marked [compacted], the copies before the merge,')
    print('   the properties of crdt_model.run over it (C13\'s equality, auto-reads-otherwise, at every write that')
    print('   compacted), then each merge, the merged copy beside its own ideal, every decision any gate made and both')
    print('   copies just before, then the acts that follow in that copy, and beside the same cell of the same history')
    print('   with no compaction at all (AUTO off, every press left out).')
    tally = {}
    for hid, what, ops, then in CP.histories():
        print('## %s: %s' % (hid, what))
        W, steps = play(ops)
        print('   %s' % ' ; '.join(fmt(op) + ('' if ok else ' (does not apply)') + (' [compacted]' if c else '')
                                   for op, (ok, c) in zip(ops, steps)))
        compacted = sum(1 for ok, c in steps if c)
        tally['writes that compacted'] = tally.get('writes that compacted', 0) + compacted
        print('   before the merge: copy 0 %s | copy 1 %s; the next summary entry names %d and %d' % (
            view(W.fold(W.reps[0])), view(W.fold(W.reps[1])), named(W, 0), named(W, 1)))
        fails = [f for f in M.run([model_op(o) for o in ops], 2, HAND_FLAGS, check_conv=False)]
        shown = [f for f in fails if f[0] != 'info:auto-compacted']
        if shown:
            print('   properties of the sequence: %s' % ', '.join('%s at %d (%s)' % f for f in shown))
        for f in shown:
            if M.ends(f[0]):
                tally['PROPERTY ' + f[0]] = tally.get('PROPERTY ' + f[0], 0) + 1
        control = control_of(ops)
        acc = CP.accepted_of(ops)
        for label, prog in CR.PROGRAMS:
            for d, s in ((1, 0), (0, 1)):
                X = W.whole_clone()
                pre = (X.fold(X.reps[d]), X.fold(X.reps[s]))
                n0 = X.stats.get('auto-compacted', 0)
                X.step(CR.AR.merge_of(prog, d, s))
                x = X.fold(X.reps[d])
                own = M.narrower(x, X.ideal(d), X.reps[d].nodes)
                every = M.narrower(x, global_ideal(X, d), X.reps[d].nodes)
                over = SR.beyond(x, pre)
                u = M.unanswered(X, X.reps[d], x) if x['status'] == 'ok' and x['held'] else None
                nm = named(X, d) if x['status'] == 'ok' else None
                after = []
                for op in CP.bound(then, d):
                    k = X.stats.get('auto-compacted', 0)
                    ok = X.step(model_op(op))
                    after.append('%s %s%s' % (op[0], 'applies' if ok else 'does not apply',
                                              ' [compacted]' if X.stats.get('auto-compacted', 0) != k else ''))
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
                    Y, _ = off(play, control)
                    off(Y.step, CR.AR.merge_of(prog, d, s))
                    y = Y.fold(Y.reps[d])
                    own_c = M.narrower(y, Y.ideal(d), Y.reps[d].nodes)
                    every_c = M.narrower(y, global_ideal(Y, d), Y.reps[d].nodes)
                    if (own and not own_c) or (every and not every_c):
                        flags.append('WIDER THAN WITH NO COMPACTION: %s' % view(y))
                    if y['status'] != 'ok' and x['status'] == 'ok':
                        flags.append('SERVED WHERE THE STORE WITH NO COMPACTION STOPS: %s' % view(y))
                    if x['status'] != 'ok' and y['status'] == 'ok':
                        flags.append('stopped where the store with no compaction serves: %s' % view(y))
                    tally['held to the store with no compaction'] = tally.get('held to the store with no compaction', 0) + 1
                for f in flags:
                    key = f.split(':')[0]
                    tally[key] = tally.get(key, 0) + 1
                tally['cells'] = tally.get('cells', 0) + 1
                print('   %-44s into %d: %s%s; %s; then %s: %s%s' % (
                    label, d, view(x), '' if nm is None else '; the next summary entry names %d' % nm, CR.heads_line(X, d),
                    ', '.join(after) or 'nothing', view(xa), ''.join('; ' + f for f in flags)))
    print('== cells: %d; writes that compacted first, before the merges: %d; flagged: %s' % (
        tally.pop('cells', 0), tally.pop('writes that compacted', 0),
        ', '.join('%s %d' % kv for kv in sorted(tally.items())) or 'none'))
    # C13 with AUTO: the press held beside a revocation and Recreate is the compaction of that write
    seqs = dict((h[0], h) for h in CP.histories())
    W, steps = play(seqs['C13'][2])
    X, _ = play(seqs['C13a'][2])
    w = M.seal_with_differs(W, X, 0)
    print('== C13 with the line on: the press, a revocation and Recreate in a single write, beside the same acts written'
          ' apart: %s' % ('the same but for the summary entries' if not w else ('DIFFERS: ' + w) if not w.startswith('info:')
                         else 'the same reading, ' + w[5:]))


# ------------------------------------------------------------------ the merge
def writes(g, n, name='ph'):
    return [('padd', g, name) if k % 2 == 0 else ('prem', g, name) for k in range(n)]


def apart(W, g, line, name):
    """Writes at gate g up to just below the line: as many as leave the copy's next summary entry naming the
    line without a write that compacted. Returns how many were written."""
    k = 0
    while True:
        if named(W, g) >= line:
            return k
        n = W.stats.get('auto-compacted', 0)
        X = W.whole_clone()
        assert X.step(('padd' if k % 2 == 0 else 'prem', g, name))
        assert X.stats.get('auto-compacted', 0) == n
        W.put_back(X)
        k += 1


def part_merge():
    print('== copies that write apart up to the line and then meet, in the model, where the line is a count of names and no ceiling')
    print('   holds: copies from a common compacted store (copy 0 after the base and a compaction, synchronized into')
    print('   the others), each writing apart, a name added and removed in turn, as far as it goes with no write')
    print('   that compacts: each write is taken where the copy\'s next summary entry names fewer than the line, so')
    print('   each copy stops with its next summary entry naming the line. Then Synchronize into copy 0 (and back),')
    print('   the names copy 0\'s next summary entry names, and the first write after the merge in copy 0: a pairing,')
    print('   then a name. The properties of crdt_model.run over every history, the merges both ways and the')
    print('   convergence among them.')
    import compact as CP
    for nrep in (2, 3):
        for line in (2, 3, 5, 8, 13):
            setup(line)
            base = CP.base() + [('compact', 0)] + [('merge', 'kp_sync', j, 0) for j in range(1, nrep)]
            W = off(_world, nrep, base)
            counts = [apart(W, g, line, 'p%d' % g) for g in range(nrep)]
            before = [named(W, g) for g in range(nrep)]
            ops = base + [op for g in range(nrep) for op in writes(g, counts[g], 'p%d' % g)]
            for j in range(1, nrep):
                W.step(('merge', 'kp_sync', 0, j))
            ops += [('merge', 'kp_sync', 0, j) for j in range(1, nrep)]
            v = W.fold(W.reps[0])
            m = named(W, 0)
            n = W.stats.get('auto-compacted', 0)
            ok = W.step(('pair', 0))
            first = 'compacted first' if W.stats.get('auto-compacted', 0) != n else 'did not compact'
            after = named(W, 0)
            n = W.stats.get('auto-compacted', 0)
            ok2 = W.step(('padd', 0, 'pz'))
            second = 'compacted first' if W.stats.get('auto-compacted', 0) != n else 'did not compact'
            ops += [('pair', 0), ('padd', 0, 'pz')]
            fails = [f for f in M.run(ops, nrep, HAND_FLAGS) if not f[0].startswith('info:')]
            print('   %d copies, line %2d: writes apart %s, each next summary entry naming %s; merged: %s, the next summary'
                  ' entry names %d (%s); a pairing %s, %s, then names %d; a name %s, %s; properties: %s' % (
                      nrep, line, ', '.join(map(str, counts)), ', '.join(map(str, before)), v['status'], m,
                      'that is %d copies times the line, less %d' % (nrep, nrep * line - m),
                      'applies' if ok else 'does not apply', first, after, 'applies' if ok2 else 'does not apply',
                      second, ', '.join('%s at %d (%s)' % f for f in fails) or 'none'))
    setup(3)
    print('== what a merged copy names: each copy brings the summary entries it wrote since its last compaction and')
    print('   that compaction\'s summary entry, and the common summary entry is named once where no copy compacted')
    print('   apart; so k copies that each stop below the line meet naming k times one less than the line, and one,')
    print('   and k copies that each compacted apart once and then stopped below the line meet naming k times the')
    print('   line. Each history: the copies apart, then Synchronize into copy 0, the line at 3')
    for nrep, comp in ((2, False), (2, True), (3, True)):
        W = off(_world, nrep, CP.base() + [('compact', 0)] + [('merge', 'kp_sync', j, 0) for j in range(1, nrep)])
        for g in range(nrep):
            if comp:
                apart(W, g, 3, 'p%d' % g)
                n = W.stats.get('auto-compacted', 0)
                W.step(('padd', g, 'q%d' % g))      # crosses the line: compacts apart
                assert W.stats.get('auto-compacted', 0) == n + 1
            apart(W, g, 3, 'r%d' % g)
        each = [named(W, g) for g in range(nrep)]
        for j in range(1, nrep):
            W.step(('merge', 'kp_sync', 0, j))
        print('   %d copies%s: each next summary entry names %s; merged into copy 0: the next summary entry names %d,'
              ' ledgers in force %d' % (nrep, ', each having compacted apart once' if comp else ' from a common compaction',
                                        ', '.join(map(str, each)), named(W, 0), len(W.fold(W.reps[0])['ledgers'])))


def _world(nrep, ops):
    W = M.World(nrep, HAND_FLAGS)
    W.maxclients = 6
    for op in ops:
        assert W.step(op), op
    return W


# ------------------------------------------------------------------ the searches, with AUTO on
def expand(ops):
    """The history with every press left out and every press held beside acts written as its acts."""
    out = []
    for op in ops:
        if op[0] in ('compact', 'compactsee'):
            continue
        out += list(op[2:]) if op[0] == 'compact+' else [op]
    return out


def clear_check(ops, nrep, flags, world):
    """compact_runs.py's check of a history with every deletion record cleared, held to the store with no
    compaction at all: the history as drawn with the line on, beside the same history with every press left
    out, every press held beside acts written as its acts, and the line off. compact_runs.py's check leaves a
    press held beside acts out together with its acts, which makes another history wherever such a press
    writes its acts with nothing to compact, as it does with the line on."""
    def end(ops_, auto):
        M.AUTO = auto
        try:
            W = world.whole_clone() if world is not None else M.World(nrep, flags)
            for op in ops_:
                W.step(op)
            return W
        finally:
            M.AUTO = True
    A, Bw = end(ops, True), end(expand(ops), False)
    out = []
    for i in range(nrep):
        a = M.narrower(A.fold(A.reps[i]), A.ideal(i), A.reps[i].nodes)
        b = M.narrower(Bw.fold(Bw.reps[i]), Bw.ideal(i), Bw.reps[i].nodes)
        if a and not b:
            out.append('file %d: %s' % (i, a))
    return out


def chunk(args):
    """compact_runs.py's chunk, with a history held to the store with no compaction at all wherever it clears
    every deletion record and compacts, by a press or by a write that compacted first."""
    line, rest = args
    setup(line)
    what, cfg, nrep, seed, first, n, lohi, start = rest
    flags = FLAGS.but()
    flags.mode = 'clean' if cfg in ('', 'synconly') else ''
    world = CR.seeded(nrep, flags) if start == 'seeded' else None
    rng = random.Random(seed)
    if what == 'design':
        acts, merges, faults = M.alphabet(nrep, cfg, flags)
    else:
        acts, merges, faults = CR.compact_alphabet(nrep)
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
        pressed = any(op[0] in ('compact', 'compact+') for op in ops)
        if pressed:
            extra['compacted'] += 1
        if any(op[0] == 'clear' for op in ops) and (pressed or any(f[0] == 'info:auto-compacted' for f in fails)):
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


_seeded_on = CR.seeded


def _seeded_off(nrep, flags):
    return off(_seeded_on, nrep, flags)


def part_search(nrep, count, line, workers):
    setup(line)
    print('== the store with the ledger and the compaction at the plugin\'s own write, the line at %d names: the design\'s'
          ' search, its twelve configurations over %d files, %d histories each, its seeds, compact and every deletion'
          ' record cleared in the alphabet, a ledger among what a person deletes and edits; from the design\'s start,'
          ' then from the seeded compacted store (copy 0 after 70 writes and a compaction, the other copies from'
          ' before, built with the line off)' % (line, nrep, count))
    t0 = time.time()
    per = 1000
    for start in ('design', 'seeded'):
        print('-- start: %s' % start)
        jobs = []
        for k, (name, cfg) in enumerate(M.CONFIGS):
            for c in range(0, count, per):
                jobs.append((line, ('design', cfg, nrep, 100 + k + 10 * nrep, c, min(per, count - c), (3, 9), start)))
        with multiprocessing.Pool(workers) as pool:
            res = pool.map(chunk, jobs)
        flags = FLAGS.but()
        world = CR.seeded(nrep, flags) if start == 'seeded' else None
        for k, (name, cfg) in enumerate(M.CONFIGS):
            f = flags.but()
            f.mode = 'clean' if cfg in ('', 'synconly') else ''
            mine = [r for j, r in zip(jobs, res) if j[1][1] == cfg]
            for x in CR.report('%-66s %d files %6d histories' % (name, nrep, count), mine, nrep, f, world):
                print(x)
            print('    histories with a write that compacted first: %d' % sum(r[0].get('info:auto-compacted', 0) for r in mine))
    print('== %.0f s' % (time.time() - t0))


def part_compact(config, count, seed, lo, hi, start, line, workers):
    setup(line)
    nrep = 3 if config == 'three' else 2
    acts, merges, faults = CR.compact_alphabet(nrep)
    print('== %d histories of the compaction\'s alphabet over %d copies, %d to %d steps, seed %d, from the %s start,'
          ' every write of the plugin\'s own compacting first at the line of %d names: %d acts, %d merges and %d'
          ' faults, drawn as compact_runs.py compact draws them' % (
              count, nrep, lo, hi, seed, start, line, len(acts), len(merges), len(faults)))
    t0 = time.time()
    per = 500
    jobs = [(line, ('compact', config, nrep, seed * 100003 + c, 0, min(per, count - c * per), (lo, hi), start))
            for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(chunk, jobs)
    for j, r in zip(jobs, res):
        base = (j[1][3] - seed * 100003) * per
        r[1][:] = [(h + base, ops, f) for (h, ops, f) in r[1]]
        r[3]['clear-wider'][:] = [(h + base, ops, w) for (h, ops, w) in r[3]['clear-wider']]
    flags = FLAGS.but()
    flags.mode = ''
    world = CR.seeded(nrep, flags) if start == 'seeded' else None
    for x in CR.report('   histories', res, nrep, flags, world):
        print(x)
    print('    histories with a write that compacted first: %d' % sum(r[0].get('info:auto-compacted', 0) for r in res))
    print('== %.0f s' % (time.time() - t0))


def exhaustive_chunk(args):
    depth, first, line = args
    setup(line)
    steps = CR.exhaustive_steps()
    W0 = _seeded_off(2, FLAGS)
    total, bad, cleared, compacted = 0, {}, [0, 0], 0
    for rest in itertools.product(steps, repeat=depth - 1):
        seq = (first,) + rest
        total += 1
        fails = M.run(list(seq), 2, FLAGS, check_conv=True, world=W0)
        if any(f[0] == 'info:auto-compacted' for f in fails):
            compacted += 1
        for f in fails:
            key = (f[0], kind_of(list(seq), f[0], f[2]) if M.ends(f[0]) else '')
            if key not in bad or len(seq) < len(bad[key][1]):
                bad[key] = (bad.get(key, (0,))[0], seq, f)
            bad[key] = (bad[key][0] + 1, bad[key][1], bad[key][2])
        if any(op[0] == 'clear' for op in seq) and (any(op[0] == 'compact' for op in seq) or any(
                f[0] == 'info:auto-compacted' for f in fails)):
            cleared[0] += 1
            if clear_check(list(seq), 2, FLAGS, W0):
                cleared[1] += 1
    return total, bad, cleared, compacted


def part_exhaustive(depth, line, workers):
    setup(line)
    steps = CR.exhaustive_steps()
    t0 = time.time()
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(exhaustive_chunk, [(depth, s, line) for s in steps])
    total, bad, cleared, compacted = 0, {}, [0, 0], 0
    for t, b, c, n in res:
        total += t
        compacted += n
        cleared[0] += c[0]
        cleared[1] += c[1]
        for key, (k, s, f) in b.items():
            if key not in bad:
                bad[key] = (k, s, f)
            else:
                bad[key] = (bad[key][0] + k,) + ((s, f) if len(s) < len(bad[key][1]) else bad[key][1:])
    print('== every sequence of %d steps of compact_runs.py\'s narrow alphabet over two copies (%d steps wide), from the'
          ' seeded compacted store built with the line off, every write of the plugin\'s own compacting first at the'
          ' line of %d names, the convergence checked at the end: %d histories, %d with a write that compacted first'
          % (depth, len(steps), line, total, compacted))
    print('   histories with a compaction, pressed or written first, and every deletion record cleared, played again'
          ' with no compaction at all: %d; wider with the ledger than without: %d' % tuple(cleared))
    if not bad:
        print('    no failure')
    for (p, k), (c, s, f) in sorted(bad.items()):
        print('    %s%s x%d; first shortest (%s): %s' % (p, ', ' + k if k else '', c, f[2], ' ; '.join(fmt(op) for op in s)))
    print('== %.0f s' % (time.time() - t0))


def bridge_chunk(args):
    line, rest = args
    setup(line)
    return CR.bridge_chunk(rest)


def part_bridge(count, seed, line, workers):
    setup(line)
    t0 = time.time()
    per = 100
    jobs = [(line, (seed * 100003 + c, min(per, count - c * per), 4, 12)) for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(bridge_chunk, jobs)
    compared = sum(r[0] for r in res)
    differs = [x for r in res for x in r[1]]
    print('== %d histories of the compaction\'s alphabet over two copies, 4 to 12 steps, seed %d, every write of the'
          ' plugin\'s own compacting first at the line of %d names: after every step that applied, the file the copy'
          ' it changed holds written by store.py\'s Encoder, read by read.py and held to the model\'s fold: the state,'
          ' the authority served, the clients admitted, the ledgers in force and how many names they hold' % (
              count, seed, line))
    print('   steps compared %d; steps that differ %d' % (compared, len(differs)))
    for ops, op, a, b in differs[:8]:
        print('      %s, at %s: model %s, read.py %s' % (' ; '.join(fmt(o) for o in ops), fmt(op), a, b))
    print('== %.0f s' % (time.time() - t0))


def main():
    sys.stdout.reconfigure(newline='\n')
    part = sys.argv[1]
    a = sys.argv[2:]
    if part == 'hand':
        part_hand(int(a[0]))
    elif part == 'merge':
        part_merge()
    elif part == 'search':
        part_search(int(a[0]), int(a[1]), int(a[2]), int(a[3]) if len(a) > 3 else 1)
    elif part == 'compact':
        part_compact(a[0], int(a[1]), int(a[2]), int(a[3]), int(a[4]), a[5], int(a[6]), int(a[7]) if len(a) > 7 else 1)
    elif part == 'exhaustive':
        part_exhaustive(int(a[0]), int(a[1]), int(a[2]) if len(a) > 2 else 1)
    elif part == 'bridge':
        part_bridge(int(a[0]), int(a[1]), int(a[2]), int(a[3]) if len(a) > 3 else 1)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
