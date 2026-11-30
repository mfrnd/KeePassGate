"""ADDED (pruned deletions): the ledger taking over the deletion records it answers, in the model, played before
anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 prune_runs.py PART [ARGS], its output into out\\prune

The store is the model as the fifth pull request builds it: the ledger of replaced entries (crdt_model.LEDGER), the
statements of certificates taken away carried in it with the record staying (CHAIN, CARRY, CARRY_RECORD `stays`),
Seal again (SEAL), the reading of lost versions (JUDGE `lost`), rules per profile in the form by what arrived (ROWS
`off`, DEP `seen`) with the profile tags of STORE.md 609 (TAG_OF), the versions' lists trimmed (TRIM) and Seal again
over a lost ledger writing the refusals (TRIM_SEAL `refuse`). Then the deletion records a ledger in force answers
removed at every compaction (crdt_model.PRUNE). Every history is played in three worlds over the same acts:

  prune     PRUNE on: at every compaction, once its write stands, every deletion record of a summary entry or a
            version that a ledger in force names is removed;
  trim      PRUNE off, the store as the fifth pull request builds it;
  plain     the store with no compaction: every press left out, a press beside acts written as its acts, no
            compaction at the plugin's own write.

Parts:
  hand [N]                    P1 to P7 over two copies (N rounds of edits and renewals, 40 unless given), each step of
                              each world side by side, then every merge both ways by Synchronize, Overwrite if newer,
                              KeePassXC and Create new IDs and a pairing
  search CONFIG NREP COUNT SEED LINE [WORKERS]
                              random histories of trim_runs.py's alphabets (two, three, zero, hand, long, handw) over
                              NREP copies, the compaction at the plugin's own write at LINE names (0: off), held after
                              every step as `check` names
  bridge CONFIG NREP COUNT SEED LINE [WORKERS]
                              the files of random histories in the prune world read by read.py and held to the model's
                              fold
  all OUT [WORKERS] [PARTS]   every part of PARTS, each into OUT\\<part>.txt

What a step is held to, in every copy (`check`): the prune world beside the plain world, by what each serves
(`wider-than-no-compaction` where the widening is the pruning's own, the trim world not serving the same beyond the
plain world; `info:wider-than-no-compaction-as-unpruned` otherwise); beside its own ideal at every step
(`beyond-own-ideal` where the trim world is not beyond its own ideal the same way, `info:beyond-own-ideal-as-unpruned`
otherwise); beside the trim world (`info:wider-than-unpruned`, `info:narrower-than-unpruned`); beside the exact reading
of its own file (`wider-than-exact`); a copy that serves while it holds a deletion record of a summary entry or of a
ledger that nothing answers (`ledger-unanswered-and-served`); and at every press of Compact store that applied, the
copy's reading before and after it (`compact-changed-an-answer`). A history is counted by whether it deletes or edits a
ledger by hand and whether it seals over it, every seal over a lost ledger with its cost in both worlds. Every random
choice is drawn from a random.Random with a seed given on the command line.
"""
import contextlib
import multiprocessing
import os
import random
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'probe'))
import crdt_model as M  # noqa: E402
import lost_runs as LR  # noqa: E402
import trim_runs as TR  # noqa: E402

RD = LR.RD
P, Q, Z = LR.P, LR.Q, LR.Z
al, op_text, gives, ml = LR.al, LR.op_text, LR.gives, LR.ml
FLAGS = TR.FLAGS
WORLDS = ('prune', 'trim', 'plain')
rp = TR.rp
INTO_1, INTO_0 = TR.INTO_1, TR.INTO_0


def setup(profs=('pf', P, Q), levels=2, line=0):
    """The model as the fifth pull request builds it, the refusing seal among it; the pruning off until a world turns
    it on."""
    TR.setup(profs, levels, line, 'refuse')
    M.PRUNE = RD.PRUNE = False


# The form the prune world plays: `prune`, the pruning (and with it the product's rule of writing no deletion record for
# a name a ledger holds); `held`, a control, that rule alone and nothing removed (crdt_model.HELD_NO_RECORD), so that
# what the model's trim world writes beyond the product is told apart from the pruning
FORM = ['prune']


