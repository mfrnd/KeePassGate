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
  hand [N] [SEAL]             L1 to L4 of PLAN 4.4 over two copies, N edits and renewals for L1 (400 unless given),
                              each step of each world side by side, the ledger's loss and the seal in L2 with its
                              control, L3 and L4 with two names whose tags meet
  search CONFIG NREP COUNT SEED LINE [WORKERS] [SEAL]
                              random histories of measured-lost-settled's alphabets (two, three, zero, hand, long)
                              over NREP copies with Compact store, the ledger deleted and edited by hand, Seal again
                              and the compaction at the plugin's own write at LINE names (0: off) in the alphabet,
                              held after every step as section `check` names
  bridge CONFIG NREP COUNT SEED LINE [WORKERS] [SEAL]
                              the files of random histories read by read.py and held to the model's fold

ADDED (refusing seal): SEAL is the seal's form over a lost ledger, crdt_model.TRIM_SEAL and read.TRIM_SEAL: `take`
unless given, or `refuse`, which writes a refusal for every object refusing for a lost version. With `refuse`, `hand`
plays L2, L2s, L2e and L2d once more with a plus, every object the seal left granting nothing set again after it by
one act each (set_again_of); `search` counts every seal over a lost ledger with its cost, sets each object it left
granting nothing again on clones of the three worlds (Play.refused), and shrinks and classes a history failing a
property with the ledger by hand as well (stopped_class); and CONFIG `handw` is `hand`'s alphabet with Compact store,
the ledger lost by hand and Seal again placed in every history at a copy, since `hand` drew no seal over a lost
ledger that versions were lost under.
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
    LR.RD.TRIM_SEAL = seal      # ADDED (refusing seal): read.py's seal row in the same form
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
        # ADDED (refusing seal): each copy's trim reading after the last step, the reading just before its ledger was
        # first told lost, and each seal over a lost ledger in the form that writes the refusals
        self.last = dict((i, fold('trim', self.W['trim'], i)) for i in range(nrep)) if M.TRIM_SEAL == 'refuse' else {}
        self.before = {}
        self.seals = []
        for op in ops:
            self.step(op)

    def step(self, op):
        k = self.k
        self.k += 1
        T = self.W['trim']
        compacting = sealing = usealing = taking = None
        if op[0] == 'compact' and op[1] < self.nrep:
            compacting = fold('trim', T, op[1])
        if op[0] in ('reseal', 'reseal+') and op[1] < self.nrep:
            sealing = fold('trim', T, op[1])
            if M.TRIM_SEAL == 'refuse' and sealing.get('ledger_lost') and sealing['lost']:     # ADDED (refusing seal)
                usealing = fold('untrimmed', self.W['untrimmed'], op[1])
                taking = self.seal_taking(op)
        stats0 = dict(T.stats)
        applied = {}
        for name in WORLDS:
            applied[name] = step(name, self.W[name], op)
        self.applied.append(applied)
        if usealing is not None and applied['trim']:      # ADDED (refusing seal)
            self.refused(k, op, sealing, usealing, applied, taking)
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

    def seal_taking(self, op):
        """ADDED (refusing seal): the same seal in the form that takes the records, played on a clone of the trim
        world before the seal: how many objects that refused before it grant nothing or still refuse after it."""
        i = op[1]
        C = self.W['trim'].clone()
        v0 = fold('trim', C, i)
        saved = M.TRIM_SEAL
        M.TRIM_SEAL = 'take'
        try:
            done = step('trim', C, op)
        finally:
            M.TRIM_SEAL = saved
        if not done:
            return None
        A = fold('trim', C, i)
        return len([o for o in v0['lost'] if o in A['lost'] or M.grants_nothing(o, A['regval'].get(o))])

    def refused(self, k, op, sealing, usealing, applied, taking):
        """ADDED (refusing seal): a seal over a lost ledger in the form that writes the refusals. Counted: the objects
        that refused before it and grant nothing after it, beside the untrimmed world's at the same seal and the same
        seal taking the records; then each such object set again, by one act of its row or switch to what it held in
        the copy's reading just before its ledger was first told lost, played on clones of the three worlds: the
        objects still granting nothing after it, and the copy beside the store with no compaction and the untrimmed
        world."""
        i = op[1]
        A = fold('trim', self.W['trim'], i)
        nothing = sorted(o for o in sealing['lost'] if M.grants_nothing(o, A['regval'].get(o)))
        unothing = []
        if applied['untrimmed']:
            U = fold('untrimmed', self.W['untrimmed'], i)
            unothing = sorted(o for o in usealing['lost'] if M.grants_nothing(o, U['regval'].get(o)))
        before = self.before.get(i)
        again = set_again_ops(i, before, A) if before is not None else None
        rec = dict(copy=i, before=len(sealing['lost']), refused=len(nothing), untrimmed=len(unothing), taking=taking,
                   edits=None if again is None else len(again), left=None, wider=None, narrower=None)
        if again:
            Wc = dict((w, self.W[w].clone()) for w in WORLDS)
            for x in again:
                for w in WORLDS:
                    step(w, Wc[w], x)
            A2, U2, N2 = (fold(w, Wc[w], i) for w in WORLDS)
            objs = set(obj_of(x) for x in again)
            rec['left'] = len([o for o in objs if M.grants_nothing(o, A2['regval'].get(o))
                               or o in A2['lost']])
            own = sorted(set(wider(serves(A2), serves(N2))) - set(wider(serves(U2), serves(N2))))
            rec['wider'] = own
            rec['narrower'] = wider(serves(U2), serves(A2))
        self.seals.append(rec)
        self.flags.append((k, 'info:trim-seal-refused', 'copy %d: %d objects refused before the seal, %d grant nothing'
                           ' after it; the untrimmed world %d refused before its seal, %d grant nothing after it; the'
                           ' seal taking the records leaves %s; set again: %s' % (
                               i, len(sealing['lost']), len(nothing), len(usealing['lost']), len(unothing),
                               '-' if taking is None else taking,
                               'no reading before the loss' if again is None else
                               '%d acts, %d objects still granting nothing, wider than no compaction %s, narrower than'
                               ' untrimmed %s' % (len(again), rec['left'] or 0, ', '.join(rec['wider'] or []) or 'none',
                                                   ', '.join(rec['narrower'] or []) or 'none'))))

    def check(self, k, i):
        A, U, N = (fold(name, self.W[name], i) for name in WORLDS)
        if M.TRIM_SEAL == 'refuse':     # ADDED (refusing seal): the reading just before the ledger was told lost
            prev = self.last.get(i)
            if A.get('ledger_lost') and prev is not None and not prev.get('ledger_lost'):
                self.before[i] = prev
            self.last[i] = A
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


