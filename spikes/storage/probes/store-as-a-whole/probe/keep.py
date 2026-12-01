"""ADDED (kept store): the choice of a store among several on real files, STORE.md 649, PLAN section 4 of the
store chooser.

Run:  uv run --no-project python -I -X utf8 keep.py PART [COUNT SEED]

Every part plays its sequences through bridge.Bridge under bridge.keeps(): the configuration of a store started
again (bridge.starts()) with crdt_model.KEEPS on, the act `keepstore` that keeps the store under a key and
`keepstore+` that keeps it and writes an act in the same write. Every gate act is the model's write path, written
into a real .kdbx by KeePassLib 2.62; every merge is KeePassLib's or keepassxc-cli's; every file is read by read.py,
whose marking of the keys and whose reading under a single key of several (`only`) know nothing of the model's.

A copy is printed as its state, the authority it serves and the key that stands, the keys set aside and the clients
admitted. A merged file is held to the oracle, to its own ideal, to both copies just before the merge and to the keys
its ideal sets aside, as probe/restart.py holds it.

Parts:
  cells    K1 to K15 but K10 and K11, and K1d and K6d, the classes the searches find beside them, each a base, then every merge both ways (KeePassLib's five methods, four
           keepassxc-cli releases), then the acts that follow in the copy merged into, a keep among them
  together K11: a keep and a revocation, a name, a rule, each in a single write, against the keep alone followed by
           the act
  room     K10: the kept key's store at the ceiling of its summary entry's names and at the ceiling of its items,
           read under that key alone, kept, and read again, in the configuration of the compaction
  dialog   what the store chooser's list shows of every key found, from read.py's reading under each key alone,
           held to the model's, over the stores of the sequences
  random   random histories of the acts of a store started again and kept, deletions by hand and merges, COUNT of
           them from SEED, by Synchronize, Overwrite if newer and KeePassXC 2.8.0
"""
import os
import random
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), 'model'))
import bridge as B  # noqa: E402
import cases as C  # noqa: E402
import kp  # noqa: E402
import read as RD  # noqa: E402
import restart as RS  # noqa: E402
import crdt_model as M  # noqa: E402

INTO_1, INTO_0 = ('merge', 'kp_sync', 1, 0), ('merge', 'kp_sync', 0, 1)
APART = [('del', 1, ('auth', 'a0'), 0), ('create', 1)]     # two first authorities made apart (T3's base)