@contextlib.contextmanager
def world(name):
    """The switches of a world for the time of a step: TRIM in the prune and the trim worlds, PRUNE in the prune
    world (HELD_NO_RECORD alone in the form `held`), the compaction at the plugin's own write off in the plain
    world."""
    saved = (M.TRIM, M.AUTO, M.PRUNE, M.HELD_NO_RECORD, RD.TRIM, RD.PRUNE)
    M.TRIM = RD.TRIM = name != 'plain'
    M.PRUNE = name == 'prune' and FORM[0] == 'prune'
    M.HELD_NO_RECORD = name == 'prune'
    RD.PRUNE = name == 'prune'
    if name == 'plain':
        M.AUTO = False
    try:
        yield
    finally:
        M.TRIM, M.AUTO, M.PRUNE, M.HELD_NO_RECORD, RD.TRIM, RD.PRUNE = saved


def step(name, W, op):
    with world(name):
        if name == 'plain':
            return any([W.step(x) for x in M.plain_ops(op)])
        return W.step(op)


def fold(name, W, i, exact=False):
    with world(name):
        return W.fold(W.reps[i], exact=exact)


def ideal(name, W, i):
    with world(name):
        return W.ideal(i)


serves, wider = TR.serves, TR.wider


def ledger_hand(ops):
    return any(op[0] in ('del', 'edit') and op[2] == ('led',) for op in ops)


def named_present(W, i, v):
    """The entries present in copy i that a ledger in force names."""
    names = v.get('replaced', frozenset())
    return len([u for u, (eid, mt, ok) in W.reps[i].entries.items() if u == eid and u in names])


def view(name, W, i):
    v = fold(name, W, i)
    rules = ' '.join('%s:%s' % (al(p), ml(gives(v, 'N', p))) for p in M.PROFS) + ' | root ' + \
        ' '.join('%s:%s' % (al(p), ml(gives(v, 'root', p))) for p in M.PROFS)
    led = ''
    if v.get('ledgers') is not None:
        led = '; ledgers %d naming %d' % (len(v['ledgers']), len(v['replaced']))
    with world(name):
        answered = len(W.prunable(W.reps[i], v))
    return '%s; N %s; refusing %s; deletion records %d, answered by a ledger %d; named and present %d%s' % (
        v['status'] if v['status'] != 'ok' else 'served', rules, LR.objs(LR.refusing(v)), len(W.reps[i].dels),
        answered, named_present(W, i, v), led)


