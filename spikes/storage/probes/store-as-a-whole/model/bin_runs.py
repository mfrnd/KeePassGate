"""ADDED (bins): the recycle bin as a record of the store, review 4's T049, in the model, played before
anything of it is built in the product.

Run:  uv run --no-project python -I -X utf8 bin_runs.py PART [ARGS], its output into out\\bins

Parts:
  hand                    the cells of probe/bins.py's `design` in the model, each copy held to the
                          design's property after every step; the same cells with the design's second
                          item (a bin made with the store) and without it
  search NREP COUNT SEED [WORKERS]
                          random histories of the alphabet below over NREP copies, COUNT for each form of
                          the design, from SEED, on WORKERS processes (4); every history held to the
                          design's property after every step and to every property of crdt_model.run;
                          each history that fails shrunk and classed, a failure of the store's own held
                          to the control with every act and record of the bin's taken out

The store is the configuration of the compaction (compact_runs.py: the store as decided with the standing
answers to a renewal, the reading of lost versions, Seal again, the keys of STORE.md 649 and the ledger),
with a tree of the operator's beside each copy and the bin as a record of the store:

1. A version of the object `bin:<group>` holds `const:` (out of reach, M.DOCS['none']) or `const:rw`
   (released, M.DOCS['rw']); concurrent versions meet narrower, so a bin and a release that neither saw
   meet as out of reach, and a lost version refuses, which is out of reach.
2. At every write of the plugin's own, a gate act that writes a summary entry, where the copy keeps a
   bin and no version out of reach stands for it (none, or a release), a version out of reach naming
   every version of the object present is written in the same write (RECORD).
3. With ITEM2 the base holds a bin made with the store and recorded with it, and Create and Start store
   again make a bin where the copy keeps none.
4. A group whose object reads out of reach is out of reach with everything in it; the current bin stays
   out of reach whatever the store holds.
5. `release` writes a version `const:rw` naming every version present, from the Store page at OK, for a
   group out of reach that is not the current bin.

The tree is flat: the group G and every bin under the root, two entries of the operator's, x1 and x2,
in G at the start, none of them ever edited. Its acts: `kdel` (KeePass's delete: a bin made where the copy
keeps none, RecycleBinChanged left alone, as measured; a delete inside the bin is for good), `xdel`
(KeePassXC's: the same with RecycleBinChanged stamped, as measured), `adel` (the API's removal, a write
of the plugin's own: the product's RecycleBin, no stamp), `restore` (an entry moved back to G by hand),
`empty` (Empty Recycle Bin, every entry in the bin deleted for good), `purge` (the current bin deleted
for good with what it holds), `gpurge` (a former bin deleted for good). The merges choose RecycleBinUuid
as probe/bins.py's `programs` measured it: Synchronize and Overwrite if newer the source's where its
RecycleBinChanged is strictly newer or the target names none, Overwrite existing always the source's,
Keep existing, Create new IDs and every keepassxc-cli release never; a bin absent from the tree named
no more but by Keep existing; Synchronize writes the merged database to both files
(SYNC_BOTH), carries and applies deletion records (a group's dropped while it holds anything), the other
KeePass methods apply the target's own and move no entry the target holds, KeePassXC applies none and
moves entries by their location's time, and Create new IDs brings a copy of every group of the source
under a new identifier, with copies of what it holds, the target's bin kept and RecycleBinChanged
taken where newer.

The oracle: every group that was a bin in a history that reached the copy (`was`, carried by every merge
and by a copy under a new identifier), and what the copy's ideal holds of its object. The property: no
copy that serves ends a step with an entry reachable in a group that was a bin while its ideal holds no
release of it (`bin-wider`), nor with an entry held out of reach in a group that is not the current bin
while its ideal holds a release of it (`bin-narrower`). Every random choice is drawn from a
random.Random with a seed given on the command line.
"""
import multiprocessing
import os
import random
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'probe'))
import compact_runs as CR
import crdt_model as M
import seal_runs as SR