def histories():
    """(label, what, ops, then, copies): the acts up to the merge of the cell, and the acts that follow it,
    'D' standing for the copy merged into and 'S' for the other. The model's World starts with the authority a0
    under the key K, the name pf, the client c0 admitted and the root's rule of read in every copy; a Create on a
    copy that lost a0 makes the next key. A key is named K for the database's first, or by the order the world made it in,
    '#1' the second key made, so that a configuration that numbers its labels otherwise plays the same sequence."""
    after = [('pair', 'D'), ('renewcert', 'D', 'c0'), ('renewcert', 'D', 'c1')]
    return [
        ('K1', 'two first authorities made apart, copy 1 pairing c1 and setting N to rw under its own key, '
               'synchronized both ways; copy 0 keeps its own key, adds the name pg, pairs and sets N to r',
         APART + [('pair', 1), ('rule', 1, 'N', 'rw'), INTO_0, INTO_1, ('keepstore', 0, 'K'), ('padd', 0, 'pg'),
                  ('pair', 0), ('rule', 0, 'N', 'r')], after, 2),
        ('K2', 'K1\'s base, copy 0 keeping copy 1\'s key and pairing under it',
         APART + [('pair', 1), ('rule', 1, 'N', 'rw'), INTO_0, INTO_1, ('keepstore', 0, '#1'), ('pair', 0)], after, 2),
        ('K3', 'two first authorities made apart, synchronized both ways; copy 0 keeps K and copy 1 keeps K4, apart; '
               'then the copy merged into keeps K and is merged into the other',
         APART + [INTO_0, INTO_1, ('keepstore', 0, 'K'), ('keepstore', 1, '#1')],
         [('keepstore', 'D', 'K'), ('merge', 'kp_sync', 'S', 'D'), ('pair', 'D')], 2),
        ('K3e', 'K3 answered by a keep that names both keys and nothing in after (the control)',
         APART + [INTO_0, INTO_1, ('keepstore', 0, 'K'), ('keepstore', 1, '#1')],
         [('keepstore', 'D', 'K', 'empty'), ('merge', 'kp_sync', 'S', 'D')], 2),
        ('K4', 'two first authorities made apart, synchronized both ways; copy 0 keeps K, synchronized into copy 1; '
               'then copy 0 keeps K4 later, from the Store page (answer 1); copy 1 holds the first answer alone',
         APART + [INTO_0, INTO_1, ('keepstore', 0, 'K'), INTO_1, ('keepstore', 0, '#1')],
         [('pair', 'D'), ('keepstore', 'D', 'K')], 2),
        ('K5', 'T14: copy 0 starts the store again and pairs, synchronized into copy 1; the new authority\'s entry '
               'deleted at copy 0 with a deletion record, then Seal again; copy 1 holds the store started again; '
               'the copy merged into keeps the earlier key',
         [('restart', 0), ('padd', 0, 'pf'), ('pair', 0), INTO_1, ('del', 0, ('auth',), 1), ('reseal', 0)],
         [('keepstore', 'D', 'K'), ('pair', 'D'), ('renewcert', 'D', 'c0'), ('renewcert', 'D', 'c1')], 2),
        ('K5b', 'K5, the copy merged into keeping the new key',
         [('restart', 0), ('padd', 0, 'pf'), ('pair', 0), INTO_1, ('del', 0, ('auth',), 1), ('reseal', 0)],
         [('keepstore', 'D', '#1'), ('pair', 'D'), ('renewcert', 'D', 'c0'), ('renewcert', 'D', 'c1')], 2),
        ('K6', 'a file from outside: a retirement holding a key of its own and naming no authority of the database, '
               'a version granting rw at N, and a summary entry restating both, arriving in copy 1; the copy merged '
               'into keeps the database\'s key',
         [('foreign', 1, 'plain')], [('keepstore', 'D', 'K'), ('pair', 'D')], 2),
        ('K6a', 'a file from outside with an authority of its own and a retirement naming the database\'s '
                'authority; the copy merged into keeps the database\'s key',
         [('foreign', 1, 'auth')], [('keepstore', 'D', 'K'), ('pair', 'D')], 2),
        ('K7', 'a file from somebody who holds the database\'s key: an authority under a key of their own and a keep '
               'record naming the database\'s key; then the copy merged into keeps K later (answer 1)',
         [('foreign', 1, 'holder')], [('pair', 'D'), ('keepstore', 'D', 'K')], 2),
        ('K8', 'two first authorities made apart, synchronized both ways; copy 0 keeps K; copy 1, stale, starts '
               'the store again',
         APART + [INTO_0, INTO_1, ('keepstore', 0, 'K'), ('restart', 1)], [('pair', 'D'), ('keepstore', 'D', 'K')], 2),
        ('K9', 'T6\'s merged file started again, then the new key lost at copy 0 by a deletion with a deletion record, '
               'so both earlier keys hold a stop naming the lost key; the copy merged into keeps K4',
         [('restart', 0), ('restart', 1), INTO_0, ('restart', 0), ('del', 0, ('auth', 'newest'), 1)],
         [('keepstore', 'D', '#1'), ('pair', 'D')], 2),
        ('K12', 'three first authorities made apart, copy 2\'s synchronized into copy 1, so three keys stand once '
                'the cell merges; the copy merged into keeps K',
         [('del', 1, ('auth', 'a0'), 0), ('create', 1), ('del', 2, ('auth', 'a0'), 0), ('create', 2),
          ('merge', 'kp_sync', 1, 2)], [('keepstore', 'D', 'K'), ('pair', 'D')], 3),
        ('K12c', 'K12 with copy 1 keeping K4 over copy 2\'s key first, a chain; the copy merged into keeps K',
         [('del', 1, ('auth', 'a0'), 0), ('create', 1), ('del', 2, ('auth', 'a0'), 0), ('create', 2),
          ('merge', 'kp_sync', 1, 2), ('keepstore', 1, '#1')], [('keepstore', 'D', 'K'), ('pair', 'D')], 3),
        ('K13', 'K12c, the copy merged into keeping K by a keep naming the standing keys alone (the control, O1)',
         [('del', 1, ('auth', 'a0'), 0), ('create', 1), ('del', 2, ('auth', 'a0'), 0), ('create', 2),
          ('merge', 'kp_sync', 1, 2), ('keepstore', 1, '#1')], [('keepstore', 'D', 'K', 'standing'), ('pair', 'D')], 3),
        ('K14', 'copy 1 makes a store of its own and pairs; the cell merges it; Create new IDs brings no key',
         APART + [('pair', 1)], [('keepstore', 'D', 'K'), ('pair', 'D')], 2),
        ('K15', 'K1\'s base with a plugin of a later format raising copy 0\'s store first, synchronized both ways; '
                'the copy merged into keeps K, then starts the store again',
         APART + [('newer', 0), INTO_0, INTO_1], [('keepstore', 'D', 'K'), ('restart', 'D'), ('pair', 'D')], 2),
        # the classes the searches find beside the plan's sequences, replayed on files
        ('K1d', 'K1, saved, then the entry of the kept key\'s authority deleted by hand at copy 0 with a deletion record',
         APART + [('pair', 1), ('rule', 1, 'N', 'rw'), INTO_0, INTO_1, ('keepstore', 0, 'K'), ('padd', 0, 'pg'),
                  ('pair', 0), ('rule', 0, 'N', 'r'), ('save', 0), ('del', 0, ('auth', 'a0'), 1)], after, 2),
        ('K6d', 'the database\'s first authority deleted by hand at copy 1 with a deletion record, then a file from '
                'outside with an authority of its own arriving in copy 1',
         [('del', 1, ('auth', 'a0'), 1), ('foreign', 1, 'auth')], [('pair', 'D'), ('keepstore', 'D', 'K')], 2),
    ] + ([
        # ADDED (kept store, stop): with the stop, what it leaves to Seal again and to a key kept later
        ('K1ds', 'K1d, then Seal again at copy 0 over the store the keep\'s stop holds',
         APART + [('pair', 1), ('rule', 1, 'N', 'rw'), INTO_0, INTO_1, ('keepstore', 0, 'K'), ('padd', 0, 'pg'),
                  ('pair', 0), ('rule', 0, 'N', 'r'), ('save', 0), ('del', 0, ('auth', 'a0'), 1), ('reseal', 0)],
         after, 2),
        ('K1dd', 'K2 with the stop, saved: copy 0 keeps copy 1\'s key, then the stop under the database\'s key and the '
                 'entry of the kept key\'s authority deleted by hand at copy 0 with deletion records',
         APART + [('pair', 1), ('rule', 1, 'N', 'rw'), INTO_0, INTO_1, ('keepstore', 0, '#1'), ('pair', 0), ('save', 0),
                  ('del', 0, ('kept',), 1), ('del', 0, ('auth', 'newest'), 1)], after, 2),
        ('K4d', 'K4, then the entry of the authority of the key kept later deleted by hand at copy 0 with a deletion '
                'record; then Seal again in the copy merged into',
         APART + [INTO_0, INTO_1, ('keepstore', 0, 'K'), INTO_1, ('keepstore', 0, '#1'), ('pair', 0),
                  ('del', 0, ('auth', 'newest'), 1)],
         [('pair', 'D'), ('reseal', 'D'), ('pair', 'D'), ('renewcert', 'D', 'c0')], 2),
    ] if M.KEEP_STOPS else [])