# ADDED (refusing seal): an object set again by the operator after a seal over a lost ledger in the form that writes
# the refusals
def restore_op(i, o, f):
    """The act at copy i that sets object `o` to the value `f` it held: a row (taken off where it held none or was
    taken off), a switch, or the plain rule of the node with no slash."""
    if o.startswith('sw:'):
        return ('switch', i, o[3:], 'deny' if f is not None and 'deny' in f[1] else 'inherit')
    body = o[len('rule:'):]
    if '/' in body:
        node, p = body.split('/', 1)
        return ('row', i, node, p, 'off' if f is None or f[1] is None else ''.join(sorted(f[1])))
    return ('plain', i, body, '' if f is None or f[1] is None else ''.join(sorted(f[1])))


def obj_of(x):
    if x[0] == 'switch':
        return 'sw:' + x[2]
    if x[0] == 'row':
        return rp(x[2], x[3])
    return 'rule:' + x[2]


def set_again_ops(i, before, after):
    """Every row and switch of copy i that grants nothing in the reading `after` and granted in the reading `before`
    (not refusing there and not granting nothing), set again to its value in `before`, one act each."""
    out = []
    for o in sorted(set(after['regval']) | set(before['regval'])):
        if not (o.startswith('rule:') or o.startswith('sw:')):
            continue
        f0, f1 = before['regval'].get(o), after['regval'].get(o)
        if not M.grants_nothing(o, f1) or M.grants_nothing(o, f0) or (f0 is not None and f0[0] == 'const'):
            continue
        out.append(restore_op(i, o, f0))
    return out


def set_again_of(ops, nrep=2):
    """The acts that set again every object a seal over a lost ledger left granting nothing, from the trim world of
    `ops` played alone: each to its value just before the first deletion or edit of a ledger at the copy sealed."""
    W = M.World(nrep, FLAGS)
    before = None
    for op in ops:
        if op[0] in ('del', 'edit') and op[2] == ('led',) and before is None:
            before = fold('trim', W, op[1])
        step('trim', W, op)
    i = ops[-1][1]
    return set_again_ops(i, before, fold('trim', W, i))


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