HIDDEN = M.DOCS['none']
RELEASED = M.DOCS['rw']
ITEM2 = True        # the design's second item: a bin made with the store
RECORD = True       # the design's first item: the plugin records the current bin at its writes
SYNC_BOTH = True    # KeePass's Synchronize writes the merged database to both files
NOWRITE = ('see', 'sealsee', 'compactsee', 'clock')     # acts that write nothing
ENTRIES = ('x1', 'x2')
BIN_PROGS = ('kp_sync', 'kp_other', 'kp_over', 'kp_keep', 'xc')
PROG_NAMES = {'kp_sync': 'Synchronize', 'kp_other': 'Overwrite if newer', 'kp_over': 'Overwrite existing',
              'kp_keep': 'Keep existing', 'xc': 'KeePassXC', 'import': 'Create new IDs'}


class Tree:
    """The operator's tree of a copy: groups under the root, the entries' places, the deletion records
    of the tree, the bin RecycleBinUuid names, RecycleBinChanged, and the oracle's groups that were a
    bin, with the group each copy under a new identifier was made from."""

    def __init__(self):
        self.groups = {'G': 1}      # group -> modification time
        self.loc = {x: ['G', 1] for x in ENTRIES}     # entry -> [group, time of its place]
        self.dels = {}              # node -> deletion time
        self.bin = None
        self.stamp = 0
        self.was = set()
        self.copyof = {}

    def clone(self):
        t = Tree()
        t.groups, t.loc, t.dels = dict(self.groups), {x: list(v) for x, v in self.loc.items()}, dict(self.dels)
        t.bin, t.stamp, t.was, t.copyof = self.bin, self.stamp, set(self.was), dict(self.copyof)
        return t

    def has_bin(self):
        return self.bin is not None and self.bin in self.groups

    def text(self):
        out = [f'bin {self.bin or "-"}@{self.stamp}']
        for g in sorted(self.groups):
            inside = sorted(x for x, (h, t) in self.loc.items() if h == g)
            out.append('{}{}[{}]'.format(g, '*' if g in self.was else '', ','.join(inside)))
        return ' '.join(out)