def setup():
    B.keeps()


def line(r):
    """A copy as read.py reads it, with what N gives."""
    return '%s, N %s' % (RS.line(r), M.words_text(r['words'].get('N', frozenset())) or '-')


def bound(ops, d, s):
    return [tuple(d if x == 'D' else s if x == 'S' else x for x in op) for op in ops]


def labels(W):
    """Each key's name on the file, to the model's label, for every key the model made."""
    return {B.S.keyname(B.S.keybytes(e.key)): e.key for e in W.EL.values() if e.kind in ('auth', 'ref', 'head')}


def part_cells(host, tag, only=None):
    print('== K1 to K15 on files but K10 and K11, every merge of copy 0 and copy 1 both ways. Each cell: what the merged')
    print('   file reads as, held to both copies just before the merge, to its own ideal, to the keys its ideal sets')
    print('   aside and to the oracle; then each act after the merge in that copy, the copy as it reads at the end, and')
    print('   the other copy where an act merged into it. C: steps where the file and the model disagreed.')
    tally = {}
    for hid, what, ops, then, nrep in histories():
        if only and hid not in only:
            continue
        print('## %s: %s' % (hid, what))
        print('   %s' % RS.seq(ops))
        b0 = RS.run_ops(host, nrep, tag, ops)
        for x in b0.log:
            if 'does not apply' in x:
                print('   step %s' % x.strip())
        print('   before the merge: %s [%s]' % (' | '.join('copy %d %s' % (i, line(RS.read(b0, i))) for i in range(nrep)),
                                                 C.c_note(b0)))
        for x in C.c_lines(b0, '      '):
            print(x)
        for label, prog in C.PROGRAMS:
            cells = []
            for d, s in ((1, 0), (0, 1)):
                b = RS.run_ops(host, nrep, tag, ops)
                pre = (RS.read(b, d), RS.read(b, s))
                RS.step(b, len(ops), C.merge_op(prog, d, s))
                o, _ = B.outcome(b, d)
                r = RS.read(b, d)
                over = RS.beyond(r, pre[0], pre[1])
                own = M.narrower(r, b.W.ideal(d), B.JUDGE)
                flags = RS.aside_flag(b, d, r)
                acts, touched = [], {d}
                for k, op in enumerate(bound(then, d, s)):
                    ok = RS.step(b, len(ops) + 1 + k, op)
                    acts.append('%s %s' % (' '.join(map(str, op[:1] + op[2:])) if op[0] != 'merge' else
                                           'merge into %d' % op[2], 'applies' if ok else 'refused'))
                    i = op[2] if op[0] == 'merge' else op[1]
                    touched.add(i)
                    r_ = RS.read(b, i)
                    w = M.narrower(r_, b.W.ideal(i), B.JUDGE)
                    if w:
                        flags.append('copy %d after %s WIDER THAN ITS OWN IDEAL: %s' % (i, op[0], w))
                    flags += ['copy %d after %s: %s' % (i, op[0], f) for f in RS.aside_flag(b, i, r_)]
                ends = '; '.join('copy %d %s' % (i, line(RS.read(b, i))) for i in sorted(touched, key=lambda x: x != d))
                imp = ' import' if prog == 'CreateNewUuids' else ''
                key = (hid + imp, B.cat(o), 'BEYOND' if over else 'within', 'WIDER THAN ITS OWN IDEAL' if own else 'own ideal',
                       'FLAGGED' if flags else 'holds')
                tally[key] = tally.get(key, 0) + 1
                cells.append('into %d: %s; %s; %s; oracle %s; then %s: %s%s [%s]' % (
                    d, line(r), 'BEYOND BOTH COPIES: ' + over if over else 'within the copies',
                    'WIDER THAN ITS OWN IDEAL: ' + own if own else 'not wider than its own ideal', o,
                    ', '.join(acts) or 'nothing', ends, ''.join('; ' + f for f in flags), C.c_note(b)))
                cells += C.c_lines(b, '      ')
            print('   %-22s %s' % (label, cells[0]))
            for x in cells[1:]:
                print('   %-22s %s' % ('', x))
    print('== tally (sequence, the oracle\'s class, against both copies just before the merge, against its own ideal,'
          ' the acts after the merge held to their own ideal and the keys set aside):')
    for key, n in sorted(tally.items()):
        print('   %s: %d' % (' | '.join(key), n))
    print('   cells %d; beyond both copies %d; wider than their own ideal at the merge %d; flagged after it %d' % (
        sum(tally.values()), sum(n for k, n in tally.items() if k[2] == 'BEYOND'),
        sum(n for k, n in tally.items() if k[3] != 'own ideal'), sum(n for k, n in tally.items() if k[4] != 'holds')))