class Play:
    """A history in the three worlds, held after every step."""

    def __init__(self, nrep, ops=()):
        self.nrep = nrep
        self.W = dict((name, M.World(nrep, FLAGS)) for name in WORLDS)
        self.k = 0
        self.flags = []
        self.applied = []
        self.seals = []         # each seal over a lost ledger, in the prune and the trim worlds
        self.losses = []        # each copy's ledger first told lost, the objects refusing then in both worlds
        self.told = dict((w, set()) for w in ('prune', 'trim'))
        self.pruned = 0
        for op in ops:
            self.step(op)

    def step(self, op):
        k = self.k
        self.k += 1
        Pw = self.W['prune']
        compacting = None
        sealing = {}
        if op[0] == 'compact' and op[1] < self.nrep:
            compacting = fold('prune', Pw, op[1])
        if op[0] in ('reseal', 'reseal+') and op[1] < self.nrep:
            for w in ('prune', 'trim'):
                v = fold(w, self.W[w], op[1])
                if v.get('ledger_lost'):
                    sealing[w] = v
        stats0 = Pw.stats.get('pruned-deletion-records', 0)
        applied = {}
        for name in WORLDS:
            applied[name] = step(name, self.W[name], op)
        self.applied.append(applied)
        took = Pw.stats.get('pruned-deletion-records', 0) - stats0
        if took:
            self.pruned += took
            self.flags.append((k, 'info:pruned', 'copy %d: %d deletion records' % (op[1], took)))
        if compacting is not None and applied['prune']:
            A = fold('prune', Pw, op[1])
            if (M.summary(A), A['regval'], A['lost']) != (M.summary(compacting), compacting['regval'],
                                                           compacting['lost']):
                self.flags.append((k, 'compact-changed-an-answer', 'copy %d' % op[1]))
        if sealing:
            self.sealed(k, op, sealing, applied)
        for i in range(self.nrep):
            self.check(k, i)
        return applied['prune']

    def sealed(self, k, op, sealing, applied):
        """A seal over a lost ledger in either world: the objects that refused before it and grant nothing after it,
        in each world."""
        i = op[1]
        rec = dict(copy=i)
        for w in ('prune', 'trim'):
            if w in sealing and applied[w]:
                A = fold(w, self.W[w], i)
                nothing = [o for o in sealing[w]['lost'] if M.grants_nothing(o, A['regval'].get(o))]
                rec[w] = (len(sealing[w]['lost']), len(nothing))
            else:
                rec[w] = None
        self.seals.append(rec)
        self.flags.append((k, 'info:seal-over-a-lost-ledger', 'copy %d: refusing before the seal and granting nothing'
                           ' after it, pruned %s, unpruned %s' % (
                               i, '%d and %d' % rec['prune'] if rec['prune'] else 'no seal over a lost ledger',
                               '%d and %d' % rec['trim'] if rec['trim'] else 'no seal over a lost ledger')))

    def check(self, k, i):
        A, T, N = (fold(name, self.W[name], i) for name in WORLDS)
        for w, v in (('prune', A), ('trim', T)):
            if v.get('ledger_lost') and i not in self.told[w]:
                self.told[w].add(i)
                self.losses.append((k, i, w, len(v['lost'])))
            elif not v.get('ledger_lost'):
                self.told[w].discard(i)
        sa, st, sn = serves(A), serves(T), serves(N)
        with world('prune'):
            beyond = M.narrower(A, self.W['prune'].ideal(i), LR.nodes_of())
        w = wider(sa, sn)
        if w:
            own = sorted(set(w) - set(wider(st, sn)))
            if own and not (N['status'] == 'ok' and N['served']) and not beyond:
                # the store with no compaction stops and decides nothing: a copy that serves there within its own
                # ideal is counted, as measured-carry 8 counts it
                self.flags.append((k, 'info:served-where-no-compaction-stops', 'copy %d: %s, with no compaction %s'
                                   % (i, ', '.join(own), N['status'])))
            elif own:
                self.flags.append((k, 'wider-than-no-compaction', 'copy %d: %s; %s' % (
                    i, ', '.join(own), 'beyond its own ideal' if beyond else 'within its own ideal')))
            else:
                self.flags.append((k, 'info:wider-than-no-compaction-as-unpruned', 'copy %d: %s' % (i, ', '.join(w))))
        if beyond:
            with world('trim'):
                tb = M.narrower(T, self.W['trim'].ideal(i), LR.nodes_of())
            if tb:
                self.flags.append((k, 'info:beyond-own-ideal-as-unpruned', 'copy %d: %s; unpruned %s' % (i, beyond, tb)))
            else:
                self.flags.append((k, 'beyond-own-ideal', 'copy %d: %s' % (i, beyond)))
        x = wider(sa, st)
        if x:
            self.flags.append((k, 'info:wider-than-unpruned', 'copy %d: %s' % (i, ', '.join(x))))
        for prop, a, b in (('info:narrower-than-no-compaction', sn, sa), ('info:narrower-than-unpruned', st, sa)):
            x = wider(a, b)
            if x:
                self.flags.append((k, prop, 'copy %d: %s' % (i, ', '.join(x))))
        if (A['status'] == 'ok') != (T['status'] == 'ok'):
            self.flags.append((k, 'info:served-where-unpruned-stops' if A['status'] == 'ok'
                               else 'info:stopped-where-unpruned-serves', 'copy %d' % i))
        X = fold('prune', self.W['prune'], i, exact=True)
        x = LR.wider(A, X)
        if x:
            self.flags.append((k, 'wider-than-exact', 'copy %d: %s' % (i, ', '.join('%s %s' % (n, al(p)) for n, p in x))))
        if A['status'] == 'ok':
            with world('prune'):
                u = M.unanswered(self.W['prune'], self.W['prune'].reps[i], A)
            if u:
                self.flags.append((k, 'ledger-unanswered-and-served', 'copy %d: %s' % (i, u)))

    def props(self):
        return set(p for (k, p, d) in self.flags)

    def dels(self, name):
        return sum(len(r.dels) for r in self.W[name].reps)


# ------------------------------------------------------------------ hand
MERGES_HAND = TR.MERGES_HAND