# ------------------------------------------------------------------ the model patched
def setup(item2=True, record=True):
    """The configuration of the compaction with the tree and the bin as a record."""
    global ITEM2, RECORD
    CR.setup()
    ITEM2, RECORD = item2, record
    if 'adel' not in M.GATE_ACTS:
        M.GATE_ACTS = M.GATE_ACTS + ('adel', 'release')
    if getattr(M.World, '_bins', False):
        return
    M.World._bins = True
    rep_init, rep_clone = M.Rep.__init__, M.Rep.clone

    def r_init(self):
        rep_init(self)
        self.tree = None

    def r_clone(self):
        r = rep_clone(self)
        r.tree = self.tree.clone() if self.tree is not None else None
        return r
    M.Rep.__init__, M.Rep.clone = r_init, r_clone
    w_init, w_clone = M.World.__init__, M.World.clone

    def init(self, nrep, flags=M.FULL):
        w_init(self, nrep, flags)
        self.nbin = 0
        base = self.reps[0]
        base.tree = Tree()
        if ITEM2:
            base.tree.groups['B0'] = 1
            base.tree.bin = 'B0'
            base.tree.was.add('B0')
            if RECORD:      # recorded with the store: the base's second write, nothing between them
                e = self.mk('ver', 'bin:B0', data=HIDDEN, key='K')
                base.entries[e.id] = [e.id, 1, True]
                self.K[0].add(e.id)
                self.K[0].add(self.write_head(base, {e.id}))
        for i in range(nrep):
            if i:
                self.reps[i] = base.clone()
            self.K[i] = set(self.K[0])
            self.Kever[i] = set(self.K[0])

    def clone(self):
        w = w_clone(self)
        w.nbin = self.nbin
        return w
    M.World.__init__, M.World.clone = init, clone
    act_one, other, merge_step = M.World.act_one, M.World.other, M.World.merge_step
    write_head = M.World.write_head

    def snap(self, i):
        return (self.reps[i].clone(), set(self.K[i]), set(self.Kever[i]),
                set(self.Kdisk[i]) if self.Kdisk[i] is not None else None, self.nbin)

    def put(self, i, s):
        self.reps[i].__dict__.update(s[0].__dict__)
        self.K[i], self.Kever[i], self.Kdisk[i], self.nbin = s[1], s[2], s[3], s[4]

    def heads(self, rep):
        return {u for u, (eid, mt, ok) in rep.entries.items() if self.EL[eid].kind == 'head'}

    def make_bin(self, rep, stamp):
        T = rep.tree
        self.nbin += 1
        g = f'b{self.nbin}'
        T.groups[g] = self.now()
        T.bin = g
        T.was.add(g)
        if stamp:
            T.stamp = self.t
        return g

    def bin_due(self, i):
        """The version out of reach the write records for the current bin, added to the copy, or None."""
        rep = self.reps[i]
        T = rep.tree
        if not RECORD or T is None or not T.has_bin():
            return None
        v = self.fold(rep)
        if not v['held']:
            return None
        obj = 'bin:' + T.bin
        f = v['regval'].get(obj)
        if f is not None and not M.app(f, M.ALL):
            return None
        self.wkey = min(v['held'])
        V = v['vers'].get(obj, {})
        after = set(V)
        for e in V.values():
            after |= e.after
        after, lst = self.names_lost(v, obj, list(V.values()), after)
        e = self.mk('ver', obj, after=after, data=HIDDEN, lost=lst)
        rep.entries[e.id] = [e.id, self.now(), True]
        self.K[i].add(e.id)
        return e

    def p_write_head(self, rep, new_ids, reseal=False, pre=None):
        # a summary entry the plugin writes for copy i: the bin's version joins the write, and the
        # summary entry restates it, composed over `pre` where the write gives a `pre`
        i = getattr(self, 'bin_gate', None)
        if i is not None and self.reps[i] is rep:
            e = self.bin_due(i)
            if e is not None:
                new_ids = set(new_ids) | {e.id}
                if pre is not None:
                    pre = dict(pre)
                    pre['vers'] = dict(pre['vers'])
                    pre['vers'][e.obj] = dict(pre['vers'].get(e.obj, {}))
                    pre['vers'][e.obj][e.id] = e
                self.stats['bin-recorded'] = self.stats.get('bin-recorded', 0) + 1
        return write_head(self, rep, new_ids, reseal, pre)

    def gate(self, i, f):
        prev = getattr(self, 'bin_gate', None)
        self.bin_gate = i
        try:
            return f()
        finally:
            self.bin_gate = prev

    def p_act_one(self, i, op):
        kind = op[0]
        if kind == 'adel':
            return self.gate(i, lambda: self.api_remove(i, op[2]))
        if kind == 'release':
            return self.gate(i, lambda: self.release(i, op[2]))
        if kind in NOWRITE or self.reps[i].tree is None:
            return act_one(self, i, op)
        rep = self.reps[i]
        if ITEM2 and kind in ('create', 'restart') and not rep.tree.has_bin():
            s = self.snap(i)
            self.make_bin(rep, stamp=False)
            h0 = self.heads(rep)
            r = self.gate(i, lambda: act_one(self, i, op))
            if not r or not (self.heads(self.reps[i]) - h0):
                self.put(i, s)
                if r:
                    r = self.gate(i, lambda: act_one(self, i, op))
            return r
        return self.gate(i, lambda: act_one(self, i, op))

    def reach(self, i, v=None):
        """Each entry of copy i: whether the API reaches it."""
        rep = self.reps[i]
        T = rep.tree
        v = v if v is not None else self.fold(rep)
        serving = v['status'] == 'ok' and bool(v['served'])
        out = {}
        for x, (g, t) in T.loc.items():
            f = v['regval'].get('bin:' + g)
            out[x] = serving and g != T.bin and not (f is not None and not M.app(f, M.ALL))
        return out

    def api_remove(self, i, x):
        rep = self.reps[i]
        T = rep.tree
        if rep.disk is not None or x not in T.loc or not self.reach(i).get(x):
            return False
        if not T.has_bin():
            self.make_bin(rep, stamp=False)
        T.loc[x] = [T.bin, self.now()]
        v = self.fold(rep)
        f = v['regval'].get('bin:' + T.bin)
        if RECORD and v['held'] and (f is None or M.app(f, M.ALL)):
            # the save of the removal is a write of the plugin's own: the bin's version and a summary entry
            self.K[i].add(self.write_head(rep, set()))
            self.Kever[i] |= self.K[i]
        self.flush(i)
        return True

    def release(self, i, sel):
        rep = self.reps[i]
        T = rep.tree
        v = self.fold(rep)
        if rep.disk is not None or v['status'] != 'ok' or not v['held']:
            return False
        out = sorted(g for g in T.groups if g != T.bin and v['regval'].get('bin:' + g) is not None
                     and not M.app(v['regval']['bin:' + g], M.ALL))
        if not out:
            return False
        g = out[0] if sel == 'first' else out[-1]
        obj = 'bin:' + g
        self.wkey = min(v['held'])
        V = v['vers'].get(obj, {})
        after = set(V)
        for e in V.values():
            after |= e.after
        after, lst = self.names_lost(v, obj, list(V.values()), after)
        e = self.mk('ver', obj, after=after, data=RELEASED, lost=lst)
        t = self.now()
        rep.entries[e.id] = [e.id, t, True]
        self.K[i].add(e.id)
        self.K[i].add(self.write_head(rep, {e.id}))
        self.Kever[i] |= self.K[i]
        self.flush(i)
        return True

    def delete(self, i, x, stamp):
        rep = self.reps[i]
        T = rep.tree
        if x not in T.loc:
            return False
        if T.has_bin() and T.loc[x][0] == T.bin:
            del T.loc[x]
            T.dels[x] = self.now()
            return True
        if not T.has_bin():
            self.make_bin(rep, stamp)
        T.loc[x] = [T.bin, self.now()]
        return True

    def p_other(self, op):
        k = op[0]
        if k in ('kdel', 'xdel', 'restore', 'empty', 'purge', 'gpurge'):
            i = op[1]
            rep = self.reps[i]
            T = rep.tree
            if rep.disk is not None:
                return False
            if k in ('kdel', 'xdel'):
                return self.delete(i, op[2], k == 'xdel')
            if k == 'restore':
                if op[2] not in T.loc or T.loc[op[2]][0] == 'G':
                    return False
                T.loc[op[2]] = ['G', self.now()]
                return True
            if k == 'empty':
                inside = [x for x, (g, t) in T.loc.items() if T.has_bin() and g == T.bin]
                if not inside:
                    return False
                t = self.now()
                for x in inside:
                    del T.loc[x]
                    T.dels[x] = t
                return True
            if k == 'purge':
                if not T.has_bin():
                    return False
                gone = [T.bin]
            else:
                gone = sorted(g for g in T.groups if g != 'G' and g != T.bin and g in T.was)[:1]
                if not gone:
                    return False
            t = self.now()
            for x in [x for x, (g, tt) in T.loc.items() if g in gone]:
                del T.loc[x]
                T.dels[x] = t
            for g in gone:
                del T.groups[g]
                T.dels[g] = t
            return True
        if k == 'import':
            src = self.view(op[2]).tree.clone()
            r = other(self, op)
            if r:
                self.tree_import(op[1], src)
            return r
        return other(self, op)

    def tree_import(self, d, S):
        D = self.reps[d].tree
        for g in sorted(S.groups):
            if g == 'G':
                continue    # a copy of G holds what is reachable in G anyway: left out
            self.n += 1
            c = f"{g}'{self.n}"
            D.groups[c] = self.now()
            D.copyof[c] = S.copyof.get(g, g)
            if g in S.was:
                D.was.add(c)
            for x, (h, t) in sorted(S.loc.items()):
                if h == g:
                    D.loc[f'{x}.{self.n}'] = [c, self.t]
        D.stamp = max(D.stamp, S.stamp)
        if D.bin is not None and D.bin not in D.groups:
            D.bin = None    # measured: a bin absent from the tree is named no more

    def tree_merge(self, prog, d, S):
        D = self.reps[d].tree
        for g, mt in S.groups.items():
            if g not in D.groups:
                D.groups[g] = mt
        for x, (g, t) in S.loc.items():
            if x not in D.loc:
                D.loc[x] = [g, t]   # an entry the target deleted arrives, and a record below takes it again
            elif prog in ('kp_sync', 'xc') and t > D.loc[x][1]:
                D.loc[x] = [g, t]
        if prog == 'kp_sync':
            for u, t in S.dels.items():
                D.dels[u] = max(t, D.dels.get(u, t))
        if prog != 'xc':
            for x in [x for x in D.loc if x in D.dels]:
                del D.loc[x]        # an entry of the operator's is never edited: every record takes it
            for g in [g for g in D.groups if g in D.dels]:
                full = any(h == g for (h, t) in D.loc.values())
                if full or D.groups[g] > D.dels[g]:
                    del D.dels[g]   # a group that holds anything, or newer: the record goes
                else:
                    del D.groups[g]
        # measured (probe/bins.py `programs`): the source's bin where its RecycleBinChanged is strictly newer,
        # or where the target names none; Overwrite existing always; the others never
        if prog == 'kp_over' or (prog in ('kp_sync', 'kp_other') and (S.stamp > D.stamp or D.bin is None)):
            D.bin, D.stamp = S.bin, S.stamp
        if prog != 'kp_keep' and D.bin is not None and D.bin not in D.groups:
            D.bin = None    # measured: a bin absent from the tree is named no more, but by Keep existing
        D.was |= S.was
        D.copyof.update(S.copyof)

    def p_merge_step(self, prog, d, s):
        if d == s:
            return False
        base = 'kp_other' if prog in ('kp_over', 'kp_keep') else prog
        S = self.view(s).tree.clone()
        if base not in ('kp_sync', 'kp_other') and self.reps[d].disk is not None:
            return False
        r = merge_step(self, base, d, s)
        if not r:
            return r
        self.tree_merge(prog, d, S)
        if prog in ('kp_over', 'kp_keep'):
            self.flush(d)
        if prog == 'kp_sync' and SYNC_BOTH and self.reps[s].disk is None:
            self.reps[s] = self.reps[d].clone()
            self.K[s] = set(self.K[d])
            self.Kever[s] |= self.Kever[d]
        return True

    for name, f in (('snap', snap), ('put', put), ('heads', heads), ('make_bin', make_bin), ('bin_due', bin_due),
                    ('write_head', p_write_head), ('gate', gate), ('act_one', p_act_one), ('reach', reach), ('api_remove', api_remove), ('release', release),
                    ('delete', delete), ('other', p_other), ('tree_import', tree_import),
                    ('tree_merge', tree_merge), ('merge_step', p_merge_step)):
        setattr(M.World, name, f)


