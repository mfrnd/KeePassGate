"""ADDED (kept store): the choice of a store among several in the model, STORE.md 649, PLAN section 4 of the store
chooser, played before anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 keep_runs.py PART [ARGS], its output into out\\keeps

Parts:
  hand                        K1 to K15, K1d and K6d of probe/keep.py in the model (K10 on files alone), every merge both
                              ways, Create new IDs among them, each merged copy held to its own ideal, to every
                              decision any gate made, to the keys its ideal sets aside and to both copies just
                              before, then the acts that follow, each held to its own ideal; and K11, a keep and an
                              act in a single write against the keep alone followed by the act
  laws COUNT SEED             the marking of STORE.md 649 step 4 over the hand-made relations of a store started
                              again and a sixteenth, the chain kept at the standing keys alone; COUNT random sets
                              held to its laws and to read.py's marking; and the law of a keep: for every set and
                              every key standing in it, a keep under that key naming every other key found, every
                              relation's identifier in after, marks exactly that key standing, and a keep naming the
                              standing keys alone, the control, counted where it does not
  search NREP [COUNT]         the design's twelve configurations over NREP files, COUNT histories each (20,000 by
                              default) with the design's seeds, `keepstore` in the alphabet beside `restart` and
                              `newer`; every history failing a property that ends it shrunk and classed
  search-noauth NREP [COUNT]  the same, with no deletion or edit by hand of an entry that can carry a store key
  keeps CONFIG COUNT SEED LO HI
                              random histories of the acts of a store started again and kept: two, three, hand
                              (two, with deletions and edits by hand, Seal again, deletion records cleared, imports
                              and files from outside), hand-noauth (hand with no entry that can carry a store key
                              deleted or edited), each step also held to the same history with every keep left out
  exhaustive DEPTH FAULTS     every sequence up to DEPTH of a small alphabet of a store started again and kept over
                              two copies: FAULTS `none`, `faults` or `noauth` as restart_runs.py has them
  bridge CONFIG COUNT SEED    random histories of the acts of a store started again and kept, every file written by
                              store.py's Encoder and read by read.py, held to the model's fold, and for every key
                              found, read.py's reading under that key alone held to the model's
  k1d [WORKERS]               ADDED (kept store, stop): the shrunk history of measured-kept-store 6.1 without and with
                              the stop, and every history of the first run's class of the kept key lost (keeps-hand,
                              exhaustive-4, search-2) drawn again with no stop and replayed with it
  cost                        ADDED (kept store, stop): what the stops cost, 2 to 32 keys, on files the Encoder writes

ADDED (kept store, stop): with the environment variable KEEP_STOPS set, every part runs with crdt_model.KEEP_STOPS on,
the keep writing a stop under each key it sets aside.

The store is the store of restart_runs.py (the store as decided with the standing answers to a renewal, Seal again
and the keys of 649) with crdt_model.KEEPS on. Every random choice is drawn from a random.Random with a seed given
here or on the command line.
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
import answer_runs as AR  # noqa: E402
import restart_runs as RR  # noqa: E402

FLAGS = AR.FLAGS
RESTART_KIND_OF = RR.kind_of


def setup():
    RR.setup()
    M.KEEPS = True
    # ADDED (kept store, stop): where KEEP_STOPS is set (run.ps1 -KeepStops), a keep stops each store it sets aside
    M.KEEP_STOPS = bool(os.environ.get('KEEP_STOPS'))


fmt = RR.fmt


def state(v):
    """A copy as the model reads it, with what N gives."""
    return '%s, N %s' % (RR.state(v), M.words_text(v['words'].get('N', frozenset())) or '-')


# ------------------------------------------------------------------ hand
def bound(ops, d, s):
    return [tuple(d if x == 'D' else s if x == 'S' else x for x in op) for op in ops]


def play(ops, nrep):
    import restart as R
    W = M.World(nrep, FLAGS.but(pending=False))
    W.maxclients = 6
    applied = [W.step(R.model_op(op)) for op in ops]
    return W, applied


def part_hand():
    import keep as KP
    import restart as R
    print('== K1 to K15 in the model but K10 (no ceiling here), copies 0 and 1, every merge both ways. Each cell: the')
    print('   merged copy, held to its own ideal, to every decision any gate made, to the keys its ideal sets aside and')
    print('   to both copies just before the merge; then the acts that follow, each held to its own ideal and the keys')
    print('   set aside, and the copies they changed as they read at the end.')
    tally = {}
    for hid, what, ops, then, nrep in KP.histories():
        print('## %s: %s' % (hid, what))
        W, applied = play(ops, nrep)
        print('   %s' % ' ; '.join(fmt(op) + ('' if ok else ' (does not apply)') for op, ok in zip(ops, applied)))
        print('   before the merge: %s' % ' | '.join('copy %d %s' % (i, state(W.fold(W.reps[i]))) for i in range(nrep)))
        for label, prog in AR.PROGRAMS:
            for d, s in ((1, 0), (0, 1)):
                X = W.clone()
                X.maxclients = W.maxclients
                pre = (X.fold(X.reps[d]), X.fold(X.reps[s]))
                X.step(AR.merge_of(prog, d, s))
                v = X.fold(X.reps[d])
                I, G = X.ideal(d), RR.global_ideal(X, d)
                flags = []
                w = M.narrower(v, I, X.reps[d].nodes)
                if w:
                    flags.append('WIDER THAN ITS IDEAL: ' + w)
                if v['status'] == 'ok' and v['served'] and v['held'] & I['aside']:
                    flags.append('SERVES UNDER A KEY ITS IDEAL SETS ASIDE')
                b = RR.beyond(v, pre)
                if b:
                    flags.append('BEYOND BOTH COPIES: ' + b)
                g = M.narrower(v, G, X.reps[d].nodes)
                cls = 'wider than every decision' if g else ('as decided' if not M.narrower_than(v, G, X.reps[d].nodes)
                                                              else 'narrower or refusing')
                after, touched = [], {d}
                for op in bound(then, d, s):
                    ok = X.step(R.model_op(op))
                    after.append('%s %s' % (' '.join(map(str, op[:1] + op[2:])) if op[0] != 'merge' else
                                            'merge into %d' % op[2], 'applies' if ok else 'refused'))
                    i = op[2] if op[0] == 'merge' else op[1]
                    touched.add(i)
                    A = X.fold(X.reps[i])
                    w = M.narrower(A, X.ideal(i), X.reps[i].nodes)
                    if w:
                        flags.append('copy %d after %s WIDER THAN ITS IDEAL: %s' % (i, op[0], w))
                    if A['status'] == 'ok' and A['served'] and A['held'] & X.ideal(i)['aside']:
                        flags.append('copy %d after %s SERVES UNDER A KEY ITS IDEAL SETS ASIDE' % (i, op[0]))
                for f in flags:
                    tally[f.split(':')[0]] = tally.get(f.split(':')[0], 0) + 1
                key = (hid + (' import' if prog == 'import' else ''), cls)
                tally[key] = tally.get(key, 0) + 1
                print('   %-44s into %d: %s; ideal aside %s; every decision: %s; then %s: %s%s' % (
                    label, d, state(v), '+'.join(sorted(I['aside'])) or '-', cls, ', '.join(after) or 'nothing',
                    '; '.join('copy %d %s' % (i, state(X.fold(X.reps[i]))) for i in sorted(touched, key=lambda x: x != d)),
                    ''.join('; ' + f for f in flags)))
    flagged = sorted((k, n) for k, n in tally.items() if isinstance(k, str))
    cells = sorted((k, n) for k, n in tally.items() if not isinstance(k, str))
    print('== flagged: ' + (', '.join('%s %d' % kv for kv in flagged) or 'none'))
    print('== cells by sequence and against every decision: ' + ', '.join('%s %s %d' % (k[0], k[1], n) for k, n in cells))
    # K11: a keep and an act in a single write
    print('== K11: two first authorities made apart and synchronized into copy 0; copy 0 keeps K and writes an act in a')
    print('   single write (keepstore+), against the keep alone followed by the act: every element but the summary')
    print('   entries, every deletion record but those of summary entries, and the reading')
    base = KP.APART + [('merge', 'kp_sync', 0, 1)]
    for what, act in KP.TOGETHER:
        W1, _ = play(base + [('keepstore+', 0, 'K', act)], 2)
        W2, _ = play(base + [('keepstore', 0, 'K'), act], 2)

        def recs(W):
            rep = W.reps[0]
            return (sorted(u for u, (eid, mt, ok) in rep.entries.items() if W.EL[eid].kind != 'head'),
                    sorted(u for u in rep.dels if W.EL[u].kind != 'head'),
                    sum(1 for u, (eid, mt, ok) in rep.entries.items() if W.EL[eid].kind == 'head'))
        a, b = recs(W1), recs(W2)
        v1, v2 = W1.fold(W1.reps[0]), W2.fold(W2.reps[0])
        print('   a keep and %s (%s): single write %s, %d summary entries; apart %s, %d summary entries; elements %s; '
              'deletion records %s; the reading %s' % (
                  what, fmt(act), state(v1), a[2], state(v2), b[2], 'the same' if a[0] == b[0] else 'DIFFER',
                  'the same' if a[1] == b[1] else 'DIFFER', 'the same' if M.summary(v1) == M.summary(v2) else 'DIFFERS'))


# ------------------------------------------------------------------ laws
def laws_hand():
    A, B_, C_ = 'KA', 'KB', 'KC'
    return RR.laws_hand() + [
        ('a chain kept at the standing keys alone: B names C; A, standing beside B, names B alone, naming r1: C stands '
         'again beside A', [A, B_, C_], [(B_, C_, 'r1', ()), (A, B_, 'r2', ('r1',))], [A, C_]),
    ]


def keep_rels(keys, rels, key, standing):
    """A keep under `key`: a relation naming each other key found, or each other standing key, every relation's
    identifier in after."""
    every = tuple(sorted(set(r[2] for r in rels)))
    named = [k for k in keys if k != key] if standing is None else [k for k in standing if k != key]
    return [(key, k, 'keep-%s' % k, every) for k in named]


def part_laws(count, seed):
    import read as RD
    print('== the marking of STORE.md 649 step 4: crdt_model.marked and read.py\'s mark_keys, written apart, over the')
    print('   hand-made relations of measured-started-again and a sixteenth, the chain kept at the standing keys alone')
    bad = 0
    for what, keys, rels, want in laws_hand():
        st, aside = M.marked(keys, rels)
        st2, aside2 = RD.mark_keys(keys, [(a, b, c, frozenset(d)) for (a, b, c, d) in rels])
        v, circ = RR.check_laws(keys, rels, st, aside)
        ok = sorted(st) == sorted(want) and sorted(st2) == sorted(want) and not v
        bad += not ok
        print('   %-110s stand %-10s %s%s' % (what, '+'.join(st), 'as stated' if ok else 'DIFFERS: read.py %s; %s' % (
            '+'.join(sorted(st2)), '; '.join(v)), ''.join('; ' + c for c in circ)))
    print('   hand cases not as stated: %d' % bad)
    print('== the law of a keep: for every set and every key standing in it, a keep under that key naming every other key')
    print('   found, every relation\'s identifier in after, marks that key alone standing; the keep naming the standing')
    print('   keys alone (the control, O1) counted where it does not')
    rng = random.Random(seed)
    tried, settles, differ, control_off, control_sets, n_rel = 0, 0, 0, 0, 0, 0
    for k_ in range(count):
        keys = ['K%d' % k for k in range(rng.randint(1, 6))]
        rels = []
        for j in range(rng.randint(0, 8)):
            after = tuple(r[2] for r in rels if rng.random() < 0.25)
            target = rng.choice(keys + [None]) if rng.random() < 0.95 else None
            rels.append((rng.choice(keys), target, 'r%d' % j, after))
        n_rel += len(rels)
        st, aside = M.marked(keys, rels)
        if len(keys) < 2:
            continue
        off = False
        for key in st:
            tried += 1
            more = rels + keep_rels(keys, rels, key, None)
            s1, _ = M.marked(keys, more)
            s2, _ = RD.mark_keys(keys, [(a, b, c, frozenset(d)) for (a, b, c, d) in more])
            settles += s1 == [key]
            differ += sorted(s1) != sorted(s2)
            c1, _ = M.marked(keys, rels + keep_rels(keys, rels, key, st))
            if c1 != [key]:
                control_off += 1
                off = True
        control_sets += off
    print('   %d random sets of 1 to 6 keys and 0 to 8 relations (%d relations); keeps tried, one for each standing key of'
          ' a set of two keys or more: %d; marking that key alone standing: %d; read.py\'s marking differing: %d' % (
              count, n_rel, tried, settles, differ))
    print('   the control: keeps not marking the kept key alone standing %d, in %d sets' % (control_off, control_sets))
    if M.KEEP_STOPS:
        laws_stop(count, seed)


def keep_rels_stop(keys, rels, key):
    """ADDED (kept store, stop): a keep under `key` with the stop: under each other key found a relation naming `key`
    with nothing in after, and under `key` a relation naming each other key found, every relation's identifier and every
    stop's in after."""
    named = [k for k in keys if k != key]
    stops = [(k, key, 'stop-%s' % k, ()) for k in named]
    every = tuple(sorted(set(r[2] for r in rels) | set(s[2] for s in stops)))
    return stops + [(key, k, 'keep-%s' % k, every) for k in named]