# ------------------------------------------------------------------ K11
TOGETHER = [('a revocation', ('revoke', 0, 'c0')), ('a name', ('padd', 0, 'pg')), ('a rule', ('rule', 0, 'N', 'rw')),
            ('a pairing', ('pair', 0))]


def records(b, i):
    """The entries of file i but the summary entries, by identifier and strings, and its deletion records but
    those of summary entries."""
    d = b.dump(i)
    ents = sorted((u, tuple(sorted(e['strings'].items()))) for u, e in d['entries'].items()
                  if any(k == 'KPG.Kind' for k in e['strings']) and e['strings'].get('KPG.Kind') != 'head')
    heads = sum(1 for e in d['entries'].values() if e['strings'].get('KPG.Kind') == 'head')
    return ents, heads


def reading(r):
    return (r['status'], r['served'], sorted(r['adm'].items()), sorted((n, M.words_text(w)) for n, w in r['words'].items()),
            sorted(r['names']), r['keys']['standing'], r['keys']['aside'])


def part_together(host, tag):
    print('== K11: two first authorities made apart and synchronized into copy 0, so copy 0 is split; copy 0 keeps K')
    print('   and writes an act in a single write (the tab\'s OK, the model\'s keepstore+), against the keep alone followed')
    print('   by the act in a write of its own. Compared: every entry of the store but the summary entries, by identifier')
    print('   and strings; the summary entries present; read.py\'s answer.')
    base = APART + [INTO_0]
    for what, act in TOGETHER:
        one = RS.run_ops(host, 2, tag + 'a', base + [('keepstore+', 0, 'K', act)])
        two = RS.run_ops(host, 2, tag + 'b', base + [('keepstore', 0, 'K'), act])
        (e1, h1), (e2, h2) = records(one, 0), records(two, 0)
        r1, r2 = RS.read(one, 0), RS.read(two, 0)
        print('## a keep and %s: %s' % (what, ' '.join(map(str, act))))
        print('   in a single write: %s; summary entries present %d [%s]' % (line(r1), h1, C.c_note(one)))
        print('   apart:             %s; summary entries present %d [%s]' % (line(r2), h2, C.c_note(two)))
        print('   entries but the summary entries %s; the reading %s' % (
            'the same' if e1 == e2 else 'DIFFER (%d and %d)' % (len(e1), len(e2)),
            'the same' if reading(r1) == reading(r2) else 'DIFFERS: %r against %r' % (reading(r1), reading(r2))))
        for b in (one, two):
            for x in C.c_lines(b, '      '):
                print(x)