# ------------------------------------------------------------------ the property
def check(W, k):
    """The design's property over every copy after step k: [(property, step, detail, class)]."""
    out = []
    for i in range(len(W.reps)):
        rep = W.reps[i]
        T = rep.tree
        v = W.fold(rep)
        if v['status'] != 'ok' or not v['served']:
            continue
        I = W.ideal(i)
        r = W.reach(i, v)
        for x, (g, t) in sorted(T.loc.items()):
            obj = 'bin:' + g
            fi = I['regval'].get(obj)
            released = fi is not None and bool(M.app(fi, M.ALL))
            gone = standing(I, obj) - set(v['vers'].get(obj, {}))
            keys = {W.EL[u].key for u in standing(I, obj)}
            if r[x] and g in T.was and not released:
                if g in T.copyof:
                    cls = 'a copy under a new identifier of a group that was a bin'
                elif fi is None:
                    cls = 'a bin no write of the plugin\'s own recorded'
                elif gone and not keys & set(v['held']):
                    cls = 'a store made again: the records of the store before it are not in force'
                elif gone:
                    cls = 'a version deleted by hand'
                else:
                    cls = 'OTHER'
                out.append(('bin-wider', k, f'copy {i}: {x} in {g} reachable ({T.text()})', cls))
            if not r[x] and g != T.bin and released:
                if obj in v['lost']:
                    cls = 'a lost version'
                elif gone:
                    cls = 'a version deleted by hand'
                else:
                    cls = 'OTHER'
                out.append(('bin-narrower', k, f'copy {i}: {x} in {g} held out of reach ({T.text()})', cls))
    return out