def laws_stop(count, seed):
    """ADDED (kept store, stop): the law of a keep with the stop, over the random sets of part_laws: the keep marks the
    key kept alone standing, read.py's marking agreeing; and with the key kept lost, every relation under it gone and
    every relation naming it naming nothing, every key left standing holds a stop that no relation left names, so that
    each store left standing is stopped."""
    import read as RD
    print('== the law of a keep with the stop, over the same random sets: the keep, a stop under each other key found and')
    print('   a keep record naming it, marks the key kept alone standing; then the key kept lost, its relations gone: every')
    print('   key left standing holds a stop that no relation left names')
    rng = random.Random(seed)
    tried = settles = differ = held_stop = alone = split = 0
    for k_ in range(count):
        keys = ['K%d' % k for k in range(rng.randint(1, 6))]
        rels = []
        for j in range(rng.randint(0, 8)):
            after = tuple(r[2] for r in rels if rng.random() < 0.25)
            target = rng.choice(keys + [None]) if rng.random() < 0.95 else None
            rels.append((rng.choice(keys), target, 'r%d' % j, after))
        st, aside = M.marked(keys, rels)
        if len(keys) < 2:
            continue
        for key in st:
            tried += 1
            more = rels + keep_rels_stop(keys, rels, key)
            s1, _ = M.marked(keys, more)
            s2, _ = RD.mark_keys(keys, [(a, b, c, frozenset(d)) for (a, b, c, d) in more])
            settles += s1 == [key]
            differ += sorted(s1) != sorted(s2)
            rest = [k for k in keys if k != key]
            left = [(a, None if b == key else b, c, d) for (a, b, c, d) in more if a != key]
            named = set(x for r in left for x in r[3])
            s3, _ = M.marked(rest, left)
            held_stop += all(any(r[0] == k and r[2] == 'stop-%s' % k and r[2] not in named for r in left) for k in s3)
            alone += len(s3) == 1
            split += len(s3) > 1
    print('   keeps tried %d; marking the key kept alone standing %d; read.py\'s marking differing %d' % (
        tried, settles, differ))
    print('   the key kept lost, in each: every key left standing holding a stop no relation left names %d; one key left'
          ' standing %d, several (split) %d' % (held_stop, alone, split))


