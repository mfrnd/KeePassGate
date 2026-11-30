"""ADDED (trimmed lists): the versions' lists, the compaction's PLAN 2.4 and 4.4, in the model, played before
anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 trim_runs.py PART [ARGS], its output into out\\trim

The store is the model as the product on `master` builds it: the ledger of replaced entries (crdt_model.LEDGER),
the statements of certificates taken away carried in it with the record staying (CHAIN, CARRY, CARRY_RECORD
`stays`), Seal again (SEAL), the reading of lost versions (JUDGE `lost`), rules per profile in the form by what
arrived (ROWS `off`, DEP `seen`) with the profile tags of STORE.md 609 (TAG_OF); then the versions' lists
trimmed (crdt_model.TRIM). Every history is played in three worlds over the same acts:

  trim      TRIM on: every ledger names the versions replaced, every version written short;
  untrimmed TRIM off, the compactions as they are: the ledger names summary entries and statements alone;
  plain     the store with no compaction: every press left out, a press beside acts written as its acts, no
            compaction at the plugin's own write.

Parts:
  hand [N]                    L1 to L4 of PLAN 4.4 over two copies, N edits and renewals for L1 (400 unless given),
                              each step of each world side by side, the ledger's loss and the seal in L2 with its
                              control, L3 and L4 with two names whose tags meet
  search CONFIG NREP COUNT SEED LINE [WORKERS]
                              random histories of measured-lost-settled's alphabets (two, three, zero, hand, long)
                              over NREP copies with Compact store, the ledger deleted and edited by hand, Seal again
                              and the compaction at the plugin's own write at LINE names (0: off) in the alphabet,
                              held after every step as section `check` names
  all OUT [WORKERS] [PARTS]   every part of PARTS, each into OUT\\<part>.txt

What a step is held to, in every copy (`check`): the trim world beside the plain world, by what each serves
(`wider-than-no-compaction`, the security property, and `narrower-than-no-compaction`, counted); beside the
untrimmed world (`wider-than-untrimmed`, `narrower-than-untrimmed`); beside the exact reading of its own file
(`wider-than-exact`, as measured-lost-settled holds it); a copy that serves while it holds a deletion record of
a summary entry or of a ledger that nothing answers (`ledger-unanswered-and-served`); and at every press of
Compact store that applied, the copy's reading before and after it (`compact-changed-an-answer`). A history whose
trim world deletes or edits a ledger by hand is counted apart (the ledger's loss, the maintainer's answer 4, which
the trimmed lists widen to rules), with the seal over it (`info:trim-seal-took`). Every random choice is drawn
from a random.Random with a seed given on the command line.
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

P, Q, Z = LR.P, LR.Q, LR.Z
al, op_text, gives, ml = LR.al, LR.op_text, LR.gives, LR.ml
FLAGS = M.STORE.but(repair=False, pending=False)
WORLDS = ('trim', 'untrimmed', 'plain')


def setup(profs=('pf', P, Q), levels=2, line=0, seal='take'):
    """The model as the product builds it, with the rows of measured-lost-settled; the trimmed lists off until
    a world turns them on."""
    LR.setup(profs, levels)
    LR.use('lost')
    M.LEDGER, M.SEAL, M.SEAL_RESTATES, M.COMPACT_COMPOSE = True, True, 'hashes', 'write'
    M.CHAIN, M.DROP, M.CARRY, M.CARRY_RECORD = True, False, True, 'stays'
    M.AUTO, M.AUTO_LINE = bool(line), line or 3
    M.TRIM = False
    M.TRIM_SEAL = seal
    LR.RD.LEDGER = LR.RD.SEAL = LR.RD.CHAIN = True
    LR.RD.TRIM = False
    for kind in (LR.S.LEDGER_KIND, LR.S.WITHDRAWN):
        if kind not in LR.S.KINDS:
            LR.S.KINDS = LR.S.KINDS + (kind,)


@contextlib.contextmanager
def world(name):
    """The switches of a world for the time of a step: TRIM in the trim world, the compaction at the plugin's own
    write off in the plain world."""
    saved = (M.TRIM, M.AUTO, LR.RD.TRIM)
    M.TRIM = LR.RD.TRIM = name == 'trim'
    if name == 'plain':
        M.AUTO = False
    try:
        yield
    finally:
        M.TRIM, M.AUTO, LR.RD.TRIM = saved


def step(name, W, op):
    """A step of a world: in the plain world a press is left out and a press beside acts written as its acts."""
    with world(name):
        if name == 'plain':
            return any([W.step(x) for x in M.plain_ops(op)])
        return W.step(op)


def fold(name, W, i, exact=False):
    with world(name):
        return W.fold(W.reps[i], exact=exact)


def serves(v):
    """What a copy serves: for each node and profile the letters, nothing where the store does not serve."""
    ok = v['status'] == 'ok' and v['served']
    return dict(((n, p), frozenset(gives(v, n, p)) if ok else frozenset())
                for n in LR.nodes_of() for p in M.PROFS)


def wider(a, b):
    """(node, profile) where the served answer a gives a capability b does not."""
    out = []
    for (n, p), x in sorted(a.items()):
        c = M.caps(frozenset(p + '.' + w for w in x)) - M.caps(frozenset(p + '.' + w for w in b.get((n, p), ())))
        if c:
            out.append('%s %s %s' % (n, al(p), M.caps_text(c)))
    return out


def longest(v):
    """The most identifiers a version present or restated names in `after`."""
    return max([len(e.after) for V in v['vers'].values() for e in V.values()] + [0])


def view(v):
    """A copy as the hand parts print it: what N and the root give each profile by the rules, the objects that
    refuse, the longest `after`, the ledgers."""
    rules = ' '.join('%s:%s' % (al(p), ml(gives(v, n, p))) for n in LR.nodes_of() for p in M.PROFS
                     if n == 'N') + ' | root ' + ' '.join('%s:%s' % (al(p), ml(gives(v, 'root', p))) for p in M.PROFS)
    led = ''
    if v.get('ledgers') is not None:
        led = '; ledgers %d naming %d' % (len(v['ledgers']), len(v['replaced']))
    return '%s; N %s; refusing %s; longest after %d%s' % (
        v['status'] if v['status'] != 'ok' else 'served', rules, LR.objs(LR.refusing(v)), longest(v), led)


def nrep_of(ops):
    n = 1
    for op in ops:
        xs = op[2:4] if op[0] == 'merge' else op[1:2]
        n = max([n] + [x for x in xs if isinstance(x, int)])
    return max(2, n + 1)


class Play:
    """A history in the three worlds, held after every step."""

    def __init__(self, nrep, ops=()):
        self.nrep = nrep
        self.W = dict((name, M.World(nrep, FLAGS)) for name in WORLDS)
        self.k = 0
        self.flags = []
        self.applied = []
        for op in ops:
            self.step(op)

    def step(self, op):
        k = self.k
        self.k += 1
        T = self.W['trim']
        compacting = sealing = None
        if op[0] == 'compact' and op[1] < self.nrep:
            compacting = fold('trim', T, op[1])
        if op[0] in ('reseal', 'reseal+') and op[1] < self.nrep:
            sealing = fold('trim', T, op[1])
        stats0 = dict(T.stats)
        applied = {}
        for name in WORLDS:
            applied[name] = step(name, self.W[name], op)
        self.applied.append(applied)
        if compacting is not None and applied['trim']:
            A = fold('trim', T, op[1])
            if (M.summary(A), A['regval'], A['lost']) != (M.summary(compacting), compacting['regval'],
                                                           compacting['lost']):
                self.flags.append((k, 'compact-changed-an-answer', 'copy %d' % op[1]))
        took = T.stats.get('trim-seal-took-names', 0) - stats0.get('trim-seal-took-names', 0)
        if took:
            A = fold('trim', T, op[1])
            left = sorted(o for o in sealing['lost'] if o in A['lost']) if sealing is not None else []
            self.flags.append((k, 'info:trim-seal-took', 'copy %d: %d deletion records; %d objects refused before the'
                               ' seal, %d after it' % (op[1], took, len(sealing['lost']) if sealing else 0, len(left))))
        for i in range(self.nrep):
            self.check(k, i)
        return applied['trim']

    def check(self, k, i):
        A, U, N = (fold(name, self.W[name], i) for name in WORLDS)
        sa, su, sn = serves(A), serves(U), serves(N)
        # wider than the store with no compaction: the trimmed lists' own where the untrimmed world does not grant
        # the same beyond the plain world, else the compaction as built (measured before, answer 4's class among it)
        w = wider(sa, sn)
        if w:
            own = sorted(set(w) - set(wider(su, sn)))
            if own:
                with world('trim'):
                    beyond = M.narrower(A, self.W['trim'].ideal(i), LR.nodes_of())
                self.flags.append((k, 'wider-than-no-compaction', 'copy %d: %s; %s' % (
                    i, ', '.join(own), 'beyond its own ideal: ' + beyond if beyond else 'within its own ideal')))
                if beyond:
                    self.flags.append((k, 'beyond-own-ideal', 'copy %d: %s' % (i, beyond)))
            else:
                self.flags.append((k, 'info:wider-than-no-compaction-as-untrimmed', 'copy %d: %s' % (i, ', '.join(w))))
        w = wider(sa, su)
        if w:
            self.flags.append((k, 'info:wider-than-untrimmed', 'copy %d: %s' % (i, ', '.join(w))))
        for prop, a, b in (('info:narrower-than-no-compaction', sn, sa), ('info:narrower-than-untrimmed', su, sa)):
            w = wider(a, b)
            if w:
                self.flags.append((k, prop, 'copy %d: %s' % (i, ', '.join(w))))
        X = fold('trim', self.W['trim'], i, exact=True)
        w = LR.wider(A, X)
        if w:
            self.flags.append((k, 'wider-than-exact', 'copy %d: %s' % (i, ', '.join('%s %s' % (n, al(p)) for n, p in w))))
        if A['status'] == 'ok':
            with world('trim'):
                u = M.unanswered(self.W['trim'], self.W['trim'].reps[i], A)
            if u:
                self.flags.append((k, 'ledger-unanswered-and-served', 'copy %d: %s' % (i, u)))

    def props(self):
        return set(p for (k, p, d) in self.flags)


def ledger_hand(ops):
    return any(op[0] in ('del', 'edit') and op[2] == ('led',) for op in ops)


# ------------------------------------------------------------------ hand
INTO_1, INTO_0 = ('merge', 'kp_sync', 1, 0), ('merge', 'kp_sync', 0, 1)
MERGES_HAND = (('Synchronize', 'kp_sync'), ('Overwrite if newer', 'kp_other'), ('KeePassXC', 'xc'))


def rp(n, p):
    return 'rule:%s/%s' % (n, p)


def l1_ops(n):
    """L1's history before the merges: the root grants every profile read (the start); copy 0 takes p's row at N
    off, which records what arrives (read), and sets q's row at N to read and write; Synchronize into copy 1, the
    copy from before; then n rounds at copy 0 of the root's row of p widened and narrowed again, each renewing
    p's version at N by the write above, and q's row at N narrowed and widened again; Compact store; one more
    edit of q's row and one more write above."""
    ops = [('row', 0, 'N', P, 'r'), ('row', 0, 'N', P, 'off'), ('row', 0, 'N', Q, 'rw'), INTO_1]
    for k in range(n // 2):
        ops += [('row', 0, 'root', P, 'rw'), ('row', 0, 'N', Q, 'r'), ('row', 0, 'root', P, 'r'),
                ('row', 0, 'N', Q, 'rw')]
    ops += [('compact', 0), ('row', 0, 'N', Q, 'r'), ('row', 0, 'root', P, 'rw')]
    return ops


def hand_sequences(n):
    """(label, what, acts, merges after). A merge list names the merges played after the acts, each into a
    clone."""
    seqs = []
    l1 = l1_ops(n)
    seqs.append(('L1', 'a row edited %d times (q at N) and a version below a root renewed %d times (p at N, by the '
                 'root\'s row of p widened and narrowed), compacted, then one more edit and one more write above; '
                 'then copy 1, the copy from before, holding the replaced versions, merged both ways by each method'
                 % (n, n), l1, True))
    seqs.append(('L2', 'L1, then the ledger deleted for good at copy 0 with a deletion record, the seal\'s dialog, '
                 'Seal again; then copy 1 merged both ways', l1 + [('del', 0, ('led',), 1), ('sealsee', 0),
                                                                   ('reseal', 0)], True))
    seqs.append(('L2s', 'L1, then the ledger deleted at copy 0 with no deletion record, as a script deletes, Seal '
                 'again', l1 + [('del', 0, ('led',), 0), ('reseal', 0)], True))
    seqs.append(('L2e', 'L1, then the ledger edited past the history limit at copy 0 (damage), Seal again',
                 l1 + [('edit', 0, ('led',)), ('reseal', 0)], True))
    seqs.append(('L2d', 'L1, then p\'s row at N emptied at copy 0, and that version, the summary entry restating it '
                 'and the ledger each deleted for good with a deletion record, the seal\'s dialog, Seal again: the '
                 'seal takes the lost narrowing as the plugin\'s own with the rest', l1 + [
                     ('row', 0, 'N', P, ''), ('del', 0, ('ver', rp('N', P), 'new'), 1), ('del', 0, ('head', 'new'), 1),
                     ('del', 0, ('led',), 1), ('sealsee', 0), ('reseal', 0)], True))
    l3 = [('row', 0, 'N', P, 'r'), ('row', 0, 'N', Q, 'r'), INTO_1, ('lose', 0, rp('N', P)),
          ('row', 0, 'N', P, 'rw')]
    for k in range(4):
        l3 += [('row', 0, 'N', P, 'r'), ('row', 0, 'N', P, 'rw')]
    l3 += [('compact', 0), ('row', 0, 'N', P, 'r'), ('row', 0, 'N', Q, 'rw')]
    seqs.append(('L3', 'two names p and q whose tags meet, each with a row at N; a loss at their place in copy 0 '
                 '(a deletion record whose content is nowhere), which both rows refuse for; p set again, which '
                 'settles it for p alone in `lost`; p edited, compacted, edited again: the trimmed version carries '
                 'the settled loss on, and q still refuses for it; then q set, which settles it for q', l3, True))
    l4 = [('row', 0, 'N', P, 'r'), ('row', 0, 'N', Q, 'r'), INTO_1]
    for k in range(4):
        l4 += [('row', 0, 'N', P, 'rw'), ('row', 0, 'N', P, 'r')]
    l4 += [('compact', 0), ('row', 0, 'N', P, 'rw'), ('row', 0, 'N', Q, 'rw'),
           ('del', 0, ('ver', rp('N', Q), 'new'), 1), ('merge', 'xc', 0, 1)]
    seqs.append(('L4', 'two names whose tags meet: p\'s row trimmed (edited, compacted, edited again), so that the '
                 'deletion records of its replaced versions at the place both rows share are answered by the ledger '
                 'alone; q set, its newest version deleted for good with a deletion record while the summary entry '
                 'restates it, and copy 1\'s replaced version of q brought back beside its deletion record by a '
                 'KeePassXC merge: q\'s text is held, and no deletion record of p\'s trimmed versions refuses q', l4,
                 True))
    l4l = [('row', 0, 'N', P, 'r'), ('row', 0, 'N', Q, 'r'), INTO_1]
    for k in range(4):
        l4l += [('row', 0, 'N', P, 'rw'), ('row', 0, 'N', P, 'r')]
    l4l += [('compact', 0), ('row', 0, 'N', P, 'rw'), ('lose', 0, rp('N', Q)), ('row', 0, 'N', P, 'r')]
    seqs.append(('L4l', 'two names whose tags meet: p\'s row trimmed; then a loss at q\'s place, which is p\'s, '
                 'whose content is nowhere: both refuse, as untrimmed and with no compaction, until each row settles '
                 'it; p settles it first and q refuses alone', l4l, True))
    l4h = [('row', 0, 'N', P, 'r'), ('row', 0, 'N', Q, 'r'), INTO_1]
    for k in range(4):
        l4h += [('row', 0, 'N', P, 'rw'), ('row', 0, 'N', P, 'r')]
    l4h += [('compact', 0), ('row', 0, 'N', P, 'rw'), ('row', 0, 'N', Q, 'rw'),
            ('del', 0, ('ver', rp('N', Q), 'new'), 1), ('del', 0, ('head', 'new'), 1), ('sealsee', 0), ('reseal', 0)]
    seqs.append(('L4h', 'two names whose tags meet: p\'s row trimmed; q\'s newest version and the summary entry '
                 'restating it deleted for good with deletion records, so that q\'s text is nowhere; Seal again over '
                 'the stopped store, whose ledger is in force: the seal writes the refusals the lost version calls '
                 'for at the shared place, as untrimmed, and takes none of p\'s trimmed versions as lost', l4h, True))
    return seqs


def merges_of(nrep=2):
    return [(name, ('merge', prog, d, s)) for name, prog in MERGES_HAND for d in range(nrep) for s in range(nrep)
            if d != s] + [('Create new IDs', ('import', d, s)) for d in range(nrep) for s in range(nrep) if d != s]


def print_step(pl, k, op, show):
    a = pl.applied[k]
    print('   %3d %s%s' % (k, op_text(op), '' if a['trim'] else ' (does not apply)'))
    if not show:
        return
    for i in range(pl.nrep):
        for name in WORLDS:
            v = fold(name, pl.W[name], i)
            print('         copy %d %-9s %s' % (i, name, view(v)))


def part_hand(n=400):
    setup()
    print('== L1 to L4 of PLAN 4.4 in the model, two copies; profiles r (pf), p and q, p and q two names whose tags')
    print('   meet under the model\'s store key; each step in the three worlds: trim (the versions\' lists trimmed),')
    print('   untrimmed (the ledger naming summary entries alone, the control) and plain (the store with no')
    print('   compaction). A copy: what N and the root give each profile by the rules, the objects that refuse, the')
    print('   most identifiers a version present or restated names in `after`, the ledgers in force')
    tally = {}
    for label, what, ops, merges in hand_sequences(n):
        print()
        print('## %s: %s' % (label, what))
        pl = Play(2)
        big = len(ops) > 60
        before_loss = None
        for k, op in enumerate(ops):
            if op[0] in ('del', 'edit') and op[2] == ('led',):
                # what copy 0 gives by the rules, every node and profile, just before its ledger goes
                before_loss = rules_of(fold('trim', pl.W['trim'], 0))
            pl.step(op)
            show = not big or k < 3 or k >= len(ops) - 8
            if big and k == 3:
                print('   ... %d steps, each held as every step is, the views left out ...' % (len(ops) - 11))
            if show or not pl.applied[k]['trim']:
                print_step(pl, k, op, show)
        flags = [f for f in pl.flags if not f[1].startswith('info:')]
        infos = sorted(set((p, d) for (k, p, d) in pl.flags if p.startswith('info:')))
        print('   flagged before the merges: %s' % (', '.join('%s at %d (%s)' % (p, k, d) for k, p, d in flags) or 'none'))
        for p, d in infos[:6]:
            print('   counted: %s (%s)' % (p, d))
        if before_loss is not None:
            after = rules_of(fold('trim', pl.W['trim'], 0))
            differ = ['%s %s %s before, %s after' % (n, al(p), LR.objs(before_loss[(n, p)]), LR.objs(after[(n, p)]))
                      if n == 'refusing' else
                      '%s %s %s before, %s after' % (n, al(p), ml(before_loss[(n, p)]), ml(after[(n, p)]))
                      for (n, p) in sorted(before_loss) if before_loss[(n, p)] != after[(n, p)]]
            print('   copy 0 after the last step against just before the ledger went, every node and profile by the'
                  ' rules: %s' % ('every object as before' if not differ else 'differs: ' + '; '.join(differ)))
        if label.startswith('L1') or label.startswith('L4'):
            v = fold('trim', pl.W['trim'], 0)
            newest = dict((o, max((e for e in V.values()), key=lambda e: e.id.split('#')[1].zfill(9)))
                          for o, V in v['vers'].items())
            for o in (rp('N', P), rp('N', Q), rp('root', P)):
                if o in newest:
                    e = newest[o]
                    names = sorted(x for x in e.after)
                    print('   %s: the newest version names %d in `after`%s; in the untrimmed world %d' % (
                        LR.obj_text(o), len(names), (', the version it replaces' if len(names) == 1 else ''),
                        longest_of(fold('untrimmed', pl.W['untrimmed'], 0), o)))
        if not merges:
            continue
        cells = 0
        for name, m in merges_of():
            X = Play.__new__(Play)
            X.nrep, X.k, X.flags, X.applied = 2, pl.k, [], list(pl.applied)
            X.W = dict((w, pl.W[w].clone()) for w in WORLDS)
            X.step(m)
            d = m[2] if m[0] == 'merge' else m[1]
            X.step(('pair', d))
            cells += 1
            res = []
            for w in WORLDS:
                v = fold(w, X.W[w], d)
                res.append('%s %s' % (w, view(v)))
            fl = sorted(set(p for (k, p, dd) in X.flags if not p.startswith('info:')))
            nar = sorted(set(p for (k, p, dd) in X.flags if p.startswith('info:narrower')))
            key = (label, 'flagged' if fl else 'narrower' if nar else 'equal')
            tally[key] = tally.get(key, 0) + 1
            print('   %-18s into copy %d: %s%s' % (name, d, ', '.join(fl) or 'nothing flagged',
                                                    '; ' + ', '.join(nar) if nar else ''))
            print('         ' + '\n         '.join(res))
        print('   %d cells' % cells)
    print()
    print('== the cells, after the merge and a pairing in the copy merged into, by sequence')
    for (label, what), c in sorted(tally.items()):
        print('   %-4s %-9s %d' % (label, what, c))


def rules_of(v):
    """What a copy gives each profile at each node by the rules, served or not, and the objects that refuse."""
    out = dict(((n, p), frozenset(gives(v, n, p))) for n in LR.nodes_of() for p in M.PROFS)
    out[('refusing', '')] = frozenset(LR.refusing(v))
    return out


def longest_of(v, o):
    return max([len(e.after) for e in v['vers'].get(o, {}).values()] + [0])


# ------------------------------------------------------------------ the search
CONFIGS = {
    'two': (('pf', P, Q), 2, 4, 12),
    'three': (('pf', P, Q), 3, 4, 12),
    'zero': (('pf', Z), 2, 4, 12),
    'hand': (('pf', P, Q), 2, 4, 12),
    'long': (('pf', P, Q), 2, 8, 16),
}
VALUES = ('rw', 'r', '', 'off')


def alphabet(config, nrep):
    profs, levels, lo, hi = CONFIGS[config]
    nodes = ['root', 'G', 'N'] if levels == 3 else ['root', 'N']
    acts = []
    for r in range(nrep):
        for node in nodes:
            acts += [('switch', r, node, x) for x in ('deny', 'inherit')]
            acts += [('row', r, node, p, x) for p in profs for x in VALUES]
            acts += [('settle', r, node, p) for p in profs]
            acts += [('lose', r, rp(node, p)) for p in profs]
            acts.append(('lose', r, 'sw:' + node))
        if config == 'zero':
            acts += [('plain', r, 'N', x) for x in ('rw', 'r', '')]
            acts.append(('lose', r, 'rule:N'))
        if config == 'hand':
            for node in nodes:
                acts += [('del', r, ('ver', rp(node, p), 'new'), rec) for p in profs for rec in (0, 1)]
            acts += [('del', r, ('head', 'new'), rec) for rec in (0, 1)]
        # the compaction's acts: the press, the press beside a row, the ledger deleted and edited by hand, the
        # seal's dialog and Seal again, and every deletion record cleared
        acts += [('compact', r), ('compact+', r, ('row', r, 'N', profs[-1], 'r')),
                 ('del', r, ('led',), 0), ('del', r, ('led',), 1), ('edit', r, ('led',)),
                 ('sealsee', r), ('reseal', r), ('clear', r)]
    merges = [('merge', p, d, s) for p in ('kp_sync', 'kp_other', 'xc') for d in range(nrep) for s in range(nrep)
              if d != s]
    return acts, merges


def draw(rng, acts, merges, lo, hi):
    return [rng.choice(acts if rng.random() < 0.6 else merges) for _ in range(rng.randint(lo, hi))]


def detail_of(ops, prop):
    """What the shrunk history flags for the property, at its first step."""
    pl = Play(max(nrep_of(ops), NREP[0]))
    for op in ops:
        pl.step(op)
    for k, p, d in pl.flags:
        if p == prop:
            return 'at step %d, %s' % (k, d)
    return 'not reproduced'


def classify(ops, prop):
    """A failing history's class: the ledger deleted or edited by hand (answer 4's class, which the trimmed lists
    widen to rules), with or without a seal over it; else, where the untrimmed world fails the same, a class of
    the compaction as built; else OTHER, a counterexample of the trimmed lists."""
    if ledger_hand(ops):
        sealed = ' and sealed over' if any(op[0] in ('reseal', 'reseal+') for op in ops) else ''
        return 'the ledger lost by hand%s' % sealed
    if prop == 'wider-than-no-compaction':
        pl = Play(nrep_of(ops))
        for op in ops:
            pl.step(op)
        same = any(p == 'wider-than-no-compaction' for (k, p, d) in pl.flags)
        # the untrimmed world against the plain world, read from the same play
        U = pl.W['untrimmed']
        Nw = pl.W['plain']
        for i in range(pl.nrep):
            if wider(serves(fold('untrimmed', U, i)), serves(fold('plain', Nw, i))):
                return 'the untrimmed world wider than the plain world as well (a class of the compaction as built)'
        return 'OTHER: the trimmed lists' if same else 'OTHER: not reproduced'
    return 'OTHER: the trimmed lists'


def cls_of(ops):
    """Whether a history deletes or edits a ledger by hand, and whether it seals over it."""
    if not ledger_hand(ops):
        return 'no ledger by hand'
    if any(op[0] in ('reseal', 'reseal+') for op in ops):
        return 'ledger by hand, sealed'
    return 'ledger by hand, not sealed'


CLASSES = ('no ledger by hand', 'ledger by hand, not sealed', 'ledger by hand, sealed')


def chunk(args):
    config, nrep, seed, count, line, seal = args
    profs, levels, lo, hi = CONFIGS[config]
    setup(profs, levels, line, seal)
    rng = random.Random(seed)
    acts, merges = alphabet(config, nrep)
    hist, shortest, every, steps = {}, {}, [], 0
    counts = {'histories with a compaction': 0, 'with the ledger by hand': 0, 'with a seal over a lost ledger': 0}
    for _ in range(count):
        ops = draw(rng, acts, merges, lo, hi)
        steps += len(ops)
        pl = Play(nrep)
        for op in ops:
            pl.step(op)
        props = pl.props()
        if any(T.stats.get('auto-compacted', 0) for T in [pl.W['trim']]) or any(op[0] in ('compact', 'compact+')
                                                                             for op in ops):
            counts['histories with a compaction'] += 1
        hand = ledger_hand(ops)
        counts['with the ledger by hand'] += hand
        counts['with a seal over a lost ledger'] += 'info:trim-seal-took' in props
        for p in props:
            key = (p, cls_of(ops))
            hist[key] = hist.get(key, 0) + 1
            if key not in shortest or len(ops) < len(shortest[key]):
                shortest[key] = ops
            if not p.startswith('info:') and not hand:
                every.append((p, ops))
    return hist, shortest, every, steps, counts


def shrink(ops, prop):
    def still(cand):
        pl = Play(nrep_of(cand) if nrep_of(cand) > NREP[0] else NREP[0])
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


NREP = [2]


def part_search(config, nrep, count, seed, line, workers, seal='take'):
    t0 = time.time()
    per = 250
    jobs = [(config, nrep, seed * 100003 + c, min(per, count - c * per), line, seal)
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
    setup(profs, levels, line, seal)
    NREP[0] = nrep
    acts, merges = alphabet(config, nrep)
    print('== %s: %d histories over %d copies, %d to %d steps, seed %d; profiles %s; nodes %s; read and write;' % (
        config, count, nrep, lo, hi, seed, ', '.join(al(p) for p in profs), ', '.join(LR.nodes_of())))
    print('   the compaction at the plugin\'s own write %s; Seal again over a lost ledger %s' % (
        'at the line of %d names' % line if line else 'off',
        'takes every lost version as the plugin\'s own' if seal == 'take'
        else 'writes a refusal for every lost version, as with the lists untrimmed (the control)'))
    print('   alphabet: %d acts (measured-lost-settled\'s for this configuration, and in each copy Compact store, the'
          ' press beside a row, the ledger deleted with a deletion record and with none and edited, the seal\'s'
          ' dialog, Seal again and every deletion record cleared) and %d merges (Synchronize, Overwrite if newer,'
          ' KeePassXC, every pair of copies), an act drawn with 0.6' % (len(acts), len(merges)))
    print('   steps drawn %d; %s' % (steps, '; '.join('%s %d' % (k, counts[k]) for k in sorted(counts))))
    print('   histories flagged, by property: with no ledger deleted or edited by hand; with one, not sealed over;'
          ' with one, sealed over:')
    props = sorted(set(p for (p, h) in hist))
    for p in props:
        print('      %-44s %7d %7d %7d' % ((p,) + tuple(hist.get((p, c), 0) for c in CLASSES)))
    if not props:
        print('      none')
    for (p, h), ops in sorted(shown.items()):
        if p.startswith('info:') and h == 'no ledger by hand' and not p.startswith('info:narrower'):
            continue
        small = shrink(ops, p)
        print('   shortest, %s, %s (%d steps, shrunk from %d): %s' % (
            p, h, len(small), len(ops), ' ; '.join(op_text(o) for o in small)))
        if not p.startswith('info:'):
            print('      %s' % detail_of(small, p))
    if every:
        print('   every history failing a property outside the ledger\'s loss, shrunk and classed:')
        seen = set()
        for p, ops in every:
            small = tuple(shrink(ops, p))
            if (p, small) not in seen:
                seen.add((p, small))
                print('      %s (%d steps; %s): %s' % (p, len(small), classify(list(small), p),
                                                      ' ; '.join(op_text(o) for o in small)))
    else:
        print('   no history fails a property outside the ledger\'s loss')
    print('== %.0f s' % (time.time() - t0))


# ------------------------------------------------------------------ the bridge
def bridge_of(W, enc, i, v):
    """Where read.py's reading of file i as the Encoder writes it differs from the model's fold: lost_runs.py's
    comparison, and the ledgers' names and the longest `after` of a version."""
    LR.file_of = file_of
    out = LR.bridge(W, enc, i, v)
    r = LR.RD.read(file_of(W, enc, i), history=True)
    led = r.get('ledger', {})
    if led.get('names', 0) != len(v.get('replaced', ())):
        out.append('ledger names: model %d, file %d' % (len(v.get('replaced', ())), led.get('names', 0)))
    if M.TRIM and led.get('versionAfter', 0) != longest_in_force(v):
        out.append('longest after: model %d, file %d' % (longest_in_force(v), led.get('versionAfter', 0)))
    return out


FILE_OF = LR.file_of


def file_of(W, enc, i):
    """File i as lost_runs.file_of writes it, and every entry the model holds as edited past the history limit
    written as vectors.py writes it, its content and a space with no history, so that read.py takes it for damage."""
    d = FILE_OF(W, enc, i)
    rep = W.reps[i]
    for eid in sorted(eid for u, (eid, mt, ok) in rep.entries.items() if u == eid and not ok):
        u, title, s, prot = enc.entry(eid)
        d['entries'][u] = {'strings': dict(s, **{'KPG.Data': s['KPG.Data'] + ' '}), 'history': [], 'place': 'S',
                           'parent': d['root']}
    return d


def longest_in_force(v):
    return max([len(e.after) for V in v['vers'].values() for e in V.values()] + [0])


def bridge_chunk(args):
    config, nrep, seed, count, line = args
    profs, levels, lo, hi = CONFIGS[config]
    rng = random.Random(seed)
    setup(profs, levels, line)
    acts, merges = alphabet(config, nrep)
    compared, differs = {}, {}
    for _ in range(count):
        ops = draw(rng, acts, merges, lo, hi)
        for name in ('trim', 'untrimmed'):
            W = M.World(nrep, FLAGS)
            enc = LR.S.Encoder(W, LR.tree()[0])
            for op in ops:
                i = op[2] if op[0] == 'merge' else op[1]
                if not step(name, W, op):
                    continue
                with world(name):
                    compared[name] = compared.get(name, 0) + 1
                    d = bridge_of(W, enc, i, W.fold(W.reps[i]))
                if d:
                    differs.setdefault(name, []).append((ops, d))
    return compared, differs


def part_bridge(config, nrep, count, seed, line, workers):
    t0 = time.time()
    per = 100
    jobs = [(config, nrep, seed * 100003 + c, min(per, count - c * per), line) for c in range((count + per - 1) // per)]
    compared, differs = {}, {}
    with multiprocessing.Pool(workers) as pool:
        for c, d in pool.imap(bridge_chunk, jobs):
            for k, n in c.items():
                compared[k] = compared.get(k, 0) + n
            for k, xs in d.items():
                differs.setdefault(k, []).extend(xs)
    profs, levels, lo, hi = CONFIGS[config]
    setup(profs, levels, line)
    print('== %d histories of the search %s over %d copies, %d to %d steps, seed %d, the compaction at the plugin\'s'
          ' own write %s: after every step that applied, the file of the copy it changed written by store.py\'s'
          ' Encoder and read by read.py, held to the model\'s fold of it (what each node gives each profile, the rows'
          ' and switches lost, whether the store is whole, the ledgers\' names and, trimmed, the longest `after` of a'
          ' version in force)' % (count, config, nrep, lo, hi, seed, 'at the line of %d names' % line if line else 'off'))
    for name in ('trim', 'untrimmed'):
        print('   %-9s steps compared %d; steps that differ %d' % (name, compared.get(name, 0),
                                                                    len(differs.get(name, []))))
        for ops, d in differs.get(name, [])[:5]:
            print('      %s: %s' % (' ; '.join(op_text(o) for o in ops), '; '.join(d)))
    print('== %.0f s' % (time.time() - t0))


PARTS = [('hand', 'hand', ()), ('bridge-hand', 'bridge', ('hand', 2, 2000, 821, 2)),
         ('bridge-three', 'bridge', ('three', 2, 2000, 822, 2))]
for _cfg, _seed in (('two', 801), ('three', 802), ('zero', 803), ('hand', 804), ('long', 805)):
    for _n in (2, 3):
        PARTS.append(('search-%s-%d' % (_cfg, _n), 'search', (_cfg, _n, 20000, _seed + 10 * _n, 2)))


def part_all(out, workers, only=None):
    os.makedirs(out, exist_ok=True)
    for name, part, args in PARTS:
        if only and name not in only:
            continue
        t0 = time.time()
        with open(os.path.join(out, name + '.txt'), 'w', encoding='utf-8', newline='\n') as f:
            with contextlib.redirect_stdout(f):
                if part == 'hand':
                    part_hand()
                elif part == 'bridge':
                    part_bridge(*args, workers)
                else:
                    part_search(*args, workers)
        print('%s: %.0f s' % (name, time.time() - t0), flush=True)


def main():
    part = sys.argv[1] if len(sys.argv) > 1 else 'hand'
    sys.stdout.reconfigure(newline='\n')
    if part == 'hand':
        part_hand(int(sys.argv[2]) if len(sys.argv) > 2 else 400)
    elif part == 'search':
        config, nrep, count, seed, line = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
        workers = int(sys.argv[7]) if len(sys.argv) > 7 else 1
        part_search(config, nrep, count, seed, line, workers, sys.argv[8] if len(sys.argv) > 8 else 'take')
    elif part == 'bridge':
        config, nrep, count, seed, line = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
        part_bridge(config, nrep, count, seed, line, int(sys.argv[7]) if len(sys.argv) > 7 else 1)
    elif part == 'all':
        part_all(sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 1,
                 sys.argv[4].split(',') if len(sys.argv) > 4 else None)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