def standing(v, obj):
    V = v['vers'].get(obj, {})
    dead = set()
    for e in V.values():
        dead |= e.after
    return {u for u in V if u not in dead}


def run_bins(ops, nrep, flags):
    W = M.World(nrep, flags)
    W.maxclients = 6
    fails = []
    for k, op in enumerate(ops):
        if W.step(op):
            fails += check(W, k)
    return fails, W


def fmt(op):
    return ' '.join(str(x) if not isinstance(x, tuple) else '(' + fmt(x) + ')' for x in op)


def bin_line(W, i):
    v = W.fold(W.reps[i])
    T = W.reps[i].tree
    vals = []
    for g in sorted(T.groups):
        f = v['regval'].get('bin:' + g)
        if f is not None:
            vals.append('{} {}'.format(g, 'lost' if 'bin:' + g in v['lost'] else
                                   'out of reach' if not M.app(f, M.ALL) else 'released'))
    r = W.reach(i, v)
    return '{}; records: {}; reachable: {}; store {}'.format(
        T.text(), ', '.join(vals) or 'none', ' '.join(sorted(x for x in r if r[x])) or 'nothing', v['status'])


# ------------------------------------------------------------------ the hand cells
WRITE = ('rule', None, 'N', 'r')    # a write of the plugin's own, whichever: N's rule set to read


