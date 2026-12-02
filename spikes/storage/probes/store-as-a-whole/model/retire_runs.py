"""ADDED (retirement under its own key): where the rule of STORE.md 614 that a retirement under another store key
retires nothing reaches, measured in the model before and after the correction of crdt_model.fold.

Run:  uv run --no-project python -I -X utf8 retire_runs.py reach SETUP NREP COUNT SEED WORKERS

SETUP is the configuration the histories are played in: `starts` (restart_runs.setup, the store started again of
-Starts and the parts that build on it), `compaction` (compact_runs.setup, the store of -Compaction, -Drop, -Auto,
-Carry and the parts that build on it), `keeps` (keep_runs.setup, -Keeps) or `keeps-stop` (the same with
crdt_model.KEEP_STOPS, -KeepStops). The histories are the design's search's (crdt_model.CONFIGS, its twelve
configurations, `alphabet` and its mix of acts, merges and faults, three to nine steps), with `keepstore` in the
alphabet under the two configurations of the keeps and a file from outside (`foreign`) among the faults where the
configuration plants entries. Each history is played once; after every step every copy is read twice, with the
correction (crdt_model.RETIRE_POOLED False) and as first measured (True), and so is its own ideal; and the whole
history is held to crdt_model.run under both, failure for failure.

Printed for each configuration: the readings compared, those in which a retirement under one key named an
authority found under another, and of those, how many differ in each member the reading answers: what a property
of crdt_model.run reads (status, served, adm, words, renew, names, held, and the ideal's valid) apart from what only
a split copy's printed reading shows (auths, valid); and the histories whose failures differ.
"""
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

FIELDS = ('status', 'served', 'adm', 'words', 'renew', 'names', 'held', 'auths', 'valid')


def setup(which):
    if which == 'starts':
        import restart_runs as RR
        RR.setup()
    elif which == 'compaction':
        import compact_runs as CR
        CR.setup()
    elif which in ('keeps', 'keeps-stop'):
        import keep_runs as KR
        KR.setup()
        M.KEEP_STOPS = which == 'keeps-stop'
    else:
        raise SystemExit('unknown setup ' + which)


def crossed(W, v):
    """Whether the reading holds a retirement under one key naming an authority found under another."""
    if len(v['held']) < 2:
        return False
    auth_key = {}
    for e in v['ents'].values():
        if e.kind == 'auth':
            auth_key.setdefault(e.obj, set()).add(e.key)
    for e in v['ents'].values():
        if e.kind == 'ref' and e.data[0] == 'retired' and any(k != e.key for k in auth_key.get(e.data[1], ())):
            return True
    for h in v['heads']:
        for t in h.data['ref']:
            if t[0] == 'retired' and any(k != h.key for k in auth_key.get(t[1], ())):
                return True
    return False


def both(fn):
    """fn() read with the correction and as first measured."""
    M.RETIRE_POOLED = False
    a = fn()
    M.RETIRE_POOLED = True
    b = fn()
    M.RETIRE_POOLED = False
    return a, b


def norm(v, f):
    x = v[f]
    if f == 'auths':
        return sorted(x)
    if f in ('held', 'names'):
        return sorted(x)
    return x