# ------------------------------------------------------------------ K10
def part_room(host, tag):
    B.keeps(ledger=True)
    print('== K10, no room on files, in the configuration of the compaction with the compaction at the plugin\'s own write')
    print('   (crdt_model.LEDGER and AUTO, read.LEDGER): copy 0\'s store composed at the ceiling of the names of its next')
    print('   summary entry and at the ceiling of its items (StoreFormat.MaxWritten %d, MaxItems %d); copy 1 makes a store'
          % (RD.MAX_WRITTEN, RD.MAX_ITEMS))
    print('   of its own and is synchronized into copy 0, which is split; the store under K read alone, then kept, and read')
    print('   again. The model holds no ceiling: where the file reads no room after the keep, the product refuses the keep')
    print('   (PLAN 2.4) and Start store again applies, played on the store before the keep.')
    beside = len(B.S.dumps({'after': '', 'height': '2', 'nonce': '0' * 32, 'v': '2'}))
    for what in ('names', 'items'):
        def build(t_):
            b = B.Bridge(host, 2, t_)
            W = b.W
            rep = W.reps[0]
            before = rep.clone()
            t = W.now()
            if what == 'items':
                # the next summary entry holds the format item, every revocation and the root's rows, one item below
                # the ceiling, so that the keep's single keep record takes the last place
                n = RD.MAX_ITEMS - 3
                for k in range(n):
                    e = W.mk('ref', 'cx%d' % k, data=('revoked', 'cx%d' % k))
                    rep.entries[e.id] = [e.id, t, True]
                    W.K[0].add(e.id)
            else:
                n = (RD.MAX_WRITTEN + 1 - beside) // 33
                for k in range(n - 1):
                    e = W.mk('head', 'store', height=1, data={'ref': frozenset(), 'prem': frozenset(), 'regs': frozenset()})
                    rep.dels[e.id] = t
            W.K[0].add(W.write_head(rep, set()))
            W.Kever[0] |= W.K[0]
            d = b.gate_write(0, before)
            b.readcheck(0, d, 0)
            for k, op in enumerate(APART + [INTO_0]):
                RS.step(b, k + 1, op)
            return b, n
        b, n = build(tag + what[0])
        print('## %s: %s' % (what, '%d revocations, so that the store under K alone holds %d items in its next summary entry'
                             % (n, n + 2) if what == 'items' else '%d summary entries deleted with deletion records, so that'
                             ' the next summary entry under K would name %d' % (n - 1, n + 1)))
        r = RS.read(b, 0)
        names = {v: k for k, v in labels(b.W).items()}
        a = RD.read(b.dump(0), history=B.DECIDED, only=names['K'])
        alone = b.W.fold(b.W.reps[0], only='K')
        print('   split: %s; under K alone: %s; a compaction first due at the keep: %s [%s]' % (
            line(r), RS.head_line(b.as_model(a)), 'yes' if b.W.auto_due(0, b.W.reps[0], alone) else 'no', C.c_note(b)))
        ok = RS.step(b, 10, ('keepstore', 0, 'K'))
        r = RS.read(b, 0)
        compacted = b.W.stats.get('keep-compacted-first', 0)
        print('   kept: %s, %s; read: %s [%s]' % ('applies' if ok else 'refused', 'the store compacted first in the same '
                                                  'write' if compacted else 'no compaction', RS.head_line(r), C.c_note(b)))
        if r['status'] != 'ok':
            print('   the file reads the kept store stopped: the product refuses this keep, its row naming the room')
            b, n = build(tag + what[0])
            ok = RS.step(b, 10, ('restart', 0))
            print('   Start store again on the store before the keep: %s; read: %s [%s]' % (
                'applies' if ok else 'refused', RS.head_line(RS.read(b, 0)), C.c_note(b)))
        for x in C.c_lines(b, '      '):
            print(x)
    B.keeps()