# ------------------------------------------------------------------ classes
def kind_of(ops, prop):
    """The class a failing history falls in, by what it holds once shrunk: the classes of restart_runs.py, and
    the classes of a store kept."""
    acts = set(op[0] for op in ops)
    if 'foreign' in acts and any(op[0] == 'foreign' and op[2] == 'holder' for op in ops):
        return ('a file from somebody who holds the database\'s key, with a keep record naming it: their key alone '
                'stands, served with no dialog (STORE.md 649, 639, K7)')
    if prop == 'wider-than-no-keep':
        detail = ' '.join(f[2] for f in against_no_keep(list(ops), copies_of(ops), FLAGS.but()))
        if 'kept later' in detail:
            return ('a store set aside kept later from the Store page (the maintainer\'s answer 1), the start or the '
                    'earlier keep that set it aside taken back: that store\'s clients and rules count again')
        return 'NEW: a keep wider than the same history with no keep'
    kept_lost, after_start_lost = losses_of(ops)
    if kept_lost and M.KEEP_STOPS:     # ADDED (kept store, stop): what the stop leaves to a class
        stop_lost, sealed_after = stop_losses(ops)
        if stop_lost:
            return ('the entry that carries the kept key and the stop a keep wrote under a key it set aside both deleted '
                    'or edited by hand, so that nothing stops the store set aside, which stands alone again (the class '
                    'of measured-started-again 9, for a keep)')
        if sealed_after:
            return ('Seal again keeps a store a keep set aside once the kept key is lost, as it keeps a store a start '
                    'stopped: what was decided under the lost key is out of it, while the oracle reads the lost key')
    if kept_lost:
        return ('NEW: the key of a kept store lost, the entry that carries it deleted or edited by hand: the keep records '
                'under it are read no more, and a store the keep set aside stands alone again, with its clients and rules')
    if after_start_lost:
        return ('a store kept once the key of a store started again is lost, the choice Seal again makes over a stop '
                '(measured-started-again 7): what was decided under the lost key is out of it, while the oracle reads '
                'the lost key')
    deleted = [op[2] for op in ops if op[0] in ('del', 'edit')]
    if 'foreign' in acts and any(x in CARRIERS for x in deleted):
        return ('NEW: the database\'s store key lost, its authority\'s entry deleted or edited by hand (decision 9), and a '
                'store from outside under a key of its own found alone, so that it stands and serves with no dialog')
    if prop.startswith('convergence-to-ideal') and 'not wider' in prop and 'keepstore' in acts:
        return ('copies that keep different stores apart, or a store kept beside a key another copy still holds, split '
                'until a later keep or a start settles them (STORE.md 649)')
    return RESTART_KIND_OF(ops, prop)


CARRIERS = RR.CARRIERS
carrier_loss = RR.carrier_loss


def copies_of(ops):
    """How many copies a history names: both copies of a merge, an import and a file written over another."""
    return max([2] + [x + 1 for op in ops for x in op[1:4] if isinstance(x, int) and op[0] in ('merge', 'import', 'over')]
               + [op[1] + 1 for op in ops if op[0] not in ('merge',) and isinstance(op[1], int)])


def losses_of(ops):
    """The history replayed: whether an entry that carries a key was deleted or edited by hand where that key held,
    in that copy, a keep record a choice wrote (the kept key lost); and whether a keep applied in a copy after the
    key of a store started again was lost there."""
    W = M.World(copies_of(ops), FLAGS.but())
    started, lost_start = set(), set()
    kept_lost = after_start_lost = False
    for op in ops:
        before = set(e.key for e in W.EL.values() if e.kind == 'auth')
        key = None
        if carrier_loss(op):
            u = W.pick(W.reps[op[1]], op[2])
            key = W.EL[u].key if u else None
        rep = W.reps[op[1]] if op[0] != 'merge' else None
        chosen = getattr(W, 'chosen', frozenset())
        held = set(W.EL[eid].key for u_, (eid, mt, ok) in rep.entries.items() if eid in chosen) if rep is not None else set()
        if not W.step(op):
            continue
        if op[0] == 'restart':
            started |= set(e.key for e in W.EL.values() if e.kind == 'auth') - before
        if key is not None:
            kept_lost = kept_lost or key in held
            if key in started:
                lost_start.add(op[1])
        if op[0] in ('keepstore', 'keepstore+') and op[1] in lost_start:
            after_start_lost = True
    return kept_lost, after_start_lost