def rounds(n, i=0, prefix=()):
    """n rounds at copy i of the root's row of p widened and narrowed again, each renewing p's version at N by the
    write above, and q's row at N narrowed and widened again."""
    ops = list(prefix)
    for k in range(n // 2):
        ops += [('row', i, 'root', P, 'rw'), ('row', i, 'N', Q, 'r'), ('row', i, 'root', P, 'r'),
                ('row', i, 'N', Q, 'rw')]
    return ops


START = [('row', 0, 'N', P, 'r'), ('row', 0, 'N', P, 'off'), ('row', 0, 'N', Q, 'rw'), INTO_1]


def p1_ops(n):
    """P1 before the merges: L1's start; n rounds at copy 0; Synchronize into copy 1, which then holds the versions
    the second half replaces; n rounds more at copy 0; Compact store, which prunes; one more edit and one more write
    above."""
    return START + rounds(n) + [INTO_1] + rounds(n) + [('compact', 0), ('row', 0, 'N', Q, 'r'),
                                                       ('row', 0, 'root', P, 'rw')]


def hand_sequences(n):
    """(label, what, acts). Every sequence is followed by every merge both ways and a pairing, each into a clone."""
    p1 = p1_ops(n)
    seqs = [('P1', 'a compaction pruning the deletion records of %d rounds of edits and renewals; copy 1, a copy from '
             'before the second half, holds the replaced versions and summary entries of the first' % n, p1)]
    lose = [('del', 0, ('led',), 1), ('sealsee', 0), ('reseal', 0)]
    seqs.append(('P2', 'P1, then the ledger deleted for good at copy 0 with a deletion record, the seal\'s dialog, '
                 'Seal again (the refusing seal)', p1 + lose))
    seqs.append(('P2e', 'P1, then the ledger edited past the history limit at copy 0 (damage), Seal again',
                 p1 + [('edit', 0, ('led',)), ('reseal', 0)]))
    seqs.append(('P2m', 'P1, then copy 1 synchronized into copy 0 first, bringing the replaced entries back with no '
                 'deletion record where the deletion records were pruned; then the ledger deleted for good with a '
                 'deletion record, Seal again', p1 + [INTO_0] + lose))
    seqs.append(('P3', 'P1, then the ledger deleted at copy 0 with no deletion record, as a script deletes (L2s\'s '
                 'shape), Seal again', p1 + [('del', 0, ('led',), 0), ('reseal', 0)]))
    seqs.append(('P3m', 'P1, then copy 1 synchronized into copy 0, then the ledger deleted with no deletion record, '
                 'Seal again', p1 + [INTO_0, ('del', 0, ('led',), 0), ('reseal', 0)]))
    seqs.append(('P4', 'P2 with a narrowing lost by hand beside it (L2d\'s shape): p\'s row at N emptied, that version, '
                 'the summary entry restating it and the ledger each deleted for good with a deletion record, the '
                 'seal\'s dialog, Seal again', p1 + [
                     ('row', 0, 'N', P, ''), ('del', 0, ('ver', rp('N', P), 'new'), 1), ('del', 0, ('head', 'new'), 1),
                     ('del', 0, ('led',), 1), ('sealsee', 0), ('reseal', 0)]))
    p5 = START + rounds(n) + [INTO_1] + rounds(n, 0) + [('row', 1, 'N', Q, 'r'), ('row', 1, 'root', P, 'rw'),
                                                         ('row', 1, 'N', Q, 'rw'), ('row', 1, 'root', P, 'r')] + \
        [('compact', 0), ('compact', 1), ('row', 0, 'N', Q, 'r'), ('row', 1, 'N', P, 'rw')]
    seqs.append(('P5', 'two compactions apart: after a common start and a Synchronize, copy 0 edits %d rounds and copy '
                 '1 edits two rounds of its own, each compacts, pruning, and edits once more' % n, p5))
    seqs.append(('P5l', 'P5, then copy 1 synchronized into copy 0, so that both ledgers stand there, then a ledger '
                 'deleted for good there with a deletion record (the last by identifier) and Seal again', p5 + [
                     INTO_0, ('del', 0, ('led',), 1), ('sealsee', 0), ('reseal', 0)]))
    p6 = START + rounds(n) + [INTO_1] + rounds(n, 0) + rounds(4, 1) + [('compact', 0), ('row', 0, 'N', Q, 'r')]
    seqs.append(('P6', 'a copy that never saw the compaction: after a Synchronize, copy 0 edits %d rounds and '
                 'compacts, pruning; copy 1 writes two rounds of its own and never compacts' % n, p6))
    # the shrunk history of the searches that ends beyond its own ideal (search-handw-2), with its merge moved after
    # the seal so that every method plays it, and its control with the ledger kept
    p7 = [('row', 0, 'root', Q, 'off'), ('compact', 0), ('del', 0, ('ver', rp('root', Q), 'new'), 0)]
    seqs.append(('P7', 'the shrunk history beyond its own ideal: q\'s row at the root taken off, Compact store, which '
                 'prunes the deletion record of the version it replaced; that newest version deleted with no deletion '
                 'record, the ledger with a deletion record and the summary entry with none; Seal again; copy 1, which '
                 'holds the version replaced, merged in', p7 + [('del', 0, ('led',), 1), ('del', 0, ('head', 'new'), 0),
                                                                ('sealsee', 0), ('reseal', 0)]))
    seqs.append(('P7k', 'P7 with the ledger kept: the newest version and the summary entry deleted with no deletion '
                 'record, Seal again', p7 + [('del', 0, ('head', 'new'), 0), ('sealsee', 0), ('reseal', 0)]))
    return seqs


def merges_of(nrep=2):
    return TR.merges_of(nrep)


def clone_play(pl):
    X = Play.__new__(Play)
    X.nrep, X.k, X.flags, X.applied = pl.nrep, pl.k, [], list(pl.applied)
    X.seals, X.losses, X.told, X.pruned = [], [], dict((w, set(s)) for w, s in pl.told.items()), 0
    X.W = dict((w, pl.W[w].clone()) for w in WORLDS)
    return X


def print_flags(pl, indent='   '):
    flags = [f for f in pl.flags if not f[1].startswith('info:')]
    print('%sflagged: %s' % (indent, ', '.join('%s at %d (%s)' % (p, k, d) for k, p, d in flags) or 'none'))
    infos = {}
    for k, p, d in pl.flags:
        if p.startswith('info:') and p not in ('info:pruned', 'info:seal-over-a-lost-ledger'):
            infos.setdefault(p, (k, d))
    for p, (k, d) in sorted(infos.items()):
        print('%scounted: %s, first at %d (%s)' % (indent, p, k, d))


def part_hand(n=40):
    setup()
    print('== P1 to P7 in the model, two copies; profiles r (pf), p and q, p and q two names whose tags meet under the')
    print('   model\'s store key; each step in the three worlds: prune (the deletion records a ledger in force answers')
    print('   removed at every compaction), trim (the store as the fifth pull request builds it: the lists trimmed, the')
    print('   refusing seal) and plain (the store with no compaction). A copy: what N and the root give each profile by')
    print('   the rules, the objects that refuse, its deletion records and those a ledger in force answers, the entries')
    print('   present a ledger in force names, the ledgers in force')
    tally = {}
    for label, what, ops in hand_sequences(n):
        print()
        print('## %s: %s' % (label, what))
        pl = Play(2)
        big = len(ops) > 40
        for k, op in enumerate(ops):
            pl.step(op)
            show = not big or k < 3 or k >= len(ops) - 8
            if big and k == 3:
                print('   ... %d steps, each held as every step is, the views left out ...' % (len(ops) - 11))
            a = pl.applied[k]
            if show or not a['prune']:
                print('   %3d %s%s' % (k, op_text(op), '' if a['prune'] else ' (does not apply)'))
            if show:
                for i in range(2):
                    for name in WORLDS:
                        print('         copy %d %-6s %s' % (i, name, view(name, pl.W[name], i)))
        print_flags(pl)
        print('   deletion records pruned: %d; held at the end, pruned and unpruned: %d and %d' % (
            pl.pruned, pl.dels('prune'), pl.dels('trim')))
        for k, i, w, c in pl.losses:
            print('   the ledger told lost at %d in copy %d, %s: %d objects refusing' % (
                k, i, 'pruned' if w == 'prune' else 'unpruned', c))
        for rec in pl.seals:
            print('   the seal over a lost ledger in copy %d: objects refusing before it and granting nothing after it,'
                  ' pruned %s, unpruned %s' % (rec['copy'], '%d and %d' % rec['prune'] if rec['prune'] else '-',
                                               '%d and %d' % rec['trim'] if rec['trim'] else '-'))
        cells = 0
        for name, m in merges_of():
            X = clone_play(pl)
            X.step(m)
            d = m[2] if m[0] == 'merge' else m[1]
            after = dict((w, view(w, X.W[w], d)) for w in WORLDS)
            X.step(('pair', d))
            cells += 1
            fl = sorted(set(p for (k, p, dd) in X.flags if not p.startswith('info:')))
            nar = sorted(set(p for (k, p, dd) in X.flags if p in ('info:narrower-than-no-compaction',
                                                                  'info:narrower-than-unpruned')))
            wid = sorted(set(p for (k, p, dd) in X.flags if p == 'info:wider-than-unpruned'))
            key = (label, 'flagged' if fl else 'narrower' if nar else 'wider than unpruned' if wid else 'equal')
            tally[key] = tally.get(key, 0) + 1
            print('   %-18s into copy %d: %s%s' % (name, d, ', '.join(fl) or 'nothing flagged',
                                                  '; ' + ', '.join(nar + wid) if nar or wid else ''))
            for w in WORLDS:
                print('         merged %-6s %s' % (w, after[w]))
            for w in WORLDS:
                print('         paired %-6s %s' % (w, view(w, X.W[w], d)))
        print('   %d cells' % cells)
    print()
    print('== the cells, after the merge and a pairing in the copy merged into, by sequence')
    for (label, what), c in sorted(tally.items()):
        print('   %-4s %-20s %d' % (label, what, c))


# ------------------------------------------------------------------ the search
CONFIGS = TR.CONFIGS


def classify(ops, prop):
    """A failing history's class: played again with the pruning off in both worlds, where the prune world fails the
    same, a class of the store as the fifth pull request builds it; else the pruning's own, with or without a ledger
    by hand."""
    pl = Play(max(TR.nrep_of(ops), NREP[0]))
    for op in ops:
        pl.step(op)
    hand = ' with the ledger lost by hand' + (' and sealed over' if any(op[0] in ('reseal', 'reseal+') for op in ops)
                                              else '') if ledger_hand(ops) else ', no ledger by hand'
    if prop not in pl.props():
        return 'not reproduced'
    if prop in ('wider-than-exact', 'ledger-unanswered-and-served', 'compact-changed-an-answer'):
        T = TR.Play(max(TR.nrep_of(ops), NREP[0]))      # the same history with the pruning off: trim_runs's trim world
        for op in ops:
            T.step(op)
        if prop in T.props():
            return 'failing the same with the pruning off%s' % hand
    if prop == 'wider-than-no-compaction':
        # every act on rules that the prune world refused and the store with no compaction made, left out of every
        # world: where the history then holds, the widening is a write the stopped store refused (answer 4's stop)
        ks = [k for k, a in enumerate(pl.applied) if a['plain'] and not a['prune'] and ops[k][0] in TR.WRITES]
        if ks:
            rest = [op for k, op in enumerate(ops) if k not in ks]
            R = Play(max(TR.nrep_of(rest), NREP[0]))
            for op in rest:
                R.step(op)
            if prop not in R.props():
                return 'a write the stopped store refused and the store with no compaction made (%s), holding with ' \
                    'it left out%s' % (', '.join('%d %s' % (k, op_text(ops[k])) for k in ks), hand)
    return 'OTHER: the pruning\'s own%s' % hand


def cls_of(ops):
    if not ledger_hand(ops):
        return 'no ledger by hand'
    if any(op[0] in ('reseal', 'reseal+') for op in ops):
        return 'ledger by hand, sealed'
    return 'ledger by hand, not sealed'


CLASSES = ('no ledger by hand', 'ledger by hand, not sealed', 'ledger by hand, sealed')
NREP = [2]


def chunk(args):
    config, nrep, seed, count, line, form = args
    FORM[0] = form
    profs, levels, lo, hi = CONFIGS[config]
    setup(profs, levels, line)
    rng = random.Random(seed)
    acts, merges = TR.alphabet(config, nrep)
    heavy = TR.heavy_of(config, nrep)
    hist, shortest, every, steps = {}, {}, [], 0
    counts = {}

    def add(key, n=1):
        counts[key] = counts.get(key, 0) + n
    for _ in range(count):
        ops = TR.draw(rng, acts, merges, lo, hi, heavy)
        steps += len(ops)
        pl = Play(nrep)
        for op in ops:
            pl.step(op)
        props = pl.props()
        add('histories with a compaction', any(op[0] in ('compact', 'compact+') for op in ops)
            or pl.W['prune'].stats.get('auto-compacted', 0) > 0)
        add('histories that pruned', pl.pruned > 0)
        add('deletion records pruned', pl.pruned)
        add('deletion records held at the end, pruned', pl.dels('prune'))
        add('deletion records held at the end, unpruned', pl.dels('trim'))
        add('with the ledger by hand', ledger_hand(ops))
        for kk, i, w, c in pl.losses:
            add('ledgers told lost, %s' % ('pruned' if w == 'prune' else 'unpruned'))
            add('objects refusing as the ledger is told lost, %s' % ('pruned' if w == 'prune' else 'unpruned'), c)
        for rec in pl.seals:
            for w, word in (('prune', 'pruned'), ('trim', 'unpruned')):
                if rec[w]:
                    add('seals over a lost ledger, %s' % word)
                    add('objects refusing before them, %s' % word, rec[w][0])
                    add('objects granting nothing after them, %s' % word, rec[w][1])
        for p in props:
            key = (p, cls_of(ops))
            hist[key] = hist.get(key, 0) + 1
            if key not in shortest or len(ops) < len(shortest[key]):
                shortest[key] = ops
            if not p.startswith('info:'):
                every.append((p, ops))
    return hist, shortest, every, steps, counts


def shrink(ops, prop):
    def still(cand):
        pl = Play(max(TR.nrep_of(cand), NREP[0]))
        for op in cand:
            pl.step(op)
        return prop in pl.props()
    changed = True
    while changed:
        changed = False
        for k in range(len(ops)):
            cand = ops[:k] + ops[k + 1:]
            if cand and still(cand):
                ops, changed = cand, True
                break
    return ops


def detail_of(ops, prop):
    pl = Play(max(TR.nrep_of(ops), NREP[0]))
    for op in ops:
        pl.step(op)
    for k, p, d in pl.flags:
        if p == prop:
            return 'at step %d, %s' % (k, d)
    return 'not reproduced'


def part_search(config, nrep, count, seed, line, workers, form='prune'):
    t0 = time.time()
    FORM[0] = form
    per = 250
    jobs = [(config, nrep, seed * 100003 + c, min(per, count - c * per), line, form)
            for c in range((count + per - 1) // per)]
    hist, shown, every, steps, counts = {}, {}, [], 0, {}
    with multiprocessing.Pool(workers) as pool:
        for h, sh, ev, s, ct in pool.imap(chunk, jobs):
            for key, n in h.items():
                hist[key] = hist.get(key, 0) + n
            for key, ops in sh.items():
                if key not in shown or len(ops) < len(shown[key]):
                    shown[key] = ops
            every += ev
            steps += s
            for key, n in ct.items():
                counts[key] = counts.get(key, 0) + n
    profs, levels, lo, hi = CONFIGS[config]
    setup(profs, levels, line)
    NREP[0] = nrep
    acts, merges = TR.alphabet(config, nrep)
    print('== %s: %d histories over %d copies, %d to %d steps, seed %d; profiles %s; nodes %s; read and write;' % (
        config, count, nrep, lo, hi, seed, ', '.join(al(p) for p in profs), ', '.join(LR.nodes_of())))
    print('   the compaction at the plugin\'s own write %s; Seal again over a lost ledger writes the refusals; the'
          ' prune world removes at every compaction the deletion records a ledger in force answers' % (
              'at the line of %d names' % line if line else 'off'))
    print('   alphabet: %d acts (trim_runs.py\'s for this configuration) and %d merges (Synchronize, Overwrite if newer,'
          ' KeePassXC, every pair of copies), an act drawn with 0.6' % (len(acts), len(merges)))
    if form == 'held':
        print('   the control `held`: the prune world writes no deletion record for a name a ledger holds, as the product'
              ' writes, and removes nothing (crdt_model.HELD_NO_RECORD); `pruned` below is that world')
    if config == 'handw':
        print('   `hand`\'s alphabet and draw, each history with Compact store, the ledger deleted with a deletion record'
              ' (0.75) or edited (0.25) and Seal again placed in it at random, in that order, at a copy drawn')
    print('   steps drawn %d' % steps)
    for k in sorted(counts):
        print('   %-62s %d' % (k, counts[k]))
    print('   histories flagged, by property: with no ledger deleted or edited by hand; with a ledger by hand, not'
          ' sealed over; with a ledger by hand, sealed over:')
    props = sorted(set(p for (p, h) in hist))
    for p in props:
        print('      %-44s %7d %7d %7d' % ((p,) + tuple(hist.get((p, c), 0) for c in CLASSES)))
    if not props:
        print('      none')
    for (p, h), ops in sorted(shown.items()):
        if p in ('info:pruned', 'info:seal-over-a-lost-ledger'):
            continue
        small = shrink(ops, p)
        print('   shortest, %s, %s (%d steps, shrunk from %d): %s' % (
            p, h, len(small), len(ops), ' ; '.join(op_text(o) for o in small)))
        if not p.startswith('info:'):
            print('      %s' % detail_of(small, p))
    if every:
        print('   every history failing a property, shrunk and classed:')
        seen = set()
        for p, ops in every:
            small = tuple(shrink(ops, p))
            if (p, small) not in seen:
                seen.add((p, small))
                print('      %s (%d steps; %s): %s' % (p, len(small), classify(list(small), p),
                                                      ' ; '.join(op_text(o) for o in small)))
                print('         %s' % detail_of(list(small), p))
    else:
        print('   no history fails a property')
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the bridge
def bridge_of(W, enc, i, v):
    """trim_runs.py's comparison of read.py's reading of file i with the model's fold, and the deletion records a
    ledger in force answers, counted by both."""
    out = TR.bridge_of(W, enc, i, v)
    r = RD.read(TR.file_of(W, enc, i), history=True)
    led = r.get('ledger', {})
    mine = len(W.prunable(W.reps[i], v))
    if led.get('answered', 0) != mine:
        out.append('deletion records a ledger answers: model %d, file %d' % (mine, led.get('answered', 0)))
    if led.get('deletions', 0) != len(W.reps[i].dels):
        out.append('deletion records: model %d, file %d' % (len(W.reps[i].dels), led.get('deletions', 0)))
    return out


def bridge_chunk(args):
    config, nrep, seed, count, line = args
    profs, levels, lo, hi = CONFIGS[config]
    rng = random.Random(seed)
    setup(profs, levels, line)
    acts, merges = TR.alphabet(config, nrep)
    compared, differs, pruned = 0, [], 0
    for _ in range(count):
        ops = TR.draw(rng, acts, merges, lo, hi, TR.heavy_of(config, nrep))
        W = M.World(nrep, FLAGS)
        enc = LR.S.Encoder(W, LR.tree()[0])
        for op in ops:
            i = op[2] if op[0] == 'merge' else op[1]
            if not step('prune', W, op):
                continue
            with world('prune'):
                compared += 1
                d = bridge_of(W, enc, i, W.fold(W.reps[i]))
            if d:
                differs.append((ops, d))
        pruned += W.stats.get('pruned-deletion-records', 0)
    return compared, differs, pruned


def part_bridge(config, nrep, count, seed, line, workers):
    t0 = time.time()
    per = 100
    jobs = [(config, nrep, seed * 100003 + c, min(per, count - c * per), line) for c in range((count + per - 1) // per)]
    compared, differs, pruned = 0, [], 0
    with multiprocessing.Pool(workers) as pool:
        for c, d, p in pool.imap(bridge_chunk, jobs):
            compared += c
            differs += d
            pruned += p
    profs, levels, lo, hi = CONFIGS[config]
    setup(profs, levels, line)
    print('== %d histories of the search %s over %d copies, %d to %d steps, seed %d, the compaction at the plugin\'s'
          ' own write %s, in the prune world: after every step that applied, the file of the copy it changed written by'
          ' store.py\'s Encoder and read by read.py, held to the model\'s fold of it (what each node gives each profile,'
          ' the rows and switches lost, whether the store is whole, the ledgers\' names, the longest `after` of a'
          ' version in force, the deletion records and those a ledger in force answers)' % (
              count, config, nrep, lo, hi, seed, 'at the line of %d names' % line if line else 'off'))
    print('   steps compared %d; steps that differ %d; deletion records pruned %d' % (compared, len(differs), pruned))
    for ops, d in differs[:5]:
        print('      %s: %s' % (' ; '.join(op_text(o) for o in ops), '; '.join(d)))
    print('== %.0f s' % (time.time() - t0))


def main():
    part = sys.argv[1] if len(sys.argv) > 1 else 'hand'
    sys.stdout.reconfigure(newline='\n')
    if part == 'hand':
        part_hand(int(sys.argv[2]) if len(sys.argv) > 2 else 40)
    elif part == 'search':
        config, nrep, count, seed, line = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
        workers = int(sys.argv[7]) if len(sys.argv) > 7 else 1
        part_search(config, nrep, count, seed, line, workers, sys.argv[8] if len(sys.argv) > 8 else 'prune')
    elif part == 'bridge':
        config, nrep, count, seed, line = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
        part_bridge(config, nrep, count, seed, line, int(sys.argv[7]) if len(sys.argv) > 7 else 1)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