def w(i):
    return (WRITE[0], i) + WRITE[2:]


def by(maker, i, x):
    return ('kdel' if maker == 'kp' else 'xdel', i, x)


def merges():
    """Every merge of the cells, both ways: (label, ops)."""
    out = []
    for d, s in ((0, 1), (1, 0)):
        for p in BIN_PROGS:
            out.append((f'{PROG_NAMES[p]} into {d}', [('merge', p, d, s)]))
        out.append((f'{PROG_NAMES["import"]} into {d}', [('import', d, s)]))
    return out


def cells():
    """(measurement, label, ops before the merge, ops after it)."""
    out = []
    for m0, m1 in (('kp', 'kp'), ('kp', 'xc'), ('xc', 'kp'), ('xc', 'xc')):
        out.append(('2', f'copy 0 deletes x1 by {m0}, copy 1 x2 by {m1}, each copy then writes',
                    [by(m0, 0, 'x1'), by(m1, 1, 'x2'), w(0), w(1)], []))
    out.append(('3', 'copy 0 deletes x1 by KeePass and writes, both synchronized; copy 0 deletes its bin for good',
                [by('kp', 0, 'x1'), w(0), ('merge', 'kp_sync', 1, 0), ('purge', 0)], []))
    out.append(('4a', 'the operator\'s first deletes in KeePass, each copy, synchronized before any write',
                [by('kp', 0, 'x1'), by('kp', 1, 'x2')], [w(0), w(1)]))
    out.append(('4b', 'copy 0 deletes x1 by KeePass and writes; copy 1 deletes x2 by KeePassXC',
                [by('kp', 0, 'x1'), w(0), by('xc', 1, 'x2')], [w(0), w(1)]))
    out.append(('4c', 'copy 0 deletes x1 by KeePass and writes; copy 1 untouched',
                [by('kp', 0, 'x1'), w(0)], [w(0), w(1)]))
    out.append(('4d', ('both copies delete x1 by KeePass, write, synchronize; each deletes the bin for good, then '
                      'deletes x2 by KeePass into a new bin and writes'),
                [by('kp', 0, 'x1'), w(0), ('merge', 'kp_sync', 1, 0), ('purge', 0), ('purge', 1),
                 by('kp', 0, 'x2'), by('kp', 1, 'x2'), w(0), w(1)], []))
    out.append(('4e', '4d with no write between the new bins and the merge',
                [by('kp', 0, 'x1'), w(0), ('merge', 'kp_sync', 1, 0), ('purge', 0), ('purge', 1),
                 by('kp', 0, 'x2'), by('kp', 1, 'x2')], [w(0), w(1)]))
    return out


def part_hand():
    flags = CR.HAND_FLAGS
    for item2 in (False, True):
        setup(item2=item2)
        print('== %s' % ('with the second item: the base holds bin B0, made with the store and recorded'
                         if item2 else 'without the second item: the base keeps no bin'))
        tally = {}
        for m, label, pre, post in cells():
            print(f'-- {m}: {label}')
            print('   before the merge:')
            W0, _applied = CR.play(pre, flags)
            for i in range(2):
                print(f'     copy {i}: {bin_line(W0, i)}')
            for mlabel, mops in merges():
                ops = pre + mops + post
                fails, W = run_bins(ops, 2, flags)
                store = [f for f in M.run(ops, 2, flags) if M.ends(f[0])]
                bad = [f for f in fails if f[0] == 'bin-wider']
                cell = 'open' if bad else 'closed'
                tally.setdefault(m, {}).setdefault(cell, 0)
                tally[m][cell] += 1
                found = ('; ' + '; '.join(sorted({f'{f[0]} {f[3]}' for f in fails}))) if fails else ''
                stops = ('; store: ' + ', '.join(sorted({f[0] for f in store}))) if store else ''
                print(f'   {mlabel:<24} {cell:<6} {bin_line(W, 0)} | {bin_line(W, 1)}{found}{stops}')
        print('== cells, closed and open, by measurement: {}'.format('; '.join(
            f'{m}: {t.get("closed", 0)} closed, {t.get("open", 0)} open' for m, t in sorted(tally.items()))))
        print()