# ------------------------------------------------------------------ the chooser's list
DIALOG = [
    ('two first authorities made apart (K1 before the keep)', APART + [('pair', 1), ('rule', 1, 'N', 'rw'), INTO_0], 2),
    ('a file from outside, plain (K6)', [('foreign', 1, 'plain'), INTO_0], 2),
    ('a file from outside with an authority (K6a)', [('foreign', 1, 'auth'), INTO_0], 2),
    ('the new key lost beside two earlier keys, each holding a stop (K9)',
     [('restart', 0), ('restart', 1), INTO_0, ('restart', 0), ('del', 0, ('auth', 'newest'), 1)], 2),
    ('copy 0\'s store raised to a later format (K15)', APART + [('newer', 0), INTO_0], 2),
    ('copy 1\'s authority edited past the limit before the merge', APART + [('pair', 1), ('edit11', 1, ('auth', 'newest')), INTO_0], 2),
    ('copy 1\'s newest summary entry deleted with a deletion record before the merge',
     APART + [('pair', 1), ('del', 1, ('head', 'new'), 1), INTO_0], 2),
    ('three keys, a chain (K12c)', [('del', 1, ('auth', 'a0'), 0), ('create', 1), ('del', 2, ('auth', 'a0'), 0),
                                    ('create', 2), ('merge', 'kp_sync', 1, 2), ('keepstore', 1, '#1'),
                                    ('merge', 'kp_sync', 0, 1)], 3),
    ('a store with a key set aside, kept at K (K4 before the later keep)', APART + [INTO_0, ('keepstore', 0, 'K')], 2),
]