def chunk(args):
    which, name, cfg, nrep, seed, n = args
    setup(which)
    flags = AR.FLAGS.but()
    flags.mode = 'clean' if cfg in ('', 'synconly') else ''
    acts, merges, faults = M.alphabet(nrep, cfg, flags)
    if M.KEEPS and 'foreign' in cfg:
        faults = faults + [('foreign', r, f) for r in range(nrep) for f in ('plain', 'auth')]
    rng = random.Random(seed)
    tally = dict(readings=0, crossed=0, ideals=0, ideal_crossed=0, histories=0, runs_differ=0)
    for f in FIELDS:
        tally['copy ' + f] = 0
        tally['split ' + f] = 0
        tally['ideal ' + f] = 0
    example = None
    for h in range(n):
        ops = []
        for _ in range(rng.randint(3, 9)):
            x = rng.random()
            pool = acts if x < 0.45 else merges if x < 0.75 or not faults else faults
            ops.append(rng.choice(pool))
        tally['histories'] += 1
        W = M.World(nrep, flags)
        for op in ops:
            W.step(op)
            for i in range(nrep):
                a, b = both(lambda: W.fold(W.reps[i]))
                tally['readings'] += 1
                cr = crossed(W, a)
                tally['crossed'] += cr
                for f in FIELDS:
                    if norm(a, f) != norm(b, f):
                        tally[('split ' if a['status'] == 'split' else 'copy ') + f] += 1
                        if example is None:
                            example = (name, ops, i, f, norm(a, f), norm(b, f))
                ia, ib = both(lambda: W.ideal(i))
                tally['ideals'] += 1
                tally['ideal_crossed'] += crossed(W, ia)
                for f in FIELDS:
                    if norm(ia, f) != norm(ib, f):
                        tally['ideal ' + f] += 1
        ra, rb = both(lambda: M.run(ops, nrep, flags))
        tally['runs_differ'] += ra != rb
    return name, tally, example


def part_reach(which, nrep, count, seed, workers):
    print('== where a retirement under its own key reaches: the design\'s search, its twelve configurations over %d'
          ' files, %d histories each, seed %d, in the configuration %s; every copy and its own ideal read with the'
          ' correction and as first measured after every step, and each history held to crdt_model.run under both'
          % (nrep, count, seed, which))
    t0 = time.time()
    per = 500
    jobs = []
    for k, (name, cfg) in enumerate(M.CONFIGS):
        for c in range(0, count, per):
            jobs.append((which, name, cfg, nrep, seed + 1000 * k + c, min(per, count - c)))
    with multiprocessing.Pool(workers) as pool:
        res = pool.map(chunk, jobs)
    total = {}
    first = None
    for k, (name, cfg) in enumerate(M.CONFIGS):
        t = {}
        for nm, tally, ex in res:
            if nm != name:
                continue
            for x, y in tally.items():
                t[x] = t.get(x, 0) + y
            if first is None and ex is not None:
                first = ex
        for x, y in t.items():
            total[x] = total.get(x, 0) + y
        print('%-66s readings %d, a retirement naming an authority under another key %d; differing: %s; ideals %d, '
              'crossed %d, differing: %s; histories %d, failures differing %d' % (
                  name, t['readings'], t['crossed'],
                  ', '.join('%s %d' % (f, t[f]) for f in sorted(t) if f.split(' ')[0] in ('copy', 'split') and t[f])
                  or 'none', t['ideals'], t['ideal_crossed'],
                  ', '.join('%s %d' % (f, t[f]) for f in sorted(t) if f.startswith('ideal ') and t[f]) or 'none',
                  t['histories'], t['runs_differ']))
    read_by_run = [f for f in total if total[f] and (f.startswith('copy ') or f.startswith('ideal ')
                                                     or (f.startswith('split ') and f.split(' ')[1]
                                                         not in ('auths', 'valid')))]
    print('in all: readings %d, crossed %d; a member a property reads differing: %s; a split copy\'s auths or valid'
          ' differing: %d; histories %d, failures differing %d' % (
              total['readings'], total['crossed'], ', '.join('%s %d' % (f, total[f]) for f in sorted(read_by_run))
              or 'none', total['split auths'] + total['split valid'], total['histories'], total['runs_differ']))
    if first is not None:
        print('the first reading that differs: %s, file %d, %s: %s, as first measured %s; history: %s' % (
            first[0].split(' ')[0], first[2], first[3], first[4], first[5], ' ; '.join(' '.join(map(str, o))
                                                                                       for o in first[1])))
    print('== %.0f s' % (time.time() - t0))


def main():
    sys.stdout.reconfigure(newline='\n')
    what = sys.argv[1]
    if what == 'reach':
        part_reach(sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6]))
    else:
        raise SystemExit('unknown part ' + what)


if __name__ == '__main__':
    main()