def hand_sequences(n, seal='take'):
    """(label, what, acts, merges after). A merge list names the merges played after the acts, each into a
    clone. ADDED (refusing seal): with `seal` refuse, each of L2, L2s, L2e and L2d once more with its label and a
    plus, every object the seal left granting nothing set again after it (set_again_of)."""
    seqs = hand_sequences_of(n, seal)
    if seal != 'refuse':
        return seqs
    out = []
    for label, what, ops, merges in seqs:
        out.append((label, what, ops, merges))
        if label in ('L2', 'L2s', 'L2e', 'L2d'):
            again = set_again_of(ops)
            out.append((label + '+', '%s; then every object the seal left granting nothing set again by the operator,'
                        ' one act each to its value just before the ledger went (%s)' % (
                            label, ' ; '.join(op_text(x) for x in again) or 'none'), ops + again, merges))
    return out


def hand_sequences_of(n, seal='take'):
    """hand_sequences as it stood (ADDED (refusing seal): renamed; ADDED (refusing seal's vectors): `seal`, which
    words what L2d's seal does in the form played)."""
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
    # ADDED (refusing seal's vectors): in the refusing form the seal writes a refusal for the lost narrowing's
    # objects with the rest, where the form taking the records takes it as the plugin's own
    l2d = ('the seal takes the lost narrowing as the plugin\'s own with the rest' if seal != 'refuse' else
           'the seal writes a refusal for every object refusing, the lost narrowing\'s among them')
    seqs.append(('L2d', 'L1, then p\'s row at N emptied at copy 0, and that version, the summary entry restating it '
                 'and the ledger each deleted for good with a deletion record, the seal\'s dialog, Seal again: '
                 + l2d, l1 + [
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


def part_hand(n=400, seal='take'):
    setup(seal=seal)
    print('== L1 to L4 of PLAN 4.4 in the model, two copies; profiles r (pf), p and q, p and q two names whose tags')
    print('   meet under the model\'s store key; each step in the three worlds: trim (the versions\' lists trimmed),')
    print('   untrimmed (the ledger naming summary entries alone, the control) and plain (the store with no')
    print('   compaction). A copy: what N and the root give each profile by the rules, the objects that refuse, the')
    print('   most identifiers a version present or restated names in `after`, the ledgers in force')
    if seal == 'refuse':    # ADDED (refusing seal)
        print('   ADDED (refusing seal): Seal again over a lost ledger writes a refusal for every object refusing for a')
        print('   lost version (crdt_model.TRIM_SEAL refuse); L2, L2s, L2e and L2d once more with a plus, every object the')
        print('   seal left granting nothing set again by the operator after it')
    tally = {}
    for label, what, ops, merges in hand_sequences(n, seal):
        print()
        print('## %s: %s' % (label, what))
        pl = Play(2)
        big = len(ops) > 60
        before_loss = None
        for k, op in enumerate(ops):
            if op[0] in ('del', 'edit') and op[2] == ('led',):
                # what copy 0 gives by the rules, every node and profile, just before its ledger goes
                before_loss = rules_of(fold('trim', pl.W['trim'], 0))
            if seal == 'refuse' and op[0] == 'reseal':  # ADDED (refusing seal): what the seal's dialog reads
                v = fold('trim', pl.W['trim'], op[1])
                print('   before the seal at %d, copy %d: store %s; a ledger told lost %s; objects refusing: %s' % (
                    k, op[1], v['status'], 'yes' if v.get('ledger_lost') else 'no',
                    ', '.join(LR.obj_text(o) for o in sorted(v['lost'])) or 'none'))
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
        for kk, p, d in pl.flags:   # ADDED (refusing seal): every seal over a lost ledger, whatever the six above hold
            if p == 'info:trim-seal-refused':
                print('   the seal at %d: %s' % (kk, d))
        if seal == 'refuse' and before_loss is not None:    # ADDED (refusing seal): the objects the seal left
            # granting nothing in copy 0, against just before the ledger went
            v = fold('trim', pl.W['trim'], 0)
            nothing = sorted(o for o, f in v['regval'].items() if (o.startswith('rule:') or o.startswith('sw:'))
                             and M.grants_nothing(o, f))
            print('   copy 0 after the last step, rows and switches granting nothing: %s' % (
                ', '.join(LR.obj_text(o) for o in nothing) or 'none'))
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
            X.last, X.before, X.seals = dict(pl.last), dict(pl.before), []     # ADDED (refusing seal)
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
    # ADDED (refusing seal): `hand`'s alphabet, each history with Compact store, the ledger lost by hand and Seal
    # again placed in it at a copy (draw), since `hand` drew no seal over a lost ledger that versions were lost under
    'handw': (('pf', P, Q), 2, 4, 12),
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
        if config in ('hand', 'handw'):     # ADDED (refusing seal): handw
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


def draw(rng, acts, merges, lo, hi, nrep=None):
    ops = [rng.choice(acts if rng.random() < 0.6 else merges) for _ in range(rng.randint(lo, hi))]
    if nrep:    # ADDED (refusing seal): `handw`, the history drawn as `hand` draws it with three acts placed in it
        # at random, in this order, at a copy drawn: Compact store, the ledger deleted with a deletion record or
        # edited, Seal again
        r = rng.randrange(nrep)
        at = sorted(rng.randint(0, len(ops)) for _ in range(3))
        lose = ('del', r, ('led',), 1) if rng.random() < 0.75 else ('edit', r, ('led',))
        for pos, x in reversed(list(zip(at, (('compact', r), lose, ('reseal', r))))):
            ops.insert(pos, x)
    return ops


def heavy_of(config, nrep):
    """ADDED (refusing seal): the copies a `handw` history places its three acts among, None for every other
    alphabet."""
    return nrep if config == 'handw' else None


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
        if M.TRIM_SEAL == 'refuse':     # ADDED (refusing seal): the class within the ledger's loss
            return 'the ledger lost by hand%s: %s' % (sealed, stopped_class(ops, prop))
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


WRITES = ('row', 'switch', 'settle', 'plain')     # ADDED (refusing seal): the acts of the operator on rules


def stopped_class(ops, prop):
    """ADDED (refusing seal): a history failing `prop` with the ledger lost by hand, classed by what makes it fail:
    every act on rules that the trim world refused and the store with no compaction made (the trim world's store
    stopped by the ledger's loss, answer 4) left out of every world; where the history then holds, the widening is
    the operator's writes the stopped store refused; else OTHER, a counterexample of the refusing seal."""
    pl = Play(max(nrep_of(ops), NREP[0]))
    for op in ops:
        pl.step(op)
    ks = [k for k, a in enumerate(pl.applied) if a['plain'] and not a['trim'] and ops[k][0] in WRITES]
    if not ks:
        return 'OTHER: no act refused by the stopped store'
    rest = [op for k, op in enumerate(ops) if k not in ks]
    pl = Play(max(nrep_of(rest), NREP[0]))
    for op in rest:
        pl.step(op)
    if prop in pl.props():
        return 'OTHER: failing with the %d acts the stopped store refused left out' % len(ks)
    return 'a write the store stopped by the ledger\'s loss refused and the store with no compaction made (%s), ' \
        'holding with it left out' % ', '.join('%d %s' % (k, op_text(ops[k])) for k in ks)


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
    heavy = heavy_of(config, nrep)      # ADDED (refusing seal)
    hist, shortest, every, steps = {}, {}, [], 0
    counts = {'histories with a compaction': 0, 'with the ledger by hand': 0, 'with a seal over a lost ledger': 0}
    for _ in range(count):
        ops = draw(rng, acts, merges, lo, hi, heavy)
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
        if seal == 'refuse':    # ADDED (refusing seal): every seal over a lost ledger, and its cost
            counts['with a seal over a lost ledger'] += 'info:trim-seal-refused' in props
            for rec in pl.seals:
                for key, n in (('refusing seals', 1), ('objects refusing before them', rec['before']),
                               ('objects granting nothing after them', rec['refused']),
                               ('the same, untrimmed', rec['untrimmed']),
                               ('the same, the seal taking the records', rec['taking'] or 0),
                               ('set again: acts', rec['edits'] or 0),
                               ('set again: no reading before the loss', rec['edits'] is None),
                               ('set again: objects still granting nothing', rec['left'] or 0),
                               ('set again: wider than no compaction', bool(rec['wider'])),
                               ('set again: narrower than untrimmed', bool(rec['narrower']))):
                    counts[key] = counts.get(key, 0) + n
        for p in props:
            key = (p, cls_of(ops))
            hist[key] = hist.get(key, 0) + 1
            if key not in shortest or len(ops) < len(shortest[key]):
                shortest[key] = ops
            # ADDED (refusing seal): with the seal refusing, a history failing a property with the ledger by hand too
            if not p.startswith('info:') and (not hand or seal == 'refuse'):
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
    if config == 'handw':   # ADDED (refusing seal)
        print('   ADDED (refusing seal): `hand`\'s alphabet and draw, each history with three acts placed in it at random,'
              ' in this order, at a copy drawn: Compact store, the ledger deleted with a deletion record (0.75) or'
              ' edited (0.25), Seal again; so that seals over a lost ledger are drawn')
    if seal == 'refuse':    # ADDED (refusing seal)
        print('   ADDED (refusing seal): every seal over a lost ledger counted with its cost, each object it left granting'
              ' nothing set again on clones to its value just before the ledger was told lost; a history failing a'
              ' property with the ledger by hand shrunk and classed with the rest')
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
        print('   every history failing a property%s, shrunk and classed:' % (
            '' if seal == 'refuse' else ' outside the ledger\'s loss'))     # ADDED (refusing seal)
        seen = set()
        for p, ops in every:
            small = tuple(shrink(ops, p))
            if (p, small) not in seen:
                seen.add((p, small))
                print('      %s (%d steps; %s): %s' % (p, len(small), classify(list(small), p),
                                                      ' ; '.join(op_text(o) for o in small)))
    else:
        print('   no history fails a property%s' % ('' if seal == 'refuse' else ' outside the ledger\'s loss'))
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
    config, nrep, seed, count, line, seal = args     # ADDED (refusing seal): seal
    profs, levels, lo, hi = CONFIGS[config]
    rng = random.Random(seed)
    setup(profs, levels, line, seal)
    acts, merges = alphabet(config, nrep)
    compared, differs = {}, {}
    for _ in range(count):
        ops = draw(rng, acts, merges, lo, hi, heavy_of(config, nrep))     # ADDED (refusing seal): heavy_of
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


def part_bridge(config, nrep, count, seed, line, workers, seal='take'):
    t0 = time.time()
    per = 100
    jobs = [(config, nrep, seed * 100003 + c, min(per, count - c * per), line, seal)
            for c in range((count + per - 1) // per)]     # ADDED (refusing seal): seal
    compared, differs = {}, {}
    with multiprocessing.Pool(workers) as pool:
        for c, d in pool.imap(bridge_chunk, jobs):
            for k, n in c.items():
                compared[k] = compared.get(k, 0) + n
            for k, xs in d.items():
                differs.setdefault(k, []).extend(xs)
    profs, levels, lo, hi = CONFIGS[config]
    setup(profs, levels, line, seal)
    print('== %d histories of the search %s over %d copies, %d to %d steps, seed %d, the compaction at the plugin\'s'
          ' own write %s: after every step that applied, the file of the copy it changed written by store.py\'s'
          ' Encoder and read by read.py, held to the model\'s fold of it (what each node gives each profile, the rows'
          ' and switches lost, whether the store is whole, the ledgers\' names and, trimmed, the longest `after` of a'
          ' version in force)' % (count, config, nrep, lo, hi, seed, 'at the line of %d names' % line if line else 'off'))
    if seal == 'refuse':    # ADDED (refusing seal)
        print('   ADDED (refusing seal): Seal again over a lost ledger writes a refusal for every object refusing for a'
              ' lost version, read.py\'s seal row in the same form')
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
        part_hand(int(sys.argv[2]) if len(sys.argv) > 2 else 400,
                  sys.argv[3] if len(sys.argv) > 3 else 'take')     # ADDED (refusing seal): the seal's form
    elif part == 'search':
        config, nrep, count, seed, line = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
        workers = int(sys.argv[7]) if len(sys.argv) > 7 else 1
        part_search(config, nrep, count, seed, line, workers, sys.argv[8] if len(sys.argv) > 8 else 'take')
    elif part == 'bridge':
        config, nrep, count, seed, line = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
        part_bridge(config, nrep, count, seed, line, int(sys.argv[7]) if len(sys.argv) > 7 else 1,
                    sys.argv[8] if len(sys.argv) > 8 else 'take')     # ADDED (refusing seal): the seal's form
    elif part == 'all':
        part_all(sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 1,
                 sys.argv[4].split(',') if len(sys.argv) > 4 else None)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