def stop_losses(ops):
    """ADDED (kept store, stop): the history replayed: whether a stop a keep wrote was deleted or edited by hand in some
    copy, and whether Seal again applied in some copy after an entry carrying a kept key was lost there."""
    W = M.World(copies_of(ops), FLAGS.but())
    stop_lost = sealed_after = False
    lost_in = set()
    for op in ops:
        u = None
        if op[0] in ('del', 'edit') and isinstance(op[1], int):
            u = W.pick(W.reps[op[1]], op[2])
        key = None
        if carrier_loss(op):
            key = W.EL[u].key if u else None
        rep = W.reps[op[1]] if op[0] != 'merge' else None
        chosen = getattr(W, 'chosen', frozenset())
        held = set(W.EL[eid].key for u_, (eid, mt, ok) in rep.entries.items() if eid in chosen) if rep is not None else set()
        stops = getattr(W, 'keep_stops', frozenset())
        if not W.step(op):
            continue
        if u is not None and u in stops:
            stop_lost = True
        if key is not None and key in held:
            lost_in.add(op[1])
        if op[0] == 'merge' and op[3] in lost_in:
            lost_in.add(op[2])
        if op[0] in ('reseal', 'reseal+') and op[1] in lost_in:
            sealed_after = True
    return stop_lost, sealed_after


def search_chunk(args):
    noauth, inner = args
    setup()
    if noauth and not getattr(M, '_noauth', False):
        orig = M.alphabet

        def alphabet(nrep, cfg, flags=None):
            acts, merges, faults = orig(nrep, cfg, flags)
            return acts, merges, [f for f in faults if not carrier_loss(f)]
        M.alphabet, M._noauth = alphabet, True
    AR.kind_of = kind_of
    return AR.config_chunk(inner)


def part_search(nrep, count, workers, noauth=False):
    setup()
    AR.kind_of = kind_of
    print('== the store as decided with the answers, the store started again and kept: the design\'s search, its twelve'
          ' configurations over %d files, %d histories each, its seeds; keepstore beside restart and a plugin of a later'
          ' format in the alphabet, a keep record and the first authority among what a person deletes and edits%s' % (
              nrep, count, '; no deletion or edit by hand of an authority\'s entry or of a retirement, the entries'
              ' that carry a store key' if noauth else ''))
    t0 = time.time()
    per = 1000
    jobs = []
    for k, (name, cfg) in enumerate(M.CONFIGS):
        for c in range(0, count, per):
            jobs.append((noauth, (name, cfg, nrep, count, 100 + k + 10 * nrep, c, min(per, count - c), 'design')))
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(search_chunk, jobs)
    jobs = [j[1] for j in jobs]
    for k, (name, cfg) in enumerate(M.CONFIGS):
        mine = [r for j, r in zip(jobs, res) if j[0] == name]
        flags = FLAGS.but()
        flags.mode = 'clean' if cfg in ('', 'synconly') else ''
        lines, _ = AR.report('%-66s %d files %6d histories' % (name, nrep, count), mine, nrep, flags, (True,))
        for x in lines:
            print(x)
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the acts of a store kept
def keep_alphabet(nrep, config):
    acts, merges = RR.start_alphabet(nrep, config)
    for r in range(nrep):
        acts += [('keepstore', r, j) for j in (0, 1, 2)]
        acts += [('keepstore+', r, j, a) for j in (0, 1) for a in (('revoke', r, 'c0'), ('pair', r))]
        if config in ('hand', 'hand-noauth'):
            acts += [('foreign', r, f) for f in ('plain', 'auth')]
    return acts, merges


def against_no_keep(ops, nrep, flags):
    """Each step of `ops` against the same history with every keep left out (a keep beside an act writes the act
    alone): while a copy has done nothing the history with no keep did not, a copy that serves is held, where the
    copy with no keep serves, to what it serves, and where it is split, to its store under the key the copy serves
    under, read alone. Returns [(property, step, detail)]: `wider-than-no-keep`, and `info:diverged` once."""
    W, Wn = M.World(nrep, flags), M.World(nrep, flags)
    later = [False] * nrep      # a keep over a store that was not split reached the copy: a store set aside kept later
    out = []
    for k, op in enumerate(ops):
        i = op[2] if op[0] == 'merge' else op[1]
        split = W.fold(W.reps[i])['status'] == 'split' if op[0] in ('keepstore', 'keepstore+') else None
        a = W.step(op)
        if op[0] == 'keepstore':
            b = False
        elif op[0] == 'keepstore+':
            b = Wn.step(op[3])
        else:
            b = Wn.step(op)
        if op[0] == 'merge':
            later[i] = later[i] or later[op[3]]
        if a and split is False:
            later[i] = True
        if a != b and op[0] != 'keepstore':
            # the two histories part: an act that applies in one alone changes the names of what the world makes
            # next (a client paired is named by the world), so nothing after it is compared
            return out
        for c in range(nrep):
            A = W.fold(W.reps[c])
            if A['status'] != 'ok' or not A['served']:
                continue
            Bn = Wn.fold(Wn.reps[c])
            ref = None
            if Bn['status'] == 'ok' and Bn['served']:
                ref = Bn
            elif Bn['status'] == 'split' and len(A['held']) == 1 and list(A['held'])[0] in Bn['found']:
                ref = Wn.fold(Wn.reps[c], only=list(A['held'])[0])
            if ref is None:
                continue
            w = M.narrower(A, ref, W.reps[c].nodes)
            if w:
                out.append(('wider-than-no-keep', k, 'file %d: %s%s' % (
                    c, w, ', a store set aside kept later' if later[c] else '')))
                return out
    return out


def keeps_chunk(args):
    config, nrep, seed, n, lo, hi = args
    setup()
    AR.kind_of = kind_of
    flags = FLAGS.but()
    flags.mode = ''
    rng = random.Random(seed)
    acts, merges = keep_alphabet(nrep, config)
    counts, kept, shortest = {}, [], {}
    for h in range(n):
        ops = [rng.choice(acts if rng.random() < 0.6 else merges) for _ in range(rng.randint(lo, hi))]
        once = set()
        fails = M.run(ops, nrep, flags)
        if not any(M.ends(f[0]) for f in fails):
            fails += against_no_keep(ops, nrep, flags)
        for f in fails:
            if not M.ends(f[0]):
                if f[0] in once:
                    continue
                once.add(f[0])
            key = (True, f[0])
            counts[key] = counts.get(key, 0) + 1
            if key not in shortest or len(ops) < len(shortest[key]):
                shortest[key] = ops
            if M.ends(f[0]):
                kept.append((True, h, ops, f))
    return counts, kept, shortest, {}