# ------------------------------------------------------------------ the search
def alphabet(nrep):
    R = range(nrep)
    acts, faults = [], []
    sels = [('head', 'new'), ('head', 'old'), ('ref', 'revoked'), ('ver', 'rule:N', 'new'), ('ver', 'bin:B0', 'new'),
            ('ver', 'bin:b1', 'new'), ('ver', 'bin:b2', 'new'), ('led',), ('auth',)]
    for r in R:
        acts += [('pair', r), ('revoke', r, 'c0'), ('padd', r, 'pg'), ('rule', r, 'N', 'r'), ('rule', r, 'N', 'rw'),
                 ('recreate', r), ('delauth', r), ('create', r), ('restart', r), ('reseal', r), ('compact', r),
                 ('renew', r, 'c0', 'forever')]
        acts += [('adel', r, x) for x in ENTRIES] + [('release', r, s) for s in ('first', 'last')]
        acts += [('kdel', r, x) for x in ENTRIES] + [('xdel', r, x) for x in ENTRIES]
        acts += [('restore', r, x) for x in ENTRIES] + [('empty', r), ('purge', r), ('gpurge', r)]
        faults += [('del', r, s, x) for s in sels for x in (0, 1)]
        faults += [('edit', r, s) for s in sels]
        faults += [('clear', r)]
    merges_ = [('merge', p, d, s) for p in BIN_PROGS for d in R for s in R if d != s]
    merges_ += [('import', d, s) for d in R for s in R if d != s]
    return acts, merges_, faults


FORMS = (('item2', 'the design with its second item', True, True),
         ('no-item2', 'the design without its second item', False, True),
         ('none', 'no record of the bin (0.3.0), the control', False, False))


def form_setup(form):
    for name, label, item2, record in FORMS:
        if name == form:
            setup(item2=item2, record=record)
            return label
    raise ValueError(form)


def chunk(args):
    form, nrep, seed, n, lo, hi = args
    form_setup(form)
    flags = CR.FLAGS.but()
    rng = random.Random(seed)
    acts, merges_, faults = alphabet(nrep)
    counts, kept = {}, []
    stats = {'recorded': 0, 'released': 0}
    for h in range(n):
        ops = SR.draw(rng, (acts, merges_, faults), lo, hi, (0.5, 0.3, 0.2))
        fails, W = run_bins(ops, nrep, flags)
        stats['recorded'] += 1 if W.stats.get('bin-recorded') else 0
        stats['released'] += 1 if any(op[0] == 'release' for op in ops) else 0
        store = []
        for f in M.run(ops, nrep, flags):
            if not M.ends(f[0]):
                continue
            if f[0] == 'compact-changed-an-answer' and compact_bin_only(ops, nrep, flags, f[1]):
                f = ('info:compact-recorded-the-bin', f[1], f[2])
            store.append(f)
        seen = set()
        for f in fails + [(f[0], f[1], f[2], 'store') for f in store]:
            key = (f[0], f[3])
            if key in seen:
                continue
            seen.add(key)
            counts[key] = counts.get(key, 0) + 1
            if len([x for x in kept if x[2] == key]) < 40:
                kept.append((seed, h, key, ops))
    return counts, kept, stats


def compact_bin_only(ops, nrep, flags, k):
    """Whether the compaction at step k changed the copy's reading in the bin's version alone: the version
    out of reach of the current bin, which the compaction's write records as every write of the plugin's
    own does, and which changes no entry's reach, the current bin being out of reach whatever the store
    holds."""
    W = M.World(nrep, flags)
    W.maxclients = 6
    for op in ops[:k]:
        W.step(op)
    i = ops[k][1]
    before, r0 = W.fold(W.reps[i]), W.reach(i)
    W.step(ops[k])
    after, r1 = W.fold(W.reps[i]), W.reach(i)
    T = W.reps[i].tree
    ra = {o: f for o, f in after['regval'].items() if o != 'bin:' + str(T.bin)}
    rb = {o: f for o, f in before['regval'].items() if o != 'bin:' + str(T.bin)}
    return M.summary(after) == M.summary(before) and ra == rb and after['lost'] == before['lost'] and r0 == r1