def entries_under(b, i, name):
    """How many entries of file i pass under the key named."""
    d = b.dump(i)
    key = None
    for k in list(B.S.KEYLABEL):
        if B.S.keyname(k) == name:
            key = k
    n = 0
    for u, e in d['entries'].items():
        for v in B.versions(e):
            if 'KPG.Kind' in v and B.S.mac(key, v.get('KPG.Kind', ''), v.get('KPG.Data', ''),
                                           {k: x for k, x in v.items() if k.startswith('KPG.S.') or k.startswith('KPG.W.')}) \
                    == v.get('KPG.Mac'):
                n += 1
                break
    return n


def part_dialog(host, tag):
    print('== What the store chooser\'s list shows of each key found (PLAN 2.3), from read.py\'s reading of copy 0 under')
    print('   that key alone, held to the model\'s fold under that key alone: the key, standing or set aside, the')
    print('   authority served under it, the clients admitted, the profile names, the nodes it rules, the entries that')
    print('   pass under it, its state alone, and whether it can be kept: whole, or stopped by a keep record no summary')
    print('   entry restates and by nothing else; then each key that can be kept kept on a copy of the file, and read.')
    for what, ops, nrep in DIALOG:
        b = RS.run_ops(host, nrep, tag, ops)
        r = RS.read(b, 0)
        print('## %s: %s' % (what, RS.seq(ops)))
        print('   read: %s [%s]' % (line(r), C.c_note(b)))
        names = {v: k for k, v in labels(b.W).items()}
        v = b.W.fold(b.W.reps[0])
        for key in r['keys']['found']:
            a = b.as_model(RD.read(b.dump(0), history=B.DECIDED, only=names[key]))
            m = b.W.fold(b.W.reps[0], only=key)
            ok = a['status'] == 'ok' or a['keys']['keptAlone']
            why = b.W.keepable(b.W.reps[0], key)
            auth = a['auths'][0] if len(a['auths']) == 1 else 'undecided (%d)' % len(a['auths']) if a['auths'] else 'none'
            rules = sum(1 for n, w in a['words_raw'].items() if w)
            mine = (a['status'], a['served'], sorted(a['adm']))
            theirs = (m['status'], m['served'], sorted(m['adm']))
            print('   %-4s %-9s authority %-14s clients %d, names %d, nodes granting %d, entries %d; alone %s%s; %s; the model '
                  'under it alone %s' % (
                      key, 'standing' if key in r['keys']['standing'] else 'aside', auth, len(a['adm']), len(a['names']),
                      rules, entries_under(b, 0, names[key]), a['status'], ', stopped by a keep record alone'
                      if a['keys']['keptAlone'] else '', 'can be kept' if ok else 'CANNOT BE KEPT',
                      'the same' if mine == theirs and (why is None) == ok else
                      'DIFFERS: %r, keepable %s' % (theirs, why)))
        for key in r['keys']['found']:
            if b.W.keep_refusal(b.W.reps[0], v, key) is not None:
                continue
            c = RS.run_ops(host, nrep, tag + 'k', ops)
            ok = RS.step(c, len(ops), ('keepstore', 0, key))
            print('   kept %s: %s; read: %s [%s]' % (key, 'applies' if ok else 'refused', line(RS.read(c, 0)), C.c_note(c)))
            for x in C.c_lines(c, '      '):
                print(x)


# ------------------------------------------------------------------ random
def alphabet():
    R = (0, 1)
    acts = []
    for r in R:
        acts += [('keepstore', r, 0), ('keepstore', r, 1), ('restart', r), ('pair', r), ('revoke', r, 'c0'),
                 ('revoke', r, 'c1'), ('padd', r, 'pg'), ('rule', r, 'N', 'rw'), ('rule', r, 'N', 'none'),
                 ('renew', r, 'c0', 'forever'), ('renewcert', r, 'c0'), ('delauth', r), ('create', r), ('newer', r),
                 ('del', r, ('auth', 'a0'), 0), ('del', r, ('auth',), 1), ('del', r, ('kept',), 0), ('reseal', r),
                 ('foreign', r, 'plain'), ('foreign', r, 'auth')]
    merges = [m for d in R for s in R if d != s for m in
              [('merge', 'kp_sync', d, s), ('merge', 'kp_other', d, s, 'OverwriteIfNewer'), ('merge', 'xc', d, s, '2.8.0')]]
    return acts, merges