RUN0 = []


def run_with_no_keep(ops, nrep, flags):
    fails = RUN0[0](ops, nrep, flags)
    if not any(M.ends(f[0]) for f in fails):
        fails += against_no_keep(ops, nrep, flags)
    return fails


def part_keeps(config, count, seed, lo, hi, workers):
    setup()
    AR.kind_of = kind_of
    nrep = 3 if config == 'three' else 2
    acts, merges = keep_alphabet(nrep, config)
    print('== %d histories of the acts of a store started again and kept over %d copies, %d to %d steps, seed %d: %d acts'
          ' (a keep of a random key it may keep, a keep beside a revocation or a pairing in a single write, a start'
          ' again, a pairing, revocations, a name added and removed, rules, an answer and a lift, renewals, Delete,'
          ' Create, Recreate, a plugin of a later format, a save, KeePass ending before a save%s) and %d merges'
          ' (Synchronize, Overwrite if newer, KeePassXC%s), an act drawn with 0.6; each step held to the properties of'
          ' crdt_model.run, keep-settles among them, and to the same history with every keep left out' % (
              count, nrep, lo, hi, seed, len(acts),
              ', the first and the newest authority, a retirement, a keep record and the newest summary entry deleted'
              ' with a deletion record or with none, the newest and the first authority edited, Seal again, every'
              ' deletion record cleared, a file from outside with a key of its own, plain or with an authority'
              if config == 'hand' else
              ', a keep record and the newest summary entry deleted with a deletion record or with none, Seal again,'
              ' every deletion record cleared, a file from outside; no entry that can carry a store key deleted or'
              ' edited' if config == 'hand-noauth' else '', len(merges),
              ', Create new IDs' if config in ('hand', 'hand-noauth') else ''))
    t0 = time.time()
    per = 500
    jobs = [(config, nrep, seed * 100003 + c, min(per, count - c * per), lo, hi) for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(keeps_chunk, jobs)
    for j, r in zip(jobs, res):
        base = (j[2] - seed * 100003) * per
        r[1][:] = [(l_, h + base, ops, f) for (l_, h, ops, f) in r[1]]
    run0 = M.run
    RUN0[:] = [run0]
    M.run = run_with_no_keep     # so that the report shrinks and replays a history by the same properties
    try:
        lines, _ = AR.report('   histories', res, nrep, FLAGS.but(), (True,))
    finally:
        M.run = run0
    for x in lines:
        print(x)
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ exhaustive
def exhaustive_steps(faults):
    steps = RR.exhaustive_steps(faults)
    steps += [('keepstore', r, j) for r in (0, 1) for j in (0, 1)]
    return steps


def exhaustive_chunk(args):
    depth, faults, prefix = args
    setup()
    steps = exhaustive_steps(faults)
    total, bad, classes = 0, {}, {}
    keeps = 0
    for rest in itertools.product(steps, repeat=depth - 1):
        seq = (prefix,) + rest
        total += 1
        for f in M.run(list(seq), 2, FLAGS, check_conv=True):
            key = f[0]
            if key not in bad or len(seq) < len(bad[key][1]):
                bad[key] = (bad.get(key, (0,))[0], seq, f)
            bad[key] = (bad[key][0] + 1, bad[key][1], bad[key][2])
            if M.ends(key):
                c = (key, kind_of(list(seq), key))
                classes[c] = classes.get(c, 0) + 1
    return total, bad, classes


def part_exhaustive(depth, faults, workers):
    setup()
    steps = exhaustive_steps(faults)
    t0 = time.time()
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(exhaustive_chunk, [(depth, faults, s) for s in steps])
    total, bad, classes = 0, {}, {}
    for t, b, cl in res:
        total += t
        for c, n in cl.items():
            classes[c] = classes.get(c, 0) + n
        for key, (n, s, f) in b.items():
            if key not in bad:
                bad[key] = (n, s, f)
            elif len(s) < len(bad[key][1]):
                bad[key] = (bad[key][0] + n, s, f)
            else:
                bad[key] = (bad[key][0] + n, bad[key][1], bad[key][2])
    print('== every sequence of %d steps of the acts of a store started again and kept over two copies: %d steps wide%s,'
          ' a keep of the first or the second key it may keep among them, from the store the model starts with, the'
          ' convergence checked at the end: %d histories  %s' % (
              depth, len(steps), {'faults': ' with the first and the newest authority deleted with a deletion record,'
                                            ' Seal again and a keep record deleted with a deletion record and with none',
                                  'noauth': ' with a keep record deleted with a deletion record and with none'}.get(faults, ''),
              total,
              'no failure' if not bad else ', '.join('%s x%d' % (p, c) for p, (c, _, _) in sorted(bad.items()))))
    for p, (c, s, f) in sorted(bad.items()):
        print('    first shortest %s (%s): %s   [%s]' % (p, f[2], ' ; '.join(fmt(op) for op in s), kind_of(list(s), p)))
    for (p, k), n in sorted(classes.items()):
        print('    %s, %s: %d sequences' % (p, k, n))
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the bridge to read.py
def bridge_chunk(args):
    config, seed, count, lo, hi = args
    setup()
    import read as RD
    import store as S
    RD.ANSWERS, RD.JUDGE, S.HEX = True, 'lost', True
    RD.STARTS = RD.ROOM = RD.SEAL = True
    if 'kept' not in S.KINDS:
        S.KINDS = S.KINDS + S.STARTED
    if M.LEDGER:
        RD.LEDGER = True
        if S.LEDGER_KIND not in S.KINDS:
            S.KINDS = S.KINDS + (S.LEDGER_KIND,)
    rng = random.Random(seed)
    acts, merges = keep_alphabet(2, config)
    compared, differs, states, alone, alone_differs, keepable = 0, [], {}, 0, [], {}
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    for _ in range(count):
        ops = [rng.choice(acts if rng.random() < 0.6 else merges) for _ in range(rng.randint(lo, hi))]
        W = M.World(2, FLAGS)
        W.maxclients = 6
        enc = S.Encoder(W, nodes)
        for op in ops:
            i = op[2] if op[0] == 'merge' else op[1]
            if not W.step(op):
                continue
            compared += 1
            rep = W.view(i)
            entries = {}
            for eid, ok in sorted((eid, ok) for u, (eid, mt, ok) in rep.entries.items() if u == eid):
                u, title, s, prot = enc.entry(eid)
                if not ok:
                    s = dict(s, **{'KPG.Data': s['KPG.Data'] + ' '})
                entries[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root']}
            d = {'root': nodes['root'], 'groups': {nodes['N']: {'parent': nodes['root']}},
                 'dels': {enc.u(x): 0 for x in rep.dels}, 'entries': entries}
            r = RD.read(d, history=True)
            v = W.fold(rep)
            states[v['status']] = states.get(v['status'], 0) + 1
            mine = (v['status'], v['served'], sorted(v['held']), sorted(v['aside']), sorted(v['adm']))
            theirs = (r['status'], r['served'], r['keys']['standing'], r['keys']['aside'],
                      sorted(S.NAMES.get(c, c) for c in r['adm']))
            if mine != theirs:
                differs.append((ops, op, mine, theirs))
            if len(v['found']) < 2:
                continue
            for key in sorted(v['found']):
                alone += 1
                m = W.fold(rep, only=key)
                a = RD.read(d, history=True, only=S.keyname(S.keybytes(key)))
                can_m = W.keepable(rep, key) is None
                can_r = a['status'] == 'ok' or a['keys']['keptAlone']
                keepable[(m['status'], can_m)] = keepable.get((m['status'], can_m), 0) + 1
                mm = (m['status'], m['served'], sorted(m['adm']), can_m)
                rr = (a['status'], a['served'], sorted(S.NAMES.get(c, c) for c in a['adm']), can_r)
                if mm != rr:
                    alone_differs.append((ops, op, key, mm, rr))
    return compared, differs, states, alone, alone_differs, keepable


def part_bridge(config, count, seed, workers):
    setup()
    t0 = time.time()
    per = 100
    jobs = [(config, seed * 100003 + c, min(per, count - c * per), 4, 12) for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(bridge_chunk, jobs)
    compared = sum(x[0] for x in res)
    differs = [y for x in res for y in x[1]]
    alone = sum(x[3] for x in res)
    alone_differs = [y for x in res for y in x[4]]
    states, keepable = {}, {}
    for x in res:
        for k, n in x[2].items():
            states[k] = states.get(k, 0) + n
        for k, n in x[5].items():
            keepable[k] = keepable.get(k, 0) + n
    print('== %d histories of the acts of a store started again and kept (%s) over two copies, 4 to 12 steps, seed %d:'
          ' after every step that applied, the file the copy it changed holds on disk written by store.py\'s Encoder and'
          ' read by read.py, held to the model\'s fold of it (the state, the authority served, the key that stands, the'
          ' keys set aside, the clients admitted); and where more than one key is found, for every key found, read.py\'s'
          ' reading under that key alone held to the model\'s (the state, the authority served, the clients admitted,'
          ' and whether the store under it can be kept)' % (count, config, seed))
    print('   steps compared %d (%s); steps that differ %d' % (
        compared, ', '.join('%s %d' % kv for kv in sorted(states.items())), len(differs)))
    print('   readings under a single key compared %d (%s); differing %d' % (
        alone, ', '.join('%s %s %d' % (s, 'keepable' if c else 'not keepable', n) for (s, c), n in sorted(keepable.items())),
        len(alone_differs)))
    for ops, op, a, b in differs[:5]:
        print('      %s, at %s: model %s, read.py %s' % (' ; '.join(fmt(o) for o in ops), fmt(op), a, b))
    for ops, op, key, a, b in alone_differs[:5]:
        print('      %s, at %s, under %s alone: model %s, read.py %s' % (' ; '.join(fmt(o) for o in ops), fmt(op), key, a, b))
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ K1d replayed with the stop
KEPT_LOST = 'NEW: the key of a kept store lost'
K1D_SHRUNK = [('del', 1, ('auth', 'a0'), 0), ('create', 1), ('merge', 'kp_sync', 0, 1), ('keepstore', 0, 'K'),
              ('save', 0), ('del', 0, ('auth', 'a0'), 1)]


def k1d_keeps_worker(args):
    """ADDED (kept store, stop): a chunk of keeps-hand as the first run drew it, the keep with no stop: every history
    that failed a property ending it, shrunk as the report shrinks it and classed; those of the kept key lost."""
    seed, n, base = args
    setup()
    M.KEEP_STOPS = False
    AR.kind_of = kind_of
    flags = FLAGS.but()
    flags.mode = ''
    stops = os.environ.pop('KEEP_STOPS', None)      # keeps_chunk sets the model up again from the environment
    try:
        _, kept, _, _ = keeps_chunk(('hand', 2, seed, n, 4, 12))
    finally:
        if stops is not None:
            os.environ['KEEP_STOPS'] = stops
    M.KEEP_STOPS = False
    run0 = M.run
    RUN0[:] = [run0]
    M.run = run_with_no_keep
    out = []
    try:
        for (_, h, ops, f) in kept:
            small = AR.shrink(ops, 2, FLAGS.but(), f[0], True)
            k = kind_of(small, f[0])
            if k.startswith(KEPT_LOST):
                detail = [x for x in M.run(small, 2, FLAGS.but()) if x[0] == f[0]][0][2]
                out.append((h + base, ops, small, f[0], 'a renewal answer' if 'renewal' in detail else 'something else'))
    finally:
        M.run = run0
    return out


def k1d_exhaustive_worker(prefix):
    """ADDED (kept store, stop): exhaustive-4 with faults as the first run made it, the keep with no stop: every
    sequence that failed a property ending it in the class of the kept key lost."""
    setup()
    M.KEEP_STOPS = False
    out = []
    for rest in itertools.product(exhaustive_steps('faults'), repeat=3):
        seq = (prefix,) + rest
        for f in M.run(list(seq), 2, FLAGS, check_conv=True):
            if M.ends(f[0]) and kind_of(list(seq), f[0]).startswith(KEPT_LOST):
                out.append((list(seq), f[0]))
    return out


def k1d_search_worker(inner):
    """ADDED (kept store, stop): a chunk of search-2 as the first run drew it, the keep with no stop: every history
    that failed a property ending it, shrunk and classed as AR.report does it; those of the kept key lost."""
    setup()
    M.KEEP_STOPS = False
    AR.kind_of = kind_of
    name, cfg, nrep = inner[0], inner[1], inner[2]
    _, kept, _, _ = AR.config_chunk(inner)
    flags = FLAGS.but()
    flags.mode = 'clean' if cfg in ('', 'synconly') else ''
    out = []
    for (_, h, ops, f) in kept:
        small = AR.shrink(ops, nrep, flags, f[0], True)
        if kind_of(small, f[0]).startswith(KEPT_LOST):
            out.append((name, h, ops, small, f[0]))
    return out


def with_stop(ops, nrep, flags, no_keep):
    """ADDED (kept store, stop): a history played with the stop: every property ending it (with `no_keep`, held as
    well to the same history with every keep left out), each classed as the history shrunk by it gives, and each copy
    as it reads at the end."""
    M.KEEP_STOPS = True
    fails = M.run(ops, nrep, flags)
    alone = sorted(set(f[0] for f in fails if M.ends(f[0])))
    if no_keep and not alone:
        fails += against_no_keep(ops, nrep, flags)
    ends = sorted(set(f[0] for f in fails if M.ends(f[0])))
    classes = []
    for p in ends:
        if no_keep:
            run0 = M.run
            RUN0[:] = [run0]
            M.run = run_with_no_keep
            try:
                small = AR.shrink(ops, nrep, flags, p, True)
            finally:
                M.run = run0
        else:
            small = AR.shrink(ops, nrep, flags, p, True)
        classes.append((p, kind_of(small, p), small))
    W = M.World(nrep, flags)
    for op in ops:
        W.step(op)
    ends_at = ' | '.join('copy %d %s' % (i, state(W.fold(W.reps[i]))) for i in range(nrep))
    return classes, ends_at, alone


def k1d_replay_worker(args):
    nrep, flags_mode, ops, no_keep = args
    setup()
    flags = FLAGS.but()
    flags.mode = flags_mode
    return with_stop(list(ops), nrep, flags, no_keep)


def part_k1d(workers):
    """ADDED (kept store, stop): K1d closed or not: the shrunk history of measured-kept-store 6.1 step by step without
    and with the stop, and every history of the first run's class of the kept key lost (keeps-hand, exhaustive-4,
    search-2), drawn again with the keep as first measured and replayed with the stop, the drawn history and the history
    shrunk alike, each held to the properties of crdt_model.run, `aside-counts` and `safety` among them."""
    setup()
    t0 = time.time()
    print('== measured-kept-store 6.1, the kept key lost, shrunk: %s' % ' ; '.join(fmt(op) for op in K1D_SHRUNK))
    for stops in (False, True):
        M.KEEP_STOPS = stops
        W = M.World(2, FLAGS.but())
        print('   %s:' % ('with the stop' if stops else 'the keep as first measured, no stop'))
        for op in K1D_SHRUNK:
            ok = W.step(op)
            print('      %-36s %-14s %s; ideal aside %s' % (fmt(op), 'applies' if ok else 'does not apply', ' | '.join(
                'copy %d %s' % (i, state(W.fold(W.reps[i]))) for i in range(2)),
                ' | '.join('+'.join(sorted(W.ideal(i)['aside'])) or '-' for i in range(2))))
        fails = [f for f in M.run(K1D_SHRUNK, 2, FLAGS.but()) if M.ends(f[0])]
        print('      ending properties failed: %s' % (', '.join('%s (%s)' % (f[0], f[2]) for f in fails) or 'none'))
    M.KEEP_STOPS = bool(os.environ.get('KEEP_STOPS'))
    print('== every history of the first run in the class of the kept key lost, drawn again with the keep as first measured')
    print('   (KEEP_STOPS off), then replayed with the stop, the drawn history and the history shrunk alike')
    per, count, seed = 500, 200000, 93
    jobs = [(seed * 100003 + c, min(per, count - c * per), c * per) for c in range((count + per - 1) // per)]
    with multiprocessing.Pool(workers) as pool:
        hand = [x for r in pool.map(k1d_keeps_worker, jobs) for x in r]
        exh = [x for r in pool.map(k1d_exhaustive_worker, exhaustive_steps('faults')) for x in r]
        sjobs = []
        for k, (name, cfg) in enumerate(M.CONFIGS):
            for c in range(0, 20000, 1000):
                sjobs.append((name, cfg, 2, 20000, 100 + k + 20, c, min(1000, 20000 - c), 'design'))
        search = [x for r in pool.map(k1d_search_worker, sjobs) for x in r]
        cases = []      # (source, label, nrep, mode, ops, no_keep)
        for h, ops, small, p, subj in hand:
            cases.append(('keeps-hand', '#%d %s about %s, drawn' % (h, p, subj), 2, '', ops, True))
            cases.append(('keeps-hand', '#%d %s about %s, shrunk' % (h, p, subj), 2, '', small, True))
        for seq, p in exh:
            cases.append(('exhaustive-4', '%s: %s' % (p, ' ; '.join(fmt(op) for op in seq)), 2,
                          getattr(FLAGS, 'mode', ''), seq, False))
        for name, h, ops, small, p in search:
            mode = 'clean' if dict(M.CONFIGS)[name] in ('', 'synconly') else ''
            cases.append(('search-2', '%s #%d %s, drawn' % (name.split(' ')[0], h, p), 2, mode, ops, False))
            cases.append(('search-2', '%s #%d %s, shrunk' % (name.split(' ')[0], h, p), 2, mode, small, False))
        res = pool.map(k1d_replay_worker, [(c[2], c[3], c[4], c[5]) for c in cases])
    print('   found with no stop: keeps-hand %d (%d histories), exhaustive-4 %d sequences, search-2 %d; the first run counted'
          ' 58, 10 and 1' % (len(hand), len(set(x[0] for x in hand)), len(exh), len(search)))
    tally, by_run = {}, {}
    for (src, label, nrep, mode, ops, no_keep), (classes, ends_at, alone) in zip(cases, res):
        what = '; '.join('%s: %s' % (p, k) for p, k, _ in classes) or 'no property ending it fails'
        tally[(src, what)] = tally.get((src, what), 0) + 1
        k_ = (src, ', '.join(alone) or 'none')
        by_run[k_] = by_run.get(k_, 0) + 1
        print('   %s %s' % (src, label))
        if src != 'exhaustive-4':
            print('      %s' % ' ; '.join(fmt(op) for op in ops))
        print('      with the stop: %s; at the end %s' % (what, ends_at))
        for p, k, small in classes:
            print('      %s shrunk with the stop: %s' % (p, ' ; '.join(fmt(op) for op in small)))
    print('== with the stop, by source and the properties of crdt_model.run ending it (safety, aside-counts, one-loss, '
          'keep-settles and the rest), the same history with every keep left out aside:')
    for (src, what), n in sorted(by_run.items()):
        print('   %s: %s: %d' % (src, what, n))
    print('== with the stop, by source and outcome, the same history with every keep left out among them:')
    for (src, what), n in sorted(tally.items()):
        print('   %s: %s: %d' % (src, what, n))
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ what the stop costs
def file_read(W, i, enc, nodes, only=None):
    """ADDED (kept store, stop): copy i as store.py's Encoder writes it, read by read.py, as bridge_chunk reads it."""
    import read as RD
    rep = W.view(i)
    entries, sizes = {}, {}
    for eid, ok in sorted((eid, ok) for u, (eid, mt, ok) in rep.entries.items() if u == eid):
        u, title, s, prot = enc.entry(eid)
        entries[u] = {'strings': s, 'history': [], 'place': 'S', 'parent': nodes['root']}
        sizes[eid] = sum(len(k) + len(x) for k, x in s.items())
    d = {'root': nodes['root'], 'groups': {nodes['N']: {'parent': nodes['root']}},
         'dels': {enc.u(x): 0 for x in rep.dels}, 'entries': entries}
    return RD.read(d, history=True, only=only), sizes


def part_cost():
    """ADDED (kept store, stop): what a keep's stops cost, in the model over files store.py's Encoder writes and read.py
    reads: N first authorities made apart and synchronized into copy 0, split; the keep of K without and with the stop:
    the entries it writes, their characters, the summary entry under K and the room read.py reads under it; then the
    kept key lost by hand; then the other key kept later from the Store page (answer 1), and what it writes and leaves."""
    import read as RD
    import store as S
    setup()
    RD.ANSWERS, RD.JUDGE, S.HEX = True, 'lost', True
    RD.STARTS = RD.ROOM = RD.SEAL = True
    if 'kept' not in S.KINDS:
        S.KINDS = S.KINDS + S.STARTED
    nodes = {'root': 'aa' * 16, 'N': 'bb' * 16}
    print('== what a keep\'s stops cost: N first authorities made apart (copies 1 to N-1 each lose a0 and Create) and')
    print('   synchronized into copy 0, so that N keys stand; copy 0 keeps K; each file written by store.py\'s Encoder and')
    print('   read by read.py. Per keep: entries written (keep records, stops), their characters (names and values of')
    print('   every string), the summary entry under K (items, characters), read.py\'s room under K (names, content,')
    print('   items); then a0 deleted by hand at copy 0, and, apart, the second key kept later (answer 1)')
    for n in (2, 3, 4, 8, 16, 32):
        base = M.World(n, FLAGS.but())
        base.maxclients = 6
        for c in range(1, n):
            base.step(('del', c, ('auth', 'a0'), 0))
            base.step(('create', c))
        for c in range(1, n):
            base.step(('merge', 'kp_sync', 0, c))
        print('## %d keys: copy 0 %s' % (n, state(base.fold(base.reps[0]))))
        for stops in (False, True):
            M.KEEP_STOPS = stops
            W = base.clone()
            W.maxclients = 6
            before = set(W.EL)
            ok = W.step(('keepstore', 0, 'K'))
            W.step(('save', 0))
            new = [e for x, e in W.EL.items() if x not in before]
            enc = S.Encoder(W, nodes)
            r, sizes = file_read(W, 0, enc, nodes)
            recs = [e for e in new if e.kind == 'kept' and e.key == 'K']
            stp = [e for e in new if e.kind == 'kept' and e.key != 'K']
            head = [e for e in new if e.kind == 'head']
            room = r['keys'].get('room') or {}
            print('   %-8s keep %s: %s; keep records %d (%d characters), stops %d (%d characters); the summary entry under'
                  ' K: %d kept items, %d characters; read.py: %s, room under K %s' % (
                      'stop' if stops else 'no stop', 'applies' if ok else 'refused', state(W.fold(W.reps[0])),
                      len(recs), sum(sizes.get(e.id, 0) for e in recs), len(stp), sum(sizes.get(e.id, 0) for e in stp),
                      len(head[0].data.get('kept', ())) if head else 0, sum(sizes.get(e.id, 0) for e in head),
                      r['status'], ', '.join('%s %s' % (k, room[k]) for k in ('named', 'content', 'items') if k in room)
                      or '-'))
            L = W.clone()
            gone = L.step(('del', 0, ('auth', 'a0'), 1))
            rl, _ = file_read(L, 0, S.Encoder(L, nodes), nodes)
            print('            a0 deleted by hand (%s): model %s; read.py %s, standing %d' % (
                'applies' if gone else 'does not apply', state(L.fold(L.reps[0])), rl['status'],
                len(rl['keys']['standing'])))
            X = W.clone()
            before = set(X.EL)
            key2 = sorted(X.fold(X.reps[0])['found'] - {'K'}, key=lambda x: int(x[1:]))[0]
            alone = X.fold(X.reps[0], only=key2)
            ok2 = X.step(('keepstore', 0, key2))
            X.step(('save', 0))
            new2 = [e for x, e in X.EL.items() if x not in before]
            r2, sizes2 = file_read(X, 0, S.Encoder(X, nodes), nodes)
            head2 = [e for e in new2 if e.kind == 'head']
            room2 = r2['keys'].get('room') or {}
            print('            %s kept later: under it alone before %s; %s; %s; written: keep records %d, stops %d, the'
                  ' summary entry under it %d kept items; read.py %s, room %s' % (
                      key2, alone['status'], 'applies' if ok2 else 'refused', state(X.fold(X.reps[0])),
                      sum(1 for e in new2 if e.kind == 'kept' and e.key == key2),
                      sum(1 for e in new2 if e.kind == 'kept' and e.key != key2),
                      len(head2[0].data.get('kept', ())) if head2 else 0, r2['status'],
                      ', '.join('%s %s' % (k, room2[k]) for k in ('named', 'content', 'items') if k in room2) or '-'))
    M.KEEP_STOPS = bool(os.environ.get('KEEP_STOPS'))


def main():
    sys.stdout.reconfigure(newline='\n')
    setup()
    part = sys.argv[1]
    if part == 'k1d':      # ADDED (kept store, stop)
        part_k1d(int(sys.argv[2]) if len(sys.argv) > 2 else 1)
        return
    if part == 'cost':     # ADDED (kept store, stop)
        part_cost()
        return
    if part == 'hand':
        part_hand()
    elif part == 'laws':
        part_laws(int(sys.argv[2]), int(sys.argv[3]))
    elif part in ('search', 'search-noauth'):
        part_search(int(sys.argv[2]), int(sys.argv[3]) if len(sys.argv) > 3 else 20000,
                    int(sys.argv[4]) if len(sys.argv) > 4 else 1, part == 'search-noauth')
    elif part == 'keeps':
        part_keeps(sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6]),
                   int(sys.argv[7]) if len(sys.argv) > 7 else 1)
    elif part == 'exhaustive':
        part_exhaustive(int(sys.argv[2]), sys.argv[3], int(sys.argv[4]) if len(sys.argv) > 4 else 1)
    elif part == 'bridge':
        part_bridge(sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]) if len(sys.argv) > 5 else 1)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