def shrink(ops, nrep, flags, key):
    def fails(o):
        if key[0] == 'info:compact-recorded-the-bin':
            return any(f[0] == 'compact-changed-an-answer' and compact_bin_only(o, nrep, flags, f[1])
                       for f in M.run(o, nrep, flags))
        if key[1] == 'store':
            return any(f[0] == key[0] for f in M.run(o, nrep, flags))
        return any((f[0], f[3]) == key for f in run_bins(o, nrep, flags)[0])
    changed = True
    while changed:
        changed = False
        for k in range(len(ops)):
            cand = ops[:k] + ops[k + 1:]
            if fails(cand):
                ops, changed = cand, True
                break
    return ops


def part_search(nrep, count, seed, workers):
    print(f'== {count} histories over {nrep} copies for each form of the design, seed {seed}: an act drawn with 0.5 '
          '(every act of the store this configuration draws, the API\'s removal, a release, the tree\'s acts), a '
          'merge with 0.3 (Synchronize, Overwrite if newer, Overwrite existing, Keep existing, KeePassXC, Create new '
          'IDs), a fault with 0.2 (a deletion by hand of a summary entry, a revocation, a rule\'s version, a bin\'s '
          'version, the ledger and an authority, with a deletion record or with none, an edit of each, every '
          'deletion record cleared); 3 to 12 steps')
    t0 = time.time()
    per = 250
    for form, _, _, _ in FORMS:
        jobs = [(form, nrep, seed * 1000003 + c, min(per, count - c * per), 3, 12)
                for c in range((count + per - 1) // per)]
        with multiprocessing.Pool(workers) as pool:
            res = pool.map(chunk, jobs)
        label = form_setup(form)
        flags = CR.FLAGS.but()
        counts, kept, stats = {}, [], {'recorded': 0, 'released': 0}
        for c, k, s in res:
            for key, n in c.items():
                counts[key] = counts.get(key, 0) + n
            kept += k
            for x in stats:
                stats[x] += s[x]
        print(f'-- {label}: {count} histories, {stats["recorded"]} of them recording a bin, {stats["released"]} '
              'drawing a release')
        if not counts:
            print('   no history fails')
        for key, n in sorted(counts.items()):
            print(f'   {key[0]}, {key[1]}: {n} histories')
            mine = [x for x in kept if x[2] == key]
            shown = []
            for sd, h, kk, ops in sorted(mine, key=lambda x: len(x[3]))[:6]:
                small = shrink(list(ops), nrep, flags, key)
                if small in shown:
                    continue
                shown.append(small)
                if len(shown) > 3:
                    break
                print(f'      shrunk to {len(small)} steps: {" ; ".join(fmt(op) for op in small)}')
                if key[1] == 'store' and not key[0].startswith('info:'):
                    # the store's own classes (compact_runs.py), and whether the history fails the same with no
                    # act of the bin's: then the new kind is not what fails it
                    plain = [op for op in small if op[0] not in ('adel', 'release', 'kdel', 'xdel', 'restore',
                                                                  'empty', 'purge', 'gpurge')
                             and not (op[0] in ('del', 'edit') and op[2][0] == 'ver' and op[2][1].startswith('bin:'))]
                    form_setup('none')
                    same = any(f[0] == key[0] for f in M.run(plain, nrep, flags))
                    form_setup(form)
                    print('         class: {}{}'.format(CR.kind_of(small, key[0]),
                                                     ', the same with no act of the bin\'s and no record of it' if same
                                                     else ''))
                if key[1] == 'OTHER' or key[1] == 'store':
                    _fails, W = run_bins(small, nrep, flags)
                    for i in range(nrep):
                        print(f'         copy {i}: {bin_line(W, i)}')
    print(f'== {time.time() - t0:.0f} s')


def main():
    part = sys.argv[1]
    if part == 'hand':
        part_hand()
    elif part == 'search':
        nrep, count, seed = int(sys.argv[2]), int(sys.argv[3]), int(sys.argv[4])
        part_search(nrep, count, seed, int(sys.argv[5]) if len(sys.argv) > 5 else 4)
    else:
        raise SystemExit('unknown part ' + part)


if __name__ == '__main__':
    main()