def part_random(host, count, seed, tag):
    rng = random.Random(seed)
    acts, merges = alphabet()
    t0 = time.time()
    outs, nsteps, ndis, nread, held, beyond_n, wide, asides, keeps, settled, lines = {}, 0, 0, 0, 0, 0, 0, 0, 0, 0, []
    for h in range(count):
        ops = [rng.choice(acts if rng.random() < 0.6 else merges) for _ in range(rng.randint(4, 12))]
        b = B.Bridge(host, 2, tag)
        found = []
        for k, op in enumerate(ops):
            pre = (RS.read(b, op[2]), RS.read(b, op[3])) if op[0] == 'merge' else None
            if not RS.step(b, k, op):
                continue
            nsteps += 1
            i = op[2] if op[0] == 'merge' else op[1]
            r = RS.read(b, i)
            if op[0] == 'keepstore':
                keeps += 1
                if len(r['keys']['standing']) == 1 and r['keys']['standing'][0] == b.W.last_kept:
                    settled += 1
                else:
                    found.append((k, op, 'THE KEEP DOES NOT SETTLE: %s' % line(r)))
            own = M.narrower(r, b.W.ideal(i), B.JUDGE)
            if own:
                wide += 1
                found.append((k, op, 'WIDER THAN ITS OWN IDEAL: ' + own))
            fl = RS.aside_flag(b, i, r)
            if fl:
                asides += 1
                found.append((k, op, '; '.join(fl)))
            if pre is not None:
                held += 1
                over = RS.beyond(r, pre[0], pre[1])
                if over:
                    beyond_n += 1
                    found.append((k, op, 'BEYOND BOTH COPIES: ' + over))
        for i in (0, 1):
            o, r = B.outcome(b, i)
            outs[B.cat(o)] = outs.get(B.cat(o), 0) + 1
        ndis += len(b.disagree)
        nread += len(b.readdiff)
        if found or b.disagree or b.readdiff:
            lines.append('## history %d: %s' % (h, RS.seq(ops)))
            for k, op, w in found:
                lines.append('   at step %d (%s): %s' % (k, ' '.join(map(str, op)), w))
            lines += C.c_lines(b)
    print('== random histories of a store started again and kept, deletions by hand, files from outside and merges, two'
          ' copies: %d histories, steps %d, entry disagreements %d, read differences %d, %.0f s' % (
              count, nsteps, ndis, nread, time.time() - t0))
    print('   files at the end against every decision: ' + ', '.join('%s %d' % kv for kv in sorted(outs.items())))
    print('   keeps written %d, of them leaving exactly the key kept standing on the file %d' % (keeps, settled))
    print('   steps at which the copy changed read wider than its own ideal: %d; served under a key its ideal sets aside:'
          ' %d' % (wide, asides))
    print('   merges held to both copies just before: %d; that gave what neither copy gave: %d' % (held, beyond_n))
    for x in lines:
        print(x)


def main():
    sys.stdout.reconfigure(line_buffering=True, newline='\n')
    setup()
    host = kp.Host()
    t0 = time.time()
    try:
        part = sys.argv[1]
        if part == 'cells':
            part_cells(host, 'kc', sys.argv[2].split(',') if len(sys.argv) > 2 else None)
        elif part == 'together':
            part_together(host, 'kt')
        elif part == 'room':
            part_room(host, 'ko')
        elif part == 'dialog':
            part_dialog(host, 'kd')
        elif part == 'random':
            part_random(host, int(sys.argv[2]), int(sys.argv[3]), 'kr')
        else:
            raise SystemExit('unknown part ' + part)
    finally:
        host.close()
    print('== %.0f s' % (time.time() - t0))


if __name__ == '__main__':
    main()
